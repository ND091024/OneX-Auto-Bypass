using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Oxp3AutoBypass
{
    internal interface IType1PortIo
    {
        void SelectSlotOne();
        byte ReadByte(ushort port);
        void WriteByte(ushort port, byte value);
    }

    internal interface IType1BusLock
    {
        IDisposable Acquire();
    }

    internal interface IType1MutexOps
    {
        bool Wait(int milliseconds);
        void Release();
    }

    // The same cooperative ISA-bus mutex required by the signed LpcIO module.
    // It does not claim ownership of firmware or applications that ignore it.
    internal sealed class Type1BusLock : IType1BusLock
    {
        internal const int TimeoutMilliseconds = 750;
        private readonly IType1MutexOps mutex;

        internal Type1BusLock(IType1MutexOps mutex)
        {
            if (mutex == null) throw new ArgumentNullException("mutex");
            this.mutex = mutex;
        }

        public IDisposable Acquire()
        {
            bool acquired;
            try { acquired = mutex.Wait(TimeoutMilliseconds); }
            catch (AbandonedMutexException abandoned)
            {
                // WaitOne grants ownership even when it reports abandonment.
                // Release that ownership, but do not access an uncertain EC state.
                try { mutex.Release(); }
                catch (Exception release)
                {
                    throw new IOException(AppLang.T(629,"중단된 EC 잠금의 소유권을 해제하지 못했습니다."),
                        new AggregateException(abandoned, release));
                }
                throw new IOException(AppLang.T(630,"이전 EC 작업의 잠금이 비정상 종료됐습니다. 이번 작업은 수행하지 않았습니다."), abandoned);
            }
            if (!acquired)
                throw new TimeoutException(AppLang.T(631,"EC 잠금을 750ms 안에 얻지 못했습니다. 이번 작업은 수행하지 않았습니다."));
            return new Lease(mutex);
        }

        private sealed class Lease : IDisposable
        {
            private IType1MutexOps owner;
            internal Lease(IType1MutexOps owner) { this.owner = owner; }
            public void Dispose()
            {
                IType1MutexOps release = Interlocked.Exchange(ref owner, null);
                if (release != null) release.Release();
            }
        }
    }

    // Fixed, testable protocol. No caller-supplied EC address is accepted.
    // Banked transfer: HC IDevice.ECRamDirectReadByte/ECRamDirectWriteByte,
    // commit ed6bc5153f6f316f9545ec176e739e61e359244b.
    // IT87 entry/exit: LHM LpcPort.cs, commit
    // 9e2d677cefff5c614ecc38da88fbc447eb478e2a, lines 88-104.
    // At 4E/4F IT87Exit intentionally performs no port I/O. Every operation
    // repeats the documented entry sequence; there is no fallback handshake.
    internal sealed class Type1Protocol
    {
        internal const ushort IndexPort = 0x004E;
        internal const ushort DataPort = 0x004F;
        internal const ushort LimitRegister = 0x04E5;
        internal const ushort BypassRegister = 0x04E6;
        private readonly IType1PortIo ports;
        private readonly IType1BusLock bus;

        internal Type1Protocol(IType1PortIo ports, IType1BusLock bus)
        {
            if (ports == null) throw new ArgumentNullException("ports");
            if (bus == null) throw new ArgumentNullException("bus");
            this.ports = ports;
            this.bus = bus;
        }

        internal byte ReadChargeLimit() { return Read(LimitRegister); }
        internal byte ReadBypass() { return Read(BypassRegister); }

        internal void WriteBypass(byte mode)
        {
            if (mode != 0 && mode != 1)
                throw new ArgumentOutOfRangeException("mode", AppLang.T(604,"바이패스 값은 0 또는 1만 허용됩니다."));
            using (IDisposable lease = bus.Acquire())
            {
                if (lease == null) throw new IOException(AppLang.T(632,"EC 잠금 소유권을 확인할 수 없습니다."));
                SelectAddress(BypassRegister);
                ports.WriteByte(DataPort, mode);
            }
        }

        private byte Read(ushort address)
        {
            using (IDisposable lease = bus.Acquire())
            {
                if (lease == null) throw new IOException(AppLang.T(632,"EC 잠금 소유권을 확인할 수 없습니다."));
                SelectAddress(address);
                return ports.ReadByte(DataPort);
            }
        }

        private void SelectAddress(ushort address)
        {
            if (address != LimitRegister && address != BypassRegister)
                throw new ArgumentOutOfRangeException("address");
            ports.SelectSlotOne();
            ports.WriteByte(IndexPort, 0x87);
            ports.WriteByte(IndexPort, 0x01);
            ports.WriteByte(IndexPort, 0x55);
            ports.WriteByte(IndexPort, 0xAA);

            ports.WriteByte(IndexPort, 0x2E);
            ports.WriteByte(DataPort, 0x11);
            ports.WriteByte(IndexPort, 0x2F);
            ports.WriteByte(DataPort, (byte)(address >> 8));
            ports.WriteByte(IndexPort, 0x2E);
            ports.WriteByte(DataPort, 0x10);
            ports.WriteByte(IndexPort, 0x2F);
            ports.WriteByte(DataPort, (byte)(address & 0xFF));
            ports.WriteByte(IndexPort, 0x2E);
            ports.WriteByte(DataPort, 0x12);
            ports.WriteByte(IndexPort, 0x2F);
        }
    }

    // Pure encoding/decoding for the documented PawnIO 2.2.0 IOCTL ABI.
    // An execution request is 32 zero-padded ASCII bytes followed by uint64
    // input cells. DeviceIoControl lengths are bytes, not cell counts.
    internal static class Type1PawnWire
    {
        internal const uint LoadControl = (41394u << 16) | (0x821u << 2);
        internal const uint ExecuteControl = (41394u << 16) | (0x841u << 2);
        internal const uint VersionControl = (41394u << 16) | (0x861u << 2);
        internal const uint RequiredDriverVersion = 0x00020200;

        internal static byte[] Request(string name, params ulong[] input)
        {
            if (input == null) throw new ArgumentNullException("input");
            if (name == "ioctl_select_slot")
            {
                if (input.Length != 1 || input[0] != 1)
                    throw new ArgumentException(AppLang.T(633,"Type 1은 LpcIO slot 1만 허용합니다."));
            }
            else if (name == "ioctl_pio_inb" || name == "ioctl_pio_outb")
            {
                int expected = name == "ioctl_pio_inb" ? 1 : 2;
                if (input.Length != expected ||
                    (input[0] != Type1Protocol.IndexPort && input[0] != Type1Protocol.DataPort) ||
                    (expected == 2 && input[1] > Byte.MaxValue))
                    throw new ArgumentException(AppLang.T(634,"허용하지 않은 Type 1 포트 요청입니다."));
            }
            else throw new ArgumentException(AppLang.T(635,"허용하지 않은 PawnIO 함수입니다."), "name");

            byte[] request = new byte[32 + input.Length * 8];
            byte[] ascii = Encoding.ASCII.GetBytes(name);
            Buffer.BlockCopy(ascii, 0, request, 0, ascii.Length);
            for (int i = 0; i < input.Length; i++)
                for (int b = 0; b < 8; b++)
                    request[32 + i * 8 + b] = (byte)(input[i] >> (8 * b));
            return request;
        }

        internal static byte ReadByteReply(byte[] output, uint bytesReturned)
        {
            if (output == null || output.Length != 8 || bytesReturned != 8)
                throw new IOException(AppLang.T(636,"PawnIO 읽기 응답의 크기가 예상과 다릅니다."));
            for (int i = 1; i < output.Length; i++)
                if (output[i] != 0)
                    throw new IOException(AppLang.T(637,"PawnIO 읽기 응답이 1바이트 범위를 벗어났습니다."));
            return output[0];
        }

        internal static void RequireNoOutput(uint bytesReturned)
        {
            if (bytesReturned != 0)
                throw new IOException(AppLang.T(638,"PawnIO 쓰기 응답의 크기가 예상과 다릅니다."));
        }

        internal static void RequireDriverVersion(byte[] output, uint bytesReturned)
        {
            if (output == null || output.Length != 4 || bytesReturned != 4)
                throw new IOException(AppLang.T(639,"PawnIO 드라이버 버전 응답을 확인할 수 없습니다."));
            uint version = (uint)output[0] | ((uint)output[1] << 8) |
                ((uint)output[2] << 16) | ((uint)output[3] << 24);
            if (version != RequiredDriverVersion)
                throw new IOException(AppLang.T(640,"기존 PawnIO 2.2.0 드라이버만 지원합니다. 현재 응답: 0x") + version.ToString("X8"));
        }
    }
}

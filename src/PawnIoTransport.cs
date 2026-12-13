using System;
using System.ComponentModel;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Oxp3AutoBypass
{
    // Opens an existing PawnIO device only. There is no driver installation,
    // service control, OEM reflection, HTTP, WinRing0, or alternate EC path.
    internal sealed class PawnIoTransport : IChargeTransport
    {
        private const int ModuleLength = 18076;
        private const string ModuleHash = "B3896A1CAB0D808FCA31FE2EBCAE045D59DAC690DA87B17C858BB8DA357EB45E";
        private const string DevicePath = @"\\?\GLOBALROOT\Device\PawnIO";
        private readonly object instanceSync = new object();
        private SafeFileHandle handle;
        private NativeBusMutex mutex;
        private Type1Protocol protocol;
        private bool disposed;

        public DeviceProfile Profile { get; private set; }
        public string Description { get; private set; }

        internal PawnIoTransport(DeviceProfile profile)
        {
            if (profile == null || profile.Transport != DeviceTransport.OemType1 ||
                (profile.Id != "apex" && profile.Id != "x2minipro") ||
                profile.ChargeLimitRegister != Type1Protocol.LimitRegister ||
                profile.BypassRegister != Type1Protocol.BypassRegister ||
                !Object.ReferenceEquals(profile,
                    DeviceProfiles.Resolve("ONE-NETBOOK", profile.BoardProduct, 1)))
                throw new InvalidOperationException(AppLang.T(596,"이 기종에 Type 1 충전 경로를 적용할 수 없습니다."));
            if (!Environment.Is64BitProcess)
                throw new PlatformNotSupportedException(AppLang.T(597,"Type 1 경로는 64비트 Windows에서만 실행할 수 있습니다."));
            Profile = profile;
            try
            {
                byte[] module = ReadValidatedModule();
                handle = CreateFileW(DevicePath, 0xC0000000, 0x00000007,
                    IntPtr.Zero, 3, 0x00000080, IntPtr.Zero);
                if (handle == null || handle.IsInvalid)
                    throw new Win32Exception(Marshal.GetLastWin32Error(),
                        AppLang.T(598,"기존 PawnIO 장치를 열지 못했습니다. 이 앱은 드라이버를 설치하거나 시작하지 않습니다."));

                byte[] version = new byte[4];
                uint returned = Ioctl(Type1PawnWire.VersionControl, null, version, "VERSION");
                Type1PawnWire.RequireDriverVersion(version, returned);
                Type1PawnWire.RequireNoOutput(Ioctl(Type1PawnWire.LoadControl, module, null, "LOAD LpcIO"));

                mutex = new NativeBusMutex();
                protocol = new Type1Protocol(new ModulePorts(this), new Type1BusLock(mutex));
                Description = AppLang.T(599,"PawnIO 2.2.0 / signed LpcIO 0.2.12 / 4E:4F / EC 04E5:04E6 (실험적)");
            }
            catch { Dispose(); throw; }
        }

        private static byte[] ReadValidatedModule()
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "modules", "LpcIO.bin");
            byte[] module = new byte[ModuleLength];
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length != ModuleLength)
                    throw new IOException(AppLang.T(600,"LpcIO 모듈 크기가 검증된 패키지와 다릅니다."));
                int offset = 0;
                while (offset < module.Length)
                {
                    int read = stream.Read(module, offset, module.Length - offset);
                    if (read == 0) throw new EndOfStreamException(AppLang.T(601,"LpcIO 모듈을 끝까지 읽지 못했습니다."));
                    offset += read;
                }
                if (stream.ReadByte() != -1)
                    throw new IOException(AppLang.T(602,"읽는 동안 LpcIO 모듈 크기가 변경됐습니다."));
            }
            using (SHA256 sha = SHA256.Create())
            {
                string actual = BitConverter.ToString(sha.ComputeHash(module)).Replace("-", "");
                if (!String.Equals(actual, ModuleHash, StringComparison.Ordinal))
                    throw new IOException(AppLang.T(603,"LpcIO 모듈 SHA-256이 검증된 파일과 다릅니다."));
            }
            return module;
        }

        public byte ReadChargeLimit()
        {
            lock (instanceSync)
            {
                RequireOpen();
                ExclusiveEcAccess.Require();
                return protocol.ReadChargeLimit();
            }
        }

        public byte ReadBypass()
        {
            lock (instanceSync)
            {
                RequireOpen();
                ExclusiveEcAccess.Require();
                return protocol.ReadBypass();
            }
        }

        public void WriteBypass(byte mode)
        {
            if (mode != 0 && mode != 1)
                throw new ArgumentOutOfRangeException("mode", AppLang.T(604,"바이패스 값은 0 또는 1만 허용됩니다."));
            lock (instanceSync)
            {
                RequireOpen();
                ExclusiveEcAccess.Require();
                protocol.WriteBypass(mode);
            }
        }

        private void RequireOpen()
        {
            if (disposed || handle == null || handle.IsInvalid || handle.IsClosed || protocol == null)
                throw new ObjectDisposedException("PawnIoTransport");
        }

        private uint Ioctl(uint code, byte[] input, byte[] output, string operation)
        {
            uint returned;
            if (!DeviceIoControl(handle, code, input, input == null ? 0u : (uint)input.Length,
                output, output == null ? 0u : (uint)output.Length, out returned, IntPtr.Zero))
                throw new Win32Exception(Marshal.GetLastWin32Error(), "PawnIO " + operation + AppLang.T(100," 실패"));
            return returned;
        }

        private sealed class ModulePorts : IType1PortIo
        {
            private readonly PawnIoTransport owner;
            internal ModulePorts(PawnIoTransport owner) { this.owner = owner; }

            public void SelectSlotOne()
            {
                byte[] request = Type1PawnWire.Request("ioctl_select_slot", 1);
                Type1PawnWire.RequireNoOutput(owner.Ioctl(Type1PawnWire.ExecuteControl,
                    request, null, "SELECT SLOT"));
            }

            public byte ReadByte(ushort port)
            {
                byte[] request = Type1PawnWire.Request("ioctl_pio_inb", port);
                byte[] output = new byte[8];
                uint returned = owner.Ioctl(Type1PawnWire.ExecuteControl, request, output, "READ PORT");
                return Type1PawnWire.ReadByteReply(output, returned);
            }

            public void WriteByte(ushort port, byte value)
            {
                byte[] request = Type1PawnWire.Request("ioctl_pio_outb", port, value);
                Type1PawnWire.RequireNoOutput(owner.Ioctl(Type1PawnWire.ExecuteControl,
                    request, null, "WRITE PORT"));
            }
        }

        private sealed class NativeBusMutex : IType1MutexOps, IDisposable
        {
            private readonly Mutex value = new Mutex(false, @"Global\Access_ISABUS.HTP.Method");
            public bool Wait(int milliseconds) { return value.WaitOne(milliseconds); }
            public void Release() { value.ReleaseMutex(); }
            public void Dispose() { value.Dispose(); }
        }

        public void Dispose()
        {
            lock (instanceSync)
            {
                if (disposed) return;
                disposed = true;
                protocol = null;
                try { if (handle != null) handle.Dispose(); }
                finally
                {
                    handle = null;
                    if (mutex != null) { mutex.Dispose(); mutex = null; }
                }
            }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string name, uint desiredAccess, uint shareMode,
            IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

        [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint controlCode,
            [In] byte[] input, uint inputLength, [Out] byte[] output, uint outputLength,
            out uint bytesReturned, IntPtr overlapped);
    }
}

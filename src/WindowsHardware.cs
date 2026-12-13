// OXP3 Auto Bypass 0.1.0. See README_KO.md and NOTICE.md.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Management;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Oxp3AutoBypass
{
    internal sealed class DeviceIdentity
    {
        public string Manufacturer;
        public string Product;
        public string BoardVersion;
        public string SystemModel;
        public string Bios;
        public string Fingerprint;
        public bool Supported;
        public DeviceProfile Profile;

        private static string Text(ManagementBaseObject o, string key)
        {
            object value = o[key];
            return value == null ? "" : Convert.ToString(value, CultureInfo.InvariantCulture).Trim();
        }

        public static DeviceIdentity Read()
        {
            DeviceIdentity d = new DeviceIdentity();
            int boards = 0;
            using (ManagementObjectSearcher q = new ManagementObjectSearcher(
                "root\\CIMV2", "SELECT Manufacturer,Product,Version FROM Win32_BaseBoard"))
            using (ManagementObjectCollection rows = q.Get())
                foreach (ManagementObject row in rows)
                {
                    try
                    {
                        boards++;
                        d.Manufacturer = Text(row, "Manufacturer");
                        d.Product = Text(row, "Product");
                        d.BoardVersion = Text(row, "Version");
                    }
                    finally { if (row != null) row.Dispose(); }
                }
            using (ManagementObjectSearcher q = new ManagementObjectSearcher(
                "root\\CIMV2", "SELECT Model FROM Win32_ComputerSystem"))
            using (ManagementObjectCollection rows = q.Get())
                foreach (ManagementObject row in rows)
                {
                    try { d.SystemModel = Text(row, "Model"); }
                    finally { if (row != null) row.Dispose(); }
                }
            using (ManagementObjectSearcher q = new ManagementObjectSearcher(
                "root\\CIMV2", "SELECT SMBIOSBIOSVersion,ReleaseDate FROM Win32_BIOS"))
            using (ManagementObjectCollection rows = q.Get())
                foreach (ManagementObject row in rows)
                {
                    try { d.Bios = Text(row, "SMBIOSBIOSVersion") + " / " + Text(row, "ReleaseDate"); }
                    finally { if (row != null) row.Dispose(); }
                }
            d.Profile = DeviceProfiles.Resolve(d.Manufacturer, d.Product, boards);
            d.Supported = d.Profile != null;
            string identity = d.Manufacturer + "|" + d.Product + "|" + d.BoardVersion + "|" + d.SystemModel + "|" + d.Bios;
            using (SHA256 sha = SHA256.Create())
                d.Fingerprint = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(identity))).Replace("-", "");
            return d;
        }

        public override string ToString()
        {
            return "Board: " + Manufacturer + " / " + Product + " / " + BoardVersion +
                Environment.NewLine + "System: " + SystemModel + Environment.NewLine + "BIOS: " + Bios +
                Environment.NewLine + (Profile == null ? AppLang.T(641,"지원 목록 밖의 기종") :
                    AppLang.T(642,"기종: ") + Profile.DisplayName + " | " + (Profile.Experimental ? AppLang.T(643,"실험 지원 · 실기 미검증") : AppLang.T(644,"기존 지원")) +
                    " | " + (Profile.Transport == DeviceTransport.VendorWmi ? AppLang.T(645,"제조사 WMI") : "PawnIO Type 1"));
        }
    }

    internal sealed class WindowsHardware : IDisposable
    {
        private readonly object sync = new object();
        private IChargeTransport transport;
        public DeviceIdentity Device { get; private set; }
        public string MethodDescription { get; private set; }

        [StructLayout(LayoutKind.Sequential)]
        private struct SystemPowerStatus
        {
            public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
            public uint BatteryLifeTime, BatteryFullLifeTime;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetSystemPowerStatus(out SystemPowerStatus status);

        internal WindowsHardware(DeviceIdentity device)
        {
            Device = device;
            if (Device == null || !Device.Supported || Device.Profile == null)
                throw new InvalidOperationException(AppLang.T(646,"지원 기종 확인 실패. EC에는 접근하지 않았습니다.\r\n") + Device);
            try
            {
                // No fallback between transports. A similarly named board or an
                // unavailable driver cannot silently select a different EC path.
                if (Device.Profile.Transport == DeviceTransport.VendorWmi)
                    transport = new WmiChargeTransport(Device.Profile);
                else if (Device.Profile.Transport == DeviceTransport.OemType1)
                    transport = new PawnIoTransport(Device.Profile);
                else throw new InvalidOperationException(AppLang.T(647,"알 수 없는 기종 제어 방식입니다."));
                MethodDescription = "Profile: " + Device.Profile.Binding + Environment.NewLine +
                    AppLang.T(648,"검증 근거: ") + Device.Profile.EvidenceStatus + Environment.NewLine +
                    transport.Description;
            }
            catch { Dispose(); throw; }
        }

        public HardwareReading Read()
        {
            lock (sync)
            {
                ChargeSample sample = new ChargeSample();
                sample.TimestampUtc = DateTime.UtcNow;
                sample.BatteryPercent = -1;
                try
                {
                    if (transport == null) throw new ObjectDisposedException("WindowsHardware");
                    sample.BypassMode = transport.ReadBypass();
                    sample.ChargeLimitPercent = transport.ReadChargeLimit();
                    // Sample Windows power last, so an AC change during an EC
                    // call is not hidden behind an earlier power snapshot.
                    SystemPowerStatus power;
                    if (!GetSystemPowerStatus(out power))
                        throw new InvalidOperationException(AppLang.T(649,"Windows 전원 상태를 읽지 못했습니다."));
                    sample.Ac = power.AcLineStatus == 1 ? AcState.Connected :
                        (power.AcLineStatus == 0 ? AcState.Disconnected : AcState.Unknown);
                    sample.BatteryPercent = power.BatteryLifePercent <= 100 ? power.BatteryLifePercent : -1;
                    if (power.BatteryFlag == 255 || (power.BatteryFlag & 128) != 0)
                        throw new InvalidOperationException(AppLang.T(650,"배터리를 확인할 수 없습니다."));
                    if (sample.Ac == AcState.Unknown || sample.BatteryPercent < 0 ||
                        sample.ChargeLimitPercent > 100)
                        throw new InvalidOperationException(AppLang.T(651,"유효한 전원 / 충전 상한을 확인하지 못했습니다."));
                    sample.TimestampUtc = DateTime.UtcNow;
                    sample.ReadSucceeded = true;
                    return new HardwareReading { Sample = sample, Error = "", WindowsCharging = (power.BatteryFlag & 8) != 0 };
                }
                catch (Exception ex)
                {
                    sample.TimestampUtc = DateTime.UtcNow;
                    return new HardwareReading { Sample = sample, Error = ex.Message };
                }
            }
        }

        public bool Apply(PolicyDecision decision, Func<bool> allowTurnOn,
            out HardwareReading readback, out string error)
        {
            lock (sync)
                return ChargeTransition.Apply(decision, allowTurnOn, Read,
                    delegate(byte mode)
                    {
                        if (transport == null) throw new ObjectDisposedException("WindowsHardware");
                        transport.WriteBypass(mode);
                    }, out readback, out error);
        }

        public void Dispose()
        {
            lock (sync)
                if (transport != null) { transport.Dispose(); transport = null; }
        }
    }
}

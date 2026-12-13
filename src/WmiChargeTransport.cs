using System;
using System.Management;

namespace Oxp3AutoBypass
{
    internal sealed class WmiChargeTransport : IChargeTransport
    {
        private ManagementObject endpoint;
        private string readInput, readOutput, writeInput, writeOutput;
        public DeviceProfile Profile { get; private set; }
        public string Description { get; private set; }

        internal WmiChargeTransport(DeviceProfile profile)
        {
            if (profile == null || profile.Transport != DeviceTransport.VendorWmi ||
                (profile.Id != "oxp3" && profile.Id != "x2mini") ||
                profile.ChargeLimitRegister != 0x04A3 || profile.BypassRegister != 0x04A4)
                throw new InvalidOperationException(AppLang.T(652,"이 기종에 WMI 충전 경로를 적용할 수 없습니다."));
            Profile = profile;
            try
            {
                using (ManagementObjectSearcher q = new ManagementObjectSearcher(
                    "root\\WMI", "SELECT * FROM SuRwECRegInterface"))
                using (ManagementObjectCollection rows = q.Get())
                {
                    string instancePath = null;
                    int count = 0;
                    foreach (ManagementObject row in rows)
                    {
                        try
                        {
                            count++; instancePath = row.Path.Path;
                            if (!(row["Active"] is bool) || !(bool)row["Active"])
                                throw new InvalidOperationException(AppLang.T(653,"EC WMI 인스턴스가 활성 상태가 아닙니다."));
                        }
                        finally { if (row != null) row.Dispose(); }
                    }
                    if (count != 1)
                        throw new InvalidOperationException(AppLang.T(654,"EC WMI 인스턴스가 정확히 하나가 아닙니다: ") + count);
                    endpoint = new ManagementObject(instancePath);
                    endpoint.Get();
                }
                ManagementClass schema = new ManagementClass("root\\WMI", "SuRwECRegInterface", null);
                try
                {
                    schema.Get();
                    string guid = Convert.ToString(schema.Qualifiers["GUID"].Value).Trim('{', '}');
                    if (!String.Equals(guid, "43B5A593-AD62-4257-8546-91B0797BEC1B", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(AppLang.T(655,"예상과 다른 EC WMI 클래스 식별자입니다."));
                    if (!String.Equals(Convert.ToString(schema.Qualifiers["Provider"].Value), "WmiProv",
                        StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(AppLang.T(656,"예상과 다른 EC WMI 공급자입니다."));
                    ValidateMethod(schema, "ReadECReg", out readInput, out readOutput);
                    ValidateMethod(schema, "WriteECReg", out writeInput, out writeOutput);
                }
                finally { schema.Dispose(); }
                Description = "ReadECReg(uint32 " + readInput + ", out string " + readOutput + "); " +
                    "WriteECReg(uint32 " + writeInput + ", out string " + writeOutput + ")";
            }
            catch { Dispose(); throw; }
        }

        private static void ValidateMethod(ManagementClass schema, string name, out string input, out string output)
        {
            input = null;
            output = null;
            MethodData method = schema.Methods[name];
            if (method == null)
                throw new InvalidOperationException(name + AppLang.T(657,": WMI 메서드 서명을 확인할 수 없습니다."));
            ManagementBaseObject inParameters = null;
            ManagementBaseObject outParameters = null;
            try
            {
                inParameters = method.InParameters;
                if (inParameters == null)
                    throw new InvalidOperationException(name + AppLang.T(657,": WMI 메서드 서명을 확인할 수 없습니다."));
                outParameters = method.OutParameters;
                if (outParameters == null)
                    throw new InvalidOperationException(name + AppLang.T(657,": WMI 메서드 서명을 확인할 수 없습니다."));
                int inputs = 0, outputs = 0;
                foreach (PropertyData p in inParameters.Properties)
                {
                    inputs++;
                    if (p.Type != CimType.UInt32 || p.IsArray)
                        throw new InvalidOperationException(name + AppLang.T(658,": 예상과 다른 입력 형식입니다."));
                    input = p.Name;
                }
                foreach (PropertyData p in outParameters.Properties)
                {
                    if (String.Equals(p.Name, "ReturnValue", StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException(name + AppLang.T(659,": 알려진 void 메서드가 아닙니다."));
                    outputs++;
                    if (p.Type != CimType.String || p.IsArray)
                        throw new InvalidOperationException(name + AppLang.T(660,": 예상과 다른 출력 형식입니다."));
                    output = p.Name;
                }
                if (inputs != 1 || outputs != 1)
                    throw new InvalidOperationException(name + AppLang.T(661,": 예상과 다른 인수 개수입니다."));
                string expectedInput = name == "ReadECReg" ? "GroupOffset" : "GroupOffsetValue";
                if (!String.Equals(input, expectedInput, StringComparison.OrdinalIgnoreCase) ||
                    !String.Equals(output, "uStringReturn", StringComparison.OrdinalIgnoreCase) ||
                    Convert.ToInt32(method.Qualifiers["WmiMethodId"].Value) != (name == "ReadECReg" ? 1 : 2))
                    throw new InvalidOperationException(name + AppLang.T(662,": 알려진 EC 메서드 계약과 다릅니다."));
            }
            finally
            {
                try { if (outParameters != null) outParameters.Dispose(); }
                finally { if (inParameters != null) inParameters.Dispose(); }
            }
        }

        private string Invoke(string method, string input, string output, uint packed)
        {
            ManagementBaseObject args = null;
            ManagementBaseObject result = null;
            try
            {
                args = endpoint.GetMethodParameters(method);
                args[input] = packed;
                result = endpoint.InvokeMethod(method, args,
                    new InvokeMethodOptions { Timeout = TimeSpan.FromSeconds(5) });
                if (result == null || !(result[output] is string))
                    throw new InvalidOperationException(method + AppLang.T(663,": 응답 문자열이 없습니다."));
                return (string)result[output];
            }
            finally
            {
                // These types hide Component.Dispose; an IDisposable-based using misses their WMI cleanup.
                // Keep concrete-type calls, and release both objects even if the first cleanup throws.
                try { if (result != null) result.Dispose(); }
                finally { if (args != null) args.Dispose(); }
            }
        }

        private byte ReadRegister(ushort register)
        {
            if (endpoint == null) throw new ObjectDisposedException("WmiChargeTransport");
            return WmiChargeWire.ReadReply(Invoke("ReadECReg", readInput, readOutput,
                WmiChargeWire.ReadAddress(register)));
        }

        public byte ReadChargeLimit() { return ReadRegister(Profile.ChargeLimitRegister); }
        public byte ReadBypass() { return ReadRegister(Profile.BypassRegister); }

        public void WriteBypass(byte mode)
        {
            uint request = WmiChargeWire.BypassRequest(mode);
            if (endpoint == null) throw new ObjectDisposedException("WmiChargeTransport");
            WmiChargeWire.RequireWriteSuccess(Invoke("WriteECReg", writeInput, writeOutput, request));
        }

        public void Dispose()
        {
            if (endpoint != null) { endpoint.Dispose(); endpoint = null; }
        }
    }
}

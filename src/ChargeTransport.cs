using System;
using System.Globalization;

namespace Oxp3AutoBypass
{
    internal sealed class HardwareReading
    {
        public ChargeSample Sample;
        public string Error;
        public bool? WindowsCharging;
    }

    // A transport may read the selected profile's two charge fields and write
    // only its bypass field. Neither an address nor arbitrary values are UI inputs.
    internal interface IChargeTransport : IDisposable
    {
        DeviceProfile Profile { get; }
        string Description { get; }
        byte ReadChargeLimit();
        byte ReadBypass();
        void WriteBypass(byte mode);
    }

    internal static class WmiChargeWire
    {
        internal static uint ReadAddress(ushort register)
        {
            if (register != 0x04A3 && register != 0x04A4)
                throw new ArgumentOutOfRangeException("register", AppLang.T(346,"허용하지 않은 WMI 충전 주소입니다."));
            return (uint)((register >> 8) | ((register & 0xFF) << 8));
        }

        internal static uint BypassRequest(byte mode)
        {
            if (mode != 0 && mode != 1) throw new ArgumentOutOfRangeException("mode");
            return ReadAddress(0x04A4) | ((uint)mode << 16);
        }

        private static byte HexByte(string text)
        {
            string s = (text ?? "").Trim();
            if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) s = s.Substring(2);
            byte value;
            if (!Byte.TryParse(s, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value))
                throw new InvalidOperationException(AppLang.T(347,"EC 응답의 16진수 형식이 잘못되었습니다."));
            return value;
        }

        internal static byte ReadReply(string response)
        {
            string[] parts = (response ?? "").Split(',');
            if (parts.Length < 2 || HexByte(parts[0]) != 0)
                throw new InvalidOperationException(AppLang.T(348,"EC 읽기 응답이 실패했습니다."));
            return HexByte(parts[1]);
        }

        internal static void RequireWriteSuccess(string response)
        {
            string[] parts = (response ?? "").Split(',');
            if (HexByte(parts[0]) != 0)
                throw new InvalidOperationException(AppLang.T(349,"EC 쓰기가 성공 응답을 반환하지 않았습니다."));
        }
    }

    internal static class ChargeWriteRules
    {
        internal static void Require(PolicyDecision decision, ChargeSample before)
        {
            if (decision == null || !decision.RequiresWrite ||
                !((decision.Action == BypassAction.TurnOn && decision.ExpectedMode == 0 && decision.DesiredMode == 1) ||
                  (decision.Action == BypassAction.TurnOff && decision.ExpectedMode == 1 && decision.DesiredMode == 0)))
                throw new InvalidOperationException(AppLang.T(350,"허용하지 않은 바이패스 전환입니다."));
            if (before == null || !before.ReadSucceeded ||
                (before.Ac != AcState.Connected && before.Ac != AcState.Disconnected) ||
                before.BatteryPercent < 0 || before.BatteryPercent > 100 ||
                before.ChargeLimitPercent < 0 || before.ChargeLimitPercent > 100 ||
                before.BypassMode != decision.ExpectedMode)
                throw new InvalidOperationException(AppLang.T(351,"쓰기 직전 상태가 바뀌어 전환을 취소했습니다."));
            if (decision.DesiredMode == 1 && (before.Ac != AcState.Connected ||
                before.BatteryPercent < decision.TargetPercent || before.ChargeLimitPercent != ChargePolicy.LimitFor(decision.TargetPercent)))
                throw new InvalidOperationException(AppLang.T(352,"쓰기 직전에 AC 연결 / 전환 잔량 / 충전 상한 조건이 해제됐습니다."));
        }
    }
}

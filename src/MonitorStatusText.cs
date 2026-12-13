using System;

namespace Oxp3AutoBypass
{
    // Presentation only. This class cannot arm a policy, take ownership or write hardware.
    internal static class MonitorStatusText
    {
        public static string ForInactive(ChargeSample sample, bool calibrated, bool ownsBypass, int requiredLimit = ChargePolicy.DefaultTarget)
        {
            if (sample == null || !sample.ReadSucceeded ||
                (sample.Ac != AcState.Connected && sample.Ac != AcState.Disconnected) ||
                sample.BatteryPercent < 0 || sample.BatteryPercent > 100 ||
                sample.ChargeLimitPercent < 0 || sample.ChargeLimitPercent > 100 ||
                sample.TimestampUtc.Kind != DateTimeKind.Utc || sample.TimestampUtc == DateTime.MinValue)
                return AppLang.T(585,"현재 기기 상태를 확인하지 못했습니다. 자동 감시는 중지되어 있습니다.\r\n‘읽기 / 다시 연결’로 상태를 확인하세요.");
            if (sample.BypassMode == ChargePolicy.OnMode)
                return ownsBypass
                    ? AppLang.T(586,"현재 이 앱이 켠 바이패스 ON이 남아 있습니다. 자동 감시는 중지되어 있습니다.\r\n‘자동 감시 중지’로 OFF 복원을 확인하세요.")
                    : AppLang.T(587,"현재 바이패스 ON입니다. 기존 ON은 자동으로 인수하지 않습니다.\r\nOneXConsole에서 OFF로 설정한 뒤 ‘자동 감시 시작’을 누르세요.");
            if (sample.BypassMode != ChargePolicy.OffMode)
                return AppLang.T(588,"현재 바이패스 값 ") + sample.BypassMode + AppLang.T(589,"은 자동 제어 대상이 아닙니다.\r\nOneXConsole에서 상태를 확인하세요.");
            if (ownsBypass)
                return AppLang.T(590,"최근 기기 읽기는 OFF입니다. 이전 제어 상태의 정리가 필요합니다.\r\n‘자동 감시 중지’를 누른 뒤 다시 시작하세요.");
            if (sample.ChargeLimitPercent != requiredLimit)
                return AppLang.T(591,"현재 바이패스 OFF, 충전 상한 ") + sample.ChargeLimitPercent + AppLang.T(592,"%입니다.\r\nOneXConsole에서 충전 상한을 ") + requiredLimit + AppLang.T(593,"%로 설정한 뒤 시작하세요.");
            if (!calibrated)
                return AppLang.T(594,"현재 바이패스 OFF입니다. 이 기기의 최초 확인이 필요합니다.\r\nOFF → ON → OFF 대조를 완료한 뒤 자동 감시를 시작하세요.");
            return AppLang.T(595,"현재 바이패스 OFF입니다. 자동 감시는 중지되어 있습니다.\r\n‘자동 감시 시작’을 눌러 다시 시작할 수 있습니다.");
        }
    }
}

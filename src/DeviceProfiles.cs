using System;

namespace Oxp3AutoBypass
{
    // Intended transport for a recognized board. This is not a statement that
    // the transport is installed, available, calibrated, or open on this PC.
    public enum DeviceTransport
    {
        VendorWmi,
        OemType1
    }

    public sealed class DeviceProfile
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string BoardProduct;
        public readonly string Binding;
        public readonly DeviceTransport Transport;
        public readonly ushort ChargeLimitRegister;
        public readonly ushort BypassRegister;
        public readonly string EvidenceStatus;
        public readonly bool Experimental;

        internal DeviceProfile(string id, string displayName, string boardProduct,
            string binding, DeviceTransport transport, ushort chargeLimitRegister,
            ushort bypassRegister, string evidenceStatus, bool experimental)
        {
            Id = id;
            DisplayName = displayName;
            BoardProduct = boardProduct;
            Binding = binding;
            Transport = transport;
            ChargeLimitRegister = chargeLimitRegister;
            BypassRegister = bypassRegister;
            EvidenceStatus = evidenceStatus;
            Experimental = experimental;
        }
    }

    public static class DeviceProfiles
    {
        // These tokens describe the EC contract, not the application version.
        // Change a token whenever its transport, addresses, or mode meanings change.
        // Keep the legacy exception tied to the original OXP3 contract only.
        internal const string LegacyOxp3Binding = "oxp3-v1-wmi-04A3-04A4-off00-awake01";

        private static readonly DeviceProfile Oxp3 = new DeviceProfile(
            "oxp3", "ONEXPLAYER 3", "ONEXPLAYER 3", LegacyOxp3Binding,
            DeviceTransport.VendorWmi, 0x04A3, 0x04A4,
            AppLang.T(397,"기존 OXP3 지원 경로 · 공개 자료로 확인"), false);

        private static readonly DeviceProfile Apex = new DeviceProfile(
            "apex", "ONEXPLAYER APEX", "ONEXPLAYER APEX",
            "apex-v1-oemtype1-04E5-04E6-off00-awake01",
            DeviceTransport.OemType1, 0x04E5, 0x04E6,
            AppLang.T(398,"제조사 설정 분석 및 Linux 수정 근거 확인 · 이 앱 실기 미검증"), true);

        private static readonly DeviceProfile X2Mini = new DeviceProfile(
            "x2mini", "ONEXPLAYER X2 Mini", "ONEXPLAYER X2Mini",
            "x2mini-v1-wmi-04A3-04A4-off00-awake01",
            DeviceTransport.VendorWmi, 0x04A3, 0x04A4,
            AppLang.T(399,"공개 자료와 제3자 WMI 동작 보고 확인 · 이 앱 실기 미검증"), true);

        private static readonly DeviceProfile X2MiniPro = new DeviceProfile(
            "x2minipro", "ONEXPLAYER X2 Mini Pro", "ONEXPLAYER X2Mini PRO",
            "x2minipro-v1-oemtype1-04E5-04E6-off00-awake01",
            DeviceTransport.OemType1, 0x04E5, 0x04E6,
            AppLang.T(400,"제조사 설정 분석 근거 확인 · Linux 매핑 상이 · 이 앱 실기 미검증"), true);

        public static DeviceProfile Resolve(string manufacturer, string product, int boardCount)
        {
            if (boardCount != 1 || manufacturer == null || product == null)
                return null;

            manufacturer = manufacturer.Trim();
            product = product.Trim();
            if (!Exact(manufacturer, "ONE-NETBOOK") &&
                !Exact(manufacturer, "ONE-NETBOOK TECHNOLOGY CO., LTD."))
                return null;

            // Explicit legacy spellings only. Do not remove arbitrary spaces,
            // punctuation, or suffixes, and do not use family-prefix matching.
            if (Exact(product, Oxp3.BoardProduct) || Exact(product, "ONEXPLAYER3") ||
                Exact(product, "ONEXPLAYER-3"))
                return Oxp3;
            if (Exact(product, Apex.BoardProduct))
                return Apex;
            if (Exact(product, X2Mini.BoardProduct))
                return X2Mini;
            if (Exact(product, X2MiniPro.BoardProduct))
                return X2MiniPro;
            return null;
        }

        private static bool Exact(string value, string expected)
        {
            return String.Equals(value, expected, StringComparison.OrdinalIgnoreCase);
        }
    }

    public static class CalibrationRules
    {
        public static bool Matches(DeviceProfile profile, string deviceFingerprint,
            string savedFingerprint, string savedAtUtc, string savedBinding)
        {
            if (profile == null || String.IsNullOrWhiteSpace(deviceFingerprint) ||
                String.IsNullOrWhiteSpace(savedFingerprint) || String.IsNullOrWhiteSpace(savedAtUtc) ||
                String.IsNullOrEmpty(profile.Binding) ||
                !String.Equals(deviceFingerprint, savedFingerprint, StringComparison.Ordinal))
                return false;

            if (String.Equals(savedBinding, profile.Binding, StringComparison.Ordinal))
                return true;

            // v0.1/v0.2 did not save a profile binding. Their completed OXP3
            // calibration can migrate only while the original contract remains.
            // Whitespace, a stale nonempty token, or a future OXP3 profile is not legacy.
            return String.IsNullOrEmpty(savedBinding) &&
                String.Equals(profile.Id, "oxp3", StringComparison.Ordinal) &&
                String.Equals(profile.Binding, DeviceProfiles.LegacyOxp3Binding, StringComparison.Ordinal) &&
                profile.Transport == DeviceTransport.VendorWmi &&
                profile.ChargeLimitRegister == 0x04A3 && profile.BypassRegister == 0x04A4;
        }
    }
}

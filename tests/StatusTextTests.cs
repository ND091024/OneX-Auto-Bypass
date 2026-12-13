using System;
using Oxp3AutoBypass;

internal static class StatusTextTests
{
    private static int passed;
    private static int failed;

    public static int Run()
    {
        Test("current OFF replaces previous ON advice without resuming policy", OffAfterRefusedStart);
        Test("current ON explains manual OFF without adoption", ExistingOn);
        Test("failed latest read never reports cached OFF", FailedRead);
        Test("null and incomplete readings never invite arming", IncompleteRead);
        Test("changed cap requires restoring cap before start", ChangedCap);
        Test("missing calibration requires manual comparison", MissingCalibration);
        Test("owned ON asks for controlled cleanup", OwnedOn);
        Test("unsupported modes are not described as ON or OFF", UnknownMode);
        Console.WriteLine("Status text tests: " + passed + " passed, " + failed + " failed.");
        return failed;
    }

    private static ChargeSample Sample(int mode)
    {
        return new ChargeSample(true, AcState.Connected, 100, mode, 100,
            new DateTime(2026, 12, 3, 4, 10, 0, DateTimeKind.Utc));
    }

    private static void Test(string name, Action action)
    {
        try { action(); passed++; Console.WriteLine("PASS status: " + name); }
        catch (Exception ex) { failed++; Console.WriteLine("FAIL status: " + name + ": " + ex.Message); }
    }

    private static void Check(bool condition, string message)
    { if (!condition) throw new Exception(message); }

    private static void OffAfterRefusedStart()
    {
        ChargePolicy policy = new ChargePolicy();
        string reason;
        Check(!policy.TryArm(Sample(1), out reason), "Existing ON must refuse arming.");
        string original = policy.StatusReason;
        ChargeSample now = Sample(0); now.TimestampUtc = now.TimestampUtc.AddSeconds(10);
        Check(!policy.Observe(now).RequiresWrite, "Passive OFF must not write.");
        string text = MonitorStatusText.ForInactive(now, true, policy.OwnsBypass);
        Check(text.Contains("현재 바이패스 OFF"), "Latest OFF must be shown.");
        Check(text.Contains("‘자동 감시 시작’"), "Action for current OFF is required.");
        Check(!text.Contains("현재 바이패스 ON"), "Do not repeat obsolete ON advice.");
        Check(policy.Status == PolicyStatus.Paused && policy.StatusReason == original,
            "Presentation must not change policy or historical reason.");
    }

    private static void ExistingOn()
    {
        string text = MonitorStatusText.ForInactive(Sample(1), true, false);
        Check(text.Contains("현재 바이패스 ON") && text.Contains("OFF로 설정"), "Current ON advice.");
        Check(text.Contains("인수하지"), "Ownership must remain explicit.");
    }

    private static void FailedRead()
    {
        ChargeSample sample = Sample(0); sample.ReadSucceeded = false;
        string text = MonitorStatusText.ForInactive(sample, true, false);
        Check(text.Contains("확인하지 못했습니다") && !text.Contains("현재 바이패스 OFF"), "Unknown current state.");
    }

    private static void IncompleteRead()
    {
        Check(MonitorStatusText.ForInactive(null, true, false).Contains("확인하지 못했습니다"), "Null.");
        ChargeSample s = Sample(0); s.Ac = AcState.Unknown;
        Check(MonitorStatusText.ForInactive(s, true, false).Contains("확인하지 못했습니다"), "Unknown AC.");
        s = Sample(0); s.BatteryPercent = 255;
        Check(MonitorStatusText.ForInactive(s, true, false).Contains("확인하지 못했습니다"), "No battery.");
        s = Sample(0); s.TimestampUtc = DateTime.MinValue;
        Check(MonitorStatusText.ForInactive(s, true, false).Contains("확인하지 못했습니다"), "No timestamp.");
    }

    private static void ChangedCap()
    {
        ChargeSample s = Sample(0); s.ChargeLimitPercent = 80;
        string text = MonitorStatusText.ForInactive(s, true, false);
        Check(text.Contains("80%") && text.Contains("100%로 설정"), "Changed limit advice.");
    }

    private static void MissingCalibration()
    { Check(MonitorStatusText.ForInactive(Sample(0), false, false).Contains("최초 확인"), "Calibration advice."); }

    private static void OwnedOn()
    { Check(MonitorStatusText.ForInactive(Sample(1), true, true).Contains("‘자동 감시 중지’"), "Cleanup advice."); }

    private static void UnknownMode()
    {
        string text = MonitorStatusText.ForInactive(Sample(3), true, false);
        Check(text.Contains("값 3") && !text.Contains("현재 바이패스 ON") && !text.Contains("현재 바이패스 OFF"),
            "Unsupported mode must remain explicit.");
    }
}

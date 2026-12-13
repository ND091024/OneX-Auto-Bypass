using System;
using Oxp3AutoBypass;

// Pure C# 5 regression scenarios. The product runner adds Run's failure count.
internal static class StartupWaitTests
{
    private static readonly DateTime SampleTime = new DateTime(2026, 12, 3, 15, 0, 0, DateTimeKind.Utc);
    private static int passed;
    private static int failed;

    public static int Run()
    {
        passed = 0;
        failed = 0;
        Test("observations cannot start an idle automatic session", IdleStaysIdle);
        Test("existing ON followed by two spaced OFF readings permits one attempt", OnOffOff);
        Test("an initially OFF device still requires two readings", InitialOffNeedsTwo);
        Test("9.999 seconds is too short and 10 seconds qualifies", OffIntervalBoundary);
        Test("duplicate elapsed values cannot add OFF evidence", DuplicateElapsed);
        Test("an intermediate ON resets all earlier OFF evidence", OnResetsOffEvidence);
        Test("ON at a repeated elapsed value still resets OFF evidence", DuplicateOnResetsEvidence);
        Test("ON-only waiting expires 120 seconds after the actual begin", ExistingOnTimesOut);
        Test("the exact deadline takes precedence over a second OFF", DeadlineWinsOverOff);
        Test("two OFF readings just before the deadline are allowed", ReadyBeforeDeadline);
        Test("ON fluctuations cannot extend the original deadline", FluctuationsDoNotExtendDeadline);
        Test("null, failed and invalid power readings block permanently", InvalidReadingsBlock);
        Test("invalid data cannot hide behind a duplicate timestamp", DuplicateInvalidReadingBlocks);
        Test("monotonic time regression blocks permanently", TimeRegressionBlocks);
        Test("negative begin or observation time is rejected", NegativeTimeBlocks);
        Test("known disconnected power and valid battery endpoints are allowed", KnownDisconnectedIsValid);
        Test("manual cancellation survives late callbacks and repeated cancel", CancelKeepsReason);
        Test("cancellation revokes unconsumed Ready permission", CancelAfterReady);
        Test("Ready can be consumed once even after repeated observations", ReadyConsumedOnce);
        Test("terminal failure cannot be revived by later good readings", TerminalFailuresStayTerminal);
        Test("an explicit new Begin creates fresh evidence and permission", NewSessionResetsEvidence);
        Test("gate readiness never bypasses the normal fresh arming checks", NormalArmingStillRequired);
        Test("startup OFF evidence does not count toward three new full-charge samples", StartupGatePreservesFullChargePolicy);
        Console.WriteLine("Startup wait tests: " + passed + " passed, " + failed + " failed.");
        return failed;
    }

    private static void Test(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("STARTUP WAIT PASS " + name); }
        catch (Exception ex) { failed++; Console.WriteLine("STARTUP WAIT FAIL " + name + ": " + ex.Message); }
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static TimeSpan Seconds(double value) { return TimeSpan.FromSeconds(value); }

    private static ChargeSample Sample(int mode)
    {
        // No wall-clock ordering is needed by this gate: Stopwatch.Elapsed is
        // its time source, while the caller supplies a new full hardware read.
        return new ChargeSample(true, AcState.Connected, 100, mode, 100, SampleTime);
    }

    private static StartupWaitPolicy Begun(double time)
    {
        StartupWaitPolicy gate = new StartupWaitPolicy();
        gate.Begin(Seconds(time));
        return gate;
    }

    private static StartupWaitPolicy ReadyGate()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(0));
        gate.Observe(Sample(0), Seconds(10));
        Check(gate.State == StartupWaitState.Ready, "Ready setup failed.");
        return gate;
    }

    private static void IdleStaysIdle()
    {
        StartupWaitPolicy gate = new StartupWaitPolicy();
        Check(gate.State == StartupWaitState.Idle && !gate.IsWaiting, "Unexpected initial state.");
        gate.Observe(Sample(0), Seconds(0));
        gate.Observe(Sample(0), Seconds(10));
        Check(gate.State == StartupWaitState.Idle && gate.StableOffCount == 0 && !gate.TryConsumeReady(),
            "Observe implicitly enabled a session.");
    }

    private static void OnOffOff()
    {
        StartupWaitPolicy gate = Begun(500);
        Check(gate.Observe(Sample(1), Seconds(500)) == StartupWaitState.Waiting, "Existing ON was rejected or adopted.");
        Check(gate.StableOffCount == 0 && !gate.TryConsumeReady(), "ON granted start permission.");
        Check(gate.Observe(Sample(0), Seconds(530)) == StartupWaitState.Waiting && gate.StableOffCount == 1,
            "The first OFF incorrectly permitted starting.");
        Check(gate.Observe(Sample(0), Seconds(540)) == StartupWaitState.Ready && !gate.IsWaiting,
            "Two stable OFF readings did not qualify.");
        Check(gate.TryConsumeReady() && !gate.TryConsumeReady(), "Ready did not provide one-shot permission.");
    }

    private static void InitialOffNeedsTwo()
    {
        StartupWaitPolicy gate = Begun(7);
        Check(!gate.TryConsumeReady(), "Begin alone granted permission.");
        gate.Observe(Sample(0), Seconds(7));
        Check(gate.IsWaiting && gate.StableOffCount == 1 && !gate.TryConsumeReady(), "One OFF was sufficient.");
        gate.Observe(Sample(0), Seconds(17));
        Check(gate.State == StartupWaitState.Ready && gate.StableOffCount == 2, "Second OFF did not qualify.");
    }

    private static void OffIntervalBoundary()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(0));
        gate.Observe(Sample(0), Seconds(5));
        gate.Observe(Sample(0), Seconds(9.999));
        Check(gate.IsWaiting && gate.StableOffCount == 1 && !gate.TryConsumeReady(), "Early OFF was counted.");
        Check(gate.Observe(Sample(0), Seconds(10)) == StartupWaitState.Ready,
            "Early observations moved the first counted OFF or the 10-second boundary was rejected.");
    }

    private static void DuplicateElapsed()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(0));
        for (int i = 0; i < 5; i++) gate.Observe(Sample(0), Seconds(0));
        Check(gate.IsWaiting && gate.StableOffCount == 1, "A repeated timestamp counted as new evidence.");
        gate.Observe(Sample(0), Seconds(10));
        Check(gate.State == StartupWaitState.Ready, "A later fresh observation was rejected.");
    }

    private static void OnResetsOffEvidence()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(0));
        gate.Observe(Sample(1), Seconds(9));
        Check(gate.IsWaiting && gate.StableOffCount == 0, "ON did not clear earlier OFF evidence.");
        gate.Observe(Sample(0), Seconds(10));
        Check(gate.IsWaiting && gate.StableOffCount == 1, "OFF before the intervening ON was reused.");
        gate.Observe(Sample(0), Seconds(19.999));
        Check(gate.IsWaiting, "The new OFF interval was shortened.");
        gate.Observe(Sample(0), Seconds(20));
        Check(gate.State == StartupWaitState.Ready, "Two new stable OFF readings failed.");
    }

    private static void DuplicateOnResetsEvidence()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(0));
        gate.Observe(Sample(1), Seconds(0));
        Check(gate.StableOffCount == 0, "Repeated-time ON was ignored.");
        gate.Observe(Sample(0), Seconds(0));
        Check(gate.StableOffCount == 0, "Repeated-time OFF after ON was counted.");
        gate.Observe(Sample(0), Seconds(10));
        Check(gate.IsWaiting && gate.StableOffCount == 1, "Stale evidence survived ON.");
        gate.Observe(Sample(0), Seconds(20));
        Check(gate.State == StartupWaitState.Ready, "Fresh evidence after reset did not qualify.");
    }

    private static void ExistingOnTimesOut()
    {
        StartupWaitPolicy gate = Begun(500);
        for (int i = 0; i < 120; i += 10)
            Check(gate.Observe(Sample(1), Seconds(500 + i)) == StartupWaitState.Waiting, "Timeout used absolute elapsed time.");
        Check(gate.Observe(Sample(1), Seconds(619.999)) == StartupWaitState.Waiting, "Timeout fired too early.");
        Check(gate.Observe(Sample(1), Seconds(620)) == StartupWaitState.TimedOut, "ON wait exceeded 120 seconds.");
        Check(!gate.TryConsumeReady() && !gate.IsWaiting, "Timeout granted permission or kept waiting.");
    }

    private static void DeadlineWinsOverOff()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(110));
        Check(gate.Observe(Sample(0), Seconds(120)) == StartupWaitState.TimedOut && !gate.TryConsumeReady(),
            "An OFF at the deadline incorrectly won over timeout.");
    }

    private static void ReadyBeforeDeadline()
    {
        TimeSpan last = TimeSpan.FromTicks(Seconds(120).Ticks - 1);
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), last - Seconds(10));
        Check(gate.Observe(Sample(0), last) == StartupWaitState.Ready, "A pre-deadline valid pair was rejected.");
    }

    private static void FluctuationsDoNotExtendDeadline()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(0));
        gate.Observe(Sample(1), Seconds(110));
        gate.Observe(Sample(0), Seconds(111));
        Check(gate.Observe(Sample(0), Seconds(120)) == StartupWaitState.TimedOut,
            "ON/OFF changes restarted the original timeout.");
    }

    private static void InvalidReadingsBlock()
    {
        Action<ChargeSample>[] changes = {
            delegate(ChargeSample s) { s.ReadSucceeded = false; },
            delegate(ChargeSample s) { s.Ac = AcState.Unknown; },
            delegate(ChargeSample s) { s.Ac = (AcState)99; },
            delegate(ChargeSample s) { s.BatteryPercent = -1; },
            delegate(ChargeSample s) { s.BatteryPercent = 101; },
            delegate(ChargeSample s) { s.BatteryPercent = 255; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = -1; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = 0; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = 80; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = 99; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = 101; },
            delegate(ChargeSample s) { s.BypassMode = -1; },
            delegate(ChargeSample s) { s.BypassMode = 2; },
            delegate(ChargeSample s) { s.BypassMode = 3; },
            delegate(ChargeSample s) { s.BypassMode = 11; },
            delegate(ChargeSample s) { s.BypassMode = 255; }
        };
        for (int i = -2; i < changes.Length; i++)
        {
            StartupWaitPolicy gate = Begun(0);
            gate.Observe(Sample(0), Seconds(0));
            ChargeSample invalid = i == -2 ? null : i == -1 ? new ChargeSample() : Sample(0);
            if (i >= 0) changes[i](invalid);
            Check(gate.Observe(invalid, Seconds(5)) == StartupWaitState.Blocked, "Invalid sample was accepted at case " + i);
            string reason = gate.Reason;
            gate.Observe(Sample(0), Seconds(15));
            gate.Observe(Sample(0), Seconds(25));
            Check(gate.State == StartupWaitState.Blocked && gate.StableOffCount == 0 && !gate.TryConsumeReady(),
                "Good readings revived a blocked session at case " + i);
            Check(!String.IsNullOrWhiteSpace(reason) && reason == gate.Reason, "Block reason was lost.");
        }
    }

    private static void DuplicateInvalidReadingBlocks()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(0));
        ChargeSample invalid = Sample(0); invalid.ReadSucceeded = false;
        Check(gate.Observe(invalid, Seconds(0)) == StartupWaitState.Blocked,
            "Timestamp deduplication concealed a failed read.");
    }

    private static void TimeRegressionBlocks()
    {
        StartupWaitPolicy gate = Begun(100);
        gate.Observe(Sample(0), Seconds(105));
        Check(gate.Observe(Sample(0), Seconds(104)) == StartupWaitState.Blocked, "Regressed time was accepted.");
        gate.Observe(Sample(0), Seconds(115));
        gate.Observe(Sample(0), Seconds(125));
        Check(gate.State == StartupWaitState.Blocked && !gate.TryConsumeReady(), "Time recovered without a new session.");
    }

    private static void NegativeTimeBlocks()
    {
        StartupWaitPolicy gate = Begun(-1);
        Check(gate.State == StartupWaitState.Blocked, "Negative Begin was accepted.");
        gate.Observe(Sample(0), Seconds(0));
        gate.Observe(Sample(0), Seconds(10));
        Check(!gate.TryConsumeReady(), "Invalid Begin could become ready.");
        gate.Begin(Seconds(0));
        Check(gate.Observe(Sample(0), TimeSpan.FromTicks(-1)) == StartupWaitState.Blocked,
            "Negative observation time was accepted.");
    }

    private static void KnownDisconnectedIsValid()
    {
        foreach (int battery in new int[] { 0, 100 })
        {
            StartupWaitPolicy gate = Begun(0);
            ChargeSample first = Sample(0); first.Ac = AcState.Disconnected; first.BatteryPercent = battery;
            ChargeSample second = Sample(0); second.Ac = AcState.Disconnected; second.BatteryPercent = battery;
            gate.Observe(first, Seconds(0));
            Check(gate.Observe(second, Seconds(10)) == StartupWaitState.Ready,
                "Known disconnected power or a valid battery endpoint was rejected.");
        }
    }

    private static void CancelKeepsReason()
    {
        StartupWaitPolicy gate = Begun(0);
        gate.Observe(Sample(0), Seconds(0));
        const string reason = "사용자가 자동 감시 중지를 눌러 로그인 대기를 취소했습니다.";
        gate.Cancel(reason);
        gate.Observe(Sample(0), Seconds(10));
        gate.Observe(Sample(0), Seconds(20));
        gate.Cancel("뒤늦은 종료 콜백");
        Check(gate.State == StartupWaitState.Cancelled && gate.StableOffCount == 0 && !gate.TryConsumeReady(),
            "A late callback revived a manually stopped session.");
        Check(gate.Reason == reason, "Cancellation explanation was overwritten.");
        StartupWaitPolicy blank = Begun(0); blank.Cancel(" ");
        Check(!String.IsNullOrWhiteSpace(blank.Reason), "Blank cancellation had no explanation.");
    }

    private static void CancelAfterReady()
    {
        StartupWaitPolicy gate = ReadyGate();
        gate.Cancel("준비 완료 후 수동 중지");
        gate.Observe(Sample(0), Seconds(20));
        Check(gate.State == StartupWaitState.Cancelled && !gate.TryConsumeReady(),
            "Ready permission survived cancellation.");
    }

    private static void ReadyConsumedOnce()
    {
        StartupWaitPolicy gate = ReadyGate();
        Check(gate.TryConsumeReady(), "The first ready permission was unavailable.");
        for (int i = 0; i < 4; i++)
        {
            gate.Observe(Sample(0), Seconds(20 + i * 10));
            Check(!gate.TryConsumeReady(), "Ready was consumed more than once.");
        }
        Check(gate.State == StartupWaitState.Ready && !gate.IsWaiting, "Ready unexpectedly restarted waiting.");
    }

    private static void TerminalFailuresStayTerminal()
    {
        StartupWaitPolicy[] cases = { Begun(0), Begun(0), Begun(0) };
        cases[0].Observe(Sample(1), Seconds(120));
        cases[1].Observe(null, Seconds(0));
        cases[2].Cancel("직접 중지");
        foreach (StartupWaitPolicy gate in cases)
        {
            StartupWaitState state = gate.State; string reason = gate.Reason;
            gate.Observe(Sample(0), Seconds(200));
            gate.Observe(Sample(0), Seconds(210));
            gate.Observe(Sample(0), Seconds(0));
            Check(gate.State == state && gate.Reason == reason && !gate.TryConsumeReady(),
                "A terminal failure was changed by subsequent observations.");
        }
    }

    private static void NewSessionResetsEvidence()
    {
        StartupWaitPolicy gate = ReadyGate();
        Check(gate.TryConsumeReady(), "Initial permission was missing.");
        gate.Begin(Seconds(100));
        Check(gate.IsWaiting && gate.StableOffCount == 0 && !gate.TryConsumeReady(), "New session retained old readiness.");
        gate.Observe(Sample(0), Seconds(100));
        Check(!gate.TryConsumeReady(), "New session reused old OFF evidence.");
        gate.Observe(Sample(0), Seconds(110));
        Check(gate.TryConsumeReady() && !gate.TryConsumeReady(), "New session did not get its own one-shot permission.");
        gate.Cancel("취소");
        gate.Begin(Seconds(200));
        gate.Observe(Sample(1), Seconds(200));
        Check(gate.IsWaiting && gate.StableOffCount == 0, "An explicitly new session could not follow cancellation.");
        gate.Observe(Sample(1), Seconds(320));
        Check(gate.State == StartupWaitState.TimedOut, "New session had the wrong deadline.");
        gate.Begin(Seconds(400));
        Check(gate.IsWaiting && gate.StableOffCount == 0, "Explicit Begin could not follow timeout.");
    }

    private static void NormalArmingStillRequired()
    {
        ChargeSample[] changed = { Sample(1), Sample(0) };
        changed[1].ReadSucceeded = false;
        foreach (ChargeSample fresh in changed)
        {
            StartupWaitPolicy gate = ReadyGate();
            ChargePolicy policy = new ChargePolicy();
            Check(policy.Status == PolicyStatus.Disarmed && !policy.OwnsBypass && !policy.HasPendingWrite,
                "Waiting itself armed or acquired the charge policy.");
            Check(gate.TryConsumeReady(), "Readiness setup failed.");
            string reason;
            Check(!policy.TryArm(fresh, out reason), "The gate bypassed a changed fresh arming read.");
            gate.Cancel("준비 후 새 상태 확인 실패: " + reason);
            gate.Observe(Sample(0), Seconds(20));
            Check(!gate.TryConsumeReady() && !policy.OwnsBypass && !policy.HasPendingWrite,
                "A failed final arm was retried or acquired an existing ON.");
        }
    }

    private static void StartupGatePreservesFullChargePolicy()
    {
        StartupWaitPolicy gate = Begun(0);
        ChargePolicy policy = new ChargePolicy();
        gate.Observe(Sample(1), Seconds(0));
        gate.Observe(Sample(0), Seconds(10));
        gate.Observe(Sample(0), Seconds(20));
        Check(gate.State == StartupWaitState.Ready && gate.TryConsumeReady() && !gate.TryConsumeReady(),
            "Stable startup OFF did not provide exactly one arming attempt.");

        ChargeSample freshOff = Sample(0);
        freshOff.TimestampUtc = SampleTime.AddSeconds(20);
        string reason;
        Check(policy.TryArm(freshOff, out reason), "A fresh valid OFF could not arm the normal policy.");
        Check(policy.Status == PolicyStatus.Monitoring && policy.FullSampleCount == 0 &&
            !policy.HasPendingWrite && !policy.OwnsBypass,
            "Startup samples or the arming read were counted as full-charge evidence.");

        for (int count = 1; count <= 3; count++)
        {
            ChargeSample freshFull = Sample(0);
            freshFull.TimestampUtc = SampleTime.AddSeconds(20 + 10 * count);
            PolicyDecision decision = policy.Observe(freshFull);
            Check(policy.FullSampleCount == count, "The normal full-charge sample count changed.");
            if (count < 3)
                Check(!decision.RequiresWrite && !policy.HasPendingWrite && !policy.OwnsBypass,
                    "ON was proposed before three new full-charge observations.");
            else
                Check(decision.RequiresWrite && decision.Action == BypassAction.TurnOn &&
                    decision.ExpectedMode == 0 && decision.DesiredMode == 1 &&
                    policy.HasPendingWrite && !policy.OwnsBypass,
                    "The third new full-charge observation did not produce only the expected 0->1 proposal.");
        }
    }
}

using System;
using Oxp3AutoBypass;

// Standalone C# 5 / .NET Framework 4 test runner; no external test framework.
// Compile this file with src/ChargePolicy.cs and run the resulting executable.
internal static class PolicyTests
{
    private static int passed;
    private static int failed;

    private sealed class FakeHardware
    {
        public bool ReadSucceeded = true;
        public AcState Ac = AcState.Connected;
        public int BatteryPercent = 100;
        public int BypassMode = 0;
        public int ChargeLimitPercent = 100;
        public DateTime Now = new DateTime(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);
        public int Writes;

        public ChargeSample Read()
        {
            return new ChargeSample(ReadSucceeded, Ac, BatteryPercent,
                BypassMode, ChargeLimitPercent, Now);
        }

        public void Advance(int seconds)
        {
            Now = Now.AddSeconds(seconds);
        }

        public void Apply(PolicyDecision decision)
        {
            Check(decision.RequiresWrite, "A no-op must never reach hardware.");
            Equal(decision.ExpectedMode, BypassMode, "Compare before write.");
            Check(decision.DesiredMode == 0 || decision.DesiredMode == 1,
                "Only modes 0 and 1 may be written.");
            BypassMode = decision.DesiredMode;
            Writes++;
        }
    }

    public static int Main()
    {
        AppLang.Index = 0; // Existing message assertions use Korean regardless of host locale.
        Run("three spaced full samples; no ownership before readback", ThreeFullSamples);
        Run("duplicate/fast polling cannot reach the full threshold", FastPolling);
        Run("99% resets an unfinished full-charge streak", FullStreakResets);
        Run("99%-96% hysteresis; 95% resumes charging", Hysteresis);
        Run("AC removal releases owned bypass; reconnection starts fresh", DisconnectReconnect);
        Run("unplugging during qualification resets its samples", DisconnectDuringQualification);
        Run("manual OFF pauses and is never fought", ManualOff);
        Run("manual ON is not adopted or cleaned up", ManualOn);
        Run("restart with existing bypass ON cannot arm", RestartWithExistingOn);
        Run("unknown/read-failed inputs pause without writes", InvalidObservations);
        Run("owned bypass survives a read failure for explicit Stop cleanup", FailureThenStop);
        Run("manual OFF then ON while paused relinquishes stale ownership", ManualChangesWhilePaused);
        Run("failed OFF retains ownership for explicit Stop retry", FailedOffThenStop);
        Run("failed ON never acquires ownership", FailedOn);
        Run("reported failed ON cannot claim a matching mode 1", FailedOnWithMatchingReadback);
        Run("failed ON readback never acquires ownership", FailedOnReadback);
        Run("partly invalid OFF readback still releases obsolete ownership", PartlyInvalidOffReadback);
        Run("mismatched OFF readback retains existing ownership", MismatchedOffReadback);
        Run("stale completion cannot acknowledge another command", StaleCompletion);
        Run("Stop cleans up only still-owned mode 1", StopOwnership);
        Run("Suspend releases owned bypass and requires explicit re-arm", SuspendResume);
        Run("firmware-cleared mode 0 needs no cleanup", FirmwareAlreadyCleared);
        Run("unsupported mode relinquishes ownership without writes", UnsupportedMode);
        Run("changed charge limit pauses; Stop preserves the changed limit", ChargeLimitChanged);
        Run("initial charge limit must be 100%", InitialChargeLimit);
        Run("backwards sample time pauses; a user may re-arm with fresh time", BackwardsTime);
        Run("a pending command is never re-issued or silently discarded", PendingCommand);
        Run("invalid cleanup observation cannot trigger a write", InvalidCleanup);

        Console.WriteLine("Policy tests: " + passed + " passed, " + failed + " failed.");
        int additional = ProfileTests.Run() + TransportTests.Run() + Type1ProtocolTests.Run() +
            StartupWaitTests.Run() + StatusTextTests.Run() + ConsoleAndUpdateTests.Run();
        return failed + additional == 0 ? 0 : 1;
    }

    private static void Run(string name, Action test)
    {
        try
        {
            test();
            passed++;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception ex)
        {
            failed++;
            Console.WriteLine("FAIL " + name + ": " + ex.Message);
        }
    }

    private static ChargePolicy Armed(FakeHardware hardware)
    {
        ChargePolicy policy = new ChargePolicy();
        policy.SetTarget(100); // legacy custom target
        string reason;
        Check(policy.TryArm(hardware.Read(), out reason), "Arm failed: " + reason);
        return policy;
    }

    private static PolicyDecision Qualify(ChargePolicy policy, FakeHardware hardware)
    {
        hardware.BatteryPercent = 100;
        NoWrite(policy.Observe(hardware.Read()));
        hardware.Advance(10);
        NoWrite(policy.Observe(hardware.Read()));
        hardware.Advance(10);
        PolicyDecision decision = policy.Observe(hardware.Read());
        Equal(BypassAction.TurnOn, decision.Action, "Third qualified sample must propose ON.");
        return decision;
    }

    private static void Commit(ChargePolicy policy, FakeHardware hardware, PolicyDecision decision)
    {
        hardware.Apply(decision);
        string reason;
        Check(policy.CompleteWrite(decision, true, hardware.Read(), out reason),
            "Write/readback failed: " + reason);
    }

    private static ChargePolicy Owning(FakeHardware hardware)
    {
        ChargePolicy policy = Armed(hardware);
        Commit(policy, hardware, Qualify(policy, hardware));
        Check(policy.OwnsBypass, "Confirmed ON should be owned.");
        return policy;
    }

    private static void ThreeFullSamples()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        Equal(0, p.FullSampleCount, "Arming does not count as an observation.");
        PolicyDecision d = Qualify(p, h);
        Check(!p.OwnsBypass, "A proposal is not ownership.");
        Check(p.HasPendingWrite, "The proposal must await a result.");
        Equal(0, h.Writes, "The engine never writes hardware.");
        Equal(0, d.ExpectedMode, "ON comparison value.");
        Equal(1, d.DesiredMode, "Awake-only ON mode.");
        Commit(p, h, d);
        Check(p.OwnsBypass && !p.HasPendingWrite, "Verified result must acquire ownership.");
    }

    private static void FastPolling()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        NoWrite(p.Observe(h.Read()));
        for (int i = 0; i < 20; i++) NoWrite(p.Observe(h.Read()));
        Equal(1, p.FullSampleCount, "Duplicate timestamps must not count.");
        h.Advance(9);
        NoWrite(p.Observe(h.Read()));
        Equal(1, p.FullSampleCount, "Nine seconds is too soon.");
        h.Advance(1);
        NoWrite(p.Observe(h.Read()));
        Equal(2, p.FullSampleCount, "Ten seconds qualifies.");
        h.Advance(10);
        Equal(BypassAction.TurnOn, p.Observe(h.Read()).Action, "Third spaced sample.");
    }

    private static void FullStreakResets()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        NoWrite(p.Observe(h.Read()));
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        h.BatteryPercent = 99;
        h.Advance(1);
        NoWrite(p.Observe(h.Read()));
        Equal(0, p.FullSampleCount, "A 99% observation must reset the streak, even early.");
        h.Advance(1);
        PolicyDecision d = Qualify(p, h);
        Equal(BypassAction.TurnOn, d.Action, "A new complete streak can enable bypass.");
    }

    private static void Hysteresis()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        int[] levels = new int[] { 99, 100, 99, 98, 97, 96, 99, 96 };
        foreach (int level in levels)
        {
            h.BatteryPercent = level;
            h.Advance(10);
            NoWrite(p.Observe(h.Read()));
            Check(p.OwnsBypass, "Bypass must remain owned above 95%.");
        }
        h.BatteryPercent = 95;
        h.Advance(10);
        PolicyDecision off = p.Observe(h.Read());
        Equal(BypassAction.TurnOff, off.Action, "95% starts recharging.");
        Check(p.OwnsBypass, "An OFF proposal alone must not lose ownership.");
        Commit(p, h, off);
        Check(!p.OwnsBypass, "Verified OFF ends ownership.");
        h.BatteryPercent = 96;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        Equal(0, p.FullSampleCount, "Charging must continue toward 100%.");
    }

    private static void DisconnectReconnect()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.Ac = AcState.Disconnected;
        h.Advance(1);
        PolicyDecision off = p.Observe(h.Read());
        Equal(BypassAction.TurnOff, off.Action, "Unplugging releases owned bypass.");
        Commit(p, h, off);
        h.Ac = AcState.Connected;
        h.Advance(1);
        Commit(p, h, Qualify(p, h));
        Equal(3, h.Writes, "Exactly ON, OFF, ON across a reconnection.");
    }

    private static void DisconnectDuringQualification()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        NoWrite(p.Observe(h.Read()));
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        h.Ac = AcState.Disconnected;
        h.Advance(1);
        NoWrite(p.Observe(h.Read()));
        Equal(0, p.FullSampleCount, "Connection boundary resets qualification.");
        h.Ac = AcState.Connected;
        h.Advance(1);
        Qualify(p, h);
    }

    private static void ManualOff()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.BypassMode = 0;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        Equal(PolicyStatus.Paused, p.Status, "Manual OFF pauses automation.");
        Check(!p.OwnsBypass, "Manual OFF ends our ownership.");
        h.Advance(60);
        NoWrite(p.Observe(h.Read()));
        NoWrite(p.Stop(h.Read()));
        Equal(1, h.Writes, "Manual changes must not be fought.");
    }

    private static void ManualOn()
    {
        FakeHardware h = new FakeHardware();
        h.BatteryPercent = 60;
        ChargePolicy p = Armed(h);
        h.BypassMode = 1;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        Equal(PolicyStatus.Paused, p.Status, "External ON pauses.");
        Check(!p.OwnsBypass, "External ON cannot become ours.");
        NoWrite(p.Stop(h.Read()));
        Equal(1, h.BypassMode, "Stop must preserve external ON.");
    }

    private static void RestartWithExistingOn()
    {
        FakeHardware h = new FakeHardware();
        h.BypassMode = 1;
        ChargePolicy p = new ChargePolicy();
        p.SetTarget(100);
        string reason;
        Check(!p.TryArm(h.Read(), out reason), "Existing ON must reject arming.");
        Check(!p.OwnsBypass, "Process restart does not inherit ownership.");
        NoWrite(p.Stop(h.Read()));
    }

    private static void InvalidObservations()
    {
        for (int kind = 0; kind < 5; kind++)
        {
            FakeHardware h = new FakeHardware();
            ChargePolicy p = Armed(h);
            if (kind == 0) h.ReadSucceeded = false;
            if (kind == 1) h.Ac = AcState.Unknown;
            if (kind == 2) h.BatteryPercent = 255;
            if (kind == 3) h.BatteryPercent = -1;
            if (kind == 4) h.ChargeLimitPercent = 255;
            h.Advance(10);
            NoWrite(p.Observe(h.Read()));
            Equal(PolicyStatus.Paused, p.Status, "Invalid observation must pause.");
            Equal(0, h.Writes, "No write is allowed after invalid input.");
        }
    }

    private static void FailureThenStop()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.ReadSucceeded = false;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        Check(p.OwnsBypass, "Read failure must retain previously verified ownership.");
        Equal(PolicyStatus.Paused, p.Status, "Read failure pauses.");
        h.ReadSucceeded = true;
        h.Advance(1);
        PolicyDecision off = p.Stop(h.Read());
        Equal(BypassAction.TurnOff, off.Action, "Explicit Stop may clean up known mode 1.");
        Commit(p, h, off);
        Equal(PolicyStatus.Stopped, p.Status, "Successful cleanup remains stopped.");
        Check(!p.OwnsBypass, "Cleanup must release ownership.");
    }

    private static void FailedOffThenStop()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.BatteryPercent = 95;
        h.Advance(10);
        PolicyDecision off = p.Observe(h.Read());
        string reason;
        Check(!p.CompleteWrite(off, false, h.Read(), out reason), "Failed OFF must report failure.");
        Check(p.OwnsBypass, "Failed OFF with mode 1 must retain ownership.");
        Equal(PolicyStatus.Paused, p.Status, "Failure pauses automatic retries.");
        NoWrite(p.Observe(h.Read()));
        Commit(p, h, p.Stop(h.Read()));
        Check(!p.OwnsBypass, "Explicit Stop retry succeeds.");
    }

    private static void ManualChangesWhilePaused()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.ReadSucceeded = false;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        Check(p.OwnsBypass, "Temporary read failure preserves verified ownership.");

        h.ReadSucceeded = true;
        h.BypassMode = 0;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        Check(!p.OwnsBypass, "Observed manual OFF must relinquish ownership even while paused.");
        Equal(PolicyStatus.Paused, p.Status, "Passive observation must not resume automation.");

        h.BypassMode = 1;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        NoWrite(p.Stop(h.Read()));
        Equal(1, h.Writes, "Stop must not turn off the later, externally enabled ON.");
        Equal(1, h.BypassMode, "External ON must be preserved.");
    }

    private static void FailedOn()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        PolicyDecision on = Qualify(p, h);
        string reason;
        Check(!p.CompleteWrite(on, false, h.Read(), out reason), "Failed ON must report failure.");
        Check(!p.OwnsBypass, "Failed ON must never own mode 1.");
        Equal(PolicyStatus.Paused, p.Status, "No automatic retry after a failed write.");
    }

    private static void FailedOnReadback()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        PolicyDecision on = Qualify(p, h);
        h.Apply(on);
        h.ReadSucceeded = false;
        string reason;
        Check(!p.CompleteWrite(on, true, h.Read(), out reason), "Unreadable ON is not verified.");
        Check(!p.OwnsBypass, "An unverified write does not grant ownership.");
        h.ReadSucceeded = true;
        NoWrite(p.Stop(h.Read()));
        Equal(1, h.BypassMode, "Unknown-origin ON needs user review, not blind cleanup.");
    }

    private static void FailedOnWithMatchingReadback()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        PolicyDecision on = Qualify(p, h);
        h.Apply(on);
        string reason;
        Check(!p.CompleteWrite(on, false, h.Read(), out reason), "A reported failed write must fail verification.");
        Check(!p.OwnsBypass, "Matching ON alone is insufficient to claim ownership.");
        NoWrite(p.Stop(h.Read()));
        Equal(1, h.BypassMode, "Stop cannot clean up an unconfirmed ON.");
    }

    private static void PartlyInvalidOffReadback()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.BatteryPercent = 95;
        h.Advance(10);
        PolicyDecision off = p.Observe(h.Read());
        h.Apply(off);
        h.Ac = AcState.Unknown;
        string reason;
        Check(!p.CompleteWrite(off, true, h.Read(), out reason), "Unknown AC still fails the complete transaction.");
        Equal(PolicyStatus.Paused, p.Status, "Partial semantic failure pauses automation.");
        Check(!p.OwnsBypass, "A successful fresh EC read of OFF ends obsolete ownership.");

        h.Ac = AcState.Connected;
        h.BypassMode = 1;
        h.Advance(10);
        NoWrite(p.Stop(h.Read()));
        Equal(1, h.BypassMode, "A subsequent external ON must not be treated as ours.");
    }

    private static void MismatchedOffReadback()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.BatteryPercent = 94;
        h.Advance(10);
        PolicyDecision off = p.Observe(h.Read());
        string reason;
        Check(!p.CompleteWrite(off, true, h.Read(), out reason), "Still-ON readback must fail.");
        Check(p.OwnsBypass, "Existing owned ON remains available for cleanup.");
        Commit(p, h, p.Stop(h.Read()));
    }

    private static void StaleCompletion()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        PolicyDecision on = Qualify(p, h);
        Commit(p, h, on);
        h.BatteryPercent = 95;
        h.Advance(10);
        PolicyDecision off = p.Observe(h.Read());
        string reason;
        Check(!p.CompleteWrite(on, true, h.Read(), out reason), "Old completion must be rejected.");
        Check(p.HasPendingWrite && p.OwnsBypass, "The actual pending OFF must remain intact.");
        Check(off.Id > on.Id, "Command IDs must increase.");
        Commit(p, h, off);
    }

    private static void StopOwnership()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        PolicyDecision off = p.Stop(h.Read());
        Equal(BypassAction.TurnOff, off.Action, "Stop proposes release of owned ON.");
        Equal(PolicyStatus.Stopped, p.Status, "No more automatic observations after Stop.");
        Commit(p, h, off);
        NoWrite(p.Observe(h.Read()));
        NoWrite(p.Stop(h.Read()));
        Equal(2, h.Writes, "Repeated Stop must be idempotent.");
    }

    private static void SuspendResume()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        Commit(p, h, p.Suspend(h.Read()));
        Equal(PolicyStatus.Suspended, p.Status, "Suspend status is preserved after cleanup.");
        h.Advance(3600);
        NoWrite(p.Observe(h.Read()));
        string reason;
        Check(p.TryArm(h.Read(), out reason), "Explicit resume with mode 0 may arm.");
        Qualify(p, h);
    }

    private static void FirmwareAlreadyCleared()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.BypassMode = 0;
        h.Advance(10);
        NoWrite(p.Suspend(h.Read()));
        Check(!p.OwnsBypass, "Firmware OFF must clear local ownership without a write.");
        string reason;
        Check(p.TryArm(h.Read(), out reason), "A fresh mode-0 observation allows resuming.");
    }

    private static void UnsupportedMode()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.BypassMode = 3;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        Equal(PolicyStatus.Paused, p.Status, "Mode 3 must pause.");
        Check(!p.OwnsBypass, "A different mode is not ours.");
        NoWrite(p.Stop(h.Read()));
        Equal(3, h.BypassMode, "Do not overwrite external persistent bypass.");
    }

    private static void ChargeLimitChanged()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.ChargeLimitPercent = 80;
        h.Advance(10);
        NoWrite(p.Observe(h.Read()));
        Equal(PolicyStatus.Paused, p.Status, "A changed charge limit pauses.");
        Check(p.OwnsBypass, "The known mode 1 still belongs to us.");
        Commit(p, h, p.Stop(h.Read()));
        Equal(80, h.ChargeLimitPercent, "Cleanup must not restore or overwrite another charge limit.");
    }

    private static void InitialChargeLimit()
    {
        FakeHardware h = new FakeHardware();
        h.ChargeLimitPercent = 80;
        ChargePolicy p = new ChargePolicy();
        p.SetTarget(100);
        string reason;
        Check(!p.TryArm(h.Read(), out reason), "Cannot arm with a cap below 100%.");
        NoWrite(p.Observe(h.Read()));
        Equal(0, h.Writes, "Arming never edits the charge limit.");
        h.ChargeLimitPercent = 100;
        h.Ac = AcState.Disconnected;
        Check(p.TryArm(h.Read(), out reason), "Arming unplugged is permitted.");
        NoWrite(p.Observe(h.Read()));
    }

    private static void BackwardsTime()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        NoWrite(p.Observe(h.Read()));
        h.Advance(-1);
        NoWrite(p.Observe(h.Read()));
        Equal(PolicyStatus.Paused, p.Status, "Backwards clock cannot qualify samples.");
        string reason;
        Check(p.TryArm(h.Read(), out reason), "Explicit user arming may establish a new time baseline.");
        Qualify(p, h);
    }

    private static void PendingCommand()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Armed(h);
        PolicyDecision on = Qualify(p, h);
        NoWrite(p.Observe(h.Read()));
        NoWrite(p.Stop(h.Read()));
        NoWrite(p.Suspend(h.Read()));
        string reason;
        Check(!p.TryArm(h.Read(), out reason), "Pending command must block re-arm.");
        Check(p.HasPendingWrite, "The pending result must not be lost.");
        Commit(p, h, on);
        Commit(p, h, p.Stop(h.Read()));
    }

    private static void InvalidCleanup()
    {
        FakeHardware h = new FakeHardware();
        ChargePolicy p = Owning(h);
        h.Ac = AcState.Unknown;
        h.Advance(10);
        NoWrite(p.Stop(h.Read()));
        Equal(PolicyStatus.Paused, p.Status, "Unverifiable cleanup must pause without writing.");
        Check(p.OwnsBypass, "Known ownership remains for a later explicit cleanup.");
        h.Ac = AcState.Connected;
        Commit(p, h, p.Stop(h.Read()));
    }

    private static void NoWrite(PolicyDecision decision)
    {
        Check(!decision.RequiresWrite, "Unexpected write: " + decision.Reason);
        Equal(BypassAction.None, decision.Action, "No-op action mismatch.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Equal<T>(T expected, T actual, string message)
    {
        if (!Object.Equals(expected, actual))
            throw new InvalidOperationException(message + " Expected " + expected + ", got " + actual + ".");
    }
}

using System;
using Oxp3AutoBypass;

internal static class TargetRegression
{
    private static void Require(bool condition)
    {
        if (!condition) throw new Exception("Charge threshold regression.");
    }

    private static void TestSleep()
    {
        string reason;
        var p = new ChargePolicy();
        var s = new ChargeSample(true, AcState.Connected, 95, 0, 100, DateTime.UtcNow);
        Require(!p.TryArm(s, out reason));
        s.ChargeLimitPercent = 95;
        Require(p.TryArm(s, out reason));
        Require(!p.Observe(s).RequiresWrite);
        p.BeginPowerTransition();
        Require(!p.Observe(s).RequiresWrite && p.FullSampleCount == 0);
        Require(!p.Suspend(s).RequiresWrite);
        s.TimestampUtc = s.TimestampUtc.AddHours(1);
        Require(!p.Observe(s).RequiresWrite && p.FullSampleCount == 0);
        Require(p.TryArm(s, out reason));
        for (int i = 0; i < 2; i++)
        {
            s.TimestampUtc = s.TimestampUtc.AddSeconds(10);
            Require(!p.Observe(s).RequiresWrite);
        }
        s.TimestampUtc = s.TimestampUtc.AddSeconds(10);
        var on = p.Observe(s);
        Require(on.Action == BypassAction.TurnOn);
        s.ChargeLimitPercent = 100;
        bool rejected = false;
        try { ChargeWriteRules.Require(on, s); }
        catch (InvalidOperationException) { rejected = true; }
        Require(rejected);
        s.ChargeLimitPercent = 95;
        ChargeWriteRules.Require(on, s);
        s.BypassMode = 1;
        Require(p.CompleteWrite(on, true, s, out reason));
        var off = p.Suspend(s);
        Require(off.Action == BypassAction.TurnOff);
        ChargeWriteRules.Require(off, s);
        s.BypassMode = 0;
        Require(p.CompleteWrite(off, true, s, out reason));
        s.ChargeLimitPercent = 100;
        Require(!p.TryArm(s, out reason));
        s.ChargeLimitPercent = 95;
        s.Ac = AcState.Disconnected;
        Require(p.TryArm(s, out reason) && !p.Observe(s).RequiresWrite);
        s.Ac = AcState.Connected;
        Require(!p.Observe(s).RequiresWrite && p.FullSampleCount == 1);
    }

    internal static int Main()
    {
        Require(ChargePolicy.LoadTarget(100, false) == 95);
        Require(ChargePolicy.LoadTarget(100, true) == 100);
        Require(ChargePolicy.LoadTarget(80, false) == 80);
        TestSleep();
        foreach (int target in new[] { 50, 80, 95, 100 })
        {
            var policy = new ChargePolicy();
            Require(policy.TargetPercent == 95);
            policy.SetTarget(target);
            var sample = new ChargeSample(true, AcState.Connected, target - 1, 0, target == 95 ? 95 : 100, DateTime.UtcNow);
            string reason;
            Require(policy.TryArm(sample, out reason));
            Require(!policy.Observe(sample).RequiresWrite);
            sample.BatteryPercent = target;
            for (int i = 0; i < 2; i++)
            {
                sample.TimestampUtc = sample.TimestampUtc.AddSeconds(10);
                Require(!policy.Observe(sample).RequiresWrite);
            }
            policy.SetTarget(target == 100 ? 99 : target + 1);
            Require(policy.FullSampleCount == 0);
            policy.SetTarget(target);
            sample.BatteryPercent = Math.Min(100, target + 2);
            for (int i = 0; i < 2; i++)
            {
                sample.TimestampUtc = sample.TimestampUtc.AddSeconds(10);
                Require(!policy.Observe(sample).RequiresWrite);
            }
            sample.TimestampUtc = sample.TimestampUtc.AddSeconds(10);
            var on = policy.Observe(sample);
            Require(on.Action == BypassAction.TurnOn);
            sample.BatteryPercent = target - 1;
            bool blocked = false;
            try { ChargeWriteRules.Require(on, sample); }
            catch (InvalidOperationException) { blocked = true; }
            Require(blocked);
            sample.BatteryPercent = target;
            ChargeWriteRules.Require(on, sample);
            sample.BypassMode = 1;
            Require(policy.CompleteWrite(on, true, sample, out reason));
            sample.BatteryPercent = target - 4;
            Require(!policy.Observe(sample).RequiresWrite);
            sample.BatteryPercent = target - 5;
            Require(policy.Observe(sample).Action == BypassAction.TurnOff);
        }
        Console.WriteLine("Charge threshold checks passed at 50%, 80%, 95%, 100% including resume.");
        return 0;
    }
}

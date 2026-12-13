using System;
using Oxp3AutoBypass;

internal static class TargetRegression
{
    private static void Require(bool condition)
    {
        if (!condition) throw new Exception("Charge threshold regression.");
    }

    internal static int Main()
    {
        foreach (int target in new[] { 50, 80, 100 })
        {
            var policy = new ChargePolicy();
            Require(policy.TargetPercent == 100);
            policy.SetTarget(target);
            var sample = new ChargeSample(true, AcState.Connected, target - 1, 0, 100, DateTime.UtcNow);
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
        Console.WriteLine("Charge threshold checks passed at 50%, 80%, 100%.");
        return 0;
    }
}

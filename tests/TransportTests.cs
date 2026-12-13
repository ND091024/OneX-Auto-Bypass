using System;
using System.Collections.Generic;
using Oxp3AutoBypass;

// In-memory transport tests. No Windows API, device access, or third-party test framework.
internal static class TransportTests
{
    private static readonly DateTime Now = new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc);
    private static int passed;
    private static int failed;

    private sealed class FakeBackend : IChargeTransport
    {
        public byte Mode;
        public byte Limit = 100;
        public int Battery = 100;
        public AcState Ac = AcState.Connected;
        public bool ReadSucceeded = true;
        public bool ThrowBeforeWrite;
        public bool ThrowAfterWrite;
        public bool IgnoreWrite;
        public int Reads;
        public int Writes;
        public int Allows;
        public Func<int, HardwareReading> ReadOverride;
        public readonly List<string> Events = new List<string>();
        public readonly List<byte> WrittenValues = new List<byte>();

        public DeviceProfile Profile { get { return DeviceProfiles.Resolve("ONE-NETBOOK", "ONEXPLAYER 3", 1); } }
        public string Description { get { return "in-memory charge transport"; } }
        public byte ReadChargeLimit() { return Limit; }
        public byte ReadBypass() { return Mode; }
        public void Dispose() { }

        public void WriteBypass(byte mode)
        {
            // Count every attempted write, including attempts that fail. Do not
            // filter invalid modes here: that would conceal a helper defect.
            Writes++;
            WrittenValues.Add(mode);
            Events.Add("write:" + mode);
            if (ThrowBeforeWrite) throw new InvalidOperationException("write rejected before apply");
            if (!IgnoreWrite) Mode = mode;
            if (ThrowAfterWrite) throw new InvalidOperationException("write failed after possible apply");
        }

        public HardwareReading Snapshot()
        {
            return new HardwareReading
            {
                Sample = new ChargeSample(ReadSucceeded, Ac, Battery, ReadBypass(), ReadChargeLimit(), Now.AddSeconds(Reads)),
                Error = ReadSucceeded ? "" : "incomplete fake sensor read"
            };
        }

        public HardwareReading Read()
        {
            Reads++;
            Events.Add("read");
            return ReadOverride == null ? Snapshot() : ReadOverride(Reads);
        }

        public bool Allow()
        {
            Allows++;
            Events.Add("allow");
            return true;
        }
    }

    public static int Run()
    {
        passed = 0;
        failed = 0;
        Test("ON has a fresh pre-read, final allow check, one write and fresh readback", SuccessfulOn);
        Test("invalid/no-op transitions never reach the write delegate", InvalidTransitions);
        Test("unknown, failed and stale pre-write states prevent writes", InvalidPreRead);
        Test("ON loses permission when AC/full-charge/charge-cap changes", OnConditionsChanged);
        Test("a false allow callback cancels ON without writing", OnCanceled);
        Test("missing allow callback cannot authorize ON", OnWithoutCallback);
        Test("throwing allow callback prevents the write", OnCallbackThrows);
        Test("a rejected write is not retried", WriteThrowsBeforeApply);
        Test("a write exception stays failed even if readback matches", WriteThrowsAfterApply);
        Test("a partial readback cannot be rescued by a later diagnostic read", PartialReadback);
        Test("acknowledged write without a matching state is not accepted", WrongReadback);
        Test("a readback exception does not cause a second write", ReadbackThrows);
        Test("semantically incomplete readback cannot claim success", InvalidReadbackFields);
        Test("OFF is allowed after AC disconnection without an ON callback", OffDisconnected);
        Test("OFF preserves a changed 80 percent charge cap", OffChangedChargeCap);
        Test("pre-read exception prevents writes but returns a fresh diagnostic read", PreReadThrows);
        Test("null readings or samples cannot fabricate valid readback", NullReadings);
        Test("missing delegates fail without any write attempt", MissingDelegates);
        Test("a failed diagnostic read returns explicit unknown state", DiagnosticReadFails);
        Test("WMI packing uses only the approved banked charge addresses", WireAddresses);
        Test("WMI bypass requests reject every mode except zero and one", WireModes);
        Test("WMI read replies parse the required status and value fields", WireReadReplies);
        Test("WMI read replies reject malformed fields and unsuccessful status", WireReadFailures);
        Test("WMI write status must be a valid zero byte", WireWriteReplies);
        Console.WriteLine("Transport tests: " + passed + " passed, " + failed + " failed.");
        return failed;
    }

    private static void Test(string name, Action test)
    {
        try { test(); passed++; Console.WriteLine("TRANSPORT PASS " + name); }
        catch (Exception ex) { failed++; Console.WriteLine("TRANSPORT FAIL " + name + ": " + ex.Message); }
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static void MustThrow(Action action, string message)
    {
        bool threw = false;
        try { action(); }
        catch (Exception) { threw = true; }
        Check(threw, message);
    }

    private static PolicyDecision Decision(int expected, int desired)
    {
        return new PolicyDecision(1, desired == 1 ? BypassAction.TurnOn : BypassAction.TurnOff,
            expected, desired, "test proposal", Now);
    }

    private static bool Apply(FakeBackend fake, PolicyDecision decision,
        Func<bool> allow, out HardwareReading readback, out string error)
    {
        return ChargeTransition.Apply(decision, allow, fake.Read, fake.WriteBypass, out readback, out error);
    }

    private static void CheckFailure(bool accepted, FakeBackend fake, int writes, HardwareReading result, string error)
    {
        Check(!accepted, "A failed operation was accepted.");
        Check(fake.Writes == writes, "Unexpected number of write attempts: " + fake.Writes);
        Check(result != null && result.Sample != null, "Caller received a null diagnostic state.");
        Check(!String.IsNullOrWhiteSpace(error), "Failure did not explain its cause.");
    }

    private static void SuccessfulOn()
    {
        FakeBackend fake = new FakeBackend();
        HardwareReading result; string error;
        bool accepted = Apply(fake, Decision(0, 1), fake.Allow, out result, out error);
        Check(accepted && String.IsNullOrEmpty(error), "Valid ON was rejected.");
        Check(fake.Writes == 1 && fake.Reads == 2 && fake.Allows == 1, "Incorrect I/O counts.");
        Check(String.Join(",", fake.Events.ToArray()) == "read,allow,write:1,read",
            "ON authorization was not immediately before the single write.");
        Check(result.Sample.ReadSucceeded && result.Sample.BypassMode == 1, "Missing ON readback.");
        Check(fake.Limit == 100, "The helper changed the charge cap.");
    }

    private static void InvalidTransitions()
    {
        PolicyDecision[] invalid = { null,
            new PolicyDecision(0, BypassAction.None, 0, 1, "no action", Now),
            new PolicyDecision(1, BypassAction.TurnOff, 0, 1, "action disagrees with ON", Now),
            new PolicyDecision(1, BypassAction.TurnOn, 1, 0, "action disagrees with OFF", Now),
            new PolicyDecision(1, (BypassAction)99, 0, 1, "unknown action", Now),
            Decision(0, 0), Decision(1, 1), Decision(0, 3), Decision(3, 0),
            Decision(-1, 1), Decision(1, 255) };
        foreach (PolicyDecision decision in invalid)
        {
            FakeBackend fake = new FakeBackend();
            HardwareReading result; string error;
            CheckFailure(Apply(fake, decision, fake.Allow, out result, out error), fake, 0, result, error);
            Check(fake.Allows == 0, "An invalid transition reached the ON callback.");
        }
    }

    private static void InvalidPreRead()
    {
        Action<ChargeSample>[] changes = {
            delegate(ChargeSample s) { s.ReadSucceeded = false; },
            delegate(ChargeSample s) { s.Ac = AcState.Unknown; },
            delegate(ChargeSample s) { s.Ac = (AcState)99; },
            delegate(ChargeSample s) { s.BatteryPercent = -1; },
            delegate(ChargeSample s) { s.BatteryPercent = 255; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = -1; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = 101; },
            delegate(ChargeSample s) { s.BypassMode = 1; },
            delegate(ChargeSample s) { s.BypassMode = 3; }
        };
        foreach (Action<ChargeSample> change in changes)
        {
            FakeBackend fake = new FakeBackend();
            fake.ReadOverride = delegate(int count) { HardwareReading r = fake.Snapshot(); change(r.Sample); return r; };
            HardwareReading result; string error;
            CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 0, result, error);
            Check(fake.Allows == 0, "Unsafe pre-read reached the ON callback.");
        }
    }

    private static void OnConditionsChanged()
    {
        FakeBackend[] cases = { new FakeBackend { Ac = AcState.Disconnected },
            new FakeBackend { Battery = 99 }, new FakeBackend { Limit = 80 } };
        foreach (FakeBackend fake in cases)
        {
            HardwareReading result; string error;
            CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 0, result, error);
        }
    }

    private static void OnCanceled()
    {
        FakeBackend fake = new FakeBackend();
        HardwareReading result; string error;
        Func<bool> cancel = delegate { fake.Events.Add("cancel"); return false; };
        CheckFailure(Apply(fake, Decision(0, 1), cancel, out result, out error), fake, 0, result, error);
        Check(fake.Mode == 0 && fake.Reads == 2, "Cancellation did not leave a freshly read OFF state.");
    }

    private static void OnWithoutCallback()
    {
        FakeBackend fake = new FakeBackend(); HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), null, out result, out error), fake, 0, result, error);
    }

    private static void OnCallbackThrows()
    {
        FakeBackend fake = new FakeBackend(); HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), delegate { throw new InvalidOperationException("allow failed"); },
            out result, out error), fake, 0, result, error);
        Check(error.Contains("allow failed"), "Callback failure was lost.");
    }

    private static void WriteThrowsBeforeApply()
    {
        FakeBackend fake = new FakeBackend { ThrowBeforeWrite = true }; HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 1, result, error);
        Check(fake.Mode == 0 && fake.Reads == 2, "Rejected write was retried or not diagnosed.");
    }

    private static void WriteThrowsAfterApply()
    {
        FakeBackend fake = new FakeBackend { ThrowAfterWrite = true }; HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 1, result, error);
        Check(result.Sample.ReadSucceeded && result.Sample.BypassMode == 1,
            "Test did not model a failed write with matching fresh readback.");
        Check(error.Contains("write failed after possible apply"), "The original write exception was lost.");
    }

    private static void PartialReadback()
    {
        FakeBackend fake = new FakeBackend();
        fake.ReadOverride = delegate(int count)
        {
            HardwareReading r = fake.Snapshot();
            if (count == 2) { r.Sample.ReadSucceeded = false; r.Error = "partial readback"; }
            return r;
        };
        HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 1, result, error);
        Check(fake.Reads == 3 && result.Sample.ReadSucceeded && result.Sample.BypassMode == 1,
            "Failure did not return the fresh best-effort diagnostic state.");
    }

    private static void WrongReadback()
    {
        FakeBackend fake = new FakeBackend { IgnoreWrite = true }; HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 1, result, error);
        Check(result.Sample.BypassMode == 0 && fake.Reads == 3, "Mismatched state was concealed or write retried.");
    }

    private static void ReadbackThrows()
    {
        FakeBackend fake = new FakeBackend();
        fake.ReadOverride = delegate(int count)
        {
            if (count == 2) throw new InvalidOperationException("readback interrupted");
            return fake.Snapshot();
        };
        HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 1, result, error);
        Check(fake.Reads == 3 && error.Contains("readback interrupted"), "Readback failure lost its original cause.");
    }

    private static void InvalidReadbackFields()
    {
        Action<ChargeSample>[] changes = {
            delegate(ChargeSample s) { s.Ac = AcState.Unknown; },
            delegate(ChargeSample s) { s.BatteryPercent = 255; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = -1; },
            delegate(ChargeSample s) { s.ChargeLimitPercent = 101; }
        };
        foreach (Action<ChargeSample> change in changes)
        {
            FakeBackend fake = new FakeBackend();
            fake.ReadOverride = delegate(int count) { HardwareReading r = fake.Snapshot(); if (count == 2) change(r.Sample); return r; };
            HardwareReading result; string error;
            CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 1, result, error);
        }
    }

    private static void OffDisconnected()
    {
        FakeBackend fake = new FakeBackend { Mode = 1, Ac = AcState.Disconnected, Battery = 50 };
        HardwareReading result; string error;
        Check(Apply(fake, Decision(1, 0), null, out result, out error), "Disconnected OFF was blocked.");
        Check(fake.Writes == 1 && fake.WrittenValues[0] == 0 && fake.Allows == 0 && fake.Mode == 0,
            "OFF did not use exactly one zero write without ON authorization.");
    }

    private static void OffChangedChargeCap()
    {
        FakeBackend fake = new FakeBackend { Mode = 1, Limit = 80, Battery = 95 };
        HardwareReading result; string error;
        Check(Apply(fake, Decision(1, 0), delegate { throw new InvalidOperationException("OFF must not call allow"); },
            out result, out error), "OFF was blocked by the changed cap or the ON callback.");
        Check(fake.Limit == 80 && result.Sample.ChargeLimitPercent == 80 && fake.Mode == 0 && fake.Writes == 1,
            "OFF overwrote a charge cap or bypassed readback.");
    }

    private static void PreReadThrows()
    {
        FakeBackend fake = new FakeBackend();
        fake.ReadOverride = delegate(int count)
        {
            if (count == 1) throw new InvalidOperationException("pre-read failed");
            return fake.Snapshot();
        };
        HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 0, result, error);
        Check(fake.Reads == 2 && result.Sample.ReadSucceeded && error.Contains("pre-read failed"),
            "Fresh diagnostic read did not preserve pre-read failure.");
    }

    private static void NullReadings()
    {
        for (int variant = 0; variant < 2; variant++)
        {
            FakeBackend fake = new FakeBackend();
            bool nullWrapper = variant == 0;
            fake.ReadOverride = delegate(int count) { return nullWrapper ? null : new HardwareReading(); };
            HardwareReading result; string error;
            CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 0, result, error);
            Check(!result.Sample.ReadSucceeded && result.Sample.Ac == AcState.Unknown && result.Sample.BypassMode == -1,
                "Null data was replaced with a fabricated valid state.");
        }
    }

    private static void MissingDelegates()
    {
        FakeBackend fake = new FakeBackend(); HardwareReading result; string error;
        bool accepted = ChargeTransition.Apply(Decision(0, 1), fake.Allow, null, fake.WriteBypass, out result, out error);
        CheckFailure(accepted, fake, 0, result, error);
        Check(!result.Sample.ReadSucceeded, "Missing read delegate produced success-shaped readback.");
        accepted = ChargeTransition.Apply(Decision(0, 1), fake.Allow, fake.Read, null, out result, out error);
        CheckFailure(accepted, fake, 0, result, error);
        Check(fake.Allows == 0, "Missing writer reached the ON callback.");
    }

    private static void DiagnosticReadFails()
    {
        FakeBackend fake = new FakeBackend();
        fake.ReadOverride = delegate(int count) { throw new InvalidOperationException(count == 1 ? "first read failed" : "diagnostic failed"); };
        HardwareReading result; string error;
        CheckFailure(Apply(fake, Decision(0, 1), fake.Allow, out result, out error), fake, 0, result, error);
        Check(fake.Reads == 2 && !result.Sample.ReadSucceeded && result.Sample.BatteryPercent == 255,
            "Diagnostic failure fabricated a valid state or kept retrying.");
        Check(error.Contains("first read failed") && error.Contains("diagnostic failed"), "Failure causes were discarded.");
    }

    private static void WireAddresses()
    {
        Check(WmiChargeWire.ReadAddress(0x04A3) == 0x0000A304U, "Wrong charge-limit bank/offset order.");
        Check(WmiChargeWire.ReadAddress(0x04A4) == 0x0000A404U, "Wrong bypass bank/offset order.");
        foreach (ushort address in new ushort[] { 0x00A3, 0xA304, 0x04A5, 0x04E5, 0x04E6, 0xFFFF })
            MustThrow(delegate { WmiChargeWire.ReadAddress(address); }, "Unapproved WMI read address accepted.");
    }

    private static void WireModes()
    {
        Check(WmiChargeWire.BypassRequest(0) == 0x0000A404U, "Wrong OFF request.");
        Check(WmiChargeWire.BypassRequest(1) == 0x0001A404U, "Wrong awake-only ON request.");
        foreach (byte mode in new byte[] { 2, 3, 11, 255 })
            MustThrow(delegate { WmiChargeWire.BypassRequest(mode); }, "Unapproved bypass mode accepted.");
    }

    private static void WireReadReplies()
    {
        Check(WmiChargeWire.ReadReply("00,01,00,00,00,00,00,00") == 1, "Normal reply failed.");
        Check(WmiChargeWire.ReadReply(" 0x00 , 0X64 ") == 100, "Prefixed hex reply failed.");
        Check(WmiChargeWire.ReadReply("00,FF") == 255, "Transport did not preserve an unsigned raw byte.");
    }

    private static void WireReadFailures()
    {
        string[] invalid = { null, "", "00", "00,", "00,GG", "GG,01", "FF,01", "01,01",
            "100,01", "00,100", "00,-1", "00,0x", ",01" };
        foreach (string response in invalid)
            MustThrow(delegate { WmiChargeWire.ReadReply(response); }, "Malformed or failed read response accepted.");
    }

    private static void WireWriteReplies()
    {
        WmiChargeWire.RequireWriteSuccess("00,00,00,00,00,00,00,00");
        WmiChargeWire.RequireWriteSuccess(" 0x00 ");
        foreach (string response in new string[] { null, "", " ", "GG", "FF", "01,00", "100", "-1", "0x" })
            MustThrow(delegate { WmiChargeWire.RequireWriteSuccess(response); }, "Malformed or failed write status accepted.");
    }
}

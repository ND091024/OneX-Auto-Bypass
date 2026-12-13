using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Oxp3AutoBypass;

// Pure tests: no driver, WMI, OEM process, native port, or real mutex is opened.
// The application test runner calls Run and adds its returned failure count.
internal static class Type1ProtocolTests
{
    private static int passed, failed;

    public static int Run()
    {
        passed = 0;
        failed = 0;
        Test("charge limit read selects full bank 04 and offset E5", ReadLimit);
        Test("bypass read selects full bank 04 and offset E6", ReadBypass);
        Test("only bypass 04E6 receives ON and OFF values", WriteModes);
        Test("unsupported modes perform no locking or I/O", InvalidModes);
        Test("entry and address selection repeat for every transaction", RepeatedTransactions);
        Test("mutex timeout prevents every port call", Timeout);
        Test("abandoned mutex is released before rejecting every port call", Abandoned);
        Test("abandoned mutex release failure stays fatal without port I/O", AbandonedReleaseFailure);
        Test("failure at each read step stops I/O and releases the mutex", ReadFailures);
        Test("failure at each write step stops I/O and releases the mutex", WriteFailures);
        Test("a successful bus lease releases ownership exactly once", LeaseOnce);
        Test("missing lock lease prevents I/O", NullLease);
        Test("null protocol dependencies are rejected", Dependencies);
        Test("PawnIO requests use a 32-byte padded ASCII name and uint64 cells", WireRequest);
        Test("PawnIO requests reject other exports, slots, ports and values", WireRestrictions);
        Test("PawnIO byte replies require exactly one bounded uint64 cell", ByteReplies);
        Test("void replies require zero returned bytes", VoidReplies);
        Test("driver version is exactly four bytes containing 2.2.0", Versions);
        Test("IOCTL codes match the official PawnIO device ABI", Controls);
        Console.WriteLine("Type1 tests: " + passed + " passed, " + failed + " failed.");
        return failed;
    }

    private static void Test(string name, Action action)
    {
        try { action(); passed++; Console.WriteLine("TYPE1 PASS " + name); }
        catch (Exception ex) { failed++; Console.WriteLine("TYPE1 FAIL " + name + ": " + ex.Message); }
    }

    private static void Check(bool value, string message)
    {
        if (!value) throw new InvalidOperationException(message);
    }

    private static T Throws<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T ex) { return ex; }
        throw new InvalidOperationException("Expected " + typeof(T).Name);
    }

    private sealed class Setup
    {
        internal readonly List<string> Trace = new List<string>();
        internal readonly FakeMutex Mutex;
        internal readonly FakePorts Ports;
        internal readonly Type1Protocol Protocol;
        internal Setup()
        {
            Mutex = new FakeMutex(Trace);
            Ports = new FakePorts(Mutex, Trace);
            Protocol = new Type1Protocol(Ports, new Type1BusLock(Mutex));
        }
        internal string Log { get { return String.Join("|", Trace.ToArray()); } }
    }

    private sealed class FakeMutex : IType1MutexOps
    {
        private readonly List<string> trace;
        internal bool Owned, Timeout, Abandoned, ReleaseFailure;
        internal int WaitCalls, ReleaseCalls, LastTimeout;
        internal FakeMutex(List<string> trace) { this.trace = trace; }
        public bool Wait(int milliseconds)
        {
            WaitCalls++; LastTimeout = milliseconds; trace.Add("LOCK");
            Check(!Owned, "Overlapping lock ownership.");
            if (Timeout) return false;
            Owned = true;
            if (Abandoned) throw new AbandonedMutexException();
            return true;
        }
        public void Release()
        {
            ReleaseCalls++; trace.Add("UNLOCK");
            Check(Owned, "Release without lock ownership.");
            if (ReleaseFailure) throw new IOException("Injected release failure");
            Owned = false;
        }
    }

    private sealed class FakePorts : IType1PortIo
    {
        private readonly FakeMutex mutex;
        private readonly List<string> trace;
        internal int Calls, FailAt;
        internal byte Value = 100;
        internal readonly IOException Failure = new IOException("Injected port failure");
        internal FakePorts(FakeMutex mutex, List<string> trace) { this.mutex = mutex; this.trace = trace; }
        private void Record(string operation)
        {
            Check(mutex.Owned, "Port I/O escaped the complete-transaction mutex.");
            Calls++; trace.Add(operation);
            if (FailAt == Calls) throw Failure;
        }
        public void SelectSlotOne() { Record("S1"); }
        public byte ReadByte(ushort port)
        {
            Check(port == 0x4F, "Unexpected read port.");
            Record("R4F");
            return Value;
        }
        public void WriteByte(ushort port, byte value)
        {
            Check(port == 0x4E || port == 0x4F, "Unexpected write port.");
            Record("W" + port.ToString("X2") + "=" + value.ToString("X2"));
        }
    }

    private const string LimitSelection = "LOCK|S1|W4E=87|W4E=01|W4E=55|W4E=AA|" +
        "W4E=2E|W4F=11|W4E=2F|W4F=04|W4E=2E|W4F=10|W4E=2F|W4F=E5|W4E=2E|W4F=12|W4E=2F";
    private const string BypassSelection = "LOCK|S1|W4E=87|W4E=01|W4E=55|W4E=AA|" +
        "W4E=2E|W4F=11|W4E=2F|W4F=04|W4E=2E|W4F=10|W4E=2F|W4F=E6|W4E=2E|W4F=12|W4E=2F";

    private static void ReadLimit()
    {
        Setup s = new Setup();
        Check(s.Protocol.ReadChargeLimit() == 100, "Read value was changed.");
        Check(s.Log == LimitSelection + "|R4F|UNLOCK", "Incorrect 04E5 transaction: " + s.Log);
        Check(s.Mutex.ReleaseCalls == 1 && !s.Mutex.Owned, "Read retained the mutex.");
    }

    private static void ReadBypass()
    {
        Setup s = new Setup(); s.Ports.Value = 1;
        Check(s.Protocol.ReadBypass() == 1, "Read value was changed.");
        Check(s.Log == BypassSelection + "|R4F|UNLOCK", "Incorrect 04E6 transaction: " + s.Log);
    }

    private static void WriteModes()
    {
        foreach (byte value in new byte[] { 0, 1 })
        {
            Setup s = new Setup(); s.Protocol.WriteBypass(value);
            Check(s.Log == BypassSelection + "|W4F=" + value.ToString("X2") + "|UNLOCK",
                "Unexpected bypass write: " + s.Log);
            Check(s.Mutex.ReleaseCalls == 1 && !s.Mutex.Owned, "Write retained the mutex.");
        }
    }

    private static void InvalidModes()
    {
        for (int mode = 2; mode <= Byte.MaxValue; mode++)
        {
            Setup s = new Setup(); byte invalid = (byte)mode;
            Throws<ArgumentOutOfRangeException>(delegate { s.Protocol.WriteBypass(invalid); });
            Check(s.Ports.Calls == 0 && s.Mutex.WaitCalls == 0, "Rejected mode touched hardware.");
        }
    }

    private static void RepeatedTransactions()
    {
        Setup s = new Setup();
        s.Protocol.ReadChargeLimit(); s.Protocol.ReadBypass();
        Check(s.Log == LimitSelection + "|R4F|UNLOCK|" + BypassSelection + "|R4F|UNLOCK",
            "A later transaction reused a stale bank/config selection.");
        Check(s.Mutex.WaitCalls == 2 && s.Mutex.ReleaseCalls == 2, "Wrong transaction lock scope.");
    }

    private static void Timeout()
    {
        Setup s = new Setup(); s.Mutex.Timeout = true;
        Throws<TimeoutException>(delegate { s.Protocol.ReadBypass(); });
        Check(s.Mutex.LastTimeout == 750, "Unexpected mutex wait bound.");
        Check(s.Ports.Calls == 0 && s.Mutex.ReleaseCalls == 0 && !s.Mutex.Owned,
            "Timeout performed I/O or released an unowned mutex.");
    }

    private static void Abandoned()
    {
        Setup s = new Setup(); s.Mutex.Abandoned = true;
        IOException ex = Throws<IOException>(delegate { s.Protocol.WriteBypass(1); });
        Check(ex.InnerException is AbandonedMutexException, "Abandonment cause was lost.");
        Check(s.Ports.Calls == 0 && s.Mutex.ReleaseCalls == 1 && !s.Mutex.Owned,
            "Abandoned ownership was not released before aborting.");
    }

    private static void AbandonedReleaseFailure()
    {
        Setup s = new Setup(); s.Mutex.Abandoned = true; s.Mutex.ReleaseFailure = true;
        IOException ex = Throws<IOException>(delegate { s.Protocol.ReadBypass(); });
        Check(ex.InnerException is AggregateException, "Release and abandonment errors were not preserved.");
        Check(s.Ports.Calls == 0 && s.Mutex.ReleaseCalls == 1, "Release failure retried EC I/O.");
    }

    private static void ReadFailures() { FailureSteps(false); }
    private static void WriteFailures() { FailureSteps(true); }

    private static void FailureSteps(bool write)
    {
        // 1 slot selection + 4 entry writes + 11 address writes + 1 final I/O.
        for (int step = 1; step <= 17; step++)
        {
            Setup s = new Setup(); s.Ports.FailAt = step;
            IOException ex = Throws<IOException>(delegate
            {
                if (write) s.Protocol.WriteBypass(1); else s.Protocol.ReadBypass();
            });
            Check(Object.ReferenceEquals(ex, s.Ports.Failure), "Original port error was swallowed or replaced.");
            Check(s.Ports.Calls == step, "I/O continued after a failed step.");
            Check(s.Mutex.ReleaseCalls == 1 && !s.Mutex.Owned, "Failure retained the mutex.");
            Check(s.Trace[s.Trace.Count - 1] == "UNLOCK", "Unexpected cleanup port write.");
        }
    }

    private static void LeaseOnce()
    {
        FakeMutex m = new FakeMutex(new List<string>());
        IDisposable lease = new Type1BusLock(m).Acquire();
        Check(m.Owned && m.LastTimeout == 750, "Lease did not acquire ownership.");
        lease.Dispose(); lease.Dispose();
        Check(m.ReleaseCalls == 1 && !m.Owned, "Lease released ownership twice.");
    }

    private sealed class EmptyLock : IType1BusLock { public IDisposable Acquire() { return null; } }
    private static void NullLease()
    {
        Setup s = new Setup(); Type1Protocol p = new Type1Protocol(s.Ports, new EmptyLock());
        Throws<IOException>(delegate { p.ReadBypass(); });
        Throws<IOException>(delegate { p.WriteBypass(0); });
        Check(s.Ports.Calls == 0, "A missing lease allowed I/O.");
    }

    private static void Dependencies()
    {
        Setup s = new Setup();
        Throws<ArgumentNullException>(delegate { new Type1Protocol(null, new EmptyLock()); });
        Throws<ArgumentNullException>(delegate { new Type1Protocol(s.Ports, null); });
        Throws<ArgumentNullException>(delegate { new Type1BusLock(null); });
    }

    private static void CheckRequest(string name, ulong[] input, byte[] expectedCells)
    {
        byte[] request = Type1PawnWire.Request(name, input);
        Check(request.Length == 32 + expectedCells.Length * 8, "Wrong byte count.");
        byte[] ascii = Encoding.ASCII.GetBytes(name);
        for (int i = 0; i < 32; i++)
            Check(request[i] == (i < ascii.Length ? ascii[i] : 0), "Function name was not zero padded.");
        for (int i = 0; i < expectedCells.Length; i++)
        {
            Check(request[32 + i * 8] == expectedCells[i], "Input cell value changed.");
            for (int b = 1; b < 8; b++) Check(request[32 + i * 8 + b] == 0, "Cell was not a uint64.");
        }
    }

    private static void WireRequest()
    {
        CheckRequest("ioctl_select_slot", new ulong[] { 1 }, new byte[] { 1 });
        CheckRequest("ioctl_pio_inb", new ulong[] { 0x4F }, new byte[] { 0x4F });
        CheckRequest("ioctl_pio_outb", new ulong[] { 0x4E, 0xAA }, new byte[] { 0x4E, 0xAA });
    }

    private static void WireRestrictions()
    {
        foreach (string name in new string[] { null, "", "ioctl_find_bars", "ioctl_superio_outb", "ioctl_pio_inb\0" })
        {
            string n = name; Throws<ArgumentException>(delegate { Type1PawnWire.Request(n, 0x4F); });
        }
        Throws<ArgumentNullException>(delegate { Type1PawnWire.Request("ioctl_pio_inb", null); });
        Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_select_slot", 0); });
        Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_select_slot", 1, 0); });
        Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_pio_inb"); });
        Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_pio_inb", 0x4F, 0); });
        Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_pio_outb", 0x4F); });
        Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_pio_outb", 0x4F, 256); });
        Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_pio_outb", 0x4F, UInt64.MaxValue); });
        foreach (ulong port in new ulong[] { 0, 0x2E, 0x2F, 0x62, 0x66, 0x4E6, UInt64.MaxValue })
        {
            ulong p = port;
            Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_pio_inb", p); });
            Throws<ArgumentException>(delegate { Type1PawnWire.Request("ioctl_pio_outb", p, 1); });
        }
    }

    private static void ByteReplies()
    {
        foreach (byte value in new byte[] { 0, 1, 100, 255 })
        {
            byte[] valid = new byte[8]; valid[0] = value;
            Check(Type1PawnWire.ReadByteReply(valid, 8) == value, "Valid byte changed.");
        }
        foreach (uint count in new uint[] { 0, 1, 7, 9, 16, UInt32.MaxValue })
        {
            uint c = count; Throws<IOException>(delegate { Type1PawnWire.ReadByteReply(new byte[8], c); });
        }
        Throws<IOException>(delegate { Type1PawnWire.ReadByteReply(null, 8); });
        Throws<IOException>(delegate { Type1PawnWire.ReadByteReply(new byte[7], 8); });
        Throws<IOException>(delegate { Type1PawnWire.ReadByteReply(new byte[9], 8); });
        for (int i = 1; i < 8; i++)
        {
            byte[] tooLarge = new byte[8]; tooLarge[i] = 1;
            Throws<IOException>(delegate { Type1PawnWire.ReadByteReply(tooLarge, 8); });
        }
    }

    private static void VoidReplies()
    {
        Type1PawnWire.RequireNoOutput(0);
        foreach (uint n in new uint[] { 1, 4, 8, UInt32.MaxValue })
        {
            uint value = n; Throws<IOException>(delegate { Type1PawnWire.RequireNoOutput(value); });
        }
    }

    private static void Versions()
    {
        Type1PawnWire.RequireDriverVersion(new byte[] { 0, 2, 2, 0 }, 4);
        foreach (byte[] value in new byte[][] { new byte[] { 0, 0, 2, 0 },
            new byte[] { 0, 1, 2, 0 }, new byte[] { 1, 2, 2, 0 }, new byte[] { 0, 2, 2, 1 },
            new byte[0], new byte[8], null })
        {
            byte[] invalid = value;
            Throws<IOException>(delegate { Type1PawnWire.RequireDriverVersion(invalid, 4); });
        }
        foreach (uint n in new uint[] { 0, 3, 5, 8, UInt32.MaxValue })
        {
            uint value = n;
            Throws<IOException>(delegate { Type1PawnWire.RequireDriverVersion(new byte[] { 0, 2, 2, 0 }, value); });
        }
    }

    private static void Controls()
    {
        Check(Type1PawnWire.LoadControl == 0xA1B22084, "Wrong load IOCTL.");
        Check(Type1PawnWire.ExecuteControl == 0xA1B22104, "Wrong execution IOCTL.");
        Check(Type1PawnWire.VersionControl == 0xA1B22184, "Wrong version IOCTL.");
    }
}

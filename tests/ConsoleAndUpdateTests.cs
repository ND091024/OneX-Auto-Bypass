using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Oxp3AutoBypass;

internal static class ConsoleAndUpdateTests
{
    private static int passed;
    internal static int Run()
    {
        try
        {
            string root = Path.Combine(Path.GetTempPath(), "onex-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try { Probe(root); Update(root); }
            finally { Directory.Delete(root, true); }
            Console.WriteLine("Console comparison / update: " + passed + " passed.");
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
    }

    private static void Probe(string root)
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
            NativeLibrary.SetDllImportResolver(typeof(ConsoleState).Assembly, (name, assembly, search) =>
                name == "winsqlite3.dll" ? NativeLibrary.Load("libsqlite3.so.0") : IntPtr.Zero);
        string path = Path.Combine(root, "설정.db"), reason;
        Check(!ConsoleState.ReadFile(path, out reason).HasValue && !File.Exists(path), "Missing console DB not created");
        Check(reason.Contains("설정 파일 없음") && reason.Contains(path), "Missing file diagnosis names the actual path");
        string absentParent = Path.Combine(root, "absent", "core.db");
        Check(!ConsoleState.ReadFile(absentParent, out reason).HasValue && reason.Contains("설정 폴더 없음"),
            "Missing parent distinguished from a denied file");
        Sql(path, "CREATE TABLE setting(byPassPowerMode INTEGER, unrelated TEXT); INSERT INTO setting VALUES(0,'keep');");
        string before = UpdateFiles.Hash(path);
        Check(ConsoleState.ReadFile(path, out reason) == 0 && UpdateFiles.Hash(path) == before, "Read actual default OFF, no DB bytes change");
        Check(!File.Exists(path + "-journal") && !File.Exists(path + "-shm"), "No journal side effects");
        Check(ConsoleState.Compare(new ChargeSample { ReadSucceeded = true, BypassMode = 1 }, 0).Contains("불일치"), "Reported conflict preserved");
        Check(ConsoleState.Compare(new ChargeSample { ReadSucceeded = true, BypassMode = 3 }, 2) == "기기 모드와 저장 설정 일치", "Always mapping differs by representation");
        Check(ConsoleState.Compare(new ChargeSample { ReadSucceeded = false, BypassMode = 0 }, 0) == "대조 불가", "Failed EC read isn't OFF");
        Sql(path, "UPDATE setting SET byPassPowerMode=1;");
        Check(ConsoleState.ReadFile(path, out reason) == 1, "Read ON");
        Sql(path, "INSERT INTO setting VALUES(2,'untouched');");
        Check(!ConsoleState.ReadFile(path, out reason).HasValue, "Ambiguous table rows rejected");
        Sql(path, "DELETE FROM setting; INSERT INTO setting VALUES(NULL,'untouched');");
        Check(!ConsoleState.ReadFile(path, out reason).HasValue, "Null isn't OFF");
        Sql(path, "UPDATE setting SET byPassPowerMode=6;");
        Check(!ConsoleState.ReadFile(path, out reason).HasValue, "Unknown mode rejected");
        Sql(path, "PRAGMA journal_mode=WAL;");
        Check(!ConsoleState.ReadFile(path, out reason).HasValue && reason.Contains("형식"), "WAL not opened");
        string other = Path.Combine(root, "other.db");
        Sql(other, "CREATE TABLE another(dummy INTEGER);");
        Check(!ConsoleState.ReadFile(other, out reason).HasValue, "Other schema rejected");
        string console = Path.Combine(root, "콘솔 설정 # 1.db");
        string lease = Path.Combine(root, "별도 기록.db");
        Sql(console, "CREATE TABLE setting(byPassPowerMode INT,chargeLimit INT,fan INT); INSERT INTO setting VALUES(0,95,35)");
        Sql(console, "UPDATE setting SET chargeLimit=100");
        bool capRejected = false;
        try { ConsolePreference.CheckOnAccess(console, lease, "OXP3-A"); } catch (IOException) { capRejected = true; }
        Check(capRejected, "95 profile refuses 100 in OEM database");
        ConsolePreference.CheckOnAccess(console, lease, "OXP3-A", 100);
        Sql(console, "UPDATE setting SET chargeLimit=95");
        string original = UpdateFiles.Hash(console);
        ConsolePreference.CheckOnAccess(console, lease, "OXP3-A");
        Check(UpdateFiles.Hash(console) == original && ConsoleState.ReadFile(console, out reason) == 0,
            "Write-capability rehearsal restores original bytes and OEM OFF");
        Sql(console, "UPDATE setting SET byPassPowerMode=1");
        ConsolePreference.Sync(console, lease, "OXP3-A", false);
        Check(ConsoleState.ReadFile(console, out reason) == 1, "A dry run cannot take ownership of a later manual ON");
        bool rejectedProbe = false;
        try { ConsolePreference.CheckOnAccess(console, lease, "OXP3-A"); } catch (IOException) { rejectedProbe = true; }
        Check(rejectedProbe && ConsoleState.ReadFile(console, out reason) == 1, "Cannot arm from an existing console ON");
        Sql(console, "UPDATE setting SET byPassPowerMode=0");
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Linux))
        {
            UnixFileMode originalMode = File.GetUnixFileMode(console);
            try
            {
                File.SetUnixFileMode(console, UnixFileMode.None);
                Check(!ConsoleState.ReadFile(console, out reason).HasValue && reason.Contains("권한 거부") &&
                    !reason.Contains("파일 없음") && reason.Contains(console), "Unreadable file reports access denied with its path");
                File.SetUnixFileMode(console, UnixFileMode.UserRead);
                Check(ConsoleState.ReadFile(console, out reason) == 0, "Readable OFF can coexist with no write permission");
                rejectedProbe = false;
                try { ConsolePreference.CheckOnAccess(console, lease, "OXP3-A"); } catch (IOException) { rejectedProbe = true; }
                Check(rejectedProbe && ConsoleState.ReadFile(console, out reason) == 0, "Read-only setting fails preflight and stays OFF");
            }
            finally { File.SetUnixFileMode(console, originalMode); }
        }
        Check(ConsolePreference.Sync(console, lease, "OXP3-A", true).Contains("ON 확인") &&
            ConsoleState.ReadFile(console, out reason) == 1, "Minimized-console preference updated after verified ON");
        Check(ConsolePreference.Sync(console, lease, "OXP3-A", true).Contains("ON 확인"), "Repeated same transition is idempotent");
        bool denied = false;
        try { ConsolePreference.Sync(console, lease, "OXP3-B", false); } catch (IOException) { denied = true; }
        Check(denied && ConsoleState.ReadFile(console, out reason) == 1, "Different board cannot release saved mode");
        Check(ConsolePreference.Sync(console, lease, "OXP3-A", false).Contains("OFF 확인") &&
            ConsoleState.ReadFile(console, out reason) == 0, "Fresh invocation can release owned preference after restart");
        Sql(console, "UPDATE setting SET byPassPowerMode=1");
        ConsolePreference.Sync(console, lease, "OXP3-A", true);
        ConsolePreference.Sync(console, lease, "OXP3-A", false);
        Check(ConsoleState.ReadFile(console, out reason) == 1, "Preexisting manual ON survives OFF");
        Sql(console, "UPDATE setting SET byPassPowerMode=0");
        ConsolePreference.Sync(console, lease, "OXP3-A", true);
        Sql(console, "UPDATE setting SET byPassPowerMode=2");
        ConsolePreference.Sync(console, lease, "OXP3-A", false);
        Check(ConsoleState.ReadFile(console, out reason) == 2, "Always ON survives cleanup");
        Sql(console, "UPDATE setting SET byPassPowerMode=0,chargeLimit=80");
        denied = false;
        try { ConsolePreference.Sync(console, lease, "OXP3-A", true); } catch (IOException) { denied = true; }
        Check(denied && ConsoleState.ReadFile(console, out reason) == 0, "Reject changed stored charge cap");
        Sql(console, "UPDATE setting SET chargeLimit=95; CREATE TRIGGER another AFTER UPDATE ON setting BEGIN UPDATE setting SET fan=0; END");
        denied = false;
        try { ConsolePreference.Sync(console, lease, "OXP3-A", true); } catch (IOException) { denied = true; }
        Check(denied && ConsoleState.ReadFile(console, out reason) == 0, "Trigger rejected before writes");
        Sql(console, "DROP TRIGGER another; CREATE UNIQUE INDEX test_index ON setting(fan); INSERT INTO setting SELECT 2,100,35 WHERE NOT EXISTS(SELECT 1 FROM setting WHERE fan=35)");
        Check(ConsoleState.ReadFile(console, out reason) == 0, "Unrelated fan setting unchanged");
        IntPtr otherConnection;
        Check(sqlite3_open_v2(Utf8(console), out otherConnection, 2, IntPtr.Zero) == 0, "Leave OEM DB connection open");
        try
        {
            Check(sqlite3_exec(otherConnection, Utf8("BEGIN IMMEDIATE"), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) == 0, "Simulated OEM writer");
            denied = false;
            try { ConsolePreference.CheckOnAccess(console, lease, "OXP3-A"); } catch (IOException) { denied = true; }
            Check(denied && ConsoleState.ReadFile(console, out reason) == 0, "OEM write lock rejects rehearsal before an ON decision");
            denied = false;
            try { ConsolePreference.Sync(console, lease, "OXP3-A", true); } catch (IOException) { denied = true; }
            Check(denied && ConsoleState.ReadFile(console, out reason) == 0, "Busy OEM transaction survives");
            sqlite3_exec(otherConnection, Utf8("ROLLBACK"), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            Check(ConsolePreference.Sync(console, lease, "OXP3-A", true).Contains("ON 확인"), "Idle OEM connection can remain open");
        }
        finally { sqlite3_close(otherConnection); }

        string restrictedLease = Path.Combine(root, "failed-lease.db");
        Sql(restrictedLease, "CREATE TABLE lease(slot INTEGER PRIMARY KEY,device TEXT CHECK(device='different'),settingRow INTEGER)");
        Sql(console, "UPDATE setting SET byPassPowerMode=0");
        denied = false;
        try { ConsolePreference.Sync(console, restrictedLease, "OXP3-A", true); } catch (IOException) { denied = true; }
        Check(denied && ConsoleState.ReadFile(console, out reason) == 0, "Ownership insert failure rolls back OEM update");
        Sql(console, "PRAGMA journal_mode=WAL");
        denied = false;
        try { ConsolePreference.Sync(console, lease, "OXP3-A", true); } catch (IOException) { denied = true; }
        Check(denied, "Unsupported journal mode prevents sync");
    }

    private static void Update(string root)
    {
        string a = Path.Combine(root, "a.exe"), b = Path.Combine(root, "b.exe");
        File.WriteAllText(a, "old-a"); File.WriteAllText(b, "old-b");
        var first = Stage(root, "1", a, "new-a");
        var second = Stage(root, "2", b, "new-b");
        var pair = new List<UpdateFile> { first, second };
        bool failed = false;
        try { UpdateFiles.Publish(pair, delegate { },
            delegate(string source, string target) {
                if (source == second.Candidate) throw new IOException("sharing violation");
                Replace(source, target);
            }); }
        catch (IOException) { failed = true; }
        Check(failed && File.ReadAllText(a) == "old-a" && File.ReadAllText(b) == "old-b", "Locked second file rolls back first");
        first = Stage(root, "3", a, "new-a"); second = Stage(root, "4", b, "new-b");
        pair = new List<UpdateFile> { first, second };
        failed = false;
        try { UpdateFiles.Publish(pair, delegate { throw new IOException("version check"); }, Replace); }
        catch (IOException) { failed = true; }
        Check(failed && File.ReadAllText(a) == "old-a" && File.ReadAllText(b) == "old-b", "Version verification failure rolls back both");
        first = Stage(root, "5", a, "new-a"); second = Stage(root, "6", b, "new-b");
        UpdateFiles.Publish(new List<UpdateFile> { first, second }, delegate { }, Replace);
        Check(File.ReadAllText(a) == "new-a" && File.ReadAllText(b) == "new-b", "Commit updates both files");
        first = Stage(root, "7", a, "next-a"); second = Stage(root, "8", b, "next-b");
        failed = false;
        try { UpdateFiles.Publish(new List<UpdateFile> { first, second }, delegate { },
            delegate(string source, string target) {
                if (source == second.Candidate)
                {
                    File.WriteAllText(a, "external");
                    throw new IOException("conflict");
                }
                Replace(source, target);
            }); }
        catch (UpdateRecoveryException) { failed = true; }
        Check(failed && File.ReadAllText(a) == "external" && File.Exists(first.Previous), "External change isn't overwritten; backup remains");
    }

    private static UpdateFile Stage(string root, string id, string target, string value)
    {
        string input = Path.Combine(root, "candidate" + id);
        File.WriteAllText(input, value);
        return new UpdateFile { Target = target, Candidate = input, Previous = Path.Combine(root, "old" + id), NewHash = UpdateFiles.Hash(input) };
    }

    private static void Replace(string source, string target)
    {
        if (File.Exists(target)) File.Replace(source, target, null);
        else File.Move(source, target);
    }

    private static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        passed++;
    }

    private static byte[] Utf8(string value) { return Encoding.UTF8.GetBytes(value + "\0"); }
    private static void Sql(string path, string sql)
    {
        IntPtr db = IntPtr.Zero;
        try
        {
            if (sqlite3_open_v2(Utf8(path), out db, 2 | 4, IntPtr.Zero) != 0 ||
                sqlite3_exec(db, Utf8(sql), IntPtr.Zero, IntPtr.Zero, IntPtr.Zero) != 0)
                throw new Exception("Test database creation failed.");
        }
        finally { if (db != IntPtr.Zero) sqlite3_close(db); }
    }

    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2(byte[] name, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr param, IntPtr error);
    [DllImport("winsqlite3.dll", CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_close(IntPtr db);
}

using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace Oxp3AutoBypass
{
    // SQLite commits the preference and the record of our change together across
    // the rollback-journal databases. A lost process cannot leave a half-commit.
    internal static class ConsolePreference
    {
        private const string Sqlite = "winsqlite3.dll";
        private const string LeaseTable =
            "CREATE TABLE IF NOT EXISTS main.lease(slot INTEGER PRIMARY KEY CHECK(slot=1),device TEXT NOT NULL,settingRow INTEGER NOT NULL)";
        internal static string Sync(string path, string ownershipFile, string fingerprint, bool turnOn, int requiredLimit = ChargePolicy.DefaultTarget)
        {
            return Execute(path, ownershipFile, fingerprint, turnOn, false, requiredLimit);
        }

        internal static void CheckOnAccess(string path, string ownershipFile, string fingerprint, int requiredLimit = ChargePolicy.DefaultTarget)
        {
            for (int attempt = 0; ; attempt++)
            {
                try { Execute(path, ownershipFile, fingerprint, true, true, requiredLimit); return; }
                catch (IOException error)
                {
                    SqliteFailure failure = error.InnerException as SqliteFailure ?? error as SqliteFailure;
                    if (attempt >= 2 || failure == null || (failure.Code != 5 && failure.Code != 6)) throw;
                    Thread.Sleep(150 * (attempt + 1));
                }
            }
        }

        private static string Execute(string path, string ownershipFile, string fingerprint, bool turnOn, bool probe, int requiredLimit)
        {
            string detail;
            int? initial = ConsoleState.ReadFile(path, out detail);
            if (!initial.HasValue) throw new IOException(detail);
            if (!turnOn && MissingLease(ownershipFile))
                return initial == 0 ? AppLang.T(353,"콘솔 저장 OFF 확인") : AppLang.T(354,"콘솔에 기존 ON 설정이 있습니다. 수동 설정은 유지합니다.");
            if (String.IsNullOrEmpty(fingerprint)) throw new InvalidOperationException(AppLang.T(355,"기기 식별 실패"));

            using (Database db = new Database(ownershipFile))
            {
                // URI mode=rw forbids creation of a missing manufacturer database.
                db.Exec("ATTACH DATABASE ? AS console", new Uri(Path.GetFullPath(path)).AbsoluteUri + "?mode=rw");
                db.Exec("PRAGMA trusted_schema=OFF");
                if (db.Scalar("PRAGMA main.journal_mode") != "delete" ||
                    db.Scalar("PRAGMA console.journal_mode") != "delete")
                    throw new IOException(AppLang.T(356,"동기화를 지원하지 않는 저널 형식입니다."));
                db.Exec("PRAGMA main.synchronous=FULL");
                db.Exec("PRAGMA console.synchronous=FULL");
                db.Exec("BEGIN IMMEDIATE");
                db.Exec(LeaseTable);
                if (db.Scalar("SELECT count(*) FROM console.sqlite_master WHERE name='setting' AND type='table' AND lower(ltrim(sql)) LIKE 'create table%'") != "1" ||
                    db.Scalar("SELECT count(*) FROM console.sqlite_master WHERE type='trigger' AND lower(tbl_name)='setting'") != "0" ||
                    db.Scalar("SELECT count(*) FROM main.sqlite_master WHERE type='trigger'") != "0" ||
                    db.Scalar("SELECT count(*) FROM console.setting") != "1" ||
                    db.Scalar("SELECT typeof(byPassPowerMode) FROM console.setting") != "integer")
                    throw new IOException(AppLang.T(357,"콘솔 설정 테이블의 구성이 다릅니다."));

                string mode = db.Scalar("SELECT byPassPowerMode FROM console.setting");
                if (mode != "0" && mode != "1" && mode != "2") throw new IOException(AppLang.T(358,"알 수 없는 콘솔 모드입니다."));
                string owner = db.Scalar("SELECT device FROM main.lease WHERE slot=1");
                bool owned = owner == fingerprint && db.Scalar(
                    "SELECT count(*) FROM main.lease,console.setting WHERE lease.slot=1 AND lease.settingRow=setting.rowid") == "1";
                string report;
                bool changed = false;
                if (owner != null && !owned) throw new IOException(AppLang.T(359,"동기화 기록이 현재 기기 또는 설정 행과 다릅니다."));
                if (probe && (mode != "0" || owned))
                    throw new IOException(AppLang.T(360,"콘솔의 기존 ON 또는 이전 동기화 기록이 남아 있습니다. 현재 설정을 확인하세요."));
                if (turnOn && mode == "0" && !owned)
                {
                    if (db.Scalar("SELECT chargeLimit FROM console.setting") != requiredLimit.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        throw new IOException(AppLang.T(361,"콘솔에 저장된 충전 한도가 ") + requiredLimit + AppLang.T(362,"%와 다릅니다."));
                    db.Exec("UPDATE console.setting SET byPassPowerMode=1 WHERE byPassPowerMode=0");
                    db.Exec("INSERT OR REPLACE INTO main.lease SELECT 1,?,rowid FROM console.setting", fingerprint);
                    changed = true;
                    report = AppLang.T(363,"콘솔 저장 ON 확인");
                }
                else if (!turnOn && owned && mode == "1")
                {
                    db.Exec("UPDATE console.setting SET byPassPowerMode=0 WHERE byPassPowerMode=1");
                    changed = true;
                    report = AppLang.T(353,"콘솔 저장 OFF 확인");
                }
                else if (mode == (turnOn ? "1" : "0"))
                    report = turnOn && !owned ? AppLang.T(364,"콘솔 저장 ON 확인 (기존 설정)") :
                        (turnOn ? AppLang.T(363,"콘솔 저장 ON 확인") : AppLang.T(353,"콘솔 저장 OFF 확인"));
                else
                    report = AppLang.T(365,"콘솔 저장 설정 불일치 · 외부 설정 유지");
                if (!turnOn && owned) db.Exec("DELETE FROM main.lease WHERE slot=1");
                if (probe)
                {
                    // Exercise journal creation and both writes before any hardware
                    // change. Neither change is visible to another SQLite connection.
                    db.Exec("ROLLBACK");
                    return AppLang.T(366,"콘솔 저장 사전 확인 완료");
                }
                db.Exec("COMMIT");
                int? after = ConsoleState.ReadFile(path, out detail);
                if (!after.HasValue || after != (changed ? (turnOn ? 1 : 0) : Int32.Parse(mode)))
                    throw new IOException(AppLang.T(367,"동기화 직후 저장값을 확인할 수 없습니다. ") + detail);
                return report;
            }
        }

        private static bool MissingLease(string path)
        {
            try { File.GetAttributes(path); return false; }
            catch (FileNotFoundException) { return true; }
            catch (DirectoryNotFoundException) { return true; }
        }

        private sealed class Database : IDisposable
        {
            private IntPtr handle;
            internal Database(string path)
            {
                int rc = sqlite3_open_v2(Bytes(path), out handle, 2 | 4 | 0x40 | 0x40000, IntPtr.Zero);
                if (rc != 0) { Dispose(); throw new IOException(AppLang.T(368,"동기화 기록 열기 실패 · ") + path + " (SQLite " + rc + ")"); }
                sqlite3_busy_timeout(handle, 250);
            }
            internal void Exec(string sql, string parameter = null) { Run(sql, parameter, false); }
            internal string Scalar(string sql) { return Run(sql, null, true); }
            private string Run(string sql, string parameter, bool scalar)
            {
                IntPtr stmt = IntPtr.Zero;
                try
                {
                    int rc = sqlite3_prepare_v2(handle, Bytes(sql), -1, out stmt, IntPtr.Zero);
                    if (rc != 0) throw Error(rc);
                    if (parameter != null)
                    {
                        rc = sqlite3_bind_text(stmt, 1, Bytes(parameter), -1, new IntPtr(-1));
                        if (rc != 0) throw Error(rc);
                    }
                    rc = sqlite3_step(stmt);
                    if (rc == 101) return null;
                    if (rc != 100 || !scalar) throw Error(rc);
                    IntPtr value = sqlite3_column_text16(stmt, 0);
                    string result = value == IntPtr.Zero ? null : Marshal.PtrToStringUni(value);
                    rc = sqlite3_step(stmt);
                    if (rc != 101) throw Error(rc);
                    return result;
                }
                catch (IOException ex)
                {
                    string stage = sql.StartsWith("ATTACH", StringComparison.Ordinal) ? AppLang.T(369,"콘솔 DB 열기") :
                        sql == "BEGIN IMMEDIATE" ? AppLang.T(370,"쓰기 잠금 확보") : sql == "COMMIT" ? AppLang.T(371,"변경 확정") :
                        sql.StartsWith("UPDATE console.", StringComparison.Ordinal) ? AppLang.T(372,"콘솔 설정 쓰기") : AppLang.T(373,"설정 트랜잭션");
                    throw new IOException(stage + " · " + ex.Message, ex);
                }
                finally { if (stmt != IntPtr.Zero) sqlite3_finalize(stmt); }
            }
            public void Dispose()
            {
                // SQLite rolls back any transaction without COMMIT on close.
                if (handle != IntPtr.Zero) { sqlite3_close(handle); handle = IntPtr.Zero; }
            }
        }

        private static byte[] Bytes(string s) { return Encoding.UTF8.GetBytes(s + "\0"); }
        private sealed class SqliteFailure : IOException
        {
            internal readonly int Code;
            internal SqliteFailure(int code) : base(AppLang.T(374,"콘솔 설정 동기화 실패 (SQLite ") + code + ").") { Code = code; }
        }
        private static IOException Error(int rc) { return new SqliteFailure(rc); }
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_busy_timeout(IntPtr db, int ms);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int bytes, out IntPtr stmt, IntPtr tail);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_bind_text(IntPtr stmt, int column, byte[] data, int length, IntPtr destructor);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_step(IntPtr stmt);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr sqlite3_column_text16(IntPtr stmt, int column);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_finalize(IntPtr stmt);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr db);
    }
}

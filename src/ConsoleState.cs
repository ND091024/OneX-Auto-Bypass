using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Oxp3AutoBypass
{
    internal static class ConsoleState
    {
        private const string Sqlite = "winsqlite3.dll";
        internal const string Query = "SELECT byPassPowerMode FROM main.setting LIMIT 2";
        internal static string DefaultPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "gamerzone", "db", "core.db"); }
        }

        internal static string Compare(ChargeSample device, int? stored)
        {
            if (device == null || !device.ReadSucceeded || !stored.HasValue ||
                (device.BypassMode != 0 && device.BypassMode != 1 && device.BypassMode != 3) ||
                stored.Value < 0 || stored.Value > 2) return AppLang.T(375,"대조 불가");
            int expectedEc = stored.Value == 2 ? 3 : stored.Value;
            return device.BypassMode == expectedEc ? AppLang.T(376,"기기 모드와 저장 설정 일치") : AppLang.T(377,"기기 모드와 저장 설정 불일치");
        }

        internal static string DescribeEc(int value)
        {
            return value == 0 ? "OFF" : value == 1 ? AppLang.T(378,"ON (깨어 있을 때)") : value == 3 ? AppLang.T(379,"ON (항상)") : AppLang.T(380,"알 수 없는 값 ") + value;
        }

        internal static string DescribeStored(int? value)
        {
            return value == 0 ? "OFF" : value == 1 ? AppLang.T(378,"ON (깨어 있을 때)") : value == 2 ? AppLang.T(379,"ON (항상)") : AppLang.T(381,"읽기 확인 불가");
        }

        internal static int? Read(out string reason)
        {
            return ReadFile(DefaultPath, out reason);
        }

        internal static int? ReadFile(string path, out string reason)
        {
            IntPtr db = IntPtr.Zero, stmt = IntPtr.Zero;
            try
            {
                FileAttributes attributes = File.GetAttributes(path);
                FileInfo info = new FileInfo(path);
                if (info.Length < 100 || info.Length > 64L * 1024 * 1024 ||
                    (attributes & FileAttributes.ReparsePoint) != 0)
                { reason = AppLang.T(382,"확인 가능한 OneXConsole 설정 파일 형식이 아닙니다."); return null; }

                // The verified vendor build uses SQLite's rollback journal mode.
                // Skip WAL databases to avoid even possible shared-memory side effects.
                byte[] header = new byte[20];
                using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    if (stream.Read(header, 0, header.Length) != header.Length ||
                        Encoding.ASCII.GetString(header, 0, 16) != "SQLite format 3\0" ||
                        header[18] != 1 || header[19] != 1 || File.Exists(path + "-wal") || File.Exists(path + "-shm"))
                    { reason = AppLang.T(383,"지원하는 읽기 전용 DB 형식과 다릅니다."); return null; }

                int rc = sqlite3_open_v2(Utf8(path), out db, 1 | 0x00040000, IntPtr.Zero); // READONLY | PRIVATECACHE
                if (rc != 0) { reason = AppLang.T(384,"OneXConsole 설정 읽기 실패 (SQLite ") + rc + ")."; return null; }
                rc = sqlite3_prepare_v2(db, Utf8(Query), -1, out stmt, IntPtr.Zero);
                if (rc != 0) { reason = AppLang.T(385,"OneXConsole 설정 구조를 확인하지 못했습니다 (SQLite ") + rc + ")."; return null; }
                rc = sqlite3_step(stmt);
                if (rc != 100 || sqlite3_column_type(stmt, 0) != 1)
                { reason = AppLang.T(386,"저장된 바이패스 모드가 없거나 일시적으로 읽을 수 없습니다."); return null; }
                long mode = sqlite3_column_int64(stmt, 0);
                if (mode < 0 || mode > 2 || sqlite3_step(stmt) != 101)
                { reason = AppLang.T(387,"저장값 형식 또는 행 수가 예상과 다릅니다."); return null; }
                reason = AppLang.T(388,"OneXConsole 설정 DB의 저장값. 화면에서 보이는 값과 갱신 시점은 다를 수 있습니다.");
                return (int)mode;
            }
            catch (Exception ex)
            {
                if (!(ex is IOException) && !(ex is UnauthorizedAccessException) && !(ex is DllNotFoundException) &&
                    !(ex is EntryPointNotFoundException) && !(ex is BadImageFormatException)) throw;
                string kind = ex is UnauthorizedAccessException ? AppLang.T(389,"파일 접근 권한 거부") :
                    ex is FileNotFoundException ? AppLang.T(390,"설정 파일 없음") :
                    ex is DirectoryNotFoundException ? AppLang.T(391,"설정 폴더 없음") : AppLang.T(392,"설정 읽기 실패");
                reason = kind + " · " + path + " (" + ex.GetType().Name + ", 0x" + ex.HResult.ToString("X8") + ")";
                return null;
            }
            finally
            {
                if (stmt != IntPtr.Zero) sqlite3_finalize(stmt);
                if (db != IntPtr.Zero) sqlite3_close(db);
            }
        }

        private static byte[] Utf8(string value) { return Encoding.UTF8.GetBytes(value + "\0"); }

        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_open_v2(byte[] name, out IntPtr db, int flags, IntPtr vfs);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int size, out IntPtr stmt, IntPtr tail);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_step(IntPtr stmt);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_column_type(IntPtr stmt, int column);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern long sqlite3_column_int64(IntPtr stmt, int column);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_finalize(IntPtr stmt);
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [DllImport(Sqlite, CallingConvention = CallingConvention.Cdecl)]
        private static extern int sqlite3_close(IntPtr db);
    }
}

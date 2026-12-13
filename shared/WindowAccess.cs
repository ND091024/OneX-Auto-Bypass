using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Oxp3AutoBypass
{
    // UI-only protocol. There are no battery commands, arbitrary paths, or payloads in this message.
    internal static class WindowAccess
    {
        private const string Marker = "OXP3AutoBypass.MainWindow.0c382ce4-8e0e-4cb7-a2b4-b25b70c8ed58";
        internal static readonly uint ShowMessage = RegisterWindowMessage("OXP3AutoBypass.ShowWindow.v1.0c382ce4-8e0e-4cb7-a2b4-b25b70c8ed58");
        // The exit request is deliberately not opened through UIPI. Only the
        // elevated updater calls it, and the target runs its normal quit path.
        internal static readonly uint UpdateExitMessage = RegisterWindowMessage("OXP3AutoBypass.UpdateExit.v1.0c382ce4-8e0e-4cb7-a2b4-b25b70c8ed58");
        internal const string ControllerMutex = @"Global\OXP3AutoBypass-v0.1";
        internal const int HotkeyId = 0x4259;
        internal const int WmHotkey = 0x0312;

        internal sealed class Target
        {
            internal IntPtr Window;
            internal uint ProcessId;
            internal bool UsesProtocol;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetProp(IntPtr window, string name, IntPtr value);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr GetProp(IntPtr window, string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr RemoveProp(IntPtr window, string name);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ChangeWindowMessageFilterEx(IntPtr window, uint message, uint action, IntPtr changeFilter);
        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint key);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool UnregisterHotKey(IntPtr window, int id);
        private delegate bool EnumWindowCallback(IntPtr window, IntPtr data);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumWindows(EnumWindowCallback callback, IntPtr data);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EnumChildWindows(IntPtr parent, EnumWindowCallback callback, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder name, int maximum);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowEnabled(IntPtr window);
        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr window, StringBuilder text, int maxCount);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inheritHandle, uint processId);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder path, ref uint size);
        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AllowSetForegroundWindow(uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(IntPtr window, uint message, IntPtr wParam,
            IntPtr lParam, uint flags, uint timeoutMilliseconds, out UIntPtr result);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ShowWindowAsync(IntPtr window, int command);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")]
        internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        internal static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindow(IntPtr window);

        internal static string Register(IntPtr window, out bool hotkeyRegistered)
        {
            hotkeyRegistered = false;
            string result;
            if (ShowMessage == 0 || !SetProp(window, Marker, new IntPtr(1)) ||
                !ChangeWindowMessageFilterEx(window, ShowMessage, 1, IntPtr.Zero))
                result = "창 호출 등록 실패 (Windows 오류 " + Marshal.GetLastWin32Error() + ").";
            else result = "창 호출 도우미 사용 가능.";
            // Ctrl + Alt + B, with repeat suppression. This registers a shortcut, not a keyboard hook.
            hotkeyRegistered = RegisterHotKey(window, HotkeyId, 0x0002 | 0x0001 | 0x4000, 0x42);
            return result + (hotkeyRegistered ? "  Ctrl+Alt+B: 창 열기 / 숨기기" :
                "  Ctrl+Alt+B 등록 실패 (Windows 오류 " + Marshal.GetLastWin32Error() + ").");
        }

        internal static void Unregister(IntPtr window, bool hotkeyRegistered)
        {
            if (hotkeyRegistered) UnregisterHotKey(window, HotkeyId);
            RemoveProp(window, Marker);
            if (ShowMessage != 0) ChangeWindowMessageFilterEx(window, ShowMessage, 0, IntPtr.Zero);
        }

        private static bool MatchesExecutable(uint processId, string expectedPath)
        {
            IntPtr process = OpenProcess(0x1000, false, processId); // PROCESS_QUERY_LIMITED_INFORMATION only
            if (process == IntPtr.Zero) return false;
            try
            {
                StringBuilder path = new StringBuilder(32768);
                uint size = (uint)path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref size) &&
                    String.Equals(Path.GetFullPath(path.ToString()), Path.GetFullPath(expectedPath), StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseHandle(process); }
        }

        internal static List<int> MatchingProcessIds(string expectedPath)
        {
            List<int> ids = new List<int>();
            int session = Process.GetCurrentProcess().SessionId;
            foreach (Process process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(expectedPath)))
                using (process)
                    try
                    {
                        if (process.SessionId == session && MatchesExecutable((uint)process.Id, expectedPath)) ids.Add(process.Id);
                    }
                    catch (InvalidOperationException) { }
                    catch (Win32Exception) { }
            return ids;
        }

        internal static Target Find(string expectedPath, bool allowLegacy)
        {
            List<int> ids = MatchingProcessIds(expectedPath);
            Target found = null;
            if (ids.Count == 0) return null;
            EnumWindows(delegate(IntPtr window, IntPtr ignored)
            {
                uint pid;
                GetWindowThreadProcessId(window, out pid);
                if (!ids.Contains((int)pid)) return true;
                bool protocol = GetProp(window, Marker) == new IntPtr(1);
                if (!protocol && allowLegacy)
                {
                    StringBuilder title = new StringBuilder(256);
                    GetWindowText(window, title, title.Capacity);
                    if (!title.ToString().StartsWith("OXP3 Auto Bypass 0.1", StringComparison.Ordinal)) return true;
                }
                else if (!protocol) return true;
                found = new Target { Window = window, ProcessId = pid, UsesProtocol = protocol };
                return false;
            }, IntPtr.Zero);
            return found;
        }

        internal static bool IsSameWindow(Target target)
        {
            if (target == null || !IsWindow(target.Window)) return false;
            uint pid; GetWindowThreadProcessId(target.Window, out pid);
            return pid == target.ProcessId;
        }

        internal static bool ForegroundBelongsTo(uint processId)
        {
            uint foregroundPid;
            GetWindowThreadProcessId(GetForegroundWindow(), out foregroundPid);
            return foregroundPid == processId;
        }

        internal static bool RequestShow(Target target, bool allowLegacy)
        {
            if (!IsSameWindow(target)) return false;
            AllowSetForegroundWindow(target.ProcessId); // Best effort; foreground lock can still deny activation.
            if (target.UsesProtocol)
            {
                UIntPtr reply;
                if (ShowMessage == 0 || SendMessageTimeout(target.Window, ShowMessage, IntPtr.Zero, IntPtr.Zero,
                    0x0002 | 0x0020, 3000, out reply) == IntPtr.Zero || reply.ToUInt64() != 1) return false;
            }
            else
            {
                if (!allowLegacy) return false;
                ShowWindowAsync(target.Window, 9); // SW_RESTORE. Used only for the verified legacy app during update.
            }
            SetForegroundWindow(target.Window);
            return IsSameWindow(target);
        }

        internal static bool RequestUpdateExit(Target target, string installedPath, bool old031)
        {
            if (!IsSameWindow(target) || !target.UsesProtocol ||
                !MatchesExecutable(target.ProcessId, installedPath)) return false;
            UIntPtr reply;
            if (UpdateExitMessage != 0 &&
                SendMessageTimeout(target.Window, UpdateExitMessage, IntPtr.Zero, IntPtr.Zero,
                    0x0002 | 0x0020, 1200, out reply) != IntPtr.Zero && reply.ToUInt64() == 1) return true;
            if (!old031 || !RequestShow(target, false)) return false;

            // 0.3.1 predates the quit message. Invoke only its unique native
            // "프로그램 종료" button. No coordinates, simulated keyboard, or WM_CLOSE.
            List<IntPtr> matches = new List<IntPtr>();
            EnumChildWindows(target.Window, delegate(IntPtr child, IntPtr ignored)
            {
                uint pid; GetWindowThreadProcessId(child, out pid);
                if (pid != target.ProcessId || !IsWindowEnabled(child) || !IsWindowVisible(child)) return true;
                StringBuilder klass = new StringBuilder(256);
                GetClassName(child, klass, klass.Capacity);
                if (!klass.ToString().StartsWith("WindowsForms10.BUTTON.", StringComparison.OrdinalIgnoreCase)) return true;
                StringBuilder title = new StringBuilder(128);
                // GetWindowText cannot read cross-process control captions.
                if (SendControlText(child, 0x000D, new IntPtr(title.Capacity), title,
                    0x0002 | 0x0020, 400, out reply) != IntPtr.Zero &&
                    title.ToString() == "프로그램 종료") matches.Add(child);
                return true;
            }, IntPtr.Zero);
            if (matches.Count != 1 || !IsSameWindow(target)) return false;
            uint buttonPid;
            GetWindowThreadProcessId(matches[0], out buttonPid);
            return buttonPid == target.ProcessId && SendMessageTimeout(matches[0], 0x00F5,
                IntPtr.Zero, IntPtr.Zero, 0x0002 | 0x0020, 1200, out reply) != IntPtr.Zero;
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendControlText(IntPtr window, uint message, IntPtr maximum,
            StringBuilder targetText, uint flags, uint timeoutMilliseconds, out UIntPtr result);
    }
}

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;

namespace Oxp3AutoBypass
{
    internal static class Launcher
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            try
            {
                if (args.Length == 1 && args[0] == "--install")
                {
                    string self = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "OXP3AutoBypass.Open.exe");
                    using (WindowsIdentity current = WindowsIdentity.GetCurrent())
                        if (!new WindowsPrincipal(current).IsInRole(WindowsBuiltInRole.Administrator))
                        {
                            using (Process elevated = Process.Start(new ProcessStartInfo(self, "--install")
                            { UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(self) }))
                            {
                                if (elevated == null) throw new InvalidOperationException("관리자 설치를 시작하지 못했습니다.");
                                elevated.WaitForExit();
                                return elevated.ExitCode;
                            }
                        }
                    UpdateInstall.Run(PrepareUpdate);
                    return 0;
                }
                if (args.Length == 1 && args[0] == "--prepare-update") { PrepareUpdate(UpdateInstall.InstalledController); return 0; }
                if (args.Length != 0) throw new InvalidOperationException("지원하지 않는 호출 옵션입니다.");
                string targetPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "OXP3AutoBypass.exe");
                if (!File.Exists(targetPath)) throw new FileNotFoundException("같은 폴더에 OXP3AutoBypass.exe가 없습니다. Install.cmd로 설치하세요.");
                WindowAccess.Target target = WindowAccess.Find(targetPath, false);
                if (target == null)
                {
                    if (WindowAccess.MatchingProcessIds(targetPath).Count == 0)
                    {
                        RequireNoOtherController(targetPath);
                        // A new controller still uses its existing administrator manifest and normal UAC prompt.
                        ProcessStartInfo start = new ProcessStartInfo(targetPath, "--open");
                        start.UseShellExecute = true; start.Verb = "runas";
                        start.WorkingDirectory = Path.GetDirectoryName(targetPath);
                        using (Process started = Process.Start(start)) { }
                    }
                    Stopwatch ready = Stopwatch.StartNew();
                    while (target == null && ready.Elapsed < TimeSpan.FromSeconds(15))
                    {
                        Thread.Sleep(200); target = WindowAccess.Find(targetPath, false);
                    }
                }
                if (target == null || !WindowAccess.RequestShow(target, false))
                    throw new InvalidOperationException(ControllerHelp(targetPath,
                        "요청한 본체 창을 확인하거나 열지 못했습니다. 같은 이름의 구버전 또는 다른 폴더의 프로그램이 실행 중일 수 있습니다."));
                Thread.Sleep(150);
                if (WindowAccess.IsSameWindow(target) && WindowAccess.IsWindowVisible(target.Window) &&
                    !WindowAccess.ForegroundBelongsTo(target.ProcessId))
                    MessageBox.Show("창 표시는 요청했지만 Windows가 앞으로 가져오기를 허용하지 않았습니다.\r\n" +
                        "Ctrl+Alt+B 또는 Alt+Tab으로 OneX Auto Bypass 창을 선택해 주세요.",
                        "OneX Auto Bypass — 창 선택", MessageBoxButtons.OK, MessageBoxIcon.Information);
                // Steam must keep this library entry active while the utility window is open.
                // Closing this launcher never terminates the separate charge controller.
                while (WindowAccess.IsSameWindow(target) && WindowAccess.IsWindowVisible(target.Window)) Thread.Sleep(1000);
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "OneX Auto Bypass", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 1;
            }
        }

        private static string ControllerHelp(string targetPath, string reason)
        {
            return reason + "\r\n\r\n열려는 본체: " + targetPath +
                "\r\n\r\n기존 OXP3 / OneX Auto Bypass 창의 ‘프로그램 종료’ 버튼 또는 트레이 종료 메뉴로 정상 종료하세요. " +
                "창의 X 버튼은 숨기기만 할 수 있습니다.\r\n그런 다음 최신 ZIP의 Install.cmd를 실행하고 설치된 바로 가기로 다시 여세요. " +
                "실행 중인 프로그램을 강제로 종료하지 않았습니다.";
        }

        private static void RequireNoOtherController(string targetPath)
        {
            // An old/portable controller can own the existing session mutex even
            // when it is outside the exact executable path used for SHOW IPC.
            // Detect that conflict for guidance only; never send to that window.
            HashSet<int> matching = new HashSet<int>(WindowAccess.MatchingProcessIds(targetPath));
            List<string> otherIds = new List<string>();
            int session;
            using (Process current = Process.GetCurrentProcess()) session = current.SessionId;
            Process[] candidates = Process.GetProcessesByName("OXP3AutoBypass");
            try
            {
                foreach (Process process in candidates)
                {
                    try
                    {
                        if (process.SessionId == session && !matching.Contains(process.Id))
                            otherIds.Add(process.Id.ToString());
                    }
                    catch (InvalidOperationException) { } // It exited during inspection.
                    catch (Win32Exception ex)
                    {
                        throw new InvalidOperationException(ControllerHelp(targetPath,
                            "실행 중인 같은 이름의 본체를 확인하지 못했습니다. " + ex.Message), ex);
                    }
                }
            }
            finally { foreach (Process process in candidates) process.Dispose(); }
            if (otherIds.Count != 0)
                throw new InvalidOperationException(ControllerHelp(targetPath,
                    "같은 Windows 세션에 이 경로로 확인되지 않은 OXP3AutoBypass가 실행 중입니다. PID: " +
                    String.Join(", ", otherIds.ToArray()) + "\r\n구버전 또는 다른 폴더의 실행본 때문에 새 본체 실행이 무시될 수 있습니다."));
        }

        private static void PrepareUpdate(string installed)
        {
            RequireNoOtherController(installed);
            if (WindowAccess.MatchingProcessIds(installed).Count > 0)
            {
                WindowAccess.Target target = WindowAccess.Find(installed, true);
                bool old031 = FileVersionInfo.GetVersionInfo(installed).FileVersion == "0.3.1.0";
                if (target != null && WindowAccess.RequestUpdateExit(target, installed, old031))
                    WaitForController(installed, TimeSpan.FromSeconds(12));
                if (WindowAccess.MatchingProcessIds(installed).Count > 0)
                {
                    DialogResult response = MessageBox.Show("기존 프로그램 창을 열겠습니다. 창 아래 ‘프로그램 종료’를 누르면 파일 교체를 이어갑니다.\r\n" +
                        "X는 창만 숨깁니다. 설치 중에는 기존 앱을 다시 열지 마세요.",
                        "OneX Auto Bypass 업데이트", MessageBoxButtons.OKCancel, MessageBoxIcon.Information);
                    if (response != DialogResult.OK) throw new OperationCanceledException("업데이트를 취소했습니다. 설치 파일은 교체하지 않았습니다.");
                    target = WindowAccess.Find(installed, true);
                    if (target != null) WindowAccess.RequestShow(target, true);
                    if (!WaitForController(installed, TimeSpan.FromMinutes(2)))
                        throw new InvalidOperationException("기존 프로그램이 아직 실행 중이라 업데이트를 멈췄습니다. ‘프로그램 종료’ 후 다시 설치하세요.");
                }
            }
            string installedLauncher = Path.Combine(Path.GetDirectoryName(installed), "OXP3AutoBypass.Open.exe");
            int currentId;
            using (Process current = Process.GetCurrentProcess()) currentId = current.Id;
            Stopwatch release = Stopwatch.StartNew();
            while (release.Elapsed < TimeSpan.FromSeconds(5))
            {
                var openers = WindowAccess.MatchingProcessIds(installedLauncher);
                openers.Remove(currentId);
                if (openers.Count == 0)
                {
                    RequireNoOtherController(installed);
                    return;
                }
                Thread.Sleep(200);
            }
            throw new InvalidOperationException("이전 창 열기 도우미가 아직 실행 중입니다. 해당 도우미를 닫고 설치를 다시 실행하세요.");
        }

        private static bool WaitForController(string path, TimeSpan maximum)
        {
            Stopwatch wait = Stopwatch.StartNew();
            while (WindowAccess.MatchingProcessIds(path).Count != 0 && wait.Elapsed < maximum) Thread.Sleep(150);
            return WindowAccess.MatchingProcessIds(path).Count == 0;
        }
    }
}

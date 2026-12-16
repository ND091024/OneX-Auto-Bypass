using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using System.Windows.Forms;

namespace Oxp3AutoBypass
{
    internal static class UpdateInstall
    {
        private static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "OXP3AutoBypass");
        internal static string InstalledController { get { return Path.Combine(Root, "OXP3AutoBypass.exe"); } }
        private static readonly string[] Payload = {
            "OXP3AutoBypass.exe", "OXP3AutoBypass.exe.config", "OXP3AutoBypass.Open.exe", "OXP3AutoBypass.Open.exe.config",
            @"modules\LpcIO.bin", @"third_party\LGPL-2.1-PawnIO-Modules.txt", @"third_party\LpcIO-0.2.12.p",
            @"third_party\PawnIO.Modules-0.2.12-source.zip", @"third_party\README.md",
            @"assets\OXP3AutoBypass.ico", "README_KO.md", "UPDATE_KO.md", "NOTICE.md", "Uninstall.cmd"
        };

        internal static void Run(Action<string> prepare)
        {
            string source = Path.GetFullPath(AppDomain.CurrentDomain.BaseDirectory).TrimEnd(Path.DirectorySeparatorChar);
            if (String.Equals(source, Root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(AppLang.T(690,"압축을 새 폴더에 푼 뒤 그 폴더의 Install.cmd를 실행하세요."));
            bool installing;
            using (Mutex install = new Mutex(true, @"Global\OXP3AutoBypass.Install", out installing))
            {
                if (!installing) throw new InvalidOperationException(AppLang.T(691,"다른 OneX Auto Bypass 설치가 진행 중입니다."));
                try { Deploy(source, prepare); }
                finally { install.ReleaseMutex(); }
            }
            string shortcutNotice = "";
            try { Shortcut(); }
            catch (Exception e) { shortcutNotice = AppLang.T(692,"\r\n바로가기 갱신 실패: ") + e.Message; }
            MessageBox.Show("OneX Auto Bypass " + BuildInfo.Version + AppLang.T(693," 설치 완료.\r\n기존 최초 확인과 로그인 예약 작업은 유지했습니다.\r\n패드 상태를 확인한 뒤 바로 가기로 열고 ‘자동 감시 시작’을 한 번 누르세요. 설치만으로 본체가 실행되지 않습니다.") + "\r\n\r\n" + Root + shortcutNotice,
                "OneX Auto Bypass", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private static void Deploy(string source, Action<string> prepare)
        {
            foreach (string name in Payload)
                if (!File.Exists(Path.Combine(source, name))) throw new FileNotFoundException(AppLang.T(694,"압축을 모두 풀어 주세요: ") + name);
            VerifyVersion(source);
            if (File.Exists(InstalledController))
            {
                Version installed;
                if (!Version.TryParse(FileVersionInfo.GetVersionInfo(InstalledController).FileVersion, out installed) ||
                    installed > new Version(BuildInfo.FileVersion))
                    throw new InvalidOperationException(AppLang.T(695,"설치된 버전을 확인하지 못했거나 더 최신입니다. 덮어쓰지 않았습니다."));
            }
            Directory.CreateDirectory(Root);
            RefuseLink(Root);
            string stage = Path.Combine(Root, ".update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            bool preserveStage = false;
            try
            {
                var changes = new List<UpdateFile>();
                foreach (string name in Payload)
                {
                    string from = Path.Combine(source, name);
                    string target = Path.Combine(Root, name);
                    string folder = Path.GetDirectoryName(target);
                    Directory.CreateDirectory(folder);
                    RefuseLink(folder);
                    if (File.Exists(target)) RefuseLink(target);
                    string candidate = Path.Combine(stage, "next", name);
                    Directory.CreateDirectory(Path.GetDirectoryName(candidate));
                    File.Copy(from, candidate);
                    string hash = UpdateFiles.Hash(candidate);
                    if (hash != UpdateFiles.Hash(from)) throw new IOException(AppLang.T(696,"설치 원본이 준비 중 변경되었습니다: ") + name);
                    changes.Add(new UpdateFile { Target = target, Candidate = candidate,
                        Previous = Path.Combine(stage, "before", name), NewHash = hash });
                }
                VerifyVersion(Path.Combine(stage, "next"));

                // Prepare is allowed to close the verified older controller only after all
                // incoming files have been staged. Owning its existing global mutex holds
                // new/old instances outside the EC controller for the duration of publication.
                prepare(InstalledController);
                bool obtained;
                using (Mutex controller = new Mutex(true, WindowAccess.ControllerMutex, out obtained))
                {
                    if (!obtained) throw new InvalidOperationException(AppLang.T(697,"바이패스 본체가 아직 실행 중입니다. 설치 파일을 교체하지 않았습니다."));
                    try
                    {
                        UpdateFiles.Publish(changes,
                            delegate { VerifyVersion(Root); },
                            delegate(string from, string to) {
                                if (File.Exists(to)) File.Replace(from, to, null);
                                else File.Move(from, to);
                            });
                    }
                    catch (UpdateRecoveryException ex)
                    {
                        preserveStage = true;
                        throw new IOException(ex.Message + AppLang.T(698,"\r\n이전 파일 보관 위치: ") + stage, ex);
                    }
                    finally { controller.ReleaseMutex(); }
                }
            }
            finally
            {
                if (!preserveStage) try { Directory.Delete(stage, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }

        private static void VerifyVersion(string path)
        {
            foreach (string name in new[] { "OXP3AutoBypass.exe", "OXP3AutoBypass.Open.exe" })
                if (FileVersionInfo.GetVersionInfo(Path.Combine(path, name)).FileVersion != BuildInfo.FileVersion)
                    throw new InvalidOperationException(AppLang.T(699,"설치 파일 버전이 일치하지 않습니다: ") + name);
        }

        private static void RefuseLink(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException(AppLang.T(700,"연결된 설치 경로는 변경하지 않습니다: ") + path);
        }

        [DllImport("shell32.dll", ExactSpelling=true, CharSet=CharSet.Unicode)]
        private static extern void SHChangeNotify(int action, uint flags, [MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr unused);
        private static void Shortcut()
        {
            object shell = null, link = null;
            try
            {
                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "OXP3 Auto Bypass.lnk");
                bool existed = File.Exists(path);
                string iconPath = Path.Combine(Root, @"assets\OXP3AutoBypass.ico");
                shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                link = shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
                Type type = link.GetType();
                string open = Path.Combine(Root, "OXP3AutoBypass.Open.exe");
                type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { open });
                type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Root });
                type.InvokeMember("IconLocation", BindingFlags.SetProperty, null, link, new object[] { iconPath + ",0" });
                type.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, new object[0]);
                // Notify Explorer about this icon and shortcut only.
                SHChangeNotify(0x2000, 5, iconPath, IntPtr.Zero);
                SHChangeNotify(existed ? 0x2000 : 2, 5, path, IntPtr.Zero);
            }
            finally
            {
                if (link != null && Marshal.IsComObject(link)) Marshal.ReleaseComObject(link);
                if (shell != null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell);
            }
        }
    }
}

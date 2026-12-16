using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Xml;
using System.Xml.Serialization;

namespace Oxp3AutoBypass
{
    public sealed class AppSettings
    {
        public string Version = "0.1.0";
        public string CalibratedFingerprint = "";
        public string CalibratedAtUtc = "";
        public string CalibratedProfileBinding = "";
        public int TargetPercent = ChargePolicy.DefaultTarget;
        public bool Matched95Migrated;
        public bool ManualStartConfirmed037;
        public bool AutomaticOnLogin;
        // A crash marker is advisory only. A previous process is never trusted to own EC state.
        public bool LastSessionUnclean;
    }

    internal static class AppState
    {
        public static readonly string Folder = Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "OXP3AutoBypass");
        public static readonly string LogPath = Path.Combine(Folder, "activity.log");
        private static readonly string SettingsPath = Path.Combine(Folder, "settings.xml");
        private static readonly object logSync = new object();
        private static readonly Encoding logEncoding = new UTF8Encoding(false);
        private static volatile string lastLogError = "";
        private static readonly Lazy<string> executablePath = new Lazy<string>(ReadCurrentExecutablePath);
        private static readonly Lazy<string> userSid = new Lazy<string>(ReadCurrentUserSid);
        private static readonly Lazy<string> runtimeDescription = new Lazy<string>(DescribeRuntime);

        public static string LastLogError { get { return lastLogError; } }
        public static string CurrentExecutablePath { get { return executablePath.Value; } }
        public static string RuntimeDescription { get { return runtimeDescription.Value; } }

        private static string ReadCurrentExecutablePath()
        {
            using (Process current = Process.GetCurrentProcess())
            using (ProcessModule module = current.MainModule)
            {
                if (module == null || String.IsNullOrWhiteSpace(module.FileName))
                    throw new InvalidOperationException(AppLang.T(252,"현재 실행 파일의 경로를 확인하지 못했습니다."));
                return Path.GetFullPath(module.FileName);
            }
        }

        private static string ReadCurrentUserSid()
        {
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent())
            {
                if (identity.User == null) throw new InvalidOperationException(AppLang.T(253,"현재 Windows 계정 SID를 확인하지 못했습니다."));
                return identity.User.Value;
            }
        }

        private static string DescribeRuntime()
        {
            StringBuilder text = new StringBuilder();
            // The loaded assembly version identifies this running process even
            // if a separately inspected file on disk has a different version.
            Assembly assembly = Assembly.GetEntryAssembly() ?? typeof(AppState).Assembly;
            text.Append(AppLang.T(254,"실행 버전: ")).Append(assembly.GetName().Version);
            try
            {
                text.Append(AppLang.T(255," | 파일 버전: ")).Append(ReadFileVersion(CurrentExecutablePath));
                text.AppendLine().Append(AppLang.T(256,"실행 파일: ")).Append(CurrentExecutablePath);
            }
            catch (Exception ex) { text.AppendLine().Append(AppLang.T(257,"실행 경로 확인 실패: ")).Append(ex.Message); }
            try { text.AppendLine().Append(AppLang.T(258,"현재 계정 SID: ")).Append(userSid.Value); }
            catch (Exception ex) { text.AppendLine().Append(AppLang.T(259,"현재 계정 SID 확인 실패: ")).Append(ex.Message); }
            return text.ToString();
        }

        private static string InstalledExecutablePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
                "OXP3AutoBypass", "OXP3AutoBypass.exe"); }
        }

        private static string ReadFileVersion(string path)
        {
            if (!File.Exists(path)) return AppLang.T(260,"파일 없음");
            try
            {
                FileVersionInfo info = FileVersionInfo.GetVersionInfo(path);
                return String.IsNullOrWhiteSpace(info.FileVersion) ? AppLang.T(261,"버전 정보 없음") : info.FileVersion;
            }
            catch (Exception ex) { return AppLang.T(262,"확인 실패: ") + ex.Message; }
        }

        public static AppSettings Load()
        {
            Directory.CreateDirectory(Folder);
            if (!File.Exists(SettingsPath)) return new AppSettings();
            try
            {
                using (XmlReader reader = XmlReader.Create(SettingsPath,
                    new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null }))
                {
                    AppSettings s = (AppSettings)new XmlSerializer(typeof(AppSettings)).Deserialize(reader);
                    if (s.Version != "0.1.0") return new AppSettings();
                    return s;
                }
            }
            catch { return new AppSettings(); }
        }

        public static void Save(AppSettings settings)
        {
            Directory.CreateDirectory(Folder);
            string temp = SettingsPath + ".tmp";
            using (StreamWriter writer = new StreamWriter(temp, false, new UTF8Encoding(false)))
                new XmlSerializer(typeof(AppSettings)).Serialize(writer, settings);
            if (File.Exists(SettingsPath)) File.Replace(temp, SettingsPath, null);
            else File.Move(temp, SettingsPath);
        }

        public static void Log(string text)
        {
            lock (logSync)
            {
                try
                {
                    Directory.CreateDirectory(Folder);
                    if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 1024 * 1024)
                    {
                        string old = LogPath + ".previous";
                        if (File.Exists(old)) File.Delete(old);
                        File.Move(LogPath, old);
                    }
                    File.AppendAllText(LogPath, DateTime.UtcNow.ToString("o") + " " + text + Environment.NewLine,
                        logEncoding);
                    lastLogError = "";
                }
                catch (Exception ex)
                {
                    // A logging failure never triggers a hardware action, but it must be visible.
                    lastLogError = ex.GetType().Name + ": " + ex.Message;
                }
            }
        }

        public static string TaskName
        {
            get { return "OXP3 Auto Bypass " + userSid.Value; }
        }

        // Read only the current account's exact task. Call at startup or after
        // an explicit registration change, never from the ten-second EC poll.
        public static string ReadStartupDescription(out bool? registered)
        {
            registered=null;
            object service = null, folder = null, task = null;
            string taskName = AppLang.T(263,"(현재 SID 확인 전)");
            try
            {
                taskName = TaskName;
                Type scheduler = Type.GetTypeFromProgID("Schedule.Service", true);
                service = Activator.CreateInstance(scheduler);
                InvokeCom(service, "Connect", BindingFlags.InvokeMethod);
                folder = InvokeCom(service, "GetFolder", BindingFlags.InvokeMethod, "\\");
                try { task = InvokeCom(folder, "GetTask", BindingFlags.InvokeMethod, taskName); }
                catch (Exception ex)
                {
                    if (IsTaskNotFound(ex)) registered=false;
                    if (registered==false) return AppLang.T(264,"예약 작업: \\") + taskName + AppLang.T(265," — 미등록") +
                        Environment.NewLine + AppLang.T(266,"기본 설치 경로: ") + InstalledExecutablePath;
                    throw;
                }
                if (task == null) throw new InvalidOperationException(AppLang.T(267,"예약 작업 조회 결과가 없습니다."));
                bool enabled = Convert.ToBoolean(InvokeCom(task, "Enabled", BindingFlags.GetProperty));
                string xml = Convert.ToString(InvokeCom(task, "Xml", BindingFlags.GetProperty));
                XmlDocument document = new XmlDocument();
                document.XmlResolver = null;
                using (StringReader source = new StringReader(xml ?? ""))
                using (XmlReader reader = XmlReader.Create(source, new XmlReaderSettings {
                    DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 1024 * 1024 }))
                    document.Load(reader);
                XmlNamespaceManager namespaces = new XmlNamespaceManager(document.NameTable);
                namespaces.AddNamespace("t", "http://schemas.microsoft.com/windows/2004/02/mit/task");
                XmlNodeList actions = document.SelectNodes("/t:Task/t:Actions/*", namespaces);
                StringBuilder text = new StringBuilder();
                text.Append(AppLang.T(264,"예약 작업: \\")).Append(taskName).Append(enabled ? AppLang.T(268," — 사용") : AppLang.T(269," — 사용 안 함"));
                text.AppendLine().Append(AppLang.T(266,"기본 설치 경로: ")).Append(InstalledExecutablePath);
                text.AppendLine().Append(AppLang.T(270,"설치된 파일 버전: ")).Append(ReadFileVersion(InstalledExecutablePath));
                if (actions == null || actions.Count != 1 || actions[0].LocalName != "Exec")
                {
                    text.AppendLine().Append(AppLang.T(271,"작업 구성 확인 필요: 단일 실행 작업이 아닙니다. 자동 수정하지 않았습니다."));
                    return text.ToString();
                }
                XmlNode action = actions[0];
                string command = ActionText(action, "Command", namespaces);
                string arguments = ActionText(action, "Arguments", namespaces);
                string workingDirectory = ActionText(action, "WorkingDirectory", namespaces);
                bool expectedPath = SameFullPath(command, InstalledExecutablePath);
                bool currentPath = SameFullPath(command, CurrentExecutablePath);
                bool expectedArguments = String.Equals(arguments.Trim(), "--auto", StringComparison.Ordinal);
                bool expectedDirectory = SameFullPath(workingDirectory, Path.GetDirectoryName(InstalledExecutablePath));
                text.AppendLine().Append(AppLang.T(272,"작업 실행 파일: ")).Append(command);
                text.AppendLine().Append(AppLang.T(273,"작업 인수: ")).Append(String.IsNullOrEmpty(arguments) ? AppLang.T(274,"(없음)") : arguments);
                text.AppendLine().Append(AppLang.T(275,"작업 폴더: ")).Append(String.IsNullOrEmpty(workingDirectory) ? AppLang.T(274,"(없음)") : workingDirectory);
                text.AppendLine().Append(AppLang.T(276,"설치 경로 일치: ")).Append(expectedPath ? AppLang.T(277,"예") : AppLang.T(278,"아니오"));
                text.Append(AppLang.T(279," | 현재 실행 파일과 일치: ")).Append(currentPath ? AppLang.T(277,"예") : AppLang.T(278,"아니오"));
                text.AppendLine().Append(AppLang.T(280,"자동 시작 인수 / 작업 폴더: ")).Append(
                    expectedArguments && expectedDirectory ? AppLang.T(281,"일치") : AppLang.T(282,"확인 필요"));
                var trigger=document.SelectSingleNode("/t:Task/t:Triggers/t:LogonTrigger",namespaces);
                if(!enabled)registered=false;
                else if(expectedPath && currentPath && expectedArguments && expectedDirectory && trigger!=null &&
                    trigger.SelectSingleNode("t:Enabled[text()='false']",namespaces)==null && File.Exists(InstalledExecutablePath))registered=true;
                if (!expectedPath || !currentPath || !expectedArguments || !expectedDirectory)
                    text.AppendLine().Append(AppLang.T(283,"다른 실행 경로 또는 설정이 감지됐습니다. Install.cmd로 설치한 본체에서 자동 시작 설정을 확인하세요."));
                return text.ToString();
            }
            catch (Exception ex)
            {
                Exception cause = UnwrapInvocation(ex);
                string kind = cause.HResult == unchecked((int)0x80070005) ? AppLang.T(284,"권한 없음") : AppLang.T(285,"조회 오류");
                return AppLang.T(264,"예약 작업: \\") + taskName + " — " + kind + " (0x" + cause.HResult.ToString("X8") + ")" +
                    Environment.NewLine + cause.Message + Environment.NewLine +
                    AppLang.T(286,"작업이 없다는 뜻이 아닙니다. 예약 작업을 변경하지 않았습니다.");
            }
            finally
            {
                try { ReleaseCom(task); }
                finally { try { ReleaseCom(folder); } finally { ReleaseCom(service); } }
            }
        }

        private static object InvokeCom(object target, string name, BindingFlags flags, params object[] arguments)
        {
            return target.GetType().InvokeMember(name, flags, null, target, arguments);
        }

        private static string ActionText(XmlNode action, string field, XmlNamespaceManager namespaces)
        {
            XmlNode value = action.SelectSingleNode("t:" + field, namespaces);
            return value == null ? "" : value.InnerText;
        }

        private static bool SameFullPath(string first, string second)
        {
            if (String.IsNullOrWhiteSpace(first) || String.IsNullOrWhiteSpace(second)) return false;
            try
            {
                first = Environment.ExpandEnvironmentVariables(first.Trim());
                second = Environment.ExpandEnvironmentVariables(second.Trim());
                if (!Path.IsPathRooted(first) || !Path.IsPathRooted(second)) return false;
                return String.Equals(Path.GetFullPath(first).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(second).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
            }
            catch (ArgumentException) { return false; }
            catch (NotSupportedException) { return false; }
            catch (PathTooLongException) { return false; }
        }

        private static Exception UnwrapInvocation(Exception exception)
        {
            while (exception is TargetInvocationException && exception.InnerException != null)
                exception = exception.InnerException;
            return exception;
        }

        private static bool IsTaskNotFound(Exception exception)
        {
            COMException error = UnwrapInvocation(exception) as COMException;
            return error != null && error.ErrorCode == unchecked((int)0x80070002);
        }

        private static void ReleaseCom(object value)
        {
            try
            {
                if (value != null && Marshal.IsComObject(value)) Marshal.ReleaseComObject(value);
            }
            catch (Exception ex)
            {
                // Diagnostic cleanup must not replace a real operation result
                // or prevent the subsequent device connection/initialization.
                Log("SCHEDULER_COM_RELEASE_FAILED " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        public static void SetStartup(bool enabled)
        {
            string executable = CurrentExecutablePath;
            string installed = InstalledExecutablePath;
            if (enabled && !String.Equals(Path.GetFullPath(executable), Path.GetFullPath(installed),
                StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException(AppLang.T(287,"자동 시작은 Install.cmd로 Program Files에 설치한 뒤 설정하세요."));
            if (!enabled)
            {
                DeleteTaskIfExists();
                return;
            }
            string xml = Path.Combine(Folder, "startup-task.xml");
            string sid = userSid.Value;
            using (XmlWriter w = XmlWriter.Create(xml, new XmlWriterSettings { Indent = true, Encoding = Encoding.Unicode }))
            {
                const string ns = "http://schemas.microsoft.com/windows/2004/02/mit/task";
                w.WriteStartElement("Task", ns); w.WriteAttributeString("version", "1.3");
                w.WriteStartElement("Triggers"); w.WriteStartElement("LogonTrigger");
                w.WriteElementString("Enabled", "true"); w.WriteElementString("UserId", sid);
                w.WriteElementString("Delay", "PT15S"); w.WriteEndElement(); w.WriteEndElement();
                w.WriteStartElement("Principals"); w.WriteStartElement("Principal"); w.WriteAttributeString("id", "Owner");
                w.WriteElementString("UserId", sid); w.WriteElementString("LogonType", "InteractiveToken");
                w.WriteElementString("RunLevel", "HighestAvailable"); w.WriteEndElement(); w.WriteEndElement();
                w.WriteStartElement("Settings"); w.WriteElementString("MultipleInstancesPolicy", "IgnoreNew");
                w.WriteElementString("DisallowStartIfOnBatteries", "false");
                w.WriteElementString("StopIfGoingOnBatteries", "false");
                w.WriteElementString("ExecutionTimeLimit", "PT0S"); w.WriteEndElement();
                w.WriteStartElement("Actions"); w.WriteAttributeString("Context", "Owner"); w.WriteStartElement("Exec");
                w.WriteElementString("Command", executable); w.WriteElementString("Arguments", "--auto");
                w.WriteElementString("WorkingDirectory", Path.GetDirectoryName(executable));
                w.WriteEndElement(); w.WriteEndElement(); w.WriteEndElement();
            }
            try { RunSchtasks("/Create /TN \"" + TaskName + "\" /XML \"" + xml + "\" /F"); }
            finally { if (File.Exists(xml)) File.Delete(xml); }
        }

        private static void DeleteTaskIfExists()
        {
            object service = null, folder = null;
            try
            {
                Type t = Type.GetTypeFromProgID("Schedule.Service", true);
                service = Activator.CreateInstance(t);
                t.InvokeMember("Connect", BindingFlags.InvokeMethod, null, service, new object[0]);
                folder = t.InvokeMember("GetFolder", BindingFlags.InvokeMethod, null, service, new object[] { "\\" });
                folder.GetType().InvokeMember("DeleteTask", BindingFlags.InvokeMethod, null, folder,
                    new object[] { TaskName, 0 });
            }
            catch (TargetInvocationException ex)
            {
                COMException cause = ex.InnerException as COMException;
                if (cause == null || cause.ErrorCode != unchecked((int)0x80070002)) throw;
                // Exactly FILE_NOT_FOUND is already disabled; permission and other errors still fail.
            }
            catch (COMException ex)
            {
                if (ex.ErrorCode != unchecked((int)0x80070002)) throw;
            }
            finally
            {
                try { ReleaseCom(folder); } finally { ReleaseCom(service); }
            }
        }

        private static void RunSchtasks(string arguments)
        {
            ProcessStartInfo info = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.System), "schtasks.exe"), arguments);
            info.UseShellExecute = false;
            info.CreateNoWindow = true;
            info.RedirectStandardOutput = true;
            info.RedirectStandardError = true;
            using (Process p = Process.Start(info))
            {
                string result = p.StandardOutput.ReadToEnd();
                string error = p.StandardError.ReadToEnd();
                p.WaitForExit();
                if (p.ExitCode != 0) throw new InvalidOperationException(result + "\r\n" + error);
            }
        }
    }
}

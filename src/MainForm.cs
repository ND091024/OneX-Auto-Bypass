using System;
using System.Drawing;
using System.IO;
using System.Diagnostics;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Oxp3AutoBypass
{
    internal sealed partial class MainForm : Form
    {
        private WindowsHardware hardware;
        private DeviceIdentity detectedDevice;
        private readonly NumericUpDown targetInput = new NumericUpDown();
        private readonly Button saveTarget = new Touch();
        private readonly ChargePolicy policy = new ChargePolicy();
        private readonly StartupWaitPolicy startupWait = new StartupWaitPolicy();
        private readonly Stopwatch startupClock = Stopwatch.StartNew();
        // Only the serialized worker touches startupWait. UI power/exit events invalidate its epoch.
        private int startupCancellationGeneration;
        private int startupWaitGeneration;
        private TimeSpan startupDeadline;
        private bool startupWaitActive;
        private bool autoHideRequested;
        private string startupReport = AppLang.T(404,"로그인 자동 시작으로 실행되지 않았습니다.");
        private string startupTaskDescription = AppLang.T(405,"예약 작업 정보 확인 전");
        private readonly AppSettings settings;
        private readonly bool autoLaunch;
        private readonly bool previousUnclean;
        private HardwareReading latest;
        private bool busy;
        private bool startupQueued;
        private volatile bool exiting;
        private bool exitReady;
        private bool finishingExit;
        private bool explicitExit;
        private bool showRequested;
        private string windowAccessStatus = AppLang.T(406,"창 호출 준비 중");
        private bool runIntent;
        private bool resumeWanted;
        private string beforeSleep = AppLang.T(407,"미기록");
        private string afterSleep = AppLang.T(407,"미기록");
        private volatile bool suspendPending;
        private volatile bool resumePending;
        private int calibrationStep;
        private string calibrationFingerprint;
        private string calibrationBinding;
        private string message = AppLang.T(408,"읽기 전용 진단을 준비합니다.");
        private string lastLoggedMessage;
        private string lastWriteReport = AppLang.T(409,"이번 실행에서 자동 전환을 시도하지 않았습니다.");
        private string lastConsoleReport = AppLang.T(410,"아직 대조하지 않았습니다. ‘콘솔 표시 대조’를 누르세요.");
        private readonly string consolePath = ConsoleState.DefaultPath;
        private string lastConsoleError = "";
        private readonly string consoleLease = Path.Combine(AppState.Folder, "console-sync.db");
        private string syncReport = "";
        private bool? retryConsoleMode;
        private int retriesLeft;
        private TimeSpan nextConsoleCheck;
        private readonly ProcessDiagnostics resources = new ProcessDiagnostics();
        private Icon appIcon;
        private Icon trayIcon;
        private ContextMenuStrip trayMenu;
        private bool uiResourcesDisposed;
        private readonly Label deviceLabel = new Label();
        private readonly Label valuesLabel = new Label();
        private readonly Label calibrationLabel = new Label();
        private readonly Label statusLabel = new Label();
        private readonly TextBox details = new TextBox();
        private readonly Button refreshButton = new Touch();
        private readonly Button calibrateButton = new Touch();
        private readonly Button startButton = new Touch();
        private readonly Button stopButton = new Touch();
        private readonly LoginSwitch startupButton = new LoginSwitch();
        private bool? registered;
        private bool savingLogin;
        private readonly Button consoleButton = new Touch();
        private readonly NotifyIcon tray = new NotifyIcon();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();

        public MainForm(bool auto)
        {
            autoLaunch = auto;
            settings = AppState.Load();
            settings.TargetPercent = ChargePolicy.LoadTarget(settings.TargetPercent, settings.Matched95Migrated);
            settings.Matched95Migrated = true;
            policy.SetTarget(settings.TargetPercent);
            startupWait.RequiredLimit = policy.RequiredLimit;
            previousUnclean = settings.LastSessionUnclean;
            settings.LastSessionUnclean = true;
            AppState.Save(settings);
            Text = "OneX Auto Bypass " + BuildInfo.Version + AppLang.T(411," — 터치 설정");
            Font = new Font("Segoe UI", 10F);
            ClientSize = new Size(1024, 680);
            MinimumSize = new Size(800, 540);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            BuildUi();
            VisibleChanged += delegate { UpdateUi(); };
            Resize += delegate {
                if (WindowState == FormWindowState.Minimized && Visible && !exiting) HideToTray();
                else UpdateUi();
            };
            timer.Interval = 10000;
            timer.Tick += async delegate {
                if (busy || exiting) return;
                if (NeedsPoll()) await Work(Poll);
                else if (Visible) UpdateUi();
            };
            FormClosing += OnFormClosing;
        }

        protected override void SetVisibleCore(bool value)
        {
            if (value && !startupQueued)
            {
                startupQueued = true;
                if (!IsHandleCreated) CreateHandle();
                BeginInvoke(new Action(InitializeController));
            }
            base.SetVisibleCore(value && (!autoLaunch || showRequested));
        }

        private async void InitializeController()
        {
            if (IsDisposed || Disposing || exiting) return;
            await Work(delegate
            {
                startupTaskDescription = AppState.ReadStartupDescription(out registered);
                AppState.Log("STARTUP_TASK " + startupTaskDescription);
                if (!autoLaunch || !settings.AutomaticOnLogin || !settings.ManualStartConfirmed037 || previousUnclean)
                {
                    message = previousUnclean ? AppLang.T(412,"이전 비정상 종료 · OneXConsole에서 OFF 확인 후 직접 시작하세요.") :
                        AppLang.T(413,"감시 대기 · 기존 사용자는 자동 감시 시작, 최초 사용자는 읽기 / 다시 연결을 누르세요.");
                    if (autoLaunch) startupReport = message;
                    AppState.Log("IDLE No hardware connection");
                    return;
                }
                Connect();
                ReadLatest();
                message = !latest.Sample.ReadSucceeded ? AppLang.T(414,"기기 읽기 실패: ") + latest.Error :
                    previousUnclean ? AppLang.T(415,"이전 실행이 정상 종료되지 않았습니다. 기기 상태를 확인한 뒤 수동으로 시작하세요.") :
                    AppLang.T(416,"기기 확인 완료. 현재 상태에서 자동 감시를 시작할 수 있습니다.");
                if (IsConsoleSyncDevice() && File.Exists(consoleLease) && latest.Sample.ReadSucceeded && latest.Sample.BypassMode == 0)
                    SyncConsole(false, true);
                BeginAutomaticStart();
            });
            if (!IsDisposed && !Disposing && !exiting) timer.Start();
        }

        private void BuildUi()
        {
            targetInput.Minimum = ChargePolicy.MinimumTarget;
            targetInput.Maximum = ChargePolicy.FullChargePercent;
            targetInput.Value = policy.TargetPercent;
            ConfigureButton(saveTarget, AppLang.T(419,"기준 저장"), async delegate {
                int value = (int)targetInput.Value;
                await Work(delegate {
                    if (startupWaitActive || ((policy.Status == PolicyStatus.Monitoring || policy.OwnsBypass) &&
                        ChargePolicy.LimitFor(value) != policy.RequiredLimit))
                        throw new InvalidOperationException(AppLang.T(420,"자동 감시를 중지하고 기준을 저장한 뒤 OneXConsole 상한을 맞춰 주세요."));
                    int previous = settings.TargetPercent;
                    settings.TargetPercent = value;
                    try { AppState.Save(settings); }
                    catch { settings.TargetPercent = previous; throw; }
                    policy.SetTarget(value);
                    startupWait.RequiredLimit = policy.RequiredLimit;
                    message = AppLang.T(421,"전환 기준 저장: ") + value + AppLang.T(422,"% 이상 ON / ") + policy.ReleasePercent + AppLang.T(423,"% 이하 해제 · 콘솔 상한 ") + policy.RequiredLimit + AppLang.T(424,"% 필요");
                    AppState.Log(message);
                });
            });
            var languageBox=new System.Windows.Forms.ComboBox { DropDownStyle=System.Windows.Forms.ComboBoxStyle.DropDownList, Width=160, AccessibleName="Language" };
            languageBox.Items.AddRange(AppLang.Names);
            languageBox.SelectedIndex=AppLang.Saved;
            languageBox.SelectionChangeCommitted += delegate {
                try { System.Windows.Forms.MessageBox.Show(this,AppLang.Save(languageBox.SelectedIndex),"Language"); }
                catch(System.Exception err) { System.Windows.Forms.MessageBox.Show(this,err.Message,"Language"); }
            };
            ConfigureButton(refreshButton, AppLang.T(425,"읽기 / 다시 연결"), async delegate { await Work(delegate {
                CancelAutomaticStart(AppLang.T(426,"사용자가 다시 연결하여 자동 시작 대기를 취소했습니다."));
                Connect(); ReadLatest();
                message = latest.Sample.ReadSucceeded ? AppLang.T(427,"읽기 완료. 배터리 설정을 변경하지 않았습니다.") : AppLang.T(414,"기기 읽기 실패: ") + latest.Error; }); });
            ConfigureButton(calibrateButton, AppLang.T(428,"현재 OFF 확인 (1/3)"), async delegate {
                if(calibrationStep==0 && IsCalibrated() &&
                    MessageBox.Show(this,L("기존 보정 대신 최초 확인을 다시 진행할까요? 기존 보정을 사용하려면 아니요를 누르세요.|Repeat calibration? Choose No to keep using the previous calibration.|初回確認をやり直しますか？|重新校准？|¿Repetir la calibración?|Refazer a calibração?|Kalibrierung wiederholen?|Recommencer la calibration ?"),Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                if(!busy && !exiting && calibrateButton.Enabled)await Work(Calibrate);
            });
            ConfigureButton(consoleButton, AppLang.T(429,"콘솔 표시 대조"), async delegate
            {
                string comparison = null;
                await Work(delegate { comparison = CompareConsoleState(); });
                if (!String.IsNullOrEmpty(comparison) && !exiting)
                    MessageBox.Show(this, comparison, AppLang.T(430,"OneXConsole 표시 대조"), MessageBoxButtons.OK, MessageBoxIcon.Information);
            });
            ConfigureButton(startButton, AppLang.T(107,"자동 감시 시작"), async delegate { await Work(StartMonitoring); });
            ConfigureButton(stopButton, AppLang.T(121,"자동 감시 중지"), async delegate { await Work(StopMonitoring); });
            ConfigureButton(startupButton, LoginTitle(), async delegate
            {
                if(busy || exiting || savingLogin)return;
                bool enable=!settings.AutomaticOnLogin;
                if(registered!=settings.AutomaticOnLogin){
                    var answer=MessageBox.Show(this,L("로그인 자동 시작을 켤까요? 예는 켜기, 아니요는 끄기입니다.|Enable startup? Yes enables it, No disables it.|自動起動を有効にしますか？ はいで有効、いいえで無効。|启用登录启动？是为开启，否为关闭。|¿Activar el inicio? Sí activa y No desactiva.|Ativar início? Sim ativa, Não desativa.|Autostart aktivieren? Ja aktiviert, Nein deaktiviert.|Activer le démarrage ? Oui active, Non désactive."),LoginTitle(),MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button3);
                    if(answer==DialogResult.Cancel || busy || exiting)return;
                    enable=answer==DialogResult.Yes;
                }
                savingLogin=true;
                try {
                await Work(delegate
                {
                    if (!enable) CancelAutomaticStart(AppLang.T(432,"로그인 자동 시작을 꺼서 이번 자동 시작 대기도 취소했습니다."));
                    bool previous=settings.AutomaticOnLogin;
                    try {
                        AppState.SetStartup(enable);
                        settings.AutomaticOnLogin=enable;
                        AppState.Save(settings);
                    } catch {
                        settings.AutomaticOnLogin=previous;
                        throw;
                    } finally {
                        startupTaskDescription=AppState.ReadStartupDescription(out registered);
                    }
                    if(registered!=enable)throw new InvalidOperationException(LoginTitle()+" · "+LoginState(enable,registered,false));
                    AppState.Log("STARTUP_TASK " + startupTaskDescription);
                    if(enable && !settings.ManualStartConfirmed037)
                        message=LoginTitle()+" · "+LoginState(true,true,false)+"  /  "+AppLang.T(433,"최초 확인을 마치고 자동 감시 시작을 한 번 눌러 주세요.");
                    else message = enable ? AppLang.T(434,"현재 Windows 계정의 로그인 자동 시작을 등록했습니다.") : AppLang.T(435,"로그인 자동 시작을 해제했습니다.");
                });
                } finally {savingLogin=false;if(!IsDisposed && !Disposing)UpdateUi();}
            });
            Button logs = new Touch(); ConfigureButton(logs, AppLang.T(436,"로그 파일 열기"), delegate { OpenLog(); });
            Button copy = new Touch(); ConfigureButton(copy, AppLang.T(437,"진단 내용 복사"), delegate { CopyDiagnostics(); });
            Button hide = new Touch(); ConfigureButton(hide, AppLang.T(438,"창 숨기기 · 감시 유지"), delegate { HideToTray(); });
            Button quit = new Touch(); ConfigureButton(quit, AppLang.T(439,"프로그램 종료"), delegate { ConfirmExit(); });
            using (Stream iconStream = typeof(MainForm).Assembly.GetManifestResourceStream("Oxp3AutoBypass.AppIcon.ico"))
            {
                if (iconStream == null) throw new InvalidOperationException(AppLang.T(440,"앱 아이콘 리소스를 찾지 못했습니다."));
                appIcon = new Icon(iconStream);
            }
            ShowIcon = true; Icon = appIcon;
            BuildDashboard(languageBox, logs, copy, hide, quit);
            trayIcon = new Icon(appIcon, SystemInformation.SmallIconSize);
            tray.Icon = trayIcon; tray.Text = "OneX Auto Bypass"; tray.Visible = true;
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add(AppLang.T(441,"창 열기"), null, delegate { ShowWindow(); });
            trayMenu.Items.Add(AppLang.T(436,"로그 파일 열기"), null, delegate { OpenLog(); });
            trayMenu.Items.Add(AppLang.T(437,"진단 내용 복사"), null, delegate { CopyDiagnostics(); });
            trayMenu.Items.Add(AppLang.T(111,"종료"), null, delegate { ConfirmExit(); }); tray.ContextMenuStrip = trayMenu;
            tray.DoubleClick += delegate { ShowWindow(); };
        }

        private static void ConfigureButton(Button b, string text, EventHandler click)
        {
            b.Text = text; b.Click += click;
        }

        private void HideToTray() { Hide(); resources.Reset(); AppState.Log("WINDOW_HIDDEN (monitoring unchanged)"); }

        protected override bool ShowWithoutActivation { get { return true; } }

        private void ShowWindow()
        {
            if (exiting || exitReady) return;
            showRequested = true;
            if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
            if (!Visible) Show();
            AppState.Log("WINDOW_SHOW manual request (monitoring unchanged)");
            UpdateUi();
        }

        private void OpenLog()
        {
            try
            {
                AppState.Log("DIAGNOSTIC_REQUEST" + Environment.NewLine + BuildDiagnosticText());
                if (!File.Exists(AppState.LogPath))
                    throw new IOException(AppLang.T(442,"로그 파일을 만들거나 찾지 못했습니다.\r\n") + AppState.LastLogError);
                Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "notepad.exe"),
                    "\"" + AppState.LogPath + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, AppLang.T(443,"로그 파일을 열지 못했습니다.\r\n") + AppState.LogPath + "\r\n\r\n" +
                    ex.Message + AppLang.T(444,"\r\n\r\n‘진단 내용 복사’를 눌러 표시 내용을 공유해 주세요."),
                    "OneX Auto Bypass", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            UpdateUi();
        }

        private void CopyDiagnostics()
        {
            try
            {
                Clipboard.SetText("OneX Auto Bypass " + BuildInfo.Version + Environment.NewLine +
                    (detectedDevice == null ? AppLang.T(445,"기기 식별 없음") : detectedDevice.ToString()) + Environment.NewLine +
                    BuildDiagnosticText());
                MessageBox.Show(this, AppLang.T(446,"진단 내용을 복사했습니다. 대화창에 붙여 넣어 주세요.\r\n") +
                    AppLang.T(447,"로그 파일이 없어도 현재 읽기 결과와 저장 경로를 확인할 수 있습니다."), "OneX Auto Bypass");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, AppLang.T(448,"복사하지 못했습니다: ") + ex.Message +
                    AppLang.T(449,"\r\n앱의 진단 내용이 보이도록 화면을 촬영해 주세요."), "OneX Auto Bypass");
            }
        }

        private string BuildDiagnosticText()
        {
            string reading = AppLang.T(450,"최근 기기 읽기: 아직 없음");
            HardwareReading snapshot = latest;
            if (snapshot != null)
            {
                ChargeSample s = snapshot.Sample;
                reading = AppLang.T(451,"최근 기기 읽기: ") + s.TimestampUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss") +
                    (s.ReadSucceeded ? AppLang.T(452," 성공") : AppLang.T(453," 실패 — 현재 상태 미확인")) +
                    AppLang.T(454," | 배터리=") + s.BatteryPercent + "% AC=" + s.Ac + " EC=" + s.BypassMode +
                    AppLang.T(455," 충전 상한=") + s.ChargeLimitPercent + "%";
            }
            return AppState.RuntimeDescription + Environment.NewLine +
                AppLang.T(456,"절전 진입 전 ") + beforeSleep + Environment.NewLine +
                AppLang.T(457,"복귀 직후 ") + afterSleep + Environment.NewLine +
                startupTaskDescription + Environment.NewLine +
                AppLang.T(458,"이번 로그인 자동 시작: ") + startupReport + Environment.NewLine +
                AppLang.T(459,"이전 실행 비정상 종료 기록: ") + previousUnclean + Environment.NewLine +
                AppLang.T(460,"지원 대상: APEX / OXP3 / X2 Mini / X2 Mini Pro") + Environment.NewLine +
                (hardware == null ? AppLang.T(461,"제어 경로: 연결되지 않음") : hardware.MethodDescription) + Environment.NewLine +
                AppLang.T(462,"보정 프로필: ") + (IsCalibrated() ? AppLang.T(463,"현재 기기와 일치") : AppLang.T(464,"최초 확인 필요")) + Environment.NewLine +
                AppLang.T(465,"로그 파일: ") + AppState.LogPath + Environment.NewLine +
                (String.IsNullOrEmpty(AppState.LastLogError) ? AppLang.T(466,"로그 저장: 최근 기록 성공") :
                    AppLang.T(467,"로그 저장 실패: ") + AppState.LastLogError) + Environment.NewLine +
                AppLang.T(468,"정책 상태: ") + policy.Status + AppLang.T(469," | 앱이 켠 ON 소유: ") + policy.OwnsBypass + Environment.NewLine +
                (policy.Status == PolicyStatus.Paused ? AppLang.T(470,"일시 중지된 당시 사유: ") : AppLang.T(471,"정책 설명: ")) +
                    policy.StatusReason + Environment.NewLine + reading + Environment.NewLine +
                AppLang.T(472,"최근 전환: ") + lastWriteReport + Environment.NewLine +
                AppLang.T(473,"백그라운드 동기화: ") + syncReport + Environment.NewLine + AppLang.T(474,"콘솔 DB: ") + consolePath + Environment.NewLine +
                AppLang.T(475,"최근 저장 오류: ") + (lastConsoleError.Length == 0 ? AppLang.T(476,"없음") : lastConsoleError) + Environment.NewLine + AppLang.T(477,"OneXConsole 대조: ") + lastConsoleReport + Environment.NewLine + resources.Summary + Environment.NewLine +
                AppLang.T(478,"자원 수치는 본체만 포함합니다. 창이 보일 때만 갱신하며 CPU는 전체 논리 CPU 기준의 평균입니다.") + Environment.NewLine +
                windowAccessStatus + Environment.NewLine + AppLang.T(479,"X: 창 숨기기 / 프로그램 종료: 감시 종료") + Environment.NewLine +
                (snapshot == null || String.IsNullOrEmpty(snapshot.Error) ? "" : AppLang.T(480,"읽기 오류: ") + snapshot.Error + Environment.NewLine) +
                (busy ? AppLang.T(481,"현재 기기 작업 처리 중입니다. 최근 완료한 읽기 결과를 표시합니다.") : DisplayedStatus()) +
                Environment.NewLine + AppLang.T(482,"최근 작업 안내 기록: ") + message;
        }

        private void RequestExit()
        {
            Interlocked.Increment(ref startupCancellationGeneration);
            explicitExit = true; Close();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            windowAccessStatus = WindowAccess.Register(Handle);
            AppState.Log("WINDOW_ACCESS " + windowAccessStatus);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            WindowAccess.Unregister(Handle);
            base.OnHandleDestroyed(e);
        }

        private async Task Work(Action action)
        {
            if (busy) return;
            busy = true; UpdateUi();
            try { await Task.Run(action); }
            catch (Exception ex)
            {
                if (startupWaitActive) CancelAutomaticStart(AppLang.T(483,"기기 처리 오류로 자동 시작 대기를 중단했습니다."));
                message = ex.Message; AppState.Log("ERROR " + ex);
                if (action == (Action)StartMonitoring && !exiting && !IsDisposed) MessageBox.Show(this,message,startButton.Text,MessageBoxButtons.OK,MessageBoxIcon.Warning);
                if (action == (Action)Calibrate && !exiting && !IsDisposed)
                    MessageBox.Show(this, message, calibrateButton.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            finally
            {
                busy = false; UpdateUi();
                if (autoHideRequested)
                {
                    autoHideRequested = false;
                    if (!IsDisposed && !Disposing && autoLaunch && !showRequested && !exiting &&
                        policy.Status == PolicyStatus.Monitoring)
                        HideToTray();
                }
                if (!IsDisposed && !Disposing && IsHandleCreated && exiting && !exitReady && !finishingExit)
                    BeginInvoke(new Action(Close));
            }
        }

        private void Connect()
        {
            Reconnect(false);
        }

        private void Reconnect(bool afterResume)
        {
            if (policy.Status == PolicyStatus.Monitoring && !afterResume)
                throw new InvalidOperationException(AppLang.T(484,"재연결 전에 자동 감시를 중지하세요."));
            detectedDevice = DeviceIdentity.Read();
            WindowsHardware candidate = new WindowsHardware(detectedDevice);
            if (policy.OwnsBypass && (hardware == null ||
                candidate.Device.Fingerprint != hardware.Device.Fingerprint ||
                candidate.Device.Fingerprint != settings.CalibratedFingerprint ||
                candidate.Device.Profile.Binding != hardware.Device.Profile.Binding))
            {
                candidate.Dispose();
                throw new InvalidOperationException(AppLang.T(485,"소유한 바이패스가 있는 동안 기기 정보가 바뀌었습니다. OneXConsole에서 확인하세요."));
            }
            if (hardware != null) hardware.Dispose();
            hardware = candidate; latest = null;
            AppState.Log(hardware.Device.ToString()); AppState.Log(hardware.MethodDescription);
            if (afterResume || calibrationFingerprint != hardware.Device.Fingerprint ||
                calibrationBinding != hardware.Device.Profile.Binding) calibrationStep = 0;
        }

        private bool IsCalibrated()
        {
            return hardware != null && CalibrationRules.Matches(hardware.Device.Profile,
                hardware.Device.Fingerprint, settings.CalibratedFingerprint, settings.CalibratedAtUtc,
                settings.CalibratedProfileBinding);
        }

        private void ReadLatest()
        {
            if (hardware == null) throw new InvalidOperationException(AppLang.T(486,"읽기 / 다시 연결을 먼저 누르세요."));
            latest = hardware.Read();
            if (!latest.Sample.ReadSucceeded) AppState.Log("READ FAILED " + latest.Error);
        }

        private bool IsConsoleSyncDevice()
        {
            return hardware != null && hardware.Device.Profile.Id == "oxp3" && IsCalibrated();
        }

        private void ReportConsoleSync(string text)
        {
            if (syncReport != text) AppState.Log("CONSOLE_SYNC " + text);
            syncReport = text;
        }

        private void SyncConsole(bool on, bool newAttempt)
        {
            if (!IsConsoleSyncDevice()) return;
            if (newAttempt) retriesLeft = 2;
            retryConsoleMode = null;
            nextConsoleCheck = startupClock.Elapsed + TimeSpan.FromSeconds(30);
            try
            {

                string summary = ConsoleUser.Run(delegate {
                    return ConsolePreference.Sync(consolePath, consoleLease, hardware.Device.Fingerprint, on, policy.RequiredLimit);
                });
                lastConsoleError = "";
                ReportConsoleSync(summary);
            }
            catch (Exception ex)
            {
                lastConsoleError = ex.Message;
                ReportConsoleSync(AppLang.T(487,"콘솔 저장 미확인 · ") + lastConsoleError);
                if (retriesLeft > 0) { retryConsoleMode = on; retriesLeft--; }
            }
        }

        private int? ReadConsole(out string reason)
        {
            if (!IsConsoleSyncDevice()) return ConsoleState.ReadFile(consolePath, out reason);
            string detail = "";
            try
            {
                int? mode = ConsoleUser.Run(delegate { return ConsoleState.ReadFile(consolePath, out detail); });
                reason = detail;
                return mode;
            }
            catch (Exception ex)
            {
                reason = AppLang.T(488,"설정 파일 접근 준비 실패 · ") + ex.Message;
                return null;
            }
        }

        private void ObserveConsoleSync()
        {
            if (!IsConsoleSyncDevice() || !latest.Sample.ReadSucceeded || startupClock.Elapsed < nextConsoleCheck) return;
            if (retryConsoleMode.HasValue)
            {
                bool wanted = retryConsoleMode.Value;
                if (latest.Sample.BypassMode == (wanted ? 1 : 0) && (!wanted || policy.OwnsBypass))
                    SyncConsole(wanted, false);
                else retryConsoleMode = null;
                return;
            }
            if (!policy.OwnsBypass || latest.Sample.BypassMode != 1) return;
            nextConsoleCheck = startupClock.Elapsed + TimeSpan.FromMinutes(1);
            string reason;
            int? value = ReadConsole(out reason);
            ReportConsoleSync(value == 1 ? AppLang.T(363,"콘솔 저장 ON 확인") : value.HasValue ?
                AppLang.T(365,"콘솔 저장 설정 불일치 · 외부 설정 유지") : AppLang.T(487,"콘솔 저장 미확인 · ") + reason);
        }

        private string CompareConsoleState()
        {
            if (hardware == null) throw new InvalidOperationException(AppLang.T(489,"기기를 연결한 뒤 다시 시도하세요."));
            string reason;
            int? stored = ReadConsole(out reason);
            if (!stored.HasValue && IsConsoleSyncDevice())
            {
                string controllerDetail;
                int? controllerValue = ConsoleState.ReadFile(consolePath, out controllerDetail);
                reason += controllerValue.HasValue ?
                    AppLang.T(490,"\r\n같은 경로의 관리자 읽기 결과: ") + ConsoleState.DescribeStored(controllerValue) :
                    AppLang.T(491,"\r\n같은 경로의 관리자 읽기도 실패: ") + controllerDetail;
            }
            // This optional diagnostic read never grants permission to update the DB.
            // This call does not feed policy, alter vendor settings, or issue any EC write.
            ReadLatest();
            ChargeSample sample = latest.Sample;
            string console = ConsoleState.DescribeStored(stored);
            string ec = sample.ReadSucceeded ? ConsoleState.DescribeEc(sample.BypassMode) : AppLang.T(492,"읽기 실패");
            string charging = !latest.WindowsCharging.HasValue ? AppLang.T(493,"확인 불가") :
                latest.WindowsCharging.Value ? AppLang.T(494,"충전 중") : AppLang.T(495,"충전 중으로 보고되지 않음");
            string status = ConsoleState.Compare(sample, stored);
            lastConsoleReport = DateTime.Now.ToString("HH:mm:ss") + " " + status + " | EC " + ec + AppLang.T(496," | 저장값 ") + console +
                " | Windows " + charging;
            AppState.Log("CONSOLE_COMPARE " + lastConsoleReport + " | " + reason);
            return status + AppLang.T(497,"\r\n\r\n기기 바이패스 모드: ") + ec + AppLang.T(498,"\r\nOneXConsole 저장 설정: ") + console +
                AppLang.T(499,"\r\nWindows 충전 표시: ") + charging + "\r\n\r\n" + reason +
                AppLang.T(500,"\r\n설정 파일: ") + consolePath +
                (lastConsoleError.Length == 0 ? "" : AppLang.T(501,"\r\n최근 저장 오류: ") + lastConsoleError) +
                AppLang.T(502,"\r\n충전 상한에서는 충전 표시만으로 외부 전원 직결 여부를 판단할 수 없습니다.");
        }

        private void Calibrate()
        {
            CancelAutomaticStart(AppLang.T(503,"사용자가 최초 확인을 선택하여 자동 시작 대기를 취소했습니다."));
            if (policy.Status == PolicyStatus.Monitoring || policy.OwnsBypass)
                throw new InvalidOperationException(AppLang.T(504,"자동 감시를 먼저 중지하세요."));
            int expected = calibrationStep == 1 ? 1 : 0;
            ChargeSample s;
            for (int attempt = 0; ; attempt++)
            {
                ReadLatest();
                s = latest.Sample;
                if (!s.ReadSucceeded) throw new InvalidOperationException(latest.Error);
                if (s.ChargeLimitPercent != policy.RequiredLimit) throw new InvalidOperationException(AppLang.T(505,"OneXConsole에서 충전 상한을 ") + policy.RequiredLimit + AppLang.T(506,"%로 설정하세요."));
                if (s.Ac != AcState.Connected || s.BatteryPercent < 0)
                    throw new InvalidOperationException(AppLang.T(507,"충전기를 연결한 상태에서 최초 확인을 진행하세요."));
                AppState.Log("CALIBRATION step=" + (calibrationStep+1) + " EC=" + s.BypassMode +
                    " expected=" + expected + " limit=" + s.ChargeLimitPercent + " attempt=" + (attempt+1));
                if (attempt >= 3 || s.BypassMode == expected || (s.BypassMode != 0 && s.BypassMode != 1)) break;
                System.Threading.Thread.Sleep(400);
            }
            if (s.BypassMode != expected)
            {
                string detail = "EC "+ConsoleState.DescribeEc(s.BypassMode);
                if(hardware.Device.Profile.Id=="oxp3"){
                    string reason;
                    int? stored=ReadConsole(out reason);
                    detail+=" / OneXConsole "+ConsoleState.DescribeStored(stored);
                    lastConsoleReport=detail;
                    AppState.Log("CALIBRATION_COMPARE "+detail+" "+reason);
                }
                message = detail+"\r\n"+(expected==1 ? AppLang.T(571,"2/3. OneXConsole에서 ‘절전·종료 시 해제’ ON을 선택하세요.") : AppLang.T(572,"OneXConsole에서 OFF를 선택하세요."));
                AppState.Log(message);
                return;
            }
            if (calibrationStep == 0)
            {
                // Keep the last completed calibration until all three observations succeed.
                calibrationFingerprint = hardware.Device.Fingerprint;
                calibrationBinding = hardware.Device.Profile.Binding;
            }
            else if (calibrationFingerprint != hardware.Device.Fingerprint ||
                calibrationBinding != hardware.Device.Profile.Binding)
            {
                calibrationStep = 0; throw new InvalidOperationException(AppLang.T(511,"기기 정보가 바뀌었습니다. 처음부터 확인하세요."));
            }
            calibrationStep++;
            AppState.Log("CALIBRATION (no battery-setting write) profile=" + hardware.Device.Profile.Id +
                " step=" + calibrationStep + " EC=" + s.BypassMode);
            if (calibrationStep == 3)
            {
                string oldId=settings.CalibratedFingerprint,oldBinding=settings.CalibratedProfileBinding,oldAt=settings.CalibratedAtUtc;
                settings.CalibratedFingerprint=calibrationFingerprint;
                settings.CalibratedProfileBinding=calibrationBinding;
                settings.CalibratedAtUtc=DateTime.UtcNow.ToString("o");
                try { AppState.Save(settings); }
                catch {
                    settings.CalibratedFingerprint=oldId;settings.CalibratedProfileBinding=oldBinding;
                    settings.CalibratedAtUtc=oldAt;calibrationStep=2;throw;
                }
                message = AppLang.T(512,"수동 OFF → ON → OFF 대조 완료. 이제 자동 감시를 시작할 수 있습니다.");
                calibrationStep = 0;
            }
            else message = AppLang.T(513,"확인했습니다. 다음 안내에 따라 OneXConsole에서 수동 전환하세요.");
        }

        private void StartMonitoring()
        {
            CancelAutomaticStart(AppLang.T(514,"사용자가 직접 자동 감시 시작을 선택했습니다."));
            if (hardware == null) { suspendPending = resumePending = false; Connect(); }
            if (IsConsoleSyncDevice() && File.Exists(consoleLease))
            {
                ReadLatest();
                if (latest.Sample.ReadSucceeded && latest.Sample.BypassMode == 0) SyncConsole(false, true);
            }
            StartMonitoringCore(false);
            if (!settings.ManualStartConfirmed037)
            {
                settings.ManualStartConfirmed037 = true;
                try { AppState.Save(settings); }
                catch
                {
                    settings.ManualStartConfirmed037 = false;
                    StopMonitoring();
                    throw;
                }
            }
        }

        private void StartMonitoringCore(bool automatic)
        {
            if (exiting || suspendPending || resumePending)
                throw new InvalidOperationException(AppLang.T(515,"전원 상태 변경 또는 종료를 처리 중입니다. 처리가 끝난 뒤 다시 시작하세요."));
            if (automatic) RequireAutomaticStartConditions();
            if (!IsCalibrated()) throw new InvalidOperationException(AppLang.T(516,"먼저 아래에서 충전 바이패스 OFF → ON → OFF 최초 확인을 완료하세요."));
            // Revalidate SMBIOS at each explicit arm (including login/resume).
            DeviceIdentity current = DeviceIdentity.Read();
            if (!current.Supported || current.Profile.Binding != hardware.Device.Profile.Binding ||
                !CalibrationRules.Matches(current.Profile, current.Fingerprint, settings.CalibratedFingerprint,
                    settings.CalibratedAtUtc, settings.CalibratedProfileBinding))
                throw new InvalidOperationException(AppLang.T(517,"기기 또는 BIOS 정보가 변경됐습니다. 다시 연결하고 최초 확인을 진행하세요."));
            ReadLatest();
            if (automatic) RequireAutomaticStartConditions();
            string reason;
            if (!policy.TryArm(latest.Sample, out reason))
                throw new InvalidOperationException(AppLang.T(518,"감시 시작 당시 조건을 충족하지 못했습니다: ") + reason);
            if (automatic && (!CanContinueAutomaticStart() || startupClock.Elapsed >= startupDeadline))
            {
                // TryArm acquired no ownership and performed no I/O. Cancel this newly armed policy.
                policy.Stop(latest.Sample);
                throw new InvalidOperationException(AppLang.T(519,"전원 상태 변경 또는 사용자 요청으로 자동 시작을 취소했습니다."));
            }
            runIntent = true; resumeWanted = false;
            message = AppLang.T(520,"감시 중: Windows 잔량 ") + policy.TargetPercent + AppLang.T(521,"% 이상을 10초 간격으로 3회 확인하면 전환합니다.");
            AppState.Log("ARMED");
        }

        private void BeginAutomaticStart()
        {
            if (!autoLaunch || !settings.AutomaticOnLogin) return;
            if (previousUnclean)
            {
                startupReport = AppLang.T(522,"이전 비정상 종료 기록으로 자동 시작하지 않았습니다. 상태를 확인한 뒤 수동으로 시작하세요.");
                return;
            }
            if (!IsCalibrated())
            {
                startupReport = AppLang.T(523,"현재 기기와 일치하는 최초 확인이 없어 자동 시작하지 않았습니다.");
                return;
            }
            startupWaitGeneration = Thread.VolatileRead(ref startupCancellationGeneration);
            if (startupWaitGeneration != 0 || exiting || suspendPending || resumePending)
            {
                startupReport = AppLang.T(524,"시작 준비 중 전원 상태 변경 또는 종료 요청이 있어 자동 시작하지 않았습니다.");
                return;
            }
            TimeSpan beganAt = startupClock.Elapsed;
            startupDeadline = beganAt + TimeSpan.FromSeconds(StartupWaitPolicy.TimeoutSeconds);
            startupWait.Begin(beganAt);
            startupWaitActive = true;
            AppState.Log("AUTO_START_WAIT_BEGIN timeoutSeconds=" + StartupWaitPolicy.TimeoutSeconds);
            AdvanceAutomaticStart();
        }

        private bool CanContinueAutomaticStart()
        {
            return autoLaunch && settings.AutomaticOnLogin && !previousUnclean && IsCalibrated() &&
                !exiting && !suspendPending && !resumePending &&
                Thread.VolatileRead(ref startupCancellationGeneration) == startupWaitGeneration;
        }

        private void RequireAutomaticStartConditions()
        {
            if (!CanContinueAutomaticStart())
                throw new InvalidOperationException(AppLang.T(525,"기기 확인 중 자동 시작이 취소되었습니다. 배터리 설정은 변경하지 않았습니다."));
            if (startupClock.Elapsed >= startupDeadline)
                throw new InvalidOperationException(AppLang.T(526,"로그인 대기 제한 시간 120초가 지나 자동 시작하지 않았습니다. 직접 상태를 확인하세요."));
        }

        private void CancelAutomaticStart(string reason)
        {
            Interlocked.Increment(ref startupCancellationGeneration);
            if (!startupWaitActive) return;
            startupWaitActive = false;
            startupWait.Cancel(reason);
            startupReport = reason;
            AppState.Log("AUTO_START_CANCELLED " + reason);
        }

        private void AdvanceAutomaticStart()
        {
            if (!startupWaitActive) return;
            if (!CanContinueAutomaticStart())
            {
                CancelAutomaticStart(AppLang.T(527,"전원 상태나 시작 조건이 바뀌어 자동 시작 대기를 취소했습니다. 수동으로 시작하세요."));
                message = startupReport;
                return;
            }
            StartupWaitState state = startupWait.Observe(latest == null ? null : latest.Sample, startupClock.Elapsed);
            startupReport = startupWait.Reason;
            message = startupReport;
            if (state == StartupWaitState.Waiting) return;
            if (state == StartupWaitState.Ready && startupWait.TryConsumeReady())
            {
                AppState.Log("AUTO_START_OFF_STABLE samples=" + startupWait.StableOffCount);
                try
                {
                    // This rechecks identity and takes another fresh EC reading. Waiting itself never writes.
                    StartMonitoringCore(true);
                    startupWaitActive = false;
                    startupReport = AppLang.T(528,"OFF 안정 확인 후 자동 감시를 시작했습니다. 이후 ") + policy.TargetPercent + AppLang.T(529,"% 이상을 새로 3회 확인합니다.");
                    autoHideRequested = true;
                    AppState.Log("AUTO_START_ARMED " + startupReport);
                }
                catch (Exception ex)
                {
                    startupWaitActive = false;
                    startupWait.Cancel(AppLang.T(530,"마지막 시작 확인을 통과하지 못했습니다."));
                    startupReport = AppLang.T(531,"마지막 시작 확인을 통과하지 못해 자동 시작을 중단했습니다.");
                    message = startupReport + " " + ex.Message;
                    AppState.Log("AUTO_START_ARM_FAILED " + ex);
                }
                return;
            }
            startupWaitActive = false;
            AppState.Log("AUTO_START_" + state.ToString().ToUpperInvariant() + " " + startupReport);
        }

        private string DisplayedStatus()
        {
            if (startupWaitActive || policy.Status == PolicyStatus.Monitoring) return message;
            bool startEnded = policy.Status == PolicyStatus.Disarmed &&
                (startupWait.State == StartupWaitState.TimedOut || startupWait.State == StartupWaitState.Blocked);
            if (policy.Status == PolicyStatus.Paused || startEnded)
                return (startEnded ? AppLang.T(532,"자동 시작 대기가 종료되었습니다.\r\n") : "") +
                    MonitorStatusText.ForInactive(latest == null ? null : latest.Sample, IsCalibrated(), policy.OwnsBypass, policy.RequiredLimit);
            return message;
        }

        private bool ConsoleReadyForOn(out string error)
        {
            try
            {
                ConsoleUser.Run(delegate
                {
                    ConsolePreference.CheckOnAccess(consolePath, consoleLease, hardware.Device.Fingerprint, policy.RequiredLimit);
                    return true;
                });
                lastConsoleError = "";
                error = "";
                return true;
            }
            catch (Exception ex)
            {
                lastConsoleError = ex.Message;
                error = AppLang.T(533,"콘솔 저장 사전 확인 실패로 자동 ON을 보류했습니다. ") + ex.Message;
                return false;
            }
        }

        private void Perform(PolicyDecision decision)
        {
            if (!decision.RequiresWrite) return;
            HardwareReading result;
            string error;
            bool success;
            if (!IsCalibrated() || (decision.DesiredMode == 1 && (suspendPending || resumePending || exiting)))
            {
                result = hardware.Read(); success = false; error = AppLang.T(534,"전환 조건이 해제됐습니다.");
            }
            else if (decision.DesiredMode == 1 && IsConsoleSyncDevice() &&
                !ConsoleReadyForOn(out error))
            {
                result = hardware.Read();
                success = false;
                ReportConsoleSync(error);
            }
            else success = hardware.Apply(decision, delegate { return !suspendPending && !resumePending && !exiting; }, out result, out error);
            latest = result;
            string reason;
            bool accepted = policy.CompleteWrite(decision, success, result.Sample, out reason);
            lastWriteReport = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + decision.ExpectedMode + "->" +
                decision.DesiredMode + " transport=" + success + " policy=" + accepted +
                " readSucceeded=" + result.Sample.ReadSucceeded + " EC=" + result.Sample.BypassMode;
            AppState.Log("WRITE " + decision.ExpectedMode + "->" + decision.DesiredMode +
                " transport=" + success + " policy=" + accepted + " reason=" + reason + " error=" + error +
                " readSucceeded=" + result.Sample.ReadSucceeded + " EC=" + result.Sample.BypassMode +
                " battery=" + result.Sample.BatteryPercent + " AC=" + result.Sample.Ac +
                " cap=" + result.Sample.ChargeLimitPercent);
            if (success && accepted && IsConsoleSyncDevice())
            {
                SyncConsole(decision.DesiredMode == 1, true);
                // The OEM may act during our preference transaction. Display a
                // fresh sample without feeding policy or issuing another write.
                ReadLatest();
                if (!latest.Sample.ReadSucceeded || latest.Sample.BypassMode != decision.DesiredMode)
                    ReportConsoleSync(syncReport + AppLang.T(535," · 전환 직후 기기 모드 재확인 필요"));
            }
            if (!success || !accepted)
            {
                runIntent = false;
                message = AppLang.T(536,"전환 확인 실패로 중지했습니다. OneXConsole에서 현재 상태를 확인하세요. ") + error + " " + reason;
            }
        }

        private void ReleaseOrStop()
        {
            PolicyDecision stop = policy.Stop(latest.Sample);
            Perform(stop);
            if (!stop.RequiresWrite && latest.Sample.ReadSucceeded && latest.Sample.BypassMode == 0 && File.Exists(consoleLease))
                SyncConsole(false, true);
        }

        private void StopMonitoring()
        {
            CancelAutomaticStart(AppLang.T(537,"사용자가 자동 감시를 중지하여 자동 시작 대기도 취소했습니다."));
            runIntent = false; resumeWanted = false;
            if (hardware == null) { message = AppLang.T(538,"감시를 중지했습니다."); return; }
            if (!policy.OwnsBypass && policy.Status != PolicyStatus.Monitoring)
            {
                policy.Stop(null);
                message = AppLang.T(539,"감시 중지 · 기기 접근 없음");
                return;
            }
            ReadLatest(); ReleaseOrStop();
            message = policy.OwnsBypass ? AppLang.T(540,"복원을 확인하지 못했습니다. OneXConsole에서 바이패스를 OFF로 설정하세요.") :
                latest.Sample.ReadSucceeded && latest.Sample.BypassMode == 0 ? AppLang.T(541,"자동 감시 중지. 바이패스 OFF를 확인했습니다.") :
                AppLang.T(542,"자동 감시 중지. 현재 OFF를 확인하지 못했습니다. 직접 켠 모드나 소유권을 확인하지 못한 모드는 변경하지 않습니다. OneXConsole에서 확인하세요.");
            AppState.Log("STOP " + policy.StatusReason);
        }

        private void LogPowerSample(string phase)
        {
            ChargeSample s = latest.Sample;
            string snapshot = DateTime.Now.ToString("MM-dd HH:mm:ss") + (s.ReadSucceeded ?
                AppLang.T(543," · 잔량 ") + s.BatteryPercent + AppLang.T(544,"% · 상한 ") + s.ChargeLimitPercent + "% · AC " + s.Ac + " · EC " + s.BypassMode :
                AppLang.T(545," · 읽기 실패"));
            if (phase == "SUSPEND") { beforeSleep = snapshot; afterSleep = AppLang.T(546,"대기"); }
            else afterSleep = snapshot;
            AppState.Log(phase + " read=" + s.ReadSucceeded + " battery=" + s.BatteryPercent +
                " AC=" + s.Ac + " cap=" + s.ChargeLimitPercent + " bypass=" + s.BypassMode +
                " target=" + policy.TargetPercent);
        }

        private bool NeedsPoll()
        {
            return hardware != null && (startupWaitActive || policy.Status == PolicyStatus.Monitoring ||
                policy.OwnsBypass || resumeWanted || suspendPending || resumePending);
        }

        private void Poll()
        {
            if (hardware == null) { suspendPending = resumePending = false; return; }
            if (!startupWaitActive && !resumeWanted && !policy.OwnsBypass && policy.Status != PolicyStatus.Monitoring)
            {
                suspendPending = resumePending = false;
                return;
            }
            if (resumePending)
            {
                CancelAutomaticStart(AppLang.T(547,"절전 복귀로 로그인 자동 시작 대기를 취소했습니다."));
                bool rearm = resumeWanted || (runIntent && policy.Status == PolicyStatus.Monitoring);
                if (suspendPending) beforeSleep = AppLang.T(548,"진입 전 읽기 시간 부족");
                resumePending = false; suspendPending = false;
                resumeWanted = false;
                runIntent = false;
                policy.BeginPowerTransition();
                afterSleep = AppLang.T(549,"재연결 중 또는 실패");
                // A cached WMI instance may be invalid after sleep. Obtain a fresh, read-only connection first.
                Reconnect(true);
                ReadLatest();
                LogPowerSample("RESUME");
                ReleaseOrStop();
                if (policy.OwnsBypass) { runIntent = false; message = AppLang.T(550,"절전 복귀 후 상태가 불명확합니다. OneXConsole에서 OFF로 설정한 뒤 중지/시작하세요."); return; }
                if (rearm && IsCalibrated()) StartMonitoringCore(false);
                else message = AppLang.T(551,"절전 복귀 후 읽기 완료. 필요한 경우 자동 감시를 시작하세요.");
                return;
            }
            if (suspendPending)
            {
                CancelAutomaticStart(AppLang.T(552,"절전 진입으로 로그인 자동 시작 대기를 취소했습니다."));
                suspendPending = false;
                resumeWanted = resumeWanted || (runIntent && policy.Status == PolicyStatus.Monitoring);
                policy.BeginPowerTransition();
                ReadLatest();
                LogPowerSample("SUSPEND");
                PolicyDecision suspend = policy.Suspend(latest.Sample);
                Perform(suspend);
                if (!suspend.RequiresWrite && latest.Sample.ReadSucceeded && latest.Sample.BypassMode == 0 && File.Exists(consoleLease))
                    SyncConsole(false, true);
                message = AppLang.T(553,"절전 중에는 자동 감시가 멈춥니다. 복귀 후 상태를 다시 확인합니다.");
                return;
            }
            ReadLatest();
            if (startupWaitActive)
            {
                AdvanceAutomaticStart();
                return;
            }
            bool wasMonitoring = policy.Status == PolicyStatus.Monitoring;
            // Also feed inactive observations so a visible external OFF releases ownership.
            bool ownedBefore = policy.OwnsBypass;
            PolicyDecision decision = policy.Observe(latest.Sample);
            Perform(decision);
            if (!decision.RequiresWrite && ownedBefore && !policy.OwnsBypass && latest.Sample.ReadSucceeded && latest.Sample.BypassMode == 0)
                SyncConsole(false, true);
            ObserveConsoleSync();
            if (wasMonitoring)
            {
                if (policy.Status == PolicyStatus.Paused)
                {
                    runIntent = false;
                    message = AppLang.T(554,"감시 중단 당시 사유: ") + policy.StatusReason;
                }
                else if (policy.Status == PolicyStatus.Monitoring)
                    message = policy.OwnsBypass ? AppLang.T(555,"바이패스 ON. 같은 전원 연결에서 ") + policy.ReleasePercent + AppLang.T(556,"% 이하가 되면 일반 충전으로 돌아갑니다.") :
                        AppLang.T(557,"충전 / 전원 연결 대기 중. ") + policy.TargetPercent + AppLang.T(558,"% 이상 연속 확인: ") + policy.FullSampleCount + "/3";
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (WindowAccess.UpdateExitMessage != 0 && m.Msg == (int)WindowAccess.UpdateExitMessage)
            {
                if (m.WParam == IntPtr.Zero && m.LParam == IntPtr.Zero && !exiting)
                {
                    BeginInvoke(new Action(RequestExit));
                    m.Result = new IntPtr(1);
                }
                else m.Result = IntPtr.Zero;
                return;
            }
            if (WindowAccess.ShowMessage != 0 && m.Msg == (int)WindowAccess.ShowMessage)
            {
                // No payload is accepted. SHOW never starts/stops monitoring or changes hardware.
                if (m.WParam == IntPtr.Zero && m.LParam == IntPtr.Zero && !exiting)
                {
                    ShowWindow();
                    m.Result = Visible ? new IntPtr(1) : IntPtr.Zero;
                }
                else m.Result = IntPtr.Zero;
                return;
            }
            if (m.Msg == 0x0218)
            {
                int code = m.WParam.ToInt32();
                if (code == 4 || code == 7 || code == 18)
                    Interlocked.Increment(ref startupCancellationGeneration);
                if (!busy && !NeedsPoll()) { base.WndProc(ref m); return; }
                if (code == 4) suspendPending = true;
                if (code == 7 || code == 18) resumePending = true;
                // Process power notifications promptly without blocking Windows.
                // If already busy the normal timer consumes the pending flags.
                if ((code == 4 || code == 7 || code == 18) && !exiting && IsHandleCreated)
                    BeginInvoke(new Action(async delegate {
                        if (!busy && !exiting && suspendPending && !resumePending) await Work(Poll);
                    }));
            }
            base.WndProc(ref m);
        }

        private void UpdateUi()
        {
            // Logging is independent of rendering; keep transition records while hidden.
            string shownStatus = DisplayedStatus();
            if (!String.IsNullOrEmpty(syncReport)) shownStatus += Environment.NewLine + syncReport;
            if (!busy && shownStatus != lastLoggedMessage) { AppState.Log(shownStatus); lastLoggedMessage = shownStatus; }
            if (IsDisposed || Disposing || !Visible || WindowState == FormWindowState.Minimized)
            { resources.Reset(); return; }
            if (!busy) resources.Sample();
            deviceLabel.Text = detectedDevice == null ? AppLang.T(559,"대기 중 · 자동 감시 시작 또는 읽기 요청 전에는 충전 장치에 연결하지 않습니다.") : detectedDevice.ToString();
            HardwareReading snapshot = latest;
            DrawReadings(snapshot);
            if (snapshot == null || !snapshot.Sample.ReadSucceeded) valuesLabel.Text = snapshot == null ? AppLang.T(562,"아직 유효한 배터리 / EC 상태가 없습니다.") :
                AppLang.T(563,"최근 기기 읽기 실패 — 현재 바이패스 상태를 확인하지 못했습니다.");
            bool calibrated = calibrationStep==0 && IsCalibrated();
            startButton.Text=AppLang.T(107,"자동 감시 시작");
            calibrationLabel.Text = hardware == null ? AppLang.T(564,"기존 보정 정보가 있으면 ‘자동 감시 시작’으로 연결합니다.\r\n처음이라면 ‘읽기 / 다시 연결’부터 누르세요.") : calibrated ? AppLang.T(565,"최초 확인 완료 · 원엑스콘솔 상한 ") + policy.RequiredLimit + AppLang.T(566,"% 필요 · 다른 자동 충전 제어는 중지하세요.\r\n") + policy.TargetPercent + AppLang.T(567,"% 이상 3회 확인 → ON / ") + policy.ReleasePercent + AppLang.T(568,"% 이하 또는 전원 분리 → 이 프로그램이 켠 ON만 해제") :
                calibrationStep == 0 ? AppLang.T(569,"1/3. OneXConsole 충전 상한을 ") + policy.RequiredLimit + AppLang.T(570,"%로 맞추고 바이패스를 OFF로 설정하세요.\r\n앱은 배터리 설정을 바꾸지 않습니다. 아래의 현재 OFF 확인을 누르세요.") :
                calibrationStep == 1 ? AppLang.T(571,"2/3. OneXConsole에서 바이패스 ON 중 ‘절전·종료 시 해제’ 모드를 선택하세요.\r\n‘항상 켜기’가 아닙니다. 그런 다음 현재 ON 확인을 누르세요.") :
                AppLang.T(572,"3/3. OneXConsole에서 바이패스를 다시 OFF로 설정하고 현재 OFF 확인을 누르세요.\r\n확인이 끝나도 자동 감시는 별도로 시작해야 합니다.");
            if (detectedDevice != null && detectedDevice.Profile != null &&
                detectedDevice.Profile.Transport == DeviceTransport.OemType1)
                calibrationLabel.Text += AppLang.T(573,"\r\nAPEX / Pro: 값을 설정한 뒤 OneXConsole을 완전히 종료하고 확인하세요. 감시 중에도 종료 상태를 유지하세요.");
            calibrateButton.Text = calibrated ? AppLang.T(574,"최초 확인 다시 하기") : calibrationStep == 1 ? AppLang.T(575,"현재 ON 확인 (2/3)") :
                AppLang.T(576,"현재 OFF 확인 (") + (calibrationStep + 1) + "/3)";
            statusLabel.Text = busy ? AppLang.T(577,"상태 확인 중…") : shownStatus;
            ShowPolicy();
            if(showDetails && !busy){
                string report=BuildDiagnosticText();
                if(details.Text!=report && !details.Focused)details.Text=report;
            }
            saveTarget.Enabled = !busy && !exiting;
            refreshButton.Enabled = !busy && policy.Status != PolicyStatus.Monitoring;
            calibrateButton.Enabled = !busy && hardware != null && policy.Status != PolicyStatus.Monitoring && !policy.OwnsBypass;
            startButton.Enabled = !busy && (calibrated || hardware == null) && policy.Status != PolicyStatus.Monitoring && !policy.OwnsBypass;
            stopButton.Enabled = !busy && hardware != null;
            consoleButton.Enabled = !busy && !exiting && hardware != null;
            startupButton.Enabled = !busy && !exiting && !savingLogin;
            startupButton.Sync(settings.AutomaticOnLogin,registered,savingLogin);
        }

        private async void OnFormClosing(object sender, FormClosingEventArgs e)
        {
            if (exitReady) return;
            if (e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing)
            {
                // Do not veto OS shutdown or block it waiting on a firmware call.
                // Firmware decides whether/when mode 1 clears. A later launch must observe a fresh OFF.
                Interlocked.Increment(ref startupCancellationGeneration);
                exiting = true; timer.Stop();
                // Prevent the OEM from replaying our stored ON at next login.
                // No firmware call in the OS shutdown path.
                if (!busy && policy.OwnsBypass && IsConsoleSyncDevice() && File.Exists(consoleLease)) SyncConsole(false, true);
                try { settings.LastSessionUnclean = busy || policy.HasPendingWrite ||
                        e.CloseReason == CloseReason.TaskManagerClosing; AppState.Save(settings); }
                catch (Exception ex) { AppState.Log("SHUTDOWN SAVE FAILED " + ex.Message); }
                exitReady = true; tray.Visible = false;
                return;
            }
            if (e.CloseReason == CloseReason.UserClosing && !explicitExit && !exiting)
            {
                e.Cancel = true; HideToTray(); return;
            }
            e.Cancel = true; exiting = true; timer.Stop();
            if (busy) return;
            if (finishingExit) return;
            finishingExit = true;
            await Work(StopMonitoring);
            try { settings.LastSessionUnclean = policy.OwnsBypass || policy.HasPendingWrite ||
                    (latest != null && (!latest.Sample.ReadSucceeded || latest.Sample.BypassMode == 1));
                AppState.Save(settings); }
            catch (Exception ex) { AppState.Log("EXIT SAVE FAILED " + ex.Message); }
            exitReady = true; tray.Visible = false;
            if (hardware != null) hardware.Dispose();
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !uiResourcesDisposed)
            {
                uiResourcesDisposed = true;
                timer.Stop(); timer.Dispose();
                tray.Visible = false; tray.Dispose();
                if (trayMenu != null) trayMenu.Dispose();
                Icon = null;
                if (trayIcon != null) trayIcon.Dispose();
                if (appIcon != null) appIcon.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            if (!Environment.Is64BitOperatingSystem || Environment.OSVersion.Platform != PlatformID.Win32NT)
            { MessageBox.Show(AppLang.T(579,"Windows x64용 프로그램입니다.")); return; }
            if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
            { MessageBox.Show(AppLang.T(580,"관리자 권한으로 실행하세요.")); return; }
            bool created;
            using (Mutex single = new Mutex(true, WindowAccess.ControllerMutex, out created))
            {
                if (!created)
                {
                    if (Array.IndexOf(args, "--auto") >= 0) return;
                    string currentExe = AppState.CurrentExecutablePath;
                    WindowAccess.Target target = WindowAccess.Find(currentExe, false);
                    if (target == null || !WindowAccess.RequestShow(target, false))
                        MessageBox.Show(AppLang.T(581,"기존 창을 열지 못했습니다. 다른 폴더의 구버전이 실행 중인지 확인하세요.\r\n") +
                            AppLang.T(582,"기존 앱의 ‘종료’ 후 새 폴더의 Install.cmd를 실행하세요.\r\n실행 요청: ") + currentExe);
                    return;
                }
                try
                {
                    bool auto = Array.IndexOf(args, "--auto") >= 0;
                    AppState.Log("START " + BuildInfo.Version + " auto=" + auto + " logPath=" + AppState.LogPath +
                        Environment.NewLine + AppState.RuntimeDescription);
                    Application.Run(new MainForm(auto));
                }
                catch (Exception ex) { AppState.Log("FATAL " + ex); if (Array.IndexOf(args, "--auto") < 0) MessageBox.Show(AppLang.T(583,"실행 오류: ") + ex.Message + AppLang.T(584,"\r\nOneXConsole에서 바이패스 상태를 확인하세요.")); }
                finally { single.ReleaseMutex(); }
            }
        }
    }
}

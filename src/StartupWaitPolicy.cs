using System;

namespace Oxp3AutoBypass
{
    public enum StartupWaitState
    {
        Idle,
        Waiting,
        Ready,
        TimedOut,
        Blocked,
        Cancelled
    }

    /// <summary>
    /// Read-only gate for one explicitly requested automatic-login session.
    /// The caller serializes calls and supplies a fresh complete sample and
    /// Stopwatch.Elapsed to Observe. This class never reads or writes hardware,
    /// adopts an existing bypass, or arms ChargePolicy on its own.
    /// </summary>
    public sealed class StartupWaitPolicy
    {
        public const int TimeoutSeconds = 120;
        public const int StableOffRequired = 2;
        public const int MinimumOffIntervalSeconds = 10;

        private TimeSpan beganAt;
        private TimeSpan lastObservedAt;
        private TimeSpan lastCountedOffAt;
        private bool hasObservation;
        private bool readyAvailable;

        public StartupWaitState State { get; private set; }
        public bool IsWaiting { get { return State == StartupWaitState.Waiting; } }
        public int StableOffCount { get; private set; }
        public string Reason { get; private set; }

        public StartupWaitPolicy()
        {
            State = StartupWaitState.Idle;
            Reason = AppLang.T(611,"로그인 자동 시작 대기를 시작하지 않았습니다.");
        }

        // Only an explicit new automatic session may call Begin again. Neither
        // observations nor ON/OFF changes extend the original 120-second limit.
        public void Begin(TimeSpan elapsed)
        {
            beganAt = elapsed;
            lastObservedAt = elapsed;
            hasObservation = false;
            readyAvailable = false;
            ResetOff();
            State = StartupWaitState.Waiting;
            Reason = AppLang.T(612,"로그인 초기화 대기 중: 최대 120초 동안 바이패스 OFF를 확인합니다.");
            if (elapsed < TimeSpan.Zero)
                Block(AppLang.T(613,"로그인 대기 시간 값이 유효하지 않아 자동 시작을 중단했습니다."));
        }

        public void Cancel(string reason)
        {
            // Preserve the original manual-stop/resume/exit explanation when
            // queued callbacks try to cancel or observe the same session again.
            if (State == StartupWaitState.Cancelled) return;
            readyAvailable = false;
            ResetOff();
            State = StartupWaitState.Cancelled;
            Reason = String.IsNullOrWhiteSpace(reason) ?
                AppLang.T(614,"로그인 자동 시작 대기를 취소했습니다. 필요한 경우 직접 감시를 시작하세요.") : reason.Trim();
        }

        public StartupWaitState Observe(ChargeSample sample, TimeSpan elapsed)
        {
            // Ready is terminal as a status; TryConsumeReady is the one-shot
            // permission to attempt a fresh normal ChargePolicy.TryArm call.
            if (!IsWaiting) return State;

            if (elapsed < TimeSpan.Zero || elapsed < lastObservedAt)
            {
                Block(AppLang.T(615,"로그인 대기 시간이 역행해 자동 시작을 중단했습니다. 직접 상태를 확인하세요."));
                return State;
            }

            bool duplicateTime = hasObservation && elapsed == lastObservedAt;
            lastObservedAt = elapsed;
            hasObservation = true;

            // The exact boundary is already expired. Even a second valid OFF
            // sample at 120 seconds must not permit an automatic start.
            if (elapsed - beganAt >= TimeSpan.FromSeconds(TimeoutSeconds))
            {
                readyAvailable = false;
                ResetOff();
                State = StartupWaitState.TimedOut;
                Reason = AppLang.T(616,"120초 안에 바이패스 OFF를 안정적으로 확인하지 못해 자동 시작을 중단했습니다. ") +
                    AppLang.T(617,"OneXConsole 상태를 확인한 뒤 직접 감시를 시작하세요.");
                return State;
            }

            string invalidReason = InvalidSampleReason(sample);
            if (invalidReason != null)
            {
                Block(invalidReason);
                return State;
            }

            if (sample.BypassMode == 1)
            {
                ResetOff();
                Reason = AppLang.T(618,"로그인 초기화 대기 중: 기존 바이패스 ON을 변경하지 않고 OFF가 될 때까지 기다립니다. ") +
                    AppLang.T(619,"대기는 시작부터 최대 120초입니다.");
                return State;
            }

            // Identical monotonic timestamps cannot provide an additional OFF
            // observation. Invalid values and ON were handled first, so they
            // still block or reset evidence even when the timestamp is repeated.
            if (!duplicateTime && (StableOffCount == 0 ||
                elapsed - lastCountedOffAt >= TimeSpan.FromSeconds(MinimumOffIntervalSeconds)))
            {
                StableOffCount++;
                lastCountedOffAt = elapsed;
            }

            if (StableOffCount >= StableOffRequired)
            {
                State = StartupWaitState.Ready;
                readyAvailable = true;
                Reason = AppLang.T(620,"바이패스 OFF를 10초 이상 간격으로 2회 확인했습니다. 새 상태를 읽고 자동 감시 시작을 확인합니다.");
            }
            else
            {
                Reason = AppLang.T(621,"로그인 초기화 대기 중: 바이패스 OFF 확인 ") + StableOffCount + "/" +
                    StableOffRequired + AppLang.T(622,". 10초 이상 간격의 새 확인이 필요합니다.");
            }
            return State;
        }

        public bool TryConsumeReady()
        {
            if (State != StartupWaitState.Ready || !readyAvailable) return false;
            readyAvailable = false;
            return true;
        }

        internal int RequiredLimit = ChargePolicy.DefaultTarget;

        private string InvalidSampleReason(ChargeSample sample)
        {
            if (sample == null || !sample.ReadSucceeded)
                return AppLang.T(623,"기기 상태를 완전히 읽지 못해 로그인 자동 시작을 중단했습니다. 직접 상태를 확인하세요.");
            if (sample.Ac != AcState.Connected && sample.Ac != AcState.Disconnected)
                return AppLang.T(624,"전원 연결 상태를 확인할 수 없어 로그인 자동 시작을 중단했습니다.");
            // The hardware adapter reports absent/unknown batteries as a failed
            // full read or an out-of-range percentage; neither is treated as 0%.
            if (sample.BatteryPercent < 0 || sample.BatteryPercent > 100)
                return AppLang.T(625,"배터리 잔량을 확인할 수 없어 로그인 자동 시작을 중단했습니다.");
            if (sample.ChargeLimitPercent != RequiredLimit)
                return AppLang.T(626,"충전 상한이 ") + RequiredLimit + AppLang.T(627,"%와 달라 로그인 자동 시작을 중단했습니다. OneXConsole 설정을 확인하세요.");
            if (sample.BypassMode != 0 && sample.BypassMode != 1)
                return AppLang.T(628,"지원하지 않는 바이패스 모드여서 로그인 자동 시작을 중단했습니다. OneXConsole 상태를 확인하세요.");
            return null;
        }

        private void Block(string reason)
        {
            readyAvailable = false;
            ResetOff();
            State = StartupWaitState.Blocked;
            Reason = reason;
        }

        private void ResetOff()
        {
            StableOffCount = 0;
            lastCountedOffAt = TimeSpan.Zero;
        }
    }
}

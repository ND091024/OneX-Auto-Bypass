using System;

namespace Oxp3AutoBypass
{
    public enum AcState
    {
        Unknown,
        Disconnected,
        Connected
    }

    public enum PolicyStatus
    {
        Disarmed,
        Monitoring,
        Paused,
        Stopped,
        Suspended
    }

    public enum BypassAction
    {
        None,
        TurnOn,
        TurnOff
    }

    /// <summary>
    /// One coherent, fresh observation. The adapter must set ReadSucceeded only
    /// when every field was read successfully. TimestampUtc must have UTC kind.
    /// No hardware, clock, or Windows API is accessed by this policy engine.
    /// </summary>
    public sealed class ChargeSample
    {
        public bool ReadSucceeded { get; set; }
        public AcState Ac { get; set; }
        public int BatteryPercent { get; set; }
        public int BypassMode { get; set; }
        public int ChargeLimitPercent { get; set; }
        public DateTime TimestampUtc { get; set; }

        public ChargeSample()
        {
            ReadSucceeded = false;
            Ac = AcState.Unknown;
            BatteryPercent = 255;
            BypassMode = -1;
            ChargeLimitPercent = -1;
            TimestampUtc = DateTime.MinValue;
        }

        public ChargeSample(bool readSucceeded, AcState ac, int batteryPercent,
            int bypassMode, int chargeLimitPercent, DateTime timestampUtc)
        {
            ReadSucceeded = readSucceeded;
            Ac = ac;
            BatteryPercent = batteryPercent;
            BypassMode = bypassMode;
            ChargeLimitPercent = chargeLimitPercent;
            TimestampUtc = timestampUtc;
        }
    }

    /// <summary>
    /// A proposal, never a hardware write. Before executing it, the adapter must
    /// re-read and require the expected mode, a compatible device, and its own
    /// hardware safety checks. It must not retry a rejected proposal blindly.
    /// Pass this same object to CompleteWrite after the write/readback attempt.
    /// </summary>
    public sealed class PolicyDecision
    {
        public long Id { get; private set; }
        public BypassAction Action { get; private set; }
        public int ExpectedMode { get; private set; }
        public int DesiredMode { get; private set; }
        public string Reason { get; private set; }
        public bool RequiresWrite { get { return Action != BypassAction.None; } }

        internal int TargetPercent { get; private set; }
        internal DateTime ObservationTimeUtc { get; private set; }

        internal PolicyDecision(long id, BypassAction action, int expectedMode,
            int desiredMode, string reason, DateTime observationTimeUtc, int targetPercent = ChargePolicy.FullChargePercent)
        {
            TargetPercent = targetPercent;
            Id = id;
            Action = action;
            ExpectedMode = expectedMode;
            DesiredMode = desiredMode;
            Reason = reason;
            ObservationTimeUtc = observationTimeUtc;
        }
    }

    /// <summary>
    /// Original, platform-independent charge policy. All calls must be serialized.
    /// A proposed write must be completed before Observe, TryArm, Stop, or Suspend
    /// is called again. These methods never issue a second pending command.
    ///
    /// EC mode 1 is deliberately the awake-only bypass mode. This engine never
    /// writes mode 3 (persistent bypass), a charge limit, or another EC register.
    /// Ownership is local to this process and acquired only after successful write
    /// AND valid readback. Existing bypass at startup is never adopted.
    ///
    /// A different observed mode pauses the policy and relinquishes ownership.
    /// A read failure pauses it but retains previously verified ownership, allowing
    /// an explicit Stop/Suspend to clean up later using a new, valid observation.
    /// Identical writes by another application between samples are unobservable;
    /// the hardware adapter/UI must arrange exclusive control where possible.
    /// </summary>
    public sealed class ChargePolicy
    {
        public const int OffMode = 0;
        public const int OnMode = 1;
        public const int FullChargePercent = 100;
        public const int MinimumTarget = 50;
        public const int DefaultTarget = 95;

        // The matched 95% profile leaves the native limit in place through sleep.
        // Other user-selected targets retain the v0.3.5 requirement.
        public static int LimitFor(int target)
        {
            return target == DefaultTarget ? DefaultTarget : FullChargePercent;
        }
        public int RequiredLimit { get { return LimitFor(TargetPercent); } }

        public static int LoadTarget(int saved, bool migrated)
        {
            if (saved < MinimumTarget || saved > FullChargePercent ||
                (!migrated && saved == FullChargePercent)) return DefaultTarget;
            return saved;
        }
        public int TargetPercent { get; private set; }
        public int ReleasePercent { get { return TargetPercent - 5; } }

        public void SetTarget(int value)
        {
            if (value < MinimumTarget || value > FullChargePercent)
                throw new ArgumentOutOfRangeException("value");
            if (pendingDecision != null)
                throw new InvalidOperationException("Wait for the current transition.");
            if (TargetPercent == value) return;
            TargetPercent = value;
            ResetFullSamples();
        }
        public const int RequiredFullSamples = 3;
        public static readonly TimeSpan MinimumFullSampleInterval = TimeSpan.FromSeconds(10);

        private PolicyStatus status;
        private string statusReason;
        private bool ownsBypass;
        private int fullSampleCount;
        private DateTime lastCountedFullTimeUtc;
        private DateTime lastObservationTimeUtc;
        private bool hasObservationTime;
        private bool wasConnected;
        private long nextDecisionId;
        private PolicyDecision pendingDecision;

        public PolicyStatus Status { get { return status; } }
        public string StatusReason { get { return statusReason; } }
        public bool OwnsBypass { get { return ownsBypass; } }
        public int FullSampleCount { get { return fullSampleCount; } }
        public bool HasPendingWrite { get { return pendingDecision != null; } }

        public ChargePolicy()
        {
            TargetPercent = DefaultTarget;
            status = PolicyStatus.Disarmed;
            statusReason = "Not armed.";
            nextDecisionId = 1;
            ResetFullSamples();
        }

        /// <summary>
        /// Explicit user start/resume. Requires known AC state, valid battery
        /// readings, EC mode 0 and the expected charge limit. An unplugged device may be
        /// armed and wait for AC. The arming read does not count toward the three
        /// full samples. After sleep, an observed mode 0 also clears old ownership.
        /// </summary>
        public bool TryArm(ChargeSample sample, out string reason)
        {
            if (pendingDecision != null)
            {
                reason = "Complete the pending write before arming.";
                return false;
            }

            if (!ValidateSample(sample, out reason))
            {
                RelinquishIfDefinitelyNotOurMode(sample);
                Pause(reason);
                return false;
            }

            if (sample.BypassMode != OffMode)
            {
                reason = ownsBypass
                    ? "Release the previously owned bypass before arming again."
                    : "Bypass is already on; existing or externally enabled bypass is not adopted.";
                Pause(reason);
                return false;
            }

            // A fresh, successful observation proves no bypass remains to own.
            ownsBypass = false;
            if (sample.ChargeLimitPercent != RequiredLimit)
            {
                reason = AppLang.T(293,"OneXConsole 충전 상한을 ") + RequiredLimit + AppLang.T(294,"%로 맞춰 주세요. 현재 ") + sample.ChargeLimitPercent + AppLang.T(295,"%입니다.");
                Pause(reason);
                return false;
            }

            status = PolicyStatus.Monitoring;
            statusReason = "Monitoring; waiting for three stable samples at or above " + TargetPercent + "% on AC.";
            wasConnected = sample.Ac == AcState.Connected;
            lastObservationTimeUtc = sample.TimestampUtc;
            hasObservationTime = true;
            ResetFullSamples();
            reason = statusReason;
            return true;
        }

        public PolicyDecision Observe(ChargeSample sample)
        {
            if (pendingDecision != null)
                return NoAction("Awaiting write result and readback; no second command is issued.");

            if (status != PolicyStatus.Monitoring)
            {
                // Pausing forbids automatic writes, not evidence collection.
                // Otherwise an observed manual OFF followed by a manual ON
                // could leave stale ownership and make Stop turn off their ON.
                ObservePassiveOwnership(sample);
                return NoAction(statusReason);
            }

            string reason;
            if (!ValidateSample(sample, out reason))
            {
                RelinquishIfDefinitelyNotOurMode(sample);
                Pause(reason);
                return NoAction(statusReason);
            }
            if (!AcceptObservationTime(sample, out reason))
            {
                Pause(reason);
                return NoAction(statusReason);
            }

            int expectedMode = ownsBypass ? OnMode : OffMode;
            if (sample.BypassMode != expectedMode)
            {
                // Never turn off somebody else's bypass or fight a manual OFF.
                ownsBypass = false;
                Pause("The bypass mode changed outside this policy; automatic control is paused.");
                return NoAction(statusReason);
            }

            if (sample.ChargeLimitPercent != RequiredLimit)
            {
                // Preserve ownership of mode 1, but make no automatic changes.
                // An explicit Stop may later release just that owned mode.
                Pause("The charge limit changed from " + RequiredLimit + "%; automatic control is paused.");
                return NoAction(statusReason);
            }

            if (sample.Ac == AcState.Disconnected)
            {
                wasConnected = false;
                ResetFullSamples();
                if (ownsBypass)
                    return Propose(BypassAction.TurnOff, OnMode, OffMode,
                        "AC disconnected; release this program's bypass.", sample);
                return NoAction("AC disconnected; waiting for a new connection.");
            }

            if (!wasConnected)
            {
                // A new connection must collect its own three observations.
                wasConnected = true;
                ResetFullSamples();
            }

            if (ownsBypass)
            {
                ResetFullSamples();
                if (sample.BatteryPercent <= ReleasePercent)
                    return Propose(BypassAction.TurnOff, OnMode, OffMode,
                        "Battery reached " + ReleasePercent + "% or less; release bypass for recharging.", sample);
                return NoAction("Owned bypass remains on until " + ReleasePercent + "% or AC disconnection.");
            }

            if (sample.BatteryPercent < TargetPercent)
            {
                ResetFullSamples();
                return NoAction("Charging; waiting for " + TargetPercent + "%.");
            }

            if (fullSampleCount > 0 &&
                sample.TimestampUtc - lastCountedFullTimeUtc < MinimumFullSampleInterval)
                return NoAction("Target observed too soon to count as another stable sample.");

            fullSampleCount++;
            lastCountedFullTimeUtc = sample.TimestampUtc;
            if (fullSampleCount >= RequiredFullSamples)
                return Propose(BypassAction.TurnOn, OffMode, OnMode,
                    "Three stable samples at or above " + TargetPercent + "% on AC; enable awake-only bypass.", sample);

            return NoAction("Target stability sample " + fullSampleCount + " of " + RequiredFullSamples + ".");
        }

        /// <summary>
        /// Completes exactly the currently pending decision. Return true means the
        /// write succeeded and the desired mode was verified by a complete, valid
        /// fresh read. It does not mean the policy is still Monitoring: inspect
        /// Status, especially if the charge limit changed during the transaction.
        /// A failed/missing readback pauses the policy; it never grants ownership.
        /// </summary>
        public bool CompleteWrite(PolicyDecision decision, bool writeSucceeded,
            ChargeSample readback, out string reason)
        {
            if (decision == null || !decision.RequiresWrite ||
                !Object.ReferenceEquals(decision, pendingDecision))
            {
                reason = "The write result is stale or does not belong to the pending decision.";
                return false;
            }

            pendingDecision = null;

            string validationReason;
            bool valid = ValidateSample(readback, out validationReason);
            if (valid && readback.TimestampUtc < decision.ObservationTimeUtc)
            {
                valid = false;
                validationReason = "Write readback is older than the decision observation.";
            }

            if (!writeSucceeded || !valid)
            {
                // A failed OFF must not make us forget a previously verified ON.
                // A fresh EC read of 0/another mode does end old ownership even
                // when another field (such as AC state) cannot be trusted. That
                // is not permission to acquire ownership or make another write.
                ObservePassiveOwnership(readback);

                reason = !writeSucceeded
                    ? "The write was not confirmed successful; automatic control is paused."
                    : "Write readback failed: " + validationReason;
                Pause(reason);
                return false;
            }

            if (!AcceptObservationTime(readback, out reason))
            {
                Pause(reason);
                return false;
            }
            if (readback.BypassMode != decision.DesiredMode)
            {
                RelinquishIfDefinitelyNotOurMode(readback);
                reason = "The bypass readback does not match the requested mode; automatic control is paused.";
                Pause(reason);
                return false;
            }

            // Only this successful write + matching valid readback acquires ON.
            ownsBypass = decision.DesiredMode == OnMode;
            wasConnected = readback.Ac == AcState.Connected;
            ResetFullSamples();

            if (status == PolicyStatus.Monitoring &&
                readback.ChargeLimitPercent != RequiredLimit)
                Pause("The write was verified, but the charge limit changed from " + RequiredLimit + "%; automatic control is paused.");
            else
                statusReason = decision.DesiredMode == OnMode
                    ? "Awake-only bypass enabled and verified."
                    : "Bypass disabled and verified.";

            reason = statusReason;
            return true;
        }

        public PolicyDecision Stop(ChargeSample sample)
        {
            return EndMonitoring(sample, PolicyStatus.Stopped, "Stopped");
        }

        // A wake event can arrive without a processed suspend notification.
        // Invalidate pre-sleep evidence even if reopening WMI then fails.
        internal void BeginPowerTransition()
        {
            if (pendingDecision != null) throw new InvalidOperationException("Pending transition.");
            status = PolicyStatus.Suspended;
            statusReason = "Waiting for fresh power state.";
            wasConnected = false;
            ResetFullSamples();
        }

        public PolicyDecision Suspend(ChargeSample sample)
        {
            return EndMonitoring(sample, PolicyStatus.Suspended, "Suspended");
        }

        private PolicyDecision EndMonitoring(ChargeSample sample,
            PolicyStatus finalStatus, string verb)
        {
            if (pendingDecision != null)
                return NoAction("Complete the pending write before stopping or suspending.");

            status = finalStatus;
            statusReason = verb + "; explicit arming is required to resume.";
            wasConnected = false;
            ResetFullSamples();

            if (!ownsBypass)
                return NoAction(statusReason + " No owned bypass needs cleanup.");

            string reason;
            if (!ValidateSample(sample, out reason))
            {
                RelinquishIfDefinitelyNotOurMode(sample);
                Pause(verb + " requested, but cleanup cannot be verified: " + reason);
                return NoAction(statusReason);
            }
            if (!AcceptObservationTime(sample, out reason))
            {
                Pause(verb + " requested, but cleanup cannot use this observation: " + reason);
                return NoAction(statusReason);
            }

            if (sample.BypassMode == OffMode)
            {
                // Awake-only mode may already have been cleared by firmware.
                ownsBypass = false;
                return NoAction(statusReason + " Bypass is already off.");
            }

            // Cleanup changes only our verified mode 1 to 0. A changed charge
            // limit is not restored or overwritten; it may be someone else's.
            return Propose(BypassAction.TurnOff, OnMode, OffMode,
                verb + "; release only this program's still-present bypass.", sample);
        }

        private bool ValidateSample(ChargeSample sample, out string reason)
        {
            if (sample == null || !sample.ReadSucceeded)
            {
                reason = "The complete hardware observation could not be read.";
                return false;
            }
            if (sample.Ac != AcState.Connected && sample.Ac != AcState.Disconnected)
            {
                reason = "AC state is unknown.";
                return false;
            }
            if (sample.BatteryPercent < 0 || sample.BatteryPercent > 100)
            {
                reason = "Battery percentage is invalid or unknown.";
                return false;
            }
            if (sample.BypassMode != OffMode && sample.BypassMode != OnMode)
            {
                reason = "An unsupported or externally selected bypass mode was observed.";
                return false;
            }
            if (sample.ChargeLimitPercent < 0 || sample.ChargeLimitPercent > 100)
            {
                reason = "The charge-limit readback is invalid.";
                return false;
            }
            if (sample.TimestampUtc.Kind != DateTimeKind.Utc)
            {
                reason = "The observation must include a UTC timestamp.";
                return false;
            }
            reason = null;
            return true;
        }

        private bool AcceptObservationTime(ChargeSample sample, out string reason)
        {
            if (hasObservationTime && sample.TimestampUtc < lastObservationTimeUtc)
            {
                reason = "Observation time moved backwards; obtain fresh readings and arm again.";
                return false;
            }
            lastObservationTimeUtc = sample.TimestampUtc;
            hasObservationTime = true;
            reason = null;
            return true;
        }

        private void RelinquishIfDefinitelyNotOurMode(ChargeSample sample)
        {
            if (sample != null && sample.ReadSucceeded && sample.BypassMode != OnMode)
                ownsBypass = false;
        }

        private void ObservePassiveOwnership(ChargeSample sample)
        {
            if (!ownsBypass || sample == null || !sample.ReadSucceeded ||
                sample.TimestampUtc.Kind != DateTimeKind.Utc ||
                (hasObservationTime && sample.TimestampUtc < lastObservationTimeUtc))
                return;

            // Only an actual EC-byte observation is evidence. An unknown value
            // (-1, for example) cannot be treated as an external OFF.
            if (sample.BypassMode < 0 || sample.BypassMode > 255)
                return;

            lastObservationTimeUtc = sample.TimestampUtc;
            hasObservationTime = true;
            if (sample.BypassMode != OnMode)
            {
                ownsBypass = false;
                statusReason = "An external or firmware mode change was observed while inactive; bypass ownership was released.";
            }
        }

        private void Pause(string reason)
        {
            status = PolicyStatus.Paused;
            statusReason = reason;
            ResetFullSamples();
        }

        private void ResetFullSamples()
        {
            fullSampleCount = 0;
            lastCountedFullTimeUtc = DateTime.MinValue;
        }

        private PolicyDecision Propose(BypassAction action, int expectedMode,
            int desiredMode, string reason, ChargeSample observation)
        {
            PolicyDecision decision = new PolicyDecision(nextDecisionId++, action,
                expectedMode, desiredMode, reason, observation.TimestampUtc, TargetPercent);
            pendingDecision = decision;
            statusReason = reason + " Awaiting write and readback.";
            return decision;
        }

        private PolicyDecision NoAction(string reason)
        {
            return new PolicyDecision(0, BypassAction.None, -1, -1, reason, DateTime.MinValue);
        }
    }
}

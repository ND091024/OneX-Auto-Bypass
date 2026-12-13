using System;

namespace Oxp3AutoBypass
{
    // The caller serializes this entire operation with its hardware lock.
    // A write is attempted at most once. A diagnostic read after failure must
    // never turn that failed write into an accepted transition.
    internal static class ChargeTransition
    {
        internal static bool Apply(PolicyDecision decision, Func<bool> allowTurnOn,
            Func<HardwareReading> read, Action<byte> writeBypass,
            out HardwareReading readback, out string error)
        {
            readback = FailedReading(AppLang.T(340,"아직 쓰기 결과를 확인하지 않았습니다."));
            error = String.Empty;
            try
            {
                if (read == null) throw new ArgumentNullException("read");
                if (writeBypass == null) throw new ArgumentNullException("writeBypass");

                HardwareReading before = read();
                ChargeWriteRules.Require(decision, before == null ? null : before.Sample);
                byte desired = (byte)decision.DesiredMode;

                // No read or other hardware operation may come between this
                // cancellation check and the single write attempt.
                if (desired == 1 && (allowTurnOn == null || !allowTurnOn()))
                    throw new InvalidOperationException(AppLang.T(341,"쓰기 직전에 자동 ON 요청이 취소됐습니다."));
                writeBypass(desired);

                readback = read();
                RequireReadback(readback, desired);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                string diagnosticError;
                readback = ReadAfterFailure(read, error, out diagnosticError);
                if (!String.IsNullOrEmpty(diagnosticError))
                    error += AppLang.T(342," / 실패 후 상태 읽기: ") + diagnosticError;
                return false;
            }
        }

        private static void RequireReadback(HardwareReading reading, byte desired)
        {
            ChargeSample sample = reading == null ? null : reading.Sample;
            if (sample == null || !sample.ReadSucceeded ||
                (sample.Ac != AcState.Connected && sample.Ac != AcState.Disconnected) ||
                sample.BatteryPercent < 0 || sample.BatteryPercent > 100 ||
                sample.ChargeLimitPercent < 0 || sample.ChargeLimitPercent > 100)
                throw new InvalidOperationException(AppLang.T(343,"쓰기 후 전체 상태를 확인하지 못했습니다.") +
                    (reading == null || String.IsNullOrEmpty(reading.Error) ? "" : " " + reading.Error));
            if (sample.BypassMode != desired)
                throw new InvalidOperationException(AppLang.T(344,"바이패스 쓰기 결과가 요청한 모드와 다릅니다."));
        }

        private static HardwareReading ReadAfterFailure(Func<HardwareReading> read,
            string originalError, out string diagnosticError)
        {
            diagnosticError = String.Empty;
            if (read == null)
                return FailedReading(originalError);
            try
            {
                HardwareReading result = read();
                if (result != null && result.Sample != null)
                    return result;
                diagnosticError = AppLang.T(345,"읽기 결과 또는 샘플이 비어 있습니다.");
            }
            catch (Exception ex)
            {
                diagnosticError = ex.Message;
            }
            return FailedReading(originalError + " / " + diagnosticError);
        }

        private static HardwareReading FailedReading(string error)
        {
            // ChargeSample defaults to ReadSucceeded=false, AC unknown,
            // battery=255 and invalid EC fields. Never fabricate a valid state.
            return new HardwareReading { Sample = new ChargeSample(), Error = error };
        }
    }
}

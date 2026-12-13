using System;
using System.Diagnostics;
using System.Globalization;

namespace Oxp3AutoBypass
{
    // Only sampled while the window is visible, using the existing UI update cadence.
    // This measures the main process, not the launcher, WMI provider, or entire PC.
    internal sealed class ProcessDiagnostics
    {
        private bool hasBaseline;
        private long previousTimestamp;
        private TimeSpan previousCpu;
        public string Summary { get; private set; }

        public ProcessDiagnostics() { Reset(); }

        public void Reset()
        {
            hasBaseline = false;
            Summary = "본체 자원: 창을 연 뒤 측정합니다.";
        }

        public void Sample()
        {
            long now = Stopwatch.GetTimestamp();
            double elapsed = hasBaseline ? (now - previousTimestamp) / (double)Stopwatch.Frequency : 0;
            if (hasBaseline && elapsed < 1.0) return;
            try
            {
                using (Process process = Process.GetCurrentProcess())
                {
                    TimeSpan cpu = process.TotalProcessorTime;
                    string cpuText = "측정 중";
                    if (hasBaseline && elapsed > 0)
                    {
                        double percent = 100.0 * (cpu - previousCpu).TotalSeconds / elapsed /
                            Math.Max(1, Environment.ProcessorCount);
                        cpuText = Math.Max(0, Math.Min(100, percent)).ToString("0.00", CultureInfo.InvariantCulture) + "%";
                    }
                    Summary = "본체 자원: CPU " + cpuText + " | 작업 집합 " + Mib(process.WorkingSet64) +
                        " MiB | 전용 메모리 " + Mib(process.PrivateMemorySize64) + " MiB";
                    previousCpu = cpu;
                    previousTimestamp = now;
                    hasBaseline = true;
                }
            }
            catch (Exception ex)
            {
                hasBaseline = false;
                Summary = "본체 자원 측정 실패: " + ex.Message;
            }
        }

        private static string Mib(long bytes)
        {
            return (bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Oxp3AutoBypass
{
    internal static class ExclusiveEcAccess
    {
        // The OEM helper's cooperation with the public ISA mutex is unverified.
        // Do not issue Type 1 port transactions while these known controllers run.
        // This is a conservative conflict check, not a system-wide atomic lock.
        private static readonly string[] Names = {
            "OneXConsole", "CompatLayerCT", "HandheldCompanion", "ONEXTweaks.PowerAgent"
        };

        internal static void Require()
        {
            List<string> active = new List<string>();
            foreach (string name in Names)
            {
                Process[] processes = Process.GetProcessesByName(name);
                try
                {
                    foreach (Process process in processes)
                        if (!process.HasExited) { active.Add(name); break; }
                }
                finally { foreach (Process process in processes) process.Dispose(); }
            }
            if (active.Count != 0)
                throw new InvalidOperationException(AppLang.T(401,"Type 1 제어 충돌 방지: ") + String.Join(", ", active.ToArray()) +
                    AppLang.T(402," 실행 중입니다. OneXConsole에서 필요한 값을 설정한 후 트레이의 종료로 완전히 종료하고 ") +
                    AppLang.T(403,"다시 확인하세요. 이 기종의 자동 감시 중에는 해당 제어 앱을 종료 상태로 유지해야 합니다."));
        }
    }
}

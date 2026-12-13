using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Principal;
using Microsoft.Win32.SafeHandles;

namespace Oxp3AutoBypass
{
    internal static class ConsoleUser
    {
        private const uint DisableMaxPrivilege = 1;
        private const uint LuaToken = 4;
        private const int IntegrityLevel = 25;

        // Derive a file-access token from our own primary token. A linked
        // identification token may identify the account yet be unable to open a file.
        internal static T Run<T>(Func<T> work)
        {
            const TokenAccessLevels access = TokenAccessLevels.Query | TokenAccessLevels.Duplicate |
                TokenAccessLevels.Impersonate | TokenAccessLevels.AdjustDefault;
            using (WindowsIdentity current = WindowsIdentity.GetCurrent(access))
            using (SidBuffer admins = new SidBuffer(new SecurityIdentifier(
                WellKnownSidType.BuiltinAdministratorsSid, null), 0))
            {
                SafeAccessTokenHandle restricted;
                if (!CreateRestrictedToken(current.Token, DisableMaxPrivilege | LuaToken, 1, admins.Pointer,
                    0, IntPtr.Zero, 0, IntPtr.Zero, out restricted))
                    throw Error(AppLang.T(393,"설정 파일용 제한 권한 생성"));
                using (restricted)
                using (SidBuffer medium = new SidBuffer(new SecurityIdentifier("S-1-16-8192"), 0x20))
                {
                    if (!SetTokenInformation(restricted, IntegrityLevel, medium.Pointer, medium.Size))
                        throw Error(AppLang.T(394,"설정 파일용 일반 무결성 수준 설정"));
                    using (WindowsImpersonationContext scope = WindowsIdentity.Impersonate(restricted.DangerousGetHandle()))
                    using (WindowsIdentity effective = WindowsIdentity.GetCurrent(true))
                    {
                        if (effective == null || effective.User != current.User ||
                            effective.ImpersonationLevel < TokenImpersonationLevel.Impersonation ||
                            new WindowsPrincipal(effective).IsInRole(WindowsBuiltInRole.Administrator))
                            throw new InvalidOperationException(AppLang.T(395,"현재 계정의 제한된 파일 접근 권한을 확인하지 못했습니다."));
                        return work();
                    }
                }
            }
        }

        private static Win32Exception Error(string operation)
        {
            int error = Marshal.GetLastWin32Error();
            return new Win32Exception(error, operation + AppLang.T(396," 실패 (Win32 ") + error + ")");
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SidAndAttributes { public IntPtr Sid; public uint Attributes; }

        private sealed class SidBuffer : IDisposable
        {
            internal readonly IntPtr Pointer;
            internal readonly int Size;

            internal SidBuffer(SecurityIdentifier sid, uint attributes)
            {
                int header = Marshal.SizeOf(typeof(SidAndAttributes));
                byte[] bytes = new byte[sid.BinaryLength];
                sid.GetBinaryForm(bytes, 0);
                Size = header + bytes.Length;
                Pointer = Marshal.AllocHGlobal(Size);
                IntPtr data = IntPtr.Add(Pointer, header);
                Marshal.Copy(bytes, 0, data, bytes.Length);
                Marshal.StructureToPtr(new SidAndAttributes { Sid = data, Attributes = attributes }, Pointer, false);
            }
            public void Dispose() { Marshal.FreeHGlobal(Pointer); }
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool CreateRestrictedToken(IntPtr token, uint flags, uint disabledCount, IntPtr disabled,
            uint deletedCount, IntPtr deleted, uint restrictedCount, IntPtr restricting, out SafeAccessTokenHandle result);
        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool SetTokenInformation(SafeAccessTokenHandle token, int kind, IntPtr info, int length);
    }
}

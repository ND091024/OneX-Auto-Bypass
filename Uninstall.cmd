@echo off
setlocal EnableExtensions DisableDelayedExpansion
set "OXP3_UNINSTALL_CMD=%~f0"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "if ((New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent())).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) { exit 0 } else { exit 1 }"
if errorlevel 1 (
  "%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "Start-Process -FilePath $env:OXP3_UNINSTALL_CMD -Verb RunAs"
  exit /b
)
tasklist /FI "IMAGENAME eq OXP3AutoBypass.exe" /NH | find /I "OXP3AutoBypass.exe" >nul
if not errorlevel 1 (
  echo Close OXP3 Auto Bypass from its tray menu before uninstalling.
  pause
  exit /b 1
)
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "$sid=[Security.Principal.WindowsIdentity]::GetCurrent().User.Value; & schtasks.exe /Delete /TN ('OXP3 Auto Bypass '+$sid) /F; $lnk=[IO.Path]::Combine([Environment]::GetFolderPath('Desktop'),'OXP3 Auto Bypass.lnk'); if(Test-Path -LiteralPath $lnk) { Remove-Item -LiteralPath $lnk }"
set "OXP3_REMOVE_DIR=%ProgramFiles%\OXP3AutoBypass"
cd /d "%TEMP%"
if exist "%OXP3_REMOVE_DIR%\OXP3AutoBypass.exe" rmdir /s /q "%OXP3_REMOVE_DIR%"
echo Application removed. Per-user settings and logs were kept in LocalAppData\OXP3AutoBypass.
echo If needed, set bypass OFF in OneXConsole.
pause

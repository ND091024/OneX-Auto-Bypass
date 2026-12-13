@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0"
call Build.cmd
if errorlevel 1 (
  echo Build or charge threshold checks failed. Installation stopped.
  pause
  exit /b 1
)
start "" /wait "%~dp0OXP3AutoBypass.Open.exe" --install
exit /b %errorlevel%

@echo off
setlocal EnableExtensions DisableDelayedExpansion
cd /d "%~dp0"
set "OXP3_CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%OXP3_CSC%" (
  echo .NET Framework 4.x compiler was not found.
  echo Use the supplied executable or build OXP3AutoBypass.csproj with the .NET SDK.
  exit /b 1
)
"%OXP3_CSC%" /nologo /target:winexe /platform:x64 /langversion:5 /codepage:65001 /optimize+ /win32manifest:app.manifest /win32icon:"assets\OXP3AutoBypass.ico" /resource:"assets\OXP3AutoBypass.ico",Oxp3AutoBypass.AppIcon.ico /out:OXP3AutoBypass.exe /reference:System.Management.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll src\*.cs shared\WindowAccess.cs shared\BuildInfo.cs shared\Language.cs
if errorlevel 1 (
  echo Build failed.
  exit /b 1
)
"%OXP3_CSC%" /nologo /target:winexe /platform:x64 /langversion:5 /codepage:65001 /optimize+ /win32manifest:launcher\launcher.manifest /win32icon:"assets\OXP3AutoBypass.ico" /out:OXP3AutoBypass.Open.exe /reference:System.Windows.Forms.dll launcher\*.cs shared\WindowAccess.cs shared\BuildInfo.cs shared\Language.cs
if errorlevel 1 (
  echo Launcher build failed.
  exit /b 1
)
"%OXP3_CSC%" /nologo /target:exe /langversion:5 /codepage:65001 /out:"tests\TargetRegression.exe" tests\TargetRegression.cs src\ChargePolicy.cs src\ChargeTransport.cs src\DeviceProfiles.cs shared\Language.cs
if errorlevel 1 exit /b 1
"tests\TargetRegression.exe"
if errorlevel 1 exit /b 1
del "tests\TargetRegression.exe"
echo Build succeeded: OXP3AutoBypass.exe and OXP3AutoBypass.Open.exe
exit /b 0

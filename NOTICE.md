# OneX Auto Bypass 0.3.1 — technical scope, provenance and third-party notices

This is a personal utility created for the requested charge-to-95%-then-bypass workflow. It is not an OEM release or an OEM-certified tool. New model support is experimental and requires a successful per-device manual comparison. The Windows/EC runtime has not been executed in this build environment.

## Scope

Exactly one known baseboard and one of four exact product profiles are required. Known manufacturer spellings are ONE-NETBOOK and ONE-NETBOOK TECHNOLOGY CO., LTD. Trim/case comparison is allowed; family-prefix matching is not. Two explicit historical OXP3 aliases are retained.

| Profile | Board product | Backend | Charge cap read | Bypass read/write |
|---|---|---|---|---|
| oxp3 | ONEXPLAYER 3 | Vendor WMI | 0x04A3 | 0x04A4 |
| x2mini | ONEXPLAYER X2Mini | Vendor WMI | 0x04A3 | 0x04A4 |
| apex | ONEXPLAYER APEX | Existing PawnIO 2.2.0 + signed LpcIO | 0x04E5 | 0x04E6 |
| x2minipro | ONEXPLAYER X2Mini PRO | Existing PawnIO 2.2.0 + signed LpcIO | 0x04E5 | 0x04E6 |

Bypass writes are limited to OFF=0 and awake-only ON=1. No charge-cap, force-charge, fan, TDP, voltage, controller, lighting or firmware-flash setting is written. There is no arbitrary-register UI or command-line interface. Type 1 reads do issue port writes for configuration entry/address selection; “does not write battery settings” is the intended diagnostic guarantee.

The adapter checks fresh state immediately before a transition, permits a single write attempt, and requires valid full readback. A failed write stays failed even if the diagnostic reread matches. A process owns only an ON it successfully enabled and verified during that execution. The default policy requires a native 95% limit, three spaced samples at or above 95%, a 90% release threshold, and owned-only cleanup.

## WMI contract

The retained provider is root\WMI:SuRwECRegInterface. It must have one Active instance, GUID 43B5A593-AD62-4257-8546-91B0797BEC1B, Provider WmiProv, ReadECReg(uint32 GroupOffset, out string uStringReturn), method ID 1, and WriteECReg(uint32 GroupOffsetValue, out string uStringReturn), method ID 2. Array parameters, extra parameters and ReturnValue are rejected.

The request packs bank in bits0–7, offset in bits8–15, and write value in bits16–23. Response status/value fields are hexadecimal bytes and the status must be zero. Temporary ManagementBaseObject/ManagementObject resources use concrete-type Dispose calls, including nested-finally cleanup. The v0.2.1 cleanup improvement is preserved in WmiChargeTransport.

## Type 1 contract and limitations

The adapter opens an **existing** PawnIO device using the documented IOCTL ABI. It requires actual driver VERSION 0x00020200, exactly four output bytes. It does not install/start/stop a driver, load an OEM executable, set OEM success flags, or fall back to another transport.

The official signed LpcIO 0.2.12 module is fixed at 18,076 bytes and SHA-256:

`B3896A1CAB0D808FCA31FE2EBCAE045D59DAC690DA87B17C858BB8DA357EB45E`

The hash equals the LpcIO module independently extracted from the official OneXConsole 0.10.4-fix3 installer. The byte array validated is the byte array sent to the driver. The driver also verifies its module signature. Module loading initializes an executor and does not itself perform EC port I/O.

A complete 4E/4F transaction holds Global\Access_ISABUS.HTP.Method with a 750ms acquisition timeout. Abandonment is an error: release the granted ownership and issue no port I/O. Slot1 is selected; IT87 entry is 87/01/55/AA on index4E; high bank and low offset are separately selected through indexes2E/2F, selectors11/10/12. At port4E the referenced IT87 exit is a no-op; no invented exit command is sent. Reads require exactly one uint64 output cell with a value no greater than255. Void calls require no output. There is no port/address scanning.

Before each Type 1 read/write, the program refuses access when a known OneXConsole/CompatLayerCT/HandheldCompanion/ONEXTweaks.PowerAgent process is present. These are observations, not a prohibition on another program starting later. Neither the process check nor the cooperative mutex creates a system-wide atomic transaction against firmware or applications that ignore the mutex. This is why Type 1 is experimental and requires other controllers to remain closed.

The OEM E5/E6 map for X2 Mini Pro conflicts with the current Linux oxpec default A3/A4 association for that model. This program deliberately follows the exact Windows OEM model branch, documented in MODEL_RESEARCH.md and directly rechecked against the official installer. Linux's Pro mapping is not claimed as corroboration of E5/E6.

## Compatibility and lifecycle

Settings schema0.1.0, installed executable names/paths, global single-instance mutex and scheduled-task target are preserved. CalibratedProfileBinding is an additive XML field. Legacy empty binding is accepted only for the original OXP3 WMI contract and unchanged device/BIOS fingerprint. New models need their own calibration.

Version 0.3.7 removes global hotkeys, explicit foreground requests and the helper lifetime wait. Hardware and Steam FSE behavior have not been validated on a physical OXP3. The hardware transport selection and transition safeguards introduced in0.3.0 are unchanged in0.3.1. The latter adds a bounded, read-only automatic-logon OFF wait, current-state guidance, installation version checks and cached execution/task diagnostics. The helper remains asInvoker and contains no hardware adapter. The controller remains requireAdministrator. Window-show messages cannot execute hardware commands. X hides; explicit exit attempts owned-only cleanup.

## Third-party distribution

The executable code was implemented for this workflow. No OneXConsole/CompatLayerCT executable, OEM installer, WinRing0 driver, Handheld Companion binary, or ONEXTweaks binary is redistributed.

This package **does** include the unmodified official LpcIO.bin from namazso/PawnIO.Modules release0.2.12. That module is Copyright (C)2023 namazso and licensed LGPL-2.1-or-later. The module source, complete upstream source archive and license are in third_party. Credits to namazso and contributors. Source changes to this module would require rebuilding and appropriate driver acceptance; this app deliberately accepts only the verified official module, not arbitrary replacement blobs. The source of the calling application is included.

PawnIO driver itself is a separate prerequisite and is not distributed here. See https://pawnio.eu and https://github.com/namazso/PawnIO for its license and official distribution.

Credit to Handheld Companion, LibreHardwareMonitor, hanxiao1982/steamos-onexplayer, KiryaChainik/ONEXTweaks, hhd-dev, InputPlumber, the OXP3 bypass tester/fix contributor sinanozisik, and ITE_ECTool contributors for public protocol and device observations. Those observations are not evidence of OEM approval or all-firmware compatibility.

## Primary references

- Official OneXConsole installer endpoint: https://app.onexconsole.com/web/agg/app:download.
- Model/type/address analysis: https://github.com/hanxiao1982/steamos-onexplayer/blob/69f31be384f11029fe7762ef4c19837637889fbf/docs/ec/onexconsole-dmi-ec-profiles.md
- WMI banked protocol and X2 Mini observations: https://github.com/hanxiao1982/steamos-onexplayer/blob/69f31be384f11029fe7762ef4c19837637889fbf/docs/ec/oxp-wmi.md
- HC OXP3 bug report and tested fix: https://github.com/Valkirie/HandheldCompanion/issues/1508 and https://github.com/Valkirie/HandheldCompanion/pull/1519
- HC WMI implementation: https://github.com/Valkirie/HandheldCompanion/blob/ed6bc5153f6f316f9545ec176e739e61e359244b/HandheldCompanion/Devices/OneXPlayer/OneXPlayerWmiEc.cs
- HC banked port sequence: https://github.com/Valkirie/HandheldCompanion/blob/ed6bc5153f6f316f9545ec176e739e61e359244b/HandheldCompanion/Devices/IDevice.cs
- HC X2 Mini Pro port path: https://github.com/Valkirie/HandheldCompanion/blob/ed6bc5153f6f316f9545ec176e739e61e359244b/HandheldCompanion/Devices/OneXPlayer/OneXPlayerX2MiniPro.cs
- HC Super I/O entry selection: https://github.com/Valkirie/HandheldCompanion/blob/ed6bc5153f6f316f9545ec176e739e61e359244b/HandheldCompanion/Misc/OpenLibSys.cs
- LHM IT87 entry/exit: https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/blob/9e2d677cefff5c614ecc38da88fbc447eb478e2a/LibreHardwareMonitorLib/Hardware/Motherboard/Lpc/LpcPort.cs
- Independent ITE address selection: https://github.com/tomios/ITE_ECTool/blob/b8d3f85f4470af79c743c9618db95d6b10268147/RamView/RamView.c
- PawnIO2.2.0 driver/version ABI: https://github.com/namazso/PawnIO/blob/2.2.0/PawnIO/src/driver.cpp
- PawnIO IOCTL constants: https://github.com/namazso/PawnIO/blob/2.2.0/PawnIO/include/pawnio_um.h
- PawnIO call layout: https://github.com/namazso/PawnIO/blob/2.2.0/PawnIOLib/PawnIOLib.cpp
- Signed module/source release: https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.12
- Module source and mutex contract: https://github.com/namazso/PawnIO.Modules/blob/0.2.12/LpcIO.p
- OEM module hash corroboration: https://github.com/KiryaChainik/ONEXTweaks/blob/fb8d59b6200bdf2b4e606ee2e2b03b52d399e851/src/ONEXTweaks.PowerAgent/Program.cs
- Windows power status: https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-getsystempowerstatus
- WMI object lifetime background: https://github.com/dotnet/runtime/issues/117539

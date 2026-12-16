<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · **English** · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · [Français](README.fr.md)

> [Login ON/OFF · OFF → ON → OFF](RELEASE_NOTES_v0.3.12.md)  
> Hide and X keep monitoring unchanged. Exit is at the bottom right and asks for confirmation during monitoring. Device · Logs contains language and diagnostics.  
> **v0.3.12 · 2026-12-16**  
> The app now supports 8 languages. It follows Windows by default. Change the language in Device · Logs, then exit fully and reopen. For the 95% target, set OneXConsole to 95%. All other targets require a 100% console limit.

# OneX Auto Bypass

Automatically enables battery bypass when the handheld is plugged in and reaches your chosen charge level.

**Windows 11 x64**  
**ONEXPLAYER 3** · Experimental support for X2 Mini, X2 Mini Pro and APEX (AMD). The board must match a supported profile. Charging may stop or the battery may drain unexpectedly.

> [!WARNING]
> **You are responsible for installing and using this software.** This is an unofficial utility. Back up your data and settings first.

**[Download · v0.3.12 Setup.exe](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/OneX_Auto_Bypass_Setup_v0.3.12.exe)** · [Full guide · 한국어](README_KO.md) · [SHA-256](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/SHA256SUMS.txt)

## Getting started

1. Exit the app and games and run the installer. `OneX_Auto_Bypass_Setup_v0.3.12.exe` → **OXP3 Auto Bypass** · OneXConsole 95% / OFF
2. X2 Mini Pro and APEX require PawnIO 2.2.0. Fully exit OneXConsole after each change, before each check and during monitoring. OXP3 and X2 Mini do not require PawnIO.
3. Plug in power. In OneXConsole switch from OFF to temporary ON (cleared on sleep or shutdown), then back to OFF. Confirm each step in the app. Avoid Always On.

## How it works

Set `Target (%)` to 50–100% (default 95%), press `Save`, then `Start monitoring`. At 95%, three readings of at least 95% spaced at least 10 seconds apart enable bypass. At 90% or below, or when unplugged, the app releases its own bypass.

If readings fail, stop monitoring and verify charging in OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

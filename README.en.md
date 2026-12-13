<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · **English** · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · [Français](README.fr.md)

> **Documentation update · 2026-12-13**  
> The overview and setup guide are now available in eight languages. The app interface and downloads are unchanged.

# OneX Auto Bypass

Automatically enables battery bypass when the handheld is plugged in and reaches your chosen charge level.

**Windows 11 x64**  
**ONEXPLAYER 3** · Experimental support for X2 Mini, X2 Mini Pro and APEX (AMD). The board must match a supported profile. Charging may stop or the battery may drain unexpectedly.

> [!WARNING]
> **You are responsible for installing and using this software.** This is an unofficial utility. Back up your data and settings first.

**[Download · v0.3.5 ZIP](https://github.com/ND091024/OneX-Auto-Bypass/raw/refs/heads/main/downloads/OneX_Auto_Bypass_v0_3_5.zip)** · [Full guide · 한국어](README_KO.md)

## Getting started

1. Extract the entire ZIP to a new writable folder and run `Install.cmd`. Set the OneXConsole charge limit to **100%** and turn bypass OFF.
2. X2 Mini Pro and APEX require PawnIO 2.2.0. Fully exit OneXConsole after each change, before each check and during monitoring. OXP3 and X2 Mini do not require PawnIO.
3. Plug in power. In OneXConsole switch from OFF to temporary ON (cleared on sleep or shutdown), then back to OFF. Confirm each step in the app. Avoid Always On.

## How it works

Set `전환 잔량 (%)` to 50–100% (default 100%), press `기준 저장`, then `자동 감시 시작`. At 80%, three readings of at least 80% spaced at least 10 seconds apart enable bypass. At 75% or below, or when unplugged, the app releases its own bypass.

If readings fail, stop monitoring and verify charging in OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

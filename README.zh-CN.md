<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · **简体中文** · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · [Français](README.fr.md)

> [Login ON/OFF · OFF → ON → OFF](RELEASE_NOTES_v0.3.12.md)  
> 隐藏和 X 保持监控状态。退出位于右下角。  
> **v0.3.12 · 2026-12-16**  
> 应用现支持 8 种语言，默认跟随 Windows 显示语言。在设备与诊断中更改后，请完全退出并重新打开应用。 阈值为 95% 时，OneXConsole 上限也应为 95%。其他阈值要求上限为 100%。

# OneX Auto Bypass

连接充电器时，电量达到设定值后自动开启旁路供电。

**Windows 11 x64**  
主要支持 **ONEXPLAYER 3**。X2 Mini、X2 Mini Pro 和 APEX（AMD）仅在匹配的主板上提供实验性支持。可能出现充电中断或意外放电。

> [!WARNING]
> **安装和使用本软件的责任由安装者本人承担。** 这是非官方工具。请先备份数据和设置。

**[下载 · v0.3.12 Setup.exe](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/OneX_Auto_Bypass_Setup_v0.3.12.exe)** · [详细指南 · 한국어](README_KO.md) · [SHA-256](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/SHA256SUMS.txt)

## 快速入门

1. 退出应用和游戏，然后运行安装程序。 `OneX_Auto_Bypass_Setup_v0.3.12.exe` → **OXP3 Auto Bypass** · OneXConsole 95% / OFF
2. X2 Mini Pro 和 APEX 需要 PawnIO 2.2.0。每次更改设置后，先完全退出 OneXConsole 再确认，监控期间也请保持退出。OXP3 和 X2 Mini 无需 PawnIO。
3. 接入充电器，在 OneXConsole 中依次设为关闭、临时开启（睡眠或关机时解除）、关闭，每一步都在应用中确认。

## 工作原理

将 `阈值 (%)` 设为 50% 至 100%（默认 95%），依次点击 `保存` 和 `开始监控`。以 95% 为例，间隔至少 10 秒连续三次检测到电量不低于 95% 时开启旁路供电。

电量降至 90% 或以下，或拔掉充电器时，应用会解除自己开启的旁路供电。读取失败时请停止监控，并在 OneXConsole 中检查充电状态。

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

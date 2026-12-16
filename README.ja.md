<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · **日本語** · [简体中文](README.zh-CN.md) · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · [Français](README.fr.md)

> [Login ON/OFF · OFF → ON → OFF](RELEASE_NOTES_v0.3.12.md)  
> 非表示と X では監視状態を維持します。終了は右下にあります。  
> **v0.3.12 · 2026-12-16**  
> アプリが8言語に対応しました。既定は Windows の表示言語です。機器・診断で変更後、アプリを完全に終了して再起動してください。 95% の場合は OneXConsole の上限も 95% に、その他の場合は 100% に設定します。

# OneX Auto Bypass

充電器の接続中にバッテリー残量が指定値に達すると、バイパス給電に切り替えます。

**Windows 11 x64**  
**ONEXPLAYER 3** が対象です。X2 Mini、X2 Mini Pro、APEX（AMD）は対応基板でのみ試験対応しています。充電の停止や予期しない放電が起こる可能性があります。

> [!WARNING]
> **インストールと使用はご自身の責任で行ってください。** 非公式ツールです。事前にデータと設定をバックアップしてください。

**[ダウンロード · v0.3.12 Setup.exe](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/OneX_Auto_Bypass_Setup_v0.3.12.exe)** · [詳細ガイド · 한국어](README_KO.md) · [SHA-256](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/SHA256SUMS.txt)

## 導入手順

1. アプリとゲームを終了し、インストーラーを実行してください。 `OneX_Auto_Bypass_Setup_v0.3.12.exe` → **OXP3 Auto Bypass** · OneXConsole 95% / OFF
2. X2 Mini Pro と APEX では PawnIO 2.2.0 が必要です。設定変更後は毎回 OneXConsole を完全に終了してから確認し、監視中も起動しないでください。OXP3 と X2 Mini では PawnIO は不要です。
3. 充電器を接続し、OneXConsole で OFF → 一時 ON（スリープ・終了時に解除）→ OFF の順に切り替え、各段階でアプリの確認ボタンを押します。

## 動作の仕組み

`しきい値 (%)` を 50～100%（初期値 95%）に設定し、`保存` → `監視開始` を押します。95% に設定した場合、10秒以上の間隔で3回連続して95%以上を確認すると ON になります。

90% 以下になるか充電器を外すと、アプリが有効にしたバイパスを解除します。読み取りに失敗したら監視を停止し、OneXConsole で充電状態を確認してください。

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

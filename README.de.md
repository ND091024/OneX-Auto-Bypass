<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · **Deutsch** · [Français](README.fr.md)

> [Login ON/OFF · OFF → ON → OFF](RELEASE_NOTES_v0.3.12.md)  
> Ausblenden und X lassen die Überwachung unverändert. Beenden ist unten rechts.  
> **v0.3.12 · 2026-12-16**  
> Die App unterstützt 8 Sprachen und übernimmt standardmäßig die Windows-Sprache. Unter Diagnose ändern, die App vollständig beenden und neu öffnen. Bei 95 % auch das OneXConsole-Limit auf 95 % setzen. Sonst sind 100 % erforderlich.

# OneX Auto Bypass

Schaltet bei angeschlossenem Netzteil auf direkte Stromversorgung um, sobald der Akku den gewählten Ladestand erreicht.

**Windows 11 x64**  
**ONEXPLAYER 3** · Experimentelle Unterstützung für X2 Mini, X2 Mini Pro und APEX (AMD) mit passender Hauptplatine. Der Ladevorgang kann abbrechen oder der Akku sich unerwartet entladen.

> [!WARNING]
> **Installation und Nutzung erfolgen auf eigene Verantwortung.** Inoffizielles Hilfsprogramm. Sichern Sie zuerst Ihre Daten und Einstellungen.

**[Download · v0.3.12 Setup.exe](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/OneX_Auto_Bypass_Setup_v0.3.12.exe)** · [Ausführliche Anleitung · 한국어](README_KO.md) · [SHA-256](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/SHA256SUMS.txt)

## Einrichtung

1. App und Spiele schließen und das Installationsprogramm starten. `OneX_Auto_Bypass_Setup_v0.3.12.exe` → **OXP3 Auto Bypass** · OneXConsole 95% / OFF
2. X2 Mini Pro und APEX benötigen PawnIO 2.2.0. Beenden Sie OneXConsole nach jeder Änderung vollständig, bevor Sie den Wert prüfen. Während der Überwachung muss es geschlossen bleiben. OXP3 und X2 Mini benötigen kein PawnIO.
3. Schließen Sie das Netzteil an. Wechseln Sie in OneXConsole von OFF auf temporäres ON (bis zum Ruhezustand oder Ausschalten) und zurück auf OFF. Bestätigen Sie jeden Schritt in der App.

## Funktionsweise

Wählen Sie für `Schwelle (%)` 50 bis 100 % (Standard 95 %). Drücken Sie `Speichern` und dann `Überwachung starten`. Bei einer Schwelle von 95 % aktivieren drei aufeinanderfolgende Messwerte ab 95 % im Abstand von mindestens 10 Sekunden den Bypass.

Bei höchstens 90 % oder beim Abziehen des Netzteils schaltet die App den von ihr aktivierten Bypass aus. Bei Lesefehlern beenden Sie die Überwachung und prüfen den Ladestatus in OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

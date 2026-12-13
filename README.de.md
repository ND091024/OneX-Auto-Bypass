<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · **Deutsch** · [Français](README.fr.md)

> **Dokumentationsupdate · 2026-12-13**  
> Übersicht und Einrichtung sind jetzt in acht Sprachen verfügbar. Oberfläche und Downloads bleiben unverändert.

# OneX Auto Bypass

Schaltet bei angeschlossenem Netzteil auf direkte Stromversorgung um, sobald der Akku den gewählten Ladestand erreicht.

**Windows 11 x64**  
**ONEXPLAYER 3** · Experimentelle Unterstützung für X2 Mini, X2 Mini Pro und APEX (AMD) mit passender Hauptplatine. Der Ladevorgang kann abbrechen oder der Akku sich unerwartet entladen.

> [!WARNING]
> **Installation und Nutzung erfolgen auf eigene Verantwortung.** Inoffizielles Hilfsprogramm. Sichern Sie zuerst Ihre Daten und Einstellungen.

**[Download · v0.3.5 ZIP](https://github.com/ND091024/OneX-Auto-Bypass/raw/refs/heads/main/downloads/OneX_Auto_Bypass_v0_3_5.zip)** · [Ausführliche Anleitung · 한국어](README_KO.md)

## Einrichtung

1. Entpacken Sie die gesamte ZIP-Datei in einen neuen beschreibbaren Ordner und starten Sie `Install.cmd`. Stellen Sie in OneXConsole die Ladegrenze auf **100 %** und den Bypass auf OFF.
2. X2 Mini Pro und APEX benötigen PawnIO 2.2.0. Beenden Sie OneXConsole nach jeder Änderung vollständig, bevor Sie den Wert prüfen. Während der Überwachung muss es geschlossen bleiben. OXP3 und X2 Mini benötigen kein PawnIO.
3. Schließen Sie das Netzteil an. Wechseln Sie in OneXConsole von OFF auf temporäres ON (bis zum Ruhezustand oder Ausschalten) und zurück auf OFF. Bestätigen Sie jeden Schritt in der App.

## Funktionsweise

Wählen Sie für `전환 잔량 (%)` 50 bis 100 % (Standard 100 %). Drücken Sie `기준 저장` und dann `자동 감시 시작`. Bei einer Schwelle von 80 % aktivieren drei aufeinanderfolgende Messwerte ab 80 % im Abstand von mindestens 10 Sekunden den Bypass.

Bei höchstens 75 % oder beim Abziehen des Netzteils schaltet die App den von ihr aktivierten Bypass aus. Bei Lesefehlern beenden Sie die Überwachung und prüfen den Ladestatus in OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

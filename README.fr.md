<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · **Français**

> [Login ON/OFF · OFF → ON → OFF](RELEASE_NOTES_v0.3.12.md)  
> Masquer et X conservent la surveillance. Quitter se trouve en bas à droite.  
> **v0.3.12 · 2026-12-16**  
> L’application prend en charge 8 langues et suit Windows par défaut. Modifiez la langue dans Diagnostic, quittez complètement l’application et relancez-la. Pour le seuil de 95 %, réglez OneXConsole sur 95 %. Les autres seuils exigent 100 %.

# OneX Auto Bypass

Lorsque la console est branchée, l’application active l’alimentation directe dès que la batterie atteint le seuil choisi.

**Windows 11 x64**  
**ONEXPLAYER 3** · Prise en charge expérimentale des X2 Mini, X2 Mini Pro et APEX (AMD) selon la carte mère. La charge peut s’interrompre ou la batterie se décharger de façon inattendue.

> [!WARNING]
> **Vous assumez la responsabilité de l’installation et de l’utilisation du logiciel.** Cet outil est indépendant. Sauvegardez vos données et vos réglages avant de commencer.

**[Télécharger · v0.3.12 Setup.exe](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/OneX_Auto_Bypass_Setup_v0.3.12.exe)** · [Guide complet · 한국어](README_KO.md) · [SHA-256](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/SHA256SUMS.txt)

## Premiers pas

1. Fermez l’application et les jeux, puis lancez le programme d’installation. `OneX_Auto_Bypass_Setup_v0.3.12.exe` → **OXP3 Auto Bypass** · OneXConsole 95% / OFF
2. Sur X2 Mini Pro et APEX, installez PawnIO 2.2.0 et quittez complètement OneXConsole après chaque réglage, avant chaque vérification et pendant la surveillance. PawnIO est inutile sur OXP3 et X2 Mini.
3. Branchez le chargeur. Dans OneXConsole, passez de OFF à ON temporaire (désactivé en veille ou à l’arrêt), puis revenez à OFF. Confirmez chaque étape dans l’application.

## Fonctionnement

Réglez `Seuil (%)` entre 50 et 100 % (95 % par défaut), puis appuyez sur `Enregistrer` et `Surveiller`. Avec un seuil de 95 %, trois mesures consécutives à 95 % ou plus, espacées d’au moins 10 secondes, activent le bypass. À 90 % ou moins ou au débranchement, l’application désactive le bypass qu’elle a activé.

En cas d’erreur de lecture, arrêtez la surveillance et vérifiez la charge dans OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

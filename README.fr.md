<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · **Français**

> **Mise à jour de la documentation · 2026-12-13**  
> La présentation et le guide de démarrage sont disponibles en huit langues. L’interface et les fichiers à télécharger restent inchangés.

# OneX Auto Bypass

Lorsque la console est branchée, l’application active l’alimentation directe dès que la batterie atteint le seuil choisi.

**Windows 11 x64**  
**ONEXPLAYER 3** · Prise en charge expérimentale des X2 Mini, X2 Mini Pro et APEX (AMD) selon la carte mère. La charge peut s’interrompre ou la batterie se décharger de façon inattendue.

> [!WARNING]
> **Vous assumez la responsabilité de l’installation et de l’utilisation du logiciel.** Cet outil est indépendant. Sauvegardez vos données et vos réglages avant de commencer.

**[Télécharger · v0.3.5 ZIP](https://github.com/ND091024/OneX-Auto-Bypass/raw/refs/heads/main/downloads/OneX_Auto_Bypass_v0_3_5.zip)** · [Guide complet · 한국어](README_KO.md)

## Premiers pas

1. Décompressez le ZIP dans un nouveau dossier accessible en écriture et lancez `Install.cmd`. Dans OneXConsole, réglez la limite de charge sur **100 %** et le bypass sur OFF.
2. Sur X2 Mini Pro et APEX, installez PawnIO 2.2.0 et quittez complètement OneXConsole après chaque réglage, avant chaque vérification et pendant la surveillance. PawnIO est inutile sur OXP3 et X2 Mini.
3. Branchez le chargeur. Dans OneXConsole, passez de OFF à ON temporaire (désactivé en veille ou à l’arrêt), puis revenez à OFF. Confirmez chaque étape dans l’application.

## Fonctionnement

Réglez `전환 잔량 (%)` entre 50 et 100 % (100 % par défaut), puis appuyez sur `기준 저장` et `자동 감시 시작`. Avec un seuil de 80 %, trois mesures consécutives à 80 % ou plus, espacées d’au moins 10 secondes, activent le bypass. À 75 % ou moins ou au débranchement, l’application désactive le bypass qu’elle a activé.

En cas d’erreur de lecture, arrêtez la surveillance et vérifiez la charge dans OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

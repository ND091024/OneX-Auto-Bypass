<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · **Português (BR)** · [Deutsch](README.de.md) · [Français](README.fr.md)

> [Login ON/OFF · OFF → ON → OFF](RELEASE_NOTES_v0.3.12.md)  
> Ocultar e X mantêm o monitoramento. Sair fica no canto inferior direito.  
> **v0.3.12 · 2026-12-16**  
> O app aceita 8 idiomas e usa o idioma do Windows por padrão. Altere em Diagnóstico, feche o app por completo e abra-o novamente. Para o limite de 95%, use 95% no OneXConsole. Os demais exigem 100%.

# OneX Auto Bypass

Ativa a alimentação direta quando a bateria atinge o nível escolhido com o carregador conectado.

**Windows 11 x64**  
**ONEXPLAYER 3** · Suporte experimental para X2 Mini, X2 Mini Pro e APEX (AMD) com placa compatível. A carga pode parar ou a bateria pode descarregar inesperadamente.

> [!WARNING]
> **A instalação e o uso são de responsabilidade de quem instala o programa.** Ferramenta não oficial. Faça backup dos dados e das configurações antes de começar.

**[Baixar · v0.3.12 Setup.exe](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/OneX_Auto_Bypass_Setup_v0.3.12.exe)** · [Guia completo · 한국어](README_KO.md) · [SHA-256](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/SHA256SUMS.txt)

## Primeiros passos

1. Feche o aplicativo e os jogos e execute o instalador. `OneX_Auto_Bypass_Setup_v0.3.12.exe` → **OXP3 Auto Bypass** · OneXConsole 95% / OFF
2. X2 Mini Pro e APEX exigem PawnIO 2.2.0. Feche totalmente o OneXConsole após cada alteração, antes de cada verificação e durante o monitoramento. OXP3 e X2 Mini dispensam PawnIO.
3. Conecte o carregador. No OneXConsole, passe de OFF para ON temporário (desativado ao suspender ou desligar) e volte para OFF. Confirme cada etapa no aplicativo.

## Como funciona

Defina `Limite (%)` entre 50 e 100% (padrão de 95%). Toque em `Salvar` e depois em `Monitorar`. Com o limite em 95%, três leituras consecutivas de pelo menos 95%, com intervalo mínimo de 10 segundos, ativam o bypass.

Ao cair para 90% ou menos ou desconectar o carregador, o aplicativo desativa o bypass que ele ativou. Se a leitura falhar, pare o monitoramento e confira a carga no OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

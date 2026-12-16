<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · **Português (BR)** · [Deutsch](README.de.md) · [Français](README.fr.md)

> [Login ON/OFF · OFF → ON → OFF](RELEASE_NOTES_v0.3.10.md)  
> **v0.3.10 · 2026-12-16**  
> O app aceita 8 idiomas e usa o idioma do Windows por padrão. Altere em configurações, no topo, feche o app por completo e abra-o novamente. Para o limite de 95%, use 95% no OneXConsole. Os demais exigem 100%.

# OneX Auto Bypass

Ativa a alimentação direta quando a bateria atinge o nível escolhido com o carregador conectado.

**Windows 11 x64**  
**ONEXPLAYER 3** · Suporte experimental para X2 Mini, X2 Mini Pro e APEX (AMD) com placa compatível. A carga pode parar ou a bateria pode descarregar inesperadamente.

> [!WARNING]
> **A instalação e o uso são de responsabilidade de quem instala o programa.** Ferramenta não oficial. Faça backup dos dados e das configurações antes de começar.

**[Baixar · v0.3.10 ZIP](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.10/OneX_Auto_Bypass_v0_3_10.zip)** · [Guia completo · 한국어](README_KO.md)

## Primeiros passos

1. Extraia todo o ZIP em uma nova pasta com permissão de gravação e execute `Install.cmd`. No OneXConsole, defina o limite de carga em **95%** e desligue o bypass.
2. X2 Mini Pro e APEX exigem PawnIO 2.2.0. Feche totalmente o OneXConsole após cada alteração, antes de cada verificação e durante o monitoramento. OXP3 e X2 Mini dispensam PawnIO.
3. Conecte o carregador. No OneXConsole, passe de OFF para ON temporário (desativado ao suspender ou desligar) e volte para OFF. Confirme cada etapa no aplicativo.

## Como funciona

Defina `Limite (%)` entre 50 e 100% (padrão de 95%). Toque em `Salvar` e depois em `Monitorar`. Com o limite em 95%, três leituras consecutivas de pelo menos 95%, com intervalo mínimo de 10 segundos, ativam o bypass.

Ao cair para 90% ou menos ou desconectar o carregador, o aplicativo desativa o bypass que ele ativou. Se a leitura falhar, pare o monitoramento e confira a carga no OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

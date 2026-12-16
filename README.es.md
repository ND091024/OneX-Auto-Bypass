<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · **Español** · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · [Français](README.fr.md)

> [Login ON/OFF · OFF → ON → OFF](RELEASE_NOTES_v0.3.12.md)  
> Ocultar y X mantienen la supervisión. Salir está abajo a la derecha.  
> **v0.3.12 · 2026-12-16**  
> La aplicación admite 8 idiomas y usa el de Windows por defecto. Cámbielo en Diagnóstico, cierre la aplicación por completo y vuelva a abrirla. Para el umbral del 95 %, use el límite del 95 % en OneXConsole. Los demás requieren el 100 %.

# OneX Auto Bypass

Activa la alimentación directa al alcanzar el nivel de batería elegido con el cargador conectado.

**Windows 11 x64**  
**ONEXPLAYER 3** · Compatibilidad experimental con X2 Mini, X2 Mini Pro y APEX (AMD) en placas compatibles. La carga podría interrumpirse o la batería podría descargarse de forma inesperada.

> [!WARNING]
> **La instalación y el uso son responsabilidad de quien instala el programa.** Herramienta no oficial. Guarda una copia de tus datos y ajustes antes de empezar.

**[Descargar · v0.3.12 Setup.exe](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/OneX_Auto_Bypass_Setup_v0.3.12.exe)** · [Guía completa · 한국어](README_KO.md) · [SHA-256](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/SHA256SUMS.txt)

## Primeros pasos

1. Cierra la aplicación y los juegos y ejecuta el instalador. `OneX_Auto_Bypass_Setup_v0.3.12.exe` → **OXP3 Auto Bypass** · OneXConsole 95% / OFF
2. X2 Mini Pro y APEX requieren PawnIO 2.2.0. Cierra OneXConsole por completo después de cada cambio, antes de cada comprobación y durante la supervisión. OXP3 y X2 Mini no requieren PawnIO.
3. Conecta el cargador. En OneXConsole pasa de OFF a ON temporal (se desactiva al suspender o apagar) y vuelve a OFF. Confirma cada paso en la aplicación.

## Funcionamiento

Ajusta `Umbral (%)` entre 50 y 100 % (95 % por defecto). Pulsa `Guardar` y luego `Iniciar control`. Con el umbral al 95 %, el bypass se activa tras tres lecturas consecutivas del 95 % o más, separadas al menos 10 segundos.

Al bajar al 90 % o desconectar el cargador, la aplicación desactiva el bypass que activó. Si falla la lectura, detén la supervisión y comprueba la carga en OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

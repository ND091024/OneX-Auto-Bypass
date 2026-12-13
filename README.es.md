<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

[한국어](README.md) · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · **Español** · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · [Français](README.fr.md)

> **Actualización de la documentación · 2026-12-13**  
> La presentación y la guía de inicio ya están disponibles en ocho idiomas. La interfaz y los archivos de descarga siguen igual.

# OneX Auto Bypass

Activa la alimentación directa al alcanzar el nivel de batería elegido con el cargador conectado.

**Windows 11 x64**  
**ONEXPLAYER 3** · Compatibilidad experimental con X2 Mini, X2 Mini Pro y APEX (AMD) en placas compatibles. La carga podría interrumpirse o la batería podría descargarse de forma inesperada.

> [!WARNING]
> **La instalación y el uso son responsabilidad de quien instala el programa.** Herramienta no oficial. Guarda una copia de tus datos y ajustes antes de empezar.

**[Descargar · v0.3.5 ZIP](https://github.com/ND091024/OneX-Auto-Bypass/raw/refs/heads/main/downloads/OneX_Auto_Bypass_v0_3_5.zip)** · [Guía completa · 한국어](README_KO.md)

## Primeros pasos

1. Extrae todo el ZIP en una carpeta nueva con permisos de escritura y ejecuta `Install.cmd`. En OneXConsole fija el límite de carga en **100 %** y desactiva el bypass.
2. X2 Mini Pro y APEX requieren PawnIO 2.2.0. Cierra OneXConsole por completo después de cada cambio, antes de cada comprobación y durante la supervisión. OXP3 y X2 Mini no requieren PawnIO.
3. Conecta el cargador. En OneXConsole pasa de OFF a ON temporal (se desactiva al suspender o apagar) y vuelve a OFF. Confirma cada paso en la aplicación.

## Funcionamiento

Ajusta `전환 잔량 (%)` entre 50 y 100 % (100 % por defecto). Pulsa `기준 저장` y luego `자동 감시 시작`. Con el umbral al 80 %, el bypass se activa tras tres lecturas consecutivas del 80 % o más, separadas al menos 10 segundos.

Al bajar al 75 % o desconectar el cargador, la aplicación desactiva el bypass que activó. Si falla la lectura, detén la supervisión y comprueba la carga en OneXConsole.

[UPDATE](UPDATE_KO.md) · [NOTICE](NOTICE.md)

<p align="center">
  <img src="assets/readme-banner.png" width="100%" alt="OneX Auto Bypass">
</p>

**한국어** · [English](README.en.md) · [日本語](README.ja.md) · [简体中文](README.zh-CN.md) · [Español](README.es.md) · [Português (BR)](README.pt-BR.md) · [Deutsch](README.de.md) · [Français](README.fr.md)

> [단일 설치 파일](RELEASE_NOTES_v0.3.12.md)  
> 창 숨기기와 X는 현재 감시 상태를 유지합니다. 오른쪽 아래의 앱 종료는 감시 중 한 번 더 확인합니다. 기기 · 진단에서 언어와 로그를 확인하세요.  
> **v0.3.12 · 2026-12-16**  
> 상단 오른쪽에서 블랙·화이트 테마를 선택하세요. 앱 화면이 8개 언어를 지원합니다. 기본값은 Windows 표시 언어입니다. 기기 · 진단에서 변경한 뒤 앱을 완전히 종료하고 다시 실행하세요. 전환 기준이 95%면 OneXConsole 상한도 95%로 맞추세요. 그 외 기준은 상한 100%가 필요합니다.

# OneX Auto Bypass

충전기가 연결된 지원 기기에서 설정한 배터리 잔량에 도달하면 바이패스 전원을 켜는 Windows 11 x64용 개인 제작 유틸리티입니다.

**대상 기기 | 395+ · 388 · G3E 탑재 ONEXPLAYER 중 아래 4개 모델**

기본 지원 모델은 ONEXPLAYER 3(OXP3)입니다. X2 Mini, X2 Mini Pro, APEX(AMD)는 실험 지원 모델입니다. 같은 칩을 사용해도 보드 모델이 일치해야 합니다.

> [!WARNING]
> **설치 및 사용에 대한 책임은 설치자 본인에게 있습니다.**
>
> 이 앱은 기기의 충전 및 바이패스 상태를 변경합니다. 기종이나 펌웨어에 따라 충전 중단, 예상치 못한 방전 또는 전원 불안정이 발생할 수 있습니다. 설치 전에 지원 기종과 필수 조건을 확인하고, 이상이 생기면 자동 감시를 중지한 뒤 제조사 도구에서 충전 상태를 확인하세요.
>
> 제조사의 공식 제품이 아닌 개인 제작 도구입니다. 설치자는 기기와의 호환성을 확인하고 중요한 데이터를 백업한 뒤 설치 여부를 직접 결정하세요. 모든 환경에서의 정상 동작은 보장되지 않습니다.
>
> 이 안내는 관련 법령에 따라 배제하거나 제한할 수 없는 책임을 면제하지 않습니다. 제3자 구성 요소에는 해당 라이선스가 적용됩니다.

**[v0.3.12 Setup.exe 다운로드 · 395+ / 388 / G3E 대상 모델](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/OneX_Auto_Bypass_Setup_v0.3.12.exe)** · [기종별 사용 설명서](README_KO.md) · [업데이트 안내](UPDATE_KO.md) · [SHA-256](https://github.com/ND091024/OneX-Auto-Bypass/releases/download/v0.3.12/SHA256SUMS.txt)

## 시작하기

1. [지원 모델과 필수 조건](README_KO.md)을 확인하세요. 기존 설치를 업데이트한다면 먼저 업데이트 안내를 따르세요.
2. 앱과 게임을 종료한 뒤 설치 파일을 실행하세요. `OneX_Auto_Bypass_Setup_v0.3.12.exe` → **OXP3 Auto Bypass** · OneXConsole 95% / OFF
3. **전환 잔량 (%)**에 50부터 100까지 정수를 입력하고 **기준 저장**을 누르세요. 기본값은 95%입니다.
4. 예를 들어 95%를 지정하면 충전기가 연결된 상태에서 10초 이상의 간격으로 세 번 연속 95% 이상을 확인한 뒤 바이패스를 켭니다. 90% 이하로 떨어지거나 충전기를 분리하면 앱이 켠 바이패스를 해제합니다.

## 호환성

- ONEXPLAYER 3는 제조사 WMI를 사용합니다. 기본값 사용 시 OneXConsole 충전 상한도 95%로 설정하세요.
- X2 Mini, APEX와 X2 Mini Pro는 조건부 실험 지원입니다. APEX와 X2 Mini Pro는 PawnIO 2.2.0과 OneXConsole 완전 종료가 필요합니다. OXP3와 X2 Mini에서는 PawnIO가 필요하지 않습니다.

제조사 공식 앱이 아닙니다. 사용 전 모델과 펌웨어에 맞는 동작을 확인하세요. 기기에서 응답을 확인할 수 없는 경우 자동 제어를 중지하고 설명서의 복구 절차를 확인하세요.

[빌드 스크립트](Build.cmd) · [구성 파일 검증 목록](SHA256SUMS.txt) · [외부 구성 요소 안내](third_party/README.md) · [기술 참고 및 고지](NOTICE.md)

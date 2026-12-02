<p align="center"><img src="Storyboard/assets/daybox-mark.svg" width="76" alt="DayBox 로고"></p>
<h1 align="center">DayBox</h1>
<p align="center"><strong>한국어</strong> · <a href="README.en.md">English</a></p>
<p align="center"><strong>오늘 일정, 내가 고른 위젯, 자주 여는 도구를 Windows 바탕화면 한곳에.</strong></p>

<p align="center">
  <a href="#빠른-시작"><img src="https://img.shields.io/badge/Windows%2011-x64-8d76ed?style=flat-square&logo=windows11&logoColor=white" alt="Windows 11 x64"></a>
  <a href="#소스에서-실행"><img src="https://img.shields.io/badge/.NET%2010-WPF-6b52b4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10과 WPF"></a>
  <a href="https://github.com/ghminx/DayBox/releases"><img src="https://img.shields.io/badge/GitHub%20Releases-Windows%20x64-87d1bb?style=flat-square&logo=github&logoColor=white" alt="GitHub Releases Windows x64 배포 파일"></a>
</p>

![일정, 날씨, AI Usage, PC Status가 배치된 DayBox Home 스토리보드 소개 이미지](docs/showcase/daybox-cover.png)

**DayBox**는 Windows 바탕화면에 띄우는 개인 대시보드임. Home에서 일정과 PC 상태를 확인하고, Calendar에서 일정을 정리하며, Deck에서 작업에 필요한 도구를 실행할 수 있음. 일정과 화면 설정은 PC에 저장됨.

[빠른 시작](#빠른-시작) · [화면과 기능](#화면과-기능) · [위젯과 연동](#위젯과-연동) · [데이터 관리](#데이터-관리) · [스토리보드](Storyboard/README.md)

## 빠른 시작

1. Windows 11 x64에서 `DayBox-<버전>-x64-Setup.exe`를 실행해 현재 계정에 설치함. 기존 DayBox가 열려 있으면 먼저 트레이에서 종료함. [공개 릴리스](https://github.com/ghminx/DayBox/releases)에 ZIP만 있는 버전은 ZIP 전체를 전용 폴더에 풀고 `DayBox.exe`를 실행함.
2. 설치 폴더를 선택하고 완료 화면 또는 시작 메뉴에서 **DayBox**를 실행함. .NET 데스크톱 런타임이 포함됨. Windows **설정 → 앱 → 설치된 앱 → DayBox → 제거**로 프로그램을 제거해도 일정·설정·백업은 같은 계정에 보존됨.
3. 작업 표시줄의 알림 영역에서 **DayBox** 아이콘을 우클릭해 패널 표시·숨김, 위치 및 크기 편집, 종료를 선택함.

- **첫 일정**은 Calendar에서 날짜를 한 번 누른 뒤 목록의 **일정 추가**로 등록함. 종일·시간 일정, D-Day, 알림, 매달 같은 날짜 반복을 지원함.
- 월간 반복은 지정한 날짜가 없는 달에는 그달 말일에 표시함. 예를 들어 매달 31일 일정은 2월에는 28일 또는 29일, 4월에는 30일에 표시함.
- **첫 위젯**은 Home의 **위젯 추가**에서 고른 뒤 카드의 변이나 모서리를 끌어 크기를 조절함.
- **첫 실행 타일**은 **Deck → Deck 설정 → 버튼 추가**에서 앱·파일·폴더·웹 주소를 선택해 만듦.
- 미서명 미리보기 빌드에서 SmartScreen이 첫 실행 시 경고를 표시할 수 있음. Smart App Control이나 조직의 보안 정책에 따라 실행이 차단될 수 있음. [SmartScreen](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation) · [Smart App Control](https://support.microsoft.com/en-gb/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)
- 공식 릴리스의 `.sha256` 값과 `Get-FileHash -LiteralPath 'DayBox-0.4.0-win-x64.zip' -Algorithm SHA256` 결과를 대조하여 ZIP을 확인할 수 있음.
- v0.2.0에서 처음 올릴 때는 **설정 → About DayBox → 업데이트 확인 → 업데이트하고 다시 시작**을 선택함. v0.3.0부터는 시작 확인을 켜면 새 버전이 있을 때 화면에 업데이트 팝업을 표시함.
- v0.1.0에서는 기존 앱을 종료하고 새 ZIP 전체를 비어 있는 전용 `DayBox` 폴더에 풀어 한 번 수동으로 교체함. 같은 Windows 계정에서 실행하면 기존 일정과 설정을 읽음.

## 화면과 기능

| 화면 | 주요 기능 |
| --- | --- |
| **Home** | 오늘 일정·시계·날씨·즐겨찾기·메모 등을 조합함. 추천 배치 또는 직접 편집을 지원하며, 넓은 창과 좁은 창의 배치를 각각 저장함. |
| **Calendar** | 오늘을 기준으로 여러 주를 이어 보거나 월간 보기로 전환함. 이어 보기에서 월 경계를 표시하며, 주 시작 요일·배경·글꼴·강조 색상을 설정할 수 있음. |
| **Deck** | 설치된 앱, 포터블 실행 파일, 문서, 폴더, 웹 주소를 실행함. 프로젝트 런처로 여러 대상을 순서대로 열고, 타일의 아이콘·색상·순서를 편집할 수 있음. |
| **사용자 탭** | 업무나 모니터링 용도의 탭을 추가함. 탭마다 위젯 구성과 배치를 저장함. 화이트·다크·시스템 테마를 지원함. |

![월이 바뀌는 Calendar 화면과 실행 타일이 배치된 Deck 화면을 소개하는 스토리보드 예시](docs/showcase/daybox-calendar-deck.png)

## 위젯과 연동

| 용도 | 위젯 및 조건 |
| --- | --- |
| 하루 정리 | **오늘 일정**, **시계**, **즐겨찾기**, **스티커 메모**. 일정은 Calendar와, 즐겨찾기는 Deck과 연결됨. |
| 개발과 PC 상태 | **AI Usage**에서 연결한 Codex·Claude Code 사용량과 세션을 표시함. **PC Status**와 **프로세스**에서 CPU·메모리·외장 GPU 등 Windows에서 읽을 수 있는 지표를 확인함. |
| 기기 조작 | **화면 밝기**는 밝기 조절을 지원하는 모니터와 단축키에 적용됨. **무선 기기 배터리**는 Windows가 잔량을 제공하는 Bluetooth 기기와 일부 USB 동글을 지원함. |
| 스마트홈 | **Home Assistant** 위젯에 서버를 연결해 조명·스위치·가전·센서 카드를 표시하고 편집함. 삼성 가전과 미니빅 등록 화면에 바로 접근할 수 있음. 기기 연동 및 Bluetooth 설정은 Home Assistant에서 수행함. |
| 재생과 소리 | **미디어**에서 호환되는 Windows 재생 세션을 제어함. **기본 오디오 장치**에서 출력·입력 장치를 고를 수 있음. |
| 지도와 생활 | **날씨**는 위치 사용을 허용한 뒤 Open-Meteo 예보를 표시함. Home과 사용자 탭에서 **네이버 지도**와 **SmartThings**를 추가할 수 있으며 WebView2 런타임 및 인터넷 연결을 사용함. SmartThings 사용에는 삼성 계정이 필요함. |

대상 PC에 WebView2 런타임이 없으면 [Microsoft 공식 페이지](https://developer.microsoft.com/en-us/microsoft-edge/webview2/#download)에서 설치할 수 있음.

[AI Usage 연결 안내](docs/ai-agent-widget.md) · [지원 기기와 위젯 상세](docs/개발설계서.md)

## 데이터 관리

일정을 저장하거나 위젯 배치를 적용하면 원본 데이터 `%LOCALAPPDATA%\DayBox\daybox.db`에 바로 반영됨. 같은 Windows 계정에서 새 ZIP으로 교체해도 이 데이터를 그대로 읽음.

### 자동 백업 찾기

- 저장된 데이터가 생기면 DayBox가 시작·종료 시와 실행 중 1분마다 자동 백업 필요 여부를 확인함. **설정 → 데이터**를 열어도 바로 확인하며 **자동 전체 백업**에서 최근 파일 이름을 볼 수 있음.
- 파일 탐색기 주소창에 `%LOCALAPPDATA%\DayBox\Backups\Automatic`을 입력하면 `자동-YYYY-MM-DD.daybox`를 찾을 수 있음. 자동 백업은 하루 최대 한 번 저장되며 최근 성공본 7개를 보관함.
- 백업을 만든 뒤 저장한 일정과 위젯 변경은 원본에 바로 반영됨. 그 변경까지 담은 파일이 당장 필요하면 **설정 → 데이터 → 전체 내보내기**에서 저장 위치를 고름.

### 다른 PC로 옮기기

| 옮길 범위 | 보내는 PC에서 저장 | 받는 PC에서 적용 |
| --- | --- | --- |
| **일정만** | **설정 → 데이터 → 일정 내보내기**로 `.daybox-schedules` 저장 | **설정 → 데이터 → 일정 가져오기**에서 파일 선택. 받는 PC의 일정을 교체하며 Deck·위젯·화면 설정은 유지함. |
| **일정과 설정 전체** | **설정 → 데이터 → 전체 내보내기**로 `.daybox` 저장 | **설정 → 데이터 → 전체 가져오기**에서 파일 선택. 일정·Deck·사용자 탭·위젯 배치·스티커 메모·화면 설정을 백업 시점으로 되돌림. 같은 PC를 복구할 때도 이 메뉴를 사용함. |

내보내기는 Windows 저장 창, 가져오기는 Windows 열기 창으로 바로 연결됨. 저장한 파일을 USB나 공유 폴더로 옮김. 이미 만들어진 자동 백업 `.daybox`를 복사해 **전체 가져오기**에 쓰거나 **일정 가져오기**에서 일정만 불러올 수도 있음. 받을 PC에서는 적용 범위를 확인한 뒤 진행함. 앱은 적용 직전의 상태를 `%LOCALAPPDATA%\DayBox\Backups`에 보관하며, 적용 후 **가져오기 전으로 되돌리기**를 제공함.

전체 백업에 Windows 시작 등록, WebView2 로그인 세션, Deck이 가리키는 파일 원본은 포함되지 않음. 반복 일정을 옮길 때에는 양쪽에서 반복 일정을 지원하는 버전을 사용함.

## 소스에서 실행

Windows와 .NET 10 SDK가 필요함.

```powershell
dotnet run --project src/DayBox/DayBox.csproj
```

저장소 루트의 `DayBox.slnx`를 열거나 `dotnet build`로 앱과 테스트를 빌드할 수 있음.

- `src/DayBox/` — Windows 앱 소스와 리소스
- `Storyboard/` — 브라우저 시연과 화면 설계
- `Tests/` — 앱과 스토리보드의 자동 검증
- `docs/` — 개발 설계서·구현 기능 체크리스트·연동 안내

브라우저에서는 `Storyboard/index.html`을 열어 예시 데이터로 화면과 조작을 확인할 수 있음. [스토리보드 사용법](Storyboard/README.md) · [개발 설계서](docs/개발설계서.md) · [구현 기능과 남은 검증](docs/구현기능_체크리스트.md)

## 참고 자료

- 대시보드와 실행 타일의 구성은 [PhoneBox](https://github.com/ersinkoc/phonebox), 달력의 날짜 중심 흐름은 CalendarTask를 참고함. [PhoneBox 원본 고지](docs/phonebox-v0.9.32/LICENSE.txt)
- DayBox의 화면에 사용된 나눔스퀘어는 [폰트 라이선스](src/DayBox/Assets/Fonts/NanumSquare-OFL.txt)로 확인 가능함.

## 라이선스

DayBox는 [MIT License](LICENSE.txt)로 배포함. 포함된 라이브러리, 글꼴, 참고 이미지에는 각 원본 라이선스가 적용됨. [제3자 고지](docs/third-party-notices.txt) · [PhoneBox 참고 이미지 고지](docs/phonebox-v0.9.32/LICENSE.txt)

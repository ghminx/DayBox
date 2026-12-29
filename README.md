<p align="center"><img src="Storyboard/assets/daybox-mark.svg" width="76" alt="DayBox 로고"></p>
<h1 align="center">DayBox</h1>
<p align="center"><strong>한국어</strong> · <a href="README.en.md">English</a></p>
<p align="center">일정과 위젯을 확인하고, 자주 쓰는 앱과 파일을 Windows 바탕화면에서 바로 여세요.</p>

<p align="center">
  <a href="#설치와-업데이트"><img src="https://img.shields.io/badge/Windows%2011-x64-8d76ed?style=flat-square&logo=windows11&logoColor=white" alt="Windows 11 x64"></a>
  <a href="#소스에서-실행"><img src="https://img.shields.io/badge/.NET%2010-WPF-6b52b4?style=flat-square&logo=dotnet&logoColor=white" alt=".NET 10과 WPF"></a>
  <a href="https://github.com/ghminx/DayBox/releases"><img src="https://img.shields.io/badge/GitHub%20Releases-Windows%20x64-87d1bb?style=flat-square&logo=github&logoColor=white" alt="GitHub Releases Windows x64 배포 파일"></a>
</p>

![오늘 일정, 날씨, AI Usage, PC 상태를 배치한 DayBox 홈 화면](docs/showcase/daybox-cover.png)

DayBox는 Windows 바탕화면에 붙여 쓰는 패널입니다. **Home**에서 필요한 정보를 한눈에 보고, **Calendar**에서 일정을 관리하고, **Deck**에서 자주 쓰는 도구를 열 수 있습니다. 일정과 설정은 내 PC에 저장됩니다.

[설치와 업데이트](#설치와-업데이트) · [화면과 기능](#화면과-기능) · [위젯](#위젯) · [백업과 복원](#백업과-복원) · [스토리보드](Storyboard/README.md)

## 설치와 업데이트

1. Windows 11 x64에서 최신 릴리스의 `DayBox-<버전>-x64-Setup.exe`를 실행합니다. 이미 DayBox가 열려 있다면 작업 표시줄의 알림 영역에서 DayBox를 종료한 뒤 설치하세요. .NET 데스크톱 런타임은 설치 파일에 들어 있습니다. [DayBox 다운로드](https://github.com/ghminx/DayBox/releases)
2. 설치를 마치면 시작 메뉴에서 **DayBox**를 엽니다. 작업 표시줄의 DayBox 아이콘을 우클릭하면 패널을 표시하거나 숨기고, 위치와 크기를 바꾸거나 앱을 종료할 수 있습니다.
3. 설치 없이 쓰려면 Windows용 ZIP의 내용 전체를 전용 폴더에 풀고 `DayBox.exe`를 실행합니다. 같은 Windows 계정에서는 설치 방식과 관계없이 기존 일정과 설정을 불러옵니다.

**설정 → About DayBox → 업데이트 확인**에서 새 버전을 확인할 수 있습니다. **시작할 때 업데이트 확인**을 켜 두면 새 버전이 있을 때 앱을 열면서 안내가 뜹니다. v0.1.0을 사용 중이라면 기존 앱을 종료하고 최신 ZIP을 비어 있는 전용 폴더에 푼 뒤 실행하세요.

설치 파일은 코드 서명 없이 배포합니다. 첫 실행 시 SmartScreen 경고가 표시될 수 있으며, Smart App Control이나 조직의 보안 정책에 따라 실행이 차단될 수 있습니다. [SmartScreen 안내](https://learn.microsoft.com/windows/apps/package-and-deploy/smartscreen-reputation) · [Smart App Control 안내](https://support.microsoft.com/en-gb/windows/security/threat-malware-protection/smart-app-control-frequently-asked-questions)

다운로드한 파일을 확인하려면 PowerShell에서 `Get-FileHash -LiteralPath '<다운로드한 파일 경로>' -Algorithm SHA256`을 실행하고 릴리스에 표시된 SHA-256과 비교하세요. [릴리스 파일](https://github.com/ghminx/DayBox/releases)

## 화면과 기능

| 화면 | 사용 방법 |
| --- | --- |
| **Home** | **위젯 추가**에서 필요한 카드를 고르세요. **위젯 편집**에서 카드를 끌면 놓일 자리가 점선으로 표시되고, 아래쪽 카드를 위로 끼워 넣으면 겹치는 카드가 아래로 밀립니다. 가장자리나 모서리로 크기를 조절한 뒤 **적용**을 누르세요. 넓은 화면과 좁은 화면의 배치는 따로 저장됩니다. |
| **Calendar** | 날짜를 눌러 하루 일정을 보고 **일정 추가**로 등록합니다. 여러 주를 이어 보거나 월간 보기로 전환할 수 있습니다. 종일 일정, 시간 일정, D-Day, Windows 알림, 매달 반복을 지원합니다. 매달 31일로 설정한 일정은 31일이 없는 달에 말일로 표시됩니다. |
| **Deck** | **Deck 설정 → 버튼 추가**에서 앱·Windows 설정·파일·폴더·웹 주소를 등록합니다. 프로젝트 런처로 여러 항목을 차례로 열 수 있고, 아이콘과 색상, 타일 순서도 바꿀 수 있습니다. |
| **사용자 탭** | 위쪽의 연필 아이콘으로 **탭 관리**를 열고 탭을 추가합니다. 목록에서 끌어 순서를 바꾸고 우클릭으로 이름을 바꾸거나 삭제한 뒤 **적용**을 누르세요. 각 탭의 위젯과 배치는 따로 저장됩니다. |

화면 테마는 **설정 → 화면 테마**에서 화이트, 다크, 시스템 중 고를 수 있습니다.

![월 경계를 표시한 Calendar와 바로가기를 배치한 Deck](docs/showcase/daybox-calendar-deck.png)

## 위젯

| 용도 | 위젯 |
| --- | --- |
| 오늘 할 일 | **오늘 일정**에서 Calendar에 등록한 일정을 확인하고, **체크리스트**에서 할 일을 추가하거나 완료 표시를 합니다. 글자를 더블클릭해 수정하고 Enter로 저장하거나 Esc로 취소합니다. 삭제하려면 항목을 우클릭하세요. 항목이 많으면 오른쪽 위에서 페이지를 넘깁니다. **시계**, **스티커 메모**, Deck에서 고정한 **즐겨찾기** 버튼도 배치할 수 있습니다. |
| 스티커 메모 탭 | **＋**로 메모를 추가하고 탭 이름을 두 번 눌러 변경합니다. 기존 내용은 첫 탭으로 이어집니다. 탭을 드래그해 순서를 바꾸고, 이동 중 Esc를 누르면 취소할 수 있습니다. **×**는 현재 탭만 삭제합니다. 마지막 탭이 남으면 위젯 편집에서 카드를 삭제할 수 있습니다. |
| 네트워크 | **위젯 추가 → 네트워크**에서 Windows가 선택한 인터넷 연결의 전송 속도와 최근 60초 그래프를 봅니다. 게이트웨이 지연시간은 공유기 등 첫 연결 지점까지의 응답 시간입니다. |
| AI와 PC 상태 | **AI Usage**에서 Codex와 Claude Code의 사용량과 최근 세션을 확인합니다. **PC Status**에서는 CPU·메모리·외장 그래픽카드·드라이브 사용량을 봅니다. **프로세스**에서는 앱 이름·실행 파일·게시자·PID로 검색하고, 시스템 전체 사용률과 앱별 CPU·메모리 사용량을 확인할 수 있습니다. |
| 음악과 소리 | **미디어**에서 재생 중인 음악을 멈추거나 이전·다음 곡으로 넘길 수 있습니다. 플레이어가 지원하면 재생 위치도 바꿀 수 있습니다. **기본 오디오 장치**에서 소리가 나올 스피커와 사용할 마이크를 고릅니다. |
| 모니터와 배터리 | **화면 밝기**에서 지원되는 모니터의 밝기를 슬라이더나 단축키로 조절합니다. **무선 기기 배터리**는 잔량을 확인할 수 있는 Bluetooth 기기, 일부 USB 동글과 유선으로 연결한 마우스를 지원합니다. |
| 스마트홈 | **Home Assistant**로 조명·스위치·가전을 제어하고 센서 상태를 확인합니다. 제목 옆 상태 점에 마우스를 올리면 서버·가상 머신·브리지 상태가 표시됩니다. 새로고침을 누르면 다시 연결을 시도하며, 조건에 맞으면 이 PC의 Home Assistant 가상 머신을 켭니다. **기기 추가 → 미니빅 연결하기**에서 Bluetooth 브리지를 설치할 수 있습니다. |
| 문구 복사 | **자주 쓰는 문구**에서 이름을 눌러 줄바꿈까지 그대로 복사합니다. 문구를 우클릭하면 수정하거나 삭제할 수 있습니다. |
| 다른 PC 켜기 | **Wake-on-LAN**에 같은 네트워크의 PC를 등록하고, 해당 PC의 유선 랜 MAC 주소로 켜기 신호를 보냅니다. |
| 날씨 | 위치 사용을 허용하면 **날씨**에서 현재 기온과 시간별·주간 예보를 볼 수 있습니다. 예보는 Open-Meteo에서 가져옵니다. |

네이버 지도처럼 자주 여는 사이트는 **Deck → 버튼 추가 → 웹 주소**로 등록하면 브라우저에서 바로 열 수 있습니다.

[AI Usage 연결 안내](docs/ai-agent-widget.md) · [위젯별 지원 범위](docs/개발설계서.md)

## 백업과 복원

일정·Deck·탭·위젯 변경은 `%LOCALAPPDATA%\DayBox\daybox.db`에 저장됩니다. DayBox를 제거해도 같은 Windows 계정의 일정과 설정, 백업 파일은 남습니다.

### 자동 백업 찾기

- 일정이나 설정을 저장하면 그날의 자동 백업이 갱신됩니다. 탭 이동과 패널 표시만 연달아 바뀌면 잠시 모아서 기록합니다. **설정 → 데이터 → 자동 전체 백업**에서 최근 백업 시각을 확인하세요.
- 파일 탐색기 주소창에 `%LOCALAPPDATA%\DayBox\Backups\Automatic`을 입력하면 `자동-YYYY-MM-DD.daybox` 파일을 찾을 수 있습니다. 백업은 최근 7일분을 보관하며, 더 최신 DayBox 형식의 파일도 그대로 보존합니다.
- 다른 위치에 백업을 남기려면 **설정 → 데이터 → 전체 내보내기**에서 폴더를 선택하세요.

### 다른 PC로 옮기거나 이전 상태로 돌아가기

| 옮길 데이터 | 파일 만들기 | 파일 불러오기 |
| --- | --- | --- |
| **일정만** | **설정 → 데이터 → 일정 내보내기**에서 `.daybox-schedules` 파일을 저장합니다. | **일정 가져오기**에서 파일을 선택하면 기존 일정이 교체됩니다. Deck·위젯·화면 설정은 유지됩니다. |
| **일정과 설정 전체** | **설정 → 데이터 → 전체 내보내기**에서 `.daybox` 파일을 저장합니다. 자동 백업 파일을 사용할 수도 있습니다. | **전체 가져오기**에서 파일을 선택하면 일정, Deck, 사용자 탭, 위젯 배치와 스티커 메모·체크리스트·자주 쓰는 문구, 화면 설정을 백업 시점으로 되돌립니다. |

DayBox는 가져오기 직전의 데이터를 `%LOCALAPPDATA%\DayBox\Backups`에 보관합니다. 적용 후 **가져오기 전으로 되돌리기**를 선택할 수 있습니다. Windows 로그인 시 자동 실행 설정과 Deck 바로가기가 가리키는 원본 파일은 각 PC에서 따로 관리합니다.

## 소스에서 실행

Windows에 .NET 10 SDK를 설치한 뒤 저장소 루트에서 실행하세요.

```powershell
dotnet run --project src/DayBox/DayBox.csproj
```

`dotnet build DayBox.slnx`로 앱과 저장소 테스트를 빌드할 수 있습니다. 저장소·WPF·스토리보드 테스트는 각각 아래 명령으로 실행하세요. 스토리보드 테스트에는 Node.js가 필요합니다.

```powershell
dotnet run --project Tests/DayBox.StoreTests.csproj -c Release
dotnet run --project Tests/Wpf/DayBox.WpfTests.csproj -c Release
node --test Tests/Storyboard*.test.cjs
```

- `src/DayBox/`에 Windows 앱 소스와 리소스가 있습니다.
- `Storyboard/index.html`을 브라우저에서 열면 예시 데이터로 화면을 조작할 수 있습니다.
- `Tests/`에 앱과 스토리보드 테스트가 있습니다.

[스토리보드 사용법](Storyboard/README.md) · [개발 설계서](docs/개발설계서.md) · [구현 기능과 남은 검증](docs/구현기능_체크리스트.md) · [설치 파일 빌드](installer/README.md)

## 참고 자료와 라이선스

대시보드와 Deck 구성은 PhoneBox를, 날짜를 중심으로 일정을 관리하는 방식은 CalendarTask를 참고했습니다. 화면에는 나눔스퀘어를 사용합니다. [PhoneBox](https://github.com/ersinkoc/phonebox) · [PhoneBox 원본 고지](docs/phonebox-v0.9.32/LICENSE.txt) · [나눔스퀘어 라이선스](src/DayBox/Assets/Fonts/NanumSquare-OFL.txt)

DayBox는 MIT 라이선스로 배포합니다. 함께 배포하는 라이브러리, 글꼴, 참고 이미지에는 각 원본 라이선스가 적용됩니다. [MIT 라이선스](LICENSE.txt) · [외부 라이브러리와 자료 고지](docs/third-party-notices.txt)

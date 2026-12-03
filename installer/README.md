# Windows 설치 파일

Windows x64, .NET 10 SDK와 Unicode NSIS 3(MUI2)로 프로젝트 루트에서 실행함.

```powershell
.\installer\build.ps1 -MakeNsis 'C:\path\to\makensis.exe'
```

- SDK 실행 경로는 `-Dotnet`, 오프라인 NuGet 원본은 `-PackageSource`로 지정 가능함. 버전은 앱 프로젝트에서 읽음.
- 새 폴더에 x64 자체 포함 게시 후 실행 파일·DLL·글꼴·라이선스 목록 검사 및 업데이트 매니페스트 생성을 수행함. 같은 게시 파일로 `bin\releases\<버전>\DayBox-<버전>-x64-Setup.exe`와 앱 내 업데이트용 `DayBox-<버전>-win-x64.zip`을 생성함.
- GitHub 릴리스에 설치 파일과 ZIP 두 개만 첨부함. 빌드 출력의 SHA-256을 GitHub 첨부 목록에 표시된 각 파일의 SHA-256과 대조하여 업로드를 확인함.
- 설치는 현재 사용자 범위임. 기본 설치 위치는 `%LOCALAPPDATA%\Programs\DayBox`, 앱 실행 경로는 그 아래의 `DayBox\DayBox.exe`임. 기존 ZIP 사용자는 트레이에서 기존 앱을 종료한 후 빈 폴더에 설치함. 같은 계정의 기존 일정·Deck·백업을 이어서 사용함. Windows 로그인 시작이 등록된 경우 설치 경로로 갱신함.
- 등록된 설치본을 다시 설치할 때는 현재 파일 목록과 해시를 확인한 후 폴더를 교체함. 더 낮은 버전, 다른 파일이 섞인 프로그램 폴더, 연결 경로는 설치 대상에서 제외함. 제거 도중 잠긴 파일이 있으면 앱을 종료한 뒤 재시도함. 제거 시 개인 데이터, 사용자가 추가했거나 변경한 파일은 보존함.
- 앱 내 업데이트로 새 버전이 정상 시작하면 현재 사용자에게 등록된 같은 설치 경로의 Windows 설치 앱 버전도 갱신함.

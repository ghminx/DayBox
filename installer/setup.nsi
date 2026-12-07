Unicode true
!include "MUI2.nsh"
!include "x64.nsh"
Name "DayBox"
OutFile "${OUTFILE}"
InstallDir "$LOCALAPPDATA\Programs\DayBox"
InstallDirRegKey HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\DayBox" "InstallLocation"
RequestExecutionLevel user
Var BridgeOption
ManifestDPIAware true
SetFont /LANG=1042 "맑은 고딕" 9
SetCompressor zlib
BrandingText "DayBox · ghmin"
VIProductVersion "${NUMERICVERSION}"
VIAddVersionKey /LANG=1042 "ProductName" "DayBox"
VIAddVersionKey /LANG=1042 "FileDescription" "DayBox 설치 프로그램"
VIAddVersionKey /LANG=1042 "FileVersion" "${VERSION}"
VIAddVersionKey /LANG=1042 "ProductVersion" "${VERSION}"
VIAddVersionKey /LANG=1042 "LegalCopyright" "ghmin"
!define MUI_ICON "..\src\DayBox\Assets\daybox.ico"
!define MUI_UNICON "${MUI_ICON}"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_RIGHT
!define MUI_HEADERIMAGE_BITMAP "${WORK}\header.bmp"
!define MUI_HEADERIMAGE_UNBITMAP "${WORK}\header.bmp"
!define MUI_WELCOMEFINISHPAGE_BITMAP "${WORK}\panel.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "${WORK}\panel.bmp"
!define MUI_WELCOMEPAGE_TITLE "DayBox 설치"
!define MUI_WELCOMEPAGE_TEXT "일정과 위젯, 실행 덱을 현재 Windows 계정에 설치합니다.$\r$\n$\r$\n기존 DayBox가 열려 있다면 트레이 메뉴에서 종료해 주세요."
!insertmacro MUI_PAGE_WELCOME
!define MUI_DIRECTORYPAGE_TEXT_TOP "프로그램 파일을 보관할 빈 폴더를 선택하세요. 다시 설치할 때는 기존 설치 위치를 사용합니다."
!define MUI_PAGE_CUSTOMFUNCTION_LEAVE CheckFolder
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "DayBox 설치 완료"
!define MUI_FINISHPAGE_TEXT "시작 메뉴에서 DayBox를 열 수 있습니다."
!define MUI_FINISHPAGE_RUN "$INSTDIR\DayBox\DayBox.exe"
!define MUI_FINISHPAGE_RUN_TEXT "DayBox 실행"
!insertmacro MUI_PAGE_FINISH
!define MUI_UNCONFIRMPAGE_TEXT_TOP "DayBox 프로그램과 시작 메뉴 바로가기를 제거합니다. 일정, Deck, 설정과 백업은 이 PC에 보관됩니다."
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!define MUI_FINISHPAGE_TITLE "DayBox 제거 완료"
!define MUI_FINISHPAGE_TEXT "같은 Windows 계정에서 다시 설치하면 기존 일정과 설정을 사용할 수 있습니다."
!insertmacro MUI_UNPAGE_FINISH
!insertmacro MUI_LANGUAGE "Korean"

Function .onInit
  ${IfNot} ${RunningX64}
    MessageBox MB_OK "Windows x64가 필요합니다." /SD IDOK
    SetErrorLevel 2
    Abort
  ${EndIf}
  SetRegView 64
FunctionEnd

!macro Manage ACTION
  InitPluginsDir
  File "/oname=$PLUGINSDIR\manage.ps1" "manage.ps1"
  nsExec::ExecToStack '"$WINDIR\Sysnative\WindowsPowerShell\v1.0\powershell.exe" -NoLogo -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File "$PLUGINSDIR\manage.ps1" ${ACTION} "$INSTDIR" "${VERSION}" $BridgeOption'
  Pop $0
  Pop $1
  StrCmp $0 "0" +5
    DetailPrint "$1"
    MessageBox MB_ICONEXCLAMATION|MB_OK "작업을 완료할 수 없습니다. 설치 폴더와 실행 중인 DayBox를 확인해 주세요.$\r$\n$\r$\n$1" /SD IDOK
    SetErrorLevel 2
    Abort
!macroend
Function CheckFolder
  !insertmacro Manage Check
FunctionEnd
Section "DayBox"
  Call CheckFolder
  SetOutPath "$PLUGINSDIR\payload"
  File /r "${WORK}\payload\*"
  WriteUninstaller "$PLUGINSDIR\Uninstall.exe"
  !insertmacro Manage Install
  SetErrorLevel 0
SectionEnd
Section "Uninstall"
  SetOutPath "$TEMP"
  StrCpy $BridgeOption ""
  IfFileExists "$INSTDIR\BluetoothBridge\*.*" 0 bridge_choice_done
  IfSilent bridge_choice_done
  MessageBox MB_YESNOCANCEL|MB_ICONQUESTION "DayBox가 설치한 Bluetooth 브리지와 자동 시작·방화벽 규칙도 제거할까요?" IDYES bridge_choice_done IDNO keep_bridge
  SetErrorLevel 2
  Abort
  keep_bridge:
    StrCpy $BridgeOption "-KeepBluetoothBridge"
  bridge_choice_done:
  !insertmacro Manage Remove
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  SetErrorLevel 0
SectionEnd

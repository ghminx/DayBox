# AI Usage 위젯 연결

- **Home** 또는 사용자 탭에서 **위젯 추가 → AI Usage**를 선택함. **위젯 편집**에서 제공자를 고르고 카드 가장자리로 크기를 조절함.
- 실제 너비에 따라 가로형과 좁은형이 자동 전환됨. 최소 높이에는 가로 막대와 Codex 주간·Claude Code 5시간 사용률을 표시함. 제공자가 재설정 시각을 알려 주면 `Reset 6d 17h · 12/13 09:00`처럼 남은 시간과 현지 시각을 표시함. 남은 시간이 1시간 미만이면 `Reset 59m · 12/13 09:00`처럼 분 단위로 표시함. 높이를 늘리면 최근 세션을 최대 세 건까지 표시하고, 여유가 충분하면 진행 중 또는 최근 정상 응답 완료 상태를 표시함.
- Codex 세션 행에서 Codex Desktop으로 같은 ID의 로컬 대화를 여는 요청을 보냄. 보조 메뉴의 **터미널에서 열기**와 링크 실행 실패 안내에서 기존 CLI 재개를 선택할 수 있음. Claude Code 세션 행은 원래 작업 폴더로 CLI를 실행함. [OpenAI 딥 링크](https://learn.chatgpt.com/docs/app/commands#chats)

## Codex

- Windows에 설치된 Codex CLI와 기존 로그인으로 App Server에 연결함. 별도 로그인 설정 없이 계정 한도, 최근 세션 메타데이터 및 최근 응답 상태를 조회함. 다른 Codex 프로세스에서 실행 중인 세션은 App Server가 진행 상태를 알려주는 범위에서 표시함.
- App Server가 제공한 기간의 한도만 표시함. 5시간 한도가 응답에 없으면 해당 행을 표시하지 않음.
- App Server가 숫자 잔액을 제공하면 대표 사용률 옆에 `Credits 2,200` 또는 `Credits 0`처럼 표시함. 잔액 단위는 크레딧이며, 숫자 잔액을 받을 수 없으면 표시를 생략함.
- Windows Codex 데스크톱 패키지에 포함된 CLI에서 세션을 열 때는 `--no-daemon`을 사용함. 독립 설치된 Codex CLI는 기본 실행 방식을 사용함.
- 명령과 응답 계약은 [Codex App Server](https://learn.chatgpt.com/docs/app-server)와 [Codex CLI 세션 재개](https://learn.chatgpt.com/docs/developer-commands?surface=cli#codex-resume)를 따름.

## Claude Code

1. 카드의 **연결 안내**에서 DayBox 실행 파일 경로를 확인함.
2. Claude Code의 `statusLine` 명령에 DayBox 연결을 등록함. Windows에서 Git Bash를 쓰는 경우 아래 예시의 경로를 실제 경로로 바꿈. 이 명령을 `statusLine.command`에 연결함. [Claude Code Windows 상태줄 설정](https://code.claude.com/docs/en/statusline#windows-configuration)
3. 기존 상태줄이 있으면 그 스크립트에서 입력을 한 번 읽어 변수에 보관한 뒤 기존 출력 로직과 DayBox에 같은 입력을 전달함. 아래 예시의 마지막 줄 앞에 있는 주석 두 줄을 참고함.

```bash
#!/usr/bin/env bash
payload=$(cat)
daybox='C:/DayBox/DayBox.exe'
printf '%s' "$payload" | "$daybox" --claude-status-line
# 기존 상태줄을 유지하는 경우 위 명령의 출력을 >/dev/null로 보낸 뒤
# printf '%s' "$payload" | 'C:/path/to/existing-statusline.sh' 로 기존 출력을 표시함
```

- 상태줄에서 전송한 세션부터 최근 목록에 표시함. 이전 이력이 필요하면 Claude Code에서 해당 세션을 열어 상태줄이 갱신되도록 함. 한도 정보는 `rate_limits`에서 읽음. 5시간·주간 중 일부가 빠지면 같은 세션의 만료 전 성공값을 보존함. 여유 공간이 있을 때 두 번째 한도를 표시하며 각 한도의 갱신 시각은 툴팁에서 확인할 수 있음. [Claude Code 사용량 조건](https://code.claude.com/docs/en/statusline#rate-limit-usage)
- 일반 API 키 인증에서는 구독 5시간·주간 한도를 제공하지 않으므로 사용량을 ‘조회 불가’로 표시함. 이 경우에도 상태줄과 훅을 연결하면 최근 세션·진행 상태·재개 기능을 사용할 수 있음. [Claude Code 사용량 조건](https://code.claude.com/docs/en/statusline#rate-limit-usage)
- 세션의 진행·완료 상태를 표시하려면 Claude Code 설정에서 `UserPromptSubmit`, `Stop`, `StopFailure`, `SessionEnd`의 command 훅에 각각 `"C:/DayBox/DayBox.exe" --claude-hook`을 추가함. 이 명령은 기존 훅과 함께 등록할 수 있음. 진행 신호는 이벤트 누락에 대비해 10분 뒤 만료됨. [Claude Code 훅 설정](https://code.claude.com/docs/en/hooks#configuration)
- DayBox가 Claude Code 설정을 수정하지 않음. 상태줄·훅 입력 중 세션 식별자, 제목, 작업 폴더, 시각과 사용률을 DayBox의 로컬 `AgentObservations` 폴더에 보관함. 대화 본문·자격 증명과 관측 파일은 DayBox SQLite 및 백업에 포함되지 않음.

## 참고 프로젝트

- `claude-usage-widget`의 `9c00cbd`는 Claude 웹 로그인·세션 키와 Codex 로그인 정보를 이용해 각 서비스의 웹 한도 엔드포인트를 조회함. DayBox에는 사용률·재설정 시각을 함께 읽는 화면 구성을 적용함. 조회는 위의 제공자 인터페이스로 구현함. [참고 프로젝트 README](https://github.com/ijaehun/claude-usage-widget/blob/9c00cbd/README.md)

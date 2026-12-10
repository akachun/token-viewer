# TokenViewer

macOS 메뉴바(상태바)에서 **Codex (OpenAI)**, **Claude (Anthropic)**, **Gemini (Google)** 구독 잔여량을 독립적으로 인증·모니터링하는 네이티브 Swift/SwiftUI 앱입니다.

## 주요 기능

- **서비스별 연동**
  - **Codex (`chatgpt.com`)**: 앱 내 `WKWebView` 로그인 + 동일 브라우저 세션 컨텍스트로 `/api/auth/session` 및 `/backend-api/wham/usage` 조회 (수동 Access Token 폴백 지원)
  - **Claude (`claude.ai`)**: 앱 내 `WKWebView` 로그인 + `/api/organizations` 및 `/api/organizations/{id}/usage` 조회 (수동 `sessionKey` 폴백 지원)
  - **Gemini (Google Antigravity)**: 공식 `agy` CLI로 구독 잔여율과 리셋 시각 조회. 선택 설정으로 대화형 CLI의 사용량을 메뉴바나 트레이에 자동 표시
- **상태바 커스터마이징**
  - AI별 표시 ON/OFF 및 순서 변경
  - 5가지 표시 모양: 텍스트 퍼센트, 미니 프로그레스 바, 원형 게이지 링, 상태 도트 + 수치, 아이콘 + 수치
  - 잔여량(`Remaining %`) ↔ 사용량(`Used %`) 전환 및 리셋까지 남은 시간 표시
  - 색상 테마: 상태 색상(초록/노랑/빨강), 브랜드 색상, 모노크롬(시스템 메뉴바 자동 적응)
  - 설정 창 내 실시간 다크/라이트 메뉴바 미리보기
- **알림 및 시스템 연동**
  - 잔여량 임계치 도달 시 macOS 로컬 알림 (윈도우별 중복 알림 방지)
  - 자동 갱신 주기 설정 (1분 ~ 30분) 및 로그인 시 자동 실행 (`SMAppService`)
  - 데모 데이터 모드 (로그인 전 UI 및 알림 즉시 테스트)

## 설치

[GitHub Releases](https://github.com/akachun/token-viewer/releases/latest)에서 운영체제에 맞는 ZIP 파일을 내려받으세요.

- **macOS 14 이상** — 압축을 풀고 `TokenViewer.app`을 응용 프로그램 폴더로 옮겨 실행하세요. 이 빌드는 Apple 공증을 받지 않았습니다. macOS가 실행을 막으면 다운로드 출처를 확인한 뒤 시스템 설정 → 개인정보 보호 및 보안에서 해당 앱의 실행을 허용할 수 있습니다.
- **Windows 10/11** — x64 또는 ARM64 ZIP을 폴더에 풀고 `TokenViewer.exe`를 실행하세요. Codex·Claude 로그인에는 [WebView2 Evergreen 런타임](https://developer.microsoft.com/microsoft-edge/webview2/)이 필요합니다.

## Antigravity CLI 연동

1. 사용할 컴퓨터마다 [공식 Antigravity CLI](https://antigravity.google/docs/cli-getting-started)를 설치하세요. 터미널의 `agy --version`에서 **1.5.22 이상**인지 확인하세요.
2. 터미널에서 `agy`를 실행하고 확인할 Google AI 구독 계정으로 로그인하세요. API 키로 로그인하면 구독 잔여량 조회를 사용할 수 없습니다.
3. 같은 컴퓨터에서 TokenViewer를 열고 Gemini 카드의 **연결 → 연결 및 조회**를 누르세요. 이후 **새로고침**을 누르면 공식 CLI로 5시간·주간 잔여율과 리셋 시각을 조회합니다. 이 조회에는 IDE나 대화형 CLI 창을 열어 둘 필요가 없습니다.

TokenViewer의 Gemini 카드는 Antigravity 구독 한도를 표시합니다. Gemini 웹 앱의 사용 한도는 [Gemini 웹 설정](https://gemini.google.com/usage)에서 확인하세요. 기존 버전에서 연결했던 사용자도 새 버전에서 한 번 연결해야 합니다.

### 대화형 CLI 사용 중 자동 표시

선택 설정입니다. 공식 CLI가 `statusLine`으로 전달한 JSON에서 쿼터만 로컬 파일에 저장합니다. TokenViewer는 설정된 갱신 주기에 그 파일을 읽고, **마지막 수신** 시각을 표시합니다. CLI가 꺼지면 마지막 값이 표시됩니다.

1. 아래에서 운영체제에 맞는 스크립트 경로를 준비하세요.
   - **macOS** — `/Applications/TokenViewer.app`을 설치한 경우 예시 경로를 그대로 사용하세요. 다른 위치에서 실행한다면 앱 내부의 `Contents/Resources/antigravity-status.sh` 절대 경로를 사용하세요.
   - **Windows** — ZIP에 포함된 `antigravity-status.ps1`을 `%LOCALAPPDATA%\TokenViewer`에 복사하세요. PowerShell이 다운로드 파일의 실행을 막을 경우, 공식 릴리스에서 받은 파일인지 확인하고 해당 파일의 속성에서만 차단을 해제하세요. 조직에서 정한 실행 정책은 그대로 적용됩니다.
2. macOS에서는 `~/.gemini/antigravity-cli/settings.json`, Windows에서는 `%USERPROFILE%\.gemini\antigravity-cli\settings.json`을 여세요. 기존 JSON의 최상위 객체에 `statusLine` 항목을 추가하세요. 이미 사용자 지정 `statusLine`이 있다면 그 설정을 백업한 뒤 항목을 교체하세요.

**macOS**

```json
{
  "statusLine": {
    "type": "command",
    "command": "/bin/sh \"/Applications/TokenViewer.app/Contents/Resources/antigravity-status.sh\"",
    "stack_with_default": true
  }
}
```

**Windows**

```json
{
  "statusLine": {
    "type": "command",
    "command": "powershell.exe -NoProfile -NonInteractive -File \"%LOCALAPPDATA%\\TokenViewer\\antigravity-status.ps1\"",
    "stack_with_default": true
  }
}
```

3. 대화형 `agy`를 다시 열면 다음 갱신부터 수신한 잔여량이 표시됩니다. 이미 열린 CLI에서 계정을 전환했다면, 이전 세션을 닫고 새 계정으로 다시 실행해 주세요. 자동 표시를 해제하려면 추가한 `statusLine` 항목을 삭제하거나 이전 설정으로 되돌리세요. TokenViewer에서 **연결 해제**를 누르면 앱에서 해당 데이터를 표시하지 않습니다.

[Google 공식 쿼터 문서](https://antigravity.google/docs/cli/commands/usage/) · [statusLine 설정 문서](https://antigravity.google/docs/cli/statusline/)

## 빌드 및 실행

```bash
cd token-viewer
chmod +x scripts/build_app.sh
./scripts/build_app.sh
open dist/TokenViewer.app
```

또는 개발 중 바로 실행:

```bash
cd token-viewer
swift run
```

## Windows 버전

`windows/` 디렉터리에 C# / WPF로 만든 Windows 트레이 앱이 있습니다. 빌드 방법과 macOS 버전과의 차이는 [windows/README.md](windows/README.md)를 참고하세요.

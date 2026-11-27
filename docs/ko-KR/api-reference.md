# ForgeMind API 레퍼런스

이 문서는 ForgeMind 대외 인터페이스 중 공개 부분을 설명합니다: MCP 프로토콜 연동, 브리지 프로토콜, 도구 계약과 장기 작업 메커니즘. 상용 기능(DSL)은 §6에서 개요만 다룹니다.

## 1. MCP 연동

- **HTTP 모드**(기본): `http://127.0.0.1:8765/mcp`, Streamable HTTP(`POST /mcp` 요청, `DELETE /mcp` 세션 종료)이며, 이전 버전의 HTTP+SSE 호환 경로(`GET /sse`, SSE 대체 경로로 `GET /mcp`)를 유지합니다. 호스트 프로세스는 상주하며 한 번의 연결로 여러 클라이언트 세션을 처리할 수 있습니다.
- **stdio 모드**: `ForgeMindServer.exe --stdio`, 줄바꿈으로 구분된 JSON-RPC 2.0, spawn-per-client(`Mcp\McpStdioServer.cs`).
- 포트 우선순위: `--port N` > 환경 변수 `FORGEMIND_PORT` > 기본 `8765`(`Program.cs`). 수신 주소는 `127.0.0.1`로 고정됩니다.
- 프로토콜 버전: `2025-06-18`(클라이언트가 `protocolVersion`을 보내면 그 값을 그대로 되돌려주고, 없으면 이 상수로 대체합니다).

구현된 JSON-RPC 메서드(`Mcp\McpRequestHandler.cs`):

| 메서드 | 동작 |
|---|---|
| `initialize` | `protocolVersion`, `capabilities.tools.listChanged=false`, `serverInfo`(이름 `ForgeMindServer`, 버전은 어셈블리 버전)를 반환 |
| `ping` | 빈 결과를 반환 |
| `tools/list` | `name` / `description` / `inputSchema`를 각각 반환하며, `inputSchema`는 `ITool.GetParameterSchema()`가 제공 |
| `tools/call` | `params.name`으로 도구를 찾아 실행 |

- `id`가 없는 **알림(notification)** 은 실행만 하고 결과를 반환하지 않습니다. `id`가 있는 알 수 없는 메서드는 `-32601 Method not found`를 반환하고, 도구 실행 예외는 `-32603 Internal error`를 반환합니다.

## 2. 도구 계약

서버 도구는 통일된 인터페이스를 구현합니다(`OpenSource\ForgeMindServer\Compat\ITool.cs`):

- `Name`: 도구의 고유 이름(AI 요청에서 함수명으로 사용);
- `Description`: AI 클라이언트를 대상으로 한 설명 텍스트;
- `GetDisplayName()`: 언어별로 현지화된 표시 이름을 반환;
- `GetParameterSchema()`: 매개변수 선언으로 `Dictionary<string, object>`를 반환하며 최상위는 반드시 `"type": "object"`여야 합니다;
- `Execute(Guid callerId, Dictionary<string, object> parameters)`: 동기 실행 후 `ToolResult`를 반환합니다(성공 결과 또는 실패 메시지, `Compat\ToolResult.cs` 참조).

호출 흐름: 클라이언트 `tools/call` → 호스트가 `ITool` 탐색 → 매개변수 검증 → `Execute` → 결과 반환. 호스트는 `tools/call` 시점에 비동기로 전환하지 않고, 시간 초과 임계값에 따라 느린 호출을 장기 작업으로 승격합니다(§4 참조). 엔진 측 기능을 사용하는 도구는 내부적으로 TCP 브리지를 통해 명령을 전달합니다.

## 3. 브리지 프로토콜(호스트 ↔ 엔진 어댑터)

- 전송: 로컬 TCP(`127.0.0.1` 수신, 포트는 시스템이 동적으로 할당); 프레임 형식 = 4바이트 길이 접두사 + JSON 봉투(`BridgeMessage`, `Bridge\BridgeMessage.cs` / `FrameCodec.cs` 참조).
- 탐색과 인증: 호스트는 `port` / `token` / `reserve1` / `reserve2` / `reserve3`(AES 키) / `pid` / `hostVersion`을 `%USERPROFILE%\.forgemind\bridge.json`에 기록하고, 엔진 측 동반 플러그인(`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`)이 이 파일을 읽어 연결 → 핸드셰이크 → 메시지 루프를 수행합니다. 서비스를 중지할 때 이 탐색 파일을 삭제합니다.
- 명령 의미: 요청에는 명령 이름과 매개변수가 포함되고, 서버는 명령에 따라 어댑터 구현으로 라우팅하며, 응답에는 상태 코드, 메시지와 데이터가 포함됩니다. 엔진 측 명령은 엔진 메인 스레드(UE 게임 스레드)에서 실행됩니다.
- 수명 주기: 호스트는 시작과 동시에 브리지를 수신합니다. 동반 플러그인은 연결이 끊기면 지수 백오프로 재연결합니다(1초부터 시작해 배수로 증가, 상한 60초). 세션은 프로젝트 경로와 연관되며(`GetSessionByProject`), 프로젝트 단위로 에디터 프로세스를 찾을 수 있습니다.

## 4. 장기 작업 메커니즘

- 동기 호출은 `McpSettingsManager`의 `CommandTimeoutMs`(기본 30000 ms, 대량 DSL 적용은 더 긴 임계값 사용) 내에서 결과를 기다립니다. **시간 초과 시 자동으로 장기 작업으로 승격**되어 즉시 `taskId`를 AI에 반환하고, 호스트는 백그라운드에서 계속 기다리며 결과 상태를 기록합니다.
- 관련 내장 도구:
  - `get_task_result`: `taskId`로 작업 결과를 조회합니다.
  - `list_executing_tasks`: 진행 중인 작업을 나열합니다.
  - `cleanup_tasks`: 종료된 작업 기록을 정리합니다.
- 장기 작업 기록은 `LongTaskManager`가 관리하며(`LongTaskManager.cs` / `LongTaskTools.cs`), 동시 실행 상한, 프로젝트별 엔진 PID 연관, 실패 표시 등의 로직을 포함합니다.
- AI 측은 프로젝트 경로만 전달하고 PID는 전달하지 않습니다. 호스트는 브리지 세션을 통해 에디터 PID를 역으로 찾습니다.

## 5. 내장 도구(호스트 자체 제공, 플러그인 불필요)

| 도구 | 설명 |
|---|---|
| `settings` | 서버 설정 읽기/쓰기(`McpSettingsManager`, 변경 즉시 영속화) |
| `get_task_result` | 장기 작업 결과 조회 |
| `list_executing_tasks` | 진행 중인 작업 확인 |
| `cleanup_tasks` | 작업 기록 정리 |

플러그인이 주입하는 전체 도구 목록은 `tools-reference.md`를 참조하십시오.

## 6. 상용 기능(DSL, 개요)

- OpenSource는 **DSL 확장 기반 계약**(`ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` 등 추상 인터페이스)을 제공하며 계속 공개적으로 사용할 수 있습니다. 구체적인 DSL 문법 구현, Parser, Translator, IR 규칙과 에셋 생성 로직은 Commercial에 속하며 OpenSource와 함께 배포되지 않습니다.
- DSL 도구는 상용 플러그인이 주입하며, 구체적인 도구 이름과 API는 상용 버전 문서를 기준으로 합니다. OpenSource 도구 목록에는 DSL 도구가 포함되지 않습니다.

| 기능 | 귀속 |
|---|---|
| DSL 확장 인터페이스 | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR 규칙 | Commercial 🔒 |
| 에셋 생성 로직 | Commercial 🔒 |

## 7. 호환성 안내

- 브리지 프로토콜 프레임 형식과 도구 Schema는 이 문서를 기준으로 합니다. 호환성을 깨는 변경은 마이그레이션 안내를 먼저 배포합니다.

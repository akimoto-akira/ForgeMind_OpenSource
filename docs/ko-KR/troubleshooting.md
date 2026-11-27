# ForgeMind 문제 해결

자주 발생하는 문제와 해결 방법(공개 슬라이스의 실제 메커니즘 기준).

## 1. 빌드 실패

**`ForgeMind.sln` 전체 빌드 실패**
현재 `ForgeMind.sln`에는 `OpenSource\`(호스트, Speedy, Scan 3종 세트, EngineScanner, Candela, Candela.Core), `tests\`(ForgeMindServerTest, PublicTests, SpkTool), `Tools\`(Website, VideoCut 시리즈, Wick, EngineSource) 아래의 프로젝트만 등록되어 있고 **Commercial 프로젝트 참조는 포함되지 않습니다**. 따라서 "상용 프로젝트를 찾을 수 없음"은 더 이상 실패 원인이 아닙니다. 호스트와 도구 체인만 검증하려면 `contributing.md` §3에 따라 프로젝트별로 빌드하는 편이 더 빠르고, 컴파일 오류를 단일 프로젝트로 좁힐 수 있습니다.
> 참고: `contributing.md`의 「sln에 상용 프로젝트 참조가 있으니 sln 전체를 직접 빌드하지 말 것」이라는 설명은 현재 sln 내용과 이미 일치하지 않습니다(이번 확인에서는 이 파일만 수정했고 `contributing.md`는 변경하지 않았습니다).

**UE 측 C++ 어댑터 컴파일 실패**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`는 UE C++ 모듈이며 **sln에 포함되지 않으므로** 반드시 UE 5.x의 UBT / 에디터로 컴파일해야 합니다. `dotnet build`로 처리하면 반드시 실패합니다.

**플러그인을 빌드했는데 호스트에 도구가 보이지 않음**
- 산출물은 호스트 프로세스 디렉터리 아래의 `plugins\`에 두어야 합니다: `plugins\<패키지 이름>\<패키지 이름>.dll` + 같은 이름의 `.manifest.json` + 종속성(staging 표준), 또는 DLL과 같은 이름의 manifest를 `plugins\` 루트에 그대로 넣는 방법도 가능합니다.
- 로드는 **한 계층만 스캔합니다**: `plugins\` 루트의 느슨한 DLL은 로드되고, `plugins\`의 각 직접 하위 디렉터리는 하나의 플러그인 패키지로 통째로 로드되지만, **패키지 내부의 더 깊은 하위 디렉터리에 있는 DLL은 발견되지 않습니다**.
- 로그의 `[Plugins]` 프리픽스를 확인하십시오: `Plugin directory not found, skipping scan` / `contains no DLLs`는 정상적인 디렉터리 건너뛰기이고, `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified`는 무결성 검증 거부이며, `Failed to load ...`는 타입 또는 종속성 로드 실패입니다. 매 스캔 종료 시 `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`가 출력되므로 실제 로드 수를 대조할 수 있습니다. 단일 패키지 실패는 건너뛸 뿐이며 호스트를 중단시키지 않습니다.
- 플러그인은 프로세스 기동 시 `EnsurePluginsLoaded()`가 한 번에 로드하며 **핫 리로드를 지원하지 않습니다**. 플러그인을 수정한 뒤에는 반드시 호스트를 재시작해야 합니다.

## 2. 서버 기동 문제

**포트가 사용 중**
기본적으로 `127.0.0.1:8765`를 리스닝하며, 사용 중이면 `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)`를 보고하고 종료 코드 1로 종료합니다.
해결: 포트를 변경하며, 우선순위는 `--port N` > 환경 변수 `FORGEMIND_PORT` > 기본값 8765입니다. 클라이언트 주소도 함께 갱신해야 합니다.

**클라이언트가 연결되지 않음 / tools/list가 비어 있거나 내장 도구만 보임**
- 기동 성공 시의 로그는 다음 두 줄입니다: `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` 와 `[ForgeMindServer] Server is ready and waiting for connections.`. 이 두 줄이 없으면 프로세스가 뜨지 않았거나(또는 stdio 모드로 기동되었거나) 상태입니다.
- 클라이언트 URL은 반드시 `http://127.0.0.1:<port>/mcp`여야 합니다(JSON-RPC는 `POST /mcp`, SSE는 `GET /sse`, 상향 메시지는 `POST /messages`).
- **도구가 4개뿐(`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`)이라면 플러그인이 로드되지 않은 것**입니다. 이전 절을 참조하십시오.
- stdio 의미만 지원하는 클라이언트가 호스트를 기동할 때는 `--stdio`를 붙입니다(기본값이 HTTP 상주로 바뀌어 더는 클라이언트마다 프로세스를 띄우지 않습니다).

**로그가 프로토콜 채널에 섞여 클라이언트 파싱 실패**
호스트의 모든 로그는 **stderr**로 기록됩니다(stdout은 MCP JSON-RPC 전용). 이는 의도된 설계입니다. 로그를 stdout으로 리다이렉트하면 프로토콜 프레임이 곧바로 깨집니다.

## 3. 엔진 / 브리지 연결 문제

**에디터는 열었는데 도구가 「엔진 미연결 / 브리지 사용 불가」를 보고**
- `ForgeMindForUE` 플러그인이 프로젝트에서 활성화되어 있는지 확인하십시오(`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, 단일 Editor 모듈).
- 검색 파일은 **호스트**가 `%USERPROFILE%\.forgemind\bridge.json`에 기록합니다(필드: `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). 어댑터는 이 경로에서 고정적으로 읽습니다(`ForgeMindBridgeClient.cpp`에서 `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")` 사용). 호스트를 한 번도 기동하지 않았거나 파일이 삭제되었다면 어댑터는 계속 대기합니다.
- 어댑터는 기동 시 `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json`만 출력하며, 호스트가 기동된 뒤에야 연결됩니다. 연결이 끊기면 지수 백오프로 재연결하며(1초부터 배로 증가, 상한 60초) 로그 카테고리는 `LogForgeMindBridge`입니다.
- 자주 보는 로그와 의미:
  - `Connect to 127.0.0.1:<port> failed - error <code>`: 호스트가 뜨지 않았거나 `bridge.json`이 이미 종료된 구 호스트를 가리키는 경우;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`: 연결은 성립했으나 첫 프레임 인증이 전송되지 않은 경우로, 보통 포트를 다른 프로세스가 점유한 상황;
  - `Handshake failed - no reply from host within 10s`: token과 `bridge.json`이 불일치(또는 구 파일 잔존). `bridge.json`을 삭제해 호스트가 다시 쓰도록 한 뒤 양쪽을 재시작하십시오.
- 같은 머신에서 두 개의 호스트를 동시에 실행하면, 나중에 기동된 호스트는 `bridge.json`의 `pid`가 아직 살아 있는 것을 감지하고 **브리지 기동을 건너뜁니다**. 먼저 기동한 호스트만 에디터에 연결할 수 있습니다.

**`launch` / `build`가 멈춤**
이 두 도구는 장기 작업을 제출하고 실행 결과 대신 작업 핸들을 반환합니다. `get_task_result`로 결과를 가져오고, `list_executing_tasks`로 큐를 확인하며, `cleanup_tasks`로 기록을 정리하십시오. 에디터 컴파일은 수 분 걸릴 수 있으므로 작업이 여전히 큐에 있는지 먼저 확인한 뒤 장애로 판단하십시오.

## 4. 테스트 문제

**`ForgeMindServerTest` 사전 빌드 실패**
기동 시 먼저 **호스트**를 빌드한 뒤 각 플러그인 프로젝트를 순서대로 빌드해 `<호스트 출력 디렉터리>\plugins\<플러그인 이름>\`로 staging합니다(대상 디렉터리를 먼저 비워 구 DLL이 중복 로드되지 않게 함). 어느 한 단계라도 실패하면 즉시 종료 코드 1을 반환하며 케이스는 하나도 실행되지 않습니다. 플러그인 인식 기준은 「디렉터리에 `*.manifest.json`이 포함되어 있을 것」입니다. CI가 산출물 신선도를 보장하는 경우 `--NoBuild`를 붙여 사전 빌드 전체를 건너뛸 수 있습니다.

**테스트 실행 로그 / 출력을 찾을 수 없음**
실행 디렉터리가 `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\`로 하드코딩되어 있습니다(로그 `test.log`, 각 케이스의 IR 기록도 그 아래에 생성). **머신에 D 드라이브가 없거나 D 드라이브에 쓸 수 없으면 이 단계에서 곧바로 실패**하므로, 소스의 실행 디렉터리 상수를 수정하거나 드라이브 문자를 조정해야 합니다.

**테스트가 fail-fast로 중단됨**
케이스는 Group으로 묶이고 그룹 내에서는 Order 오름차순으로 실행되며, 첫 실패 시 해당 그룹이 중단됩니다. `launch editor`(Order=0)와 `close editor`(Order=int.MaxValue)에는 `MustRun` 표시가 있어 단일 케이스 필터링 시에도 실행되므로 에디터가 올바르게 열리고 닫히도록 보장합니다. 수정 후 `ForgeMindServerTest.exe --Test <group>`으로 해당 그룹을 다시 실행하십시오.

**테스트가 에디터 / 예제 프로젝트에 의존**
`Task\UE5_0\`의 케이스는 UE 에디터와 세션이 필요합니다. 순수 데이터 처리 케이스(SPK / 스캔)는 `ForgeMind.PublicTests`에서 실행되며 에디터 의존성이 없습니다.

## 5. 데이터 / 에셋 문제

**`asset` 읽기 실패**
오프라인 `.uasset` 읽기의 버전 테이블은 `ForgeMind.Assets\UAsset\UAssetVersions.cs`에 있습니다. 버전이 테이블에 없으면 곧바로 파싱 실패이므로, 도구를 업그레이드하거나 해당 엔진 버전으로 내보낸 에셋을 사용해야 합니다. 오픈소스 측 `asset`의 `read_ir`은 기존 IR만 읽을 수 있습니다.

**`.spk`를 로드할 수 없음**
- `ForgeMind.EngineScanner`는 **명령줄 매개변수를 받지 않습니다**: 자신의 디렉터리에서 상위로 올라가며 `*.sln`을 찾아 저장소 루트를 확인한 뒤, 저장소 내에서 표식 파일 `engine.spk.log`를 찾아 **표식 파일이 있는 디렉터리**에 `engine.spk`를 작성(또는 덮어쓰기)합니다. 표식을 찾지 못하면 `no 'engine.spk.log' found under ...`를 보고하고 1을 반환합니다. 따라서 "출력 경로 수동 지정"은 불가능하며, 디렉터리 트리를 이동하면 실패합니다.
- 기록 전에 같은 이름의 기존 파일을 먼저 삭제하여 신·구 항목이 섞이지 않게 합니다.
- CRC는 `Speedy`의 Crc32가 보장하며, 잘리거나 변조된 패키지는 검증에 실패합니다.

## 6. 기타

**로그를 켜는 방법**
`LogManager`(`OpenSource\ForgeMindServer\Compat\Log.cs`)의 모든 출력은 stderr로 나가며, 카테고리 이름은 기본적으로 호출자 타입 이름을 사용합니다(`GetLogger<T>()`). 메시지 본문에는 모듈 구분을 위해 `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` 등의 프리픽스가 붙습니다. 디스크에 기록해야 할 때는 `LogManager.Instance.AddSink(...)`로 사용자 정의 sink를 연결합니다(테스트 호스트는 파일 로거로 `test.log`를 기록). 브리지 측 로그는 UE 에디터의 `LogForgeMindBridge` 출력을 확인하십시오.

**`candela` 도구가 모델 누락을 보고**
메시지는 `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory` 형태입니다. 모델은 **네트워크로 다운로드되지 않으므로** 모델 패키지를 직접 배치하거나 `CANDELA_MODEL_DIR`로 모델 디렉터리를 지정해야 합니다(우선순위: 도구 매개변수 `DirOverride` > `CANDELA_MODEL_DIR` > 플러그인 옆 디렉터리).

**상용 기능 관련 문제**
DSL 문법, 라이선스 및 License 관련 문의는 배포처에 연락하십시오. OpenSource 버전은 license를 해석하지 않고 권한 게이트도 없으며 기능이 고정적으로 개방되어 있습니다(`security.md` 참조).

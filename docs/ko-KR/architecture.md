# ForgeMind 아키텍처

ForgeMind는 **MCP를 인터페이스로 하는 게임 엔진 제어 플랫폼**입니다. 서버(호스트)가 MCP 프로토콜로 AI 클라이언트에 도구를 노출하고, 도구 기능은 주로 플러그인이 주입합니다. 엔진 측은 어댑터 플러그인이 로컬 TCP 브리지를 통해 작업을 수행합니다. UE는 현재 구현이며, 플랫폼 기능은 다른 엔진으로 확장할 수 있습니다. 본 문서는 **공개 슬라이스**에서 확인 가능한 코드를 기반으로 설명하며, 상용 기능은 §7에서만 개요로 다룹니다.

## 1. 전체 조망

```
┌───────────────┐   MCP(HTTP/stdio)   ┌────────────────────────┐
│ AI 클라이언트 │ ◄────────────────► │ ForgeMindServer(호스트)│
└───────────────┘                     │   • 내장 도구 ×4       │
                                      │   • PluginLoader       │
                                      │   • TCP 브리지 서버    │
                                      │   • 엔진 레지스트리    │
                                      └──────────┬─────────────┘
                                                 │ 로컬 TCP 브리지(4바이트 길이 + JSON 봉투)
                                      ┌──────────▼─────────────┐
                                      │ UE 어댑터 플러그인     │
                                      │ (ForgeMindForUE)       │
                                      └────────────────────────┘
```

- **호스트**(`OpenSource\ForgeMindServer`): MCP 서버 본체로, 내장 도구 4개 + 플러그인 로드 + 로컬 TCP 브리지 + 엔진 레지스트리를 포함합니다.
- **플러그인**(`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`): 각각 `IPlugin`을 구현하며(진입 클래스는 `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) `RegisterTool`로 도구를 주입합니다. 호스트는 최소 도구 집합만 내장합니다. **모든 플러그인이 도구를 등록하는 것은 아닙니다** — `EngineScanner`는 스캔 데이터 제공자를 등록합니다(§4 참조).
- **공용 라이브러리**(`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`): 플러그인이 참조하는 공용 클래스 라이브러리로, 플러그인과 함께 배포되며 단독 플러그인으로 로드되지 않습니다.
- **엔진 어댑터**(`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`): 에디터 내 C++ 플러그인으로, 브리지 클라이언트로서 엔진 측 기능을 구현합니다.
- **스캔 / 패키징**(`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`): 엔진 오프라인 기능을 위한 인덱스와 SPK 패키징을 제공합니다.
- **예제 프로젝트**(`UEProject\ForgeMind_5_0\ForgeMind_5_0`): 테스트와 연동 검증에 사용합니다.
- **도구 체인**(`Tools\`): `EngineSource`(엔진 소스 코드 인덱스), `Website`(공식 웹사이트 생성기), `Wick`(Candela 모델 트레이너, 명령줄 매개변수 없음, 경로와 하이퍼파라미터가 모두 `WickConfig`에 고정), `VideoCut`(독립적인 영상 처리 도구로 자체 `VideoCut.sln`, FFmpeg, MCP 서버를 가지며 본 저장소의 호스트 런타임에 속하지 않음) — 모두 호스트 런타임에 참여하지 않습니다.

## 2. 호스트(ForgeMindServer)

- **진입점**: `Program.cs`는 기본적으로 `127.0.0.1:8765`에서 HTTP 상주 서비스로 실행되며(Streamable HTTP + 호환 SSE), `--stdio`로 spawn-per-client 모드로 전환합니다. 포트는 `--port` / `FORGEMIND_PORT`로 재정의합니다.
- **내장 도구**(`ForgeMindServerHost`의 도구 테이블, 4개만 존재):
  - `settings`(`SettingsTool`, 설정 읽기/쓰기, `%USERPROFILE%\.forgemind\settings.json`에 영속화);
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks`(`LongTaskManager`가 제공하는 장기 작업 조회와 정리).
- **플러그인 로드**: `PluginLoader`가 `plugins\`(기본 `<호스트 디렉터리>\plugins\`, `FORGEMIND_PLUGINS_DIR`로 재정의)를 스캔하고, `PluginContext`로 도구 테이블·엔진 레지스트리·브리지를 주입하며, 플러그인의 `OnLoad`가 `RegisterTool`을 호출해 도구를 주입합니다. **레이아웃은 `EnsurePluginsLoaded()`가 결정하며 `PluginLoader` 자체는 단일 디렉터리의 최상위만 인식합니다**: 먼저 `plugins\` 루트를 스캔하고(느슨한 DLL을 그대로 넣으면 됨), 이어서 `plugins\` 아래의 **각 하위 디렉터리를 하나의 플러그인 패키지**(기본 DLL + 같은 이름의 manifest + 종속성)로 보고 개별 로드합니다. 패키지 내부로는 더 내려가지 않습니다. 로드는 도구 테이블 최초 접근 시점에 **일어나지 않습니다**: `Program.cs`가 서비스 시작 전에 `ForgeMindServerHost.EnsurePluginsLoaded()`를 명시적으로 호출합니다(주석에 "이 단계를 빠뜨리면 클라이언트는 내장 도구만 보게 된다"고 명시). 단일 패키지 실패는 건너뛸 뿐이며(로그 프리픽스 `[Plugins]`), 호스트에는 영향을 주지 않습니다.
- **엔진 레지스트리**: `EngineRegistry`가 시작 시 로컬 엔진을 열거하고(`UnrealEngineLocator`는 Epic Launcher의 `LauncherInstalled.dat`를 우선 읽고, 없으면 소스 빌드로 폴백), 읽기 전용 스냅샷을 플러그인에 주입합니다.
- **TCP 브리지 서버**: `ForgeMindServerBridgeServer`가 루프백 포트를 동적으로 할당하고 검색 정보를 `%USERPROFILE%\.forgemind\bridge.json`에 기록합니다. 이미 다른 호스트가 브리지를 보유하고 있으면 경고만 하고 브리지 기동을 건너뜁니다(§5 참조).

## 3. 플러그인과 도구 주입

| 플러그인 | 제공 도구 | 역할 |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | 엔진과 프로젝트 관리, 시작/빌드/에디터 조작 |
| `ForgeMind.Assets` | `asset` | 오프라인 `.uasset` 읽기: `UAssetSerializer` → `UAssetPackage`, 저수준 스트림 읽기·쓰기는 `UAssetReader` / `UAssetWriter`(`UAsset\UAssetArchive.cs`), 블루프린트 그래프는 `BlueprintGraphReader`; 액션은 `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | 지식 검색: `IKnowledgeSource`의 두 구현인 `FolderKnowledgeSource`(폴더 소스)와 `IndexPackSource`(인덱스 패키지 소스)를 `KnowledgeStore`가 통합 검색 |
| `ForgeMind.Candela` | `candela` | 로컬 CPU 번역 모델 진입점: `inspect`(배포된 모델 패키지, 어휘 규모, 선택된 CPU 커널 보고) / `tokenize` / `translate`; 모델 패키지는 로컬에 배포해야 하며 **네트워크로 다운로드하지 않습니다**(`Candela.Core`가 BPE 토크나이저, 코퍼스 저장소, 모델 패키지 형식, CPU 기능 탐지를 제공) |
| `ForgeMind.EngineScanner` | (도구를 전혀 등록하지 않음) | 명령줄(`Program`)을 주 인터페이스로 사용: 엔진 열거 → `UnrealScanner` 스캔 → `.spk` 작성; 플러그인으로 동작할 때는 스캔 데이터 제공자 `ScanIndexDataProvider`만 등록하며 스캔 구현은 해당 어셈블리 내부에 폐쇄되어 있음 |

공개 슬라이스의 MCP 도구는 합계 **14개**입니다: 호스트 내장 4개 + 플러그인 주입 10개(OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1). 플러그인 수는 `plugins\`의 실제 배포 상태에 따릅니다.

호스트와 플러그인은 `ITool` 계약(`Compat\ITool.cs`)으로 상호작용합니다: 이름 / 설명 / 매개변수 Schema / `Execute`가 `ToolResult`를 반환. `ForgeMindServerTest`도 동일한 `ITool`을 기반으로 도구를 직접 호출해(MCP 프로토콜을 거치지 않음) 동작을 검증합니다.

## 4. 스캔과 SPK(오프라인 기능의 토대)

- `ForgeMind.Scan.Abstractions`: `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData` 등의 추상화와, 스케줄링 계층인 `ScanDataProviderRegistry`(레지스트리) 및 `ChainScanDataProvider`(제공자 체인: 등록 순서의 **역순**으로 질의하며, 먼저 등록된 것이 마지막에 질의됨; 현재 제공자가 답을 내지 못할 때만 다음 제공자에게 묻고, 적중하면 즉시 멈추며 병합이나 중복 제거는 하지 않음; `EnqueueScan`은 쓰기 작업으로 모든 제공자에게 브로드캐스트).
- `ForgeMind.Scan.Unreal`: `UnrealScanner` + `DocumentEngine`(`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore` 등) — UE 헤더 파일, 규칙 파일, 블루프린트 에셋을 스캔 인덱스로 파싱합니다. `ScanIndexStore`(`Current`, 프로세스 내 유일)는 **메모리에만 존재하고 디스크에 기록되지 않습니다**: 조회와 세션 생성은 프로젝트 경로를 스캔 큐에 넣기만 하고(멱등), 전용 스레드가 이를 소비하며, 인덱스가 준비되지 않은 상태의 조회는 관대한 모드로 처리됩니다. 재스캔은 「하나의 루트 경로 = 하나의 스코프」 단위로 전체를 버리고 재구축하며 증분 방식이 아닙니다. 이는 **구버전 ScanCache와 동일하지 않습니다** — 현재 흐름은 ScanCache 사전 로딩 / 분산 캐시를 더 이상 사용하지 않습니다.
- `ForgeMind.Scan`: `ScanPackLoader`(`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget` — 스캔 패키지를 읽어 버전 스코프에 따라 통합 계약에 노출합니다.
- `ForgeMind.Speedy`: `SpeedyPack`이 고성능 패키징 형식을 제공합니다(`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, 내부에 CRC(`Internal\Crc32`), 디렉터리 매핑, 사전 기록 로그 `WriteAheadLog` 등의 구현 포함).
- **스캔 데이터의 세 가지 출처**: `ScanDataProviderRegistry`에 순서대로 `BridgeScanDataProvider`(호스트 측, 연결된 엔진 어댑터에 데이터를 요청, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider`(`EngineScanner` 플러그인 로드 시 등록, 프로세스 내 `ScanIndexStore` 읽기), 그리고 필요에 따라 조립되는 `SpkScanDataProvider`(`.spk` 읽기)를 등록합니다. 도구(예: `knowledge`, DSL 조회)는 계약에만 의존하며 스캔 모듈을 직접 건드리지 않습니다.
- 사용 방식: `ForgeMind.EngineScanner`는 **명령줄 매개변수를 받지 않습니다** — 자신의 디렉터리에서 상위로 올라가며 `*.sln`을 찾아 저장소 루트를 확인한 뒤, 저장소 내에서 표식 파일 `engine.spk.log`를 찾아 **표식 파일이 있는 디렉터리**에 `engine.spk`를 작성(덮어쓰기)합니다. 표식을 찾지 못하면 오류를 내고 종료합니다. 표식 파일은 디렉터리 앵커이므로(bundle 자체는 삭제·재생성 가능) 표식을 이동하거나 삭제해서는 안 됩니다. 패키징은 `Program.ScanToSpk`가 `SpeedyPack`으로 직접 기록하며(기록 전 같은 이름의 기존 파일 삭제), **독립된 `ScanResultPacker` 클래스는 더 이상 존재하지 않습니다**(`csproj`의 주석은 역사적 잔재).

## 5. 브리지 프로토콜과 엔진 어댑팅

- 브리지: 로컬 TCP, 메시지는 4바이트 길이 프리픽스 + JSON 봉투(`BridgeMessage` / `BridgeSession` / `FrameCodec`). 어댑터는 먼저 `%USERPROFILE%\.forgemind\bridge.json`을 읽어 검색과 인증을 완료한 뒤, 연결 → 핸드셰이크 → 메시지 루프를 수행합니다.
- **전송**: `127.0.0.1`에만 바인딩하며 포트는 시스템이 동적으로 할당합니다(**고정 포트가 아니며**, HTTP MCP의 `8765`와 브리지는 무관). 검색 파일 `bridge.json`의 필드는 `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`입니다.
- **단일 호스트 가드**: 브리지 기동 전에 `bridge.json`의 `pid`를 먼저 읽고, 다른 호스트가 이미 살아 있으면 `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` 경고만 남기고 브리지 기동을 건너뜁니다(HTTP MCP 서비스는 정상 사용 가능).
- **인증**: TCP 첫 프레임은 반드시 핸드셰이크 프레임이어야 하며 `token`을 포함해야 합니다. 이후 모든 요청은 `rt`(요청 token)를 지녀야 하며, 이는 `reserve2`에서 해독된 20개 token 풀에서 가져옵니다. 풀에 없으면 거부됩니다(`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **암호화와 난독화**: `reserve1` = 최초 기동 시간(`yyyyMMddHHmmss`)을 AES-128-CBC/PKCS7로 암호화한 뒤 Base64; `reserve2` = 20개 요청 token의 JSON을 동일하게 암호화한 값; `reserve3`는 AES 키 자체를 **평문**으로 저장합니다(머신 코드 SHA-256 앞 16바이트에서 파생, 동일 기기에서는 불변이며 검색 파일을 삭제해도 `reserve1`을 다시 유도할 수 있음). 따라서 이 파일은 기밀 채널이 아니며, 보안 경계는 루프백 바인딩과 파일 시스템 권한에 의존합니다.
- **프레임과 세션**: `FrameCodec`의 상한 `MaxFrameBytes` = 16MB, 전체 프레임은 암호화되지 않습니다. 세션은 90초 무활동 시 폐기됩니다(`SessionTimeout`, 로그 `[Bridge] Dropping silent session`).
- 서버 측은 명령 이름에 따라 어댑터 구현을 호출합니다. UE 측은 브리지 클라이언트 스레드가 패킷을 수신하고, 플러그인은 `FTSTicker`로 폴링을 구동합니다(`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- 엔진 어댑터(UE 측)는 `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`에 있습니다: **단일 `Type: Editor` 모듈**(`LoadingPhase: Default`). 핵심 클라이언트는 `ForgeMindBridgeClient`이며, 기능별로 `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`로 나뉘고, 그 외에 `IR\`(블루프린트 IR 구성), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture`, `ForgeMindAboutWindow`가 있습니다. 로그 카테고리는 `LogForgeMindBridge`이며, 연결이 끊기면 지수 백오프로 재연결합니다(1초부터 배로 증가, 상한 60초). UE 예제 프로젝트는 `ForgeMind_5_0`입니다.
- 새 엔진은 동형의 브리지 클라이언트와 명령 핸들러만 구현하면 되며(`development-guide.md` §4 참조), 호스트와 플러그인은 변경할 필요가 없습니다.

## 6. 라이선스와 보안(공개 가능 부분)

- 기본 라이선스: `OpenAuthorizationService`(`Authorization\Open\`) — 커뮤니티 와일드카드 기능으로, 임의의 capability를 일률적으로 허용하며 **license 파일을 해석하지 않습니다**. `ForgeMindServerHost.Authorization`은 호스트의 유일한 라이선스 진입점이며, Manifest의 ServiceOverride로 상용 구현으로 교체할 수 있습니다.
- 플러그인 무결성: `PluginIntegrityVerifier.Verify`는 2단계 체인입니다 — DLL 바이트 → SHA-256(`PayloadHash`와 비교) → 서명(`Signature`, 서명 데이터가 manifest 신원 필드 + PayloadHash를 덮으므로 ModuleId / PublisherId / Version / Capabilities를 각각 변조할 수 없음). 결과는 네 가지 상태: `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - 허용: `Trusted`(서명 검증 완료), `Development`(Manifest 없음 또는 서명 없음, 개방 신뢰, 로그만 기록);
  - 거부: `IntegrityMismatch`(공식 패키지가 변경됨), `SignatureInvalid`(어떤 신뢰 공개 키로도 서명 검증 불가), 로그 `[Plugins] Refusing to load ...`.
- 신뢰 공개 키: `plugin-signing-trusted.keys`(호스트 실행 파일 옆), 한 줄에 하나의 Base64 인코딩 DER RSA 공개 키, `#`으로 시작하는 줄과 빈 줄은 무시합니다. 이 파일은 저장소에 포함되지 않으며 정식 배포 절차에서 배포됩니다. **파일이 없거나 비어 있으면 모든 플러그인이 `Development`로 허용되어 서명 검증이 실제로 건너뛰어집니다**(서명 알고리즘은 RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride: manifest에 선언되고 무결성 검증을 통과한 경우에만 적용됩니다. `IAuthorizationService` 교체는 「`SecurityOverrideAllowlist`에 포함(현재는 `ForgeMind.Authorization.Commercial`만)」과 「무결성이 `Trusted`」를 동시에 만족해야 합니다 — ModuleId만 위조한 미서명 플러그인은 거부됩니다. 적용 후 `OnLoad`가 실패하면 이미 적용된 교체를 롤백합니다.
- 도구 측 권한: 오픈소스 슬라이스 내 각 플러그인의 `ServerPermissionChecker.RequirePermission`은 일률적으로 `null`을 반환합니다(차단하지 않음). 실제 경계는 `ITool` 자체의 매개변수/경로 검증과 「호스트 + 플러그인 동일 프로세스, 브리지는 루프백 전용」이라는 배포 형태가 결정하며, 상용 배포에서는 `IAuthorizationService`가 판별을 담당합니다.
- 브리지 인증: 어댑터는 로컬의 `bridge.json` 자격 증명을 읽어 핸드셰이크를 완료해야 합니다(자세한 내용은 §5 및 `security.md` 참조).

## 7. 상용 기능(개요)

- **DSL 언어와 도메인 번역기**(클로즈드 소스): 사람이 읽을 수 있는 텍스트로 엔진 에셋을 생성하는 상용 기능입니다. 공개 슬라이스에는 DSL 프레임워크 계층만 포함됩니다(`ForgeMindServer\DSL\` 아래의 `ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter` 등 인터페이스와 레지스트리). 구체적인 문법, 도메인 번역기, IR 규칙은 상용 모듈이 제공하며 슬라이스에 없습니다. 오픈소스 측은 IR **읽기** 진입점만 제공합니다: `asset` 도구의 `read_ir` 액션(계층 `summary` / `graph` / `full`)과 UE 어댑터의 `IR\` 디렉터리가 블루프린트 IR을 생산합니다.
- **상용 라이선스 체계**(클로즈드 소스): 라이선스 발급, 검증, 라이선스 서비스 및 선택적 환경 바인딩 기능을 포함합니다. 구체적 구현, 서명 알고리즘, 라이선스 파일 형식, 서버 로직은 공개 슬라이스에 속하지 않으며, 대외적으로는 「추가 기능 제공」만 표시합니다.

> OpenSource 버전은 모든 오픈소스 도구 집합과 브리지 기능을 제공합니다. Commercial 버전은 동일한 호스트, 플러그인 메커니즘, 브리지 프로토콜을 기반으로 상용 기능(DSL 에셋 생성, 상용 라이선스, 기업 지원)을 확장합니다.

## 8. 기능 경계 표

| 기능 | 귀속 |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela(로컬 CPU 번역 모델, 모델 패키지는 직접 배포 필요) | OpenSource ✅ |
| Candela.Core(토크나이저 / 코퍼스 / 모델 패키지 형식 / CPU 탐지) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| DSL 확장 인터페이스 | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| IR 규칙 | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| 상용 라이선스 구현 | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| 개인 키 / 발급 시스템 | Commercial 🔒 |
| 라이선스 프로토콜 내부 세부 사항 | Commercial 🔒 |

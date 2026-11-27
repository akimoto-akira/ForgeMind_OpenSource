# ForgeMind 도구 레퍼런스

모든 도구는 「호스트 내장」과 「플러그인 주입」으로 구분됩니다. 현재 OpenSource 배포 슬라이스에는 **MCP 도구 14개**가 포함됩니다: 호스트 내장 도구 4개 + 플러그인 주입 도구 10개(OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1). 상용 플러그인은 이 위에 추가 도구를 제공할 수 있습니다(예: DSL 에셋 생성, §3 참조, 오픈소스 목록에는 없음).

## 1. 호스트 내장 도구

호스트(`OpenSource\ForgeMindServer`)는 다음 도구를 자체 제공하며 플러그인이 필요하지 않습니다:

| 도구 | 설명 |
|---|---|
| `settings` | 서버 설정 읽기/쓰기(`McpSettingsManager`, 변경 즉시 영속화) |
| `get_task_result` | 장기 작업(launch / build 등)의 실행 결과 조회 |
| `list_executing_tasks` | 현재 진행 중인 장기 작업 나열 |
| `cleanup_tasks` | 종료된 작업 기록 정리 |

## 2. 플러그인 주입 도구

플러그인은 `OnLoad` 시점에 `PluginContext.RegisterTool`로 주입하며, 클라이언트가 연결되면 곧바로 보입니다. 플러그인 디렉터리는 기본적으로 호스트 어셈블리가 있는 디렉터리 아래의 `plugins\`이며(환경 변수 `FORGEMIND_PLUGINS_DIR`로 재정의 가능, `ForgeMindServerHost.cs` 참조), 각 플러그인 패키지 = 기본 DLL + 같은 이름의 `.manifest.json`(+ 종속성)이고 로드 전에 SHA-256과 서명 검증(`PluginIntegrityVerifier` / `PluginSigningKeys`) 및 라이선스 검사를 수행합니다. 이름이 같은 도구는 나중에 등록한 쪽이 무시됩니다(`PluginContext.cs`).

### ForgeMind.OfflineEngineKit(7개)

| 도구 | 설명 |
|---|---|
| `engine` | 로컬 엔진 설치를 탐지하고 「프로젝트 → 엔진」 연관 관계를 해석합니다. `action`: `list`(설치된 엔진의 설치 위치, 버전과 식별자 나열), `is_installed`(로컬에 엔진이 있는지 여부), `match`(`.uproject`의 `EngineAssociation`을 일치하는 설치된 엔진으로 해석) |
| `project` | 프로젝트 탐지와 검증. `action`: `check`(대상 엔진의 유효한 프로젝트인지 확인하고 `.uproject` 위치 파악), `analyze`(프로젝트 구조 분석: 유형, 모듈, 플러그인, 동반 플러그인, 코드/에셋 현황), `validate`(무결성 검증 후 0–100 점수와 누락 항목 제시) |
| `project_files` | 프로젝트의 IDE 솔루션과 프로젝트 파일을 **다시 생성**합니다(엔진 스크립트 경유), 수십 초에서 수 분 소요 |
| `switch_version` | 공식 Unreal 버전 전환 대화상자를 열어 프로젝트의 엔진 버전을 전환하고, 전환 전후의 `EngineAssociation`을 비교하여 변경 사항을 보고합니다 |
| `launch` | 프로젝트 실행. `configuration`: `development` / `debug` / `shipping`; `mode`: `editor` / `game`. `shipping`은 editor 모드를 지원하지 않고, game 모드는 `Binaries\Win64`에 해당 실행 파일이 이미 있어야 합니다(없으면 먼저 빌드/패키징하라고 안내). 시작 전에 프로젝트가 이미 에디터에서 열려 있는지 확인하여 중복 실행을 거부하며, 엔진 버전은 `EngineAssociation`으로 해석합니다 |
| `build` | 엔진 `Build.bat`으로 프로젝트를 컴파일합니다(`target`이 `editor`이면 「프로젝트명 + Editor」 접미사를 사용하고, `game`도 가능하며 기본값은 `editor`) |
| `editor` | 동반 플러그인을 통해 실행 중인 에디터와 브리지 연결합니다. 온라인 에디터에 의존하지 않는 내장 동작: `status`(에디터가 온라인인지 여부), `list`(연결된 에디터와 지원 동작) |

위 도구의 매개변수는 모두 `path` / `action` 등의 필드에 있으며, Schema는 각 도구 소스의 `GetParameterSchema()`를 참조하십시오(`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). 위험한 동작은 `ServerPermissionChecker` 권한 제약을 받습니다.

### ForgeMind.Assets(1개)

| 도구 | 설명 |
|---|---|
| `asset` | `.uasset` 구조를 오프라인으로 읽습니다(이름, 객체, 속성, 블루프린트 그래프, 그래프/속성 기준 조회 지원) |

구현은 `UAsset\UAssetSerializer` / `BlueprintGraphReader` 등을 기반으로 합니다(`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge(1개)

| 도구 | 설명 |
|---|---|
| `knowledge` | 지식 검색: 프로젝트 / 엔진 지식 항목 조회(출처: 폴더 소스 `FolderKnowledgeSource`, SPK 인덱스 패키지 소스 `IndexPackSource`) |

구현은 `OpenSource\ForgeMind.Knowledge\Knowledge\`를 참조하십시오.

### ForgeMind.Candela(1개)

| 도구 | 설명 |
|---|---|
| `candela` | Candela 로컬 번역 모델(CPU 전용) 진입점: `inspect`는 배포된 모델 패키지, 토크나이저 규모와 선택된 CPU 커널을 보고하고, `tokenize`는 모델 패키지 토크나이저로 텍스트를 인코딩하고 왕복 일치를 검증하며(`text` 필요), `translate`는 `text`를 `sourceLang`에서 `targetLang`으로 번역합니다(생성 커널이 배포되어 있어야 함) |

매개변수: `action`(필수, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir`(선택, 모델 패키지 디렉터리 재정의). 이 도구는 플러그인 옆에 배포된 모델 패키지 디렉터리만 읽고 **네트워크에서 모델을 내려받지 않습니다**. 구현은 `OpenSource\ForgeMind.Candela\CandelaTool.cs`를 참조하십시오. 플러그인 매니페스트 `ForgeMind.Candela.manifest.json`은 `capabilities: ["translate"]`, 버전 `0.1.0`을 선언합니다.

## 3. 상용 버전 도구(개요)

상용 버전은 DSL 에셋 생성과 관련 조회 도구를 추가할 수 있으며 상용 플러그인이 주입합니다. 구체적인 도구 이름, API와 DSL 기능은 상용 버전 문서를 기준으로 합니다. OpenSource에는 DSL 도구가 포함되지 않습니다.

## 4. 도구 호출 규약

- 도구 호출의 동기 대기가 `commandTimeoutMs`(기본 30000 ms)를 초과하면 호스트가 자동으로 장기 작업으로 승격하고 작업 ID를 반환합니다. `get_task_result`로 ID별 결과를 가져오고, `list_executing_tasks`로 실행 중인 작업을 확인하며, `cleanup_tasks`로 기록을 정리합니다(`Mcp\McpRequestHandler.cs`, `LongTaskManager.cs`).
- 도구 실패는 `ToolResult` 실패 메시지로 반환됩니다(클라이언트에 그대로 표시 가능).
- 도구 설명과 매개변수 Schema는 MCP `tools/list`에서 보이는 내용이며 소스와 일치하게 유지됩니다.

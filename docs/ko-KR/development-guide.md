# ForgeMind 개발 가이드

ForgeMind 확장을 원하는 개발자를 위한 문서입니다: 빌드 방법, 디버깅, 신규 MCP 도구 추가, 신규 엔진 어댑터 추가, 테스트 실행 방법을 다룹니다. 본 문서는 **공개 슬라이스**(`OpenSource\`, `UEProject\`, `tests\`)의 실제 코드를 기반으로 작성되었습니다.

## 1. 프로젝트 개요

| 프로젝트 | 역할 |
|---|---|
| `OpenSource\ForgeMindServer` | MCP 서버 호스트: 내장 도구 4개, TCP 브리지 기동, 플러그인 로드 |
| `OpenSource\ForgeMind.OfflineEngineKit` | 플러그인: engine / project / project_files / switch_version / launch / build / editor 도구 |
| `OpenSource\ForgeMind.Assets` | 플러그인: asset 도구(오프라인으로 `.uasset` 읽기) |
| `OpenSource\ForgeMind.Knowledge` | 플러그인: knowledge 도구(지식 검색) |
| `OpenSource\ForgeMind.Candela` | 플러그인: candela 도구(Candela 로컬 번역 모델, CPU 전용; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | 공용 클래스 라이브러리: BPE 토크나이저, 코퍼스 저장소, 모델 패키지 형식, CPU 기능 탐지(Candela 플러그인과 `Tools/Wick` 트레이너가 참조) |
| `OpenSource\ForgeMind.EngineScanner` | 명령줄 스캐너: 엔진을 열거하고 `.spk`로 패키징 |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | 스캔 인덱스: 추상화, 패키징, UE 구현(DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | SPK 패키징 형식(고성능 패키지 파일) |
| `tests\ForgeMind.PublicTests` | 공용 단위 테스트(엔진 의존성 없음) |
| `tests\ForgeMind.SpkTool` | SPK 읽기 / 클래스·함수 조회 / 이름 해석 중재 / 오프라인 DSL→IR dump 명령줄(`Commercial\ForgeMind.Dsl` 참조, 공개 슬라이스에는 해당 상용 프로젝트가 없어 독립 빌드 불가) |
| `tests\ForgeMindServerTest` | 서버 통합 테스트(UE 에디터 필요) |
| `UEProject\ForgeMind_5_0` | 예제 UE 프로젝트(5.0–5.9) |

## 2. 빌드

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# 플러그인 및 라이브러리 프로젝트: contributing.md §3 참조 (ForgeMind.sln 전체를 직접 빌드하지 마십시오. 상용 프로젝트 참조가 포함되어 있습니다)
```

- 호스트 진입점: `OpenSource\ForgeMindServer\Program.cs`(HTTP 상주 모드 기본값 `127.0.0.1:8765`, `--stdio`로 전환, `--port` / `FORGEMIND_PORT`로 포트 재정의).
- 로그: `LogManager`; 도구는 `ToolResult`를 반환합니다(성공 / 실패 시 메시지 포함).

## 3. 플러그인 메커니즘과 신규 MCP 도구 추가

호스트에 내장된 도구는 4개뿐입니다: `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. 나머지 도구는 **plugins 디렉터리 아래의 플러그인**이 주입합니다:

- 플러그인 디렉터리: `<호스트 디렉터리>\plugins\`(환경 변수 `FORGEMIND_PLUGINS_DIR`로 재정의).
- 플러그인 패키지 레이아웃: `plugins\<플러그인 이름>\` 안에 기본 DLL + 같은 이름의 `.manifest.json` + 종속성을 배치합니다. 루트 디렉터리에 DLL을 느슨하게 두는 방식(수동 drop-in)도 지원합니다.
- 호스트의 `PluginLoader`가 플러그인을 스캔 → `PluginContext` 주입(도구 테이블, 엔진 레지스트리, 브리지) → 플러그인의 `OnLoad`에서 `RegisterTool`을 호출해 도구를 등록합니다.
- 플러그인 무결성: `PluginIntegrityVerifier` / `PluginSigningKeys`가 플러그인 매니페스트와 서명 검증을 담당합니다. 신뢰된 플러그인은 ServiceOverride로 서비스를 확장할 수 있습니다(§7 참조).

MCP 도구를 새로 추가하려면:

1. `ITool` 계약(`OpenSource\ForgeMindServer\Compat\ITool.cs`)을 구현합니다:
   - `Name` / `DisplayName`: 도구 이름과 표시 이름;
   - `Description`: AI 클라이언트 대상 설명;
   - `GetParameterSchema()`: JSON Schema 스타일 매개변수 선언;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`: `ToolResult` 반환.
2. 새 플러그인 프로젝트를 만들거나(또는 기존 플러그인 예: OfflineEngineKit에 추가) `IPlugin` 구현을 작성하고, `OnLoad`에서 `RegisterTool`을 호출합니다.
3. 같은 디렉터리에 같은 이름의 `.manifest.json`(플러그인 설명 / 종속성 선언)을 둡니다.
4. 엔진 측 기능이 필요하면 브리지 명령으로 전송하고 어댑터 측에 명령 핸들러를 구현합니다(§5 참조).
5. 테스트 케이스를 작성하고(§6) `tools-reference.md`를 갱신합니다.

## 4. 엔진 어댑터 추가 방법

ForgeMind는 「어댑터」로 엔진 특유의 로직을 담당하며, 새 엔진도 동일한 브리지 프로토콜(4바이트 길이 프리픽스 + JSON 봉투, `api-reference.md` 참조)을 따릅니다:

1. 브리지 클라이언트를 구현합니다: `%USERPROFILE%\.forgemind\bridge.json`을 읽어 검색과 인증을 완료하고, 연결 → 핸드셰이크 → 메시지 루프를 수행합니다.
2. 명령 이름별로 화이트리스트 핸들러를 등록합니다. 모든 명령은 엔진 메인 스레드(UE의 경우 게임 스레드)에서 실행됩니다.
3. 엔진 측 기능(에셋 읽기·쓰기, 프로젝트 조작 등)을 구현하고 서버 도구 반환값에 매핑합니다.
4. 해당 엔진의 테스트 케이스와 문서를 보충합니다.

현재 첫 번째 구현은 UE 어댑터 `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`입니다(Editor 모듈 플러그인, 브리지 클라이언트 + IR 적용기).

## 5. 엔진 측 브리지 명령(현재 UE 구현)

- 어댑터 측 `ForgeMindForUE` 플러그인에 브리지 클라이언트가 포함되어 있으며, 명령 핸들러는 게임 스레드에서 실행됩니다.
- 에셋 수준 작업은 플러그인 내 IR 도메인 핸들러를 재사용해 에디터 로직 중복 구현을 피할 수 있습니다.
- 디버깅: UE 에디터 로그의 `LogForgeMindBridge` 카테고리; 연결이 끊기면 지수 백오프로 재연결합니다.

## 6. 테스트 실행

### 공용 단위 테스트(에디터 불필요)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

SPK 패키징 왕복, 다중 버전 SPK, 스캔 데이터 제공자 등을 포함합니다(`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### 서버 통합 테스트(UE 에디터 + 예제 프로젝트 필요)

```powershell
# 기본: 호스트와 플러그인을 미리 빌드해 plugins 디렉터리로 staging한 뒤, 호스트를 기동해 플러그인을 로드하고 리플렉션으로 모든 ITestCase 실행
ForgeMindServerTest.exe

# 필터: 그룹 + 순서
ForgeMindServerTest.exe [group] [order]          # 또는 --Test [group] [order]
# 사전 빌드 건너뛰기
ForgeMindServerTest.exe --NoBuild
```

메커니즘:

- 사전 빌드: 먼저 `ForgeMindServer.csproj`를 빌드한 뒤, `ForgeMind.*` 디렉터리에서 같은 이름의 `.manifest.json`을 가진 플러그인 프로젝트를 찾아 항목별로 빌드하고 `<진입 디렉터리>\plugins\<플러그인 이름>\`로 staging합니다.
- 실행: 리플렉션으로 `ITestCase`를 찾아 `Group` / `Order`로 정렬하며 **fail-fast**입니다. 「에디터 시작 / 에디터 종료」도 일반 케이스입니다(`Order=0`로 시작, `Order=int.MaxValue`로 종료). 같은 그룹은 세션을 공유합니다.
- 케이스는 `ITool.Execute`로 도구를 직접 호출하며(MCP 프로토콜을 거치지 않음), 도구 내부에서 브리지를 통해 UE와 통신합니다.
- 출력: 실행 종료 후 JSON 보고서와 읽기 쉬운 summary를 출력합니다(출력 디렉터리는 실행 결과 안내 참조).
- 테스트 자산: `Task\UE5_0\` 아래 30여 개의 `Blueprint_*_Tests.cs`(블루프린트 각 도메인: 변수 / 함수 / 이벤트 / 머티리얼 / 매크로 / 인터페이스 등) + `Task\Base\Engine_List_Tests.cs`; `BlueprintTestHelper`는 브리지 명령, 텍스트 배포, IR 스냅샷 비교(오변경 방지)를 캡슐화합니다.

> 참고: 테스트 중 「텍스트 경로(DSL)」를 다루는 케이스는 상용 DSL 기능에 의존합니다. 공개 슬라이스의 통합 테스트는 브리지 명령 경로가 중심이며, 구체적인 내용은 슬라이스 내 `Task\`의 실제 케이스를 기준으로 합니다.

## 7. 라이선스와 상용 기능(개요)

- 기본은 `OpenAuthorizationService`(`ForgeMindServer\Authorization\Open\`)입니다: 커뮤니티 고정 기능이며 어떤 license 파일도 해석하지 않습니다.
- 상용 라이선스는 플러그인 Manifest의 ServiceOverride로 `IAuthorizationService` 구현을 교체합니다(호스트의 `ApplyServiceOverride`). 공개 슬라이스에는 해당 상용 플러그인이 없고 교체 메커니즘만 남아 있습니다(호스트는 "상용"이라는 개념을 알지 못하고 추상 타입에 따라 교체만 수행).

## 8. 코딩 규범

- 헤더 주석에 SPDX 라이선스 표기와 저작권 고지를 포함합니다(Apache-2.0).
- 상용 모듈을 참조하지 않으며, 신규 플러그인은 `contributing.md`의 슬라이스 경계를 준수합니다.

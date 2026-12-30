# ForgeMind 빠른 시작

ForgeMind는 **MCP를 인터페이스로 삼는 게임 엔진 제어 플랫폼**입니다. MCP 프로토콜을 통해 Unreal Engine의 프로젝트 관리, 에셋 읽기, 실행/빌드/에디터 조작 등의 기능을 AI 클라이언트에 개방하며, 현재 구현은 UE이고 플랫폼은 확장 가능합니다. OpenSource 버전은 엔진 도구 집합과 브리지 기능을 포함하며, 상용 버전은 DSL 에셋 생성 등을 추가합니다(§5 참조).

이 가이드의 모든 단계는 **오픈소스 슬라이스**(`OpenSource\` + `UEProject\` + `tests\`)만으로 완료할 수 있습니다.

## 1. 환경 요구 사항

- .NET SDK(호스트와 플러그인 빌드).
- Unreal Engine 5.0–5.9(에디터 포함), 예제 프로젝트는 `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- MCP를 지원하는 클라이언트(Claude Desktop / Cursor / 사용자 정의 클라이언트 모두 가능).

## 2. 서버와 플러그인 빌드

```powershell
# 호스트
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# 플러그인 (빌드 후 DLL + 같은 이름의 .manifest.json을 호스트 plugins 디렉터리에 넣습니다)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> 전체 `ForgeMind.sln`을 직접 빌드하지 마십시오(상용 프로젝트 참조가 포함되어 있고, 상용 디렉터리는 슬라이스와 함께 배포되지 않습니다). 플러그인은 배포자가 제공하는 사전 빌드 산출물을 사용해도 됩니다.
>
> `ForgeMind.Candela.Core`는 공용 클래스 라이브러리(BPE 토크나이저, 코퍼스 저장소, 모델 패키지 형식, CPU 기능 탐지)이며 `ForgeMind.Candela` 플러그인과 `Tools/Wick` 트레이너가 참조하므로 **별도로 배포할 필요가 없습니다**. `candela` 도구는 플러그인 옆에 배포된 모델 패키지 디렉터리(`Candela/`, `Models/Candela/`, 또는 `CANDELA_MODEL_DIR` 환경 변수 / `packageDir` 매개변수로 지정)만 읽으며, **네트워크에서 모델을 내려받지 않습니다**. 모델 패키지가 배포되지 않은 경우 이 도구는 실패를 반환하며 검색한 위치를 설명합니다.

## 3. 실행

1. **서버 실행**(기본 HTTP 상주, 포트 8765):

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # 또는 컴파일 산출물 ForgeMindServer.exe 실행; --port N / --stdio / FORGEMIND_PORT로 조정 가능
   ```

2. **UE 에디터와 예제 프로젝트 열기**: UE로 `ForgeMind_5_0.uproject`를 실행하면 에디터 내 `ForgeMindForUE` 플러그인이 자동으로 브리지 클라이언트를 시작하고 호스트에 연결합니다.

3. **클라이언트 구성**: MCP 클라이언트에 서버를 추가합니다:

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   연결하면 도구 목록이 보입니다(호스트 내장 4개 + 플러그인 주입 10개, 총 14개; 플러그인 수는 `plugins\` 디렉터리에 실제 배포된 내용에 따라 달라집니다).

## 4. 처음 사용하기

- `engine` 도구로 현재 엔진 정보를 확인합니다.
- `project` / `project_files`로 예제 프로젝트와 파일을 확인합니다.
- `launch`로 에디터를 실행하고 `editor`로 에디터를 조작합니다.
- `asset`으로 프로젝트 에셋 구조를 읽습니다.
- `knowledge`로 프로젝트 지식을 검색합니다.

> 장기 작업(launch/build 등)은 비동기로 실행되며, `get_task_result`로 결과를 조회하고 `list_executing_tasks`로 진행 중인 작업을 확인하며 `cleanup_tasks`로 정리합니다.

## 5. 상용 버전(DSL)

Commercial 모듈은 독립적인 상용 배포 내용이며 OpenSource 저장소에 포함되지 않습니다. 상용 버전은 **DSL 에셋 생성**을 제공합니다. 즉 블루프린트, 머티리얼 등의 내용을 사람이 읽을 수 있는 텍스트로 기술하고 이를 엔진 에셋으로 변환합니다. 구체적인 DSL 도구, 텍스트 변환 기능과 문법 세부 사항은 상용 버전 문서를 기준으로 합니다. 상용 라이선스 기능 역시 Commercial에 속합니다. OpenSource에는 DSL 도구가 포함되지 않습니다.

## 6. 다음 단계

- 아키텍처와 메커니즘: `architecture.md`
- 도구 목록과 매개변수: `tools-reference.md`
- 개발과 기여: `development-guide.md` / `contributing.md`
- 자주 묻는 질문: `troubleshooting.md`

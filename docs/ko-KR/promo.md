# ForgeMind 대외 홍보

## 한 줄 소개

ForgeMind는 MCP를 인터페이스로 삼는 게임 엔진 제어 플랫폼입니다. Unreal Engine의 프로젝트 관리, 에셋 읽기, 실행 / 빌드 / 에디터 조작을 AI 클라이언트에 개방하여, AI가 도구를 다루듯 엔진을 다룰 수 있게 합니다.

## 핵심 특징

- **MCP 네이티브 연동**: 표준 MCP 프로토콜을 따르며, `POST /mcp`는 JSON-RPC, `GET /sse` + `POST /messages`는 SSE 세션을 사용하고, HTTP를 지원하지 않는 클라이언트를 위한 `--stdio` 모드도 있습니다. 기본값은 `127.0.0.1:8765`이며, 주요 AI 클라이언트는 설정 한 줄만 바꾸면 연결됩니다.
- **오픈소스 슬라이스로 직접 구축 가능**: 공개 저장소에는 호스트, 5개 오픈소스 플러그인(`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), 공용 라이브러리(`Candela.Core`, `Scan` 계열, `Speedy`), UE 어댑터 플러그인과 테스트 프로젝트의 전체 소스가 포함되어 있어 직접 빌드하고 로컬에서 디버깅하며 확장할 수 있습니다. 소스 헤더에는 일관되게 `LicenseRef-Proprietary`가 표기되어 있고, 저장소 README의 License 절은 `Proprietary — See LICENSE`이며 **Apache-2.0이 아닙니다**. 재배포와 상용 라이선스는 배포자의 라이선스 조건을 따릅니다.
- **엔진 어댑터 아키텍처**: 호스트와 엔진은 로컬 TCP 브리지로 분리되며, 브리지 프레임은 「4바이트 길이 + JSON」이라는 범용 프로토콜이므로 호스트 측은 어떤 엔진 타입에도 의존하지 않습니다. UE 측은 독립 플러그인(`Plugins/ForgeMindForUE`, 단일 Editor 모듈)이며 블루프린트 IR 추출도 여기에서 구현됩니다.
- **도구 집합이 절제되어 있고 재단 가능**: 호스트는 실행 제어 도구 4개(`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`)만 내장하고, 나머지 10개(`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`)는 모두 플러그인이 주입하므로 디렉터리에 배치하면 적용되고 제거하면 즉시 내려갑니다.
- **오프라인 에셋 읽기**: 에디터를 열지 않고도 `.uasset`을 파싱할 수 있으며(`ForgeMind.Assets`에 읽기/쓰기 구현 내장), `asset` 도구의 `read_ir`로 블루프린트 IR을 직접 읽을 수 있습니다. 스캔 결과는 SPK 단위로 나누어 저장되어 지식 검색에 재사용됩니다.
- **로컬 CPU 번역**(`candela` 도구): `inspect` / `tokenize` / `translate` 세 동작이 로컬 CPU에서 실행되고, 모델 디렉터리는 `DirOverride` → `CANDELA_MODEL_DIR` → 플러그인 디렉터리 순서로 탐색하며 어떤 모델도 네트워크에서 내려받지 않습니다.

## 상용 버전(한 줄)

상용 버전은 OpenSource를 기반으로 DSL 에셋 생성(사람이 읽을 수 있는 텍스트로 엔진 에셋 생성), 상용 라이선스 기능, 기업 지원을 제공합니다. DSL 문법 세부 사항과 라이선스 방식은 배포자에게 문의하십시오.

## 대외 규율

- 미출시 기능을 약속하지 않으며, 로드맵은 `roadmap.md`를 기준으로 합니다.
- 동종 도구를 폄하하지 않고, 상용 모듈의 내부 구현(라이선스 알고리즘, DSL 내부 IR 규칙 등)을 외부에 공개하지 않습니다.
- 소스 동작과 관련된 사항은 일관되게 공개 슬라이스를 기준으로 하며, 불확실한 사항은 「확인 필요」로 표기합니다.

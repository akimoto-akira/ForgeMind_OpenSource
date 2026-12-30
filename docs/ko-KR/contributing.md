# ForgeMind 기여 가이드

ForgeMind에 관심을 가져 주셔서 감사합니다. 공개 저장소는 ForgeMind의 OpenSource 배포 슬라이스에 해당하며, 대외 공개된 오픈소스 프로젝트, 테스트와 예제 프로젝트만 포함합니다. 상용 모듈(DSL 도메인 번역기, 라이선스 체계 등)은 공개 저장소에 없으므로 기여 전에 범위 구분을 먼저 이해해 주십시오.

## 1. 공개 저장소 구조

오픈소스 슬라이스(즉 clone한 저장소)의 최상위 구조는 다음과 같습니다:

```
ForgeMind.sln                          # 솔루션 (상용 프로젝트 참조 포함, 아래 참조)
OpenSource\                            # 오픈소스 프로젝트
  ForgeMindServer\                     # MCP 서버(호스트)
  ForgeMind.OfflineEngineKit\          # 엔진 오프라인 도구 플러그인(engine/project/launch/build/editor 등)
  ForgeMind.Assets\                    # 에셋 읽기 플러그인(asset)
  ForgeMind.Knowledge\                 # 지식 검색 플러그인(knowledge)
  ForgeMind.Candela\                   # Candela 로컬 번역 모델 플러그인(candela, CPU 전용)
  ForgeMind.Candela.Core\              # Candela 공용 클래스 라이브러리(BPE 토크나이저 / 코퍼스 저장소 / 모델 패키지 형식 / CPU 기능 탐지)
  ForgeMind.EngineScanner\             # 엔진 스캐너(명령줄)
  ForgeMind.Scan\                      # 스캔 패키징
  ForgeMind.Scan.Abstractions\         # 스캔 추상화
  ForgeMind.Scan.Unreal\               # UE 스캔 구현(DocumentEngine)
  ForgeMind.Speedy\                    # SPK 패키징 형식
UEProject\
  ForgeMind_5_0\                       # 예제 UE 프로젝트(5.0–5.9 호환)
tests\
  ForgeMind.PublicTests\               # 공용 단위 테스트(SPK / 스캔 데이터)
  ForgeMind.SpkTool\                   # SPK 읽기 / 이름 해석 중재 명령줄(Commercial\ForgeMind.Dsl 참조, 공개 슬라이스에서는 독립 빌드 불가)
  ForgeMindServerTest\                 # 서버 통합 테스트(UE 에디터 필요)
```

> 주의: 현재 개발 저장소의 솔루션 파일(`ForgeMind.sln`)에는 Commercial 프로젝트 참조(예: `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`)가 포함되어 있습니다. 공개 배포물에는 **`Commercial/` 디렉터리가 포함되지 않으므로**, OpenSource 사용자는 공개 프로젝트를 하나씩 빌드해야 하며(§3 참조) `dotnet build ForgeMind.sln`을 직접 실행해서는 안 됩니다.

## 2. 오픈소스 경계

- **OpenSource\**: 전부 오픈소스(Apache-2.0)이며 기여의 주요 영역입니다.
- **UEProject\**: 예제 프로젝트는 오픈소스이지만, 슬라이스 내보내기 시 `*.uasset` 바이너리 에셋은 제외됩니다(Content 아래에는 맵 등 텍스트 에셋과 디렉터리 골격만 유지).
- **tests\**: 오픈소스이며, 기여 시 테스트를 함께 제공해야 합니다.
- **Commercial은 공개 저장소에 없음**: DSL 도메인 번역기, 상용 라이선스 등은 슬라이스에 나타나지 않으며, 오픈소스 코드에서 상용 모듈 타입을 참조하는 것은 금지됩니다.
- 내보내기 시 `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache` 등 빌드 산출물과 임시 디렉터리는 자동 제외되며, 파일 헤더의 라이선스 표기는 내보내기 시 일괄적으로 Apache-2.0으로 교체됩니다.

## 3. 빌드

```powershell
# 개별 빌드 (전체 sln을 직접 빌드하지 마십시오, 위 참조)
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# 플러그인 프로젝트 (빌드 후 산출물 + 같은 이름의 .manifest.json을 호스트 plugins 디렉터리에 넣어야 합니다)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# 명령줄 도구 (플러그인이 아니므로 plugins 디렉터리에 넣지 않습니다)
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela`는 `ForgeMind.Candela.Core`에 의존합니다(빌드 시 프로젝트 참조로 자동 함께 컴파일됨). `tests\ForgeMind.SpkTool`은 `Commercial\ForgeMind.Dsl`을 참조하지만 공개 슬라이스에는 해당 상용 프로젝트가 없으므로 공개 기여의 빌드 대상으로 **사용할 수 없습니다**.

호스트는 `<호스트 디렉터리>\plugins\`에서 플러그인을 로드합니다(환경 변수 `FORGEMIND_PLUGINS_DIR`로 재정의 가능). 플러그인 패키지 = 기본 DLL + 같은 이름의 `.manifest.json` + 종속성입니다(`development-guide.md` §3 참조).

## 4. 코드 규범

- 모든 소스 파일 헤더에 SPDX 라이선스 표기와 저작권 고지를 유지합니다(현재 Apache-2.0).
- 네임스페이스는 모듈 단위로 구성하며(`ForgeMindServer.*` / `ForgeMind.*`), 공개 계약은 `ITool` / `IPlugin` 등 추상 인터페이스를 사용합니다.
- 서버 도구 클래스는 완전한 `Description`과 매개변수 Schema를 제공해야 합니다(이 텍스트는 AI 클라이언트에 그대로 노출됩니다).
- 엔진 어댑터 코드는 해당 엔진의 코딩 규범을 따릅니다(현재 UE 측: 타입 접두사 F / U / T, `TEXT()` 매크로, 게임 스레드 안전 제약).
- 신규 코드는 어떤 상용 모듈도 참조하거나 의존해서는 안 됩니다.

## 5. PR 절차

1. `main`에서 브랜치를 생성하며, 이름은 `feat/<설명>` 또는 `fix/<설명>`을 권장합니다.
2. 커밋 메시지: `<유형>: <한 줄 설명>`.
3. 커밋 전 자체 점검:
   - §3에 따라 개별 빌드하여 모두 통과;
   - 브리지 명령 / 도구 동작 변경 시 `ForgeMindServerTest` 관련 Group 통과(실행 방법은 `development-guide.md` §6 참조);
   - SPK / 스캔 데이터 변경 시 `ForgeMind.PublicTests` 통과;
   - 상용 모듈 참조를 도입하지 않았는지 확인;
   - `docs\zh-CN\`의 해당 문서를 함께 갱신.
4. PR을 올릴 때 다음을 기재합니다: 변경 내용, 테스트 결과 요약, 특정 모듈에 대한 관리자 검토 필요 여부.
5. 관리자 검토 핵심: 오픈소스 경계, API 호환성, 테스트 커버리지.

## 6. 테스트 요구 사항

- 브리지 명령 / 도구 동작 / 어댑터 로직 변경에는 반드시 테스트 케이스를 함께 제공해야 합니다(`tests\ForgeMindServerTest\Task\` 아래에 `*_Tests.cs` 추가).
- 서버 통합 테스트는 UE 에디터 환경이 필요합니다. 순수 데이터 처리(SPK, 스캔) 테스트는 `tests\ForgeMind.PublicTests\`에 두며 엔진 의존성이 없습니다.
- 케이스는 기본 순서에서 안정적으로 통과해야 합니다(fail-fast, 첫 실패 시 중단).

## 7. 문서 기여

- 중국어 문서는 `docs\zh-CN\`에 있습니다. 내용은 소스 사실과 일치해야 하며, 불확실한 사항은 「확인 필요」로 표기합니다.
- 대외 도구 목록을 수정할 때는 `tools-reference.md`도 함께 갱신합니다.
- 상용 기능(DSL 문법, 라이선스 메커니즘)은 문서에서 개요만 다루고 내부 세부 사항은 펼치지 않습니다.

## 8. 행동 강령

- 기존 설계 결정(브리지 프로토콜, 도구 계약, SPK 형식)을 존중하고, 중대한 변경은 먼저 논의를 시작합니다.
- 대외적으로 경쟁 제품을 폄하하지 않으며, 홍보성 내용은 `promo.md`의 대외 규율을 따릅니다.

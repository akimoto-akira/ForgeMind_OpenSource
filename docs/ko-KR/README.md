# ForgeMind 한국어 문서

ForgeMind — MCP를 인터페이스로 삼는 게임 엔진 제어 플랫폼입니다. MCP 프로토콜을 통해 Unreal Engine의 프로젝트 관리, 에셋 읽기, 실행/빌드/에디터 조작 등의 기능을 AI 클라이언트에 개방합니다. 현재 구현은 UE(5.0–5.8)이며, 플랫폼 설계는 다른 엔진으로도 확장 가능합니다.

> 이 문서는 **공개 오픈소스 슬라이스**를 대상으로 합니다: `OpenSource\`(호스트 및 플러그인), `UEProject\`(예제 프로젝트), `tests\`(테스트). 상용 기능(DSL 에셋 생성, 상용 라이선스 구현)은 개요만 다루며 OpenSource 배포물에는 포함되지 않습니다. OpenSource는 필요한 라이선스 추상화와 공개 구현을 유지합니다.

## 문서 색인

| 문서 | 내용 |
|---|---|
| [빠른 시작](getting-started.md) | 환경 요구 사항, 빌드, 실행, 첫 사용 |
| [아키텍처](architecture.md) | 호스트 / 플러그인 / 브리지 프로토콜 / 스캔과 SPK |
| [API 레퍼런스](api-reference.md) | MCP 프로토콜, 브리지 프로토콜, 도구 계약 |
| [도구 레퍼런스](tools-reference.md) | 모든 MCP 도구와 매개변수 |
| [개발 가이드](development-guide.md) | 빌드, 디버깅, 도구 / 어댑터 추가, 테스트 |
| [기여 가이드](contributing.md) | 오픈소스 경계, PR 절차, 테스트 요구 사항 |
| [문제 해결](troubleshooting.md) | 자주 발생하는 문제와 해결 방법 |
| [로드맵](roadmap.md) | 계획 방향 |
| [대외 홍보](promo.md) | 프로젝트 소개와 대외 규율 |
| [보안](security.md) | 보안 설계와 모범 사례 |

## 오픈소스 범위 개요

```
OpenSource\
  ForgeMindServer               MCP 호스트 (내장 4개 도구 + 플러그인 로딩 + TCP 브리지)
  ForgeMind.OfflineEngineKit    엔진/프로젝트/실행/빌드/에디터 도구 (플러그인)
  ForgeMind.Assets              .uasset 오프라인 읽기 (플러그인)
  ForgeMind.Knowledge           지식 검색 (플러그인)
  ForgeMind.Candela             Candela 로컬 번역 모델 진입점 (플러그인, CPU 전용)
  ForgeMind.Candela.Core        Candela 공용 코어 (BPE 토크나이저, 코퍼스 저장소, 모델 패키지 형식, CPU 기능 탐지)
  ForgeMind.Scan.Abstractions   스캔 데이터와 Provider 추상화
  ForgeMind.Scan                SPK 읽기와 패키징
  ForgeMind.Scan.Unreal         Unreal Engine 스캔 구현
  ForgeMind.EngineScanner       독립 스캔 CLI, .spk 직접 출력
  ForgeMind.Speedy              SPK 하위 인프라
UEProject\ForgeMind_5_0         예제 UE 프로젝트 (5.0–5.8)
tests\                          공용 단위 테스트 + 서버 통합 테스트
```

## 라이선스

OpenSource 배포 내용은 Apache-2.0을 채택합니다. Commercial 모듈은 OpenSource 배포물에 포함되지 않으며 별도의 상용 라이선스로 허가됩니다.

# ForgeMind 보안

이 문서는 공개 슬라이스의 보안 설계와 사용 권장 사항을 설명합니다.

## 1. 로컬 통신 경계

- **HTTP 모드는 루프백만 수신**: `McpHttpServer`는 `http://127.0.0.1:{port}/`(기본 `8765`, `--port` / `FORGEMIND_PORT`로 재정의 가능)를 고정 등록하며, 엔드포인트는 `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp`(SSE), `POST /messages`뿐입니다. **이 채널에는 token / API Key 검증이 전혀 없으며**, 경계는 전적으로 「루프백에만 바인딩」에 의존합니다. 리버스 프록시나 포트 포워딩으로 외부에 노출되는 순간 로컬 엔진 제어권을 공개하는 것과 같습니다.
- **브리지는 로컬 TCP**: 호스트의 `ForgeMindServerBridgeServer`는 `127.0.0.1`에만 바인딩하고, 포트는 시스템이 동적으로 할당하며(상수가 아님), 탐색 정보를 `%USERPROFILE%\.forgemind\bridge.json`에 기록하면 엔진 어댑터가 이를 읽어 핸드셰이크합니다.
- **브리지 접근 자격 증명**: `bridge.json`의 `token`은 첫 프레임 핸드셰이크에 사용되고, `reserve2`는 요청 token 20개의 암호화된 집합입니다(요청 시 `rt` 필드로 전달하며 풀에 없으면 거부). `reserve1`/`reserve2`는 AES-128-CBC/PKCS7로 암호화되고 키는 머신 코드 SHA-256의 앞 16바이트에서 파생되며, **같은 파일의 평문 `reserve3` 필드에 기록됩니다**. 따라서 이 파일은 기밀로 간주할 수 없고, 삭제해도 어떤 상태도 초기화되지 않습니다(같은 머신에서는 키를 다시 파생해 `reserve1`에 기록된 최초 시작 시간을 해독할 수 있습니다).
- **브리지는 단일 호스트 독점**: 호스트는 브리지를 시작하기 전에 `bridge.json`의 `pid`를 확인하고, 살아 있는 호스트가 이미 있으면 경고만 남기고 브리지 시작을 건너뜁니다(`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`). 이는 두 호스트가 같은 어댑터 연결을 쟁탈하는 것을 막기 위함입니다.
- **프레임과 세션 상한**: 브리지 프레임 상한 `MaxFrameBytes` = 16MB이며 초과분은 즉시 거부됩니다. 세션은 90초 동안 활동이 없으면 폐기됩니다(`[Bridge] Dropping silent session`). 프레임 내용 자체는 **암호화되지 않고** 길이 접두사 + JSON만 사용합니다.
- 서버 포트를 공용 인터넷에 노출하지 마십시오. 원격 사용이 필요하면 신뢰할 수 있는 네트워크에 두고 안전한 채널(예: SSH 터널)로 전달하십시오.

## 2. 플러그인 무결성

- 호스트의 `PluginLoader`는 각 DLL을 로드할 때 `PluginIntegrityVerifier.Verify(manifest, dllBytes)`를 호출하며 결과는 네 가지 상태로 나뉩니다:

| 상태 | 발생 조건 | 호스트 동작 |
|---|---|---|
| `Trusted` | manifest가 있고, `PayloadHash`가 DLL의 SHA-256과 일치하며, `Signature`가 어떤 신뢰 공개 키로 검증됨 | 로드, 로그 `integrity verified (Trusted)` |
| `Development` | manifest가 없거나 manifest에 `Signature`가 선언되지 않음 | 로드(개방 신뢰, 로그만 기록) |
| `IntegrityMismatch` | `PayloadHash`가 DLL 실제 내용과 불일치 | **로드 거부**: `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | `Signature`가 선언되었으나 어떤 신뢰 공개 키로도 검증되지 않음 | **로드 거부**: `signature could not be verified by any trusted public key` |

- 신뢰 공개 키는 호스트 실행 파일 옆의 `plugin-signing-trusted.keys`에서 가져오며(한 줄에 Base64 DER RSA 공개 키 하나, `#` 주석과 빈 줄은 무시), 이 파일은 저장소에 포함되지 않고 정식 배포 절차로 투입됩니다. **파일이 없거나 비어 있으면 목록이 비어 모든 플러그인이 `Development` 분기로 떨어져 서명 검증이 사실상 건너뛰어집니다.** 이는 커뮤니티/자체 빌드 배포의 정상적인 형태이지만, "서명 검증 통과"를 기본 전제로 삼을 수는 없다는 뜻입니다.
- 서명 데이터는 해시만 포함하지 않습니다. `BuildSignPayload`는 manifest의 신원 필드(ModuleId / PublisherId / Version / Capabilities / 호환성 구간)와 `PayloadHash`를 규범 문자열로 결합한 뒤 서명하므로, 이 필드들은 개별적으로 변조될 수 없습니다(알고리즘은 RSA PKCS#1 v1.5 + SHA-256).
- 플러그인 배포 형태: `plugins\` 루트의 느슨한 DLL(수동 복사)과 `plugins\<패키지명>\` 하위 디렉터리 패키지(기본 DLL + 같은 이름의 `.manifest.json` + 종속성, 테스트 호스트 staging으로 생성) 모두 로드됩니다. `PluginLoader`는 한 번에 한 디렉터리의 최상위만 스캔하고, `EnsurePluginsLoaded()`가 각 패키지 디렉터리를 순회합니다. `FORGEMIND_PLUGINS_DIR`로 루트 디렉터리를 재정의할 수 있습니다. manifest 파싱 실패, 타입 로드 실패, 종속성 누락은 해당 패키지만 건너뛰며(`[Plugins]` 접두사 로그) 호스트를 중단시키지 않습니다.
- 플러그인이 주입한 도구는 **호스트와 같은 프로세스**에서 실행되므로 플러그인 코드는 호스트 코드와 동등한 권한을 가집니다. 신뢰할 수 있는 출처의 플러그인(공개 슬라이스에서 빌드했거나 공식 배포된 것)만 설치하십시오.

## 3. 라이선스 모델

**공개 가능한 보안 메커니즘**:
- `IAuthorizationService`: 호스트 라이선스 진입점 추상화이며 기본 구현은 `OpenAuthorizationService`입니다(커뮤니티 기능으로, **어떤 capability에 대해서도 곧바로 허용을 반환**하고, license 파일을 분석하지 않으며, 체험 라이선스를 생성하지 않습니다). 진입점은 `ForgeMindServerHost.Authorization`으로 노출되며, 호스트가 "어떤 기능을 허용할지" 판단하는 유일한 위치입니다.
- 신뢰된 ServiceOverride: 플러그인은 manifest의 `serviceOverrides`에서 추상 타입별로 호스트 서비스를 교체할 수 있고, 호스트 자체는 「상용」 개념을 인지하지 않고 타입으로만 교체합니다. `PluginLoader`는 적용 후 `OnLoad`가 실패하면 이미 적용된 교체를 롤백합니다.
- **보안에 민감한 서비스 교체에는 두 가지 조건이 동시에 필요**: `IAuthorizationService` 교체는 ① manifest의 `ModuleId`가 `SecurityOverrideAllowlist`에 포함(현재 `ForgeMind.Authorization.Commercial`만)되고 ② 무결성 상태가 `Trusted`(서명이 신뢰 공개 키로 검증됨)여야 합니다. ModuleId만 위조한 미서명 플러그인은 거부됩니다(로그 `ServiceOverride denied`).
- 플러그인 신원 검증과 manifest 검증: §2 참조(`PluginIntegrityVerifier` / `PluginSigningKeys`).
- 브리지 연결 인증: 어댑터는 `bridge.json`으로 로컬 탐색과 첫 프레임 `token` 핸드셰이크를 완료하고, 이후 요청에 `rt` 요청 token을 포함합니다(§1 참조).

**상용 라이선스**: Core는 `IAuthorizationService` 추상화와 신뢰된 ServiceOverride 확장 메커니즘을 제공합니다. 상용 라이선스 구현은 클로즈드 소스 플러그인에 속하며, 구체적인 라이선스 프로토콜, 발급, 검증과 바인딩 로직은 공개 슬라이스에 포함되지 않습니다.

## 4. 도구 권한

- **오픈소스 슬라이스에는 도구 수준 권한 게이트가 없습니다**: 각 플러그인의 `ServerPermissionChecker.RequirePermission`은 일괄적으로 `null`(즉 "차단하지 않음")을 반환하며, 도구의 허용 여부는 실제로 `ITool` 자체 구현이 결정합니다. 매개변수를 검증하는지, 경로를 제한하는지, 엔진 연결을 요구하는지 등입니다.
- 종단 간 격리 수단은 세 가지뿐입니다: 루프백 바인딩(§1), 플러그인 무결성(§2), `IAuthorizationService`(§3, 오픈소스 기본값은 허용). 따라서 **MCP 클라이언트에 요청을 보낼 수 있는 프로세스는 사실상 로컬 엔진을 구동할 수 있습니다**.
- 도구 예외는 MCP 계층에서 포착됩니다. HTTP 엔드포인트는 일괄적으로 `500 Internal server error`(일반 텍스트, 스택 없음)를 반환하고 상세 내용은 로그에 기록됩니다(`[MCP]` / `[Bridge]` / `[Plugins]` 접두사). 도구 자체의 실패는 `ToolResult`를 통해 구조화된 오류로 반환됩니다.

## 5. 사용 권장 사항

- 신뢰할 수 있는 클라이언트에만 MCP 포트를 개방하십시오. HTTP 채널에는 인증이 없고 클라이언트는 엔진 조작 능력을 가지므로 로컬 관리 권한과 같습니다.
- `bridge.json`에는 `token`, 요청 token 집합과 **평문 AES 키**(`reserve3`)가 들어 있으므로 로컬 자격 증명으로 간주해야 합니다. 공유 머신에서 신뢰할 수 없는 프로세스에 노출하지 말고, 다른 머신으로 복사해 사용하지도 마십시오(키가 로컬 머신 코드에서 파생되므로 머신이 바뀌면 무효가 됩니다).
- 여러 사용자가 같은 Windows 머신을 공유할 때는 `%USERPROFILE%\.forgemind\`의 접근 권한에 유의하고, 어떤 프로세스든 그 안의 탐색 파일을 읽을 수 있음을 염두에 두십시오.
- 정식 배포 시에는 `plugin-signing-trusted.keys`로 신뢰 공개 키를 투입하십시오. 그렇지 않으면 서명 검증이 사실상 꺼진 상태입니다. 자체 빌드 환경에서는 반드시 직접 확인한 플러그인만 배치하십시오.
- 플러그인, 호스트와 예제 프로젝트를 최신으로 유지하여 보안 수정을 적시에 반영하십시오.
- 보안 문제를 발견하면 배포자 채널을 통해 보고하고, 미수정 취약점의 세부 사항을 공개적으로 공개하지 마십시오.

# ForgeMind DSL(도메인 특정 언어)

> 본 문서는 ForgeMind DSL이 무엇이고 어떻게 동작하며 전체 시스템에서 어떤 역할을 하는지 설명합니다. ForgeMind DSL을 이해하거나 사용하려는 개발자를 대상으로 합니다.

---

## 1. DSL이란 무엇인가

**DSL(Domain-Specific Language, 도메인 특정 언어)** 은 ForgeMind에서 AI가 게임 엔진 에셋을 일괄 생성/수정하는 **선언적 코드 채널**입니다.

AI가 C# 문법 스타일과 유사한 읽기 쉬운 텍스트로 생성하거나 수정할 엔진 에셋(블루프린트, 머티리얼, 비헤이비어 트리 등)을 기술하면, 번역기가 이를 구조화된 중간 표현(IR, Intermediate Representation)으로 변환한 뒤 엔진 에디터로 전송해 적용합니다.

### 1.1 핵심 모델

ForgeMind DSL의 핵심은 다음 파이프라인을 이해하는 것입니다.

```
AI
  ↓  DSL 문자열 출력
DSL
  ↓  번역기 번역
IR(중간 표현)
  ↓  Bridge 전송
Companion(엔진 어댑터)
  ↓  적용
Engine Asset(엔진 에셋)
```

이 파이프라인은 두 단계로 나뉩니다.

- **번역기**(MCP 서버 측): DSL 텍스트가 파서에 의해 IR JSON으로 번역됩니다. 번역기는 문법 분석만 수행하며, 컴파일하지 않고, 외부 참조를 해석하지 않으며, 디스크에 접근하지 않습니다. 번역 오류가 하나라도 있으면 전체 배치가 중단되고 IR은 엔진으로 전송되지 않습니다.
- **적용기**(엔진 측): Companion이 IR JSON을 받아 에셋별로 생성/갱신/삭제 작업을 적용합니다. 특정 에셋의 실패는 같은 배치의 다른 에셋에 영향을 주지 않습니다.

### 1.2 DSL과 MCP Action의 관계

ForgeMind의 AI 제어 능력은 두 종류의 도구에서 나옵니다.

| 차원 | MCP Action | DSL |
|------|-----------|-----|
| 단위 | 단일 엔티티 정밀 제어 | 일괄 선언적 생성/수정 |
| 예시 | 변수 하나 추가, 선 하나 연결 | 텍스트 한 단락으로 블루프린트 에셋 전체 생성 |
| 채널 | Bridge를 통해 엔진으로 직접 전송 | 먼저 IR로 번역한 뒤 Bridge를 통해 전송 |
| 용도 | 세부 조정 | 전체 아키텍처 구축 |

둘은 **상호 보완** 관계입니다 — DSL은 "무에서 유"의 일괄 구축을, Action은 "있는 것을 더 낫게" 정밀 조정을 담당합니다.

---

## 2. 시스템에서 DSL의 위치

```
┌──────────────┐   MCP   ┌──────────────────────────┐
│ AI 클라이언트│ ◄─────► │ ForgeMindServer(호스트)  │
└──────────────┘         │   • DSL 문자열 수신      │
                         │   • 번역기 호출로 IR 산출│
                         │   • Bridge로 IR 전송     │
                         └──────────┬───────────────┘
                                    │ 로컬 TCP 브리지
                         ┌──────────▼───────────────┐
                         │ Companion(엔진 어댑터)   │
                         │   • IR 수신              │
                         │   • 에셋별 적용          │
                         │   • 컴파일 / 저장        │
                         └──────────────────────────┘
```

ForgeMind에서 DSL의 위치:
- AI가 DSL 선언 텍스트를 출력
- MCP `dsl` 도구가 텍스트를 받아 번역기를 호출해 IR JSON을 산출
- IR JSON이 TCP Bridge를 통해 실행 중인 엔진 에디터로 전송
- Companion(엔진 어댑터)이 에디터에서 적용해 에셋 생성을 완료

---

## 3. DSL 기본 문법 스타일

DSL은 C#의 문법 형태를 빌려오지만 **C# 컴파일러를 거치지 않습니다**. C#의 작성 관습을 모방하되, 컴파일러 내부의 의미 분석(타입 검사, 오버로드 해석 등)은 번역기가 직접 담당합니다.

### 3.1 선언 블록 구조

각 DSL 선언 블록은 `[Attribute]`를 가진 최상위 클래스(또는 struct/enum) 선언입니다.

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 변수, 컴포넌트, 함수 등의 멤버 선언
}
```

### 3.2 Create / Update / Delete 모드

모든 도메인은 세 가지 작업 모드를 공통으로 지원합니다.

| Mode 값 | 의미 | 페이로드 |
|---------|------|------|
| `Create` | 새 에셋 생성 | `definition`(전체 에셋 정의) |
| `Update` | 기존 에셋 수정 | `patches`(멤버 수준 목표 상태 배열) |
| `Delete` | 에셋 전체 삭제 | 빈 `patches` |

**Create 예시:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Update 예시:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // 에셋에 없음 → 추가
    [Variable(Category = "Stats")]
    float Health = 90f;                    // 에셋에 이미 있음 → 교체
    [Delete]                              // 삭제 표시
    float LegacyVariable;                  // → 기존 멤버 삭제
}
```

Delete의 실제 작업 유형(add / replace / delete)은 멤버가 대상 에셋에 존재하는지, 그리고 `[Delete]`가 표시되었는지에 따라 **Companion**이 추론하며, DSL 선언이 결정하지 않습니다.

**Delete 예시:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 다른 에셋 참조 — using 별칭

DSL은 using 별칭 문법을 지원해 에셋 간 참조를 단순화합니다.

```csharp
// 파일 수준 using(모든 블록에 적용)
using WoodTex = "/Game/Textures/T_Wood.uasset";

// 블록 내 using(해당 블록에서만 유효)
[Blueprint(Path = "/Game/Chest/BP_GoldenChest", Mode = Create)]
public class BP_GoldenChest
{
    using GoldMat = "/Game/Materials/M_Gold.uasset";
    [Variable] MaterialInstance Mat = MaterialInstance(GoldMat);
}
```

이는 DSL의 문법 관례입니다 — `using`으로 식별자를 에셋 경로 문자열에 매핑해 선언에서 편하게 참조할 수 있습니다.

### 3.4 블록 간 타입 참조

명시적 using 외에도 DSL은 암묵적 블록 간 타입 참조를 지원합니다.

어떤 최상위 선언이 `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`라면, 이후 블록에서 `BP_Hunter` 식별자를 그대로 사용할 수 있으며 자동으로 에셋 경로 `"/Game/AI/BP_Hunter"`로 해석됩니다.

### 3.5 주석

DSL은 C# 스타일 주석을 지원합니다.
- `//` 한 줄 주석
- `/* */` 블록 주석

주석은 IR 출력을 만들지 않습니다.

---

## 4. IR(중간 표현)

IR은 번역기와 Companion 사이의 중간 산출물로, JSON 형식의 구조화된 에셋 서술입니다. DSL과 엔진 사이의 "다리 언어"입니다.

### 4.1 Batch IR과 단일 에셋 IR

**Batch IR**(다중 에셋 일괄):
```json
{
  "version": "5.6",
  "batch": true,
  "assets": [
    { "assetType": "blueprint", "path": "/Game/BP_A", "mode": "create", ... },
    { "assetType": "material",  "path": "/Game/M_Wood", "mode": "create", ... }
  ]
}
```

**단일 에셋 IR**:
```json
{
  "version": "5.6",
  "assetType": "blueprint",
  "path": "/Game/Blueprints/BP_Chest",
  "mode": "create",
  "compile": true,
  "save": false,
  "definition": { ... }
}
```

### 4.2 단일 에셋 IR 필드 설명

| 필드 | 타입 | 설명 |
|------|------|------|
| `version` | string | 엔진 버전(예: `"5.6"`), 엔진 주 버전과 정확히 일치해야 함 |
| `assetType` | string | 도메인 타입(블록의 Attribute가 결정) |
| `path` | string | 에셋 경로(필수) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | 적용 후 컴파일 여부(기본 true) |
| `save` | bool | 적용 후 디스크 저장 여부 |
| `patches` | array | update 모드에서 필수(멤버 수준 목표 상태, op 필드 없음) |
| `definition` | object | create 모드에서 필수(에셋 전체 정의) |

> **모드와 페이로드의 강한 제약**: `mode=create`는 반드시 `definition`을 포함해야 하고 `patches`가 나타나서는 안 됩니다. `mode=update`는 반드시 `patches`를 포함해야 하고 `definition`이 나타나서는 안 됩니다. `mode=delete`는 빈 `patches`를 포함합니다. 일치하지 않으면 잘못된 페이로드입니다.

### 4.3 양방향 대칭성

ForgeMind의 IR은 "쓰기 방향"(`apply_asset_ir`)과 "읽기 방향"(`get_asset_ir`)이 **동일한 payload 구조**를 사용합니다.

| 방향 | 명령 | `mode` 값 |
|------|------|----------|
| 쓰기 | `apply_asset_ir` | `create` / `update` / `delete` |
| 읽기 | `get_asset_ir` | `read` |

덕분에 AI는 "읽기 → mode 수정 → 쓰기"를 같은 IR에서 수행할 수 있으며 schema 변환이 필요 없습니다.

---

## 5. 도메인 인식과 라우팅

### 5.1 Attribute가 도메인을 결정

DSL 문자열의 각 선언 블록은 자신이 가진 `[Attribute]` 표시로 에셋 타입을 자동 결정합니다.

```csharp
[Blueprint(Path = "...")]          // → 블루프린트 번역기 → assetType = "blueprint"
[Material(Path = "...")]           // → 머티리얼 번역기 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 비헤이비어 트리 번역기 → assetType = "behavior_tree"
```

**Attribute → assetType 매핑 표**(`OpenSource\ForgeMindServer\DSL\ParserFactory.cs`의 `DomainMap`과 1:1 대응, 총 28개, 표 순서는 소스 선언 순서로 전용 속성이 앞, 범용 속성이 뒤):

| Attribute | assetType |
|-----------|-----------|
| `[WidgetBlueprint]` | `widget_blueprint` |
| `[AnimBlueprint]` | `anim_blueprint` |
| `[MaterialInstance]` | `material_instance_constant` |
| `[MaterialFunction]` | `material_function` |
| `[BehaviorTree]` | `behavior_tree` |
| `[Blackboard]` | `blackboard` |
| `[InputAction]` | `input_action` |
| `[InputMappingContext]` | `input_mapping_context` |
| `[NiagaraEmitter]` | `niagara_emitter` |
| `[NiagaraSystem]` | `niagara_system` |
| `[MetaSoundSource]` | `meta_sound_source` |
| `[ChaosSolver]` | `chaos_solver_actor` |
| `[GroomBinding]` | `groom_binding_asset` |
| `[Landscape]` | `landscape` |
| `[FoliageType]` | `foliage_type` |
| `[PhysicsAsset]` | `physics_asset` |
| `[PaperFlipbook]` | `paper_flipbook` |
| `[PaperTileMap]` | `paper_tile_map` |
| `[PaperSprite]` | `paper_sprite` |
| `[LevelSequence]` | `level_sequence` |
| `[Enum]` | `user_defined_enum` |
| `[Struct]` | `user_defined_struct` |
| `[Material]` | `material` |
| `[LevelBlueprint]` | `level_blueprint` |
| `[BlueprintFunctionLibrary]` | `blueprint_function_library` |
| `[MacroLibrary]` | `blueprint_macro_library` |
| `[BlueprintInterface]` | `blueprint_interface` |
| `[Blueprint]` | `blueprint` |

> 위 표는 호스트 측 **도메인 인식**의 근거이며 `assetType`을 결정합니다. 특정 도메인에 실제로 사용할 번역기가 있는지는 해당 `ITranslator`가 등록되었는지에 달려 있습니다(§9 참조). `material_instance_constant`는 `[MaterialInstance]`가 선언하며 `[Material]`에서 추론되지 않습니다.

### 5.2 라우팅 규칙

- 파서는 각 선언 블록에서 **선언 헤더 텍스트**만(블록 시작부터 따옴표 밖의 첫 `{` 또는 `;`까지) 취해 도메인 이름을 매칭하므로, 멤버 수준 Attribute는 도메인 인식에 참여하지 않습니다.
- 매칭은 token 수준의 정확 매칭입니다(정규식 `\[([A-Za-z_][A-Za-z0-9_]*)`로 속성 이름을 잡은 뒤 매핑 표에서 Ordinal 정확 조회). 부분 문자열 매칭은 하지 않습니다.
- 한 블록에 여러 Attribute가 있으면 **소스에 적힌 순서대로 매핑 표에 처음 적중하는 속성**을 취합니다(매핑 표 순서가 아님):
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - `[Serializable]`, `[Blueprint(Path="...")]`, `[WidgetBlueprint]`처럼 `[Blueprint]`를 앞에 쓰면 적중하는 것은 `blueprint`입니다 — 전용 속성은 반드시 범용 속성보다 앞에 써야 합니다.
- **인식되지 않은 Attribute는 조용히 폴백하지 않습니다**: 블록 내 어떤 속성도 매핑 표에 적중하지 않으면 `UnrecognizedDomainException`(`FM1001`)을 던져 전체 배치를 중단합니다.

### 5.3 하나의 DSL에서 여러 도메인 혼합

하나의 DSL 문자열에는 **임의 개수, 임의 도메인**의 선언 블록을 담을 수 있습니다.

```csharp
using WoodTex = "/Game/Textures/T_Wood.uasset";

// ── 블록 1: 블루프린트 도메인 ──
[Blueprint(Path = "/Game/AI/BP_Hunter", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Hunter
{
    [Variable(Category = "Stats")]
    float Health = 100f;
}

// ── 블록 2: 비헤이비어 트리 도메인 ──
[BehaviorTree(Path = "/Game/AI/BT_Hunter", Mode = Create)]
public class BT_Hunter { }

// ── 블록 3: 머티리얼 도메인 ──
[Material(Path = "/Game/Materials/M_Wood", Mode = Create)]
public function M_Wood
{
    BaseColor = Texture2D(WoodTex);
    Roughness = 0.7f;
}
```

같은 DSL 안의 모든 선언 블록은 각각 독립적으로 번역되고 각각 IR을 산출하며, 하나의 Batch IR로 조립되어 Bridge를 통해 엔진으로 함께 전송됩니다.

---

## 6. Bridge와 Companion

### 6.1 Bridge 전송

IR은 로컬 TCP 브리지를 통해 엔진 에디터로 전송됩니다.
- 브리지 계층이 IR을 엔진 측까지 안정적으로 전달합니다.
- Bridge는 ForgeMind의 로컬 프로세스 간 통신 기반 시설로, 호스트 측이 브리지 서버를, 엔진 어댑터 측이 브리지 클라이언트를 유지합니다.

### 6.2 Companion의 역할

Companion은 엔진 내부의 어댑터 플러그인(예: ForgeMindForUE)입니다. 그 역할은 다음과 같습니다.

1. **IR JSON 수신** → `assetType`에 따라 엔진 도메인 핸들러로 분배
2. **Create**: `definition`에 따라 에셋 전체 구축 → 에셋 레지스트리에 등록 → 선택적 컴파일 → 선택적 디스크 저장
3. **Update**: `patches`에 따라 멤버 수준 수정 적용(add / replace / delete는 Companion이 추론)
4. **Delete**: 에셋 패키지 언로드 → 에셋 레지스트리에서 제거 → 디스크 파일 삭제
5. **결과 보고**: 에셋별로 success / error 반환, 쓰기 방향은 `patchResults[].actualOp` 반환

> 특정 에셋의 실패는 같은 배치의 다른 에셋에 영향을 주지 않습니다(트랜잭션 롤백 없음). 이는 ForgeMind의 명시적 설계 선택입니다 — 에디터 에셋의 상태 공간이 크고 트랜잭션 비용이 높아, 부분 성공이 전체 포기보다 낫습니다.

---

## 7. 진단과 오류 처리

DSL의 오류 처리는 두 단계로 나뉩니다.

| 단계 | 오류 유형 | 처리 방식 |
|------|----------|----------|
| 번역기(MCP 측) | 문법 오류, 인식되지 않은 Attribute, 필수 매개변수 누락 등 | Error가 하나라도 있으면 전체 배치 중단, IR은 Bridge로 전송되지 않음 |
| 적용기(Companion 측) | 에셋 미존재, 타입 불일치, 컴파일 실패 등 | 개별 에셋만 실패, 같은 배치의 다른 에셋에는 영향 없음 |

번역기의 경고(Warn)는 전체 배치에 영향을 주지 않지만, 응답 텍스트에 첨부되어 AI에 반환됩니다.

### 7.1 번역기 진단 코드

번역기 진단 코드는 `FM1xxx`(프레임워크 / 배치 조립 계층)와 `FM11xx`(멤버 및 호출 검증 계층)로 나뉩니다. 레벨이 **Error**이면 전체 배치가 중단되고 IR은 Bridge로 전송되지 않으며, **Warning**은 기록만 하고 중단하지 않습니다(`OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs` 참조).

| 오류 코드 | 레벨 | 의미 | 발생 위치 |
|--------|------|------|----------|
| `FM1000` | Error | DSL 코드가 비어 있음 | `BatchIRAssembler` |
| `FM1001` | Error | 인식되지 않은 도메인: 블록 내 속성이 모두 `DomainMap`에 없거나 블록에 도메인 속성이 없음 | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | 도메인 번역 실패(번역기가 예외를 던질 때의 일반 폴백 코드) | `BatchIRAssembler` / 각 도메인 번역기 |
| `FM1003` | Warning | 블록에 도메인 표시가 없는 멤버가 있음(예: AnimBlueprint 블록에 `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]` 누락), 해당 멤버는 건너뜀 | 각 도메인 번역기 |
| `FM1004` | Error | 잘못된 Mode 값, 또는 불리언 리터럴 위치에 `true` / `false`가 아닌 내용 | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | 필수 매개변수 누락: `Mode`(`Create` / `Update` / `Delete`) 또는 `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | DSL에 최상위 선언 블록(class / struct / enum)이 하나도 없음 | `BatchIRAssembler` |
| `FM1007` | Error | 블록이 산출한 IR이 유효한 JSON이 아니거나, 최상위가 JSON 객체가 아님 | `BatchIRAssembler` |
| `FM1101` | Warning | 번역기가 알 수 없거나 지원되지 않는 멤버 또는 문법을 만나 해당 멤버를 건너뛰고 계속 진행 | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | 호출한 함수가 스캔 인덱스에 없거나, 선언은 있으나 호출 지점과 매칭되는 오버로드가 없음 | `DslValidator` |
| `FM1103` | Error | 위치 인수의 개수가 함수 매개변수 개수를 초과 | `DslValidator` |
| `FM1104` | Error | 이름 있는 인수가 함수 매개변수에 존재하지 않음 | `DslValidator` |

> 위 표는 `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` 및 `Commercial\ForgeMind.Dsl\`(`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`)를 근거로 정리한 것입니다. `FM11xx` 구간은 상용 플러그인 내부의 멤버 검증 구현입니다.

### 7.2 주요 에셋 수준 오류 코드(적용기)

| 오류 코드 | 의미 |
|--------|------|
| `ASSET_NOT_FOUND` | 에셋 경로가 존재하지 않음(update / delete 상황) |
| `ASSET_ALREADY_EXISTS` | 경로가 이미 존재함(create 상황, 기본적으로 덮어쓰지 않음) |
| `ASSET_TYPE_MISMATCH` | 타입 불일치 |
| `ASSET_LOCKED` | 에셋이 에디터에서 잠겨 있음 |

---

## 8. DSL 도메인 확장

### 8.1 도메인의 구성

완전한 DSL 도메인은 다음으로 구성됩니다.

1. **Attribute 표시** — `[Blueprint]`, `[Material]` 등, 라우팅 인식에 사용
2. **도메인 번역기 구현** — 해당 도메인의 DSL 선언을 IR JSON으로 번역
3. **DSL 문법 문서** — 해당 도메인의 선언 규칙과 Attribute 매개변수 정의
4. **IR schema 규약** — 해당 도메인의 `definition` / `patches` JSON 구조 정의
5. **Companion 도메인 핸들러** — 엔진 측 대응 구현으로 IR에 따라 에디터에서 에셋 적용

### 8.2 새 도메인 추가 기본 단계

1. 도메인의 루트 Attribute 이름 정의(예: `[NewDomain]`)
2. 도메인 번역기 구현(번역기 기반 클래스 상속, 문법 트리 방문 메서드 override로 도메인 의미 추출, IR JSON 산출)
3. 프레임워크에 등록해 파서가 `assetType`으로 해당 번역기를 찾을 수 있게 함
4. DSL 문법 문서와 IR schema 규약 작성
5. 엔진 Companion 측에 대응 도메인 핸들러 구현

새 도메인 추가에는 **호스트 코드 수정이 필요하지 않습니다** — 프레임워크가 등록 메커니즘으로 새 도메인 번역기를 발견합니다.

### 8.3 번역기 구현 원칙

번역기는 다음 행동 계약을 따르며, DSL 도메인 확장 시에도 이를 지켜야 합니다.

- **순수 함수**: 번역기의 입력은 DSL 문자열, 출력은 IR JSON이며 부작용도 상태 잔존도 없습니다. 같은 DSL은 항상 같은 IR을 산출합니다.
- **문법 분석만 수행**: 번역기는 C# 컴파일을 실행하지 않고, 디스크에 접근하지 않으며, 외부 에셋을 해석하지 않고, DSL의 문법 형태만 IR로 번역합니다. 의미 검증은 엔진 측이 담당합니다.
- **오류 복구**: DSL의 비표준 작성(예: 문자열을 using 별칭에 할당)을 허용하며, 그 때문에 번역을 중단하지 않습니다.
- **알 수 없는 문법의 단계적 처리**: 정확히 번역할 수 없는 문법을 만나면 오류가 아니라 경고를 보고하고, 엔진 적용 단계에 처리를 맡깁니다.

---

## 9. 오픈소스와 상용 경계

ForgeMind의 DSL 능력은 두 부분으로 나뉩니다.

### 9.1 OpenSource(공개 코어)

오픈소스 코어는 DSL의 호스트 프레임워크를 제공하며, 코드는 `OpenSource\ForgeMindServer\DSL\`에 있습니다.

- **파싱 프레임워크**: `ParserFactory.cs`(Roslyn 1회 `ParseText` → 최상위 선언 기준 분할 → 헤더 속성으로 `assetType` 인식, `DomainMap` 28개 매핑 포함), `UnrecognizedDomainException.cs`
- **확장 계약과 레지스트리**: `ITranslator.cs` / `TranslatorRegistry.cs`(도메인 번역기 등록과 조회), `IIrConverter.cs` / `IrConverterRegistry.cs`(각 도메인 IR 변환기 등록)
- **진단 채널**: `DiagnosticReporter.cs`(`DiagnosticEntry` / `DiagnosticSeverity`, 진단과 IR은 서로 다른 채널에 속하며 진단은 Bridge 페이로드에 들어가지 않음)
- **멤버 카탈로그**: `Catalog\ParentAssetMemberIndex.cs`(부모 에셋 멤버 인덱스)
- **오픈소스에는 도메인 번역기가 포함되지 않음**: 구체적 도메인(블루프린트, 머티리얼, 비헤이비어 트리 등)의 번역 로직은 오픈소스 코어에 없습니다.

### 9.2 Commercial(상용 확장)

상용 확장 모듈 `Commercial\ForgeMind.Dsl\`은 오픈소스 프레임워크 위에서 다음을 제공합니다.

- **모든 구체 도메인 번역기**: `Translators\`(Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, 그 외 공용 `TranslatorKit.cs`와 `GraphCallLowering.cs`)
- **배치 조립과 기반 클래스**: `BatchIRAssembler.cs`(분할 → 번역 → Batch IR 조립, `FM1000`–`FM1007` 진단 산출), `DomainTranslatorBase.cs`(Path / Mode 해석과 검증 기준선)
- **멤버 / 호출 검증**: `Validation\DslValidator.cs`(`FM1102`–`FM1104`)
- **MCP `dsl` 도구 진입점**: `DslTool.cs` + 플러그인 구성 `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **IR 변환기**: `PluginIrConverter.cs`(도메인 전용 IR 처리), `ParentAssetPrefetcher.cs`(부모 에셋 프리페치)와 연동

> 오픈소스 코어는 프레임워크와 확장 메커니즘을 정의하며, 구체적 도메인 능력(블루프린트, 머티리얼, 비헤이비어 트리 등의 DSL 문법과 번역기)은 상용 확장 모듈이 제공합니다. 오픈소스 사용자는 프레임워크를 기반으로 사용자 정의 도메인 번역기를 등록해 자신의 DSL 능력을 확장할 수 있습니다.

---

## 10. 행동 제약과 설계 원칙

| 태그 | DSL 동작 | 의미 |
|------|----------|------|
| 문법 스타일 | C# 모방 | AI 학습 데이터에 C#이 가장 많아 인지 부담이 낮음 |
| 노드 좌표 | DSL로 표현하지 않음 | "무엇이 있고 어떻게 연결되는지"의 위상 의미에만 집중하며 레이아웃은 엔진이 자동 생성 |
| Path 필수 | 예 | 명명 규칙과 모듈 소속을 AI가 명시적으로 결정 |
| 버전 매칭 | 주 버전 정확 일치 | IR의 `version`은 엔진 주 버전과 일치해야 함 |
| 트랜잭션 전략 | 롤백 없음 | 같은 배치 내 일부 에셋 실패가 다른 에셋에 영향을 주지 않음 |
| 시험 실행 | 없음 | IR은 엔진으로만 전달되며 호출자에게 되돌려지지 않음 |
| 인식되지 않은 Attribute | 전체 배치 중단 | 조용한 폴백은 AI가 모르는 사이 잘못된 타입의 에셋을 만들게 함 |
| Update patch | 목표 상태 표현 | patch는 op 필드를 갖지 않으며, 작업은 멤버 존재 여부에 따라 Companion이 추론 |

---

## 11. 빠른 참조

### DSL 선언 블록 템플릿

```csharp
using SomeAsset = "/Game/Path/SomeAsset.uasset";

[DomainAttr(Path = "/Game/Path/YourAsset", Mode = Create)]
[AdditionalAttribute]
public class YourAsset
{
    using BlockAlias = "/Game/Path/AnotherAsset.uasset";
    [Variable] float YourVariable = 1f;
    [Function(Pure = true)]
    bool YourFunction() => YourVariable > 0;
}
```

### IR 단일 에셋 템플릿

```json
{
  "version": "<major.minor>",
  "assetType": "<snake_case_type>",
  "path": "/Game/Path/Asset",
  "mode": "create",
  "compile": true,
  "save": false,
  "definition": { }
}
```

### 파이프라인 요약

```
AI 클라이언트
  → DSL(하나 이상의 도메인의 선언 블록 텍스트 포함)
  → MCP dsl 도구(번역기)
    → 파서가 Attribute에 따라 도메인 번역기로 라우팅
    → 각 번역기가 IR JSON 산출
  → Batch IR({ version, batch, assets })
  → Bridge(로컬 TCP)
  → Companion(적용기)
    → 에셋별 Create / Update / Delete / Compile / Save
  → Engine Asset
```

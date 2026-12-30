# ForgeMind 개발 로드맵

이 로드맵은 ForgeMind 자산 생성 기능의 개발 진척 상황을 분야와 상태별로 정리한 것입니다. 개발 진행에 따라 계속 갱신됩니다. 데이터 출처: Step 3 소재 스냅샷(2026-12-28 실행).

## 개요

| 상태 | 개수 |
| --- | ---: |
| 완료 | 229 |
| 개발 중 | 1 |
| 계획 중 | 45 |
| 합계 | 275 |

## 분야별

| 분야 | 완료 | 개발 중 | 계획 중 |
| --- | ---: | ---: | ---: |
| 블루프린트 | 73 | 0 | 0 |
| 머티리얼 | 55 | 0 | 1 |
| UMG | 19 | 0 | 0 |
| 캐릭터 모델링 | 0 | 0 | 20 |
| 하드 서피스 모델링 | 24 | 1 | 24 |
| 이미지 제작 | 26 | 0 | 0 |
| 인프라 | 32 | 0 | 0 |

## 블루프린트

### 완료 (73)

- 블루프린트 ArrayOps
- 블루프린트 AsyncLoad
- 블루프린트 Audio
- 블루프린트 Bitmask
- 블루프린트 Camera
- 블루프린트 Cast
- 블루프린트 CharacterMove
- 블루프린트 ClassDefault
- 블루프린트 Collision
- 블루프린트 Component
- 블루프린트 ContainerMapSet
- 블루프린트 Curve
- 블루프린트 DataAsset
- 블루프린트 DataTable
- 블루프린트 Delay
- 블루프린트 DelegateBind
- 블루프린트 Destroy
- 블루프린트 Ease
- 블루프린트 EditableVar
- 블루프린트 EnhancedInput
- 블루프린트 Enum
- 블루프린트 EnumForEach
- 블루프린트 FlowControl
- 블루프린트 Gate
- 블루프린트 Inherit
- 블루프린트 Input
- 블루프린트 Interface
- 블루프린트 LineTrace
- 블루프린트 Math
- 블루프린트 MathExpr
- 블루프린트 NetReplication
- 블루프린트 Operator
- 블루프린트 Particle
- 블루프린트 Physics
- 블루프린트 PredictProjectile
- 블루프린트 Random
- 블루프린트 Reference
- 블루프린트 Rotation
- 블루프린트 Select
- 블루프린트 ShapeTrace
- 블루프린트 SoftRef
- 블루프린트 SpawnActor
- 블루프린트 Spline
- 블루프린트 Struct
- 블루프린트 Subsystem
- 블루프린트 Text
- 블루프린트 Timeline
- 블루프린트 Transform
- 블루프린트 Vector
- 블루프린트 for 루프
- 블루프린트 if 분기
- 블루프린트 while 루프
- 블루프린트 이벤트
- 블루프린트 이벤트 디스패처
- 블루프린트 레벨 스트리밍
- 블루프린트 레벨 블루프린트
- 블루프린트 함수
- 블루프린트 함수 라이브러리
- 블루프린트 동적 머티리얼
- 블루프린트 변수
- 블루프린트 세이브 게임
- 블루프린트 매크로
- 블루프린트 매크로 라이브러리
- 블루프린트 타이머
- 블루프린트 로컬 변수
- 블루프린트 보간
- 블루프린트 오브젝트 생성
- 블루프린트 컨스트럭션 스크립트
- 블루프린트 부모 클래스 호출
- 블루프린트 인스턴스 이벤트 바인딩
- 블루프린트 디버그 드로잉
- 블루프린트 선택 노드
- 블루프린트 RuntimeComponent

## 머티리얼

### 완료 (55)

- 머티리얼 Material ARCamera
- 머티리얼 Material ArcTrigLog
- 머티리얼 Material Arithmetic
- 머티리얼 Material ArithmeticExtra
- 머티리얼 Material Attributes
- 머티리얼 Material CameraEffects
- 머티리얼 Material CollectionPerInstance
- 머티리얼 Material Compare
- 머티리얼 Material ComponentMask
- 머티리얼 Material Constant
- 머티리얼 Material ControlFlowCustom
- 머티리얼 Material CoordinateTransform
- 머티리얼 Material CullFadeLocals
- 머티리얼 Material CustomHlsl
- 머티리얼 Material CustomNormalOutputs
- 머티리얼 Material Decal
- 머티리얼 Material DistanceField
- 머티리얼 Material FontTextureTools
- 머티리얼 Material Function
- 머티리얼 Material Hair
- 머티리얼 Material HairStrata
- 머티리얼 Material If
- 머티리얼 Material Interpolation
- 머티리얼 Material Landscape
- 머티리얼 Material LayersAndChannelMask
- 머티리얼 Material LightVector
- 머티리얼 Material MathFunctions
- 머티리얼 Material MiscMath
- 머티리얼 Material MiscTwo
- 머티리얼 Material Noise
- 머티리얼 Material NormalAndDepth
- 머티리얼 Material ParamsExtra
- 머티리얼 Material ParticleExpressions
- 머티리얼 Material ParticleExtra
- 머티리얼 Material PreSkinnedSources
- 머티리얼 Material ReplaceSwitch
- 머티리얼 Material ReplaceSwitchExtra
- 머티리얼 Material RuntimeVirtualTexture
- 머티리얼 Material ScalarParam
- 머티리얼 Material SceneTextures
- 머티리얼 Material SkyAtmosphere
- 머티리얼 Material SpaceVectorBasics
- 머티리얼 Material SpecialMath
- 머티리얼 Material SpeedTree
- 머티리얼 Material StaticBool
- 머티리얼 Material Switches
- 머티리얼 Material TextureObject
- 머티리얼 Material TextureSampling
- 머티리얼 Material TimeAndScene
- 머티리얼 Material Transform
- 머티리얼 Material VectorOperations
- 머티리얼 Material VectorParameter
- 머티리얼 Material VertexAndInterpolator
- 머티리얼 Material VolumeCloud
- 머티리얼 Material WorldPosition

### 계획 중 (1)

- 머티리얼과 외관 교차 도메인 연결

## UMG

### 완료 (19)

- UMG 패치 타입과 오류 의미론
- UMG Widget 애니메이션
- UMG 이벤트와 델리게이트 바인딩
- UMG 레이어와 생성 클래스
- UMG 스위처, 명명된 슬롯, 블루프린트 간 참조
- UMG 이미지, 테두리, 간격
- UMG 리스트, 트리, 타일 뷰
- UMG 크기, 스케일링, 리테이너
- UMG 버튼, 체크박스, 슬라이더
- UMG 줄바꿈과 스크롤 컨테이너
- UMG 텍스트 위젯
- UMG 특수 위젯군
- UMG 캔버스와 앵커 레이아웃
- UMG 박스 컨테이너
- UMG 복합 장면과 교차 배치
- UMG 그리드와 오버레이 컨테이너
- UMG 애셋 선언과 CRUD
- UMG 진행 표시줄, 숫자 입력, 콤보 박스
- UMG 공통 속성과 가시성

## 캐릭터 모델링

### 계획 중 (20)

- 캐릭터 모델링 턱, 볼, 귀
- 캐릭터 모델링 체형 프로필과 호르몬 분량
- 캐릭터 모델링 양방향 동형성과 결정성
- 캐릭터 모델링 베이스 메시 차이와 판정 계층
- 캐릭터 모델링 두상, 이마, 눈썹, 목
- 캐릭터 모델링 포즈와 표정
- 캐릭터 모델링 매크로 파라미터와 가중치 트리
- 캐릭터 모델링 대칭과 비대칭
- 캐릭터 모델링 치수 역산과 실측
- 캐릭터 모델링 팔과 손
- 캐릭터 모델링 머티리얼 사실감과 분위기
- 캐릭터 모델링 안부
- 캐릭터 모델링 인종 중심과 피부색
- 캐릭터 모델링 흉부와 성별 특징
- 캐릭터 모델링 다리, 무릎, 발
- 캐릭터 모델링 애셋 선언과 CRUD
- 캐릭터 모델링 몸통, 허리, 골반
- 캐릭터 모델링 부속물과 의상
- 캐릭터 모델링 스켈레톤, 가중치, 세분화, 내보내기
- 캐릭터 모델링 코와 입술

## 하드 서피스 모델링

### 완료 (24)

- 하드 서피스 Modeling Array
- 하드 서피스 Modeling Assets
- 하드 서피스 Modeling Bevel
- 하드 서피스 Modeling Boolean
- 하드 서피스 Modeling Combo
- 하드 서피스 Modeling CurveSweep
- 하드 서피스 Modeling Deform
- 하드 서피스 Modeling EditMode
- 하드 서피스 Modeling ExtrudeInset
- 하드 서피스 Modeling IrAb
- 하드 서피스 Modeling LargeProp
- 하드 서피스 Modeling Material
- 하드 서피스 Modeling MeshProcess
- 하드 서피스 Modeling Mirror
- 하드 서피스 Modeling Placement
- 하드 서피스 Modeling PrimitiveBasic
- 하드 서피스 Modeling PrimitiveEngineering
- 하드 서피스 Modeling PrimitiveProfile
- 하드 서피스 Modeling Query
- 하드 서피스 Modeling Scene
- 하드 서피스 Modeling ShellSubdiv
- 하드 서피스 Modeling SpaceConstraint
- 하드 서피스 Modeling Transform
- 하드 서피스 Modeling UVNormals

### 개발 중 (1)

- 하드 서피스 Modeling LargeArchitecture

### 계획 중 (24)

- 하드 서피스 Canonical IR 및 A/B 규약
- 하드 서피스 레벨 배치
- 하드 서피스 프리미티브 · 기본 형상
- 하드 서피스 프리미티브 · 엔지니어링 부품
- 하드 서피스 프리미티브 · 프로파일과 면
- 하드 서피스 UE 편집 모드
- 하드 서피스 UV 및 노멀
- 하드 서피스 베벨 및 에지 선택
- 하드 서피스 트랜스폼
- 하드 서피스 씬과 인스턴스
- 하드 서피스 셸과 세분화
- 하드 서피스 대형 건축 종합
- 하드 서피스 대형 소품 종합
- 하드 서피스 불리언
- 하드 서피스 변형과 두께
- 하드 서피스 돌출과 인셋
- 하드 서피스 커브와 스윕
- 하드 서피스 머티리얼
- 하드 서피스 쿼리
- 하드 서피스 공간 제약
- 하드 서피스 메시 처리와 임포트
- 하드 서피스 에셋 선언과 CRUD
- 하드 서피스 미러
- 하드 서피스 배열

## 이미지 제작

### 완료 (26)

- 이미지 제작 AssetTypes
- 이미지 제작 BarSliderTextures
- 이미지 제작 Blend
- 이미지 제작 CanonicalIr
- 이미지 제작 CanvasOutput
- 이미지 제작 ChannelPack
- 이미지 제작 CombinedPipeline
- 이미지 제작 ContainerInputTextures
- 이미지 제작 ControlStateTextures
- 이미지 제작 DrawEllipse
- 이미지 제작 DrawLine
- 이미지 제작 DrawPolygon
- 이미지 제작 DrawRect
- 이미지 제작 DrawTriangle
- 이미지 제작 EditorMode
- 이미지 제작 FillRect
- 이미지 제작 Gradient
- 이미지 제작 HeightField
- 이미지 제작 HeightToNormal
- 이미지 제작 Map
- 이미지 제작 Noise
- 이미지 제작 PoissonScatter
- 이미지 제작 Source
- 이미지 제작 Text
- 이미지 제작 TextureExport
- 이미지 제작 Voronoi

## 인프라

### 완료 (32)

- 엔진 기초 Engine List
- 기초 조작 ActorSelectionTransform
- 기초 조작 ActorSpawnDestroyDuplicate
- 기초 조작 AssetDuplicateDeleteRename
- 기초 조작 AssetImportExport
- 기초 조작 AssetMetadataReferencers
- 기초 조작 AssetQueryAndLoad
- 기초 조작 AssetSave
- 기초 조작 AutomationDriver
- 기초 조작 AutomationTestEntry
- 기초 조작 ConfigProjectSettings
- 기초 조작 ConsoleExec
- 기초 조작 HotReload
- 기초 조작 LevelCreateLoadSave
- 기초 조작 LiveCoding
- 기초 조작 LogMessageLog
- 기초 조작 Overview
- 기초 조작 PIE NewProcessLauncher
- 기초 조작 PIE ParamsNetMode
- 기초 조작 PIE PauseResumeLateJoin
- 기초 조작 PIE PlayFromHere
- 기초 조작 PIE PlayMenuNetMode
- 기초 조작 PIE PlayMenuPlayerLocation
- 기초 조작 PIE PlayMenuPreview
- 기초 조작 PIE PlayMenuQuickLaunch
- 기초 조작 PIE PlayMenuViewport
- 기초 조작 PIE SIE
- 기초 조작 PIE StartStop
- 기초 조작 PIE WorldLifecycle
- 기초 조작 ScreenshotHighRes
- 기초 조작 SourceControl
- 기초 조작 WorldSettings

> 이 로드맵은 프로젝트 표시 이름만 나열하며, 구체적인 진행 데이터는 최신 소재 수집 스냅샷을 따릅니다.

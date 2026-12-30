# ForgeMind 開発ロードマップ

このロードマップは、ForgeMind の資産生成機能の開発進捗を、分野・ステータス別にまとめたものです。開発の進展に合わせて随時更新されます。データ出典：Step 3 素材スナップショット（2026-12-28 実行）。

## 概要

| ステータス | 件数 |
| --- | ---: |
| 完了 | 229 |
| 開発中 | 1 |
| 計画中 | 45 |
| 合計 | 275 |

## 分野別

| 分野 | 完了 | 開発中 | 計画中 |
| --- | ---: | ---: | ---: |
| ブループリント | 73 | 0 | 0 |
| マテリアル | 55 | 0 | 1 |
| UMG | 19 | 0 | 0 |
| キャラクターモデリング | 0 | 0 | 20 |
| ハードサーフェスモデリング | 24 | 1 | 24 |
| 画像制作 | 26 | 0 | 0 |
| インフラストラクチャ | 32 | 0 | 0 |

## ブループリント

### 完了（73）

- ブループリント ArrayOps
- ブループリント AsyncLoad
- ブループリント Audio
- ブループリント Bitmask
- ブループリント Camera
- ブループリント Cast
- ブループリント CharacterMove
- ブループリント ClassDefault
- ブループリント Collision
- ブループリント Component
- ブループリント ContainerMapSet
- ブループリント Curve
- ブループリント DataAsset
- ブループリント DataTable
- ブループリント Delay
- ブループリント DelegateBind
- ブループリント Destroy
- ブループリント Ease
- ブループリント EditableVar
- ブループリント EnhancedInput
- ブループリント Enum
- ブループリント EnumForEach
- ブループリント FlowControl
- ブループリント Gate
- ブループリント Inherit
- ブループリント Input
- ブループリント Interface
- ブループリント LineTrace
- ブループリント Math
- ブループリント MathExpr
- ブループリント NetReplication
- ブループリント Operator
- ブループリント Particle
- ブループリント Physics
- ブループリント PredictProjectile
- ブループリント Random
- ブループリント Reference
- ブループリント Rotation
- ブループリント Select
- ブループリント ShapeTrace
- ブループリント SoftRef
- ブループリント SpawnActor
- ブループリント Spline
- ブループリント Struct
- ブループリント Subsystem
- ブループリント Text
- ブループリント Timeline
- ブループリント Transform
- ブループリント Vector
- ブループリント for ループ
- ブループリント if 分岐
- ブループリント while ループ
- ブループリント イベント
- ブループリント イベントディスパッチャー
- ブループリント レベルストリーミング
- ブループリント レベルブループリント
- ブループリント 関数
- ブループリント 関数ライブラリ
- ブループリント 動的マテリアル
- ブループリント 変数
- ブループリント セーブゲーム
- ブループリント マクロ
- ブループリント マクロライブラリ
- ブループリント タイマー
- ブループリント ローカル変数
- ブループリント 補間
- ブループリント オブジェクト生成
- ブループリント コンストラクションスクリプト
- ブループリント 親クラス呼び出し
- ブループリント インスタンスイベントのバインド
- ブループリント デバッグ描画
- ブループリント セレクトノード
- ブループリント RuntimeComponent

## マテリアル

### 完了（55）

- マテリアル Material ARCamera
- マテリアル Material ArcTrigLog
- マテリアル Material Arithmetic
- マテリアル Material ArithmeticExtra
- マテリアル Material Attributes
- マテリアル Material CameraEffects
- マテリアル Material CollectionPerInstance
- マテリアル Material Compare
- マテリアル Material ComponentMask
- マテリアル Material Constant
- マテリアル Material ControlFlowCustom
- マテリアル Material CoordinateTransform
- マテリアル Material CullFadeLocals
- マテリアル Material CustomHlsl
- マテリアル Material CustomNormalOutputs
- マテリアル Material Decal
- マテリアル Material DistanceField
- マテリアル Material FontTextureTools
- マテリアル Material Function
- マテリアル Material Hair
- マテリアル Material HairStrata
- マテリアル Material If
- マテリアル Material Interpolation
- マテリアル Material Landscape
- マテリアル Material LayersAndChannelMask
- マテリアル Material LightVector
- マテリアル Material MathFunctions
- マテリアル Material MiscMath
- マテリアル Material MiscTwo
- マテリアル Material Noise
- マテリアル Material NormalAndDepth
- マテリアル Material ParamsExtra
- マテリアル Material ParticleExpressions
- マテリアル Material ParticleExtra
- マテリアル Material PreSkinnedSources
- マテリアル Material ReplaceSwitch
- マテリアル Material ReplaceSwitchExtra
- マテリアル Material RuntimeVirtualTexture
- マテリアル Material ScalarParam
- マテリアル Material SceneTextures
- マテリアル Material SkyAtmosphere
- マテリアル Material SpaceVectorBasics
- マテリアル Material SpecialMath
- マテリアル Material SpeedTree
- マテリアル Material StaticBool
- マテリアル Material Switches
- マテリアル Material TextureObject
- マテリアル Material TextureSampling
- マテリアル Material TimeAndScene
- マテリアル Material Transform
- マテリアル Material VectorOperations
- マテリアル Material VectorParameter
- マテリアル Material VertexAndInterpolator
- マテリアル Material VolumeCloud
- マテリアル Material WorldPosition

### 計画中（1）

- マテリアルと外観 クロスドメイン連結

## UMG

### 完了（19）

- UMG パッチ型とエラーセマンティクス
- UMG Widget アニメーション
- UMG イベントとデリゲートのバインド
- UMG レイヤーと生成クラス
- UMG スイッチャー、名前付きスロット、ブループリント間参照
- UMG 画像、ボーダー、余白
- UMG リスト、ツリー、タイルビュー
- UMG サイズ、スケーリング、リテイナー
- UMG ボタン、チェックボックス、スライダー
- UMG 折り返しとスクロールコンテナ
- UMG テキストウィジェット
- UMG 特殊ウィジェット群
- UMG キャンバスとアンカーレイアウト
- UMG ボックスコンテナ
- UMG 複合シーンと横断バッチ
- UMG グリッドとオーバーレイコンテナ
- UMG アセット宣言と CRUD
- UMG プログレスバー、数値入力、コンボボックス
- UMG 共通プロパティと可視性

## キャラクターモデリング

### 計画中（20）

- キャラクターモデリング 顎、頬、耳
- キャラクターモデリング 体型プロファイルとホルモン量
- キャラクターモデリング 双方向同型性と決定性
- キャラクターモデリング ベースメッシュ差異と判定階層
- キャラクターモデリング 頭型、額、眉、首
- キャラクターモデリング ポーズと表情
- キャラクターモデリング マクロパラメータとウェイトツリー
- キャラクターモデリング 対称と非対称
- キャラクターモデリング 寸法逆算と実測
- キャラクターモデリング 腕と手
- キャラクターモデリング マテリアル写実と雰囲気
- キャラクターモデリング 眼部
- キャラクターモデリング 人種重心と肌色
- キャラクターモデリング 胸部と性別特徴
- キャラクターモデリング 脚、膝、足
- キャラクターモデリング アセット宣言と CRUD
- キャラクターモデリング 胴体、腰腹、骨盤
- キャラクターモデリング アタッチメントと衣装
- キャラクターモデリング スケルトン、ウェイト、細分割、書き出し
- キャラクターモデリング 鼻と口唇

## ハードサーフェスモデリング

### 完了（24）

- ハードサーフェス Modeling Array
- ハードサーフェス Modeling Assets
- ハードサーフェス Modeling Bevel
- ハードサーフェス Modeling Boolean
- ハードサーフェス Modeling Combo
- ハードサーフェス Modeling CurveSweep
- ハードサーフェス Modeling Deform
- ハードサーフェス Modeling EditMode
- ハードサーフェス Modeling ExtrudeInset
- ハードサーフェス Modeling IrAb
- ハードサーフェス Modeling LargeProp
- ハードサーフェス Modeling Material
- ハードサーフェス Modeling MeshProcess
- ハードサーフェス Modeling Mirror
- ハードサーフェス Modeling Placement
- ハードサーフェス Modeling PrimitiveBasic
- ハードサーフェス Modeling PrimitiveEngineering
- ハードサーフェス Modeling PrimitiveProfile
- ハードサーフェス Modeling Query
- ハードサーフェス Modeling Scene
- ハードサーフェス Modeling ShellSubdiv
- ハードサーフェス Modeling SpaceConstraint
- ハードサーフェス Modeling Transform
- ハードサーフェス Modeling UVNormals

### 開発中（1）

- ハードサーフェス Modeling LargeArchitecture

### 計画中（24）

- ハードサーフェス Canonical IR と A/B 規約
- ハードサーフェス レベル配置
- ハードサーフェス プリミティブ · 基本形状
- ハードサーフェス プリミティブ · エンジニアリング部品
- ハードサーフェス プリミティブ · プロファイルと面
- ハードサーフェス UE 編集モード
- ハードサーフェス UV と法線
- ハードサーフェス ベベルとエッジ選択
- ハードサーフェス トランスフォーム
- ハードサーフェス シーンとインスタンス
- ハードサーフェス シェルと細分化
- ハードサーフェス 大型建築 総合
- ハードサーフェス 大型プロップ 総合
- ハードサーフェス ブーリアン
- ハードサーフェス 変形と厚み付け
- ハードサーフェス 押し出しとインセット
- ハードサーフェス カーブとスイープ
- ハードサーフェス マテリアル
- ハードサーフェス クエリ
- ハードサーフェス 空間制約
- ハードサーフェス メッシュ処理とインポート
- ハードサーフェス アセット宣言と CRUD
- ハードサーフェス ミラー
- ハードサーフェス アレイ

## 画像制作

### 完了（26）

- 画像制作 AssetTypes
- 画像制作 BarSliderTextures
- 画像制作 Blend
- 画像制作 CanonicalIr
- 画像制作 CanvasOutput
- 画像制作 ChannelPack
- 画像制作 CombinedPipeline
- 画像制作 ContainerInputTextures
- 画像制作 ControlStateTextures
- 画像制作 DrawEllipse
- 画像制作 DrawLine
- 画像制作 DrawPolygon
- 画像制作 DrawRect
- 画像制作 DrawTriangle
- 画像制作 EditorMode
- 画像制作 FillRect
- 画像制作 Gradient
- 画像制作 HeightField
- 画像制作 HeightToNormal
- 画像制作 Map
- 画像制作 Noise
- 画像制作 PoissonScatter
- 画像制作 Source
- 画像制作 Text
- 画像制作 TextureExport
- 画像制作 Voronoi

## インフラストラクチャ

### 完了（32）

- エンジン基礎 Engine List
- 基本操作 ActorSelectionTransform
- 基本操作 ActorSpawnDestroyDuplicate
- 基本操作 AssetDuplicateDeleteRename
- 基本操作 AssetImportExport
- 基本操作 AssetMetadataReferencers
- 基本操作 AssetQueryAndLoad
- 基本操作 AssetSave
- 基本操作 AutomationDriver
- 基本操作 AutomationTestEntry
- 基本操作 ConfigProjectSettings
- 基本操作 ConsoleExec
- 基本操作 HotReload
- 基本操作 LevelCreateLoadSave
- 基本操作 LiveCoding
- 基本操作 LogMessageLog
- 基本操作 Overview
- 基本操作 PIE NewProcessLauncher
- 基本操作 PIE ParamsNetMode
- 基本操作 PIE PauseResumeLateJoin
- 基本操作 PIE PlayFromHere
- 基本操作 PIE PlayMenuNetMode
- 基本操作 PIE PlayMenuPlayerLocation
- 基本操作 PIE PlayMenuPreview
- 基本操作 PIE PlayMenuQuickLaunch
- 基本操作 PIE PlayMenuViewport
- 基本操作 PIE SIE
- 基本操作 PIE StartStop
- 基本操作 PIE WorldLifecycle
- 基本操作 ScreenshotHighRes
- 基本操作 SourceControl
- 基本操作 WorldSettings

> このロードマップはプロジェクトの表示名のみを記載しており、詳細な進捗データは最新の素材収集スナップショットに従います。

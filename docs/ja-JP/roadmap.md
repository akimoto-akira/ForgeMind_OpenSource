# ForgeMind 開発ロードマップ

このロードマップは、ForgeMind の資産生成機能の開発進捗を、分野・ステータス別にまとめたものです。開発の進展に合わせて随時更新されます。データ出典：Step 3 素材スナップショット（2026-11-23 実行）。

## 概要

| ステータス | 件数 |
| --- | ---: |
| 完了 | 127 |
| 開発中 | 12 |
| 計画中 | 56 |
| 合計 | 195 |

## 分野別

| 分野 | 完了 | 開発中 | 計画中 |
| --- | ---: | ---: | ---: |
| ブループリント | 72 | 1 | 0 |
| マテリアル | 55 | 0 | 0 |
| UMG | 0 | 0 | 19 |
| キャラクターモデリング | 0 | 0 | 19 |
| ハードサーフェスモデリング | 0 | 0 | 18 |
| インフラストラクチャ | 0 | 11 | 0 |

## ブループリント

### 完了（72）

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

### 開発中（1）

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

## UMG

### 計画中（19）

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

### 計画中（19）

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

### 計画中（18）

- ハードサーフェス array
- ハードサーフェス bevel
- ハードサーフェス boolean
- ハードサーフェス bridge
- ハードサーフェス create
- ハードサーフェス deform
- ハードサーフェス extrude
- ハードサーフェス inset
- ハードサーフェス loop_cut
- ハードサーフェス merge
- ハードサーフェス mirror
- ハードサーフェス solidify
- ハードサーフェス subdivide
- ハードサーフェス transform
- ハードサーフェス レベル配置 / 一括配置
- ハードサーフェス プリミティブ作成と StaticMesh 出力
- ハードサーフェス 複数操作の組み合わせパイプライン
- ハードサーフェス パイプライン宣言

## インフラストラクチャ

### 開発中（11）

- エンジン基礎 Engine List
- UMG BoxContainer
- UMG ButtonCheckBoxSlider
- UMG CanvasAnchorLayout
- UMG EventsDelegateBinding
- UMG LayerBoundaryGeneratedClass
- UMG ListViewTreeViewTileView
- UMG ProgressSpinCombo
- UMG SizeScaleCached
- UMG SwitcherNamedSlotReference
- UMG WrapScrollContainer

> このロードマップはプロジェクトの表示名のみを記載しており、詳細な進捗データは最新の素材収集スナップショットに従います。

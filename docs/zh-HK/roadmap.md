# ForgeMind 開發路線圖

本路線圖展示 ForgeMind 資產生成能力的開發進度，按領域與狀態分組，隨開發進展持續更新。資料來源：Step 3 素材快照（2026-11-23 執行）。

## 總覽

| 狀態 | 數量 |
| --- | ---: |
| 已完成 | 127 |
| 開發中 | 12 |
| 計劃中 | 56 |
| 合計 | 195 |

## 按領域瀏覽

| 領域 | 已完成 | 開發中 | 計劃中 |
| --- | ---: | ---: | ---: |
| 藍圖 | 72 | 1 | 0 |
| 材質 | 55 | 0 | 0 |
| UMG | 0 | 0 | 19 |
| 人物建模 | 0 | 0 | 19 |
| 硬表面建模 | 0 | 0 | 18 |
| 基礎設施 | 0 | 11 | 0 |

## 藍圖

### 已完成（72）

- 藍圖 ArrayOps
- 藍圖 AsyncLoad
- 藍圖 Audio
- 藍圖 Bitmask
- 藍圖 Camera
- 藍圖 Cast
- 藍圖 CharacterMove
- 藍圖 ClassDefault
- 藍圖 Collision
- 藍圖 Component
- 藍圖 ContainerMapSet
- 藍圖 Curve
- 藍圖 DataAsset
- 藍圖 DataTable
- 藍圖 Delay
- 藍圖 DelegateBind
- 藍圖 Destroy
- 藍圖 Ease
- 藍圖 EditableVar
- 藍圖 EnhancedInput
- 藍圖 Enum
- 藍圖 EnumForEach
- 藍圖 FlowControl
- 藍圖 Gate
- 藍圖 Inherit
- 藍圖 Input
- 藍圖 Interface
- 藍圖 LineTrace
- 藍圖 Math
- 藍圖 MathExpr
- 藍圖 NetReplication
- 藍圖 Operator
- 藍圖 Particle
- 藍圖 Physics
- 藍圖 PredictProjectile
- 藍圖 Random
- 藍圖 Reference
- 藍圖 Rotation
- 藍圖 Select
- 藍圖 ShapeTrace
- 藍圖 SoftRef
- 藍圖 SpawnActor
- 藍圖 Spline
- 藍圖 Struct
- 藍圖 Subsystem
- 藍圖 Text
- 藍圖 Timeline
- 藍圖 Transform
- 藍圖 Vector
- 藍圖 for 循環
- 藍圖 if 分支
- 藍圖 while 循環
- 藍圖 事件
- 藍圖 事件分發器
- 藍圖 關卡串流
- 藍圖 關卡藍圖
- 藍圖 函數
- 藍圖 函數庫
- 藍圖 動態材質
- 藍圖 變數
- 藍圖 存檔
- 藍圖 巨集
- 藍圖 巨集庫
- 藍圖 計時器
- 藍圖 局部變數
- 藍圖 插值
- 藍圖 構造物件
- 藍圖 構造腳本
- 藍圖 父類調用
- 藍圖 綁定實例事件
- 藍圖 除錯繪製
- 藍圖 選擇節點

### 開發中（1）

- 藍圖 RuntimeComponent

## 材質

### 已完成（55）

- 材質 Material ARCamera
- 材質 Material ArcTrigLog
- 材質 Material Arithmetic
- 材質 Material ArithmeticExtra
- 材質 Material Attributes
- 材質 Material CameraEffects
- 材質 Material CollectionPerInstance
- 材質 Material Compare
- 材質 Material ComponentMask
- 材質 Material Constant
- 材質 Material ControlFlowCustom
- 材質 Material CoordinateTransform
- 材質 Material CullFadeLocals
- 材質 Material CustomHlsl
- 材質 Material CustomNormalOutputs
- 材質 Material Decal
- 材質 Material DistanceField
- 材質 Material FontTextureTools
- 材質 Material Function
- 材質 Material Hair
- 材質 Material HairStrata
- 材質 Material If
- 材質 Material Interpolation
- 材質 Material Landscape
- 材質 Material LayersAndChannelMask
- 材質 Material LightVector
- 材質 Material MathFunctions
- 材質 Material MiscMath
- 材質 Material MiscTwo
- 材質 Material Noise
- 材質 Material NormalAndDepth
- 材質 Material ParamsExtra
- 材質 Material ParticleExpressions
- 材質 Material ParticleExtra
- 材質 Material PreSkinnedSources
- 材質 Material ReplaceSwitch
- 材質 Material ReplaceSwitchExtra
- 材質 Material RuntimeVirtualTexture
- 材質 Material ScalarParam
- 材質 Material SceneTextures
- 材質 Material SkyAtmosphere
- 材質 Material SpaceVectorBasics
- 材質 Material SpecialMath
- 材質 Material SpeedTree
- 材質 Material StaticBool
- 材質 Material Switches
- 材質 Material TextureObject
- 材質 Material TextureSampling
- 材質 Material TimeAndScene
- 材質 Material Transform
- 材質 Material VectorOperations
- 材質 Material VectorParameter
- 材質 Material VertexAndInterpolator
- 材質 Material VolumeCloud
- 材質 Material WorldPosition

## UMG

### 計劃中（19）

- UMG Patch 類型與錯誤語義
- UMG Widget 動畫
- UMG 事件與委託綁定
- UMG 分層與生成類
- UMG 切換器、命名槽與跨藍圖引用
- UMG 圖像、邊框與間隔
- UMG 列表、樹與瓦片視圖
- UMG 尺寸、縮放與快取容器
- UMG 按鈕、核取方塊與滑桿
- UMG 換行與捲動容器
- UMG 文字控制項
- UMG 特殊控制項族
- UMG 畫布與錨點佈局
- UMG 盒式容器
- UMG 組合場景與跨域批量
- UMG 網格與層疊容器
- UMG 資產宣告與 CRUD
- UMG 進度條、數值輸入與下拉框
- UMG 通用屬性與可見性

## 人物建模

### 計劃中（19）

- 人物建模 下頜、頰與耳
- 人物建模 體形檔案與激素分量
- 人物建模 雙向同構與確定性
- 人物建模 基網格差異與判定分層
- 人物建模 頭型、額、眉與頸
- 人物建模 姿態與表情
- 人物建模 巨集參數與權重樹
- 人物建模 對稱與不對稱
- 人物建模 度量反解與實測
- 人物建模 手臂與手
- 人物建模 眼部
- 人物建模 種族重心與膚色
- 人物建模 胸部與性別特徵
- 人物建模 腿、膝與腳
- 人物建模 資產宣告與 CRUD
- 人物建模 軀幹、腰腹與骨盆
- 人物建模 附件與服裝
- 人物建模 骨骼、權重、細分與匯出
- 人物建模 鼻部與口唇

## 硬表面建模

### 計劃中（18）

- 硬表面 array
- 硬表面 bevel
- 硬表面 boolean
- 硬表面 bridge
- 硬表面 create
- 硬表面 deform
- 硬表面 extrude
- 硬表面 inset
- 硬表面 loop_cut
- 硬表面 merge
- 硬表面 mirror
- 硬表面 solidify
- 硬表面 subdivide
- 硬表面 transform
- 硬表面 關卡擺放 / 批量放置
- 硬表面 基元建立與 StaticMesh 輸出
- 硬表面 多操作組合流水線
- 硬表面 流水線宣告

## 基礎設施

### 開發中（11）

- 引擎基礎 Engine List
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

> 本路線圖僅列出項目展示名，具體進度數據以最新素材收集快照為準。

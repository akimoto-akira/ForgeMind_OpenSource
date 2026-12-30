# ForgeMind 开发路线图

本路线图展示 ForgeMind 资产生成能力的开发进度，按领域与状态分组，随开发进展持续更新。数据来源：Step 3 素材快照（2026-12-28 执行）。

## 总览

| 状态 | 数量 |
| --- | ---: |
| 已完成 | 229 |
| 开发中 | 1 |
| 计划中 | 45 |
| 合计 | 275 |

## 按领域浏览

| 领域 | 已完成 | 开发中 | 计划中 |
| --- | ---: | ---: | ---: |
| 蓝图 | 73 | 0 | 0 |
| 材质 | 55 | 0 | 1 |
| UMG | 19 | 0 | 0 |
| 人物建模 | 0 | 0 | 20 |
| 硬表面建模 | 24 | 1 | 24 |
| 图片制作 | 26 | 0 | 0 |
| 基础设施 | 32 | 0 | 0 |

## 蓝图

### 已完成（73）

- 蓝图 ArrayOps
- 蓝图 AsyncLoad
- 蓝图 Audio
- 蓝图 Bitmask
- 蓝图 Camera
- 蓝图 Cast
- 蓝图 CharacterMove
- 蓝图 ClassDefault
- 蓝图 Collision
- 蓝图 Component
- 蓝图 ContainerMapSet
- 蓝图 Curve
- 蓝图 DataAsset
- 蓝图 DataTable
- 蓝图 Delay
- 蓝图 DelegateBind
- 蓝图 Destroy
- 蓝图 Ease
- 蓝图 EditableVar
- 蓝图 EnhancedInput
- 蓝图 Enum
- 蓝图 EnumForEach
- 蓝图 FlowControl
- 蓝图 Gate
- 蓝图 Inherit
- 蓝图 Input
- 蓝图 Interface
- 蓝图 LineTrace
- 蓝图 Math
- 蓝图 MathExpr
- 蓝图 NetReplication
- 蓝图 Operator
- 蓝图 Particle
- 蓝图 Physics
- 蓝图 PredictProjectile
- 蓝图 Random
- 蓝图 Reference
- 蓝图 Rotation
- 蓝图 Select
- 蓝图 ShapeTrace
- 蓝图 SoftRef
- 蓝图 SpawnActor
- 蓝图 Spline
- 蓝图 Struct
- 蓝图 Subsystem
- 蓝图 Text
- 蓝图 Timeline
- 蓝图 Transform
- 蓝图 Vector
- 蓝图 for 循环
- 蓝图 if 分支
- 蓝图 while 循环
- 蓝图 事件
- 蓝图 事件分发器
- 蓝图 关卡流送
- 蓝图 关卡蓝图
- 蓝图 函数
- 蓝图 函数库
- 蓝图 动态材质
- 蓝图 变量
- 蓝图 存档
- 蓝图 宏
- 蓝图 宏库
- 蓝图 定时器
- 蓝图 局部变量
- 蓝图 插值
- 蓝图 构造对象
- 蓝图 构造脚本
- 蓝图 父类调用
- 蓝图 绑定实例事件
- 蓝图 调试绘制
- 蓝图 选择节点
- 蓝图 RuntimeComponent

## 材质

### 已完成（55）

- 材质 Material ARCamera
- 材质 Material ArcTrigLog
- 材质 Material Arithmetic
- 材质 Material ArithmeticExtra
- 材质 Material Attributes
- 材质 Material CameraEffects
- 材质 Material CollectionPerInstance
- 材质 Material Compare
- 材质 Material ComponentMask
- 材质 Material Constant
- 材质 Material ControlFlowCustom
- 材质 Material CoordinateTransform
- 材质 Material CullFadeLocals
- 材质 Material CustomHlsl
- 材质 Material CustomNormalOutputs
- 材质 Material Decal
- 材质 Material DistanceField
- 材质 Material FontTextureTools
- 材质 Material Function
- 材质 Material Hair
- 材质 Material HairStrata
- 材质 Material If
- 材质 Material Interpolation
- 材质 Material Landscape
- 材质 Material LayersAndChannelMask
- 材质 Material LightVector
- 材质 Material MathFunctions
- 材质 Material MiscMath
- 材质 Material MiscTwo
- 材质 Material Noise
- 材质 Material NormalAndDepth
- 材质 Material ParamsExtra
- 材质 Material ParticleExpressions
- 材质 Material ParticleExtra
- 材质 Material PreSkinnedSources
- 材质 Material ReplaceSwitch
- 材质 Material ReplaceSwitchExtra
- 材质 Material RuntimeVirtualTexture
- 材质 Material ScalarParam
- 材质 Material SceneTextures
- 材质 Material SkyAtmosphere
- 材质 Material SpaceVectorBasics
- 材质 Material SpecialMath
- 材质 Material SpeedTree
- 材质 Material StaticBool
- 材质 Material Switches
- 材质 Material TextureObject
- 材质 Material TextureSampling
- 材质 Material TimeAndScene
- 材质 Material Transform
- 材质 Material VectorOperations
- 材质 Material VectorParameter
- 材质 Material VertexAndInterpolator
- 材质 Material VolumeCloud
- 材质 Material WorldPosition

### 计划中（1）

- 材质与外观 跨域串接

## UMG

### 已完成（19）

- UMG Patch 类型与错误语义
- UMG Widget 动画
- UMG 事件与委托绑定
- UMG 分层与生成类
- UMG 切换器、命名槽与跨蓝图引用
- UMG 图像、边框与间隔
- UMG 列表、树与瓦片视图
- UMG 尺寸、缩放与缓存容器
- UMG 按钮、复选框与滑块
- UMG 换行与滚动容器
- UMG 文本控件
- UMG 特殊控件族
- UMG 画布与锚点布局
- UMG 盒式容器
- UMG 组合场景与跨域批量
- UMG 网格与层叠容器
- UMG 资产声明与 CRUD
- UMG 进度条、数值输入与下拉框
- UMG 通用属性与可见性

## 人物建模

### 计划中（20）

- 人物建模 下颌、颊与耳
- 人物建模 体形档案与激素分量
- 人物建模 双向同构与确定性
- 人物建模 基网格差异与判定分层
- 人物建模 头型、额、眉与颈
- 人物建模 姿态与表情
- 人物建模 宏参数与权重树
- 人物建模 对称与不对称
- 人物建模 度量反解与实测
- 人物建模 手臂与手
- 人物建模 材质写实与氛围
- 人物建模 眼部
- 人物建模 种族重心与肤色
- 人物建模 胸部与性别特征
- 人物建模 腿、膝与脚
- 人物建模 资产声明与 CRUD
- 人物建模 躯干、腰腹与骨盆
- 人物建模 附件与服装
- 人物建模 骨骼、权重、细分与导出
- 人物建模 鼻部与口唇

## 硬表面建模

### 已完成（24）

- 硬表面 Modeling Array
- 硬表面 Modeling Assets
- 硬表面 Modeling Bevel
- 硬表面 Modeling Boolean
- 硬表面 Modeling Combo
- 硬表面 Modeling CurveSweep
- 硬表面 Modeling Deform
- 硬表面 Modeling EditMode
- 硬表面 Modeling ExtrudeInset
- 硬表面 Modeling IrAb
- 硬表面 Modeling LargeProp
- 硬表面 Modeling Material
- 硬表面 Modeling MeshProcess
- 硬表面 Modeling Mirror
- 硬表面 Modeling Placement
- 硬表面 Modeling PrimitiveBasic
- 硬表面 Modeling PrimitiveEngineering
- 硬表面 Modeling PrimitiveProfile
- 硬表面 Modeling Query
- 硬表面 Modeling Scene
- 硬表面 Modeling ShellSubdiv
- 硬表面 Modeling SpaceConstraint
- 硬表面 Modeling Transform
- 硬表面 Modeling UVNormals

### 开发中（1）

- 硬表面 Modeling LargeArchitecture

### 计划中（24）

- 硬表面 canonical IR 与 A/B 口径
- 硬表面 level_placement 关卡摆放
- 硬表面 UE 编辑模式
- 硬表面 UV 与法线
- 硬表面 倒角与边选择器
- 硬表面 变换
- 硬表面 场景与实例
- 硬表面 壳与细分
- 硬表面 大型建筑综合
- 硬表面 大型道具综合
- 硬表面 布尔
- 硬表面 形变与加厚
- 硬表面 挤出与内凹
- 硬表面 曲线与扫掠
- 硬表面 材质
- 硬表面 查询
- 硬表面 基元 · 基础体
- 硬表面 基元 · 工程件
- 硬表面 基元 · 轮廓与面
- 硬表面 空间约束
- 硬表面 网格处理与导入
- 硬表面 资产声明与 CRUD
- 硬表面 镜像
- 硬表面 阵列

## 图片制作

### 已完成（26）

- 图片制作 AssetTypes
- 图片制作 BarSliderTextures
- 图片制作 Blend
- 图片制作 CanonicalIr
- 图片制作 CanvasOutput
- 图片制作 ChannelPack
- 图片制作 CombinedPipeline
- 图片制作 ContainerInputTextures
- 图片制作 ControlStateTextures
- 图片制作 DrawEllipse
- 图片制作 DrawLine
- 图片制作 DrawPolygon
- 图片制作 DrawRect
- 图片制作 DrawTriangle
- 图片制作 EditorMode
- 图片制作 FillRect
- 图片制作 Gradient
- 图片制作 HeightField
- 图片制作 HeightToNormal
- 图片制作 Map
- 图片制作 Noise
- 图片制作 PoissonScatter
- 图片制作 Source
- 图片制作 Text
- 图片制作 TextureExport
- 图片制作 Voronoi

## 基础设施

### 已完成（32）

- 引擎基础 Engine List
- 基础操作 ActorSelectionTransform
- 基础操作 ActorSpawnDestroyDuplicate
- 基础操作 AssetDuplicateDeleteRename
- 基础操作 AssetImportExport
- 基础操作 AssetMetadataReferencers
- 基础操作 AssetQueryAndLoad
- 基础操作 AssetSave
- 基础操作 AutomationDriver
- 基础操作 AutomationTestEntry
- 基础操作 ConfigProjectSettings
- 基础操作 ConsoleExec
- 基础操作 HotReload
- 基础操作 LevelCreateLoadSave
- 基础操作 LiveCoding
- 基础操作 LogMessageLog
- 基础操作 Overview
- 基础操作 PIE NewProcessLauncher
- 基础操作 PIE ParamsNetMode
- 基础操作 PIE PauseResumeLateJoin
- 基础操作 PIE PlayFromHere
- 基础操作 PIE PlayMenuNetMode
- 基础操作 PIE PlayMenuPlayerLocation
- 基础操作 PIE PlayMenuPreview
- 基础操作 PIE PlayMenuQuickLaunch
- 基础操作 PIE PlayMenuViewport
- 基础操作 PIE SIE
- 基础操作 PIE StartStop
- 基础操作 PIE WorldLifecycle
- 基础操作 ScreenshotHighRes
- 基础操作 SourceControl
- 基础操作 WorldSettings

> 本路线图仅列出项目展示名，具体进度数据以最新素材收集快照为准。

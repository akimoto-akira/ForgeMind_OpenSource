# ForgeMind Development Roadmap

This roadmap shows the development progress of ForgeMind asset generation capabilities, grouped by domain and status, updated as development proceeds. Data source: Step 3 asset snapshot (executed 2026-12-21).

## Overview

| Status | Count |
| --- | ---: |
| Completed | 211 |
| In Progress | 17 |
| Planned | 21 |
| Total | 249 |

## Browse by Domain

| Domain | Completed | In Progress | Planned |
| --- | ---: | ---: | ---: |
| Blueprint | 73 | 0 | 0 |
| Material | 55 | 0 | 1 |
| UMG | 19 | 0 | 0 |
| Character Modeling | 0 | 0 | 20 |
| Hard Surface Modeling | 6 | 17 | 0 |
| Image Creation | 26 | 0 | 0 |
| Infrastructure | 32 | 0 | 0 |

## Blueprint

### Completed (73)

- Blueprint ArrayOps
- Blueprint AsyncLoad
- Blueprint Audio
- Blueprint Bitmask
- Blueprint Camera
- Blueprint Cast
- Blueprint CharacterMove
- Blueprint ClassDefault
- Blueprint Collision
- Blueprint Component
- Blueprint ContainerMapSet
- Blueprint Curve
- Blueprint DataAsset
- Blueprint DataTable
- Blueprint Delay
- Blueprint DelegateBind
- Blueprint Destroy
- Blueprint Ease
- Blueprint EditableVar
- Blueprint EnhancedInput
- Blueprint Enum
- Blueprint EnumForEach
- Blueprint FlowControl
- Blueprint Gate
- Blueprint Inherit
- Blueprint Input
- Blueprint Interface
- Blueprint LineTrace
- Blueprint Math
- Blueprint MathExpr
- Blueprint NetReplication
- Blueprint Operator
- Blueprint Particle
- Blueprint Physics
- Blueprint PredictProjectile
- Blueprint Random
- Blueprint Reference
- Blueprint Rotation
- Blueprint Select
- Blueprint ShapeTrace
- Blueprint SoftRef
- Blueprint SpawnActor
- Blueprint Spline
- Blueprint Struct
- Blueprint Subsystem
- Blueprint Text
- Blueprint Timeline
- Blueprint Transform
- Blueprint Vector
- Blueprint For Loop
- Blueprint If Branch
- Blueprint While Loop
- Blueprint Events
- Blueprint Event Dispatcher
- Blueprint Level Streaming
- Blueprint Level Blueprint
- Blueprint Function
- Blueprint Function Library
- Blueprint Dynamic Material
- Blueprint Variable
- Blueprint Save Game
- Blueprint Macro
- Blueprint Macro Library
- Blueprint Timer
- Blueprint Local Variable
- Blueprint Interpolation
- Blueprint Construct Object
- Blueprint Construction Script
- Blueprint Parent Call
- Blueprint Bind Instance Event
- Blueprint Debug Draw
- Blueprint Switch Node
- Blueprint RuntimeComponent

## Material

### Completed (55)

- Material Material ARCamera
- Material Material ArcTrigLog
- Material Material Arithmetic
- Material Material ArithmeticExtra
- Material Material Attributes
- Material Material CameraEffects
- Material Material CollectionPerInstance
- Material Material Compare
- Material Material ComponentMask
- Material Material Constant
- Material Material ControlFlowCustom
- Material Material CoordinateTransform
- Material Material CullFadeLocals
- Material Material CustomHlsl
- Material Material CustomNormalOutputs
- Material Material Decal
- Material Material DistanceField
- Material Material FontTextureTools
- Material Material Function
- Material Material Hair
- Material Material HairStrata
- Material Material If
- Material Material Interpolation
- Material Material Landscape
- Material Material LayersAndChannelMask
- Material Material LightVector
- Material Material MathFunctions
- Material Material MiscMath
- Material Material MiscTwo
- Material Material Noise
- Material Material NormalAndDepth
- Material Material ParamsExtra
- Material Material ParticleExpressions
- Material Material ParticleExtra
- Material Material PreSkinnedSources
- Material Material ReplaceSwitch
- Material Material ReplaceSwitchExtra
- Material Material RuntimeVirtualTexture
- Material Material ScalarParam
- Material Material SceneTextures
- Material Material SkyAtmosphere
- Material Material SpaceVectorBasics
- Material Material SpecialMath
- Material Material SpeedTree
- Material Material StaticBool
- Material Material Switches
- Material Material TextureObject
- Material Material TextureSampling
- Material Material TimeAndScene
- Material Material Transform
- Material Material VectorOperations
- Material Material VectorParameter
- Material Material VertexAndInterpolator
- Material Material VolumeCloud
- Material Material WorldPosition

### Planned (1)

- Material and Appearance Cross-Domain Chaining

## UMG

### Completed (19)

- UMG Patch Types and Error Semantics
- UMG Widget Animation
- UMG Event and Delegate Binding
- UMG Layering and Generated Classes
- UMG Switchers, Named Slots and Cross-Blueprint References
- UMG Images, Borders and Spacing
- UMG Lists, Trees and Tile Views
- UMG Sizing, Scaling and Retainer Boxes
- UMG Buttons, Check Boxes and Sliders
- UMG Wrapping and Scroll Containers
- UMG Text Widgets
- UMG Special Widget Families
- UMG Canvas and Anchor Layout
- UMG Box Containers
- UMG Composite Scenes and Cross-Domain Batches
- UMG Grid and Overlay Containers
- UMG Asset Declaration and CRUD
- UMG Progress Bars, Numeric Inputs and Combo Boxes
- UMG Common Properties and Visibility

## Character Modeling

### Planned (20)

- Character Modeling Jaw, Cheeks and Ears
- Character Modeling Body Shape Profiles and Hormone Weights
- Character Modeling Bidirectional Isomorphism and Determinism
- Character Modeling Base Mesh Differences and Layered Judgement
- Character Modeling Head Shape, Forehead, Brows and Neck
- Character Modeling Poses and Expressions
- Character Modeling Macro Parameters and Weight Trees
- Character Modeling Symmetry and Asymmetry
- Character Modeling Measurement Inversion and Verification
- Character Modeling Arms and Hands
- Character Modeling Material Realism and Atmosphere
- Character Modeling Eyes
- Character Modeling Ethnic Centroids and Skin Tone
- Character Modeling Chest and Sex Characteristics
- Character Modeling Legs, Knees and Feet
- Character Modeling Asset Declaration and CRUD
- Character Modeling Torso, Waist and Pelvis
- Character Modeling Attachments and Clothing
- Character Modeling Skeleton, Weights, Subdivision and Export
- Character Modeling Nose and Lips

## Hard Surface Modeling

### Completed (6)

- Hard Surface Modeling EditMode
- Hard Surface Modeling IrAb
- Hard Surface Modeling Placement
- Hard Surface Modeling PrimitiveBasic
- Hard Surface Modeling PrimitiveEngineering
- Hard Surface Modeling UVNormals

### In Progress (17)

- Hard Surface Modeling Array
- Hard Surface Modeling Bevel
- Hard Surface Modeling Boolean
- Hard Surface Modeling Combo
- Hard Surface Modeling Assets
- Hard Surface Modeling CurveSweep
- Hard Surface Modeling ExtrudeInset
- Hard Surface Modeling MeshProcess
- Hard Surface Modeling PrimitiveProfile
- Hard Surface Modeling Query
- Hard Surface Modeling Scene
- Hard Surface Modeling ShellSubdiv
- Hard Surface Modeling SpaceConstraint
- Hard Surface Modeling Deform
- Hard Surface Modeling Material
- Hard Surface Modeling Mirror
- Hard Surface Modeling Transform

## Image Creation

### Completed (26)

- Image Creation AssetTypes
- Image Creation BarSliderTextures
- Image Creation Blend
- Image Creation CanonicalIr
- Image Creation CanvasOutput
- Image Creation ChannelPack
- Image Creation CombinedPipeline
- Image Creation ContainerInputTextures
- Image Creation ControlStateTextures
- Image Creation DrawEllipse
- Image Creation DrawLine
- Image Creation DrawPolygon
- Image Creation DrawRect
- Image Creation DrawTriangle
- Image Creation EditorMode
- Image Creation FillRect
- Image Creation Gradient
- Image Creation HeightField
- Image Creation HeightToNormal
- Image Creation Map
- Image Creation Noise
- Image Creation PoissonScatter
- Image Creation Source
- Image Creation Text
- Image Creation TextureExport
- Image Creation Voronoi

## Infrastructure

### Completed (32)

- Engine Basics Engine List
- Basic Operations ActorSelectionTransform
- Basic Operations ActorSpawnDestroyDuplicate
- Basic Operations AssetDuplicateDeleteRename
- Basic Operations AssetImportExport
- Basic Operations AssetMetadataReferencers
- Basic Operations AssetQueryAndLoad
- Basic Operations AssetSave
- Basic Operations AutomationDriver
- Basic Operations AutomationTestEntry
- Basic Operations ConfigProjectSettings
- Basic Operations ConsoleExec
- Basic Operations HotReload
- Basic Operations LevelCreateLoadSave
- Basic Operations LiveCoding
- Basic Operations LogMessageLog
- Basic Operations Overview
- Basic Operations PIE NewProcessLauncher
- Basic Operations PIE ParamsNetMode
- Basic Operations PIE PauseResumeLateJoin
- Basic Operations PIE PlayFromHere
- Basic Operations PIE PlayMenuNetMode
- Basic Operations PIE PlayMenuPlayerLocation
- Basic Operations PIE PlayMenuPreview
- Basic Operations PIE PlayMenuQuickLaunch
- Basic Operations PIE PlayMenuViewport
- Basic Operations PIE SIE
- Basic Operations PIE StartStop
- Basic Operations PIE WorldLifecycle
- Basic Operations ScreenshotHighRes
- Basic Operations SourceControl
- Basic Operations WorldSettings

> This roadmap lists display names only; exact progress data follows the latest asset collection snapshot.

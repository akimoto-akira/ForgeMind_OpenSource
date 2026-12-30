# Plán vývoje ForgeMind

Tento plán ukazuje postup vývoje možností generování assetů ve ForgeMind, rozdělený podle oblastí a stavů, a je aktualizován s postupem vývoje. Zdroj dat: snímek materiálů z kroku 3 (provedeno 2026-12-28).

## Přehled

| Stav | Počet |
| --- | ---: |
| Dokončeno | 229 |
| Ve vývoji | 1 |
| Plánováno | 45 |
| Celkem | 275 |

## Podle oblastí

| Oblast | Dokončeno | Ve vývoji | Plánováno |
| --- | ---: | ---: | ---: |
| Blueprint | 73 | 0 | 0 |
| Materiál | 55 | 0 | 1 |
| UMG | 19 | 0 | 0 |
| Modelování postav | 0 | 0 | 20 |
| Modelování hard surface | 24 | 1 | 24 |
| Tvorba obrázků | 26 | 0 | 0 |
| Infrastruktura | 32 | 0 | 0 |

## Blueprint

### Dokončeno (73)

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
- Blueprint cyklus for
- Blueprint větvení if
- Blueprint cyklus while
- Blueprint události
- Blueprint dispatcher událostí
- Blueprint streamování úrovní
- Blueprint blueprint úrovně
- Blueprint funkce
- Blueprint knihovna funkcí
- Blueprint dynamický materiál
- Blueprint proměnná
- Blueprint uložení hry
- Blueprint makro
- Blueprint knihovna maker
- Blueprint časovač
- Blueprint lokální proměnná
- Blueprint interpolace
- Blueprint vytvoření objektu
- Blueprint konstrukční skript
- Blueprint volání nadřazené třídy
- Blueprint vázání události instance
- Blueprint ladicí kreslení
- Blueprint uzel výběru
- Blueprint RuntimeComponent

## Materiál

### Dokončeno (55)

- Materiál Material ARCamera
- Materiál Material ArcTrigLog
- Materiál Material Arithmetic
- Materiál Material ArithmeticExtra
- Materiál Material Attributes
- Materiál Material CameraEffects
- Materiál Material CollectionPerInstance
- Materiál Material Compare
- Materiál Material ComponentMask
- Materiál Material Constant
- Materiál Material ControlFlowCustom
- Materiál Material CoordinateTransform
- Materiál Material CullFadeLocals
- Materiál Material CustomHlsl
- Materiál Material CustomNormalOutputs
- Materiál Material Decal
- Materiál Material DistanceField
- Materiál Material FontTextureTools
- Materiál Material Function
- Materiál Material Hair
- Materiál Material HairStrata
- Materiál Material If
- Materiál Material Interpolation
- Materiál Material Landscape
- Materiál Material LayersAndChannelMask
- Materiál Material LightVector
- Materiál Material MathFunctions
- Materiál Material MiscMath
- Materiál Material MiscTwo
- Materiál Material Noise
- Materiál Material NormalAndDepth
- Materiál Material ParamsExtra
- Materiál Material ParticleExpressions
- Materiál Material ParticleExtra
- Materiál Material PreSkinnedSources
- Materiál Material ReplaceSwitch
- Materiál Material ReplaceSwitchExtra
- Materiál Material RuntimeVirtualTexture
- Materiál Material ScalarParam
- Materiál Material SceneTextures
- Materiál Material SkyAtmosphere
- Materiál Material SpaceVectorBasics
- Materiál Material SpecialMath
- Materiál Material SpeedTree
- Materiál Material StaticBool
- Materiál Material Switches
- Materiál Material TextureObject
- Materiál Material TextureSampling
- Materiál Material TimeAndScene
- Materiál Material Transform
- Materiál Material VectorOperations
- Materiál Material VectorParameter
- Materiál Material VertexAndInterpolator
- Materiál Material VolumeCloud
- Materiál Material WorldPosition

### Plánováno (1)

- Materiál a vzhled průřezové propojení

## UMG

### Dokončeno (19)

- UMG typy patchů a sémantika chyb
- UMG animace widgetů
- UMG vázání událostí a delegátů
- UMG vrstvy a generované třídy
- UMG přepínače, pojmenované sloty a odkazy mezi blueprinty
- UMG obrázky, rámečky a mezery
- UMG seznamy, stromy a dlaždicová zobrazení
- UMG velikosti, škálování a kontejnery retence
- UMG tlačítka, zaškrtávací pole a posuvníky
- UMG zalamování a posuvné kontejnery
- UMG textové widgety
- UMG speciální rodiny widgetů
- UMG rozvržení canvas a kotvy
- UMG krabicové kontejnery
- UMG složené scény a průřezové dávky
- UMG kontejnery mřížky a překrytí
- UMG deklarace assetů a CRUD
- UMG ukazatele průběhu, číselný vstup a rozbalovací seznamy
- UMG společné vlastnosti a viditelnost

## Modelování postav

### Plánováno (20)

- Modelování postav čelist, tváře a uši
- Modelování postav profily postavy a hormonální podíly
- Modelování postav obousměrný izomorfismus a determinismus
- Modelování postav rozdíly základní sítě a úrovně ověření
- Modelování postav tvar hlavy, čelo, obočí a krk
- Modelování postav pózy a mimika
- Modelování postav makroparametry a stromy vah
- Modelování postav symetrie a asymetrie
- Modelování postav zpětný výpočet měr a měření
- Modelování postav paže a ruce
- Modelování postav materiálová realističnost a atmosféra
- Modelování postav oči
- Modelování postav etnické centroidy a odstín pleti
- Modelování postav hrudník a pohlavní znaky
- Modelování postav nohy, kolena a chodidla
- Modelování postav deklarace assetů a CRUD
- Modelování postav trup, pas a pánev
- Modelování postav doplňky a oblečení
- Modelování postav skelet, váhy, dělení a export
- Modelování postav nos a rty

## Modelování hard surface

### Dokončeno (24)

- Hard Surface Modeling Array
- Hard Surface Modeling Assets
- Hard Surface Modeling Bevel
- Hard Surface Modeling Boolean
- Hard Surface Modeling Combo
- Hard Surface Modeling CurveSweep
- Hard Surface Modeling Deform
- Hard Surface Modeling EditMode
- Hard Surface Modeling ExtrudeInset
- Hard Surface Modeling IrAb
- Hard Surface Modeling LargeProp
- Hard Surface Modeling Material
- Hard Surface Modeling MeshProcess
- Hard Surface Modeling Mirror
- Hard Surface Modeling Placement
- Hard Surface Modeling PrimitiveBasic
- Hard Surface Modeling PrimitiveEngineering
- Hard Surface Modeling PrimitiveProfile
- Hard Surface Modeling Query
- Hard Surface Modeling Scene
- Hard Surface Modeling ShellSubdiv
- Hard Surface Modeling SpaceConstraint
- Hard Surface Modeling Transform
- Hard Surface Modeling UVNormals

### Ve vývoji (1)

- Hard Surface Modeling LargeArchitecture

### Plánováno (24)

- Hard Surface Modeling Kanonické IR a konvence A/B
- Hard Surface Modeling Umístění v levelu
- Hard Surface Modeling Primitiva · základní tělesa
- Hard Surface Modeling Primitiva · technické díly
- Hard Surface Modeling Primitiva · profily a plochy
- Hard Surface Modeling Režim úprav UE
- Hard Surface Modeling UV a normály
- Hard Surface Modeling Zkosení a výběr hran
- Hard Surface Modeling Transformace
- Hard Surface Modeling Scéna a instance
- Hard Surface Modeling Skořepina a dělení
- Hard Surface Modeling Velká architektura (celek)
- Hard Surface Modeling Velké rekvizity (celek)
- Hard Surface Modeling Booleovské operace
- Hard Surface Modeling Deformace a zpevnění
- Hard Surface Modeling Vysunutí a vsazení
- Hard Surface Modeling Křivky a tažení
- Hard Surface Modeling Materiál
- Hard Surface Modeling Dotaz
- Hard Surface Modeling Prostorová omezení
- Hard Surface Modeling Zpracování meshe a import
- Hard Surface Modeling Deklarace assetů a CRUD
- Hard Surface Modeling Zrcadlení
- Hard Surface Modeling Pole (array)

## Tvorba obrázků

### Dokončeno (26)

- Tvorba obrázků AssetTypes
- Tvorba obrázků BarSliderTextures
- Tvorba obrázků Blend
- Tvorba obrázků CanonicalIr
- Tvorba obrázků CanvasOutput
- Tvorba obrázků ChannelPack
- Tvorba obrázků CombinedPipeline
- Tvorba obrázků ContainerInputTextures
- Tvorba obrázků ControlStateTextures
- Tvorba obrázků DrawEllipse
- Tvorba obrázků DrawLine
- Tvorba obrázků DrawPolygon
- Tvorba obrázků DrawRect
- Tvorba obrázků DrawTriangle
- Tvorba obrázků EditorMode
- Tvorba obrázků FillRect
- Tvorba obrázků Gradient
- Tvorba obrázků HeightField
- Tvorba obrázků HeightToNormal
- Tvorba obrázků Map
- Tvorba obrázků Noise
- Tvorba obrázků PoissonScatter
- Tvorba obrázků Source
- Tvorba obrázků Text
- Tvorba obrázků TextureExport
- Tvorba obrázků Voronoi

## Infrastruktura

### Dokončeno (32)

- Základy enginu Engine List
- Základní operace ActorSelectionTransform
- Základní operace ActorSpawnDestroyDuplicate
- Základní operace AssetDuplicateDeleteRename
- Základní operace AssetImportExport
- Základní operace AssetMetadataReferencers
- Základní operace AssetQueryAndLoad
- Základní operace AssetSave
- Základní operace AutomationDriver
- Základní operace AutomationTestEntry
- Základní operace ConfigProjectSettings
- Základní operace ConsoleExec
- Základní operace HotReload
- Základní operace LevelCreateLoadSave
- Základní operace LiveCoding
- Základní operace LogMessageLog
- Základní operace Overview
- Základní operace PIE NewProcessLauncher
- Základní operace PIE ParamsNetMode
- Základní operace PIE PauseResumeLateJoin
- Základní operace PIE PlayFromHere
- Základní operace PIE PlayMenuNetMode
- Základní operace PIE PlayMenuPlayerLocation
- Základní operace PIE PlayMenuPreview
- Základní operace PIE PlayMenuQuickLaunch
- Základní operace PIE PlayMenuViewport
- Základní operace PIE SIE
- Základní operace PIE StartStop
- Základní operace PIE WorldLifecycle
- Základní operace ScreenshotHighRes
- Základní operace SourceControl
- Základní operace WorldSettings

> Tento plán uvádí pouze zobrazované názvy projektů; přesná data o postupu vycházejí z nejnovějšího snímku sběru materiálů.

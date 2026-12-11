# Plán vývoje ForgeMind

Tento plán ukazuje postup vývoje možností generování assetů ve ForgeMind, rozdělený podle oblastí a stavů, a je aktualizován s postupem vývoje. Zdroj dat: snímek materiálů z kroku 3 (provedeno 2026-12-07).

## Přehled

| Stav | Počet |
| --- | ---: |
| Dokončeno | 173 |
| Ve vývoji | 6 |
| Plánováno | 72 |
| Celkem | 251 |

## Podle oblastí

| Oblast | Dokončeno | Ve vývoji | Plánováno |
| --- | ---: | ---: | ---: |
| Blueprint | 73 | 0 | 0 |
| Materiál | 55 | 0 | 0 |
| UMG | 19 | 0 | 0 |
| Modelování postav | 0 | 0 | 19 |
| Modelování hard surface | 0 | 0 | 19 |
| Tvorba obrázků | 0 | 0 | 22 |
| Infrastruktura | 26 | 6 | 12 |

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

### Plánováno (19)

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

### Plánováno (19)

- Hard Surface režim úprav v UE
- Hard Surface array
- Hard Surface bevel
- Hard Surface boolean
- Hard Surface bridge
- Hard Surface kanonický IR a konvence A/B
- Hard Surface create
- Hard Surface deform
- Hard Surface extrude
- Hard Surface inset
- Hard Surface loop_cut
- Hard Surface merge
- Hard Surface mirror
- Hard Surface solidify
- Hard Surface subdivide
- Hard Surface transform
- Hard Surface primitiva a StaticMesh
- Hard Surface deklarace pipeline
- Hard Surface kombinovaná pipeline

## Tvorba obrázků

### Plánováno (22)

- Tvorba obrázků Blend
- Tvorba obrázků ChannelPack
- Tvorba obrázků DrawEllipse
- Tvorba obrázků DrawLine
- Tvorba obrázků DrawPolygon
- Tvorba obrázků DrawRect
- Tvorba obrázků DrawTriangle
- Tvorba obrázků FillRect
- Tvorba obrázků Gradient
- Tvorba obrázků HeightField
- Tvorba obrázků HeightToNormal
- Tvorba obrázků Map
- Tvorba obrázků Noise
- Tvorba obrázků PoissonScatter
- Tvorba obrázků Source
- Tvorba obrázků Text
- Tvorba obrázků režim úprav v UE
- Tvorba obrázků Voronoi
- Tvorba obrázků kanonický IR a konvence A/B
- Tvorba obrázků texture2d a texture_set
- Tvorba obrázků plátno a nastavení výstupu
- Tvorba obrázků kombinovaná pipeline

## Infrastruktura

### Dokončeno (26)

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
- Základní operace PIE SIE
- Základní operace PIE StartStop
- Základní operace PIE WorldLifecycle
- Základní operace ScreenshotHighRes
- Základní operace WorldSettings

### Ve vývoji (6)

- Základní operace SourceControl
- Základní operace PIE PlayMenuNetMode
- Základní operace PIE PlayMenuPlayerLocation
- Základní operace PIE PlayMenuPreview
- Základní operace PIE PlayMenuQuickLaunch
- Základní operace PIE PlayMenuViewport

### Plánováno (12)

- Základní operace ShaderCompile
- Základní operace Toolchain Archive
- Základní operace Toolchain BuildCookRun
- Základní operace Toolchain BuildGraphCook
- Základní operace Toolchain CookCommandLine
- Základní operace Toolchain CookOnTheFly
- Základní operace Toolchain CookParamsManifest
- Základní operace Toolchain DeployRun
- Základní operace Toolchain GlobalShaderCook
- Základní operace Toolchain Package
- Základní operace Toolchain RunUAT
- Základní operace Toolchain Stage

> Tento plán uvádí pouze zobrazované názvy projektů; přesná data o postupu vycházejí z nejnovějšího snímku sběru materiálů.

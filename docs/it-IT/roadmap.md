# Roadmap di sviluppo di ForgeMind

Questa roadmap mostra l'avanzamento delle capacità di generazione asset di ForgeMind, raggruppate per dominio e stato, e viene aggiornata con il procedere dello sviluppo. Fonte dei dati: snapshot dei materiali dello Step 3 (eseguito il 2026-12-07).

## Panoramica

| Stato | Quantità |
| --- | ---: |
| Completato | 173 |
| In sviluppo | 6 |
| Pianificato | 72 |
| Totale | 251 |

## Per dominio

| Dominio | Completato | In sviluppo | Pianificato |
| --- | ---: | ---: | ---: |
| Blueprint | 73 | 0 | 0 |
| Materiale | 55 | 0 | 0 |
| UMG | 19 | 0 | 0 |
| Modellazione personaggi | 0 | 0 | 19 |
| Modellazione hard surface | 0 | 0 | 19 |
| Creazione di immagini | 0 | 0 | 22 |
| Infrastruttura | 26 | 6 | 12 |

## Blueprint

### Completato (73)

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
- Blueprint ciclo for
- Blueprint ramo if
- Blueprint ciclo while
- Blueprint eventi
- Blueprint dispatcher di eventi
- Blueprint streaming dei livelli
- Blueprint blueprint di livello
- Blueprint funzione
- Blueprint libreria di funzioni
- Blueprint materiale dinamico
- Blueprint variabile
- Blueprint salvataggio partita
- Blueprint macro
- Blueprint libreria di macro
- Blueprint timer
- Blueprint variabile locale
- Blueprint interpolazione
- Blueprint creazione oggetto
- Blueprint script di costruzione
- Blueprint chiamata alla classe padre
- Blueprint binding evento di istanza
- Blueprint disegno di debug
- Blueprint nodo di selezione
- Blueprint RuntimeComponent

## Materiale

### Completato (55)

- Materiale Material ARCamera
- Materiale Material ArcTrigLog
- Materiale Material Arithmetic
- Materiale Material ArithmeticExtra
- Materiale Material Attributes
- Materiale Material CameraEffects
- Materiale Material CollectionPerInstance
- Materiale Material Compare
- Materiale Material ComponentMask
- Materiale Material Constant
- Materiale Material ControlFlowCustom
- Materiale Material CoordinateTransform
- Materiale Material CullFadeLocals
- Materiale Material CustomHlsl
- Materiale Material CustomNormalOutputs
- Materiale Material Decal
- Materiale Material DistanceField
- Materiale Material FontTextureTools
- Materiale Material Function
- Materiale Material Hair
- Materiale Material HairStrata
- Materiale Material If
- Materiale Material Interpolation
- Materiale Material Landscape
- Materiale Material LayersAndChannelMask
- Materiale Material LightVector
- Materiale Material MathFunctions
- Materiale Material MiscMath
- Materiale Material MiscTwo
- Materiale Material Noise
- Materiale Material NormalAndDepth
- Materiale Material ParamsExtra
- Materiale Material ParticleExpressions
- Materiale Material ParticleExtra
- Materiale Material PreSkinnedSources
- Materiale Material ReplaceSwitch
- Materiale Material ReplaceSwitchExtra
- Materiale Material RuntimeVirtualTexture
- Materiale Material ScalarParam
- Materiale Material SceneTextures
- Materiale Material SkyAtmosphere
- Materiale Material SpaceVectorBasics
- Materiale Material SpecialMath
- Materiale Material SpeedTree
- Materiale Material StaticBool
- Materiale Material Switches
- Materiale Material TextureObject
- Materiale Material TextureSampling
- Materiale Material TimeAndScene
- Materiale Material Transform
- Materiale Material VectorOperations
- Materiale Material VectorParameter
- Materiale Material VertexAndInterpolator
- Materiale Material VolumeCloud
- Materiale Material WorldPosition

## UMG

### Completato (19)

- UMG tipi di patch e semantica degli errori
- UMG animazione dei widget
- UMG binding di eventi e delegate
- UMG livelli e classi generate
- UMG commutatori, slot denominati e riferimenti tra blueprint
- UMG immagini, bordi e spaziature
- UMG liste, alberi e viste a riquadri
- UMG dimensioni, scalatura e contenitori di ritenzione
- UMG pulsanti, caselle e slider
- UMG a capo e contenitori a scorrimento
- UMG widget di testo
- UMG famiglie di widget speciali
- UMG layout canvas e ancoraggi
- UMG contenitori a scatola
- UMG scene composite e batch trasversali
- UMG contenitori a griglia e sovrapposizione
- UMG dichiarazione degli asset e CRUD
- UMG barre di avanzamento, input numerico e menu a tendina
- UMG proprietà comuni e visibilità

## Modellazione personaggi

### Pianificato (19)

- Modellazione personaggi mascella, guance e orecchie
- Modellazione personaggi profili di corporatura e quote ormonali
- Modellazione personaggi isomorfismo bidirezionale e determinismo
- Modellazione personaggi differenze della mesh di base e livelli di verifica
- Modellazione personaggi forma della testa, fronte, sopracciglia e collo
- Modellazione personaggi pose ed espressioni
- Modellazione personaggi macroparametri e alberi dei pesi
- Modellazione personaggi simmetria e asimmetria
- Modellazione personaggi calcolo inverso delle misure e rilevamenti
- Modellazione personaggi braccia e mani
- Modellazione personaggi occhi
- Modellazione personaggi centroidi etnici e tonalità della pelle
- Modellazione personaggi torace e caratteri sessuali
- Modellazione personaggi gambe, ginocchia e piedi
- Modellazione personaggi dichiarazione degli asset e CRUD
- Modellazione personaggi torso, vita e bacino
- Modellazione personaggi accessori e abbigliamento
- Modellazione personaggi scheletro, pesi, suddivisione ed esportazione
- Modellazione personaggi naso e labbra

## Modellazione hard surface

### Pianificato (19)

- Hard Surface modalità editor UE
- Hard Surface array
- Hard Surface bevel
- Hard Surface boolean
- Hard Surface bridge
- Hard Surface IR canonico e convenzione A/B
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
- Hard Surface primitive e StaticMesh
- Hard Surface dichiarazione della pipeline
- Hard Surface pipeline combinata

## Creazione di immagini

### Pianificato (22)

- Creazione di immagini Blend
- Creazione di immagini ChannelPack
- Creazione di immagini DrawEllipse
- Creazione di immagini DrawLine
- Creazione di immagini DrawPolygon
- Creazione di immagini DrawRect
- Creazione di immagini DrawTriangle
- Creazione di immagini FillRect
- Creazione di immagini Gradient
- Creazione di immagini HeightField
- Creazione di immagini HeightToNormal
- Creazione di immagini Map
- Creazione di immagini Noise
- Creazione di immagini PoissonScatter
- Creazione di immagini Source
- Creazione di immagini Text
- Creazione di immagini modalità editor UE
- Creazione di immagini Voronoi
- Creazione di immagini IR canonico e convenzione A/B
- Creazione di immagini texture2d e texture_set
- Creazione di immagini tela e impostazioni di output
- Creazione di immagini pipeline combinata

## Infrastruttura

### Completato (26)

- Fondamenti del motore Engine List
- Operazioni di base ActorSelectionTransform
- Operazioni di base ActorSpawnDestroyDuplicate
- Operazioni di base AssetDuplicateDeleteRename
- Operazioni di base AssetImportExport
- Operazioni di base AssetMetadataReferencers
- Operazioni di base AssetQueryAndLoad
- Operazioni di base AssetSave
- Operazioni di base AutomationDriver
- Operazioni di base AutomationTestEntry
- Operazioni di base ConfigProjectSettings
- Operazioni di base ConsoleExec
- Operazioni di base HotReload
- Operazioni di base LevelCreateLoadSave
- Operazioni di base LiveCoding
- Operazioni di base LogMessageLog
- Operazioni di base Overview
- Operazioni di base PIE NewProcessLauncher
- Operazioni di base PIE ParamsNetMode
- Operazioni di base PIE PauseResumeLateJoin
- Operazioni di base PIE PlayFromHere
- Operazioni di base PIE SIE
- Operazioni di base PIE StartStop
- Operazioni di base PIE WorldLifecycle
- Operazioni di base ScreenshotHighRes
- Operazioni di base WorldSettings

### In sviluppo (6)

- Operazioni di base SourceControl
- Operazioni di base PIE PlayMenuNetMode
- Operazioni di base PIE PlayMenuPlayerLocation
- Operazioni di base PIE PlayMenuPreview
- Operazioni di base PIE PlayMenuQuickLaunch
- Operazioni di base PIE PlayMenuViewport

### Pianificato (12)

- Operazioni di base ShaderCompile
- Operazioni di base Toolchain Archive
- Operazioni di base Toolchain BuildCookRun
- Operazioni di base Toolchain BuildGraphCook
- Operazioni di base Toolchain CookCommandLine
- Operazioni di base Toolchain CookOnTheFly
- Operazioni di base Toolchain CookParamsManifest
- Operazioni di base Toolchain DeployRun
- Operazioni di base Toolchain GlobalShaderCook
- Operazioni di base Toolchain Package
- Operazioni di base Toolchain RunUAT
- Operazioni di base Toolchain Stage

> Questa roadmap elenca solo i nomi visualizzati dei progetti; i dati esatti di avanzamento seguono l'ultimo snapshot di raccolta.

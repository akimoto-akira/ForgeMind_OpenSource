# Roadmap di sviluppo di ForgeMind

Questa roadmap mostra l'avanzamento delle capacità di generazione asset di ForgeMind, raggruppate per dominio e stato, e viene aggiornata con il procedere dello sviluppo. Fonte dei dati: snapshot dei materiali dello Step 3 (eseguito il 2026-12-28).

## Panoramica

| Stato | Quantità |
| --- | ---: |
| Completato | 229 |
| In sviluppo | 1 |
| Pianificato | 45 |
| Totale | 275 |

## Per dominio

| Dominio | Completato | In sviluppo | Pianificato |
| --- | ---: | ---: | ---: |
| Blueprint | 73 | 0 | 0 |
| Materiale | 55 | 0 | 1 |
| UMG | 19 | 0 | 0 |
| Modellazione personaggi | 0 | 0 | 20 |
| Modellazione hard surface | 24 | 1 | 24 |
| Creazione di immagini | 26 | 0 | 0 |
| Infrastruttura | 32 | 0 | 0 |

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

### Pianificato (1)

- Materiale e aspetto concatenamento trasversale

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

### Pianificato (20)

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
- Modellazione personaggi realismo materiale e atmosfera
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

### Completato (24)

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

### In sviluppo (1)

- Hard Surface Modeling LargeArchitecture

### Pianificato (24)

- Hard Surface Modeling IR canonico e convenzioni A/B
- Hard Surface Modeling Posizionamento nel livello
- Hard Surface Modeling Primitive · forme base
- Hard Surface Modeling Primitive · parti ingegneristiche
- Hard Surface Modeling Primitive · profili e facce
- Hard Surface Modeling Modalità modifica UE
- Hard Surface Modeling UV e normali
- Hard Surface Modeling Smusso e selezione dei bordi
- Hard Surface Modeling Trasformazione
- Hard Surface Modeling Scena e istanze
- Hard Surface Modeling Guscio e suddivisione
- Hard Surface Modeling Grande architettura (insieme)
- Hard Surface Modeling Grandi oggetti (insieme)
- Hard Surface Modeling Booleano
- Hard Surface Modeling Deformazione e ispessimento
- Hard Surface Modeling Estrusione e inset
- Hard Surface Modeling Curve e sweep
- Hard Surface Modeling Materiale
- Hard Surface Modeling Interrogazione
- Hard Surface Modeling Vincoli spaziali
- Hard Surface Modeling Elaborazione mesh e importazione
- Hard Surface Modeling Dichiarazione asset e CRUD
- Hard Surface Modeling Specchio
- Hard Surface Modeling Serie (array)

## Creazione di immagini

### Completato (26)

- Creazione di immagini AssetTypes
- Creazione di immagini BarSliderTextures
- Creazione di immagini Blend
- Creazione di immagini CanonicalIr
- Creazione di immagini CanvasOutput
- Creazione di immagini ChannelPack
- Creazione di immagini CombinedPipeline
- Creazione di immagini ContainerInputTextures
- Creazione di immagini ControlStateTextures
- Creazione di immagini DrawEllipse
- Creazione di immagini DrawLine
- Creazione di immagini DrawPolygon
- Creazione di immagini DrawRect
- Creazione di immagini DrawTriangle
- Creazione di immagini EditorMode
- Creazione di immagini FillRect
- Creazione di immagini Gradient
- Creazione di immagini HeightField
- Creazione di immagini HeightToNormal
- Creazione di immagini Map
- Creazione di immagini Noise
- Creazione di immagini PoissonScatter
- Creazione di immagini Source
- Creazione di immagini Text
- Creazione di immagini TextureExport
- Creazione di immagini Voronoi

## Infrastruttura

### Completato (32)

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
- Operazioni di base PIE PlayMenuNetMode
- Operazioni di base PIE PlayMenuPlayerLocation
- Operazioni di base PIE PlayMenuPreview
- Operazioni di base PIE PlayMenuQuickLaunch
- Operazioni di base PIE PlayMenuViewport
- Operazioni di base PIE SIE
- Operazioni di base PIE StartStop
- Operazioni di base PIE WorldLifecycle
- Operazioni di base ScreenshotHighRes
- Operazioni di base SourceControl
- Operazioni di base WorldSettings

> Questa roadmap elenca solo i nomi visualizzati dei progetti; i dati esatti di avanzamento seguono l'ultimo snapshot di raccolta.

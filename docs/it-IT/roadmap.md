# Roadmap di sviluppo di ForgeMind

Questa roadmap mostra l'avanzamento delle capacità di generazione asset di ForgeMind, raggruppate per dominio e stato, e viene aggiornata con il procedere dello sviluppo. Fonte dei dati: snapshot dei materiali dello Step 3 (eseguito il 2026-11-23).

## Panoramica

| Stato | Quantità |
| --- | ---: |
| Completato | 127 |
| In sviluppo | 12 |
| Pianificato | 56 |
| Totale | 195 |

## Per dominio

| Dominio | Completato | In sviluppo | Pianificato |
| --- | ---: | ---: | ---: |
| Blueprint | 72 | 1 | 0 |
| Materiale | 55 | 0 | 0 |
| UMG | 0 | 0 | 19 |
| Modellazione personaggi | 0 | 0 | 19 |
| Modellazione hard surface | 0 | 0 | 18 |
| Infrastruttura | 0 | 11 | 0 |

## Blueprint

### Completato (72)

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

### In sviluppo (1)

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

### Pianificato (19)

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

### Pianificato (18)

- Hard Surface array
- Hard Surface bevel
- Hard Surface boolean
- Hard Surface bridge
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
- Hard Surface posizionamento nel livello / posizionamento massivo
- Hard Surface creazione di primitive e output StaticMesh
- Hard Surface pipeline di operazioni combinate
- Hard Surface dichiarazione della pipeline

## Infrastruttura

### In sviluppo (11)

- Fondamenti del motore Engine List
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

> Questa roadmap elenca solo i nomi visualizzati dei progetti; i dati esatti di avanzamento seguono l'ultimo snapshot di raccolta.

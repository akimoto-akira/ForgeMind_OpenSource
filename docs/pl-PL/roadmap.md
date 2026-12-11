# Plan rozwoju ForgeMind

Ten plan pokazuje postęp prac nad możliwościami generowania assetów w ForgeMind, pogrupowany według dziedzin i statusów, i jest aktualizowany wraz z rozwojem projektu. Źródło danych: migawka materiałów z kroku 3 (wykonano 2026-12-07).

## Przegląd

| Status | Liczba |
| --- | ---: |
| Ukończone | 173 |
| W toku | 6 |
| Planowane | 72 |
| Razem | 251 |

## Według dziedzin

| Dziedzina | Ukończone | W toku | Planowane |
| --- | ---: | ---: | ---: |
| Blueprint | 73 | 0 | 0 |
| Materiał | 55 | 0 | 0 |
| UMG | 19 | 0 | 0 |
| Modelowanie postaci | 0 | 0 | 19 |
| Modelowanie hard surface | 0 | 0 | 19 |
| Tworzenie obrazów | 0 | 0 | 22 |
| Infrastruktura | 26 | 6 | 12 |

## Blueprint

### Ukończone (73)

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
- Blueprint pętla for
- Blueprint rozgałęzienie if
- Blueprint pętla while
- Blueprint zdarzenia
- Blueprint dyspozytor zdarzeń
- Blueprint strumieniowanie poziomów
- Blueprint blueprint poziomu
- Blueprint funkcja
- Blueprint biblioteka funkcji
- Blueprint materiał dynamiczny
- Blueprint zmienna
- Blueprint zapis gry
- Blueprint makro
- Blueprint biblioteka makr
- Blueprint timer
- Blueprint zmienna lokalna
- Blueprint interpolacja
- Blueprint tworzenie obiektu
- Blueprint skrypt konstrukcji
- Blueprint wywołanie klasy nadrzędnej
- Blueprint wiązanie zdarzenia instancji
- Blueprint rysowanie debugowe
- Blueprint węzeł wyboru
- Blueprint RuntimeComponent

## Materiał

### Ukończone (55)

- Materiał Material ARCamera
- Materiał Material ArcTrigLog
- Materiał Material Arithmetic
- Materiał Material ArithmeticExtra
- Materiał Material Attributes
- Materiał Material CameraEffects
- Materiał Material CollectionPerInstance
- Materiał Material Compare
- Materiał Material ComponentMask
- Materiał Material Constant
- Materiał Material ControlFlowCustom
- Materiał Material CoordinateTransform
- Materiał Material CullFadeLocals
- Materiał Material CustomHlsl
- Materiał Material CustomNormalOutputs
- Materiał Material Decal
- Materiał Material DistanceField
- Materiał Material FontTextureTools
- Materiał Material Function
- Materiał Material Hair
- Materiał Material HairStrata
- Materiał Material If
- Materiał Material Interpolation
- Materiał Material Landscape
- Materiał Material LayersAndChannelMask
- Materiał Material LightVector
- Materiał Material MathFunctions
- Materiał Material MiscMath
- Materiał Material MiscTwo
- Materiał Material Noise
- Materiał Material NormalAndDepth
- Materiał Material ParamsExtra
- Materiał Material ParticleExpressions
- Materiał Material ParticleExtra
- Materiał Material PreSkinnedSources
- Materiał Material ReplaceSwitch
- Materiał Material ReplaceSwitchExtra
- Materiał Material RuntimeVirtualTexture
- Materiał Material ScalarParam
- Materiał Material SceneTextures
- Materiał Material SkyAtmosphere
- Materiał Material SpaceVectorBasics
- Materiał Material SpecialMath
- Materiał Material SpeedTree
- Materiał Material StaticBool
- Materiał Material Switches
- Materiał Material TextureObject
- Materiał Material TextureSampling
- Materiał Material TimeAndScene
- Materiał Material Transform
- Materiał Material VectorOperations
- Materiał Material VectorParameter
- Materiał Material VertexAndInterpolator
- Materiał Material VolumeCloud
- Materiał Material WorldPosition

## UMG

### Ukończone (19)

- UMG typy patchy i semantyka błędów
- UMG animacja widgetów
- UMG wiązanie zdarzeń i delegatów
- UMG warstwy i generowane klasy
- UMG przełączniki, nazwane sloty i odwołania między blueprintami
- UMG obrazy, obramowania i odstępy
- UMG listy, drzewa i widoki kafelkowe
- UMG rozmiary, skalowanie i kontenery retencji
- UMG przyciski, pola wyboru i suwaki
- UMG zawijanie i kontenery przewijania
- UMG widgety tekstowe
- UMG rodziny widgetów specjalnych
- UMG układ canvas i kotwice
- UMG kontenery pudełkowe
- UMG sceny złożone i partie międzyobszarowe
- UMG kontenery siatki i nakładki
- UMG deklaracja assetów i CRUD
- UMG paski postępu, wprowadzanie liczb i listy rozwijane
- UMG wspólne właściwości i widoczność

## Modelowanie postaci

### Planowane (19)

- Modelowanie postaci szczęka, policzki i uszy
- Modelowanie postaci profile sylwetki i udziały hormonalne
- Modelowanie postaci izomorfizm dwukierunkowy i determinizm
- Modelowanie postaci różnice siatki bazowej i poziomy weryfikacji
- Modelowanie postaci kształt głowy, czoło, brwi i szyja
- Modelowanie postaci pozy i mimika
- Modelowanie postaci makroparametry i drzewa wag
- Modelowanie postaci symetria i asymetria
- Modelowanie postaci odwrotne wyliczanie wymiarów i pomiary
- Modelowanie postaci ramiona i dłonie
- Modelowanie postaci oczy
- Modelowanie postaci centroidy etniczne i odcień skóry
- Modelowanie postaci klatka piersiowa i cechy płciowe
- Modelowanie postaci nogi, kolana i stopy
- Modelowanie postaci deklaracja assetów i CRUD
- Modelowanie postaci tułów, talia i miednica
- Modelowanie postaci dodatki i odzież
- Modelowanie postaci szkielet, wagi, podział i eksport
- Modelowanie postaci nos i usta

## Modelowanie hard surface

### Planowane (19)

- Hard Surface tryb edycji UE
- Hard Surface array
- Hard Surface bevel
- Hard Surface boolean
- Hard Surface bridge
- Hard Surface kanoniczny IR i konwencja A/B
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
- Hard Surface prymitywy i StaticMesh
- Hard Surface deklaracja potoku
- Hard Surface potok łączony

## Tworzenie obrazów

### Planowane (22)

- Tworzenie obrazów Blend
- Tworzenie obrazów ChannelPack
- Tworzenie obrazów DrawEllipse
- Tworzenie obrazów DrawLine
- Tworzenie obrazów DrawPolygon
- Tworzenie obrazów DrawRect
- Tworzenie obrazów DrawTriangle
- Tworzenie obrazów FillRect
- Tworzenie obrazów Gradient
- Tworzenie obrazów HeightField
- Tworzenie obrazów HeightToNormal
- Tworzenie obrazów Map
- Tworzenie obrazów Noise
- Tworzenie obrazów PoissonScatter
- Tworzenie obrazów Source
- Tworzenie obrazów Text
- Tworzenie obrazów tryb edycji UE
- Tworzenie obrazów Voronoi
- Tworzenie obrazów kanoniczny IR i konwencja A/B
- Tworzenie obrazów texture2d i texture_set
- Tworzenie obrazów kanwa i ustawienia wyjścia
- Tworzenie obrazów potok łączony

## Infrastruktura

### Ukończone (26)

- Podstawy silnika Engine List
- Podstawowe operacje ActorSelectionTransform
- Podstawowe operacje ActorSpawnDestroyDuplicate
- Podstawowe operacje AssetDuplicateDeleteRename
- Podstawowe operacje AssetImportExport
- Podstawowe operacje AssetMetadataReferencers
- Podstawowe operacje AssetQueryAndLoad
- Podstawowe operacje AssetSave
- Podstawowe operacje AutomationDriver
- Podstawowe operacje AutomationTestEntry
- Podstawowe operacje ConfigProjectSettings
- Podstawowe operacje ConsoleExec
- Podstawowe operacje HotReload
- Podstawowe operacje LevelCreateLoadSave
- Podstawowe operacje LiveCoding
- Podstawowe operacje LogMessageLog
- Podstawowe operacje Overview
- Podstawowe operacje PIE NewProcessLauncher
- Podstawowe operacje PIE ParamsNetMode
- Podstawowe operacje PIE PauseResumeLateJoin
- Podstawowe operacje PIE PlayFromHere
- Podstawowe operacje PIE SIE
- Podstawowe operacje PIE StartStop
- Podstawowe operacje PIE WorldLifecycle
- Podstawowe operacje ScreenshotHighRes
- Podstawowe operacje WorldSettings

### W toku (6)

- Podstawowe operacje SourceControl
- Podstawowe operacje PIE PlayMenuNetMode
- Podstawowe operacje PIE PlayMenuPlayerLocation
- Podstawowe operacje PIE PlayMenuPreview
- Podstawowe operacje PIE PlayMenuQuickLaunch
- Podstawowe operacje PIE PlayMenuViewport

### Planowane (12)

- Podstawowe operacje ShaderCompile
- Podstawowe operacje Toolchain Archive
- Podstawowe operacje Toolchain BuildCookRun
- Podstawowe operacje Toolchain BuildGraphCook
- Podstawowe operacje Toolchain CookCommandLine
- Podstawowe operacje Toolchain CookOnTheFly
- Podstawowe operacje Toolchain CookParamsManifest
- Podstawowe operacje Toolchain DeployRun
- Podstawowe operacje Toolchain GlobalShaderCook
- Podstawowe operacje Toolchain Package
- Podstawowe operacje Toolchain RunUAT
- Podstawowe operacje Toolchain Stage

> Ten plan wymienia wyłącznie nazwy wyświetlane projektów; dokładne dane o postępie pochodzą z najnowszej migawki zbierania materiałów.

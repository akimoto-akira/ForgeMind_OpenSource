# ForgeMind — дорожная карта разработки

Здесь показан прогресс разработки возможностей генерации ассетов ForgeMind в разбивке по областям и статусам; документ обновляется по мере развития проекта. Источник данных: снимок материалов Step 3 (выполнен 2026-12-07).

## Обзор

| Статус | Количество |
| --- | ---: |
| Завершено | 173 |
| В разработке | 6 |
| Запланировано | 72 |
| Итого | 251 |

## По областям

| Область | Завершено | В разработке | Запланировано |
| --- | ---: | ---: | ---: |
| Блюпринты | 73 | 0 | 0 |
| Материалы | 55 | 0 | 0 |
| UMG | 19 | 0 | 0 |
| Моделирование персонажей | 0 | 0 | 19 |
| Хардсерфейс-моделирование | 0 | 0 | 19 |
| Создание изображений | 0 | 0 | 22 |
| Инфраструктура | 26 | 6 | 12 |

## Блюпринты

### Завершено (73)

- Блюпринт ArrayOps
- Блюпринт AsyncLoad
- Блюпринт Audio
- Блюпринт Bitmask
- Блюпринт Camera
- Блюпринт Cast
- Блюпринт CharacterMove
- Блюпринт ClassDefault
- Блюпринт Collision
- Блюпринт Component
- Блюпринт ContainerMapSet
- Блюпринт Curve
- Блюпринт DataAsset
- Блюпринт DataTable
- Блюпринт Delay
- Блюпринт DelegateBind
- Блюпринт Destroy
- Блюпринт Ease
- Блюпринт EditableVar
- Блюпринт EnhancedInput
- Блюпринт Enum
- Блюпринт EnumForEach
- Блюпринт FlowControl
- Блюпринт Gate
- Блюпринт Inherit
- Блюпринт Input
- Блюпринт Interface
- Блюпринт LineTrace
- Блюпринт Math
- Блюпринт MathExpr
- Блюпринт NetReplication
- Блюпринт Operator
- Блюпринт Particle
- Блюпринт Physics
- Блюпринт PredictProjectile
- Блюпринт Random
- Блюпринт Reference
- Блюпринт Rotation
- Блюпринт Select
- Блюпринт ShapeTrace
- Блюпринт SoftRef
- Блюпринт SpawnActor
- Блюпринт Spline
- Блюпринт Struct
- Блюпринт Subsystem
- Блюпринт Text
- Блюпринт Timeline
- Блюпринт Transform
- Блюпринт Vector
- Блюпринт цикл for
- Блюпринт ветвление if
- Блюпринт цикл while
- Блюпринт события
- Блюпринт диспетчер событий
- Блюпринт потоковая загрузка уровней
- Блюпринт блюпринт уровня
- Блюпринт функция
- Блюпринт библиотека функций
- Блюпринт динамический материал
- Блюпринт переменная
- Блюпринт сохранение игры
- Блюпринт макрос
- Блюпринт библиотека макросов
- Блюпринт таймер
- Блюпринт локальная переменная
- Блюпринт интерполяция
- Блюпринт создание объекта
- Блюпринт скрипт конструктора
- Блюпринт вызов родительского класса
- Блюпринт привязка события экземпляра
- Блюпринт отладочная отрисовка
- Блюпринт узел выбора
- Блюпринт RuntimeComponent

## Материалы

### Завершено (55)

- Материал Material ARCamera
- Материал Material ArcTrigLog
- Материал Material Arithmetic
- Материал Material ArithmeticExtra
- Материал Material Attributes
- Материал Material CameraEffects
- Материал Material CollectionPerInstance
- Материал Material Compare
- Материал Material ComponentMask
- Материал Material Constant
- Материал Material ControlFlowCustom
- Материал Material CoordinateTransform
- Материал Material CullFadeLocals
- Материал Material CustomHlsl
- Материал Material CustomNormalOutputs
- Материал Material Decal
- Материал Material DistanceField
- Материал Material FontTextureTools
- Материал Material Function
- Материал Material Hair
- Материал Material HairStrata
- Материал Material If
- Материал Material Interpolation
- Материал Material Landscape
- Материал Material LayersAndChannelMask
- Материал Material LightVector
- Материал Material MathFunctions
- Материал Material MiscMath
- Материал Material MiscTwo
- Материал Material Noise
- Материал Material NormalAndDepth
- Материал Material ParamsExtra
- Материал Material ParticleExpressions
- Материал Material ParticleExtra
- Материал Material PreSkinnedSources
- Материал Material ReplaceSwitch
- Материал Material ReplaceSwitchExtra
- Материал Material RuntimeVirtualTexture
- Материал Material ScalarParam
- Материал Material SceneTextures
- Материал Material SkyAtmosphere
- Материал Material SpaceVectorBasics
- Материал Material SpecialMath
- Материал Material SpeedTree
- Материал Material StaticBool
- Материал Material Switches
- Материал Material TextureObject
- Материал Material TextureSampling
- Материал Material TimeAndScene
- Материал Material Transform
- Материал Material VectorOperations
- Материал Material VectorParameter
- Материал Material VertexAndInterpolator
- Материал Material VolumeCloud
- Материал Material WorldPosition

## UMG

### Завершено (19)

- UMG типы патчей и семантика ошибок
- UMG анимация Widget
- UMG привязка событий и делегатов
- UMG слои и генерируемые классы
- UMG переключатели, именованные слоты и ссылки между блюпринтами
- UMG изображения, рамки и отступы
- UMG списки, деревья и плиточные представления
- UMG размеры, масштабирование и контейнеры-удерживатели
- UMG кнопки, флажки и ползунки
- UMG перенос и контейнеры прокрутки
- UMG текстовые виджеты
- UMG особые семейства виджетов
- UMG канвас и якорная разметка
- UMG контейнеры-коробки
- UMG составные сцены и сквозные пакеты
- UMG сетка и контейнеры-наложения
- UMG объявление ассетов и CRUD
- UMG индикаторы прогресса, числовой ввод и выпадающие списки
- UMG общие свойства и видимость

## Моделирование персонажей

### Запланировано (19)

- Моделирование персонажей челюсть, щёки и уши
- Моделирование персонажей профили телосложения и гормональные доли
- Моделирование персонажей двунаправленный изоморфизм и детерминизм
- Моделирование персонажей различия базового меша и уровни проверки
- Моделирование персонажей форма головы, лоб, брови и шея
- Моделирование персонажей позы и мимика
- Моделирование персонажей макропараметры и деревья весов
- Моделирование персонажей симметрия и асимметрия
- Моделирование персонажей обратный расчёт мер и измерения
- Моделирование персонажей руки и кисти
- Моделирование персонажей глаза
- Моделирование персонажей этнические центроиды и тон кожи
- Моделирование персонажей грудь и половые признаки
- Моделирование персонажей ноги, колени и стопы
- Моделирование персонажей объявление ассетов и CRUD
- Моделирование персонажей торс, талия и таз
- Моделирование персонажей дополнения и одежда
- Моделирование персонажей скелет, веса, подразбиение и экспорт
- Моделирование персонажей нос и губы

## Хардсерфейс-моделирование

### Запланировано (19)

- Хардсерфейс режим редактирования UE
- Хардсерфейс array
- Хардсерфейс bevel
- Хардсерфейс boolean
- Хардсерфейс bridge
- Хардсерфейс канонический IR и соглашение A/B
- Хардсерфейс create
- Хардсерфейс deform
- Хардсерфейс extrude
- Хардсерфейс inset
- Хардсерфейс loop_cut
- Хардсерфейс merge
- Хардсерфейс mirror
- Хардсерфейс solidify
- Хардсерфейс subdivide
- Хардсерфейс transform
- Хардсерфейс примитивы и StaticMesh
- Хардсерфейс объявление конвейера
- Хардсерфейс комбинированный конвейер

## Создание изображений

### Запланировано (22)

- Создание изображений Blend
- Создание изображений ChannelPack
- Создание изображений DrawEllipse
- Создание изображений DrawLine
- Создание изображений DrawPolygon
- Создание изображений DrawRect
- Создание изображений DrawTriangle
- Создание изображений FillRect
- Создание изображений Gradient
- Создание изображений HeightField
- Создание изображений HeightToNormal
- Создание изображений Map
- Создание изображений Noise
- Создание изображений PoissonScatter
- Создание изображений Source
- Создание изображений Text
- Создание изображений режим редактирования UE
- Создание изображений Voronoi
- Создание изображений канонический IR и соглашение A/B
- Создание изображений texture2d и texture_set
- Создание изображений холст и настройки вывода
- Создание изображений комбинированный конвейер

## Инфраструктура

### Завершено (26)

- Основы движка Engine List
- Базовые операции ActorSelectionTransform
- Базовые операции ActorSpawnDestroyDuplicate
- Базовые операции AssetDuplicateDeleteRename
- Базовые операции AssetImportExport
- Базовые операции AssetMetadataReferencers
- Базовые операции AssetQueryAndLoad
- Базовые операции AssetSave
- Базовые операции AutomationDriver
- Базовые операции AutomationTestEntry
- Базовые операции ConfigProjectSettings
- Базовые операции ConsoleExec
- Базовые операции HotReload
- Базовые операции LevelCreateLoadSave
- Базовые операции LiveCoding
- Базовые операции LogMessageLog
- Базовые операции Overview
- Базовые операции PIE NewProcessLauncher
- Базовые операции PIE ParamsNetMode
- Базовые операции PIE PauseResumeLateJoin
- Базовые операции PIE PlayFromHere
- Базовые операции PIE SIE
- Базовые операции PIE StartStop
- Базовые операции PIE WorldLifecycle
- Базовые операции ScreenshotHighRes
- Базовые операции WorldSettings

### В разработке (6)

- Базовые операции SourceControl
- Базовые операции PIE PlayMenuNetMode
- Базовые операции PIE PlayMenuPlayerLocation
- Базовые операции PIE PlayMenuPreview
- Базовые операции PIE PlayMenuQuickLaunch
- Базовые операции PIE PlayMenuViewport

### Запланировано (12)

- Базовые операции ShaderCompile
- Базовые операции Toolchain Archive
- Базовые операции Toolchain BuildCookRun
- Базовые операции Toolchain BuildGraphCook
- Базовые операции Toolchain CookCommandLine
- Базовые операции Toolchain CookOnTheFly
- Базовые операции Toolchain CookParamsManifest
- Базовые операции Toolchain DeployRun
- Базовые операции Toolchain GlobalShaderCook
- Базовые операции Toolchain Package
- Базовые операции Toolchain RunUAT
- Базовые операции Toolchain Stage

> В этой карте перечислены только отображаемые названия проектов; точные данные о прогрессе берутся из последнего снимка сбора материалов.

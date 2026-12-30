# ForgeMind — дорожная карта разработки

Здесь показан прогресс разработки возможностей генерации ассетов ForgeMind в разбивке по областям и статусам; документ обновляется по мере развития проекта. Источник данных: снимок материалов Step 3 (выполнен 2026-12-28).

## Обзор

| Статус | Количество |
| --- | ---: |
| Завершено | 229 |
| В разработке | 1 |
| Запланировано | 45 |
| Итого | 275 |

## По областям

| Область | Завершено | В разработке | Запланировано |
| --- | ---: | ---: | ---: |
| Блюпринты | 73 | 0 | 0 |
| Материалы | 55 | 0 | 1 |
| UMG | 19 | 0 | 0 |
| Моделирование персонажей | 0 | 0 | 20 |
| Хардсерфейс-моделирование | 24 | 1 | 24 |
| Создание изображений | 26 | 0 | 0 |
| Инфраструктура | 32 | 0 | 0 |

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

### Запланировано (1)

- Материал и внешний вид межобластная связка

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

### Запланировано (20)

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
- Моделирование персонажей реалистичность материалов и атмосфера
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

### Завершено (24)

- Хардсерфейс Modeling Array
- Хардсерфейс Modeling Assets
- Хардсерфейс Modeling Bevel
- Хардсерфейс Modeling Boolean
- Хардсерфейс Modeling Combo
- Хардсерфейс Modeling CurveSweep
- Хардсерфейс Modeling Deform
- Хардсерфейс Modeling EditMode
- Хардсерфейс Modeling ExtrudeInset
- Хардсерфейс Modeling IrAb
- Хардсерфейс Modeling LargeProp
- Хардсерфейс Modeling Material
- Хардсерфейс Modeling MeshProcess
- Хардсерфейс Modeling Mirror
- Хардсерфейс Modeling Placement
- Хардсерфейс Modeling PrimitiveBasic
- Хардсерфейс Modeling PrimitiveEngineering
- Хардсерфейс Modeling PrimitiveProfile
- Хардсерфейс Modeling Query
- Хардсерфейс Modeling Scene
- Хардсерфейс Modeling ShellSubdiv
- Хардсерфейс Modeling SpaceConstraint
- Хардсерфейс Modeling Transform
- Хардсерфейс Modeling UVNormals

### В разработке (1)

- Хардсерфейс Modeling LargeArchitecture

### Запланировано (24)

- Хардсерфейс Канонический IR и конвенции A/B
- Хардсерфейс Размещение на уровне
- Хардсерфейс Примитивы · базовые тела
- Хардсерфейс Примитивы · инженерные детали
- Хардсерфейс Примитивы · профили и грани
- Хардсерфейс Режим редактирования UE
- Хардсерфейс UV и нормали
- Хардсерфейс Фаска и выбор рёбер
- Хардсерфейс Трансформация
- Хардсерфейс Сцена и экземпляры
- Хардсерфейс Оболочка и подразбиение
- Хардсерфейс Крупная архитектура (комплекс)
- Хардсерфейс Крупный реквизит (комплекс)
- Хардсерфейс Булевы операции
- Хардсерфейс Деформация и утолщение
- Хардсерфейс Выдавливание и вставка
- Хардсерфейс Кривые и свипы
- Хардсерфейс Материал
- Хардсерфейс Запрос
- Хардсерфейс Пространственные ограничения
- Хардсерфейс Обработка сетки и импорт
- Хардсерфейс Объявление ассетов и CRUD
- Хардсерфейс Зеркало
- Хардсерфейс Массив

## Создание изображений

### Завершено (26)

- Создание изображений AssetTypes
- Создание изображений BarSliderTextures
- Создание изображений Blend
- Создание изображений CanonicalIr
- Создание изображений CanvasOutput
- Создание изображений ChannelPack
- Создание изображений CombinedPipeline
- Создание изображений ContainerInputTextures
- Создание изображений ControlStateTextures
- Создание изображений DrawEllipse
- Создание изображений DrawLine
- Создание изображений DrawPolygon
- Создание изображений DrawRect
- Создание изображений DrawTriangle
- Создание изображений EditorMode
- Создание изображений FillRect
- Создание изображений Gradient
- Создание изображений HeightField
- Создание изображений HeightToNormal
- Создание изображений Map
- Создание изображений Noise
- Создание изображений PoissonScatter
- Создание изображений Source
- Создание изображений Text
- Создание изображений TextureExport
- Создание изображений Voronoi

## Инфраструктура

### Завершено (32)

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
- Базовые операции PIE PlayMenuNetMode
- Базовые операции PIE PlayMenuPlayerLocation
- Базовые операции PIE PlayMenuPreview
- Базовые операции PIE PlayMenuQuickLaunch
- Базовые операции PIE PlayMenuViewport
- Базовые операции PIE SIE
- Базовые операции PIE StartStop
- Базовые операции PIE WorldLifecycle
- Базовые операции ScreenshotHighRes
- Базовые операции SourceControl
- Базовые операции WorldSettings

> В этой карте перечислены только отображаемые названия проектов; точные данные о прогрессе берутся из последнего снимка сбора материалов.

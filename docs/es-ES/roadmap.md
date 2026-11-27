# Hoja de ruta de desarrollo de ForgeMind

Esta hoja de ruta muestra el progreso de las capacidades de generación de assets de ForgeMind, agrupado por dominio y estado, y se actualiza conforme avanza el desarrollo. Fuente de datos: instantánea de materiales del paso 3 (ejecutada el 2026-11-23).

## Resumen

| Estado | Cantidad |
| --- | ---: |
| Completado | 127 |
| En desarrollo | 12 |
| Planificado | 56 |
| Total | 195 |

## Por dominio

| Dominio | Completado | En desarrollo | Planificado |
| --- | ---: | ---: | ---: |
| Blueprint | 72 | 1 | 0 |
| Material | 55 | 0 | 0 |
| UMG | 0 | 0 | 19 |
| Modelado de personajes | 0 | 0 | 19 |
| Modelado de superficies duras | 0 | 0 | 18 |
| Infraestructura | 0 | 11 | 0 |

## Blueprint

### Completado (72)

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
- Blueprint bucle for
- Blueprint rama if
- Blueprint bucle while
- Blueprint eventos
- Blueprint despachador de eventos
- Blueprint streaming de niveles
- Blueprint blueprint de nivel
- Blueprint función
- Blueprint biblioteca de funciones
- Blueprint material dinámico
- Blueprint variable
- Blueprint guardado de partida
- Blueprint macro
- Blueprint biblioteca de macros
- Blueprint temporizador
- Blueprint variable local
- Blueprint interpolación
- Blueprint creación de objeto
- Blueprint script de construcción
- Blueprint llamada a la clase padre
- Blueprint vinculación de evento de instancia
- Blueprint dibujo de depuración
- Blueprint nodo de selección

### En desarrollo (1)

- Blueprint RuntimeComponent

## Material

### Completado (55)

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

## UMG

### Planificado (19)

- UMG tipos de patch y semántica de errores
- UMG animación de widgets
- UMG vinculación de eventos y delegados
- UMG capas y clases generadas
- UMG conmutadores, slots con nombre y referencias entre blueprints
- UMG imágenes, bordes y espaciados
- UMG listas, árboles y vistas de mosaico
- UMG tamaños, escalado y contenedores de retención
- UMG botones, casillas y deslizadores
- UMG ajuste de línea y contenedores de desplazamiento
- UMG widgets de texto
- UMG familias de widgets especiales
- UMG diseño de canvas y anclajes
- UMG contenedores de caja
- UMG escenas compuestas y lotes transversales
- UMG contenedores de cuadrícula y superposición
- UMG declaración de assets y CRUD
- UMG barras de progreso, entrada numérica y desplegables
- UMG propiedades comunes y visibilidad

## Modelado de personajes

### Planificado (19)

- Modelado de personajes mandíbula, mejillas y orejas
- Modelado de personajes perfiles de complexión y proporciones hormonales
- Modelado de personajes isomorfismo bidireccional y determinismo
- Modelado de personajes diferencias de malla base y niveles de verificación
- Modelado de personajes forma de la cabeza, frente, cejas y cuello
- Modelado de personajes poses y expresiones
- Modelado de personajes macroparámetros y árboles de pesos
- Modelado de personajes simetría y asimetría
- Modelado de personajes cálculo inverso de medidas y mediciones
- Modelado de personajes brazos y manos
- Modelado de personajes ojos
- Modelado de personajes centroides étnicos y tono de piel
- Modelado de personajes pecho y caracteres sexuales
- Modelado de personajes piernas, rodillas y pies
- Modelado de personajes declaración de assets y CRUD
- Modelado de personajes torso, cintura y pelvis
- Modelado de personajes aditamentos y ropa
- Modelado de personajes esqueleto, pesos, subdivisión y exportación
- Modelado de personajes nariz y labios

## Modelado de superficies duras

### Planificado (18)

- Superficies duras array
- Superficies duras bevel
- Superficies duras boolean
- Superficies duras bridge
- Superficies duras create
- Superficies duras deform
- Superficies duras extrude
- Superficies duras inset
- Superficies duras loop_cut
- Superficies duras merge
- Superficies duras mirror
- Superficies duras solidify
- Superficies duras subdivide
- Superficies duras transform
- Superficies duras colocación en nivel / colocación masiva
- Superficies duras creación de primitivas y salida StaticMesh
- Superficies duras canalización de operaciones combinadas
- Superficies duras declaración de canalización

## Infraestructura

### En desarrollo (11)

- Fundamentos del motor Engine List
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

> Esta hoja de ruta solo enumera los nombres visibles de los proyectos; los datos exactos de progreso siguen la última instantánea de recopilación.

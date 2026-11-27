# Roteiro de desenvolvimento do ForgeMind

Este roteiro mostra o progresso das capacidades de geração de assets do ForgeMind, agrupado por domínio e estado, e é atualizado à medida que o desenvolvimento avança. Fonte dos dados: instantâneo de materiais do passo 3 (executado a 2026-11-23).

## Visão geral

| Estado | Quantidade |
| --- | ---: |
| Concluído | 127 |
| Em desenvolvimento | 12 |
| Planeado | 56 |
| Total | 195 |

## Por domínio

| Domínio | Concluído | Em desenvolvimento | Planeado |
| --- | ---: | ---: | ---: |
| Blueprint | 72 | 1 | 0 |
| Material | 55 | 0 | 0 |
| UMG | 0 | 0 | 19 |
| Modelação de personagens | 0 | 0 | 19 |
| Modelação hard surface | 0 | 0 | 18 |
| Infraestrutura | 0 | 11 | 0 |

## Blueprint

### Concluído (72)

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
- Blueprint ramificação if
- Blueprint ciclo while
- Blueprint eventos
- Blueprint despachante de eventos
- Blueprint streaming de níveis
- Blueprint blueprint de nível
- Blueprint função
- Blueprint biblioteca de funções
- Blueprint material dinâmico
- Blueprint variável
- Blueprint gravação de jogo
- Blueprint macro
- Blueprint biblioteca de macros
- Blueprint temporizador
- Blueprint variável local
- Blueprint interpolação
- Blueprint criação de objeto
- Blueprint script de construção
- Blueprint chamada à classe pai
- Blueprint vinculação de evento de instância
- Blueprint desenho de depuração
- Blueprint nó de seleção

### Em desenvolvimento (1)

- Blueprint RuntimeComponent

## Material

### Concluído (55)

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

### Planeado (19)

- UMG tipos de patch e semântica de erros
- UMG animação de widgets
- UMG vinculação de eventos e delegados
- UMG camadas e classes geradas
- UMG comutadores, slots nomeados e referências entre blueprints
- UMG imagens, limites e espaçamentos
- UMG listas, árvores e vistas em mosaico
- UMG tamanhos, escala e contentores de retenção
- UMG botões, caixas de seleção e deslizadores
- UMG quebra de linha e contentores de deslocamento
- UMG widgets de texto
- UMG famílias de widgets especiais
- UMG esquema canvas e âncoras
- UMG contentores de caixa
- UMG cenas compostas e lotes transversais
- UMG contentores de grelha e sobreposição
- UMG declaração de assets e CRUD
- UMG barras de progresso, entrada numérica e listas pendentes
- UMG propriedades comuns e visibilidade

## Modelação de personagens

### Planeado (19)

- Modelação de personagens mandíbula, bochechas e orelhas
- Modelação de personagens perfis de compleição e quotas hormonais
- Modelação de personagens isomorfismo bidirecional e determinismo
- Modelação de personagens diferenças de malha base e níveis de verificação
- Modelação de personagens forma da cabeça, testa, sobrancelhas e pescoço
- Modelação de personagens poses e expressões
- Modelação de personagens macroparâmetros e árvores de pesos
- Modelação de personagens simetria e assimetria
- Modelação de personagens cálculo inverso de medidas e medições
- Modelação de personagens braços e mãos
- Modelação de personagens olhos
- Modelação de personagens centroides étnicos e tom de pele
- Modelação de personagens peito e caracteres sexuais
- Modelação de personagens pernas, joelhos e pés
- Modelação de personagens declaração de assets e CRUD
- Modelação de personagens torso, cintura e bacia
- Modelação de personagens acessórios e vestuário
- Modelação de personagens esqueleto, pesos, subdivisão e exportação
- Modelação de personagens nariz e lábios

## Modelação hard surface

### Planeado (18)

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
- Hard Surface colocação no nível / colocação massiva
- Hard Surface criação de primitivas e saída StaticMesh
- Hard Surface pipeline de operações combinadas
- Hard Surface declaração de pipeline

## Infraestrutura

### Em desenvolvimento (11)

- Fundamentos do motor Engine List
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

> Este roteiro enumera apenas os nomes de apresentação dos projetos; os dados exatos de progresso seguem o instantâneo de recolha mais recente.

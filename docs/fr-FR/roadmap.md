# Feuille de route de développement ForgeMind

Cette feuille de route présente l'avancement des capacités de génération d'assets de ForgeMind, regroupé par domaine et par statut, et mise à jour au fil du développement. Source des données : instantané des matériaux de l'étape 3 (exécuté le 2026-12-21).

## Vue d'ensemble

| Statut | Nombre |
| --- | ---: |
| Terminé | 211 |
| En cours | 17 |
| Planifié | 21 |
| Total | 249 |

## Par domaine

| Domaine | Terminé | En cours | Planifié |
| --- | ---: | ---: | ---: |
| Blueprint | 73 | 0 | 0 |
| Matériau | 55 | 0 | 1 |
| UMG | 19 | 0 | 0 |
| Modélisation de personnages | 0 | 0 | 20 |
| Modélisation hard surface | 6 | 17 | 0 |
| Création d'images | 26 | 0 | 0 |
| Infrastructure | 32 | 0 | 0 |

## Blueprint

### Terminé (73)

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
- Blueprint boucle for
- Blueprint branchement if
- Blueprint boucle while
- Blueprint événements
- Blueprint répartiteur d'événements
- Blueprint streaming de niveau
- Blueprint blueprint de niveau
- Blueprint fonction
- Blueprint bibliothèque de fonctions
- Blueprint matériau dynamique
- Blueprint variable
- Blueprint sauvegarde de partie
- Blueprint macro
- Blueprint bibliothèque de macros
- Blueprint minuteur
- Blueprint variable locale
- Blueprint interpolation
- Blueprint création d'objet
- Blueprint script de construction
- Blueprint appel à la classe parente
- Blueprint liaison d'événement d'instance
- Blueprint dessin de débogage
- Blueprint nœud de sélection
- Blueprint RuntimeComponent

## Matériau

### Terminé (55)

- Matériau Material ARCamera
- Matériau Material ArcTrigLog
- Matériau Material Arithmetic
- Matériau Material ArithmeticExtra
- Matériau Material Attributes
- Matériau Material CameraEffects
- Matériau Material CollectionPerInstance
- Matériau Material Compare
- Matériau Material ComponentMask
- Matériau Material Constant
- Matériau Material ControlFlowCustom
- Matériau Material CoordinateTransform
- Matériau Material CullFadeLocals
- Matériau Material CustomHlsl
- Matériau Material CustomNormalOutputs
- Matériau Material Decal
- Matériau Material DistanceField
- Matériau Material FontTextureTools
- Matériau Material Function
- Matériau Material Hair
- Matériau Material HairStrata
- Matériau Material If
- Matériau Material Interpolation
- Matériau Material Landscape
- Matériau Material LayersAndChannelMask
- Matériau Material LightVector
- Matériau Material MathFunctions
- Matériau Material MiscMath
- Matériau Material MiscTwo
- Matériau Material Noise
- Matériau Material NormalAndDepth
- Matériau Material ParamsExtra
- Matériau Material ParticleExpressions
- Matériau Material ParticleExtra
- Matériau Material PreSkinnedSources
- Matériau Material ReplaceSwitch
- Matériau Material ReplaceSwitchExtra
- Matériau Material RuntimeVirtualTexture
- Matériau Material ScalarParam
- Matériau Material SceneTextures
- Matériau Material SkyAtmosphere
- Matériau Material SpaceVectorBasics
- Matériau Material SpecialMath
- Matériau Material SpeedTree
- Matériau Material StaticBool
- Matériau Material Switches
- Matériau Material TextureObject
- Matériau Material TextureSampling
- Matériau Material TimeAndScene
- Matériau Material Transform
- Matériau Material VectorOperations
- Matériau Material VectorParameter
- Matériau Material VertexAndInterpolator
- Matériau Material VolumeCloud
- Matériau Material WorldPosition

### Planifié (1)

- Matériau et apparence chaînage transversal

## UMG

### Terminé (19)

- UMG types de patch et sémantique des erreurs
- UMG animation de widget
- UMG liaison d'événements et de délégués
- UMG calques et classes générées
- UMG commutateurs, slots nommés et références inter-blueprints
- UMG images, bordures et espacements
- UMG listes, arbres et vues en tuiles
- UMG tailles, mise à l'échelle et conteneurs de rétention
- UMG boutons, cases à cocher et curseurs
- UMG retour à la ligne et conteneurs de défilement
- UMG widgets de texte
- UMG familles de widgets spécifiques
- UMG mise en page canvas et ancrages
- UMG conteneurs boîtes
- UMG scènes composites et lots transversaux
- UMG conteneurs grille et superposition
- UMG déclaration d'assets et CRUD
- UMG barres de progression, saisie numérique et listes déroulantes
- UMG propriétés communes et visibilité

## Modélisation de personnages

### Planifié (20)

- Modélisation de personnages mâchoire, joues et oreilles
- Modélisation de personnages profils de silhouette et parts hormonales
- Modélisation de personnages isomorphisme bidirectionnel et déterminisme
- Modélisation de personnages différences de maillage de base et niveaux de vérification
- Modélisation de personnages forme de la tête, front, sourcils et cou
- Modélisation de personnages poses et expressions
- Modélisation de personnages macro-paramètres et arbres de poids
- Modélisation de personnages symétrie et asymétrie
- Modélisation de personnages inversion des mesures et relevés
- Modélisation de personnages bras et mains
- Modélisation de personnages réalisme matériel et atmosphère
- Modélisation de personnages yeux
- Modélisation de personnages centroïdes ethniques et teint de peau
- Modélisation de personnages poitrine et caractères sexuels
- Modélisation de personnages jambes, genoux et pieds
- Modélisation de personnages déclaration d'assets et CRUD
- Modélisation de personnages torse, taille et bassin
- Modélisation de personnages attachements et vêtements
- Modélisation de personnages squelette, poids, subdivision et export
- Modélisation de personnages nez et lèvres

## Modélisation hard surface

### Terminé (6)

- Hard Surface Modeling EditMode
- Hard Surface Modeling IrAb
- Hard Surface Modeling Placement
- Hard Surface Modeling PrimitiveBasic
- Hard Surface Modeling PrimitiveEngineering
- Hard Surface Modeling UVNormals

### En cours (17)

- Hard Surface Modeling Array
- Hard Surface Modeling Bevel
- Hard Surface Modeling Boolean
- Hard Surface Modeling Combo
- Hard Surface Modeling Assets
- Hard Surface Modeling CurveSweep
- Hard Surface Modeling ExtrudeInset
- Hard Surface Modeling MeshProcess
- Hard Surface Modeling PrimitiveProfile
- Hard Surface Modeling Query
- Hard Surface Modeling Scene
- Hard Surface Modeling ShellSubdiv
- Hard Surface Modeling SpaceConstraint
- Hard Surface Modeling Deform
- Hard Surface Modeling Material
- Hard Surface Modeling Mirror
- Hard Surface Modeling Transform

## Création d'images

### Terminé (26)

- Création d'images AssetTypes
- Création d'images BarSliderTextures
- Création d'images Blend
- Création d'images CanonicalIr
- Création d'images CanvasOutput
- Création d'images ChannelPack
- Création d'images CombinedPipeline
- Création d'images ContainerInputTextures
- Création d'images ControlStateTextures
- Création d'images DrawEllipse
- Création d'images DrawLine
- Création d'images DrawPolygon
- Création d'images DrawRect
- Création d'images DrawTriangle
- Création d'images EditorMode
- Création d'images FillRect
- Création d'images Gradient
- Création d'images HeightField
- Création d'images HeightToNormal
- Création d'images Map
- Création d'images Noise
- Création d'images PoissonScatter
- Création d'images Source
- Création d'images Text
- Création d'images TextureExport
- Création d'images Voronoi

## Infrastructure

### Terminé (32)

- Fondations du moteur Engine List
- Opérations de base ActorSelectionTransform
- Opérations de base ActorSpawnDestroyDuplicate
- Opérations de base AssetDuplicateDeleteRename
- Opérations de base AssetImportExport
- Opérations de base AssetMetadataReferencers
- Opérations de base AssetQueryAndLoad
- Opérations de base AssetSave
- Opérations de base AutomationDriver
- Opérations de base AutomationTestEntry
- Opérations de base ConfigProjectSettings
- Opérations de base ConsoleExec
- Opérations de base HotReload
- Opérations de base LevelCreateLoadSave
- Opérations de base LiveCoding
- Opérations de base LogMessageLog
- Opérations de base Overview
- Opérations de base PIE NewProcessLauncher
- Opérations de base PIE ParamsNetMode
- Opérations de base PIE PauseResumeLateJoin
- Opérations de base PIE PlayFromHere
- Opérations de base PIE PlayMenuNetMode
- Opérations de base PIE PlayMenuPlayerLocation
- Opérations de base PIE PlayMenuPreview
- Opérations de base PIE PlayMenuQuickLaunch
- Opérations de base PIE PlayMenuViewport
- Opérations de base PIE SIE
- Opérations de base PIE StartStop
- Opérations de base PIE WorldLifecycle
- Opérations de base ScreenshotHighRes
- Opérations de base SourceControl
- Opérations de base WorldSettings

> Cette feuille de route ne liste que les noms d'affichage des projets ; les données de progression exactes suivent le dernier instantané de collecte.

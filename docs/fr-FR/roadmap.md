# Feuille de route de développement ForgeMind

Cette feuille de route présente l'avancement des capacités de génération d'assets de ForgeMind, regroupé par domaine et par statut, et mise à jour au fil du développement. Source des données : instantané des matériaux de l'étape 3 (exécuté le 2026-11-23).

## Vue d'ensemble

| Statut | Nombre |
| --- | ---: |
| Terminé | 127 |
| En cours | 12 |
| Planifié | 56 |
| Total | 195 |

## Par domaine

| Domaine | Terminé | En cours | Planifié |
| --- | ---: | ---: | ---: |
| Blueprint | 72 | 1 | 0 |
| Matériau | 55 | 0 | 0 |
| UMG | 0 | 0 | 19 |
| Modélisation de personnages | 0 | 0 | 19 |
| Modélisation hard surface | 0 | 0 | 18 |
| Infrastructure | 0 | 11 | 0 |

## Blueprint

### Terminé (72)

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

### En cours (1)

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

## UMG

### Planifié (19)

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

### Planifié (19)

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

### Planifié (18)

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
- Hard Surface placement de niveau / placement en lot
- Hard Surface création de primitives et sortie StaticMesh
- Hard Surface pipeline d'opérations combinées
- Hard Surface déclaration de pipeline

## Infrastructure

### En cours (11)

- Fondations du moteur Engine List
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

> Cette feuille de route ne liste que les noms d'affichage des projets ; les données de progression exactes suivent le dernier instantané de collecte.

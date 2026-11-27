# ForgeMind DSL (langage dédié)

> Ce document présente ce qu'est le ForgeMind DSL, comment il fonctionne et quel rôle il joue dans l'ensemble du système. Il s'adresse aux développeurs souhaitant comprendre ou utiliser le ForgeMind DSL.

---

## 1. Qu'est-ce que le DSL

**Le DSL (Domain-Specific Language, langage dédié)** est, dans ForgeMind, le **canal de code déclaratif** permettant à l'IA de créer / modifier en masse des assets de moteur de jeu.

Il permet à l'IA de décrire, dans un texte lisible proche de la syntaxe C#, les assets de moteur à créer ou modifier (Blueprints, matériaux, arbres de comportement, etc.), puis de les convertir via un traducteur en une représentation intermédiaire structurée (IR, Intermediate Representation), avant de les envoyer à l'éditeur du moteur pour application.

### 1.1 Modèle central

Comprendre le cœur du ForgeMind DSL revient à comprendre le pipeline suivant :

```
AI
  ↓  输出 DSL 字符串
DSL
  ↓  翻译器翻译
IR（中间表示）
  ↓  Bridge 传输
Companion（引擎适配器）
  ↓  应用
Engine Asset（引擎资产）
```

Ce pipeline se divise en deux phases :

- **Phase de traduction** (côté serveur MCP) : le texte DSL est traduit par le parseur en JSON IR. Le traducteur ne fait que de l'analyse syntaxique : il ne compile pas, ne résout pas les références externes et n'accède pas au disque. Toute erreur de traduction annule le lot entier et l'IR n'est pas envoyé au moteur.
- **Phase d'application** (côté moteur) : le Companion reçoit le JSON IR et applique asset par asset les opérations de création / mise à jour / suppression. L'échec d'un asset n'affecte pas les autres assets du même lot.

### 1.2 Relation entre DSL et MCP Action

Les capacités de pilotage par IA de ForgeMind proviennent de deux familles d'outils :

| Dimension | MCP Action | DSL |
|------|-----------|-----|
| Granularité | Contrôle précis d'une entité unique | Création / modification déclarative en masse |
| Exemple | Ajouter une variable, relier un câble | Créer tout un asset de Blueprint à partir d'un texte |
| Canal | Envoi direct au moteur via Bridge | Traduction préalable en IR, puis envoi via Bridge |
| Positionnement | Ajustement de détail | Construction de l'architecture d'ensemble |

Les deux sont **complémentaires** : le DSL prend en charge la construction en masse « à partir de rien », Action l'ajustement précis « de l'existant vers l'optimal ».

---

## 2. Place du DSL dans le système

```
┌─────────────┐   MCP   ┌──────────────────────────┐
│  AI 客户端    │ ◄────► │  ForgeMindServer（宿主）   │
└─────────────┘         │  • 接收 DSL 字符串           │
                        │  • 调用翻译器产出 IR          │
                        │  • 通过 Bridge 发送 IR       │
                        └────────────┬─────────────┘
                                     │ 本地 TCP 桥
                        ┌────────────▼─────────────┐
                        │  Companion（引擎适配器）    │
                        │  • 接收 IR                │
                        │  • 逐资产应用              │
                        │  • 编译 / 保存             │
                        └──────────────────────────┘
```


Place du DSL dans ForgeMind :
- l'IA produit le texte de déclaration DSL ;
- l'outil MCP `dsl` reçoit le texte et appelle le traducteur pour produire le JSON IR ;
- le JSON IR est envoyé via le bridge TCP à l'éditeur de moteur en ligne ;
- le Companion (adaptateur de moteur) l'applique dans l'éditeur et réalise la génération des assets.

---

## 3. Style syntaxique de base du DSL

Le DSL emprunte la forme syntaxique du C# mais **ne passe pas par le compilateur C#**. Il imite les habitudes d'écriture du C#, mais l'analyse sémantique interne au compilateur (vérification de types, résolution des surcharges, etc.) est prise en charge par le traducteur lui-même.

### 3.1 Structure d'un bloc de déclaration

Chaque bloc de déclaration DSL est une déclaration de classe de premier niveau (ou struct/enum) portant un `[Attribute]` :

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 变量、组件、函数等成员声明
}
```

### 3.2 Modes Create / Update / Delete

Tous les domaines prennent en charge les trois modes d'opération :

| Valeur de Mode | Signification | Charge utile |
|---------|------|------|
| `Create` | Créer un nouvel asset | `definition` (définition complète de l'asset) |
| `Update` | Modifier un asset existant | `patches` (tableau d'états cibles au niveau des membres) |
| `Delete` | Supprimer tout l'asset | `patches` vide |

**Exemple Create :**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```


**Exemple Update :**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // absent de l'asset → ajout
    [Variable(Category = "Stats")]
    float Health = 90f;                    // déjà présent dans l'asset → remplacement
    [Delete]                              // marquage de suppression
    float LegacyVariable;                  // → supprime le membre existant
}
```


Le type d'opération réel de Delete (add / replace / delete) est déduit par le Companion selon la présence ou non du membre dans l'asset cible et selon qu'il porte ou non `[Delete]`, et non par la déclaration DSL.

**Exemple Delete :**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```


### 3.3 Référencer d'autres assets — alias using

Le DSL prend en charge la syntaxe d'alias using, pour simplifier les références entre assets :

```csharp
// 文件级 using（对所有块生效）
using WoodTex = "/Game/Textures/T_Wood.uasset";

// 块内 using（仅该块有效）
[Blueprint(Path = "/Game/Chest/BP_GoldenChest", Mode = Create)]
public class BP_GoldenChest
{
    using GoldMat = "/Game/Materials/M_Gold.uasset";
    [Variable] MaterialInstance Mat = MaterialInstance(GoldMat);
}
```


Il s'agit d'une convention syntaxique du DSL : `using` permet de faire correspondre un identifiant à une chaîne de chemin d'asset, ce qui facilite les références dans la déclaration.

### 3.4 Références de type entre blocs

Outre le using explicite, le DSL prend en charge les références de type implicites entre blocs :

Si une déclaration de premier niveau est `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`, l'identifiant `BP_Hunter` peut être utilisé directement dans les blocs suivants ; il est automatiquement résolu vers le chemin d'asset `"/Game/AI/BP_Hunter"`.

### 3.5 Commentaires

Le DSL prend en charge les commentaires de style C# :
- `//` commentaire de ligne
- `/* */` commentaire de bloc

Les commentaires ne produisent aucune sortie IR.

---

## 4. IR (représentation intermédiaire)

L'IR est le produit intermédiaire de traduction entre le traducteur et le Companion : une description structurée de l'asset au format JSON. C'est le « langage pivot » entre le DSL et le moteur.

### 4.1 Batch IR et IR mono-asset

**Batch IR** (lot de plusieurs assets) :
```json
{
  "version": "5.6",
  "batch": true,
  "assets": [
    { "assetType": "blueprint", "path": "/Game/BP_A", "mode": "create", ... },
    { "assetType": "material",  "path": "/Game/M_Wood", "mode": "create", ... }
  ]
}
```


**IR mono-asset** :
```json
{
  "version": "5.6",
  "assetType": "blueprint",
  "path": "/Game/Blueprints/BP_Chest",
  "mode": "create",
  "compile": true,
  "save": false,
  "definition": { ... }
}
```


### 4.2 Description des champs de l'IR mono-asset

| Champ | Type | Description |
|------|------|------|
| `version` | string | Version du moteur (par exemple `"5.6"`), doit correspondre exactement à la version majeure du moteur |
| `assetType` | string | Type de domaine (déterminé par l'Attribute du bloc) |
| `path` | string | Chemin de l'asset (obligatoire) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | Compiler ou non après application (par défaut true) |
| `save` | bool | Enregistrer ou non sur le disque après application |
| `patches` | array | Obligatoire en mode update (état cible au niveau des membres, sans champ op) |
| `definition` | object | Obligatoire en mode create (définition complète de l'asset) |

> **Contraintes strictes entre mode et charge utile** : `mode=create` doit porter `definition` et ne doit pas comporter `patches` ; `mode=update` doit porter `patches` et ne doit pas comporter `definition` ; `mode=delete` porte `patches` vide. Toute incohérence constitue une charge utile invalide.

### 4.3 Symétrie bidirectionnelle

L'IR de ForgeMind utilise **la même structure de payload** dans le « sens écriture » (`apply_asset_ir`) et le « sens lecture » (`get_asset_ir`) :

| Sens | Commande | Valeur de `mode` |
|------|------|----------|
| Écriture | `apply_asset_ir` | `create` / `update` / `delete` |
| Lecture | `get_asset_ir` | `read` |

Cela permet à l'IA de « lire → modifier le mode → réécrire » le même IR, sans conversion de schéma.

---

## 5. Identification et routage des domaines

### 5.1 L'Attribute détermine le domaine

Chaque bloc de déclaration d'une chaîne DSL voit son type d'asset déterminé automatiquement par l'`[Attribute]` qu'il porte :

```csharp
[Blueprint(Path = "...")]          // → 蓝图翻译器 → assetType = "blueprint"
[Material(Path = "...")]           // → 材质翻译器 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 行为树翻译器 → assetType = "behavior_tree"
```


**Table de correspondance Attribute → assetType** (correspond une à une au `DomainMap` de `OpenSource\ForgeMindServer\DSL\ParserFactory.cs`, 28 entrées ; l'ordre du tableau suit l'ordre de déclaration dans le code source, les attributs spécifiques d'abord, les attributs génériques ensuite) :

| Attribute | assetType |
|-----------|-----------|
| `[WidgetBlueprint]` | `widget_blueprint` |
| `[AnimBlueprint]` | `anim_blueprint` |
| `[MaterialInstance]` | `material_instance_constant` |
| `[MaterialFunction]` | `material_function` |
| `[BehaviorTree]` | `behavior_tree` |
| `[Blackboard]` | `blackboard` |
| `[InputAction]` | `input_action` |
| `[InputMappingContext]` | `input_mapping_context` |
| `[NiagaraEmitter]` | `niagara_emitter` |
| `[NiagaraSystem]` | `niagara_system` |
| `[MetaSoundSource]` | `meta_sound_source` |
| `[ChaosSolver]` | `chaos_solver_actor` |
| `[GroomBinding]` | `groom_binding_asset` |
| `[Landscape]` | `landscape` |
| `[FoliageType]` | `foliage_type` |
| `[PhysicsAsset]` | `physics_asset` |
| `[PaperFlipbook]` | `paper_flipbook` |
| `[PaperTileMap]` | `paper_tile_map` |
| `[PaperSprite]` | `paper_sprite` |
| `[LevelSequence]` | `level_sequence` |
| `[Enum]` | `user_defined_enum` |
| `[Struct]` | `user_defined_struct` |
| `[Material]` | `material` |
| `[LevelBlueprint]` | `level_blueprint` |
| `[BlueprintFunctionLibrary]` | `blueprint_function_library` |
| `[MacroLibrary]` | `blueprint_macro_library` |
| `[BlueprintInterface]` | `blueprint_interface` |
| `[Blueprint]` | `blueprint` |

> Le tableau ci-dessus est la base d'**identification du domaine** côté hôte (il détermine `assetType`) ; la disponibilité effective d'un traducteur pour un domaine donné dépend de l'enregistrement ou non de l'`ITranslator` correspondant (voir §9). `material_instance_constant` est déclaré par `[MaterialInstance]` et n'est pas déduit de `[Material]`.

### 5.2 Règles de routage

- Le parseur ne prend pour chaque bloc de déclaration que le **texte d'en-tête de la déclaration** (du début du bloc jusqu'au premier `{` ou `;` non entouré de guillemets) pour la correspondance de domaine ; les Attribute au niveau des membres ne participent donc pas à l'identification du domaine
- La correspondance est exacte au niveau des tokens (la regex `\[([A-Za-z_][A-Za-z0-9_]*)` extrait le nom d'attribut, puis une recherche exacte Ordinal est faite dans la table de correspondance) : aucune correspondance de sous-chaîne
- Lorsque plusieurs Attribute apparaissent dans un même bloc, **c'est le premier attribut rencontré dans l'ordre d'écriture du code source qui a une correspondance dans la table** qui est retenu (et non l'ordre de la table) :
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - si l'on écrit `[Serializable]`、`[Blueprint(Path="...")]`、`[WidgetBlueprint]` en plaçant `[Blueprint]` en premier, c'est `blueprint` qui est retenu — les attributs spécifiques doivent être placés avant les attributs génériques
- **Un Attribute non reconnu ne produit pas de repli silencieux** : si aucun attribut du bloc n'a de correspondance dans la table, une `UnrecognizedDomainException` (`FM1001`) est levée et tout le lot est annulé

### 5.3 Plusieurs domaines dans un même DSL

Une chaîne DSL peut contenir **un nombre quelconque de blocs de déclaration, de domaines quelconques** :

```csharp
using WoodTex = "/Game/Textures/T_Wood.uasset";

// ── 块 1：蓝图域 ──
[Blueprint(Path = "/Game/AI/BP_Hunter", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Hunter
{
    [Variable(Category = "Stats")]
    float Health = 100f;

}

// ── 块 2：行为树域 ──
[BehaviorTree(Path = "/Game/AI/BT_Hunter", Mode = Create)]
public class BT_Hunter { }

// ── 块 3：材质域 ──
[Material(Path = "/Game/Materials/M_Wood", Mode = Create)]
public function M_Wood
{
    BaseColor = Texture2D(WoodTex);
    Roughness = 0.7f;
}
```


Tous les blocs de déclaration d'un même DSL sont traduits indépendamment, produisent chacun leur IR, puis sont assemblés en un Batch IR envoyé d'un seul tenant au moteur via le Bridge.

---

## 6. Bridge et Companion

### 6.1 Transmission par le Bridge

L'IR est envoyé à l'éditeur de moteur via le pont TCP local :
- la couche de pont assure l'acheminement fiable de l'IR côté moteur
- le Bridge est l'infrastructure de communication inter-processus locale de ForgeMind : le côté hôte maintient le serveur de pont, le côté adaptateur de moteur maintient le client de pont

### 6.2 Rôle du Companion

Le Companion est le plugin d'adaptation à l'intérieur du moteur (par exemple ForgeMindForUE). Ses responsabilités sont les suivantes :

1. **Recevoir le JSON IR** → le répartir vers les gestionnaires de domaine du moteur selon l'`assetType`
2. **Create** : construire l'asset complet selon `definition` → l'enregistrer dans le registre d'assets → compilation facultative → enregistrement disque facultatif
3. **Update** : appliquer les modifications au niveau des membres selon `patches` (add / replace / delete déduits par le Companion)
4. **Delete** : décharger le paquet d'assets → le retirer du registre d'assets → supprimer le fichier sur le disque
5. **Retour de résultat** : renvoyer success / error asset par asset ; le sens écriture renvoie `patchResults[].actualOp`

> L'échec d'un asset n'affecte pas les autres assets du même lot (aucun rollback transactionnel) : c'est un choix de conception assumé de ForgeMind — l'espace d'état des assets d'un éditeur est vaste et le coût transactionnel élevé, un succès partiel vaut mieux qu'un abandon total.

---

## 7. Diagnostic et gestion des erreurs

La gestion des erreurs du DSL se divise en deux phases :

| Phase | Type d'erreur | Traitement |
|------|----------|----------|
| Phase de traduction (côté MCP) | erreur de syntaxe, Attribute non reconnu, paramètre obligatoire manquant, etc. | toute Error → arrêt du lot entier, l'IR ne part pas sur le Bridge |
| Phase d'application (côté Companion) | asset inexistant, type incompatible, échec de compilation, etc. | échec de l'asset concerné, sans effet sur les autres assets du lot |

Les avertissements (Warn) de la phase de traduction n'affectent pas le lot, mais sont joints au texte de réponse renvoyé à l'IA.

### 7.1 Codes de diagnostic de la phase de traduction

Les codes de diagnostic de la phase de traduction se répartissent en `FM1xxx` (couche cadre / assemblage de lots) et `FM11xx` (couche de validation des membres et des appels). Au niveau **Error**, tout le lot est annulé et l'IR ne part pas sur le Bridge ; **Warning** est seulement journalisé sans interruption (voir `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`).

| Code d'erreur | Niveau | Signification | Emplacement de déclenchement |
|--------|------|------|----------|
| `FM1000` | Error | Le code DSL est vide | `BatchIRAssembler` |
| `FM1001` | Error | Domaine non reconnu : les attributs du bloc sont tous absents du `DomainMap`, ou le bloc n'a aucun attribut de domaine | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | Échec de traduction du domaine (code de repli générique lorsqu'un traducteur lève une exception) | `BatchIRAssembler` / traducteurs de domaine |
| `FM1003` | Warning | Un membre du bloc n'est pas marqué d'un attribut de domaine (par exemple dans un bloc AnimBlueprint, absence de `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`) ; le membre est ignoré | traducteurs de domaine |
| `FM1004` | Error | Valeur de Mode illégale, ou contenu autre que `true` / `false` à un emplacement de littéral booléen | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | Paramètre obligatoire manquant : `Mode` (`Create` / `Update` / `Delete`) ou `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | Aucun bloc de déclaration de premier niveau (class / struct / enum) dans le DSL | `BatchIRAssembler` |
| `FM1007` | Error | L'IR produit par le bloc n'est pas un JSON valide, ou sa racine n'est pas un objet JSON | `BatchIRAssembler` |
| `FM1101` | Warning | Le traducteur rencontre un membre ou une syntaxe inconnu / non pris en charge : il ignore le membre et continue | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | La fonction appelée n'existe pas dans l'index de scan, ou une déclaration existe mais aucune surcharge ne correspond au point d'appel | `DslValidator` |
| `FM1103` | Error | Le nombre d'arguments positionnels dépasse le nombre de paramètres de la fonction | `DslValidator` |
| `FM1104` | Error | L'argument nommé n'existe pas parmi les paramètres de la fonction | `DslValidator` |

> Le tableau ci-dessus est établi d'après `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` et `Commercial\ForgeMind.Dsl\` (`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`) ; le segment `FM11xx` relève de l'implémentation de la validation des membres dans le plugin commercial.

### 7.2 Principaux codes d'erreur au niveau des assets (phase d'application)

| Code d'erreur | Signification |
|--------|------|
| `ASSET_NOT_FOUND` | Le chemin d'asset n'existe pas (cas update / delete) |
| `ASSET_ALREADY_EXISTS` | Le chemin existe déjà (cas create, sans écrasement par défaut) |
| `ASSET_TYPE_MISMATCH` | Type incompatible |
| `ASSET_LOCKED` | L'asset est verrouillé dans l'éditeur |

---

## 8. Extension des domaines DSL

### 8.1 Composition d'un domaine

Un domaine DSL complet est composé des éléments suivants :

1. **Marqueur Attribute** — par exemple `[Blueprint]`, `[Material]`, pour l'identification du routage
2. **Implémentation du traducteur de domaine** — chargée de traduire les déclarations DSL du domaine en JSON IR
3. **Documentation de syntaxe DSL** — définit les règles de déclaration et les paramètres d'Attribute du domaine
4. **Convention de schéma IR** — définit la structure JSON de `definition` / `patches` du domaine
5. **Gestionnaire de domaine du Companion** — implémentation correspondante côté moteur, appliquant les assets dans l'éditeur selon l'IR

### 8.2 Étapes de base pour ajouter un domaine

1. Définir le nom d'Attribute racine du domaine (par exemple `[NewDomain]`)
2. Implémenter le traducteur de domaine (hériter de la classe de base du traducteur, surcharger les méthodes de visite de l'arbre syntaxique pour extraire la sémantique du domaine et produire le JSON IR)
3. Enregistrer auprès du framework afin que le parseur puisse retrouver ce traducteur par `assetType`
4. Rédiger la documentation de syntaxe DSL et la convention de schéma IR
5. Implémenter le gestionnaire de domaine correspondant côté Companion du moteur

L'ajout d'un nouveau domaine **ne nécessite aucune modification du code de l'hôte** : le framework découvre les nouveaux traducteurs de domaine par le mécanisme d'enregistrement.

### 8.3 Principes d'implémentation des traducteurs

Les traducteurs respectent le contrat de comportement suivant, à observer lors de l'extension des domaines DSL :

- **Fonction pure** : l'entrée du traducteur est la chaîne DSL, la sortie est le JSON IR, sans effet de bord ni état résiduel. Le même segment DSL produit toujours le même IR.
- **Analyse syntaxique uniquement** : le traducteur n'exécute pas de compilation C#, n'accède pas au disque et ne résout pas d'assets externes ; il traduit seulement la forme syntaxique du DSL en IR. La validation sémantique relève du côté moteur.
- **Récupération après erreur** : il tolère les écritures non standard du DSL (par exemple une chaîne affectée à un alias using) sans interrompre la traduction.
- **Dégradation sur syntaxe inconnue** : lorsqu'une syntaxe ne peut pas être traduite précisément, un avertissement est signalé plutôt qu'une erreur, laissant la phase d'application côté moteur traiter le cas.

---

## 9. Frontière entre open source et commercial

La capacité DSL de ForgeMind se divise en deux parties :

### 9.1 OpenSource (noyau public)

Le noyau open source fournit le framework hôte du DSL, dont le code se trouve dans `OpenSource\ForgeMindServer\DSL\` :

- **Framework d'analyse** : `ParserFactory.cs` (un seul `ParseText` Roslyn → découpage par déclaration de premier niveau → identification de l'`assetType` par les attributs d'en-tête, avec un `DomainMap` de 28 entrées), `UnrecognizedDomainException.cs`
- **Contrats d'extension et registres** : `ITranslator.cs` / `TranslatorRegistry.cs` (enregistrement et recherche des traducteurs de domaine), `IIrConverter.cs` / `IrConverterRegistry.cs` (enregistrement des convertisseurs IR de domaine)
- **Canal de diagnostic** : `DiagnosticReporter.cs` (`DiagnosticEntry` / `DiagnosticSeverity`, diagnostics et IR appartenant à deux canaux distincts, les diagnostics n'entrant pas dans la charge utile du Bridge)
- **Répertoire des membres** : `Catalog\ParentAssetMemberIndex.cs` (index des membres de l'asset parent)
- **L'open source ne contient pas les traducteurs de domaine** : la logique de traduction des domaines concrets (Blueprints, matériaux, arbres de comportement, etc.) n'est pas dans le noyau open source

### 9.2 Commercial (extension commerciale)

Le module d'extension commerciale `Commercial\ForgeMind.Dsl\` fournit, au-dessus du framework open source :

- **Tous les traducteurs de domaine concrets** : `Translators\` (Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, plus les partagés `TranslatorKit.cs` et `GraphCallLowering.cs`)
- **Assemblage de lots et classes de base** : `BatchIRAssembler.cs` (découpage → traduction → assemblage du Batch IR, produisant les diagnostics `FM1000`–`FM1007`), `DomainTranslatorBase.cs` (base d'analyse et de validation de Path / Mode)
- **Validation des membres / des appels** : `Validation\DslValidator.cs` (`FM1102`–`FM1104`)
- **Point d'entrée de l'outil MCP `dsl`** : `DslTool.cs` + assemblage du plugin `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **Convertisseurs IR** : `PluginIrConverter.cs` (traitement IR spécifique au domaine), avec `ParentAssetPrefetcher.cs` (préchargement de l'asset parent)

> Le noyau open source définit le framework et le mécanisme d'extension ; les capacités de domaine concrètes (syntaxe DSL et traducteurs des Blueprints, matériaux, arbres de comportement, etc.) sont fournies par le module d'extension commercial. Les utilisateurs open source peuvent enregistrer des traducteurs de domaine personnalisés sur la base du framework pour étendre leurs propres capacités DSL.

---

## 10. Contraintes de comportement et principes de conception

| Étiquette | Comportement DSL | Signification |
|------|----------|------|
| Style syntaxique | Imite C# | Le C# est le plus présent dans les données d'entraînement des IA, ce qui réduit la charge cognitive |
| Coordonnées des nœuds | Non exprimées par le DSL | Seule la sémantique topologique « quoi et comment relier » importe ; la disposition est générée automatiquement par le moteur |
| Path obligatoire | Oui | La convention de nommage et le rattachement aux modules sont décidés explicitement par l'IA |
| Correspondance de version | Version majeure exacte | Le `version` de l'IR doit correspondre à la version majeure du moteur |
| Stratégie transactionnelle | Sans rollback | L'échec d'un asset dans un lot n'affecte pas les autres assets |
| Essai à blanc | Inexistant | L'IR n'est envoyé qu'au moteur et n'est pas renvoyé à l'appelant |
| Attribute non reconnu | Annulation du lot | Un repli silencieux conduirait l'IA à créer sans le savoir des assets du mauvais type |
| Patch Update | Exprime l'état cible | Le patch ne porte pas de champ op ; l'opération est déduite par le Companion selon l'existence du membre |

---

## 11. Référence rapide

### Modèle de bloc de déclaration DSL

```csharp
using SomeAsset = "/Game/Path/SomeAsset.uasset";

[DomainAttr(Path = "/Game/Path/YourAsset", Mode = Create)]
[AdditionalAttribute]
public class YourAsset
{
    using BlockAlias = "/Game/Path/AnotherAsset.uasset";
    [Variable] float YourVariable = 1f;
    [Function(Pure = true)]
    bool YourFunction() => YourVariable > 0;
}
```


### Modèle d'IR mono-asset

```json
{
  "version": "<major.minor>",
  "assetType": "<snake_case_type>",
  "path": "/Game/Path/Asset",
  "mode": "create",
  "compile": true,
  "save": false,
  "definition": { }
}
```


### Aperçu du pipeline

```
AI 客户端
  → DSL（含一个或多个域的声明块文本）
  → MCP dsl 工具（翻译期）
    → 解析器按 Attribute 路由到域翻译器
    → 各翻译器产出 IR JSON
  → Batch IR（{ version, batch, assets })
  → Bridge（本地 TCP）
  → Companion（应用期）
    → 逐资产 Create / Update / Delete / Compile / Save
  → Engine Asset
```

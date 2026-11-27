# ForgeMind DSL (Domain-Specific Language)

> This document explains what ForgeMind DSL is, how it works, and its role in the overall system. It is intended for developers who want to understand or use ForgeMind DSL.

---

## 1. What DSL Is

**DSL (Domain-Specific Language)** is the **declarative code channel** in ForgeMind through which AI batch-creates or modifies game engine assets.

It lets AI describe the engine assets to be created or modified (Blueprints, Materials, Behavior Trees, etc.) in readable text close to C# syntax style, then translates that text into a structured intermediate representation (IR, Intermediate Representation) through translators and sends it to the engine editor for application.

### 1.1 Core Model

The key to understanding ForgeMind DSL is understanding the following pipeline:

```
AI
  ↓  outputs DSL string
DSL
  ↓  translator translates
IR (Intermediate Representation)
  ↓  Bridge transmits
Companion (engine adapter)
  ↓  applies
Engine Asset
```

This pipeline has two phases:

- **Translation phase** (MCP server side): the parser translates DSL text into IR JSON. The translator only performs syntax analysis; it does not compile, does not resolve external references, and does not access the disk. Any translation error terminates the whole batch and the IR is never sent to the engine.
- **Application phase** (engine side): the Companion receives the IR JSON and applies create/update/delete operations asset by asset. A failure on one asset does not affect the other assets in the same batch.

### 1.2 Relationship Between DSL and MCP Actions

ForgeMind's AI control capabilities come from two kinds of tools:

| Dimension | MCP Action | DSL |
|------|-----------|-----|
| Granularity | Precise control of a single entity | Batch declarative creation/modification |
| Example | Add one variable, connect one wire | Create an entire Blueprint asset from one piece of text |
| Channel | Sent straight to the engine through the Bridge | Translated to IR first, then sent through the Bridge |
| Purpose | Detail adjustment | Overall architecture construction |

The two are **complementary** — DSL handles "from nothing to something" batch construction, while Actions handle "from something to good" precise adjustment.

---

## 2. Where DSL Sits in the System

```
┌─────────────────┐   MCP   ┌──────────────────────────────┐
│  AI client       │ ◄────► │  ForgeMindServer (host)      │
└─────────────────┘         │  • Receives the DSL string    │
                            │  • Calls translators to       │
                            │    produce IR                 │
                            │  • Sends IR through Bridge    │
                            └────────────┬─────────────────┘
                                         │ local TCP bridge
                            ┌────────────▼─────────────────┐
                            │  Companion (engine adapter)  │
                            │  • Receives IR               │
                            │  • Applies asset by asset    │
                            │  • Compiles / saves          │
                            └──────────────────────────────┘
```

DSL's position in ForgeMind:
- AI outputs DSL declaration text
- The MCP `dsl` tool receives the text and calls the translator to produce IR JSON
- The IR JSON is sent to the live engine editor over the TCP Bridge
- The Companion (engine adapter) applies it in the editor to complete asset generation

---

## 3. Basic DSL Syntax Style

DSL borrows C#'s syntactic shape but **does not go through the C# compiler**. It imitates C# writing habits, but the semantic analysis that a compiler would perform internally (type checking, overload resolution, etc.) is taken over by the translator itself.

### 3.1 Declaration Block Structure

Every DSL declaration block is a top-level class (or struct/enum) declaration carrying an `[Attribute]`:

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // Member declarations such as variables, components and functions
}
```

### 3.2 Create / Update / Delete Modes

All domains support the same three operation modes:

| Mode value | Meaning | Payload |
|---------|------|------|
| `Create` | Create a new asset | `definition` (complete asset definition) |
| `Update` | Modify an existing asset | `patches` (array of member-level target states) |
| `Delete` | Delete the whole asset | empty `patches` |

**Create example:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Update example:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // not present in the asset → add
    [Variable(Category = "Stats")]
    float Health = 90f;                    // already present in the asset → replace
    [Delete]                              // marks a deletion
    float LegacyVariable;                  // → delete the existing member
}
```

The actual operation type (add / replace / delete) of a Delete is inferred by the Companion based on whether the member exists in the target asset and whether it is marked with `[Delete]`; it is not declared by the DSL.

**Delete example:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 Referencing Other Assets — using Aliases

DSL supports using-alias syntax to simplify cross-asset references:

```csharp
// File-level using (applies to every block)
using WoodTex = "/Game/Textures/T_Wood.uasset";

// In-block using (valid for that block only)
[Blueprint(Path = "/Game/Chest/BP_GoldenChest", Mode = Create)]
public class BP_GoldenChest
{
    using GoldMat = "/Game/Materials/M_Gold.uasset";
    [Variable] MaterialInstance Mat = MaterialInstance(GoldMat);
}
```

This is a DSL syntax convention — `using` maps an identifier to an asset path string so that declarations can reference it conveniently.

### 3.4 Cross-Block Type References

Besides explicit usings, DSL also supports implicit cross-block type references:

If a top-level declaration is `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`, later blocks can use the `BP_Hunter` identifier directly and it resolves automatically to the asset path `"/Game/AI/BP_Hunter"`.

### 3.5 Comments

DSL supports C#-style comments:
- `//` single-line comments
- `/* */` block comments

Comments produce no IR output.

---

## 4. IR (Intermediate Representation)

IR is the intermediate translation product between the translators and the Companion — a structured JSON description of assets. It is the "bridging language" between DSL and the engine.

### 4.1 Batch IR and Single-Asset IR

**Batch IR** (multiple assets):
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

**Single-asset IR**:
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

### 4.2 Single-Asset IR Fields

| Field | Type | Description |
|------|------|------|
| `version` | string | Engine version (e.g. `"5.6"`); must exactly match the engine major version |
| `assetType` | string | Domain type (determined by the Attribute on the block) |
| `path` | string | Asset path (required) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | Whether to compile after applying (default true) |
| `save` | bool | Whether to save to disk after applying |
| `patches` | array | Required in update mode (member-level target states, no op field) |
| `definition` | object | Required in create mode (complete asset definition) |

> **Hard constraints between mode and payload**: `mode=create` must carry `definition` and must not contain `patches`; `mode=update` must carry `patches` and must not contain `definition`; `mode=delete` carries an empty `patches`. Anything else is an invalid payload.

### 4.3 Bidirectional Symmetry

ForgeMind's IR uses **the same payload structure** in the "write direction" (`apply_asset_ir`) and the "read direction" (`get_asset_ir`):

| Direction | Command | `mode` value |
|------|------|----------|
| Write | `apply_asset_ir` | `create` / `update` / `delete` |
| Read | `get_asset_ir` | `read` |

This lets AI "read → change mode → write back" the same IR without any schema conversion.

---

## 5. Domain Recognition and Routing

### 5.1 The Attribute Determines the Domain

Each declaration block in a DSL string determines its asset type automatically through the `[Attribute]` it carries:

```csharp
[Blueprint(Path = "...")]          // → Blueprint translator → assetType = "blueprint"
[Material(Path = "...")]           // → Material translator → assetType = "material"
[BehaviorTree(Path = "...")]       // → Behavior Tree translator → assetType = "behavior_tree"
```

**Attribute → assetType mapping table** (one-to-one with the `DomainMap` in `OpenSource\ForgeMindServer\DSL\ParserFactory.cs`, 28 entries in total; the table order is the source-code declaration order, with domain-specific attributes first and generic attributes after):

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

> The table above is the **domain recognition** basis on the host side (it decides `assetType`); whether a domain actually has a usable translator depends on whether the corresponding `ITranslator` is registered (see §9). `material_instance_constant` is declared by `[MaterialInstance]` and is not inferred from `[Material]`.

### 5.2 Routing Rules

- The parser matches the domain using only the **declaration header text** of each block (from the start of the block to the first unquoted `{` or `;`), so member-level Attributes do not participate in domain recognition
- Matching is token-level exact matching (the regex `\[([A-Za-z_][A-Za-z0-9_]*)` extracts the attribute name and then performs an Ordinal exact lookup in the mapping table); there is no substring matching
- When a block carries several Attributes, **the first attribute in source writing order that hits the mapping table wins** (not the mapping table order):
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - If written as `[Serializable]`, `[Blueprint(Path="...")]`, `[WidgetBlueprint]` with `[Blueprint]` first, what hits is `blueprint` — domain-specific attributes must be written before generic ones
- **An unrecognized Attribute does not silently fall back**: when no attribute in the block hits the mapping table, `UnrecognizedDomainException` (`FM1001`) is thrown and the whole batch terminates

### 5.3 Mixing Multiple Domains in One DSL

A single DSL string may contain **any number of declaration blocks in any domains**:

```csharp
using WoodTex = "/Game/Textures/T_Wood.uasset";

// ── Block 1: Blueprint domain ──
[Blueprint(Path = "/Game/AI/BP_Hunter", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Hunter
{
    [Variable(Category = "Stats")]
    float Health = 100f;
}

// ── Block 2: Behavior Tree domain ──
[BehaviorTree(Path = "/Game/AI/BT_Hunter", Mode = Create)]
public class BT_Hunter { }

// ── Block 3: Material domain ──
[Material(Path = "/Game/Materials/M_Wood", Mode = Create)]
public function M_Wood
{
    BaseColor = Texture2D(WoodTex);
    Roughness = 0.7f;
}
```

Every declaration block in the same DSL is translated independently and produces its own IR; the results are assembled into one Batch IR and sent to the engine over the Bridge.

---

## 6. Bridge and Companion

### 6.1 Bridge Transport

IR is sent to the engine editor over the local TCP bridge:
- The bridge layer is responsible for delivering IR reliably to the engine side
- The Bridge is ForgeMind's local inter-process communication infrastructure: the host side maintains the bridge server and the engine adapter side maintains the bridge client

### 6.2 Responsibilities of the Companion

The Companion is the adapter plugin inside the engine (such as ForgeMindForUE). Its responsibilities are:

1. **Receive IR JSON** → dispatch to engine domain handlers by `assetType`
2. **Create**: build the complete asset from `definition` → register it in the asset registry → optionally compile → optionally save to disk
3. **Update**: apply member-level modifications per `patches` (add / replace / delete inferred by the Companion)
4. **Delete**: unload the asset package → remove it from the asset registry → delete the disk file
5. **Result reporting**: return success / error per asset; the write direction returns `patchResults[].actualOp`

> A failure on one asset does not affect other assets in the same batch (there is no transactional rollback). This is an explicit ForgeMind design choice — the state space of editor assets is large and transaction costs are high, so partial success is better than giving everything up.

---

## 7. Diagnostics and Error Handling

DSL error handling has two phases:

| Phase | Error types | Handling |
|------|----------|----------|
| Translation phase (MCP side) | Syntax errors, unrecognized Attributes, missing required parameters, etc. | Any Error → the whole batch terminates and the IR never reaches the Bridge |
| Application phase (Companion side) | Asset missing, type mismatch, compile failure, etc. | A single asset fails without affecting other assets in the batch |

Warnings from the translation phase do not affect the whole batch but are returned to the AI in the response text.

### 7.1 Translation-Phase Diagnostic Codes

Translation-phase diagnostic codes are split into `FM1xxx` (framework / batch assembly layer) and `FM11xx` (member and call validation layer). At **Error** level the whole batch terminates and the IR never reaches the Bridge; **Warning** is only recorded without interruption (see `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`).

| Code | Level | Meaning | Trigger location |
|--------|------|------|----------|
| `FM1000` | Error | The DSL code is empty | `BatchIRAssembler` |
| `FM1001` | Error | Unrecognized domain: no attribute in the block is in `DomainMap`, or the block has no domain attribute | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | Domain translation failed (generic fallback code for a translator exception) | `BatchIRAssembler` / per-domain translators |
| `FM1003` | Warning | A member without a domain marker appears in the block (e.g. an AnimBlueprint block missing `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`); that member is skipped | per-domain translators |
| `FM1004` | Error | Invalid Mode value, or something other than `true` / `false` given where a boolean literal is expected | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | Missing required parameter: `Mode` (`Create` / `Update` / `Delete`) or `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | The DSL contains no top-level declaration block (class / struct / enum) | `BatchIRAssembler` |
| `FM1007` | Error | The IR produced by a block is not valid JSON, or its top level is not a JSON object | `BatchIRAssembler` |
| `FM1101` | Warning | The translator encountered an unknown / unsupported member or syntax; the member is skipped and processing continues | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | The called function does not exist in the scan index, or exists as a declaration but no overload matches the call site | `DslValidator` |
| `FM1103` | Error | The number of positional arguments exceeds the number of function parameters | `DslValidator` |
| `FM1104` | Error | A named argument does not exist among the function parameters | `DslValidator` |

> The table above is compiled from `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` and `Commercial\ForgeMind.Dsl\` (`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`); the `FM11xx` range belongs to the member validation implementation in the commercial plugin.

### 7.2 Main Asset-Level Error Codes (Application Phase)

| Code | Meaning |
|--------|------|
| `ASSET_NOT_FOUND` | The asset path does not exist (update / delete cases) |
| `ASSET_ALREADY_EXISTS` | The path already exists (create case; not overwritten by default) |
| `ASSET_TYPE_MISMATCH` | Type mismatch |
| `ASSET_LOCKED` | The asset is locked in the editor |

---

## 8. Extending DSL Domains

### 8.1 Composition of a Domain

A complete DSL domain consists of:

1. **Attribute marker** — such as `[Blueprint]`, `[Material]`, used for routing recognition
2. **Domain translator implementation** — translates the DSL declarations of that domain into IR JSON
3. **DSL syntax documentation** — defines the declaration rules and Attribute parameters of the domain
4. **IR schema convention** — defines the JSON structure of `definition` / `patches` for the domain
5. **Companion domain handler** — the corresponding engine-side implementation that applies assets in the editor according to the IR

### 8.2 Basic Steps to Add a New Domain

1. Define the root Attribute name of the domain (e.g. `[NewDomain]`)
2. Implement the domain translator (subclass the translator base class, override the syntax-tree visitor methods to extract domain semantics, and produce IR JSON)
3. Register it with the framework so the parser can find that translator by `assetType`
4. Write the DSL syntax documentation and the IR schema convention
5. Implement the corresponding domain handler on the engine Companion side

Adding a new domain **does not require changing host code** — the framework discovers new domain translators through the registration mechanism.

### 8.3 Implementation Principles for Translators

Translators follow the behavioral contract below, which extensions to DSL domains should honor:

- **Pure functions**: the input is a DSL string and the output is IR JSON, with no side effects and no residual state. The same DSL always produces the same IR.
- **Syntax analysis only**: translators do not run the C# compiler, do not access the disk and do not resolve external assets; they only translate the syntactic shape of DSL into IR. Semantic validation is the engine side's responsibility.
- **Error recovery**: tolerate non-standard writing in DSL (such as assigning a string to a using alias) without interrupting translation because of it.
- **Graceful degradation for unknown syntax**: report a warning rather than an error when syntax cannot be translated precisely, leaving it to the engine application phase.

---

## 9. Open-Source and Commercial Boundary

ForgeMind's DSL capabilities are split in two:

### 9.1 OpenSource (Public Core)

The open-source core provides the DSL host framework; the code lives in `OpenSource\ForgeMindServer\DSL\`:

- **Parsing framework**: `ParserFactory.cs` (a single Roslyn `ParseText` → split into blocks by top-level declaration → recognize `assetType` from the header attributes, including the 28-entry `DomainMap`), `UnrecognizedDomainException.cs`
- **Extension contracts and registries**: `ITranslator.cs` / `TranslatorRegistry.cs` (domain translator registration and lookup), `IIrConverter.cs` / `IrConverterRegistry.cs` (per-domain IR converter registration)
- **Diagnostics channel**: `DiagnosticReporter.cs` (`DiagnosticEntry` / `DiagnosticSeverity`; diagnostics and IR travel in two separate channels, and diagnostics never enter the Bridge payload)
- **Member catalog**: `Catalog\ParentAssetMemberIndex.cs` (parent asset member index)
- **No domain translators in the open-source core**: the translation logic of concrete domains (Blueprint, Material, Behavior Tree, etc.) is not part of the open-source core

### 9.2 Commercial (Commercial Extension)

The commercial extension module `Commercial\ForgeMind.Dsl\` provides on top of the open-source framework:

- **All concrete domain translators**: `Translators\` (Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, plus the shared `TranslatorKit.cs` and `GraphCallLowering.cs`)
- **Batch assembly and base classes**: `BatchIRAssembler.cs` (split blocks → translate → assemble Batch IR, producing the `FM1000`–`FM1007` diagnostics), `DomainTranslatorBase.cs` (baseline for Path / Mode resolution and validation)
- **Member / call validation**: `Validation\DslValidator.cs` (`FM1102`–`FM1104`)
- **MCP `dsl` tool entry point**: `DslTool.cs` plus plugin assembly `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **IR converters**: `PluginIrConverter.cs` (domain-specific IR handling), together with `ParentAssetPrefetcher.cs` (parent asset prefetching)

> The open-source core defines the framework and extension mechanisms; the concrete domain capabilities (the DSL syntax and translators for Blueprints, Materials, Behavior Trees, etc.) are provided by the commercial extension module. Open-source users can register custom domain translators on top of the framework to extend their own DSL capabilities.

---

## 10. Behavioral Constraints and Design Principles

| Label | DSL behavior | Meaning |
|------|----------|------|
| Syntax style | Imitates C# | C# dominates AI training data, which lowers the mental load |
| Node coordinates | Not expressed by DSL | Only the topological semantics of "what exists, how it connects" matter; layout is generated automatically by the engine |
| Path required | Yes | Naming conventions and module ownership are decided explicitly by the AI |
| Version matching | Exact major version | The IR `version` must match the engine major version |
| Transaction strategy | No rollback | Partial asset failures in a batch do not affect the others |
| Dry run | Does not exist | IR is only sent down to the engine and is never echoed back to the caller |
| Unrecognized Attribute | Terminates the whole batch | A silent fallback would let AI unknowingly create assets of the wrong type |
| Update patch | Expresses the target state | A patch carries no op field; the operation is inferred by the Companion from member existence |

---

## 11. Quick Reference

### DSL Declaration Block Template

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

### IR Single-Asset Template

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

### Pipeline at a Glance

```
AI client
  → DSL (declaration block text containing one or more domains)
  → MCP dsl tool (translation phase)
    → parser routes to domain translators by Attribute
    → each translator produces IR JSON
  → Batch IR ({ version, batch, assets })
  → Bridge (local TCP)
  → Companion (application phase)
    → Create / Update / Delete / Compile / Save per asset
  → Engine Asset
```

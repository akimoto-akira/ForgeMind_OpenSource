# ForgeMind DSL (Domain-Specific Language)

> Tento dokument vysvětluje, co je ForgeMind DSL, jak funguje a jakou roli hraje v celém systému. Je určen vývojářům, kteří chtějí ForgeMind DSL pochopit nebo jej používat.

---

## 1. Co je DSL

**DSL (Domain-Specific Language, jazyk specifický pro doménu)** je ve ForgeMind **deklarativní kódový kanál**, kterým AI hromadně vytváří či upravuje assety herního enginu.

Umožňuje AI popsat v čitelném textu blízkém syntaxi C# assety enginu, které mají být vytvořeny nebo upraveny (například blueprinty, materiály, behavior tree), a ty jsou poté translatorem převedeny na strukturovanou intermediární reprezentaci (IR, Intermediate Representation), která se odešle do editoru enginu k aplikaci.

### 1.1 Základní model

Pochopení ForgeMind DSL spočívá v pochopení následující pipeline:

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

Tato pipeline se dělí na dvě fáze:

- **Fáze překladu** (na straně MCP serveru): text DSL je parserem přeložen na IR JSON. Translator provádí pouze syntaktickou analýzu – nekompiluje, neřeší externí reference a nepřistupuje na disk. Jakákoli chyba překladu ukončí celou dávku a IR se do enginu neodešle.
- **Fáze aplikace** (na straně enginu): Companion přijme IR JSON a postupně po jednotlivých assetech aplikuje operace create/update/delete. Selhání jednoho assetu neovlivní ostatní assety ve stejné dávce.

### 1.2 Vztah DSL a MCP Action

Schopnost ForgeMind ovládat engine prostřednictvím AI vychází ze dvou typů nástrojů:

| Dimenze | MCP Action | DSL |
|------|-----------|-----|
| Granularita | Precizní ovládání jedné entity | Hromadné deklarativní vytváření/úpravy |
| Příklad | Přidání jedné proměnné, propojení jednoho uzlu | Jediný text vytvoří celý asset blueprintu |
| Kanál | Přímo přes Bridge do enginu | Nejprve překlad na IR, poté odeslání přes Bridge |
| Zaměření | Ladění detailů | Výstavba celkové architektury |

Oba přístupy se **doplňují** – DSL zajišťuje hromadné budování „od nuly", Action zajišťuje přesné ladění „od funkčního k lepšímu".

---

## 2. Postavení DSL v systému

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

Postavení DSL ve ForgeMind:
- AI vypisuje deklarativní text DSL
- MCP nástroj `dsl` text přijme a zavolá translator, který vytvoří IR JSON
- IR JSON se odešle přes TCP Bridge do běžícího editoru enginu
- Companion (adaptér enginu) jej v editoru aplikuje a dokončí vytvoření assetu

---

## 3. Základní styl syntaxe DSL

DSL přebírá tvar syntaxe C#, ale **neprochází kompilátorem C#**. Napodobuje zvyklosti zápisu v C#, avšak sémantickou analýzu, kterou by jinak prováděl kompilátor (kontrola typů, rozlišení přetížení atd.), přebírá translator sám.

### 3.1 Struktura deklaračního bloku

Každý deklarační blok DSL je deklarace třídy (nebo struct/enum) nejvyšší úrovně s `[Attribute]`:

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 变量、组件、函数等成员声明
}
```

### 3.2 Režimy Create / Update / Delete

Všechny domény jednotně podporují tři režimy operace:

| Hodnota Mode | Význam | Payload |
|---------|------|------|
| `Create` | Vytvoří nový asset | `definition` (úplná definice assetu) |
| `Update` | Upraví existující asset | `patches` (pole cílových stavů na úrovni členů) |
| `Delete` | Smaže celý asset | prázdné `patches` |

**Příklad Create:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Příklad Update:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // 资产中不存在 → 添加
    [Variable(Category = "Stats")]
    float Health = 90f;                    // 资产已存在 → 替换
    [Delete]                              // 标注删除
    float LegacyVariable;                  // → 删除已有成员
}
```

Skutečný typ operace u Delete (add / replace / delete) odvozuje Companion podle toho, zda člen v cílovém assetu existuje a zda je označen `[Delete]`, nikoli z deklarace DSL.

**Příklad Delete:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 Odkazování na jiné assety – aliasy using

DSL podporuje syntaxi aliasů using, která zjednodušuje odkazy mezi assety:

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

Jde o syntaktickou konvenci DSL – pomocí `using` lze namapovat identifikátor na řetězec cesty assetu, což usnadňuje odkazování v deklaracích.

### 3.4 Odkazy typu mezi bloky

Kromě explicitního using podporuje DSL také implicitní odkazy typu mezi bloky:

Pokud je některá deklarace nejvyšší úrovně `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`, lze v následujících blocích přímo použít identifikátor `BP_Hunter`, který se automaticky vyhodnotí jako cesta assetu `"/Game/AI/BP_Hunter"`.

### 3.5 Komentáře

DSL podporuje komentáře ve stylu C#:
- `//` jednořádkový komentář
- `/* */` blokový komentář

Komentáře nevytvářejí žádný výstup IR.

---

## 4. IR (intermediární reprezentace)

IR je mezivýsledek překladu mezi translatorem a Companionem – strukturovaný popis assetu ve formátu JSON. Je to „jazyk mostu" mezi DSL a enginem.

### 4.1 Batch IR a IR jednoho assetu

**Batch IR** (hromadné zpracování více assetů):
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

**IR jednoho assetu**:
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

### 4.2 Popis polí IR jednoho assetu

| Pole | Typ | Popis |
|------|------|------|
| `version` | string | Verze enginu (např. `"5.6"`), musí přesně odpovídat hlavní verzi enginu |
| `assetType` | string | Typ domény (určený Attribute na bloku) |
| `path` | string | Cesta assetu (povinné) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | Zda po aplikaci kompilovat (výchozí true) |
| `save` | bool | Zda po aplikaci uložit na disk |
| `patches` | array | Povinné v režimu update (cílové stavy na úrovni členů, bez pole op) |
| `definition` | object | Povinné v režimu create (úplná definice assetu) |

> **Silné omezení režimu a payloadu**: `mode=create` musí nést `definition` a nesmí obsahovat `patches`; `mode=update` musí nést `patches` a nesmí obsahovat `definition`; `mode=delete` nese prázdné `patches`. Neodpovídající kombinace je neplatný payload.

### 4.3 Obousměrná symetrie

IR ve ForgeMind používá **stejnou strukturu payloadu** ve „směru zápisu" (`apply_asset_ir`) i ve „směru čtení" (`get_asset_ir`):

| Směr | Příkaz | Hodnota `mode` |
|------|------|----------|
| Zápis | `apply_asset_ir` | `create` / `update` / `delete` |
| Čtení | `get_asset_ir` | `read` |

Díky tomu může AI provést „načtení → změna mode → zápis zpět" na stejném IR bez konverze schématu.

---

## 5. Rozpoznání domény a směrování

### 5.1 Doménu určuje Attribute

Každý deklarační blok v řetězci DSL automaticky určí typ assetu podle `[Attribute]`, který nese:

```csharp
[Blueprint(Path = "...")]          // → 蓝图翻译器 → assetType = "blueprint"
[Material(Path = "...")]           // → 材质翻译器 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 行为树翻译器 → assetType = "behavior_tree"
```

**Mapovací tabulka Attribute → assetType** (odpovídá jedna ku jedné položce `DomainMap` v `OpenSource\ForgeMindServer\DSL\ParserFactory.cs`, celkem 28 položek; pořadí tabulky je pořadím deklarace ve zdrojovém kódu – nejprve specifické atributy, poté obecné):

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

> Tabulka je podkladem pro **rozpoznání domény** na straně hostitele (určuje `assetType`); zda je pro danou doménu skutečně k dispozici translator, závisí na tom, zda je zaregistrován odpovídající `ITranslator` (viz §9). `material_instance_constant` se deklaruje pomocí `[MaterialInstance]` a neodvozuje se z `[Material]`.

### 5.2 Pravidla směrování

- Parser pro každý deklarační blok používá pouze **text hlavičky deklarace** (od začátku bloku po první `{` nebo `;` bez uvozovek) k porovnání názvu domény, a proto se Attribute na úrovni členů na rozpoznání domény nepodílejí
- Porovnání je přesné na úrovni tokenů (regulární výraz `\[([A-Za-z_][A-Za-z0-9_]*)` zachytí název atributu a ten se v mapovací tabulce vyhledá přesně pomocí Ordinal), nejde o porovnávání podřetězců
- Pokud se v jednom bloku vyskytne více Attribute, **použije se první atribut v pořadí zápisu ve zdrojovém kódu, který odpovídá mapovací tabulce** (nikoli v pořadí tabulky):
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - Pokud je zápis `[Serializable]`, `[Blueprint(Path="...")]`, `[WidgetBlueprint]` s `[Blueprint]` vpředu, odpovídá to `blueprint` – specifické atributy musí být zapsány před obecnými
- **Nerozpoznaný Attribute nespadne tiše zpět**: pokud žádný atribut v bloku neodpovídá mapovací tabulce, vyhodí se `UnrecognizedDomainException` (`FM1001`) a celá dávka se ukončí

### 5.3 Více domén v jedné DSL

Jeden řetězec DSL může obsahovat **libovolný počet deklaračních bloků libovolných domén**:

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

Všechny deklarační bloky ve stejné DSL se překládají nezávisle a každý vytváří vlastní IR; ta se sestaví do jedné Batch IR, která se přes Bridge odešle do enginu společně.

---

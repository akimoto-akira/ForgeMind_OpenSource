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

## 6. Bridge a Companion

### 6.1 Přenos přes Bridge

IR se odesílá přes lokální TCP most do editoru enginu:
- Mostová vrstva zajišťuje spolehlivé doručení IR na stranu enginu
- Bridge je lokální infrastruktura pro meziprocesovou komunikaci ve ForgeMind; na straně hostitele je provozován server mostu, na straně adaptéru enginu klient mostu

### 6.2 Odpovědnosti Companionu

Companion je adaptérový plugin uvnitř enginu (například ForgeMindForUE). Mezi jeho odpovědnosti patří:

1. **Příjem IR JSON** → podle `assetType` jej předá obsluze příslušné domény enginu
2. **Create**: podle `definition` sestaví úplný asset → zaregistruje do registru assetů → volitelně zkompiluje → volitelně uloží na disk
3. **Update**: podle `patches` aplikuje úpravy na úrovni členů (add / replace / delete odvozuje Companion)
4. **Delete**: odpojí balíček assetu → odebere z registru assetů → smaže soubor na disku
5. **Hlášení výsledků**: pro každý asset vrací success / error, ve směru zápisu vrací `patchResults[].actualOp`

> Selhání jednoho assetu neovlivní ostatní assety ve stejné dávce (bez transakčního rollbacku). To je záměrná designová volba ForgeMind – stavový prostor assetů v editoru je rozsáhlý a transakce jsou nákladné, proto je částečný úspěch lepší než vzdát se všeho.

---

## 7. Diagnostika a zpracování chyb

Zpracování chyb v DSL probíhá ve dvou fázích:

| Fáze | Typ chyby | Způsob zpracování |
|------|----------|----------|
| Fáze překladu (strana MCP) | Syntaktické chyby, nerozpoznaný Attribute, chybějící povinné parametry apod. | Jakákoli Error → ukončení celé dávky, IR nejde na Bridge |
| Fáze aplikace (strana Companionu) | Asset neexistuje, nesoulad typu, selhání kompilace apod. | Selhání jednoho assetu neovlivní ostatní assety ve stejné dávce |

Upozornění (Warn) z fáze překladu neovlivní celou dávku, ale jsou připojena k textu odpovědi vrácené AI.

### 7.1 Diagnostické kódy fáze překladu

Diagnostické kódy fáze překladu se dělí na `FM1xxx` (vrstva frameworku / hromadného sestavování) a `FM11xx` (vrstva ověřování členů a volání). Při úrovni **Error** se celá dávka ukončí a IR nejde na Bridge; **Warning** se pouze zaznamená bez přerušení (viz `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`).

| Kód chyby | Úroveň | Význam | Místo vyvolání |
|--------|------|------|----------|
| `FM1000` | Error | Kód DSL je prázdný | `BatchIRAssembler` |
| `FM1001` | Error | Nerozpoznaná doména: žádný atribut v bloku není v `DomainMap`, nebo blok neobsahuje atribut domény | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | Selhání překladu domény (obecný záložní kód při výjimce translatoru) | `BatchIRAssembler` / translatory jednotlivých domén |
| `FM1003` | Warning | V bloku se vyskytl člen bez označení doménovým atributem (např. v bloku AnimBlueprint chybí `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`), tento člen je přeskočen | translatory jednotlivých domén |
| `FM1004` | Error | Neplatná hodnota Mode, nebo na místě booleovského literálu obsah jiný než `true` / `false` | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | Chybí povinný parametr: `Mode` (`Create` / `Update` / `Delete`) nebo `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | V DSL není žádný deklarační blok nejvyšší úrovně (class / struct / enum) | `BatchIRAssembler` |
| `FM1007` | Error | IR vytvořené blokem není platný JSON, nebo nejvyšší úroveň není objekt JSON | `BatchIRAssembler` |
| `FM1101` | Warning | Translator narazil na neznámý / nepodporovaný člen nebo syntaxi, člen přeskočí a pokračuje | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | Volaná funkce v prohledávaném indexu neexistuje, nebo existuje deklarace, ale žádné přetížení neodpovídá místu volání | `DslValidator` |
| `FM1103` | Error | Počet pozičních argumentů překračuje počet parametrů funkce | `DslValidator` |
| `FM1104` | Error | Pojmenovaný argument v parametrech funkce neexistuje | `DslValidator` |

> Uvedená tabulka vychází ze souborů `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` a `Commercial\ForgeMind.Dsl\` (`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`); část `FM11xx` patří k implementaci ověřování členů v komerčním pluginu.

### 7.2 Hlavní kódy chyb na úrovni assetu (fáze aplikace)

| Kód chyby | Význam |
|--------|------|
| `ASSET_NOT_FOUND` | Cesta assetu neexistuje (scénář update / delete) |
| `ASSET_ALREADY_EXISTS` | Cesta již existuje (scénář create, ve výchozím nastavení se nepřepisuje) |
| `ASSET_TYPE_MISMATCH` | Nesoulad typu |
| `ASSET_LOCKED` | Asset je v editoru uzamčen |

---

## 8. Rozšiřování domén DSL

### 8.1 Složení domény

Kompletní doména DSL se skládá z těchto částí:

1. **Označení Attribute** – např. `[Blueprint]`, `[Material]`, slouží k rozpoznání při směrování
2. **Implementace translatoru domény** – zajišťuje překlad deklarací DSL dané domény na IR JSON
3. **Dokumentace syntaxe DSL** – definuje pravidla deklarací a parametry Attribute pro danou doménu
4. **Konvence schématu IR** – definuje strukturu JSON pro `definition` / `patches` dané domény
5. **Obsluha domény v Companionu** – odpovídající implementace na straně enginu, která aplikuje assety v editoru podle IR

### 8.2 Základní kroky pro přidání nové domény

1. Definujte název kořenového Attribute domény (např. `[NewDomain]`)
2. Implementujte translator domény (zděďte základní třídu translatoru, přepište metody průchodu syntaktickým stromem pro extrakci sémantiky domény a vytvořte IR JSON)
3. Zaregistrujte jej do frameworku, aby parser mohl podle `assetType` najít daný translator
4. Napište dokumentaci syntaxe DSL a konvence schématu IR
5. Implementujte odpovídající obsluhu domény na straně Companionu v enginu

Přidání nové domény **nevyžaduje úpravu kódu hostitele** – framework objevuje translatory nových domén prostřednictvím registračního mechanismu.

### 8.3 Principy implementace translatoru

Translator se řídí následujícím kontraktem chování, který je třeba dodržet při rozšiřování domén DSL:

- **Čistá funkce**: vstupem translatoru je řetězec DSL, výstupem IR JSON, bez vedlejších efektů a bez zbytkového stavu. Zajišťuje, že stejná DSL vždy vytvoří stejné IR.
- **Pouze syntaktická analýza**: translator neprovádí kompilaci C#, nepřistupuje na disk ani neřeší externí assety, pouze překládá syntaktický tvar DSL na IR. Sémantickou validaci zajišťuje strana enginu.
- **Zotavení z chyb**: snese nestandardní zápisy v DSL (např. přiřazení řetězce aliasu using) a nepřeruší kvůli tomu překlad.
- **Degradace neznámé syntaxe**: u syntaxe, kterou nelze přesně přeložit, ohlásí upozornění místo chyby a ponechá ji k řešení ve fázi aplikace v enginu.

---

## 9. Hranice open source a komerční části

Schopnosti DSL ve ForgeMind se dělí na dvě části:

### 9.1 OpenSource (veřejné jádro)

Open-source jádro poskytuje hostitelský framework DSL, kód se nachází v `OpenSource\ForgeMindServer\DSL\`:

- **Rámec parseru**: `ParserFactory.cs` (jednorázové `ParseText` přes Roslyn → rozdělení na bloky podle deklarací nejvyšší úrovně → rozpoznání `assetType` z atributů v hlavičce, včetně 28 položek mapování `DomainMap`), `UnrecognizedDomainException.cs`
- **Rozšiřovací kontrakt a registry**: `ITranslator.cs` / `TranslatorRegistry.cs` (registrace a vyhledávání translatorů domén), `IIrConverter.cs` / `IrConverterRegistry.cs` (registrace IR konvertorů jednotlivých domén)
- **Diagnostický kanál**: `DiagnosticReporter.cs` (`DiagnosticEntry` / `DiagnosticSeverity`, diagnostika a IR jsou dva oddělené kanály, diagnostika nevstupuje do payloadu Bridge)
- **Katalog členů**: `Catalog\ParentAssetMemberIndex.cs` (index členů rodičovského assetu)
- **Open source neobsahuje translatory domén**: konkrétní překladová logika domén (blueprint, materiál, behavior tree apod.) není součástí open-source jádra

### 9.2 Commercial (komerční rozšíření)

Komerční rozšiřující modul `Commercial\ForgeMind.Dsl\` poskytuje nad open-source frameworkem:

- **Všechny konkrétní translatory domén**: `Translators\` (Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, dále sdílené `TranslatorKit.cs` a `GraphCallLowering.cs`)
- **Hromadné sestavování a základní třídy**: `BatchIRAssembler.cs` (rozdělení na bloky → překlad → sestavení Batch IR, vytváří diagnostiku `FM1000`–`FM1007`), `DomainTranslatorBase.cs` (základ pro parsování a validaci Path / Mode)
- **Ověřování členů / volání**: `Validation\DslValidator.cs` (`FM1102`–`FM1104`)
- **Vstupní bod MCP nástroje `dsl`**: `DslTool.cs` + sestavení pluginu `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **IR konvertory**: `PluginIrConverter.cs` (zpracování IR specifické pro doménu) ve spojení s `ParentAssetPrefetcher.cs` (předběžné načtení rodičovského assetu)

> Open-source jádro definuje framework a rozšiřovací mechanismus; konkrétní doménové schopnosti (syntaxe DSL a translatory pro blueprinty, materiály, behavior tree apod.) poskytuje komerční rozšiřující modul. Uživatelé open source mohou na základě frameworku registrovat vlastní translatory domén a rozšířit tak své schopnosti DSL.

---

## 10. Omezení chování a principy designu

| Štítek | Chování DSL | Význam |
|------|----------|------|
| Styl syntaxe | Napodobuje C# | C# je v trénovacích datech AI nejvíce zastoupen, což snižuje mentální zátěž |
| Souřadnice uzlů | DSL je nevyjadřuje | Zaměřuje se pouze na topologickou sémantiku „co existuje a jak je to propojeno"; rozvržení generuje engine automaticky |
| Path povinné | Ano | Konvence pojmenování a příslušnost k modulu určuje AI explicitně |
| Shoda verzí | Přesná hlavní verze | `version` v IR musí odpovídat hlavní verzi enginu |
| Transakční strategie | Bez rollbacku | Selhání části assetů ve stejné dávce neovlivní ostatní assety |
| Zkušební běh | Neexistuje | IR se pouze odesílá do enginu a nevrací se volajícímu |
| Nerozpoznaný Attribute | Ukončení celé dávky | Tichý návrat by způsobil, že by AI nevědomky vytvořila assety nesprávného typu |
| Update patch | Vyjadřuje cílový stav | Patch nenese pole op, operaci odvozuje Companion podle existence členu |

---

## 11. Rychlý přehled

### Šablona deklaračního bloku DSL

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

### Šablona IR jednoho assetu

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

### Přehled pipeline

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

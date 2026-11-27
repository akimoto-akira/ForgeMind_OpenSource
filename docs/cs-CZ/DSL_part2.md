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

# ForgeMind DSL (Domain-Specific Language)

> Ten dokument opisuje, czym jest ForgeMind DSL, jak działa oraz jaką rolę odgrywa w całym systemie. Jest skierowany do programistów, którzy chcą poznać lub używać ForgeMind DSL.

---

## 1. Czym jest DSL

**DSL (Domain-Specific Language, język dziedzinowy)** to w ForgeMind **deklaratywny kanał kodu**, za pomocą którego AI masowo tworzy i modyfikuje zasoby silnika gier.

Pozwala on AI opisywać w czytelnym tekście o składni zbliżonej do C# zasoby silnika, które mają zostać utworzone lub zmodyfikowane (np. blueprinty, materiały, drzewa zachowań), a następnie — poprzez translator — przekształcić je w ustrukturyzowaną reprezentację pośrednią (IR, Intermediate Representation) i wysłać do edytora silnika w celu zastosowania.

### 1.1 Model rdzeniowy

Zrozumienie rdzenia ForgeMind DSL polega na zrozumieniu poniższego potoku:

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

Ten potok dzieli się na dwa etapy:

- **Faza tłumaczenia** (strona serwera MCP): tekst DSL jest tłumaczony przez parser na IR JSON. Translator wykonuje wyłącznie analizę składniową — nie kompiluje, nie rozwiązuje odwołań zewnętrznych i nie uzyskuje dostępu do dysku. Każdy błąd tłumaczenia przerywa całą partię, a IR nie jest wysyłany do silnika.
- **Faza aplikacji** (strona silnika): Companion odbiera IR JSON i kolejno dla każdego zasobu stosuje operacje utworzenia/aktualizacji/usunięcia. Niepowodzenie jednego zasobu nie wpływa na pozostałe zasoby w tej samej partii.

### 1.2 Relacja między DSL a MCP Action

Zdolności sterowania AI w ForgeMind pochodzą z dwóch rodzajów narzędzi:

| Wymiar | MCP Action | DSL |
|------|-----------|-----|
| Ziarnistość | Precyzyjna kontrola pojedynczego obiektu | Deklaratywne masowe tworzenie/modyfikacja |
| Przykład | Dodanie jednej zmiennej, połączenie jednego przewodu | Utworzenie całego zasobu blueprintu jednym fragmentem tekstu |
| Kanał | Bezpośrednio przez Bridge do silnika | Najpierw tłumaczenie na IR, następnie wysyłka przez Bridge |
| Przeznaczenie | Dopracowanie szczegółów | Budowa całej architektury |

Oba mechanizmy są wobec siebie **komplementarne** — DSL odpowiada za masową budowę „od zera”, a Action za precyzyjne dopracowanie „od istniejącego do doskonałego”.

---

## 2. Miejsce DSL w systemie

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

Miejsce DSL w ForgeMind:
- AI wyprowadza tekst deklaracji DSL
- Narzędzie MCP `dsl` odbiera tekst i wywołuje translator, który tworzy IR JSON
- IR JSON jest wysyłany przez TCP Bridge do działającego edytora silnika
- Companion (adapter silnika) stosuje go w edytorze i kończy tworzenie zasobu

---

## 3. Podstawowy styl składni DSL

DSL zapożycza kształt składni C#, ale **nie przechodzi przez kompilator C#**. Naśladuje sposób pisania w C#, jednak analizę semantyczną wewnątrz kompilatora (kontrolę typów, rozstrzyganie przeciążeń itd.) przejmuje na siebie sam translator.

### 3.1 Struktura bloku deklaracji

Każdy blok deklaracji DSL to deklaracja klasy najwyższego poziomu (lub struct/enum) opatrzona atrybutem `[Attribute]`:

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // deklaracje składowych: zmienne, komponenty, funkcje itd.
}
```

### 3.2 Tryby Create / Update / Delete

Wszystkie domeny jednolicie obsługują trzy tryby operacji:

| Wartość Mode | Znaczenie | Ładunek |
|---------|------|------|
| `Create` | Utworzenie nowego zasobu | `definition` (pełna definicja zasobu) |
| `Update` | Modyfikacja istniejącego zasobu | `patches` (tablica stanów docelowych na poziomie składowych) |
| `Delete` | Usunięcie całego zasobu | puste `patches` |

**Przykład Create:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Przykład Update:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // brak w zasobie → dodanie
    [Variable(Category = "Stats")]
    float Health = 90f;                    // już istnieje w zasobie → zastąpienie
    [Delete]                              // oznaczenie do usunięcia
    float LegacyVariable;                  // → usunięcie istniejącej składowej
}
```

Rzeczywisty typ operacji dla Delete (add / replace / delete) jest wnioskowany przez Companion na podstawie tego, czy składowa istnieje w zasobie docelowym oraz czy oznaczono ją atrybutem `[Delete]` — a nie na podstawie deklaracji DSL.

**Przykład Delete:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 Odwołania do innych zasobów — aliasy using

DSL obsługuje składnię aliasów using, służącą do upraszczania odwołań między zasobami:

```csharp
// using na poziomie pliku (obowiązuje dla wszystkich bloków)
using WoodTex = "/Game/Textures/T_Wood.uasset";

// using wewnątrz bloku (obowiązuje tylko w tym bloku)
[Blueprint(Path = "/Game/Chest/BP_GoldenChest", Mode = Create)]
public class BP_GoldenChest
{
    using GoldMat = "/Game/Materials/M_Gold.uasset";
    [Variable] MaterialInstance Mat = MaterialInstance(GoldMat);
}
```

Jest to konwencja składniowa DSL — za pomocą `using` można zmapować identyfikator na ciąg ścieżki zasobu, co ułatwia odwoływanie się do niego w deklaracjach.

### 3.4 Odwołania typów między blokami

Oprócz jawnego using DSL obsługuje również niejawne odwołania typów między blokami:

Jeśli deklaracja najwyższego poziomu to `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`, to w kolejnych blokach można bezpośrednio używać identyfikatora `BP_Hunter`, który zostanie automatycznie rozwiązany na ścieżkę zasobu `"/Game/AI/BP_Hunter"`.

### 3.5 Komentarze

DSL obsługuje komentarze w stylu C#:
- `//` komentarz jednoliniowy
- `/* */` komentarz blokowy

Komentarze nie generują danych wyjściowych IR.

---

## 4. IR (reprezentacja pośrednia)

IR to pośredni produkt tłumaczenia między translatorem a Companion — ustrukturyzowany opis zasobu w formacie JSON. Stanowi „język pomostowy” między DSL a silnikiem.

### 4.1 Batch IR a IR pojedynczego zasobu

**Batch IR** (wiele zasobów w partii):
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

**IR pojedynczego zasobu**:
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

### 4.2 Opis pól IR pojedynczego zasobu

| Pole | Typ | Opis |
|------|------|------|
| `version` | string | Wersja silnika (np. `"5.6"`), musi dokładnie odpowiadać głównej wersji silnika |
| `assetType` | string | Typ domeny (określany przez Attribute na bloku) |
| `path` | string | Ścieżka zasobu (wymagana) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | Czy kompilować po zastosowaniu (domyślnie true) |
| `save` | bool | Czy zapisać na dysku po zastosowaniu |
| `patches` | array | Wymagane w trybie update (stan docelowy na poziomie składowych, bez pola op) |
| `definition` | object | Wymagane w trybie create (pełna definicja zasobu) |

> **Ścisłe ograniczenia trybu i ładunku**: `mode=create` musi zawierać `definition`, a nie może zawierać `patches`; `mode=update` musi zawierać `patches`, a nie może zawierać `definition`; `mode=delete` zawiera puste `patches`. Niespójność oznacza nieprawidłowy ładunek.

### 4.3 Symetria dwukierunkowa

IR w ForgeMind używa **tej samej struktury payloadu** w „kierunku zapisu” (`apply_asset_ir`) i „kierunku odczytu” (`get_asset_ir`):

| Kierunek | Polecenie | Wartość `mode` |
|------|------|----------|
| Zapis | `apply_asset_ir` | `create` / `update` / `delete` |
| Odczyt | `get_asset_ir` | `read` |

Dzięki temu AI może „odczytać → zmienić mode → zapisać z powrotem” ten sam IR bez konwersji schematu.

---

## 5. Rozpoznawanie domeny i routing

### 5.1 Attribute określa domenę

Każdy blok deklaracji w tekście DSL automatycznie określa typ zasobu na podstawie dołączonego znacznika `[Attribute]`:

```csharp
[Blueprint(Path = "...")]          // → translator blueprintów → assetType = "blueprint"
[Material(Path = "...")]           // → translator materiałów → assetType = "material"
[BehaviorTree(Path = "...")]       // → translator drzew zachowań → assetType = "behavior_tree"
```

**Tabela mapowania Attribute → assetType** (odpowiada jeden do jednego `DomainMap` w `OpenSource\ForgeMindServer\DSL\ParserFactory.cs`, łącznie 28 pozycji; kolejność tabeli to kolejność deklaracji w kodzie źródłowym — atrybuty swoiste najpierw, atrybuty ogólne później):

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

> Powyższa tabela jest podstawą **rozpoznawania domeny** po stronie hosta (decyduje o `assetType`); to, czy dla danej domeny istnieje rzeczywisty translator, zależy od tego, czy zarejestrowano odpowiedni `ITranslator` (zob. §9). `material_instance_constant` jest deklarowany przez `[MaterialInstance]`, a nie wnioskowany z `[Material]`.

### 5.2 Reguły routingu

- Parser dla każdego bloku deklaracji bierze pod uwagę wyłącznie **tekst nagłówka deklaracji** (od początku bloku do pierwszego niecytowanego `{` lub `;`) przy dopasowywaniu nazwy domeny, dlatego atrybuty na poziomie składowych nie uczestniczą w rozpoznawaniu domeny
- Dopasowanie jest dokładne na poziomie tokenów (wyrażenie regularne `\[([A-Za-z_][A-Za-z0-9_]*)` pobiera nazwę atrybutu, a następnie wykonuje wyszukiwanie dokładne Ordinal w tabeli mapowania), bez dopasowywania podciągów
- Gdy w jednym bloku występuje wiele atrybutów, **wybierany jest pierwszy w kolejności zapisu w kodzie źródłowym atrybut trafiający w tabelę mapowania** (a nie pierwszy w kolejności tabeli mapowania):
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - Jeśli zapisano `[Serializable]`, `[Blueprint(Path="...")]`, `[WidgetBlueprint]` w takiej kolejności, że `[Blueprint]` występuje wcześniej, trafieniem będzie `blueprint` — atrybuty swoiste muszą być zapisane przed atrybutami ogólnymi
- **Nierozpoznany Attribute nie powoduje cichego przejścia awaryjnego**: gdy żaden atrybut w bloku nie trafia w tabelę mapowania, zgłaszany jest wyjątek `UnrecognizedDomainException` (`FM1001`), który przerywa całą partię

### 5.3 Mieszanie wielu domen w jednym DSL

Jeden tekst DSL może zawierać **dowolną liczbę bloków deklaracji dowolnych domen**:

```csharp
using WoodTex = "/Game/Textures/T_Wood.uasset";

// ── Blok 1: domena blueprint ──
[Blueprint(Path = "/Game/AI/BP_Hunter", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Hunter
{
    [Variable(Category = "Stats")]
    float Health = 100f;
}

// ── Blok 2: domena drzewa zachowań ──
[BehaviorTree(Path = "/Game/AI/BT_Hunter", Mode = Create)]
public class BT_Hunter { }

// ── Blok 3: domena materiału ──
[Material(Path = "/Game/Materials/M_Wood", Mode = Create)]
public function M_Wood
{
    BaseColor = Texture2D(WoodTex);
    Roughness = 0.7f;
}
```

Wszystkie bloki deklaracji w tym samym DSL są tłumaczone niezależnie i niezależnie tworzą IR, a następnie składane w jeden Batch IR i wysyłane razem przez Bridge do silnika.

---

## 6. Bridge i Companion

### 6.1 Transport przez Bridge

IR jest wysyłany do edytora silnika przez lokalny most TCP:
- Warstwa mostu odpowiada za niezawodne dostarczenie IR na stronę silnika
- Bridge to lokalna infrastruktura komunikacji międzyprocesowej ForgeMind — strona hosta utrzymuje serwer mostu, a strona adaptera silnika utrzymuje klienta mostu

### 6.2 Zadania Companion

Companion to wtyczka adaptera wewnątrz silnika (np. ForgeMindForUE). Jej zadania obejmują:

1. **Odbiór IR JSON** → dyspozycja do handlera domeny silnika według `assetType`
2. **Create**: zbudowanie pełnego zasobu według `definition` → rejestracja w rejestrze zasobów → opcjonalna kompilacja → opcjonalny zapis na dysku
3. **Update**: zastosowanie modyfikacji na poziomie składowych według `patches` (add / replace / delete wnioskowane przez Companion)
4. **Delete**: wyładowanie pakietu zasobu → usunięcie z rejestru zasobów → usunięcie pliku z dysku
5. **Raportowanie wyników**: zwrot success / error dla każdego zasobu; w kierunku zapisu zwracane jest `patchResults[].actualOp`

> Niepowodzenie jednego zasobu nie wpływa na pozostałe zasoby w tej samej partii (brak wycofywania transakcji) — to świadoma decyzja projektowa ForgeMind: przestrzeń stanów zasobów edytora jest duża, a koszt transakcji wysoki, więc częściowy sukces jest lepszy niż całkowita rezygnacja.

---

## 7. Diagnostyka i obsługa błędów

Obsługa błędów DSL dzieli się na dwa etapy:

| Etap | Typ błędu | Sposób obsługi |
|------|----------|----------|
| Faza tłumaczenia (strona MCP) | Błąd składni, nierozpoznany Attribute, brak wymaganego parametru itp. | Każdy Error → przerwanie całej partii, IR nie trafia do Bridge |
| Faza aplikacji (strona Companion) | Zasób nie istnieje, niezgodność typów, błąd kompilacji itp. | Niepowodzenie pojedynczego zasobu nie wpływa na pozostałe zasoby w partii |

Ostrzeżenia z fazy tłumaczenia (Warn) nie wpływają na całą partię, ale są dołączane do tekstu odpowiedzi zwracanej do AI.

### 7.1 Kody diagnostyczne fazy tłumaczenia

Kody diagnostyczne fazy tłumaczenia dzielą się na `FM1xxx` (warstwa frameworku / montażu partii) i `FM11xx` (warstwa walidacji składowych i wywołań). Przy poziomie **Error** cała partia jest przerywana, a IR nie trafia do Bridge; **Warning** jest tylko rejestrowane, bez przerwania (zob. `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`).

| Kod błędu | Poziom | Znaczenie | Miejsce wywołania |
|--------|------|------|----------|
| `FM1000` | Error | Kod DSL jest pusty | `BatchIRAssembler` |
| `FM1001` | Error | Nierozpoznana domena: żaden atrybut w bloku nie występuje w `DomainMap` lub w bloku nie ma atrybutu domeny | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | Niepowodzenie tłumaczenia domeny (ogólny kod awaryjny przy wyjątku translatora) | `BatchIRAssembler` / translatory domen |
| `FM1003` | Warning | W bloku występuje składowa bez znacznika domeny (np. w bloku AnimBlueprint brak `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`); składowa jest pomijana | translatory domen |
| `FM1004` | Error | Nieprawidłowa wartość Mode lub w miejscu literału logicznego podano treść inną niż `true` / `false` | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | Brak wymaganego parametru: `Mode` (`Create` / `Update` / `Delete`) lub `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | W DSL nie ma żadnego bloku deklaracji najwyższego poziomu (class / struct / enum) | `BatchIRAssembler` |
| `FM1007` | Error | IR utworzony przez blok nie jest prawidłowym JSON-em lub najwyższy poziom nie jest obiektem JSON | `BatchIRAssembler` |
| `FM1101` | Warning | Translator napotkał nieznaną / nieobsługiwaną składową lub składnię — pomija tę składową i kontynuuje | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | Wywoływana funkcja nie istnieje w indeksie skanowania albo istnieje deklaracja, ale żadne przeciążenie nie pasuje do miejsca wywołania | `DslValidator` |
| `FM1103` | Error | Liczba argumentów pozycyjnych przekracza liczbę parametrów funkcji | `DslValidator` |
| `FM1104` | Error | Nazwany argument nie istnieje w parametrach funkcji | `DslValidator` |

> Powyższa tabela została zestawiona na podstawie `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` oraz `Commercial\ForgeMind.Dsl\` (`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`); segment `FM11xx` należy do implementacji walidacji składowych w wtyczce komercyjnej.

### 7.2 Główne kody błędów na poziomie zasobu (faza aplikacji)

| Kod błędu | Znaczenie |
|--------|------|
| `ASSET_NOT_FOUND` | Ścieżka zasobu nie istnieje (scenariusz update / delete) |
| `ASSET_ALREADY_EXISTS` | Ścieżka już istnieje (scenariusz create, domyślnie bez nadpisywania) |
| `ASSET_TYPE_MISMATCH` | Niezgodność typów |
| `ASSET_LOCKED` | Zasób jest zablokowany w edytorze |

---

## 8. Rozszerzanie domen DSL

### 8.1 Skład domeny

Kompletna domena DSL składa się z następujących części:

1. **Znacznik Attribute** — np. `[Blueprint]`, `[Material]`, używany do rozpoznawania routingu
2. **Implementacja translatora domeny** — odpowiada za tłumaczenie deklaracji DSL tej domeny na IR JSON
3. **Dokumentacja składni DSL** — definiuje reguły deklaracji i parametry atrybutów tej domeny
4. **Konwencja schematu IR** — definiuje strukturę JSON pól `definition` / `patches` tej domeny
5. **Handler domeny w Companion** — odpowiednia implementacja po stronie silnika, stosująca zasób w edytorze według IR

### 8.2 Podstawowe kroki dodawania nowej domeny

1. Zdefiniowanie nazwy głównego atrybutu domeny (np. `[NewDomain]`)
2. Implementacja translatora domeny (dziedziczenie po klasie bazowej translatora, override metod odwiedzających drzewo składni w celu wydobycia semantyki domeny i utworzenia IR JSON)
3. Rejestracja w frameworku, aby parser mógł znaleźć translator po `assetType`
4. Napisanie dokumentacji składni DSL i konwencji schematu IR
5. Implementacja odpowiedniego handlera domeny po stronie Companion w silniku

Dodanie nowej domeny **nie wymaga modyfikacji kodu hosta** — framework odnajduje translator nowej domeny poprzez mechanizm rejestracji.

### 8.3 Zasady implementacji translatora

Translator podlega następującemu kontraktowi zachowania, którego należy przestrzegać przy rozszerzaniu domen DSL:

- **Funkcja czysta**: wejściem translatora jest tekst DSL, wyjściem IR JSON — bez efektów ubocznych i bez resztek stanu. Zapewnia to, że ten sam fragment DSL zawsze daje identyczny IR.
- **Wyłącznie analiza składniowa**: translator nie wykonuje kompilacji C#, nie uzyskuje dostępu do dysku i nie rozwiązuje zewnętrznych zasobów — jedynie tłumaczy kształt składniowy DSL na IR. Walidacja semantyczna należy do strony silnika.
- **Odporność na błędy**: toleruje niestandardowe zapisy w DSL (np. przypisanie ciągu znaków do aliasu using) i nie przerywa z tego powodu tłumaczenia.
- **Degradacja przy nieznanej składni**: w przypadku składni, której nie można dokładnie przetłumaczyć, zgłaszane jest ostrzeżenie, a nie błąd, pozostawiając obsługę fazie aplikacji w silniku.

---

## 9. Granica między open source a wersją komercyjną

Zdolności DSL w ForgeMind dzielą się na dwie części:

### 9.1 OpenSource (publiczny rdzeń)

Rdzeń open source zapewnia framework hosta DSL; kod znajduje się w `OpenSource\ForgeMindServer\DSL\`:

- **Framework parsowania**: `ParserFactory.cs` (pojedyncze wywołanie Roslyn `ParseText` → podział na bloki według deklaracji najwyższego poziomu → rozpoznanie `assetType` po atrybutach nagłówka, z mapowaniem 28 pozycji `DomainMap`), `UnrecognizedDomainException.cs`
- **Kontrakt rozszerzeń i rejestr**: `ITranslator.cs` / `TranslatorRegistry.cs` (rejestracja i wyszukiwanie translatorów domen), `IIrConverter.cs` / `IrConverterRegistry.cs` (rejestracja konwerterów IR poszczególnych domen)
- **Kanał diagnostyczny**: `DiagnosticReporter.cs` (`DiagnosticEntry` / `DiagnosticSeverity`; diagnostyka i IR należą do dwóch osobnych kanałów, diagnostyka nie trafia do ładunku Bridge)
- **Katalog składowych**: `Catalog\ParentAssetMemberIndex.cs` (indeks składowych zasobu nadrzędnego)
- **Open source nie zawiera translatorów domen**: logika tłumaczenia konkretnych domen (blueprint, materiał, drzewo zachowań itd.) nie jest częścią publicznego rdzenia

### 9.2 Commercial (rozszerzenie komercyjne)

Moduł rozszerzenia komercyjnego `Commercial\ForgeMind.Dsl\` zapewnia na bazie frameworku open source:

- **Wszystkie translatory konkretnych domen**: `Translators\` (Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, a dodatkowo wspólne `TranslatorKit.cs` i `GraphCallLowering.cs`)
- **Montaż partii i klasy bazowe**: `BatchIRAssembler.cs` (podział na bloki → tłumaczenie → montaż Batch IR, tworzenie diagnostyki `FM1000`–`FM1007`), `DomainTranslatorBase.cs` (bazowa linia parsowania i walidacji Path / Mode)
- **Walidacja składowych / wywołań**: `Validation\DslValidator.cs` (`FM1102`–`FM1104`)
- **Punkt wejścia narzędzia MCP `dsl`**: `DslTool.cs` wraz z montażem wtyczki `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **Konwertery IR**: `PluginIrConverter.cs` (obsługa IR swoista dla domeny) we współpracy z `ParentAssetPrefetcher.cs` (wstępne pobieranie zasobu nadrzędnego)

> Rdzeń open source definiuje framework i mechanizm rozszerzeń; zdolności konkretnych domen (składnia DSL i translatory blueprintów, materiałów, drzew zachowań itd.) dostarcza moduł rozszerzenia komercyjnego. Użytkownicy open source mogą rejestrować własne translatory domen na bazie frameworku i rozszerzać swoje zdolności DSL.

---

## 10. Ograniczenia zachowania i zasady projektowe

| Etykieta | Zachowanie DSL | Znaczenie |
|------|----------|------|
| Styl składni | Naśladuje C# | W danych treningowych AI C# występuje najczęściej, co zmniejsza obciążenie poznawcze |
| Współrzędne węzłów | DSL ich nie wyraża | Skupia się wyłącznie na semantyce topologii „co istnieje i jak jest połączone”; układ jest generowany automatycznie przez silnik |
| Wymagane Path | Tak | Konwencję nazewnictwa i przynależność modułową AI określa jawnie |
| Zgodność wersji | Dokładna wersja główna | `version` w IR musi odpowiadać głównej wersji silnika |
| Strategia transakcji | Bez wycofywania | Niepowodzenie części zasobów w partii nie wpływa na pozostałe zasoby |
| Próba na sucho | Nie istnieje | IR jest tylko wysyłany do silnika i nie jest zwracany wywołującemu |
| Nierozpoznany Attribute | Przerwanie całej partii | Ciche przejście awaryjne powodowałoby, że AI nieświadomie tworzyłoby zasoby błędnego typu |
| Patch w Update | Wyraża stan docelowy | Patch nie zawiera pola op; operację wnioskuje Companion na podstawie istnienia składowej |

---

## 11. Szybka ściągawka

### Szablon bloku deklaracji DSL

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

### Szablon IR pojedynczego zasobu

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

### Skrót potoku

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

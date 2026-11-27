# ForgeMind DSL (domänenspezifische Sprache)

> Dieses Dokument erklärt, was die ForgeMind-DSL ist, wie sie funktioniert und welche Rolle sie im Gesamtsystem spielt. Es richtet sich an Entwickler, die die ForgeMind-DSL verstehen oder verwenden möchten.

---

## 1. Was ist die DSL

**DSL (Domain-Specific Language, domänenspezifische Sprache)** ist in ForgeMind der **deklarative Codekanal**, über den die KI Spiel-Engine-Assets in großen Mengen erstellt und ändert.

Sie erlaubt der KI, mit lesbarem Text nahe der C#-Syntax die zu erstellenden oder zu ändernden Engine-Assets (etwa Blueprints, Materialien, Behavior Trees) zu beschreiben; ein Translator wandelt das anschließend in eine strukturierte Zwischendarstellung (IR, Intermediate Representation) um, die dann an den Engine-Editor gesendet und dort angewendet wird.

### 1.1 Kernmodell

Den Kern der ForgeMind-DSL versteht man über die folgende Pipeline:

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

Diese Pipeline hat zwei Phasen:

- **Übersetzungsphase** (Seite des MCP-Servers): Der DSL-Text wird vom Parser in IR-JSON übersetzt. Der Translator betreibt nur Syntaxanalyse; er kompiliert nicht, löst keine externen Referenzen auf und greift nicht auf die Festplatte zu. Jeder Übersetzungsfehler beendet die gesamte Charge, die IR wird nicht an die Engine gesendet.
- **Anwendungsphase** (Engine-Seite): Der Companion empfängt das IR-JSON und wendet Erstellen/Aktualisieren/Löschen Asset für Asset an. Der Fehler eines Assets beeinträchtigt andere Assets derselben Charge nicht.

### 1.2 Verhältnis von DSL und MCP-Action

Die KI-Steuerungsfähigkeiten von ForgeMind stammen aus zwei Tool-Klassen:

| Dimension | MCP Action | DSL |
|------|-----------|-----|
| Granularität | präzise Steuerung eines einzelnen Elements | deklaratives Erstellen/Ändern in großen Mengen |
| Beispiel | eine Variable hinzufügen, eine Leitung verbinden | mit einem Text ein komplettes Blueprint-Asset erstellen |
| Kanal | direkt über die Bridge an die Engine | zuerst in IR übersetzen, dann über die Bridge senden |
| Ausrichtung | Detailanpassung | Aufbau der Gesamtarchitektur |

Beide sind **komplementär** – die DSL übernimmt den Massenaufbau „von null auf eins", die Action die Feinabstimmung „von vorhanden zu gut".

---

## 2. Position der DSL im System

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

Die Position der DSL in ForgeMind:
- Die KI gibt deklarativen DSL-Text aus
- Das MCP-Tool `dsl` empfängt den Text und ruft den Translator auf, der IR-JSON erzeugt
- Das IR-JSON wird über die TCP-Bridge an den laufenden Engine-Editor gesendet
- Der Companion (Engine-Adapter) wendet es im Editor an und schließt die Asset-Erzeugung ab

---

## 3. Grundlegender Syntaxstil der DSL

Die DSL leiht sich die syntaktische Form von C#, **durchläuft aber keinen C#-Compiler**. Sie imitiert die Schreibgewohnheiten von C#, übernimmt jedoch die compilerinterne Semantikanalyse (Typ-Prüfung, Overload-Auflösung usw.) selbst im Translator.

### 3.1 Struktur eines Deklarationsblocks

Jeder DSL-Deklarationsblock ist eine Top-Level-Deklaration einer Klasse (oder struct/enum) mit `[Attribute]`:

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 变量、组件、函数等成员声明
}
```

### 3.2 Modi Create / Update / Delete

Alle Domänen unterstützen einheitlich drei Operationsmodi:

| Mode-Wert | Bedeutung | Nutzlast |
|---------|------|------|
| `Create` | neues Asset erstellen | `definition` (vollständige Asset-Definition) |
| `Update` | vorhandenes Asset ändern | `patches` (Array von Zielzuständen auf Mitgliedsebene) |
| `Delete` | gesamtes Asset löschen | leere `patches` |

**Create-Beispiel:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```

**Update-Beispiel:**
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

Der tatsächliche Operationstyp bei Delete (add / replace / delete) wird vom Companion daraus abgeleitet, ob das Mitglied im Ziel-Asset existiert und ob `[Delete]` markiert ist – nicht aus der DSL-Deklaration.

**Delete-Beispiel:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```

### 3.3 Referenzieren anderer Assets — using-Alias

Die DSL unterstützt die using-Alias-Syntax, um assetübergreifende Referenzen zu vereinfachen:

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

Das ist eine Syntaxkonvention der DSL – mit `using` lässt sich ein Bezeichner auf einen Asset-Pfadstring abbilden, was Referenzen in Deklarationen erleichtert.

### 3.4 Blockübergreifende Typreferenzen

Neben explizitem using unterstützt die DSL auch implizite blockübergreifende Typreferenzen:

Ist eine Top-Level-Deklaration `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`, kann in späteren Blöcken direkt der Bezeichner `BP_Hunter` verwendet werden; er wird automatisch zum Asset-Pfad `"/Game/AI/BP_Hunter"` aufgelöst.

### 3.5 Kommentare

Die DSL unterstützt Kommentare im C#-Stil:
- `//` einzeiliger Kommentar
- `/* */` Blockkommentar

Kommentare erzeugen keine IR-Ausgabe.

---

## 4. IR (Zwischendarstellung)

Die IR ist das Zwischenprodukt der Übersetzung zwischen Translator und Companion – eine strukturierte Asset-Beschreibung im JSON-Format. Sie ist die „Brückensprache" zwischen DSL und Engine.

### 4.1 Batch-IR und Einzelasset-IR

**Batch-IR** (mehrere Assets in einer Charge):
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

**Einzelasset-IR**:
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

### 4.2 Felder der Einzelasset-IR

| Feld | Typ | Beschreibung |
|------|------|------|
| `version` | string | Engine-Version (etwa `"5.6"`), muss exakt zur Hauptversion der Engine passen |
| `assetType` | string | Domänentyp (bestimmt durch das Attribute am Block) |
| `path` | string | Asset-Pfad (erforderlich) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | ob nach dem Anwenden kompiliert wird (Standard true) |
| `save` | bool | ob nach dem Anwenden auf die Festplatte gespeichert wird |
| `patches` | array | im update-Modus erforderlich (Zielzustände auf Mitgliedsebene, ohne op-Feld) |
| `definition` | object | im create-Modus erforderlich (vollständige Asset-Definition) |

> **Strenge Bindung von Modus und Nutzlast**: `mode=create` muss `definition` mitführen und darf kein `patches` enthalten; `mode=update` muss `patches` mitführen und darf keine `definition` enthalten; `mode=delete` führt leere `patches` mit. Abweichungen sind ungültige Nutzlasten.

### 4.3 Bidirektionale Symmetrie

Die IR von ForgeMind nutzt in „Schreibrichtung" (`apply_asset_ir`) und „Leserichtung" (`get_asset_ir`) **dieselbe Payload-Struktur**:

| Richtung | Kommando | `mode`-Wert |
|------|------|----------|
| Schreiben | `apply_asset_ir` | `create` / `update` / `delete` |
| Lesen | `get_asset_ir` | `read` |

Dadurch kann die KI dieselbe IR „lesen → mode ändern → zurückschreiben", ohne Schema-Konvertierung.

---

## 5. Domänenerkennung und Routing

### 5.1 Das Attribute bestimmt die Domäne

Jeder Deklarationsblock im DSL-String bestimmt seinen Asset-Typ automatisch über das mitgeführte `[Attribute]`:

```csharp
[Blueprint(Path = "...")]          // → 蓝图翻译器 → assetType = "blueprint"
[Material(Path = "...")]           // → 材质翻译器 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 行为树翻译器 → assetType = "behavior_tree"
```

**Zuordnungstabelle Attribute → assetType** (entspricht eins zu eins der `DomainMap` in `OpenSource\ForgeMindServer\DSL\ParserFactory.cs`, insgesamt 28 Einträge; die Tabellenreihenfolge ist die Deklarationsreihenfolge im Quellcode, spezielle Attribute zuerst, allgemeine danach):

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

> Die obige Tabelle ist die Grundlage der **Domänenerkennung** auf Host-Seite (sie bestimmt `assetType`); ob für eine Domäne tatsächlich ein Translator verfügbar ist, hängt davon ab, ob der entsprechende `ITranslator` registriert wurde (siehe §9). `material_instance_constant` wird durch `[MaterialInstance]` deklariert und nicht aus `[Material]` abgeleitet.

### 5.2 Routing-Regeln

- Der Parser entnimmt für jeden Deklarationsblock nur den **Kopftext der Deklaration** (vom Blockanfang bis zum ersten nicht in Anführungszeichen stehenden `{` oder `;`) für die Domänenzuordnung; Attribute auf Mitgliedsebene nehmen daher an der Domänenerkennung nicht teil
- Die Zuordnung erfolgt tokenweise exakt (ein regulärer Ausdruck `\[([A-Za-z_][A-Za-z0-9_]*)` erfasst den Attributnamen, danach wird in der Zuordnungstabelle eine exakte Ordinal-Suche durchgeführt), keine Teilstring-Suche
- Treten in einem Block mehrere Attribute auf, wird **das erste in der Quellreihenfolge, das in der Zuordnungstabelle vorkommt**, verwendet (nicht die Reihenfolge der Tabelle):
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - Wird dagegen `[Serializable]`, `[Blueprint(Path="...")]`, `[WidgetBlueprint]` geschrieben und `[Blueprint]` zuerst platziert, ist das Ergebnis `blueprint` – spezielle Attribute müssen vor allgemeinen stehen
- **Unbekannte Attribute führen nicht zu einem stillen Rückfall**: Passt kein Attribut des Blocks zur Zuordnungstabelle, wird `UnrecognizedDomainException` (`FM1001`) ausgelöst und die gesamte Charge beendet

### 5.3 Mehrere Domänen in einer DSL mischen

Ein DSL-String kann Deklarationsblöcke in **beliebiger Anzahl und beliebiger Domäne** enthalten:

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

Alle Deklarationsblöcke derselben DSL werden unabhängig übersetzt und erzeugen je eigene IR; sie werden zu einer Batch-IR zusammengesetzt und über die Bridge gemeinsam an die Engine gesendet.

---

## 6. Bridge und Companion

### 6.1 Bridge-Übertragung

Die IR wird über eine lokale TCP-Bridge an den Engine-Editor gesendet:
- Die Bridge-Schicht stellt die zuverlässige Zustellung der IR an die Engine-Seite sicher
- Die Bridge ist die lokale Interprozess-Infrastruktur von ForgeMind; die Host-Seite betreibt den Bridge-Server, die Engine-Adapter-Seite den Bridge-Client

### 6.2 Aufgaben des Companion

Der Companion ist das Adapter-Plugin in der Engine (etwa ForgeMindForUE). Seine Aufgaben:

1. **IR-JSON empfangen** → nach `assetType` an den Domänen-Handler der Engine verteilen
2. **Create**: vollständiges Asset nach `definition` aufbauen → in der Asset-Registry registrieren → optional kompilieren → optional auf Festplatte speichern
3. **Update**: mit `patches` Änderungen auf Mitgliedsebene anwenden (add / replace / delete leitet der Companion ab)
4. **Delete**: Asset-Paket entladen → aus der Asset-Registry entfernen → Datei von der Festplatte löschen
5. **Ergebnisrückmeldung**: Asset für Asset success / error zurückgeben, in Schreibrichtung `patchResults[].actualOp`

> Der Fehler eines Assets beeinträchtigt andere Assets derselben Charge nicht (kein transaktionales Rollback); das ist eine bewusste Designentscheidung von ForgeMind – der Zustandsraum von Editor-Assets ist groß und Transaktionen sind teuer, Teilerfolg ist besser als vollständiger Verzicht.

---

## 7. Diagnose und Fehlerbehandlung

Die Fehlerbehandlung der DSL erfolgt in zwei Phasen:

| Phase | Fehlertyp | Behandlung |
|------|----------|----------|
| Übersetzungsphase (MCP-Seite) | Syntaxfehler, unbekannte Attribute, fehlende Pflichtparameter usw. | jeder Error → gesamte Charge wird beendet, IR geht nicht auf die Bridge |
| Anwendungsphase (Companion-Seite) | Asset nicht vorhanden, Typkonflikt, Kompilierungsfehler usw. | einzelnes Asset schlägt fehl, ohne andere Assets der Charge zu beeinträchtigen |

Warnungen (Warn) in der Übersetzungsphase beeinträchtigen die Charge nicht, werden aber im Antworttext an die KI zurückgegeben.

### 7.1 Diagnosecodes der Übersetzungsphase

Die Diagnosecodes der Übersetzungsphase gliedern sich in `FM1xxx` (Rahmen / Batch-Montageebene) und `FM11xx` (Ebene der Mitglieds- und Aufrufvalidierung). Bei der Stufe **Error** wird die gesamte Charge beendet und die IR geht nicht auf die Bridge; **Warning** wird nur protokolliert, ohne zu unterbrechen (siehe `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`).

| Fehlercode | Stufe | Bedeutung | Auslöseort |
|--------|------|------|----------|
| `FM1000` | Error | DSL-Code ist leer | `BatchIRAssembler` |
| `FM1001` | Error | unbekannte Domäne: kein Attribut des Blocks steht in der `DomainMap`, oder der Block hat kein Domänenattribut | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | Domänenübersetzung fehlgeschlagen (allgemeiner Rückfallcode, wenn der Translator eine Ausnahme wirft) | `BatchIRAssembler` / Translator der jeweiligen Domäne |
| `FM1003` | Warning | im Block erscheint ein Mitglied ohne Domänenmarkierung (etwa im AnimBlueprint-Block fehlt `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`); das Mitglied wird übersprungen | Translator der jeweiligen Domäne |
| `FM1004` | Error | ungültiger Mode-Wert oder an einer Stelle für Bool-Literale steht etwas anderes als `true` / `false` | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | fehlender Pflichtparameter: `Mode` (`Create` / `Update` / `Delete`) oder `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | in der DSL gibt es keinen Top-Level-Deklarationsblock (class / struct / enum) | `BatchIRAssembler` |
| `FM1007` | Error | die vom Block erzeugte IR ist kein gültiges JSON oder auf oberster Ebene kein JSON-Objekt | `BatchIRAssembler` |
| `FM1101` | Warning | der Translator trifft auf ein unbekanntes / nicht unterstütztes Mitglied oder eine solche Syntax, überspringt das Mitglied und fährt fort | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | die aufgerufene Funktion existiert im Scan-Index nicht, oder es gibt eine Deklaration, aber keine zum Aufrufpunkt passende Überladung | `DslValidator` |
| `FM1103` | Error | die Anzahl positioneller Argumente übersteigt die Anzahl der Funktionsparameter | `DslValidator` |
| `FM1104` | Error | ein benanntes Argument existiert nicht in den Funktionsparametern | `DslValidator` |

> Die obige Tabelle fasst `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` und `Commercial\ForgeMind.Dsl\` (`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`) zusammen; der Abschnitt `FM11xx` gehört zur Mitgliedsvalidierung im kommerziellen Plugin.

### 7.2 Wichtige Asset-Fehlercodes (Anwendungsphase)

| Fehlercode | Bedeutung |
|--------|------|
| `ASSET_NOT_FOUND` | Asset-Pfad existiert nicht (Szenario update / delete) |
| `ASSET_ALREADY_EXISTS` | Pfad existiert bereits (Szenario create, standardmäßig ohne Überschreiben) |
| `ASSET_TYPE_MISMATCH` | Typ stimmt nicht überein |
| `ASSET_LOCKED` | das Asset ist im Editor gesperrt |

---

## 8. Erweiterung der DSL-Domänen

### 8.1 Bestandteile einer Domäne

Eine vollständige DSL-Domäne besteht aus:

1. **Attributmarkierung** — etwa `[Blueprint]`, `[Material]`, dient der Routing-Erkennung
2. **Domänen-Translator-Implementierung** — übersetzt die DSL-Deklarationen dieser Domäne in IR-JSON
3. **DSL-Syntaxdokumentation** — definiert die Deklarationsregeln und Attributparameter dieser Domäne
4. **IR-Schema-Konvention** — definiert die JSON-Struktur von `definition` / `patches` dieser Domäne
5. **Companion-Domänen-Handler** — die entsprechende Implementierung auf Engine-Seite, die Assets nach der IR im Editor anwendet

### 8.2 Grundlegende Schritte zum Hinzufügen einer Domäne

1. Den Namen des Wurzel-Attributs der Domäne definieren (etwa `[NewDomain]`)
2. Den Domänen-Translator implementieren (von der Translator-Basisklasse erben, die Methoden zum Besuch des Syntaxbaums überschreiben, um die Domänensemantik zu extrahieren und IR-JSON zu erzeugen)
3. Im Rahmenwerk registrieren, damit der Parser den Translator über `assetType` findet
4. DSL-Syntaxdokumentation und IR-Schema-Konvention verfassen
5. Auf der Companion-Seite der Engine den entsprechenden Domänen-Handler implementieren

Das Hinzufügen einer neuen Domäne **erfordert keine Änderung am Host-Code** – das Rahmenwerk findet neue Domänen-Translator über den Registrierungsmechanismus.

### 8.3 Implementierungsprinzipien der Translator

Translator folgen dem folgenden Verhaltensvertrag; bei der Erweiterung von DSL-Domänen ist er einzuhalten:

- **Reine Funktion**: Eingabe des Translators ist der DSL-String, Ausgabe IR-JSON, ohne Nebenwirkungen und ohne Zustandsreste. Derselbe DSL-Abschnitt erzeugt stets dieselbe IR.
- **Nur Syntaxanalyse**: Der Translator führt keine C#-Kompilierung aus, greift nicht auf die Festplatte zu und löst keine externen Assets auf; er übersetzt nur die syntaktische Form der DSL in IR. Die semantische Prüfung liegt bei der Engine-Seite.
- **Fehlerrobustheit**: Nicht standardkonforme Schreibweisen in der DSL (etwa ein String, der einem using-Alias zugewiesen wird) werden toleriert und unterbrechen die Übersetzung nicht.
- **Rückfall bei unbekannter Syntax**: Bei Syntax, die sich nicht exakt übersetzen lässt, wird eine Warnung statt eines Fehlers gemeldet und der Engine-Anwendungsphase überlassen.

---

## 9. Grenze zwischen Open Source und kommerziell

Die DSL-Fähigkeiten von ForgeMind bestehen aus zwei Teilen:

### 9.1 OpenSource (öffentlicher Kern)

Der Open-Source-Kern stellt das Host-Rahmenwerk der DSL bereit, der Code liegt unter `OpenSource\ForgeMindServer\DSL\`:

- **Parsing-Rahmenwerk**: `ParserFactory.cs` (einmaliges `ParseText` von Roslyn → Aufteilen nach Top-Level-Deklarationen → Erkennen des `assetType` über Kopfattribute, inklusive 28 Einträgen der `DomainMap`), `UnrecognizedDomainException.cs`
- **Erweiterungsverträge und Registries**: `ITranslator.cs` / `TranslatorRegistry.cs` (Registrierung und Suche von Domänen-Translator), `IIrConverter.cs` / `IrConverterRegistry.cs` (Registrierung der IR-Konverter je Domäne)
- **Diagnosekanal**: `DiagnosticReporter.cs` (`DiagnosticEntry` / `DiagnosticSeverity`; Diagnosen und IR sind zwei getrennte Kanäle, Diagnosen gelangen nicht in die Bridge-Nutzlast)
- **Mitgliedskatalog**: `Catalog\ParentAssetMemberIndex.cs` (Mitgliedsindex des Eltern-Assets)
- **Open Source enthält keine Domänen-Translator**: Die konkrete Übersetzungslogik der Domänen (Blueprint, Material, Behavior Tree usw.) liegt nicht im Open-Source-Kern

### 9.2 Commercial (kommerzielle Erweiterung)

Das kommerzielle Erweiterungsmodul `Commercial\ForgeMind.Dsl\` bietet auf dem Open-Source-Rahmenwerk:

- **alle konkreten Domänen-Translator**: `Translators\` (Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, dazu das gemeinsame `TranslatorKit.cs` und `GraphCallLowering.cs`)
- **Batch-Montage und Basisklassen**: `BatchIRAssembler.cs` (Aufteilen → Übersetzen → Montage der Batch-IR, erzeugt die Diagnosen `FM1000`–`FM1007`), `DomainTranslatorBase.cs` (Basislinie für Path-/Mode-Auflösung und -Prüfung)
- **Mitglieds- / Aufrufvalidierung**: `Validation\DslValidator.cs` (`FM1102`–`FM1104`)
- **Eingang des MCP-Tools `dsl`**: `DslTool.cs` + Plugin-Montage `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **IR-Konverter**: `PluginIrConverter.cs` (domänenspezifische IR-Verarbeitung) zusammen mit `ParentAssetPrefetcher.cs` (Vorabholen des Eltern-Assets)

> Der Open-Source-Kern definiert Rahmenwerk und Erweiterungsmechanismus; die konkreten Domänenfähigkeiten (DSL-Syntax und Translator für Blueprint, Material, Behavior Tree usw.) liefert das kommerzielle Erweiterungsmodul. Open-Source-Nutzer können auf Basis des Rahmenwerks eigene Domänen-Translator registrieren und ihre DSL-Fähigkeiten erweitern.

---

## 10. Verhaltensvorgaben und Designprinzipien

| Etikett | DSL-Verhalten | Bedeutung |
|------|----------|------|
| Syntaxstil | imitiert C# | C# ist in den Trainingsdaten der KI am häufigsten vertreten und senkt die kognitive Last |
| Knotenkoordinaten | von der DSL nicht ausgedrückt | nur die topologische Semantik „was existiert, wie es verbunden ist"; das Layout erzeugt die Engine automatisch |
| Path erforderlich | ja | Namenskonvention und Modulzugehörigkeit legt die KI explizit fest |
| Versionsabgleich | exakte Hauptversion | die `version` der IR muss zur Hauptversion der Engine passen |
| Transaktionsstrategie | kein Rollback | ein Teilfehler innerhalb einer Charge beeinträchtigt andere Assets nicht |
| Probelauf | nicht vorhanden | die IR wird nur an die Engine gesendet, nicht an den Aufrufer zurückgegeben |
| unbekanntes Attribute | gesamte Charge beenden | ein stiller Rückfall würde dazu führen, dass die KI unbemerkt Assets falschen Typs erzeugt |
| Update-Patch | Zielzustand ausdrücken | ein Patch führt kein op-Feld mit; die Operation leitet der Companion aus der Existenz des Mitglieds ab |

---

## 11. Kurzreferenz

### Vorlage eines DSL-Deklarationsblocks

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

### Vorlage einer Einzelasset-IR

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

### Pipeline in Kürze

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

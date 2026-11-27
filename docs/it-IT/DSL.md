# ForgeMind DSL (linguaggio specifico del dominio)

> Questo documento illustra cos'è il ForgeMind DSL, come funziona e quale ruolo ricopre nel sistema complessivo. È destinato agli sviluppatori che desiderano comprendere o utilizzare il ForgeMind DSL.

---

## 1. Che cos'è il DSL

Il **DSL (Domain-Specific Language, linguaggio specifico del dominio)** è, in ForgeMind, il **canale di codice dichiarativo** che consente all'IA di creare / modificare in massa asset del motore di gioco.

Permette all'IA di descrivere in un testo leggibile, vicino alla sintassi C#, gli asset del motore da creare o modificare (Blueprint, materiali, alberi di comportamento, ecc.), per poi convertirli tramite un traduttore in una rappresentazione intermedia strutturata (IR, Intermediate Representation) e infine inviarli all'editor del motore per l'applicazione.

### 1.1 Modello centrale

Comprendere il nucleo del ForgeMind DSL equivale a comprendere il seguente pipeline:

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

Questo pipeline si divide in due fasi:

- **Fase di traduzione** (lato server MCP): il testo DSL viene tradotto dal parser in JSON IR. Il traduttore esegue solo analisi sintattica: non compila, non risolve riferimenti esterni e non accede al disco. Qualsiasi errore di traduzione annulla l'intero lotto e l'IR non viene inviato al motore.
- **Fase di applicazione** (lato motore): il Companion riceve il JSON IR e applica asset per asset le operazioni di creazione / aggiornamento / eliminazione. Il fallimento di un asset non influisce sugli altri asset dello stesso lotto.

### 1.2 Rapporto tra DSL e MCP Action

Le capacità di pilotaggio tramite IA di ForgeMind provengono da due famiglie di strumenti:

| Dimensione | MCP Action | DSL |
|------|-----------|-----|
| Granularità | Controllo preciso di una singola entità | Creazione / modifica dichiarativa in massa |
| Esempio | Aggiungere una variabile, collegare un filo | Creare da testo un intero asset Blueprint |
| Canale | Invio diretto al motore tramite Bridge | Traduzione preliminare in IR, poi invio tramite Bridge |
| Posizionamento | Regolazione di dettaglio | Costruzione dell'architettura d'insieme |

I due sono **complementari**: il DSL si occupa della costruzione in massa «dal nulla», Action della regolazione precisa «dall'esistente all'ottimale».

---

## 2. Posizione del DSL nel sistema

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


Posizione del DSL in ForgeMind:
- l'IA produce il testo di dichiarazione DSL;
- lo strumento MCP `dsl` riceve il testo e chiama il traduttore per produrre il JSON IR;
- il JSON IR viene inviato tramite il bridge TCP all'editor del motore in linea;
- il Companion (adattatore di motore) lo applica nell'editor e completa la generazione degli asset.

---

## 3. Stile sintattico di base del DSL

Il DSL prende in prestito la forma sintattica del C# ma **non passa dal compilatore C#**. Imita le abitudini di scrittura del C#, ma l'analisi semantica interna al compilatore (verifica dei tipi, risoluzione degli overload, ecc.) è gestita direttamente dal traduttore.

### 3.1 Struttura di un blocco di dichiarazione

Ogni blocco di dichiarazione DSL è una dichiarazione di classe di primo livello (o struct/enum) che porta un `[Attribute]`:

```csharp
[DomainAttr(Path = "/Game/Path/AssetName", Mode = Create)]
[AdditionalAttributes]
public class AssetName
{
    // 变量、组件、函数等成员声明
}
```

### 3.2 Modalità Create / Update / Delete

Tutti i domini supportano le tre modalità di operazione:

| Valore di Mode | Significato | Payload |
|---------|------|------|
| `Create` | Crea un nuovo asset | `definition` (definizione completa dell'asset) |
| `Update` | Modifica un asset esistente | `patches` (array di stati target a livello di membro) |
| `Delete` | Elimina l'intero asset | `patches` vuoto |

**Esempio Create:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Create)]
[Extends(typeof(Actor))]
public class BP_Chest
{
    [Variable] float Health = 100f;
}
```


**Esempio Update:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_Chest", Mode = Update)]
public class BP_Chest
{
    [Variable] float MaxHealth = 200f;     // non presente nell'asset → aggiunta
    [Variable(Category = "Stats")]
    float Health = 90f;                    // già presente nell'asset → sostituzione
    [Delete]                              // marcatura di eliminazione
    float LegacyVariable;                  // → elimina il membro esistente
}
```


Il tipo di operazione effettiva di Delete (add / replace / delete) viene dedotto dal Companion in base alla presenza o meno del membro nell'asset di destinazione e all'eventuale marcatura `[Delete]`, non dalla dichiarazione DSL.

**Esempio Delete:**
```csharp
[Blueprint(Path = "/Game/Blueprints/BP_OBSOLETE", Delete = true)]
public class BP_OBSOLETE { }
```


### 3.3 Riferimento ad altri asset — alias using

Il DSL supporta la sintassi di alias using, per semplificare i riferimenti tra asset:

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


Si tratta di una convenzione sintattica del DSL: `using` consente di mappare un identificatore a una stringa di percorso dell'asset, agevolando i riferimenti nella dichiarazione.

### 3.4 Riferimenti di tipo tra blocchi

Oltre al using esplicito, il DSL supporta riferimenti di tipo impliciti tra blocchi:

Se una dichiarazione di primo livello è `[Blueprint(Path="/Game/AI/BP_Hunter")] public class BP_Hunter { ... }`, nei blocchi successivi è possibile usare direttamente l'identificatore `BP_Hunter`, che viene risolto automaticamente nel percorso dell'asset `"/Game/AI/BP_Hunter"`.

### 3.5 Commenti

Il DSL supporta i commenti in stile C#:
- `//` commento di riga
- `/* */` commento di blocco

I commenti non producono alcun output IR.

---

## 4. IR (rappresentazione intermedia)

L'IR è il prodotto intermedio di traduzione tra il traduttore e il Companion: una descrizione strutturata dell'asset in formato JSON. È il «linguaggio ponte» tra il DSL e il motore.

### 4.1 Batch IR e IR mono-asset

**Batch IR** (lotto di più asset):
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


**IR mono-asset**:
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


### 4.2 Descrizione dei campi dell'IR mono-asset

| Campo | Tipo | Descrizione |
|------|------|------|
| `version` | string | Versione del motore (ad esempio `"5.6"`), deve corrispondere esattamente alla versione principale del motore |
| `assetType` | string | Tipo di dominio (determinato dall'Attribute sul blocco) |
| `path` | string | Percorso dell'asset (obbligatorio) |
| `mode` | string | `create` / `update` / `delete` |
| `compile` | bool | Se compilare dopo l'applicazione (predefinito true) |
| `save` | bool | Se salvare su disco dopo l'applicazione |
| `patches` | array | Obbligatorio in modalità update (stato target a livello di membro, senza campo op) |
| `definition` | object | Obbligatorio in modalità create (definizione completa dell'asset) |

> **Vincoli rigidi tra modalità e payload**: `mode=create` deve portare `definition` e non deve presentare `patches`; `mode=update` deve portare `patches` e non deve presentare `definition`; `mode=delete` porta `patches` vuoto. Un'incoerenza costituisce payload non valido.

### 4.3 Simmetria bidirezionale

L'IR di ForgeMind utilizza **la stessa struttura di payload** nella «direzione di scrittura» (`apply_asset_ir`) e nella «direzione di lettura» (`get_asset_ir`):

| Direzione | Comando | Valore di `mode` |
|------|------|----------|
| Scrittura | `apply_asset_ir` | `create` / `update` / `delete` |
| Lettura | `get_asset_ir` | `read` |

Ciò consente all'IA di «leggere → modificare il mode → riscrivere» lo stesso IR, senza conversione di schema.

---

## 5. Identificazione e routing dei domini

### 5.1 L'Attribute determina il dominio

Ogni blocco di dichiarazione di una stringa DSL vede determinare automaticamente il tipo di asset dall'`[Attribute]` che porta:

```csharp
[Blueprint(Path = "...")]          // → 蓝图翻译器 → assetType = "blueprint"
[Material(Path = "...")]           // → 材质翻译器 → assetType = "material"
[BehaviorTree(Path = "...")]       // → 行为树翻译器 → assetType = "behavior_tree"
```


**Tabella di corrispondenza Attribute → assetType** (corrisponde uno a uno al `DomainMap` di `OpenSource\ForgeMindServer\DSL\ParserFactory.cs`, 28 voci; l'ordine della tabella segue l'ordine di dichiarazione nel codice sorgente, prima gli attributi specifici, poi quelli generici) :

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

> La tabella sopra è la base di **identificazione del dominio** lato host (determina `assetType`); la disponibilità effettiva di un traduttore per un dato dominio dipende dalla registrazione o meno dell'`ITranslator` corrispondente (vedere §9). `material_instance_constant` è dichiarato da `[MaterialInstance]` e non dedotto da `[Material]`.

### 5.2 Regole di routing

- Il parser considera per ogni blocco di dichiarazione solo il **testo di intestazione della dichiarazione** (dall'inizio del blocco fino alla prima `{` o `;` non racchiusa tra virgolette) per la corrispondenza del dominio; gli Attribute a livello di membro non partecipano quindi all'identificazione del dominio
- La corrispondenza è esatta a livello di token (la regex `\[([A-Za-z_][A-Za-z0-9_]*)` estrae il nome dell'attributo, poi si esegue una ricerca esatta Ordinal nella tabella di corrispondenza) : nessuna corrispondenza di sottostringa
- Quando in un blocco compaiono più Attribute, **si prende il primo attributo, nell'ordine di scrittura nel codice sorgente, che ha una corrispondenza nella tabella** (non l'ordine della tabella) :
  - `[WidgetBlueprint(Path="...")]` → `widget_blueprint`
  - se si scrive `[Serializable]`、`[Blueprint(Path="...")]`、`[WidgetBlueprint]` mettendo `[Blueprint]` per primo, quello che viene preso è `blueprint` — gli attributi specifici devono essere scritti prima di quelli generici
- **Un Attribute non riconosciuto non produce fallback silenzioso**: se nessun attributo del blocco ha corrispondenza nella tabella viene lanciata `UnrecognizedDomainException` (`FM1001`) e si interrompe l'intero lotto

### 5.3 Più domini in un unico DSL

Una stringa DSL può contenere **qualsiasi numero di blocchi di dichiarazione, di qualsiasi dominio**:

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


Tutti i blocchi di dichiarazione di un medesimo DSL vengono tradotti indipendentemente, producono ciascuno il proprio IR e vengono assemblati in un unico Batch IR inviato in blocco al motore tramite il Bridge.

---

## 6. Bridge e Companion

### 6.1 Trasporto tramite Bridge

L'IR viene inviato all'editor del motore tramite il bridge TCP locale:
- lo strato di bridge garantisce la consegna affidabile dell'IR al lato motore
- il Bridge è l'infrastruttura di comunicazione inter-processo locale di ForgeMind: il lato host mantiene il server di bridge, il lato adattatore di motore mantiene il client di bridge

### 6.2 Compiti del Companion

Il Companion è il plugin di adattamento all'interno del motore (ad esempio ForgeMindForUE). I suoi compiti includono:

1. **Ricevere il JSON IR** → smistarlo ai gestori di dominio del motore in base all'`assetType`
2. **Create**: costruire l'asset completo secondo `definition` → registrarlo nel registro degli asset → compilazione opzionale → salvataggio su disco opzionale
3. **Update**: applicare le modifiche a livello di membro secondo `patches` (add / replace / delete dedotti dal Companion)
4. **Delete**: scaricare il pacchetto di asset → rimuoverlo dal registro degli asset → eliminare il file su disco
5. **Restituzione dei risultati**: restituire success / error asset per asset; la direzione di scrittura restituisce `patchResults[].actualOp`

> Il fallimento di un asset non influisce sugli altri asset dello stesso lotto (nessun rollback transazionale) : è una scelta progettuale dichiarata di ForgeMind — lo spazio di stato degli asset di un editor è ampio e il costo transazionale elevato, un successo parziale è preferibile a un abbandono totale.

---

## 7. Diagnostica e gestione degli errori

La gestione degli errori del DSL si divide in due fasi:

| Fase | Tipo di errore | Trattamento |
|------|----------|----------|
| Fase di traduzione (lato MCP) | errore di sintassi, Attribute non riconosciuto, parametro obbligatorio mancante, ecc. | qualsiasi Error → interruzione dell'intero lotto, l'IR non parte sul Bridge |
| Fase di applicazione (lato Companion) | asset inesistente, tipo non corrispondente, compilazione fallita, ecc. | fallimento del singolo asset, senza effetto sugli altri asset del lotto |

Gli avvisi (Warn) della fase di traduzione non influiscono sul lotto, ma vengono allegati al testo di risposta restituito all'IA.

### 7.1 Codici diagnostici della fase di traduzione

I codici diagnostici della fase di traduzione si dividono in `FM1xxx` (livello framework / assemblaggio dei lotti) e `FM11xx` (livello di validazione di membri e chiamate). Al livello **Error** l'intero lotto viene interrotto e l'IR non parte sul Bridge; **Warning** viene solo registrato senza interruzione (vedere `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`).

| Codice di errore | Livello | Significato | Punto di attivazione |
|--------|------|------|----------|
| `FM1000` | Error | Il codice DSL è vuoto | `BatchIRAssembler` |
| `FM1001` | Error | Dominio non riconosciuto: gli attributi del blocco non sono nel `DomainMap`, oppure il blocco non ha attributi di dominio | `ParserFactory.DetectAssetType` → `UnrecognizedDomainException` |
| `FM1002` | Error | Traduzione del dominio fallita (codice di fallback generico quando un traduttore lancia un'eccezione) | `BatchIRAssembler` / traduttori di dominio |
| `FM1003` | Warning | Nel blocco compare un membro senza attributo di dominio (ad esempio in un blocco AnimBlueprint manca `[Variable]` / `[NativeOverride]` / `[BlueprintEvent]` / `[LinkLayer]`) ; il membro viene ignorato | traduttori di dominio |
| `FM1004` | Error | Valore di Mode non valido, oppure contenuto diverso da `true` / `false` in una posizione di letterale booleano | `DomainTranslatorBase.ResolveMode` / `ParseBoolLiteral` |
| `FM1005` | Error | Parametro obbligatorio mancante: `Mode` (`Create` / `Update` / `Delete`) o `Path` | `DomainTranslatorBase.ResolveMode` / `ResolvePath` |
| `FM1006` | Error | Nel DSL non c'è alcun blocco di dichiarazione di primo livello (class / struct / enum) | `BatchIRAssembler` |
| `FM1007` | Error | L'IR prodotto dal blocco non è JSON valido, oppure la radice non è un oggetto JSON | `BatchIRAssembler` |
| `FM1101` | Warning | Il traduttore incontra un membro o una sintassi sconosciuti / non supportati: salta il membro e prosegue | `BlueprintTranslator` / `BlueprintInterfaceTranslator` / `UserDefinedEnumTranslator` / `UserDefinedStructTranslator` |
| `FM1102` | Error | La funzione chiamata non esiste nell'indice di scan, oppure esiste una dichiarazione ma nessun overload corrisponde al punto di chiamata | `DslValidator` |
| `FM1103` | Error | Il numero di argomenti posizionali supera il numero di parametri della funzione | `DslValidator` |
| `FM1104` | Error | L'argomento denominato non esiste tra i parametri della funzione | `DslValidator` |

> La tabella sopra è redatta sulla base di `OpenSource\ForgeMindServer\DSL\DiagnosticReporter.cs`, `OpenSource\ForgeMindServer\DSL\ParserFactory.cs` e `Commercial\ForgeMind.Dsl\` (`BatchIRAssembler.cs`, `DomainTranslatorBase.cs`, `Validation\DslValidator.cs`, `Translators\`) ; il segmento `FM11xx` appartiene all'implementazione della validazione dei membri nel plugin commerciale.

### 7.2 Principali codici di errore a livello di asset (fase di applicazione)

| Codice di errore | Significato |
|--------|------|
| `ASSET_NOT_FOUND` | Il percorso dell'asset non esiste (caso update / delete) |
| `ASSET_ALREADY_EXISTS` | Il percorso esiste già (caso create, senza sovrascrittura predefinita) |
| `ASSET_TYPE_MISMATCH` | Tipo non corrispondente |
| `ASSET_LOCKED` | L'asset è bloccato nell'editor |

---

## 8. Estensione dei domini DSL

### 8.1 Composizione di un dominio

Un dominio DSL completo è composto da:

1. **Marcatore Attribute** — ad esempio `[Blueprint]`, `[Material]`, per l'identificazione del routing
2. **Implementazione del traduttore di dominio** — traduce le dichiarazioni DSL del dominio in JSON IR
3. **Documentazione della sintassi DSL** — definisce le regole di dichiarazione e i parametri degli Attribute del dominio
4. **Convenzione di schema IR** — definisce la struttura JSON di `definition` / `patches` del dominio
5. **Gestore di dominio del Companion** — implementazione corrispondente lato motore, che applica gli asset nell'editor secondo l'IR

### 8.2 Passi di base per aggiungere un dominio

1. Definire il nome dell'Attribute radice del dominio (ad esempio `[NewDomain]`)
2. Implementare il traduttore di dominio (ereditare dalla classe base del traduttore, eseguire l'override dei metodi di visita dell'albero sintattico per estrarre la semantica del dominio e produrre il JSON IR)
3. Registrare nel framework affinché il parser possa trovare quel traduttore tramite `assetType`
4. Scrivere la documentazione della sintassi DSL e la convenzione di schema IR
5. Implementare il gestore di dominio corrispondente lato Companion del motore

L'aggiunta di un nuovo dominio **non richiede modifiche al codice dell'host** — il framework scopre i nuovi traduttori di dominio tramite il meccanismo di registrazione.

### 8.3 Principi di implementazione dei traduttori

I traduttori rispettano il seguente contratto di comportamento, da osservare nell'estensione dei domini DSL:

- **Funzione pura**: l'input del traduttore è la stringa DSL, l'output è il JSON IR, senza effetti collaterali né stato residuo. Lo stesso segmento DSL produce sempre lo stesso IR.
- **Sola analisi sintattica**: il traduttore non esegue la compilazione C#, non accede al disco e non risolve asset esterni; traduce solo la forma sintattica del DSL in IR. La validazione semantica è a carico del lato motore.
- **Recupero dagli errori**: tollera le scritture non standard del DSL (ad esempio una stringa assegnata a un alias using) senza interrompere la traduzione.
- **Degrado su sintassi sconosciuta**: quando una sintassi non può essere tradotta con precisione viene segnalato un avviso e non un errore, lasciando la gestione alla fase di applicazione lato motore.

---

## 9. Confine tra open source e commerciale

La capacità DSL di ForgeMind si divide in due parti:

### 9.1 OpenSource (nucleo pubblico)

Il nucleo open source fornisce il framework host del DSL, con codice in `OpenSource\ForgeMindServer\DSL\`:

- **Framework di parsing**: `ParserFactory.cs` (un'unica `ParseText` Roslyn → suddivisione per dichiarazione di primo livello → identificazione dell'`assetType` tramite gli attributi di intestazione, con un `DomainMap` di 28 voci) , `UnrecognizedDomainException.cs`
- **Contratti di estensione e registri**: `ITranslator.cs` / `TranslatorRegistry.cs` (registrazione e ricerca dei traduttori di dominio) , `IIrConverter.cs` / `IrConverterRegistry.cs` (registrazione dei convertitori IR di dominio)
- **Canale diagnostico**: `DiagnosticReporter.cs` (`DiagnosticEntry` / `DiagnosticSeverity`, diagnostica e IR appartenenti a due canali distinti, la diagnostica non entra nel payload del Bridge)
- **Catalogo dei membri**: `Catalog\ParentAssetMemberIndex.cs` (indice dei membri dell'asset padre)
- **L'open source non include i traduttori di dominio**: la logica di traduzione dei domini concreti (Blueprint, materiali, alberi di comportamento, ecc.) non è nel nucleo open source

### 9.2 Commercial (estensione commerciale)

Il modulo di estensione commerciale `Commercial\ForgeMind.Dsl\` fornisce, sopra il framework open source:

- **Tutti i traduttori di dominio concreti**: `Translators\` (Blueprint, WidgetBlueprint, AnimBlueprint, BlueprintFunctionLibrary, BlueprintInterface, MacroLibrary, LevelBlueprint, Material, MaterialInstance, MaterialFunction, BehaviorTree, Blackboard, InputAction, InputMappingContext, NiagaraEmitter, NiagaraSystem, MetaSoundSource, ChaosSolver, GroomBinding, Landscape, FoliageType, PhysicsAsset, PaperFlipbook, PaperTileMap, PaperSprite, LevelSequence, UserDefinedEnum, UserDefinedStruct, più i condivisi `TranslatorKit.cs` e `GraphCallLowering.cs`)
- **Assemblaggio dei lotti e classi base**: `BatchIRAssembler.cs` (suddivisione → traduzione → assemblaggio del Batch IR, con produzione dei codici diagnostici `FM1000`–`FM1007`) , `DomainTranslatorBase.cs` (base di parsing e validazione di Path / Mode)
- **Validazione di membri / chiamate**: `Validation\DslValidator.cs` (`FM1102`–`FM1104`)
- **Punto di ingresso dello strumento MCP `dsl`**: `DslTool.cs` + assemblaggio del plugin `DslPlugin.cs` / `DslRegistrar.cs` / `ForgeMind.Dsl.manifest.json`
- **Convertitori IR**: `PluginIrConverter.cs` (gestione IR specifica del dominio) , con `ParentAssetPrefetcher.cs` (prefetch dell'asset padre)

> Il nucleo open source definisce il framework e il meccanismo di estensione; le capacità di dominio concrete (sintassi DSL e traduttori di Blueprint, materiali, alberi di comportamento, ecc.) sono fornite dal modulo di estensione commerciale. Gli utenti open source possono registrare traduttori di dominio personalizzati sulla base del framework per estendere le proprie capacità DSL.

---

## 10. Vincoli di comportamento e principi di progettazione

| Etichetta | Comportamento DSL | Significato |
|------|----------|------|
| Stile sintattico | Imita C# | Il C# è il più presente nei dati di addestramento delle IA, riducendo il carico cognitivo |
| Coordinate dei nodi | Non espresse dal DSL | Conta solo la semantica topologica «cosa e come collegarlo»; il layout è generato automaticamente dal motore |
| Path obbligatorio | Sì | La convenzione di denominazione e l'appartenenza ai moduli sono decise esplicitamente dall'IA |
| Corrispondenza di versione | Versione principale esatta | Il `version` dell'IR deve corrispondere alla versione principale del motore |
| Strategia transazionale | Senza rollback | Il fallimento di un asset in un lotto non influisce sugli altri asset |
| Prova a vuoto | Inesistente | L'IR viene solo inviato al motore e non restituito al chiamante |
| Attribute non riconosciuto | Interruzione del lotto | Un fallback silenzioso porterebbe l'IA a creare inconsapevolmente asset di tipo errato |
| Patch Update | Esprime lo stato target | Il patch non porta il campo op; l'operazione è dedotta dal Companion in base all'esistenza del membro |

---

## 11. Riferimento rapido

### Modello di blocco di dichiarazione DSL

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


### Modello di IR mono-asset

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


### Panoramica del pipeline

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

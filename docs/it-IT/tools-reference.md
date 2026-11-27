# Riferimento degli strumenti ForgeMind

Tutti gli strumenti si dividono tra «integrati nell'host» e «iniettati dai plugin». La porzione pubblicata attuale di OpenSource contiene **14 strumenti MCP**: 4 integrati nell'host + 10 iniettati dai plugin (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1); un plugin commerciale può fornire strumenti aggiuntivi (ad esempio la generazione di asset DSL, vedere §3, fuori dall'elenco open source).

## 1. Strumenti integrati nell'host

L'host (`OpenSource\ForgeMindServer`) fornisce i seguenti strumenti, senza necessità di plugin:

| Strumento | Descrizione |
|---|---|
| `settings` | Legge e scrive le impostazioni del server (`McpSettingsManager`, modifiche persistite immediatamente) |
| `get_task_result` | Interroga il risultato di esecuzione di un'attività lunga (launch / build e simili) |
| `list_executing_tasks` | Elenca le attività lunghe in corso |
| `cleanup_tasks` | Ripulisce i record delle attività concluse |

## 2. Strumenti iniettati dai plugin

I plugin iniettano i propri strumenti tramite `PluginContext.RegisterTool` al momento di `OnLoad`; diventano visibili non appena il client si connette. La directory dei plugin è per impostazione predefinita `plugins\` sotto la directory dell'assembly dell'host (sostituibile con la variabile d'ambiente `FORGEMIND_PLUGINS_DIR`, vedere `ForgeMindServerHost.cs`). Ogni pacchetto plugin = DLL principale + `.manifest.json` con lo stesso nome (+ dipendenze); prima del caricamento vengono eseguiti la verifica SHA-256 e della firma (`PluginIntegrityVerifier` / `PluginSigningKeys`) e il controllo di autorizzazione; in caso di omonimia lo strumento registrato per ultimo viene ignorato (`PluginContext.cs`).

### ForgeMind.OfflineEngineKit (7)

| Strumento | Descrizione |
|---|---|
| `engine` | Rileva l'installazione del motore sulla macchina e risolve l'associazione «progetto → motore». `action`: `list` (elenca posizione di installazione, versione e identificativo dei motori installati), `is_installed` (presenza o meno di un motore sulla macchina), `match` (risolve l'`EngineAssociation` del `.uproject` verso il motore installato corrispondente) |
| `project` | Rileva e convalida il progetto. `action`: `check` (progetto valido per il motore di destinazione e individuazione del `.uproject`), `analyze` (analisi della struttura del progetto: tipo, moduli, plugin, plugin complementari, codice / asset), `validate` (controllo di integrità con punteggio da 0 a 100 e indicazione degli elementi mancanti) |
| `project_files` | **Rigenera** la soluzione IDE e i file di progetto del progetto (tramite gli script del motore); richiede da decine di secondi a diversi minuti |
| `switch_version` | Apre la finestra ufficiale di cambio versione di Unreal per cambiare la versione del motore del progetto e riporta le variazioni di `EngineAssociation` prima e dopo l'operazione |
| `launch` | Avvia il progetto. `configuration`: `development` / `debug` / `shipping`; `mode`: `editor` / `game`. `shipping` non supporta la modalità editor; la modalità game richiede la presenza dell'eseguibile corrispondente in `Binaries\Win64` (in caso di assenza invita a compilare / pacchettizzare); prima dell'avvio verifica se il progetto è già aperto nell'editor e rifiuta l'apertura duplicata; la versione del motore è risolta tramite `EngineAssociation` |
| `build` | Compila il progetto tramite `Build.bat` del motore (`target` con valore `editor` usa il suffisso «nome progetto + Editor», oppure `game`; predefinito `editor`) |
| `editor` | Pilota l'editor in esecuzione tramite il bridge del plugin complementare; azioni integrate che non dipendono da un editor online: `status` (presenza di un editor online), `list` (editor connessi e azioni supportate) |

I parametri degli strumenti sopra riportati riguardano campi come `path` / `action`; gli schema sono definiti in `GetParameterSchema()` di ciascuno strumento (`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). Le azioni a rischio sono soggette ai vincoli di permesso di `ServerPermissionChecker`.

### ForgeMind.Assets (1)

| Strumento | Descrizione |
|---|---|
| `asset` | Lettura offline della struttura dei file `.uasset` (nomi, oggetti, proprietà, grafi dei Blueprint, con supporto alle query per grafo / proprietà) |

L'implementazione si basa su `UAsset\UAssetSerializer` / `BlueprintGraphReader` e simili (`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge (1)

| Strumento | Descrizione |
|---|---|
| `knowledge` | Ricerca di conoscenza: interrogazione delle voci di conoscenza del progetto / del motore (sorgenti: sorgente cartella `FolderKnowledgeSource`, sorgente pacchetto di indice SPK `IndexPackSource`) |

Implementazione vedere `OpenSource\ForgeMind.Knowledge\Knowledge\`.

### ForgeMind.Candela (1)

| Strumento | Descrizione |
|---|---|
| `candela` | Punto di accesso al modello di traduzione locale Candela (solo CPU): `inspect` riporta i pacchetti modello distribuiti, la dimensione del tokenizer e il kernel CPU selezionato; `tokenize` codifica il testo con il tokenizer del pacchetto modello e verifica la coerenza del round-trip (richiede `text`); `translate` traduce `text` da `sourceLang` a `targetLang` (richiede un kernel di generazione distribuito) |

Parametri: `action` (obbligatorio, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir` (facoltativo, sostituisce la directory dei pacchetti modello). Lo strumento legge unicamente la directory dei pacchetti modello distribuita accanto al plugin e **non scarica alcun modello dalla rete**. Implementazione vedere `OpenSource\ForgeMind.Candela\CandelaTool.cs`; il manifest del plugin `ForgeMind.Candela.manifest.json` dichiara `capabilities: ["translate"]` e la versione `0.1.0`.

## 3. Strumenti della versione commerciale (sintesi)

La versione commerciale può aggiungere la generazione di asset DSL e i relativi strumenti di interrogazione, iniettati da un plugin commerciale; nomi degli strumenti, API e capacità DSL concreti sono definiti dalla documentazione della versione commerciale. OpenSource non include strumenti DSL.

## 4. Convenzioni di chiamata degli strumenti

- Quando una chiamata sincrona supera `commandTimeoutMs` (30000 ms per impostazione predefinita), l'host la promuove automaticamente ad attività lunga e restituisce un ID attività; usare `get_task_result` con tale ID per ottenere il risultato, `list_executing_tasks` per vedere le attività in corso e `cleanup_tasks` per ripulire i record (`Mcp\McpRequestHandler.cs`, `LongTaskManager.cs`).
- In caso di errore, lo strumento restituisce il messaggio di errore di `ToolResult` (presentabile direttamente al client).
- Le descrizioni degli strumenti e gli schema dei parametri corrispondono esattamente a quanto restituito da `tools/list` di MCP e restano coerenti con il codice sorgente.

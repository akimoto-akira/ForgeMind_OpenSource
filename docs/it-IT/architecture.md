# Architettura di ForgeMind

ForgeMind è una **piattaforma di controllo del motore di gioco con interfaccia MCP**: il server (host) espone strumenti ai client IA tramite il protocollo MCP, con le capacità degli strumenti iniettate principalmente dai plugin; lato motore, un plugin di adattamento gestisce le operazioni tramite un bridge TCP locale. UE è l'implementazione attuale, ma la piattaforma è estendibile ad altri motori. Questo documento descrive il codice visibile nello **slice pubblico**; le capacità commerciali sono trattate solo in sintesi al §7.

## 1. Vista d'insieme

```
┌─────────────┐   MCP(HTTP/stdio)   ┌──────────────────────┐
│ AI 客户端     │ ◄────────────────► │ ForgeMindServer(宿主)  │
└─────────────┘                     │  • 内置工具 ×4         │
                                    │  • PluginLoader       │
                                    │  • TCP 桥服务器         │
                                    │  • 引擎注册表           │
                                    └──────────┬───────────┘
                                               │ 本地 TCP 桥（4 字节长度 + JSON 信封）
                                    ┌──────────▼───────────┐
                                    │ UE 适配器插件          │
                                    │ (ForgeMindForUE)      │
                                    └──────────────────────┘
```

- **Host** (`OpenSource\ForgeMindServer`): il server MCP vero e proprio, con 4 strumenti integrati + caricamento dei plugin + bridge TCP locale + registro dei motori.
- **Plugin** (`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`): ciascuno implementa `IPlugin` (classi di ingresso rispettivamente `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) e inietta i propri strumenti tramite `RegisterTool`; l'host contiene solo un insieme minimo di strumenti. **Non tutti i plugin registrano strumenti** — `EngineScanner` registra un provider di dati di scansione (vedere §4).
- **Librerie condivise** (`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`): librerie comuni referenziate dai plugin, distribuite con essi e non caricate come plugin a sé stanti.
- **Adattatore di motore** (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`): plugin C++ interno all'editor, che funge da client del bridge per implementare le capacità lato motore.
- **Scansione / packaging** (`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`): forniscono indicizzazione e packaging SPK per le capacità offline del motore.
- **Progetto di esempio** (`UEProject\ForgeMind_5_0\ForgeMind_5_0`): destinato ai test e all'integrazione.
- **Toolchain** (`Tools\`): `EngineSource` (indicizzazione del codice sorgente del motore), `Website` (generatore del sito ufficiale), `Wick` (addestratore di modelli Candela, senza argomenti a riga di comando, con percorsi e iperparametri interamente fissati in `WickConfig`), `VideoCut` (strumento autonomo di elaborazione video, con proprio `VideoCut.sln`, FFmpeg e server MCP, che non fa parte del runtime dell'host di questo repository); nessuno partecipa al runtime dell'host.

## 2. Host (ForgeMindServer)

- **Punto di ingresso**: `Program.cs` viene eseguito per impostazione predefinita come servizio HTTP residente su `127.0.0.1:8765` (Streamable HTTP + compatibilità SSE); `--stdio` passa alla modalità spawn-per-client; la porta è sostituibile con `--port` / `FORGEMIND_PORT`.
- **Strumenti integrati** (tabella degli strumenti di `ForgeMindServerHost`, solo 4):
  - `settings` (`SettingsTool`, lettura/scrittura delle impostazioni, persistite in `%USERPROFILE%\.forgemind\settings.json`);
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks` (consultazione e pulizia delle attività lunghe fornite da `LongTaskManager`).
- **Caricamento dei plugin**: `PluginLoader` analizza `plugins\` (per impostazione predefinita `<directory host>\plugins\`, sostituibile con `FORGEMIND_PLUGINS_DIR`), poi `PluginContext` inietta la tabella degli strumenti, il registro dei motori e il bridge; `OnLoad` del plugin chiama `RegisterTool` per iniettare i propri strumenti. **La disposizione è determinata da `EnsurePluginsLoaded()`, mentre `PluginLoader` riconosce da solo solo il primo livello di una singola directory**: viene prima scansionata la directory radice `plugins\` (basta trascinarvi le DLL sciolte), poi **ciascuna sottodirectory di `plugins\` viene trattata come un pacchetto di plugin** (DLL principale + manifest omonimo + dipendenze) e caricata singolarmente; all'interno di un pacchetto non si scende ulteriormente. Il caricamento **non** viene attivato al primo accesso alla tabella degli strumenti: `Program.cs` chiama esplicitamente `ForgeMindServerHost.EnsurePluginsLoaded()` prima di avviare il servizio (il commento precisa che «saltare questo passaggio fa sì che il client veda solo gli strumenti integrati»); il fallimento di un pacchetto viene solo saltato (prefisso di log `[Plugins]`) senza pregiudicare l'host.
- **Registro dei motori**: `EngineRegistry` enumera i motori locali all'avvio (`UnrealEngineLocator` legge in priorità `LauncherInstalled.dat` dell'Epic Launcher, poi ripiega sulle build da sorgente) e inietta uno snapshot in sola lettura nei plugin.
- **Server di bridge TCP**: `ForgeMindServerBridgeServer`, che alloca dinamicamente una porta di loopback e scrive le informazioni di scoperta in `%USERPROFILE%\.forgemind\bridge.json`; se un altro host detiene già il bridge viene emesso solo un avviso e l'avvio del bridge viene saltato (vedere §5).

## 3. Plugin e iniezione degli strumenti

| Plugin | Strumenti forniti | Responsabilità |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | Gestione di motori e progetti, avvio/compilazione/operazioni sull'editor |
| `ForgeMind.Assets` | `asset` | Lettura offline dei `.uasset`: `UAssetSerializer` → `UAssetPackage`, con flussi di basso livello gestiti da `UAssetReader` / `UAssetWriter` (`UAsset\UAssetArchive.cs`) e grafi Blueprint da `BlueprintGraphReader`; azioni `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | Ricerca di conoscenza: due implementazioni di `IKnowledgeSource`, `FolderKnowledgeSource` (origine cartella) e `IndexPackSource` (origine pacchetto di indice), unificate da `KnowledgeStore` |
| `ForgeMind.Candela` | `candela` | Punto di ingresso del modello di traduzione locale su CPU: `inspect` (segnala i pacchetti di modello distribuiti, la dimensione del vocabolario e il kernel CPU selezionato) / `tokenize` / `translate`; i pacchetti di modello vanno distribuiti localmente e **non vengono mai scaricati online** (`Candela.Core` fornisce tokenizer BPE, archivio di corpus, formato del pacchetto di modello e rilevamento delle caratteristiche della CPU) |
| `ForgeMind.EngineScanner` | (non registra alcuno strumento) | Interfaccia principale a riga di comando (`Program`): enumerare i motori → scansione con `UnrealScanner` → scrittura di `.spk`; come plugin registra solo un provider di dati di scansione, `ScanIndexDataProvider`, con l'implementazione della scansione confinata in questo assembly |

Lo slice aperto totalizza **14 strumenti MCP**: 4 integrati nell'host + 10 iniettati dai plugin (7 OfflineEngineKit, 1 Assets, 1 Knowledge, 1 Candela). Il numero di plugin dipende dalla distribuzione effettiva di `plugins\`.

Host e plugin interagiscono tramite il contratto `ITool` (`Compat\ITool.cs`): nome / descrizione / schema dei parametri / `Execute` che restituisce un `ToolResult`. Anche `ForgeMindServerTest` richiama direttamente gli strumenti tramite lo stesso `ITool` (senza passare dal protocollo MCP) per verificarne il comportamento.

## 4. Scansione e SPK (base delle capacità offline)

- `ForgeMind.Scan.Abstractions`: astrazioni `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData`, oltre al livello di orchestrazione `ScanDataProviderRegistry` (registro) e `ChainScanDataProvider` (catena di provider: interrogati nell'ordine **inverso** rispetto alla registrazione, quindi il primo registrato è l'ultimo interrogato; il provider successivo viene chiamato solo se quello corrente non ha risposte, fermandosi al primo esito positivo, senza fusioni né deduplicazione; `EnqueueScan` è un'operazione di scrittura diffusa a tutti i provider).
- `ForgeMind.Scan.Unreal`: `UnrealScanner` + `DocumentEngine` (`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore`, ecc.) — analizzano header UE, file di regole e asset Blueprint in un indice di scansione. `ScanIndexStore` (`Current`, unico nel processo) **esiste solo in memoria e non viene scritto su disco**: le query e l'apertura di una sessione si limitano ad accodare il percorso del progetto alla coda di scansione (operazione idempotente), consumata da un thread dedicato, con le query che passano in modalità tollerante finché l'indice non è pronto; una nuova scansione scarta e ricostruisce l'intero insieme secondo il principio «un percorso radice = un ambito», senza essere incrementale. **Non equivale al vecchio ScanCache** — il flusso attuale non usa più il precaricamento né la cache dispersa di ScanCache.
- `ForgeMind.Scan`: `ScanPackLoader` (`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget` — leggono i pacchetti di scansione e li espongono al contratto unificato secondo l'ambito di versione.
- `ForgeMind.Speedy`: `SpeedyPack` fornisce un formato di packaging ad alte prestazioni (`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, con CRC interno (`Internal\Crc32`), mappatura delle directory, journal di scrittura anticipata `WriteAheadLog` e altro).
- **Tre origini dei dati di scansione**: su `ScanDataProviderRegistry` vengono registrati in sequenza `BridgeScanDataProvider` (lato host, che richiede i dati agli adattatori di motore connessi, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider` (registrato al caricamento del plugin `EngineScanner`, che legge lo `ScanIndexStore` del processo) e, all'occorrenza, `SpkScanDataProvider` (che legge i `.spk`). Gli strumenti (come `knowledge` o le query DSL) dipendono solo dal contratto e non toccano mai direttamente il modulo di scansione.
- Modalità d'uso: `ForgeMind.EngineScanner` **non accetta argomenti a riga di comando** — risale dalla propria directory alla ricerca di un `*.sln` per individuare la radice del repository, poi cerca nel repository il file marcatore `engine.spk.log` e scrive (sovrascrivendolo) `engine.spk` nella directory di quel marcatore; se il marcatore non esiste, segnala un errore ed esce. Il file marcatore serve da ancoraggio di directory (il bundle stesso può essere eliminato e rigenerato), quindi non va spostato né eliminato. Il packaging è eseguito direttamente da `Program.ScanToSpk` tramite `SpeedyPack` (il vecchio file con lo stesso nome viene eliminato prima della scrittura) e **non esiste più una classe `ScanResultPacker` autonoma** (il commento nel `csproj` è un residuo storico).

## 5. Protocollo di bridge e adattamento al motore

- Bridge: TCP locale, messaggi composti da un prefisso di lunghezza di 4 byte + una busta JSON (`BridgeMessage` / `BridgeSession` / `FrameCodec`). L'adattatore legge prima `%USERPROFILE%\.forgemind\bridge.json` per scoperta e autenticazione, poi si connette → handshake → ciclo dei messaggi.
- **Trasporto**: associazione solo su `127.0.0.1`, porta assegnata dinamicamente dal sistema (**non** una porta fissa; la `8765` del MCP HTTP non ha rapporto con il bridge). I campi del file di scoperta `bridge.json` sono `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`.
- **Guardia host singolo**: prima di avviare il bridge viene letto il `pid` di `bridge.json`; se un altro host è già attivo viene emesso solo l'avviso `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` e l'avvio del bridge viene saltato (il servizio MCP HTTP resta comunque disponibile).
- **Autenticazione**: il primo frame TCP deve essere un frame di handshake con il `token`; successivamente ogni richiesta deve portare `rt` (token di richiesta), preso dal pool di 20 token decifrati da `reserve2`; fuori dal pool la connessione viene rifiutata (`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **Cifratura e offuscamento**: `reserve1` = l'ora del primo avvio (`yyyyMMddHHmmss`) cifrata in AES-128-CBC/PKCS7 e poi codificata in Base64; `reserve2` = il JSON dei 20 token di richiesta, cifrato allo stesso modo; `reserve3` conserva la chiave AES stessa in **chiaro** (derivata dai primi 16 byte dello SHA-256 dell'identificativo macchina, costante sulla stessa macchina, il che permette di riderivare `reserve1` anche dopo aver eliminato il file di scoperta). Quel file non è quindi un canale riservato: il confine di sicurezza si basa sull'associazione al loopback e sui permessi del file system.
- **Frame e sessioni**: il limite di `FrameCodec`, `MaxFrameBytes`, è 16 MB e nessun frame è cifrato; una sessione inattiva per 90 s viene scartata (`SessionTimeout`, log `[Bridge] Dropping silent session`).
- Lato server l'implementazione dell'adattatore viene invocata per nome di comando; lato UE i frame sono ricevuti dal thread del client di bridge e il plugin esegue il polling tramite `FTSTicker` (`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- L'adattatore di motore (lato UE) si trova in `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`: **un unico modulo `Type: Editor`** (`LoadingPhase: Default`). Il client principale è `ForgeMindBridgeClient`, suddiviso per capacità in `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`, oltre a `IR\` (costruzione dell'IR Blueprint), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture`, `ForgeMindAboutWindow`. La categoria di log è `LogForgeMindBridge` e la riconnessione dopo una disconnessione segue un backoff esponenziale (da 1 s, raddoppiando, con tetto a 60 s). Il progetto UE di esempio è `ForgeMind_5_0`.
- Aggiungere un motore richiede solo l'implementazione di un client di bridge isomorfo e dei gestori dei comandi (vedere `development-guide.md` §4), senza modifiche all'host né ai plugin.

## 6. Autorizzazione e sicurezza (parte pubblicamente visibile)

- Autorizzazione predefinita: `OpenAuthorizationService` (`Authorization\Open\`) — capacità generica community, che consente qualsiasi capability senza distinzione e **non legge alcun file di licenza**; `ForgeMindServerHost.Authorization` è l'unico punto di ingresso dell'autorizzazione dell'host, sostituibile da un'implementazione commerciale tramite il ServiceOverride del manifest.
- Integrità dei plugin: `PluginIntegrityVerifier.Verify` è una catena a due livelli — byte della DLL → SHA-256 (confrontato con `PayloadHash`) → firma (`Signature`, con i dati firmati che coprono i campi di identità del manifest + il PayloadHash, così che ModuleId / PublisherId / Version / Capabilities non possano essere falsificati singolarmente). Quattro stati del risultato: `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - Consentiti: `Trusted` (firma verificata), `Development` (senza manifest o senza firma, fiducia aperta, solo log);
  - Rifiutati: `IntegrityMismatch` (pacchetto ufficiale alterato), `SignatureInvalid` (nessuna chiave pubblica attendibile in grado di verificare la firma), con il log `[Plugins] Refusing to load ...`.
- Chiavi pubbliche attendibili: `plugin-signing-trusted.keys` (accanto all'eseguibile dell'host), una chiave pubblica RSA DER codificata in Base64 per riga, con le righe che iniziano con `#` e le righe vuote ignorate; il file non è versionato e viene depositato dal processo di distribuzione ufficiale. **Se il file manca o è vuoto, tutti i plugin vengono consentiti come `Development` e la verifica della firma viene di fatto saltata** (algoritmo di firma RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride: applicato solo se dichiarato nel manifest e se supera la verifica di integrità; sostituire `IAuthorizationService` richiede sia di rientrare nella `SecurityOverrideAllowlist` (attualmente solo `ForgeMind.Authorization.Commercial`) sia un'integrità `Trusted` — un plugin non firmato che falsifichi solo il ModuleId viene quindi rifiutato; dopo l'applicazione, il fallimento di `OnLoad` annulla la sostituzione già efficace.
- Permessi lato strumenti: nello slice open source `ServerPermissionChecker.RequirePermission` di ciascun plugin restituisce sempre `null` (nessun blocco), con il confine effettivo determinato dalla validazione di parametri e percorsi propria di `ITool` e dalla forma di distribuzione «host + plugin nello stesso processo, bridge limitato al loopback»; in distribuzione commerciale è `IAuthorizationService` a garantire questa discriminazione.
- Autenticazione del bridge: l'adattatore deve leggere le credenziali `bridge.json` della macchina per completare l'handshake (vedere §5 e `security.md`).

## 7. Capacità commerciali (sintesi)

- **Linguaggio DSL e traduttori di dominio** (codice chiuso): la capacità commerciale di generazione di asset del motore a partire da testo leggibile dall'uomo. Lo slice pubblico contiene solo il livello di framework DSL (`ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter` e altre interfacce e registri sotto `ForgeMindServer\DSL\`); la sintassi concreta, i traduttori di dominio e le regole IR sono forniti dal modulo commerciale e non figurano nello slice. Il lato open source fornisce solo il punto di ingresso di **lettura** dell'IR: l'azione `read_ir` dello strumento `asset` (livelli `summary` / `graph` / `full`) e la directory `IR\` dell'adattatore UE, che produce l'IR Blueprint.
- **Sistema di licenza commerciale** (codice chiuso): emissione, verifica e servizio di licenza, oltre a una facoltativa associazione all'ambiente. L'implementazione concreta, l'algoritmo di firma, il formato del file di licenza e la logica lato server non fanno parte dello slice pubblico; verso l'esterno si presenta solo il principio «fornisce capacità aggiuntive».

> La versione OpenSource fornisce l'intero insieme di strumenti open source e le capacità di bridge; la versione Commercial estende le capacità commerciali (generazione di asset DSL, licenze commerciali e supporto enterprise) sulla base dello stesso host, dello stesso meccanismo di plugin e dello stesso protocollo di bridge.

## 8. Tabella dei confini di capacità

| Capacità | Appartenenza |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela (modello di traduzione locale su CPU, pacchetto di modello da distribuire autonomamente) | OpenSource ✅ |
| Candela.Core (tokenizer / corpus / formato del pacchetto di modello / rilevamento CPU) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| Interfacce di estensione DSL | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| Regole IR | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| Implementazione della licenza commerciale | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| Chiave privata / sistema di emissione | Commercial 🔒 |
| Dettagli interni del contratto di licenza | Commercial 🔒 |

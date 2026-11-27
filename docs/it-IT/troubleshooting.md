# Risoluzione dei problemi di ForgeMind

Problemi frequenti e relative soluzioni (basate sui meccanismi reali dello slice pubblico).

## 1. Compilazione fallita

**La compilazione dell'intera `ForgeMind.sln` fallisce**
L'attuale `ForgeMind.sln` registra solo i progetti di `OpenSource\` (host, Speedy, la trilogia Scan, EngineScanner, Candela, Candela.Core), `tests\` (ForgeMindServerTest, PublicTests, SpkTool) e `Tools\` (serie Website, VideoCut, Wick, EngineSource), **senza alcun riferimento a progetti Commercial**: «progetto commerciale non trovato» non è quindi più una causa di fallimento. Per verificare solo l'host e la toolchain, la compilazione progetto per progetto secondo `contributing.md` §3 è più rapida e consente di isolare l'errore di compilazione su un singolo progetto.
> Nota: l'indicazione di `contributing.md` secondo cui «la sln contiene riferimenti a progetti commerciali, non compilare l'intera sln» non è più coerente con il contenuto attuale della sln (questa verifica corregge solo il presente file, `contributing.md` non è stato modificato).

**La compilazione dell'adattatore C++ lato UE fallisce**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` è un modulo C++ UE, **fuori dalla sln**: va compilato con l'UBT / l'editor di UE 5.x; gestirlo con `dotnet build` fallirà inevitabilmente.

**Dopo la compilazione del plugin l'host non vede ancora alcuno strumento**
- Gli artefatti devono trovarsi in `plugins\` sotto la directory del processo host: `plugins\<nome pacchetto>\<nome pacchetto>.dll` + `.manifest.json` omonimo + dipendenze (standard di staging), oppure si possono trascinare direttamente la DLL e il manifest omonimo nella radice di `plugins\`;
- Il caricamento **analizza un solo livello**: le DLL sciolte nella radice di `plugins\` vengono caricate, ogni sottodirectory diretta di `plugins\` viene caricata come un pacchetto di plugin completo, ma **le DLL presenti in sottodirectory più profonde di un pacchetto non vengono rilevate**;
- Controllare il prefisso `[Plugins]` nei log: `Plugin directory not found, skipping scan` / `contains no DLLs` indica una directory saltata normalmente; `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` indica un rifiuto della verifica di integrità; `Failed to load ...` indica un fallimento nel caricamento del tipo o di una dipendenza. Al termine di ogni scansione viene stampato `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`, utile per riconciliare il numero effettivamente caricato; il fallimento di un singolo pacchetto viene solo saltato e non interrompe l'host;
- I plugin vengono caricati una sola volta all'avvio del processo tramite `EnsurePluginsLoaded()`: **il ricaricamento a caldo non è supportato**, dopo una modifica al plugin è necessario riavviare l'host.

## 2. Problemi di avvio del server

**Porta occupata**
L'ascolto predefinito avviene su `127.0.0.1:8765`; in caso di occupazione viene emesso `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` e il processo termina con codice di uscita 1.
Soluzione: cambiare porta, con priorità `--port N` > variabile d'ambiente `FORGEMIND_PORT` > 8765 predefinita; aggiornare di conseguenza l'indirizzo lato client.

**Il client non si connette / tools/list è vuoto o contiene solo gli strumenti integrati**
- I log di un avvio riuscito sono questa coppia: `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` e `[ForgeMindServer] Server is ready and waiting for connections.`; se mancano entrambe le righe il processo non è partito (oppure è partito in modalità stdio);
- L'URL del client deve essere `http://127.0.0.1:<port>/mcp` (JSON-RPC via `POST /mcp`, SSE via `GET /sse`, messaggi in uscita via `POST /messages`);
- **Solo 4 strumenti (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) = plugin non caricati**, vedere la sezione precedente;
- Per un client che comprende solo la semantica stdio, aggiungere `--stdio` all'avvio dell'host (la modalità predefinita è ormai un servizio HTTP residente, non viene più avviato un processo per client).

**I log finiscono nel canale di protocollo e il client non riesce ad analizzare le risposte**
Tutti i log dell'host vanno su **stderr** (stdout è riservato al JSON-RPC MCP): è una scelta progettuale deliberata. Reindirizzare i log su stdout rompe direttamente i frame del protocollo.

## 3. Problemi di connessione motore / bridge

**L'editor è aperto, ma lo strumento segnala «motore non connesso / bridge non disponibile»**
- Verificare che il plugin `ForgeMindForUE` sia abilitato nel progetto (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, modulo Editor unico);
- Il file di scoperta viene scritto dall'**host** in `%USERPROFILE%\.forgemind\bridge.json` (campi: `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). L'adattatore legge sempre questo percorso fisso (`ForgeMindBridgeClient.cpp` usa `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`); se l'host non è mai stato avviato, o se il file è stato eliminato, l'adattatore resta in attesa;
- All'avvio l'adattatore stampa solo `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json` e si connette solo dopo l'avvio dell'host; in caso di disconnessione la riconnessione segue un backoff esponenziale (da 1 s, raddoppiando, con tetto a 60 s), categoria di log `LogForgeMindBridge`;
- Log frequenti e significato:
  - `Connect to 127.0.0.1:<port> failed - error <code>`: l'host non è avviato, oppure `bridge.json` punta a un vecchio host già terminato;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`: la connessione è stabilita ma il frame di autenticazione iniziale non è stato inviato, di solito perché la porta è occupata da un altro processo;
  - `Handshake failed - no reply from host within 10s`: il token non corrisponde a `bridge.json` (o resta un file obsoleto); eliminare `bridge.json` per farlo riscrivere all'host, poi riavviare entrambi i lati;
- Due host sulla stessa macchina: il secondo rileva che il `pid` in `bridge.json` è ancora vivo e **salta l'avvio del bridge**; solo il primo avviato può collegarsi all'editor.

**`launch` / `build` restano bloccati**
Questi due strumenti inviano attività lunghe e restituiscono un handle dell'attività anziché il risultato: usare `get_task_result` per ottenere il risultato, `list_executing_tasks` per vedere la coda e `cleanup_tasks` per pulire i record. La compilazione nell'editor può durare diversi minuti: verificare prima che l'attività sia ancora in coda prima di considerarlo un guasto.

## 4. Problemi di test

**La precompilazione di `ForgeMindServerTest` fallisce**
All'avvio viene compilato prima l'**host**, poi ogni progetto di plugin viene compilato e sottoposto a staging in `<directory di output dell'host>\plugins\<nome plugin>\` (la directory di destinazione viene svuotata prima, per evitare il doppio caricamento di vecchie DLL); il fallimento di un qualsiasi passo termina subito con codice 1 senza eseguire alcun caso. Il criterio di riconoscimento di un plugin è «la directory contiene un `*.manifest.json`». Quando la CI garantisce artefatti aggiornati, `--NoBuild` permette di saltare l'intera precompilazione.

**Log / output di esecuzione dei test introvabili**
La directory di esecuzione è fissata a `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` (log `test.log`, e in essa viene scritto anche l'IR di ogni caso). **Su una macchina priva del disco D, o se il disco D non è scrivibile, questo passo fallisce direttamente**: occorre modificare la costante della directory di esecuzione nel codice sorgente o adattare la lettera di unità.

**Interruzione fail-fast dei test**
I casi sono raggruppati per Group e, all'interno del gruppo, eseguiti in ordine crescente di Order, con arresto del gruppo al primo fallimento. `launch editor` (Order=0) e `close editor` (Order=int.MaxValue) portano il marcatore `MustRun` e vengono eseguiti anche filtrando un solo caso, garantendo la corretta apertura e chiusura dell'editor. Dopo la correzione, rieseguire il gruppo con `ForgeMindServerTest.exe --Test <group>`.

**I test dipendono dall'editor / dal progetto di esempio**
I casi di `Task\UE5_0\` richiedono l'editor UE e una sessione; i casi di pura elaborazione dati (SPK / scansione) vengono eseguiti in `ForgeMind.PublicTests`, senza dipendenza dall'editor.

## 5. Problemi di dati / asset

**Lettura tramite `asset` fallita**
La tabella delle versioni per la lettura offline dei `.uasset` si trova in `ForgeMind.Assets\UAsset\UAssetVersions.cs`; se la versione non è nella tabella l'analisi fallisce: occorre aggiornare lo strumento o usare un asset esportato da una versione del motore corrispondente. Lato open source, `read_ir` di `asset` può leggere solo un IR già esistente.

**`.spk` non caricabile**
- `ForgeMind.EngineScanner` **non accetta argomenti a riga di comando**: risale dalla propria directory alla ricerca di un `*.sln` per individuare la radice del repository, cerca poi nel repository il file marcatore `engine.spk.log` e scrive (o sovrascrive) `engine.spk` nella **directory del marcatore**; se il marcatore non esiste segnala `no 'engine.spk.log' found under ...` e restituisce 1. «Specificare manualmente il percorso di output» è quindi impraticabile, e spostare l'albero delle directory provoca un fallimento;
- Prima della scrittura il vecchio file con lo stesso nome viene eliminato, per evitare la mescolanza di voci vecchie e nuove;
- Il CRC è garantito dal Crc32 di `Speedy`; un pacchetto troncato o alterato fallisce la verifica.

## 6. Altro

**Come abilitare i log**
Tutte le uscite di `LogManager` (`OpenSource\ForgeMindServer\Compat\Log.cs`) vanno su stderr, il nome della categoria prende per impostazione predefinita il nome del tipo chiamante (`GetLogger<T>()`) e il testo del messaggio porta già i prefissi `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` per distinguere i moduli; per scrivere su disco, collegare un sink personalizzato con `LogManager.Instance.AddSink(...)` (l'host di test usa così un logger su file che scrive `test.log`). Per i log del bridge, consultare l'output `LogForgeMindBridge` dell'editor UE.

**Lo strumento `candela` segnala modello mancante**
Il messaggio è simile a `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`. Il modello **non viene mai scaricato online**: collocare manualmente il pacchetto di modello, oppure puntare `CANDELA_MODEL_DIR` alla directory del modello (priorità: parametro dello strumento `DirOverride` > `CANDELA_MODEL_DIR` > directory accanto al plugin).

**Domande sulle capacità commerciali**
Per sintassi DSL, autorizzazioni e questioni di License rivolgersi al distributore; la versione OpenSource non analizza alcun license e non ha barriere di permessi, con capacità aperte in modo fisso (vedere `security.md`).

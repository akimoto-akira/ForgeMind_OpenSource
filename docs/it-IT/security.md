# Sicurezza di ForgeMind

Questo documento descrive la progettazione della sicurezza e le raccomandazioni d'uso nella porzione pubblica.

## 1. Perimetro delle comunicazioni locali

- **La modalità HTTP ascolta solo sul loopback**: `McpHttpServer` registra in modo fisso `http://127.0.0.1:{port}/` (predefinito `8765`, sostituibile con `--port` / `FORGEMIND_PORT`), con i soli endpoint `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp` (SSE) e `POST /messages`. **Questo canale non applica alcuna verifica di token / API Key**: il suo perimetro dipende interamente dal «binding al solo loopback»; se viene esposto all'esterno tramite reverse proxy o inoltro di porta, equivale a pubblicare il controllo del motore della macchina locale.
- **Il bridge è un TCP locale**: l'host `ForgeMindServerBridgeServer` si associa solo a `127.0.0.1`; la porta è assegnata dinamicamente dal sistema (non è costante); le informazioni di scoperta vengono scritte in `%USERPROFILE%\.forgemind\bridge.json`, poi lette dall'adattatore del motore che esegue l'handshake.
- **Credenziali di accesso al bridge**: in `bridge.json`, `token` serve all'handshake del primo frame e `reserve2` è un insieme cifrato di 20 token di richiesta (trasmessi nel campo `rt` durante le richieste; qualsiasi token fuori dall'insieme viene rifiutato); `reserve1` / `reserve2` sono cifrati con AES-128-CBC/PKCS7, la chiave è derivata dai primi 16 byte dello SHA-256 del codice macchina ed è **scritta in chiaro nel campo `reserve3` dello stesso file** — il file non può quindi essere considerato riservato, e cancellarlo non azzera alcuno stato (sulla stessa macchina la chiave può essere rideterminata e l'ora del primo avvio registrata in `reserve1` può essere decifrata).
- **Il bridge è esclusivo di un solo host**: prima di avviare il bridge, l'host controlla il `pid` in `bridge.json`; se esiste già un host attivo si limita a un avviso e salta l'avvio del bridge (`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`), evitando che due host si contendano la connessione allo stesso adattatore.
- **Limiti di frame e di sessione**: il limite di frame del bridge `MaxFrameBytes` = 16 MB; oltre tale soglia il frame viene rifiutato direttamente; una sessione inattiva per 90 s viene scartata (`[Bridge] Dropping silent session`). Il contenuto dei frame **non è cifrato**: viene solo anteposto un prefisso di lunghezza al JSON.
- Non esporre la porta del server su Internet pubblico; per l'uso remoto collocarlo su una rete fidata e farlo transitare su un canale sicuro (ad esempio un tunnel SSH).

## 2. Integrità dei plugin

- Durante il caricamento di ogni DLL, il `PluginLoader` dell'host chiama `PluginIntegrityVerifier.Verify(manifest, dllBytes)`; il risultato si distribuisce in quattro stati:

| Stato | Condizione di attivazione | Comportamento dell'host |
|---|---|---|
| `Trusted` | manifest presente, `PayloadHash` uguale allo SHA-256 della DLL, `Signature` verificata da una chiave pubblica fidata | caricamento, log `integrity verified (Trusted)` |
| `Development` | nessun manifest, oppure manifest senza `Signature` dichiarata | caricamento (fiducia aperta, solo registrazione nel log) |
| `IntegrityMismatch` | `PayloadHash` non corrisponde al contenuto effettivo della DLL | **caricamento rifiutato**: `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | `Signature` dichiarata ma nessuna chiave pubblica fidata riesce a verificarla | **caricamento rifiutato**: `signature could not be verified by any trusted public key` |

- Le chiavi pubbliche fidate provengono dal file `plugin-signing-trusted.keys` accanto all'eseguibile dell'host (una chiave pubblica RSA in DER Base64 per riga, con commenti `#` e righe vuote ignorati); il file non è versionato ed è depositato dal processo di distribuzione ufficiale; **se manca o è vuoto l'elenco resta vuoto, tutti i plugin ricadono nel ramo `Development` e la verifica della firma viene di fatto saltata** — è la forma normale di un deployment comunitario o auto-compilato, ma significa che «la verifica della firma è superata» non può essere assunto come presupposto predefinito.
- I dati firmati non coprono solo l'hash: `BuildSignPayload` concatena i campi identitari del manifest (ModuleId / PublisherId / Version / Capabilities / intervallo di compatibilità) e il `PayloadHash` in una stringa canonica prima della firma; tali campi non possono quindi essere manomessi singolarmente (algoritmo RSA PKCS#1 v1.5 + SHA-256).
- Forme di deployment dei plugin: vengono caricati sia le DLL sciolte nella radice di `plugins\` (trascinate manualmente) sia i pacchetti in sottodirectory `plugins\<nome_pacchetto>\` (DLL principale + `.manifest.json` con lo stesso nome + dipendenze, generati dallo staging dell'host di test); `PluginLoader` analizza per volta solo il primo livello di una directory, mentre `EnsurePluginsLoaded()` percorre le directory dei vari pacchetti. `FORGEMIND_PLUGINS_DIR` può sostituire la directory radice. Un errore di parsing del manifest, un errore di caricamento del tipo o una dipendenza mancante fanno saltare solo il pacchetto interessato (log con prefisso `[Plugins]`), senza interrompere l'host.
- Gli strumenti iniettati dai plugin vengono eseguiti **nello stesso processo dell'host**: il codice di un plugin equivale ai privilegi del codice dell'host; installare solo plugin di provenienza fidata (compilati dalla porzione pubblica o rilasciati ufficialmente).

## 3. Modello di autorizzazione

**Meccanismi di sicurezza divulgabili**:
- `IAuthorizationService`: astrazione del punto di ingresso dell'autorizzazione dell'host, la cui implementazione predefinita è `OpenAuthorizationService` (capacità comunitaria che **restituisce direttamente il consenso per qualsiasi capability**, non analizza alcun file di licenza e non genera autorizzazioni di prova). Il punto di ingresso è esposto come `ForgeMindServerHost.Authorization` ed è l'unico luogo in cui l'host stabilisce «se una capacità è consentita».
- ServiceOverride fidato: un plugin può sostituire i servizi dell'host per tipo di astrazione tramite `serviceOverrides` nel manifest; l'host stesso non conosce il concetto di «commerciale» e sostituisce solo per tipo; se dopo l'applicazione `OnLoad` fallisce, `PluginLoader` annulla le sostituzioni già efficaci.
- **La sostituzione di un servizio sensibile alla sicurezza richiede una doppia condizione**: sostituire `IAuthorizationService` richiede sia ① che il `ModuleId` del manifest sia presente in `SecurityOverrideAllowlist` (attualmente solo `ForgeMind.Authorization.Commercial`) sia ② che lo stato di integrità sia `Trusted` (firma verificata da una chiave pubblica fidata). Un plugin non firmato che si limiti a falsificare il ModuleId viene rifiutato (log `ServiceOverride denied`).
- Verifica dell'identità dei plugin e convalida del manifest: vedere §2 (`PluginIntegrityVerifier` / `PluginSigningKeys`).
- Autenticazione della connessione al bridge: l'adattatore esegue la scoperta locale e l'handshake del `token` sul primo frame tramite `bridge.json`, poi le richieste successive portano il token di richiesta `rt` (vedere §1).

**Licenza commerciale**: Core fornisce l'astrazione `IAuthorizationService` e il meccanismo di estensione ServiceOverride fidato. L'implementazione della licenza commerciale è un plugin a codice chiuso; il protocollo di licenza concreto, l'emissione, la verifica e la logica di binding non fanno parte della porzione pubblica.

## 4. Permessi degli strumenti

- **Nella porzione open source non esiste alcun controllo di permesso a livello di strumento**: in ciascun plugin `ServerPermissionChecker.RequirePermission` restituisce sempre `null` (cioè «non blocca») e l'ammissione di uno strumento è di fatto decisa da `ITool` stesso — se convalida i parametri, se limita i percorsi, se richiede un motore connesso.
- I soli mezzi di isolamento end-to-end sono tre: binding al loopback (§1), integrità dei plugin (§2) e `IAuthorizationService` (§3, permissivo per impostazione predefinita in open source). Di conseguenza, **un processo in grado di inviare richieste a un client MCP può di fatto pilotare il motore della macchina locale**.
- Le eccezioni degli strumenti vengono intercettate a livello MCP: gli endpoint HTTP restituiscono uniformemente `500 Internal server error` (testo semplice, senza stack), con i dettagli scritti nei log (prefissi `[MCP]` / `[Bridge]` / `[Plugins]`); un errore proprio di uno strumento viene restituito come errore strutturato tramite `ToolResult`.

## 5. Raccomandazioni d'uso

- Aprire la porta MCP solo a client fidati: il canale HTTP non ha autenticazione e un client dispone di capacità di pilotaggio del motore, equivalenti ai permessi amministrativi della macchina.
- `bridge.json` contiene un `token`, un insieme di token di richiesta e una **chiave AES in chiaro** (`reserve3`), e va trattato come credenziale locale: non esporlo a processi non fidati su macchine condivise e non copiarlo su altre macchine (la chiave è derivata dal codice macchina locale e diventa invalida cambiando macchina).
- Quando più utenti condividono la stessa macchina Windows, prestare attenzione ai permessi di accesso a `%USERPROFILE%\.forgemind\` e tenere presente che qualsiasi processo può leggere i file di scoperta ivi contenuti.
- In fase di distribuzione ufficiale, depositare le chiavi pubbliche fidate tramite `plugin-signing-trusted.keys`, altrimenti la verifica della firma è di fatto disattivata; in un ambiente auto-compilato collocare esclusivamente plugin verificati personalmente.
- Mantenere aggiornati plugin, host e progetto di esempio per ottenere tempestivamente le correzioni di sicurezza.
- Per segnalare problemi di sicurezza usare i canali del distributore ed evitare la divulgazione pubblica dei dettagli di vulnerabilità non corrette.

# Comunicazione esterna di ForgeMind

## Presentazione in una frase

ForgeMind è una piattaforma di controllo per motori di gioco con interfaccia MCP: apre ai client di IA la gestione dei progetti, la lettura degli asset, l'avvio, la compilazione e le operazioni dell'editor di Unreal Engine, così che l'IA governi il motore come se maneggiasse uno strumento.

## Punti di forza

- **Integrazione MCP nativa**: protocollo MCP standard, `POST /mcp` in JSON-RPC, `GET /sse` + `POST /messages` per le sessioni SSE, più una modalità `--stdio` che consente ai client senza supporto HTTP di collegarsi direttamente. Predefinito `127.0.0.1:8765`; i principali client di IA si collegano modificando una sola riga di configurazione.
- **Porzione open source auto-ospitabile**: il repository pubblico contiene il codice sorgente completo dell'host, di 5 plugin open source (`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), delle librerie condivise (`Candela.Core`, la serie `Scan`, `Speedy`), del plugin di adattamento UE e del progetto di test; è possibile compilarli, eseguirne il debug locale ed estenderli. L'intestazione dei sorgenti riporta uniformemente `LicenseRef-Proprietary` e la sezione License del README del repository indica `Proprietary — See LICENSE`: **non si tratta di Apache-2.0**; la ridistribuzione e l'uso commerciale sono regolati dai termini di licenza del distributore.
- **Architettura ad adattatori di motore**: host e motore sono disaccoppiati tramite un bridge TCP locale; il frame del bridge è un protocollo generico «lunghezza di 4 byte + JSON» e il lato host non dipende da alcun tipo specifico di motore; sul lato UE si tratta di un plugin autonomo (`Plugins/ForgeMindForUE`, un unico modulo Editor, in cui è implementata anche l'estrazione dell'IR dei Blueprint).
- **Insieme di strumenti misurato e modulare**: l'host integra solo 4 strumenti di controllo dell'esecuzione (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`); gli altri 10 (`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`) sono tutti iniettati dai plugin: basta collocarli nella directory per attivarli e rimuoverli per disattivarli.
- **Lettura offline degli asset**: analisi dei file `.uasset` senza aprire l'editor (`ForgeMind.Assets` include una propria implementazione di lettura/scrittura) e lettura diretta dell'IR dei Blueprint tramite `read_ir` dello strumento `asset`; i risultati della scansione vengono salvati in pacchetti SPK, riutilizzabili per il recupero della conoscenza.
- **Traduzione locale su CPU** (strumento `candela`): le tre azioni `inspect` / `tokenize` / `translate` vengono eseguite sulla CPU della macchina; la directory dei modelli è rilevata nell'ordine `DirOverride` → `CANDELA_MODEL_DIR` → directory del plugin, senza alcun download di modelli dalla rete.

## Versione commerciale (in una frase)

La versione commerciale aggiunge a OpenSource la generazione di asset DSL (produrre asset del motore a partire da testo leggibile dall'uomo), le capacità di licenza commerciale e il supporto enterprise; per i dettagli della sintassi DSL e le modalità di licenza contattare il distributore.

## Regole di comunicazione esterna

- Non promettere funzionalità non rilasciate; la roadmap fa fede in `roadmap.md`.
- Non denigrare strumenti analoghi; non divulgare l'implementazione interna dei moduli commerciali (algoritmi di licenza, regole dell'IR interno del DSL e così via).
- Ogni affermazione sul comportamento del codice si basa sulla porzione pubblica; i punti incerti sono contrassegnati come «da confermare».

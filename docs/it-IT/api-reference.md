# Riferimento API ForgeMind

Questo documento descrive la parte pubblica delle interfacce esposte da ForgeMind: integrazione al protocollo MCP, protocollo bridge, contratti degli strumenti e meccanismo delle attività lunghe. Le capacità commerciali (DSL) sono riassunte solo al §6.

## 1. Integrazione MCP

- **Modalità HTTP** (predefinita): `http://127.0.0.1:8765/mcp`, Streamable HTTP (`POST /mcp` per le richieste, `DELETE /mcp` per chiudere la sessione), mantenendo il percorso di compatibilità HTTP+SSE della versione precedente (`GET /sse`, `GET /mcp` come fallback SSE). Il processo host è persistente, quindi una sola istanza può servire più sessioni client.
- **Modalità stdio**: `ForgeMindServer.exe --stdio`, JSON-RPC 2.0 delimitato da ritorni a capo, spawn-per-client (`Mcp\McpStdioServer.cs`).
- Priorità delle porte: `--port N` > variabile d'ambiente `FORGEMIND_PORT` > valore predefinito `8765` (`Program.cs`). L'indirizzo di ascolto è fisso su `127.0.0.1`.
- Versione del protocollo: `2025-06-18` (se il client trasmette `protocolVersion`, il valore del client viene restituito così com'è; in assenza, si usa questa costante).

Metodi JSON-RPC implementati (`Mcp\McpRequestHandler.cs`):

| Metodo | Comportamento |
|---|---|
| `initialize` | Restituisce `protocolVersion`, `capabilities.tools.listChanged=false` e `serverInfo` (nome `ForgeMindServer`, versione presa dall'assembly) |
| `ping` | Restituisce un risultato vuoto |
| `tools/list` | Restituisce uno per uno `name` / `description` / `inputSchema`, dove `inputSchema` è fornito da `ITool.GetParameterSchema()` |
| `tools/call` | Individua lo strumento in base a `params.name` e lo esegue |

- Una **notifica** senza `id` viene solo eseguita, senza restituire risultati; un metodo sconosciuto con `id` restituisce `-32601 Method not found`; un'eccezione durante l'esecuzione di uno strumento restituisce `-32603 Internal error`.

## 2. Contratto degli strumenti

Gli strumenti del server implementano un'interfaccia unificata (`OpenSource\ForgeMindServer\Compat\ITool.cs`):

- `Name`: nome univoco dello strumento (usato come nome di funzione nelle richieste dell'IA);
- `Description`: testo descrittivo destinato ai client di IA;
- `GetDisplayName()`: restituisce un nome visualizzato localizzato in base alla lingua;
- `GetParameterSchema()`: dichiarazione dei parametri, restituisce un `Dictionary<string, object>` il cui livello superiore deve essere `"type": "object"`;
- `Execute(Guid callerId, Dictionary<string, object> parameters)`: esecuzione sincrona che restituisce un `ToolResult` (risultato di successo o messaggio di errore, vedere `Compat\ToolResult.cs`).

Flusso di chiamata: `tools/call` del client → individuazione dell'`ITool` da parte dell'host → convalida dei parametri → `Execute` → restituzione del risultato. L'host non trasforma `tools/call` in chiamata asincrona: promuove le chiamate lente ad attività lunghe in base a una soglia di timeout (vedere §4). Gli strumenti che coinvolgono capacità lato motore inviano i comandi attraverso il bridge TCP.

## 3. Protocollo bridge (host ↔ adattatore del motore)

- Trasporto: TCP locale (ascolto su `127.0.0.1`, porta assegnata dinamicamente dal sistema); formato del frame = prefisso di lunghezza di 4 byte + envelope JSON (`BridgeMessage`, vedere `Bridge\BridgeMessage.cs` / `FrameCodec.cs`).
- Scoperta e autenticazione: l'host scrive `port` / `token` / `reserve1` / `reserve2` / `reserve3` (chiave AES) / `pid` / `hostVersion` in `%USERPROFILE%\.forgemind\bridge.json`; il plugin complementare lato motore (`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`) legge il file, si connette → handshake → ciclo dei messaggi. Il file di scoperta viene eliminato all'arresto del servizio.
- Semantica dei comandi: la richiesta contiene il nome del comando e i parametri; il server instrada verso l'implementazione dell'adattatore; la risposta contiene codice di stato, messaggio e dati. I comandi lato motore vengono eseguiti sul thread principale del motore (game thread di UE).
- Ciclo di vita: l'host ascolta il bridge all'avvio; dopo una disconnessione il plugin complementare si riconnette con backoff esponenziale (da 1 s, raddoppiando, fino a un massimo di 60 s); le sessioni sono associate al percorso del progetto (`GetSessionByProject`), consentendo di individuare il processo dell'editor per progetto.

## 4. Meccanismo delle attività lunghe

- Una chiamata sincrona attende il risultato entro `CommandTimeoutMs` di `McpSettingsManager` (30000 ms per impostazione predefinita; le applicazioni DSL in batch usano una soglia più lunga); **allo scadere del timeout la chiamata viene automaticamente promossa ad attività lunga**: un `taskId` viene immediatamente restituito all'IA, mentre l'host continua ad attendere in background e registra lo stato del risultato.
- Strumenti integrati correlati:
  - `get_task_result`: interrogare il risultato di un'attività tramite `taskId`;
  - `list_executing_tasks`: elencare le attività in corso;
  - `cleanup_tasks`: ripulire i record delle attività concluse.
- I record delle attività lunghe sono gestiti da `LongTaskManager` (`LongTaskManager.cs` / `LongTaskTools.cs`), che include limiti di concorrenza, associazione del PID del motore per progetto e marcatura degli errori.
- Lato IA si trasmette solo il percorso del progetto, mai il PID; l'host ricava il PID dell'editor tramite la sessione del bridge.

## 5. Strumenti integrati (forniti dall'host, senza plugin)

| Strumento | Descrizione |
|---|---|
| `settings` | Legge e scrive le impostazioni del server (`McpSettingsManager`, modifiche persistite immediatamente) |
| `get_task_result` | Interroga il risultato di un'attività lunga |
| `list_executing_tasks` | Mostra le attività in corso |
| `cleanup_tasks` | Ripulisce i record delle attività |

L'elenco completo degli strumenti iniettati dai plugin è in `tools-reference.md`.

## 6. Capacità commerciali (DSL, sintesi)

- OpenSource fornisce i **contratti di base dell'estensione DSL** (interfacce astratte come `ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter`, tuttora utilizzabili pubblicamente); l'implementazione concreta della sintassi DSL, il Parser, il Translator, le regole di IR e la logica di generazione degli asset appartengono a Commercial e non sono pubblicati con OpenSource.
- Gli strumenti DSL sono iniettati da un plugin commerciale; nomi e API concreti sono definiti dalla documentazione della versione commerciale; l'elenco degli strumenti OpenSource non include strumenti DSL.

| Capacità | Attribuzione |
|---|---|
| Interfacce di estensione DSL | OpenSource ✅ |
| Parser DSL | Commercial 🔒 |
| Translator DSL | Commercial 🔒 |
| Regole di IR | Commercial 🔒 |
| Logica di generazione degli asset | Commercial 🔒 |

## 7. Note di compatibilità

- Il formato dei frame del protocollo bridge e gli schema degli strumenti fanno fede in questo documento; eventuali modifiche incompatibili saranno precedute dalla pubblicazione di una nota di migrazione.

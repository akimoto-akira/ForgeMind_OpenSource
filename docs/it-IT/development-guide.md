# Guida allo sviluppo di ForgeMind

Destinata agli sviluppatori che desiderano estendere ForgeMind: come compilare, eseguire il debug, aggiungere strumenti MCP, aggiungere un adattatore di motore ed eseguire i test. Il documento si basa sul **codice reale** della porzione pubblica (`OpenSource\`, `UEProject\`, `tests\`).

## 1. Panoramica dei progetti

| Progetto | Responsabilità |
|---|---|
| `OpenSource\ForgeMindServer` | Host del server MCP: 4 strumenti integrati, avvio del bridge TCP, caricamento dei plugin |
| `OpenSource\ForgeMind.OfflineEngineKit` | Plugin: strumenti engine / project / project_files / switch_version / launch / build / editor |
| `OpenSource\ForgeMind.Assets` | Plugin: strumento asset (lettura offline di `.uasset`) |
| `OpenSource\ForgeMind.Knowledge` | Plugin: strumento knowledge (ricerca knowledge) |
| `OpenSource\ForgeMind.Candela` | Plugin: strumento candela (modello di traduzione locale Candela, solo CPU; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | Libreria condivisa: tokenizer BPE, archivio corpus, formato pacchetto modello, rilevamento caratteristiche CPU (riferita dal plugin Candela e dal trainer `Tools/Wick`) |
| `OpenSource\ForgeMind.EngineScanner` | Scanner da riga di comando: enumera i motori e produce `.spk` |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | Indice di scan: astrazioni, packaging, implementazione UE (DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | Formato di packaging SPK (file di pacchetto ad alte prestazioni) |
| `tests\ForgeMind.PublicTests` | Test unitari pubblici (senza dipendenza dal motore) |
| `tests\ForgeMind.SpkTool` | Riga di comando per lettura SPK / interrogazione classi e funzioni / arbitraggio della risoluzione dei nomi / dump offline DSL→IR (riferisce `Commercial\ForgeMind.Dsl`, progetto commerciale assente nella porzione pubblica, non compilabile da solo) |
| `tests\ForgeMindServerTest` | Test di integrazione del server (richiede l'editor UE) |
| `UEProject\ForgeMind_5_0` | Progetto UE di esempio (5.0–5.8) |

## 2. Compilazione

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Progetti plugin e librerie: vedere contributing.md §3 (non compilare direttamente l'intera soluzione ForgeMind.sln, che contiene riferimenti a progetti commerciali)
```

- Punto di ingresso dell'host: `OpenSource\ForgeMindServer\Program.cs` (HTTP residente predefinito su `127.0.0.1:8765`, commutazione con `--stdio`, porta sostituibile con `--port` / `FORGEMIND_PORT`).
- Log: `LogManager`; gli strumenti restituiscono un `ToolResult` (successo / fallimento con messaggio).

## 3. Meccanismo dei plugin e aggiunta di uno strumento MCP

L'host integra solo 4 strumenti: `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. Gli altri strumenti sono iniettati dai **plugin nella directory plugins**:

- Directory dei plugin: `<directory_dell_host>\plugins\` (sostituibile con la variabile d'ambiente `FORGEMIND_PLUGINS_DIR`).
- Disposizione di un pacchetto di plugin: in `plugins\<nome_plugin>\`, la DLL principale + `.manifest.json` omonimo + dipendenze; sono supportate anche DLL isolate nella radice (drop-in manuale).
- Il `PluginLoader` dell'host analizza i plugin → `PluginContext` inietta (tabella degli strumenti, registro dei motori, bridge) → il `OnLoad` del plugin chiama `RegisterTool` per registrare i propri strumenti.
- Integrità dei plugin: `PluginIntegrityVerifier` / `PluginSigningKeys` si occupano della verifica del manifest e della firma; un plugin attendibile può estendere i servizi tramite ServiceOverride (vedere §7).

Aggiungere uno strumento MCP:

1. Implementare il contratto `ITool` (`OpenSource\ForgeMindServer\Compat\ITool.cs`):
   - `Name` / `DisplayName`: nome dello strumento e nome visualizzato;
   - `Description`: testo esplicativo destinato ai client di IA;
   - `GetParameterSchema()`: dichiarazione dei parametri in stile JSON Schema;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`: restituisce un `ToolResult`.
2. Creare un progetto plugin (o unirsi a un plugin esistente, come OfflineEngineKit), scrivere l'implementazione di `IPlugin` e chiamare `RegisterTool` in `OnLoad`.
3. Collocare nella stessa directory un `.manifest.json` omonimo (descrizione del plugin / dichiarazione delle dipendenze).
4. Se serve una capacità lato motore, inviare un comando di bridge e implementare il gestore lato adattatore (vedere §5).
5. Scrivere i casi di test (§6) e aggiornare `tools-reference.md`.

## 4. Come aggiungere un adattatore di motore

ForgeMind affida la logica specifica di ciascun motore a un «adattatore»; un nuovo motore segue lo stesso protocollo di bridge (prefisso di lunghezza di 4 byte + busta JSON, vedere `api-reference.md`):

1. Implementare il client di bridge: leggere `%USERPROFILE%\.forgemind\bridge.json` per scoperta e autenticazione, quindi connessione → handshake → ciclo dei messaggi.
2. Registrare gestori in whitelist per nome di comando; tutti i comandi vengono eseguiti sul thread principale del motore (il game thread per UE).
3. Implementare le capacità lato motore (lettura/scrittura asset, operazioni di progetto, ecc.) e allinearle ai ritorni degli strumenti del server.
4. Completare i casi di test e la documentazione per quel motore.

La prima implementazione attuale è l'adattatore UE `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\` (plugin di modulo Editor, client di bridge + applicatore di IR).

## 5. Comandi di bridge lato motore (implementazione UE attuale)

- Il plugin `ForgeMindForUE` lato adattatore contiene il client di bridge; i gestori dei comandi vengono eseguiti sul thread di gioco.
- Le operazioni a livello di asset possono riutilizzare i gestori di dominio IR del plugin, evitando di reimplementare la logica dell'editor.
- Debug: categoria `LogForgeMindBridge` nei log dell'editor UE; riconnessione con backoff esponenziale dopo la disconnessione.

## 6. Esecuzione dei test

### Test unitari pubblici (senza editor)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

Coprono l'andata e ritorno del packaging SPK, gli SPK multi-versione, i provider di dati di scan, ecc. (`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### Test di integrazione del server (richiede editor UE + progetto di esempio)

```powershell
# Predefinito: precompilare host e plugin e collocarli nella directory plugins, avviare l'host e caricare i plugin, eseguire tutti gli ITestCase per riflessione
ForgeMindServerTest.exe

# Filtro: per gruppo + ordine
ForgeMindServerTest.exe [group] [order]          # oppure --Test [group] [order]
# Saltare la precompilazione
ForgeMindServerTest.exe --NoBuild
```

Meccanismo:

- Precompilazione: compilare prima `ForgeMindServer.csproj`, poi individuare i progetti plugin con `.manifest.json` omonimo nelle directory `ForgeMind.*`, compilarli uno per uno e collocarli in `<directory_di_ingresso>\plugins\<nome_plugin>\`.
- Esecuzione: scoperta degli `ITestCase` per riflessione, ordinamento per `Group` / `Order`, **fail-fast**; «avvio editor / chiusura editor» sono anch'essi casi ordinari (`Order=0` per l'avvio, `Order=int.MaxValue` per la chiusura), il gruppo condivide la stessa sessione.
- I casi chiamano direttamente gli strumenti tramite `ITool.Execute` (senza passare dal protocollo MCP); lo strumento comunica con UE attraverso il bridge.
- Output: al termine dell'esecuzione viene prodotto un report JSON e un riepilogo leggibile (la directory di output è indicata nel risultato di esecuzione).
- Asset di test: oltre 30 file `Blueprint_*_Tests.cs` in `Task\UE5_0\` (vari domini dei Blueprint: variabili / funzioni / eventi / materiali / macro / interfacce, ecc.) + `Task\Base\Engine_List_Tests.cs`; `BlueprintTestHelper` incapsula i comandi di bridge, la distribuzione dei testi e il confronto di snapshot IR (per evitare modifiche errate).

> Nota: i casi di test che coinvolgono i «percorsi testuali (DSL)» dipendono dalla capacità DSL commerciale; i test di integrazione della porzione pubblica si basano principalmente sul percorso dei comandi di bridge, e i casi reali in `Task\` della porzione fanno fede.

## 7. Autorizzazione e capacità commerciali (panoramica)

- Per impostazione predefinita `OpenAuthorizationService` (`ForgeMindServer\Authorization\Open\`): capacità fissa community, che non analizza alcun file di licenza.
- L'autorizzazione commerciale sostituisce l'implementazione di `IAuthorizationService` tramite il ServiceOverride del manifest del plugin (`ApplyServiceOverride` dell'host). La porzione pubblica non contiene questo plugin commerciale e conserva solo il meccanismo di sostituzione (l'host non conosce la nozione di «commerciale» e sostituisce solo per tipo di astrazione).

## 8. Norme di codifica

- L'intestazione del file contiene l'identificativo di licenza SPDX e l'avviso di copyright (Apache-2.0).
- Non riferire moduli commerciali; i nuovi plugin rispettano il perimetro della porzione definito in `contributing.md`.

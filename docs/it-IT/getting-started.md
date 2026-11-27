# Per iniziare con ForgeMind

ForgeMind è una **piattaforma di controllo per motori di gioco con interfaccia MCP**: tramite il protocollo MCP espone ai client di IA le capacità di Unreal Engine, come la gestione dei progetti, la lettura degli asset, l'avvio, la compilazione e le operazioni dell'editor; l'implementazione attuale è per UE e la piattaforma è estendibile. La versione OpenSource copre l'insieme degli strumenti del motore e le capacità del bridge; la versione commerciale aggiunge, tra l'altro, la generazione di asset DSL (vedere §5).

Tutti i passaggi di questa guida possono essere completati sulla base della **porzione open source** (`OpenSource\` + `UEProject\` + `tests\`).

## 1. Requisiti

- .NET SDK (compilazione dell'host e dei plugin).
- Unreal Engine 5.0–5.8 (editor incluso); il progetto di esempio è `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- Un client compatibile con MCP (Claude Desktop / Cursor / un client personalizzato vanno bene).

## 2. Compilare il server e i plugin

```powershell
# Host
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Plugin (dopo la compilazione, copiare la DLL + il file .manifest.json con lo stesso nome nella directory plugins dell'host)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> Non compilare direttamente l'intera soluzione `ForgeMind.sln` (contiene riferimenti a progetti commerciali e la directory commerciale non è distribuita con la porzione). I plugin possono anche essere forniti già compilati dal distributore.
>
> `ForgeMind.Candela.Core` è una libreria di classi condivisa (tokenizer BPE, archiviazione corpus, formato dei pacchetti modello, rilevamento delle funzionalità CPU), referenziata dal plugin `ForgeMind.Candela` e dall'addestratore `Tools/Wick`; **non richiede un deployment separato**. Lo strumento `candela` legge solo la directory dei pacchetti modello distribuita accanto al plugin (`Candela/`, `Models/Candela/`, oppure quella indicata dalla variabile d'ambiente `CANDELA_MODEL_DIR` / dal parametro `packageDir`) e **non scarica alcun modello dalla rete**; se non è distribuito alcun pacchetto modello, lo strumento restituisce un errore indicando le posizioni cercate.

## 3. Avvio

1. **Avviare il server** (HTTP persistente per impostazione predefinita, porta 8765):

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # oppure eseguire il binario compilato ForgeMindServer.exe; regolabile con --port N / --stdio / FORGEMIND_PORT
   ```

2. **Aprire l'editor UE e il progetto di esempio**: avviare `ForgeMind_5_0.uproject` con UE; nell'editor il plugin `ForgeMindForUE` avvia automaticamente il client bridge e si connette all'host.

3. **Configurare il client**: aggiungere il server nel client MCP:

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   Dopo la connessione è visibile l'elenco degli strumenti (4 integrati nell'host + 10 iniettati dai plugin, 14 in totale; il numero dipende dal deployment effettivo nella directory `plugins\`).

## 4. Primo utilizzo

- Usare lo strumento `engine` per consultare le informazioni sul motore corrente;
- Usare `project` / `project_files` per consultare il progetto di esempio e i suoi file;
- Usare `launch` per avviare l'editor e `editor` per le operazioni nell'editor;
- Usare `asset` per leggere la struttura degli asset del progetto;
- Usare `knowledge` per cercare nella conoscenza del progetto.

> Le attività lunghe (launch/build e simili) vengono eseguite in modo asincrono; usare `get_task_result` per recuperarne il risultato, `list_executing_tasks` per vedere le attività in corso e `cleanup_tasks` per ripulirle.

## 5. Versione commerciale (DSL)

I moduli Commercial fanno parte di una distribuzione commerciale separata e non sono inclusi nel repository OpenSource. La versione commerciale offre la **generazione di asset DSL**: descrivere in testo leggibile dall'uomo contenuti come Blueprint e materiali, per poi convertirli in asset del motore; gli strumenti DSL concreti, le capacità di conversione del testo e i dettagli della sintassi sono definiti dalla documentazione della versione commerciale. Anche le capacità di licenza commerciale rientrano in Commercial. OpenSource non contiene strumenti DSL.

## 6. Passi successivi

- Architettura e meccanismi: `architecture.md`
- Elenco degli strumenti e parametri: `tools-reference.md`
- Sviluppo e contributo: `development-guide.md` / `contributing.md`
- Domande frequenti: `troubleshooting.md`

# Guida alla contribuzione di ForgeMind

Grazie per l'interesse verso ForgeMind. Il repository pubblico è la porzione di rilascio OpenSource di ForgeMind e contiene solo i progetti open source pubblicati, i test e il progetto di esempio. I moduli commerciali (traduttore di dominio DSL, sistema di autorizzazione, ecc.) non fanno parte del repository pubblico: prima di contribuire, prendere visione della demarcazione del perimetro.

## 1. Struttura del repository pubblico

La struttura di primo livello della porzione open source (il repository clonato) è la seguente:

```
ForgeMind.sln                          # Soluzione (contiene riferimenti a progetti commerciali, vedere sotto)
OpenSource\                            # Progetti open source
  ForgeMindServer\                     # Server MCP (host)
  ForgeMind.OfflineEngineKit\          # Plugin di strumenti offline per il motore (engine/project/launch/build/editor, ecc.)
  ForgeMind.Assets\                    # Plugin di lettura asset (asset)
  ForgeMind.Knowledge\                 # Plugin di ricerca knowledge (knowledge)
  ForgeMind.Candela\                   # Plugin del modello di traduzione locale Candela (candela, solo CPU)
  ForgeMind.Candela.Core\              # Libreria condivisa Candela (tokenizer BPE / archivio corpus / formato pacchetto modello / rilevamento caratteristiche CPU)
  ForgeMind.EngineScanner\             # Scanner dei motori (riga di comando)
  ForgeMind.Scan\                      # Packaging dello scan
  ForgeMind.Scan.Abstractions\         # Astrazioni dello scan
  ForgeMind.Scan.Unreal\               # Implementazione dello scan UE (DocumentEngine)
  ForgeMind.Speedy\                    # Formato di packaging SPK
UEProject\
  ForgeMind_5_0\                       # Progetto UE di esempio (compatibile 5.0–5.8)
tests\
  ForgeMind.PublicTests\               # Test unitari pubblici (SPK / dati di scan)
  ForgeMind.SpkTool\                   # Riga di comando per lettura SPK / arbitraggio della risoluzione dei nomi (riferisce Commercial\ForgeMind.Dsl, non compilabile da solo nella porzione pubblica)
  ForgeMindServerTest\                 # Test di integrazione del server (richiede l'editor UE)
```

> Attenzione: il file di soluzione del repository di sviluppo attuale (`ForgeMind.sln`) contiene riferimenti a progetti Commercial (ad esempio `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`); il rilascio pubblico **non include la directory `Commercial/`** ; pertanto gli utenti OpenSource devono compilare progetto per progetto secondo l'elenco pubblico (vedere §3) e **non** eseguire direttamente `dotnet build ForgeMind.sln`.

## 2. Perimetro dell'open source

- **OpenSource\** : interamente open source (Apache-2.0), è l'area principale di contribuzione.
- **UEProject\** : il progetto di esempio è open source, ma gli asset binari `*.uasset` sono esclusi dall'esportazione della porzione (in Content restano solo gli asset testuali come le mappe e la struttura delle directory).
- **tests\** : open source; ogni contribuzione deve essere accompagnata da test.
- **Commercial non è nel repository pubblico**: traduttore di dominio DSL, autorizzazioni commerciali, ecc. non compaiono nella porzione; il codice open source non deve riferire tipi di moduli commerciali.
- Durante l'esportazione, le directory di output di build e temporanee come `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache` sono escluse automaticamente; l'identificativo di licenza in testa ai file viene uniformemente sostituito con Apache-2.0 in fase di esportazione.

## 3. Compilazione

```powershell
# Compilare uno per uno (non compilare l'intera soluzione, vedere sopra)
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# Progetti plugin (dopo la compilazione, collocare gli artefatti + il .manifest.json omonimo nella directory plugins dell'host)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# Strumenti da riga di comando (non plugin, non collocare nella directory plugins)
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` dipende da `ForgeMind.Candela.Core` (compilato automaticamente come riferimento di progetto durante la build); `tests\ForgeMind.SpkTool` riferisce `Commercial\ForgeMind.Dsl`, progetto commerciale assente nella porzione pubblica: **non** può essere usato come target di compilazione per una contribuzione pubblica.

L'host carica i plugin da `<directory_dell_host>\plugins\` (sostituibile con la variabile d'ambiente `FORGEMIND_PLUGINS_DIR`); un pacchetto di plugin = DLL principale + `.manifest.json` omonimo + dipendenze (vedere `development-guide.md` §3).

## 4. Norme di codice

- Tutti i file sorgente mantengono in testa l'identificativo di licenza SPDX e l'avviso di copyright (attualmente Apache-2.0).
- I namespace sono organizzati per modulo (`ForgeMindServer.*` / `ForgeMind.*`); i contratti pubblici passano per interfacce astratte come `ITool` / `IPlugin`.
- Le classi di strumenti del server devono fornire una `Description` completa e uno schema dei parametri (questi testi sono esposti direttamente ai client di IA).
- Il codice dell'adattatore di motore rispetta le norme di codifica del motore di riferimento (per UE attualmente: prefissi di tipo F / U / T, macro `TEXT()`, vincoli di sicurezza del thread di gioco).
- Il nuovo codice non deve riferire né dipendere da alcun modulo commerciale.

## 5. Flusso di PR

1. Creare un branch da `main`, preferibilmente denominato `feat/<descrizione>` o `fix/<descrizione>`.
2. Messaggio di commit: `<type>: <spiegazione in una frase>`.
3. Autoverifica prima del commit:
   - compilare uno per uno secondo §3, tutte le compilazioni devono riuscire;
   - per modifiche al comando di bridge / al comportamento degli strumenti, i Group interessati di `ForgeMindServerTest` passano (modalità di esecuzione vedere `development-guide.md` §6);
   - per modifiche a SPK / dati di scan, `ForgeMind.PublicTests` passa;
   - non sono stati introdotti riferimenti a moduli commerciali;
   - aggiornare coerentemente l'articolo corrispondente in `docs\zh-CN\`.
4. All'apertura della PR indicare: contenuto delle modifiche, sintesi dei risultati dei test, necessità o meno di revisione da parte di un maintainer su uno specifico modulo.
5. Punti di revisione del maintainer: perimetro open source, compatibilità delle API, copertura dei test.

## 6. Requisiti dei test

- Qualsiasi modifica al comando di bridge / comportamento degli strumenti / logica dell'adattatore deve essere accompagnata da casi di test (aggiungere `*_Tests.cs` in `tests\ForgeMindServerTest\Task\`).
- I test di integrazione del server richiedono un ambiente con editor UE; i test di puro trattamento dati (SPK, scan) vanno in `tests\ForgeMind.PublicTests\`, senza dipendenza dal motore.
- I casi devono passare in modo stabile nell'ordine predefinito (fail-fast, arresto al primo errore).

## 7. Contribuzione alla documentazione

- La documentazione in cinese si trova in `docs\zh-CN\`; il contenuto deve essere coerente con i fatti del codice sorgente e i punti incerti sono marcati «da confermare».
- Qualsiasi modifica all'elenco degli strumenti esposti deve essere riportata in `tools-reference.md`.
- Le capacità commerciali (sintassi DSL, meccanismo di autorizzazione) sono solo accennate nella documentazione, senza dettagli interni.

## 8. Codice di condotta

- Rispettare le scelte di progettazione esistenti (protocollo di bridge, contratti degli strumenti, formato SPK); aprire una discussione prima di modifiche importanti.
- Non denigrare pubblicamente i concorrenti; per i contenuti promozionali vedere la disciplina di comunicazione in `promo.md`.

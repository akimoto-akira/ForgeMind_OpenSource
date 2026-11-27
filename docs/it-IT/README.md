# Documentazione ForgeMind in italiano

ForgeMind — una piattaforma di controllo per motori di gioco con interfaccia MCP: tramite il protocollo MCP espone ai client di IA le capacità di Unreal Engine, come la gestione dei progetti, la lettura degli asset, l'avvio, la compilazione e le operazioni dell'editor. L'implementazione attuale è per UE (5.0–5.8); la progettazione della piattaforma consente l'estensione ad altri motori.

> Questo documento riguarda la **porzione open source pubblica**: `OpenSource\` (host e plugin), `UEProject\` (progetto di esempio), `tests\` (test). Le capacità commerciali (generazione di asset DSL, implementazione della licenza commerciale) sono descritte solo a livello introduttivo e non fanno parte della distribuzione OpenSource; OpenSource mantiene le necessarie astrazioni di licenza e un'implementazione aperta.

## Indice della documentazione

| Documento | Contenuto |
|---|---|
| [Per iniziare](getting-started.md) | Requisiti, compilazione, avvio, primo utilizzo |
| [Architettura](architecture.md) | Host / plugin / protocollo bridge / scansione e SPK |
| [Riferimento API](api-reference.md) | Protocollo MCP, protocollo bridge, contratti degli strumenti |
| [Riferimento strumenti](tools-reference.md) | Tutti gli strumenti MCP e i relativi parametri |
| [Guida allo sviluppo](development-guide.md) | Compilazione, debug, aggiunta di strumenti / adattatori, test |
| [Guida al contributo](contributing.md) | Confini dell'open source, processo delle PR, requisiti di test |
| [Risoluzione dei problemi](troubleshooting.md) | Problemi comuni e relative soluzioni |
| [Roadmap](roadmap.md) | Direzioni pianificate |
| [Comunicazione esterna](promo.md) | Presentazione del progetto e regole di comunicazione |
| [Sicurezza](security.md) | Progettazione della sicurezza e buone pratiche |

## Panoramica del perimetro open source

```
OpenSource\
  ForgeMindServer               Host MCP (4 strumenti integrati + caricamento plugin + bridge TCP)
  ForgeMind.OfflineEngineKit    Strumenti per motore / progetto / avvio / compilazione / editor (plugin)
  ForgeMind.Assets              Lettura offline dei file .uasset (plugin)
  ForgeMind.Knowledge           Recupero di conoscenza (plugin)
  ForgeMind.Candela             Punto di accesso al modello di traduzione locale Candela (plugin, solo CPU)
  ForgeMind.Candela.Core        Nucleo condiviso Candela (tokenizer BPE, archiviazione corpus, formato dei pacchetti modello, rilevamento delle funzionalità CPU)
  ForgeMind.Scan.Abstractions   Dati di scansione e astrazioni Provider
  ForgeMind.Scan               Lettura e creazione dei pacchetti SPK
  ForgeMind.Scan.Unreal        Implementazione della scansione per Unreal Engine
  ForgeMind.EngineScanner       CLI di scansione autonoma, produce direttamente file .spk
  ForgeMind.Speedy             Infrastruttura di base SPK
UEProject\ForgeMind_5_0         Progetto UE di esempio (5.0–5.8)
tests\                          Test unitari pubblici + test di integrazione del server
```

## Licenza

I contenuti pubblicati in OpenSource sono distribuiti con licenza Apache-2.0. I moduli Commercial non sono inclusi nella distribuzione OpenSource e sono concessi in licenza commerciale separata.

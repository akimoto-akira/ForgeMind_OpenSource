# Řešení potíží s ForgeMind

Časté problémy a jejich řešení (založeno na skutečných mechanismech ve veřejném výřezu).

## 1. Selhání sestavení

**Sestavení celého `ForgeMind.sln` selže**
Současný `ForgeMind.sln` eviduje pouze projekty z `OpenSource\` (hostitel, Speedy, trojice Scan, EngineScanner, Candela, Candela.Core), `tests\` (ForgeMindServerTest, PublicTests, SpkTool) a z `Tools\` (Website, řada VideoCut, Wick, EngineSource) a **neobsahuje odkazy na projekty Commercial**, takže „nelze najít komerční projekt“ už není příčinou selhání. Pokud chcete ověřit jen hostitele a nástrojový řetězec, je rychlejší sestavovat projekt po projektu podle `contributing.md` §3 a chyby kompilace lze lokalizovat na jediný projekt.
> Pozn.: vysvětlení v `contributing.md`, že „sln obsahuje odkazy na komerční projekty, nesestavujte celý sln“, už neodpovídá současnému obsahu sln (tato kontrola opravila pouze tento dokument, `contributing.md` změněn nebyl).

**Kompilace C++ adaptéru na straně UE selže**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` je modul UE C++, **není součástí sln** a musí se kompilovat pomocí UBT / editoru UE 5.x; zpracování pomocí `dotnet build` nutně selže.

**Po sestavení pluginu hostitel stále nevidí nástroje**
- Výstup musí být umístěn v `plugins\` v adresáři procesu hostitele: `plugins\<název balíčku>\<název balíčku>.dll` + stejnojmenný `.manifest.json` + závislosti (standard staging), nebo lze DLL spolu se stejnojmenným manifestem přímo přetáhnout do kořene `plugins\`;
- Načítání **prohledává jen jednu úroveň**: volné DLL v kořeni `plugins\` se načtou, každý přímý podadresář `plugins\` je načten jako jeden balíček pluginu, ale **DLL ve hlubších podadresářích balíčku nebudou nalezeny**;
- Sledujte prefix `[Plugins]` v logu: `Plugin directory not found, skipping scan` / `contains no DLLs` znamená normální přeskočení adresáře; `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` znamená odmítnutí kontrolou integrity; `Failed to load ...` znamená selhání načtení typu nebo závislosti. Po každém skenování se vypíše `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`, podle čehož lze porovnat skutečný počet načtených položek; selhání jednoho balíčku se pouze přeskočí a hostitele nepřeruší;
- Pluginy se při startu procesu načtou jednorázově voláním `EnsurePluginsLoaded()`, **horké načítání není podporováno**, po úpravě pluginu je nutné hostitele restartovat.

## 2. Problémy se spuštěním serveru

**Port je obsazen**
Výchozí naslouchání je na `127.0.0.1:8765`; při obsazení se vypíše `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` a proces skončí s návratovým kódem 1.
Řešení: změňte port, priorita je `--port N` > proměnná prostředí `FORGEMIND_PORT` > výchozích 8765; adresu klienta aktualizujte odpovídajícím způsobem.

**Klient se nemůže připojit / tools/list je prázdný nebo obsahuje jen vestavěné nástroje**
- Úspěšný start poznáte podle této dvojice: `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` a `[ForgeMindServer] Server is ready and waiting for connections.`; pokud tyto dva řádky chybí, proces neběží (nebo běží v režimu stdio);
- URL klienta musí být `http://127.0.0.1:<port>/mcp` (JSON-RPC jde přes `POST /mcp`, SSE přes `GET /sse`, upstream zprávy přes `POST /messages`);
- **Pouze 4 nástroje (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) = pluginy se nenačetly**, viz předchozí sekce;
- Pokud klient podporuje jen stdio, spusťte hostitele s `--stdio` (výchozí je nyní trvale běžící HTTP, pro každého klienta se už nespouští samostatný proces).

**Logy se míchají do protokolového kanálu a klient selže při parsování**
Všechny logy hostitele se zapisují do **stderr** (stdout je vyhrazen pro MCP JSON-RPC), což je záměrný návrh. Přesměrování logů do stdout přímo naruší protokolové rámce.

## 3. Problémy s připojením k enginu / bridge

**Editor je otevřený, ale nástroje hlásí „engine není připojen / bridge není dostupný“**
- Ověřte, že plugin `ForgeMindForUE` je v projektu povolen (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, jediný Editor modul);
- Soubor pro discovery zapisuje **hostitel** do `%USERPROFILE%\.forgemind\bridge.json` (pole: `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). Adaptér jej čte vždy z této cesty (`ForgeMindBridgeClient.cpp` používá `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`); pokud hostitel nikdy neběžel nebo byl soubor smazán, adaptér čeká donekonečna;
- Adaptér při startu vypíše pouze `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json` a připojí se až po startu hostitele; po odpojení se znovu připojuje s exponenciálním backoffem (od 1 s s násobením, maximum 60 s), kategorie logu `LogForgeMindBridge`;
- Běžné logy a jejich význam:
  - `Connect to 127.0.0.1:<port> failed - error <code>`: hostitel neběží nebo `bridge.json` ukazuje na již ukončený starý hostitel;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`: spojení vzniklo, ale první autentizační rámec se nepodařilo odeslat, obvykle port obsadil jiný proces;
  - `Handshake failed - no reply from host within 10s`: token nesouhlasí s `bridge.json` (nebo zůstal starý soubor); smažte `bridge.json`, nechte hostitele jej přepsat a restartujte obě strany;
- Dva hostitelé na stejném počítači: později spuštěný zjistí, že `pid` v `bridge.json` stále žije, a **přeskočí start bridge**, takže s editorem se spojí pouze ten první.

**`launch` / `build` visí**
Tyto nástroje odesílají dlouhé úlohy a vracejí handle úlohy, nikoli výsledek: výsledek získáte přes `get_task_result`, frontu zobrazíte přes `list_executing_tasks`, záznamy vyčistíte přes `cleanup_tasks`. Kompilace v editoru může trvat několik minut, nejprve ověřte, že úloha je stále ve frontě, a teprve potom ji považujte za poruchu.

## 4. Problémy s testy

**Předběžné sestavení `ForgeMindServerTest` selže**
Při startu se nejprve sestaví **hostitel**, poté postupně každý projekt pluginu a provede se staging do `<výstupní adresář hostitele>\plugins\<název pluginu>\` (cílová složka se nejprve vyprázdní, aby se staré DLL nenačetly duplicitně); selhání kteréhokoli kroku ukončí běh s návratovým kódem 1 a nespustí se žádný testovací případ. Kritérium rozpoznání pluginu je „adresář obsahuje `*.manifest.json`“. CI zaručuje čerstvost výstupů, proto lze celé předběžné sestavení přeskočit parametrem `--NoBuild`.

**Logy běhu testů / výstupy nelze najít**
Adresář běhu je pevně zakódován na `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` (log `test.log` a IR dumpy jednotlivých případů jsou také zde). **Pokud počítač nemá disk D: nebo je disk D: nezapisovatelný, tento krok přímo selže**; je nutné změnit konstantu adresáře běhu ve zdrojovém kódu nebo upravit písmeno disku.

**Testy se přeruší fail-fast**
Případy jsou seskupeny podle Group a v rámci skupiny se provádějí vzestupně podle Order, první selhání skupinu zastaví. `launch editor` (Order=0) a `close editor` (Order=int.MaxValue) mají příznak `MustRun` a provedou se i při filtrování na jediný případ, což zaručuje správné otevření a zavření editoru. Po opravě spusťte skupinu znovu pomocí `ForgeMindServerTest.exe --Test <group>`.

**Testy závisí na editoru / ukázkovém projektu**
Případy v `Task\UE5_0\` vyžadují UE editor a relaci; případy čistě zpracování dat (SPK / skenování) běží v `ForgeMind.PublicTests` bez závislosti na editoru.

## 5. Problémy s daty / assety

**Načtení `asset` selže**
Tabulka verzí pro offline čtení `.uasset` je v `ForgeMind.Assets\UAsset\UAssetVersions.cs`; pokud verze v tabulce není, parsování selže a je nutné upgradovat nástroj nebo použít assety exportované odpovídající verzí enginu. V open-source části umí `read_ir` u `asset` číst pouze existující IR.

**`.spk` nelze načíst**
- `ForgeMind.EngineScanner` **nepřijímá parametry příkazové řádky**: hledá od svého adresáře nahoru `*.sln` pro určení kořene repozitáře, poté v repozitáři hledá značkový soubor `engine.spk.log` a v **adresáři, kde se značkový soubor nachází**, zapíše (nebo přepíše) `engine.spk`; pokud značku nenajde, hlásí `no 'engine.spk.log' found under ...` a vrací 1. „Ruční zadání výstupní cesty“ tedy není možné a přesun stromu adresářů způsobí selhání;
- Před zápisem se maže existující stejnojmenný soubor, aby se nemíchaly staré a nové položky;
- CRC zaručuje Crc32 ze `Speedy`, u zkráceného nebo pozměněného balíčku kontrola selže.

## 6. Ostatní

**Jak zapnout logy**
`LogManager` (`OpenSource\ForgeMindServer\Compat\Log.cs`) posílá všechny výstupy do stderr, název kategorie se ve výchozím stavu bere z názvu typu volajícího (`GetLogger<T>()`) a text zprávy sám nese prefixy `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` pro rozlišení modulů; pokud potřebujete zápis na disk, připojte vlastní sink pomocí `LogManager.Instance.AddSink(...)` (testovací hostitel takto používá file logger do `test.log`). Logy na straně bridge najdete ve výstupu `LogForgeMindBridge` v UE editoru.

**Nástroj `candela` hlásí chybějící model**
Hlášení má tvar `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`. Model se **nestahuje ze sítě**, balíček modelu je nutné umístit ručně nebo nasměrovat `CANDELA_MODEL_DIR` na adresář modelů (priorita: parametr nástroje `DirOverride` > `CANDELA_MODEL_DIR` > adresář vedle pluginu).

**Otázky týkající se komerčních funkcí**
S dotazy na syntaxi DSL, licencování a License se obracejte na vydavatele; verze OpenSource neparsuje license a nemá žádné oprávnění brány, funkce jsou otevřené pevně (viz `security.md`).

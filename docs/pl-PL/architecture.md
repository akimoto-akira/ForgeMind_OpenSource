# Architektura ForgeMind

ForgeMind to **platforma sterowania silnikiem gry z interfejsem MCP**: serwer (host) udostępnia narzędzia klientom AI za pośrednictwem protokołu MCP, a możliwości narzędzi są w większości wstrzykiwane przez wtyczki; po stronie silnika operacje obsługuje wtyczka adaptera poprzez lokalny most TCP. UE jest bieżącą implementacją, a możliwości platformy można rozszerzyć na inne silniki. Dokument opisuje kod widoczny w **publicznym wycinku**; możliwości komercyjne są jedynie zarysowane w §7.

## 1. Widok ogólny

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

- **Host** (`OpenSource\ForgeMindServer`): samo ciało serwera MCP, 4 wbudowane narzędzia + ładowanie wtyczek + lokalny most TCP + rejestr silników.
- **Wtyczki** (`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`): każda implementuje `IPlugin` (klasy wejściowe to odpowiednio `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) i wstrzykuje narzędzia przez `RegisterTool`; host zawiera tylko minimalny zestaw narzędzi. **Nie wszystkie wtyczki rejestrują narzędzia** — `EngineScanner` rejestruje dostawcę danych skanowania (patrz §4).
- **Biblioteki współdzielone** (`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`): wspólne biblioteki klas wykorzystywane przez wtyczki, wdrażane razem z wtyczkami i nieładowane jako osobne wtyczki.
- **Adapter silnika** (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`): wtyczka C++ w edytorze, realizuje możliwości po stronie silnika jako klient mostu.
- **Skanowanie / pakowanie** (`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`): dostarcza indeks i pakowanie SPK dla możliwości offline silnika.
- **Projekt przykładowy** (`UEProject\ForgeMind_5_0\ForgeMind_5_0`): do testów i wspólnego debugowania.
- **Łańcuch narzędzi** (`Tools\`): `EngineSource` (indeks źródeł silnika), `Website` (generator strony oficjalnej), `Wick` (trener modelu Candela, bez argumentów wiersza poleceń, wszystkie ścieżki i hiperparametry są zapisane na stałe w `WickConfig`), `VideoCut` (niezależne narzędzie do przetwarzania wideo, z własnym `VideoCut.sln`, FFmpeg i serwerem MCP, nienależące do środowiska uruchomieniowego hosta tego repozytorium); żaden z nich nie uczestniczy w środowisku uruchomieniowym hosta.

## 2. Host (ForgeMindServer)

- **Punkt wejścia**: `Program.cs` domyślnie działa jako stała usługa HTTP pod `127.0.0.1:8765` (Streamable HTTP + zgodność z SSE), a `--stdio` przełącza na tryb spawn-per-client; port można nadpisać przez `--port` / `FORGEMIND_PORT`.
- **Wbudowane narzędzia** (tabela narzędzi `ForgeMindServerHost`, tylko 4):
  - `settings` (`SettingsTool`, odczyt/zapis ustawień, utrwalane w `%USERPROFILE%\.forgemind\settings.json`);
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks` (odpytywanie i czyszczenie długich zadań udostępniane przez `LongTaskManager`).
- **Ładowanie wtyczek**: `PluginLoader` skanuje `plugins\` (domyślnie `<katalog hosta>\plugins\`, nadpisywane przez `FORGEMIND_PLUGINS_DIR`) i przez `PluginContext` wstrzykuje tabelę narzędzi, rejestr silników oraz most; wtyczka w `OnLoad` wywołuje `RegisterTool`, aby dodać narzędzia. **Układ określa `EnsurePluginsLoaded()`, a sam `PluginLoader` uwzględnia tylko jeden poziom katalogu**: najpierw skanowany jest katalog główny `plugins\` (luźne biblioteki DLL można po prostu wrzucić), a następnie **każdy podkatalog `plugins\` jest traktowany jako jeden pakiet wtyczki** (główna biblioteka DLL + manifest o tej samej nazwie + zależności) i ładowany po kolei; wewnątrz pakietu nie ma dalszej rekurencji. Ładowanie **nie** jest wyzwalane przy pierwszym dostępie do tabeli narzędzi: `Program.cs` jawnie wywołuje `ForgeMindServerHost.EnsurePluginsLoaded()` przed uruchomieniem usługi (komentarz wprost mówi, że pominięcie tego kroku sprawi, iż klient zobaczy wyłącznie narzędzia wbudowane), a błąd pojedynczego pakietu tylko powoduje jego pominięcie (prefiks logu `[Plugins]`) i nie wpływa na host.
- **Rejestr silników**: `EngineRegistry` przy starcie wylicza silniki na maszynie lokalnej (`UnrealEngineLocator` najpierw czyta `LauncherInstalled.dat` z Epic Launcher, a potem wraca do kompilacji ze źródeł), a migawka tylko do odczytu jest wstrzykiwana do wtyczek.
- **Serwer mostu TCP**: `ForgeMindServerBridgeServer` dynamicznie przydziela port pętli zwrotnej i zapisuje informacje odkrywania do `%USERPROFILE%\.forgemind\bridge.json`; jeśli inny host już posiada most, zgłaszane jest jedynie ostrzeżenie i start mostu jest pomijany (patrz §5).

## 3. Wtyczki i wstrzykiwanie narzędzi

| Wtyczka | Udostępniane narzędzia | Odpowiedzialność |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | Zarządzanie silnikiem i projektem, operacje uruchamiania/kompilacji/edytora |
| `ForgeMind.Assets` | `asset` | Offline odczyt `.uasset`: `UAssetSerializer` → `UAssetPackage`, niskopoziomowy odczyt/zapis strumieni w `UAssetReader` / `UAssetWriter` (`UAsset\UAssetArchive.cs`), graf blueprintu w `BlueprintGraphReader`; akcje obejmują `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | Wyszukiwanie wiedzy: dwie implementacje `IKnowledgeSource` — `FolderKnowledgeSource` (źródło katalogowe) i `IndexPackSource` (źródło pakietu indeksu) — ujednolicone przez `KnowledgeStore` |
| `ForgeMind.Candela` | `candela` | Wejście lokalnego modelu tłumaczenia na CPU: `inspect` (raportuje wdrożony pakiet modelu, rozmiar słownika i wybrane jądro CPU) / `tokenize` / `translate`; pakiet modelu wymaga wdrożenia lokalnego i **nie jest pobierany z sieci** (`Candela.Core` dostarcza tokenizator BPE, magazyn korpusu, format pakietu modelu i wykrywanie cech CPU) |
| `ForgeMind.EngineScanner` | (nie rejestruje żadnych narzędzi) | Głównym interfejsem jest wiersz poleceń (`Program`): wyliczenie silników → skanowanie `UnrealScanner` → zapis `.spk`; jako wtyczka rejestruje tylko dostawcę danych skanowania `ScanIndexDataProvider`, a implementacja skanowania jest zamknięta w tym zestawie |

Otwarty wycinek obejmuje łącznie **14 narzędzi MCP**: 4 wbudowane w hoście + 10 wstrzykniętych przez wtyczki (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1). Liczba wtyczek zależy od faktycznego wdrożenia w `plugins\`.

Host i wtyczki komunikują się przez kontrakt `ITool` (`Compat\ITool.cs`): nazwa / opis / schemat parametrów / `Execute` zwracające `ToolResult`. `ForgeMindServerTest` również wywołuje narzędzia bezpośrednio przez ten sam `ITool` (bez protokołu MCP), aby weryfikować zachowanie.

## 4. Skanowanie i SPK (fundament możliwości offline)

- `ForgeMind.Scan.Abstractions`: abstrakcje `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData` oraz warstwa harmonogramu `ScanDataProviderRegistry` (rejestr) i `ChainScanDataProvider` (łańcuch dostawców: odpytywanie w **odwrotnej** kolejności rejestracji, więc zarejestrowany jako pierwszy jest pytany jako ostatni; kolejny dostawca jest pytany dopiero, gdy bieżący nie ma odpowiedzi, trafienie kończy łańcuch, bez scalania i bez deduplikacji; `EnqueueScan` to operacja zapisu rozgłaszana do wszystkich dostawców).
- `ForgeMind.Scan.Unreal`: `UnrealScanner` + `DocumentEngine` (`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore` itd.) — parsuje nagłówki UE, pliki reguł i zasoby blueprintów do indeksu skanowania. `ScanIndexStore` (`Current`, unikat w procesie) **istnieje wyłącznie w pamięci i nie jest zapisywany na dysk**: zapytania i tworzenie sesji jedynie dodają ścieżkę projektu do kolejki skanowania (idempotentnie), którą konsumuje dedykowany wątek, a gdy indeks nie jest gotowy, zapytania działają w trybie łagodnym; ponowne skanowanie odrzuca i odbudowuje całość według zasady „jeden katalog główny = jeden zakres” i nie jest przyrostowe. **Nie jest tożsamy z dawnym ScanCache** — bieżący przepływ nie korzysta już z wstępnego ładowania ani rozproszonych cache'y ScanCache.

- `ForgeMind.Scan`: `ScanPackLoader` (`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget` — odczytuje pakiet skanowania i udostępnia go ujednoliconemu kontraktowi z podziałem na zakresy wersji.
- `ForgeMind.Speedy`: `SpeedyPack` dostarcza wydajny format pakowania (`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, wewnętrznie z CRC (`Internal\Crc32`), mapowaniem katalogów, dziennikiem zapisu wyprzedzającego `WriteAheadLog` i innymi implementacjami).
- **Trzy źródła danych skanowania**: w `ScanDataProviderRegistry` rejestrowane są kolejno `BridgeScanDataProvider` (strona hosta, pobiera dane od podłączonego adaptera silnika, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider` (rejestrowany przy ładowaniu wtyczki `EngineScanner`, czyta `ScanIndexStore` w procesie) oraz montowany w razie potrzeby `SpkScanDataProvider` (czyta `.spk`). Narzędzia (np. `knowledge`, zapytania DSL) zależą wyłącznie od kontraktu i nie sięgają bezpośrednio do modułu skanowania.
- Sposób użycia: `ForgeMind.EngineScanner` **nie przyjmuje argumentów wiersza poleceń** — szuka `*.sln` w górę od własnego katalogu, aby zlokalizować katalog główny repozytorium, następnie odnajduje w repozytorium plik znacznika `engine.spk.log` i zapisuje (nadpisuje) `engine.spk` w katalogu, w którym znajduje się plik znacznika; brak znacznika kończy się błędem i wyjściem. Plik znacznika jest punktem zakotwiczenia katalogu (sam bundle można usunąć i wygenerować ponownie), dlatego znacznika nie wolno przenosić ani usuwać. Pakowanie realizuje `Program.ScanToSpk` bezpośrednio przez `SpeedyPack` (przed zapisem usuwa istniejący plik o tej samej nazwie), **nie ma już osobnej klasy `ScanResultPacker`** (komentarz w `csproj` jest pozostałością historyczną).

## 5. Protokół mostu i adapter silnika

- Most: lokalny TCP, komunikaty to 4-bajtowy prefiks długości + koperta JSON (`BridgeMessage` / `BridgeSession` / `FrameCodec`). Adapter najpierw odczytuje `%USERPROFILE%\.forgemind\bridge.json`, aby wykonać odkrywanie i uwierzytelnienie, a następnie łączy się → wykonuje uzgadnianie → uruchamia pętlę komunikatów.
- **Transport**: wiązanie wyłącznie z `127.0.0.1`, port przydzielany dynamicznie przez system (**nie** jest to port stały; `8765` w HTTP MCP nie ma związku z mostem). Pola pliku odkrywania `bridge.json` to `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`.
- **Strażnik jednego hosta**: przed uruchomieniem mostu odczytywany jest `pid` z `bridge.json`; jeśli inny host już działa, wyświetlane jest jedynie ostrzeżenie `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` i start mostu jest pomijany (usługa HTTP MCP działa normalnie).
- **Uwierzytelnianie**: pierwsza ramka TCP musi być ramką uzgadniania i zawierać `token`; każdy kolejny wniosek musi zawierać `rt` (token żądania) pochodzący z puli 20 tokenów wyodrębnionej z `reserve2`; wartość spoza puli powoduje odrzucenie (`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **Szyfrowanie i zaciemnianie**: `reserve1` = czas pierwszego uruchomienia (`yyyyMMddHHmmss`) zaszyfrowany algorytmem AES-128-CBC/PKCS7 i zakodowany w Base64; `reserve2` = JSON z 20 tokenami żądań, zaszyfrowany w ten sam sposób; `reserve3` przechowuje **jawny** klucz AES (wyprowadzony z pierwszych 16 bajtów SHA-256 kodu maszyny, stały na tej samej maszynie; po usunięciu pliku odkrywania można ponownie wyprowadzić `reserve1`). Plik ten nie jest zatem kanałem poufnym, a granica bezpieczeństwa opiera się na wiązaniu z pętlą zwrotną i uprawnieniach systemu plików.
- **Ramki i sesje**: limit `MaxFrameBytes` w `FrameCodec` wynosi 16 MB, całe ramki nie są szyfrowane; sesja jest odrzucana po 90 s bezczynności (`SessionTimeout`, log `[Bridge] Dropping silent session`).
- Po stronie serwera implementacje adaptera wywoływane są po nazwie polecenia; po stronie UE pakiety odbiera wątek klienta mostu, a wtyczka steruje odpytywaniem przez `FTSTicker` (`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- Adapter silnika (strona UE) znajduje się w `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`: **pojedynczy moduł `Type: Editor`** (`LoadingPhase: Default`). Podstawowym klientem jest `ForgeMindBridgeClient`, podzielony według możliwości na `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`, a dodatkowo `IR\` (budowa IR blueprintów), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture`, `ForgeMindAboutWindow`. Kategoria logu `LogForgeMindBridge`, po zerwaniu połączenia ponowne łączenie z wykładniczym backoffem (od 1 s, podwajanie, limit 60 s). Przykładowy projekt UE to `ForgeMind_5_0`.
- Dodanie nowego silnika wymaga jedynie implementacji izomorficznego klienta mostu i procedur poleceń (patrz `development-guide.md` §4); host i wtyczki nie wymagają zmian.

## 6. Autoryzacja i bezpieczeństwo (część publicznie widoczna)

- Domyślna autoryzacja: `OpenAuthorizationService` (`Authorization\Open\`) — społecznościowa możliwość wieloznaczna, przepuszcza dowolną capability, **nie parsuje pliku licencji**; `ForgeMindServerHost.Authorization` jest jedynym punktem wejścia autoryzacji hosta i może zostać zastąpiony przez ServiceOverride z manifestu implementacją komercyjną.
- Integralność wtyczek: `PluginIntegrityVerifier.Verify` to dwuogniwowy łańcuch — bajty DLL → SHA-256 (porównanie z `PayloadHash`) → podpis (`Signature`, dane podpisu obejmują pola tożsamości manifestu + PayloadHash, dlatego ModuleId / PublisherId / Version / Capabilities nie mogą być zmienione niezależnie). Wynik ma cztery stany: `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - Przepuszczane: `Trusted` (podpis zweryfikowany), `Development` (brak manifestu lub brak podpisu, zaufanie otwarte, tylko logowane);
  - Odrzucane: `IntegrityMismatch` (zmodyfikowany pakiet oficjalny), `SignatureInvalid` (żaden zaufany klucz publiczny nie potrafi zweryfikować podpisu), log `[Plugins] Refusing to load ...`.
- Zaufane klucze publiczne: `plugin-signing-trusted.keys` (obok pliku wykonywalnego hosta), w każdej linii jeden klucz publiczny RSA DER zakodowany w Base64, linie zaczynające się od `#` oraz linie puste są ignorowane; plik nie trafia do repozytorium i jest dostarczany przez oficjalny proces dystrybucji. **Gdy plik jest nieobecny lub pusty, wszystkie wtyczki są przepuszczane jako `Development`, a weryfikacja podpisu jest faktycznie pomijana** (algorytm podpisu to RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride: stosowany tylko wtedy, gdy manifest go deklaruje i przechodzi on weryfikację integralności; zastąpienie `IAuthorizationService` wymaga jednocześnie spełnienia warunku „trafienie w `SecurityOverrideAllowlist` (obecnie tylko `ForgeMind.Authorization.Commercial`)” oraz „integralność `Trusted`” — niepodpisana wtyczka, która jedynie fałszuje ModuleId, zostanie odrzucona; po zastosowaniu, jeśli `OnLoad` zakończy się niepowodzeniem, aktywne zastąpienie jest wycofywane.
- Uprawnienia po stronie narzędzi: w otwartym wycinku `ServerPermissionChecker.RequirePermission` każdej wtyczki zwraca zawsze `null` (brak blokad), a rzeczywistą granicę wyznaczają walidacja parametrów/ścieżek w samym `ITool` oraz model wdrożenia „host + wtyczki w tym samym procesie, most wyłącznie na pętli zwrotnej”; we wdrożeniu komercyjnym rozstrzyganie przejmuje `IAuthorizationService`.
- Uwierzytelnianie mostu: adapter musi odczytać lokalne poświadczenia `bridge.json`, aby wykonać uzgadnianie (szczegóły w §5 oraz `security.md`).

## 7. Możliwości komercyjne (zarys)

- **Język DSL i tłumacze dziedzinowe** (zamknięte źródła): komercyjna możliwość generowania zasobów silnika z tekstu czytelnego dla człowieka. Publiczny wycinek zawiera jedynie warstwę szkieletu DSL (w `ForgeMindServer\DSL\` interfejsy i rejestry `ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter` itd.); konkretna składnia, tłumacze dziedzinowe i reguły IR są dostarczane przez moduły komercyjne i nie wchodzą w skład wycinka. Strona open source udostępnia jedynie **odczyt** IR: akcja `read_ir` narzędzia `asset` (poziomy `summary` / `graph` / `full`) oraz katalog `IR\` adaptera UE, który odpowiada za produkcję IR blueprintów.
- **Komercyjny system autoryzacji** (zamknięte źródła): obejmuje wystawianie licencji, weryfikację licencji, usługę licencyjną oraz opcjonalne wiązanie ze środowiskiem. Konkretna implementacja, algorytm podpisu, format pliku licencji i logika serwera nie należą do publicznego wycinka; na zewnątrz prezentowana jest wyłącznie „dodatkowa możliwość”.

> Wersja OpenSource dostarcza pełny otwarty zestaw narzędzi i możliwości mostu; wersja Commercial rozszerza możliwości komercyjne (generowanie zasobów DSL, autoryzacja komercyjna i wsparcie enterprise) na podstawie tego samego hosta, mechanizmu wtyczek i protokołu mostu.

## 8. Tabela granic możliwości

| Możliwość | Przynależność |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela (lokalny model tłumaczenia CPU, pakiet modelu wymaga samodzielnego wdrożenia) | OpenSource ✅ |
| Candela.Core (tokenizator / korpus / format pakietu modelu / wykrywanie CPU) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| Rozszerzające interfejsy DSL | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| Reguły IR | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| Implementacja autoryzacji komercyjnej | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| Klucz prywatny / system wystawiania | Commercial 🔒 |
| Wewnętrzne szczegóły protokołu licencji | Commercial 🔒 |

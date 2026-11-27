# Rozwiązywanie problemów z ForgeMind

Najczęstsze problemy i rozwiązania (oparte na rzeczywistych mechanizmach publicznego wycinka).

## 1. Niepowodzenie budowania

**Budowanie całego `ForgeMind.sln` kończy się niepowodzeniem**
Bieżący `ForgeMind.sln` rejestruje wyłącznie projekty z `OpenSource\` (host, Speedy, zestaw Scan, EngineScanner, Candela, Candela.Core), `tests\` (ForgeMindServerTest, PublicTests, SpkTool) oraz `Tools\` (Website, seria VideoCut, Wick, EngineSource), **nie zawiera odwołań do projektów Commercial**, dlatego „nie można znaleźć projektu komercyjnego” nie jest już przyczyną niepowodzenia. Jeśli chcesz jedynie zweryfikować host i łańcuch narzędzi, szybsze jest budowanie projekt po projekcie zgodnie z §3 w `contributing.md`, pozwala ono też przypisać błąd kompilacji do pojedynczego projektu.
> Uwaga: stwierdzenie w `contributing.md`, że „sln zawiera odwołania do projektów komercyjnych, nie buduj bezpośrednio całego sln”, jest już niezgodne z obecną zawartością sln (ta weryfikacja poprawiła wyłącznie ten plik, `contributing.md` nie został zmieniony).

**Kompilacja adaptera C++ po stronie UE kończy się niepowodzeniem**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` to moduł C++ UE, **który nie znajduje się w sln**, musi być kompilowany przez UBT / edytor UE 5.x; użycie `dotnet build` do niego zawsze zakończy się niepowodzeniem.

**Po zbudowaniu wtyczki host nadal nie widzi narzędzi**
- artefakty muszą trafić do `plugins\` w katalogu procesu hosta: `plugins\<nazwa pakietu>\<nazwa pakietu>.dll` + plik `.manifest.json` o tej samej nazwie + zależności (standard staging) albo wystarczy przeciągnąć DLL wraz z manifestem o tej samej nazwie bezpośrednio do katalogu głównego `plugins\`;
- ładowanie **skanuje tylko jeden poziom**: luźne biblioteki DLL w katalogu głównym `plugins\` zostaną załadowane, każdy bezpośredni podkatalog `plugins\` jest traktowany jako jeden pakiet wtyczki ładowany w całości, ale **biblioteki DLL w głębszych podkatalogach pakietu nie zostaną wykryte**;
- sprawdź prefiks `[Plugins]` w logach: `Plugin directory not found, skipping scan` / `contains no DLLs` to normalne pominięcie katalogu; `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` to odrzucenie przez weryfikację integralności; `Failed to load ...` to błąd ładowania typu lub zależności. Po każdym skanowaniu drukowany jest `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`, co pozwala uzgodnić faktyczną liczbę załadowanych elementów; awaria pojedynczego pakietu jest tylko pomijana i nie przerywa pracy hosta;
- wtyczki są ładowane jednorazowo przez `EnsurePluginsLoaded()` przy starcie procesu, **hot reload nie jest obsługiwany**, po zmianie wtyczki należy zrestartować host.

## 2. Problemy z uruchomieniem serwera

**Port jest zajęty**
Domyślnie nasłuchuje na `127.0.0.1:8765`; przy zajętości zgłasza `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` i kończy pracę z kodem wyjścia 1.
Rozwiązanie: zmień port, priorytet: `--port N` > zmienna środowiskowa `FORGEMIND_PORT` > domyślny 8765; zaktualizuj równolegle adres klienta.

**Klient nie może się połączyć / tools/list jest puste lub zawiera tylko narzędzia wbudowane**
- logi udanego startu to ta para: `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` oraz `[ForgeMindServer] Server is ready and waiting for connections.`; brak tych dwóch linii oznacza, że proces nie wystartował (lub działa w trybie stdio);
- URL klienta musi mieć postać `http://127.0.0.1:<port>/mcp` (JSON-RPC przez `POST /mcp`, SSE przez `GET /sse`, komunikaty wychodzące `POST /messages`);
- **tylko 4 narzędzia (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) = wtyczki nie zostały załadowane**, patrz poprzednia sekcja;
- klienci obsługujący wyłącznie semantykę stdio powinni uruchamiać host z `--stdio` (domyślnie jest już stały HTTP, nie uruchamia się już osobnego procesu dla każdego klienta).

**Logi trafiają do kanału protokołu i powodują błąd parsowania u klienta**
Wszystkie logi hosta są zapisywane do **stderr** (stdout jest zarezerwowany wyłącznie dla MCP JSON-RPC), to celowa konstrukcja. Przekierowanie logów do stdout bezpośrednio niszczy ramki protokołu.

## 3. Problemy z połączeniem silnika / mostu

**Edytor jest otwarty, ale narzędzia zgłaszają „silnik niepodłączony / most niedostępny”**
- potwierdź, że wtyczka `ForgeMindForUE` jest włączona w projekcie (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, pojedynczy moduł Editor);
- plik wykrywania jest zapisywany przez **host** do `%USERPROFILE%\.forgemind\bridge.json` (pola: `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). Adapter czyta zawsze tę ścieżkę (`ForgeMindBridgeClient.cpp` używa `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`); jeśli host nigdy nie był uruchomiony lub plik został usunięty, adapter czeka bez końca;
- przy starcie adapter wypisuje tylko `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json`, a łączy się dopiero po uruchomieniu hosta; po rozłączeniu ponawia próby z wykładniczym backoffem (od 1 s, podwajany, maksymalnie 60 s), kategoria logu `LogForgeMindBridge`;
- typowe logi i ich znaczenie:
  - `Connect to 127.0.0.1:<port> failed - error <code>`: host nie działa lub `bridge.json` wskazuje na wcześniej zakończony host;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`: połączenie zostało nawiązane, ale pierwsza ramka uwierzytelniania nie została wysłana, zwykle port jest zajęty przez inny proces;
  - `Handshake failed - no reply from host within 10s`: token nie zgadza się z `bridge.json` (lub pozostał stary plik), usuń `bridge.json`, aby host zapisał go ponownie, i zrestartuj obie strony;
- dwa hosty uruchomione jednocześnie na tej samej maszynie: później uruchomiony wykrywa, że `pid` w `bridge.json` nadal żyje, i **pomija uruchomienie mostu**, tylko ten uruchomiony wcześniej może połączyć się z edytorem.

**`launch` / `build` się zawieszają**
Te dwa narzędzia wysyłają zadania długotrwałe i zwracają uchwyt zadania, a nie wynik wykonania: wynik pobierz przez `get_task_result`, kolejkę sprawdź przez `list_executing_tasks`, rekordy wyczyść przez `cleanup_tasks`. Kompilacja w edytorze może trwać kilka minut, najpierw potwierdź, że zadanie nadal jest w kolejce, zanim uznasz to za awarię.

## 4. Problemy z testami

**Wstępna kompilacja `ForgeMindServerTest` kończy się niepowodzeniem**
Przy starcie najpierw budowany jest **host**, a następnie kolejno każdy projekt wtyczki i staging do `<katalog wyjściowy hosta>\plugins\<nazwa wtyczki>\` (katalog docelowy jest najpierw czyszczony, aby uniknąć wielokrotnego ładowania starych DLL); każdy nieudany krok kończy pracę z kodem 1 i nie uruchamia ani jednego przypadku testowego. Kryterium rozpoznania wtyczki to „katalog zawiera `*.manifest.json`”. Gdy CI gwarantuje świeżość artefaktów, można dodać `--NoBuild`, aby pominąć całą wstępną kompilację.

**Nie można znaleźć logów / wyników uruchomienia testów**
Katalog uruchomienia jest zakodowany na stałe jako `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` (log `test.log` oraz zrzuty IR każdego przypadku też trafiają w to miejsce). **Na maszynie bez dysku D lub z niezapisywalnym dyskiem D ten krok zakończy się niepowodzeniem**, trzeba zmienić stałą katalogu uruchomienia w kodzie źródłowym lub dostosować literę dysku.

**Przerwanie testów przez fail-fast**
Przypadki są grupowane według Group i wykonywane rosnąco według Order, pierwszy błąd zatrzymuje daną grupę. `launch editor` (Order=0) oraz `close editor` (Order=int.MaxValue) mają znacznik `MustRun` i są wykonywane także przy filtrowaniu pojedynczego przypadku, co zapewnia poprawne otwieranie i zamykanie edytora. Po naprawie uruchom ponownie grupę przez `ForgeMindServerTest.exe --Test <group>`.

**Testy zależą od edytora / projektu przykładowego**
Przypadki `Task\UE5_0\` wymagają edytora UE i sesji; przypadki czystego przetwarzania danych (SPK / skanowanie) są uruchamiane w `ForgeMind.PublicTests`, bez zależności od edytora.

## 5. Problemy z danymi / zasobami

**Odczyt przez `asset` kończy się niepowodzeniem**
Tabela wersji do odczytu offline plików `.uasset` znajduje się w `ForgeMind.Assets\UAsset\UAssetVersions.cs`; jeśli wersji nie ma w tabeli, parsowanie się nie powiedzie i trzeba zaktualizować narzędzie lub użyć zasobów wyeksportowanych przez zgodną wersję silnika. Po stronie open source `read_ir` w `asset` potrafi czytać tylko istniejące IR.

**Nie można załadować `.spk`**
- `ForgeMind.EngineScanner` **nie przyjmuje argumentów wiersza poleceń**: szuka `*.sln` w górę od własnego katalogu, aby zlokalizować katalog główny repozytorium, następnie szuka w repozytorium pliku znacznika `engine.spk.log` i w **katalogu, w którym znajduje się plik znacznika** zapisuje (lub nadpisuje) `engine.spk`; gdy znacznika nie znajdzie, zgłasza `no 'engine.spk.log' found under ...` i zwraca 1. Dlatego „ręczne wskazanie ścieżki wyjściowej” jest niemożliwe, a przeniesienie drzewa katalogów powoduje niepowodzenie;
- przed zapisem usuwany jest stary plik o tej samej nazwie, aby uniknąć mieszania starych i nowych wpisów;
- CRC jest zapewniane przez Crc32 z `Speedy`, pakiety obcięte lub zmodyfikowane nie przejdą weryfikacji.

## 6. Inne

**Jak włączyć logi**
`LogManager` (`OpenSource\ForgeMindServer\Compat\Log.cs`) kieruje wszystkie wyjścia do stderr, nazwa kategorii domyślnie pochodzi od nazwy typu wywołującego (`GetLogger<T>()`), a sam tekst komunikatu ma prefiksy `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` itd. służące do rozróżniania modułów; gdy potrzebny jest zapis na dysk, użyj `LogManager.Instance.AddSink(...)`, aby podpiąć własny sink (host testowy korzysta z file loggera zapisującego `test.log`). Logi po stronie mostu znajdziesz w wyjściu `LogForgeMindBridge` w edytorze UE.

**Narzędzie `candela` zgłasza brak modelu**
Komunikat ma postać `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`. Model **nie jest pobierany z sieci**, pakiet modelu trzeba umieścić ręcznie lub wskazać katalog modelu przez `CANDELA_MODEL_DIR` (priorytet: parametr narzędzia `DirOverride` > `CANDELA_MODEL_DIR` > katalog obok wtyczki).

**Pytania dotyczące możliwości komercyjnych**
W sprawach składni DSL, licencjonowania i License skontaktuj się z wydawcą; wersja OpenSource nie analizuje license i nie ma bramy uprawnień, możliwości są stale otwarte (patrz `security.md`).

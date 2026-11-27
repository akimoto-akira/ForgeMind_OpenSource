# Dokumentacja narzędzi ForgeMind

Wszystkie narzędzia dzielą się na „wbudowane w host” oraz „wstrzykiwane przez wtyczki”. Obecny publiczny wycinek OpenSource obejmuje **14 narzędzi MCP**: 4 narzędzia wbudowane w host + 10 narzędzi wstrzykiwanych przez wtyczki (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1); wtyczki komercyjne mogą dostarczać dodatkowe narzędzia (np. generowanie zasobów DSL, patrz §3, poza listą open source).

## 1. Narzędzia wbudowane w host

Host (`OpenSource\ForgeMindServer`) dostarcza następujące narzędzia bez potrzeby wtyczek:

| Narzędzie | Opis |
|---|---|
| `settings` | Odczyt i zapis ustawień serwera (`McpSettingsManager`, zmiany utrwalane natychmiast) |
| `get_task_result` | Odczyt wyniku wykonania zadania długiego (launch / build itp.) |
| `list_executing_tasks` | Lista aktualnie wykonywanych zadań długich |
| `cleanup_tasks` | Usuwanie rekordów zakończonych zadań |

## 2. Narzędzia wstrzykiwane przez wtyczki

Wtyczki wstrzykują narzędzia w `OnLoad` przez `PluginContext.RegisterTool`; są one widoczne natychmiast po połączeniu klienta. Katalog wtyczek to domyślnie `plugins\` w katalogu zestawu hosta (można nadpisać zmienną środowiskową `FORGEMIND_PLUGINS_DIR`, patrz `ForgeMindServerHost.cs`). Każdy pakiet wtyczki = główna biblioteka DLL + plik `.manifest.json` o tej samej nazwie (+ zależności); przed załadowaniem wykonywana jest weryfikacja SHA-256 i podpisu (`PluginIntegrityVerifier` / `PluginSigningKeys`) oraz sprawdzenie licencji; narzędzie o tej samej nazwie zarejestrowane później jest ignorowane (`PluginContext.cs`).

### ForgeMind.OfflineEngineKit (7)

| Narzędzie | Opis |
|---|---|
| `engine` | Wykrywa instalacje silnika na maszynie i rozwiązuje powiązanie „projekt → silnik”. `action`: `list` (lista zainstalowanych silników z lokalizacją instalacji, wersją i identyfikatorem), `is_installed` (czy silnik istnieje lokalnie), `match` (rozwiązanie `EngineAssociation` z `.uproject` do pasującego zainstalowanego silnika) |
| `project` | Wykrywanie i walidacja projektu. `action`: `check` (czy jest to prawidłowy projekt docelowego silnika i lokalizacja `.uproject`), `analyze` (analiza struktury projektu: typ, moduły, wtyczki, wtyczki towarzyszące, stan kodu i zasobów), `validate` (walidacja integralności z oceną 0–100 i listą braków) |
| `project_files` | **Regeneruje** rozwiązanie IDE i pliki projektu (przez skrypty silnika), trwa od kilkudziesięciu sekund do kilku minut |
| `switch_version` | Otwiera oficjalne okno zmiany wersji Unreal, aby zmienić wersję silnika projektu, i raportuje zmiany, porównując `EngineAssociation` przed i po przełączeniu |
| `launch` | Uruchamia projekt. `configuration`: `development` / `debug` / `shipping`; `mode`: `editor` / `game`. `shipping` nie obsługuje trybu editor; tryb game wymaga istniejącego pliku wykonywalnego w `Binaries\Win64` (w razie braku podpowiada najpierw zbudować/zapakować); przed uruchomieniem sprawdza, czy projekt nie jest już otwarty w edytorze, i odmawia ponownego otwarcia; wersję silnika wyznacza `EngineAssociation` |
| `build` | Kompiluje projekt przez `Build.bat` silnika (gdy `target` to `editor`, używany jest sufiks „nazwa projektu + Editor”, możliwy też `game`; domyślnie `editor`) |
| `editor` | Mostkuje do działającego edytora przez wtyczkę towarzyszącą; akcje wbudowane niewymagające edytora online: `status` (czy edytor jest online), `list` (połączone edytory i obsługiwane akcje) |

Parametry powyższych narzędzi znajdują się w polach `path` / `action` itd.; Schema opisuje `GetParameterSchema()` w kodzie każdego narzędzia (`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). Akcje ryzykowne podlegają ograniczeniom uprawnień `ServerPermissionChecker`.

### ForgeMind.Assets (1)

| Narzędzie | Opis |
|---|---|
| `asset` | Odczyt struktury `.uasset` w trybie offline (nazwy, obiekty, właściwości, grafy blueprintów, z możliwością zapytań według grafu/właściwości) |

Implementacja opiera się na `UAsset\UAssetSerializer` / `BlueprintGraphReader` itd. (`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge (1)

| Narzędzie | Opis |
|---|---|
| `knowledge` | Wyszukiwanie wiedzy: zapytania o wpisy wiedzy projektu / silnika (źródła: źródło folderowe `FolderKnowledgeSource`, źródło pakietu indeksu SPK `IndexPackSource`) |

Implementacja: patrz `OpenSource\ForgeMind.Knowledge\Knowledge\`.

### ForgeMind.Candela (1)

| Narzędzie | Opis |
|---|---|
| `candela` | Wejście lokalnego modelu tłumaczenia Candela (tylko CPU): `inspect` raportuje wdrożone pakiety modeli, rozmiar tokenizatora i wybrany rdzeń CPU; `tokenize` koduje tekst tokenizatorem pakietu modelu i weryfikuje zgodność w obie strony (wymaga `text`); `translate` tłumaczy `text` z `sourceLang` na `targetLang` (wymaga wdrożonego rdzenia generowania) |

Parametry: `action` (wymagane, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir` (opcjonalne, nadpisuje katalog pakietu modelu). Narzędzie czyta wyłącznie katalog pakietu modelu wdrożony obok wtyczki i **nie pobiera modeli z sieci**. Implementacja: `OpenSource\ForgeMind.Candela\CandelaTool.cs`; manifest wtyczki `ForgeMind.Candela.manifest.json` deklaruje `capabilities: ["translate"]` i wersję `0.1.0`.

## 3. Narzędzia wersji komercyjnej (zarys)

Wersja komercyjna może dodać generowanie zasobów DSL i powiązane narzędzia zapytań, wstrzykiwane przez wtyczkę komercyjną; konkretne nazwy narzędzi, API i możliwości DSL określa dokumentacja wersji komercyjnej. OpenSource nie zawiera narzędzi DSL.

## 4. Konwencje wywoływania narzędzi

- Gdy synchroniczne oczekiwanie na wywołanie narzędzia przekroczy `commandTimeoutMs` (domyślnie 30000 ms), host automatycznie podnosi je do zadania długiego i zwraca identyfikator zadania; wynik pobierzesz przez `get_task_result` według ID, uruchomione zadania zobaczysz przez `list_executing_tasks`, a rekordy usuniesz przez `cleanup_tasks` (`Mcp\McpRequestHandler.cs`, `LongTaskManager.cs`).
- Niepowodzenie narzędzia zwraca komunikat błędu `ToolResult` (można pokazać klientowi bezpośrednio).
- Opis narzędzi i Schema parametrów to dokładnie to, co widać w MCP `tools/list`, i są utrzymywane zgodnie z kodem źródłowym.

# Komunikacja zewnętrzna ForgeMind

## Przedstawienie w jednym zdaniu

ForgeMind to platforma sterowania silnikiem gry z interfejsem MCP: udostępnia klientom AI zarządzanie projektami Unreal Engine, odczyt zasobów oraz operacje uruchamiania / budowania / edytora, dzięki czemu AI steruje silnikiem tak, jak posługuje się narzędziami.

## Najważniejsze atuty

- **Natywna integracja z MCP**: standardowy protokół MCP, `POST /mcp` obsługuje JSON-RPC, `GET /sse` + `POST /messages` obsługują sesję SSE, a dla klientów bez obsługi HTTP dostępny jest tryb `--stdio`. Domyślnie `127.0.0.1:8765`; wiodące klienty AI wystarczy skonfigurować jedną linią, aby się połączyć.
- **Wycinek open source do samodzielnej budowy**: publiczne repozytorium zawiera host, 5 wtyczek open source (`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), biblioteki wspólne (`Candela.Core`, rodzina `Scan`, `Speedy`), wtyczkę adaptera UE oraz pełny kod źródłowy projektu testowego — można je samodzielnie zbudować, debugować lokalnie i rozszerzać. Nagłówki źródeł są jednolicie oznaczone `LicenseRef-Proprietary`, a sekcja License w README repozytorium brzmi `Proprietary — See LICENSE`, **nie jest to Apache-2.0**; redystrybucja i licencja komercyjna podlegają warunkom licencyjnym wydawcy.
- **Architektura adaptera silnika**: host i silnik są rozdzielone lokalnym mostem TCP, a ramka mostu to uniwersalny protokół „4 bajty długości + JSON”, więc strona hosta nie zależy od żadnego typu silnika; strona UE to niezależna wtyczka (`Plugins/ForgeMindForUE`, pojedynczy moduł Editor), w której zaimplementowano także ekstrakcję IR blueprintów.
- **Powściągliwy i przycinany zestaw narzędzi**: host ma wbudowane tylko 4 narzędzia sterowania przebiegiem (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`), a pozostałe 10 (`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`) wstrzykują wtyczki — umieszczenie w katalogu je aktywuje, usunięcie wyłącza.
- **Odczyt zasobów w trybie offline**: `.uasset` można parsować bez otwierania edytora (`ForgeMind.Assets` zawiera własną implementację odczytu i zapisu), a przez `read_ir` narzędzia `asset` można bezpośrednio czytać IR blueprintów; wyniki skanowania są zapisywane w pakietach SPK i wykorzystywane ponownie do wyszukiwania wiedzy.
- **Lokalne tłumaczenie na CPU** (narzędzie `candela`): trzy akcje `inspect` / `tokenize` / `translate` działają na lokalnym procesorze, a katalog modelu jest wykrywany w kolejności `DirOverride` → `CANDELA_MODEL_DIR` → katalog wtyczki; żaden model nie jest pobierany z sieci.

## Wersja komercyjna (w jednym zdaniu)

Wersja komercyjna opiera się na OpenSource i oferuje generowanie zasobów DSL (tworzenie zasobów silnika z tekstu czytelnego dla człowieka), funkcje licencji komercyjnej oraz wsparcie enterprise; szczegóły składni DSL i sposobu licencjonowania należy uzgodnić z wydawcą.

## Zasady komunikacji zewnętrznej

- Nie obiecywać niepublikowanych funkcji; plan rozwoju określa `roadmap.md`.
- Nie deprecjonować podobnych narzędzi; nie ujawniać wewnętrznej implementacji modułów komercyjnych (algorytmy licencjonowania, wewnętrzne reguły IR DSL itp.).
- W kwestiach zachowania kodu źródłowego zawsze rozstrzyga publiczny wycinek, a niepewne punkty oznaczamy jako „do potwierdzenia”.

# Dokumentacja API ForgeMind

Ten dokument opisuje publiczną część interfejsów zewnętrznych ForgeMind: integrację z protokołem MCP, protokół mostu, kontrakty narzędzi oraz mechanizm zadań długich. Możliwości komercyjne (DSL) są jedynie zarysowane w §6.

## 1. Integracja z MCP

- **Tryb HTTP** (domyślny): `http://127.0.0.1:8765/mcp`, Streamable HTTP (żądania `POST /mcp`, zamykanie sesji `DELETE /mcp`) oraz zachowana ścieżka zgodności ze starszym HTTP+SSE (`GET /sse`, `GET /mcp` jako fallback SSE). Proces hosta działa stale, a jedno połączenie może obsłużyć wiele sesji klientów.
- **Tryb stdio**: `ForgeMindServer.exe --stdio`, JSON-RPC 2.0 rozdzielany znakiem nowej linii, spawn-per-client (`Mcp\McpStdioServer.cs`).
- Priorytet portu: `--port N` > zmienna środowiskowa `FORGEMIND_PORT` > domyślnie `8765` (`Program.cs`). Adres nasłuchu jest na stałe ustawiony na `127.0.0.1`.
- Wersja protokołu: `2025-06-18` (gdy klient przekazuje `protocolVersion`, odsyłana jest jego wartość, w przeciwnym razie stosowana jest ta stała).

Zaimplementowane metody JSON-RPC (`Mcp\McpRequestHandler.cs`):

| Metoda | Zachowanie |
|---|---|
| `initialize` | Zwraca `protocolVersion`, `capabilities.tools.listChanged=false`, `serverInfo` (nazwa `ForgeMindServer`, wersja z wersji zestawu) |
| `ping` | Zwraca pusty wynik |
| `tools/list` | Zwraca kolejno `name` / `description` / `inputSchema`; `inputSchema` pochodzi z `ITool.GetParameterSchema()` |
| `tools/call` | Lokalizuje narzędzie po `params.name` i wykonuje je |

- **Powiadomienia (notification)** bez `id` są tylko wykonywane i nie zwracają wyniku; nieznana metoda z `id` zwraca `-32601 Method not found`; wyjątek podczas wykonywania narzędzia zwraca `-32603 Internal error`.

## 2. Kontrakt narzędzi

Narzędzia serwera implementują wspólny interfejs (`OpenSource\ForgeMindServer\Compat\ITool.cs`):

- `Name`: unikalna nazwa narzędzia (używana jako nazwa funkcji w żądaniu AI);
- `Description`: tekst opisu przeznaczony dla klientów AI;
- `GetDisplayName()`: zwraca zlokalizowaną nazwę wyświetlaną zależnie od języka;
- `GetParameterSchema()`: deklaracja parametrów, zwraca `Dictionary<string, object>`, a najwyższy poziom musi mieć `"type": "object"`;
- `Execute(Guid callerId, Dictionary<string, object> parameters)`: wykonanie synchroniczne zwracające `ToolResult` (wynik sukcesu lub komunikat błędu, patrz `Compat\ToolResult.cs`).

Przebieg wywołania: klient `tools/call` → host lokalizuje `ITool` → walidacja parametrów → `Execute` → zwrot wyniku. Host nie przekształca wywołania `tools/call` w tryb asynchroniczny, lecz po przekroczeniu progu limitu czasu podnosi wolne wywołanie do zadania długiego (patrz §4). Narzędzia korzystające z możliwości silnika wysyłają polecenia wewnętrznie przez most TCP.

## 3. Protokół mostu (host ↔ adapter silnika)

- Transport: lokalny TCP (nasłuch na `127.0.0.1`, port przydzielany dynamicznie przez system); format ramki = 4-bajtowy prefiks długości + koperta JSON (`BridgeMessage`, patrz `Bridge\BridgeMessage.cs` / `FrameCodec.cs`).
- Odkrywanie i uwierzytelnianie: host zapisuje `port` / `token` / `reserve1` / `reserve2` / `reserve3` (klucz AES) / `pid` / `hostVersion` do `%USERPROFILE%\.forgemind\bridge.json`; towarzysząca wtyczka po stronie silnika (`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`) odczytuje ten plik, łączy się → uzgadnianie → pętla wiadomości. Przy zatrzymaniu usługi plik odkrywania jest usuwany.
- Semantyka poleceń: żądanie zawiera nazwę polecenia i parametry; serwer kieruje polecenie do implementacji adaptera; odpowiedź zawiera kod stanu, komunikat i dane. Polecenia po stronie silnika są wykonywane w głównym wątku silnika (wątek gry UE).
- Cykl życia: host nasłuchuje mostu od momentu uruchomienia; towarzysząca wtyczka po utracie połączenia łączy się ponownie z wykładniczym backoffem (od 1 s, podwajanie, maksymalnie 60 s); sesja jest powiązana ze ścieżką projektu (`GetSessionByProject`), więc proces edytora można zlokalizować po projekcie.

## 4. Mechanizm zadań długich

- Wywołanie synchroniczne czeka na wynik w granicach `CommandTimeoutMs` z `McpSettingsManager` (domyślnie 30000 ms; dla masowego stosowania DSL stosowany jest dłuższy próg); **po przekroczeniu limitu następuje automatyczne podniesienie do zadania długiego**: do AI natychmiast zwracany jest `taskId`, a host w tle nadal czeka i zapisuje stan wyniku.
- Powiązane narzędzia wbudowane:
  - `get_task_result`: pobiera wynik zadania po `taskId`;
  - `list_executing_tasks`: listuje zadania w toku;
  - `cleanup_tasks`: usuwa rekordy zakończonych zadań.
- Rekordy zadań długich są zarządzane przez `LongTaskManager` (`LongTaskManager.cs` / `LongTaskTools.cs`) i obejmują limit współbieżności, powiązanie PID silnika z projektem oraz oznaczanie niepowodzeń.
- Strona AI przekazuje tylko ścieżkę projektu, nie PID; host odnajduje PID edytora przez sesję mostu.

## 5. Narzędzia wbudowane (dostarczane z hostem, bez wtyczek)

| Narzędzie | Opis |
|---|---|
| `settings` | Odczyt i zapis ustawień serwera (`McpSettingsManager`, zmiany utrwalane natychmiast) |
| `get_task_result` | Odczyt wyniku zadania długiego |
| `list_executing_tasks` | Podgląd zadań w toku |
| `cleanup_tasks` | Usuwanie rekordów zadań |

Pełna lista narzędzi wstrzykiwanych przez wtyczki znajduje się w `tools-reference.md`.

## 6. Możliwości komercyjne (DSL, zarys)

- OpenSource udostępnia **podstawowe kontrakty rozszerzeń DSL** (interfejsy abstrakcyjne `ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` itd., które można nadal publicznie wykorzystywać); konkretna implementacja składni DSL, Parser, Translator, reguły IR oraz logika generowania zasobów należą do Commercial i nie są publikowane wraz z OpenSource.
- Narzędzia DSL są wstrzykiwane przez wtyczkę komercyjną; konkretne nazwy narzędzi i API określa dokumentacja wersji komercyjnej; lista narzędzi OpenSource nie zawiera narzędzi DSL.

| Możliwość | Przynależność |
|---|---|
| Interfejsy rozszerzeń DSL | OpenSource ✅ |
| Parser DSL | Commercial 🔒 |
| Translator DSL | Commercial 🔒 |
| Reguły IR | Commercial 🔒 |
| Logika generowania zasobów | Commercial 🔒 |

## 7. Uwagi o zgodności

- Format ramek protokołu mostu i Schema narzędzi określa ten dokument; o zmianach łamiących zgodność informujemy najpierw w nocie migracyjnej.

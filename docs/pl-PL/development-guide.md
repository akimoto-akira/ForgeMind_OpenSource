# Przewodnik dla deweloperów ForgeMind

Dla deweloperów chcących rozszerzać ForgeMind: jak budować, debugować, dodawać nowe narzędzia MCP, nowe adaptery silnika oraz uruchamiać testy. Dokument powstał na podstawie rzeczywistego kodu z **publicznego wycinka** (`OpenSource\`, `UEProject\`, `tests\`).

## 1. Przegląd projektu

| Projekt | Odpowiedzialność |
|---|---|
| `OpenSource\ForgeMindServer` | Host serwera MCP: 4 wbudowane narzędzia, uruchamia mostek TCP, ładuje pluginy |
| `OpenSource\ForgeMind.OfflineEngineKit` | Plugin: narzędzia engine / project / project_files / switch_version / launch / build / editor |
| `OpenSource\ForgeMind.Assets` | Plugin: narzędzie asset (offline odczyt `.uasset`) |
| `OpenSource\ForgeMind.Knowledge` | Plugin: narzędzie knowledge (wyszukiwanie wiedzy) |
| `OpenSource\ForgeMind.Candela` | Plugin: narzędzie candela (lokalny model tłumaczeniowy Candela, tylko CPU; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | Wspólna biblioteka: tokenizer BPE, magazyn korpusu, format pakietu modelu, wykrywanie cech CPU (używana przez plugin Candela i trener `Tools/Wick`) |
| `OpenSource\ForgeMind.EngineScanner` | Skaner wiersza poleceń: wylicza silniki i pakuje `.spk` |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | Indeks skanowania: abstrakcje, pakowanie, implementacja UE (DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | Format pakowania SPK (wydajny plik pakietu) |
| `tests\ForgeMind.PublicTests` | Publiczne testy jednostkowe (bez zależności od silnika) |
| `tests\ForgeMind.SpkTool` | Odczyt SPK / wyszukiwanie klas i funkcji / arbitraż rozwiązywania nazw / offline DSL→IR dump z wiersza poleceń (odwołuje się do `Commercial\ForgeMind.Dsl`, brak tego projektu komercyjnego w publicznym wycinku, więc nie da się go zbudować samodzielnie) |
| `tests\ForgeMindServerTest` | Testy integracyjne serwera (wymagają edytora UE) |
| `UEProject\ForgeMind_5_0` | Przykładowy projekt UE (5.0–5.8) |

## 2. Budowanie

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Projekty pluginów i bibliotek: patrz contributing.md §3 (nie buduj bezpośrednio całego ForgeMind.sln, zawiera odwołania do projektów komercyjnych)
```

- Punkt wejścia hosta: `OpenSource\ForgeMindServer\Program.cs` (HTTP w trybie ciągłym domyślnie na `127.0.0.1:8765`, przełączenie przez `--stdio`, nadpisanie portu przez `--port` / `FORGEMIND_PORT`).
- Logowanie: `LogManager`; narzędzia zwracają `ToolResult` (sukces / błąd z komunikatem).

## 3. Mechanizm pluginów i dodawanie narzędzi MCP

Host ma wbudowane tylko 4 narzędzia: `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. Pozostałe narzędzia są wstrzykiwane przez **pluginy w katalogu plugins**:

- Katalog pluginów: `<katalog hosta>\plugins\` (nadpisywany zmienną środowiskową `FORGEMIND_PLUGINS_DIR`).
- Układ pakietu pluginu: w `plugins\<nazwa pluginu>\` znajduje się główna DLL + plik `.manifest.json` o tej samej nazwie + zależności; obsługiwane są także luźne DLL w katalogu głównym (ręczny drop-in).
- `PluginLoader` hosta skanuje pluginy → wstrzyknięcie `PluginContext` (tabela narzędzi, rejestr silników, mostek) → `OnLoad` pluginu wywołuje `RegisterTool` i rejestruje narzędzia.
- Integralność pluginów: `PluginIntegrityVerifier` / `PluginSigningKeys` odpowiadają za manifest i weryfikację podpisu; zaufane pluginy mogą rozszerzać usługi przez ServiceOverride (patrz §7).

Dodanie nowego narzędzia MCP:

1. Zaimplementuj kontrakt `ITool` (`OpenSource\ForgeMindServer\Compat\ITool.cs`):
   - `Name` / `DisplayName`: nazwa narzędzia i nazwa wyświetlana;
   - `Description`: opis dla klienta AI;
   - `GetParameterSchema()`: deklaracja parametrów w stylu JSON Schema;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`: zwraca `ToolResult`.
2. Utwórz nowy projekt pluginu (lub dołącz do istniejącego, np. OfflineEngineKit), napisz implementację `IPlugin` i w `OnLoad` wywołaj `RegisterTool`.
3. Umieść w tym samym katalogu plik `.manifest.json` o tej samej nazwie (opis pluginu / deklaracja zależności).
4. Jeśli potrzebne są możliwości po stronie silnika, wyślij komendę przez mostek i zaimplementuj obsługę komendy po stronie adaptera (patrz §5).
5. Napisz przypadki testowe (§6) i zaktualizuj `tools-reference.md`.

## 4. Jak dodać adapter silnika

ForgeMind realizuje logikę specyficzną dla silnika w „adapterach”; nowy silnik podlega temu samemu protokołowi mostka (4-bajtowy prefiks długości + koperta JSON, patrz `api-reference.md`):

1. Zaimplementuj klienta mostka: odczytaj `%USERPROFILE%\.forgemind\bridge.json`, aby wykonać odkrywanie i uwierzytelnienie, następnie połączenie → uzgadnianie (handshake) → pętla wiadomości.
2. Zarejestruj obsługę komend według nazw na białej liście; wszystkie komendy są wykonywane w głównym wątku silnika (w UE: w wątku gry).
3. Zaimplementuj możliwości po stronie silnika (odczyt/zapis assetów, operacje na projekcie itp.) i zmapuj je na zwracane wartości narzędzi serwera.
4. Uzupełnij przypadki testowe i dokumentację dla tego silnika.

Pierwszą obecną implementacją jest adapter UE `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\` (plugin modułu Editor, klient mostka + aplikator IR).

## 5. Komendy mostka po stronie silnika (obecna implementacja UE)

- Plugin `ForgeMindForUE` po stronie adaptera zawiera klienta mostka; obsługa komend działa w wątku gry.
- Operacje na poziomie assetów mogą korzystać z obsługi domeny IR wewnątrz pluginu, co pozwala uniknąć duplikowania logiki edytora.
- Debugowanie: kategoria `LogForgeMindBridge` w logach edytora UE; po utracie połączenia ponawianie z wykładniczym opóźnieniem.

## 6. Uruchamianie testów

### Publiczne testy jednostkowe (bez edytora)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

Pokrywają rundę pakowania SPK, SPK wielu wersji, dostawców danych skanowania itp. (`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### Testy integracyjne serwera (wymagają edytora UE + przykładowego projektu)

```powershell
# Domyślnie: wstępna kompilacja hosta i pluginów ze stagingiem do katalogu plugins, następnie start hosta z pluginami i refleksyjne uruchomienie wszystkich ITestCase
ForgeMindServerTest.exe

# Filtrowanie: według grupy + kolejności
ForgeMindServerTest.exe [group] [order]          # lub --Test [group] [order]
# Pominięcie wstępnej kompilacji
ForgeMindServerTest.exe --NoBuild
```

Mechanizm:

- Wstępna kompilacja: najpierw budowany jest `ForgeMindServer.csproj`, potem wykrywane są projekty pluginów w katalogach `ForgeMind.*` z plikiem `.manifest.json` o tej samej nazwie, każdy jest budowany i stagingowany do `<katalog wejściowy>\plugins\<nazwa pluginu>\`.
- Wykonanie: refleksyjne wykrycie `ITestCase`, sortowanie według `Group` / `Order`, **fail-fast**; „uruchom edytor / zamknij edytor” to także zwykłe przypadki (`Order=0` uruchomienie, `Order=int.MaxValue` zamknięcie), w obrębie grupy współdzielona jest sesja.
- Przypadki wywołują narzędzia bezpośrednio przez `ITool.Execute` (z pominięciem protokołu MCP), a narzędzia komunikują się z UE przez mostek.
- Wyjście: po zakończeniu wypisywany jest raport JSON oraz czytelne podsumowanie (katalog wyjściowy podaje komunikat wyniku).
- Zasoby testowe: ponad 30 plików `Blueprint_*_Tests.cs` w `Task\UE5_0\` (różne dziedziny blueprintów: zmienne / funkcje / zdarzenia / materiały / makra / interfejsy itp.) + `Task\Base\Engine_List_Tests.cs`; `BlueprintTestHelper` opakowuje komendy mostka, dystrybucję tekstu i porównywanie snapshotów IR (zabezpieczenie przed niezamierzoną zmianą).

> Uwaga: przypadki testowe dotyczące „ścieżki tekstowej (DSL)” zależą od komercyjnych możliwości DSL; testy integracyjne publicznego wycinka opierają się głównie na ścieżce komend mostka, a rozstrzygające są rzeczywiste przypadki w `Task\` w wycinku.

## 7. Autoryzacja i możliwości komercyjne (zarys)

- Domyślnie `OpenAuthorizationService` (`ForgeMindServer\Authorization\Open\`): stały zestaw możliwości społecznościowych, nie analizuje żadnego pliku license.
- Autoryzacja komercyjna zastępuje implementację `IAuthorizationService` przez ServiceOverride w manifeście pluginu (`ApplyServiceOverride` hosta). Publiczny wycinek nie zawiera tego komercyjnego pluginu, zachowany jest jedynie mechanizm podmiany (host nie zna pojęcia „komercyjny”, podmienia wyłącznie według typu abstrakcyjnego).

## 8. Standardy kodowania

- Komentarz nagłówkowy zawiera identyfikator licencji SPDX i notę o prawach autorskich (Apache-2.0).
- Nie odwołuj się do modułów komercyjnych; nowe pluginy muszą przestrzegać granic wycinka opisanych w `contributing.md`.

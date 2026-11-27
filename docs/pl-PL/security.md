# Bezpieczeństwo ForgeMind

Ten dokument opisuje projekt bezpieczeństwa oraz zalecenia dotyczące użytkowania publicznego wycinka.

## 1. Granice komunikacji lokalnej

- **Tryb HTTP nasłuchuje wyłącznie na interfejsie pętli zwrotnej**: `McpHttpServer` rejestruje na stałe `http://127.0.0.1:{port}/` (domyślnie `8765`, można nadpisać przez `--port` / `FORGEMIND_PORT`), a endpointy to tylko `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp` (SSE), `POST /messages`. **Ten kanał nie ma żadnej weryfikacji tokenu ani klucza API**, a jego granica opiera się wyłącznie na zasadzie „bindowanie tylko do pętli zwrotnej”; wystawienie go na zewnątrz przez reverse proxy lub przekierowanie portu jest równoznaczne z upublicznieniem kontroli nad lokalnym silnikiem.
- **Most to lokalny TCP**: host `ForgeMindServerBridgeServer` binduje wyłącznie `127.0.0.1`, port jest przydzielany dynamicznie przez system (nie jest stały), a informacje odkrywania są zapisywane do `%USERPROFILE%\.forgemind\bridge.json`, skąd odczytuje je adapter silnika i wykonuje uzgadnianie.
- **Poświadczenia dostępu do mostu**: pole `token` w `bridge.json` służy do uzgadniania pierwszej ramki, a `reserve2` to zaszyfrowany zbiór 20 tokenów żądań (przekazywany w polu `rt`; jeśli nie ma go w puli, żądanie jest odrzucane); `reserve1`/`reserve2` są szyfrowane algorytmem AES-128-CBC/PKCS7, klucz jest wyprowadzany z pierwszych 16 bajtów SHA-256 kodu maszyny i **zapisywany jawnym tekstem w polu `reserve3` w tym samym pliku** — dlatego tego pliku nie można traktować jako poufnego, a jego usunięcie nie resetuje żadnego stanu (na tej samej maszynie można ponownie wyprowadzić klucz i odszyfrować czas pierwszego uruchomienia zapisany w `reserve1`).
- **Most jest zajmowany wyłącznie przez jednego hosta**: przed uruchomieniem mostu host sprawdza `pid` w `bridge.json`; jeśli istnieje już żywy host, tylko loguje ostrzeżenie i pomija uruchomienie mostu (`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`), aby dwa hosty nie walczyły o to samo połączenie adaptera.
- **Limity ramek i sesji**: limit ramki mostu `MaxFrameBytes` = 16MB, przekroczenie jest natychmiast odrzucane; sesja bez aktywności przez 90 s jest porzucana (`[Bridge] Dropping silent session`). Zawartość ramki **nie jest szyfrowana**, stosowany jest jedynie prefiks długości + JSON.
- Nie wystawiaj portu serwera do publicznej sieci; jeśli potrzebne jest użycie zdalne, umieść go w zaufanej sieci i przekazuj przez bezpieczny kanał (np. tunel SSH).

## 2. Integralność wtyczek

- Host `PluginLoader` przy ładowaniu każdej biblioteki DLL wywołuje `PluginIntegrityVerifier.Verify(manifest, dllBytes)`, a wynik ma cztery stany:

| Stan | Warunek wystąpienia | Zachowanie hosta |
|---|---|---|
| `Trusted` | manifest istnieje, `PayloadHash` jest zgodny z SHA-256 biblioteki DLL, a `Signature` została zweryfikowana przez któryś z zaufanych kluczy publicznych | Ładuje, log `integrity verified (Trusted)` |
| `Development` | brak manifestu lub manifest nie deklaruje `Signature` | Ładuje (otwarte zaufanie, tylko log) |
| `IntegrityMismatch` | `PayloadHash` nie odpowiada rzeczywistej zawartości biblioteki DLL | **Odmowa ładowania**: `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | `Signature` jest zadeklarowana, ale żaden zaufany klucz publiczny jej nie weryfikuje | **Odmowa ładowania**: `signature could not be verified by any trusted public key` |

- Zaufane klucze publiczne pochodzą z pliku `plugin-signing-trusted.keys` obok pliku wykonywalnego hosta (jeden klucz publiczny Base64 DER RSA na linię, komentarze `#` i puste linie są ignorowane); plik ten nie trafia do repozytorium i jest dostarczany przez oficjalny proces dystrybucji. **Gdy plik jest nieobecny lub pusty, lista jest pusta, wszystkie wtyczki trafiają do gałęzi `Development`, a weryfikacja podpisów jest faktycznie pomijana** — jest to normalna sytuacja we wdrożeniach społecznościowych i samodzielnie kompilowanych, ale oznacza, że „weryfikacja podpisu przeszła” nie może być domyślnym założeniem.
- Dane podpisu nie obejmują wyłącznie skrótu: `BuildSignPayload` składa pola tożsamości manifestu (ModuleId / PublisherId / Version / Capabilities / zakres zgodności) oraz `PayloadHash` w ciąg kanoniczny i dopiero taki ciąg podpisuje, więc tych pól nie można zmienić pojedynczo (algorytm to RSA PKCS#1 v1.5 + SHA-256).
- Formy wdrożenia wtyczek: ładowane są zarówno luźne biblioteki DLL w katalogu głównym `plugins\` (wklejone ręcznie), jak i pakiety w podkatalogach `plugins\<nazwa pakietu>\` (główna biblioteka DLL + plik `.manifest.json` o tej samej nazwie + zależności, generowane przez staging hosta testowego); `PluginLoader` skanuje jednorazowo tylko najwyższy poziom jednego katalogu, a `EnsurePluginsLoaded()` przechodzi przez katalogi pakietów. `FORGEMIND_PLUGINS_DIR` może nadpisać katalog główny. Błąd parsowania manifestu, błąd ładowania typów czy brak zależności powodują jedynie pominięcie danego pakietu (log z prefiksem `[Plugins]`) i nie przerywają działania hosta.
- Narzędzia wstrzykiwane przez wtyczki działają **w tym samym procesie co host**, więc kod wtyczki ma uprawnienia równoważne kodowi hosta; instaluj wyłącznie wtyczki z zaufanych źródeł (zbudowane z publicznego wycinka lub oficjalnie wydane).

## 3. Model licencjonowania

**Mechanizmy bezpieczeństwa możliwe do ujawnienia**:
- `IAuthorizationService`: abstrakcja punktu wejścia licencjonowania hosta, domyślną implementacją jest `OpenAuthorizationService` (funkcja społecznościowa, **zwraca zezwolenie bezpośrednio dla dowolnej capability**, nie parsuje żadnych plików license i nie generuje licencji próbnej). Punkt wejścia jest udostępniony jako `ForgeMindServerHost.Authorization` i jest jedynym miejscem, w którym host rozstrzyga, czy dana capability jest dozwolona.
- Zaufane ServiceOverride: wtyczka może w `serviceOverrides` manifestu zastąpić usługi hosta według typu abstrakcyjnego; sam host nie zna pojęcia „komercyjny” i zastępuje wyłącznie po typie; `PluginLoader` po zastosowaniu wycofuje już aktywne zastąpienia, jeśli `OnLoad` się nie powiedzie.
- **Zastąpienie usług wrażliwych na bezpieczeństwo wymaga dwóch warunków jednocześnie**: zastąpienie `IAuthorizationService` wymaga ① aby `ModuleId` manifestu znajdował się w `SecurityOverrideAllowlist` (obecnie tylko `ForgeMind.Authorization.Commercial`) oraz ② aby stan integralności był `Trusted` (podpis zweryfikowany zaufanym kluczem publicznym). Niesygnowana wtyczka, która fałszuje jedynie ModuleId, zostanie odrzucona (log `ServiceOverride denied`).
- Weryfikacja tożsamości wtyczek i walidacja manifestu: patrz §2 (`PluginIntegrityVerifier` / `PluginSigningKeys`).
- Uwierzytelnianie połączenia z mostem: adapter wykonuje lokalne odkrywanie przez `bridge.json` oraz uzgadnianie pierwszej ramki za pomocą `token`, a kolejne żądania zawierają token żądania `rt` (patrz §1).

**Licencjonowanie komercyjne**: Core udostępnia abstrakcję `IAuthorizationService` oraz mechanizm rozszerzania przez zaufane ServiceOverride. Implementacja licencji komercyjnej należy do wtyczki zamkniętej; szczegółowy protokół licencji, wystawianie, weryfikacja i logika powiązania nie wchodzą w skład publicznego wycinka.

## 4. Uprawnienia narzędzi

- **W wycinku open source nie ma bramki uprawnień na poziomie narzędzi**: `ServerPermissionChecker.RequirePermission` w każdej wtyczce zwraca zawsze `null` (czyli „nie blokuj”), a o dopuszczeniu narzędzia decyduje faktycznie implementacja samego `ITool` — czy waliduje parametry, czy ogranicza ścieżki, czy wymaga połączenia z silnikiem.
- End-to-end izolację zapewniają tylko trzy środki: bindowanie do pętli zwrotnej (§1), integralność wtyczek (§2) oraz `IAuthorizationService` (§3, w open source domyślnie przepuszcza). Dlatego **proces, który może wysłać żądanie do klienta MCP, faktycznie może sterować lokalnym silnikiem**.
- Wyjątki narzędzi są przechwytywane na warstwie MCP: endpoint HTTP zwraca jednolicie `500 Internal server error` (czysty tekst, bez stosu), a szczegóły trafiają do logów (prefiksy `[MCP]` / `[Bridge]` / `[Plugins]`); błędy samego narzędzia są zwracane jako ustrukturyzowany błąd przez `ToolResult`.

## 5. Zalecenia dotyczące użytkowania

- Udostępniaj port MCP wyłącznie zaufanym klientom: kanał HTTP nie ma uwierzytelniania, a klient posiada możliwość sterowania silnikiem, co odpowiada lokalnym uprawnieniom administracyjnym.
- `bridge.json` zawiera `token`, zbiór tokenów żądań oraz **jawny klucz AES** (`reserve3`), więc należy go traktować jak poświadczenie lokalne: nie udostępniaj go niezaufanym procesom na maszynie współdzielonej i nie kopiuj go na inne maszyny (klucz jest wyprowadzany z kodu maszyny, po zmianie maszyny przestaje działać).
- Gdy wielu użytkowników współdzieli tę samą maszynę Windows, zwróć uwagę na uprawnienia dostępu do `%USERPROFILE%\.forgemind\` i pamiętaj, że każdy proces może odczytać znajdujące się tam pliki odkrywania.
- W oficjalnej dystrybucji dostarczaj zaufane klucze publiczne przez `plugin-signing-trusted.keys`, w przeciwnym razie weryfikacja podpisów jest praktycznie wyłączona; w środowisku samodzielnej kompilacji umieszczaj wyłącznie wtyczki, które sam sprawdziłeś.
- Utrzymuj aktualność wtyczek, hosta i projektu przykładowego, aby na bieżąco otrzymywać poprawki bezpieczeństwa.
- Jeśli wykryjesz problem bezpieczeństwa, zgłoś go kanałem wydawcy i unikaj publicznego ujawniania szczegółów niezałatanych luk.

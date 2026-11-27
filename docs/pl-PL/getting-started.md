# Szybki start ForgeMind

ForgeMind to **platforma sterowania silnikiem gry z interfejsem MCP**: poprzez protokół MCP udostępnia klientom AI zarządzanie projektami Unreal Engine, odczyt zasobów oraz operacje uruchamiania/budowania/edytora; obecna implementacja to UE, a platformę można rozszerzać. Wersja OpenSource obejmuje zestaw narzędzi silnika i możliwości mostu; wersja komercyjna dodaje m.in. generowanie zasobów DSL (patrz §5).

Wszystkie kroki tego przewodnika można wykonać w oparciu o **wycinek open source** (`OpenSource\` + `UEProject\` + `tests\`).

## 1. Wymagania środowiska

- .NET SDK (budowanie hosta i wtyczek).
- Unreal Engine 5.0–5.8 (z edytorem), projekt przykładowy to `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- Klient obsługujący MCP (Claude Desktop / Cursor / klient własny — dowolny).

## 2. Budowanie serwera i wtyczek

```powershell
# Host
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Wtyczki (po zbudowaniu umieść DLL + plik .manifest.json o tej samej nazwie w katalogu plugins hosta)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> Nie buduj bezpośrednio całego `ForgeMind.sln` (zawiera odwołania do projektów komercyjnych, a katalogi komercyjne nie są publikowane wraz z wycinkiem). Wtyczki mogą też być dostarczone jako gotowe artefakty od wydawcy.
>
> `ForgeMind.Candela.Core` to wspólna biblioteka klas (tokenizator BPE, magazyn korpusu, format pakietu modelu, wykrywanie funkcji CPU), do której odwołują się wtyczka `ForgeMind.Candela` i trener `Tools/Wick` — **nie wymaga osobnego wdrożenia**. Narzędzie `candela` czyta wyłącznie katalog pakietu modelu wdrożony obok wtyczki (`Candela/`, `Models/Candela/` lub wskazany zmienną środowiskową `CANDELA_MODEL_DIR` / parametrem `packageDir`) i **nie pobiera modeli z sieci**; gdy pakiet modelu nie jest wdrożony, narzędzie zwraca błąd i opisuje przeszukane lokalizacje.

## 3. Uruchomienie

1. **Uruchom serwer** (domyślnie stały tryb HTTP, port 8765):

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # lub uruchom artefakt kompilacji ForgeMindServer.exe; można użyć --port N / --stdio / FORGEMIND_PORT
   ```

2. **Otwórz edytor UE i projekt przykładowy**: uruchom `ForgeMind_5_0.uproject` w UE; wtyczka `ForgeMindForUE` w edytorze automatycznie uruchomi klienta mostu i połączy się z hostem.

3. **Skonfiguruj klienta**: dodaj serwer w kliencie MCP:

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   Po połączeniu zobaczysz listę narzędzi (4 wbudowane w hoście + 10 wstrzykiwanych przez wtyczki, razem 14; liczba wtyczek zależy od tego, co faktycznie wdrożono w katalogu `plugins\`).

## 4. Pierwsze użycie

- Użyj narzędzia `engine`, aby sprawdzić informacje o bieżącym silniku;
- Użyj `project` / `project_files`, aby przeglądać projekt przykładowy i pliki;
- Użyj `launch`, aby uruchomić edytor, oraz `editor` do operacji w edytorze;
- Użyj `asset`, aby odczytać strukturę zasobów projektu;
- Użyj `knowledge`, aby przeszukiwać wiedzę o projekcie.

> Zadania długie (launch/build itp.) wykonują się asynchronicznie; wynik sprawdzisz przez `get_task_result`, zadania w toku przez `list_executing_tasks`, a porządki przez `cleanup_tasks`.

## 5. Wersja komercyjna (DSL)

Moduł Commercial należy do odrębnej publikacji komercyjnej i nie wchodzi w skład repozytorium OpenSource. Wersja komercyjna oferuje **generowanie zasobów DSL**: opisywanie blueprintów, materiałów i innych treści w tekście czytelnym dla człowieka oraz konwersję do zasobów silnika; konkretne narzędzia DSL, możliwości konwersji tekstu i szczegóły składni określa dokumentacja wersji komercyjnej. Funkcje licencji komercyjnej również należą do Commercial. OpenSource nie zawiera narzędzi DSL.

## 6. Następne kroki

- Architektura i mechanizmy: `architecture.md`
- Lista narzędzi i parametry: `tools-reference.md`
- Rozwój i współtworzenie: `development-guide.md` / `contributing.md`
- Częste pytania: `troubleshooting.md`

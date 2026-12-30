# Vývojářský průvodce ForgeMind

Pro vývojáře, kteří chtějí rozšiřovat ForgeMind: jak sestavit, ladit, přidávat nové nástroje MCP, přidávat adaptéry enginů a spouštět testy. Dokument vychází z reálného kódu ve **veřejném výřezu** (`OpenSource\`, `UEProject\`, `tests\`).

## 1. Přehled projektu

| Projekt | Odpovědnost |
|---|---|
| `OpenSource\ForgeMindServer` | Host MCP serveru: 4 vestavěné nástroje, spuštění TCP bridge, načítání pluginů |
| `OpenSource\ForgeMind.OfflineEngineKit` | Plugin: nástroje engine / project / project_files / switch_version / launch / build / editor |
| `OpenSource\ForgeMind.Assets` | Plugin: nástroj asset (offline čtení `.uasset`) |
| `OpenSource\ForgeMind.Knowledge` | Plugin: nástroj knowledge (vyhledávání ve znalostech) |
| `OpenSource\ForgeMind.Candela` | Plugin: nástroj candela (lokální překladový model Candela, pouze CPU; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | Sdílená knihovna: BPE tokenizér, úložiště korpusu, formát balíčku modelu, detekce vlastností CPU (používá plugin Candela a trenér `Tools/Wick`) |
| `OpenSource\ForgeMind.EngineScanner` | Skener příkazového řádku: enumeruje enginy a balí `.spk` |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | Index skenování: abstrakce, balení, implementace pro UE (DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | Formát balíčku SPK (vysoce výkonný soubor balíčku) |
| `tests\ForgeMind.PublicTests` | Veřejné unit testy (bez závislosti na enginu) |
| `tests\ForgeMind.SpkTool` | Čtení SPK / dotazy na třídy a funkce / arbitráž při řešení názvů / offline CLI pro DSL→IR dump (odkazuje na `Commercial\ForgeMind.Dsl`; tento komerční projekt ve veřejném výřezu chybí, nelze jej sestavit samostatně) |
| `tests\ForgeMindServerTest` | Integrační testy serveru (vyžadují editor UE) |
| `UEProject\ForgeMind_5_0` | Ukázkový projekt UE (5.0–5.9) |

## 2. Sestavení

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Pluginy a knihovní projekty: viz contributing.md §3 (nesestavujte přímo celý ForgeMind.sln, obsahuje odkazy na komerční projekty)
```

- Vstupní bod hostitele: `OpenSource\ForgeMindServer\Program.cs` (výchozí HTTP na `127.0.0.1:8765`, přepínač `--stdio`, port lze přepsat pomocí `--port` / `FORGEMIND_PORT`).
- Logování: `LogManager`; nástroje vracejí `ToolResult` (úspěch / selhání včetně zprávy).

## 3. Mechanismus pluginů a přidání nástroje MCP

Hostitel má vestavěné pouze 4 nástroje: `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. Ostatní nástroje injektují **pluginy v adresáři plugins**:

- Adresář pluginů: `<adresář hostitele>\plugins\` (lze přepsat proměnnou prostředí `FORGEMIND_PLUGINS_DIR`).
- Rozvržení balíčku pluginu: v `plugins\<název pluginu>\` je hlavní DLL + `.manifest.json` stejného názvu + závislosti; podporovány jsou i volně ložené DLL v kořenovém adresáři (ruční drop-in).
- `PluginLoader` hostitele proskenuje pluginy → injektuje `PluginContext` (tabulka nástrojů, registr enginů, bridge) → plugin v `OnLoad` volá `RegisterTool` a registruje nástroje.
- Integrita pluginů: `PluginIntegrityVerifier` / `PluginSigningKeys` zajišťují ověření manifestu a podpisu pluginů; důvěryhodné pluginy mohou rozšířit služby přes ServiceOverride (viz §7).

Přidání nového nástroje MCP:

1. Implementujte kontrakt `ITool` (`OpenSource\ForgeMindServer\Compat\ITool.cs`):
   - `Name` / `DisplayName`: název nástroje a zobrazovaný název;
   - `Description`: popis pro AI klienty;
   - `GetParameterSchema()`: deklarace parametrů ve stylu JSON Schema;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`: vrací `ToolResult`.
2. Vytvořte nový projekt pluginu (nebo přidejte do existujícího pluginu, např. OfflineEngineKit), napište implementaci `IPlugin` a v `OnLoad` zavolejte `RegisterTool`.
3. Do stejného adresáře umístěte `.manifest.json` stejného názvu (popis pluginu / deklarace závislostí).
4. Pokud potřebujete možnosti na straně enginu, pošlete je přes příkaz bridge a v adaptéru implementujte obsluhu příkazů (viz §5).
5. Napište testovací případy (§6) a aktualizujte `tools-reference.md`.

## 4. Jak přidat adaptér enginu

ForgeMind přebírá logiku specifickou pro jednotlivé enginy pomocí „adaptérů“; nový engine se řídí stejným protokolem bridge (4bajtový délkový prefix + JSON obálka, viz `api-reference.md`):

1. Implementujte klienta bridge: načtěte `%USERPROFILE%\.forgemind\bridge.json` pro dokončení objevování a autentizace, připojení → handshake → smyčka zpráv.
2. Zaregistrujte obsluhy whitelistu podle názvů příkazů; všechny příkazy se vykonávají v hlavním vlákně enginu (u UE v herním vlákně).
3. Implementujte možnosti na straně enginu (čtení a zápis assetů, operace s projektem atd.) a namapujte je na návratové hodnoty nástrojů serveru.
4. Doplňte testovací případy a dokumentaci pro daný engine.

Současnou první implementací je adaptér pro UE `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\` (plugin modulu Editor, klient bridge + aplikátor IR).

## 5. Příkazy bridge na straně enginu (současná implementace pro UE)

- Plugin `ForgeMindForUE` na straně adaptéru obsahuje klienta bridge; obsluha příkazů se vykonává v herním vlákně.
- Operace na úrovni assetů mohou znovu použít obsluhu IR domény uvnitř pluginu, aby se logika editoru neimplementovala dvakrát.
- Ladění: kategorie `LogForgeMindBridge` v logu editoru UE; při odpojení se reconnectuje s exponenciálním backoffem.

## 6. Spouštění testů

### Veřejné unit testy (bez editoru)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

Pokrývají round-trip balení SPK, víceverzové SPK, poskytovatele dat skenování atd. (`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### Integrační testy serveru (vyžadují editor UE + ukázkový projekt)

```powershell
# Výchozí: předběžné sestavení hostitele a pluginů a staging do adresáře plugins, poté spuštění hostitele s načtením pluginů a reflexní spuštění všech ITestCase
ForgeMindServerTest.exe

# Filtrování: podle skupiny + pořadí
ForgeMindServerTest.exe [group] [order]          # nebo --Test [group] [order]
# Přeskočení předběžného sestavení
ForgeMindServerTest.exe --NoBuild
```

Mechanismus:

- Předběžné sestavení: nejprve se sestaví `ForgeMindServer.csproj`, poté se v adresářích `ForgeMind.*` najdou projekty pluginů s `.manifest.json` stejného názvu, každý se sestaví a provede se staging do `<adresář vstupního bodu>\plugins\<název pluginu>\`.
- Spuštění: reflexně se najdou `ITestCase`, seřadí se podle `Group` / `Order`, **fail-fast**; „spuštění editoru / zavření editoru“ jsou také běžné případy (`Order=0` spuštění, `Order=int.MaxValue` zavření), stejná skupina sdílí relaci.
- Testovací případy volají nástroje přímo přes `ITool.Execute` (mimo protokol MCP), nástroje uvnitř komunikují s UE přes bridge.
- Výstup: po dokončení se vypíše JSON report a čitelný summary (výstupní adresář viz upozornění ve výsledku spuštění).
- Testovací assety: v `Task\UE5_0\` je 30+ souborů `Blueprint_*_Tests.cs` (oblasti Blueprintů: proměnné / funkce / události / materiály / makra / rozhraní atd.) + `Task\Base\Engine_List_Tests.cs`; `BlueprintTestHelper` zapouzdřuje příkazy bridge, distribuci textu a porovnání IR snapshotů (ochrana proti nechtěným změnám).

> Poznámka: případy, které se týkají „textové cesty (DSL)“, závisí na komerční DSL schopnosti; integrační testy veřejného výřezu jsou založeny hlavně na cestě příkazů bridge, konkrétně platí skutečné případy v `Task\` uvnitř výřezu.

## 7. Autorizace a komerční možnosti (přehled)

- Výchozí `OpenAuthorizationService` (`ForgeMindServer\Authorization\Open\`): pevné komunitní možnosti, neparsuje žádný license soubor.
- Komerční autorizace nahrazuje implementaci `IAuthorizationService` pomocí ServiceOverride v Manifestu pluginu (`ApplyServiceOverride` hostitele). Veřejný výřez tento komerční plugin neobsahuje, zůstává pouze mechanismus nahrazení (hostitel nezná pojem „komerční“, nahrazuje pouze podle abstraktního typu).

## 8. Zásady kódování

- Hlavičkové komentáře obsahují identifikátor licence SPDX a copyright (Apache-2.0).
- Neodkazovat na komerční moduly; nové pluginy dodržují hranice výřezu z `contributing.md`.

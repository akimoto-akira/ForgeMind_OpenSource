# Referenční příručka nástrojů ForgeMind

Všechny nástroje se dělí na „vestavěné v hostiteli“ a „vkládané pluginy“. Aktuální vydaný open source výsek obsahuje **14 nástrojů MCP**: 4 vestavěné v hostiteli + 10 vkládaných pluginy (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1); komerční pluginy mohou nad rámec toho nabízet další nástroje (například generování DSL assetů, viz §3, není v open source seznamu).

## 1. Nástroje vestavěné v hostiteli

Hostitel (`OpenSource\ForgeMindServer`) obsahuje následující nástroje a nepotřebuje pluginy:

| Nástroj | Popis |
|---|---|
| `settings` | Čtení a zápis nastavení serveru (`McpSettingsManager`, změny se ukládají okamžitě) |
| `get_task_result` | Dotaz na výsledek dlouhých úloh (launch / build apod.) |
| `list_executing_tasks` | Výpis aktuálně probíhajících dlouhých úloh |
| `cleanup_tasks` | Vyčištění záznamů ukončených úloh |

## 2. Nástroje vkládané pluginy

Pluginy je vkládají při `OnLoad` pomocí `PluginContext.RegisterTool`; klient je uvidí po připojení. Adresář pluginů je ve výchozím nastavení `plugins\` v adresáři sestavení hostitele (lze přepsat proměnnou prostředí `FORGEMIND_PLUGINS_DIR`, viz `ForgeMindServerHost.cs`). Každý balíček pluginu = hlavní DLL + stejnojmenný `.manifest.json` (+ závislosti); před načtením probíhá ověření SHA-256 a podpisu (`PluginIntegrityVerifier` / `PluginSigningKeys`) a kontrola autorizace; u stejnojmenného nástroje je později registrovaný ignorován (`PluginContext.cs`).

### ForgeMind.OfflineEngineKit (7)

| Nástroj | Popis |
|---|---|
| `engine` | Detekce instalace enginu na místním počítači a rozlišení vazby „projekt → engine“. `action`: `list` (výpis umístění instalace, verze a identifikátoru nainstalovaných enginů), `is_installed` (zda engine na místním počítači existuje), `match` (rozlišení `EngineAssociation` z `.uproject` na odpovídající nainstalovaný engine) |
| `project` | Detekce a validace projektu. `action`: `check` (zda jde o platný projekt cílového enginu a lokalizace `.uproject`), `analyze` (analýza struktury projektu: typ, moduly, pluginy, doprovodné pluginy, stav kódu/assetů), `validate` (kontrola integrity s hodnocením 0–100 a chybějícími položkami) |
| `project_files` | **Znovu vygeneruje** řešení IDE a soubory projektu (pomocí skriptů enginu), trvá desítky sekund až minuty |
| `switch_version` | Otevře oficiální dialog pro přepnutí verze Unreal, přepne verzi enginu projektu a porovná `EngineAssociation` před a po přepnutí a ohlásí změny |
| `launch` | Spuštění projektu. `configuration`: `development` / `debug` / `shipping`; `mode`: `editor` / `game`. `shipping` nepodporuje režim editor; režim game vyžaduje existující odpovídající spustitelný soubor v `Binaries\Win64` (při chybějícím souboru upozorní, že je nejprve nutné sestavit/zabalit); před spuštěním zkontroluje, zda projekt již není otevřen v editoru, a opakované otevření odmítne; verze enginu se rozlišuje podle `EngineAssociation` |
| `build` | Kompilace projektu pomocí `Build.bat` enginu (pro `target` = `editor` se používá přípona „název projektu + Editor“, nebo `game`; výchozí `editor`) |
| `editor` | Přes doprovodný plugin komunikuje s běžícím editorem; akce nezávislé na online editoru: `status` (zda je editor online), `list` (připojené editory a jejich podporované akce) |

Parametry výše uvedených nástrojů jsou v polích jako `path` / `action`; schéma najdete v `GetParameterSchema()` jednotlivých nástrojů (`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). Rizikové akce podléhají oprávněním `ServerPermissionChecker`.
### ForgeMind.Assets (1)

| Nástroj | Popis |
|---|---|
| `asset` | Offline čtení struktury `.uasset` (názvy, objekty, vlastnosti, grafy blueprintů, s možností dotazů podle grafu/vlastnosti) |

Implementace je založena na `UAsset\UAssetSerializer` / `BlueprintGraphReader` apod. (`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge (1)

| Nástroj | Popis |
|---|---|
| `knowledge` | Vyhledávání znalostí: dotazy na znalostní položky projektu / enginu (zdroje: zdroj složek `FolderKnowledgeSource`, zdroj indexových balíčků SPK `IndexPackSource`) |

Implementace viz `OpenSource\ForgeMind.Knowledge\Knowledge\`.

### ForgeMind.Candela (1)

| Nástroj | Popis |
|---|---|
| `candela` | Vstupní bod lokálního překladového modelu Candela (pouze CPU): `inspect` hlásí nasazené balíčky modelů, velikost tokenizéru a zvolené jádro CPU; `tokenize` kóduje text tokenizérem balíčku modelu a ověřuje shodu při zpětném převodu (vyžaduje `text`); `translate` překládá `text` z `sourceLang` do `targetLang` (vyžaduje nasazené generační jádro) |

Parametry: `action` (povinné, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir` (nepovinné, přepíše adresář balíčku modelu). Nástroj čte pouze adresář balíčků modelu nasazený vedle pluginu a **nestahuje modely ze sítě**. Implementace viz `OpenSource\ForgeMind.Candela\CandelaTool.cs`; manifest pluginu `ForgeMind.Candela.manifest.json` deklaruje `capabilities: ["translate"]`, verze `0.1.0`.

## 3. Nástroje komerční verze (přehled)

Komerční verze může doplnit generování DSL assetů a související dotazovací nástroje, které vkládá komerční plugin; konkrétní názvy nástrojů, API a schopnosti DSL najdete v dokumentaci komerční verze. OpenSource nástroje DSL neobsahuje.
## 4. Konvence volání nástrojů

- Pokud synchronní čekání na volání nástroje překročí `commandTimeoutMs` (výchozí 30000 ms), hostitel automaticky povýší úlohu na dlouhou a vrátí ID úlohy; výsledek získáte pomocí `get_task_result` podle ID, probíhající úlohy zobrazíte pomocí `list_executing_tasks` a záznamy vyčistíte pomocí `cleanup_tasks` (`Mcp\McpRequestHandler.cs`, `LongTaskManager.cs`).
- Selhání nástroje vrací chybovou zprávu `ToolResult` (lze ji přímo zobrazit klientovi).
- Popis nástrojů a schéma parametrů odpovídají obsahu viditelnému v MCP `tools/list` a jsou udržovány v souladu se zdrojovým kódem.

# Referenční příručka API ForgeMind

Tento dokument popisuje veřejnou část rozhraní ForgeMind: připojení přes protokol MCP, protokol můstku, kontrakt nástrojů a mechanismus dlouhých úloh. Komerční schopnosti (DSL) jsou shrnuty pouze v §6.

## 1. Připojení MCP

- **HTTP režim** (výchozí): `http://127.0.0.1:8765/mcp`, Streamable HTTP (požadavek `POST /mcp`, uzavření relace `DELETE /mcp`), se zachováním kompatibilní cesty staršího HTTP+SSE (`GET /sse`, `GET /mcp` jako záložní SSE). Proces hostitele běží trvale, jedno připojení může obsloužit více klientských relací.
- **stdio režim**: `ForgeMindServer.exe --stdio`, JSON-RPC 2.0 oddělené novými řádky, spawn-per-client (`Mcp\McpStdioServer.cs`).
- Priorita portu: `--port N` > proměnná prostředí `FORGEMIND_PORT` > výchozí `8765` (`Program.cs`). Naslouchající adresa je pevně `127.0.0.1`.
- Verze protokolu: `2025-06-18` (pokud klient předá `protocolVersion`, vrací se hodnota klienta, jinak se použije tato konstanta).

Implementované metody JSON-RPC (`Mcp\McpRequestHandler.cs`):

| Metoda | Chování |
|---|---|
| `initialize` | Vrací `protocolVersion`, `capabilities.tools.listChanged=false`, `serverInfo` (název `ForgeMindServer`, verze z verze sestavení) |
| `ping` | Vrací prázdný výsledek |
| `tools/list` | Postupně vrací `name` / `description` / `inputSchema`, kde `inputSchema` poskytuje `ITool.GetParameterSchema()` |
| `tools/call` | Vyhledá nástroj podle `params.name` a provede jej |

- **Oznámení (notification)** bez `id` se pouze provedou a nevrací výsledek; neznámá metoda s `id` vrací `-32601 Method not found`; výjimka při provádění nástroje vrací `-32603 Internal error`.
## 2. Kontrakt nástrojů

Nástroje na straně serveru implementují jednotné rozhraní (`OpenSource\ForgeMindServer\Compat\ITool.cs`):

- `Name`: jedinečný název nástroje (slouží jako název funkce v požadavku AI);
- `Description`: text vysvětlení určený AI klientům;
- `GetDisplayName()`: vrací lokalizovaný zobrazovaný název podle jazyka;
- `GetParameterSchema()`: deklarace parametrů, vrací `Dictionary<string, object>`, nejvyšší úroveň musí být `"type": "object"`;
- `Execute(Guid callerId, Dictionary<string, object> parameters)`: synchronní provedení vracející `ToolResult` (úspěšný výsledek nebo chybová zpráva, viz `Compat\ToolResult.cs`).

Průběh volání: klient `tools/call` → hostitel vyhledá `ITool` → validace parametrů → `Execute` → návrat výsledku. Hostitel při `tools/call` neprovádí asynchronní úpravy, ale podle prahu časového limitu povýší pomalá volání na dlouhé úlohy (viz §4). Nástroje, které využívají schopnosti na straně enginu, odesílají příkazy interně přes TCP můstek.

## 3. Protokol můstku (hostitel ↔ adaptér enginu)

- Přenos: lokální TCP (naslouchá na `127.0.0.1`, port přiděluje systém dynamicky); formát rámce = 4bajtový délkový prefix + obálka JSON (`BridgeMessage`, viz `Bridge\BridgeMessage.cs` / `FrameCodec.cs`).
- Nalezení a autentizace: hostitel zapisuje `port` / `token` / `reserve1` / `reserve2` / `reserve3` (AES klíč) / `pid` / `hostVersion` do `%USERPROFILE%\.forgemind\bridge.json`; doprovodný plugin na straně enginu (`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`) tento soubor načte, připojí se → handshake → smyčka zpráv. Při zastavení služby se tento soubor pro nalezení smaže.
- Sémantika příkazů: požadavek obsahuje název příkazu a parametry; server směruje podle příkazu do implementace adaptéru; odpověď obsahuje stavový kód, zprávu a data. Příkazy na straně enginu se provádějí v hlavním vlákně enginu (herní vlákno UE).
- Životní cyklus: hostitel začne naslouchat na můstku ihned po spuštění; doprovodný plugin po přerušení spojení opakuje připojení s exponenciálním zpožděním (od 1 s, zdvojnásobení, maximum 60 s); relace je svázána s cestou projektu (`GetSessionByProject`), takže proces editoru lze lokalizovat podle projektu.
## 4. Mechanismus dlouhých úloh

- Synchronní volání čeká na výsledek v rámci `CommandTimeoutMs` správce `McpSettingsManager` (výchozí 30000 ms; dávkové aplikace DSL používají delší práh); **při překročení limitu se automaticky povýší na dlouhou úlohu**: AI okamžitě obdrží `taskId`, hostitel na pozadí dále čeká a zaznamenává stav výsledku.
- Související vestavěné nástroje:
  - `get_task_result`: dotaz na výsledek úlohy podle `taskId`;
  - `list_executing_tasks`: výpis probíhajících úloh;
  - `cleanup_tasks`: vyčištění záznamů ukončených úloh.
- Záznamy dlouhých úloh spravuje `LongTaskManager` (`LongTaskManager.cs` / `LongTaskTools.cs`) a zahrnují limit souběžnosti, svázání PID enginu podle projektu, označení selhání apod.
- AI předává pouze cestu projektu, nikoli PID; hostitel dohledá PID editoru zpětně přes relaci můstku.

## 5. Vestavěné nástroje (součást hostitele, bez pluginu)

| Nástroj | Popis |
|---|---|
| `settings` | Čtení a zápis nastavení serveru (`McpSettingsManager`, změny se ukládají okamžitě) |
| `get_task_result` | Dotaz na výsledek dlouhé úlohy |
| `list_executing_tasks` | Zobrazení probíhajících úloh |
| `cleanup_tasks` | Vyčištění záznamů úloh |

Kompletní seznam nástrojů vkládaných pluginy najdete v `tools-reference.md`.

## 6. Komerční schopnosti (DSL, přehled)

- OpenSource poskytuje **základní kontrakty rozšíření DSL** (abstraktní rozhraní `ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` apod., která lze nadále veřejně používat); konkrétní implementace syntaxe DSL, Parser, Translator, pravidla IR a logika generování assetů spadají pod Commercial a nevydávají se s OpenSource.
- Nástroje DSL vkládá komerční plugin, konkrétní názvy nástrojů a API najdete v dokumentaci komerční verze; seznam nástrojů OpenSource nástroje DSL neobsahuje.

| Schopnost | Zařazení |
|---|---|
| Rozhraní rozšíření DSL | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| Pravidla IR | Commercial 🔒 |
| Logika generování assetů | Commercial 🔒 |

## 7. Poznámky ke kompatibilitě

- Formát rámců protokolu můstku a schéma nástrojů se řídí tímto dokumentem; u přelomových změn bude nejprve vydán popis migrace.

# ForgeMind – představení produktu

## Představení v jedné větě

ForgeMind je platforma pro řízení herního enginu s rozhraním MCP: zpřístupňuje AI klientům správu projektů, čtení assetů a operace spuštění / sestavení / editoru v Unreal Engine, takže AI ovládá engine stejně jako běžný nástroj.

## Hlavní přednosti

- **Nativní podpora MCP**: standardní protokol MCP, `POST /mcp` komunikuje přes JSON-RPC, `GET /sse` + `POST /messages` přes relaci SSE, navíc režim `--stdio` pro přímé připojení klientů, kteří nepodporují HTTP. Výchozí je `127.0.0.1:8765`, přední AI klienti se připojí po úpravě jednoho řádku konfigurace.
- **Open source výřez lze sestavit vlastními silami**: veřejný repozitář obsahuje kompletní zdrojové kódy hostitele, 5 open source pluginů (`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), sdílených knihoven (řada `Candela.Core`, `Scan`, `Speedy`), adaptérového pluginu pro UE a testovacího projektu, takže je možné je samostatně sestavit, ladit lokálně a rozšiřovat; záhlaví zdrojových kódů jednotně uvádí `LicenseRef-Proprietary`, sekce License v README repozitáře uvádí `Proprietary — See LICENSE`, **nejde o Apache-2.0**; další distribuce a komerční licence se řídí licenčními podmínkami vydavatele.
- **Architektura adaptéru enginu**: hostitel a engine jsou odděleny lokálním TCP můstkem, rámec můstku je obecný protokol „4 bajty délky + JSON“, strana hostitele nezávisí na žádném typu enginu; na straně UE jde o samostatný plugin (`Plugins/ForgeMindForUE`, jediný modul Editor, zde je implementována i extrakce IR blueprintů).
- **Střídmá a odbouratelná sada nástrojů**: hostitel má vestavěné pouze 4 nástroje pro řízení běhu (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`), zbývajících 10 (`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`) je vkládáno pluginy — po vložení do adresáře fungují, po odebrání se odstaví.
- **Offline čtení assetů**: soubory `.uasset` lze analyzovat bez otevření editoru (`ForgeMind.Assets` obsahuje vlastní implementaci čtení i zápisu) a pomocí `read_ir` nástroje `asset` lze přímo číst IR blueprintů; výsledky skenování se ukládají po balících SPK a slouží k opakovanému použití při vyhledávání znalostí.
- **Lokální překlad na CPU** (nástroj `candela`): akce `inspect` / `tokenize` / `translate` běží na místním CPU, adresář modelu se zjišťuje v pořadí `DirOverride` → `CANDELA_MODEL_DIR` → adresář pluginu a žádné modely se nestahují ze sítě.

## Komerční verze (v jedné větě)

Komerční verze nabízí nad rámec OpenSource generování DSL assetů (vytváření assetů enginu z člověkem čitelného textu), komerční licenční možnosti a podnikovou podporu; podrobnosti syntaxe DSL a způsob licencování vám poskytne vydavatel.

## Pravidla komunikace navenek

- Neslibovat nevydané funkce; závazný je plán vývoje v `roadmap.md`.
- Nezesměšňovat obdobné nástroje; nezveřejňovat interní implementaci komerčních modulů (licenční algoritmy, pravidla interního IR DSL apod.).
- V otázkách chování zdrojového kódu je rozhodující veřejný výřez, nejisté skutečnosti označovat jako „k potvrzení“.

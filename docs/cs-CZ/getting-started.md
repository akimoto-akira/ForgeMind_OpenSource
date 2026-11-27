# ForgeMind – rychlý start

ForgeMind je **platforma pro řízení herního enginu s rozhraním MCP**: prostřednictvím protokolu MCP zpřístupňuje AI klientům možnosti Unreal Engine, jako jsou správa projektů, čtení assetů a operace spuštění/sestavení/editoru; současná implementace je UE, platforma je rozšiřitelná. Verze OpenSource pokrývá sadu nástrojů enginu a možnosti můstku (bridge); komerční verze přidává navíc generování DSL assetů (viz §5).

Všechny kroky v tomto průvodci lze provést na základě **open source výseku** (`OpenSource\` + `UEProject\` + `tests\`).

## 1. Požadavky na prostředí

- .NET SDK (sestavení hostitele a pluginů).
- Unreal Engine 5.0–5.8 (včetně editoru), ukázkový projekt je `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- Klient podporující MCP (Claude Desktop / Cursor / vlastní klient).

## 2. Sestavení serveru a pluginů

```powershell
# hostitel
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# pluginy (po sestavení vložte DLL + stejnojmenný .manifest.json do adresáře plugins hostitele)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> Nesestavujte přímo celý `ForgeMind.sln` (obsahuje odkazy na komerční projekty, komerční adresáře se s výsekem nevydávají). Pluginy může vydavatel dodat i jako předem sestavené artefakty.
>
> `ForgeMind.Candela.Core` je sdílená knihovna tříd (BPE tokenizér, úložiště korpusu, formát balíčku modelu, detekce vlastností CPU), na kterou odkazuje plugin `ForgeMind.Candela` a trenér `Tools/Wick`; **není nutné ji nasazovat samostatně**. Nástroj `candela` čte pouze adresář balíčků modelu nasazený vedle pluginu (`Candela/`, `Models/Candela/` nebo určený proměnnou prostředí `CANDELA_MODEL_DIR` / parametrem `packageDir`) a **modely nestahuje ze sítě**; pokud balíček modelu není nasazen, nástroj vrátí chybu s uvedením prohledaných umístění.

## 3. Spuštění

1. **Spusťte server** (ve výchozím nastavení trvale běžící HTTP, port 8765):

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # nebo spusťte sestavený ForgeMindServer.exe; lze upravit pomocí --port N / --stdio / FORGEMIND_PORT
   ```

2. **Otevřete editor UE a ukázkový projekt**: spusťte v UE soubor `ForgeMind_5_0.uproject`, plugin `ForgeMindForUE` v editoru automaticky spustí klienta můstku a připojí se k hostiteli.

3. **Nakonfigurujte klienta**: přidejte server do klienta MCP:

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   Po připojení uvidíte seznam nástrojů (4 vestavěné v hostiteli + 10 vložené pluginy, celkem 14; počet pluginů závisí na skutečném nasazení v adresáři `plugins\`).

## 4. První použití

- Pomocí nástroje `engine` zobrazíte informace o aktuálním enginu;
- pomocí `project` / `project_files` zobrazíte ukázkový projekt a soubory;
- pomocí `launch` spustíte editor, pomocí `editor` provádíte operace v editoru;
- pomocí `asset` načtete strukturu assetů projektu;
- pomocí `knowledge` prohledáte znalosti projektu.

> Dlouhé úlohy (launch/build apod.) se provádějí asynchronně; výsledek získáte pomocí `get_task_result`, probíhající úlohy zobrazíte pomocí `list_executing_tasks` a vyčistíte pomocí `cleanup_tasks`.

## 5. Komerční verze (DSL)

Modul Commercial je samostatný komerční obsah a není součástí repozitáře OpenSource. Komerční verze nabízí **generování DSL assetů**: popis blueprintů, materiálů apod. v člověkem čitelném textu a jeho převod na assety enginu; konkrétní DSL nástroje, možnosti převodu textu a podrobnosti syntaxe najdete v dokumentaci komerční verze. Komerční licenční možnosti rovněž spadají pod Commercial. OpenSource DSL nástroje neobsahuje.

## 6. Další kroky

- Architektura a mechanismy: `architecture.md`
- Seznam nástrojů a parametry: `tools-reference.md`
- Vývoj a přispívání: `development-guide.md` / `contributing.md`
- Časté otázky: `troubleshooting.md`

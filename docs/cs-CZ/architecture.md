# Architektura ForgeMind

ForgeMind je **platforma pro ovládání herních enginů s rozhraním MCP**: server (hostitel) vystavuje nástroje AI klientům prostřednictvím protokolu MCP, přičemž schopnosti nástrojů injektují převážně pluginy; na straně enginu přebírá operace adaptérový plugin přes lokální TCP bridge. UE je současná implementace, schopnosti platformy lze rozšířit na další enginy. Tento dokument vychází z kódu viditelného ve **veřejném výřezu**, komerční schopnosti jsou pouze shrnuty v §7.

## 1. Celkový pohled

```
┌─────────────┐   MCP(HTTP/stdio)   ┌──────────────────────┐
│ AI 客户端     │ ◄────────────────► │ ForgeMindServer(宿主)  │
└─────────────┘                     │  • 内置工具 ×4         │
                                    │  • PluginLoader       │
                                    │  • TCP 桥服务器         │
                                    │  • 引擎注册表           │
                                    └──────────┬───────────┘
                                               │ 本地 TCP 桥（4 字节长度 + JSON 信封）
                                    ┌──────────▼───────────┐
                                    │ UE 适配器插件          │
                                    │ (ForgeMindForUE)      │
                                    └──────────────────────┘
```

- **Hostitel** (`OpenSource\ForgeMindServer`): vlastní MCP server, 4 vestavěné nástroje + načítání pluginů + lokální TCP bridge + registr enginů.
- **Pluginy** (`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`): každý implementuje `IPlugin` (vstupní třídy `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) a injektuje nástroje přes `RegisterTool`; hostitel má vestavěnou jen minimální sadu nástrojů. **Ne všechny pluginy registrují nástroje** — `EngineScanner` registruje poskytovatele dat skenování (viz §4).
- **Sdílené knihovny** (`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`): společné knihovny odkazované pluginy, nasazují se s pluginy a nenačítají se jako samostatné pluginy.
- **Adaptér enginu** (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`): C++ plugin v editoru, který jako klient bridge implementuje schopnosti na straně enginu.
- **Skenování / balení** (`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`): poskytují index a balení SPK pro offline schopnosti enginu.
- **Ukázkový projekt** (`UEProject\ForgeMind_5_0\ForgeMind_5_0`): pro testy a společné ladění.
- **Nástrojový řetězec** (`Tools\`): `EngineSource` (index zdrojových kódů enginu), `Website` (generátor webu), `Wick` (trenér modelu Candela, bez parametrů příkazové řádky, cesty a hyperparametry jsou pevně dané v `WickConfig`), `VideoCut` (samostatný nástroj pro zpracování videa s vlastním `VideoCut.sln`, FFmpeg a MCP serverem, nepatří do runtime hostitele tohoto repozitáře), žádný z nich se neúčastní runtime hostitele.

## 2. Hostitel (ForgeMindServer)

- **Vstupní bod**: `Program.cs` ve výchozím stavu běží jako trvale spuštěná HTTP služba na `127.0.0.1:8765` (Streamable HTTP + kompatibilní SSE), `--stdio` přepíná do režimu spawn-per-client; port lze přepsat pomocí `--port` / `FORGEMIND_PORT`.
- **Vestavěné nástroje** (tabulka nástrojů `ForgeMindServerHost`, pouze 4):
  - `settings` (`SettingsTool`, čtení/zápis nastavení, persistence do `%USERPROFILE%\.forgemind\settings.json`);
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks` (dotazy na dlouhé úlohy a jejich čištění přes `LongTaskManager`).
- **Načítání pluginů**: `PluginLoader` proskenuje `plugins\` (výchozí `<adresář hostitele>\plugins\`, přepsání přes `FORGEMIND_PLUGINS_DIR`), přes `PluginContext` injektuje tabulku nástrojů, registr enginů a bridge, plugin v `OnLoad` volá `RegisterTool` a injektuje nástroje. **Rozvržení určuje `EnsurePluginsLoaded()`, samotný `PluginLoader` zná jen nejvyšší úroveň jednoho adresáře**: nejprve se proskenuje kořen `plugins\` (volně ložené DLL lze prostě přetáhnout), poté se **každý podadresář** v `plugins\` považuje za jeden balíček pluginu (hlavní DLL + manifest stejného názvu + závislosti) a načte se jednotlivě; uvnitř balíčku se už rekurzivně neprochází. Načtení **není** spouštěno při prvním přístupu k tabulce nástrojů: `Program.cs` před spuštěním služby explicitně volá `ForgeMindServerHost.EnsurePluginsLoaded()` (komentář výslovně uvádí „když se tento krok vynechá, klient uvidí jen vestavěné nástroje“), selhání jednoho balíčku se pouze přeskočí (prefix logu `[Plugins]`) a hostitele neovlivní.
- **Registr enginů**: `EngineRegistry` při startu enumeruje enginy na stroji (`UnrealEngineLocator` nejprve čte `LauncherInstalled.dat` z Epic Launcheru, poté se vrací k sestavení ze zdrojových kódů), do pluginů se injektuje pouze read-only snapshot.
- **Server TCP bridge**: `ForgeMindServerBridgeServer` dynamicky přiděluje port na loopbacku a zapisuje informace pro objevování do `%USERPROFILE%\.forgemind\bridge.json`; pokud bridge již drží jiný hostitel, pouze zaloguje varování a spuštění bridge přeskočí (viz §5).

## 3. Pluginy a injektování nástrojů

| Plugin | Poskytované nástroje | Odpovědnost |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | Správa enginů a projektů, spouštění/sestavování/operace v editoru |
| `ForgeMind.Assets` | `asset` | Offline čtení `.uasset`: `UAssetSerializer` → `UAssetPackage`, nízkoúrovňové čtení a zápis streamů `UAssetReader` / `UAssetWriter` (`UAsset\UAssetArchive.cs`), graf Blueprintu `BlueprintGraphReader`; akce `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | Vyhledávání ve znalostech: dvě implementace `IKnowledgeSource` — `FolderKnowledgeSource` (zdroj ze složky) a `IndexPackSource` (zdroj z indexového balíčku), jednotně vyhledává `KnowledgeStore` |
| `ForgeMind.Candela` | `candela` | Vstupní bod lokálního CPU překladového modelu: `inspect` (hlásí nasazené balíčky modelu, velikost slovníku a zvolené CPU jádro) / `tokenize` / `translate`; balíček modelu je nutné nasadit lokálně, **nestahuje se ze sítě** (`Candela.Core` poskytuje BPE tokenizér, úložiště korpusu, formát balíčku modelu a detekci vlastností CPU) |
| `ForgeMind.EngineScanner` | (neregistruje žádný nástroj) | Hlavním rozhraním je příkazová řádka (`Program`): enumerace enginů → skenování `UnrealScanner` → zápis `.spk`; jako plugin registruje pouze poskytovatele dat skenování `ScanIndexDataProvider`, implementace skenování je uzavřena v tomto assembly |

Otevřený výřez obsahuje celkem **14 nástrojů MCP**: 4 vestavěné v hostiteli + 10 injektovaných pluginy (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1). Počet pluginů závisí na skutečném nasazení v `plugins\`.

Hostitel a pluginy komunikují přes kontrakt `ITool` (`Compat\ITool.cs`): název / popis / schéma parametrů / `Execute` vracející `ToolResult`. Také `ForgeMindServerTest` volá nástroje přímo přes stejné `ITool` (mimo protokol MCP) a ověřuje chování.

## 4. Skenování a SPK (základ offline schopností)

- `ForgeMind.Scan.Abstractions`: abstrakce `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData` a vrstva plánování `ScanDataProviderRegistry` (registr) a `ChainScanDataProvider` (řetěz poskytovatelů: dotazuje se v **opačném** pořadí registrace, naposledy registrovaný je dotázán první; následující se dotazuje jen tehdy, když aktuální poskytovatel nemá odpověď, při zásahu se zastaví, neslučuje se a nededuplikuje; `EnqueueScan` je zápisová operace vysílaná všem poskytovatelům).
- `ForgeMind.Scan.Unreal`: `UnrealScanner` + `DocumentEngine` (`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore` atd.) — parsují hlavičkové soubory UE, soubory pravidel a assety Blueprintů do indexu skenování. `ScanIndexStore` (`Current`, v procesu jediný) existuje **pouze v paměti a neukládá se na disk**: dotazy a vytváření relací pouze přidávají cestu projektu do fronty skenování (idempotentně), frontu zpracovává vyhrazené vlákno, dokud index není připraven, dotazy používají benevolentní režim; opětovné skenování zahazuje a znovu staví celek podle principu „jeden kořenový adresář = jeden obor“, není inkrementální. **Není totožný se starším ScanCache** — současný tok už ScanCache pro předběžné načítání / rozptýlené cache nepoužívá.
- `ForgeMind.Scan`: `ScanPackLoader` (`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget` — čtou balíčky skenování a vystavují je podle verzních oborů jednotnému kontraktu.
- `ForgeMind.Speedy`: `SpeedyPack` poskytuje vysoce výkonný formát balení (`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, uvnitř CRC (`Internal\Crc32`), mapování adresářů, write-ahead log `WriteAheadLog` atd.).
- **Tři zdroje dat skenování**: do `ScanDataProviderRegistry` se postupně registrují `BridgeScanDataProvider` (na straně hostitele, žádá data od připojených adaptérů enginů, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider` (registruje se při načtení pluginu `EngineScanner`, čte `ScanIndexStore` v procesu) a podle potřeby sestavovaný `SpkScanDataProvider` (čte `.spk`). Nástroje (např. `knowledge`, dotazy DSL) závisí jen na kontraktu a modul skenování přímo neoslovují.
- Způsob použití: `ForgeMind.EngineScanner` **nepřijímá parametry příkazové řádky** — hledá od svého adresáře nahoru `*.sln` pro určení kořene repozitáře, v repozitáři pak hledá značkový soubor `engine.spk.log` a do adresáře se značkovým souborem zapíše (přepíše) `engine.spk`; pokud značkový soubor nenajde, skončí chybou. Značkový soubor je kotva adresáře (samotný bundle lze smazat a znovu vygenerovat), proto se značkový soubor nesmí přesouvat ani mazat. Balení provádí `Program.ScanToSpk` přímo zápisem přes `SpeedyPack` (před zápisem se smaže starý soubor stejného názvu), **samostatná třída `ScanResultPacker` už neexistuje** (komentář v `csproj` je historický pozůstatek).

## 5. Protokol bridge a napojení enginu

- Bridge: lokální TCP, zpráva sestává z 4bajtového délkového prefixu + JSON obálky (`BridgeMessage` / `BridgeSession` / `FrameCodec`). Adaptér nejprve přečte `%USERPROFILE%\.forgemind\bridge.json` pro dokončení objevování a autentizace, poté se připojí → handshake → smyčka zpráv.
- **Přenos**: váže se pouze na `127.0.0.1`, port dynamicky přiděluje systém (**není** to pevný port, `8765` HTTP MCP s bridgem nesouvisí). Pole souboru pro objevování `bridge.json` jsou `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`.
- **Ochrana proti vícenásobnému hostiteli**: před spuštěním bridge se čte `pid` z `bridge.json`; pokud už běží jiný hostitel, pouze se zaloguje varování `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` a spuštění bridge se přeskočí (HTTP MCP služba zůstává dostupná).
- **Autentizace**: první rámec TCP musí být handshake rámec a musí obsahovat `token`; každý další požadavek musí nést `rt` (token požadavku) pocházející z poolu 20 tokenů dekódovaných z `reserve2`, mimo pool je odmítnut (`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **Šifrování a obfuskace**: `reserve1` = čas prvního spuštění (`yyyyMMddHHmmss`) zašifrovaný AES-128-CBC/PKCS7 a zakódovaný do Base64; `reserve2` = JSON 20 tokenů požadavků, rovněž zašifrovaný; `reserve3` uchovává samotný AES klíč **v otevřeném textu** (odvozený z prvních 16 bajtů SHA-256 z identifikátoru stroje, na stejném stroji konstantní, po smazání souboru pro objevování lze `reserve1` znovu odvodit). Soubor tedy není důvěrným kanálem; bezpečnostní hranice závisí na vazbě na loopback a na oprávněních souborového systému.
- **Rámce a relace**: limit `FrameCodec` `MaxFrameBytes` = 16 MB, celý rámec se nešifruje; relace se po 90 s nečinnosti zahazuje (`SessionTimeout`, log `[Bridge] Dropping silent session`).
- Server volá implementaci adaptéru podle názvu příkazu; na straně UE přijímá pakety vlákno klienta bridge, plugin řídí dotazování pomocí `FTSTicker` (`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- Adaptér enginu (strana UE) je v `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`: **jediný modul `Type: Editor`** (`LoadingPhase: Default`). Základním klientem je `ForgeMindBridgeClient`, rozdělený podle schopností na `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`, dále `IR\` (sestavení IR Blueprintů), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture`, `ForgeMindAboutWindow`. Kategorie logu `LogForgeMindBridge`, po odpojení reconnect s exponenciálním backoffem (od 1 s, zdvojnásobení, maximum 60 s). Ukázkový projekt UE je `ForgeMind_5_0`.
- Přidání nového enginu vyžaduje jen implementaci izomorfního klienta bridge a obsluhy příkazů (viz `development-guide.md` §4), hostitele ani pluginy není třeba měnit.

## 6. Autorizace a bezpečnost (veřejně viditelná část)

- Výchozí autorizace: `OpenAuthorizationService` (`Authorization\Open\`) — komunitní wildcard schopnost, pro jakoukoli capability vždy povolí, **neparsuje žádný license soubor**; `ForgeMindServerHost.Authorization` je jediný autorizační vstup hostitele a může být nahrazen komerční implementací přes ServiceOverride v Manifestu.
- Integrita pluginů: `PluginIntegrityVerifier.Verify` je dvouúrovňový řetěz — bajty DLL → SHA-256 (porovnání s `PayloadHash`) → podpis (`Signature`, podepsaná data pokrývají identifikační pole manifestu + PayloadHash, takže ModuleId / PublisherId / Version / Capabilities nelze jednotlivě zfalšovat). Výsledek má čtyři stavy: `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - Povoleno: `Trusted` (podpis ověřen), `Development` (bez Manifestu nebo bez podpisu, otevřená důvěra, pouze se zaloguje);
  - Odmítnuto: `IntegrityMismatch` (oficiální balíček byl změněn), `SignatureInvalid` (žádný důvěryhodný veřejný klíč nedokáže podpis ověřit), log `[Plugins] Refusing to load ...`.
- Důvěryhodné veřejné klíče: `plugin-signing-trusted.keys` (vedle spustitelného souboru hostitele), každý řádek jeden ve formátu Base64 kódovaný DER RSA veřejný klíč, řádky začínající `#` a prázdné řádky se ignorují; soubor se neukládá do repozitáře, dodává ho oficiální distribuční proces. **Pokud soubor chybí nebo je prázdný, všechny pluginy se povolí jako `Development` a ověřování podpisu je fakticky přeskočeno** (algoritmus podpisu je RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride: aplikuje se pouze pokud je deklarován v manifestu a projde kontrolou integrity; nahrazení `IAuthorizationService` vyžaduje současně „zásah do `SecurityOverrideAllowlist` (aktuálně pouze `ForgeMind.Authorization.Commercial`)“ a „integritu `Trusted`“ — nepodepsaný plugin, který pouze falšuje ModuleId, bude odmítnut; pokud po aplikaci selže `OnLoad`, provedené nahrazení se vrátí zpět.
- Oprávnění na straně nástrojů: v otevřeném výřezu vracejí všechny `ServerPermissionChecker.RequirePermission` pluginů `null` (neblokují), skutečnou hranici určuje validace parametrů a cest samotného `ITool` a model nasazení „hostitel + plugin ve stejném procesu, bridge jen na loopbacku“; v komerčním nasazení rozhodování přebírá `IAuthorizationService`.
- Autentizace bridge: adaptér musí přečíst pověření z lokálního `bridge.json` a dokončit handshake (podrobně viz §5 a `security.md`).

## 7. Komerční schopnosti (přehled)

- **Jazyk DSL a doménové překladače** (uzavřený zdroj): komerční schopnost generovat assety enginu z textu čitelného pro člověka. Veřejný výřez obsahuje pouze rámcovou vrstvu DSL (rozhraní a registry `ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter` atd. v `ForgeMindServer\DSL\`); konkrétní syntaxe, doménové překladače a pravidla IR poskytuje komerční modul a nejsou ve výřezu. Otevřená strana poskytuje pouze **vstup pro čtení** IR: akci `read_ir` nástroje `asset` (úrovně `summary` / `graph` / `full`) a adresář `IR\` adaptéru UE, který vytváří IR Blueprintů.
- **Komerční autorizační systém** (uzavřený zdroj): zahrnuje vydávání licence, ověřování licence, licenční službu a volitelnou vazbu na prostředí. Konkrétní implementace, algoritmy podpisu, formát licenčního souboru a logika serveru nejsou součástí veřejného výřezu; navenek se projevuje pouze jako „poskytování dodatečných schopností“.

> Verze OpenSource poskytuje celou sadu open-source nástrojů a schopnosti bridge; verze Commercial rozšiřuje komerční schopnosti (generování DSL assetů, komerční autorizace a podniková podpora) nad stejnými mechanismy hostitele, pluginů a protokolu bridge.

## 8. Tabulka hranic schopností

| Schopnost | Zařazení |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela (lokální CPU překladový model, balíček modelu je nutné nasadit samostatně) | OpenSource ✅ |
| Candela.Core (tokenizér / korpus / formát balíčku modelu / detekce CPU) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| Rozšiřující rozhraní DSL | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| Pravidla IR | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| Implementace komerční autorizace | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| Privátní klíče / systém vydávání | Commercial 🔒 |
| Interní detaily licenčního protokolu | Commercial 🔒 |

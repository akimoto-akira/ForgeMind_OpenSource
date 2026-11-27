# ForgeMind – zabezpečení

Tento dokument popisuje bezpečnostní design a doporučení pro používání ve veřejném open source výseku.

## 1. Lokální komunikační hranice

- **HTTP režim naslouchá pouze na loopbacku**: `McpHttpServer` pevně registruje `http://127.0.0.1:{port}/` (výchozí `8765`, lze přepsat pomocí `--port` / `FORGEMIND_PORT`), koncové body jsou pouze `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp` (SSE), `POST /messages`. **Tento kanál neobsahuje žádnou kontrolu tokenu / API Key**, jeho hranice je zcela závislá na „vazbě pouze na loopback“; jakmile je přesměrován reverzní proxy nebo přesměrováním portu ven, znamená to v podstatě zveřejnění řízení místního enginu.
- **Můstek je lokální TCP**: hostitel `ForgeMindServerBridgeServer` se váže pouze na `127.0.0.1`, port přiděluje systém dynamicky (není konstanta), informace pro nalezení se zapisují do `%USERPROFILE%\.forgemind\bridge.json` a následně je čte adaptér enginu a provádí handshake.
- **Přihlašovací údaje pro přístup k můstku**: `token` v `bridge.json` slouží k handshake v prvním rámci, `reserve2` je šifrovaná množina 20 požadavkových tokenů (při požadavku se předává v poli `rt`, mimo tuto množinu je požadavek odmítnut); `reserve1`/`reserve2` jsou šifrovány pomocí AES-128-CBC/PKCS7, klíč je odvozen z prvních 16 bajtů SHA-256 řetězce s kódem stroje a **je zapsán v otevřené podobě v poli `reserve3` ve stejném souboru** — soubor proto nelze považovat za důvěrný a jeho smazáním se neresetuje žádný stav (na stejném stroji lze klíč znovu odvodit a dešifrovat čas prvního spuštění zaznamenaný v `reserve1`).
- **Můstek je výhradně pro jednoho hostitele**: hostitel před spuštěním můstku kontroluje `pid` v `bridge.json`; pokud již existuje živý hostitel, pouze zaloguje varování a spuštění můstku přeskočí (`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`), aby se dva hostitelé nehádali o stejné připojení adaptéru.
- **Limity rámců a relací**: limit rámce můstku `MaxFrameBytes` = 16MB, při překročení je požadavek rovnou odmítnut; relace je po 90 s nečinnosti zahozena (`[Bridge] Dropping silent session`). Obsah rámce sám o sobě **není šifrován**, obsahuje pouze délkový prefix + JSON.
- Nevystavujte port serveru do veřejné sítě; pokud potřebujete vzdálený přístup, umístěte jej do důvěryhodné sítě a přenášejte přes zabezpečený kanál (například SSH tunel).
## 2. Integrita pluginů

- Hostitel `PluginLoader` při načítání každé DLL volá `PluginIntegrityVerifier.Verify(manifest, dllBytes)`, výsledek má čtyři stavy:

| Stav | Podmínka spuštění | Chování hostitele |
|---|---|---|
| `Trusted` | Existuje manifest, `PayloadHash` odpovídá SHA-256 dané DLL a `Signature` je ověřena některým z důvěryhodných veřejných klíčů | Načte, do logu zapíše `integrity verified (Trusted)` |
| `Development` | Chybí manifest nebo manifest neobsahuje `Signature` | Načte (otevřená důvěra, pouze zaloguje) |
| `IntegrityMismatch` | `PayloadHash` neodpovídá skutečnému obsahu DLL | **Odmítne načtení**: `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | `Signature` je uvedena, ale žádný důvěryhodný veřejný klíč ji nedokáže ověřit | **Odmítne načtení**: `signature could not be verified by any trusted public key` |

- Důvěryhodné veřejné klíče pocházejí ze souboru `plugin-signing-trusted.keys` vedle spustitelného souboru hostitele (jeden veřejný klíč RSA v Base64 DER na řádek, komentáře `#` a prázdné řádky se ignorují); tento soubor není součástí repozitáře a dodává jej oficiální distribuční proces; **pokud soubor chybí nebo je prázdný, je seznam prázdný, všechny pluginy skončí ve větvi `Development` a ověřování podpisů je fakticky přeskočeno** — to je běžný stav u komunitního či vlastního sestavení, ale znamená to, že „ověření podpisu prošlo“ nelze považovat za výchozí předpoklad.
- Podepisovaná data neobsahují pouze hash: `BuildSignPayload` skládá identitní pole manifestu (ModuleId / PublisherId / Version / Capabilities / intervaly kompatibility) a `PayloadHash` do kanonického řetězce a ten podepisuje, takže tato pole nelze samostatně pozměnit (algoritmus RSA PKCS#1 v1.5 + SHA-256).
- Formy nasazení pluginů: volně ložené DLL v kořeni `plugins\` (ručně vložené) i balíčky v podadresářích `plugins\<název balíčku>\` (hlavní DLL + stejnojmenný `.manifest.json` + závislosti, vytvářené stagingem testovacího hostitele) se načítají; `PluginLoader` v jednom průchodu skenuje pouze jednu úroveň adresáře, `EnsurePluginsLoaded()` prochází jednotlivé adresáře balíčků. `FORGEMIND_PLUGINS_DIR` může přepsat kořenový adresář. Selhání parsování manifestu, selhání načtení typu i chybějící závislosti vedou pouze k přeskočení daného balíčku (log s prefixem `[Plugins]`) a neukončí hostitele.
- Nástroje vložené pluginy běží **ve stejném procesu jako hostitel**, kód pluginu tedy odpovídá oprávněním kódu hostitele; instalujte pouze pluginy z důvěryhodných zdrojů (sestavené z veřejného výseku nebo oficiálně vydané).
## 3. Autorizační model

**Veřejně dostupné bezpečnostní mechanismy**:
- `IAuthorizationService`: abstrakce vstupního bodu autorizace hostitele, výchozí implementací je `OpenAuthorizationService` (komunitní schopnost, **pro jakoukoli capability přímo vrací povolení**, neparsuje žádný licenční soubor a negeneruje zkušební autorizaci). Vstupní bod je vystaven jako `ForgeMindServerHost.Authorization` a je jediným místem, kde hostitel rozhoduje „zda je určitá schopnost povolena“.
- Důvěryhodné ServiceOverride: plugin může v manifestu v poli `serviceOverrides` nahradit služby hostitele podle abstraktního typu; hostitel sám pojem „komerční“ nezná a nahrazuje pouze podle typu; `PluginLoader` při selhání `OnLoad` po aplikaci vrací již účinná nahrazení zpět.
- **Nahrazení bezpečnostně citlivých služeb vyžaduje dvě podmínky současně**: nahrazení `IAuthorizationService` musí splnit ① `ModuleId` z manifestu odpovídá položce v `SecurityOverrideAllowlist` (aktuálně pouze `ForgeMind.Authorization.Commercial`) a ② stav integrity je `Trusted` (podpis ověřen důvěryhodným veřejným klíčem). Nepodepsaný plugin, který pouze podvrhne ModuleId, bude odmítnut (log `ServiceOverride denied`).
- Ověření identity pluginu a validace manifestu: viz §2 (`PluginIntegrityVerifier` / `PluginSigningKeys`).
- Autentizace připojení k můstku: adaptér provádí lokální nalezení pomocí `bridge.json`, handshake `token` v prvním rámci a následné požadavky nesou požadavkový token `rt` (viz §1).

**Komerční autorizace**: Core poskytuje abstrakci `IAuthorizationService` a mechanismus rozšíření prostřednictvím důvěryhodného ServiceOverride. Implementace komerční autorizace je uzavřený plugin; konkrétní licenční protokol, vydávání, ověřování a logika vázání nejsou součástí veřejného výseku.
## 4. Oprávnění nástrojů

- **V open source výseku neexistuje brána oprávnění na úrovni nástrojů**: `ServerPermissionChecker.RequirePermission` v jednotlivých pluginech vždy vrací `null` (tedy „neblokovat“), přístup k nástrojům je fakticky určen vlastní implementací `ITool` — zda validuje parametry, zda omezuje cesty, zda vyžaduje připojený engine.
- End-to-end izolaci zajišťují pouze tři prostředky: vazba na loopback (§1), integrita pluginů (§2) a `IAuthorizationService` (§3, v open source výchozím nastavení propouští). Proto **proces, který dokáže posílat požadavky klientovi MCP, může ve skutečnosti ovládat místní engine**.
- Výjimky nástrojů jsou zachyceny vrstvou MCP: HTTP koncové body jednotně vracejí `500 Internal server error` (čistý text bez zásobníku), podrobnosti se zapisují do logu (prefixy `[MCP]` / `[Bridge]` / `[Plugins]`); selhání samotného nástroje se vrací jako strukturovaná chyba prostřednictvím `ToolResult`.

## 5. Doporučení pro použití

- Zpřístupněte port MCP pouze důvěryhodným klientům: HTTP kanál nemá autentizaci, klient disponuje schopností ovládat engine, což odpovídá oprávněním správce místního stroje.
- `bridge.json` obsahuje `token`, množinu požadavkových tokenů a **AES klíč v otevřené podobě** (`reserve3`); považujte jej za přihlašovací údaj místního stroje: nevystavujte jej nedůvěryhodným procesům na sdíleném počítači a nekopírujte jej na jiné počítače (klíč je odvozen z kódu místního stroje, po změně stroje přestane platit).
- Pokud na stejném počítači s Windows pracuje více uživatelů, věnujte pozornost přístupovým oprávněním k `%USERPROFILE%\.forgemind\` a mějte na paměti, že soubory pro nalezení v něm může číst jakýkoli proces.
- Při oficiální distribuci dodejte důvěryhodné veřejné klíče pomocí `plugin-signing-trusted.keys`, jinak je ověřování podpisů de facto vypnuto; v prostředí vlastního sestavení umísťujte výhradně pluginy, které jste sami ověřili.
- Udržujte pluginy, hostitele i ukázkový projekt aktuální, abyste včas získali bezpečnostní opravy.
- Bezpečnostní problémy hlaste kanálem vydavatele a vyhněte se veřejnému zveřejňování podrobností neopravených zranitelností.

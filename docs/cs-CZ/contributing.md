# Průvodce přispíváním do ForgeMind

Děkujeme za váš zájem o ForgeMind. Veřejný repozitář odpovídá open source vydanému výseku ForgeMind a obsahuje pouze veřejně vydané open source projekty, testy a ukázkový projekt. Komerční moduly (překladač domény DSL, licenční systém apod.) ve veřejném repozitáři nejsou; před přispíváním se seznamte s vymezením rozsahu.

## 1. Struktura veřejného repozitáře

Open source výsek (tedy repozitář, který naklonujete) má následující strukturu nejvyšší úrovně:

```
ForgeMind.sln                          # řešení (obsahuje odkazy na komerční projekty, viz níže)
OpenSource\                            # open source projekty
  ForgeMindServer\                     # server MCP (hostitel)
  ForgeMind.OfflineEngineKit\          # plugin offline nástrojů enginu (engine/project/launch/build/editor apod.)
  ForgeMind.Assets\                    # plugin pro čtení assetů (asset)
  ForgeMind.Knowledge\                 # plugin pro vyhledávání znalostí (knowledge)
  ForgeMind.Candela\                   # plugin lokálního překladového modelu Candela (candela, pouze CPU)
  ForgeMind.Candela.Core\              # sdílená knihovna Candela (BPE tokenizér / úložiště korpusu / formát balíčku modelu / detekce vlastností CPU)
  ForgeMind.EngineScanner\             # skener enginů (příkazový řádek)
  ForgeMind.Scan\                      # balení skenování
  ForgeMind.Scan.Abstractions\         # abstrakce skenování
  ForgeMind.Scan.Unreal\               # implementace skenování UE (DocumentEngine)
  ForgeMind.Speedy\                    # formát balíčků SPK
UEProject\
  ForgeMind_5_0\                       # ukázkový projekt UE (kompatibilní s 5.0–5.8)
tests\
  ForgeMind.PublicTests\               # veřejné unit testy (SPK / data skenování)
  ForgeMind.SpkTool\                   # příkazový řádek pro čtení SPK / rozhodování o překladu názvů (odkazuje na Commercial\ForgeMind.Dsl, ve veřejném výseku nelze sestavit samostatně)
  ForgeMindServerTest\                 # integrační testy serveru (vyžadují editor UE)
```

> Pozor: soubor řešení aktuálního vývojového repozitáře (`ForgeMind.sln`) obsahuje odkazy na projekty Commercial (například `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`); veřejný výdej **neobsahuje adresář `Commercial/`**, proto uživatelé OpenSource mají sestavovat jednotlivé veřejné projekty (viz §3) a nemají přímo spouštět `dotnet build ForgeMind.sln`.

## 2. Hranice open source

- **OpenSource\**: zcela open source (Apache-2.0), hlavní oblast pro příspěvky.
- **UEProject\**: ukázkový projekt je open source, ale při exportu výseku se vylučují binární assety `*.uasset` (v Content zůstávají pouze textové assety, jako jsou mapy, a kostra adresářů).
- **tests\**: open source, příspěvky musí obsahovat testy.
- **Commercial není ve veřejném repozitáři**: překladač domény DSL, komerční licencování apod. se ve výseku nevyskytují; open source kód nesmí odkazovat na typy komerčních modulů.
- Při exportu se automaticky vylučují buildovací výstupy a dočasné adresáře jako `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache`; licenční identifikátor v záhlaví souborů se při exportu jednotně nahrazuje za Apache-2.0.

## 3. Sestavení

```powershell
# sestavujte jednotlivě (nesestavujte přímo celý sln, viz výše)
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# projekty pluginů (po sestavení je nutné vložit výstupy + stejnojmenný .manifest.json do adresáře plugins hostitele)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# nástroje příkazového řádku (nejde o pluginy, nevkládají se do adresáře plugins)
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` závisí na `ForgeMind.Candela.Core` (při sestavení se automaticky kompiluje jako odkaz na projekt); `tests\ForgeMind.SpkTool` odkazuje na `Commercial\ForgeMind.Dsl`, ve veřejném výseku tento komerční projekt chybí, a proto **nelze** jej použít jako cíl sestavení pro veřejné příspěvky.

Hostitel načítá pluginy z `<adresář hostitele>\plugins\` (lze přepsat proměnnou prostředí `FORGEMIND_PLUGINS_DIR`); balíček pluginu = hlavní DLL + stejnojmenný `.manifest.json` + závislosti (viz `development-guide.md` §3).

## 4. Pravidla pro kód

- Všechny zdrojové soubory mají v záhlaví identifikátor licence SPDX a copyrightové prohlášení (aktuálně Apache-2.0).
- Obor názvů se organizuje po modulech (`ForgeMindServer.*` / `ForgeMind.*`), veřejné kontrakty jdou přes abstraktní rozhraní jako `ITool` / `IPlugin`.
- Třídy nástrojů na straně serveru musí poskytovat úplný `Description` a schéma parametrů (tyto texty se přímo zveřejňují AI klientům).
- Kód adaptéru enginu dodržuje konvence kódování daného enginu (aktuálně na straně UE: typové prefixy F / U / T, makro `TEXT()`, omezení bezpečnosti herního vlákna).
- Nový kód nesmí odkazovat na žádné komerční moduly ani na nich záviset.

## 5. Průběh PR

1. Vytvořte větev z `main`, doporučené pojmenování `feat/<popis>` nebo `fix/<popis>`.
2. Zpráva commitu: `<typ>: <popis v jedné větě>`.
3. Před odesláním proveďte vlastní kontrolu:
   - sestavte jednotlivé projekty podle §3, vše musí projít;
   - při změnách chování příkazů můstku / nástrojů projde příslušná skupina `ForgeMindServerTest` (způsob spuštění viz `development-guide.md` §6);
   - při změnách SPK / dat skenování projdou `ForgeMind.PublicTests`;
   - nejsou zavedeny odkazy na komerční moduly;
   - jsou synchronně aktualizovány odpovídající kapitoly v `docs\zh-CN\`.
4. Při zakládání PR uveďte: obsah změn, shrnutí výsledků testů, zda je potřeba, aby správce zkontroloval konkrétní modul.
5. Hlavní body kontroly správcem: hranice open source, kompatibilita API, pokrytí testy.

## 6. Požadavky na testy

- Změny příkazů můstku / chování nástrojů / logiky adaptéru musí mít doprovodné testovací případy (nové `*_Tests.cs` v `tests\ForgeMindServerTest\Task\`).
- Integrační testy serveru vyžadují prostředí editoru UE; testy čistě datového zpracování (SPK, skenování) patří do `tests\ForgeMind.PublicTests\` a nezávisí na enginu.
- Testovací případy musí stabilně procházet ve výchozím pořadí (fail-fast, při prvním selhání se zastaví).

## 7. Příspěvky do dokumentace

- Čínská dokumentace je v `docs\zh-CN\`; obsah musí odpovídat skutečnému stavu zdrojového kódu, nejisté skutečnosti označujte „k potvrzení“.
- Při úpravě seznamu veřejných nástrojů synchronně aktualizujte `tools-reference.md`.
- Komerční schopnosti (syntaxe DSL, licenční mechanismus) se v dokumentaci pouze shrnují, interní podrobnosti se nerozvádějí.

## 8. Pravidla chování

- Respektujte stávající designová rozhodnutí (protokol můstku, kontrakt nástrojů, formát SPK); u zásadních změn nejprve zahajte diskusi.
- Nezesměšňujte konkurenční produkty; propagační obsah viz pravidla komunikace navenek v `promo.md`.

# ForgeMind-Beitragsleitfaden

Danke für Ihr Interesse an ForgeMind. Das öffentliche Repository entspricht dem OpenSource-Auslieferungsausschnitt von ForgeMind und enthält ausschließlich die öffentlich veröffentlichten Open-Source-Projekte, Tests und das Beispielprojekt. Kommerzielle Module (DSL-Domänenübersetzer, Lizenzierungssystem usw.) sind nicht im öffentlichen Repository enthalten; bitte machen Sie sich vor einem Beitrag mit der Abgrenzung vertraut.

## 1. Struktur des öffentlichen Repositorys

Der Open-Source-Ausschnitt (das von Ihnen geklonte Repository) hat folgende Top-Level-Struktur:

```
ForgeMind.sln                          # 解决方案（含对商业项目的引用，见下）
OpenSource\                            # 开源项目
  ForgeMindServer\                     # MCP 服务端（宿主）
  ForgeMind.OfflineEngineKit\          # 引擎离线工具插件（engine/project/launch/build/editor 等）
  ForgeMind.Assets\                    # 资产读取插件（asset）
  ForgeMind.Knowledge\                 # 知识检索插件（knowledge）
  ForgeMind.Candela\                   # Candela 本地翻译模型插件（candela，仅 CPU）
  ForgeMind.Candela.Core\              # Candela 共享类库（BPE 分词器 / 语料存储 / 模型包格式 / CPU 特性探测）
  ForgeMind.EngineScanner\             # 引擎扫描器（命令行）
  ForgeMind.Scan\                      # 扫描打包
  ForgeMind.Scan.Abstractions\         # 扫描抽象
  ForgeMind.Scan.Unreal\               # UE 扫描实现（DocumentEngine）
  ForgeMind.Speedy\                    # SPK 打包格式
UEProject\
  ForgeMind_5_0\                       # 示例 UE 工程（5.0–5.8 兼容）
tests\
  ForgeMind.PublicTests\               # 公共单元测试（SPK / 扫描数据）
  ForgeMind.SpkTool\                   # SPK 读取 / 名称解析仲裁命令行（引用 Commercial\ForgeMind.Dsl，公开切片中无法独立构建）
  ForgeMindServerTest\                 # 服务端集成测试（需 UE 编辑器）
```

> Hinweis: Die Lösungsdatei des aktuellen Entwicklungs-Repositorys (`ForgeMind.sln`) enthält Verweise auf Commercial-Projekte (z. B. `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`); die öffentliche Auslieferung **enthält kein Verzeichnis `Commercial/`**, daher sollten OpenSource-Nutzer die öffentlichen Projekte einzeln erstellen (siehe §3) und nicht direkt `dotnet build ForgeMind.sln` ausführen.

## 2. Open-Source-Grenzen

- **OpenSource\**: vollständig Open Source (Apache-2.0) und der Hauptbereich für Beiträge.
- **UEProject\**: Das Beispielprojekt ist Open Source, beim Export des Ausschnitts werden jedoch `*.uasset`-Binärassets ausgeschlossen (unter Content bleiben nur Textassets wie Maps und die Verzeichnisstruktur erhalten).
- **tests\**: Open Source; Beiträge müssen mit Tests einhergehen.
- **Commercial ist nicht im öffentlichen Repository**: DSL-Domänenübersetzer, kommerzielle Lizenzierung usw. kommen im Ausschnitt nicht vor; Open-Source-Code darf keine Typen kommerzieller Module referenzieren.
- Beim Export werden Build-Artefakte und temporäre Verzeichnisse wie `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache` automatisch ausgeschlossen; Lizenzkennungen in Dateiköpfen werden beim Export einheitlich durch Apache-2.0 ersetzt.

## 3. Erstellen

```powershell
# Einzeln erstellen (die gesamte sln nicht direkt erstellen, siehe oben)
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# Plugin-Projekte (nach dem Build die Artefakte + die gleichnamige .manifest.json in das plugins-Verzeichnis des Hosts legen)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# Kommandozeilenwerkzeuge (keine Plugins, nicht in das plugins-Verzeichnis legen)
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` hängt von `ForgeMind.Candela.Core` ab (wird beim Erstellen automatisch als Projektverweis mitkompiliert); `tests\ForgeMind.SpkTool` referenziert `Commercial\ForgeMind.Dsl`; da dieses kommerzielle Projekt im öffentlichen Ausschnitt fehlt, **darf** es **nicht** als Build-Ziel für öffentliche Beiträge verwendet werden.

Der Host lädt Plugins aus `<Host-Verzeichnis>\plugins\` (überschreibbar über die Umgebungsvariable `FORGEMIND_PLUGINS_DIR`); ein Plugin-Paket = Haupt-DLL + gleichnamige `.manifest.json` + Abhängigkeiten (siehe `development-guide.md` §3).

## 4. Code-Richtlinien

- Alle Quelldateien behalten im Kopf die SPDX-Lizenzkennung und den Copyright-Hinweis (derzeit Apache-2.0).
- Namespaces werden nach Modulen organisiert (`ForgeMindServer.*` / `ForgeMind.*`); öffentliche Verträge laufen über Abstraktionen wie `ITool` / `IPlugin`.
- Tool-Klassen des Servers müssen eine vollständige `Description` und ein Parameterschema bereitstellen (diese Texte werden direkt an KI-Clients ausgeliefert).
- Engine-Adapter-Code folgt den Kodierungsrichtlinien der jeweiligen Engine (aktuell für UE: Typpräfixe F / U / T, `TEXT()`-Makro, Einschränkungen zur Game-Thread-Sicherheit).
- Neu hinzugefügter Code darf keine kommerziellen Module referenzieren oder von ihnen abhängen.

## 5. PR-Ablauf

1. Einen Branch von `main` abzweigen; Namensvorschlag `feat/<Beschreibung>` oder `fix/<Beschreibung>`.
2. Commit-Nachricht: `<Typ>: <einzeilige Beschreibung>`.
3. Selbstprüfung vor dem Commit:
   - gemäß §3 einzeln erstellen, alle Builds erfolgreich;
   - bei Änderungen an Bridge-Kommandos / Tool-Verhalten: die betroffenen Groups in `ForgeMindServerTest` laufen durch (Ausführung siehe `development-guide.md` §6);
   - bei Änderungen an SPK / Scan-Daten: `ForgeMind.PublicTests` läuft durch;
   - keine Verweise auf kommerzielle Module eingeführt;
   - die entsprechenden Dokumente unter `docs\zh-CN\` wurden mit aktualisiert.
4. Beim PR angeben: Inhalt der Änderung, Zusammenfassung der Testergebnisse, ob Maintainer bestimmte Module prüfen müssen.
5. Prüfpunkte der Maintainer: Open-Source-Grenzen, API-Kompatibilität, Testabdeckung.

## 6. Testanforderungen

- Änderungen an Bridge-Kommandos / Tool-Verhalten / Adapterlogik müssen mit Testfällen einhergehen (neue `*_Tests.cs` unter `tests\ForgeMindServerTest\Task\`).
- Integrierte Servertests benötigen eine UE-Editor-Umgebung; Tests für reine Datenverarbeitung (SPK, Scan) liegen unter `tests\ForgeMind.PublicTests\` und haben keine Engine-Abhängigkeit.
- Testfälle müssen in der Standardreihenfolge stabil durchlaufen (fail-fast, Abbruch beim ersten Fehler).

## 7. Dokumentationsbeiträge

- Die chinesischen Dokumente liegen unter `docs\zh-CN\`; Inhalte müssen mit den Fakten im Quellcode übereinstimmen, Unklares ist mit „zu bestätigen" zu markieren.
- Bei Änderungen an der Liste der externen Tools ist `tools-reference.md` mit zu aktualisieren.
- Kommerzielle Funktionen (DSL-Syntax, Lizenzmechanismen) werden in der Dokumentation nur überblicksartig beschrieben, interne Details werden nicht ausgeführt.

## 8. Verhaltenskodex

- Bestehende Designentscheidungen respektieren (Bridge-Protokoll, Tool-Verträge, SPK-Format); bei wesentlichen Änderungen zuerst eine Diskussion anstoßen.
- Keine Herabsetzung von Wettbewerbern nach außen; zu werblichen Inhalten siehe die Kommunikationsregeln in `promo.md`.

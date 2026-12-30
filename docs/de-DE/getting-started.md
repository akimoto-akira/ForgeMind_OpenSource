# ForgeMind-Schnellstart

ForgeMind ist eine **MCP-basierte Plattform zur Steuerung von Game-Engines**: Über das MCP-Protokoll stellt sie KI-Clients die Verwaltung von Unreal-Engine-Projekten, das Lesen von Assets sowie Start-, Build- und Editor-Operationen bereit; die aktuelle Implementierung ist UE, die Plattform ist erweiterbar. Die OpenSource-Version deckt das Engine-Toolset und die Bridge-Funktionen ab; die kommerzielle Version ergänzt unter anderem die Generierung von DSL-Assets (siehe §5).

Alle Schritte dieser Anleitung lassen sich auf Basis des **Open-Source-Ausschnitts** (`OpenSource\` + `UEProject\` + `tests\`) durchführen.

## 1. Umgebungsanforderungen

- .NET SDK (zum Erstellen von Host und Plugins).
- Unreal Engine 5.0–5.9 (inklusive Editor); das Beispielprojekt ist `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- Ein MCP-fähiger Client (Claude Desktop / Cursor / ein eigener Client sind alle möglich).

## 2. Erstellen von Server und Plugins

```powershell
# Host
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Plugins (nach dem Build die DLL + die gleichnamige .manifest.json in das plugins-Verzeichnis des Hosts legen)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> Die gesamte `ForgeMind.sln` nicht direkt erstellen (sie enthält Verweise auf kommerzielle Projekte; das kommerzielle Verzeichnis wird mit dem Ausschnitt nicht ausgeliefert). Plugins können auch als vorkompilierte Artefakte vom Distributor bereitgestellt werden.
>
> `ForgeMind.Candela.Core` ist eine gemeinsame Klassenbibliothek (BPE-Tokenizer, Korpus-Speicher, Modellpaketformat, CPU-Feature-Erkennung), die vom Plugin `ForgeMind.Candela` und vom Trainer `Tools/Wick` referenziert wird und **nicht separat bereitgestellt werden muss**. Das Tool `candela` liest ausschließlich das neben dem Plugin bereitgestellte Modellpaket-Verzeichnis (`Candela/`, `Models/Candela/` oder über die Umgebungsvariable `CANDELA_MODEL_DIR` bzw. den Parameter `packageDir` angegeben) und **lädt keine Modelle aus dem Netz**; ist kein Modellpaket bereitgestellt, gibt das Tool einen Fehler zurück und nennt die durchsuchten Speicherorte.

## 3. Start

1. **Server starten** (standardmäßig dauerhaft über HTTP, Port 8765):

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # oder das kompilierte ForgeMindServer.exe ausführen; anpassbar über --port N / --stdio / FORGEMIND_PORT
   ```

2. **UE-Editor und Beispielprojekt öffnen**: `ForgeMind_5_0.uproject` mit UE starten; das Plugin `ForgeMindForUE` startet im Editor automatisch den Bridge-Client und verbindet sich mit dem Host.

3. **Client konfigurieren**: Den Server im MCP-Client hinzufügen:

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   Nach dem Verbinden ist die Tool-Liste sichtbar (4 host-eigene + 10 vom Plugin eingefügte, insgesamt 14; die Anzahl der Plugins hängt von der tatsächlichen Bereitstellung im Verzeichnis `plugins\` ab).

## 4. Erste Verwendung

- Mit dem Tool `engine` die aktuellen Engine-Informationen anzeigen;
- mit `project` / `project_files` das Beispielprojekt und seine Dateien anzeigen;
- mit `launch` den Editor starten, mit `editor` Editor-Operationen ausführen;
- mit `asset` die Asset-Struktur des Projekts lesen;
- mit `knowledge` das Projektwissen durchsuchen.

> Lang laufende Aufgaben (launch/build usw.) werden asynchron ausgeführt; Ergebnisse über `get_task_result` abfragen, laufende Aufgaben mit `list_executing_tasks` anzeigen und mit `cleanup_tasks` aufräumen.

## 5. Kommerzielle Version (DSL)

Das Commercial-Modul ist ein eigenständiger kommerzieller Auslieferungsbestandteil und nicht im OpenSource-Repository enthalten. Die kommerzielle Version bietet die **Generierung von DSL-Assets**: Blueprints, Materialien und weitere Inhalte werden in menschenlesbarem Text beschrieben und in Engine-Assets überführt; konkrete DSL-Tools, Textkonvertierungsfunktionen und Syntaxdetails richten sich nach der Dokumentation der kommerziellen Version. Auch die kommerzielle Lizenzierungsfunktion gehört zu Commercial. OpenSource enthält keine DSL-Tools.

## 6. Nächste Schritte

- Architektur und Mechanismen: `architecture.md`
- Tool-Liste und Parameter: `tools-reference.md`
- Entwicklung und Beiträge: `development-guide.md` / `contributing.md`
- Häufige Fragen: `troubleshooting.md`

# ForgeMind-Tool-Referenz

Alle Tools sind in „host-eigene" und „vom Plugin eingefügte" unterteilt. Der aktuelle OpenSource-Auslieferungsausschnitt enthält **14 MCP-Tools**: 4 host-eigene Tools + 10 von Plugins eingefügte Tools (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1); kommerzielle Plugins können darauf aufbauend weitere Tools bereitstellen (z. B. Generierung von DSL-Assets, siehe §3, nicht in der Open-Source-Liste).

## 1. Host-eigene Tools

Der Host (`OpenSource\ForgeMindServer`) bringt folgende Tools mit, ohne Plugin:

| Tool | Beschreibung |
|---|---|
| `settings` | Servereinstellungen lesen und schreiben (`McpSettingsManager`, Änderungen werden sofort persistiert) |
| `get_task_result` | Ausführungsergebnis lang laufender Aufgaben (launch / build usw.) abfragen |
| `list_executing_tasks` | Aktuell laufende lang laufende Aufgaben auflisten |
| `cleanup_tasks` | Aufzeichnungen bereits beendeter Aufgaben bereinigen |

## 2. Von Plugins eingefügte Tools

Plugins fügen ihre Tools in `OnLoad` über `PluginContext.RegisterTool` ein; sie sind sichtbar, sobald der Client verbunden ist. Das Plugin-Verzeichnis ist standardmäßig `plugins\` im Verzeichnis der Host-Assembly (überschreibbar über die Umgebungsvariable `FORGEMIND_PLUGINS_DIR`, siehe `ForgeMindServerHost.cs`). Ein Plugin-Paket = Haupt-DLL + gleichnamige `.manifest.json` (+ Abhängigkeiten); vor dem Laden erfolgen SHA-256- und Signaturprüfung (`PluginIntegrityVerifier` / `PluginSigningKeys`) sowie eine Autorisierungsprüfung; bei gleichnamigen Tools wird der später registrierte ignoriert (`PluginContext.cs`).

### ForgeMind.OfflineEngineKit (7)

| Tool | Beschreibung |
|---|---|
| `engine` | Erkennt lokale Engine-Installationen und löst die Zuordnung „Projekt → Engine" auf. `action`: `list` (Installationsort, Version und Kennung der installierten Engines auflisten), `is_installed` (ob lokal eine Engine vorhanden ist), `match` (die `EngineAssociation` der `.uproject` auf eine passende installierte Engine auflösen) |
| `project` | Projekt erkennen und prüfen. `action`: `check` (ob es ein gültiges Projekt der Ziel-Engine ist und die `.uproject` lokalisieren), `analyze` (Projektstruktur analysieren: Typ, Module, Plugins, begleitende Plugins, Code-/Asset-Bestand), `validate` (Integritätsprüfung mit 0–100 Punkten und Angabe fehlender Punkte) |
| `project_files` | **Neu erzeugen** der IDE-Lösung und der Projektdateien des Projekts (über Engine-Skripte); dauert von einigen Sekunden bis zu mehreren Minuten |
| `switch_version` | Den offiziellen Unreal-Versionsumschalter öffnen, um die Engine-Version des Projekts zu wechseln, und die Änderung der `EngineAssociation` vor und nach dem Wechsel vergleichend berichten |
| `launch` | Projekt starten. `configuration`: `development` / `debug` / `shipping`; `mode`: `editor` / `game`. `shipping` unterstützt den editor-Modus nicht; der game-Modus setzt eine bereits vorhandene passende ausführbare Datei unter `Binaries\Win64` voraus (fehlt sie, wird zum vorherigen Bauen/Paketieren aufgefordert); vor dem Start wird geprüft, ob das Projekt bereits im Editor geöffnet ist, und ein erneutes Öffnen abgelehnt; die Engine-Version wird aus der `EngineAssociation` aufgelöst |
| `build` | Das Projekt über das Engine-`Build.bat` kompilieren (`target` ist bei `editor` das Suffix „Projektname + Editor", oder `game`; Standard `editor`) |
| `editor` | Den laufenden Editor über das begleitende Plugin ansprechen; Aktionen ohne laufenden Editor: `status` (ob ein Editor online ist), `list` (verbundene Editoren und deren unterstützte Aktionen) |

Die Parameter der oben genannten Tools liegen in Feldern wie `path` / `action`; das Schema steht in `GetParameterSchema()` des jeweiligen Tool-Quellcodes (`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). Risikobehaftete Aktionen unterliegen der Berechtigungsprüfung durch `ServerPermissionChecker`.

### ForgeMind.Assets (1)

| Tool | Beschreibung |
|---|---|
| `asset` | Offline-Lesen der `.uasset`-Struktur (Name, Objekte, Eigenschaften, Blueprint-Graphen; Abfragen nach Graph/Eigenschaft werden unterstützt) |

Die Implementierung basiert auf `UAsset\UAssetSerializer` / `BlueprintGraphReader` usw. (`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge (1)

| Tool | Beschreibung |
|---|---|
| `knowledge` | Wissenssuche: Wissenseinträge zu Projekt / Engine abfragen (Quellen: Ordnerquelle `FolderKnowledgeSource`, SPK-Indexpaketquelle `IndexPackSource`) |

Implementierung siehe `OpenSource\ForgeMind.Knowledge\Knowledge\`.

### ForgeMind.Candela (1)

| Tool | Beschreibung |
|---|---|
| `candela` | Einstieg in das lokale Candela-Übersetzungsmodell (nur CPU): `inspect` berichtet bereitgestellte Modellpakete, Tokenizer-Größe und den gewählten CPU-Kernel; `tokenize` kodiert Text mit dem Tokenizer des Modellpakets und prüft die Roundtrip-Konsistenz (erfordert `text`); `translate` übersetzt `text` von `sourceLang` nach `targetLang` (erfordert einen bereitgestellten Generierungs-Kernel) |

Parameter: `action` (erforderlich, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir` (optional, überschreibt das Modellpaket-Verzeichnis). Das Tool liest ausschließlich das neben dem Plugin bereitgestellte Modellpaket-Verzeichnis und **lädt keine Modelle aus dem Netz**. Implementierung siehe `OpenSource\ForgeMind.Candela\CandelaTool.cs`; das Plugin-Manifest `ForgeMind.Candela.manifest.json` deklariert `capabilities: ["translate"]`, Version `0.1.0`.

## 3. Kommerzielle Tools (Überblick)

Die kommerzielle Version kann Tools zur Generierung von DSL-Assets und zugehörige Abfragetools ergänzen, die von einem kommerziellen Plugin eingefügt werden; konkrete Toolnamen, APIs und DSL-Fähigkeiten richten sich nach der Dokumentation der kommerziellen Version. OpenSource enthält keine DSL-Tools.

## 4. Konventionen für Tool-Aufrufe

- Wartet ein Tool-Aufruf synchron länger als `commandTimeoutMs` (Standard 30000 ms), stuft der Host ihn automatisch zu einer lang laufenden Aufgabe hoch und gibt eine Aufgaben-ID zurück; mit `get_task_result` das Ergebnis per ID abrufen, mit `list_executing_tasks` laufende Aufgaben ansehen und mit `cleanup_tasks` Aufzeichnungen bereinigen (`Mcp\McpRequestHandler.cs`, `LongTaskManager.cs`).
- Bei einem Fehler gibt das Tool die Fehlermeldung des `ToolResult` zurück (direkt an den Client anzeigbar).
- Tool-Beschreibung und Parameter-Schema entsprechen genau dem, was MCP `tools/list` liefert, und bleiben mit dem Quellcode konsistent.

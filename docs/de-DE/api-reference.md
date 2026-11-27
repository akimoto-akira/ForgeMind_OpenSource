# ForgeMind-API-Referenz

Dieses Dokument beschreibt den öffentlichen Teil der externen Schnittstellen von ForgeMind: MCP-Protokollzugang, Bridge-Protokoll, Tool-Verträge und den Mechanismus für lang laufende Aufgaben. Kommerzielle Fähigkeiten (DSL) werden nur in §6 überblicksartig behandelt.

## 1. MCP-Zugang

- **HTTP-Modus** (Standard): `http://127.0.0.1:8765/mcp`, Streamable HTTP (`POST /mcp` für Anfragen, `DELETE /mcp` zum Beenden der Sitzung); zusätzlich bleibt der ältere HTTP+SSE-kompatible Pfad erhalten (`GET /sse`, `GET /mcp` als SSE-Fallback). Der Hostprozess ist dauerhaft aktiv, eine Verbindung kann mehrere Client-Sitzungen überdauern.
- **stdio-Modus**: `ForgeMindServer.exe --stdio`, zeilengetrenntes JSON-RPC 2.0, spawn-per-client (`Mcp\McpStdioServer.cs`).
- Portpriorität: `--port N` > Umgebungsvariable `FORGEMIND_PORT` > Standard `8765` (`Program.cs`). Die Lauschadresse ist fest `127.0.0.1`.
- Protokollversion: `2025-06-18` (übergibt der Client `protocolVersion`, wird dessen Wert zurückgegeben, andernfalls diese Konstante).

Implementierte JSON-RPC-Methoden (`Mcp\McpRequestHandler.cs`):

| Methode | Verhalten |
|---|---|
| `initialize` | Liefert `protocolVersion`, `capabilities.tools.listChanged=false` und `serverInfo` (Name `ForgeMindServer`, Version aus der Assembly-Version) |
| `ping` | Liefert ein leeres Ergebnis |
| `tools/list` | Liefert je Tool `name` / `description` / `inputSchema`; `inputSchema` stammt aus `ITool.GetParameterSchema()` |
| `tools/call` | Lokalisiert das Tool über `params.name` und führt es aus |

- **Benachrichtigungen (notifications)** ohne `id` werden nur ausgeführt, ohne Ergebnis zurückzugeben; unbekannte Methoden mit `id` liefern `-32601 Method not found`; Ausnahmen bei der Tool-Ausführung liefern `-32603 Internal error`.

## 2. Tool-Verträge

Server-Tools implementieren eine einheitliche Schnittstelle (`OpenSource\ForgeMindServer\Compat\ITool.cs`):

- `Name`: eindeutiger Tool-Name (dient als Funktionsname in KI-Anfragen);
- `Description`: Beschreibungstext für KI-Clients;
- `GetDisplayName()`: liefert den lokalisierten Anzeigenamen je Sprache;
- `GetParameterSchema()`: Parameterdeklaration als `Dictionary<string, object>`, auf oberster Ebene muss es `"type": "object"` sein;
- `Execute(Guid callerId, Dictionary<string, object> parameters)`: führt synchron aus und liefert `ToolResult` (Erfolgsergebnis oder Fehlermeldung, siehe `Compat\ToolResult.cs`).

Aufrufablauf: Client `tools/call` → Host lokalisiert `ITool` → Parametervalidierung → `Execute` → Ergebnisrückgabe. Der Host baut `tools/call` nicht asynchron um, sondern stuft langsame Aufrufe anhand eines Zeitlimits zu lang laufenden Aufgaben hoch (siehe §4). Tools, die Fähigkeiten auf Engine-Seite benötigen, senden intern Kommandos über die TCP-Bridge.

## 3. Bridge-Protokoll (Host ↔ Engine-Adapter)

- Transport: lokales TCP (lauscht auf `127.0.0.1`, Port vom System dynamisch vergeben); Frame-Format = 4-Byte-Längenpräfix + JSON-Umschlag (`BridgeMessage`, siehe `Bridge\BridgeMessage.cs` / `FrameCodec.cs`).
- Discovery und Authentifizierung: Der Host schreibt `port` / `token` / `reserve1` / `reserve2` / `reserve3` (AES-Schlüssel) / `pid` / `hostVersion` in `%USERPROFILE%\.forgemind\bridge.json`; das begleitende Plugin auf Engine-Seite (`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`) liest diese Datei und verbindet sich → Handshake → Nachrichtenschleife. Beim Stoppen des Dienstes wird diese Discovery-Datei gelöscht.
- Kommandosemantik: Anfragen enthalten Kommandonamen und Parameter; der Server routet nach Kommando zur Adapter-Implementierung; Antworten enthalten Statuscode, Meldung und Daten. Kommandos auf Engine-Seite laufen im Hauptthread der Engine (bei UE im Game-Thread).
- Lebenszyklus: Der Host lauscht ab dem Start auf der Bridge; nach Verbindungsabbruch verbindet sich das begleitende Plugin mit exponentiellem Backoff neu (ab 1 s, jeweils verdoppelt, Obergrenze 60 s); Sitzungen sind mit Projektpfaden verknüpft (`GetSessionByProject`), sodass sich der Editorprozess pro Projekt lokalisieren lässt.

## 4. Mechanismus für lang laufende Aufgaben

- Synchrone Aufrufe warten innerhalb von `CommandTimeoutMs` des `McpSettingsManager` (Standard 30000 ms; die Massenanwendung von DSL nutzt einen längeren Schwellwert) auf ein Ergebnis; **bei Zeitüberschreitung erfolgt automatisch die Hochstufung zu einer lang laufenden Aufgabe**: Die KI erhält sofort eine `taskId`, während der Host im Hintergrund weiter wartet und den Ergebnisstatus aufzeichnet.
- Zugehörige eingebaute Tools:
  - `get_task_result`: Ergebnis einer Aufgabe über `taskId` abfragen;
  - `list_executing_tasks`: laufende Aufgaben auflisten;
  - `cleanup_tasks`: Aufzeichnungen bereits beendeter Aufgaben bereinigen.
- Die Aufzeichnung lang laufender Aufgaben verwaltet der `LongTaskManager` (`LongTaskManager.cs` / `LongTaskTools.cs`) inklusive Nebenläufigkeitsobergrenze, Zuordnung der Engine-PID pro Projekt und Fehlermarkierungen.
- Die KI übergibt nur den Projektpfad, keine PID; der Host ermittelt die Editor-PID über die Bridge-Sitzung.

## 5. Eingebaute Tools (host-eigen, ohne Plugin)

| Tool | Beschreibung |
|---|---|
| `settings` | Servereinstellungen lesen und schreiben (`McpSettingsManager`, Änderungen werden sofort persistiert) |
| `get_task_result` | Ergebnis einer lang laufenden Aufgabe abfragen |
| `list_executing_tasks` | Laufende Aufgaben anzeigen |
| `cleanup_tasks` | Aufgabenaufzeichnungen bereinigen |

Die vollständige Liste der von Plugins eingefügten Tools steht in `tools-reference.md`.

## 6. Kommerzielle Fähigkeiten (DSL, Überblick)

- OpenSource stellt die **grundlegenden Verträge für DSL-Erweiterungen** bereit (`ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter` und weitere Abstraktionen, die weiterhin öffentlich nutzbar sind); die konkrete DSL-Syntaximplementierung, Parser, Translator, IR-Regeln und Asset-Generierungslogik gehören zu Commercial und werden nicht mit OpenSource ausgeliefert.
- DSL-Tools werden von einem kommerziellen Plugin eingefügt; konkrete Toolnamen und APIs richten sich nach der Dokumentation der kommerziellen Version. Die Tool-Liste von OpenSource enthält keine DSL-Tools.

| Fähigkeit | Zugehörigkeit |
|---|---|
| DSL-Erweiterungsschnittstellen | OpenSource ✅ |
| DSL-Parser | Commercial 🔒 |
| DSL-Translator | Commercial 🔒 |
| IR-Regeln | Commercial 🔒 |
| Asset-Generierungslogik | Commercial 🔒 |

## 7. Kompatibilitätshinweise

- Frame-Format des Bridge-Protokolls und Tool-Schemas richten sich nach diesem Dokument; bei brechenden Änderungen wird vorab eine Migrationsanleitung veröffentlicht.

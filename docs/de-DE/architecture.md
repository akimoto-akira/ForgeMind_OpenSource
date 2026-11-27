# ForgeMind-Architektur

ForgeMind ist eine **Plattform zur Steuerung von Game-Engines mit MCP als Schnittstelle**: Der Server (Host) stellt KI-Clients über das MCP-Protokoll Tools bereit, wobei die Tool-Fähigkeiten überwiegend von Plugins eingefügt werden; auf Engine-Seite übernimmt ein Adapter-Plugin die Operationen über eine lokale TCP-Bridge. UE ist die aktuelle Implementierung, die Plattformfähigkeiten lassen sich auf weitere Engines erweitern. Dieses Dokument beschreibt das im **öffentlichen Ausschnitt** sichtbare Verhalten; kommerzielle Fähigkeiten werden nur in §7 überblicksartig behandelt.

## 1. Gesamtübersicht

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

- **Host** (`OpenSource\ForgeMindServer`): der MCP-Server selbst, mit 4 eingebauten Tools + Plugin-Laden + lokaler TCP-Bridge + Engine-Registry.
- **Plugins** (`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`): implementieren jeweils `IPlugin` (Einstiegsklassen `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) und fügen über `RegisterTool` Tools ein; der Host enthält nur einen minimalen Toolsatz. **Nicht alle Plugins registrieren Tools** – `EngineScanner` registriert Scan-Datenanbieter (siehe §4).
- **Gemeinsame Bibliotheken** (`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`): von Plugins referenzierte Klassenbibliotheken, die mit den Plugins ausgeliefert und nicht eigenständig als Plugin geladen werden.
- **Engine-Adapter** (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`): C++-Plugin im Editor, implementiert die Engine-seitigen Fähigkeiten als Bridge-Client.
- **Scan / Packaging** (`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`): stellen Indizes und SPK-Paketierung für die Offline-Fähigkeiten der Engine bereit.
- **Beispielprojekt** (`UEProject\ForgeMind_5_0\ForgeMind_5_0`): dient Tests und Integration.
- **Toolchain** (`Tools\`): `EngineSource` (Index des Engine-Quellcodes), `Website` (Generator der offiziellen Website), `Wick` (Trainer für Candela-Modelle, ohne Kommandozeilenparameter, Pfade und Hyperparameter vollständig in `WickConfig` festgelegt), `VideoCut` (eigenständiges Videobearbeitungswerkzeug mit eigener `VideoCut.sln`, FFmpeg und MCP-Server; gehört nicht zur Host-Laufzeit dieses Repositories) – keine davon ist Teil der Host-Laufzeit.

## 2. Host (ForgeMindServer)

- **Einstieg**: `Program.cs` läuft standardmäßig als über HTTP dauerhaft verfügbarer Dienst auf `127.0.0.1:8765` (Streamable HTTP + kompatibles SSE), `--stdio` wechselt in den spawn-per-client-Modus; der Port wird durch `--port` / `FORGEMIND_PORT` überschrieben.
- **Eingebaute Tools** (Tool-Tabelle von `ForgeMindServerHost`, nur 4):
  - `settings` (`SettingsTool`, Einstellungen lesen/schreiben, persistiert nach `%USERPROFILE%\.forgemind\settings.json`);
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks` (Abfrage und Bereinigung lang laufender Aufgaben durch den `LongTaskManager`).
- **Plugin-Laden**: Der `PluginLoader` durchsucht `plugins\` (Standard `<Host-Verzeichnis>\plugins\`, überschrieben von `FORGEMIND_PLUGINS_DIR`) und fügt über `PluginContext` die Tool-Tabelle, die Engine-Registry und die Bridge ein; das `OnLoad` der Plugins ruft `RegisterTool` zum Einfügen der Tools auf. **Das Layout bestimmt `EnsurePluginsLoaded()`, der `PluginLoader` selbst kennt nur die oberste Ebene eines einzelnen Verzeichnisses**: Zuerst wird das Stammverzeichnis `plugins\` durchsucht (lose DLLs können einfach hineingelegt werden), anschließend wird **jedes Unterverzeichnis unter `plugins\` als ein Plugin-Paket** (Haupt-DLL + gleichnamiges Manifest + Abhängigkeiten) einzeln geladen; innerhalb eines Pakets wird nicht weiter rekursiv gesucht. Das Laden wird **nicht** beim ersten Zugriff auf die Tool-Tabelle ausgelöst: `Program.cs` ruft vor dem Start des Dienstes explizit `ForgeMindServerHost.EnsurePluginsLoaded()` auf (der Kommentar stellt klar: „wird dieser Schritt ausgelassen, sieht der Client nur die eingebauten Tools"), ein Fehler in einem einzelnen Paket wird nur übersprungen (Logpräfix `[Plugins]`) und beeinträchtigt den Host nicht.
- **Engine-Registry**: Die `EngineRegistry` zählt beim Start die lokalen Engines auf (`UnrealEngineLocator` liest bevorzugt `LauncherInstalled.dat` des Epic Launchers und fällt dann auf Quellcode-Builds zurück) und fügt Plugins einen schreibgeschützten Schnappschuss ein.
- **TCP-Bridge-Server**: `ForgeMindServerBridgeServer`, vergibt dynamisch einen Loopback-Port und schreibt die Discovery-Informationen nach `%USERPROFILE%\.forgemind\bridge.json`; hält bereits ein anderer Host die Bridge, wird nur gewarnt und der Bridge-Start übersprungen (siehe §5).

## 3. Plugins und Tool-Injektion

| Plugin | Bereitgestellte Tools | Aufgabe |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | Engine- und Projektverwaltung, Start/Build/Editor-Operationen |
| `ForgeMind.Assets` | `asset` | Offline-Lesen von `.uasset`: `UAssetSerializer` → `UAssetPackage`, Stream-Lesen/Schreiben über `UAssetReader` / `UAssetWriter` (`UAsset\UAssetArchive.cs`), Blueprint-Graphen über `BlueprintGraphReader`; Aktionen: `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | Wissenssuche: zwei Implementierungen von `IKnowledgeSource`, `FolderKnowledgeSource` (Ordnerquelle) und `IndexPackSource` (Indexpaketquelle), einheitlich über `KnowledgeStore` durchsucht |
| `ForgeMind.Candela` | `candela` | Einstieg in das lokale CPU-Übersetzungsmodell: `inspect` (berichtet bereitgestellte Modellpakete, Vokabulargröße und gewählten CPU-Kernel) / `tokenize` / `translate`; Modellpakete müssen lokal bereitgestellt werden, **kein Download aus dem Netz** (`Candela.Core` bietet BPE-Tokenizer, Korpus-Speicher, Modellpaketformat und CPU-Feature-Erkennung) |
| `ForgeMind.EngineScanner` | (registriert keine Tools) | Kommandozeile (`Program`) als Hauptschnittstelle: Engines aufzählen → `UnrealScanner`-Scan → `.spk` schreiben; als Plugin registriert es nur den Scan-Datenanbieter `ScanIndexDataProvider`, die Scan-Implementierung bleibt in dieser Assembly gekapselt |

Der offene Ausschnitt umfasst insgesamt **14 MCP-Tools**: 4 host-eigene + 10 von Plugins eingefügte (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1). Die Anzahl der Plugins hängt von der tatsächlichen Bereitstellung unter `plugins\` ab.

Host und Plugins interagieren über den `ITool`-Vertrag (`Compat\ITool.cs`): Name / Beschreibung / Parameter-Schema / `Execute` liefert `ToolResult`. Auch `ForgeMindServerTest` ruft Tools direkt über dasselbe `ITool` auf (ohne MCP-Protokoll), um das Verhalten zu prüfen.

## 4. Scan und SPK (Grundlage der Offline-Fähigkeiten)

- `ForgeMind.Scan.Abstractions`: Abstraktionen wie `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData` sowie die Dispositionsschicht `ScanDataProviderRegistry` (Registry) und `ChainScanDataProvider` (Anbieterkette: Abfrage in **umgekehrter** Registrierungsreihenfolge, der zuerst registrierte wird zuletzt gefragt; der nächste Anbieter wird nur gefragt, wenn der aktuelle keine Antwort hat, ein Treffer beendet die Kette, es wird nicht zusammengeführt und nicht dedupliziert; `EnqueueScan` ist eine Schreiboperation und wird an alle Anbieter gesendet).
- `ForgeMind.Scan.Unreal`: `UnrealScanner` + `DocumentEngine` (`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore` usw.) – parst UE-Header, Regeldateien und Blueprint-Assets zu einem Scan-Index. Der `ScanIndexStore` (`Current`, prozessweit eindeutig) **existiert nur im Speicher, ohne Persistenz**: Abfragen und Sitzungsaufbau fügen nur den Projektpfad der Scan-Warteschlange hinzu (idempotent), die von einem dedizierten Thread abgearbeitet wird; ist der Index noch nicht bereit, laufen Abfragen im toleranten Modus; ein erneuter Scan verwirft und erzeugt den gesamten Bereich „ein Wurzelpfad = ein Geltungsbereich" neu, nicht inkrementell. Er ist **nicht gleichbedeutend mit dem alten ScanCache** – der aktuelle Ablauf nutzt weder ScanCache-Vorladen noch verstreute Caches.
- `ForgeMind.Scan`: `ScanPackLoader` (`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget` – lesen Scan-Pakete und stellen sie versionsbezogen über den einheitlichen Vertrag bereit.
- `ForgeMind.Speedy`: `SpeedyPack` bietet ein leistungsfähiges Paketformat (`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, intern mit CRC (`Internal\Crc32`), Verzeichnismapping, Write-Ahead-Log `WriteAheadLog` usw.).
- **Drei Quellen für Scan-Daten**: In der `ScanDataProviderRegistry` werden nacheinander `BridgeScanDataProvider` (host-seitig, fordert Daten von verbundenen Engine-Adaptern an, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider` (wird beim Laden des Plugins `EngineScanner` registriert und liest den prozessinternen `ScanIndexStore`) sowie der bei Bedarf montierte `SpkScanDataProvider` (liest `.spk`) registriert. Tools (etwa `knowledge`, DSL-Abfragen) hängen nur vom Vertrag ab und greifen nicht direkt auf das Scan-Modul zu.
- Verwendung: `ForgeMind.EngineScanner` **akzeptiert keine Kommandozeilenparameter** – es sucht von seinem eigenen Verzeichnis aufwärts nach `*.sln`, um die Repository-Wurzel zu bestimmen, sucht dann im Repository die Markierungsdatei `engine.spk.log` und schreibt (überschreibt) `engine.spk` im Verzeichnis der Markierungsdatei; wird die Markierung nicht gefunden, bricht es mit Fehler ab. Die Markierungsdatei ist ein Verzeichnisanker (das Bundle selbst darf gelöscht und neu erzeugt werden), daher darf die Markierung weder verschoben noch gelöscht werden. Das Paket wird von `Program.ScanToSpk` direkt mit `SpeedyPack` geschrieben (vorher wird eine gleichnamige alte Datei gelöscht), eine eigenständige Klasse `ScanResultPacker` gibt es **nicht mehr** (der Kommentar in der `csproj` ist historisch).

## 5. Bridge-Protokoll und Engine-Anbindung

- Bridge: lokales TCP, Nachrichten als 4-Byte-Längenpräfix + JSON-Umschlag (`BridgeMessage` / `BridgeSession` / `FrameCodec`). Der Adapter liest zuerst `%USERPROFILE%\.forgemind\bridge.json` für Discovery und Authentifizierung und verbindet sich dann → Handshake → Nachrichtenschleife.
- **Transport**: bindet ausschließlich `127.0.0.1`, der Port wird vom System dynamisch vergeben (**kein** fester Port; die `8765` des HTTP-MCP haben mit der Bridge nichts zu tun). Die Felder der Discovery-Datei `bridge.json` sind `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`.
- **Schutz gegen mehrere Hosts**: Vor dem Start der Bridge wird die `pid` aus `bridge.json` gelesen; lebt bereits ein anderer Host, wird nur `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` gewarnt und der Bridge-Start übersprungen (der HTTP-MCP-Dienst bleibt verfügbar).
- **Authentifizierung**: Das erste TCP-Frame muss ein Handshake-Frame mit `token` sein; danach muss jede Anfrage `rt` (Request-Token) tragen, entnommen aus dem Pool von 20 Token, die aus `reserve2` entschlüsselt werden; liegt es nicht im Pool, wird abgelehnt (`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **Verschlüsselung und Verschleierung**: `reserve1` = Zeitpunkt des ersten Starts (`yyyyMMddHHmmss`), AES-128-CBC/PKCS7-verschlüsselt und Base64-kodiert; `reserve2` = JSON der 20 Request-Token, ebenso verschlüsselt; `reserve3` speichert den AES-Schlüssel selbst im **Klartext** (abgeleitet aus den ersten 16 Bytes des SHA-256 der Maschinenkennung, auf derselben Maschine konstant; nach dem Löschen der Discovery-Datei lässt sich `reserve1` erneut ableiten). Die Datei ist daher kein geheimer Kanal; die Sicherheitsgrenze beruht auf der Loopback-Bindung und den Dateisystemrechten.
- **Frames und Sitzungen**: `FrameCodec` begrenzt auf `MaxFrameBytes` = 16MB, ganze Frames sind unverschlüsselt; Sitzungen werden nach 90 s ohne Aktivität verworfen (`SessionTimeout`, Log `[Bridge] Dropping silent session`).
- Server-seitig wird die Adapter-Implementierung über den Kommandonamen aufgerufen; auf UE-Seite empfängt der Bridge-Client-Thread die Pakete, das Plugin treibt das Polling über `FTSTicker` (`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- Der Engine-Adapter (UE-Seite) liegt in `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\`: **ein einziges Modul mit `Type: Editor`** (`LoadingPhase: Default`). Kernclient ist `ForgeMindBridgeClient`, nach Fähigkeiten aufgeteilt in `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`, dazu `IR\` (Aufbau der Blueprint-IR), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture`, `ForgeMindAboutWindow`. Logkategorie `LogForgeMindBridge`, nach Verbindungsabbruch Wiederverbindung mit exponentiellem Backoff (ab 1 s verdoppelnd, Obergrenze 60 s). Das UE-Beispielprojekt ist `ForgeMind_5_0`.
- Für eine neue Engine genügt ein isomorpher Bridge-Client und Kommandohandler (siehe `development-guide.md` §4), Host und Plugins bleiben unverändert.

## 6. Autorisierung und Sicherheit (öffentlich sichtbarer Teil)

- Standardautorisierung: `OpenAuthorizationService` (`Authorization\Open\`) – Community-Wildcard-Fähigkeit, lässt jede Capability durch, **ohne License-Dateien zu analysieren**; `ForgeMindServerHost.Authorization` ist der einzige Autorisierungseingang des Hosts und kann per ServiceOverride im Manifest durch eine kommerzielle Implementierung ersetzt werden.
- Plugin-Integrität: `PluginIntegrityVerifier.Verify` ist eine zweistufige Kette – DLL-Bytes → SHA-256 (Vergleich mit `PayloadHash`) → Signatur (`Signature`; die signierten Daten umfassen Identitätsfelder des Manifests + PayloadHash, daher lassen sich ModuleId / PublisherId / Version / Capabilities nicht einzeln fälschen). Vier Ergebnisse: `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - Zulassen: `Trusted` (Signatur verifiziert), `Development` (kein Manifest oder keine Signatur, offenes Vertrauen, nur Protokollierung);
  - Ablehnen: `IntegrityMismatch` (offizielles Paket wurde verändert), `SignatureInvalid` (kein vertrauenswürdiger öffentlicher Schlüssel kann die Signatur verifizieren), Log `[Plugins] Refusing to load ...`.
- Vertrauenswürdige öffentliche Schlüssel: `plugin-signing-trusted.keys` (neben der Host-Executable), pro Zeile ein Base64-kodierter DER-RSA-Public-Key, Zeilen mit `#` und Leerzeilen werden ignoriert; die Datei wird nicht versioniert, sondern vom offiziellen Auslieferungsprozess bereitgestellt. **Fehlt die Datei oder ist sie leer, werden alle Plugins als `Development` zugelassen und die Signaturprüfung faktisch übersprungen** (Signaturalgorithmus RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride: wird nur angewendet, wenn das Manifest es deklariert und die Integritätsprüfung bestanden wurde; das Ersetzen von `IAuthorizationService` erfordert sowohl einen Treffer in `SecurityOverrideAllowlist` (derzeit nur `ForgeMind.Authorization.Commercial`) als auch die Integrität `Trusted` – ein unsigniertes Plugin mit nur gefälschter ModuleId wird abgelehnt; schlägt nach dem Anwenden `OnLoad` fehl, wird die bereits wirksame Ersetzung zurückgerollt.
- Tool-seitige Berechtigungen: `ServerPermissionChecker.RequirePermission` der Plugins im Open-Source-Ausschnitt gibt stets `null` zurück (keine Sperre); die tatsächliche Grenze ergibt sich aus der Parameter-/Pfadprüfung des `ITool` selbst und der Bereitstellungsform „Host + Plugin im selben Prozess, Bridge nur auf Loopback"; im kommerziellen Betrieb übernimmt `IAuthorizationService` die Prüfung.
- Bridge-Authentifizierung: Der Adapter muss die lokalen `bridge.json`-Anmeldeinformationen lesen und den Handshake abschließen (siehe §5 und `security.md`).

## 7. Kommerzielle Fähigkeiten (Überblick)

- **DSL-Sprache und Domänenübersetzer** (Closed Source): die kommerzielle Fähigkeit, aus menschenlesbarem Text Engine-Assets zu erzeugen. Der öffentliche Ausschnitt enthält nur die DSL-Rahmenschicht (unter `ForgeMindServer\DSL\` die Schnittstellen und Registries `ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter` usw.); konkrete Syntax, Domänenübersetzer und IR-Regeln liefert ein kommerzielles Modul und sind nicht im Ausschnitt. Die Open-Source-Seite bietet nur den **Leseeinstieg** für IR: die Aktion `read_ir` des Tools `asset` (Ebenen `summary` / `graph` / `full`) und das Verzeichnis `IR\` des UE-Adapters erzeugen die Blueprint-IR.
- **Kommerzielles Autorisierungssystem** (Closed Source): umfasst Ausstellung, Prüfung und Dienst der Autorisierung sowie optionale Umgebungsbindung. Konkrete Implementierung, Signaturalgorithmus, Lizenzdateiformat und Serverlogik sind nicht Teil des öffentlichen Ausschnitts; nach außen wird nur „zusätzliche Fähigkeiten" sichtbar.

> Die OpenSource-Version bietet den vollständigen Open-Source-Toolsatz und die Bridge-Fähigkeiten; die Commercial-Version erweitert auf Basis desselben Hosts, Plugin-Mechanismus und Bridge-Protokolls die kommerziellen Fähigkeiten (DSL-Asset-Generierung, kommerzielle Autorisierung und Enterprise-Support).

## 8. Tabelle der Fähigkeitsgrenzen

| Fähigkeit | Zugehörigkeit |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela (lokales CPU-Übersetzungsmodell, Modellpaket selbst bereitzustellen) | OpenSource ✅ |
| Candela.Core (Tokenizer / Korpus / Modellpaketformat / CPU-Erkennung) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| DSL-Erweiterungsschnittstellen | OpenSource ✅ |
| DSL-Parser | Commercial 🔒 |
| DSL-Translator | Commercial 🔒 |
| IR-Regeln | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| Kommerzielle Autorisierungsimplementierung | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| Private Schlüssel / Ausstellungssystem | Commercial 🔒 |
| Interne Details des Autorisierungsprotokolls | Commercial 🔒 |

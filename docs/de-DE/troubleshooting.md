# ForgeMind Fehlerbehebung

Häufige Probleme und Lösungen (basierend auf den tatsächlichen Mechanismen des öffentlichen Zuschnitts).

## 1. Build schlägt fehl

**Der Build der gesamten `ForgeMind.sln` schlägt fehl**
Die aktuelle `ForgeMind.sln` registriert nur Projekte aus `OpenSource\` (Host, Speedy, das Scan-Trio, EngineScanner, Candela, Candela.Core), `tests\` (ForgeMindServerTest, PublicTests, SpkTool) und `Tools\` (Website, VideoCut-Reihe, Wick, EngineSource) und **enthält keine Verweise auf Commercial-Projekte**; „kommerzielles Projekt nicht gefunden" ist damit keine Fehlerursache mehr. Wenn nur Host und Toolchain geprüft werden sollen, ist der projektweise Build nach `contributing.md` §3 schneller und lässt Compilerfehler einem einzelnen Projekt zuordnen.
> Hinweis: Die Angabe in `contributing.md`, „die sln enthält Verweise auf kommerzielle Projekte, nicht direkt die gesamte sln bauen", stimmt nicht mehr mit dem aktuellen sln-Inhalt überein (diese Prüfung korrigiert nur die vorliegende Datei, `contributing.md` wurde nicht geändert).

**Der C++-Adapter auf UE-Seite lässt sich nicht kompilieren**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` ist ein UE-C++-Modul und **nicht in der sln enthalten**; es muss mit UBT / dem Editor von UE 5.x kompiliert werden. Mit `dotnet build` schlägt es zwangsläufig fehl.

**Nach dem Plugin-Build sieht der Host weiterhin keine Tools**
- Die Artefakte müssen in `plugins\` im Verzeichnis des Host-Prozesses liegen: `plugins\<Paketname>\<Paketname>.dll` + gleichnamige `.manifest.json` + Abhängigkeiten (Staging-Standard) oder DLL und gleichnamiges Manifest direkt ins Wurzelverzeichnis `plugins\` legen;
- Geladen wird **nur eine Ebene**: Lose DLLs im Wurzelverzeichnis `plugins\` werden geladen, jedes direkte Unterverzeichnis von `plugins\` wird als ein Plugin-Paket insgesamt geladen, aber **DLLs in tieferen Unterverzeichnissen innerhalb eines Pakets werden nicht gefunden**;
- Achten Sie auf das Präfix `[Plugins]` im Log: `Plugin directory not found, skipping scan` / `contains no DLLs` bedeutet normales Überspringen eines Verzeichnisses; `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` ist eine Ablehnung durch die Integritätsprüfung; `Failed to load ...` ist ein Fehler beim Laden von Typen oder Abhängigkeiten. Am Ende jedes Scans steht `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`, womit sich die tatsächlich geladene Anzahl abgleichen lässt; ein fehlerhaftes Paket wird nur übersprungen, der Host läuft weiter;
- Plugins werden beim Prozessstart einmalig durch `EnsurePluginsLoaded()` geladen, **Hot-Reload wird nicht unterstützt**; nach Änderungen muss der Host neu gestartet werden.

## 2. Probleme beim Start des Servers

**Port ist belegt**
Standardmäßig wird `127.0.0.1:8765` überwacht; bei Belegung erscheint `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` und der Prozess endet mit Exitcode 1.
Lösung: Port wechseln, Priorität `--port N` > Umgebungsvariable `FORGEMIND_PORT` > Standard 8765; die Client-Adresse entsprechend aktualisieren.

**Client kann sich nicht verbinden / tools/list ist leer oder zeigt nur die eingebauten Tools**
- Ein erfolgreicher Start erzeugt dieses Paar: `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` und `[ForgeMindServer] Server is ready and waiting for connections.`; fehlen diese beiden Zeilen, ist der Prozess nicht gestartet (oder läuft im stdio-Modus);
- Die Client-URL muss `http://127.0.0.1:<port>/mcp` sein (JSON-RPC über `POST /mcp`, SSE über `GET /sse`, Aufwärtsnachrichten über `POST /messages`);
- **Nur 4 Tools (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) = Plugins nicht geladen**, siehe voriger Abschnitt;
- Clients, die nur stdio-Semantik kennen, starten den Host mit `--stdio` (standardmäßig läuft er nun dauerhaft über HTTP und nicht mehr ein Prozess pro Client).

**Logs geraten in den Protokollkanal und der Client kann nicht mehr parsen**
Alle Logs des Hosts gehen nach **stderr** (stdout ist ausschließlich für MCP-JSON-RPC reserviert), das ist Absicht. Logs nach stdout umzuleiten zerstört direkt die Protokollframes.

## 3. Probleme mit Engine / Bridge-Verbindung

**Der Editor ist geöffnet, aber das Tool meldet „Engine nicht verbunden / Bridge nicht verfügbar"**
- Prüfen, ob das Plugin `ForgeMindForUE` im Projekt aktiviert ist (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, ein einziges Editor-Modul);
- Die Discovery-Datei wird vom **Host** nach `%USERPROFILE%\.forgemind\bridge.json` geschrieben (Felder: `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). Der Adapter liest fest von diesem Pfad (`ForgeMindBridgeClient.cpp` nutzt `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`); wurde der Host nie gestartet oder die Datei gelöscht, wartet der Adapter dauerhaft;
- Beim Start gibt der Adapter nur `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json` aus; verbunden wird erst, nachdem der Host gestartet ist. Nach Verbindungsabbruch wird mit exponentiellem Backoff neu verbunden (ab 1 s jeweils verdoppelt, Obergrenze 60 s), Log-Kategorie `LogForgeMindBridge`;
- Häufige Logs und ihre Bedeutung:
  - `Connect to 127.0.0.1:<port> failed - error <code>`: Der Host läuft nicht, oder `bridge.json` zeigt auf einen bereits beendeten alten Host;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame`: Verbindung steht, aber die Authentifizierungsframe der ersten Trame ging nicht hinaus, meist weil der Port von einem anderen Prozess belegt ist;
  - `Handshake failed - no reply from host within 10s`: Token stimmt nicht mit `bridge.json` überein (oder es liegt eine alte Datei vor); `bridge.json` löschen, den Host neu schreiben lassen und beide Seiten neu starten;
- Wenn auf derselben Maschine zwei Hosts laufen: Der später gestartete erkennt, dass die `pid` in `bridge.json` noch lebt, und **überspringt den Bridge-Start**; nur der zuerst gestartete kann sich mit dem Editor verbinden.

**`launch` / `build` hängen**
Diese beiden Tools übergeben Langläufe und liefern ein Task-Handle statt eines Ausführungsergebnisses: Ergebnis mit `get_task_result` abholen, Warteschlange mit `list_executing_tasks` einsehen, Einträge mit `cleanup_tasks` bereinigen. Eine Editor-Kompilierung kann mehrere Minuten dauern; erst prüfen, ob der Task noch in der Warteschlange steht, bevor ein Fehler angenommen wird.

## 4. Probleme mit Tests

**Vorab-Build von `ForgeMindServerTest` schlägt fehl**
Beim Start wird zuerst der **Host** gebaut, danach jedes Plugin-Projekt nacheinander gebaut und nach `<Host-Ausgabeverzeichnis>\plugins\<Pluginname>\` gestaged (das Zielverzeichnis wird vorher geleert, damit alte DLLs nicht doppelt geladen werden); scheitert ein Schritt, endet der Lauf mit Rückgabewert 1, ohne einen einzigen Testfall auszuführen. Erkennungskriterium für ein Plugin ist „das Verzeichnis enthält `*.manifest.json`". Wenn CI frische Artefakte garantiert, lässt sich der gesamte Vorab-Build mit `--NoBuild` überspringen.

**Testlauf-Logs / Ausgaben nicht auffindbar**
Das Laufverzeichnis ist fest auf `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` verdrahtet (Log `test.log`, auch die IR jedes Testfalls landet dort). **Hat die Maschine kein Laufwerk D oder ist D nicht beschreibbar, scheitert dieser Schritt direkt**; dann die Konstante des Laufverzeichnisses im Quellcode ändern oder den Laufwerksbuchstaben anpassen.

**Test bricht per fail-fast ab**
Testfälle sind nach Group gruppiert und laufen innerhalb einer Gruppe aufsteigend nach Order; der erste Fehler stoppt die Gruppe. `launch editor` (Order=0) und `close editor` (Order=int.MaxValue) tragen die Markierung `MustRun` und werden auch beim Filtern einzelner Fälle ausgeführt, damit der Editor korrekt geöffnet und geschlossen wird. Nach der Korrektur die Gruppe mit `ForgeMindServerTest.exe --Test <group>` erneut ausführen.

**Tests benötigen Editor / Beispielprojekt**
Die Fälle unter `Task\UE5_0\` brauchen UE-Editor und Sitzung; reine Datenverarbeitungsfälle (SPK / Scan) laufen in `ForgeMind.PublicTests` ohne Editor-Abhängigkeit.

## 5. Probleme mit Daten / Assets

**`asset`-Lesen schlägt fehl**
Die Versionstabelle für das Offline-Lesen von `.uasset` liegt in `ForgeMind.Assets\UAsset\UAssetVersions.cs`; steht die Version nicht in der Tabelle, schlägt das Parsen fehl, dann muss das Tool aktualisiert oder ein mit passender Engine-Version exportiertes Asset verwendet werden. Das `read_ir` von `asset` auf der Open-Source-Seite kann nur bereits vorhandene IR lesen.

**`.spk` lässt sich nicht laden**
- `ForgeMind.EngineScanner` **akzeptiert keine Kommandozeilenparameter**: Es sucht von seinem eigenen Verzeichnis aufwärts nach `*.sln`, um die Repository-Wurzel zu finden, sucht dann im Repository die Markierungsdatei `engine.spk.log` und schreibt (oder überschreibt) `engine.spk` **im Verzeichnis der Markierungsdatei**; wird die Markierung nicht gefunden, meldet es `no 'engine.spk.log' found under ...` und gibt 1 zurück. „Ausgabepfad manuell angeben" ist damit nicht möglich; wurde der Verzeichnisbaum verschoben, schlägt es fehl;
- Vor dem Schreiben wird eine gleichnamige alte Datei gelöscht, damit sich alte und neue Einträge nicht vermischen;
- Die CRC sichert `Speedy` über Crc32; abgeschnittene oder manipulierte Pakete scheitern an der Prüfung.

## 6. Sonstiges

**Wie Logs eingeschaltet werden**
Alle Ausgaben von `LogManager` (`OpenSource\ForgeMindServer\Compat\Log.cs`) gehen nach stderr, der Kategoriename ist standardmäßig der Typname des Aufrufers (`GetLogger<T>()`), und der Nachrichtentext selbst trägt Präfixe wie `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` zur Unterscheidung der Module; für die Ausgabe auf die Festplatte einen eigenen Sink über `LogManager.Instance.AddSink(...)` anhängen (der Testhost nutzt so einen Datei-Logger für `test.log`). Bridge-seitige Logs finden sich in der Ausgabe `LogForgeMindBridge` des UE-Editors.

**Das `candela`-Tool meldet ein fehlendes Modell**
Die Meldung lautet etwa `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`. Modelle werden **nicht aus dem Netz heruntergeladen**; das Modellpaket muss manuell abgelegt werden, oder `CANDELA_MODEL_DIR` auf das Modellverzeichnis zeigen (Priorität: Tool-Parameter `DirOverride` > `CANDELA_MODEL_DIR` > Verzeichnis neben dem Plugin).

**Fragen zu kommerziellen Fähigkeiten**
Für DSL-Syntax, Autorisierung und Lizenzfragen wenden Sie sich an den Herausgeber; die OpenSource-Version parst keine Lizenz und hat keine Berechtigungsschranke, die Fähigkeiten sind fest offen (siehe `security.md`).

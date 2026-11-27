# ForgeMind-Entwicklungsleitfaden

Für Entwickler, die ForgeMind erweitern möchten: wie man erstellt, debuggt, neue MCP-Tools und neue Engine-Adapter hinzufügt und Tests ausführt. Dieses Dokument basiert auf dem echten Code im **öffentlichen Ausschnitt** (`OpenSource\`, `UEProject\`, `tests\`).

## 1. Projektübersicht

| Projekt | Aufgabe |
|---|---|
| `OpenSource\ForgeMindServer` | MCP-Server-Host: 4 eingebaute Tools, Start der TCP-Bridge, Laden von Plugins |
| `OpenSource\ForgeMind.OfflineEngineKit` | Plugin: Tools für engine / project / project_files / switch_version / launch / build / editor |
| `OpenSource\ForgeMind.Assets` | Plugin: Tool asset (Offline-Lesen von `.uasset`) |
| `OpenSource\ForgeMind.Knowledge` | Plugin: Tool knowledge (Wissenssuche) |
| `OpenSource\ForgeMind.Candela` | Plugin: Tool candela (lokales Candela-Übersetzungsmodell, nur CPU; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | Gemeinsame Klassenbibliothek: BPE-Tokenizer, Korpus-Speicher, Modellpaketformat, CPU-Feature-Erkennung (referenziert vom Candela-Plugin und vom Trainer `Tools/Wick`) |
| `OpenSource\ForgeMind.EngineScanner` | Kommandozeilen-Scanner: Engines auflisten und `.spk` paketieren |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | Scan-Index: Abstraktion, Paketierung, UE-Implementierung (DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | SPK-Paketformat (performante Paketdatei) |
| `tests\ForgeMind.PublicTests` | Öffentliche Unit-Tests (ohne Engine-Abhängigkeit) |
| `tests\ForgeMind.SpkTool` | Kommandozeile für SPK-Lesen / Klassen- und Funktionsabfragen / Namensauflösungs-Arbitrierung / Offline-DSL→IR-Dump (referenziert `Commercial\ForgeMind.Dsl`; da dieses kommerzielle Projekt im öffentlichen Ausschnitt fehlt, nicht eigenständig baubar) |
| `tests\ForgeMindServerTest` | Integrierte Servertests (benötigt UE-Editor) |
| `UEProject\ForgeMind_5_0` | Beispiel-UE-Projekt (5.0–5.8) |

## 2. Erstellen

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Plugin- und Bibliotheksprojekte: siehe contributing.md §3 (die gesamte ForgeMind.sln nicht direkt erstellen, sie enthält Verweise auf kommerzielle Projekte)
```

- Host-Einstiegspunkt: `OpenSource\ForgeMindServer\Program.cs` (HTTP dauerhaft standardmäßig auf `127.0.0.1:8765`, Umschalten mit `--stdio`, Port überschreibbar über `--port` / `FORGEMIND_PORT`).
- Protokollierung: `LogManager`; Tools geben `ToolResult` zurück (Erfolg / Fehler mit Meldung).

## 3. Plugin-Mechanismus und neue MCP-Tools

Der Host enthält nur 4 Tools: `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. Alle weiteren Tools werden von **Plugins im plugins-Verzeichnis** eingefügt:

- Plugin-Verzeichnis: `<Host-Verzeichnis>\plugins\` (überschreibbar über die Umgebungsvariable `FORGEMIND_PLUGINS_DIR`).
- Aufbau eines Plugin-Pakets: In `plugins\<Pluginname>\` liegen die Haupt-DLL, die gleichnamige `.manifest.json` und Abhängigkeiten; im Wurzelverzeichnis abgelegte lose DLLs (manuelles Drop-in) werden ebenfalls unterstützt.
- Der `PluginLoader` des Hosts scannt Plugins → `PluginContext` wird eingefügt (Tool-Tabelle, Engine-Registry, Bridge) → das `OnLoad` des Plugins ruft `RegisterTool` auf und registriert Tools.
- Plugin-Integrität: `PluginIntegrityVerifier` / `PluginSigningKeys` prüfen Plugin-Liste und Signatur; vertrauenswürdige Plugins können Dienste über ServiceOverride erweitern (siehe §7).

Ein neues MCP-Tool hinzufügen:

1. Den Vertrag `ITool` implementieren (`OpenSource\ForgeMindServer\Compat\ITool.cs`):
   - `Name` / `DisplayName`: Tool-Name und Anzeigename;
   - `Description`: Beschreibung für KI-Clients;
   - `GetParameterSchema()`: Parameterdeklaration im Stil eines JSON Schema;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)`: gibt `ToolResult` zurück.
2. Ein neues Plugin-Projekt anlegen (oder in ein bestehendes Plugin wie OfflineEngineKit einfügen), `IPlugin` implementieren und in `OnLoad` `RegisterTool` aufrufen.
3. Im selben Verzeichnis die gleichnamige `.manifest.json` ablegen (Plugin-Beschreibung / Abhängigkeitsdeklaration).
4. Werden Fähigkeiten auf Engine-Seite benötigt, die Anfrage über Bridge-Kommandos senden und den Command-Handler auf Adapter-Seite implementieren (siehe §5).
5. Testfälle schreiben (§6) und `tools-reference.md` aktualisieren.

## 4. Einen neuen Engine-Adapter hinzufügen

ForgeMind übernimmt enginespezifische Logik in „Adaptern"; ein neuer Adapter folgt demselben Bridge-Protokoll (4-Byte-Längenpräfix + JSON-Umschlag, siehe `api-reference.md`):

1. Bridge-Client implementieren: `%USERPROFILE%\.forgemind\bridge.json` lesen, um Discovery und Authentifizierung abzuschließen, dann Verbinden → Handshake → Nachrichtenschleife.
2. Whitelist-Handler nach Kommandonamen registrieren; alle Kommandos laufen im Hauptthread der Engine (bei UE: im Game-Thread).
3. Fähigkeiten auf Engine-Seite implementieren (Asset-Lese-/-Schreibzugriff, Projektoperationen usw.) und auf die Rückgaben der Server-Tools abbilden.
4. Testfälle und Dokumentation für diese Engine ergänzen.

Die aktuelle erste Implementierung ist der UE-Adapter `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\` (Editor-Modul-Plugin, Bridge-Client + IR-Applier).

## 5. Bridge-Kommandos auf Engine-Seite (aktuelle UE-Implementierung)

- Das Adapter-Plugin `ForgeMindForUE` enthält den Bridge-Client; Command-Handler laufen im Game-Thread.
- Asset-Operationen können die IR-Domänen-Handler im Plugin wiederverwenden, um doppelte Editor-Logik zu vermeiden.
- Debugging: Kategorie `LogForgeMindBridge` im UE-Editor-Log; bei Verbindungsabbruch Wiederverbindung mit exponentiellem Backoff.

## 6. Tests ausführen

### Öffentliche Unit-Tests (ohne Editor)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

Abgedeckt sind SPK-Paketierung als Roundtrip, SPK mit mehreren Versionen, Scan-Datenanbieter usw. (`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### Integrierte Servertests (benötigen UE-Editor + Beispielprojekt)

```powershell
# Standard: Host und Plugins vorbauen und in das plugins-Verzeichnis stagen, dann Host starten, Plugins laden, alle ITestCase per Reflection ausführen
ForgeMindServerTest.exe

# Filtern: nach Gruppe + Reihenfolge
ForgeMindServerTest.exe [group] [order]          # oder --Test [group] [order]
# Vorbau überspringen
ForgeMindServerTest.exe --NoBuild
```

Mechanik:

- Vorbau: Zuerst wird `ForgeMindServer.csproj` gebaut, dann werden Plugin-Projekte mit gleichnamiger `.manifest.json` unter `ForgeMind.*` ermittelt, einzeln gebaut und nach `<Einstiegsverzeichnis>\plugins\<Pluginname>\` gestagt.
- Ausführung: `ITestCase` wird per Reflection ermittelt und nach `Group` / `Order` sortiert, **fail-fast**; auch „Editor starten / Editor schließen" sind normale Testfälle (`Order=0` startet, `Order=int.MaxValue` schließt), und dieselbe Gruppe teilt sich die Sitzung.
- Testfälle rufen Tools direkt über `ITool.Execute` auf (nicht über das MCP-Protokoll); das Tool kommuniziert intern über die Bridge mit UE.
- Ausgabe: Nach dem Lauf werden ein JSON-Bericht und eine lesbare Zusammenfassung ausgegeben (Ausgabeverzeichnis siehe Hinweis im Lauf).
- Testassets: über 30 `Blueprint_*_Tests.cs` unter `Task\UE5_0\` (Blueprint-Bereiche: Variablen / Funktionen / Events / Materialien / Makros / Interfaces usw.) + `Task\Base\Engine_List_Tests.cs`; `BlueprintTestHelper` kapselt Bridge-Kommandos, Textverteilung und IR-Snapshot-Vergleich (Schutz vor versehentlichen Änderungen).

> Hinweis: Testfälle mit „Textpfaden (DSL)" hängen von kommerziellen DSL-Fähigkeiten ab; die integrierten Tests des öffentlichen Ausschnitts konzentrieren sich auf den Bridge-Kommando-Pfad, maßgeblich sind die tatsächlichen Testfälle unter `Task\` im Ausschnitt.

## 7. Autorisierung und kommerzielle Fähigkeiten (Überblick)

- Standard ist `OpenAuthorizationService` (`ForgeMindServer\Authorization\Open\`): feste Community-Fähigkeiten, es wird keine license-Datei ausgewertet.
- Kommerzielle Autorisierung ersetzt die Implementierung von `IAuthorizationService` über ServiceOverride im Plugin-Manifest (im Host `ApplyServiceOverride`). Der öffentliche Ausschnitt enthält dieses kommerzielle Plugin nicht und behält nur den Ersetzungsmechanismus bei (der Host kennt den Begriff „kommerziell" nicht und ersetzt ausschließlich nach abstraktem Typ).

## 8. Kodierungsrichtlinien

- Kopfkommentare enthalten die SPDX-Lizenzkennung und den Copyright-Hinweis (Apache-2.0).
- Keine Referenzen auf kommerzielle Module; neue Plugins halten die Ausschnittsgrenzen aus `contributing.md` ein.

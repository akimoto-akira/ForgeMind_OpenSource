# ForgeMind Außendarstellung

## Einleitung in einem Satz

ForgeMind ist eine Plattform zur Steuerung von Spiel-Engines mit MCP als Schnittstelle: Projektverwaltung, Asset-Lesen und Start-/Build-/Editor-Operationen von Unreal Engine werden für KI-Clients geöffnet, sodass die KI die Engine wie ein Werkzeug bedient.

## Zentrale Highlights

- **MCP-nativer Zugang**: Standard-MCP-Protokoll; `POST /mcp` läuft über JSON-RPC, `GET /sse` + `POST /messages` über eine SSE-Sitzung, zusätzlich gibt es einen `--stdio`-Modus für Clients ohne HTTP-Unterstützung. Standard ist `127.0.0.1:8765`; gängige KI-Clients sind mit einer Zeile Konfiguration verbunden.
- **Der Open-Source-Zuschnitt lässt sich selbst bauen**: Das öffentliche Repository enthält den vollständigen Quellcode des Hosts, der 5 Open-Source-Plugins (`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), der gemeinsamen Bibliotheken (`Candela.Core`, die `Scan`-Reihe, `Speedy`), des UE-Adapter-Plugins und des Testprojekts – zum Selbstbauen, lokalen Debuggen und Erweitern. Die Quellcode-Köpfe tragen einheitlich `LicenseRef-Proprietary`, das License-Kapitel der Repository-README lautet `Proprietary — See LICENSE`; es ist **nicht Apache-2.0**, Weitergabe und kommerzielle Nutzung richten sich nach den Lizenzbedingungen des Herausgebers.
- **Engine-Adapter-Architektur**: Host und Engine sind über eine lokale TCP-Bridge entkoppelt; ein Bridge-Frame ist ein generisches Protokoll aus „4 Byte Länge + JSON", die Host-Seite hängt von keinem Engine-Typ ab. Auf UE-Seite gibt es ein eigenständiges Plugin (`Plugins/ForgeMindForUE`, ein einziges Editor-Modul, in dem auch die Blueprint-IR-Extraktion implementiert ist).
- **Zurückhaltendes, zuschneidbares Tool-Set**: Der Host enthält nur 4 eingebaute Laufzeit-Steuerungswerkzeuge (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`); die übrigen 10 (`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`) werden sämtlich von Plugins injiziert – ins Verzeichnis gelegt wirken sie, entfernt sind sie offline.
- **Offline-Asset-Lesen**: `.uasset` lässt sich ohne geöffneten Editor analysieren (`ForgeMind.Assets` bringt eine eigene Lese-/Schreibimplementierung mit), und über `read_ir` des `asset`-Tools lässt sich die Blueprint-IR direkt lesen; Scan-Ergebnisse werden als SPK-Pakete auf die Festplatte geschrieben und für die Wissenssuche wiederverwendet.
- **Lokale CPU-Übersetzung** (`candela`-Tool): Die drei Aktionen `inspect` / `tokenize` / `translate` laufen auf der lokalen CPU; das Modellverzeichnis wird in der Reihenfolge `DirOverride` → `CANDELA_MODEL_DIR` → Plugin-Verzeichnis ermittelt, es wird nichts aus dem Netz heruntergeladen.

## Kommerzielle Version (ein Satz)

Die kommerzielle Version bietet auf Basis von OpenSource die DSL-Asset-Generierung (Erzeugung von Engine-Assets aus für Menschen lesbarem Text), kommerzielle Autorisierungsfähigkeiten und Enterprise-Support; zu DSL-Syntaxdetails und Lizenzierung wenden Sie sich bitte an den Herausgeber.

## Außenkommunikative Disziplin

- Keine Zusagen zu nicht veröffentlichten Funktionen; maßgeblich ist die Roadmap in `roadmap.md`.
- Keine Herabsetzung vergleichbarer Werkzeuge; keine Offenlegung der internen Implementierung kommerzieller Module (Autorisierungsalgorithmen, interne IR-Regeln der DSL usw.).
- Bei Fragen zum Quellcodeverhalten gilt stets der öffentliche Zuschnitt; unklare Punkte werden mit „zu bestätigen" markiert.

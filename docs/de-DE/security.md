# ForgeMind Sicherheit

Dieses Dokument beschreibt das Sicherheitsdesign und Nutzungsempfehlungen im öffentlichen Zuschnitt.

## 1. Grenzen der lokalen Kommunikation

- **Der HTTP-Modus lauscht nur auf Loopback**: `McpHttpServer` registriert fest `http://127.0.0.1:{port}/` (Standard `8765`, überschreibbar mit `--port` / `FORGEMIND_PORT`), Endpunkte sind ausschließlich `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp` (SSE), `POST /messages`. **Dieser Kanal hat keinerlei Token-/API-Key-Prüfung**; seine Grenze hängt allein an der Bindung an Loopback. Wird er über einen Reverse-Proxy oder Portweiterleitung nach außen gereicht, ist das gleichbedeutend damit, die Steuerung der lokalen Engine öffentlich freizugeben.
- **Die Bridge ist lokales TCP**: Der Host `ForgeMindServerBridgeServer` bindet nur an `127.0.0.1`, der Port wird vom System dynamisch vergeben (keine Konstante); die Discovery-Information wird in `%USERPROFILE%\.forgemind\bridge.json` geschrieben und vom Engine-Adapter gelesen, der dann den Handshake durchführt.
- **Bridge-Zugangsdaten**: Das `token` in `bridge.json` dient dem Handshake der ersten Trame, `reserve2` ist die verschlüsselte Menge von 20 Anfrage-Tokens (bei Anfragen im Feld `rt` mitgeführt; nicht im Pool ⇒ Ablehnung); `reserve1`/`reserve2` sind mit AES-128-CBC/PKCS7 verschlüsselt, der Schlüssel wird aus den ersten 16 Bytes des SHA-256 des Maschinencodes abgeleitet und **im Klartext im Feld `reserve3` derselben Datei abgelegt** – die Datei ist daher nicht als geheim zu betrachten, und ihr Löschen setzt keinen Zustand zurück (auf derselben Maschine lässt sich der Schlüssel erneut ableiten und die in `reserve1` festgehaltene Erststartzeit entschlüsseln).
- **Die Bridge gehört einem einzigen Host**: Vor dem Start der Bridge prüft der Host die `pid` in `bridge.json`; existiert bereits ein lebender Host, wird nur gewarnt und der Bridge-Start übersprungen (`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`), damit nicht zwei Hosts um dieselbe Adapterverbindung konkurrieren.
- **Grenzen für Frames und Sitzungen**: Das Frame-Limit der Bridge `MaxFrameBytes` = 16MB, Überschreitung wird direkt abgelehnt; eine Sitzung ohne Aktivität wird nach 90 s verworfen (`[Bridge] Dropping silent session`). Der Frame-Inhalt selbst ist **nicht verschlüsselt**, es gibt nur Längenpräfix + JSON.
- Bitte den Server-Port nicht ins öffentliche Netz freigeben; für den Fernzugriff das Ganze in ein vertrauenswürdiges Netz stellen und über einen sicheren Kanal (etwa einen SSH-Tunnel) weiterleiten.

## 2. Plugin-Integrität

- Der Host ruft beim Laden jeder DLL `PluginIntegrityVerifier.Verify(manifest, dllBytes)` auf, das Ergebnis hat vier Zustände:

| Zustand | Auslösebedingung | Verhalten des Hosts |
|---|---|---|
| `Trusted` | Manifest vorhanden, `PayloadHash` stimmt mit dem SHA-256 der DLL überein, `Signature` wird von einem vertrauenswürdigen öffentlichen Schlüssel verifiziert | wird geladen, Log `integrity verified (Trusted)` |
| `Development` | kein Manifest, oder das Manifest deklariert keine `Signature` | wird geladen (offenes Vertrauen, nur Logeintrag) |
| `IntegrityMismatch` | `PayloadHash` stimmt nicht mit dem tatsächlichen DLL-Inhalt überein | **Laden verweigert**: `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | `Signature` deklariert, aber kein vertrauenswürdiger öffentlicher Schlüssel kann sie verifizieren | **Laden verweigert**: `signature could not be verified by any trusted public key` |

- Die vertrauenswürdigen öffentlichen Schlüssel stammen aus `plugin-signing-trusted.keys` neben der Host-Executable (eine Base64-kodierte öffentliche RSA-DER-Schlüssel pro Zeile, `#`-Kommentare und Leerzeilen werden ignoriert); die Datei wird nicht versioniert, sondern vom offiziellen Distributionsprozess bereitgestellt. **Fehlt die Datei oder ist sie leer, ist die Liste leer, alle Plugins landen im `Development`-Zweig und die Signaturprüfung wird faktisch übersprungen** – das ist der normale Zustand einer Community-/Selbstbau-Bereitstellung, bedeutet aber, dass „Signaturprüfung bestanden" nicht als Standardvoraussetzung gelten darf.
- Die signierten Daten decken nicht nur den Hash ab: `BuildSignPayload` setzt die Identitätsfelder des Manifests (ModuleId / PublisherId / Version / Capabilities / Kompatibilitätsbereiche) und `PayloadHash` zu einer kanonischen Zeichenfolge zusammen und signiert diese; diese Felder können daher nicht einzeln verfälscht werden (Algorithmus: RSA PKCS#1 v1.5 + SHA-256).
- Bereitstellungsformen von Plugins: lose DLLs im Wurzelverzeichnis `plugins\` (manuell hineinkopiert) und Pakete in Unterverzeichnissen `plugins\<Paketname>\` (Haupt-DLL + gleichnamige `.manifest.json` + Abhängigkeiten, vom Staging des Testhosts erzeugt) werden beide geladen; `PluginLoader` durchsucht in einem Durchgang nur die oberste Ebene eines Verzeichnisses, `EnsurePluginsLoaded()` läuft durch die einzelnen Paketverzeichnisse. `FORGEMIND_PLUGINS_DIR` kann das Wurzelverzeichnis überschreiben. Fehler beim Parsen des Manifests, beim Laden von Typen und fehlende Abhängigkeiten führen nur zum Überspringen des betreffenden Pakets (Log mit Präfix `[Plugins]`) und unterbrechen den Host nicht.
- Von Plugins injizierte Tools laufen **im selben Prozess wie der Host**; Plugin-Code entspricht damit den Rechten des Host-Codes. Bitte nur Plugins vertrauenswürdiger Herkunft installieren (aus dem öffentlichen Zuschnitt selbst gebaut oder offiziell veröffentlicht).

## 3. Autorisierungsmodell

**Öffentlich darstellbare Sicherheitsmechanismen**:
- `IAuthorizationService`: Abstraktion des Autorisierungseingangs des Hosts, Standardimplementierung ist `OpenAuthorizationService` (Community-Fähigkeit, **gibt für jede capability direkt „erlaubt" zurück**, parst keine Lizenzdatei und erzeugt keine Testlizenz). Der Eingang ist als `ForgeMindServerHost.Authorization` exponiert und die einzige Stelle, an der der Host entscheidet, „ob eine Fähigkeit erlaubt ist".
- Vertrauenswürdiges ServiceOverride: Plugins können im `serviceOverrides` des Manifests Host-Dienste nach abstraktem Typ ersetzen; der Host selbst kennt den Begriff „kommerziell" nicht und ersetzt nur nach Typ. Schlägt nach dem Anwenden `OnLoad` fehl, rollt `PluginLoader` die bereits wirksame Ersetzung zurück.
- **Der Austausch sicherheitskritischer Dienste erfordert zwei Bedingungen**: Der Austausch von `IAuthorizationService` setzt zugleich ① voraus, dass die `ModuleId` des Manifests in der `SecurityOverrideAllowlist` steht (derzeit nur `ForgeMind.Authorization.Commercial`) und ② dass der Integritätszustand `Trusted` ist (Signatur durch vertrauenswürdigen öffentlichen Schlüssel verifiziert). Ein unsigniertes Plugin, das nur die ModuleId fälscht, wird abgelehnt (Log `ServiceOverride denied`).
- Plugin-Identitätsprüfung und Manifest-Validierung: siehe §2 (`PluginIntegrityVerifier` / `PluginSigningKeys`).
- Bridge-Verbindungsauthentifizierung: Der Adapter führt über `bridge.json` die lokale Discovery und den `token`-Handshake der ersten Trame durch; Folgeanfragen führen das Anfrage-Token `rt` mit (siehe §1).

**Kommerzielle Autorisierung**: Der Core stellt die Abstraktion `IAuthorizationService` und den Mechanismus für vertrauenswürdiges ServiceOverride bereit. Die kommerzielle Autorisierungsimplementierung ist ein Closed-Source-Plugin; konkretes Autorisierungsprotokoll, Ausstellung, Verifikation und Bindungslogik gehören nicht zum öffentlichen Zuschnitt.

## 4. Tool-Berechtigungen

- **Im Open-Source-Zuschnitt gibt es keine Berechtigungsschranke auf Tool-Ebene**: `ServerPermissionChecker.RequirePermission` in den Plugins gibt durchweg `null` zurück (also „keine Sperre"); der Zugang zu einem Tool wird faktisch von der Implementierung des `ITool` selbst bestimmt – ob Parameter geprüft, Pfade eingeschränkt oder eine verbundene Engine verlangt wird.
- Für die Ende-zu-Ende-Isolation gibt es nur drei Mittel: Loopback-Bindung (§1), Plugin-Integrität (§2), `IAuthorizationService` (§3, im Open-Source-Standard durchlässig). Daher gilt: **Ein Prozess, der Anfragen an den MCP-Client senden kann, kann faktisch die lokale Engine steuern**.
- Tool-Ausnahmen werden in der MCP-Schicht abgefangen: Die HTTP-Endpunkte antworten einheitlich mit `500 Internal server error` (reiner Text, ohne Stacktrace), Details gehen ins Log (Präfixe `[MCP]` / `[Bridge]` / `[Plugins]`); Fehler des Tools selbst werden über `ToolResult` strukturiert zurückgegeben.

## 5. Nutzungsempfehlungen

- Den MCP-Port nur vertrauenswürdigen Clients öffnen: Der HTTP-Kanal hat keine Authentifizierung, ein Client besitzt Engine-Steuerungsfähigkeiten, was lokalen Administratorrechten gleichkommt.
- `bridge.json` enthält `token`, die Menge der Anfrage-Tokens und den **AES-Schlüssel im Klartext** (`reserve3`) und ist als lokales Zugangsdatum zu behandeln: auf gemeinsam genutzten Rechnern nicht für nicht vertrauenswürdige Prozesse zugänglich machen und nicht auf andere Rechner kopieren (der Schlüssel wird aus dem lokalen Maschinencode abgeleitet und ist nach einem Rechnerwechsel ungültig).
- Wenn mehrere Benutzer denselben Windows-Rechner nutzen, auf die Zugriffsrechte von `%USERPROFILE%\.forgemind\` achten und bedenken, dass jeder Prozess die dortigen Discovery-Dateien lesen kann.
- Bei der offiziellen Distribution die vertrauenswürdigen öffentlichen Schlüssel über `plugin-signing-trusted.keys` bereitstellen, sonst ist die Signaturprüfung praktisch abgeschaltet; in Selbstbau-Umgebungen unbedingt nur selbst geprüfte Plugins ablegen.
- Plugins, Host und Beispielprojekt aktuell halten, um Sicherheitskorrekturen zeitnah zu erhalten.
- Sicherheitsprobleme bitte über den Kanal des Herausgebers melden und Details zu nicht behobenen Schwachstellen nicht öffentlich machen.

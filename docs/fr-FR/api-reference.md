# Référence API ForgeMind

Ce document décrit la partie publique des interfaces exposées par ForgeMind : intégration au protocole MCP, protocole de pont, contrats d'outils et mécanisme des tâches longues. Les capacités commerciales (DSL) ne sont présentées qu'en synthèse au §6.

## 1. Intégration MCP

- **Mode HTTP** (par défaut) : `http://127.0.0.1:8765/mcp`, Streamable HTTP (`POST /mcp` pour les requêtes, `DELETE /mcp` pour fermer la session), avec conservation du chemin de compatibilité HTTP+SSE de l'ancienne version (`GET /sse`, `GET /mcp` comme repli SSE). Le processus hôte est persistant, ce qui permet à une même instance de servir plusieurs sessions clientes.
- **Mode stdio** : `ForgeMindServer.exe --stdio`, JSON-RPC 2.0 délimité par des retours à la ligne, spawn-per-client (`Mcp\McpStdioServer.cs`).
- Priorité des ports : `--port N` > variable d'environnement `FORGEMIND_PORT` > valeur par défaut `8765` (`Program.cs`). L'adresse d'écoute est fixée à `127.0.0.1`.
- Version du protocole : `2025-06-18` (si le client transmet `protocolVersion`, sa valeur est reprise telle quelle ; à défaut, cette constante est utilisée).

Méthodes JSON-RPC implémentées (`Mcp\McpRequestHandler.cs`) :

| Méthode | Comportement |
|---|---|
| `initialize` | Renvoie `protocolVersion`, `capabilities.tools.listChanged=false` et `serverInfo` (nom `ForgeMindServer`, version issue de l'assembly) |
| `ping` | Renvoie un résultat vide |
| `tools/list` | Renvoie un à un `name` / `description` / `inputSchema`, `inputSchema` étant fourni par `ITool.GetParameterSchema()` |
| `tools/call` | Localise l'outil selon `params.name` et l'exécute |

- Une **notification** sans `id` est seulement exécutée, sans résultat renvoyé ; une méthode inconnue avec `id` renvoie `-32601 Method not found` ; une exception d'exécution d'outil renvoie `-32603 Internal error`.

## 2. Contrat des outils

Les outils du serveur implémentent une interface unifiée (`OpenSource\ForgeMindServer\Compat\ITool.cs`) :

- `Name` : nom unique de l'outil (utilisé comme nom de fonction dans les requêtes de l'IA) ;
- `Description` : texte explicatif destiné aux clients d'IA ;
- `GetDisplayName()` : renvoie un nom d'affichage localisé selon la langue ;
- `GetParameterSchema()` : déclaration des paramètres, renvoie un `Dictionary<string, object>` dont le niveau supérieur doit être `"type": "object"` ;
- `Execute(Guid callerId, Dictionary<string, object> parameters)` : exécution synchrone renvoyant un `ToolResult` (résultat de succès ou message d'échec, voir `Compat\ToolResult.cs`).

Déroulement d'un appel : `tools/call` du client → localisation de l'`ITool` par l'hôte → validation des paramètres → `Execute` → renvoi du résultat. L'hôte ne transforme pas `tools/call` en appel asynchrone : il promeut les appels lents en tâches longues selon un seuil de délai d'attente (voir §4). Les outils faisant appel aux capacités côté moteur envoient leurs commandes via le pont TCP.

## 3. Protocole de pont (hôte ↔ adaptateur de moteur)

- Transport : TCP local (écoute sur `127.0.0.1`, port attribué dynamiquement par le système) ; format de trame = préfixe de longueur de 4 octets + enveloppe JSON (`BridgeMessage`, voir `Bridge\BridgeMessage.cs` / `FrameCodec.cs`).
- Découverte et authentification : l'hôte écrit `port` / `token` / `reserve1` / `reserve2` / `reserve3` (clé AES) / `pid` / `hostVersion` dans `%USERPROFILE%\.forgemind\bridge.json` ; le plugin compagnon côté moteur (`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE`, `ForgeMindBridgeClient.cpp`) lit ce fichier, se connecte → poignée de main → boucle de messages. Le fichier de découverte est supprimé à l'arrêt du service.
- Sémantique des commandes : la requête contient un nom de commande et des paramètres ; le serveur route vers l'implémentation d'adaptateur correspondante ; la réponse contient un code d'état, un message et des données. Les commandes côté moteur s'exécutent sur le thread principal du moteur (game thread d'UE).
- Cycle de vie : l'hôte écoute le pont dès son démarrage ; après une déconnexion, le plugin compagnon se reconnecte avec un backoff exponentiel (à partir de 1 s, doublé à chaque tentative, plafonné à 60 s) ; les sessions sont associées au chemin du projet (`GetSessionByProject`), ce qui permet de localiser le processus d'éditeur par projet.

## 4. Mécanisme des tâches longues

- Un appel synchrone attend le résultat dans la limite de `CommandTimeoutMs` de `McpSettingsManager` (30000 ms par défaut ; les applications DSL par lots utilisent un seuil plus long) ; **au dépassement du délai, l'appel est automatiquement promu en tâche longue** : un `taskId` est immédiatement renvoyé à l'IA tandis que l'hôte continue d'attendre en arrière-plan et consigne l'état du résultat.
- Outils intégrés associés :
  - `get_task_result` : consulter le résultat d'une tâche par `taskId` ;
  - `list_executing_tasks` : lister les tâches en cours ;
  - `cleanup_tasks` : nettoyer les enregistrements des tâches terminées.
- Les enregistrements de tâches longues sont gérés par `LongTaskManager` (`LongTaskManager.cs` / `LongTaskTools.cs`), avec notamment une limite de concurrence, l'association du PID du moteur par projet et le marquage des échecs.
- Côté IA, on ne transmet que le chemin du projet, jamais le PID ; l'hôte retrouve le PID de l'éditeur via la session de pont.

## 5. Outils intégrés (fournis par l'hôte, sans plugin)

| Outil | Description |
|---|---|
| `settings` | Lire et écrire les paramètres du serveur (`McpSettingsManager`, persistance immédiate des modifications) |
| `get_task_result` | Consulter le résultat d'une tâche longue |
| `list_executing_tasks` | Voir les tâches en cours |
| `cleanup_tasks` | Nettoyer les enregistrements de tâches |

La liste complète des outils injectés par les plugins figure dans `tools-reference.md`.

## 6. Capacités commerciales (DSL, synthèse)

- OpenSource fournit les **contrats de base de l'extension DSL** (interfaces abstraites telles que `ParserFactory` / `ITranslator` / `TranslatorRegistry` / `IIrConverter` / `IrConverterRegistry` / `DiagnosticReporter`, qui restent utilisables publiquement) ; l'implémentation concrète de la syntaxe DSL, le Parser, le Translator, les règles d'IR et la logique de génération d'assets relèvent de Commercial et ne sont pas publiés avec OpenSource.
- Les outils DSL sont injectés par un plugin commercial ; les noms et API concrets sont définis par la documentation de la version commerciale ; la liste d'outils d'OpenSource ne contient aucun outil DSL.

| Capacité | Attribution |
|---|---|
| Interfaces d'extension DSL | OpenSource ✅ |
| Parser DSL | Commercial 🔒 |
| Translator DSL | Commercial 🔒 |
| Règles d'IR | Commercial 🔒 |
| Logique de génération d'assets | Commercial 🔒 |

## 7. Notes de compatibilité

- Le format de trame du protocole de pont et les schémas d'outils font foi dans ce document ; tout changement destructif fera l'objet d'une note de migration préalable.

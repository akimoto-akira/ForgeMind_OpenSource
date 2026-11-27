# Dépannage de ForgeMind

Problèmes courants et solutions (fondés sur les mécanismes réels du slice public).

## 1. Échec de compilation

**La compilation de l'ensemble de `ForgeMind.sln` échoue**
Le `ForgeMind.sln` actuel n'enregistre que les projets de `OpenSource\` (hôte, Speedy, la trilogie Scan, EngineScanner, Candela, Candela.Core), `tests\` (ForgeMindServerTest, PublicTests, SpkTool) et `Tools\` (série Website, VideoCut, Wick, EngineSource), **sans aucune référence à des projets Commercial** : « projet commercial introuvable » n'est donc plus une cause d'échec. Pour seulement valider l'hôte et la chaîne d'outils, une compilation projet par projet selon `contributing.md` §3 est plus rapide et permet de localiser une erreur de compilation sur un projet unique.
> Remarque : la mention de `contributing.md` selon laquelle « la sln contient des références à des projets commerciaux, ne compilez pas toute la sln » n'est plus conforme au contenu actuel de la sln (cette vérification ne corrige que le présent fichier, `contributing.md` n'a pas été modifié).

**La compilation de l'adaptateur C++ côté UE échoue**
`UEProject\ForgeMind_5_0\...\Plugins\ForgeMindForUE` est un module C++ UE, **hors de la sln** : il doit être compilé avec l'UBT / l'éditeur d'UE 5.x ; le traiter avec `dotnet build` échouera nécessairement.

**Après la compilation d'un plugin, l'hôte ne voit toujours aucun outil**
- Les artefacts doivent être placés dans `plugins\` sous le répertoire du processus hôte : `plugins\<nom du paquet>\<nom du paquet>.dll` + `.manifest.json` homonyme + dépendances (norme de staging), ou bien déposer directement la DLL et son manifest homonyme à la racine de `plugins\` ;
- Le chargement **ne parcourt qu'un seul niveau** : les DLL isolées à la racine de `plugins\` sont chargées, chaque sous-répertoire direct de `plugins\` est chargé comme un paquet de plugin complet, mais **les DLL situées dans des sous-répertoires plus profonds d'un paquet ne sont pas détectées** ;
- Observez le préfixe `[Plugins]` dans les logs : `Plugin directory not found, skipping scan` / `contains no DLLs` signale un répertoire normalement ignoré ; `Refusing to load ... manifest corrupt` / `PayloadHash does not match` / `signature could not be verified` signale un refus de la vérification d'intégrité ; `Failed to load ...` signale un échec du chargement du type ou d'une dépendance. À la fin de chaque analyse, l'hôte imprime `[Plugins] Scan complete: ... — N DLL(s), M plugin(s) loaded`, ce qui permet de réconcilier le nombre réellement chargé ; l'échec d'un paquet est simplement ignoré et n'interrompt pas l'hôte ;
- Les plugins sont chargés une seule fois au démarrage du processus par `EnsurePluginsLoaded()` : **le rechargement à chaud n'est pas pris en charge**, tout plugin modifié impose un redémarrage de l'hôte.

## 2. Problèmes de démarrage du serveur

**Port déjà utilisé**
L'écoute par défaut se fait sur `127.0.0.1:8765` ; en cas d'occupation, le serveur affiche `[ForgeMindServer] Cannot listen on port {port}: {message} (already in use?)` et se termine avec le code de sortie 1.
Solution : changer de port, selon la priorité `--port N` > variable d'environnement `FORGEMIND_PORT` > 8765 par défaut ; mettre à jour l'adresse côté client en conséquence.

**Le client ne se connecte pas / tools/list est vide ou ne contient que les outils intégrés**
- Les logs d'un démarrage réussi sont cette paire : `[ForgeMindServer] Listening on http://127.0.0.1:<port>/mcp` et `[ForgeMindServer] Server is ready and waiting for connections.` ; sans ces deux lignes, le processus n'a pas démarré (ou a démarré en mode stdio) ;
- L'URL du client doit être `http://127.0.0.1:<port>/mcp` (JSON-RPC via `POST /mcp`, SSE via `GET /sse`, messages montants via `POST /messages`) ;
- **Seulement 4 outils (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) = les plugins ne sont pas chargés**, voir la section précédente ;
- Pour un client qui ne comprend que la sémantique stdio, ajoutez `--stdio` au démarrage de l'hôte (le mode par défaut est désormais un service HTTP résident, un processus par client n'est plus lancé).

**Les logs polluent le canal de protocole et font échouer l'analyse côté client**
Tous les logs de l'hôte vont sur **stderr** (stdout est réservé au JSON-RPC MCP) : c'est une conception volontaire. Rediriger les logs vers stdout casse directement les trames du protocole.

## 3. Problèmes de connexion moteur / pont

**L'éditeur est ouvert, mais l'outil signale « moteur non connecté / pont indisponible »**
- Vérifiez que le plugin `ForgeMindForUE` est activé dans le projet (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\`, module Editor unique) ;
- Le fichier de découverte est écrit par l'**hôte** dans `%USERPROFILE%\.forgemind\bridge.json` (champs : `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`). L'adaptateur lit toujours ce chemin fixe (`ForgeMindBridgeClient.cpp` utilise `FPaths::Combine(UserProfile, ".forgemind", "bridge.json")`) ; si l'hôte n'a jamais démarré, ou si le fichier a été supprimé, l'adaptateur attend indéfiniment ;
- Au démarrage l'adaptateur n'imprime que `Bridge client started - will connect to the ForgeMind host when it publishes bridge.json` et ne se connecte qu'après le démarrage de l'hôte ; en cas de déconnexion, la reconnexion suit un backoff exponentiel (à partir de 1 s, doublé, plafonné à 60 s), catégorie de log `LogForgeMindBridge` ;
- Logs courants et signification :
  - `Connect to 127.0.0.1:<port> failed - error <code>` : l'hôte n'est pas démarré, ou `bridge.json` pointe vers un ancien hôte déjà terminé ;
  - `Handshake failed - could not send auth frame` / `could not send handshake frame` : la connexion est établie mais la trame d'authentification initiale n'a pas pu être émise, généralement parce que le port est occupé par un autre processus ;
  - `Handshake failed - no reply from host within 10s` : le token ne correspond pas à `bridge.json` (ou fichier résiduel obsolète) ; supprimez `bridge.json` pour que l'hôte le réécrive, puis redémarrez les deux côtés ;
- Deux hôtes sur la même machine : le second détecte que le `pid` de `bridge.json` est toujours vivant et **saute le démarrage du pont** ; seul le premier démarré peut se connecter à l'éditeur.

**`launch` / `build` restent bloqués**
Ces deux outils soumettent des tâches longues et renvoient un handle de tâche plutôt qu'un résultat d'exécution : utilisez `get_task_result` pour obtenir le résultat, `list_executing_tasks` pour consulter la file et `cleanup_tasks` pour nettoyer les enregistrements. La compilation dans l'éditeur peut durer plusieurs minutes : vérifiez d'abord que la tâche est toujours dans la file avant de conclure à une panne.

## 4. Problèmes de tests

**La précompilation de `ForgeMindServerTest` échoue**
Au démarrage, l'**hôte** est compilé, puis chaque projet de plugin est compilé et stagé dans `<répertoire de sortie de l'hôte>\plugins\<nom du plugin>\` (le répertoire cible est d'abord vidé pour éviter le double chargement d'anciennes DLL) ; l'échec d'une étape termine immédiatement avec le code 1, sans exécuter un seul cas. Le critère d'identification d'un plugin est « le répertoire contient un `*.manifest.json` ». Lorsque la CI garantit des artefacts à jour, `--NoBuild` permet de sauter toute la précompilation.

**Logs / sorties d'exécution des tests introuvables**
Le répertoire d'exécution est figé à `d:\ForgeMind\TestRuns\<yyyyMMdd_HHmm>\` (log `test.log`, et écriture de l'IR de chaque cas dans ce même répertoire). **Sur une machine sans lecteur D, ou si le lecteur D n'est pas accessible en écriture, cette étape échoue directement** : il faut modifier la constante du répertoire d'exécution dans le code source ou ajuster la lettre de lecteur.

**Interruption fail-fast des tests**
Les cas sont regroupés par Group et exécutés par Order croissant dans chaque groupe, le premier échec arrêtant le groupe. `launch editor` (Order=0) et `close editor` (Order=int.MaxValue) portent la marque `MustRun` et s'exécutent même avec un filtre sur un cas unique, garantissant l'ouverture et la fermeture correctes de l'éditeur. Après correction, relancez le groupe avec `ForgeMindServerTest.exe --Test <group>`.

**Les tests dépendent de l'éditeur / du projet d'exemple**
Les cas de `Task\UE5_0\` nécessitent l'éditeur UE et une session ; les cas de traitement de données pures (SPK / scan) s'exécutent dans `ForgeMind.PublicTests`, sans dépendance à l'éditeur.

## 5. Problèmes de données / d'assets

**Échec de lecture par `asset`**
La table des versions pour la lecture hors ligne des `.uasset` se trouve dans `ForgeMind.Assets\UAsset\UAssetVersions.cs` ; une version absente de la table fait échouer l'analyse : il faut mettre à jour l'outil ou utiliser un asset exporté par une version de moteur correspondante. Côté open source, `read_ir` de `asset` ne peut lire qu'un IR existant.

**`.spk` impossible à charger**
- `ForgeMind.EngineScanner` **n'accepte aucun argument de ligne de commande** : il remonte depuis son propre répertoire à la recherche d'un `*.sln` pour localiser la racine du dépôt, cherche ensuite dans le dépôt le fichier marqueur `engine.spk.log` et écrit (ou écrase) `engine.spk` dans le **répertoire du marqueur** ; sans marqueur, il signale `no 'engine.spk.log' found under ...` et renvoie 1. « Spécifier manuellement le chemin de sortie » est donc impossible, et déplacer l'arborescence provoque un échec ;
- Avant l'écriture, l'ancien fichier de même nom est supprimé pour éviter de mélanger anciennes et nouvelles entrées ;
- Le CRC est garanti par le Crc32 de `Speedy` ; un paquet tronqué ou altéré échoue à la vérification.

## 6. Divers

**Comment activer les logs**
Toutes les sorties de `LogManager` (`OpenSource\ForgeMindServer\Compat\Log.cs`) vont sur stderr, le nom de catégorie prenant par défaut le nom du type appelant (`GetLogger<T>()`), et le texte du message portant lui-même des préfixes `[ForgeMindServer]` / `[Bridge]` / `[Plugins]` pour distinguer les modules ; pour écrire sur disque, montez un sink personnalisé avec `LogManager.Instance.AddSink(...)` (l'hôte de test utilise ainsi un logger fichier écrivant `test.log`). Pour les logs du pont, consultez la sortie `LogForgeMindBridge` de l'éditeur UE.

**L'outil `candela` signale un modèle manquant**
Le message ressemble à `No Candela model package is deployed - expected <manifest> in one of: Candela/, Models/Candela/ next to the plugin, or the CANDELA_MODEL_DIR directory`. Le modèle **n'est jamais téléchargé en ligne** : placez manuellement le paquet de modèle, ou pointez `CANDELA_MODEL_DIR` vers le répertoire du modèle (priorité : paramètre d'outil `DirOverride` > `CANDELA_MODEL_DIR` > répertoire adjacent au plugin).

**Questions relatives aux capacités commerciales**
Pour la syntaxe DSL, les licences et les questions de License, contactez l'éditeur ; la version OpenSource n'analyse aucun fichier de licence et n'a pas de barrière de permissions, ses capacités étant ouvertes de façon fixe (voir `security.md`).

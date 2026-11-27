# Architecture de ForgeMind

ForgeMind est une **plateforme de pilotage de moteur de jeu dont l'interface est MCP** : le serveur (hôte) expose des outils aux clients IA via le protocole MCP, les capacités de ces outils étant principalement injectées par des plugins ; côté moteur, un plugin d'adaptation prend en charge les opérations via un pont TCP local. UE est l'implémentation actuelle, mais la plateforme peut être étendue à d'autres moteurs. Ce document décrit le code visible du **slice public** ; les capacités commerciales ne sont présentées que de manière synthétique au §7.

## 1. Vue d'ensemble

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

- **Hôte** (`OpenSource\ForgeMindServer`) : le serveur MCP proprement dit, avec 4 outils intégrés + le chargement des plugins + le pont TCP local + le registre des moteurs.
- **Plugins** (`OpenSource\ForgeMind.OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`) : chacun implémente `IPlugin` (classes d'entrée respectives `OfflineEngineKitPlugin`, `AssetsPlugin`, `KnowledgePlugin`, `CandelaPlugin`, `EngineScannerPlugin`) et injecte ses outils via `RegisterTool` ; l'hôte ne contient qu'un ensemble minimal d'outils. **Tous les plugins n'enregistrent pas des outils** — `EngineScanner` enregistre un fournisseur de données de scan (voir §4).
- **Bibliothèques partagées** (`OpenSource\ForgeMind.Candela.Core` / `Scan.Abstractions` / `Scan` / `Scan.Unreal` / `Speedy`) : bibliothèques communes référencées par les plugins, déployées avec eux et non chargées elles-mêmes comme plugins.
- **Adaptateur de moteur** (`UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE`) : plugin C++ interne à l'éditeur, qui agit comme client du pont pour implémenter les capacités côté moteur.
- **Scan / packaging** (`ForgeMind.Scan.Abstractions`, `ForgeMind.Scan`, `ForgeMind.Scan.Unreal`, `ForgeMind.Speedy`, `ForgeMind.EngineScanner`) : fournissent l'indexation et le packaging SPK pour les capacités hors ligne du moteur.
- **Projet d'exemple** (`UEProject\ForgeMind_5_0\ForgeMind_5_0`) : destiné aux tests et à l'intégration.
- **Chaîne d'outils** (`Tools\`) : `EngineSource` (indexation du code source du moteur), `Website` (générateur du site officiel), `Wick` (entraîneur de modèles Candela, sans argument de ligne de commande, chemins et hyperparamètres étant entièrement figés dans `WickConfig`), `VideoCut` (outil de traitement vidéo autonome, avec son propre `VideoCut.sln`, FFmpeg et serveur MCP, qui ne fait pas partie du runtime de l'hôte de ce dépôt) ; tous sont hors du runtime de l'hôte.

## 2. Hôte (ForgeMindServer)

- **Point d'entrée** : `Program.cs` s'exécute par défaut comme service HTTP résident sur `127.0.0.1:8765` (Streamable HTTP + compatibilité SSE) ; `--stdio` bascule en mode spawn-per-client ; le port peut être remplacé par `--port` / `FORGEMIND_PORT`.
- **Outils intégrés** (table d'outils de `ForgeMindServerHost`, seulement 4) :
  - `settings` (`SettingsTool`, lecture/écriture des paramètres, persistés dans `%USERPROFILE%\.forgemind\settings.json`) ;
  - `get_task_result` / `list_executing_tasks` / `cleanup_tasks` (consultation et nettoyage des tâches longues fournis par `LongTaskManager`).
- **Chargement des plugins** : `PluginLoader` parcourt `plugins\` (par défaut `<répertoire de l'hôte>\plugins\`, remplacé par `FORGEMIND_PLUGINS_DIR`), puis `PluginContext` injecte la table d'outils, le registre des moteurs et le pont ; le `OnLoad` du plugin appelle `RegisterTool` pour injecter ses outils. **La disposition est déterminée par `EnsurePluginsLoaded()`, `PluginLoader` ne reconnaissant lui-même que le premier niveau d'un seul répertoire** : le répertoire racine `plugins\` est scanné d'abord (il suffit d'y déposer les DLL en vrac), puis **chaque sous-répertoire de `plugins\` est traité comme un paquet de plugin** (DLL principale + manifest homonyme + dépendances) et chargé individuellement ; aucun parcours récursif n'est effectué à l'intérieur d'un paquet. Le chargement n'est **pas** déclenché lors du premier accès à la table d'outils : `Program.cs` appelle explicitement `ForgeMindServerHost.EnsurePluginsLoaded()` avant de démarrer le service (le commentaire précise « oublier cette étape fait que le client ne voit que les outils intégrés ») ; l'échec d'un paquet est simplement ignoré (préfixe de log `[Plugins]`) sans affecter l'hôte.
- **Registre des moteurs** : `EngineRegistry` énumère les moteurs locaux au démarrage (`UnrealEngineLocator` lit en priorité `LauncherInstalled.dat` du lanceur Epic, puis se rabat sur les builds depuis les sources) et injecte un instantané en lecture seule dans les plugins.
- **Serveur de pont TCP** : `ForgeMindServerBridgeServer`, qui alloue dynamiquement un port de bouclage et écrit les informations de découverte dans `%USERPROFILE%\.forgemind\bridge.json` ; si un autre hôte détient déjà le pont, un simple avertissement est émis et le démarrage du pont est ignoré (voir §5).

## 3. Plugins et injection d'outils

| Plugin | Outils fournis | Responsabilité |
|---|---|---|
| `ForgeMind.OfflineEngineKit` | `engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` | Gestion des moteurs et des projets, démarrage/compilation/opérations sur l'éditeur |
| `ForgeMind.Assets` | `asset` | Lecture hors ligne des `.uasset` : `UAssetSerializer` → `UAssetPackage`, les flux de bas niveau étant gérés par `UAssetReader` / `UAssetWriter` (`UAsset\UAssetArchive.cs`), les graphes de Blueprint par `BlueprintGraphReader` ; actions `info` / `imports` / `exports` / `properties` / `graph` / `read_ir` |
| `ForgeMind.Knowledge` | `knowledge` | Recherche de connaissances : deux implémentations de `IKnowledgeSource`, `FolderKnowledgeSource` (source de type dossier) et `IndexPackSource` (source de type paquet d'index), unifiées par `KnowledgeStore` |
| `ForgeMind.Candela` | `candela` | Point d'entrée du modèle de traduction local sur CPU : `inspect` (signale les paquets de modèles déployés, la taille du vocabulaire et le noyau CPU sélectionné) / `tokenize` / `translate` ; les paquets de modèles doivent être déployés localement et **ne sont jamais téléchargés en ligne** (`Candela.Core` fournit le tokeniseur BPE, le stockage de corpus, le format de paquet de modèle et la détection des caractéristiques du CPU) |
| `ForgeMind.EngineScanner` | (n'enregistre aucun outil) | Interface principale en ligne de commande (`Program`) : énumérer les moteurs → scan par `UnrealScanner` → écriture de `.spk` ; en tant que plugin, il n'enregistre qu'un fournisseur de données de scan, `ScanIndexDataProvider`, l'implémentation du scan restant confinée dans cet assembly |

Le slice ouvert totalise **14 outils MCP** : 4 intégrés à l'hôte + 10 injectés par les plugins (7 pour OfflineEngineKit, 1 pour Assets, 1 pour Knowledge, 1 pour Candela). Le nombre de plugins dépend du déploiement réel de `plugins\`.

L'hôte et les plugins interagissent via le contrat `ITool` (`Compat\ITool.cs`) : nom / description / schéma de paramètres / `Execute` renvoyant un `ToolResult`. `ForgeMindServerTest` appelle également les outils directement via le même `ITool` (sans passer par le protocole MCP) pour vérifier leur comportement.

## 4. Scan et SPK (socle des capacités hors ligne)

- `ForgeMind.Scan.Abstractions` : abstractions `IScanner` / `IScanDataProvider` / `ScanEntry` / `ScanManifest` / `ScanSignatures` / `ScanData`, ainsi que la couche d'orchestration `ScanDataProviderRegistry` (registre) et `ChainScanDataProvider` (chaîne de fournisseurs : interrogés dans l'ordre **inverse** de leur enregistrement, le premier enregistré étant donc interrogé en dernier ; le fournisseur suivant n'est sollicité que si le courant n'a pas de réponse, et l'on s'arrête au premier succès, sans fusion ni déduplication ; `EnqueueScan` est une opération d'écriture diffusée à tous les fournisseurs).
- `ForgeMind.Scan.Unreal` : `UnrealScanner` + `DocumentEngine` (`Ue5DocumentEngine`, `HeaderScanner`, `RulesCompiler`, `UAssetScanner`, `ScanIndexStore`, etc.) — analyse les en-têtes UE, les fichiers de règles et les assets Blueprint en index de scan. `ScanIndexStore` (`Current`, unique dans le processus) **existe uniquement en mémoire et n'est jamais écrit sur disque** : les requêtes et l'ouverture de session ne font qu'ajouter le chemin du projet à la file de scan (opération idempotente), consommée par un thread dédié, les requêtes passant en mode tolérant tant que l'index n'est pas prêt ; un nouveau scan abandonne et reconstruit l'ensemble selon le principe « un chemin racine = une portée », sans être incrémental. Il **n'est pas équivalent à l'ancien ScanCache** — le flux actuel n'utilise plus le préchargement ni le cache dispersé de ScanCache.
- `ForgeMind.Scan` : `ScanPackLoader` (`FromFile` / `FromStream` / `*VersionScoped`), `ScanPackReader`, `SpkScanDataProvider`, `SimpleScanTarget` — lisent les paquets de scan et les exposent au contrat unifié selon la portée de version.
- `ForgeMind.Speedy` : `SpeedyPack` fournit un format de packaging performant (`FilePackReader` / `IPackReader` / `IPackWriter` / `IPackTransaction`, avec CRC interne (`Internal\Crc32`), mapping de répertoire, journal d'écriture anticipée `WriteAheadLog`, etc.).
- **Trois sources de données de scan** : sur `ScanDataProviderRegistry` sont enregistrés successivement `BridgeScanDataProvider` (côté hôte, qui demande les données aux adaptateurs de moteur connectés, `ForgeMindServer\Abstractions\`), `ScanIndexDataProvider` (enregistré au chargement du plugin `EngineScanner`, qui lit le `ScanIndexStore` du processus), puis, selon les besoins, `SpkScanDataProvider` (qui lit les `.spk`). Les outils (comme `knowledge` ou les requêtes DSL) ne dépendent que du contrat et ne touchent jamais directement au module de scan.
- Mode d'emploi : `ForgeMind.EngineScanner` **n'accepte aucun argument de ligne de commande** — il remonte depuis son propre répertoire à la recherche d'un `*.sln` pour localiser la racine du dépôt, recherche ensuite dans le dépôt le fichier marqueur `engine.spk.log`, et écrit (en l'écrasant) `engine.spk` dans le répertoire de ce marqueur ; sans marqueur, il signale une erreur et quitte. Le fichier marqueur sert d'ancrage de répertoire (le bundle lui-même peut être supprimé et régénéré) : il ne doit donc être ni déplacé ni supprimé. Le packaging est effectué directement par `Program.ScanToSpk` au moyen de `SpeedyPack` (l'ancien fichier de même nom est supprimé avant l'écriture), et il **n'existe plus de classe `ScanResultPacker` autonome** (le commentaire dans le `csproj` est un vestige historique).

## 5. Protocole de pont et adaptation au moteur

- Pont : TCP local, messages composés d'un préfixe de longueur de 4 octets + une enveloppe JSON (`BridgeMessage` / `BridgeSession` / `FrameCodec`). L'adaptateur lit d'abord `%USERPROFILE%\.forgemind\bridge.json` pour la découverte et l'authentification, puis se connecte → effectue la poignée de main → entre dans la boucle de messages.
- **Transport** : liaison uniquement sur `127.0.0.1`, port attribué dynamiquement par le système (**pas** un port fixe ; le `8765` du MCP HTTP est sans rapport avec le pont). Les champs du fichier de découverte `bridge.json` sont `port` / `token` / `reserve1` / `reserve2` / `reserve3` / `pid` / `hostVersion`.
- **Garde d'hôte unique** : avant de démarrer le pont, le `pid` de `bridge.json` est lu ; si un autre hôte est déjà actif, un simple avertissement `[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup` est émis et le démarrage du pont est ignoré (le service MCP HTTP reste disponible normalement).
- **Authentification** : la première trame TCP doit être une trame de poignée de main portant le `token` ; ensuite chaque requête doit porter `rt` (jeton de requête), issu du pool de 20 jetons déchiffrés depuis `reserve2` ; hors pool, la connexion est refusée (`[Bridge] Rejecting connection: bad or missing auth` / `handshake expected`).
- **Chiffrement et obfuscation** : `reserve1` = l'heure du premier démarrage (`yyyyMMddHHmmss`) chiffrée en AES-128-CBC/PKCS7 puis encodée en Base64 ; `reserve2` = le JSON des 20 jetons de requête, chiffré de la même manière ; `reserve3` stocke la clé AES elle-même en **clair** (dérivée des 16 premiers octets du SHA-256 de l'identifiant machine, constante sur une même machine, ce qui permet de redériver `reserve1` même après suppression du fichier de découverte). Ce fichier n'est donc pas un canal confidentiel : la frontière de sécurité repose sur la liaison en bouclage et sur les droits du système de fichiers.
- **Trames et sessions** : la limite de `FrameCodec`, `MaxFrameBytes`, est de 16 Mo, et aucune trame n'est chiffrée ; une session inactive pendant 90 s est abandonnée (`SessionTimeout`, log `[Bridge] Dropping silent session`).
- Côté serveur, l'implémentation de l'adaptateur est appelée par nom de commande ; côté UE, les trames sont reçues par le thread du client de pont et le plugin effectue son polling via `FTSTicker` (`ForgeMindForUE.cpp`, `ForgeMindScreenCapture.cpp`).
- L'adaptateur de moteur (côté UE) se trouve dans `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\Source\ForgeMindForUE\` : **un unique module `Type: Editor`** (`LoadingPhase: Default`). Le client principal est `ForgeMindBridgeClient`, découpé par capacité en `ForgeMindBridgeClient_AssetIR` / `_BlueprintGraph` / `_BlueprintVars` / `_BlueprintComponent` / `_BlueprintFunctionGraph` / `_BlueprintComment` / `_BlueprintAsset` / `_WidgetChildren` / `_EventDispatcher` / `_ScreenOutput` / `_Screenshot`, avec en outre `IR\` (construction de l'IR Blueprint), `ForgeMindGraphLayout`, `ForgeMindGraphCommands`, `ForgeMindWireStyleRendering`, `ForgeMindMaterialCompareExpressions`, `ForgeMindLogCapture`, `ForgeMindScreenCapture`, `ForgeMindAboutWindow`. La catégorie de log est `LogForgeMindBridge`, et la reconnexion après déconnexion suit un backoff exponentiel (à partir de 1 s, doublé à chaque fois, plafonné à 60 s). Le projet UE d'exemple est `ForgeMind_5_0`.
- Ajouter un moteur ne demande que l'implémentation d'un client de pont isomorphe et des gestionnaires de commandes (voir `development-guide.md` §4), sans modification de l'hôte ni des plugins.

## 6. Autorisation et sécurité (partie publiquement visible)

- Autorisation par défaut : `OpenAuthorizationService` (`Authorization\Open\`) — capacité générique communautaire, qui autorise tout capability sans distinction et **ne lit aucun fichier de licence** ; `ForgeMindServerHost.Authorization` est l'unique point d'entrée d'autorisation de l'hôte, remplaçable par une implémentation commerciale via le ServiceOverride du manifest.
- Intégrité des plugins : `PluginIntegrityVerifier.Verify` est une chaîne à deux niveaux — octets de la DLL → SHA-256 (comparé au `PayloadHash`) → signature (`Signature`, les données signées couvrant les champs d'identité du manifest + le PayloadHash, si bien que ModuleId / PublisherId / Version / Capabilities ne peuvent pas être falsifiés séparément). Quatre états de résultat : `Trusted` / `Development` / `IntegrityMismatch` / `SignatureInvalid`.
  - Autorisés : `Trusted` (signature vérifiée), `Development` (sans manifest ou sans signature, confiance ouverte, log uniquement) ;
  - Refusés : `IntegrityMismatch` (paquet officiel altéré), `SignatureInvalid` (aucune clé publique de confiance ne peut vérifier la signature), avec le log `[Plugins] Refusing to load ...`.
- Clés publiques de confiance : `plugin-signing-trusted.keys` (à côté de l'exécutable de l'hôte), une clé publique RSA DER encodée en Base64 par ligne, les lignes commençant par `#` et les lignes vides étant ignorées ; ce fichier n'est pas versionné et est déposé par le processus de distribution officiel. **S'il est absent ou vide, tous les plugins sont autorisés en `Development` et la vérification de signature est de fait contournée** (algorithme de signature RSA PKCS#1 v1.5 + SHA-256).
- ServiceOverride : appliqué uniquement s'il est déclaré dans le manifest et passe la vérification d'intégrité ; remplacer `IAuthorizationService` exige à la fois de correspondre à la `SecurityOverrideAllowlist` (actuellement uniquement `ForgeMind.Authorization.Commercial`) et d'avoir une intégrité `Trusted` — un plugin non signé qui ne falsifie que le ModuleId est donc refusé ; après application, l'échec de `OnLoad` annule le remplacement déjà effectif.
- Permissions côté outils : dans le slice open source, `ServerPermissionChecker.RequirePermission` de chaque plugin renvoie toujours `null` (aucun blocage), la frontière réelle étant déterminée par la validation des paramètres et des chemins propre à `ITool` et par la forme de déploiement « hôte + plug-ins dans le même processus, pont limité au bouclage » ; en déploiement commercial, c'est `IAuthorizationService` qui assure cette discrimination.
- Authentification du pont : l'adaptateur doit lire les identifiants `bridge.json` de la machine pour effectuer la poignée de main (voir §5 et `security.md`).

## 7. Capacités commerciales (synthèse)

- **Langage DSL et traducteurs de domaine** (code fermé) : la capacité commerciale de génération d'assets du moteur à partir d'un texte lisible par l'humain. Le slice public ne contient que la couche de framework DSL (`ParserFactory`, `ITranslator`, `TranslatorRegistry`, `IIrConverter`, `IrConverterRegistry`, `DiagnosticReporter` et autres interfaces et registres sous `ForgeMindServer\DSL\`) ; la syntaxe concrète, les traducteurs de domaine et les règles IR sont fournis par le module commercial et ne figurent pas dans le slice. Le côté open source ne fournit que le point d'entrée de **lecture** de l'IR : l'action `read_ir` de l'outil `asset` (niveaux `summary` / `graph` / `full`) et le répertoire `IR\` de l'adaptateur UE, qui produit l'IR Blueprint.
- **Système de licence commercial** (code fermé) : émission, vérification et service de licence, ainsi qu'une liaison facultative à l'environnement. L'implémentation concrète, l'algorithme de signature, le format de fichier de licence et la logique côté serveur ne font pas partie du slice public ; seul le principe « fournit des capacités supplémentaires » est exposé.

> La version OpenSource fournit l'ensemble des outils open source et les capacités de pont ; la version Commercial étend les capacités commerciales (génération d'assets DSL, licences commerciales et support entreprise) sur la base du même hôte, du même mécanisme de plugins et du même protocole de pont.

## 8. Table des frontières de capacité

| Capacité | Appartenance |
|---|---|
| MCP / ForgeMindServer | OpenSource ✅ |
| OfflineEngineKit | OpenSource ✅ |
| Assets | OpenSource ✅ |
| Knowledge | OpenSource ✅ |
| Candela (modèle de traduction local sur CPU, paquet de modèle à déployer soi-même) | OpenSource ✅ |
| Candela.Core (tokeniseur / corpus / format de paquet de modèle / détection CPU) | OpenSource ✅ |
| Scan / SPK | OpenSource ✅ |
| EngineScanner | OpenSource ✅ |
| Speedy | OpenSource ✅ |
| Interfaces d'extension DSL | OpenSource ✅ |
| DSL Parser | Commercial 🔒 |
| DSL Translator | Commercial 🔒 |
| Règles IR | Commercial 🔒 |
| DSL Asset Generator | Commercial 🔒 |
| IAuthorizationService | OpenSource ✅ |
| Implémentation de la licence commerciale | Commercial 🔒 |
| License Generator | Commercial 🔒 |
| License Server | Commercial 🔒 |
| Clé privée / système d'émission | Commercial 🔒 |
| Détails internes du contrat de licence | Commercial 🔒 |

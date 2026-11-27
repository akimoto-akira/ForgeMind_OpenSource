# Référence des outils ForgeMind

Tous les outils se répartissent entre « intégrés à l'hôte » et « injectés par les plugins ». La tranche publiée actuelle d'OpenSource contient **14 outils MCP** : 4 outils intégrés à l'hôte + 10 outils injectés par les plugins (OfflineEngineKit 7, Assets 1, Knowledge 1, Candela 1) ; un plugin commercial peut fournir des outils supplémentaires (par exemple la génération d'assets DSL, voir §3, hors de la liste open source).

## 1. Outils intégrés à l'hôte

L'hôte (`OpenSource\ForgeMindServer`) fournit les outils suivants, sans plugin :

| Outil | Description |
|---|---|
| `settings` | Lire et écrire les paramètres du serveur (`McpSettingsManager`, persistance immédiate des modifications) |
| `get_task_result` | Consulter le résultat d'exécution d'une tâche longue (launch / build, etc.) |
| `list_executing_tasks` | Lister les tâches longues en cours |
| `cleanup_tasks` | Nettoyer les enregistrements des tâches terminées |

## 2. Outils injectés par les plugins

Les plugins injectent leurs outils via `PluginContext.RegisterTool` au moment de `OnLoad` ; ils deviennent visibles dès que le client est connecté. Le répertoire des plugins est par défaut `plugins\` sous le répertoire de l'assembly de l'hôte (remplaçable par la variable d'environnement `FORGEMIND_PLUGINS_DIR`, voir `ForgeMindServerHost.cs`). Chaque paquet de plugin = DLL principale + `.manifest.json` du même nom (+ dépendances) ; avant chargement sont effectués la vérification SHA-256 et de signature (`PluginIntegrityVerifier` / `PluginSigningKeys`) ainsi que le contrôle d'autorisation ; en cas d'homonymie, l'outil enregistré en dernier est ignoré (`PluginContext.cs`).

### ForgeMind.OfflineEngineKit (7)

| Outil | Description |
|---|---|
| `engine` | Détecte l'installation du moteur sur la machine et résout l'association « projet → moteur ». `action` : `list` (liste des emplacements d'installation, versions et identifiants des moteurs installés), `is_installed` (présence ou non d'un moteur sur la machine), `match` (résolution de l'`EngineAssociation` du `.uproject` vers le moteur installé correspondant) |
| `project` | Détecte et valide le projet. `action` : `check` (projet valide pour le moteur cible et localisation du `.uproject`), `analyze` (analyse de la structure du projet : type, modules, plugins, plugins compagnons, code / assets), `validate` (contrôle d'intégrité avec un score de 0 à 100 et les éléments manquants) |
| `project_files` | **Régénère** la solution IDE et les fichiers de projet du projet (via les scripts du moteur), ce qui prend de plusieurs dizaines de secondes à plusieurs minutes |
| `switch_version` | Ouvre la boîte de dialogue officielle de changement de version d'Unreal pour changer la version du moteur du projet, et rend compte des changements d'`EngineAssociation` avant et après l'opération |
| `launch` | Lance le projet. `configuration` : `development` / `debug` / `shipping` ; `mode` : `editor` / `game`. `shipping` ne prend pas en charge le mode editor ; le mode game exige la présence de l'exécutable correspondant sous `Binaries\Win64` (message invitant à compiler / packager s'il manque) ; avant le lancement, vérifie si le projet est déjà ouvert dans l'éditeur et refuse une ouverture en double ; la version du moteur est résolue via `EngineAssociation` |
| `build` | Compile le projet via `Build.bat` du moteur (`target` valant `editor` utilise le suffixe « nom du projet + Editor », ou `game` ; valeur par défaut `editor`) |
| `editor` | Pilote l'éditeur en cours d'exécution via le pont du plugin compagnon ; actions intégrées ne dépendant pas d'un éditeur en ligne : `status` (présence d'un éditeur en ligne), `list` (éditeurs connectés et actions qu'ils prennent en charge) |

Les paramètres des outils ci-dessus portent sur des champs tels que `path` / `action` ; les schémas sont définis dans `GetParameterSchema()` de chaque outil (`OpenSource\ForgeMind.OfflineEngineKit\*Tool.cs`). Les actions à risque sont soumises aux contraintes de permission de `ServerPermissionChecker`.

### ForgeMind.Assets (1)

| Outil | Description |
|---|---|
| `asset` | Lecture hors ligne de la structure des `.uasset` (noms, objets, propriétés, graphes de Blueprint, avec prise en charge des requêtes par graphe / propriété) |

L'implémentation repose sur `UAsset\UAssetSerializer` / `BlueprintGraphReader`, etc. (`OpenSource\ForgeMind.Assets\`).

### ForgeMind.Knowledge (1)

| Outil | Description |
|---|---|
| `knowledge` | Recherche de connaissances : interrogation des entrées de connaissance du projet / du moteur (sources : source de dossier `FolderKnowledgeSource`, source de paquet d'index SPK `IndexPackSource`) |

Implémentation voir `OpenSource\ForgeMind.Knowledge\Knowledge\`.

### ForgeMind.Candela (1)

| Outil | Description |
|---|---|
| `candela` | Point d'entrée du modèle de traduction local Candela (CPU uniquement) : `inspect` rend compte des paquets de modèle déployés, de la taille du tokenizer et du cœur CPU sélectionné ; `tokenize` encode un texte avec le tokenizer du paquet de modèle et vérifie la cohérence de l'aller-retour (nécessite `text`) ; `translate` traduit `text` de `sourceLang` vers `targetLang` (nécessite un cœur de génération déployé) |

Paramètres : `action` (obligatoire, `inspect` / `tokenize` / `translate`), `text`, `sourceLang`, `targetLang`, `packageDir` (facultatif, remplace le répertoire des paquets de modèle). L'outil lit uniquement le répertoire des paquets de modèle déployé à côté du plugin et **ne télécharge aucun modèle depuis le réseau**. Implémentation voir `OpenSource\ForgeMind.Candela\CandelaTool.cs` ; le manifeste du plugin `ForgeMind.Candela.manifest.json` déclare `capabilities: ["translate"]` et la version `0.1.0`.

## 3. Outils de la version commerciale (synthèse)

La version commerciale peut ajouter la génération d'assets DSL et les outils de requête associés, injectés par un plugin commercial ; les noms d'outils, API et capacités DSL concrets sont définis par la documentation de la version commerciale. OpenSource ne contient aucun outil DSL.

## 4. Conventions d'appel des outils

- Lorsqu'un appel synchrone dépasse `commandTimeoutMs` (30000 ms par défaut), l'hôte le promeut automatiquement en tâche longue et renvoie un identifiant de tâche ; utilisez `get_task_result` avec cet identifiant pour récupérer le résultat, `list_executing_tasks` pour voir les tâches en cours et `cleanup_tasks` pour nettoyer les enregistrements (`Mcp\McpRequestHandler.cs`, `LongTaskManager.cs`).
- En cas d'échec, l'outil renvoie le message d'échec de `ToolResult` (directement présentable au client).
- La description des outils et les schémas de paramètres correspondent exactement à ce que renvoie `tools/list` de MCP et restent cohérents avec le code source.

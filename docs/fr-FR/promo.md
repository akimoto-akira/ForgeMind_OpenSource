# Communication externe de ForgeMind

## Présentation en une phrase

ForgeMind est une plateforme de contrôle de moteur de jeu dont l'interface est MCP : elle ouvre aux clients d'IA la gestion de projet, la lecture d'assets, le lancement, la compilation et les opérations d'éditeur d'Unreal Engine, afin que l'IA pilote le moteur comme elle manipulerait un outil.

## Points forts

- **Intégration MCP native** : protocole MCP standard, `POST /mcp` en JSON-RPC, `GET /sse` + `POST /messages` pour les sessions SSE, plus un mode `--stdio` permettant aux clients sans prise en charge HTTP de se connecter directement. Par défaut `127.0.0.1:8765` ; les principaux clients d'IA se connectent en modifiant une seule ligne de configuration.
- **Tranche open source auto-hébergeable** : le dépôt public contient le code source complet de l'hôte, de 5 plugins open source (`OfflineEngineKit` / `Assets` / `Knowledge` / `Candela` / `EngineScanner`), des bibliothèques partagées (`Candela.Core`, la série `Scan`, `Speedy`), du plugin d'adaptation UE et du projet de test ; vous pouvez les compiler, les déboguer localement et les étendre. L'en-tête des sources porte uniformément `LicenseRef-Proprietary` et la section License du README du dépôt indique `Proprietary — See LICENSE` : **il ne s'agit pas d'Apache-2.0** ; la redistribution et l'usage commercial relèvent des conditions de licence du distributeur.
- **Architecture d'adaptateurs de moteur** : l'hôte et le moteur sont découplés par un pont TCP local ; la trame du pont est un protocole générique « longueur de 4 octets + JSON », et le côté hôte ne dépend d'aucun type propre à un moteur ; côté UE, il s'agit d'un plugin autonome (`Plugins/ForgeMindForUE`, un unique module Editor, dans lequel l'extraction de l'IR des Blueprints est également implémentée).
- **Un ensemble d'outils mesuré et modulable** : l'hôte n'intègre que 4 outils de contrôle d'exécution (`settings` / `get_task_result` / `list_executing_tasks` / `cleanup_tasks`) ; les 10 autres (`engine` / `project` / `project_files` / `switch_version` / `launch` / `build` / `editor` / `asset` / `knowledge` / `candela`) sont tous injectés par les plugins : il suffit de les placer dans le répertoire pour les activer, de les retirer pour les désactiver.
- **Lecture hors ligne des assets** : analyse des `.uasset` sans ouvrir l'éditeur (`ForgeMind.Assets` fournit sa propre implémentation de lecture/écriture), avec en plus la lecture directe de l'IR des Blueprints via `read_ir` de l'outil `asset` ; les résultats de scan sont enregistrés en paquets SPK, réutilisables pour la recherche de connaissances.
- **Traduction locale sur CPU** (outil `candela`) : les trois actions `inspect` / `tokenize` / `translate` s'exécutent sur le CPU de la machine ; le répertoire des modèles est détecté dans l'ordre `DirOverride` → `CANDELA_MODEL_DIR` → répertoire du plugin, sans aucun téléchargement de modèle depuis le réseau.

## Version commerciale (en une phrase)

La version commerciale ajoute à OpenSource la génération d'assets DSL (produire des assets du moteur à partir de texte lisible par l'humain), les capacités de licence commerciale et le support entreprise ; pour les détails de syntaxe DSL et les modalités de licence, contactez le distributeur.

## Discipline de communication externe

- Ne pas promettre de fonctionnalités non publiées ; la feuille de route fait foi dans `roadmap.md`.
- Ne pas dénigrer d'outils comparables ; ne pas divulguer l'implémentation interne des modules commerciaux (algorithmes d'autorisation, règles d'IR internes du DSL, etc.).
- Toute affirmation sur le comportement du code se fonde sur la tranche publique ; les points incertains sont marqués « à confirmer ».

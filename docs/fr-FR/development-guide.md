# Guide de développement ForgeMind

Destiné aux développeurs souhaitant étendre ForgeMind : comment compiler, déboguer, ajouter des outils MCP, ajouter un adaptateur de moteur et exécuter les tests. Ce document s'appuie sur le **code réel** de la tranche publique (`OpenSource\`, `UEProject\`, `tests\`).

## 1. Vue d'ensemble des projets

| Projet | Responsabilité |
|---|---|
| `OpenSource\ForgeMindServer` | Hôte du serveur MCP : 4 outils intégrés, démarrage du pont TCP, chargement des plugins |
| `OpenSource\ForgeMind.OfflineEngineKit` | Plugin : outils engine / project / project_files / switch_version / launch / build / editor |
| `OpenSource\ForgeMind.Assets` | Plugin : outil asset (lecture hors ligne des `.uasset`) |
| `OpenSource\ForgeMind.Knowledge` | Plugin : outil knowledge (recherche de connaissances) |
| `OpenSource\ForgeMind.Candela` | Plugin : outil candela (modèle de traduction local Candela, CPU uniquement ; inspect / tokenize / translate) |
| `OpenSource\ForgeMind.Candela.Core` | Bibliothèque partagée : tokenizer BPE, stockage de corpus, format de paquet de modèle, détection des caractéristiques CPU (référencée par le plugin Candela et par l'entraîneur `Tools/Wick`) |
| `OpenSource\ForgeMind.EngineScanner` | Scanner en ligne de commande : énumère les moteurs et produit des `.spk` |
| `OpenSource\ForgeMind.Scan` / `.Scan.Abstractions` / `.Scan.Unreal` | Index de scan : abstractions, packaging, implémentation UE (DocumentEngine) |
| `OpenSource\ForgeMind.Speedy` | Format de packaging SPK (fichier de paquet haute performance) |
| `tests\ForgeMind.PublicTests` | Tests unitaires publics (sans dépendance au moteur) |
| `tests\ForgeMind.SpkTool` | Ligne de commande de lecture SPK / interrogation de classes et de fonctions / arbitrage de résolution de noms / dump hors ligne DSL→IR (référence `Commercial\ForgeMind.Dsl`, projet commercial absent de la tranche publique, non compilable seul) |
| `tests\ForgeMindServerTest` | Tests d'intégration du serveur (nécessite l'éditeur UE) |
| `UEProject\ForgeMind_5_0` | Projet UE d'exemple (5.0–5.8) |

## 2. Compilation

```powershell
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Projets de plugins et de bibliothèques : voir contributing.md §3 (ne pas compiler directement l'ensemble de ForgeMind.sln, qui contient des références à des projets commerciaux)
```

- Point d'entrée de l'hôte : `OpenSource\ForgeMindServer\Program.cs` (HTTP résident par défaut sur `127.0.0.1:8765`, bascule via `--stdio`, port remplaçable par `--port` / `FORGEMIND_PORT`).
- Journalisation : `LogManager` ; les outils renvoient un `ToolResult` (succès / échec avec message).

## 3. Mécanisme des plugins et ajout d'un outil MCP

L'hôte n'intègre que 4 outils : `settings`, `get_task_result`, `list_executing_tasks`, `cleanup_tasks`. Les autres outils sont injectés par les **plugins du répertoire plugins** :

- Répertoire des plugins : `<répertoire_de_l_hôte>\plugins\` (remplaçable par la variable d'environnement `FORGEMIND_PLUGINS_DIR`).
- Disposition d'un paquet de plugin : dans `plugins\<nom_du_plugin>\`, la DLL principale + `.manifest.json` du même nom + dépendances ; les DLL isolées à la racine (drop-in manuel) sont aussi prises en charge.
- Le `PluginLoader` de l'hôte analyse les plugins → `PluginContext` injecte (table des outils, registre des moteurs, pont) → le `OnLoad` du plugin appelle `RegisterTool` pour enregistrer ses outils.
- Intégrité des plugins : `PluginIntegrityVerifier` / `PluginSigningKeys` se chargent de la vérification du manifeste et de la signature ; un plugin de confiance peut étendre les services via ServiceOverride (voir §7).

Ajouter un outil MCP :

1. Implémentez le contrat `ITool` (`OpenSource\ForgeMindServer\Compat\ITool.cs`) :
   - `Name` / `DisplayName` : nom de l'outil et nom d'affichage ;
   - `Description` : texte explicatif destiné aux clients d'IA ;
   - `GetParameterSchema()` : déclaration des paramètres au style JSON Schema ;
   - `Execute(Guid callerId, Dictionary<string, object> parameters)` : renvoie un `ToolResult`.
2. Créez un projet de plugin (ou rejoignez un plugin existant, comme OfflineEngineKit), écrivez l'implémentation d'`IPlugin` et appelez `RegisterTool` dans `OnLoad`.
3. Placez dans le même répertoire un `.manifest.json` du même nom (description du plugin / déclaration des dépendances).
4. Si une capacité côté moteur est nécessaire, envoyez une commande de pont et implémentez le gestionnaire côté adaptateur (voir §5).
5. Écrivez les cas de test (§6) et mettez à jour `tools-reference.md`.

## 4. Comment ajouter un adaptateur de moteur

ForgeMind confie la logique propre à chaque moteur à un « adaptateur » ; un nouveau moteur suit le même protocole de pont (préfixe de longueur de 4 octets + enveloppe JSON, voir `api-reference.md`) :

1. Implémentez le client de pont : lisez `%USERPROFILE%\.forgemind\bridge.json` pour la découverte et l'authentification, puis connexion → poignée de main → boucle de messages.
2. Enregistrez des gestionnaires en liste blanche par nom de commande ; toutes les commandes s'exécutent sur le thread principal du moteur (le game thread pour UE).
3. Implémentez les capacités côté moteur (lecture/écriture d'assets, opérations de projet, etc.) et faites-les correspondre aux retours des outils du serveur.
4. Complétez les cas de test et la documentation de ce moteur.

La première implémentation actuelle est l'adaptateur UE `UEProject\ForgeMind_5_0\ForgeMind_5_0\Plugins\ForgeMindForUE\` (plugin de module Editor, client de pont + applicateur d'IR).

## 5. Commandes de pont côté moteur (implémentation UE actuelle)

- Le plugin `ForgeMindForUE` côté adaptateur contient le client de pont ; les gestionnaires de commandes s'exécutent sur le thread de jeu.
- Les opérations au niveau des assets peuvent réutiliser les gestionnaires de domaine IR du plugin, afin d'éviter de réimplémenter la logique de l'éditeur.
- Débogage : catégorie `LogForgeMindBridge` dans les journaux de l'éditeur UE ; reconnexion avec backoff exponentiel après déconnexion.

## 6. Exécution des tests

### Tests unitaires publics (sans éditeur)

```powershell
dotnet run --project tests\ForgeMind.PublicTests\ForgeMind.PublicTests.csproj
```

Couvrent l'aller-retour de packaging SPK, les SPK multi-versions, les fournisseurs de données de scan, etc. (`EmbeddedSpkTests` / `ScanPackRoundTripTests` / `SpkMultiVersionTests` / `SpkScanDataProviderTests`).

### Tests d'intégration du serveur (nécessite l'éditeur UE + le projet d'exemple)

```powershell
# Par défaut : précompiler l'hôte et les plugins puis les stager dans le répertoire plugins, démarrer l'hôte et charger les plugins, exécuter tous les ITestCase par réflexion
ForgeMindServerTest.exe

# Filtrage : par groupe + ordre
ForgeMindServerTest.exe [group] [order]          # ou --Test [group] [order]
# Ignorer la précompilation
ForgeMindServerTest.exe --NoBuild
```

Mécanisme :

- Précompilation : compiler d'abord `ForgeMindServer.csproj`, puis découvrir les projets de plugins portant un `.manifest.json` du même nom sous les répertoires `ForgeMind.*`, les compiler un par un et les stager dans `<répertoire_d_entrée>\plugins\<nom_du_plugin>\`.
- Exécution : découverte des `ITestCase` par réflexion, tri par `Group` / `Order`, **fail-fast** ; « démarrer l'éditeur / fermer l'éditeur » sont aussi des cas ordinaires (`Order=0` pour le démarrage, `Order=int.MaxValue` pour la fermeture), le groupe partageant la session.
- Les cas appellent directement les outils via `ITool.Execute` (sans passer par le protocole MCP) ; l'outil communique avec UE via le pont.
- Sortie : un rapport JSON et un résumé lisible sont produits à la fin de l'exécution (le répertoire de sortie est indiqué dans le résultat d'exécution).
- Assets de test : plus de 30 fichiers `Blueprint_*_Tests.cs` sous `Task\UE5_0\` (divers domaines des Blueprint : variables / fonctions / événements / matériaux / macros / interfaces, etc.) + `Task\Base\Engine_List_Tests.cs` ; `BlueprintTestHelper` encapsule les commandes de pont, la répartition des textes et la comparaison de snapshots d'IR (pour éviter les modifications erronées).

> Remarque : les cas de test impliquant des « chemins textuels (DSL) » dépendent de la capacité DSL commerciale ; les tests d'intégration de la tranche publique reposent principalement sur le chemin des commandes de pont, et les cas réels de `Task\` dans la tranche font foi.

## 7. Autorisation et capacités commerciales (aperçu)

- Par défaut, `OpenAuthorizationService` (`ForgeMindServer\Authorization\Open\`) : capacité fixe communautaire, qui n'analyse aucun fichier de licence.
- L'autorisation commerciale remplace l'implémentation d'`IAuthorizationService` via le ServiceOverride du manifeste du plugin (`ApplyServiceOverride` de l'hôte). La tranche publique ne contient pas ce plugin commercial et ne conserve que le mécanisme de remplacement (l'hôte ne connaît pas la notion de « commercial » et remplace uniquement par type d'abstraction).

## 8. Normes de codage

- L'en-tête de fichier contient l'identifiant de licence SPDX et la mention de copyright (Apache-2.0).
- Ne pas référencer de module commercial ; les nouveaux plugins respectent le périmètre de la tranche défini dans `contributing.md`.

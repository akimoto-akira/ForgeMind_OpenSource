# Guide de contribution ForgeMind

Merci de votre intérêt pour ForgeMind. Le dépôt public correspond à la tranche de publication OpenSource de ForgeMind et ne contient que les projets open source publiés, les tests et le projet d'exemple. Les modules commerciaux (traducteur de domaine DSL, système d'autorisation, etc.) ne font pas partie du dépôt public : veuillez prendre connaissance du découpage du périmètre avant de contribuer.

## 1. Structure du dépôt public

La structure de premier niveau de la tranche open source (le dépôt que vous avez cloné) est la suivante :

```
ForgeMind.sln                          # Solution (contient des références à des projets commerciaux, voir ci-dessous)
OpenSource\                            # Projets open source
  ForgeMindServer\                     # Serveur MCP (hôte)
  ForgeMind.OfflineEngineKit\          # Plugin d'outils hors ligne pour le moteur (engine/project/launch/build/editor, etc.)
  ForgeMind.Assets\                    # Plugin de lecture d'assets (asset)
  ForgeMind.Knowledge\                 # Plugin de recherche de connaissances (knowledge)
  ForgeMind.Candela\                   # Plugin du modèle de traduction local Candela (candela, CPU uniquement)
  ForgeMind.Candela.Core\              # Bibliothèque partagée Candela (tokenizer BPE / stockage de corpus / format de paquet de modèle / détection des caractéristiques CPU)
  ForgeMind.EngineScanner\             # Scanner de moteurs (ligne de commande)
  ForgeMind.Scan\                      # Packaging du scan
  ForgeMind.Scan.Abstractions\         # Abstractions du scan
  ForgeMind.Scan.Unreal\               # Implémentation du scan UE (DocumentEngine)
  ForgeMind.Speedy\                    # Format de packaging SPK
UEProject\
  ForgeMind_5_0\                       # Projet UE d'exemple (compatible 5.0–5.9)
tests\
  ForgeMind.PublicTests\               # Tests unitaires publics (SPK / données de scan)
  ForgeMind.SpkTool\                   # Ligne de commande de lecture SPK / arbitrage de résolution de noms (référence Commercial\ForgeMind.Dsl, non compilable seul dans la tranche publique)
  ForgeMindServerTest\                 # Tests d'intégration du serveur (nécessite l'éditeur UE)
```

> Attention : le fichier de solution du dépôt de développement actuel (`ForgeMind.sln`) contient des références à des projets Commercial (par exemple `Commercial\ForgeMindLicenseGenerator`, `Commercial\ForgeMindLicenseServer`) ; la publication publique **ne contient pas le répertoire `Commercial/`** ; les utilisateurs d'OpenSource doivent donc compiler projet par projet selon la liste publique (voir §3) et **non** lancer directement `dotnet build ForgeMind.sln`.

## 2. Périmètre de l'open source

- **OpenSource\** : entièrement open source (Apache-2.0), c'est la zone principale de contribution.
- **UEProject\** : le projet d'exemple est open source, mais les assets binaires `*.uasset` sont exclus lors de l'export de la tranche (seuls les assets textuels tels que les cartes et l'ossature des répertoires sont conservés sous Content).
- **tests\** : open source ; toute contribution doit être accompagnée de tests.
- **Commercial n'est pas dans le dépôt public** : le traducteur de domaine DSL, les autorisations commerciales, etc. n'apparaissent pas dans la tranche ; le code open source ne doit pas référencer de types de modules commerciaux.
- Lors de l'export, les répertoires de sortie de build et temporaires tels que `bin` / `obj` / `Binaries` / `Intermediate` / `Saved` / `DerivedDataCache` sont automatiquement exclus ; l'identifiant de licence en tête de fichier est uniformément remplacé par Apache-2.0 à l'export.

## 3. Compilation

```powershell
# Compiler un par un (ne pas compiler l'ensemble du sln, voir ci-dessus)
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
dotnet build OpenSource\ForgeMind.Scan.Abstractions\ForgeMind.Scan.Abstractions.csproj
dotnet build OpenSource\ForgeMind.Scan\ForgeMind.Scan.csproj
dotnet build OpenSource\ForgeMind.Scan.Unreal\ForgeMind.Scan.Unreal.csproj
dotnet build OpenSource\ForgeMind.Speedy\ForgeMind.Speedy.csproj
# Projets de plugins (après compilation, placer les artefacts + le .manifest.json du même nom dans le répertoire plugins de l'hôte)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
# Outils en ligne de commande (non plugin, ne pas placer dans le répertoire plugins)
dotnet build OpenSource\ForgeMind.EngineScanner\ForgeMind.EngineScanner.csproj
```

`ForgeMind.Candela` dépend de `ForgeMind.Candela.Core` (compilé automatiquement comme référence de projet lors du build) ; `tests\ForgeMind.SpkTool` référence `Commercial\ForgeMind.Dsl`, projet commercial absent de la tranche publique : il ne **peut pas** servir de cible de compilation pour une contribution publique.

L'hôte charge les plugins depuis `<répertoire_de_l_hôte>\plugins\` (remplaçable par la variable d'environnement `FORGEMIND_PLUGINS_DIR`) ; un paquet de plugin = DLL principale + `.manifest.json` du même nom + dépendances (voir `development-guide.md` §3).

## 4. Normes de code

- Tous les fichiers source conservent en tête l'identifiant de licence SPDX et la mention de copyright (actuellement Apache-2.0).
- Les espaces de noms sont organisés par module (`ForgeMindServer.*` / `ForgeMind.*`) ; les contrats publics passent par des interfaces abstraites telles que `ITool` / `IPlugin`.
- Les classes d'outils du serveur doivent fournir une `Description` complète et un schéma de paramètres (ces textes sont directement exposés aux clients d'IA).
- Le code de l'adaptateur de moteur respecte les normes de codage du moteur concerné (côté UE actuellement : préfixes de type F / U / T, macro `TEXT()`, contraintes de sûreté du thread de jeu).
- Le nouveau code ne doit ni référencer ni dépendre d'un module commercial.

## 5. Processus de PR

1. Créez une branche à partir de `main`, de préférence nommée `feat/<description>` ou `fix/<description>`.
2. Message de commit : `<type>: <explication en une phrase>`.
3. Auto-vérification avant commit :
   - compiler un par un selon §3, tout doit réussir ;
   - pour toute modification de commande de pont / de comportement d'outil, les Groupes concernés de `ForgeMindServerTest` passent (mode d'exécution voir `development-guide.md` §6) ;
   - pour toute modification de SPK / données de scan, `ForgeMind.PublicTests` passe ;
   - aucune référence à un module commercial n'a été introduite ;
   - mettre à jour en conséquence l'article correspondant dans `docs\zh-CN\`.
4. Lors de l'ouverture de la PR, indiquez : contenu des modifications, résumé des résultats de test, nécessité ou non d'une revue par un mainteneur sur un module spécifique.
5. Points de revue du mainteneur : périmètre open source, compatibilité API, couverture de test.

## 6. Exigences de test

- Toute modification de commande de pont / comportement d'outil / logique d'adaptateur doit être accompagnée de cas de test (ajouter `*_Tests.cs` sous `tests\ForgeMindServerTest\Task\`).
- Les tests d'intégration du serveur nécessitent un environnement d'éditeur UE ; les tests de traitement pur de données (SPK, scan) vont dans `tests\ForgeMind.PublicTests\`, sans dépendance au moteur.
- Les cas doivent passer de manière stable dans l'ordre par défaut (fail-fast, arrêt au premier échec).

## 7. Contribution documentaire

- La documentation chinoise se trouve dans `docs\zh-CN\` ; le contenu doit être conforme aux faits du code source, et les points incertains sont marqués « à confirmer ».
- Toute modification de la liste des outils exposés doit être répercutée dans `tools-reference.md`.
- Les capacités commerciales (syntaxe DSL, mécanisme d'autorisation) ne font l'objet que d'un aperçu dans la documentation, sans détail interne.

## 8. Code de conduite

- Respectez les décisions de conception existantes (protocole de pont, contrats d'outils, format SPK) ; ouvrez une discussion avant toute modification majeure.
- Ne dénigrez pas les concurrents publiquement ; pour les contenus promotionnels, voir la discipline de communication dans `promo.md`.

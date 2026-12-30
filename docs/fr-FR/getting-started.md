# Prise en main de ForgeMind

ForgeMind est une **plateforme de contrôle de moteur de jeu dont l'interface est MCP** : via le protocole MCP, elle expose aux clients d'IA les capacités d'Unreal Engine telles que la gestion de projet, la lecture d'assets, le lancement, la compilation et les opérations d'éditeur ; l'implémentation actuelle cible UE et la plateforme est extensible. La version OpenSource couvre l'ensemble d'outils du moteur et les capacités de pont ; la version commerciale ajoute notamment la génération d'assets DSL (voir §5).

Toutes les étapes de ce guide peuvent être réalisées à partir de la **tranche open source** (`OpenSource\` + `UEProject\` + `tests\`).

## 1. Prérequis

- SDK .NET (compilation de l'hôte et des plugins).
- Unreal Engine 5.0–5.9 (éditeur inclus) ; le projet d'exemple est `UEProject\ForgeMind_5_0\ForgeMind_5_0\ForgeMind_5_0.uproject`.
- Un client compatible MCP (Claude Desktop / Cursor / un client personnalisé conviennent).

## 2. Compiler le serveur et les plugins

```powershell
# Hôte
dotnet build OpenSource\ForgeMindServer\ForgeMindServer.csproj
# Plugins (après compilation, placez la DLL + le fichier .manifest.json du même nom dans le répertoire plugins de l'hôte)
dotnet build OpenSource\ForgeMind.OfflineEngineKit\ForgeMind.OfflineEngineKit.csproj
dotnet build OpenSource\ForgeMind.Assets\ForgeMind.Assets.csproj
dotnet build OpenSource\ForgeMind.Knowledge\ForgeMind.Knowledge.csproj
dotnet build OpenSource\ForgeMind.Candela\ForgeMind.Candela.csproj
```

> Ne compilez pas directement l'ensemble de `ForgeMind.sln` (il contient des références à des projets commerciaux, et le répertoire commercial n'est pas distribué avec la tranche). Les plugins peuvent également être fournis déjà compilés par le distributeur.
>
> `ForgeMind.Candela.Core` est une bibliothèque de classes partagée (tokenizer BPE, stockage de corpus, format des paquets de modèle, détection des capacités CPU), référencée par le plugin `ForgeMind.Candela` et par l'entraîneur `Tools/Wick` ; elle **ne nécessite aucun déploiement séparé**. L'outil `candela` lit uniquement le répertoire de paquets de modèle déployé à côté du plugin (`Candela/`, `Models/Candela/`, ou le répertoire indiqué par la variable d'environnement `CANDELA_MODEL_DIR` / le paramètre `packageDir`) et **ne télécharge aucun modèle depuis le réseau** ; si aucun paquet de modèle n'est déployé, l'outil renvoie un échec en indiquant les emplacements recherchés.

## 3. Démarrage

1. **Démarrer le serveur** (HTTP persistant par défaut, port 8765) :

   ```powershell
   dotnet run --project OpenSource\ForgeMindServer\ForgeMindServer.csproj
   # ou exécutez le binaire compilé ForgeMindServer.exe ; ajustable via --port N / --stdio / FORGEMIND_PORT
   ```

2. **Ouvrir l'éditeur UE et le projet d'exemple** : lancez `ForgeMind_5_0.uproject` avec UE ; dans l'éditeur, le plugin `ForgeMindForUE` démarre automatiquement le client de pont et se connecte à l'hôte.

3. **Configurer le client** : ajoutez le serveur dans votre client MCP :

   ```json
   { "mcpServers": { "forgemind": { "url": "http://127.0.0.1:8765/mcp" } } }
   ```

   Une fois connecté, la liste des outils apparaît (4 outils intégrés à l'hôte + 10 outils injectés par les plugins, soit 14 au total ; le nombre dépend du déploiement réel dans le répertoire `plugins\`).

## 4. Première utilisation

- Utilisez l'outil `engine` pour consulter les informations sur le moteur courant ;
- Utilisez `project` / `project_files` pour consulter le projet d'exemple et ses fichiers ;
- Utilisez `launch` pour démarrer l'éditeur et `editor` pour les opérations dans l'éditeur ;
- Utilisez `asset` pour lire la structure des assets du projet ;
- Utilisez `knowledge` pour rechercher dans les connaissances du projet.

> Les tâches longues (launch/build, etc.) s'exécutent de manière asynchrone ; utilisez `get_task_result` pour en récupérer le résultat, `list_executing_tasks` pour voir les tâches en cours et `cleanup_tasks` pour les nettoyer.

## 5. Version commerciale (DSL)

Les modules Commercial relèvent d'une distribution commerciale distincte et ne sont pas inclus dans le dépôt OpenSource. La version commerciale fournit la **génération d'assets DSL** : décrire en texte lisible par l'humain des contenus tels que les Blueprints et les matériaux, puis les convertir en assets du moteur ; les outils DSL concrets, les capacités de conversion de texte et les détails de syntaxe sont définis par la documentation de la version commerciale. Les capacités de licence commerciale relèvent également de Commercial. OpenSource ne contient aucun outil DSL.

## 6. Pour aller plus loin

- Architecture et mécanismes : `architecture.md`
- Liste des outils et paramètres : `tools-reference.md`
- Développement et contribution : `development-guide.md` / `contributing.md`
- Questions fréquentes : `troubleshooting.md`

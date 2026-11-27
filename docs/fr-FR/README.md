# Documentation ForgeMind en français

ForgeMind — une plateforme de contrôle de moteur de jeu dont l'interface est MCP : elle expose aux clients d'IA, via le protocole MCP, des capacités d'Unreal Engine telles que la gestion de projet, la lecture d'assets, le lancement, la compilation et les opérations d'éditeur. L'implémentation actuelle cible UE (5.0–5.8) ; la conception de la plateforme permet de l'étendre à d'autres moteurs.

> Ce document porte sur la **tranche open source publique** : `OpenSource\` (hôte et plugins), `UEProject\` (projet d'exemple), `tests\` (tests). Les capacités commerciales (génération d'assets DSL, implémentation de l'autorisation commerciale) ne sont présentées qu'à titre de synthèse et ne font pas partie de la distribution OpenSource ; OpenSource conserve les abstractions d'autorisation nécessaires ainsi qu'une implémentation ouverte.

## Index de la documentation

| Document | Contenu |
|---|---|
| [Prise en main](getting-started.md) | Prérequis, compilation, démarrage, première utilisation |
| [Architecture](architecture.md) | Hôte / plugins / protocole de pont / scan et SPK |
| [Référence API](api-reference.md) | Protocole MCP, protocole de pont, contrats d'outils |
| [Référence des outils](tools-reference.md) | Ensemble des outils MCP et de leurs paramètres |
| [Guide de développement](development-guide.md) | Compilation, débogage, ajout d'outils / d'adaptateurs, tests |
| [Guide de contribution](contributing.md) | Périmètre open source, processus de PR, exigences de test |
| [Dépannage](troubleshooting.md) | Problèmes courants et solutions |
| [Feuille de route](roadmap.md) | Orientations prévues |
| [Communication externe](promo.md) | Présentation du projet et discipline de communication |
| [Sécurité](security.md) | Conception de sécurité et bonnes pratiques |

## Aperçu du périmètre open source

```
OpenSource\
  ForgeMindServer               Hôte MCP (4 outils intégrés + chargement de plugins + pont TCP)
  ForgeMind.OfflineEngineKit    Outils moteur / projet / lancement / compilation / éditeur (plugin)
  ForgeMind.Assets              Lecture hors ligne des .uasset (plugin)
  ForgeMind.Knowledge           Récupération de connaissances (plugin)
  ForgeMind.Candela             Point d'entrée du modèle de traduction local Candela (plugin, CPU uniquement)
  ForgeMind.Candela.Core        Noyau partagé Candela (tokenizer BPE, stockage de corpus, format des paquets de modèle, détection des capacités CPU)
  ForgeMind.Scan.Abstractions   Données de scan et abstractions Provider
  ForgeMind.Scan               Lecture et empaquetage SPK
  ForgeMind.Scan.Unreal        Implémentation du scan Unreal Engine
  ForgeMind.EngineScanner       CLI de scan autonome, génère directement des .spk
  ForgeMind.Speedy             Infrastructure de base SPK
UEProject\ForgeMind_5_0         Projet UE d'exemple (5.0–5.8)
tests\                          Tests unitaires publics + tests d'intégration du serveur
```

## Licence

Le contenu publié dans OpenSource est distribué sous Apache-2.0. Les modules Commercial ne font pas partie de la distribution OpenSource et sont concédés sous une licence commerciale distincte.

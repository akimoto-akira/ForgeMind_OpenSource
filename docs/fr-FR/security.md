# Sécurité de ForgeMind

Ce document décrit la conception de sécurité et les recommandations d'usage dans la tranche publique.

## 1. Périmètre des communications locales

- **Le mode HTTP n'écoute que sur la boucle locale** : `McpHttpServer` enregistre de manière fixe `http://127.0.0.1:{port}/` (par défaut `8765`, modifiable via `--port` / `FORGEMIND_PORT`), avec pour seuls points d'accès `POST /mcp`, `DELETE /mcp`, `GET /sse`, `GET /mcp` (SSE) et `POST /messages`. **Ce canal n'applique aucune vérification de token / d'API Key** ; son périmètre repose entièrement sur la « liaison à la boucle locale » ; s'il est exposé à l'extérieur via un proxy inverse ou une redirection de port, cela équivaut à publier le contrôle du moteur de la machine locale.
- **Le pont est un TCP local** : l'hôte `ForgeMindServerBridgeServer` ne se lie qu'à `127.0.0.1` ; le port est attribué dynamiquement par le système (il n'est pas constant) ; les informations de découverte sont écrites dans `%USERPROFILE%\.forgemind\bridge.json`, puis lues par l'adaptateur de moteur qui effectue la poignée de main.
- **Identifiants d'accès au pont** : dans `bridge.json`, `token` sert à la poignée de main de la première trame, et `reserve2` est un ensemble chiffré de 20 jetons de requête (transmis dans le champ `rt` lors des requêtes ; tout jeton hors de cet ensemble est rejeté) ; `reserve1` / `reserve2` sont chiffrés en AES-128-CBC/PKCS7, la clé étant dérivée des 16 premiers octets du SHA-256 du code machine, et elle est **écrite en clair dans le champ `reserve3` du même fichier** — ce fichier ne peut donc pas être considéré comme confidentiel, et le supprimer ne réinitialise aucun état (sur la même machine, la clé peut être redérivée et l'heure du premier démarrage consignée dans `reserve1` peut être déchiffrée).
- **Le pont est exclusif à un seul hôte** : avant de démarrer le pont, l'hôte vérifie le `pid` de `bridge.json` ; si un hôte actif existe déjà, il se contente d'un avertissement et saute le démarrage du pont (`[Bridge] Another host (pid X) already runs the bridge — skipping bridge startup`), afin d'éviter que deux hôtes se disputent la connexion au même adaptateur.
- **Limites de trames et de sessions** : la limite de trame du pont `MaxFrameBytes` = 16 Mo ; au-delà, la trame est rejetée directement ; une session inactive pendant 90 s est abandonnée (`[Bridge] Dropping silent session`). Le contenu des trames **n'est pas chiffré** : seul un préfixe de longueur est ajouté devant le JSON.
- N'exposez pas le port du serveur sur l'internet public ; pour un usage distant, placez-le sur un réseau de confiance et faites-le transiter par un canal sécurisé (par exemple un tunnel SSH).

## 2. Intégrité des plugins

- Lors du chargement de chaque DLL, `PluginLoader` de l'hôte appelle `PluginIntegrityVerifier.Verify(manifest, dllBytes)` ; le résultat se répartit en quatre états :

| État | Condition de déclenchement | Comportement de l'hôte |
|---|---|---|
| `Trusted` | manifest présent, `PayloadHash` identique au SHA-256 de la DLL, `Signature` validée par une clé publique de confiance | chargement, journal `integrity verified (Trusted)` |
| `Development` | pas de manifest, ou manifest sans `Signature` déclarée | chargement (confiance ouverte, simple journalisation) |
| `IntegrityMismatch` | `PayloadHash` ne correspond pas au contenu réel de la DLL | **chargement refusé** : `PayloadHash does not match the DLL content` |
| `SignatureInvalid` | `Signature` déclarée mais aucune clé publique de confiance ne la valide | **chargement refusé** : `signature could not be verified by any trusted public key` |

- Les clés publiques de confiance proviennent du fichier `plugin-signing-trusted.keys` placé à côté de l'exécutable de l'hôte (une clé publique RSA au format DER Base64 par ligne, les commentaires `#` et les lignes vides étant ignorés) ; ce fichier n'est pas versionné et est déposé par le processus de distribution officiel ; **s'il est absent ou vide, la liste est vide, tous les plugins tombent dans la branche `Development` et la vérification de signature est de fait ignorée** — c'est la forme normale d'un déploiement communautaire ou auto-compilé, mais cela signifie que « la vérification de signature passe » ne peut pas être considéré comme un préalable par défaut.
- Les données signées ne couvrent pas uniquement le hachage : `BuildSignPayload` concatène les champs d'identité du manifest (ModuleId / PublisherId / Version / Capabilities / plage de compatibilité) et le `PayloadHash` en une chaîne canonique avant signature ; ces champs ne peuvent donc pas être falsifiés isolément (algorithme RSA PKCS#1 v1.5 + SHA-256).
- Formes de déploiement des plugins : les DLL isolées à la racine de `plugins\` (déposées manuellement) et les paquets en sous-répertoire `plugins\<nom_du_paquet>\` (DLL principale + `.manifest.json` du même nom + dépendances, générés par le staging de l'hôte de test) sont tous chargés ; `PluginLoader` ne parcourt à la fois que le premier niveau d'un répertoire, et `EnsurePluginsLoaded()` se charge de parcourir les répertoires de chaque paquet. `FORGEMIND_PLUGINS_DIR` peut remplacer le répertoire racine. Un échec d'analyse du manifest, un échec de chargement de type ou une dépendance manquante ne font que sauter le paquet concerné (journal préfixé `[Plugins]`), sans interrompre l'hôte.
- Les outils injectés par les plugins s'exécutent **dans le même processus que l'hôte** ; le code d'un plugin est donc équivalent aux privilèges du code de l'hôte ; n'installez que des plugins de sources fiables (compilés à partir de la tranche publique ou publiés officiellement).

## 3. Modèle d'autorisation

**Mécanismes de sécurité publiables** :
- `IAuthorizationService` : abstraction du point d'entrée d'autorisation de l'hôte, dont l'implémentation par défaut est `OpenAuthorizationService` (capacité communautaire, qui **renvoie directement une autorisation pour n'importe quelle capability**, n'analyse aucun fichier de licence et ne génère aucune autorisation d'essai). Ce point d'entrée est exposé via `ForgeMindServerHost.Authorization` et constitue le seul endroit où l'hôte décide « si une capacité est autorisée ».
- ServiceOverride de confiance : un plugin peut remplacer un service de l'hôte par type d'abstraction via `serviceOverrides` dans son manifest ; l'hôte lui-même ne connaît pas la notion de « commercial » et remplace uniquement par type ; si `OnLoad` échoue après l'application, `PluginLoader` annule les remplacements déjà effectifs.
- **Le remplacement d'un service sensible à la sécurité exige une double condition** : remplacer `IAuthorizationService` requiert à la fois ① que le `ModuleId` du manifest figure dans `SecurityOverrideAllowlist` (actuellement uniquement `ForgeMind.Authorization.Commercial`) et ② que l'état d'intégrité soit `Trusted` (signature validée par une clé publique de confiance). Un plugin non signé qui ne ferait que falsifier le ModuleId est rejeté (journal `ServiceOverride denied`).
- Vérification d'identité des plugins et validation du manifest : voir §2 (`PluginIntegrityVerifier` / `PluginSigningKeys`).
- Authentification de la connexion au pont : l'adaptateur réalise la découverte locale et la poignée de main par `token` sur la première trame via `bridge.json`, puis les requêtes suivantes portent le jeton de requête `rt` (voir §1).

**Licence commerciale** : Core fournit l'abstraction `IAuthorizationService` et le mécanisme d'extension ServiceOverride de confiance. L'implémentation de la licence commerciale est un plugin à code fermé ; le protocole de licence concret, l'émission, la validation et la logique de liaison ne font pas partie de la tranche publique.

## 4. Permissions des outils

- **Il n'existe aucun verrou de permission au niveau des outils dans la tranche open source** : dans chaque plugin, `ServerPermissionChecker.RequirePermission` renvoie systématiquement `null` (c'est-à-dire « ne bloque pas »), et l'admission d'un outil est en pratique décidée par `ITool` lui-même — s'il valide les paramètres, s'il restreint les chemins, s'il exige un moteur connecté.
- Les seuls moyens d'isolation de bout en bout sont au nombre de trois : la liaison à la boucle locale (§1), l'intégrité des plugins (§2) et `IAuthorizationService` (§3, permissif par défaut en open source). Par conséquent, **un processus capable d'envoyer des requêtes à un client MCP peut de fait piloter le moteur de la machine locale**.
- Les exceptions des outils sont interceptées au niveau MCP : les points d'accès HTTP renvoient uniformément `500 Internal server error` (texte brut, sans pile d'appels), les détails étant écrits dans les journaux (préfixes `[MCP]` / `[Bridge]` / `[Plugins]`) ; un échec propre à un outil est renvoyé sous forme d'erreur structurée via `ToolResult`.

## 5. Recommandations d'usage

- N'ouvrez le port MCP qu'à des clients de confiance : le canal HTTP n'a pas d'authentification, et un client dispose de capacités de pilotage du moteur, soit l'équivalent des droits d'administration de la machine.
- `bridge.json` contient un `token`, un ensemble de jetons de requête et une **clé AES en clair** (`reserve3`) ; il doit être considéré comme un identifiant local : ne l'exposez pas à des processus non fiables sur une machine partagée et ne le copiez pas sur une autre machine (la clé est dérivée du code machine local et devient invalide en changeant de machine).
- Lorsque plusieurs utilisateurs partagent la même machine Windows, surveillez les droits d'accès à `%USERPROFILE%\.forgemind\` et gardez à l'esprit que tout processus peut lire les fichiers de découverte qu'il contient.
- Lors de la distribution officielle, déposez les clés publiques de confiance via `plugin-signing-trusted.keys` ; sinon la vérification de signature est de fait désactivée ; dans un environnement auto-compilé, ne placez impérativement que des plugins que vous avez vous-même vérifiés.
- Maintenez à jour les plugins, l'hôte et le projet d'exemple afin de bénéficier rapidement des correctifs de sécurité.
- Pour signaler un problème de sécurité, utilisez les canaux du distributeur et évitez de divulguer publiquement les détails de vulnérabilités non corrigées.

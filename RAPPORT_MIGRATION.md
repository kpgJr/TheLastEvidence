# Rapport de migration Unity — The Last Evidence

> Phase 1 (analyse en lecture seule), 2026-12-01. **Aucun fichier du projet n'a été modifié**, ce rapport est le seul fichier créé.

## 0. À lire en premier : la situation réelle est différente de celle prévue

| | Supposé dans la mission | Constaté |
|---|---|---|
| Version du projet | 6000.4.x | **6000.6.4f1** (`ProjectSettings/ProjectVersion.txt`, révision 12bfff696524) |
| Version disponible sur ce PC | 6000.8.x | **6000.6.8f1** (et aussi **6000.6.2f1**) dans `C:\Program Files\Unity\Hub\Editor\` |

Unity numérote ses versions `6000.<mineure>.<correctif>`. Ici, seule la dernière partie change (4 → 8) : c'est une **mise à jour de correctif** (bug fixes) dans la même branche Unity 6.6, pas un changement de version majeur. Les paquets embarqués (URP, uGUI/TextMeshPro, Timeline…) ont **exactement les mêmes versions** dans 6000.6.4 et 6000.6.8.

➡️ **Le risque est faible.** En revanche, un vrai problème a été trouvé, sans rapport avec le code : voir 1.5.

---

## 1. Identité du projet

### 1.1 Version
- `m_EditorVersion: 6000.6.4f1`

### 1.2 Pipeline de rendu : **URP** (Universal Render Pipeline) 17.6
- `GraphicsSettings.asset` et les 6 niveaux de `QualitySettings.asset` (Very Low → Ultra) pointent vers le même asset URP (guid `b96febc0…`). Niveau par défaut : 5 (Ultra).
- Espace de couleur : Linéaire.

### 1.3 Plateformes cibles
- **Meta Quest 2 / 3 / 3S** via **Android + OpenXR** : IL2CPP, ARM64, API minimum 32, Vulkan puis OpenGL ES 3, rendu *Single Pass Instanced*.
- **PC (Windows/macOS/Linux)** en mode clavier/souris.
- Scènes du build (`EditorBuildSettings.asset`) : `MainMenu`, `Investigation`, `Ending`.

### 1.4 Taille du projet
| Dossier | Taille |
|---|---|
| `Assets/TextMesh Pro` | 3,8 Mo |
| `Assets/_Project` (95 scripts C#, scènes, ScriptableObjects) | 1,6 Mo |
| `Assets/XR`, `Assets/XRI`, `Assets/Resources` | < 0,1 Mo |
| **Total `Assets/`** | **≈ 5,4 Mo** |

Aucune texture, aucun modèle 3D, aucun fichier audio : tout est généré par code (primitives Unity, sons synthétisés).
**Pourquoi le projet est-il lourd alors ?** Ce n'est pas le contenu : c'est la **première ouverture**. Le dossier `Library/` n'existe pas encore sur ce PC, donc Unity doit tout reconstruire : compiler les paquets (URP, XR, Input System…), importer et compiler les shaders URP. Les ouvertures suivantes seront beaucoup plus rapides.

### 1.5 ⚠️ Problème bloquant pour le casque : module Android absent de 6000.6.8f1

| Éditeur installé | Modules de plateforme |
|---|---|
| 6000.6.2f1 | **AndroidPlayer**, Windows |
| 6000.6.8f1 | WebGL, Windows — **pas d'Android** |

Le jeu VR tourne sur le Quest via un **APK Android**. Avec 6000.6.8f1 tel qu'installé, tu pourras ouvrir, compiler et tester le projet en mode PC, mais **pas construire l'APK pour le casque**. Pistes :
1. Demander à l'administrateur (ou au service informatique) d'ajouter le module **Android Build Support** (+ OpenJDK, Android SDK & NDK) à 6000.6.8f1.
2. Utiliser **6000.6.2f1**, qui a déjà le module Android. C'est un retour en arrière de 2 correctifs : Unity affichera un avertissement, mais dans la même branche 6.6 cela fonctionne en général. À valider avec l'équipe.

---

## 2. Paquets et dépendances

Comparaison entre `Packages/manifest.json` + `packages-lock.json` et les versions **recommandées par l'éditeur 6000.6.8f1** (lues directement dans ses fichiers d'installation).

### 2.1 Paquets VR/XR (en gras)
| Paquet | Version du projet | Recommandée par 6000.6.8 | Verdict |
|---|---|---|---|
| **com.unity.xr.openxr** (inclut *Meta Quest Support*) | 1.18.0 | 1.18.0 | ✅ identique |
| **com.unity.xr.interaction.toolkit** | 3.6.1 | 3.6.1 | ✅ identique |
| **com.unity.xr.management** | 4.7.0 | 4.7.0 | ✅ identique |
| **com.unity.xr.core-utils** (dépendance) | 2.6.0 | 2.6.0 | ✅ identique |
| **com.unity.xr.legacyinputhelpers** | 3.0.1 | 3.0.1 | ✅ identique — mais **non utilisé** par le code (voir bonus) |
| **com.unity.inputsystem** | 1.20.0 | 1.20.1 | 🟡 correctif dispo, mise à jour facultative |
| XR Hands, Meta XR SDK / Oculus | — | — | non utilisés (le projet passe uniquement par OpenXR) |

### 2.2 Autres paquets
| Paquet | Projet | 6000.6.8 | Verdict |
|---|---|---|---|
| com.unity.render-pipelines.universal (+ core, shadergraph) | 17.6.0 | 17.6.0 (intégré) | ✅ |
| com.unity.ugui (inclut TextMeshPro) | 2.6.0 | 2.6.0 (intégré) | ✅ |
| com.unity.timeline | 6.6.0 | 6.6.0 (intégré) | ✅ |
| com.unity.test-framework | 1.8.0 | 1.8.0 | ✅ |
| com.unity.multiplayer.center | 2.0.1 | 2.1.0 (intégré) | 🔄 Unity changera la version tout seul (paquet intégré à l'éditeur) |
| com.unity.ai.navigation | 2.0.14 | 2.0.16 | 🟡 correctif dispo, facultatif |
| com.unity.ide.rider | 3.0.38 | 3.1.0 | 🟡 facultatif (utile seulement si quelqu'un utilise Rider) |
| com.unity.ide.visualstudio | 2.0.26 | 2.0.26 | ✅ |
| com.unity.analytics | 3.8.2 | 3.8.2 | ✅ mais **ancien système, non utilisé** par le code |
| com.unity.collab-proxy (Unity Version Control) | 2.13.6 | 2.13.6 | ✅ mais **inutile** (l'équipe utilise Git) |
| com.unity.2d.sprite, com.unity.2d.tilemap | 1.0.0 | intégré | ✅ (jeu 3D : probablement inutiles) |
| com.unity.modules.* | 1.0.0 | intégré | ✅ |

**Conclusion paquets :** aucune mise à jour n'est obligatoire. Rien ne devrait être incompatible.

*Ce qui reste à vérifier :* je n'ai pas consulté le web. Les notes de version de 6000.6.5 à 6000.6.8 (https://unity.com/releases/editor/archive) peuvent être parcourues pour repérer un correctif touchant OpenXR / Android, mais pour une montée de correctif ce n'est pas indispensable.

### 2.3 SDK / plugins importés dans `Assets/`
- `Assets/TextMesh Pro/` : ressources essentielles TMP (importées par le menu « 1. Importer TextMeshPro »). Normal.
- `Assets/XR/`, `Assets/XRI/` : fichiers de réglages générés par XR Management / OpenXR / XRI. Normal.
- `Assets/Resources/BillingMode.json` : reste d'Unity IAP (achats intégrés), inoffensif.
- **Aucun** SDK tiers (pas d'`Assets/Plugins`, pas d'`Assets/Oculus`, pas d'`Assets/Samples`).

---

## 3. Code

- 95 scripts C#, 4 fichiers `.asmdef` (Runtime, Editor, Tests EditMode, Tests PlayMode). Les références des `.asmdef` (Input System, TMP, XRI, CoreUtils, XR Management, OpenXR, MetaQuestSupport, URP) existent toutes dans les versions de paquets ci-dessus.
- Le code est **déjà moderne** :
  - entrées uniquement via le **nouvel Input System** (`activeInputHandler: 1`, aucun `Input.GetKey` / `Input.GetAxis`) ;
  - recherche d'objets via `FindObjectsByType(...)` / `FindAnyObjectByType(...)` (aucun `FindObjectOfType` obsolète) ;
  - XRI 3.x avec les nouveaux espaces de noms (`Interactors`, `Inputs.Readers`) ; `TrackedPoseDriver` de l'Input System (pas celui de legacyinputhelpers) ;
  - aucun `ScriptableRenderPass` personnalisé, donc rien à adapter côté URP / Render Graph.

**Aucune correction obligatoire identifiée.** Points à surveiller dans le log de compilation (avertissements possibles, pas d'erreurs attendues) :

| Fichier : ligne | Constat | Action proposée |
|---|---|---|
| `Assets/_Project/Scripts/Core/PlatformMode.cs:37` | `XRSettings.isDeviceActive` (ancienne API XR, toujours valide) | Rien pour l'instant. Si un avertissement « obsolete » apparaît : se baser uniquement sur `XRGeneralSettings.Instance.Manager.activeLoader` (déjà testé à la ligne 35). |
| `Assets/_Project/Scripts/Editor/ProjectGenerator.cs:163-191` | `BuildTargetGroup.Android` passé aux API XR Management / OpenXR | Rien : c'est toujours la signature de ces paquets en 4.7 / 1.18. |
| `Assets/_Project/Scripts/Editor/ProjectGenerator.cs:27` | Chemin `Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage` | ✅ vérifié : le fichier existe bien dans 6000.6.8f1. |

La vraie validation sera la compilation en ligne de commande (phase 2), puis les tests automatiques fournis (6 EditMode + 2 PlayMode).

---

## 4. Bilan

### 4.1 Niveau de risque : **FAIBLE** (pour le code et les paquets)
- Même branche Unity (6.6), uniquement des correctifs ;
- paquets intégrés identiques, paquets XR identiques ;
- aucun SDK tiers, aucune API obsolète repérée, pas de rendu personnalisé ;
- projet léger et entièrement généré par code.

**Risque ÉLEVÉ côté pratique :** sans module Android dans 6000.6.8f1, impossible de construire l'APK du Quest (§ 1.5).

### 4.2 Actions proposées pour la phase 2 (dans l'ordre)
1. Créer la branche : `git checkout -b migration-unity-6000.6.8`
   (je propose ce nom plutôt que `migration-unity-6000.8`, qui serait trompeur).
2. Ne pas toucher à `Packages/manifest.json` dans un premier temps (aucune mise à jour obligatoire). Unity mettra à jour `packages-lock.json` lui-même (multiplayer.center 2.1.0).
3. Lancer l'ouverture/compilation sans interface (première exécution **longue** : reconstruction complète de `Library/`, compilation des shaders) :
   ```powershell
   & "C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "C:\Users\ebk8873\Desktop\TheLastEvidence" -logFile "C:\Users\ebk8873\Desktop\TheLastEvidence\unity_migration.log"
   ```
4. Lire le log, corriger les éventuelles erreurs `error CS` ou erreurs de paquets, relancer.
5. Lancer les tests automatiques en ligne de commande (EditMode puis PlayMode) pour valider la logique du jeu.
6. (Facultatif) mettre à jour Input System 1.20.1 et AI Navigation 2.0.16, recompiler, relancer les tests.
7. Mettre à jour ce rapport, puis faire un commit sur la branche (sans push avant ta confirmation).
8. Régler la question du module Android (§ 1.5) avant de tester sur le casque.

### 4.3 Impact sur tes coéquipiers
- Après l'ouverture avec 6000.6.8f1, Unity réécrira `ProjectSettings/ProjectVersion.txt` en **6000.6.8f1**, et `packages-lock.json` changera aussi. **Si ce commit est fusionné dans `main`, toute l'équipe devra passer en 6000.6.8f1** (Unity Hub leur proposera la version et leur affichera un avertissement sinon). À décider ensemble avant la fusion.
- Le passage 6000.6.4 → 6000.6.8 est sans douleur pour eux (installation de la nouvelle version, réimport automatique).
- Ceux qui construisent l'APK Quest devront installer le module **Android Build Support** pour 6000.6.8f1.
- Le README mentionne 6000.6.4f1 à trois endroits : à mettre à jour avec la migration.
- Si chacun ouvre le projet avec une version différente, `ProjectVersion.txt` va « faire le yoyo » entre les commits : mieux vaut tous être sur la même version.

---

## 5. Bonus : alléger le travail sur ton ordinateur

1. **Le contenu n'est pas le problème** (5 Mo, aucune texture) : limiter la taille d'import des textures n'apporterait rien ici.
2. **Retirer les paquets inutiles** (moins de code à compiler à chaque modification de script). Candidats, non utilisés par le code : `com.unity.analytics` (qui entraîne aussi `services.analytics` et `services.core`), `com.unity.collab-proxy`, `com.unity.xr.legacyinputhelpers`, `com.unity.2d.sprite`, `com.unity.2d.tilemap`, `com.unity.multiplayer.center`, et des modules comme `vehicles`, `cloth`, `wind`, `terrain`, `video`. ⚠️ Change le `manifest.json` partagé : à valider avec l'équipe, et à tester (compilation + tests) après chaque retrait.
3. **`.gitignore`** : `Library/`, `Temp/`, `Obj/`, `Logs/`, `UserSettings/`, `Build(s)/` sont bien ignorés. ✅
   En revanche, **le dossier `.utmp/` (57 fichiers de compilation Android native : CMake, ninja, fichiers `.o`) est versionné dans Git** par erreur. Proposition : ajouter `/.utmp/` au `.gitignore` et le retirer de l'index avec `git rm -r --cached .utmp` (les fichiers restent sur le disque).
4. **Toujours privilégier la ligne de commande** pour compiler, lancer les tests et construire l'APK (`-executeMethod LastEvidence.EditorTools.ProjectGenerator.BuildQuestBatch`), plutôt que l'éditeur graphique.
5. **Dans l'éditeur, quand tu l'ouvres** :
   - *Edit ▸ Project Settings ▸ Editor ▸ Enter Play Mode Settings* : désactiver le rechargement du domaine (*Reload Domain*) pour lancer le mode Play beaucoup plus vite (à tester : le code utilise des champs `static`, comme `PlatformMode`) ;
   - utiliser le niveau de qualité **Low** dans l'éditeur (le niveau par défaut est *Ultra*) ;
   - fermer les fenêtres inutiles (Scene + Game ouvertes en même temps = double rendu).
6. **Scène de test VR légère** : tester les interactions VR sans casque grâce au **XR Device Simulator** de XRI (déjà configuré dans `Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset`). Une petite scène avec seulement le rig VR (`RigFactory`) et quelques objets interactifs éviterait de charger toute la scène `Investigation`.
7. **Ne pas régénérer le projet complet** (menu « 2. Générer le projet complet ») sans raison : cela recrée toutes les scènes et les réglages, c'est l'opération la plus lourde.

---

**Fin de la phase 1.** Validée par l'utilisateur, avec pour objectif de tester en local (mode PC) avec 6000.6.8f1.

---

## 6. Phase 2 : résultat de la migration (2026-12-01)

Branche : `migration-unity-6000.6.8` (non poussée vers le dépôt distant).

### 6.1 Import et compilation
Commande lancée (sans interface graphique) :
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "C:\Users\ebk8873\Desktop\TheLastEvidence" -logFile "C:\Users\ebk8873\Desktop\TheLastEvidence\unity_migration.log"
```
- Résultat : **succès**. **0 erreur et 0 avertissement de compilation** (`error CS` / `warning CS`).
- Licence Unity : OK. Un message « Access token is unavailable » apparaît, sans conséquence.
- **Aucune modification de code n'a été nécessaire.**

### 6.2 Fichiers modifiés automatiquement par Unity
| Fichier | Changement |
|---|---|
| `ProjectSettings/ProjectVersion.txt` | 6000.6.4f1 → 6000.6.8f1 |
| `Packages/manifest.json` | Mises à jour automatiques : Input System 1.20.0 → 1.20.1, AI Navigation 2.0.14 → 2.0.16, Rider 3.0.38 → 3.1.0, Multiplayer Center 2.0.1 → 2.1.0 |
| `Packages/packages-lock.json` | Conséquence des mises à jour ci-dessus |
| `ProjectSettings/ProjectAuditorSettings.asset` | Simple réordonnancement de lignes, sans effet |
| `Assets/UniversalRenderPipelineGlobalSettings.asset` | La liste `m_RuntimeSettings` a été vidée par la nouvelle version d'URP. Probablement une réorganisation interne, **à vérifier visuellement** (éclairage, post-traitement) |

Fichiers générés **non commités** : `unity_migration.log` (journal), `.vsconfig` (configuration de Visual Studio créée par Unity).

### 6.3 Tests automatiques (6000.6.8f1)
| Suite | Résultat |
|---|---|
| EditMode (drapeaux, inventaire, énigmes, sauvegarde, données de l'affaire, 3 fins) | **6/6 réussis** |
| PlayMode (partie complète jusqu'à la bonne fin ; mauvaise accusation + chargement de sauvegarde) | **2/2 réussis** |

Commande utilisée (une fois par suite) :
```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe" -batchmode -nographics -projectPath "C:\Users\ebk8873\Desktop\TheLastEvidence" -runTests -testPlatform EditMode -testResults "C:\Users\ebk8873\Desktop\TheLastEvidence\Logs\tests_EditMode.xml"
```

### 6.4 Reste à tester à la main
- [ ] Ouvrir le projet dans Unity Hub avec **6000.6.8f1**, ouvrir `Assets/_Project/Scenes/MainMenu.unity`, puis **Play** (mode clavier/souris).
- [ ] Vérifier le rendu (éclairage, brouillard, post-traitement) à cause du changement dans `UniversalRenderPipelineGlobalSettings.asset`.
- [ ] Vérifier le son (ambiance, effets), les menus et les interactions (E, Tab, J, R, F).
- [ ] VR / Quest : **impossible avec 6000.6.8f1 pour l'instant** (module Android absent, voir § 1.5).

### 6.5 Pour travailler sur ta partie (le son) sans imposer 6000.6.8 à l'équipe
- Crée ta branche de travail à partir de `main` (pas à partir de cette branche).
- Au moment du commit, n'ajoute que tes fichiers (`Assets/...` + leurs `.meta`). Annule les 5 fichiers modifiés par Unity listés en 6.2 :
  `git restore ProjectSettings/ProjectVersion.txt Packages/manifest.json Packages/packages-lock.json ProjectSettings/ProjectAuditorSettings.asset Assets/UniversalRenderPipelineGlobalSettings.asset`
- Toujours en attente de validation : sortir `.utmp/` de Git (§ 5.3) et retirer les paquets inutiles (§ 5.2).

# PLAN : Tâche 1, amélioration du mode histoire

Branche locale : `feature/mode-histoire` (créée depuis `main` au commit `b520120`). Un commit local par étape, **aucun push**.

Décisions validées avec l'équipe le 2026-12-08 :
- les modèles 3D sont téléchargés directement depuis **Poly Haven** (CC0). Blender n'est pas installé, donc les `.blend` des ZIP ne sont pas lisibles par Unity ;
- la photo du détective utilise les **portraits existants** (`M_Portrait0/1/2`) ;
- **transition** : le mode histoire se joue dans la pièce du menu. Le joueur, devant le tableau de post-its, **recule** avec la même avancée fluide jouée à l'envers, jusqu'à se retrouver face au bureau. Le tableau reste visible mais grisé et non cliquable ;
- **git** : commits locaux uniquement.

---

## 1. Architecture actuelle

| Élément | Où | Remarque pour cette tâche |
|---|---|---|
| Moteur | Unity **6000.6.4f1**, URP 17.6, Input System 1.20, XRI 3.6, OpenXR 1.18 | Cible : **Meta Quest 3**, 72 Hz (mesuré : 72/72 images/s, GPU à 45-62 % dans le menu et l'intro). |
| Scènes | `MainMenu` → `Intro` → `Investigation` → `Ending` | Toutes **générées par code** (`Scripts/Editor/SceneFactory*.cs`, `Assets/Editor/*Setup.cs`) : on modifie le générateur, puis on régénère la scène. |
| Menu | `MainMenu` : bureau de détective 8 × 8 m (`SceneFactory.BuildMenuAffiche`), tableau de liège avec post-its (`PostItMenu`), séquence titre (`TitleSequence` : avancée en ligne droite vers le tableau, courbe *smootherstep*, vignette de confort) | « Mode histoire » existe déjà en post-it **désactivé** (« Bientôt »). « Jouer » = nouvelle partie, avec confirmation si une sauvegarde existe. |
| Intro cinématique | `Intro` : `IntroDirector` (bureau → voiture → façade → porte), décors séparés `Set_Office`, `Set_Car`, `Set_Facade` | Le bureau de l'intro est **un autre décor** que celui du menu. |
| Rig joueur | `RigFactory` : rig bureau (`PlayerController`) ou VR (`VRPlayerController` + `XROrigin`) ; `PlayerRigBootstrap` | Le rig du menu est créé **sans gameplay** (ni déplacement ni interaction). |
| Interaction | `PlayerInteraction` : rayon de 2,5 m depuis la caméra (PC) ou la manette droite (VR), touche E / gâchette → `IInteractable.Interact` | **Aucune préhension physique** : pas de saisie à la main, pas de Rigidbody sur les objets. Examen : `ObjectInspectionManager`. |
| Objets existants | `DrawerController` (tiroirs animés, sauvegardés), `SwitchController` (lampes), `PickupItem`, `DocumentObject`, `InspectableObject`, `DoorController` | Réutilisés et complétés. |
| Sauvegarde | `SaveManager` → `savegame.json` (JSON) ; `PersistentObject` + `ISaveable` pour l'état de chaque objet | N'existe **que** dans la scène `Investigation`. Rien pour l'intro ni le menu. |
| Assets | `Tools/TelechargerDecor.ps1` (PowerShell) télécharge les FBX 2K Poly Haven ; `Assets/Editor/DecorAssets.cs` règle échelle, matériaux et prefabs | PowerShell absent sous Linux → script Python équivalent. |

---

## 2. Choix techniques

### 2.1 Point d'entrée et sauvegarde (étape 1)
- **« Mode histoire »** activé : il reprend l'histoire en cours (s'il y a une sauvegarde d'histoire), sinon il la commence.
- **« Jouer »** (nouvelle partie) : confirmation si une sauvegarde existe (« La sauvegarde existante sera effacée »), puis effacement des **deux** sauvegardes et démarrage du mode histoire.
- Nouveau `StorySaveManager` → fichier séparé `story.json` : étape atteinte et état des objets (tiroirs, lampes, position des objets déplacés, verres cassés, téléphone…). Il réutilise `PersistentObject` et `ISaveable`, sans toucher au format de `savegame.json`. Sauvegarde automatique à chaque changement d'état, avec un délai d'une seconde.
- Pendant le mode histoire, le tableau-menu reste affiché mais **grisé** : `CanvasGroup.interactable = false`, `blocksRaycasts = false`, post-its assombris. Le laser ne s'y accroche plus.
- ⚠️ **Système partagé touché** : `SceneLoader` (nouvelles entrées) et `MainMenuUI`.

### 2.2 Transition (étape 2)
- Nouvelle étape de `TitleSequence` : **recul** depuis le tableau jusqu'à la place devant le bureau, avec la même courbe *smootherstep* et la même vignette. Le trajet a **deux segments** : d'abord le recul en ligne droite (l'inverse exact de l'avancée), puis un glissement latéral jusqu'au bureau, sur une zone dégagée par construction pour ne traverser aucun meuble. La tête n'est jamais tournée (confort VR).
- À l'arrivée, le rig du menu est remplacé, à la même pose, par un **rig de jeu** (déplacement et interactions actifs).

### 2.3 Le bureau du détective (étape 3)
- Le bureau de l'histoire **est la pièce du menu** (`BuildMenuAffiche`), enrichie. Le décor `Set_Office` de l'intro n'est plus utilisé par le mode histoire : il est conservé pour « Revoir l'introduction ».
- **Murs** : lambris bas `dark_paneled_wood` et papier peint `decrepit_wallpaper` (Poly Haven, CC0) avec une cimaise, au lieu de la couleur unie actuelle.
- **Photo du détective** : 3 cadres (bureau, mur, étagère) avec les portraits existants.
- **Mobilier Poly Haven** : `desk_lamp_arm_01` (remplace la lampe en primitives), `wall_clock`, `korean_public_payphone_01` (téléphone mural), `boombox` (radio), `classic_laptop` (PC), `drawer_cabinet` (meuble à tiroirs), `wooden_bookshelf_worn`, chaises `painted_wooden_chair_01`, décorations (`brass_vase_03`, `ceramic_vase_01`, `ceramic_vase_02`, `concrete_cat_statue`, `horse_statue_01`, `marble_bust_01`, `lion_head`).

### 2.4 Interactions physiques (étape 4)
Nouveau système commun PC et VR, dans `Scripts/Interaction/Physics/` :

| Composant | Rôle |
|---|---|
| `PhysicsGrabbable` | Rigidbody (masse réaliste), colliders simplifiés (boîtes ou capsules). L'objet tenu **suit la main par vitesse** (pas de téléportation) : il bute contre les murs et les meubles, il ne les traverse pas. Lourd (meuble, chaise) : la poussée est limitée, il glisse au lieu de voler. |
| `GrabController` (sur le rig) | **VR** : bouton de poignée (grip) près d'un objet ou en le visant (saisie à distance courte) ; la rotation suit la main. **PC** : clic gauche maintenu pour porter, molette pour rapprocher ou éloigner, R + souris pour tourner, relâcher pour poser. |
| `BreakableGlass` | Au-delà d'un seuil de vitesse d'impact : remplacé par des **fragments générés** (Rigidbody, disparition après 8 s), bruit de verre, état « cassé » sauvegardé. |
| `ReadablePaper` | Papier saisissable ; le tenir près des yeux (ou E pendant la prise) affiche le texte lisible (`DocumentUI`). |
| `WallPhone` | Combiné **détachable** du support (cordon dessiné), crochet commutateur, écoute quand le combiné est près de l'oreille (voix 3D sur le combiné), raccrochage en le reposant sur le support (aimantation). PC : E = décrocher (le combiné vient à l'oreille), E = raccrocher. Message d'invitation quand le joueur est à moins de 3 m pendant la sonnerie. |
| `ToggleDevice` | PC (écran allumé ou éteint), radio (audio 3D), lampes : sur la base de `SwitchController`, sauvegardé. |
| `ClockHands` | Aiguilles qui tournent à l'heure de l'histoire (nuit, 23 h 40). |
| Tiroirs | `DrawerController` existant (animation **kinématique** avec butées : pas de sortie de rail possible), branché sur les tiroirs du meuble. En VR, le tiroir se tire aussi avec la poignée de la manette. |

### 2.5 Véhicule et extérieur (étape 5)
- **Intérieur** : sièges avec volume (assise, dossier, appui-tête, cuir `brown_leather` CC0), volant torique, tableau de bord texturé, compteurs éclairés, rétroviseur, pare-soleil, levier de vitesse, porte-gobelet, plafonnier. L'éclairage intérieur est faible et chaud.
- **Extérieur** : HDRI de rue de nuit Poly Haven en ciel (CC0) et bâtiments du **Kenney City Kit Commercial + Roads** (CC0), avec fenêtres éclairées et pluie existante.
- **Gouttes** : texture de gouttes sur le pare-brise ; source candidate sur GitHub : [ATG-Simulator/RealTimeDynamicWindshieldWaterFX](https://github.com/ATG-Simulator/RealTimeDynamicWindshieldWaterFX) (MIT, à vérifier).
- **Voiture de police** : voiture de police du **Kenney Car Kit** (CC0, texturée), avec « POLICE » sur les flancs et le capot (décalques texte), sièges visibles à travers des vitres transparentes et rampe de gyrophares. Les gyrophares alternent rouge et bleu : deux lumières ponctuelles sans ombre éclairent le mur d'en face.
- **Porte** : derrière la porte de la façade, un **vestibule** reconstruit avec le même code que le hall de la scène `Investigation` (`BuildHall`), pour que ce qu'on aperçoit corresponde exactement à la scène d'arrivée.

### 2.6 Optimisation (étape 6)
- Textures : 2048 px max (1024 pour les petits objets), compression **ASTC** sur Android (l'équivalent Unity de KTX2), mipmaps.
- Maillages : compression de maillage *Medium* à l'import (l'équivalent de Draco dans Unity), pas de collider en maillage complet (boîtes et capsules uniquement), objets fixes marqués *Static* (batching statique).
- Lumières : un seul éclairage temps réel avec ombres (la lampe de bureau) ; gyrophares et lampes d'appoint sans ombre.
- Rapport : tailles avant/après (ZIP 4K → FBX 2K → taille dans le build), nombre de draw calls, images/s mesurées sur le Quest.

---

## 3. Assets retenus et licences

| Asset | Source | Licence | Usage |
|---|---|---|---|
| desk_lamp_arm_01, wall_clock, korean_public_payphone_01, boombox, classic_laptop, drawer_cabinet, painted_wooden_chair_01, brass_vase_03, ceramic_vase_01/02, concrete_cat_statue, horse_statue_01, marble_bust_01, lion_head, magnifying_glass_01, office_notepads, binder_notebook | Poly Haven | CC0 | Bureau du détective |
| dark_paneled_wood, decrepit_wallpaper, brown_leather | Poly Haven (textures) | CC0 | Murs, sièges de la voiture |
| HDRI de rue de nuit (`hansaplatz` ou `cobblestone_street_night`) | Poly Haven | CC0 | Paysage de la voiture |
| City Kit Commercial, City Kit Roads, Car Kit (voiture de police) | Kenney.nl | CC0 | Bâtiments, routes, voiture de police |
| Texture de gouttes | GitHub (candidat ATG-Simulator, MIT) | MIT, à vérifier | Pare-brise |
| Verres, clé, fragments | Générés en code | (création du projet) | Aucun modèle libre adapté trouvé |

ZIP de la racine **non utilisés** : les archives personnelles (labos, devoirs, wetransfer, etc.) ne sont ni ouvertes ni intégrées. `boombox_4k.blend.zip` est vide (0 octet) : le modèle est retéléchargé.

---

## 4. Fichiers à modifier ou créer

- `Scripts/Core/SceneLoader.cs`, `Scripts/UI/MainMenuUI.cs`, `Scripts/UI/Menu/PostItMenu.cs`, `Scripts/UI/Menu/TitleSequence.cs`
- Nouveaux : `Scripts/Story/StorySaveManager.cs`, `Scripts/Story/StoryDirector.cs`, `Scripts/Interaction/Physics/*.cs`
- `Scripts/Editor/SceneFactory.cs` (`BuildMenuAffiche`), `Scripts/Editor/SceneFactory.Intro.cs` (voiture, façade, police), `Assets/Editor/DecorAssets.cs` (nouveaux modèles)
- Nouveaux : `Tools/telecharger_assets.py` (remplace le script PowerShell sous Linux)
- `Scripts/Intro/IntroDirector.cs` : démarrage possible directement à la voiture
- Tests : `Tests/PlayMode/StoryTests.cs` (PC et VR simulée)
- `CREDITS.md`, `PLAN.md`, rapport final `RAPPORT_MODE_HISTOIRE.md`

---

## 5. Risques

| Risque | Parade |
|---|---|
| Physique et VR : objets qui traversent ou tremblent | Suivi par vitesse (pas de `MovePosition` forcé), détection de collision continue sur les petits objets, masse cohérente, interpolation. |
| Performance Quest (meubles Poly Haven à 10-50 k polygones) | Textures 1K/2K en ASTC, batching statique, un seul éclairage avec ombres, mesure sur le casque à chaque étape. |
| Le changement de rig entre le menu et le jeu provoque un saut en VR | Remplacement à la même pose, pendant une vignette ; testé au casque. |
| Régression du menu et des sauvegardes | Tests PlayMode existants et nouveaux à chaque étape ; `savegame.json` inchangé. |
| Les scènes générées écrasent des réglages manuels | Tout passe par le code du générateur, jamais par l'éditeur à la main. |
| Le téléphone public coréen n'a pas l'air d'un téléphone de bureau | C'est le seul téléphone mural CC0 du catalogue ; s'il ne convient pas, combiné modélisé en code sur un boîtier mural. |
| Les modèles Kenney sont stylisés, pas photoréalistes | Aucune voiture de police ni ville **réaliste** sous licence libre et téléchargeable automatiquement n'a été trouvée (les modèles réalistes sont payants ou sur Sketchfab avec un compte). Compromis : modèles Kenney retexturés et éclairés de nuit. Si l'équipe fournit un modèle CC-BY de Sketchfab, il pourra le remplacer. |

## 6. Questions ouvertes (hypothèses prises par défaut)

1. **« Mode histoire » et « Jouer »** : « Mode histoire » **reprend** l'histoire en cours, « Jouer » **recommence** (avec avertissement). Les deux mènent au mode histoire.
2. **Porte de la façade** : « l'intérieur correspond à la scène d'origine » est compris comme **le hall de la scène d'enquête** (là où le joueur arrive après la porte).
3. **Meubles déplaçables** : chaises, tabourets et petits meubles. Le grand bureau et les bibliothèques restent fixes, sinon le joueur pourrait bloquer la pièce.

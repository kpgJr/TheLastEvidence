# Rapport final : Tâche 1, amélioration du mode histoire

Branche locale `feature/mode-histoire` (depuis `main`, commit `b520120`), **aucun push**. Plan : `PLAN_MODE_HISTOIRE.md`.

| Commit | Étape |
|---|---|
| `11da292` | Plan |
| `596718b` | 1-2. Point d'entrée, sauvegarde `story.json`, menu grisé, recul fluide vers le bureau |
| `96728f1` | 3-4. Bureau du détective (textures Poly Haven, photos, mobilier) et interactions physiques |
| `6359972` | 5. Voiture, rue de nuit, voiture de police, vestibule |
| (ce commit) | 6. Optimisation Quest, rapport |

## Checklist

- [x] « Mode histoire » activé dans le menu : il reprend l'histoire en cours ou la commence ; « Jouer » recommence (avec confirmation).
- [x] Sauvegarde séparée `story.json` (étape, tiroirs, lampes, objets déplacés, verres cassés, téléphone) ; `savegame.json` inchangé.
- [x] Menu affiché mais grisé et non cliquable pendant le mode histoire.
- [x] Transition : recul fluide depuis le tableau jusqu'au bureau (même courbe que l'avancée, vignette de confort, aucune rotation de la tête).
- [x] Bureau = pièce du menu, murs Poly Haven (lambris et papier peint), photo du détective 3 fois.
- [x] Téléphone (combiné détachable), radio, lampe, horloge (aiguilles à l'heure de l'histoire), PC, clé, papiers lisibles, meubles déplaçables.
- [x] Interactions physiques PC et VR : prendre, poser, lancer, pousser ; verres qui se brisent ; tiroirs avec butées.
- [x] Voiture : sièges, volant, tableau de bord, rétroviseur, plafonnier ; gouttes sur le pare-brise effacées par les essuie-glaces ; ciel HDRI de nuit ; immeubles éclairés.
- [x] Voiture de police texturée, « POLICE » sur les flancs et le capot, sièges visibles derrière les vitres ; gyrophares rouge et bleu alternés qui éclairent la façade d'en face.
- [x] Derrière la porte : le hall de la scène d'enquête (recopié automatiquement).
- [x] Textures 2048 px au plus (1024 pour les objets de moins de 60 cm), ASTC ; compression des maillages ; colliders simples ; batching statique ; budget de lumières.
- [x] Inventaire des ZIP (`Tools/inventaire_zips.md`), `CREDITS.md` à jour.
- [x] Tests : EditMode 6/6, PlayMode 28/28 (modes PC et VR simulée) ; test manuel sur l'ordinateur validé par l'équipe.
- [ ] **Test au casque Quest 3 (72 images/s) : à faire**, avec le build `Builds/Android/TheLastEvidence_apres.apk`.

## Optimisation (étape 6) : avant et après

Outil : `Assets/Editor/OptimisationQuest.cs` (`Auditer`, `Appliquer`, `ConstruireApk`). Mesures brutes : `Tools/optimisation_audit_avant.txt`, `..._apres.txt`, `Tools/optimisation_build_avant.txt`, `..._apres.txt`.

| Mesure | Avant | Après | Écart |
|---|---:|---:|---:|
| Mémoire GPU estimée des textures (Quest) | 373,7 Mo | 295,5 Mo | −21 % |
| Textures avec copie CPU (Read/Write) | 56 | 0 | −56 |
| Données du build (scènes et assets) | 458,2 Mo | 335,7 Mo | −27 % |
| dont textures | 412,0 Mo | 293,8 Mo | −29 % |
| dont maillages | 27,2 Mo | 22,8 Mo | −16 % |
| Modèles FBX avec compression de maillage | 18 / 63 | 60 / 63 | |
| MeshCollider non convexes (menu) | 2 | 0 | |
| Rendus en batching statique : menu / intro | 25 / 111 | 136 / 225 | |
| **Taille de l'APK** | **251,0 Mo** | **273,7 Mo** | **+9 %** |

Réglages appliqués (Android) :
- **Textures** : ASTC 6×6 (ASTC HDR pour le ciel, ASTC 4×4 pour les palettes Kenney), 2048 px au plus, 1024 px pour les petits objets, 512 px pour les palettes ; plus de copie CPU ; mipmaps sur le décor. ASTC est le format natif du Quest : c'est l'équivalent de KTX2/Basis dans Unity.
- **Maillages** : compression *Medium* (l'équivalent de Draco dans Unity), plus de copie CPU.
- **Colliders** : les deux MeshCollider non convexes du menu (bureau métallique, meuble à tiroirs) sont remplacés par des boîtes. La cavité des tiroirs reste libre : un objet rangé dans un tiroir ouvert reste visible et saisissable.
- **Batching statique** : tout le décor fixe du menu et de l'intro. Tout ce qui bouge en est exclu : tiroirs, portes, objets saisissables, téléphone, horloge, essuie-glaces, gyrophares, décor qui défile, etc.
- **Lumières** : aucune ombre temps réel (budget : 1 au plus). Menu : 6 lumières temps réel. Intro : 24 au total, réparties entre les décors du bureau, de la voiture et de la façade. Les gyrophares et le plafonnier sont sans ombre.

**Taille de l'APK** : elle augmente de 9 %, alors que les données diminuent de 27 %. Les textures ASTC 6×6 contiennent moins de données, mais elles se compressent beaucoup moins bien dans le ZIP de l'APK que les anciennes (ASTC 4×4 par défaut). La compression LZ4HC des données a été essayée : 284 Mo, c'est pire. Le gain porte donc sur ce qui compte pendant le jeu sur le Quest (mémoire GPU, bande passante, temps de chargement), et non sur le téléchargement.

## Fichiers modifiés (principaux)

- **Code du jeu** :
  - `Scripts/Core/SceneLoader.cs` ; `Scripts/UI/MainMenuUI.cs` ; `Scripts/UI/Menu/PostItMenu.cs` et `TitleSequence.cs` ;
  - `Scripts/Player/RigFactory.cs` et `VRPointer.cs` ; `Scripts/Interaction/DrawerController.cs` et `SwitchController.cs` ;
  - `Scripts/Audio/AudioManager.cs` et `ProceduralAudio.cs` ;
  - `Scripts/Intro/IntroDirector.cs`, `PoliceBeacon.cs` et `Haptics.cs`.
- **Nouveau code** :
  - `Scripts/Story/*` : `StorySaveManager`, `StorySave`, `StoryDirector`, `DetectiveOffice`, `GrabController`, `GrabbableObject`, `BreakableGlass`, `ReadablePaper`, `WallPhone`, `ToggleDevice`, `ClockHands` ;
  - `Scripts/Intro/WindshieldRain.cs` et `SceneSky.cs`.
- **Outils d'éditeur** :
  - `Assets/Editor/DecorMenu.cs`, `DecorIntro.cs` et `OptimisationQuest.cs` (nouveaux) ;
  - `DecorAssets.cs`, `DecorScene.cs` et `MenuAfficheSetup.cs` ; `Scripts/Editor/SceneFactory.Intro.cs` ;
  - `Tools/telecharger_assets.py`.
- **Scènes régénérées** : `MainMenu.unity` et `Intro.unity`. `Investigation.unity` n'est pas modifiée.
- **Tests** : `Tests/PlayMode/StoryTests.cs`, `StoryOfficeTests.cs` et `StoryCarTests.cs`.

## Assets intégrés

Voir `CREDITS.md`, sections « Bureau du mode histoire » et « Trajet en voiture et arrivée » :
- 15 modèles et 3 textures Poly Haven (CC0, FBX 2K) ;
- le HDRI `cobblestone_street_night` (CC0) ;
- les Kenney City Kit et Car Kit (CC0).

## Limites connues et points à signaler

- **Modèles FBX 2K au lieu des `.blend` 4K des ZIP** : Blender n'est pas installé et Unity ne lit pas les `.blend`. Ce sont les mêmes modèles Poly Haven, téléchargés en FBX 2K.
- **Photo du détective** : ce sont des recadrages de l'affiche du jeu, qui remplacent `M_Portrait`.
- **`lion_head` exclue** : 47 000 triangles pour un bibelot.
- **Bureau volontairement sombre** (nuit, lampe de bureau, clair de lune).
- **Voiture de police et immeubles Kenney stylisés** : aucun modèle réaliste sous licence libre n'a pu être téléchargé automatiquement.
- **Gouttes du pare-brise procédurales** (texture mise à jour en code) : le projet GitHub ATG-Simulator n'a pas été utilisé.
- **Vestibule** : c'est une copie du hall de la scène `Investigation`, refaite à chaque régénération de l'intro.
- **`Investigation` compte 655 000 triangles** : c'était déjà le cas avant cette tâche, et elle n'a pas été modifiée. C'est le premier candidat si le Quest descend sous 72 images/s.
- **Draw calls et images/s** : non mesurés sans le casque.

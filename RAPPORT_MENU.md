# Rapport – bruits de pas, écran titre et menu « tableau d'enquête »

> **État : terminé et vérifié** sur la branche Git `menu-affiche` (créée **à partir de `audio-3d`** pour garder le travail audio).
> Les sections 1 à 5 sont l'analyse initiale. Les sections 6 à 9 décrivent les décisions, les modifications, la checklist de test et les réglages.

---

## 1. Bruits de pas et déplacement du joueur

### 1.1 Ancien son de pas

| Élément | Détail |
|---|---|
| Script | `Assets/_Project/Scripts/Player/FootstepController.cs` |
| Ajouté par | `RigFactory.cs` (rig bureau et rig VR, **seulement en jeu**, pas dans le menu) |
| Clip | `SfxType.Footstep`, **synthétisé en code** par `ProceduralAudio.Create` (0,16 s, mono, 22 050 Hz). Ce n'est pas un fichier : il restera dans le code, simplement plus utilisé. |
| Déclenchement | Un pas tous les **0,7 m parcourus** quand `HorizontalSpeed > 0,3 m/s` et que le joueur touche le sol. Pitch selon la surface (carrelage, moquette, béton, bois) ±8 %. |
| Source | `AudioSource` sur la racine du rig, **2D** (`spatialBlend = 0`), **aucun groupe de mixer** (`outputAudioMixerGroup = null`). |

### 1.2 Nouveau clip `Audio/footsteps.wav`

| Propriété | Valeur |
|---|---|
| Chemin | `TheLastEvidence\Audio\footsteps.wav` (hors `Assets/` → à copier, sans modification) |
| Format | WAV PCM **24 bits**, **stéréo**, **48 000 Hz**, ≈ **9,05 s** (2,6 Mo) |
| Contenu (analyse de l'enveloppe) | **≈ 17 pas réguliers**, un toutes les **≈ 0,53 s** (≈ 1,9 pas/s, rythme de marche normale), séparés par de courts silences. |

➡️ **C'est une boucle de plusieurs pas** : on appliquera le cas « lecture en boucle avec fondus courts + vitesse de lecture adaptée à la vitesse de déplacement ».
Comme il sera joué en 3D, il sera importé en **Force To Mono** (une source 3D est un point unique).

### 1.3 Comment le joueur se déplace

| Mode | Composant | Déplacement |
|---|---|---|
| **VR** | `VRPlayerController` (code maison, pas les providers de l'XR Toolkit) + `CharacterController` + `XROrigin` | **Déplacement continu au joystick gauche** (1,8 m/s, course 3,0 m/s), **rotation par paliers de 45°** au joystick droit. **Pas de téléportation** (aucun `TeleportationProvider` dans le projet). |
| Bureau | `PlayerController` + `CharacterController` | ZQSD/WASD, 4,2 m/s en course |

Point d'attention VR : `VRPlayerController.FollowHead()` déplace aussi la capsule quand le joueur **bouge physiquement la tête**. La vitesse mesurée inclut donc les petits mouvements de tête. Le nouveau script utilisera une vitesse **lissée** avec un seuil, pour ne pas jouer de pas quand on se penche.
Téléportation : comme elle n'existe pas, la règle « un ou deux pas à l'arrivée » est prévue dans le code (fonction `PasUnique()`), mais rien ne l'appellera pour l'instant.

---

## 2. L'affiche

- **Fichier** : `TheLastEvidence\Affiche.png` (racine du projet, **hors `Assets/`**), PNG **1402 × 1122 px**. À copier dans `Assets/UI/Affiche/Affiche.png`.
- **Ambiance** : film noir / polar rétro des années 1940-50, bureau de détective **de nuit**, très sombre, éclairé uniquement par une **lampe de bureau** chaude. Un détective en trench-coat et chapeau feutre regarde à travers une **loupe**, l'air soupçonneux. Contraste fort (clair-obscur), grain photographique.
- **Palette** (approximative) :

| Rôle | Couleur |
|---|---|
| Ombres / fond | brun-noir `#140A05`, noir bleuté `#0D0E12` |
| Lumière de la lampe | ambre-orangé `#E8932F`, reflets dorés `#F2B65A` |
| Trench-coat, bois | brun tabac `#7A4E28`, `#4A2E18` |
| Papiers, photos | parchemin `#D9B98A`, sépia, noir et blanc |
| Fils d'enquête | **rouge** `#B0201E` |

- **Typographie du titre** : **l'affiche ne contient aucun texte**, donc pas de titre à reproduire. Je propose une typographie dans le même esprit : un **serif élégant à fort contraste** (genre affiche de film noir), en ambre sur fond sombre.
- **Composition** :
  - **à gauche** : la lampe de bureau articulée (source de lumière), les étagères de livres, une sphère armillaire en laiton, une plante grimpante ;
  - **au centre** : le détective assis au bureau, avec la loupe ;
  - **au premier plan** : le bureau avec photos, porte-stylos, cendrier en verre, appareil photo argentique (à droite) ;
  - **à droite, à l'arrière-plan** : ⭐ **le tableau d'enquête**. C'est un panneau de **liège** fixé au mur derrière l'épaule gauche du détective (côté droit de l'image), qui occupe environ le **quart supérieur droit**. On y voit des photos en noir et blanc (un homme en chapeau, des bâtiments), une carte et des notes manuscrites, **reliées par des fils rouges** entre des punaises rouges. Une **grande horloge murale** à chiffres romains est accrochée au-dessus à droite.

---

## 3. Le menu actuel

| Élément | Détail |
|---|---|
| Scène | `Assets/_Project/Scenes/MainMenu.unity` (index 0 des Build Settings), **générée** par `SceneFactory.CreateMainMenu()` |
| Décor | `MenuBackdrop` : pièce 8 × 8 m, bureau + lampe au centre (z = 2,4), fenêtre au fond, pluie. **Le même décor sert à la scène `Ending`.** |
| Joueur | `PlayerSpawn` en (0, 0, 0), regard vers +Z ; `PlayerRigBootstrap` avec `gameplayRig = false` → rig **sans déplacement ni interaction** (rayon UI seulement en VR) |
| Script du menu | `UI/MainMenuUI.cs` : panneau `UIPanel` « THE LAST EVIDENCE » avec **Nouvelle partie**, **Continuer** (grisé sans sauvegarde), **Paramètres** (`SettingsUI`), **Crédits**, **Quitter** ; « Nouvelle partie » demande une confirmation (`ConfirmDialog`) si une sauvegarde existe. Musique : `AudioManager3D.JouerMenu` (mission audio). |
| Canvas | Créés au lancement par `UI/UIRoot.cs` : **VR → World Space** (`ModalCanvas` 1600 × 1000, échelle 0,0011, placé **1,5 m devant le joueur** et **recentré** s'il regarde ailleurs plus de 1,2 s) ; **bureau → Screen Space Overlay** (1920 × 1080) |
| Raycasters | VR : `TrackedDeviceGraphicRaycaster` sur le canvas, `worldCamera` = caméra du casque ; bureau : `GraphicRaycaster` |
| EventSystem | Créé par `UIRoot` : **VR → `XRUIInputModule`** (XR seulement, souris désactivée) ; **bureau → `InputSystemUIInputModule`** |
| Interacteur VR | `XRRayInteractor` « UIRayInteractor » sur la **manette droite**, clic UI = **gâchette droite** (envoyé à la main par `VRPlayerController.FeedUIPress`), laser + réticule (`VRPointer`) |
| Boutons | `UIFactory.CreateButton` : chaque clic joue `SfxType.Click` (**un son d'interface existe déjà**, il servira pour les post-its). |

---

## 4. Polices et assets visuels

| Type | Disponible |
|---|---|
| Polices | **Une seule** : `LiberationSans` (+ `LiberationSans SDF`, TextMeshPro par défaut). **Aucune police manuscrite ni de titre.** |
| Textures | **Aucune** : `Assets/_Project/Textures/` et `Models/` sont vides. Tout le décor est fait de **cubes et de couleurs unies**. |
| Matériaux utiles (`MaterialLibrary`) | `Cork` (liège), `Paper`, `Photo`, `RedString` (fil rouge), `WoodDark`, `Brass` (laiton), `LampShade` (émissif ambre), `Leather`, `Black`, `Window` |
| Déjà dans le jeu | Un tableau de liège avec fils rouges existe dans la pièce secrète (`InvestigationBoard`, scène Investigation) : même style à reprendre pour le menu. |
| Simulateur sans casque | `XRDeviceSimulatorSettings.asset` existe, mais **l'échantillon XR Device Simulator n'est pas importé**. Pour tester sans casque, on utilise le **mode clavier/souris** du jeu (automatique dans l'éditeur sans casque). |

**Polices proposées (gratuites, licence libre OFL)**, à télécharger depuis Google Fonts (dépôt GitHub `google/fonts`) :
- **Post-its** : **Caveat** (écriture au marqueur, très lisible), ou *Kalam* en alternative ;
- **Titre** : **Playfair Display** (serif à fort contraste, style affiche de film noir).

Je générerais ensuite les Font Assets TextMeshPro par script. ⚠️ Cela demande un **téléchargement depuis Internet** : j'attends votre accord.

---

## 5. Proposition de mise en scène

### 5.1 Option A (recommandée) : refaire le décor de la scène `MainMenu` existante

- **Pas de nouvelle scène, Build Settings inchangés.** Le décor du menu est reconstruit par un nouveau `MenuBackdropAffiche` dans `SceneFactory`, puis la scène `MainMenu` **seule** est régénérée en ligne de commande. `Ending` garde son décor actuel.
- **Reproduction de l'affiche en 3D** (dans la pièce 8 × 8 m, éclairage très bas, brouillard sombre) :
  - **à gauche** : bureau en bois sombre, **lampe articulée** (lumière ponctuelle ambre, ombres douces), étagères avec livres (cubes colorés), sphère en laiton, plante ;
  - **sur le bureau** : chapeau feutre, loupe, photos, appareil photo, cendrier ;
  - **au fond, en face du joueur** : ⭐ le **tableau de liège** (1,6 × 1,1 m) avec photos, notes, punaises et fils rouges, éclairé par une petite lumière rasante ; **horloge murale** au-dessus à droite ;
  - **l'affiche elle-même**, encadrée sur le mur de gauche (clin d'œil, pas de fond plat qui casserait la 3D en RV).
- **Trajet** : le joueur commence à environ 3,5 m du tableau, **face à lui**. Le bureau et la lampe sont à sa gauche, comme sur l'affiche. Comme on ne tourne jamais la tête du joueur, le tableau doit être droit devant dès le départ.

```
            mur du fond (z = +3,9)
   ┌────────────────────────────────────────┐
   │ étagères        [ TABLEAU ]  (horloge) │
   │                 [  liège  ]            │
   │  lampe ☼                               │
   │ [ bureau ]          ▲  arrivée (z≈2,7) │
   │  chapeau, loupe     │  1,2 m du tableau│
   │                     │                  │
   │ affiche             │  trajet ≈ 3 m    │
   │ encadrée            │  en 3 s          │
   │ (mur gauche)        ●  départ (z≈-0,5) │
   │                   titre flottant       │
   └────────────────────────────────────────┘
```

- **Séquence** :
  1. **Titre** : « THE LAST EVIDENCE » en Playfair Display ambre, flottant à environ 2,5 m devant le joueur, au-dessus du bureau. Apparition en fondu sur 1,5 s, avec une lueur douce.
  2. **Invitation** : environ 1 s plus tard, « Appuyez sur un bouton pour commencer » apparaît, avec une pulsation lente de l'opacité (cycle de 2 s). Détection de **n'importe quel bouton** avec `InputSystem.onAnyButtonPress` : gâchettes, grips, A/B/X/Y, Menu sur les manettes, et toute touche du clavier (Entrée, Espace…) ou clic de souris.
  3. **Avancée** : le titre s'efface, puis le **rig seul** (XR Origin / racine du joueur bureau) avance **en ligne droite** sur environ 3 m en **3 s**. La vitesse suit une courbe douce (accélération puis décélération progressives, sans à-coup). **La rotation de la tête n'est jamais touchée.** Une vignette (assombrissement des bords) est active pendant le trajet ; un réglage permet de la désactiver ou de la remplacer par un fondu au noir. Le joueur ne peut pas se déplacer seul : le rig du menu n'a pas de déplacement.
  4. **Menu** : les post-its apparaissent sur le tableau (petite animation : ils se « posent » un par un).
- **Musique** : `Menu_and_pause` démarre dès le titre (déjà en place), en **3D**, source placée **sur le tableau**. On entend donc la musique se rapprocher pendant l'avancée.

### 5.2 Option B : nouvelle scène d'introduction dédiée

- Nouvelle scène `Intro` (index 0) qui contient le décor de l'affiche, le titre et le trajet, puis charge `MainMenu` ou contient elle-même le menu.
- ⚠️ **Modifie l'ordre des Build Settings** (règle 5) et duplique une partie du menu.
- Avantage : le menu actuel resterait intact comme solution de secours. Inconvénient : plus de fichiers, et un chargement de scène entre le titre et le menu.

**Je recommande l'option A.**

### 5.3 Maquette du menu post-it (canvas World Space fixé sur le tableau)

```
 ┌──────────────────────── TABLEAU DE LIÈGE (1,6 × 1,1 m) ────────────────────────┐
 │  📷 photo        ╲ fil rouge                      📷 photo                       │
 │   (suspect)       ╲_____________                  (bâtiment)                     │
 │                                 ╲                                                │
 │    📌┌──────────┐      📌┌──────────────┐     📌┌──────────┐                       │
 │      │  JOUER   │        │ MODE HISTOIRE│       │ CONTINUER│   ← grisé sans       │
 │      │          │        │   Bientôt    │       │          │     sauvegarde       │
 │      └──────────┘ -3°    └──────────────┘ +2°   └──────────┘ -1°                   │
 │       jaune               rose (pâle,            vert                            │
 │                           non cliquable)                                         │
 │    📌┌──────────┐      📌┌──────────┐        📌┌──────────┐                       │
 │      │ OPTIONS  │        │ CRÉDITS  │          │ QUITTER  │                       │
 │      └──────────┘ +3°    └──────────┘ -2°      └──────────┘ +1°                    │
 │       bleu                orange                 rouge pâle                      │
 │                                                    📝 note « Affaire Lemaire »  │
 └──────────────────────────────────────────────────────────────────────────────────┘
```

- Post-its d'environ **20 × 20 cm**, texte en Caveat d'environ 4 cm de haut, lisible à 1,2 m.
- Ombre portée douce, punaise rouge en haut (ou bout de scotch), rotation fixe de quelques degrés (tirée au hasard une seule fois, pour qu'elle ne change pas à chaque lancement).
- **Survol** (rayon de la manette ou souris) : le post-it se soulève (échelle × 1,08, avance de 1 cm vers le joueur, ombre plus grande) ; **clic** : son `Click` existant.
- **Jouer** = même comportement que « Nouvelle partie » aujourd'hui (confirmation si une sauvegarde existe). **Mode histoire** = « Bientôt », non cliquable. **Continuer, Options (Paramètres), Crédits, Quitter** gardent leur fonctionnement actuel. Paramètres, Crédits et la boîte de confirmation restent les panneaux actuels, qui s'ouvrent devant le joueur.
- Fonctionnement des boutons : canvas World Space **propre au tableau** (le menu ne doit pas être recentré comme `ModalCanvas`), `TrackedDeviceGraphicRaycaster` en VR et `GraphicRaycaster` en mode bureau (pour la souris), `worldCamera` = caméra du joueur ; décor du canvas avec `raycastTarget = false` pour ne pas intercepter les rayons ; collider du tableau sans incidence (le rayon UI vise le canvas).
- **Menu pause** : je propose de le **garder tel quel** pour l'instant (il s'affiche n'importe où dans le niveau, il n'y a pas de tableau derrière lui).

---

## 6. Décisions validées

Toutes les recommandations ont été acceptées : **option A** (décor de `MainMenu` refait, Build Settings inchangés), polices **Caveat** et **Playfair Display** téléchargées, titre « THE LAST EVIDENCE » en ambre, affiche encadrée dans le décor, `Menu_and_pause` en **mono** (3D depuis le tableau), **menu pause gardé tel quel**, pas joués aussi quand on marche physiquement (au-dessus du seuil), ordre des post-its **Jouer, Mode histoire, Continuer, Options, Crédits, Quitter**.

---

## 7. Ce qui a été fait

### 7.1 Fichiers créés

| Fichier | Rôle |
|---|---|
| `Assets/UI/Affiche/Affiche.png` | Copie identique de `Affiche.png` (vérifiée octet par octet) |
| `Assets/UI/Affiche/M_Affiche.mat` | Matériau de l'affiche (légère émission pour rester lisible dans le noir) |
| `Assets/_Project/Resources/Audio/footsteps.wav` | Copie identique de `Audio/footsteps.wav` (import : mono, 3D) |
| `Assets/_Project/UI/Fonts/Caveat.ttf`, `PlayfairDisplay.ttf` + `*_OFL.txt` | Polices libres (SIL Open Font License) et leurs licences |
| `Assets/_Project/Resources/Fonts/Caveat SDF.asset`, `PlayfairDisplay SDF.asset` | Font Assets TextMeshPro (dynamiques : les lettres sont générées au besoin) |
| `Assets/_Project/Scripts/UI/Menu/TitleSequence.cs` | Titre, invitation, détection de **n'importe quel bouton**, trajet vers le tableau, vignette / fondu au noir |
| `Assets/_Project/Scripts/UI/Menu/PostItMenu.cs` | Canvas World Space fixé sur le tableau : décor (photos, notes, fils rouges, punaises) et post-its |
| `Assets/_Project/Scripts/UI/Menu/PostItButton.cs` | Apparition et survol d'un post-it (il se soulève, l'ombre s'éloigne) |
| `Assets/_Project/Scripts/UI/Menu/ComfortVignette.cs` | Vignette de confort et fondu au noir attachés à la caméra (compatibles Quest, sans post-traitement) |
| `Assets/_Project/Scripts/UI/Menu/GraphiquesMenu.cs` | Petits visuels générés en code (punaise, ombre douce, relief du papier, vignette) et chargement des polices |
| `Assets/Editor/MenuAfficheSetup.cs` | Script d'éditeur (ligne de commande ou menu *The Last Evidence ▸ Menu ▸ Appliquer le menu affiche*) |
| `RAPPORT_MENU.md` | Ce rapport |

### 7.2 Fichiers modifiés

| Fichier | Modification |
|---|---|
| `Scripts/Player/FootstepController.cs` | Réécrit : boucle `footsteps`, fondus de 0,15 s, vitesse de lecture selon la vitesse, source **3D aux pieds**, groupe `Effets`, silence en pause, dans les menus et en examen. `PasUnique()` prévu pour une future téléportation. |
| `Scripts/Audio/AudioManager3D.cs` | `JouerMenu(Transform, bool spatial = false)` : option 3D pour la musique du menu (la pause reste en 2D). |
| `Scripts/UI/MainMenuUI.cs` | Si la scène a un tableau, construit les post-its avec **les mêmes actions qu'avant** ; sinon l'ancien panneau reste en secours. Crédits : mention des polices OFL. |
| `Scripts/Editor/SceneFactory.cs` | Nouveau `BuildMenuAffiche` (décor de l'affiche, tableau, séquence titre), utilisé par `CreateMainMenu`. Le décor de `Ending` n'a pas changé. |
| `Assets/Editor/AudioSetup3D.cs` | `Menu_and_pause` importé en mono. |
| `Assets/_Project/Scenes/MainMenu.unity` | **Modifié uniquement par l'API Unity** (`EditorSceneManager`) : l'objet `Environment` est reconstruit et `PlayerSpawn` est déplacé en (1,3 ; 0 ; −0,4). `Systems`, `UI`, `Global Volume` et `PlayerSpawn` sont conservés. |

Aucun asset existant n'a été supprimé (l'ancien pas synthétique reste dans `ProceduralAudio`). Les scènes de jeu (`Investigation`, `Ending`) et l'ordre des Build Settings sont inchangés (vérifié par le script).

### 7.3 Pas : quel cas s'applique ?

Le clip contient **≈ 17 pas en 9 s** : c'est une **boucle de plusieurs pas**. Il est lu en boucle tant que la vitesse lissée dépasse 0,25 m/s, avec un fondu de 0,15 s au départ et à l'arrêt. La vitesse de lecture suit la vitesse de déplacement (bornée entre 0,85 et 1,2), avec une légère variation selon le sol (carrelage plus sec, moquette plus étouffée). Quand le joueur s'arrête, la boucle est mise en pause et reprend au même endroit. Il n'y a pas de téléportation dans le jeu.

### 7.4 Vérification (phase 5)

- Commande exécutée (Unity fermé) :
  ```powershell
  & "C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod LastEvidence.EditorTools.MenuAfficheSetup.AppliquerTout -logFile "$PWD\unity_menu.log"
  ```
  Résultat : **0 `error CS`**, `[MenuAfficheSetup] TERMINÉ SANS ERREUR`, toutes les vérifications « OK » (pas en mono, polices, tableau, séquence titre reliée, MainMenuUI et PlayerSpawn conservés, Build Settings inchangés).
- **Test temporaire en Play Mode** (mode bureau, supprimé ensuite), qui a joué la séquence complète :
  - le titre s'affiche avec Playfair Display et `Menu_and_pause` joue en 3D (`spatialBlend = 1`) ;
  - après l'appui, le joueur arrive à **1,15 m** du tableau et le titre disparaît ;
  - 4 post-its sont cliquables sans sauvegarde (« Mode histoire » et « Continuer » sont grisés) ;
  - un **vrai rayon de souris** touche chaque post-it ;
  - le clic sur « Jouer » charge l'enquête ;
  - les pas sont en 3D au niveau des pieds, dans le groupe `Effets`, et silencieux à l'arrêt.

  Ce test a permis de corriger un bug : le `CharacterController` ignorait les petits déplacements, et le joueur ne bougeait pas.
- Tests du projet : **EditMode 6/6, PlayMode 2/2** réussis.
- **Non vérifiable ici** : le rendu visuel réel et le casque (rayon des manettes, confort). La checklist ci-dessous sert à le contrôler.

---

## 8. Checklist de test dans Unity

**Sans casque** : ouvrez `Assets/_Project/Scenes/MainMenu.unity` et appuyez sur **Play**. Le jeu passe en mode clavier/souris. L'échantillon *XR Device Simulator* n'est pas importé dans le projet ; le mode bureau suffit pour tout tester, sauf le rayon des manettes.
**Avec casque** : Quest Link + Play, ou build APK (voir `README.md` ; **reconstruire l'APK** pour voir les changements).

| # | Action | Résultat attendu |
|---|---|---|
| 1 | Play | Bureau sombre éclairé par la lampe ambrée à gauche, étagères, affiche encadrée sur le mur de gauche, tableau de liège avec photos et fils rouges **droit devant**, horloge à droite. Le titre **THE LAST EVIDENCE** apparaît en fondu (ambre, lueur douce). `Menu_and_pause` vient **du tableau**. |
| 2 | Attendre ≈ 2,5 s | « Appuyez sur un bouton pour commencer » apparaît et **pulse lentement**. |
| 3 | Appuyer sur **Entrée**, **Espace**, une autre touche ou un **clic** (bureau) / **gâchette, grip, A, B, X, Y, Menu** (casque) | Le titre s'efface et l'on **avance en douceur** (≈ 3 s, départ et arrivée progressifs) jusqu'au tableau. Les bords de la vue s'assombrissent légèrement pendant le trajet. **La tête n'est jamais tournée.** Toucher un bouton sans appuyer (capteur de contact) ne démarre rien. |
| 4 | Pendant le trajet | La musique devient plus présente (on se rapproche de sa source). Aucun pas ne joue, et le joueur ne peut pas se déplacer. |
| 5 | Arrivée | Les post-its se posent un par un : **Jouer** (jaune), **Mode histoire – Bientôt** (rose pâle, grisé), **Continuer** (vert, grisé avec « aucune sauvegarde » s'il n'y en a pas), **Options** (bleu), **Crédits** (orange), **Quitter** (rouge pâle). Écriture « marqueur », punaises rouges, petites rotations, ombres douces. Lisibles à environ 1,15 m. |
| 6 | Pointer un post-it (souris / rayon de la manette droite) | Il **se soulève** (plus grand, avancé vers vous, ombre plus marquée). « Mode histoire » ne réagit pas. |
| 7 | Cliquer **Options** puis **Crédits** | Son de clic. Les fenêtres habituelles s'ouvrent devant le tableau ; **Fermer** / Échap / B pour revenir. |
| 8 | Cliquer **Jouer** | Comme avant : confirmation s'il existe une sauvegarde, puis lancement de l'enquête. `Menu_and_pause` s'éteint, `Loop_jeux` démarre. |
| 9 | En jeu : marcher (ZQSD / joystick gauche), courir, s'arrêter | Pas **en boucle** pendant la marche, plus rapides en courant, **arrêt en fondu** dès qu'on s'immobilise. Le son vient **d'en dessous**. Plus étouffé sur la moquette du bureau. En VR : se pencher sans marcher ne déclenche pas de pas. |
| 10 | Échap / bouton Menu (pause) | Les pas se taisent, `Menu_and_pause` joue (en 2D) ; le **menu pause est inchangé** et fonctionne. |
| 11 | Pause ▸ Menu principal | Retour au menu **directement devant le tableau** (pas de titre la deuxième fois), post-its affichés. |
| 12 | Quitter | Arrête le Play (éditeur) ou ferme le jeu (build). |

---

## 9. Réglages faciles à ajuster

Sélectionnez l'objet indiqué **pendant le Play**, ou dans la scène `MainMenu` (Hierarchy ▸ `Environment`), puis réglez les valeurs dans l'Inspector. Les composants créés au lancement (pas, musique) se règlent dans le script, car ils sont recréés à chaque partie.

| Quoi | Où | Champ |
|---|---|---|
| Durée du trajet | `Environment ▸ SequenceTitre` (TitleSequence) | `Duree Trajet` (2 à 4 s, défaut 3) |
| Distance d'arrivée devant le tableau | idem | `Distance Arrivee` (défaut 1,15 m) |
| Vignette / fondu au noir / rien | idem | `Confort` (Vignette, FonduAuNoir, Aucun) |
| Force de la vignette | idem | `Intensite Vignette` (défaut 0,7) |
| Textes, couleur du titre, délai de l'invitation, pulsation | idem | `Titre`, `Sous Titre`, `Invitation`, `Couleur Titre`, `Delai Invitation`, `Periode Pulsation` |
| Couleurs des post-its | `Environment ▸ TableauEnquete` (PostItMenu) | `Couleurs` (une par option, dans l'ordre) |
| Taille, rotation, texte des post-its | idem | `Taille Post It`, `Rotation Max`, `Taille Texte`, `Couleur Encre` |
| Soulèvement au survol | `PostItButton.cs` | `agrandissementSurvol` (0,08), `decalageSurvol` (12 px ≈ 1,2 cm) |
| Volume des pas | `FootstepController.cs` | `volume` (0,35 ≈ −9 dB) |
| Seuil d'arrêt, vitesse de référence, fondu des pas | `FootstepController.cs` | `seuilVitesse` (0,25 m/s), `vitesseReference` (1,8 m/s), `dureeFondu` (0,15 s) |
| Volume de la musique du menu | `AudioManager3D.cs` | `volumeMenu` ; ou le groupe `Interface` du mixer `LastEvidence_Mixer` |
| Volume de tous les effets (pas compris) | Mixer `Assets/_Project/Resources/Audio/LastEvidence_Mixer.mixer` | Groupe `Effets` (en dB) |
| Décor (positions des meubles, lumières) | `Scripts/Editor/SceneFactory.cs`, méthode `BuildMenuAffiche` | Puis relancer la commande du § 7.4 (Unity fermé) ou le menu *The Last Evidence ▸ Menu ▸ Appliquer le menu affiche* |

> Pour revoir le titre après être revenu au menu pendant une même session, relancez le Play : la séquence complète ne se joue qu'au lancement du jeu.

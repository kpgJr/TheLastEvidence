# Rapport : décor avec les assets téléchargés

Branche : `decor-assets` (créée depuis `menu-affiche`). Les sections 0 à 7 sont l'**analyse (phase 1)**, écrite avant toute modification. La réalisation (phases 2 à 5) est en fin de document.

Il n'y a pas de `CLAUDE.md` à la racine du projet.

---

## 0. Ce qu'il faut retenir

1. **Les 30 téléchargements sont des archives `.blend.zip` de Poly Haven** (licence CC0), en résolution 4K. Le dossier `Textures/` est à la racine du projet, **hors de `Assets/`**, ce qui fait que Unity ne le voit pas. Il pèse 1,8 Go.
2. **Unity ne peut pas importer un `.blend` sans Blender installé**, et Blender n'est pas installé sur ce poste. C'est le principal blocage (voir la §2).
3. Il y a **28 modèles et 2 textures** : un parquet et un mur de pierre extérieur. **Il n'y a aucune texture de plâtre, de papier peint, de plafond, de moquette, de carrelage ou de béton.** Les murs et plafonds intérieurs ne peuvent donc pas être retexturés avec les fichiers fournis.
4. **Il manque les meubles clés de la pièce archives** : étagères métalliques et classeurs à tiroirs (voir la §6).
5. La scène `Investigation` est **générée par du code** (`SceneFactory.CreateInvestigation`). Je propose d'aménager le décor avec un script séparé, `Assets/Editor/DecorSetup.cs`. Il ouvrira la scène, rangera les anciens objets dans `_Ancien_Decor` et placera les prefabs. Il pourra être relancé sans risque, y compris après une régénération de la scène.

---

## 1. Inventaire du dossier `Textures/`

Tous les fichiers viennent de Poly Haven. Chaque archive contient un `.blend` et un dossier `textures/` en 4K (4096 px). Les normal maps sont au format **OpenGL** (`nor_gl`), qui est la convention de Unity : aucune inversion n'est nécessaire.

Voici ce que contiennent les archives :
- `diff` : la couleur (albedo), en JPG ou PNG.
- `rough` : la roughness, souvent en EXR.
- `metal` : le métal, en EXR.
- `nor_gl` : la normal map, en EXR.
- `alpha` ou `opacity` : la transparence.
- `disp` : la hauteur (displacement), présente seulement pour les deux textures de surface.
- **Aucune archive ne contient de map AO.**

Les dimensions et le nombre de polygones viennent de la fiche publique de chaque asset sur Poly Haven, et sont confirmés par le nom des fichiers. Les dimensions sont **L × P × H en mètres**. Je les revérifierai à l'import.

### 1.1 Modèles 3D

| Modèle | Ce que c'est | L × P × H (m) | Polygones | Maps | Zip | Verdict |
|---|---|---|---|---|---|---|
| `Television_01` | Télé cathodique | 0,60 × 0,47 × 0,46 | 1 918 | diff, rough, metal, nor | 15 Mo | ✅ léger |
| `metal_office_desk` | Bureau métallique de bureau | 2,00 × 0,95 × 0,79 | 6 898 | diff, rough, metal, nor | 20 Mo | ✅ échelle idéale |
| `vintage_wooden_drawer_01` | Commode ancienne à tiroirs | 1,72 × 1,01 × 1,09 | 5 184 | diff, rough, metal, nor | 30 Mo | ✅ |
| `painted_wooden_cabinet` | Petit meuble peint à étagères | 1,19 × 0,62 × 1,18 | 2 227 | diff, rough, metal, nor | 32 Mo | ✅ |
| `mid_century_lounge_chair` | Fauteuil années 50 | 1,01 × 1,19 × 1,17 | 6 148 | diff, rough, metal, nor | 45 Mo | ✅ |
| `plastic_monobloc_chair_01` | Chaise de jardin en plastique | 0,64 × 0,63 × 0,88 | 3 356 | diff, rough, metal, nor | 41 Mo | ✅ |
| `sofa_03` | Canapé 3 places | 2,73 × 0,93 × 1,12 | 8 004 | diff, rough, nor, opacity | 9 Mo | ✅ |
| `desk_lamp_arm_01` | Lampe d'architecte articulée | 0,62 × 0,41 × 0,88 | 25 710 | diff, rough, metal, nor, mask | 52 Mo | ⚠️ un peu lourde |
| `vintage_grandfather_clock_01` | Horloge comtoise | 1,00 × 0,80 × 2,19 | 12 604 | diff, rough, metal, nor, alpha | 32 Mo | ⚠️ voir la §5 (indice) |
| `fancy_picture_frame_01` | Grand tableau encadré | 0,60 × 0,02 × 0,46 | 938 | cadre et toile : diff, rough, nor | 51 Mo | ✅ |
| `postcard_set_01` | Cartes postales | 0,68 × 0,00 × 0,54 (lot) | 2 720 | diff, rough, nor | 21 Mo | ✅ |
| `office_notepads` | Blocs-notes | 1,10 × 0,66 × 0,02 (lot) | 666 | diff, rough, nor | 38 Mo | ✅ |
| `cigarette_case` | Étui à cigarettes | 0,32 × 0,10 × 0,02 (lot) | 16 912 | diff, rough, metal, nor | 29 Mo | ⚠️ lourd pour sa taille |
| `ceramic_vase_02` | Vase en céramique | 0,22 × 0,22 × 0,31 | 2 756 | diff, rough, nor | 28 Mo | ✅ |
| `wine_bottles_01` | Bouteilles de vin avec étiquettes | 0,68 × 0,08 × 0,33 (lot) | 28 848 | multiples, alpha | 129 Mo | ⚠️ lourd |
| `book_encyclopedia_set_01` | Encyclopédie (rangée de livres) | 0,55 × 0,16 × 0,24 | 67 306 | couverture et papier | 31 Mo | ❌ trop lourd tel quel |
| `decorative_book_set_01` | Lot de livres et magazines (≈ 30 couvertures) | 2,51 × 0,32 × 0,29 (lot) | 112 560 | ≈ 40 textures | **640 Mo** | ❌ beaucoup trop lourd |
| `cardboard_box_01` | Carton | 0,39 × 0,52 × 0,34 | 16 952 | diff, rough, nor | 36 Mo | ⚠️ lourd si dupliqué ×15 |
| `plastic_crate_03` | Caisse plastique | 0,48 × 0,26 × 0,27 | 21 740 | diff, rough, nor | 33 Mo | ⚠️ |
| `wooden_ladder` | Escabeau ou échelle en bois | 0,96 × 0,50 × 1,33 | 8 492 | diff, rough, metal, nor | 37 Mo | ✅ |
| `metal_tool_chest` | Servante d'atelier à tiroirs | 0,69 × 0,41 × 0,65 | 14 576 | diff, rough, metal, nor | 47 Mo | ✅ |
| `power_box_01` | Boîtier électrique | 0,38 × 0,42 × 0,50 | 21 272 | diff, rough, metal, nor | 51 Mo | ⚠️ |
| `plastic_bottle_gallon` | Bidon d'eau de 4 L | 0,17 × 0,13 × 0,27 | 13 728 | diff, rough, nor | 31 Mo | ⚠️ lourd pour sa taille |
| `portable_welding_cart` | Chariot de soudure | 0,84 × 0,65 × 1,56 | 29 418 | diff, rough, metal, nor, alpha | 46 Mo | ➖ hors sujet |
| `garden_hose_wall_mounted_01` | Tuyau d'arrosage mural | 0,47 × 0,25 × 0,56 | 11 684 | diff, rough, metal, nor | 47 Mo | ➖ extérieur seulement |
| `street_lamp_02` | Lampadaire de rue | 0,39 × 0,81 × 1,68 | 20 338 | diff, rough, metal, nor, opacity | 26 Mo | ✅ porche |
| `old_bed_frame` | Vieux cadre de lit en métal | 0,90 × 2,00 × 1,20 | 49 990 | diff, rough, metal, nor | 46 Mo | ⚠️ lourd |
| `treasure_chest` | Coffre au trésor | 0,96 × 0,52 × 0,62 | 103 330 | diff, rough, metal, nor | 62 Mo | ❌ trop lourd et hors sujet |

### 1.2 Textures de surface

| Texture | Ce que c'est | Taille réelle d'une tuile | Maps | Usage possible |
|---|---|---|---|---|
| `plank_flooring_02` | **Parquet** à lames | 1,98 × 1,98 m | diff (JPG), rough (EXR), nor (EXR), disp (PNG) | Sols du hall et de la pièce secrète (`SurfaceType.Wood` existant) |
| `stone_block_wall` | **Mur de pierre** extérieur | 2,10 × 2,10 m | diff, rough (EXR), nor (EXR), disp | Murs du porche, à l'extérieur |

### 1.3 Regroupement des textures par matériau

| Famille | Modèles concernés |
|---|---|
| **Bois** (vernis, peint, ancien) | commode, meuble peint, horloge, échelle, cadre, parquet |
| **Métal peint ou brut** | bureau métallique, servante, boîtier électrique, lit, lampe d'architecte, lampadaire, étui à cigarettes |
| **Tissu et cuir** | canapé, fauteuil |
| **Papier et carton** | carton, blocs-notes, cartes postales, livres |
| **Plastique** | chaise monobloc, caisse, bidon |
| **Céramique et verre** | vase, bouteilles, télé |
| **Pierre** | mur de pierre |

---

## 2. Formats non utilisables directement

| Problème | Détail | Solution proposée |
|---|---|---|
| **`.blend`** (les 30 fichiers) | Unity n'importe un `.blend` que si Blender est installé, et il le convertit alors en FBX à chaque import. Blender est absent ici. | **A (recommandée)** : je télécharge le **même asset en FBX 2K** depuis Poly Haven, avec la même licence CC0 et le même auteur, par un script qui appelle leur API publique. Les textures sont directement en 2K, sans conversion. Les `.zip` restent intacts dans `Textures/`, comme sources.<br>**B** : tu installes Blender (portable, gratuit). Un script convertirait alors chaque `.blend` en FBX en ligne de commande (`blender -b x.blend --python export_fbx.py`). |
| **`.zip`** | Les archives doivent être extraites. | Extraction par script dans `Assets/Art/Decor/<asset>/`. Les zips d'origine ne sont ni déplacés ni supprimés. |
| **Textures 4K** | Elles sont beaucoup trop grosses pour un Quest. | Taille maximale à l'import : **2048 pour les meubles et les sols, 1024 pour les petits objets**, compression activée, mipmaps activés. Avec l'option A, on télécharge directement en 2K. |
| **`.exr`** (roughness, metal, normal) | Unity sait les importer, mais en HDR et en float, donc trop lourds. | Avec l'option A, les FBX 2K sont accompagnés de PNG ou JPG. Avec l'option B, le script convertit les EXR en PNG. |
| **Roughness** | Unity URP/Lit utilise la **smoothness**, stockée dans l'**alpha** de la map *metallic*. | Un script d'éditeur fabriquera pour chaque matériau une texture `_MetallicSmoothness.png` : canal R = metal (0 si absent), canal A = **1 − roughness**. |
| **`disp`** (hauteur) | URP/Lit sait utiliser une height map (parallax), mais c'est coûteux en VR. | **Non utilisée.** La normal map suffit. |
| **`alpha` ou `opacity`** | Elle sert aux étiquettes de bouteilles, aux vitres du lampadaire et aux franges du canapé. | Alpha Clipping dans URP/Lit, seulement si elle est indispensable. |

👉 **Décision à prendre : A ou B.** Je recommande **A** : c'est plus rapide, plus léger et sans installation.

---

## 3. Inventaire des scènes

Les scènes sont dans le Build Settings : `MainMenu`, `Investigation`, `Ending`.

- **MainMenu** : le décor de l'affiche et le menu en post-its, faits à la mission précédente. **Je n'y touche pas**, conformément à la règle « la séquence d'intro et le menu ne changent pas ».
- **Ending** : un petit décor de fond (`MenuBackdrop` : sol, 4 murs, fenêtre, bureau-boîte, lampe). Il n'a pas d'interaction. Je propose de ne le changer qu'à la marge (voir la §5.7), ou pas du tout.
- **Investigation** : le jeu, avec 5 zones plus le porche. Les sols portent un composant `SurfaceMaterial` (bois, carrelage, moquette, béton) qui sert aux bruits de pas.

Le déplacement se fait **au joystick, en continu, avec une rotation par crans de 45° et un `CharacterController`**. **Il n'y a ni téléportation ni NavMesh**, donc la seule contrainte est de garder des passages d'au moins 0,9 m.

Légende des tableaux :
- 🔒 : objet interactif (script de jeu).
- 🔎 : indice ou objet lié à une énigme.
- Les objets sans icône sont du décor pur.

### 3.1 Porche extérieur (x −1,5 → 1,5, z −2,5 → 0)
Sol en béton et trois murets en béton. Il contient seulement le son de pluie et le déclencheur de sortie (`ExitTrigger` 🔒).

### 3.2 Zone 1 : Hall (12 × 8 m, sol en bois)
| Objet provisoire | Représente | Statut |
|---|---|---|
| `Door_door_main`, `Door_door_office` | Portes | 🔒 `DoorController` |
| `SmallTable` (4 pieds en cubes) | Petite table | Décor, mais **le message 🔎 est posé dessus à 0,755 m** |
| `BulletinBoard` (cube de liège) | Tableau d'affichage | Décor, mais **le rapport de police 🔎 et l'avis y sont collés** |
| `WallClock` (cylindres) | Horloge murale | 🔒🔎 le cadran s'ouvre (`DrawerController`) et la **clé du bureau** est cachée derrière |
| `ReceptionDesk` (un seul cube) | Comptoir d'accueil | Décor + `Drawer_reception` 🔒 qui contient la **carte de visite** 🔎 |
| `Bench` | Banc | Décor |
| `PlantPot` + `Plant` (cylindre et sphère) | Plante en pot | Décor |
| `CoatRack` (un cube) | Porte-manteau | Décor |
| `Rug` | Tapis | Décor |
| `Window` ×2 | Fenêtres | Décor |
| `FloorLamp` (cube et cylindre) | Lampadaire | 🔒 `SwitchController` (on/off) |
| Plafonniers A et B | Lumières | B clignote (`FlickeringLight`) |

### 3.3 Zone 2 : Bureau de Victor (6 × 8 m, moquette)
| Objet provisoire | Représente | Statut |
|---|---|---|
| `Desk` (cube de 2,0 × 0,78 × 0,9) | Bureau | Décor. **Agenda 🔎, verre 🔎, téléphone 🔎, photo du chien 🔎 et moniteur 🔒 posés dessus** |
| `Drawer_office_desk` | Tiroir du bureau | 🔒 + la **note du coffre** 🔎 |
| `Chair` ×2 (cuir, tissu) | Chaise de bureau, chaise visiteur | Décor |
| `Monitor` + `Screen` + `Stand` | Écran d'ordinateur | 🔒🔎 énigme 3 (`PuzzleTerminal`) |
| `DeskLamp` + `DeskLampShade` | Lampe de bureau | 🔒 `SwitchController` |
| `Bookshelf` + 4 `Books` | Bibliothèque de 2 m de haut | Décor, mais **la photo de famille 🔎 y est posée à 1,32 m** |
| `Safe` (cubes) + `SafeDoor` | Coffre-fort | 🔒🔎 énigme 2, contient l'audit 🔎 et la note du mot de passe 🔎 |
| `Keypad` | Clavier du coffre | 🔒 |
| `Plaque` | Plaque commémorative | 🔎 (code du coffre) |
| `Rug`, `Window` | Tapis, fenêtre | Décor |

### 3.4 Zone 3 : Archives (6 × 8 m, carrelage)
| Objet provisoire | Représente | Statut |
|---|---|---|
| `Cabinet_1/2/3` (cubes métalliques de 0,9 × 1,3 × 0,7) | Classeurs à tiroirs | Décor. **Chacun reçoit 2 `Drawer_cabX_top/bottom` 🔒** |
| Contenu des tiroirs | | Virements 🔎, factures, testament 🔎, **fusible** 🔎 (énigme 4), **clé de la surveillance** 🔎, carton « J. Roy » |
| Étiquettes « Classeur 1/2/3 » (texte) | | Décor utile au joueur |
| `WorkTable` | Table de travail | Décor. **La lettre de menace 🔎 et les photos du gala 🔎 sont posées dessus à 0,785 m** |
| Coupure de journal 🔎, calendrier | Collés au mur sud | Documents |
| `ArchiveBox` ×5 (cubes de liège) | Cartons d'archives | Décor, **à remplacer** |
| `Fluorescent` + `FluorescentTube` | Néon | Lumière qui clignote |
| `Door_door_surveillance` | Porte | 🔒 (clé) |

### 3.5 Zone 4 : Surveillance (6 × 8 m, béton)
| Objet provisoire | Représente | Statut |
|---|---|---|
| `FuseBox` (cube) | Boîte à fusibles | 🔒🔎 énigme 4 (`PuzzleTerminal`) |
| Schéma au mur | | 🔎 document |
| `ConsoleDesk` (cube de 0,8 × 0,78 × 4 m) | Pupitre de surveillance | Décor, porte les 6 moniteurs |
| `Monitor_*` ×6 (cubes avec `ScreenOn` et `ScreenOff`) | Moniteurs | 3 sont 🔒🔎 : caméras, registre, système de sécurité (énigme 5). Ils s'allument par `FlagReactor` quand le courant revient |
| `Chair` | Chaise | Décor |
| `Recorder` + `Shelf` | Enregistreur sur un meuble bas | 🔒🔎 enregistreur téléphonique |
| `GuardTable` | Table du gardien | Décor. **Le rapport du gardien 🔎 est posé dessus à 0,755 m** |
| `SecretPanel` | Mur coulissant | 🔒 passage secret |
| Lumière de secours rouge, plafonniers | | Les plafonniers s'allument avec le courant |

### 3.6 Zone 5 : Pièce secrète (6 × 6 m, bois)
| Objet provisoire | Représente | Statut |
|---|---|---|
| `InvestigationBoard` + portraits + fils | Tableau d'enquête | 🔒 `BoardTerminal` |
| `AccusationDesk` + `AccusationConsole` | Pupitre d'accusation | 🔒🔎 énigme 6 |
| `Chair` | Chaise | Décor |
| `Shelf` + `HiddenCameraRecorder` | Meuble bas et enregistreur | 🔒🔎 preuve finale |

---

## 4. Pipeline de rendu et plateforme

- **URP 17.6** (Universal Render Pipeline), sur **Unity 6000.6.8f1**. Les matériaux devront utiliser le shader **`Universal Render Pipeline/Lit`**. C'est déjà le cas des matériaux existants (`MaterialLibrary`).
- **Cible : Meta Quest 2, 3 et 3S** (Android, OpenXR, Vulkan, Single Pass Instanced), plus un mode PC pour les tests. Rappel du rapport de migration : le module Android est absent de 6000.6.8f1, donc l'APK ne peut pas encore être construit.
- L'éclairage actuel est **entièrement en temps réel** (11 Point Lights réparties dans la scène, et une ambiance *Flat*). Les murs et les sols sont déjà marqués Static.

**Budgets visés pour le Quest 2**, le plus faible :

| Élément | Budget |
|---|---|
| Triangles visibles | ≤ 300 000 à l'écran |
| Draw calls | ≤ 150 |
| Lumières temps réel par objet | ≤ 4 |
| Textures | 2K maximum, ASTC |

---

## 5. Plan pièce par pièce

**Principes qui valent pour toutes les pièces :**
- Les **objets interactifs restent en place avec leurs scripts**. Le modèle est posé autour, ou à la place du visuel seulement : le cube provisoire perd son `MeshRenderer`, mais garde son collider et ses scripts. Ainsi **aucune référence entre scripts n'est cassée**, et aucun composant n'a besoin d'être recopié.
- Chaque meuble qui porte un indice est placé pour que **sa surface soit à la même hauteur** que l'ancien, à ±1 cm près. Sinon, le modèle est mis à l'échelle sur l'axe Y.
- Les anciens visuels décoratifs sont désactivés et rangés dans `_Ancien_Decor`.

### 5.1 Porche : *entrée d'immeuble sous la pluie*
- `street_lamp_02` à côté de la porte, avec une lumière froide existante ou une petite Spot Light.
- La texture `stone_block_wall` sur les 3 murets, avec un tiling de 2,1 m.
- *Option* : `garden_hose_wall_mounted_01` sur un muret.

### 5.2 Hall : *accueil défraîchi d'une petite société, soir de pluie*
- **Sol** : `plank_flooring_02` avec un tiling de 12 / 1,98 ≈ 6 × 4. Le composant `SurfaceMaterial` (bois) est conservé, donc les pas ne changent pas.
- `Bench` → **`sofa_03`** contre le mur est, en vérifiant qu'il ne déborde pas sur la fenêtre (z de 1,6 à 4,4).
- `ReceptionDesk` → **`vintage_wooden_drawer_01`** comme comptoir et commode. **Le tiroir interactif `Drawer_reception` est conservé** à la même position. Si le tiroir du modèle est un objet séparé à cet endroit, je le masque. Sinon, je garde la façade provisoire, retexturée en bois.
- `PlantPot` → **`ceramic_vase_02`**, en gardant la sphère « plante » ou en la retirant. À ton choix.
- **`fancy_picture_frame_01`** au mur ouest, entre la fenêtre et le tableau d'affichage.
- `BulletinBoard` et `WallClock` : **inchangés** (indices), seulement retexturés.
- **Je ne mets pas l'horloge comtoise dans le hall** : l'indice dit « un objet du hall est arrêté à l'heure… » et une deuxième horloge induirait le joueur en erreur.

### 5.3 Bureau de Victor : *bureau de patron, ordonné mais vécu*
- `Desk` → **`metal_office_desk`**, aux mêmes dimensions (2,0 × 0,95 × 0,79 m contre 2,0 × 0,9 × 0,78). La surface est ajustée à **0,78 m** pour que l'agenda, le verre, le téléphone et le moniteur ne flottent pas. Le `Drawer_office_desk` interactif reste en place.
- `DeskLamp` → **`desk_lamp_arm_01`**, avec une **Spot Light chaude** à l'ampoule et un matériau émissif sur l'ampoule. Le `SwitchController` est conservé sur un collider invisible à l'ancienne position, et pilote la nouvelle lumière et le nouveau matériau émissif.
- Chaise visiteur → **`mid_century_lounge_chair`**. La chaise de bureau reste provisoire, retexturée (voir la §6).
- **`vintage_grandfather_clock_01`** dans le coin nord-est. Elle est décorative, elle sonne le côté ancien et elle ne gêne aucun indice.
- **`painted_wooden_cabinet`** sous la fenêtre ouest, avec **`wine_bottles_01`** dessus (le whisky de Victor).
- **`cigarette_case`** sur le bureau, loin des indices.
- `Bookshelf` : **conservé**, parce que la photo de famille 🔎 est posée à 1,32 m et que le meuble peint ne fait que 1,18 m. Il est retexturé en bois avec des rangées de livres (voir le point sur les livres ci-dessous).
- `Safe`, `Keypad` et `Plaque` : **inchangés**.

### 5.4 Archives : *réserve encombrée, néon qui grésille*
- `ArchiveBox` ×5 → **≈ 12 à 15 `cardboard_box_01`** en piles de 2 à 3 :
  - le long des murs est et ouest ;
  - tailles variées de 90 à 110 %, rotations de ±8°, quelques couvercles décalés ;
  - **un passage d'au moins 1 m** est gardé entre la porte (x = 0, z = 12), la table et les classeurs.
- **`plastic_crate_03`** ×2 sous la table de travail.
- **`wooden_ladder`** contre le mur ouest.
- **`office_notepads`** et **`postcard_set_01`** sur la table, loin de la lettre et des photos.
- **`metal_tool_chest`** dans un coin.
- `Cabinet_1/2/3` : **conservés** avec leurs 6 tiroirs interactifs, faute de modèle de classeur. Ils sont retexturés en métal peint.
- `WorkTable` → **`metal_office_desk`** en table de travail (surface ajustée à 0,78 m), ou conservée si l'encombrement gêne.

### 5.5 Surveillance : *poste de garde vieillot, écrans cathodiques*
- Moniteurs ×6 → **6 `Television_01`**, en 2 rangées de 3 sur le pupitre :
  - le cube 🔒 de chaque moniteur reste à sa place (collider et scripts), et son visuel est masqué ;
  - les quads `ScreenOn` et `ScreenOff` sont replacés devant l'écran bombé ;
  - l'écran allumé reste **émissif** (comme aujourd'hui), et `FlagReactor` les allume toujours ;
  - le bourdonnement électrique est déjà une source 3D (`spatialBlend = 1`) placée sur le pupitre.
- `FuseBox` → **`power_box_01`** au même endroit. Le `PuzzleTerminal` est conservé.
- Chaise et table du gardien → **`plastic_monobloc_chair_01`** ×2 et **`plastic_bottle_gallon`** à côté de la table.
- `ConsoleDesk`, `Shelf` et `GuardTable` : **conservés et retexturés**, faute de modèle de pupitre.

### 5.6 Pièce secrète : *planque de Victor*
- **`old_bed_frame`** contre le mur est. Il pèse 50 000 polygones : c'est acceptable, puisqu'il est le seul gros objet de la pièce, sinon je l'enlève.
- **`fancy_picture_frame_01`** et **`ceramic_vase_02`** pour humaniser la pièce.
- **Sol** : `plank_flooring_02`, avec un tiling de 6 / 1,98 ≈ 3 × 3.
- Tableau, pupitre et enregistreur : **inchangés**.

### 5.7 Ending
Je propose de **ne rien changer**. *Option* : le même parquet et le bureau métallique.

### Points communs

**Livres** : les deux lots sont trop lourds (67 000 et 112 000 polygones, et 640 Mo pour l'un). Je propose :
- soit de n'utiliser que `book_encyclopedia_set_01`, **une ou deux fois seulement** (bibliothèque du bureau) ;
- soit de garder les blocs provisoires retexturés.

Une version allégée existe peut-être chez un autre fournisseur (voir la §6).

**Assets que je n'utilise pas** :
- `treasure_chest` (103 000 polygones, hors sujet) ;
- `portable_welding_cart` (hors sujet) ;
- `decorative_book_set_01` (trop lourd).

Ils restent dans `Textures/`, sans être importés.

**Performances** :
- Les meubles, cartons et tableaux non interactifs sont marqués **Static**.
- Le **GPU Instancing** est activé sur les matériaux répétés : cartons, télés, chaises.
- **Pas de bake** pour l'instant : l'éclairage reste en temps réel comme aujourd'hui. Un bake prendrait environ 5 à 15 minutes sur ce poste, et je te demanderai avant de le lancer.

---

## 6. Ce qui manque dans les téléchargements

| Manque | Pourquoi c'est important | Suggestion (Poly Haven, CC0, à télécharger en **FBX ou glTF 2K**) |
|---|---|---|
| **Texture de mur intérieur** (plâtre ou papier peint) | Tous les murs restent des aplats de couleur | *painted_plaster_wall*, *beige_wall_001*, ou un papier peint |
| **Texture de plafond** | Les plafonds sont unis | *ceiling_interior* ou *plaster* |
| **Moquette** (bureau), **carrelage** (archives), **béton** (surveillance, porche) | Ces sols resteraient unis à côté du nouveau parquet | *carpet*, *floor_tiles_06*, *concrete_floor_worn_001* |
| **Étagères métalliques** pour les archives | C'est la pièce « archives » : sans rayonnages, elle reste vide | *metal_shelf*, *industrial_shelf* |
| **Classeur à tiroirs métallique** | Il remplacerait les 3 cubes à tiroirs (6 tiroirs interactifs) | *filing cabinet* (Sketchfab CC-BY ou Kenney) |
| **Chaise de bureau** | La chaise de Victor reste provisoire | *office_chair* |
| **Bibliothèque haute** (≈ 2 m) | Pour la photo de famille 🔎 à 1,32 m | *bookshelf* |
| **Livres légers** (< 5 000 polygones) | Les lots fournis sont trop lourds | Kenney, Quaternius (CC0) |
| **Moniteur ou écran plat** (optionnel) | Pour l'ordinateur de Victor | *computer_monitor* |
| **Porte intérieure** (optionnel) | Les portes sont des panneaux plats | Toute porte en FBX |

**Important** : pour tout nouvel asset, prends de préférence le **FBX ou glTF en 2K**, pas le `.blend`. Sinon, il faudra Blender.

---

## 7. Décisions à valider

1. **Option A** (je télécharge les FBX 2K depuis Poly Haven par script) **ou B** (tu installes Blender) ?
2. Pour les tiroirs (accueil, bureau, archives), j'applique le principe **« le tiroir interactif provisoire reste, le modèle est posé autour »**, retexturé, plutôt que de déplacer les scripts sur les tiroirs des modèles. Ils ne correspondent pas aux positions des indices, et le risque de casser une énigme est réel. D'accord ?
3. Les assets écartés : `treasure_chest`, `portable_welding_cart`, `decorative_book_set_01`, `garden_hose` (en option). D'accord ?
4. Le `old_bed_frame` dans la pièce secrète : oui ou non ?
5. Tu veux d'abord télécharger les manques de la §6 ? Sinon, je fais avec ce qui existe, et murs et plafonds restent unis.
6. Pour la scène Ending : ne rien changer ?

Une fois ces points validés, je passe à la phase 2 (import, matériaux, prefabs).

---
---

# Phases 2 à 5 : réalisation (après validation)

Tu as répondu « pas la scène de fin, télécharge par script ». Pour les autres questions, j'ai appliqué mes recommandations :
- **tiroirs** : le tiroir interactif d'origine reste en place, et le meuble est posé autour ;
- **assets écartés** : coffre au trésor, chariot de soudure, gros lot de livres, tuyau d'arrosage ;
- **lit** : placé dans la pièce secrète.

Le script de téléchargement a aussi récupéré, depuis la même source CC0, **ce qui manquait** :
- murs, plafond, moquette, carrelage et béton ;
- rayonnages métalliques et bibliothèque ;
- fauteuil de bureau et petite plante.

Le plan de la §5 a été ajusté sur quelques points :
- la bibliothèque est remplacée par un vrai modèle de 2 m de haut ;
- l'horloge comtoise est dans le coin **nord-ouest** du bureau, pour ne pas cacher le clavier du coffre ;
- le meuble peint est contre le mur sud, pour ne pas masquer la fenêtre ;
- la table de travail des archives est conservée ;
- les blocs-notes ne sont pas placés.

## Comment c'est construit

Tout est reproductible en ligne de commande, Unity fermé :

```powershell
# 1. Télécharger les assets (Poly Haven, CC0, FBX 2K) dans Assets/Art/Decor/ (relançable, ignore les fichiers déjà présents)
powershell -ExecutionPolicy Bypass -File Tools\TelechargerDecor.ps1
# 2. Préparer les assets, aménager la scène Investigation et faire les captures « après »
& "C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe" -batchmode -quit -projectPath . `
  -executeMethod LastEvidence.EditorTools.DecorCaptures.Tout -logFile unity_decor.log
```

Les mêmes étapes sont dans le menu Unity **The Last Evidence ▸ Décor**.

| Script (`Assets/Editor/`) | Rôle |
|---|---|
| `DecorAssets.cs` | Import des textures et des FBX, échelle et orientation, matériaux URP, prefabs |
| `DecorScene.cs` | Aménagement de la scène `Investigation` et vérification automatique |
| `DecorCaptures.cs` | Captures de contrôle à 1,60 m (`Captures/Avant`, `Captures/Apres`) et des prefabs (`Captures/Prefabs`) |

`DecorScene` peut être relancé :
- le nouveau décor (`Environment/Decor_Nouveau`) est reconstruit à chaque passage ;
- les anciens objets restent dans `_Ancien_Decor` ;
- **si la scène `Investigation` est régénérée** par `ProjectGenerator`, il suffit de relancer `DecorCaptures.Tout`.

## Phase 2 : préparation des assets

- **Format** : FBX 2K téléchargés à la place des `.blend` 4K, qui exigent Blender. Les EXR sont remplacés par leurs équivalents PNG. Les PNG 16 bits sont convertis en 8 bits, ce qui fait passer les sources de **784 à 415 Mo**. J'ai vérifié que les normal maps restent neutres, autour de 128/128/255.
- **Échelle** : chaque modèle est mesuré à l'import et comparé aux dimensions réelles publiées par Poly Haven (détail dans `Tools/decor_mesures.txt`). Quelques exemples :
  - bureau : 2,00 × **0,79** × 0,95 m ;
  - chaise en plastique : hauteur 0,88 m ;
  - carton : 0,39 × 0,34 × 0,52 m ;
  - rayonnage : 2,14 m ;
  - bibliothèque : 2,06 m ;
  - lit : 2,00 m.

  L'horloge comtoise (2,19 m de haut) et le coffret électrique gardent l'échelle du fichier. Leurs dimensions publiées comptent plus large que le modèle, mais leur hauteur est juste.
- **Orientation** :
  - l'axe Blender est corrigé à l'import (`bakeAxisConversion`) ;
  - **11 modèles restaient couchés**. Ils sont redressés de ±90° en X dans leur prefab, sans toucher au fichier source. Le sens a été vérifié sur `Captures/Prefabs/`.
  - la lampe articulée est riggée : elle est importée avec son squelette, sinon elle mesurait 14 m.
- **Matériaux** : 41 matériaux **URP/Lit** dans `Assets/Materials/Decor/`.
  - **Smoothness** : URP utilise la smoothness et non la roughness. Pour chaque matériau, le script fabrique une texture `*_MetalSmooth.png` (dans `Assets/Materials/Decor/Textures/`) :
    - R = métal ;
    - G = occlusion (map AO des surfaces, sinon 1) ;
    - A = **1 − roughness**.
    Elle est branchée sur *Metallic Map*, avec la source de smoothness sur l'alpha de la map métal, et sur *Occlusion* pour les surfaces.
  - Les normal maps sont en *Texture Type = Normal map*, et leur convention OpenGL correspond à celle de Unity.
  - Les textures sont limitées à 2K, ou 1K pour les petits objets, avec compression et mipmaps.
  - Transparence : alpha *découpé* pour les étiquettes, les franges du canapé et la lanterne ; *transparent* pour le verre des bouteilles et de l'horloge.
  - L'émission est activée en noir : la surbrillance des objets interactifs (`InteractableHighlight`) continue de fonctionner sur les nouveaux modèles.
  - **Aucun matériau rose** (vérifié automatiquement).
- **Prefabs** : 28 prefabs `P_<asset>` dans `Assets/Prefabs/Decor/`. Chacun a :
  - un pivot **au sol, centré** ;
  - un **Box Collider** unique ;
  - le flag **Static** ;
  - pas d'ombre portée pour les très petits objets.

## Phase 3 : aménagement, pièce par pièce

**Principe des objets interactifs** : rien n'est déplacé ni recréé.
- Le cube provisoire **garde son GameObject, ses scripts, son collider, son layer et toutes les références** d'autres scripts ; seul son `MeshRenderer` est désactivé.
- Le vrai modèle est ajouté **en enfant**, sans collider propre et non Static.
- Le collider du jeu est agrandi pour couvrir le modèle.
- La visée (`GetComponentInParent<IInteractable>`) et la surbrillance fonctionnent donc directement.

| Pièce | Ce qui a changé |
|---|---|
| **Porche** | Murets en **pierre** ; **lanterne murale** près de la porte, avec une Point Light chaude (sans ombre) ; sol en béton |
| **Hall** | **Parquet** ; banc → **canapé** ; comptoir → **commode ancienne** : le **tiroir de la carte de visite** reste en place, sa façade juste devant celle de la commode, et il s'ouvre toujours de 0,4 m ; **plante et vase** sur la commode ; **tableau** au mur ouest. Horloge murale (clé), tableau d'affichage, petite table (message), porte-manteau et tapis **inchangés** |
| **Bureau** | **Moquette** ; **bureau métallique** au même gabarit, **plateau à 0,78 m** comme avant, donc agenda, verre, téléphone, photo du chien et écran ne flottent pas ; tiroir de la note du coffre conservé ; **fauteuil de Victor** et **fauteuil visiteur** ; **lampe articulée** (voir plus bas) ; **bibliothèque**, **remontée de 10 cm** pour que la **photo de famille (indice) repose exactement sur une étagère**, avec une rangée de livres ; **horloge comtoise** dans le coin nord-ouest (elle n'est **pas** dans le hall, pour ne pas brouiller l'indice de l'horloge) ; **meuble peint** avec **bouteilles** ; **étui à cigarettes**. Coffre, clavier et plaque **inchangés** |
| **Archives** | **Carrelage** ; **4 rayonnages métalliques** dans les coins (portes dégagées, affiches du mur sud visibles) ; **14 cartons** sur les étagères et en piles au sol, avec tailles (82 à 108 %) et rotations (±10°) variées, sans grille ; 2 **caisses** sous la table ; **escabeau** ; **cartes postales**. Les **3 classeurs et leurs 6 tiroirs** (virements, testament, fusible, clé de la surveillance…) et la table de travail sont **inchangés** |
| **Surveillance** | **Béton** ; les 6 moniteurs deviennent **6 télés cathodiques** ; les écrans du jeu `ScreenOn` et `ScreenOff` (allumés par `FlagReactor` quand le courant revient, **émissifs**) sont replacés sur l'écran ; **boîte à fusibles** → **coffret électrique** (terminal de l'énigme 4 et étiquette « DANGER » conservés) ; **chaises en plastique** (pupitre, table du gardien) ; **bidon d'eau** ; **servante d'atelier**. Le bourdonnement électrique était déjà une source 3D (`spatialBlend = 1`) sur le pupitre. Pupitre, meuble de l'enregistreur et table du gardien **inchangés** |
| **Pièce secrète** | **Parquet** ; **vieux lit** contre le mur est ; **tableau** et **vase**. Tableau d'enquête, pupitre d'accusation et enregistreur caché **inchangés** |
| **Murs et plafonds** | Plâtre beige partout. Les pièces « sombres » d'origine (surveillance, pièce secrète, mur est des archives) ont le **même plâtre teinté gris-bleu**, pour garder la cohérence. Les plafonds sont texturés. **Les UV sont générées en mètres réels** pour chaque mur et chaque sol (`Assets/Art/Decor/Maillages/`) : pas d'étirement, même taille de motif partout |

**Lampe de bureau** :
- Elle a une vraie **Spot Light chaude** placée à l'ampoule (détectée sur le matériau « light » du modèle), orientée vers le plateau.
- Une **ampoule émissive** est ajoutée.
- L'interrupteur d'origine (`SwitchController`, sauvegarde `switch.desk_lamp`) commande désormais cette Spot Light et cette ampoule.

**Bruits de pas** : chaque sol garde son composant `SurfaceMaterial` (bois, moquette, carrelage, béton). Les pas restent donc corrects sur les nouveaux sols.

**Objets provisoires rangés** dans `_Ancien_Decor` (désactivés, non supprimés) :
- hall : banc, comptoir, pot et plante ;
- bureau : bureau, 2 chaises, bibliothèque et 4 blocs de livres ;
- archives : 5 cartons ;
- surveillance : la chaise du pupitre.

## Phase 4 : performances en VR

- **Static** pour tous les meubles posés (batching, occlusion, GI). **Jamais** pour les modèles placés dans un objet interactif.
- **GPU Instancing** sur les matériaux répétés : cartons, télés, chaises en plastique, rayonnages, livres, caisses, et toutes les surfaces.
- **Lumières** : seulement **+1 lumière temps réel** (la lanterne du porche, sans ombre). La lampe de bureau réutilise la lumière existante, passée de Point à Spot. **Aucun bake n'a été lancé.** Un bake complet prendrait environ 5 à 15 minutes ici ; je te le proposerai à part.
- **Triangles** : le décor ajoute **≈ 627 000 triangles pour toute la maison**. La pièce la plus chargée, les archives, en ajoute **≈ 300 000**, ce qui est à la limite du budget du Quest 2.

**Modèles lourds à surveiller** :

| Modèle | Triangles | Nombre posé | Proposition |
|---|---|---|---|
| `cardboard_box_01` | 16 952 | 14 | Je suis passé de 29 à 14 cartons. Alternative : carton low-poly (Kenney ou Quaternius, CC0, < 500 triangles) ou décimation dans Blender |
| `book_encyclopedia_set_01` | 67 282 | 1 | Réduit de 3 à 1 rangée. Alternative : livres low-poly |
| `old_bed_frame` | 49 990 | 1 | Acceptable, seul dans sa pièce ; sinon à retirer |
| `wine_bottles_01` | 28 848 | 1 | Acceptable |
| `desk_lamp_arm_01` | 26 286 | 1 | Acceptable |
| `plastic_crate_03` | 21 740 | 2 | Acceptable |
| `power_box_01` | 21 272 | 1 | Acceptable |
| `cigarette_case` | 16 912 | 1 | Petit objet lourd : on peut le retirer sans perte |

## Phase 5 : vérification

1. **Compilation** : **0 `error CS`**.
2. **Vérification automatique** (`DecorScene.Verifier`, dans le log et dans `Tools/decor_scene.txt`), en partant de la scène d'origine :
   - **53 objets interactifs** (indices, tiroirs, portes, terminaux, interrupteurs) : **aucun déplacé, désactivé ou rangé** par erreur ;
   - **0 matériau manquant ou rose**.
3. **Tests du projet** : **EditMode 6/6** et **PlayMode 2/2** passent.
4. **Contrôle visuel** : captures en batchmode **avec rendu**, caméra à 1,60 m, 14 vues de pièces et 10 vues rapprochées.
   - Ce qui a été corrigé grâce aux captures :
     - modèles couchés ou tête en bas ;
     - lampe à 14 m ;
     - horloge et coffret mal mis à l'échelle ;
     - chaises tournées dos au bureau ou au pupitre ;
     - mur « taché » remplacé ;
     - parquet trop brillant.
   - Ce qui a été vérifié :
     - aucun objet ne flotte ni ne traverse un mur ;
     - les indices posés (agenda, verre, téléphone, photos, lettre, rapport) restent visibles sur leur plateau.
5. Les scènes **MainMenu** (intro, menu post-it) et **Ending** ne sont **pas modifiées**.

### Captures avant / après

Les images côte à côte sont dans `Captures/Comparaison/`. Les vues `Zoom_*` montrent les meubles qui portent des indices et les objets interactifs habillés.

| Pièce | Images |
|---|---|
| Porche | ![](Captures/Comparaison/Porche.png) |
| Hall | ![](Captures/Comparaison/Hall_1.png) ![](Captures/Comparaison/Hall_2.png) ![](Captures/Comparaison/Zoom_Accueil.png) |
| Bureau | ![](Captures/Comparaison/Bureau_1.png) ![](Captures/Comparaison/Bureau_2.png) ![](Captures/Comparaison/Zoom_Bureau.png) ![](Captures/Comparaison/Zoom_Bibliotheque.png) ![](Captures/Comparaison/Zoom_Lampe.png) |
| Archives | ![](Captures/Comparaison/Archives_2.png) ![](Captures/Comparaison/Archives_3.png) ![](Captures/Comparaison/Zoom_Rayonnage.png) |
| Surveillance | ![](Captures/Comparaison/Surveillance_1.png) ![](Captures/Comparaison/Zoom_Teles.png) ![](Captures/Comparaison/Zoom_Fusibles.png) |
| Pièce secrète | ![](Captures/Comparaison/Secrete_1.png) ![](Captures/Comparaison/Secrete_2.png) |

## Checklist de test dans Unity

Ouvre `MainMenu.unity`, puis Play, et Jouer. Pour tester une scène précise : `Investigation.unity`, puis Play.

| # | À vérifier | Sans casque | Avec casque |
|---|---|---|---|
| 1 | L'intro (affiche, avancée vers le tableau) et le menu post-it sont **identiques** | ☐ | ☐ |
| 2 | Hall : marcher sur le **parquet**, les pas « bois » restent corrects | ☐ | ☐ |
| 3 | Hall : ouvrir le **tiroir de la commode** et lire la **carte de visite** | ☐ | ☐ |
| 4 | Hall : message sur la petite table, rapport sur le tableau d'affichage, **horloge** (le cadran s'ouvre et la clé est derrière) | ☐ | ☐ |
| 5 | Bureau : marcher sur la **moquette** (pas étouffés) ; agenda, verre, répondeur, photo du chien et **ordinateur** utilisables sur le **nouveau bureau** | ☐ | ☐ |
| 6 | Bureau : ouvrir le **tiroir du bureau** (note du coffre) ; il glisse sur un seul axe et sort bien du meuble | ☐ | ☐ |
| 7 | Bureau : **interrupteur de la lampe**, la Spot chaude et l'ampoule s'éteignent et se rallument | ☐ | ☐ |
| 8 | Bureau : **photo de famille** posée sur l'étagère, la retourner (verso) ; coffre, clavier, plaque | ☐ | ☐ |
| 9 | Archives : **carrelage** (son de pas « carrelage ») ; ouvrir les **6 tiroirs** des classeurs (virements, testament, **fusible**, **clé**) ; lettre et photos du gala sur la table | ☐ | ☐ |
| 10 | Archives : circuler entre les rayonnages, les portes et la table **sans être bloqué** | ☐ | ☐ |
| 11 | Surveillance : **béton** ; **boîte à fusibles** → courant rétabli → les **écrans des télés s'allument** ; caméras, registre et système de sécurité consultables ; bourdonnement **spatialisé** sur le pupitre | ☐ | ☐ |
| 12 | Passage secret ; pièce secrète : tableau d'enquête, accusation, caméra cachée | ☐ | ☐ |
| 13 | Échelle « à hauteur d'homme » en casque : bureau à la taille, assises cohérentes, cartons crédibles | — | ☐ |
| 14 | Fluidité (fps) dans les archives, la pièce la plus chargée | ☐ | ☐ |

## Ce qui reste à améliorer

- **Classeurs à tiroirs** des archives et **pupitre** de surveillance : ils restent provisoires, faute de modèle. Il faudra un classeur 2 tiroirs en FBX ou glTF. Je reporterai les tiroirs comme pour la commode.
- **Portes** intérieures : toujours des panneaux plats.
- **Cartons et livres low-poly** pour alléger les archives et la bibliothèque (voir la phase 4).
- **Écrans allumés des télés** : leur cadrage sur l'écran bombé n'a été vu que courant coupé. À vérifier en jeu (checklist n° 11) ; le réglage est dans `DecorScene.Surveillance`.
- **Éclairage précalculé** (baked ou mixed) et **Light Probes** : meilleur rendu et meilleures performances en VR. Je ne lancerai le bake qu'avec ton accord, en t'annonçant la durée.
- **Poids du dépôt** : ces sources ajoutent environ 415 Mo d'images et de modèles, pour un dépôt qui pesait 1,4 Mo. **Avant de pousser**, je recommande de les passer sous **Git LFS** (déjà installé sur ce poste). Je ne l'ai pas activé sans ton accord, car il change la configuration du dépôt GitHub.
- Le prefab `P_office_notepads` est prêt, mais pas placé.

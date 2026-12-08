# PLAN : Scène 1, le salon de la maison (entrée)

Branche locale : `feature/mode-histoire`, un commit local par étape, **aucun push**. Le plan de la tâche précédente (mode histoire) est dans `PLAN_MODE_HISTOIRE.md`.

Réponses de l'équipe (2026-12-08) :
- **texture murale** : aucun fichier fourni, donc texture **Poly Haven CC0** (papier peint ou plâtre réaliste, 2K) ;
- **voix de la télé** : **synthèse vocale** hors ligne (Piper, comme les autres voix du projet), remplaçable par un enregistrement ;
- **caméra** : **voyant rouge clignotant et léger bruit de moteur** pendant la rotation ;
- **torche** : rangée **à la ceinture** ;
- **casque** : Meta Quest 3, 72 images/s.

---

## 1. Scène actuelle

Le « salon d'entrée » est le **hall** de la scène `Investigation` (`Zone1_Hall`, pièce de 12 × 8 m, x −6..6, z 0..8, plafond à environ 3 m). Le joueur y arrive par la porte principale (x 0, z 0), à la fin de l'intro du mode histoire.

| Couche | Où | Contenu actuel du hall |
|---|---|---|
| Structure et objets du jeu | `Scripts/Editor/SceneFactory.cs`, `BuildShell` et `BuildHall` | Murs en boîtes partagés avec le bureau ; portes `door_main` et `door_office` (clé) ; table et **message anonyme** (indice `ev_message`) ; tableau d'affichage avec le **rapport de police** (indice `ev_police`) et l'avis aux locataires ; **horloge murale** en primitives dont le cadran s'ouvre (`DrawerController` `clock.face`) sur la **clé du bureau** (`PickupItem` `key_office`, énigme `Puzzle1_Key`) ; comptoir avec **tiroir** et carte de visite ; lampadaire (`SwitchController`) ; 2 plafonniers, dont un qui vacille (`FlickeringLight`) ; 2 fenêtres ; sons de pluie, de vent et de tic-tac. |
| Habillage | `Assets/Editor/DecorScene.cs`, `Hall()` | Murs en plâtre `beige_wall_001`, parquet ; canapé `sofa_03`, commode `vintage_wooden_drawer_01` (le tiroir interactif est conservé devant), plante, vase, tableau. `Verifier` contrôle qu'**aucun objet du jeu n'est déplacé ni désactivé**. |
| Vestibule de l'intro | `Assets/Editor/DecorIntro.cs`, `Vestibule` | Copie du hall derrière la porte de la façade : il sera **recopié automatiquement** après les changements. |
| Joueur | `RigFactory`, `PlayerInteraction`, `GrabController` (tâche 1), `FlashlightController` | La torche existe déjà : **F l'allume et l'éteint**, sans modèle visible. |
| Physique | `GrabbableObject`, `BreakableGlass` (fragments, son de verre, état sauvegardé), `DrawerController` (animation avec butées) | Créés à la tâche 1 pour le bureau du menu : ils sont réutilisés ici. |
| Sauvegarde | `SaveManager` → `savegame.json`, `PersistentObject` + `ISaveable` | Indices, objets ramassés, tiroirs, portes, énigmes et drapeaux de progression. |
| Son | `AudioManager` (effets 2D et 3D), `ProceduralAudio` (sons générés), `AmbientSoundSource` | Bruits de tiroir, d'interrupteur, de verre, etc. |

**Clignotement existant des fenêtres** : la vitre (`Window`) et son cadre sont des boîtes posées **dans le plan du mur**. Le mur et la vitre se disputent les mêmes pixels (*z-fighting*) : c'est le scintillement visible quand le joueur bouge.

---

## 2. Choix techniques, par étape

### 2.1 Murs et lumière
- **Murs du hall** : texture Poly Haven CC0 2K (papier peint), UV en mètres réels (`BoiteUV`, comme les autres murs), donc ni étirement ni répétition visible. Les murs partagés avec le bureau reçoivent un **parement côté hall** (boîte fine) pour ne pas changer le bureau.
- **Œuvres murales** : `fancy_picture_frame_01` (déjà dans le hall) et `fancy_picture_frame_02` (ZIP fourni), alignés à 1,5 m de hauteur, légèrement décollés du mur ; les ombres portées viennent de la lumière du lustre.
- **Lustre** `Chandelier_03` (ZIP fourni) au centre du plafond, avec **une seule lumière ponctuelle** pour toutes les ampoules, plus l'émission des ampoules. Il remplace `Ceiling_A` ; `Ceiling_B` (vacillant, ambiance) est conservé. Budget : 1 lumière avec ombres (le lustre), toutes les autres sans ombre.

### 2.2 Mobilier et disposition
Plan prévu (vu de dessus, entrée au sud) :

| Coin | Contenu |
|---|---|
| Est (salon) | Canapé contre le mur est (existant), **fauteuil** `mid_century_lounge_chair`, **table basse moderne** `modern_coffee_table_01`, **pouf** `Ottoman_01`, **télévision** `Television_01` sur un meuble bas, lampadaire existant. |
| Ouest (salle à manger) | **Table** `dining_table` et **4 chaises** `dining_chair_02`, à environ 1,5 m du tableau d'affichage pour garder l'accès à l'indice. |
| Nord | **Armoires ouvertes** `wooden_display_shelves_01` et `wooden_bookshelf_worn` : livres `book_encyclopedia_set_01`, statues `gothic_statue`, `horse_statue_01` et `marble_bust_01`, vases. Horloge `wall_clock`. |

- **Rien ne se superpose** : `DecorScene.Verifier` gagne un test des boîtes englobantes de tous les meubles deux à deux (tolérance 1 cm), ainsi qu'un test « posé sur le sol ou sur un plateau » pour chaque objet (aucun objet qui flotte).
- **Tiroirs** : chaque tiroir des meubles (commode, buffet) reçoit un `DrawerController` (course et butées mesurées sur le modèle, son de tiroir), y compris ceux qui ne servent pas à l'histoire. Le tiroir de l'accueil (carte de visite) garde son identifiant de sauvegarde.

### 2.3 Interactions
- **Vases** : `GrabbableObject` + `BreakableGlass` (seuil d'impact, fragments, son de céramique). Un **contact physique réel** du corps du joueur (capsule kinématique) peut les renverser.
- **Décorations** (statues, livres, cadres posés) : `GrabbableObject`, masse réaliste, colliders en boîtes ou capsules.
- **Chaises et meubles légers** : poussables ou traînables (comme les chaises du bureau de la tâche 1), **bruit de frottement** proportionnel à la vitesse de glissement et selon le sol ; une chaise lâchée se remet droite. Les grands meubles (armoires, canapé, table) restent fixes : ils ne peuvent pas bloquer la pièce.
- **Sons d'impact** proportionnels à la force, choisis selon la matière (bois, métal, céramique, verre, tissu) : nouveau composant `ImpactSound` (sons de `ProceduralAudio`).
- **Horloge** : le modèle `wall_clock` remplace l'horloge en primitives. Le joueur peut la **décrocher** (objet saisissable) : derrière, la clé apparaît dans une niche. L'objet du jeu `clock.face` est conservé, invisible, pour la sauvegarde et l'énigme.
- **Clé** : `PickupItem` `key_office` conservé (énigme et inventaire), avec un modèle de vraie clé et un collider à sa taille réelle. Le rayon de visée la trouve grâce à une marge de détection, pas à un collider géant.
- **Lampes** : lampadaire existant, lampe de table et lustre (interrupteur mural), via `SwitchController`.

### 2.4 Souris
- Modèle `street_rat` (ZIP fourni, CC0), réduit à la taille d'une souris, avec l'animation de course en code (ondulation du corps, pas d'*Animator*).
- **Environ toutes les 60 s** (tirage entre 45 et 75 s) : la souris traverse la pièce **au ras du sol**, à environ 2,5 m/s, sur un trajet choisi **devant le joueur** (bas du champ de vision), d'un meuble à un autre. Bruit de petites pattes en 3D.
- Aucun collider bloquant (déclencheur seulement), donc elle ne gêne ni les interactions ni les indices.

### 2.5 Torche
- Modèle `small_plastic_torch` (ZIP fourni, CC0) à la **ceinture**.
- **F** sort la torche (visible dans la main droite en PC, dans la main gauche en VR) ou la range. Une fois sortie, **clic droit** (PC) ou **gâchette gauche** (VR) l'allume ou l'éteint. Le faisceau est la lumière spot existante, placée au bout de la torche.
- Le comportement actuel (F allume et éteint) change : c'est noté dans le rapport, et l'aide à l'écran (HUD) est mise à jour.

### 2.6 Caméra de surveillance
- Modèle `security_camera_01` (ZIP fourni, CC0) en haut du **coin nord-est**, visible depuis l'entrée.
- Balayage lent de gauche à droite puis de droite à gauche : **10 s par passage**, courbe douce (pas d'à-coups), avec une pause aux extrémités. Voyant rouge clignotant et bruit de moteur 3D pendant la rotation.

### 2.7 Fenêtres
- La vitre sort du plan du mur, ce qui supprime le scintillement. La vitre est **transparente** et ouvre sur un fond de nuit : quad lointain avec le HDRI `cobblestone_street_night` (lumières de la ville), assombri, et pluie en particules à l'extérieur de la vitre. Gouttes sur la vitre : réutilisation de `WindshieldRain`, sans essuie-glace.

### 2.8 Télévision
- `Television_01` sur le meuble bas, face au canapé. **Télécommande** saisissable (`GrabbableObject`) : le bouton (E, gâchette ou clic sur la télécommande tenue) allume ou éteint la télé. La télé elle-même ne répond pas : seule la télécommande la commande.
- Allumée : écran émissif avec la **photo du détective** (portraits existants) et un bandeau « JR, détective », **voix du détective JR** (Piper, effet « haut-parleur de télé ») en boucle, avec un son 3D venant de la télé. L'état est sauvegardé.

### 2.9 Intégration avec le mode histoire
- Les objets du jeu (indices, tiroirs liés à l'histoire, clé, portes) **ne bougent pas** : `Verifier` le contrôle déjà.
- Les nouveaux objets physiques ont leur `PersistentObject` (position, état cassé, allumé). Ils sont sauvegardés dans `savegame.json` **sans modifier son format** (même mécanisme `ISaveable`).
- Un objet cassé ou déplacé ne bloque jamais la progression. Les indices posés sur un meuble déplaçable restent attachés à leur place d'origine, et ne sont pas posés sur des objets physiques.

---

## 3. Assets retenus et licences

| Asset | Source | Licence | Usage |
|---|---|---|---|
| `Chandelier_03`, `Ottoman_01`, `dining_table`, `dining_chair_02`, `modern_coffee_table_01`, `mid_century_lounge_chair`, `fancy_picture_frame_02`, `wooden_display_shelves_01`, `gothic_statue`, `small_plastic_torch`, `security_camera_01`, `street_rat` | ZIP fournis (Poly Haven) → FBX 2K | CC0 | Salon, torche, caméra, souris |
| `wall_clock`, `book_encyclopedia_set_01`, `horse_statue_01`, `marble_bust_01`, `brass_vase_03`, `ceramic_vase_01/02`, `Television_01`, `sofa_03`, `fancy_picture_frame_01` | Déjà dans le projet (Poly Haven) | CC0 | Réutilisés |
| Papier peint du salon | Poly Haven (texture 2K) | CC0 | Murs |
| Voix du détective JR | Piper (`fr_FR-tom-medium`) | Voix MIT ; audio généré par le projet | Émission de télé |
| Clé, niche de l'horloge, télécommande, sons de frottement, de pattes et de moteur | Générés en code | Création du projet | — |

Comme pour la tâche 1 : les `.blend` des ZIP ne sont pas lisibles par Unity sans Blender, donc la **même** version est téléchargée en FBX 2K sur Poly Haven (script `Tools/telecharger_assets.py`). Les ZIP sont déjà inventoriés dans `Tools/inventaire_zips.md`, qui sera mis à jour.

---

## 4. Fichiers à modifier ou créer

- `Scripts/Editor/SceneFactory.cs` (`BuildHall` : horloge, clé, fenêtres) ; `Assets/Editor/DecorScene.cs` (`Hall()` : murs, mobilier, interactions, vérifications) ; `Assets/Editor/DecorAssets.cs` (nouveaux modèles et dimensions) ; `Tools/telecharger_assets.py`
- Nouveaux composants (`Scripts/House/`) : `ImpactSound`, `ScrapeSound`, `MouseRunner`, `SecurityCameraSweep`, `TvRemote`, `TvScreen`, `WindowView`
- `Scripts/Player/FlashlightController.cs`, `RigFactory.cs`, `HUDManager.cs`, `Core/GameInput.cs` (torche visible, sortir, ranger, allumer)
- `Tools/generate_voices.py` (réplique de la télé)
- Tests : `Tests/PlayMode/HouseLivingRoomTests.cs` (PC et VR simulée)
- `CREDITS.md`, `Tools/inventaire_zips.md`, rapport final `RAPPORT_SALON.md`

---

## 5. Risques

| Risque | Parade |
|---|---|
| Déplacer un objet du jeu (indice, clé, tiroir) casse l'énigme ou la sauvegarde | `DecorScene.Verifier` échoue si un objet interactif bouge ; tests de l'énigme de la clé et de la reprise de sauvegarde. |
| Vases fragiles cassés par erreur dès l'arrivée | Seuil de casse sur la vitesse d'impact (une chute de la hauteur d'une table) et contact du corps à faible vitesse : ils glissent ou se renversent sans forcément casser. |
| Performance (lustre, armoires remplies, nouveaux modèles) | FBX 2K, textures ASTC (outil `OptimisationQuest`), batching statique, une seule ombre, comptage des triangles dans le journal ; mesure au casque. |
| Changement de la touche F | Comportement documenté, aide à l'écran mise à jour, test PC et VR. |
| Le salon modifié change le vestibule de l'intro | `DecorIntro` recopie le hall à chaque régénération : on la relance et on relance `StoryCarTests`. |
| La souris passe dans un mur ou sous le joueur | Trajets prédéfinis entre meubles (pas de navigation), choix du trajet visible le plus proche, test de collision des trajets dans `Verifier`. |

## 6. Questions ouvertes (hypothèses prises par défaut)

1. **Allumer la torche** une fois sortie : clic droit (PC) et gâchette gauche (VR). À changer si l'équipe préfère une autre touche.
2. **Horloge** : « elle doit pouvoir bouger » est compris comme « elle se décroche du mur », et la clé est cachée derrière.
3. **Télé** : seule la télécommande l'allume et l'éteint ; la voix tourne en boucle tant qu'elle est allumée.
4. **Armoires** : seules les étagères ouvertes sont remplies ; les objets posés dessus sont saisissables.

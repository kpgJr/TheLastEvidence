# Rapport : Scène 1, salon de la maison (entrée)

Branche locale `feature/mode-histoire`, **aucun push**. Plan : `PLAN.md`. Le salon est le hall de la scène `Investigation`, habillé par `Assets/Editor/DecorScene.Salon.cs` (régénération : `DecorScene.Amenager`), puis recopié dans le vestibule de l'intro (`DecorIntro.Amenager`).

## Checklist

- [x] **Murs** : papier peint Poly Haven `decrepit_wallpaper` (motif à l'échelle, UV en mètres, raccords continus), lambris `dark_paneled_wood` sur 0,9 m, cimaise.
- [x] **Œuvres murales** : 3 tableaux (`fancy_picture_frame_01/02`, `hanging_picture_frame_01`) accrochés au mur, avec une ombre portée douce.
- [x] **Lustre** `Chandelier_03` au centre (une lumière chaude sans ombre), avec un interrupteur mural près de l'entrée.
- [x] **Fauteuil, table basse moderne, canapé, pouf** autour du meuble télé.
- [x] **Table à manger et 4 chaises**, à 3 cm de la table. Vérification automatique : **0 chevauchement** sur 16 meubles, **0 objet en l'air** sur 18.
- [x] **Rangements ouverts** : bibliothèque (3 séries d'encyclopédies, statuettes, vases) et étagères cubiques (buste, chat, cheval, vases).
- [x] **Tiroirs** : 11 au total (commode 6, étagères 3, meuble télé 2). Ils glissent avec des butées, et chacun a sa propre hauteur de son. Le tiroir de l'indice (carte de visite) est désormais le vrai tiroir de la commode.
- [x] **Vases** en céramique : saisissables, ils tombent si on les bouscule et se brisent avec un son de céramique. Le vase en laiton est saisissable mais ne se casse pas.
- [x] **Décorations** saisissables, avec des colliders simples et un son de choc selon la matière (bois, métal, céramique, tissu).
- [x] **Chaises et meubles** : on peut les traîner, avec un frottement dont le volume et la hauteur suivent la vitesse. Ils restent debout (rotations X et Z bloquées).
- [x] **Horloge** : le modèle `wall_clock` fourni remplace l'ancienne, avec des aiguilles à l'heure réelle. On la **décroche** du mur et la **vraie clé** du bureau pend à un clou derrière : ramassable, collider de 2,6 × 7 × 2 cm. L'indice n° 3 de l'énigme a été mis à jour.
- [x] **Lampes** : le lampadaire (existant) et le lustre (nouvel interrupteur).
- [x] **Souris** : elle traverse la pièce toutes les 45 à 75 s, à 2,6 m/s, au ras du sol, devant le joueur et en bas du champ de vision, avec un bruit de petits pas. Elle n'a aucun collider et choisit un trajet sans meuble.
- [x] **Torche** (`small_plastic_torch`) à la ceinture.
  - PC : **F** la sort (visible en bas à droite) ou la range, le **clic droit** l'allume ou l'éteint.
  - VR : main gauche à la hanche + poignée gauche pour la prendre ou la ranger, gâchette gauche pour l'allumer.
  - Rangée, elle s'éteint. Le faisceau part de son bout.
- [x] **Caméra de surveillance** (`security_camera_01`) en haut du coin nord-est, avec une platine murale. Elle balaie ±35° en 10 s par passage (départs et arrivées en douceur, pause aux extrémités), avec un voyant rouge clignotant et un bruit de moteur 3D.
- [x] **Fenêtres** : le mur est percé, avec un châssis et des croisillons en bois, un appui et une vitre transparente au milieu du mur. Des gouttes coulent et sèchent sur la vitre, la pluie tombe dehors (particules) et une rue de nuit éclairée apparaît en fond (recadrage de l'HDRI `cobblestone_street_night`).
  - **Scintillement corrigé** : il venait de la vitre peinte, posée dans le plan du mur (z-fighting). Plus aucune surface n'est coplanaire.
- [x] **Télévision** commandée **uniquement** par la télécommande posée sur la table basse.
  - Posée, on vise son bouton rouge. Tenue, on appuie sur la touche d'examen (R ou X).
  - Allumée : photo du détective, bandeau « DÉTECTIVE JR · EN DIRECT », lueur bleutée.
  - **Voix du détective JR** (Piper), en boucle et en 3D : « … le meilleur détective de la ville… je résous une très grosse affaire… ».
- [x] **Indices et histoire intacts** : le contrôle automatique confirme qu'aucun objet du jeu n'est déplacé ni désactivé, sauf la clé (déplacée volontairement de 5 cm vers le mur, consigné au journal).
- [x] **Sauvegarde** (`savegame.json`) : objets déplacés, bousculés ou poussés, vases brisés, tiroirs, télé et lustre. Les objets ne bloquent jamais la progression : la clé reste ramassable, et l'ancienne horloge garde son identifiant.
- [x] `CREDITS.md` et `Tools/inventaire_zips.md` sont à jour : 10 ZIP intégrés, et `gothic_statue` est exclue.
- [x] **Tests** : EditMode 6/6, PlayMode 41/41 (dont 13 nouveaux dans `HouseLivingRoomTests`). Aucune régression sur le menu, l'intro, le mode histoire ni la partie complète.
- [ ] **72 images/s au casque Quest 3 : à mesurer** (build `Builds/Android/TheLastEvidence_salon.apk`).

## Mesures : avant et après

Avant = fin de la tâche 1 (`Tools/optimisation_*_apres.txt`). Après = salon terminé (`Tools/optimisation_audit_salon_apres.txt`, `Tools/optimisation_build_salon.txt`).

| Mesure | Avant (tâche 1) | Après (salon) |
|---|---:|---:|
| `Investigation` : rendus actifs | 365 | 527 |
| `Investigation` : triangles au niveau de détail 0 | 655 332 | 1 291 103 |
| Salon : triangles affichés de près (LOD forcé sur les petits objets) | — | 405 649 (669 470 au niveau 0) |
| `Investigation` : lumières temps réel actives / avec ombres | 12 / 0 | 12 / 0 |
| `Investigation` : MeshCollider | 0 | 0 |
| Textures des scènes du build | 185 | 219 |
| Mémoire GPU estimée des textures (Quest) | 295,5 Mo | 356,7 Mo (+21 %) |
| Données du build | 335,7 Mo | 414,3 Mo (+23 %) |
| **APK** | **273,7 Mo** | **324,9 Mo (+19 %)** |

Optimisations du salon :
- **Textures** : ASTC, 2048 px au plus, 1024 px pour les petits objets (outil `OptimisationQuest.Appliquer`, réappliqué : 40 textures et 9 modèles réglés).
- **Maillages** : *Mesh LOD* de Unity 6 généré pour les modèles de plus de 10 000 triangles. Niveau simplifié forcé pour les petits objets (souris, bibelots) et les livres, biais vers les niveaux simplifiés pour les autres. 3 séries de livres au lieu de 5.
- **Colliders** : uniquement des boîtes et des capsules. Les tables ont une dalle unique au plateau, la commode une boîte derrière ses façades.
- **Lumières** : une seule lumière ajoutée en permanence (le lustre, qui remplace le plafonnier ouest) et la lueur de la télé (seulement quand elle est allumée). Aucune ombre temps réel.
- **Son** : sources 3D en boucle (frottement, pas, moteur) muettes et en pause quand rien ne bouge.

## Fichiers modifiés

- **Outils d'éditeur** :
  - `Assets/Editor/DecorScene.Salon.cs` (nouveau) ;
  - `DecorScene.cs` (appel du salon, déplacement autorisé de la clé) ;
  - `DecorAssets.cs` (dimensions, Mesh LOD, vitre de l'horloge) ;
  - `DecorMenu.cs` (outils partagés) ;
  - `DecorIntro.cs` (le vestibule ignore les petits objets et les modèles lourds) ;
  - `DecorCaptures.cs` (vues du salon).
- **Nouveaux scripts** (`Assets/_Project/Scripts/House/`) : `ImpactSound`, `ScrapeSound`, `MouseRunner`, `SecurityCameraSweep`, `TvRemote`, `TvRemoteButton`.
- **Scripts modifiés** :
  - `FlashlightController` (torche visible), `RigFactory`, `GameInput` (action « sortir/ranger la torche »), `HUDManager`, `SettingsUI` ;
  - `GrabbableObject` (sauvegarde des objets bousculés, action en main), `GrabController` (main gauche occupée par la torche) ;
  - `DrawerController` (hauteur du son), `BreakableGlass` (son de céramique) ;
  - `AudioManager` et `ProceduralAudio` (nouveaux sons) ;
  - `WindshieldRain` (mode vitre : gouttes qui sèchent et coulent).
- **Assets générés** :
  - prefab `Resources/Props/Torche.prefab` ;
  - voix `Audio/Voice/tv_detective_jr.wav` ;
  - fonds `Art/Decor/Ciels/Fenetre_Rue_*.png` ;
  - maillages `Art/Decor/Maillages/Salon_*.asset` ;
  - matériaux du salon.
- **Scènes régénérées** : `Investigation.unity` et `Intro.unity` (vestibule).
- **Tests** : `Assets/_Project/Tests/PlayMode/HouseLivingRoomTests.cs` (13 tests).
- **Autres** : `Tools/telecharger_assets.py` (lot `salon`), `Tools/generate_voices.py` (réplique de la télé), `CREDITS.md`, `Tools/inventaire_zips.md`.

## Assets et licences

Voir `CREDITS.md`, section « Salon de la maison » :
- 10 modèles Poly Haven **CC0** (FBX 2K, mêmes assets que les ZIP fournis). Les ZIP n'ont pas été extraits dans le projet, et rien n'a été exécuté depuis leur contenu ;
- les textures déjà présentes ;
- un recadrage de l'HDRI CC0 ;
- la voix synthétisée par Piper (MIT). **La licence du modèle de voix `fr_FR-tom-medium` reste à vérifier**, comme pour les voix existantes de l'intro.

## Limites et points non réalisés

- **Comportement de la torche modifié** : avant, F allumait directement la lampe. Maintenant F la sort ou la range, et le clic droit l'allume. L'aide à l'écran et les paramètres de touches sont à jour.
- **La clé a bougé de 5 cm** (vers le mur, derrière la nouvelle horloge). L'ancien cadran ouvrant est masqué, mais il reste dans la scène avec son identifiant (anciennes sauvegardes et partie complète inchangées).
- **Vase en laiton** non cassable (métal). Seuls les vases en céramique se brisent.
- **`gothic_statue` exclue** : 1,74 m et 27 700 triangles.
- **Fond des fenêtres** : c'est une image fixe (rue de nuit) à 3 à 7 m. Elle ne change pas avec la parallaxe de la tête au-delà de cette distance. Côté est, le fond est plus proche, pour masquer une pièce voisine.
- **Caméra de surveillance** : le modèle est d'un seul tenant, donc tout le boîtier pivote sur une platine murale ajoutée.
- **Souris** : le modèle n'a pas d'animation. La course est simulée par de petits bonds et un léger zigzag.
- **Télé** : il n'y a pas de vidéo, seulement une image fixe avec un bandeau, une lueur et la voix.
- **Poids de l'APK** : il augmente surtout à cause des textures 2K des 10 nouveaux modèles.
- **Images/s au casque non mesurées** (Quest débranché). Si le salon descend sous 72 images/s, les leviers sont, dans l'ordre :
  1. forcer le niveau de détail 1 sur les chaises (4 × 22 000 triangles) ;
  2. réduire les textures des petits objets à 512 px ;
  3. retirer la lueur de la télé.

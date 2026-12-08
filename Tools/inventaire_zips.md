# Inventaire des ZIP Poly Haven de la racine du projet

Chaque archive a été extraite dans son propre dossier neuf (dossier temporaire de session, hors du projet), puis inventoriée avec un script Python lancé depuis un autre dossier (`python3 -I`, chemins vérifiés contre les `..`). Aucun fichier des archives n'a été exécuté ni ouvert par un logiciel.

Ces archives contiennent des fichiers `.blend` (Blender) avec des textures 4K en `.exr`/`.jpg`/`.png`. Blender n'étant pas installé, Unity ne peut pas les importer : les modèles retenus ont été intégrés à partir de leur version **FBX 2K** téléchargée sur Poly Haven (même asset, même licence CC0), avec `Tools/telecharger_assets.py`. Aucune archive ne contient de fichier de licence : la licence CC0 est celle indiquée par Poly Haven pour chaque asset.

| Archive | Taille | Contenu | Exécutables | Intégration |
|---|---:|---|---|---|
| `Chandelier_03_4k.blend.zip` | 25.6 Mo | 1 .blend, 2 .exr, 2 .jpg, 1 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/Chandelier_03`) : lustre du salon |
| `Ottoman_01_4k.blend.zip` | 34.3 Mo | 1 .blend, 2 .exr, 2 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/Ottoman_01`) : pouf du salon |
| `book_encyclopedia_set_01_4k.blend.zip` | 30.5 Mo | 1 .blend, 7 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/book_encyclopedia_set_01`) |
| `boombox_4k.blend.zip` | 0 o | **archive vide** | - | modèle retéléchargé en FBX 2K : intégré |
| `brass_vase_03_4k.blend.zip` | 27.6 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/brass_vase_03`) |
| `ceiling_fan_4k.blend.zip` | 21.3 Mo | 1 .blend, 3 .exr, 1 .jpg, 2 .png | aucun | non intégré : ventilateur de plafond : non prévu dans le bureau |
| `ceramic_vase_02_4k.blend.zip` | 28.0 Mo | 1 .blend, 1 .exr, 2 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/ceramic_vase_02`) |
| `chinese_screen_panels_4k.blend.zip` | 32.7 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | non intégré : paravent : hors du style du bureau |
| `classic_laptop_4k.blend.zip` | 23.9 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/classic_laptop`) |
| `concrete_cat_statue_4k.blend.zip` | 51.4 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/concrete_cat_statue`) |
| `desk_lamp_arm_01_4k.blend.zip` | 51.4 Mo | 1 .blend, 3 .exr, 1 .jpg, 1 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/desk_lamp_arm_01`) |
| `digital_wrist_watch_4k.blend.zip` | 28.4 Mo | 1 .blend, 3 .exr, 1 .jpg, 1 .png | aucun | non intégré : montre numérique : anachronique pour le détective |
| `dining_chair_02_4k.blend.zip` | 25.7 Mo | 1 .blend, 2 .exr, 2 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/dining_chair_02`) : 4 chaises de la salle à manger |
| `dining_table_4k.blend.zip` | 48.6 Mo | 1 .blend, 2 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/dining_table`) : table à manger |
| `fancy_picture_frame_02_4k.blend.zip` | 56.5 Mo | 1 .blend, 1 .exr, 2 .jpg, 3 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/fancy_picture_frame_02`) : tableau du mur est du salon |
| `gothic_statue_4k.blend.zip` | 37.3 Mo | 1 .blend, 2 .exr, 1 .jpg | aucun | non intégré : statue de 1,74 m et 27 700 triangles, trop grande et trop lourde pour le salon |
| `horse_statue_01_4k.blend.zip` | 20.4 Mo | 1 .blend, 1 .exr, 2 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/horse_statue_01`) |
| `korean_fire_extinguisher_01_4k.blend.zip` | 347.2 Mo | 1 .blend, 13 .png | aucun | non intégré : extincteur : 364 Mo de textures 4K pour un accessoire |
| `korean_public_payphone_01_4k.blend.zip` | 10.7 Mo | 1 .blend, 2 .exr, 2 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/korean_public_payphone_01`) |
| `lion_head_4k.blend.zip` | 45.0 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | non intégré : tête de lion : 47 000 triangles pour un bibelot (téléchargée puis retirée) |
| `marble_bust_01_4k.blend.zip` | 49.4 Mo | 1 .blend, 1 .exr, 2 .jpg, 1 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/marble_bust_01`) |
| `metal_office_desk_4k.blend.zip` | 19.8 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | non intégré : non retenu |
| `mid_century_lounge_chair_4k.blend.zip` | 44.3 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/mid_century_lounge_chair`) |
| `modern_coffee_table_01_4k.blend.zip` | 29.4 Mo | 1 .blend, 2 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/modern_coffee_table_01`) : table basse du salon |
| `potted_plant_04_4k.blend.zip` | 26.4 Mo | 1 .blend, 2 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/potted_plant_04`) |
| `power_box_01_4k.blend.zip` | 50.2 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/power_box_01`) |
| `projector_screen_4k.blend.zip` | 189.3 Mo | 1 .blend, 3 .exr, 1 .jpg, 4 .png | aucun | non intégré : écran de projection : hors sujet |
| `security_camera_01_4k.blend.zip` | 22.7 Mo | 1 .blend, 3 .exr, 1 .jpg, 1 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/security_camera_01`) : caméra de surveillance du salon |
| `small_plastic_torch_4k.blend.zip` | 45.6 Mo | 1 .blend, 3 .exr, 1 .jpg, 1 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/small_plastic_torch`) : torche du joueur (Resources/Props/Torche) |
| `stacked_brick_wall_4k.blend.zip` | 63.7 Mo | 1 .blend, 2 .exr, 1 .jpg, 1 .png | aucun | non intégré : mur de briques : murs en papier peint et lambris retenus |
| `steel_frame_shelves_01_4k.blend.zip` | 28.4 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/steel_frame_shelves_01`) |
| `street_rat_4k.blend.zip` | 52.1 Mo | 1 .blend, 2 .exr, 1 .jpg, 1 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/street_rat`) : souris du salon (réduite à 15 cm) |
| `wall_clock_4k.blend.zip` | 20.2 Mo | 1 .blend, 3 .exr, 1 .jpg, 2 .png | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/wall_clock`) |
| `wooden_bookshelf_worn_4k.blend.zip` | 56.6 Mo | 1 .blend, 3 .exr, 1 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/wooden_bookshelf_worn`) |
| `wooden_display_shelves_01_4k.blend.zip` | 15.8 Mo | 1 .blend, 2 .exr, 2 .jpg | aucun | **intégré** (FBX 2K, `Assets/Art/Decor/Modeles/wooden_display_shelves_01`) : étagères cubiques du salon |

**Total** : 35 archives, 1.62 Go ; 16 modèles intégrés au projet en FBX 2K.

Les autres ZIP de la racine (labos, devoirs, transferts WeTransfer et SwissTransfer, `metasploitable`, photos, `materiel_etudiants`, `sticker-smash-assets`, `Timber*`, etc.) ne sont **pas des assets du jeu** : ils n'ont été ni ouverts, ni intégrés, ni commités.

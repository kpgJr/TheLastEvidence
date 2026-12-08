# Rapport : retours sur le salon et bureau de Victor

Branche locale `feature/mode-histoire`, **aucun push**. Régénération : `DecorScene.Amenager`, puis `DecorIntro.Amenager`. Captures : `DecorCaptures.BureauVictor` (dossier `Captures/BureauVictor/`).

## Retours traités

- [x] **Torche**
  - Rangée, elle est **invisible**, sur PC comme en VR. On ne la voit que lorsqu'on la sort.
  - Le faisceau part toujours de son bout. Il est plus large et plus fort : 70° au lieu de 52°, intensité 9 au lieu de 6, portée 16 m.
  - Un halo diffus (lumière ponctuelle douce, sans ombre, portée 4,5 m) éclaire la pièce autour de la lentille. Il ne s'allume qu'avec la torche.
- [x] **Tiroirs du bureau de Victor** (le meuble où est posé l'ordinateur)
  - Les **6 tiroirs** s'ouvrent, avec une butée et chacun son son.
  - La note du coffre (« Coffre 12MM ») est **dans** le tiroir du haut, à droite. Ce vrai tiroir est fusionné avec le tiroir de l'indice : même identifiant de sauvegarde, et la note sort avec lui.
  - Le tiroir en primitives qui flottait par-dessus est masqué.
- [x] **Carte de visite du salon** : elle est aussi rangée au fond du vrai tiroir de la commode. Avant, elle était posée par-dessus. La même fonction partagée sert aux deux tiroirs (`DecorScene.Tiroirs.cs`).
- [x] **Photo « Les 20 ans de Lemaire Capital »**
  - Elle est accrochée au mur ouest, entre la bibliothèque et la fenêtre (44 × 33 cm, avec un clou), et porte une vraie image.
  - On l'examine comme avant. Au verso : « Marc ne supporte plus que je vérifie ses comptes. - V. » (preuve `ev_family_photo`).
- [x] **Photo de Victor et Rex**
  - Elle est posée sur le bureau, sur un chevalet, avec une image de Victor accroupi près de son chien au bord d'un lac.
  - Quand on la **retourne**, on lit « Rex - été 2009 » (police manuscrite). C'est l'indice du mot de passe `REX2009`.
- [x] **Objets du bureau** : on peut interagir avec eux comme dans le salon.
  - L'étui à cigarettes, les bouteilles de vin et les encyclopédies sont saisissables, avec une physique et un son de choc.
  - Les deux fauteuils se traînent au sol et font un bruit de frottement.
- [x] **Tests**
  - EditMode : 6/6.
  - PlayMode : 44/44, dont 3 nouveaux dans `VictorOfficeTests` (tiroirs et note, photos et indices, objets) ; le test de la torche est renforcé.
  - Le contrôle automatique de la scène confirme qu'aucun objet du jeu n'a été déplacé par erreur.

## Déplacements volontaires (consignés dans `Tools/decor_scene.txt`)

- `Photo_family` : elle reposait sur une étagère de la bibliothèque, elle est maintenant accrochée au mur. La bibliothèque n'est plus surélevée de 10 cm.
- `Doc_safe_hint` et `Doc_card` : ils sont posés au fond des vrais tiroirs.

## Limites

- **Images des photos** : ce ne sont pas des photos de personnes réelles.
  - La photo de Victor et Rex est un paysage CC0 (HDRI `bell_park_pier`) avec des silhouettes à contre-jour.
  - La photo des 20 ans est une illustration (bannière et silhouettes).
  - Aucun modèle 3D ni aucune photo libre d'un homme avec un chien n'était disponible.
- **Torche en VR** : invisible à la ceinture, elle se prend toujours en portant la main gauche à la hanche gauche et en serrant la poignée. Un message le rappelle si on appuie sur la gâchette sans la tenir.
- **Images par seconde au casque Quest 3 : toujours à mesurer.**
  - Le halo de la torche ajoute une lumière ponctuelle, seulement quand elle est allumée.
  - Les deux photos ajoutent deux textures de 1024 px.

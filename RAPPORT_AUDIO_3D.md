# Rapport audio 3D – The Last Evidence

> **État : terminé et vérifié** (branche Git `audio-3d`, créée depuis `migration-unity-6000.6.8`).
> Les sections 0 à 5 sont l'analyse initiale (phase 1). Les sections 6 à 9 décrivent les décisions validées, les modifications, la checklist de test et les réglages.
> Les fichiers `.mat` modifiés par Unity et les dossiers non suivis (`Audio/`, `Assets/_Recovery/`…) n'ont pas été inclus dans le commit.

Les principes du cours sont notés **P1 à P7** :
P1 position de la source et listener unique · P2 spatialisation (une oreille ≠ l'autre) · P3 −6 dB par doublement de distance ·
P4 occlusion (les aigus sont plus atténués) · P5 réverbération · P6 gains en dB et marge avant 0 dBFS · P7 échantillonnage et clips mono.

---

## 0. Constat le plus important : le jeu est **généré par code**

- Les trois scènes sont produites par `Assets/_Project/Scripts/Editor/SceneFactory.cs` (menu *The Last Evidence ▸ 2. Générer le projet complet*). Si quelqu'un relance ce menu, **les scènes sont recréées** à partir de ce code.
- Le joueur (rig bureau ou VR), sa caméra et son `AudioListener` sont créés **au lancement** par `RigFactory.cs`.
- Toute l'interface (menu, pause, documents, journal…) est créée **au lancement** par `UIRoot` / `UIPanel` / `UIFactory`.
- Les sons existants sont **synthétisés en code** (`ProceduralAudio.cs`), il n'y a **aucun fichier audio** dans `Assets/`.
- **Aucune `AudioSource` n'est enregistrée dans les fichiers `.unity`** (0 dans les trois scènes) et les dossiers `Prefabs/` sont vides.

Conséquence pour le plan : l'essentiel du travail se fait **dans le code C#** (sources créées au lancement). Les seuls ajouts « posés » dans les scènes (zones de réverbération, gestionnaire audio) seront faits **à la fois** :
1. par un script d'éditeur exécuté en ligne de commande sur les scènes existantes (règle 4 : `EditorSceneManager`, jamais d'édition YAML à la main) ;
2. dans `SceneFactory.cs`, pour qu'une future régénération du projet ne les efface pas.

---

## 1. Scènes (Build Settings) et lieux représentés

| # | Scène | Lieux | Matériaux / dimensions | Réverbération proposée (P5) |
|---|---|---|---|---|
| 0 | `MainMenu` | Petit bureau sombre servant de décor au menu, fenêtre avec pluie | Parquet, 8 × 8 m | `Room` (pièce fermée moyenne) |
| 1 | `Investigation` | **Zone 1 – Hall** (12 × 8 m, parquet) | Bois, plâtre | `Livingroom` |
|   |  | **Porche extérieur** (3 × 2,5 m, béton, ouvert) | Extérieur sous la pluie | aucune réverbération / `Plain` (extérieur) |
|   |  | **Zone 2 – Bureau de Victor** (6 × 8 m, moquette) | Très absorbant | `Livingroom` atténuée (moquette = traîne courte) |
|   |  | **Zone 3 – Archives** (6 × 8 m, carrelage) | Réfléchissant | `Stoneroom` (traîne plus longue) |
|   |  | **Zone 4 – Surveillance** (6 × 8 m, béton) | Très réfléchissant | `Stoneroom` / `Hallway` |
|   |  | **Zone 5 – Pièce secrète** (6 × 6 m, bois, murs sombres) | Petite pièce | `Room` |
| 2 | `Ending` | Même décor que le menu (bureau 8 × 8 m) | Parquet | `Room` |

> Remarque : les `AudioReverbZone` de Unity sont **sphériques** (rayon min/max) alors que les pièces sont rectangulaires. Je placerai une zone au centre de chaque pièce, avec un `minDistance` couvrant l'intérieur et un `maxDistance` qui s'arrête vers les murs, pour limiter les débordements entre pièces.

---

## 2. Tous les sons déjà utilisés

### 2.1 Infrastructure existante

| Élément | Fichier | Rôle actuel |
|---|---|---|
| `AudioManager` (singleton persistant, `DontDestroyOnLoad`) | `Scripts/Audio/AudioManager.cs` | 1 `AudioSource` **2D** pour les effets (`PlaySfx`), 1 `AudioSource` **2D** pour la musique, `PlaySfxAt` crée une source **3D temporaire**. Champs `mixer`, `musicGroup`, `sfxGroup` **jamais assignés** → pas de mixer. |
| `ProceduralAudio` | `Scripts/Audio/ProceduralAudio.cs` | Synthétise tous les clips, **mono, 22 050 Hz**. |
| `AmbientSoundSource` | `Scripts/Audio/AmbientSoundSource.cs` | Source en boucle posée dans le monde (pluie, vent, horloge, bourdonnement). |
| `SceneAudioStarter` | `Scripts/Audio/SceneAudioStarter.cs` | Lance la musique d'ambiance (dans les 3 scènes). |
| `FootstepController` | `Scripts/Player/FootstepController.cs` | Bruits de pas. |
| `AudioListener` | `Scripts/Player/RigFactory.cs:33` | **Un seul**, sur la caméra (`Main Camera` en VR, `PlayerCamera` au bureau). ✅ déjà conforme à P1. |
| Réglages de volume | `GameSettings` + `SettingsUI` | Curseurs Général / Musique / Effets, appliqués en multipliant le volume des sources (pas de mixer). |

### 2.2 Sources en boucle posées dans le monde (`AmbientSoundSource`)

Réglages actuels communs : `spatialBlend = 1` (3D), `loop = true`, **`rolloffMode = Linear`**, `minDistance = 1`, groupe « Effets » (inexistant → `null`).

| Objet émetteur | Scène / position | Clip | Volume | maxDistance | Condition | Proposition |
|---|---|---|---|---|---|---|
| `RainSound` | MainMenu & Ending, fenêtre (0 ; 1,7 ; 3,7) | Pluie (synth.) | 0,45 | 12 m | – | P3 : `Logarithmic`, min 1,5 m (fenêtre = source étendue), max 12 m. P4 : occlusion. P6 : groupe `Effets`. |
| `Rain_Outside` | Hall → porche (0 ; 1,5 ; −1,5) | Pluie | 0,60 | 14 m | – | idem, min 2 m (pluie = source étendue), max 16 m. L'occlusion rendra la pluie sourde quand la porte d'entrée est fermée (P4). |
| `Wind_Outside` | Hall, mur ouest (−5,5 ; 2 ; 4) | Vent | 0,35 | 12 m | – | `Logarithmic`, min 1,5 m, max 12 m, occlusion. |
| `ClockTick` | Hall, horloge murale | Horloge | 0,35 | 6 m | – | Petit objet → min **1 m**, max 8 m (P3). |
| `Rain_Office` | Bureau, fenêtre (−5,6 ; 1,6 ; 13,5) | Pluie | 0,35 | 8 m | – | min 1,5 m, max 10 m, occlusion. |
| `ElectricHum` | Surveillance, boîte à fusibles (11,5 ; 1,2 ; 12) | Bourdonnement 50 Hz | 0,25 | 6 m | après `puzzle.power` | min 1 m, max 8 m. Note : un son grave est peu affecté par le filtre passe-bas, c'est **voulu** par P4 (les graves traversent les murs). |

### 2.3 Effets sonores déclenchés par le code

**`PlaySfx` = son 2D** (même volume dans les deux oreilles, aucune position) — c'est le principal défaut par rapport à P1/P2.
**`PlaySfxAt` = son 3D** mais en rolloff **linéaire**, min 1 m, max 15 m.

| Fichier:ligne | Appel | Clip | Émetteur logique | Actuel | Proposition |
|---|---|---|---|---|---|
| `Interaction/DoorController.cs:93` | `PlaySfxAt(Locked)` | verrou | la porte | 3D linéaire | 3D **log** (P3), occlusion (P4) |
| `Interaction/DoorController.cs:104` | `PlaySfxAt(Pickup)` | déverrouillage | la porte | 3D linéaire | idem |
| `Interaction/DoorController.cs:118` | `PlaySfxAt(DoorOpen/Close)` | porte | la porte | 3D linéaire | idem |
| `Interaction/DrawerController.cs:100` | `PlaySfxAt(Drawer)` | tiroir | le tiroir | 3D linéaire | idem |
| `Interaction/SwitchController.cs:27` | `PlaySfxAt(Switch)` | interrupteur | l'interrupteur | 3D linéaire | idem |
| `Interaction/DocumentObject.cs:31` | `PlaySfx(sound)` | papier / ordinateur… | **le document** | **2D** | 3D à la position du document |
| `Interaction/InteractableBase.cs:33` | `PlaySfx(Locked)` | refus | l'objet visé | **2D** | 3D à la position de l'objet |
| `Interaction/ObjectInspectionManager.cs:94` | `PlaySfx(Paper, 0.6)` | papier | l'objet examiné | **2D** | 3D sur l'objet (devant les yeux) |
| `Interaction/ObjectInspectionManager.cs:159` | `PlaySfx(Evidence, 0.5)` | indice révélé | l'objet examiné | **2D** | 3D sur l'objet |
| `Player/PlayerInteraction.cs:47` | `PlaySfx(Locked)` | refus | l'objet visé | **2D** | 3D à la position de l'objet |
| `Player/FlashlightController.cs:30` | `PlaySfx(Switch)` | lampe | la lampe (main gauche en VR) | **2D** | 3D sur la lampe |
| `Inventory/InventoryManager.cs:25` | `PlaySfx(Pickup)` | ramassage | le joueur | **2D** | 3D juste devant la tête (« retour joueur ») |
| `Evidence/EvidenceManager.cs:28` | `PlaySfx(Evidence)` | jingle preuve | interface | **2D** | 3D à la position du panneau / devant le joueur, groupe `Interface` |
| `Investigation/EvidenceBoard.cs:111` | `PlaySfx(Paper, 0.7)` | papier | panneau tableau | **2D** | 3D sur le panneau, groupe `Interface` |
| `Puzzles/PuzzleBase.cs:65 / 76` | `PlaySfx(Success / Error)` | réussite / échec | le terminal de l'énigme | **2D** | 3D sur le panneau d'énigme |
| `Puzzles/KeypadPuzzle.cs:80` | `PlaySfx(KeypadBeep)` | bip | le clavier / panneau | **2D** | idem |
| `Puzzles/PasswordPuzzle.cs:121/138/152` | `PlaySfx(Computer/Click)` | ordinateur | l'écran / panneau | **2D** | idem |
| `Puzzles/ElectricalPuzzle.cs:123/127/141/146` | `PlaySfx(Locked/Switch/Electric)` | électricité | boîte à fusibles / panneau | **2D** | idem |
| `Puzzles/TimelinePuzzle.cs:128` | `PlaySfx(Paper, 0.5)` | papier | panneau | **2D** | idem |
| `UI/UIFactory.cs:80` | `PlaySfx(Click)` sur **chaque bouton** | clic | le bouton / panneau | **2D** | 3D sur le canvas, groupe `Interface` |
| `Player/FootstepController.cs:54` | `source.PlayOneShot(Footstep)` | pas | **les pieds** (racine du rig) | **2D** (`spatialBlend = 0`), `outputAudioMixerGroup = null` | 3D (vient d'en dessous de la tête), log, min 1 m, groupe `Effets` |

**Comment je compte le faire avec un minimum de modifications** : la plupart des appels `PlaySfx(type)` restent **inchangés** ; c'est `AudioManager.PlaySfx` qui devient 3D. Sans position connue, le son est joué au panneau d'interface ouvert (en VR, canvas en espace monde) ou, à défaut, à 0,5 m devant la tête du joueur. Seuls les scripts où la position de l'émetteur est évidente et utile (document, objet refusé, objet examiné, lampe) passent à `PlaySfxAt(type, transform.position)` : une ligne chacun.

### 2.4 Musique d'ambiance (non diégétique)

| Scène | Déclencheur | Clip | Réglages |
|---|---|---|---|
| MainMenu | `SceneAudioStarter` + `MainMenuUI.cs:17` | nappe synthétique « ré mineur », 16 s, boucle | **2D**, volume 0,5 |
| Investigation | `SceneAudioStarter` | même nappe | **2D**, volume 0,5 |
| Ending | `SceneAudioStarter` + `EndingUI.cs:12` | même nappe | **2D**, volume 0,5 |

➡️ **Musique purement non diégétique : elle ne peut rester en 2D qu'avec votre accord** (question Q3).

---

## 3. Contenu du dossier `Audio`

⚠️ Le dossier est à **la racine du projet** (`TheLastEvidence\Audio\`), **pas dans `Assets/`** : Unity ne le voit pas. Je propose de **copier** (sans modifier) les clips dans `Assets/_Project/Audio/Music/`. Les originaux restent à leur place.

| Chemin exact | Format | Canaux | Fréquence | Débit | Durée (≈) | Utilisation |
|---|---|---|---|---|---|---|
| `Audio\Menu_and_pause.mp3` | MP3 (MPEG-1 Layer III, tag ID3, encodé par FL Studio) | **stéréo** (joint stereo) | **44 100 Hz** | 320 kbit/s | 1 min 56 s | Son de menu / pause / fin |
| `Audio\Loop_jeux2.mp3` | MP3 (MPEG-1 Layer III) | **stéréo** (joint stereo) | **44 100 Hz** | 160 kbit/s | 2 min 51 s | Boucle des indices |
| `Audio\Loop_jeux.mp3` | MP3 (MPEG-1 Layer III) | **stéréo** (joint stereo) | **44 100 Hz** | 128 kbit/s | 58 s | **Non demandé** (Q4) |

- Le nom demandé est `Loop_Jeu2` mais le fichier s'appelle **`Loop_jeux2.mp3`** : je considère que c'est le même.
- P7 : les deux clips sont **stéréo** alors qu'une source 3D est un point unique. Je cocherai **Force To Mono** dans leurs réglages d'import (fichier `.meta`, fait via l'API `AudioImporter`). Le fichier MP3 n'est pas modifié.
- P7 : ils sont en 44,1 kHz, le moteur est réglé en 48 kHz (voir § 7) : Unity rééchantillonne automatiquement, aucun problème audible.
- Réglage d'import prévu pour ces musiques longues : `Load Type = Streaming` (évite de charger 2 min de son décompressé en mémoire sur le Quest), `Compression = Vorbis` qualité 70 %.

---

## 4. Endroits du code correspondant aux moments du jeu

### 4.1 Pour `Menu_and_pause`

| Moment | Où dans le code | Remarque |
|---|---|---|
| **Lancement du jeu** | Le jeu démarre sur la scène `MainMenu` (index 0) → `MainMenuUI.Start()` (`UI/MainMenuUI.cs:13`) | Au lancement, « lancement » et « arrivée au menu » sont **le même instant** : le son ne sera déclenché qu'une fois (pas de doublon). |
| **Arrivée au menu principal** | `MainMenuUI.Start()` → `menu.Open()` (ligne 47). Aussi atteint par `SceneLoader.LoadMainMenu()` depuis la pause ou l'écran de fin | Le panneau `menu` (canvas en espace monde en VR) est l'émetteur. |
| **Mise en pause** | `UIManager.Update()` (`UI/UIManager.cs:79`) → `PauseMenuUI.Open()` → `UIPanel.Open()` ; `GameManager.SetState(Paused)` met `Time.timeScale = 0` (`Core/GameManager.cs:35`) | Brancher sur l'événement **`panel.Opened`** de `PauseMenuUI` (1 ligne). Le jeu **ne met pas** `AudioListener.pause = true`, mais je mettrai `ignoreListenerPause = true` par sécurité, et les fondus utiliseront `Time.unscaledDeltaTime`. |
| **Reprise** | Bouton « Reprendre » → `panel.Close()` ; ou Échap / bouton B → `UIManager` ferme le panneau | Brancher sur **`panel.Closed`** pour arrêter / faire un fondu de sortie (selon Q2). |
| **Fin du jeu** | `ExitTrigger` → `AccusationManager.FinishGame()` (`Investigation/AccusationManager.cs:181`) → `SceneLoader.LoadEnding()` → `EndingUI.Start()` (`UI/EndingUI.cs:10`) → `panel.Open()` | Déclenché dans `EndingUI.Start()`, source attachée au panneau de fin. |

### 4.2 Pour `Loop_jeux2` : « sortir / consulter / lire un indice »

Il y a **trois interprétations possibles** dans le jeu (question Q1) :

| | Action du joueur | Code | Combien | Ouverture / fermeture |
|---|---|---|---|---|
| **A. Lire un document** | Viser un papier, un écran, le répondeur… et interagir (E / gâchette) → fenêtre de lecture | `DocumentObject.OnInteract()` (`Interaction/DocumentObject.cs:29`) → `DocumentUI.Show()` ; fermeture via `panel.Closed` (`UI/DocumentUI.cs:35`) | ≈ 13 papiers (message anonyme, rapport de police, agenda, lettre de menace, journal, calendrier, rapport du gardien…), 2 moniteurs de surveillance, l'enregistreur, le répondeur, la vidéo cachée | début = `Show`, fin = `Closed` |
| **B. Examiner un objet** | « Examiner » (R / bouton X) → l'objet est **sorti** et tenu devant les yeux, on le tourne pour trouver l'indice caché | `ObjectInspectionManager.Begin()` / `End()` (`Interaction/ObjectInspectionManager.cs:64` et `:174`) | 3 photos à indice au verso (chien, famille, gala), le verre de whisky… | début = `Begin`, fin = `End` |
| **C. Consulter le journal / le tableau d'enquête** | Touche J / bouton Y → journal ; bouton « Tableau » | `InvestigationJournal` (`panel.Opened/Closed`), `EvidenceBoard.Open()` | 2 panneaux | début = `Opened`, fin = `Closed` |

**Ma recommandation : A + B.** Ce sont les deux moments où le joueur **sort et lit un indice physique** du décor. C est un écran de gestion (inventaire de preuves) et y mettre la boucle la ferait jouer très souvent.

« S'éloigner » : pendant A et B, les déplacements du joueur sont **bloqués** par le jeu (`GameState.InMenu` / `Inspecting`). La boucle s'arrêtera donc à la fermeture. J'ajoute par sécurité un arrêt automatique si la tête du joueur s'éloigne de plus de 3 m de l'indice.

---

## 5. Rig VR et tête du joueur

- **Rig** : `XROrigin` (XR Interaction Toolkit 3.6, `Unity.XR.CoreUtils`), créé en code par `RigFactory.CreateVR()` :
  `Player_VR` (XROrigin + CharacterController) → `CameraOffset` → **`Main Camera`** (`TrackedPoseDriver` sur la pose de la tête) + `LeftController` / `RightController`.
- **Tête du joueur = `Main Camera`**, qui porte le **seul `AudioListener`** ✅ (P1). Le son suit donc la tête : quand on tourne la tête, une source fixe reste au même endroit dans le monde.
- Mode bureau (clavier/souris, utilisé automatiquement dans l'éditeur sans casque) : `Player_Desktop` → `PlayerCamera` (avec l'`AudioListener`).
- Runtime XR : **OpenXR 1.18** (Meta Quest Support). Casques visés : Quest 2, 3, 3S.
- **Plugin de spatialisation : aucun.** `ProjectSettings/AudioManager.asset` → `m_SpatializerPlugin:` vide, et aucun paquet Meta XR Audio / Oculus Spatializer / Steam Audio / Resonance dans `Packages/manifest.json`.
  ➡️ P2 : je garde la **spatialisation native de Unity** (panoramique gauche/droite selon l'angle + atténuation, **sans HRTF**). Elle donne bien un signal différent à chaque oreille, mais ne rend pas l'avant/arrière ni la hauteur aussi bien qu'un HRTF. Je **n'installe rien sans votre accord** (Q5). Le code cochera `spatialize = true` uniquement si un plugin est configuré, donc rien ne casse si vous en ajoutez un plus tard.
- **Simulateur sans casque** : `Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset` existe, mais l'échantillon *XR Device Simulator* n'est pas importé. En revanche, le jeu a un **mode bureau complet** qui s'active tout seul dans l'éditeur sans casque. C'est le moyen le plus simple de tester : l'`AudioListener` est sur la caméra, la souris fait tourner la tête.

---

## 6. Décisions validées

| Sujet | Décision |
|---|---|
| Spatialisation | **Changement de plan validé** : les sons n'ont pas à être en 3D. Les trois musiques sont jouées en **2D**. Un réglage permet de passer en 3D plus tard (§ 9). Pas de plugin installé, pas d'occlusion ni de zones de réverbération (P1 à P5 non appliqués, à votre demande). |
| Sons existants | **Tous conservés et inchangés** (pas, portes, tiroirs, clics, pluie, vent, horloge, bourdonnement…). Ils passent maintenant par le mixer (P6). |
| Musiques | **Toutes en boucle**, avec fondus. |
| `Menu_and_pause` | Lancement, menu principal, pause, écran de fin → groupe **Interface**. |
| `Loop_jeux2` | Lecture d'un **document** (A) et examen d'un **objet** (B) → groupe **Musique** (morceau musical : il suit le curseur « Musique »). |
| `Loop_jeux` | **Remplace l'ancienne nappe synthétique** comme musique du jeu principal (scène Investigation) → groupe **Musique**. |
| Superposition | Jamais deux musiques à la fois : `Loop_jeux` est mise en attente pendant `Menu_and_pause` (pause) et `Loop_jeux2` (indice), puis reprend là où elle s'était arrêtée. |

---

## 7. Ce qui a été fait

### 7.1 Fichiers créés

| Fichier | Rôle |
|---|---|
| `Assets/_Project/Resources/Audio/Menu_and_pause.mp3` | Copie **identique** (vérifiée octet par octet) de `Audio/Menu_and_pause.mp3` |
| `Assets/_Project/Resources/Audio/Loop_jeux2.mp3` | Copie identique de `Audio/Loop_jeux2.mp3` |
| `Assets/_Project/Resources/Audio/Loop_jeux.mp3` | Copie identique de `Audio/Loop_jeux.mp3` |
| `Assets/_Project/Resources/Audio/LastEvidence_Mixer.mixer` | Audio Mixer : `Master` −3 dB (marge) → `Musique` 0 dB, `Effets` 0 dB, `Interface` 0 dB (P6) |
| `Assets/_Project/Scripts/Audio/AudioManager3D.cs` | Gère `Menu_and_pause` et `Loop_jeux2` : `JouerMenu(Transform)`, `ArreterMenu()`, `DemarrerLoopIndice(Transform)`, `ArreterLoopIndice()`. Boucle, fondus de 0,4 s en temps réel (fonctionnent quand `Time.timeScale = 0`), `ignoreListenerPause = true`. |
| `Assets/Editor/AudioSetup3D.cs` | Script d'éditeur (menu *The Last Evidence ▸ Audio ▸ Appliquer la configuration audio*, ou ligne de commande) : 48 kHz, réglages d'import, création du mixer, vérification. |
| `RAPPORT_AUDIO_3D.md` | Ce rapport. |

Les originaux du dossier `Audio/` n'ont pas été touchés. Les clips et le mixer sont dans un dossier `Resources` : le code les charge automatiquement. **Aucune scène ni aucun prefab n'a été modifié**, et aucun asset existant n'a été renommé ni déplacé.

### 7.2 Fichiers modifiés (quelques lignes chacun)

| Fichier | Modification |
|---|---|
| `Scripts/Audio/AudioManager.cs` | La musique `AmbienceType.Music` charge `Loop_jeux` (la nappe synthétique sert de secours si le fichier manque). Routage des sons existants vers les groupes `Effets` / `Musique`. Nouvelle fonction `SuspendreMusique(bool)`. |
| `Scripts/Audio/AmbientSoundSource.cs` | Pluie atténuée à 0,05 (≈ −26 dB, presque inaudible) via `FacteurPluie`. |
| `Scripts/UI/MainMenuUI.cs` | +1 ligne : `JouerMenu` à l'ouverture du menu (= lancement du jeu). |
| `Scripts/UI/PauseMenuUI.cs` | +2 lignes : `JouerMenu` à l'ouverture de la pause, `ArreterMenu` à sa fermeture. |
| `Scripts/UI/EndingUI.cs` | +1 ligne : `JouerMenu` sur l'écran de fin. |
| `Scripts/Interaction/DocumentObject.cs` | +2 lignes : `DemarrerLoopIndice` à l'ouverture du document, `ArreterLoopIndice` à sa fermeture. |
| `Scripts/Interaction/ObjectInspectionManager.cs` | +2 lignes : boucle d'indice au début et à la fin de l'examen d'un objet. |
| `ProjectSettings/AudioManager.asset` | `m_SampleRate` : 0 (automatique) → **48 000 Hz** (P7). |

### 7.3 Réglages d'import (P7)

Les trois clips (MP3, 44 100 Hz, stéréo) : **Load Type = Streaming** (musiques longues, économise la mémoire du Quest), **Vorbis 70 %**, **Load in Background**, stéréo conservée (sons 2D). Unity rééchantillonne automatiquement de 44,1 à 48 kHz.

### 7.4 Vérification (phase 4)

- Commande exécutée (Unity fermé) :
  ```powershell
  & "C:\Program Files\Unity\Hub\Editor\6000.6.8f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath "$PWD" -executeMethod LastEvidence.EditorTools.AudioSetup3D.AppliquerTout -logFile "$PWD\unity_audio.log"
  ```
- Résultat (`unity_audio.log`) : code de sortie 0, **aucune `error CS`, aucune erreur d'import**, message `[AudioSetup3D] TERMINÉ SANS ERREUR`. Les trois clips se chargent (116,3 s, 171,1 s et 62,2 s, 2 canaux, 44 100 Hz) et les 4 groupes du mixer sont trouvés.
- Tests automatiques du projet relancés : **EditMode 6/6 réussis, PlayMode 2/2 réussis** (dont la partie complète simulée).

---

## 8. Checklist de test dans Unity

**Sans casque** : ouvrez `Assets/_Project/Scenes/MainMenu.unity` et appuyez sur **Play**. Sans casque branché, le jeu passe automatiquement en **mode clavier/souris** ; le son est identique (2D). Avec le casque : Quest Link ou build APK (voir `README.md`).

### Scène `MainMenu`
| Action | Ce que vous devez entendre |
|---|---|
| Appuyer sur Play | `Menu_and_pause` démarre en fondu (0,4 s) et tourne en boucle. La pluie à la fenêtre est toujours là. **Aucune autre musique superposée.** |
| Ouvrir Paramètres ou Crédits, puis revenir | La musique continue sans coupure. |
| Baisser le curseur « Musique » ou « Général » | `Menu_and_pause` baisse. |
| Cliquer « Nouvelle partie » | `Menu_and_pause` s'éteint en fondu ; `Loop_jeux` démarre dans l'enquête. |

### Scène `Investigation`
| Action | Ce que vous devez entendre |
|---|---|
| Arrivée dans le hall | `Loop_jeux` en boucle (musique du jeu), plus la pluie, le vent, l'horloge et les pas. |
| Lire le message anonyme sur la table du hall (E / gâchette) | `Loop_jeux` se met en attente, **`Loop_jeux2` démarre en fondu** et boucle tant que le document est ouvert. |
| Fermer le document (Fermer / Échap / B) | `Loop_jeux2` s'éteint en fondu ; **`Loop_jeux` reprend là où elle s'était arrêtée**. |
| Examiner une photo (R / X), par exemple celle du chien dans le bureau | `Loop_jeux2` démarre en fondu pendant l'examen et s'arrête en fondu quand on repose l'objet. |
| Échap (clavier) / bouton Menu (manette gauche) | Le jeu se fige (pause) et **`Menu_and_pause` démarre**, malgré `Time.timeScale = 0`. |
| « Reprendre » | `Menu_and_pause` s'éteint en fondu, `Loop_jeux` reprend. |
| Pause ▸ « Menu principal » ▸ confirmer | `Menu_and_pause` continue sans coupure dans le menu. |
| Sortir par la porte principale après l'accusation | Chargement de l'écran de fin. |

### Scène `Ending`
| Action | Ce que vous devez entendre |
|---|---|
| Arrivée sur l'écran de fin | `Menu_and_pause` en boucle, aucune autre musique. |
| « Menu principal » | La musique continue sans coupure. |

---

## 9. Réglages faciles si un volume ne vous plaît pas

| Quoi | Où | Comment |
|---|---|---|
| Niveau global d'une catégorie | `Assets/_Project/Resources/Audio/LastEvidence_Mixer.mixer` (double-clic → fenêtre Audio Mixer) | Curseur en **dB** de `Musique`, `Effets`, `Interface` ou `Master`. +6 dB ≈ volume ×2, −6 dB ≈ ÷2. Gardez `Master` sous 0 dB (P6). |
| `Menu_and_pause` seul | `AudioManager3D.cs`, champ `volumeMenu` (1 par défaut) | De 0 à 1 ; 0,5 ≈ −6 dB. |
| `Loop_jeux2` seul | `AudioManager3D.cs`, champ `volumeIndice` (1) | Idem. |
| `Loop_jeux` seul | `AudioManager.cs`, méthode `ApplyVolumes` : `0.9f * MusicVolumeFactor` | Remplacer `0.9f` (0,5 ≈ −6 dB). |
| Durée des fondus | `AudioManager3D.cs`, `dureeFondu` (0,4 s) | 0,3 à 0,5 s conseillé. |
| Passer les musiques de menu et d'indice en 3D | `AudioManager3D.cs`, `spatialBlend` (0 = 2D) | Mettre 1 : le son viendra du panneau ou de l'indice, avec la loi −6 dB par doublement de distance déjà prévue (P1, P3). Cocher alors *Force To Mono* sur les clips (P7). |
| Volume de la pluie (menu, fin, porche, bureau) | `AmbientSoundSource.cs`, constante `FacteurPluie` (0,05 ≈ −26 dB, presque inaudible) | Mettre 1 pour le niveau d'origine, 0,2 ≈ −14 dB. |
| Arrêt de la boucle d'indice si on s'éloigne | `AudioManager3D.cs`, `distanceArretIndice` (4 m) | |

Après une modification de `AudioSetup3D.cs`, relancez la commande du § 7.4 (Unity fermé) ou le menu *The Last Evidence ▸ Audio ▸ Appliquer la configuration audio*.

> Le menu *The Last Evidence ▸ 2. Générer le projet complet* régénère les scènes mais **ne supprime pas** ce travail : tout est chargé par le code depuis `Resources/Audio`.

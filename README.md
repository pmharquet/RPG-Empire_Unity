# RPG Empire

**RPG Empire** est un RPG en vue du dessus, en pixel art, dans un monde ouvert de fantaisie médiévale. On y explore un vaste territoire, on combat en temps réel avec plusieurs armes, on remplit des quêtes et on parle aux habitants.

Le jeu est porté sous Unity, dans `unity/`. La version d'origine, en Java avec LibGDX (`core/`, `lwjgl3/`), est conservée comme référence et n'évolue plus. Le dossier `assets/` contient les ressources d'origine et la carte Tiled.

## Développement

### Installer

| Outil | Sert à |
|---|---|
| Windows 64 bits, Git | tout le reste |
| [Unity Hub](https://unity.com/download) et l'éditeur [**6000.3.21f1**](https://unity.com/releases/editor/archive), avec un compte et une licence Unity activés dans Unity Hub | ouvrir, jouer, tester, construire |
| [PowerShell 7](https://aka.ms/powershell) (`pwsh`) | lancer les scripts `.ps1` |
| [SDK .NET 9](https://dotnet.microsoft.com/download/dotnet/9.0) | facultatif : tests sans éditeur et volumes d'ombre |
| [Python 3.10](https://www.python.org/downloads/) ou plus récent, puis `python -m pip install numpy pillow scipy` | tests complets, régénérer la carte et les sprites |
| [ffmpeg](https://ffmpeg.org/download.html) dans le `PATH` | facultatif : convertir les sons et l'intro |
| JDK 17 ou plus récent | facultatif : rendre les écrans du jeu Java, que les tests comparent à ceux d'Unity |

Aucun module Unity n'est à ajouter. Avec « Windows Build Support (IL2CPP) », l'exécutable utilise IL2CPP au lieu de Mono.

### Ouvrir et jouer

1. Récupérer le projet :

   ```
   git clone https://github.com/pmharquet/RPG-Empire_Unity.git
   cd RPG-Empire_Unity
   ```

2. Dans Unity Hub, ajouter un projet depuis le disque et choisir le dossier **`unity/`**, pas la racine du dépôt.
3. Ouvrir le projet. Le premier import peut dépasser 20 minutes ; les suivants sont courts.
4. Ouvrir la scène `Assets/Scenes/Bootstrap.unity`, puis appuyer sur Play.

### Tester et construire

Depuis la racine du dépôt, projet **fermé** dans l'éditeur. Un premier lancement importe aussi le projet.

| Action | Commande |
|---|---|
| Compiler et lancer tous les tests (carte graphique requise) | `pwsh -File unity/tools/verify.ps1` |
| Lancer les tests sans éditeur | `pwsh -File unity/tools/verify.ps1 -Pure` |
| Tester les scripts Python eux-mêmes, après en avoir changé un | `pwsh -File unity/tools/verify.ps1 -Tools` |
| Construire l'exécutable, puis l'essayer quelques secondes | `pwsh -File unity/tools/build.ps1` |

- La dernière ligne de `verify.ps1` donne le résultat : « Tout est vert. » (code 0), « ECHEC » et la liste des échecs (code 1), ou « INCOMPLET » et les contrôles qui n'ont pas pu tourner (code 2). Journaux et rapports : `unity/TestResults/`.
- Pour comparer les écrans au jeu Java, lancer une fois `.\gradlew.bat lwjgl3:jar`, qui télécharge ses bibliothèques, puis `python unity/tools/reference/ecrans_java.py`. Sans ces images, le résultat est « INCOMPLET ».
- `verify.ps1` compare le portage au jeu Java : `core/` et `assets/` doivent rester dans le dépôt. Le jour où `core/` en sort, retirer aussi de `verify.ps1` les contrôles qui le lisent : « Contenu », « Données », « Interface », « Sprites » et « Écrans Java ».
- `build.ps1` écrit `unity/Builds/Windows/RPG Empire.exe`. Un build sans activité pendant 5 minutes, ou qui dépasse une heure, est arrêté avec le code 2 (`-StallMinutes`, `-MaxMinutes`).
- Les deux cherchent l'éditeur dans le dossier par défaut d'Unity Hub. S'il est ailleurs, ajouter `-Editor <chemin de Unity.exe>`.

### Régénérer la carte et les sprites

La carte se modifie avec [Tiled](https://www.mapeditor.org/), dans `assets/rpg-map.tmx`. Unity la réimporte seul au retour dans l'éditeur, et réimporte aussi les sprites quand leur atlas change : rien d'autre à lancer pour voir le résultat.

Les relevés de `unity/Assets/RpgEmpire/Data/`, eux, sont écrits par des scripts. Les relancer dans cet ordre quand le décor change, puis relire `git diff` :

| Fichiers de `Data/` | Commandes |
|---|---|
| `tiles/sols-murs/` | `python unity/tools/tiles/sols_murs/generer.py` |
| `tiles/toits-decors/` | `python unity/tools/tiles/toits_decors/classer.py`, puis `python unity/tools/tiles/toits_decors/objets.py` |
| `tiles/ombres-ambiantes.json`, `tiles/ombres-peintes.json` | `python unity/tools/tiles/toits_decors/ombres.py`, puis `python unity/tools/captures/ombres_peintes.py --regle` |
| `relief/` | `python unity/tools/relief_releve/releve.py`, puis `python unity/tools/relief_releve/controler.py` |
| `ombres/volumes.txt` | `dotnet test unity/tools/dotnet/Tests --filter Name=WriteDataFile` |
| `lights.json`, `tiles/emissif/` | `python unity/tools/lights/extract_lights.py`, puis `python unity/tools/lights/extract_emissive.py` |

| Autre source modifiée | Commande |
|---|---|
| Planches de personnages dans `assets/` | `python unity/tools/sprites/animations.py generer` |
| Objets, boutique et quêtes du jeu Java (`assets/BDD/`, `assets/quests.json`) | `python unity/tools/data/convertir.py` |
| Sons et images de l'intro | `python unity/tools/audio/convertir_clips.py`, `python unity/tools/intro/convertir_intro.py` |
| Composants de la scène `Bootstrap` | `pwsh -File unity/tools/remplir-scene.ps1` |
| Fichier ajouté sous `unity/Assets/` hors de l'éditeur | `python unity/tools/meta.py` |

## Documentation

| Sujet | Document |
|---|---|
| Organisation du code, règles et vérifications | [architecture-unity](docs/architecture-unity.md) |
| Ce que fait le jeu Java et état du portage, point par point | [inventaire-jeu-java](docs/inventaire-jeu-java.md) |
| Données du jeu | [donnees-jeu](docs/donnees-jeu.md) |
| Carte et relief | [relief](docs/relief.md), [releve-relief](docs/releve-relief.md), [collisions](docs/collisions.md) |
| Rendu, lumière et ombres | [rendu](docs/rendu.md), [volumes-ombre](docs/volumes-ombre.md) |
| Interface | [interface](docs/interface.md) |
| Sons | [audio](docs/audio.md) |
| Parties jouées automatiquement | [parcours](docs/parcours.md) |
| Comparaison des images avec le jeu Java | [validation-visuelle](docs/validation-visuelle.md) |
| Mesure des performances et mode debug | [performances](docs/performances.md) |

## Contrôles

Les touches désignent des positions physiques : sur un clavier AZERTY, W/A/S/D devient Z/Q/S/D et Q devient A. Les boutons de manette portent leur nom Xbox.

| En jeu | Clavier et souris (QWERTY) | Manette |
|---|---|---|
| Se déplacer | W/A/S/D ou flèches | Stick gauche ou croix |
| Courir | Maj | B |
| Attaquer | Clic gauche | X ou RT |
| Bloquer | Clic droit | LT |
| Changer d'armes | 1, 2, 3 ; ou Page précédente, Page suivante | Stick droit vers la gauche, le haut, la droite ; ou LB, RB |
| Parler, tableau de quêtes, boutique | F | A |
| Inventaire | E | Y |
| Journal de quêtes | G | View |
| Pause et sauvegarde | Échap | Menu |

| Dans un écran | Clavier (QWERTY) | Manette |
|---|---|---|
| Naviguer | W/A/S/D ou flèches | Stick gauche ou croix |
| Valider, équiper, consommer, acheter, vendre | Entrée ou Espace | A |
| Fermer | Échap, ou la touche qui a ouvert l'écran | B ou Menu |
| Onglets Achat et Vente | Q, E | LB, RB |
| Accepter une quête | O | X |
| Refuser une quête | N | RT |
| Diaporama, image précédente | Retour arrière | LT |

## Ressources

- **Tilesets** : [Winlu Fantasy Tileset](https://winlu.itch.io/winlu-fantasy-tileset-exterior)
- **Bases de personnages** : [Seliel Character Base](https://seliel-the-shaper.itch.io/character-base)
- **Effets sonores** : [Sound-Fishing Combat Sounds](https://www.sound-fishing.net/bruitages/combat)
- **Polices** : Sinister FD, de [FontDuo](https://fontduo.xyz), pour les titres ; RpgEmpireSans, tirée de Liberation Sans, pour le texte ([licence OFL 1.1](unity/Assets/RpgEmpire/Content/UI/Common/Fonts/RpgEmpireSans-OFL.txt))

## Contributeurs

- **Game designers** : Ethan Foissotte, Pol-Mattis Harquet
- **Artistes pixel** : Pol-Mattis Harquet, Anna-Rose Harquet
- **Développeurs** : Michel Banckaert, Jean-Claude Jin, Ethan Foissotte

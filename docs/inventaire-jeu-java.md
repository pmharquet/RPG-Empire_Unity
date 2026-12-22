# Inventaire du jeu Java (référence du portage Unity)

Liste de contrôle établie par lecture du code et analyse par script des données. Le jeu n'a pas été lancé : les effets visuels sont déduits du code et de libGDX 1.13.0.

**Conventions**
- Racine des sources : `core/src/main/java/com/empire/rpg/`. `PC` = `entity/player/PlayerCharacter.java`. `constants.json` = `assets/BDD/constants.json`.
- Unités : 1 unité monde = 1 pixel de carte. Axe Y vers le haut, origine en bas à gauche. Conversion depuis Tiled : `y_monde = 9600 - y_tiled - hauteur`.
- Cellules de spritesheet notées `[ligne, colonne]`, à partir de 0, ligne 0 en haut.
- Touches : libGDX lit la **position physique** QWERTY. `W/A/S/D` = Z/Q/S/D sur AZERTY ; `Q` = touche A sur AZERTY.
- `(BUG-xx)` renvoie à la section 13. Une case décrit le comportement Java ; s'il y a un renvoi, porter le comportement corrigé.

---

## 1. Lancement et boucle principale

- [ ] **SYS-01** Chaîne réelle : `Lwjgl3Launcher.main` → `new Main()` (`Lwjgl3Launcher.java:9-15`). Titre « RPG Empire », vsync, FPS max = fréquence écran + 1, plein écran à la résolution du bureau (`Lwjgl3Launcher.java:20-31`). Icônes `rpg-icon128/64/32/16.png`.
- [ ] **SYS-02** Répertoire de travail = `assets/` (`lwjgl3/build.gradle:50`). Sauvegarde, inventaire et quêtes y sont écrits.
- [ ] **SYS-03** `Main.create` (`Main.java:126-247`) charge tout d'un coup : intro, carte, PNJ, quêtes, boutique, monstres, joueur, HUD. Pas d'écran de chargement.
- [ ] **SYS-04** Ordre d'une frame (`Main.java:251-443`) : effacement noir → Échap/pause (si pause visible : rendu pause puis `return`, donc monde figé) → calques bas → mise à jour joueur (si `canMove`) → test de mort → mise à jour monstres → collision joueur/monstres → sprites → calques hauts → invites F et dialogues → HUD → debug → inventaire → achat → vente → icône du tableau → quêtes → caméra → écran courant (intro ou menu, dessiné **par-dessus** le jeu qui tourne, BUG-01).
- [ ] **SYS-05** Ordre des sprites (`Main.java:288-320`) : tous les monstres (ordre du calque `mob`), puis PNJ (Duc, Jean-Benoit, Damien, Morgane, Fostine, Pierre, Marie, Jean, Luc, Paul, Claude, Gaspard), puis joueur, puis barres de vie des monstres. Aucun tri en Y (BUG-22).
- [ ] **SYS-06** `canMove()` ne bloque la mise à jour du joueur que si le journal (G) ou le tableau de quêtes est ouvert (`Main.java:447-449`). Les monstres continuent dans tous les cas, sauf pause.

## 2. Joueur

### 2.1 Déplacement et collision
- [ ] **JOU-01** Marche 150 px/s, course 300 px/s (`Constants.java:18-19`). Course = Maj gauche ou droite maintenue (`PC:289-292`). Pas d'endurance.
- [ ] **JOU-02** Touches W/A/S/D ou flèches (`PC:285-288`). Vecteur normalisé : la diagonale ne va pas plus vite (`PC:554-560`).
- [ ] **JOU-03** Échelle 2 (`Main.java:578`). Position = **centre** du sprite 64×64 affiché en 128×128 (`Body.java:23-32`).
- [ ] **JOU-04** Hitbox 15×10, décalage (-7.5, -12), le tout ×2 : rectangle **30×20**, de x-15 à x+15 et de y-24 à y-4 (`Constants.java:23-26`, `PC:162-167`).
- [ ] **JOU-05** Collision carte résolue axe par axe, X puis Y : on glisse le long des murs (`PC:573-607`).
- [ ] **JOU-06** Collision avec un monstre : retour à la position du début de frame, sans glissement (`CollisionHandler.java:21-26`, `PC:697-706`).
- [ ] **JOU-07** Pas de collision avec les PNJ.
- [ ] **JOU-08** Déplacement bloqué pendant une attaque, l'inventaire, l'achat, la vente et le diaporama PPT (`PC:522-536`). Un dialogue ne bloque pas.
- [ ] **JOU-09** Point d'apparition et de réapparition (8300, 2530), au Port (`Main.java:572`). Emplacement libre de collision.
- [ ] **JOU-10** PV 100/100 (`Main.java:571`). Pas de régénération.
- [ ] **JOU-11** Mort à 0 PV : réinitialisation immédiate sans écran (`PC:833-850`, `Main.java:275-278, 467-490`). Joueur recréé à 100 PV au point d'apparition, set 1 équipé, **tous** les monstres rechargés. Argent, inventaire et quêtes conservés.

### 2.2 États et orientation
- [ ] **JOU-12** États : Standing, Walking, Running, Attacking (`entity/player/states/`). Un changement d'état consomme une frame sans déplacement.
- [ ] **JOU-13** Orientation en diagonale : gauche > droite > haut > bas (`PC:621-647`). À l'arrêt, dernière direction conservée. Départ : vers le bas (`PC:155`).

### 2.3 Animations
- [ ] **JOU-14** Toutes les planches du joueur font 512×512, cellules 64×64, soit 8×8 (`Constants.java:29-30`, `SpriteSheet.java:23`). **Aucun miroir** : gauche et droite ont chacune leur ligne.
- [ ] **JOU-15** Table des animations (`constants.json`, clé `animations`) :

| Animation | Planche | Lignes haut / bas / gauche / droite | Colonnes | Durées (s) | Boucle |
|---|---|---|---|---|---|
| STANDING | P1 | 1 / 0 / 3 / 2 | 0 | 1.0 | oui |
| WALKING | P1 | 5 / 4 / 7 / 6 | 0,1,2,3,4,5 | 0.135 chacune (0.81) | oui |
| RUNNING | P1 | 5 / 4 / 7 / 6 | 0,1,**6**,3,4,**7** | 0.08, 0.055, 0.115, 0.08, 0.055, 0.115 (0.50) | oui |
| ONE_SLASH1 | ONE3 | 1 / 0 / 3 / 2 | 0,1,2,3 | 0.075 chacune (0.30) | non |
| ONE_SLASH2 | ONE3 | 1 / 0 / 3 / 2 | 4,5,6,7 | 0.075 chacune (0.30) | non |
| ONE_DODGE | ONE1 | 1 / 0 / 3 / 2 | 4 | 1.0 (coupée à 0.3) | non |
| POL_SLASH1 | POL3 | 1 / 0 / 3 / 2 | 0,1,2,3 | 0.075 chacune (0.30) | non |
| BOW_SHOOT1 | BOW3 | 5 / 4 / 7 / 6 | 0 à 7 | 0.18, 0.1, 0.1, 0.1, 0.4, 0.05, 0.05, 0.1 (1.08) | non |

- [ ] **JOU-16** Une animation non bouclée reste sur sa dernière frame (`CustomAnimation.java:69-83`). Le temps repart à 0 à chaque changement d'état d'animation (`AnimationController.java:226-237`).
- [ ] **JOU-17** Ordre de dessin, du fond vers l'avant : corps, tenue, cheveux, chapeau, outil 1, outil 2 (`Renderer.java:8-20`). Identique dans les quatre directions ; même position et même échelle pour tous.
- [ ] **JOU-18** Les outils ne sont dessinés **que pendant une attaque** (`AnimationController.java:151-153`).
- [ ] **JOU-19** Apparence fixe : corps `0bas_humn_v00`, tenue `1out_pfpn_v05`, cheveux `4har_bob1_v11`, chapeau `Player/Empty.png` (entièrement transparent). Aucune personnalisation, bien que le README l'annonce.
- [ ] **JOU-20** Fichiers **réellement affichés** (22 PNG sur 2240 dans `assets/Player`, plus `Empty.png`) :
  - `Character_Base/char_a_p1/` : `char_a_p1_0bas_humn_v00`, `1out/char_a_p1_1out_pfpn_v05`, `4har/char_a_p1_4har_bob1_v11`
  - `Combat_One/char_a_pONE1/` et `Combat_One/char_a_pONE3/` : mêmes trois calques, plus `6tla/…_6tla_sw01_v01` et `7tlb/…_7tlb_sh01_v01`
  - `Combat_Pol/char_a_pPOL3/` : trois calques, plus `6tla/…_6tla_hb01_v01`
  - `Combat_Bow/char_a_pBOW3/` : trois calques, plus `6tla/…_6tla_bo02_v01` et `7tlb/…_7tlb_qv01_v01`
- [ ] **JOU-21** Chargés mais jamais affichés : pages P2-P4, ONE2, POL1-2, BOW1-2 et autres armes (AX01, MC01, SW02, SH02, SH03, SP01, SP02, BO01, BO03). `constants.json` référence 98 planches (86 fichiers distincts), toutes présentes.

## 3. Armes et combat du joueur

- [ ] **CBT-01** Trois sets fixes, touches 1 / 2 / 3 de la rangée du haut (`PC:202-231, 299-305`) : **1** épée SW01 + bouclier SH01 (défaut) ; **2** hallebarde HB01, sans outil secondaire ; **3** arc BO02 + carquois QV01.
- [ ] **CBT-02** Changer de set réinitialise le combo et interrompt l'attaque en cours (`PC:375-385`).
- [ ] **CBT-03** Attaques (`constants.json`, clé `attacks`) :

| Id | Nom | Durée | Dégâts | Recharge | Hitbox l × h |
|---|---|---|---|---|---|
| ONE_SLASH1 | Fente tranchante droite | 0.3 s | 10 | 1.0 s | 80×40 |
| ONE_SLASH2 | Fente tranchante gauche | 0.3 s | 10 | 1.0 s | 80×40 |
| ONE_DODGE | Blocage | 0.3 s | 0 | 1.0 s | 50×25 |
| POL_SLASH1 | Coup tranchante | 0.3 s | 15 | 1.0 s | 150×50 |
| BOW_SHOOT1 | Tir à l'arc | 1.08 s | 0 | 2.2 s | 0×0 |

- [ ] **CBT-04** Outils définis (`constants.json`, clé `tools`) : AX01 Hache de guerre, MC01 Marteau de guerre, SW01 Epée, SW02 Epée lourde (ONE_SLASH1 puis ONE_SLASH2) ; SH01/SH02/SH03 Bouclier basique/moyen/lourd (ONE_DODGE) ; HB01 Hallebarde (POL_SLASH1) ; BO02 Arc basique (BOW_SHOOT1) ; QV01 Carquois basique (aucune attaque). Seuls SW01, SH01, HB01, BO02 et QV01 sont utilisables.
- [ ] **CBT-05** Clic gauche = attaque de l'outil 1, avec file d'attente pendant une attaque (`PC:308-315, 397-424`). La recharge part à la **mise en file**.
- [ ] **CBT-06** Combo épée : SLASH1 puis SLASH2. Délai prévu 0.5 s (`PC:81`), en pratique inopérant (BUG-08).
- [ ] **CBT-07** Clic droit = première attaque de l'outil 2, refusée pendant une attaque (`PC:318-342`). Set 1 : blocage. Set 2 : rien. Set 3 : rien.
- [ ] **CBT-08** Hitbox orientée (`AttackingState.java:99-150`) : rectangle partant du bord de la hitbox du joueur, `h` vers l'avant, `l` centré en travers. Calculée une fois au début. L'origine est le centre de la hitbox (x, y-14), décalé de 10 px en haut/bas ou 15 px à gauche/droite.
- [ ] **CBT-09** Les dégâts s'appliquent dès la première frame et pendant toute l'attaque, une fois par monstre et par attaque ; plusieurs monstres peuvent être touchés (`AttackingState.java:157-185`).
- [ ] **CBT-10** Pas de recul, d'invulnérabilité, de critique ni d'effet visuel de coup, côté joueur comme côté monstres.
- [ ] **CBT-11** Défense : purement visuelle et sonore, aucune réduction de dégâts (BUG-06).
- [ ] **CBT-12** Arc : animation et son seulement, ni flèche ni dégâts (BUG-07).
- [ ] **CBT-13** Son au début de chaque attaque : `Audio/SFX/Weapon/<id>.mp3`, volume 1 (`SoundManager.java:14-22`). Durées : SLASH1 0.29 s, SLASH2 0.27 s, DODGE 0.70 s, POL 0.48 s, BOW 0.98 s.

## 4. Monstres

### 4.1 Statistiques

- [ ] **MOB-01** Types créés par `MobFactory.java:21-43` d'après le **nom** de l'objet Tiled, sans tenir compte de la casse :

| Nom Tiled | Nom affiché | PV | Vitesse | Dégâts | Recharge déclarée | Durée | Portée | Hitbox attaque | Présents |
|---|---|---|---|---|---|---|---|---|---|
| `goblin` | Goblin | 50 | 150 | 10 | 2 s | 0.5 s | 50 | 80×80 | 30 |
| `ogre` | Ogre | 60 | 250 | 15 | 2 s | 0.5 s | 50 | 80×80 | 31 |
| `orc` | Orc | 70 | 350 | 20 | 2 s | 0.5 s | 50 | 80×80 | 10 |
| `lucas` | Lucas | 200 | 400 | 95 | 1 s | 0.5 s | 80 | 80×80 | 4 |
| `rabbit` | Lapin | 40 | 250 | – | – | – | – | – | 63 |
| `rabbit-horned` | Lapin Cornu | 40 | 350 | – | – | – | – | – | 5 |

Références : `Goblin.java:44-75`, `Ogre.java:41-72`, `Orc.java:41-72`, `Lucas.java:44-75`, `Rabbit.java:36-55`, `RabbitHorned.java:36-55`. La recharge effective est divisée par deux (BUG-05).

- [ ] **MOB-02** Boîte de collision : 32×48 (lapins 32×32). Après le premier déplacement, son coin bas gauche est à position + (16, 24), lapins + (16, 16) (`Mob.java:398-403`). Avant : à la position exacte, sauf lapin brun (BUG-10).
- [ ] **MOB-03** Dessin : échelle 2, coin bas gauche à position + décalage (`Main.java:292-298`). Orcs, ogres, gobelins, Lucas : 128×128, décalage (-30, -30). Lapins : 256×256, décalage (-95, -80).

### 4.2 Animations (aucun miroir)
- [ ] **MOB-04** Gobelin = `mobs/orc1`, Ogre = `mobs/orc2`, Orc = `mobs/orc3`. Cellules 64×64, lignes bas 0, haut 1, gauche 2, droite 3. `idle_full` 4 frames à 0.1 s ; `run_full` 8 frames à 0.05 s ; `attack_full` 8 frames à 0.05 s (`Goblin.java:80-126`).
- [ ] **MOB-05** Lucas = `mobs/lucas/lucas.png` (512×512, 64×64) (`Lucas.java:80-126`) : repos lignes bas 0, haut 1, droite 2, gauche 3, colonnes 0-1 à 0.5 s ; course lignes bas 4, haut 5, droite 6, gauche 7, colonnes 0,1,3,3,4,5 à 0.083 s (la 3 est doublée, la 2 sautée) ; attaque lignes 0 à 3, colonnes 2 à 7 à 0.083 s.
- [ ] **MOB-06** Lapins : cellules **128×128**, lignes bas 0, gauche 1, droite 2, haut 3. Repos 4 frames à 0.1 s, course 6 frames à 0.05 s (`Rabbit.java:60-80`). Fichiers `Rabbit_Brown_Idle/Move.png`, `Rabbit_Horned_Idle/Move.png`.
- [ ] **MOB-07** Choix : attaque si en attaque, course si chemin en cours, repos sinon (`Goblin.java:137-210`). Toutes bouclent.

### 4.3 IA
- [ ] **MOB-08** Un monstre n'agit que si sa position est dans le cadre caméra 854×480 (`Mob.java:210, 323-338`). Hors écran, il est figé.
- [ ] **MOB-09** Aggro si le joueur est à 300 px ou moins (`Mob.java:34, 312-320`). Au-delà, errance.
- [ ] **MOB-10** Au-delà de 500 px de son apparition : retour, prioritaire sur l'aggro (`Mob.java:221-232`). S'arrête dès qu'il repasse sous 500 px.
- [ ] **MOB-11** Errance : attente 2 s, puis cible aléatoire de ±5 tuiles par axe, distance maximale 240 px, tuile libre, 10 essais (`RandomPathfindingStrategy.java:14-60`).
- [ ] **MOB-12** Gobelin, Ogre, Orc et Lucas poursuivent le joueur. Lapin : errance même quand le joueur est proche. Lapin cornu : fuite.
- [ ] **MOB-13** Fuite : cible à 288 px à l'opposé du joueur ; sinon rotation de 45°, 8 essais (`FleePathfindingStrategy.java:13-43`, BUG-14).
- [ ] **MOB-14** A* sur grille de 48 px, 4 directions, coût 1, rayon maximal 6 tuiles, tuile bloquée si elle touche un objet de `collision` (`Pathfinding.java:18-157`). Points de passage = **coin bas gauche** des tuiles, tuile de départ comprise. Heuristique octile ×48, donc non admissible.
- [ ] **MOB-15** Retour : ligne droite découpée tous les 288 px, un A* par segment (`GoToPathfindingStrategy.java:14-65`).
- [ ] **MOB-16** Le chemin n'est recalculé qu'une fois terminé ou bloqué (`Mob.java:250-255`) : pendant un trajet, le monstre vise l'ancienne position du joueur.
- [ ] **MOB-17** Arrêt quand l'écart entre boîtes est inférieur à 20 px, puis tentative d'attaque (`Mob.java:235-262`). L'écart est calculé sur les coins, non les centres (`Mob.java:184-192`).
- [ ] **MOB-18** Attaque si la distance entre **positions** est inférieure ou égale à la portée (`Mob.java:613-616`, BUG-04). Dégâts une fois par attaque, dès la première frame de recouvrement ; hitbox centrée sur la boîte du monstre (`Mob.java:641-729`).
- [ ] **MOB-19** Contact joueur ou autre monstre : retour à la position précédente ; répulsion de 5 ou 10 px/s entre monstres (`Mob.java:293-308, 420-446`). Les monstres ne testent pas la collision avec la carte en marchant.
- [ ] **MOB-20** Mort : disparition immédiate, sans animation ni son (`AttackingState.java:180-185, 207-215`). Pas de réapparition, sauf mort du joueur ou relance.

### 4.4 Butin et barre de vie
- [ ] **MOB-21** Butin déclaré, quantité 1, type `divers`, **seulement imprimé en console** (BUG-03) :
  - Gobelin : « Peau de Gobelin », « Peau de gobelin, un ingrédient commun. »
  - Ogre : « Peau d'Ogre », « Peau d'ogre, un ingrédient précieux. »
  - Orc : « Peau d'Orc », « Peau d'orc, un ingrédient rare. »
  - Lucas : « Peau de Lucas », « Peau de Lucas, un matériau aussi rare que lugubre. »
  - Lapin : « Peau de Lapin », « Peau de lapin, un ingrédient bon marché. »
  - Lapin cornu : « Peau de Lapin Horned », « Peau de lapin avec des cornes, un ingrédient très rare. »
- [ ] **MOB-22** Barre de vie toujours visible, même pleine (`MobUI.java:38-118`). Fond `UI/enemy_health.png` 52.5×16.5 à position + (8.25, 80). Jauge `UI/enemy_health_bar.png` 31.5×6 à position + (24.125, 85), largeur proportionnelle aux PV. Dessinée sous les calques hauts.

## 5. PNJ et dialogues

- [ ] **PNJ-01** Douze PNJ immobiles, sans animation ni collision. Région 48×48 en haut à gauche de l'image, échelle 2, soit 96×96 ; position = **coin bas gauche** (`Main.java:152-163, 639-645`, `PNJ.java:78-91`). Le personnage tient entier dans cette région, de face.

| Nom | Position | Image `PNJ/` | Zone | Dialogue (répliques) |
|---|---|---|---|---|
| Duc_Michel | (8520, 3240) | michel.png | Port | 7, propose la quête 1 |
| Jean-Benoit | (1265, 1831) | jean-benoit.png | Ville | aucun, marchand |
| Damien | (750, 2550) | damien.png | Ville | 3 |
| Morgane | (1200, 3145) | morgane.png | Ville | 3 |
| Fostine | (900, 580) | fostine.png | Ville | 3 |
| Pierre | (5300, 4600) | PNJ01.png | Village | 3 |
| Marie | (5700, 4250) | PNJ06.png | Village | 3 |
| Jean | (8250, 2800) | PNJ15.png | Port | 3 |
| Luc | (8400, 2350) | PNJ10.png | Port | 3 |
| Paul | (7950, 2600) | PNJ04.png | Port | 3 |
| Claude | (5350, 2400) | PNJ02.png | Champs | 3 |
| Gaspard | (6350, 3000) | PNJ13.png | Plaine | 3 |

- [ ] **PNJ-02** Interaction : F à moins de 70 px entre la position du joueur et le **coin** du PNJ (`Main.java:76, 336-346`, BUG-21). Refaire F reprend au début.
- [ ] **PNJ-03** Invite `Images/F_Key.png` en 24×24 à PNJ + (52, 78), marchand compris, au-dessus des toits (`Main.java:328-341`).
- [ ] **DIA-01** Textes à reprendre tels quels de `assets/dialogues.json`. Clé = nom du PNJ, affiché brut : « Duc_Michel : » avec le tiret bas.
- [ ] **DIA-02** Cadre 450×125, à joueur + (-225, -200), en unités monde ; fond noir opaque, bordure blanche (`DialogueManager.java:138-151`). Il suit le joueur.
- [ ] **DIA-03** Nom à (10, hauteur-10) ; texte à partir de hauteur-40, interligne 20, retour à la ligne à 430 px (`DialogueManager.java:208-229`).
- [ ] **DIA-04** Entrée = réplique suivante, ferme après la dernière. O = accepter, N = fermer (`DialogueManager.java:110-117, 162-168`). O et N agissent à toute réplique et chez tout PNJ (BUG-09).

## 6. Quêtes

- [ ] **QST-01** Huit quêtes dans `assets/quests.json` (JSON libGDX non strict ; descriptions à y reprendre) :

| Id | Titre | Auteur | Astrales | Objectif décrit | Unique |
|---|---|---|---|---|---|
| 1 | La Menace Gobeline | Duc Michel | 180 | 10 peaux de gobelin | oui |
| 2 | La Cueillette des Herbes de Soin | Maître Théon | 100 | 5 herbes de soin | non (type 2) |
| 3 | Chasse aux lapins | Boucher | 150 | 5 lapins | non |
| 4 | Chasse aux lapins licorne | Boucher | 250 | 5 lapins licornes | non |
| 5 | Une ouïe Gobeline | Alchimiste | 380 | 5 oreilles de gobelin | non |
| 6 | Une odeur d'orc | Capitaine Jean-Claude | 850 | 5 peaux d'orc | non |
| 7 | Invasion de nuisibles | Fermiers | 50 | non chiffré | non |
| 8 | Des pioches pour les mineurs | Archéologue | 50 | 5 pioches | non |

- [ ] **QST-02** Statut 0 = disponible, 1 = acceptée. Aucun autre statut n'est jamais écrit : ni suivi, ni rendu, ni récompense (BUG-02).
- [ ] **QST-03** Le statut est écrit aussitôt dans `quests.json` (`Quest.java:64-83`), indépendamment de la sauvegarde.
- [ ] **QST-04** La quête 1 (`unique`) n'apparaît pas au tableau ; elle s'accepte avec O chez le Duc.
- [ ] **TAB-01** Tableau de quêtes au point (2496, 2205), en Ville (`Main.java:62` ; `45*49`, sans doute une faute pour `45*48` = 2160). F à moins de 70 px ouvre ou ferme.
- [ ] **TAB-02** `exclamation.png` (12×32, taille native) à (2515, 2269) si le joueur est à moins de 500 px (`Main.java:386-389`). Pas d'invite F.
- [ ] **TAB-03** Cadre 700×400 centré sur le joueur, fond noir, bordure blanche, titre « TABLEAU DE QUÊTES » (`Quest.java:176-312`). Liste des quêtes statut 0 non uniques, pas de 30 px, préfixe « -> ».
- [ ] **TAB-04** S = suivant, W = précédent, D = description, Entrée = accepter (`Quest.java:86-116, 232-237`). Détail : « Description : », retour à 280 px, « Auteur : … », « Récompenses : Astrales: N ». Bas : « APPUYEZ SUR ENTRÉE POUR ACCEPTER ».
- [ ] **JRN-01** Journal, touche G, partout (`Main.java:416-430`). Cadre 700×400, titre « QUÊTES EN COURS », quêtes de statut supérieur à 0, pas de 25 px (`QuestPlayer.java:64-244`).
- [ ] **JRN-02** W/S = naviguer, D = description (retour à 410 px), « Étapes : » si présentes (aucune donnée n'en a), « Astrales: N ». Bas : « APPUYEZ SUR "G" POUR FERMER ».

## 7. Inventaire, objets, boutique

- [ ] **INV-01** Touche E ouvre ou ferme, sauf si la boutique est ouverte (`PC:346-356`). Recharge `BDD/inventory.json` à chaque bascule.
- [ ] **INV-02** Six catégories : Armes, Tenue, Consommable, Outil, Objet de quête, Divers (`Inventory.java:31`).
- [ ] **INV-03** W/S = naviguer (catégories en boucle, objets sans boucle), D = entrer dans la liste, A = revenir, Espace = équiper ou retirer (`Inventory.java:273-396`). 11 lignes visibles, défilement.
- [ ] **INV-04** Affichage : « Inventaire » (échelle 1.5), `Nom (xQuantité)`, « <- » si équipé, puis « Nom : », « Description : », « Valeur : » si positive (`Inventory.java:130-262`). Cadre 700×400, trois colonnes séparées à x = 153 et 387, traits blancs de 2 px. Noir à 0.7 dans le code, opaque en pratique (BUG-23).
- [ ] **INV-05** Un emplacement par Tenue, Consommable et style d'arme (lance, épée, arc, bouclier, carquois) (`Inventory.java:42-48`). Équiper ne change **que** le drapeau `states` (BUG-12).
- [ ] **INV-06** Inventaire de départ livré : boeuf ×86 (Consommable, valeur 10), Pièce Astrale ×1760 (Divers, 0), Lance en ferite ×7 et Lance en acier ×5 (Armes, lance, 30).
- [ ] **INV-07** Monnaie = objet « Pièce Astrale » (`Inventory.java:401-438`), recréé avec la description « Blablabla » s'il manque. Pas d'affichage dédié dans le HUD.
- [ ] **INV-08** Les objets de quantité 0 sont retirés à l'écriture (`Inventory.java:114-116`).
- [ ] **SHP-01** Ouverture : F, joueur dans le carré x 1306-1354, y 1831-1879 (`PC:269-277, 361-367`). Il ne coïncide pas avec l'invite F du marchand (BUG-20).
- [ ] **SHP-02** Onglets : « ->Achat<- / Vente ». E = vers Vente (`Shop.java:370-377`), Q = retour vers Achat, F = fermer (`Vente.java:351-367`).
- [ ] **SHP-03** Navigation comme l'inventaire, 10 lignes visibles, Espace = acheter ou vendre un exemplaire. Titre « Magasin ». Stock illimité.
- [ ] **SHP-04** Achat si valeur ≤ argent (`Shop.java:347-363`). Refus sans message.
- [ ] **SHP-05** Vente au **prix d'achat plein**, si la valeur est positive.
- [ ] **SHP-06** Catalogue `BDD/shop.json`, 26 articles, quantité 1, description « Blablabla » :
  - Armes, 30 : Lance en ferite / acier / carbone ; Épée en fer / acier / carbone ; Arc en bois / fer / carbone ; Bouclier en bois / fer / carbone ; flèche en bois / fer / carbone (style carquois)
  - Tenue, 30 : Armure de fer, Armure en acier, Armure en carbone
  - Outil, 30 : Hache, Pioche
  - Consommable : Potion 25 ; boeuf, Porc, poulet 10
  - Divers : Divers 1 à 10, Divers 2 à 20
- [ ] **OBJ-01** Potion et nourriture ne soignent pas : aucun code de consommation. `assets/inventory.json` évoque « Potion de soin, Soigne 50 HP » (orphelin).
- [ ] **OBJ-02** Aucun coffre, aucun panneau interactif, aucun objet au sol dans le jeu lancé.

## 8. Carte Tiled (`assets/rpg-map.tmx`)

- [ ] **MAP-01** Orthogonale, 200×200 tuiles de 48×48, soit **9600×9600 px**, ordre `right-down`, Tiled 1.11, données CSV, non infinie. Aucune propriété personnalisée sur la carte, les calques ou les objets.
- [ ] **MAP-02** Calques de tuiles, du fond vers l'avant (`MapManager.java:19-41`) :

| # | Calque | Tuiles | Dont retournées | Rendu |
|---|---|---|---|---|
| 1 | sol-1 | 40000 | 3 | sous les personnages |
| 2 | sol-2 | 12929 | 1 | sous |
| 3 | sol-3 | 4499 | 34 | sous |
| 4 | mur-1 | 3019 | 0 | sous |
| 5 | mur-2 | 992 | 12 | sous |
| 6 | mur-3 | 273 | 29 | sous |
| 7 | deco-1 | 1781 | 23 | sous |
| 8 | deco-2 | 563 | 11 | sous |
| 9 | deco-3 | 2302 | 56 | **au-dessus** |
| 10 | toit-1 | 7670 | 23 | au-dessus |
| 11 | toit-2 | 4256 | 969 | au-dessus |
| 12 | toit-3 | 8582 | 135 | au-dessus (ombres `PM_Shadows` : 7554) |

Total : 86866 tuiles, dont 1296 retournées.

- [ ] **MAP-03** Les retournements combinent horizontal, vertical et **diagonal** (bits 31, 30, 29 du gid) : l'import doit gérer les rotations.
- [ ] **MAP-04** 37 tilesets externes en 48×48, sans marge ni espacement, tous utilisés, images présentes : 36 dans `Spritesheets/` et `Images/Epitech_Pixel.tsx`. Ni collision ni propriété par tuile.
- [ ] **MAP-05** Tuiles animées posées :

| Tileset | Animations | Tuiles posées | Frames | Durée par frame |
|---|---|---|---|---|
| A1_Liquids_And_Misc | 89 | 8911 | 3 | 400 ms ; ids 1630 à 1632 : 100 ms |
| A1_Liquids_And_Misc_Red | 10 | 172 | 3 | 400 ms |
| Decoration_Vegetation | 36 | 1641 | 4 (0,1,2,1) | 400 ms |
| Fantasy_Chimney | 12 | 82 | 8 | 100 ms |
| Decoration | 14 | 70 | 3 | 100 ms |
| Waterfall_Animation | 16 | 30 | 3 | 100 ms |
| Lamp | 1 | 18 | 3 | 100 ms |
| Waterwheel | 9 | 9 | 12 | 100 ms |
| Smith | 3 | 3 | 3 | 100 ms |

Les suites exactes sont dans les `.tsx`. Toutes les tuiles animées sont synchronisées.

- [ ] **MAP-06** Calque d'objets `collision` : 2334 objets sans nom ni rotation, soit 1791 rectangles, 470 ellipses, 73 polygones.
- [ ] **MAP-07** Les ellipses sont testées comme des **cercles** de rayon min(l, h)/2 (`CollisionManager.java:48-55`). 21 ne sont pas rondes.
- [ ] **MAP-08** 7 polygones sont concaves (ids 127, 129, 156, 162, 763, 1923, 2651) alors que le test suppose des convexes (BUG-19). Le rectangle id 1649 a une largeur nulle.
- [ ] **MAP-09** Calque `mob` (masqué) : 143 **points** ; nom = type, position = coin bas gauche du monstre. Répartition par zone :

| Zone | Contenu |
|---|---|
| Forêt | 14 goblin, 6 ogre, 1 orc, 24 rabbit, 1 rabbit-horned |
| Forêt Sanglante | 1 goblin, 4 ogre, 7 orc, 7 rabbit, 1 rabbit-horned |
| Montagne Ardente | 5 goblin, 21 ogre, 2 orc |
| Forêt Interdite | 4 lucas, 3 rabbit, 3 rabbit-horned |
| Plaine | 7 goblin, 12 rabbit |
| Champs | 14 rabbit |
| Petite Île | 3 goblin, 2 rabbit |
| Village | 1 rabbit |

- [ ] **MAP-10** Calque `zone` (masqué) : 13 polygones, 12 noms, dans cet ordre : Ville, Champs, Forêt Sanglante, Forêt Interdite, Port, Cimetière, Montagne Ardente, Île, Village, Forêt, Plaine, Petite Île, Champs. La première zone contenant le joueur l'emporte (`ZoneManager.java:65-72`). Elles ne servent qu'à la bannière.
- [ ] **MAP-11** Aucun changement de carte, porte ou intérieur. Rien ne borne la carte en dehors des objets de collision.
- [ ] **MAP-12** Accessibilité, simulée à pas de 12 px depuis l'apparition : tous les PNJ, le tableau et la boutique sont atteints ; la zone **Île** ne l'est pas ; le bord de carte non plus. Un passage très étroit a pu être manqué.

## 9. Caméra

- [ ] **CAM-01** Vue de 854×480 unités, **zoom 1**, `FitViewport` avec bandes noires (`Main.java:60-61, 140`). Environ 17.8 × 10 tuiles. En 1920×1080, un pixel de carte vaut 2.25 pixels écran.
- [ ] **CAM-02** Centrée sur le joueur à chaque frame, sans lissage, marge ni limite de carte (`Main.java:438-439`). Affectée en fin de frame : une frame de retard.

## 10. HUD, menus, intro, pause, polices

- [ ] **HUD-01** Repère HUD 1280×720 en `FitViewport`, origine en bas à gauche (`Main.java:96-97, 211-212`).
- [ ] **HUD-02** Jauge `UI/player_health_bar.png` à (132, 652), 180×20, largeur proportionnelle aux PV, puis cadre `UI/player_status.png` par-dessus à (0, 580), 332×140 (`PlayerUI.java:83-141`). Pas de chiffres.
- [ ] **HUD-03** Icône de l'outil 1 à (46, 636), 48×48 : `UI/icon/weapon/<id>-icon.png` (SW01, HB01, BO02) (`PlayerUI.java:109-174`).
- [ ] **HUD-04** Bannière de zone `UI/banner_hud.png` à (528, 608), 672×112, nom centré, police par défaut ×2, blanc ; 3 s prévues (`ZoneUI.java:35-127`, BUG-13).
- [ ] **UI-01** Police d'interface : police intégrée de libGDX (`lsans-15`, 15 px). `SinisterRegular.ttf` ne sert qu'au menu et à la pause ; elle contient les accents nécessaires.
- [ ] **UI-02** Dialogue, inventaire, boutique et quêtes sont dessinés en unités monde, autour du joueur.
- [ ] **INT-01** Intro : 152 images 1080×1080 `Anim/RPG_Empire_launching_animation/frame_0001` à `0152.png`, 30 i/s (5.07 s), centrées à taille native sur fond noir (`IntroScreen.java`). Son `Audio/introScreen.mp3` (5.1 s) à 0.1 s. Non passable.
- [ ] **MEN-01** Menu principal en pixels écran (`MainMenuScreen.java:60-129`) : titre « MENU PRINCIPAL » rouge 72 px à (577, 680) ; logo `Background/logo-rpg-empire.png` à (1050, 250), 550×500 ; options 48 px à x = 527, y = 530, 470, 410.
- [ ] **MEN-02** Options « Nouvelle Partie », « Charger la dernière partie », « Quitter le jeu ». Haut/bas en boucle, Entrée ; jaune = sélection, blanc sinon. Pas de souris.
- [ ] **MEN-03** « Nouvelle Partie » : la première Entrée affiche le champ de nom (400×60 à (577, 170), centré, « Entrez votre nom... »). Il faut **cliquer** dedans pour écrire, puis Entrée. Nom vide refusé sans message, aucune longueur maximale.
- [ ] **MEN-04** Sans sauvegarde : « Aucune sauvegarde trouvée » à y = 350.
- [ ] **PAU-01** Échap ouvre ou ferme (`Main.java:256-263`). « MENU PAUSE » rouge 72 px à (540, 500) ; « Reprendre », « Sauvegarder », « Quitter » 48 px à x = 540, y = 300, 220, 140 ; message à y = 60 (`PauseScreen.java`). Fond **entièrement noir**, le monde n'est pas dessiné (BUG-23).
- [ ] **PAU-02** Messages : « Partie sauvegardée ! », « Échec de la sauvegarde ». Quitter ferme le jeu, sans retour au menu ni confirmation.
- [ ] **PAU-03** Fermer la pause avec Échap ferme aussi le dialogue et le tableau de quêtes (`Main.java:393-425`), pas le journal ni l'inventaire.
- [ ] **PPT-01** Diaporama de soutenance : F dans le carré x 8300-8348, y 2530-2578 (donc **dès l'apparition**) affiche `PPT/1.png` à `6.png` en 1280×720. Espace = suivant (ferme après la 6e), Alt gauche = précédent, F = fermer (`InteractionImageManager.java`, `Main.java:202-208`).

## 11. Sons, sauvegarde, debug, ECS

- [ ] **SON-01** Seuls six sons sont joués : l'intro et les cinq sons d'attaque. Ni musique, ni ambiance, ni pas, ni impact, ni son d'interface, ni réglage de volume.
- [ ] **SAV-01** `savegame.dat`, un seul emplacement, sérialisation Java (`SaveManager.java`). Contenu : UUID, nom, X, Y, PV, PV max (`SaveData.java:8-13`). Uniquement depuis la pause.
- [ ] **SAV-02** Non sauvegardés : set d'armes, monstres tués, orientation. Inventaire et quêtes sont persistés à part, en continu (BUG-11).
- [ ] **SAV-03** Le chargement recrée le joueur et le HUD, mais pas les monstres (`Main.java:532-562`).
- [ ] **DBG-01** F1 bascule le mode debug (`Main.java:362-367`) : collisions en rouge, directions en jaune (50 px), hitboxes d'attaque en orange, textes blancs « X: Y: », « Name: », « Health: a/b », « ID: … Damage: … », « <nom> Health: a/b » (`DebugRenderer.java`).
- [ ] **DBG-02** En debug : P = +5 PV, O = -5 PV, sans déclencher la mort (`DebugRenderer.java:279-295`).
- [ ] **ECS-01** L'« ECS » se réduit à des dictionnaires de composants. Composants **actifs** : Position, Health, Collision (`component/`), Texture (PNJ). `MovementComponent` est attaché aux PNJ mais jamais lu. Aucun `system/*` n'est instancié. À ne pas reproduire tel quel.

## 12. Contrôles, récapitulatif

- [ ] **CTL-01**

| Touche (QWERTY) | Effet |
|---|---|
| W/A/S/D, flèches ; Maj | déplacement ; course |
| Clic gauche ; clic droit | attaque ; blocage |
| 1, 2, 3 | set d'armes |
| F | parler, tableau de quêtes, boutique, diaporama |
| E ; G | inventaire (ou Achat → Vente) ; journal |
| W/S, D, A, Espace, Entrée, Q | navigation dans les cadres |
| O / N | accepter / refuser en dialogue |
| Échap ; F1 | pause ; debug |

---

## 13. Bugs du code Java

**Majeurs**

- [ ] **BUG-01** Le jeu tourne derrière l'intro et le menu. Cause : `Main.render` met tout à jour puis dessine l'écran par-dessus (`Main.java:441-443`). Effet : naviguer aux flèches ou taper son nom déplace le joueur, clique, ouvre l'inventaire ; les monstres sont actifs. Attendu : monde inactif avant le début de partie.
- [ ] **BUG-02** Quêtes impossibles à terminer. Cause : aucun suivi, aucun statut au-delà de 1, `Rewards` seulement affiché. Attendu : progression, rendu, récompense.
- [ ] **BUG-03** Aucun butin. Cause : `Mob.onDeath` imprime `getDeathInfo` (`Mob.java:546-550`) ; `InventoryManager.saveItemToInventory` n'est jamais appelé et attend un autre format (tableau racine au lieu de `{"inventory": …}`). Attendu : objet ajouté à l'inventaire.
- [ ] **BUG-04** Un monstre au contact ne peut souvent pas attaquer. Cause : la portée est mesurée du coin du monstre au centre du joueur (`Mob.java:613-616`). Joueur à droite : au moins 63 px, hors de portée 50. Joueur au-dessus : au moins 96 px, hors de portée même pour Lucas (80). Effet : on tue sans risque en se plaçant au-dessus, ou à droite (sauf Lucas, portée 80). Attendu : distance entre centres ou entre boîtes, symétrique.
- [ ] **BUG-05** Recharge des monstres deux fois trop rapide. Cause : `updateAttackCooldowns` appelé deux fois par frame (`Mob.java:243, 259`). Effet : 1 s au lieu de 2 s ; Lucas frappe à 95 toutes les 0.5 s, mort en deux coups. Attendu : valeurs déclarées, à rééquilibrer.
- [ ] **BUG-06** Le blocage ne protège pas. Cause : `takeDamage` ignore l'état (`PC:833-841`). Attendu : réduction ou annulation des dégâts.
- [ ] **BUG-07** L'arc est inutile : dégâts 0, hitbox 0×0, aucun projectile. Attendu : flèche avec portée et dégâts.
- [ ] **BUG-08** Combo fragile. Cause : la fin d'attaque appelle `resetCombo` (`AttackingState.java:75-76`), donc le délai de 0.5 s ne joue jamais ; un troisième clic rapide vide la file (`PC:427-433, 493-497`) et annule le second coup, dont la recharge est déjà consommée. Attendu : second coup possible jusqu'à 0.5 s après le premier, clics en trop ignorés.
- [ ] **BUG-09** La touche O accepte la quête 1 depuis n'importe quel dialogue et à n'importe quelle réplique (`DialogueManager.java:110-114`). Attendu : seulement sur la question finale du Duc.
- [ ] **BUG-10** Murs invisibles à 500 px à gauche des 63 lapins bruns. Cause : boîte créée à `position.x - 500` (`Rabbit.java:55`), corrigée seulement au premier déplacement. Attendu : boîte sur le lapin.
- [ ] **BUG-11** « Nouvelle Partie » ne réinitialise rien. Cause : inventaire et quêtes sont écrits dans les fichiers de données livrés, versionnés dans git. Effet : argent et quêtes de la partie précédente conservés ; charger une sauvegarde ne les restaure pas. Attendu : données de départ en lecture seule, état complet dans la sauvegarde.
- [ ] **BUG-12** Équiper ou consommer n'a aucun effet : l'inventaire n'est pas relié à `toolSets` ni à la santé. Attendu : à définir (section 16).
- [ ] **BUG-15** Blocage total du jeu au tableau quand toutes ses quêtes sont acceptées. Cause : après acceptation l'index vaut -1, et la boucle `while (nextIndex != currentIndex)` ne se termine jamais (`Quest.java:119-142`). Déclencheur : W ou S. Attendu : aucune sélection.
- [ ] **BUG-16** Achat après vente annulé. Cause : `Vente` écrit le fichier sans recharger `Inventory.items` ; un achat ultérieur réécrit l'ancien état (`Inventory.java:410-437`, `Shop.java:353-360`). Effet : objets vendus rendus, gains perdus, tant que E n'a pas rechargé l'inventaire. Attendu : un seul modèle d'inventaire.
- [ ] **BUG-17** Intro pouvant rester bloquée sur la dernière image. Cause : test `currentFrameIndex == frames.size` strict (`IntroScreen.java:58`) ; une frame de plus de 33 ms peut sauter la valeur. Attendu : `>=`.

**Moyens et mineurs**

- [ ] **BUG-13** La bannière de zone ne disparaît pas. Cause : après 3 s le nom est vidé, donc la zone est jugée nouvelle à la frame suivante (`ZoneUI.java:91-106`). Effet : affichage permanent, avec un clignotement toutes les 3 s. Attendu : 3 s à l'entrée seulement.
- [ ] **BUG-14** Fuite du lapin cornu peu fiable. Cause : `isTileBlocked` reçoit des pixels au lieu de tuiles (`FleePathfindingStrategy.java:34, 40`), le test est toujours faux ; de plus il s'immobilise à moins de 20 px du joueur (`Mob.java:244`). Attendu : fuite vers une tuile libre, même au contact.
- [ ] **BUG-18** Attaque des monstres mal orientée. Cause : les sous-classes redéclarent `currentDirection` et ignorent `setDirectionTowardsPlayer`. Attendu : face au joueur.
- [ ] **BUG-19** Collisions fausses sur les polygones concaves et les ellipses non rondes (MAP-07, MAP-08). Attendu : formes exactes.
- [ ] **BUG-20** Zone de boutique décalée de l'invite. L'invite apparaît à moins de 70 px de (1265, 1831), l'ouverture exige le carré de SHP-01. Attendu : même zone.
- [ ] **BUG-21** Interaction mesurée depuis le coin bas gauche du PNJ : plus facile à gauche qu'à droite. Attendu : depuis ses pieds ou son centre.
- [ ] **BUG-22** Pas de tri en profondeur : le joueur passe toujours devant PNJ et monstres. Attendu : tri par Y.
- [ ] **BUG-23** Fonds « transparents » opaques. Cause : mélange alpha non activé pour `ShapeRenderer`. Attendu : voile semi-transparent.
- [ ] **BUG-24** Inventaire, boutique ou dialogue ouverts : on peut encore attaquer et changer d'arme, les monstres frappent ; W/S fait marcher sur place. Attendu : entrées de jeu coupées.
- [ ] **BUG-25** Boîte des monstres décalée par rapport à la tuile de l'A* : (+16, +24) pour 32×48, elle déborde sur la tuile du dessus. Effet : ils entrent dans les murs. Attendu : boîte aux pieds, testée contre la carte.
- [ ] **BUG-26** Tableau : W sans sélection saute la dernière quête (l'index -1 donne 6 sur 8) (`Quest.java:131`).
- [ ] **BUG-27** Icône d'exclamation dessinée deux fois quand le tableau est ouvert, à y+64 et y+48 (`Main.java:388`, `Quest.java:166`).
- [ ] **BUG-28** En debug, O retire 5 PV et accepte aussi la quête 1 si un dialogue est ouvert.
- [ ] **BUG-29** Fuites de ressources : texture du logo recréée à chaque frame du menu (`MainMenuScreen.java:103`), deux polices par frame en pause (`PauseScreen.java:78-81`), 152 images d'intro rechargées à l'entrée en jeu par `new GameScreen` (environ 700 Mo non compressés).
- [ ] **BUG-30** Menu et pause en pixels écran fixes, conçus pour 1920×1080 : mal placés ailleurs. Attendu : ancrages.
- [ ] **BUG-31** Le nom saisi n'atteint pas le joueur en cours, créé avant le menu avec un nom vide. Il n'est utilisé que par la sauvegarde ; le debug affiche un nom vide.
- [ ] **BUG-32** Dialogues lus par `new File("dialogues.json")` (`DialogueManager.java:130`) : hors du dossier `assets/`, ils sont introuvables et le jeu plante à la première discussion.
- [ ] **BUG-33** Monstres animés en course alors qu'ils sont arrêtés près du joueur, car leur chemin n'est pas vidé.

## 14. Code mort ou jamais atteint

À ne pas porter, sauf décision contraire.

- [ ] **MRT-01** `MainGame.java` : `new Main()` sans application, ne lance rien.
- [ ] **MRT-02** `screen/GameScreen.java` : instancié, mais seulement comme écran vide ; `create()` et `render()` ne sont jamais appelés. Ses valeurs (PV 90/100, position 4800,4800, « Hero ») sont sans effet.
- [ ] **MRT-03** Tout `system/` : Collision, Fight, Interaction, Inventory, Movement, Render, State.
- [ ] **MRT-04** Composants : Defense, Dialogue (vide), Healing, Inventory, Sign, State, Value, Weapon.
- [ ] **MRT-05** Entités : `Chest`, `HealthPotion`, `Sign`, `EntityFactory`. `Entity`, `EntityManager`, `MOB`, `Player` servent de classes de base.
- [ ] **MRT-06** `loader/*` (remplacé par `TmxMapLoader`) et `utils/Camera.java`.
- [ ] **MRT-07** `entity/player/Inventory/InventoryManager.java` et `entity/mob/MobItem.java`.
- [ ] **MRT-08** `entity/player/components/CollisionComponent.java` et `animations/Direction.java`. Les classes `Body/Hair/Hat/OutfitSpriteSheet` sont instanciées, mais vides.
- [ ] **MRT-09** Constructeur sans argument de `PlayerCharacter` (il lèverait une exception). Premier joueur 90/100 PV de `Main.create` (`Main.java:187-193`), remplacé aussitôt.
- [ ] **MRT-10** Variables sans PNJ : `pnj_grog`, `pnj_ethan`, `pnj_gork` (`Main.java:72`).

**Actif, malgré les apparences** : `PlayerCharacter` est le seul joueur ; Goblin, Orc, Ogre, Lucas, Rabbit et RabbitHorned (`entity/mob`) sont tous créés par `MobFactory` ; `Shop` et `Vente` sont tous deux utilisés.

## 15. Données utilisées et orphelines

- [ ] **DAT-01 Utilisées** : `rpg-map.tmx` et ses 37 tilesets, `dialogues.json`, `quests.json`, `BDD/constants.json`, `BDD/inventory.json`, `BDD/shop.json`, `Player/Player.json` (index de chemins), `SinisterRegular.ttf`, `exclamation.png`, `Images/F_Key.png`, `PPT/1-6.png`, `Background/logo-rpg-empire.png`, `Anim/`, `Audio/introScreen.mp3`, cinq sons d'arme. `uiskin.json` vient du jar gdx-tools, pas du dépôt.
- [ ] **DAT-02 JSON orphelins** : `assets/inventory.json` (doublon ancien), `field.json` (thème d'interface libGDX), `quest/SaveQuests.json` (copie de `quests.json`), `Sinister_Regular.fnt` (référencé par `field.json` seul).
- [ ] **DAT-03 Dialogue orphelin** : « Radagast » (2 répliques) ; image `PNJ/radagast.png` présente.
- [ ] **DAT-04 Sons orphelins** : `Deco/feu`, `Deco/forgeron`, `Menu/boom-cinematic-trailer`, `Weapon/HIT`, `ONE_PARRY`, `BO2`, `BOW_SHOOT1-`, `BOW_SHOOT1--`.
- [ ] **DAT-05 Images orphelines** : `player.png`, `red_cube.png`, `Images/QuestBoard.png`, `Player/Null.png` ; `PNJ/` : Choipeau, PNJ03, 05, 07, 08, 09, 11, 12, 14, ethan, jean-claude, pol-mattis, radagast ; `UI/` : item_slot, money_interface, player_armor_bar, icônes AP01 et HP01, icônes d'armes hors sets.
- [ ] **DAT-06 Animations de monstres orphelines** : `mobs/orc*/` death, hurt, walk, run_attack, walk_attack ; `Rabbit_Horned_Attack.png` ; `lucas/demon1.png`, `demon2.png`.
- [ ] **DAT-07 Tilesets hors carte** : Big_Drawbridge_Animated, Big_Misc, Big_Trees_Red, Diagonal_Water, Door_Fence, Fantasy_Chest, Fantasy_Door_Fence, Fantasy_Outside_A1, Fantasy_Outside_A2, Fantasy_Outside_B_Red, Fantasy_Switches, Flags_Banner, Gate_Wood1, Statue.

## 16. Décisions à prendre et points non déterminés

- [ ] **DEC-01** Quêtes : règles de progression et de rendu. Herbes de soin et oreilles de gobelin n'existent nulle part ; Théon, Boucher, Alchimiste, Capitaine Jean-Claude, Fermiers et Archéologue n'ont pas de PNJ.
- [ ] **DEC-02** Lien entre objets d'inventaire (lance, épée, arc…) et les trois sets d'armes. Effet des armures, potions et nourriture.
- [ ] **DEC-03** Arc (dégâts, portée, munitions) et blocage (réduction, durée).
- [ ] **DEC-04** Équilibrage après correction de BUG-04 et BUG-05, Lucas surtout (95 dégâts, vitesse 400 contre 300 pour la course du joueur).
- [ ] **DEC-05** Inventaire de départ : les 1760 pièces et 86 boeufs semblent être un reste de test.
- [ ] **DEC-06** Diaporama PPT, tuiles Epitech (calque mur-1, colonnes 168-175, lignes 53-54 depuis le bas) et monstre Lucas : à garder ou non.
- [ ] **DEC-07** Prix de revente, réapparition des monstres, pénalité de mort, contenu de la sauvegarde.
- [ ] **DEC-08** Accès à la zone Île, sans monstre ni PNJ.
- [ ] **DEC-09** Monstres figés hors écran : optimisation à garder ou comportement à changer.
- [ ] **NDT-01** Non vérifié en exécution : rendu exact des couleurs et polices, équilibre sonore, fréquence réelle de BUG-17, comportement précis des collisions sur les 7 polygones concaves.
- [ ] **NDT-02** Intention d'origine inconnue pour : `type` de quête (2 pour la quête 2, sinon 0, jamais lu), et la position du tableau (2205 ou 2160).

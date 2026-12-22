# Inventaire du jeu Java (référence du portage Unity)

Liste de contrôle établie par lecture du code et analyse par script des données. Le jeu n'a pas été lancé : les effets visuels sont déduits du code et de libGDX 1.13.0.

**Ce qu'aucune machine n'a vérifié.** Une case cochée veut dire « des tests ont réussi », pas « quelqu'un l'a vu ou joué ». Restent à la charge d'une personne, dans le jeu publié :
- **À l'oreille** : l'équilibre des sons, leur direction et le calage de l'intro. Les tests savent quel son part, quand et à quel volume, pas ce qu'on entend.
- **À l'œil** : le relief, l'eau, la nuit et les passages derrière un décor. L'image n'est mesurée que sur 12 vues, moins de 7 % de la carte.
- **À la main** : vraie souris, vraie manette, vrai clavier AZERTY, plein écran, Alt+Tab, fermeture de Windows. Les tests simulent ces gestes, surtout dans l'éditeur.
- **Le jeu Java en marche** : son code est rejoué par morceaux, jamais une partie entière. Ce qui n'a pas pu être déterminé est en NDT-01 et NDT-02.

Gestes et attendus : [à l'œil](validation-visuelle.md#à-vérifier-à-lœil), [à la main](validation-visuelle.md#à-vérifier-à-la-main).

**Conventions**
- Racine des sources : `core/src/main/java/com/empire/rpg/`. `PC` = `entity/player/PlayerCharacter.java`. `constants.json` = `assets/BDD/constants.json`.
- Unités : 1 unité monde = 1 pixel de carte. Axe Y vers le haut, origine en bas à gauche. Conversion depuis Tiled : `y_monde = 9600 - y_tiled - hauteur`.
- Cellules de spritesheet notées `[ligne, colonne]`, à partir de 0, ligne 0 en haut.
- Touches : libGDX lit la **position physique** QWERTY. `W/A/S/D` = Z/Q/S/D sur AZERTY ; `Q` = touche A sur AZERTY.
- `(BUG-xx)` renvoie à la section 13. Une case décrit le comportement Java ; s'il y a un renvoi, porter le comportement corrigé.
- Case cochée : des tests qui échoueraient si le point était cassé ont réussi dans l'éditeur Unity, sur l'arbre intégré du 22 décembre 2026. « Preuve » donne le commit et les tests ; les points cochés sans « Preuve » l'ont été sur `8d4e4640`. Les tests de tous les points cochés ont été relus sur la version finale : `4d0ac0b2`, puis `6e071fb6` pour ceux de la souris et le texte des dialogues, et `ab7479ae` pour les parcours longs, avec le même code de jeu. `animations.py verifier` (`unity/tools/sprites`) compare planches, durées et places aux fichiers du Java, hors de l'éditeur : il ne compte qu'avec un test réussi dans Unity. « Capture conforme » : écran photographié dans l'éditeur, sans écart de plus de 1 px avec l'image du Java (2,1 px pour les titres), d'après `comparer_interface.py` de `5a801f06`. Case vide : preuve absente, partielle ou pas encore passée, pas forcément un manque dans le jeu. Rien à porter pour JOU-21, ECS-01 et les sections 14 à 16. Les CHOIX ne se cochent pas : ils sont contrôlés avec les points qu'ils citent.
- Comparaison au Java joué (`unity/tools/comportement`) : les mêmes entrées, dans le vrai code Java puis dans le nôtre. 310 suites de gestes dans les menus et à la touche F (5 265 états), 423 essais du joueur et les essais des monstres : aucun écart sans numéro de BUG ou de CHOIX. Pour les monstres, seuls la vitesse, le repérage, les coups, le début de l'errance et la laisse sont comparés, pas les trajets (CHOIX-40, CHOIX-63). Fait hors de l'éditeur, donc sans effet sur les cases.
- « À vérifier à la main » : une partie du point échappe aux tests, et la case ne la couvre pas. Le geste et l'attendu sont dans `validation-visuelle.md`.

---

## 1. Lancement et boucle principale

- [ ] **SYS-01** Chaîne réelle : `Lwjgl3Launcher.main` → `new Main()` (`Lwjgl3Launcher.java:9-15`). Titre « RPG Empire », vsync, FPS max = fréquence écran + 1, plein écran à la résolution du bureau (`Lwjgl3Launcher.java:20-31`). Icônes `rpg-icon128/64/32/16.png`. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main).
- [x] **SYS-02** Répertoire de travail = `assets/` (`lwjgl3/build.gradle:50`). Sauvegarde, inventaire et quêtes y sont écrits.
- [x] **SYS-03** `Main.create` (`Main.java:126-247`) charge tout d'un coup : intro, carte, PNJ, quêtes, boutique, monstres, joueur, HUD. Pas d'écran de chargement. Preuve (`f3f855c8`, EditMode) : `SceneReferencesTests` (`Scene_SansScriptManquantNiChampVide`) ; `GameDatabaseTests` (`Definitions_CompletesPourLaSession`) ; en PlayMode : `GameStartTests` (`NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace`).
- [x] **SYS-04** Ordre d'une frame (`Main.java:251-443`) : effacement noir → Échap/pause (si pause visible : rendu pause puis `return`, donc monde figé) → calques bas → mise à jour joueur (si `canMove`) → test de mort → mise à jour monstres → collision joueur/monstres → sprites → calques hauts → invites F et dialogues → HUD → debug → inventaire → achat → vente → icône du tableau → quêtes → caméra → écran courant (intro ou menu, dessiné **par-dessus** le jeu qui tourne, BUG-01). Preuve (`4d0ac0b2`, EditMode) : `GameFlowTests` (`WorldAndInput_AreOff_WhilePausedOrBlocked`) ; `WorldSimulationTests` (`Monster_ReactsToTheStepThePlayerJustTook`) ; en PlayMode : `GameStartTests` (`NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace`) ; `GameWorldLoopTests` (`PartieEtCamera_SuiventLeJoueurDansLaMemeImage`) ; `DepthOrderRenderingTests` (`Character_IsBetweenLowerAndUpperLayers_OnAnyRelief`).
- [x] **SYS-05** Ordre des sprites (`Main.java:288-320`) : tous les monstres (ordre du calque `mob`), puis PNJ (Duc, Jean-Benoit, Damien, Morgane, Fostine, Pierre, Marie, Jean, Luc, Paul, Claude, Gaspard), puis joueur, puis barres de vie des monstres. Aucun tri en Y (BUG-22).
- [x] **SYS-06** `canMove()` ne bloque la mise à jour du joueur que si le journal (G) ou le tableau de quêtes est ouvert (`Main.java:447-449`). Les monstres continuent dans tous les cas, sauf pause. Preuve (`4d0ac0b2`, EditMode) : `GameFlowTests` (`WorldAndInput_AreOff_WhilePausedOrBlocked`) ; en PlayMode : `JourneyTests` (`BlockingScreens_FreezeTheWorld`) ; `GameStartTests` (`NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace`).

## 2. Joueur

### 2.1 Déplacement et collision
- [x] **JOU-01** Marche 150 px/s, course 300 px/s (`Constants.java:18-19`). Course = Maj gauche ou droite maintenue (`PC:289-292`). Pas d'endurance. Preuve (`4d0ac0b2`, EditMode) : `PlayerSimulationTests` (`OneSecond_CoversTheExpectedDistance`) ; `InputActionsFileTests` (`LaCourseEstSurLesDeuxMaj`) ; en PlayMode : `PlayerInputReaderTests` (`ChaqueMajFaitCourirTantQuElleEstTenue`) ; en PlayMode sur `6e071fb6` : `PlayerGestureTests` (`Keyboard_SpareKeysWork`).
- [x] **JOU-02** Touches W/A/S/D ou flèches (`PC:285-288`). Vecteur normalisé : la diagonale ne va pas plus vite (`PC:554-560`).
- [x] **JOU-03** Échelle 2 (`Main.java:578`). Position = **centre** du sprite 64×64 affiché en 128×128 (`Body.java:23-32`). Preuve (`f3f855c8`, EditMode) : `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.
- [x] **JOU-04** Hitbox 15×10, décalage (-7.5, -12), le tout ×2 : rectangle **30×20**, de x-15 à x+15 et de y-24 à y-4 (`Constants.java:23-26`, `PC:162-167`).
- [x] **JOU-05** Collision carte résolue axe par axe, X puis Y : on glisse le long des murs (`PC:573-607`). Preuve (`f3f855c8`, EditMode) : `PlayerMotionTests` (`Diagonal_SlidesAlongTheWall`, `Wall_StopsAtContact`, `Diagonal_GoesAroundATree`, `Diagonal_StopsFacingASlope`).
- [x] **JOU-06** Collision avec un monstre : retour à la position du début de frame, sans glissement (`CollisionHandler.java:21-26`, `PC:697-706`). Preuve (`4d0ac0b2`, EditMode) : `PlayerSimulationTests` (`Monster_StopsThePlayer_WhoSlidesAlongIt_NoFasterThanHeWalks`) ; en PlayMode : `GameWorldLoopTests` (`ChaqueCoup_ToucheUneSeuleFois`) (les monstres qui arrêtent le joueur sont ceux qu'il frappe, même liste).
- [x] **JOU-07** Aucun code ne gère de collision avec les PNJ, mais la carte pose un obstacle sous chacun des douze (calque `collision`, objets 14, 2955, 2956, 2958, 2960 à 2964 et 2968 à 2970) : le joueur est arrêté et doit les contourner. Preuve (`f3f855c8`, EditMode) : `NpcPassageTests` (`Player_IsStoppedByTheNpc`).
- [x] **JOU-08** Déplacement bloqué pendant une attaque, l'inventaire, l'achat, la vente et le diaporama PPT (`PC:522-536`). Un dialogue ne bloque pas. Preuve (`4d0ac0b2`, EditMode) : `PlayerCombatTests` (`AttackFreezesMovementThenGivesBackTheRestOfTheFrame`) ; `PlayerSimulationTests` (`OpenInterface_StopsThePlayer`) ; en PlayMode : `JourneyTests` (`BlockingScreens_FreezeTheWorld`).
- [x] **JOU-09** Point d'apparition et de réapparition (8300, 2530), au Port (`Main.java:572`). Emplacement libre de collision.
- [x] **JOU-10** PV 100/100 (`Main.java:571`). Pas de régénération.
- [x] **JOU-11** Mort à 0 PV : réinitialisation immédiate sans écran (`PC:833-850`, `Main.java:275-278, 467-490`). Joueur recréé à 100 PV au point d'apparition, set 1 équipé, **tous** les monstres rechargés. Argent, inventaire et quêtes conservés. Preuve (`4d0ac0b2`, EditMode) : `GameSessionTests` (`PlayerDeath_RespawnsAtPortAndKeepsProgress`) ; `SessionPlayerTests` (`Death_BringsThePlayerBackToThePort_EveryTime`) ; en PlayMode : `GameWorldLoopTests` (`MortEnPleinTir_RienNeSuitLeJoueurAuPort`) ; en PlayMode sur `ab7479ae`, dans la vraie carte : `JourneyTests` (`Death_BringsThePlayerBackToThePort`), essai instable : deux échecs avant cette réussite, le joueur automatique fuyant vers le gobelin.

### 2.2 États et orientation
- [x] **JOU-12** États : Standing, Walking, Running, Attacking (`entity/player/states/`). Un changement d'état consomme une frame sans déplacement.
- [ ] **JOU-13** Orientation en diagonale : gauche > droite > haut > bas (`PC:621-647`). À l'arrêt, dernière direction conservée. Départ : vers le bas (`PC:155`).

### 2.3 Animations
- [x] **JOU-14** Toutes les planches du joueur font 512×512, cellules 64×64, soit 8×8 (`Constants.java:29-30`, `SpriteSheet.java:23`). **Aucun miroir** : gauche et droite ont chacune leur ligne. Preuve (`f3f855c8`, EditMode) : `JavaAnimationsTests` (`Joueur`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.
- [x] **JOU-15** Table des animations (`constants.json`, clé `animations`). Preuve (`f3f855c8`, EditMode) : `JavaAnimationsTests` (`Joueur`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`. Détail :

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

- [x] **JOU-16** Une animation non bouclée reste sur sa dernière frame (`CustomAnimation.java:69-83`). Le temps repart à 0 à chaque changement d'état d'animation (`AnimationController.java:226-237`).
- [x] **JOU-17** Ordre de dessin, du fond vers l'avant : corps, tenue, cheveux, chapeau, outil 1, outil 2 (`Renderer.java:8-20`). Identique dans les quatre directions ; même position et même échelle pour tous. Preuve (`f3f855c8`, EditMode) : `SpriteCatalogTests` (`OutilsSeulementPendantLesAttaques`) ; `SpriteQuadLayoutTests` (`CalquesDeboutExactementSuperposesEtAuDessusDuSol`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.
- [x] **JOU-18** Les outils ne sont dessinés **que pendant une attaque** (`AnimationController.java:151-153`).
- [x] **JOU-19** Apparence fixe : corps `0bas_humn_v00`, tenue `1out_pfpn_v05`, cheveux `4har_bob1_v11`, chapeau `Player/Empty.png` (entièrement transparent). Aucune personnalisation, bien que le README l'annonce. Preuve (`f3f855c8`, EditMode) : `SpriteCatalogTests` (`OutilsSeulementPendantLesAttaques`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.
- [x] **JOU-20** Fichiers **réellement affichés** (22 PNG sur 2240 dans `assets/Player`, plus `Empty.png`). Preuve (`f3f855c8`, EditMode) : `SpriteCatalogTests` (`OutilsSeulementPendantLesAttaques`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`. Détail :
  - `Character_Base/char_a_p1/` : `char_a_p1_0bas_humn_v00`, `1out/char_a_p1_1out_pfpn_v05`, `4har/char_a_p1_4har_bob1_v11`
  - `Combat_One/char_a_pONE1/` et `Combat_One/char_a_pONE3/` : mêmes trois calques, plus `6tla/…_6tla_sw01_v01` et `7tlb/…_7tlb_sh01_v01`
  - `Combat_Pol/char_a_pPOL3/` : trois calques, plus `6tla/…_6tla_hb01_v01`
  - `Combat_Bow/char_a_pBOW3/` : trois calques, plus `6tla/…_6tla_bo02_v01` et `7tlb/…_7tlb_qv01_v01`
- [ ] **JOU-21** Chargés mais jamais affichés : pages P2-P4, ONE2, POL1-2, BOW1-2 et autres armes (AX01, MC01, SW02, SH02, SH03, SP01, SP02, BO01, BO03). `constants.json` référence 98 planches (86 fichiers distincts), toutes présentes.

## 3. Armes et combat du joueur

- [x] **CBT-01** Trois sets fixes, touches 1 / 2 / 3 de la rangée du haut (`PC:202-231, 299-305`) : **1** épée SW01 + bouclier SH01 (défaut) ; **2** hallebarde HB01, sans outil secondaire ; **3** arc BO02 + carquois QV01.
- [x] **CBT-02** Changer de set réinitialise le combo et interrompt l'attaque en cours (`PC:375-385`).
- [x] **CBT-03** Attaques (`constants.json`, clé `attacks`) :

| Id | Nom | Durée | Dégâts | Recharge | Hitbox l × h |
|---|---|---|---|---|---|
| ONE_SLASH1 | Fente tranchante droite | 0.3 s | 10 | 1.0 s | 80×40 |
| ONE_SLASH2 | Fente tranchante gauche | 0.3 s | 10 | 1.0 s | 80×40 |
| ONE_DODGE | Blocage | 0.3 s | 0 | 1.0 s | 50×25 |
| POL_SLASH1 | Coup tranchante | 0.3 s | 15 | 1.0 s | 150×50 |
| BOW_SHOOT1 | Tir à l'arc | 1.08 s | 0 | 2.2 s | 0×0 |

- [x] **CBT-04** Outils définis (`constants.json`, clé `tools`) : AX01 Hache de guerre, MC01 Marteau de guerre, SW01 Epée, SW02 Epée lourde (ONE_SLASH1 puis ONE_SLASH2) ; SH01/SH02/SH03 Bouclier basique/moyen/lourd (ONE_DODGE) ; HB01 Hallebarde (POL_SLASH1) ; BO02 Arc basique (BOW_SHOOT1) ; QV01 Carquois basique (aucune attaque). Seuls SW01, SH01, HB01, BO02 et QV01 sont utilisables.
- [x] **CBT-05** Clic gauche = attaque de l'outil 1, avec file d'attente pendant une attaque (`PC:308-315, 397-424`). La recharge part à la **mise en file**.
- [x] **CBT-06** Combo épée : SLASH1 puis SLASH2. Délai prévu 0.5 s (`PC:81`), en pratique inopérant (BUG-08).
- [x] **CBT-07** Clic droit = première attaque de l'outil 2, refusée pendant une attaque (`PC:318-342`). Set 1 : blocage. Set 2 : rien. Set 3 : rien.
- [x] **CBT-08** Hitbox orientée (`AttackingState.java:99-150`) : rectangle partant du bord de la hitbox du joueur, `h` vers l'avant, `l` centré en travers. Calculée une fois au début. L'origine est le centre de la hitbox (x, y-14), décalé de 10 px en haut/bas ou 15 px à gauche/droite.
- [x] **CBT-09** Les dégâts s'appliquent dès la première frame et pendant toute l'attaque, une fois par monstre et par attaque ; plusieurs monstres peuvent être touchés (`AttackingState.java:157-185`).
- [x] **CBT-10** Pas de recul, d'invulnérabilité, de critique ni d'effet visuel de coup, côté joueur comme côté monstres. Preuve (`f3f855c8`, EditMode) : `MonsterCombatTests` (`TwoHitsInTheSameFrame_BothHurtThePlayer_WithoutMovingHim`, `TwoHitsInTheSameFrame_BothHurtTheMonster_WithoutMovingIt`, `HundredHits_GivenOrTaken_AllDealTheSameDamage`) ; `PlayerSimulationTests` (`TenHitsInOneSecond_FlashTwice_ButAllHurt`).
- [x] **CBT-11** Défense : purement visuelle et sonore, aucune réduction de dégâts (BUG-06).
- [x] **CBT-12** Arc : animation et son seulement, ni flèche ni dégâts (BUG-07).
- [ ] **CBT-13** Son au début de chaque attaque : `Audio/SFX/Weapon/<id>.mp3`, volume 1 (`SoundManager.java:14-22`). Durées : SLASH1 0.29 s, SLASH2 0.27 s, DODGE 0.70 s, POL 0.48 s, BOW 0.98 s.

## 4. Monstres

### 4.1 Statistiques

- [x] **MOB-01** Types créés par `MobFactory.java:21-43` d'après le **nom** de l'objet Tiled, sans tenir compte de la casse :

| Nom Tiled | Nom affiché | PV | Vitesse | Dégâts | Recharge déclarée | Durée | Portée | Hitbox attaque | Présents |
|---|---|---|---|---|---|---|---|---|---|
| `goblin` | Goblin | 50 | 150 | 10 | 2 s | 0.5 s | 50 | 80×80 | 30 |
| `ogre` | Ogre | 60 | 250 | 15 | 2 s | 0.5 s | 50 | 80×80 | 31 |
| `orc` | Orc | 70 | 350 | 20 | 2 s | 0.5 s | 50 | 80×80 | 10 |
| `lucas` | Lucas | 200 | 400 | 95 | 1 s | 0.5 s | 80 | 80×80 | 4 |
| `rabbit` | Lapin | 40 | 250 | – | – | – | – | – | 63 |
| `rabbit-horned` | Lapin Cornu | 40 | 350 | – | – | – | – | – | 5 |

Références : `Goblin.java:44-75`, `Ogre.java:41-72`, `Orc.java:41-72`, `Lucas.java:44-75`, `Rabbit.java:36-55`, `RabbitHorned.java:36-55`. La recharge effective est divisée par deux (BUG-05).

- [x] **MOB-02** Boîte de collision : 32×48 (lapins 32×32). Après le premier déplacement, son coin bas gauche est à position + (16, 24), lapins + (16, 16) (`Mob.java:398-403`). Avant : à la position exacte, sauf lapin brun (BUG-10).
- [x] **MOB-03** Dessin : échelle 2, coin bas gauche à position + décalage (`Main.java:292-298`). Orcs, ogres, gobelins, Lucas : 128×128, décalage (-30, -30). Lapins : 256×256, décalage (-95, -80). Preuve (`f3f855c8`, EditMode) : `MonsterVisualTests` (`System_ConvertsJavaPointsToFeetOnce`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.

### 4.2 Animations (aucun miroir)
- [x] **MOB-04** Gobelin = `mobs/orc1`, Ogre = `mobs/orc2`, Orc = `mobs/orc3`. Cellules 64×64, lignes bas 0, haut 1, gauche 2, droite 3. `idle_full` 4 frames à 0.1 s ; `run_full` 8 frames à 0.05 s ; `attack_full` 8 frames à 0.05 s (`Goblin.java:80-126`). Preuve (`f3f855c8`, EditMode) : `JavaAnimationsTests` (`GobelinOgreEtOrc`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.
- [x] **MOB-05** Lucas = `mobs/lucas/lucas.png` (512×512, 64×64) (`Lucas.java:80-126`) : repos lignes bas 0, haut 1, droite 2, gauche 3, colonnes 0-1 à 0.5 s ; course lignes bas 4, haut 5, droite 6, gauche 7, colonnes 0,1,3,3,4,5 à 0.083 s (la 3 est doublée, la 2 sautée) ; attaque lignes 0 à 3, colonnes 2 à 7 à 0.083 s. Preuve (`f3f855c8`, EditMode) : `JavaAnimationsTests` (`Lucas`) ; `SpriteCatalogTests` (`CourseDeLucasSansImageDoublee`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.
- [x] **MOB-06** Lapins : cellules **128×128**, lignes bas 0, gauche 1, droite 2, haut 3. Repos 4 frames à 0.1 s, course 6 frames à 0.05 s (`Rabbit.java:60-80`). Fichiers `Rabbit_Brown_Idle/Move.png`, `Rabbit_Horned_Idle/Move.png`. Preuve (`f3f855c8`, EditMode) : `JavaAnimationsTests` (`Lapins`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.
- [x] **MOB-07** Choix : attaque si en attaque, course si chemin en cours, repos sinon (`Goblin.java:137-210`). Toutes bouclent. Preuve (`4d0ac0b2`, EditMode) : `MonsterVisualTests` (`Clip_FollowsWhatTheMonsterDoes`, `Clips_Loop`) ; en PlayMode : `MonsterSpriteTests` (`Clip_ShowsItsOwnImages`).

### 4.3 IA
- [x] **MOB-08** Un monstre n'agit que si sa position est dans le cadre caméra 854×480 (`Mob.java:210, 323-338`). Hors écran, il est figé. Le gel vaut aussi pendant le retour : le monstre reste où il est et finit de rentrer quand le cadre revient (`Mob.java:210`). Preuve (`f3f855c8`, EditMode) : `MonsterTests` (`IsFrozenOutsideTheActiveArea`, `IsFrozenAboveAndBelowTheActiveArea`, `OffScreenAGonePlayerNoLongerKeepsItAwake`, `ProvokedOffScreenItComesUpToItsLeash`).
- [x] **MOB-09** Aggro si le joueur est à 300 px ou moins (`Mob.java:34, 312-320`). Au-delà, errance. Preuve (`f3f855c8`, EditMode) : `MonsterTests` (`SpotsThePlayerAtTheSameDistanceFromEverySide`, `AggroHasHysteresis`, `HitFromAfarItComesForThePlayer`, `ProvocationEndsWhereTheWayToAGonePlayerDoes`, `ProvokedItWaitsForANearbyPlayerOutOfReach`).
- [x] **MOB-10** Au-delà de 500 px de son apparition : retour, prioritaire sur l'aggro (`Mob.java:221-232`). Sous 500 px, le retour n'est plus prioritaire, mais le chemin commencé se poursuit jusqu'au point d'apparition, sauf contact avec le joueur ou blocage (`Mob.java:246-256`).
- [x] **MOB-11** Errance : attente 2 s, puis cible aléatoire de ±5 tuiles par axe, distance maximale 240 px, tuile libre, 10 essais (`RandomPathfindingStrategy.java:14-60`).
- [x] **MOB-12** Gobelin, Ogre, Orc et Lucas poursuivent le joueur. Lapin : errance même quand le joueur est proche. Lapin cornu : fuite. Preuve (`f3f855c8`, EditMode) : `MonsterTests` (`ChaseTracksAMovingPlayer`, `HitFromAfarItComesForThePlayer`, `RabbitIgnoresThePlayer`, `HitBrownRabbitKeepsWandering`, `HornedRabbitRunsAway`, `HitFromAfarTheHornedRabbitRunsAwayUpToItsLeash`, `ProvocationEndsWhereTheWayToAGonePlayerDoes`).
- [x] **MOB-13** Fuite : cible à 288 px à l'opposé du joueur ; sinon rotation de 45°, 8 essais (`FleePathfindingStrategy.java:13-43`, BUG-14).
- [x] **MOB-14** A* sur grille de 48 px, 4 directions, coût 1, rayon maximal 6 tuiles, tuile bloquée si elle touche un objet de `collision` (`Pathfinding.java:18-157`). Points de passage = **coin bas gauche** des tuiles, tuile de départ comprise. Heuristique octile ×48, donc non admissible. `smoothPath` n'en garde que les deux premiers points et le dernier (`Mob.java:462-494`). En errance, la fin se fait donc en ligne droite. En poursuite, non : le chemin est recalculé à chaque tuile (BUG-38).
- [x] **MOB-15** Retour : ligne droite découpée tous les 288 px, un A* par segment (`GoToPathfindingStrategy.java:14-65`). Preuve (`f3f855c8`, EditMode) : `MonsterTests` (`ReturnGoesAroundObstacles`) ; `MonsterCrowdTests` (`ReturningMonster_ComesHomeFromBehindAWall`).
- [x] **MOB-16** Le chemin n'est recalculé qu'une fois vide ou bloqué (`Mob.java:250-255`), donc un point trop tôt (BUG-38) : pendant un trajet, le monstre vise l'ancienne position du joueur.
- [x] **MOB-17** Arrêt quand l'écart entre boîtes est inférieur à 20 px, puis tentative d'attaque (`Mob.java:235-262`). L'écart est calculé sur les coins, non les centres (`Mob.java:184-192`).
- [x] **MOB-18** Attaque si la distance entre **positions** est inférieure ou égale à la portée (`Mob.java:613-616`, BUG-04). Dégâts une fois par attaque, dès la première frame de recouvrement ; hitbox centrée sur la boîte du monstre (`Mob.java:641-729`).
- [x] **MOB-19** Contact joueur ou autre monstre : retour à la position précédente ; répulsion de 5 ou 10 px/s entre monstres (`Mob.java:293-308, 420-446`). Les monstres ne testent pas la collision avec la carte en marchant.
  - Limite connue, gardée : un orc gêné par deux ogres. Si les ogres tiennent déjà la place, il peut glisser contre eux, à portée du joueur, sans frapper : vu une fois, pendant 12 s, dans un parcours joué hors d'Unity, jamais reproduit depuis. Mesure hors d'Unity (code de `8e53c9fb`), joueur immobile, deux ogres et un orc qui arrivent ensemble, 36 essais de 30 s : dans le Java, l'orc ne frappe que dans 2 essais (BUG-04, BUG-38) ; dans le portage, il frappe dans les 36, entre 0,6 et 1,6 s. Coups lancés sur le joueur en 30 s, tous monstres : 12,2 en moyenne dans le Java (0 à 30), 44,6 dans le portage (30 à 45). Une correction ajouterait donc des coups là où le portage en donne déjà plus que le Java.
- [x] **MOB-20** Mort : disparition immédiate, sans animation ni son (`AttackingState.java:180-185, 207-215`). Pas de réapparition, sauf mort du joueur ou relance. Preuve (`f3f855c8`, EditMode) : `MonsterTests` (`RespawnsAfterTheDelayOnceOffScreen`, `DoesNotRespawnBeforeTheDelay`) ; `MonsterVisualTests` (`Death_DisappearsTwice_ThenForGoodAfterTheSameTime`) ; en PlayMode : `MonsterSpriteTests` (`Sprite_IsOffThenPlacedOnThePixelGridAtGroundHeight`) ; `GameWorldLoopTests` (`MortEnPleinTir_RienNeSuitLeJoueurAuPort`) ; `GameStartTests` (`NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace`).

### 4.4 Butin et barre de vie
- [x] **MOB-21** Butin déclaré, quantité 1, type `divers`, **seulement imprimé en console** (BUG-03). Preuve (`f3f855c8`, EditMode) : `MonsterCatalogTests` (`EveryMonsterAlwaysDropsItsSkin`) ; `GameDatabaseTests` (`Peaux_NomDescriptionEtCategorie`) ; en PlayMode : `MonsterLootTests` (`GoblinEar_DropsEveryOtherTime`, `MonsterKilledBySword_DropsOnlyItsSkin`). Détail :
  - Gobelin : « Peau de Gobelin », « Peau de gobelin, un ingrédient commun. »
  - Ogre : « Peau d'Ogre », « Peau d'ogre, un ingrédient précieux. »
  - Orc : « Peau d'Orc », « Peau d'orc, un ingrédient rare. »
  - Lucas : « Peau de Lucas », « Peau de Lucas, un matériau aussi rare que lugubre. »
  - Lapin : « Peau de Lapin », « Peau de lapin, un ingrédient bon marché. »
  - Lapin cornu : « Peau de Lapin Horned », « Peau de lapin avec des cornes, un ingrédient très rare. »
- [ ] **MOB-22** Barre de vie toujours visible, même pleine (`MobUI.java:38-118`). Fond `UI/enemy_health.png` 52.5×16.5 à position + (8.25, 80). Jauge `UI/enemy_health_bar.png` 31.5×6 à position + (24.125, 85), largeur proportionnelle aux PV. Dessinée sous les calques hauts.

## 5. PNJ et dialogues

- [x] **PNJ-01** Douze PNJ immobiles, sans animation ; leur collision vient de la carte (JOU-07). Région 48×48 en haut à gauche de l'image, échelle 2, soit 96×96 ; position = **coin bas gauche** (`Main.java:152-163, 639-645`, `PNJ.java:78-91`). Le personnage tient entier dans cette région, de face. Preuve (`f3f855c8`, EditMode) : `DialogueDataTests` (`Npc_ReprendLInventaire`) ; `WorldViewsTests` (`Pnj_ImageALaPlaceDuJeuJava`) ; `CharacterSpriteRenderingTests` (`ChaqueImageRendueEgaleLArt`) ; contre les sources du Java : `animations.py verifier`.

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

- [x] **PNJ-02** Interaction : F à moins de 70 px entre la position du joueur et le **coin** du PNJ (`Main.java:76, 336-346`, BUG-21). Refaire F reprend au début.
- [x] **PNJ-03** Invite `Images/F_Key.png` en 24×24 à PNJ + (52, 78), marchand compris, au-dessus des toits (`Main.java:328-341`). Preuve (`f3f855c8`, EditMode) : `InteractionPlacesTests` (`Invite_AuDessusDuPnj_En26Pixels`) ; `WorldViewsTests` (`Repere_CacheAuDepart_PuisDevantLesCalquesDuHaut`) ; `InteractionsRootTests` (`EcranBloquant_CacheLInvite_IgnoreF_EtArreteLaRepousse`).
- [x] **DIA-01** Textes à reprendre tels quels de `assets/dialogues.json`. Clé = nom du PNJ, affiché brut : « Duc_Michel : » avec le tiret bas.
- [x] **DIA-02** Cadre 450×125, à joueur + (-225, -200), en unités monde ; fond noir opaque, bordure blanche (`DialogueManager.java:138-151`). Il suit le joueur. Preuve (`f3f855c8`, EditMode) : `JavaScreensTests` (`Box_IsWhereTheOriginalDrawsIt`, `Background_IsOpaqueBlack`) ; captures de `49f07e34`, textes à 2,8 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **DIA-03** Nom à (10, hauteur-10) ; texte à partir de hauteur-40, interligne 20, retour à la ligne à 430 px (`DialogueManager.java:208-229`). Preuve (`4d0ac0b2`, EditMode) : `WindowTextTests` (`Text_IsCutWhereTheJavaGameCutsIt`) ; sur `6e071fb6` : `JavaScreensTests` (`DialogueText_IsWhereTheOriginalDrawsIt`) ; captures de `49f07e34`, textes à 2,4 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **DIA-04** Entrée = réplique suivante, ferme après la dernière. O = accepter, N = fermer (`DialogueManager.java:110-117, 162-168`). O et N agissent à toute réplique et chez tout PNJ (BUG-09). Preuve (`4d0ac0b2`, EditMode) : `ConversationTests` (`Advance_PasseLesRepliquesPuisFerme`) ; `DialoguePresenterTests` (`Refuse_NotifiesAndCloses`, `RepeatedAccept_AcceptsOnceAndCloses`) ; `SingleDeviceTests` (`Dialogue_AdvancesThenAnswers`) ; en PlayMode sur `6e071fb6` : `PlayerGestureTests` (`Mouse_AnswersTheDuke`).

## 6. Quêtes

- [x] **QST-01** Huit quêtes dans `assets/quests.json` (JSON libGDX non strict ; descriptions à y reprendre) :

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

- [x] **QST-02** Statut 0 = disponible, 1 = acceptée. Aucun autre statut n'est jamais écrit : ni suivi, ni rendu, ni récompense (BUG-02). Preuve (`4d0ac0b2`, EditMode) : `QuestJournalTests` (`ItemQuest_FullCycle`, `KillQuest_FullCycle`, `TurnIn_RepeatableQuest_ReopensFromZero`) ; `SaveRoundTripTests` (`QuestReward_CannotBePaidTwice_ByLoading`) ; en PlayMode : `BoardQuestJourneyTests` (`Quest5_IsPlayableToItsReward`, `Quest6_IsPlayableToItsReward`) ; en PlayMode sur `ab7479ae` : `JourneyTests` (`GoblinQuest_IsPlayableToItsReward`) ; `BoardQuestJourneyTests` (`Quest2_IsPlayableToItsReward`, `Quests3And7_ArePlayableToTheirRewards`, `Quest4_IsPlayableToItsReward`, `Quest8_IsPlayableToItsReward`) ; `QuestJourneyTests` (`QuestSteps_AreAnnouncedAndListedInTheJournal`).
- [x] **QST-03** Le statut est écrit aussitôt dans `quests.json` (`Quest.java:64-83`), indépendamment de la sauvegarde.
- [x] **QST-04** La quête 1 (`unique`) n'apparaît pas au tableau ; elle s'accepte avec O chez le Duc.
- [x] **TAB-01** Tableau de quêtes au point (2496, 2205), en Ville (`Main.java:62` ; `45*49`, sans doute une faute pour `45*48` = 2160). F à moins de 70 px ouvre ou ferme.
- [x] **TAB-02** `exclamation.png` (12×32, taille native) à (2515, 2269) si le joueur est à moins de 500 px (`Main.java:386-389`). Pas d'invite F. Preuve (`f3f855c8`, EditMode) : `InteractionPlacesTests` (`PointDExclamation_MemesPixelsAuMemeEndroitQueLeJeuJava`, `PointDExclamation_VisibleAMoinsDe500Pixels`) ; `QuestBoardMarkerTests` (`Tableau_NAQuUnPointDExclamation`).
- [x] **TAB-03** Cadre 700×400 centré sur le joueur, fond noir, bordure blanche, titre « TABLEAU DE QUÊTES » (`Quest.java:176-312`). Liste des quêtes statut 0 non uniques, pas de 30 px, préfixe « -> ». Preuve (`f3f855c8`, EditMode) : `QuestBoardPresenterTests` (`Board_ListsOnlyAvailableAndReadyBoardQuests`) ; `WindowTextTests` (`SelectedLine_StartsWithAnArrow`) ; captures de `49f07e34`, textes à 2,3 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **TAB-04** S = suivant, W = précédent, D = description, Entrée = accepter (`Quest.java:86-116, 232-237`). Détail : « Description : », retour à 280 px, « Auteur : … », « Récompenses : Astrales: N ». Bas : « APPUYEZ SUR ENTRÉE POUR ACCEPTER ». Preuve (`f3f855c8`, EditMode) : `QuestBoardPresenterTests` (`Keys_SelectConfirmAndClose`) ; `SingleDeviceTests` (`QuestBoard_OpensWithoutSelection_ThenAcceptsAndTurnsIn`) ; captures de `49f07e34`, textes à 3,2 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **JRN-01** Journal, touche G, partout (`Main.java:416-430`). Cadre 700×400, titre « QUÊTES EN COURS », quêtes de statut supérieur à 0, pas de 25 px (`QuestPlayer.java:64-244`). Preuve (`f3f855c8`, EditMode) : `QuestJournalPresenterTests` (`Journal_ListsQuestsInProgress_NpcQuestsIncluded`, `JournalKey_ClosesTheJournal`) ; `WindowTextTests` (`SelectedLine_StartsWithAnArrow`) ; captures de `49f07e34`, textes à 1,8 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **JRN-02** W/S = naviguer, D = description (retour à 410 px), « Étapes : » si présentes (aucune donnée n'en a), « Astrales: N ». Bas : « APPUYEZ SUR "G" POUR FERMER ». Preuve (`f3f855c8`, EditMode) : `SingleDeviceTests` (`Journal_ShowsAndHidesTheDetail`) ; captures de `49f07e34`, textes à 3,2 px au plus de leur place du Java, écart accepté (CHOIX-79).

## 7. Inventaire, objets, boutique

- [x] **INV-01** Touche E ouvre ou ferme, sauf si la boutique est ouverte (`PC:346-356`). Recharge `BDD/inventory.json` à chaque bascule.
- [x] **INV-02** Six catégories : Armes, Tenue, Consommable, Outil, Objet de quête, Divers (`Inventory.java:31`).
- [x] **INV-03** W/S = naviguer (catégories en boucle, objets sans boucle), D = entrer dans la liste, A = revenir, Espace = équiper ou retirer (`Inventory.java:273-396`). 11 lignes visibles, défilement. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Preuve (`4d0ac0b2`, EditMode) : `InventoryPresenterTests` (`Categories_WrapInBothDirections`, `Items_StopAtBothEnds`, `List_ScrollsAfterElevenRows`, `Activate_TogglesEquipment`, `Left_ReturnsToCategories`, `Space_ActivatesLikeEnter`) ; en PlayMode sur `6e071fb6` : `PlayerGestureTests` (`Mouse_UsesAndEquipsItems`).
- [x] **INV-04** Affichage : « Inventaire » (échelle 1.5), `Nom (xQuantité)`, « <- » si équipé, puis « Nom : », « Description : », « Valeur : » si positive (`Inventory.java:130-262`). Cadre 700×400, trois colonnes séparées à x = 153 et 387, traits blancs de 2 px. Noir à 0.7 dans le code, opaque en pratique (BUG-23). Preuve (`f3f855c8`, EditMode) : `InventoryPresenterTests` (`Row_ShowsQuantityAndEquippedState`) ; `WindowTextTests` (`SelectedLine_StartsWithAnArrow`) ; captures de `49f07e34`, textes à 2,3 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **INV-05** Un emplacement par Tenue, Consommable et style d'arme (lance, épée, arc, bouclier, carquois) (`Inventory.java:42-48`). Équiper ne change **que** le drapeau `states` (BUG-12).
- [x] **INV-06** Inventaire de départ livré : boeuf ×86 (Consommable, valeur 10), Pièce Astrale ×1760 (Divers, 0), Lance en ferite ×7 et Lance en acier ×5 (Armes, lance, 30).
- [x] **INV-07** Monnaie = objet « Pièce Astrale » (`Inventory.java:401-438`), recréé avec la description « Blablabla » s'il manque. Pas d'affichage dédié dans le HUD. Preuve (`f3f855c8`, EditMode) : `InventoryTests` (`MoneyIsTheAstralCoinItem`) ; `CatalogScreenViewTests` (`OpenInventory_ShowsTheCoins`) ; `GameDatabaseTests` (`PieceAstrale_DecriteEnToutesLettres`).
- [x] **INV-08** Les objets de quantité 0 sont retirés à l'écriture (`Inventory.java:114-116`).
- [x] **SHP-01** Ouverture : F, joueur dans le carré x 1306-1354, y 1831-1879 (`PC:269-277, 361-367`). Il ne coïncide pas avec l'invite F du marchand (BUG-20).
- [x] **SHP-02** Onglets : « ->Achat<- / Vente ». E = vers Vente (`Shop.java:370-377`), Q = retour vers Achat, F = fermer (`Vente.java:351-367`). Preuve (`f3f855c8`, EditMode) : `ShopPresenterTests` (`Tabs_FollowSellAndBuyKeys`) ; `ScreenRouterTests` (`Merchant_OpensShop_AndSameKeyClosesIt`) ; captures de `49f07e34`, textes à 2,3 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **SHP-03** Navigation comme l'inventaire, 10 lignes visibles, Espace = acheter ou vendre un exemplaire. Titre « Magasin ». Stock illimité. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Preuve (`4d0ac0b2`, EditMode) : `ItemShopTests` (`StockIsUnlimited`) ; `ShopPresenterTests` (`Buy_SpendsCoins`, `Sell_ShowsAndPaysResalePrice`) ; `JavaScreensTests` (`Title_IsTheOriginalText`) ; `SingleDeviceTests` (`Shop_BuysThenSells`) ; en PlayMode sur `6e071fb6` : `PlayerGestureTests` (`Mouse_BuysThenSells`).
- [x] **SHP-04** Achat si valeur ≤ argent (`Shop.java:347-363`). Refus sans message.
- [x] **SHP-05** Vente au **prix d'achat plein**, si la valeur est positive.
- [x] **SHP-06** Catalogue `BDD/shop.json`, 26 articles, quantité 1, description « Blablabla ». Preuve (`4d0ac0b2`, EditMode) : `JavaShopCatalogTests` (`Shop_SellsTheItemsOfTheOriginal`) ; `GameDatabaseTests` (`Boutique_ChaqueArticleMontreSaDescription`) ; `CatalogScreenViewTests` (`SelectedArticle_ShowsItsDescription`). Détail :
  - Armes, 30 : Lance en ferite / acier / carbone ; Épée en fer / acier / carbone ; Arc en bois / fer / carbone ; Bouclier en bois / fer / carbone ; flèche en bois / fer / carbone (style carquois)
  - Tenue, 30 : Armure de fer, Armure en acier, Armure en carbone
  - Outil, 30 : Hache, Pioche
  - Consommable : Potion 25 ; boeuf, Porc, poulet 10
  - Divers : Divers 1 à 10, Divers 2 à 20
- [x] **OBJ-01** Potion et nourriture ne soignent pas : aucun code de consommation. `assets/inventory.json` évoque « Potion de soin, Soigne 50 HP » (orphelin).
- [x] **OBJ-02** Aucun coffre, aucun panneau interactif, aucun objet au sol dans le jeu lancé.

## 8. Carte Tiled (`assets/rpg-map.tmx`)

- [x] **MAP-01** Orthogonale, 200×200 tuiles de 48×48, soit **9600×9600 px**, ordre `right-down`, Tiled 1.11, données CSV, non infinie. Aucune propriété personnalisée sur la carte, les calques ou les objets.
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

- [x] **MAP-03** Les retournements combinent horizontal, vertical et **diagonal** (bits 31, 30, 29 du gid) : l'import doit gérer les rotations.
- [x] **MAP-04** 37 tilesets externes en 48×48, sans marge ni espacement, tous utilisés, images présentes : 36 dans `Spritesheets/` et `Images/Epitech_Pixel.tsx`. Ni collision ni propriété par tuile.
- [ ] **MAP-05** Tuiles animées posées ([À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main)) :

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

- [x] **MAP-06** Calque d'objets `collision` : 2334 objets sans nom ni rotation, soit 1791 rectangles, 470 ellipses, 73 polygones.
- [x] **MAP-07** Les ellipses sont testées comme des **cercles** de rayon min(l, h)/2 (`CollisionManager.java:48-55`). 29 ne sont pas rondes, dont 8 avec un écart de 1 px ou moins entre largeur et hauteur.
- [x] **MAP-08** 7 polygones sont concaves (ids 127, 129, 156, 162, 763, 1923, 2651) alors que le test suppose des convexes (BUG-19). Le rectangle id 1649 a une largeur nulle.
- [x] **MAP-09** Calque `mob` (masqué) : 143 **points** ; nom = type, position = coin bas gauche du monstre. Répartition par zone. Preuve (`4d0ac0b2`, EditMode) : `RealMapTests` (`Zones_RepartitionDesMonstresDeLInventaire`) ; `ImportedWorldMapTests` (`GardeLeTypeEtLaPlaceDesMonstresDeTiled`). Détail :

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

- [x] **MAP-10** Calque `zone` (masqué) : 13 polygones, 12 noms, dans cet ordre : Ville, Champs, Forêt Sanglante, Forêt Interdite, Port, Cimetière, Montagne Ardente, Île, Village, Forêt, Plaine, Petite Île, Champs. La première zone contenant le joueur l'emporte (`ZoneManager.java:65-72`). Elles ne servent qu'à la bannière. Preuve (`f3f855c8`, EditMode) : `RpgMapTests` (`HasExpectedZonesInOrder`) ; `RealMapTests` (`Zones_OrdreEtNoms`) ; `ZoneMapTests` (`ZonesSuperposees_LaPremiereLEmporte`, `PremiereZoneAilleurs_LaSuivanteEstTrouvee`).
- [x] **MAP-11** Aucun changement de carte, porte ou intérieur. Rien ne borne la carte en dehors des objets de collision.
- [x] **MAP-12** Accessibilité, simulée à pas de 12 px depuis l'apparition : tous les PNJ, le tableau et la boutique sont atteints ; la zone **Île** ne l'est pas ; le bord de carte non plus. Un passage très étroit a pu être manqué.

## 9. Caméra

- [x] **CAM-01** Vue de 854×480 unités, **zoom 1**, `FitViewport` avec bandes noires (`Main.java:60-61, 140`). Environ 17.8 × 10 tuiles. En 1920×1080, un pixel de carte vaut 2.25 pixels écran.
- [x] **CAM-02** Centrée sur le joueur à chaque frame, sans lissage, marge ni limite de carte (`Main.java:438-439`). Affectée en fin de frame : une frame de retard, que le portage n'a pas. Preuve (`f3f855c8`, PlayMode) : `PortWorldTests` (`LaCameraSuitLeJoueur`) ; `GameWorldLoopTests` (`PartieEtCamera_SuiventLeJoueurDansLaMemeImage`).

## 10. HUD, menus, intro, pause, polices

- [x] **HUD-01** Repère HUD 1280×720 en `FitViewport`, origine en bas à gauche (`Main.java:96-97, 211-212`). Preuve (`f3f855c8`, EditMode) : `JavaScreensTests` (`Box_IsWhereTheOriginalDrawsIt`) ; en PlayMode : `GameScreenTests` (`Layers_CoverTheWorldImage`) ; captures `HUD-02`, `HUD-03-bo02` conformes.
- [x] **HUD-02** Jauge `UI/player_health_bar.png` à (132, 652), 180×20, largeur proportionnelle aux PV, puis cadre `UI/player_status.png` par-dessus à (0, 580), 332×140 (`PlayerUI.java:83-141`). Pas de chiffres. Preuve (`f3f855c8`, EditMode) : `PlayerStatusPresenterTests` (`HealthIsShownAsABoundedRatio`) ; captures `HUD-02`, `HUD-02-basse`, `HUD-02-pleine` conformes.
- [x] **HUD-03** Icône de l'outil 1 à (46, 636), 48×48 : `UI/icon/weapon/<id>-icon.png` (SW01, HB01, BO02) (`PlayerUI.java:109-174`). Preuve (`f3f855c8`, EditMode) : `HudAdapterTests` (`Refresh_ShowsHealthWeaponAndZone`) ; captures `HUD-02`, `HUD-03-bo02`, `HUD-03-hb01` conformes.
- [x] **HUD-04** Bannière de zone `UI/banner_hud.png` à (528, 608), 672×112, nom centré, police par défaut ×2, blanc ; 3 s prévues (`ZoneUI.java:35-127`, BUG-13). Preuve (`f3f855c8`, EditMode) : `ZoneBannerPresenterTests` (`BannerFadesInThenOutWithinThreeSeconds`) ; captures de `49f07e34`, textes à 1,1 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **UI-01** Police d'interface : police intégrée de libGDX (`lsans-15`, 15 px). `SinisterRegular.ttf` ne sert qu'au menu et à la pause ; elle contient les accents nécessaires. Preuve : captures de `49f07e34`, textes à 3,2 px au plus de leur place du Java, écart accepté (CHOIX-79).
- [x] **UI-02** Dialogue, inventaire, boutique et quêtes sont dessinés en unités monde, autour du joueur. Preuve (`4d0ac0b2`, EditMode) : `JavaScreensTests` (`Box_IsWhereTheOriginalDrawsIt`, `LargeFrame_KeepsTheCommonSize`) ; en PlayMode : `GameWorldLoopTests` (`PartieEtCamera_SuiventLeJoueurDansLaMemeImage`).
- [x] **INT-01** Intro : 152 images 1080×1080 `Anim/RPG_Empire_launching_animation/frame_0001` à `0152.png`, 30 i/s (5.07 s), centrées à taille native sur fond noir (`IntroScreen.java`). Son `Audio/introScreen.mp3` (5.1 s) à 0.1 s. Non passable. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Preuve (`4d0ac0b2`, EditMode) : `IntroPresenterTests` (`Intro_LastsAsLongAsTheOriginal`, `Sound_StartsOnce_ATenthOfASecondAfterTheVideo`) ; en PlayMode : `IntroJourneyTests` (`Intro_PlaysToItsEndThenOpensTheMenu`) ; en PlayMode sur `6e071fb6` : `PlayerGestureTests` (`Mouse_StartsAGameUnderTheTypedName`).
- [x] **MEN-01** Menu principal en pixels écran (`MainMenuScreen.java:60-129`) : titre « MENU PRINCIPAL » rouge 72 px à (577, 680) ; logo `Background/logo-rpg-empire.png` à (1050, 250), 550×500 ; options 48 px à x = 527, y = 530, 470, 410. Preuve (`f3f855c8`, EditMode) : `JavaScreensTests` (`Box_IsWhereTheOriginalDrawsIt`, `MainMenuText_IsWhereTheOriginalDrawsIt`) ; capture `MEN-01` conforme.
- [x] **MEN-02** Options « Nouvelle Partie », « Charger la dernière partie », « Quitter le jeu ». Haut/bas en boucle, Entrée ; jaune = sélection, blanc sinon. Pas de souris. Preuve (`4d0ac0b2`, EditMode) : `MainMenuPresenterTests` (`Move_LoopsInBothDirections`) ; `SingleDeviceTests` (`MainMenu_LoadsAndQuits`) ; `JavaScreensTests` (`MainMenuText_IsWhereTheOriginalDrawsIt`) ; en PlayMode : `JourneyTests` (`Opening_StartsAnUntouchedGame`, `Save_RestoresTheSameGame`) ; en PlayMode sur `6e071fb6` : `PlayerGestureTests` (`Mouse_StartsAGameUnderTheTypedName`, `Mouse_LeavesTheGameThenLoadsIt`) ; « Quitter le jeu » n'a pas été essayé dans le jeu construit.
- [x] **MEN-03** « Nouvelle Partie » : la première Entrée affiche le champ de nom (400×60 à (577, 170), centré, « Entrez votre nom... »). Il faut **cliquer** dedans pour écrire, puis Entrée. Nom vide refusé sans message, aucune longueur maximale. Preuve (`4d0ac0b2`, EditMode) : `MainMenuPresenterTests` (`NewGame_AsksForAName_ThenStarts`, `TypingAName_LeavesTheMenuAlone`, `EmptyName_IsRefusedWithAMessage_ClearedByTyping`) ; capture `MEN-03` de `49f07e34` conforme ; dans le jeu construit sur la même tête, « zoe » tapé sans clic, Entrée tenue d'abord, arrive dans la sauvegarde.
- [x] **MEN-04** Sans sauvegarde : « Aucune sauvegarde trouvée » à y = 350. Preuve (`f3f855c8`, EditMode) : `MainMenuPresenterTests` (`WithoutSave_LoadCanBeChosen_AndExplainsWhy`) ; capture `MEN-04` conforme.
- [x] **PAU-01** Échap ouvre ou ferme (`Main.java:256-263`). « MENU PAUSE » rouge 72 px à (540, 500) ; « Reprendre », « Sauvegarder », « Quitter » 48 px à x = 540, y = 300, 220, 140 ; message à y = 60 (`PauseScreen.java`). Fond **entièrement noir**, le monde n'est pas dessiné (BUG-23). Preuve (`f3f855c8`, EditMode) : `GameFlowTests` (`Escape_TogglesPause`) ; captures `PAU-01`, `PAU-01-quitter` conformes.
- [x] **PAU-02** Messages : « Partie sauvegardée ! », « Échec de la sauvegarde ». Quitter ferme le jeu, sans retour au menu ni confirmation. Preuve (`f3f855c8`, EditMode) : `PausePresenterTests` (`Save_ReportsTheResult_AndStaysPaused`, `Quit_ClosesTheApplication`) ; captures `PAU-02`, `PAU-02-echec` conformes.
- [x] **PAU-03** Fermer la pause avec Échap ferme aussi le dialogue et le tableau de quêtes (`Main.java:393-425`), pas le journal ni l'inventaire.
- [x] **PPT-01** Diaporama de soutenance : F dans le carré x 8300-8348, y 2530-2578 (donc **dès l'apparition**) affiche `PPT/1.png` à `6.png` en 1280×720. Espace = suivant (ferme après la 6e), Alt gauche = précédent, F = fermer (`InteractionImageManager.java`, `Main.java:202-208`). Preuve (`4d0ac0b2`, EditMode) : `JavaScreensTests` (`Slide_IsTheOriginalImage`) ; `UiImportTests` (`Image_ImportsAsAnUntouchedTexture2D`) ; `SlideshowPresenterTests` (`Next_ClosesAfterTheSixthSlide`) ; `SlideshowZoneTests` (`Dedans_BordsCompris`, `JusteDehors_EnEntrantCommeEnSortant`) ; `SingleDeviceTests` (`Slideshow_GoesBothWays_AndItsLastImageDoesNotReopenIt`).

## 11. Sons, sauvegarde, debug, ECS

- [ ] **SON-01** Seuls six sons sont joués : l'intro et les cinq sons d'attaque. Ni musique, ni ambiance, ni pas, ni impact, ni son d'interface, ni réglage de volume. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main).
- [x] **SAV-01** `savegame.dat`, un seul emplacement, sérialisation Java (`SaveManager.java`). Contenu : UUID, nom, X, Y, PV, PV max (`SaveData.java:8-13`). Uniquement depuis la pause. Preuve (`f3f855c8`, EditMode) : `SaveRepositoryTests` (`AllerRetour_RestitueToutLEtat`) ; `SavedGameAdapterTests` (`SavedGame_IsLoadedBack_InANewSession`) ; `SaveRoundTripTests` (`EverythingChoix43Promises_ComesBackIdentical`) ; `PublishedSettingsTests` (`Game_OpensOnlyOnce`, `Saves_GoToTheFolderOfTheUser`).
- [x] **SAV-02** Non sauvegardés : set d'armes, monstres tués, orientation. Inventaire et quêtes sont persistés à part, en continu (BUG-11).
- [x] **SAV-03** Le chargement recrée le joueur et le HUD, mais pas les monstres (`Main.java:532-562`). Preuve (`4d0ac0b2`, EditMode) : `SavedGameAdapterTests` (`SavedGame_IsLoadedBack_InANewSession`) ; en PlayMode : `JourneyTests` (`Save_RestoresTheSameGame`) ; `GameStartTests` (`NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace`).
- [x] **DBG-01** F1 bascule le mode debug (`Main.java:362-367`) : collisions en rouge, directions en jaune (50 px), hitboxes d'attaque en orange, textes blancs « X: Y: », « Name: », « Health: a/b », « ID: … Damage: … », « <nom> Health: a/b » (`DebugRenderer.java`). Preuve (`4d0ac0b2`, EditMode) : `DebugControlsTests` (`Toggle_SwitchesOnThenOff`) ; `DebugCanvasTests` (`Actor_ShowsBodyDirectionAndTexts`) ; `DebugRootFinalTests` (`FinalVersion_MakesNoCall_SoF1DoesNothing`) ; en PlayMode : `GameStartTests` (`NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace`).
- [x] **DBG-02** En debug : P = +5 PV, O = -5 PV, sans déclencher la mort : le joueur reste vivant à 0 PV, et c'est le coup suivant d'un monstre qui le tue (`DebugRenderer.java:279-297`, `HealthComponent.java:73-76`, `PC:833-850`). Preuve (`f3f855c8`, EditMode) : `DebugControlsTests` (`HealthKeys_NeitherKillNorRevive`, `HealthKeys_AreIgnored_WhileInactive`) ; en PlayMode : `GameStartTests` (`NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace`).
- [ ] **ECS-01** L'« ECS » se réduit à des dictionnaires de composants. Composants **actifs** : Position, Health, Collision (`component/`), Texture (PNJ). `MovementComponent` est attaché aux PNJ mais jamais lu. Aucun `system/*` n'est instancié. À ne pas reproduire tel quel.

## 12. Contrôles, récapitulatif

- [x] **CTL-01**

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

- [x] **BUG-01** Le jeu tourne derrière l'intro et le menu. Cause : `Main.render` met tout à jour puis dessine l'écran par-dessus (`Main.java:441-443`). Effet : naviguer aux flèches ou taper son nom déplace le joueur, clique, ouvre l'inventaire ; les monstres sont actifs. Attendu : monde inactif avant le début de partie. Preuve (`f3f855c8`, EditMode) : `GameFlowTests` (`WorldAndInput_AreOff_BeforeTheGameStarts`) ; en PlayMode : `GameStartTests` (`NouvellePartie_LeJoueurMarche_PuisUneAutrePartieLaRemplace`).
- [x] **BUG-02** Quêtes impossibles à terminer. Cause : aucun suivi, aucun statut au-delà de 1, `Rewards` seulement affiché. Attendu : progression, rendu, récompense.
- [x] **BUG-03** Aucun butin. Cause : `Mob.onDeath` imprime `getDeathInfo` (`Mob.java:546-550`) ; `InventoryManager.saveItemToInventory` n'est jamais appelé et attend un autre format (tableau racine au lieu de `{"inventory": …}`). Attendu : objet ajouté à l'inventaire.
- [x] **BUG-04** Un monstre au contact ne peut souvent pas attaquer. Cause : la portée est mesurée du coin du monstre au centre du joueur (`Mob.java:613-616`). Joueur à droite : au moins 63 px, hors de portée 50. Joueur au-dessus : au moins 96 px, hors de portée même pour Lucas (80). Effet : on tue sans risque en se plaçant au-dessus, ou à droite (sauf Lucas, portée 80). Même mesure pour le repérage (`Mob.java:312-320`, MOB-09) : le rayon de 300 px est décalé d'environ 32 px en largeur et 62 px en hauteur (46 px pour les lapins). Attendu : distance entre centres ou entre boîtes, symétrique, pour l'attaque comme pour le repérage.
- [x] **BUG-05** Recharge des monstres deux fois trop rapide. Cause : `updateAttackCooldowns` appelé deux fois par frame (`Mob.java:243, 259`). Effet : 1 s au lieu de 2 s ; Lucas frappe à 95 toutes les 0.5 s, mort en deux coups. Attendu : valeurs déclarées, à rééquilibrer.
- [x] **BUG-06** Le blocage ne protège pas. Cause : `takeDamage` ignore l'état (`PC:833-841`). Attendu : réduction ou annulation des dégâts.
- [x] **BUG-07** L'arc est inutile : dégâts 0, hitbox 0×0, aucun projectile. Attendu : flèche avec portée et dégâts.
- [x] **BUG-08** Combo fragile. Cause : la fin d'attaque appelle `resetCombo` (`AttackingState.java:75-76`), donc le délai de 0.5 s ne joue jamais ; un troisième clic rapide vide la file (`PC:427-433, 493-497`) et annule le second coup, dont la recharge est déjà consommée. Attendu : second coup possible jusqu'à 0.5 s après le premier, clics en trop ignorés.
- [x] **BUG-09** La touche O accepte la quête 1 depuis n'importe quel dialogue et à n'importe quelle réplique (`DialogueManager.java:110-114`). Attendu : seulement sur la question finale du Duc.
- [x] **BUG-10** Murs invisibles à 500 px à gauche des 63 lapins bruns. Cause : boîte créée à `position.x - 500` (`Rabbit.java:55`), corrigée seulement au premier déplacement. Attendu : boîte sur le lapin. Preuve (`4d0ac0b2`, EditMode) : `MonsterVisualTests` (`System_ConvertsJavaPointsToFeetOnce`) ; en PlayMode : `JourneyTests` (`Opening_StartsAnUntouchedGame`, `Save_RestoresTheSameGame`).
- [x] **BUG-11** « Nouvelle Partie » ne réinitialise rien. Cause : inventaire et quêtes sont écrits dans les fichiers de données livrés, versionnés dans git. Effet : argent et quêtes de la partie précédente conservés ; charger une sauvegarde ne les restaure pas. Attendu : données de départ en lecture seule, état complet dans la sauvegarde.
- [x] **BUG-12** Équiper ou consommer n'a aucun effet : l'inventaire n'est pas relié à `toolSets` ni à la santé. Attendu : à définir (section 16). Portage : consommer est refusé quand les PV sont au maximum, avec un message, et l'objet est gardé.
- [x] **BUG-38** Un monstre en poursuite ne fait jamais la dernière tuile. Cause : le chemin est recalculé dès que `currentPath` est vide (`Mob.java:248-253`), alors que `moveInStaircasePattern` vient d'en retirer le dernier point pour en faire sa cible (`Mob.java:363-368`) ; le nouveau chemin repart du coin où il se trouve. Effet : face à un joueur immobile, il se fige à la tuile voisine. Avec BUG-04, un monstre ne touche presque jamais en approche : sur 150 essais par espèce, gobelin 1, ogre 0, orc 2, Lucas 18 (banc `unity/tools/comportement`, qui rejoue le Java). Une seconde mesure donne environ 95 % de gobelins et d'ogres qui n'attaquent jamais, seuls ou jusqu'à huit. Attendu : recalculer quand la cible est atteinte.
- [x] **BUG-15** Blocage total du jeu au tableau quand toutes ses quêtes sont acceptées. Cause : après acceptation l'index vaut -1, et la boucle `while (nextIndex != currentIndex)` ne se termine jamais (`Quest.java:119-142`). Déclencheur : W ou S. Attendu : aucune sélection.
- [x] **BUG-16** Achat après vente annulé. Cause : `Vente` écrit le fichier sans recharger `Inventory.items` ; un achat ultérieur réécrit l'ancien état (`Inventory.java:410-437`, `Shop.java:353-360`). Effet : objets vendus rendus, gains perdus, tant que E n'a pas rechargé l'inventaire. Attendu : un seul modèle d'inventaire.
- [x] **BUG-17** Intro pouvant rester bloquée sur la dernière image. Cause : test `currentFrameIndex == frames.size` strict (`IntroScreen.java:58`) ; une frame de plus de 33 ms peut sauter la valeur. Attendu : `>=`.

**Moyens et mineurs**

- [x] **BUG-13** La bannière de zone ne disparaît pas. Cause : après 3 s le nom est vidé, donc la zone est jugée nouvelle à la frame suivante (`ZoneUI.java:91-106`). Effet : affichage permanent, avec un clignotement toutes les 3 s. Attendu : 3 s à l'entrée seulement.
- [x] **BUG-14** Fuite du lapin cornu peu fiable. Cause : `isTileBlocked` reçoit des pixels au lieu de tuiles (`FleePathfindingStrategy.java:34, 40`), le test est toujours faux ; de plus il s'immobilise à moins de 20 px du joueur (`Mob.java:244`). Attendu : fuite vers une tuile libre, même au contact.
- [x] **BUG-18** Attaque des monstres mal orientée. Cause : les sous-classes redéclarent `currentDirection` et ignorent `setDirectionTowardsPlayer`. Attendu : face au joueur. Preuve (`f3f855c8`, EditMode) : `MonsterTests` (`HitsFromEverySideAndFacesThePlayer`) ; `MonsterVisualTests` (`EachAttack_IsDrawnFacingThePlayer`) ; en PlayMode : `MonsterSpriteTests` (`Attack_TurnsTheImageAsAsked`).
- [x] **BUG-19** Collisions fausses sur les polygones concaves et les ellipses non rondes (MAP-07, MAP-08). Attendu : formes exactes.
- [x] **BUG-20** Zone de boutique décalée de l'invite. L'invite apparaît à moins de 70 px de (1265, 1831), l'ouverture exige le carré de SHP-01. Attendu : même zone.
- [x] **BUG-21** Interaction mesurée depuis le coin bas gauche du PNJ : plus facile à gauche qu'à droite. Attendu : depuis ses pieds ou son centre.
- [x] **BUG-22** Pas de tri en profondeur : le joueur passe toujours devant PNJ et monstres. Attendu : tri par Y. Preuve (`f3f855c8`, EditMode) : `CharacterSpriteRenderingTests` (`PersonnagesProches_LePremierCacheLeSecond`).
- [x] **BUG-23** Fonds noirs opaques, alors que le code les voulait translucides : 0.5 en pause (`PauseScreen.java:72`), 0.7 dans l'inventaire et la boutique (`Inventory.java:141`, `Shop.java:132`). Cause : mélange alpha non activé pour `ShapeRenderer`. Conservé par décision du coordinateur : le portage garde l'apparence du Java. Attendu : fond noir opaque pour la pause et tous les cadres. Preuve (`f3f855c8`, EditMode) : `JavaScreensTests` (`Background_IsOpaqueBlack`) ; capture `PAU-01` conforme.
- [x] **BUG-24** Inventaire, boutique ou dialogue ouverts : on peut encore attaquer et changer d'arme, les monstres frappent ; W/S fait marcher sur place. Attendu : entrées de jeu coupées. Preuve (`4d0ac0b2`, EditMode) : `InputRouterTests` (`LInterfaceCoupeDeplacementEtAttaque`) ; `PlayerCombatTests` (`OpenInterfaceBlocksEveryInputButLetsTheAttackFinish`) ; en PlayMode : `JourneyTests` (`BlockingScreens_FreezeTheWorld`).
- [x] **BUG-25** Boîte des monstres décalée par rapport à la tuile de l'A* : (+16, +24) pour 32×48, elle déborde sur la tuile du dessus. De plus, `isBlocked` rend toujours faux (`Mob.java:491-494`) : en errance, la fin du chemin est une ligne droite (MOB-14). Effet : ils entrent dans les murs. Attendu : boîte aux pieds, testée contre la carte.
- [x] **BUG-26** Tableau : W sans sélection saute la dernière quête (l'index -1 donne 6 sur 8) (`Quest.java:131`).
- [x] **BUG-27** Icône d'exclamation dessinée deux fois quand le tableau est ouvert, à y+64 et y+48 (`Main.java:388`, `Quest.java:166`). Preuve (`f3f855c8`, EditMode) : `QuestBoardMarkerTests` (`Tableau_NAQuUnPointDExclamation`) ; `QuestBoardImageTests` (`NoScreen_DrawsTheExclamationMark`).
- [x] **BUG-28** En debug, O retire 5 PV et accepte aussi la quête 1 si un dialogue est ouvert.
- [x] **BUG-29** Fuites de ressources : texture du logo recréée à chaque frame du menu (`MainMenuScreen.java:103`), deux polices par frame en pause (`PauseScreen.java:78-81`), 152 images d'intro rechargées à l'entrée en jeu par `new GameScreen` (environ 700 Mo non compressés). Preuve (`4d0ac0b2`, EditMode) : `IntroImagesTests` (`LogoAndPauseFont_AreLoadedByTheStyles_NeverByTheCode`) ; en PlayMode : `IntroMemoryTests` (`EndOfTheIntro_FreesTheVideoAndItsTexture`) ; logo et polices lus dans le code, mémoire non mesurée.
- [x] **BUG-30** Menu et pause en pixels écran fixes, conçus pour 1920×1080 : mal placés ailleurs. Attendu : ancrages. Preuve (`f3f855c8`, EditMode) : `PixelScaleTests` (`Fill_AlwaysReachesTwoEdges_KeepsProportionsAndEqualBands`) ; en PlayMode : `GameScreenTests` (`Layers_CoverTheWorldImage`, `Menu_FollowsAScreenThatChangesSize`).
- [x] **BUG-31** Le nom saisi n'atteint pas le joueur en cours, créé avant le menu avec un nom vide. Il n'est utilisé que par la sauvegarde ; le debug affiche un nom vide. Preuve (`4d0ac0b2`, EditMode) : `MainMenuPresenterTests` (`NewGame_AsksForAName_ThenStarts`) ; en PlayMode : `JourneyTests` (`Opening_StartsAnUntouchedGame`).
- [x] **BUG-32** Dialogues lus par `new File("dialogues.json")` (`DialogueManager.java:130`) : hors du dossier `assets/`, ils sont introuvables et le jeu plante à la première discussion.
- [x] **BUG-33** Monstres animés en course alors qu'ils sont arrêtés près du joueur, car leur chemin n'est pas vidé. Preuve (`f3f855c8`, EditMode) : `MonsterTests` (`RunsOnlyWhileItMovesAndStopsRunningWhenHeld`, `NeverRunsOnTheSpotBetweenAttacks`, `NeverRunsOnTheSpotWhileItWandersOrHasNoWayToThePlayer`, `WithoutAPathItWaitsIdleFacingThePlayer`).
- [x] **BUG-34** Course de Lucas saccadée. Cause : colonnes 0,1,3,3,4,5 dans les quatre directions (`Lucas.java:94-105`). Effet : la 3 est doublée, la 2 jamais affichée. Attendu : 0,1,2,3,4,5.
- [x] **BUG-35** Monstres dans les obstacles dès l'apparition ou le premier pas. Cause : ni l'apparition ni la marche ne testent la carte, et la boîte se décale au premier déplacement (`Mob.java:349-389, 398-403`). Effet : sur 143 monstres, 45 ont leur boîte dans un obstacle à l'apparition, 58 après le décalage, 61 dans l'un ou l'autre cas (simulation sur `rpg-map.tmx`, sans le décalage de BUG-10). Attendu : pieds ramenés au centre de la tuile libre la plus proche, à 0,90 tuile au plus. Dans le portage, 68 des 143 monstres sont replacés à l'apparition et aucun ne reste dans un obstacle (`CollisionGridTests.Apparitions_Les143MonstresTiennentHorsDesMurs`) ; le plus éloigné l'est de 0,90 tuile (calcul avec `unity/tools/reference/personnages.py`).
- [x] **BUG-37** Alt+Tab pendant le diaporama recule d'une image. Cause : l'image précédente est sur Alt gauche et part dès l'appui (`InteractionImageManager.java:36`), avant que Tab ne quitte la fenêtre. Attendu : Alt n'agit pas. Portage : Retour arrière. Preuve (`f3f855c8`, EditMode) : `AltKeyTests` (`AucuneAction_NEstSurAlt`, `ImagePrecedente_EstSurRetourArriere`).

Numéro BUG-36 abandonné : le blocage des monstres en groupe s'explique par BUG-04 et BUG-38.

### Écarts voulus

Différence voulue avec le Java qui ne corrige pas un défaut. « Validé » : accepté par le coordinateur, dans la limite indiquée ; « refusé » : le portage doit suivre le Java ; « retiré » : abandonné avant décision. Principe retenu : garder ce qui corrige un défaut ou rend le jeu plus agréable, refuser ce qui change l'apparence sans nécessité.

Les valeurs choisies pour corriger un défaut restent sous son numéro : quêtes BUG-02, butins BUG-03, blocage BUG-06, arc BUG-07, équipement et consommables BUG-12, places et tailles des menus BUG-30.

**Interface**

- [ ] **CHOIX-01** (validé) Java : touches écrites en dur (« APPUYEZ SUR "G" POUR FERMER »), image fixe pour F. Portage : la touche affichée suit le dernier périphérique utilisé, clavier ou manette, avec son nom réel dans la disposition du clavier. Raison : un texte fixe est faux sur un clavier AZERTY ou à la manette. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : PNJ-03, DIA-04, TAB-04, JRN-02, INV-03, SHP-02, PPT-01, CTL-01.
- [ ] **CHOIX-02** (validé) Java : deux écrans dessinés séparément. Portage : inventaire et boutique partagent un cadre à trois colonnes. Disposition seulement : contenus, prix, quantités et ordre des articles restent hors de ce choix. Raison : une seule disposition à apprendre et à entretenir. Points : INV-04, SHP-02, SHP-03.
- [ ] **CHOIX-03** (validé) Java : ombres peintes dans le calque `PM_Shadows`, aucune sous les personnages. Portage : ombres portées et ombres peintes sous les arbres remplacées par des ombres dynamiques ; ombre ronde sous les personnages. Le voile de forêt est gardé. Raison : une ombre peinte ne suit pas le soleil et ferait double emploi. Écarts acceptés : sur les deux cases (10, 123) et (11, 118), colonne puis ligne comptée depuis le bas, le joueur reste en partie à l'ombre alors que la tuile sous ses pieds est au soleil ; ni les collisions ni l'image sans lumière n'en dépendent. L'ombre du mausolée est trop étroite de 16 px à droite et détachée du pied du mur d'une demi-case. Les autres écarts d'ombre sont dans [volumes-ombre.md](volumes-ombre.md#écarts-admis). Points : MAP-02.
- [ ] **CHOIX-04** (validé) Java : éclairage fixe. Portage : cycle jour et nuit de 24 minutes, départ à 9 h, lampes la nuit ; option « Jour permanent » pour retrouver l'éclairage fixe. Raison : ajout voulu du portage. Points : aucun point, absent du Java ; change les couleurs de MAP-02.
- [ ] **CHOIX-05** (validé) Java : quitter ferme le jeu sans question. Portage : confirmation si la progression n'est pas sauvegardée : sauvegarder, partir sans sauvegarder ou annuler. Raison : évite de perdre une partie sur une erreur. Ajout (validé) : dans le Java, la croix et Alt+F4 ferment aussitôt ; dans le portage, la fermeture d'une partie non sauvegardée est refusée une fois, le jeu passe en pause et pose la même question. Redemander ferme le jeu. Les réglages s'écrivent dans tous les cas. Pas de question au menu, ni quand Windows s'arrête. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : PAU-02, SAV-01.
- [ ] **CHOIX-06** (validé) Java : clavier seul dans les menus et les cadres. Portage : la souris agit partout, sur les textes et les cadres du Java : clic pour choisir et valider, molette pour défiler. Limite : aucun bouton visible là où le Java n'en a pas. Raison : usage courant sur PC. Ajout (validé) : un clic qui visait l'écran précédent est perdu et, dans un menu, le second clic d'un double-clic aussi, car toutes les listes de menu sont à la même place. Au tableau, un double-clic accepte ou rend la quête ; au journal, il laisse le détail ouvert. Le rejeu des gestes du Java ne couvre ni la souris ni la molette, absentes de ses menus : seuls les tests du portage les vérifient. Dans l'éditeur, sur le vrai jeu (`6e071fb6`), une souris simulée passe l'intro et sert au menu, en pause, dans les options, un dialogue, l'inventaire, la boutique, le tableau et le journal ; la molette n'y est essayée que dans la boutique. Rien de cela n'a été essayé dans le jeu construit. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : MEN-02, DIA-04, TAB-04, JRN-02, INV-03, SHP-03.
- [ ] **CHOIX-07** (refusé) Écarté : fond et trait jaunes sur la ligne choisie. Attendu : ligne marquée comme dans le Java, par « -> » ou par la couleur. Points : TAB-03, JRN-01, INV-04, SHP-02.
- [ ] **CHOIX-08** (validé) Java : menu à trois entrées, pause à trois entrées, aucun réglage. Portage : « Options » sous « Quitter le jeu » au menu ; en pause, « Options » au-dessus de « Reprendre », qui reste choisie à l'ouverture, et « Retour au menu » sous « Quitter ». Réglages : volumes, jour permanent, texte progressif, plein écran. Limite : aucune entrée du Java ne bouge ; seul le message se décale, de 40 px vers le bas au menu, vers la droite en pause. « Charger la dernière partie » reste proposé sans sauvegarde, comme dans le Java. Raison : il fallait relancer le jeu pour changer de partie, et rien n'était réglable. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : MEN-02, MEN-04, PAU-01, PAU-02, SON-01.
- [ ] **CHOIX-09** (validé) Java : champ du nom vide, à cliquer avant d'écrire, sans longueur maximale ; nom vide refusé sans message. Portage : champ prérempli avec « Joueur », actif d'emblée, 24 caractères au plus ; nom vide refusé avec un message. Raison : commencer une partie sans étape cachée. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : MEN-03.
- [ ] **CHOIX-10** (retiré) La police Inter à la place de `lsans-15` : non retenue, le portage reprend la police du Java (UI-01). Numéro à ne pas réutiliser.
- [ ] **CHOIX-50** (validé) Java : police `lsans-15`, image de 15 px agrandie 1,5 fois. Portage : la même police, Liberation Sans, tracée nette. Limite : même taille et mêmes positions que dans le Java. Raison : l'image agrandie n'était qu'une limite technique. Points : UI-01, DIA-03, HUD-04, INV-04.
- [ ] **CHOIX-11** (refusé) Écarté : diapositives réduites au-dessus d'une barre de boutons. Attendu : diapositives en plein cadre, sans barre. Points : PPT-01.
- [ ] **CHOIX-12** (validé) Java : clavier et souris seulement. Portage : manette complète, et touches supplémentaires pour faire défiler les armes. Au stick, le joueur s'oriente selon l'axe dominant. Raison : ajout voulu du portage. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : CTL-01, JOU-02, JOU-13, CBT-01.
- [ ] **CHOIX-13** (validé) Java : intro non passable. Portage : passable par Entrée, Espace, Échap ou un clic. Raison : elle est rejouée à chaque lancement. Le clic est prouvé dans l'éditeur (`6e071fb6`), pas dans le jeu construit. Points : INT-01.
- [ ] **CHOIX-14** (validé) Java : réplique affichée d'un coup. Portage : texte progressif proposé dans les options ; une première pression le complète, la suivante avance. Limite : désactivé par défaut. Raison : ajout voulu du portage. Points : DIA-04.
- [ ] **CHOIX-15** (validé) Java : aucun message en jeu. Portage : notifications de butin, de récolte et d'étape de quête, en bas à droite. Raison : butins et quêtes fonctionnent désormais (BUG-02, BUG-03) et doivent se voir. Points : HUD-01, MOB-21, QST-02.
- [ ] **CHOIX-16** (validé) Java : solde visible seulement dans la liste d'objets, refus sans message, aucun effet indiqué. Portage : solde affiché, effet de l'objet en clair, message à chaque refus. Limite : aucun élément du Java n'est déplacé. Raison : sans eux, le joueur ne comprend ni un refus ni l'intérêt d'un objet. Points : INV-04, INV-07, SHP-04.
- [ ] **CHOIX-17** (validé) Java : invite F sur chaque PNJ proche, aucune au tableau ni au diaporama ; un appui peut déclencher plusieurs actions. Portage : invite F sur la seule cible la plus proche, tableau, diaporama et herbes compris ; un appui déclenche une action. Le diaporama cède à toute autre cible. Raison : toute action possible est annoncée, et une seule part. Points : PNJ-02, PNJ-03, TAB-02, PPT-01.
- [ ] **CHOIX-18** (validé) Java : les monstres continuent quand un cadre est ouvert ; un dialogue n'arrête pas le joueur. Portage : tout écran ouvert fige le monde, dialogue compris. Raison : va plus loin que BUG-24, qui ne demande que de couper les entrées : on n'est plus frappé pendant une lecture. Points : SYS-06, JOU-08.
- [ ] **CHOIX-19** (validé) Java : Échap ouvre la pause, qui ferme dialogue et tableau en se refermant. Portage : Échap ferme d'abord l'écran ouvert ; la pause s'ouvre à l'appui suivant. Raison : une touche, un seul effet. Points : PAU-01, PAU-03.
- [ ] **CHOIX-65** (validé) Java : Entrée valide seule au menu, en pause, au tableau et dans les dialogues (`MainMenuScreen.java:156`, `PauseScreen.java:47`, `Quest.java:102`, `Main.java:394`) ; Espace valide seule dans l'inventaire et la boutique (`Inventory.java:322`, `Shop.java:347`, `Vente.java:318`). Portage : les deux valident partout, sauf dans le champ du nom : Entrée seule y valide, Espace fait partie du texte. Raison : des touches en plus, aucune retirée. Points : MEN-02, PAU-01, DIA-04, TAB-04, INV-03, SHP-03.
- [ ] **CHOIX-66** (validé) Java : W, S, A et D seuls dans les cadres, flèches haut et bas seules au menu et en pause (`MainMenuScreen.java:146-148`, `PauseScreen.java:43-45`). Portage : flèches et lettres partout. Raison : des touches en plus, aucune retirée. Points : MEN-02, PAU-01, TAB-04, JRN-02, INV-03, SHP-03.
- [ ] **CHOIX-67** (validé) Java : D entre dans la liste d'une catégorie vide (`Inventory.java:305-310`). Portage : on reste sur les catégories. Raison : il n'y a rien à y choisir. Points : INV-03, SHP-03.
- [ ] **CHOIX-68** (validé) Java : au journal, W sans sélection part de la quête 7 et remonte ; la quête 8 n'est donc choisie qu'en dernier (`QuestPlayer.java:134-148`). Portage : W prend la dernière quête affichée. Exemple, quêtes 2 et 8 en cours : la 2 dans le Java, la 8 dans le portage. Raison : même correction qu'au tableau (BUG-26). Limite : ne se voit que si la quête 8 est en cours. Points : JRN-02.
- [ ] **CHOIX-74** (validé) Java : l'inventaire, l'achat et la vente rouvrent au même rang, même si la liste a changé (`selectedObjectIndex` n'est pas touché à la fermeture : `Inventory.java:33, 444`, `Shop.java:35, 393`, `Vente.java:34, 421`). Exemple : épée, arc et bouclier, bouclier choisi ; l'épée vendue, le rang 2 n'existe plus, rien n'est marqué et S ne fait rien. Portage : ils rouvrent sur le même objet ; s'il a disparu, son voisin est choisi ; si la catégorie est vide, retour aux catégories (CHOIX-67). Journal : la quête est retenue, comme dans le Java (`QuestPlayer.java:22, 158`), et sa voisine est choisie si elle est rendue ; c'est une règle du portage, car dans le Java une quête ne quitte jamais le journal (BUG-02). Raison : le Java laisse le joueur sans sélection visible. Limite : si la liste n'a pas changé, la réouverture est identique au Java, défilement compris. Gestes du Java rejoués hors d'Unity : conforme à l'inventaire, à la vente et au journal. Points : INV-03, SHP-03, JRN-02.
- [ ] **CHOIX-60** (validé) Java : le jeu continue de tourner quand la fenêtre perd le focus, aucun code n'y réagit. Portage : le jeu et ses sons se suspendent, puis reprennent au retour du focus. Raison : ne pas mourir pendant un Alt+Tab. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : SYS-04, SON-01.
- [ ] **CHOIX-71** (validé, sous réserve de la licence) Java : l'intro s'ouvre directement. Portage : pas d'écran « Made with Unity » avant l'intro, si la licence Unity le permet ; vérification en cours. Raison : même ouverture que le Java. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : INT-01.
- [ ] **CHOIX-72** (validé) Java : la transparence de l'interface est mélangée en sRGB. Portage : elle l'est en lumière linéaire, comme le reste de l'image ; le bord des lettres est un peu plus clair, avec 4 à 6 % d'encre en plus (mesuré sur le menu en 1920×1080, contre le même texte tracé par FreeType). Raison : passer toute l'interface en sRGB obligerait à revalider chaque écran, pour un gain invisible. Points : UI-01, MEN-01.
- [ ] **CHOIX-78** (validé) Java : la police des titres est dessinée sans crénage. Portage : Unity applique celui de `SinisterRegular.ttf`, compensé par un espacement resserré. Dans « Quitter le jeu », au menu principal, trois lettres du milieu (« er l ») sont à 2,2 à 2,4 px de leur place du Java, pour 2,1 px admis. Raison : invisible en jeu. Limite : ce texte seulement ; les autres textes de ce menu restent sous 2,1 px, et les lettres du menu pause n'ont pas été mesurées, seulement la longueur de ses textes. Mesuré lettre par lettre sur les captures du Java et d'Unity (lot 7) ; le contrôle automatique ne le voit pas, car il ne mesure que les bords du texte. Solution connue : [interface.md](interface.md), « Polices ». Points : MEN-01.
- [ ] **CHOIX-79** (validé) Java : libGDX colle la première lettre d'une ligne au bord du texte. Portage : Unity garde le blanc de la lettre. C'est la cause principale, pas la seule. Raison : écart de quelques pixels ; longueurs de lignes, coupes et cadres sont ceux du Java. Mesure sur les 63 captures d'interface prises dans Unity en 1280×720, avec la police de `49f07e34` : 61 textes sont à plus de 1 px de leur place, 3,2 px au plus en largeur et 0,7 px en hauteur, presque toujours vers la gauche. Limite : ces mesures seulement ; aucune autre taille d'écran n'a été comparée. Points : DIA-02, DIA-03, DIA-04, INV-02, INV-04, INV-05, SHP-02, SHP-03, TAB-03, TAB-04, JRN-01, JRN-02, HUD-04, UI-01.
- [ ] **CHOIX-20** (validé) Java : bannière de zone affichée et retirée d'un coup. Portage : fondu de 0,25 s à l'entrée et de 0,5 s à la sortie, dans les 3 s. Raison : transition plus douce. Points : HUD-04.
- [ ] **CHOIX-45** (validé) Java : l'invite F reste affichée au-dessus du PNJ pendant le dialogue, où F reprend la conversation au début. Portage : invite cachée tant qu'un cadre est ouvert ; F ne relance pas le dialogue. Raison : l'invite n'annonce que ce que la touche fait. Points : PNJ-02, PNJ-03, DIA-02.
- [ ] **CHOIX-76** (validé) Java : invite F et interaction à moins de 70 px, sans marge. Portage : l'invite apparaît à 70 px, puis reste active jusqu'à environ 75 px (0,1 tuile de plus) ; entre deux cibles, celle déjà choisie garde 0,2 tuile d'avance (`InteractionSelector.cs:15, 18`). Raison : un joueur arrêté à la limite, ou à mi-chemin de deux cibles, ne fait pas clignoter l'invite. Points : PNJ-02, PNJ-03, TAB-01, SHP-01.

**Image et son**

- [ ] **CHOIX-21** (validé) Java : vue de 854×480, soit 17,8 × 10 tuiles. Portage : image de 960×540, soit 20 × 11,25 tuiles. Les cadres occupent donc une part différente de l'écran. Raison : facteur entier, donc pixels nets, en 1920×1080 et en 4K. Points : CAM-01, UI-02.
- [ ] **CHOIX-22** (refusé) Écarté : tirets de scintillement ajoutés sur l'eau. Attendu : `_ShimmerStrength` à 0 par défaut. Points : MAP-05.
- [ ] **CHOIX-23** (validé) Java : aucun effet visuel de coup, disparition immédiate du monstre tué. Portage : flash du joueur et des monstres touchés, animations de blessure et de mort quand elles existent, puis clignotement, limité par CHOIX-75. Raison : rend les coups lisibles ; les images existent dans les ressources du Java, sans y être utilisées (DAT-06). Points : CBT-10, MOB-20.
- [ ] **CHOIX-75** (validé) Java : ni éclair, ni clignotement. Portage : les éclairs de coups de CHOIX-23 sont limités. Au moins 0,5 s entre deux éclairs du joueur frappé, donc deux par seconde au plus ; un monstre tué clignote deux fois à 5 Hz, au lieu de trois fois à 10 Hz. Raison : personnes photosensibles, trois éclairs par seconde au plus (WCAG 2.3.1). Limite : chaque coup compte toujours, avec son son et sa barre de vie ; seul l'éclair est sauté. Ni l'éclair d'un monstre touché, ni plusieurs morts simultanées ne sont limités : un monstre couvre 0,2 à 0,7 % de l'image, sous la surface visée par la règle. Points : CBT-10, MOB-20.
- [ ] **CHOIX-24** (validé) Java : six sons, au même volume partout. Portage : sons ajoutés pour l'impact (plus grave quand le coup tue), la parade, les feux et la forge ; volumes égalisés, légère variation de hauteur, atténuation et stéréo selon la distance. Raison : les fichiers existent dans les ressources du Java, sans y être joués (DAT-04). [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : SON-01, CBT-13, MOB-20.
- [ ] **CHOIX-64** (validé) Java : invite F de 13×13 px dessinée en 24×24 (`Main.java:331, 340`). Portage : 26×26. Raison : 26 est un agrandissement exact par deux, alors que 24 donne des pixels inégaux. Limite : même centre et même bas que dans le Java. Points : PNJ-03.
- [ ] **CHOIX-73** (validé) Java : éclairage fixe, sans lampe ni nuit. Portage : la nuit, un personnage reçoit au moins la lumière de lampe du sol à ses pieds, et les torches sont plus fortes que le calcul physique (intensité 1,4 au lieu de 1,1). Raison : un personnage est un rectangle face à la caméra ; une lampe placée à côté de lui l'éclaire par la tranche, donc presque pas. Mesure : au portail du Port à minuit, une surface blanche à la place de Jean valait 110/112/124 en sRGB avant la règle ; 178/138/129 après, mesuré dans Unity. Points : aucun point, absent du Java ; suite de CHOIX-04.

**Textes et fichiers**

- [ ] **CHOIX-25** (validé) Java : fautes et graphies dans les données : « Duc_Michel », « Raportez lui 10 peau », « boeuf », « poulet », « flèche en bois », « Peau de Lapin Horned », « Chasse aux lapins licorne ». Portage : textes corrigés dans les descriptions des quêtes 1, 2, 5, 6 et 8, le nom du Duc, cinq noms d'articles et « Peau de lapin cornu » ; quête 4 : titre « Chasse aux lapins cornus », description « 5 lapins cornus » ; quête 7 : la description nomme les lapins et leur nombre, au lieu de « nuisibles » seul. Les résumés d'objectif, jamais affichés, sont retirés des données. Limite : « [O = Oui / N = Non] » reste affiché comme dans le Java, cliquable, avec la touche du périphérique utilisé (CHOIX-01). Raison : orthographe, sens inchangé ; quête 7 : l'objectif n'était écrit nulle part. Points : DIA-01, QST-01, SHP-06, INV-06, MOB-21.
- [ ] **CHOIX-26** (validé) Java : description « Blablabla » pour les articles et les pièces. Portage : une description écrite pour chaque objet. Raison : texte provisoire dans le Java. Points : INV-07, SHP-06.
- [ ] **CHOIX-62** (validé) Java : « Peau de Lucas, un matériau aussi rare que lugubre. » (`Lucas.java:231`) et « Peau de lapin avec des cornes, un ingrédient très rare. » (`RabbitHorned.java:162`). Portage : « Peau de Lucas, un matériau rare et lugubre. » et « Peau de lapin cornu, un ingrédient très rare. ». Raison : ces textes sortaient du cadre du détail (502 et 530 px pour 437 disponibles, 426 et 423 px après). Limite : pas de seconde ligne, elle toucherait « Valeur ». Points : MOB-21, INV-04, SHP-03.
- [ ] **CHOIX-51** (refusé) Écarté : « Équipé » en toutes lettres. Attendu : « <- » après un objet équipé. Points : INV-04.
- [ ] **CHOIX-52** (refusé) Écarté : retrait des libellés « Nom : » et « Description : ». Attendu : libellés présents dans l'inventaire et la boutique. Points : INV-04, SHP-03.
- [ ] **CHOIX-53** (refusé) Écarté : « Récompense : N pièces astrales ». Attendu : « Récompenses : Astrales: N » au tableau, « Astrales: N » au journal. Points : TAB-04, JRN-02.
- [ ] **CHOIX-27** (validé) Java : une seule conversation avec le Duc. Portage : quatre répliques ajoutées, en trois conversations : quête en cours, à rendre, rendue. Raison : le rendu de la quête 1 (BUG-02) a besoin d'un texte. Points : DIA-01, QST-04.
- [ ] **CHOIX-28** (validé) Java : intro en 152 images, sons en MP3, une planche par calque. Portage : intro en vidéo MP4, sons en WAV, planches découpées et regroupées par personnage. Raison : formats adaptés à Unity, moins de mémoire (BUG-29) ; aucun changement voulu à l'image, volumes des sons à part (CHOIX-24). Écart accepté : le lecteur vidéo d'Unity convertit les couleurs par une formule approchée (`GammaToLinearSpace`, shader `Hidden/VideoDecode`), qui assombrit les tons presque noirs de l'intro : 5 niveaux sur 255 entre 9 et 15, 2 au plus à partir de 29. Le jeu, la nuit et l'interface ne passent pas par ce calcul. Le contrôle attend les couleurs du Java passées par la même formule, au même seuil de 2. Points : INT-01, SON-01, JOU-14, MOB-04, MOB-06.

**Règles et données de jeu**

- [ ] **CHOIX-29** (validé) Java : tout équipement vaut 30, et les peaux n'ont pas de prix. Portage : équipement à 30, 60 ou 120 pour les niveaux 1, 2 et 3 (`tier` dans `items.json`), quel que soit le nom de la matière : le fer est de niveau 1 pour une épée, de niveau 2 pour un arc ; peaux de 6 (lapin) à 120 (Lucas). Raison : le prix suit l'effet de l'objet, qui dépend de son niveau. Points : SHP-06, MOB-21.
- [ ] **CHOIX-30** (validé) Java : revente au prix d'achat. Portage : revente à 50 %, arrondie à l'inférieur. Raison : acheter et revendre ne doit pas être gratuit (DEC-07). Points : SHP-05.
- [ ] **CHOIX-69** (validé) Java : une vente qui dépasse 2 147 483 647 pièces rend le total négatif (`Vente.java:325`). Portage : vente refusée, l'objet reste. Raison : ne pas perdre son argent. Points : SHP-05.
- [ ] **CHOIX-31** (validé) Java : départ avec 1760 pièces, 86 boeufs et 12 lances. Portage : 150 pièces, 3 boeufs, 1 potion. Raison : le contenu livré semble un reste de test (DEC-05). Points : INV-06.
- [ ] **CHOIX-32** (validé) Java : quête 7 sans quantité, quête 8 payée 50. Portage : quête 7 : 10 lapins ; quête 8 : 200 pièces. Raison : la 7 n'avait pas d'objectif mesurable, et 5 pioches coûtent 150 pièces. Points : QST-01.
- [ ] **CHOIX-33** (validé) Java : aucune règle de répétition. Portage : les quêtes du tableau redeviennent disponibles une fois rendues, sauf la 8. Raison : garde le tableau utile. L'exception de la 8 évite un gain sans fin par l'achat de pioches. Points : QST-02, TAB-03.
- [ ] **CHOIX-34** (validé) Java : aucun objet au sol, herbes de soin introuvables. Portage : 12 herbes à récolter, qui repoussent en 120 s. Raison : la quête 2 était impossible (DEC-01). Points : OBJ-02, QST-01.
- [ ] **CHOIX-35** (validé) Java : oreilles de gobelin introuvables. Portage : une oreille une fois sur deux sur les gobelins. Raison : la quête 5 était impossible (DEC-01). Points : MOB-21, QST-01.
- [ ] **CHOIX-36** (validé) Java : Lucas inflige 95. Portage : 45. Raison : 95 tue en deux coups, trop vite une fois BUG-04 corrigé (DEC-04). Points : MOB-01.
- [ ] **CHOIX-37** (validé) Java : un monstre tué ne revient pas avant la mort du joueur ou une relance. Portage : il revient après 120 s, hors de l'écran. Raison : les quêtes répétables ont besoin de cibles (DEC-07). Points : MOB-20.
- [ ] **CHOIX-38** (validé) Java : un monstre hors du cadre est figé. Portage : actif dans le cadre et 3 tuiles autour. Exception : un monstre provoqué agit aussi hors de cette zone, jusqu'à sa laisse (CHOIX-39). Raison : il ne se met plus en route au bord de l'écran (DEC-09) ; sans l'exception, l'arc tuerait un monstre figé sans risque. Points : MOB-08.
- [ ] **CHOIX-39** (validé) Java : un monstre touché hors de son rayon d'aggro ne réagit pas. Portage : gobelin, ogre, orc et Lucas poursuivent le tireur, le lapin cornu fuit, dans la limite de la laisse. La provocation cesse quand le joueur est à plus de 8,33 tuiles et qu'aucun chemin dans la laisse n'en rapproche ; le monstre rentre alors chez lui. Raison : sans cela, l'arc (BUG-07) tue sans risque. Points : MOB-09, MOB-12.
- [ ] **CHOIX-40** (validé) Java : poursuite vers une ancienne position du joueur ; aggro gagnée et perdue à la même distance ; attaque possible pendant le retour. Portage : chemin recalculé toutes les 0,3 s, aggro perdue à 8,33 tuiles au lieu de 6,25, retour sans attaquer jusqu'à 2 tuiles du point d'apparition. Raison : évite les hésitations aux limites. Points : MOB-09, MOB-10, MOB-16.
- [ ] **CHOIX-41** (validé) Java : au contact d'un monstre, le joueur revient à sa position précédente ; les monstres se repoussent de 5 ou 10 px/s. Portage : le joueur glisse le long du monstre ; les monstres s'écartent et se contournent. Raison : évite de rester collé. Limite : seul l'axe parallèle au contact peut différer, jamais plus vite que la vitesse normale ; le joueur ne traverse jamais le monstre. Points : JOU-06, MOB-19.
- [ ] **CHOIX-57** (validé) Java : le lapin a deux minuteries d'errance de 2 s, une quand le joueur est à 300 px ou moins, une au-delà (`Rabbit.java:42`, `Mob.java:143, 231`) ; seule celle en service s'écoule, donc franchir cette limite pendant une attente change le temps restant. Portage : une seule minuterie, que la distance du joueur ne change pas. Raison : le lapin ignore le joueur (MOB-12). Limite : seule la durée d'une attente peut différer ; destinations et vitesse inchangées. Points : MOB-11, MOB-12.
- [ ] **CHOIX-42** (validé) Java : un changement d'état coûte une image sans déplacement. Portage : le déplacement reprend dans la même image. Raison : même vitesse quel que soit le nombre d'images par seconde. Limite : une fois retirées les images perdues du Java, les trajets restent à moins de 1 px. Points : JOU-12.
- [ ] **CHOIX-46** (validé) Java : un pas qui touche un mur est refusé en entier, axe par axe ; le joueur s'arrête jusqu'à 2,5 px avant le mur en marche, 5 px en course (mesuré à 60 images/s). Portage : il avance jusqu'au contact. Raison : même arrêt en marche, en course et à toute fréquence d'image. Limite : un pas d'écart au plus ; jamais plus loin du mur que le Java, ni dans le mur ; il ne reste jamais bloqué là où le Java passe. Exception acceptée : avec une seule touche, le joueur peut rester contre un angle que le Java évite, car il s'arrête 1 à 3 px plus loin. Deux essais sur 413 : promenade-20 (39 images, il manque environ 0,55 px) et promenade-35 (encoche entre les objets 2153, 2179 et 2202, 12 images où le Java avance). Une seconde touche suffit pour passer. En diagonale contre un angle, où le Java reste bloqué, le joueur le contourne : un axe finit son pas, l'autre recule juste assez pour le laisser passer (36 essais). Face à une pente à 45°, il s'arrête, comme dans le Java. Mesuré sur le code C#, images immobiles : 2 451 en diagonale contre 3 179 dans le Java, 6 449 avec une seule touche contre 6 722. Points : JOU-05.
- [ ] **CHOIX-63** (validé) Java : une tuile est bloquée dès qu'un obstacle la touche, et le chemin se cherche à 6 tuiles au plus (`Pathfinding.java:19, 63, 88, 142`) ; sans chemin, le monstre s'arrête. Portage : même règle de tuile, recherche plus large. Un monstre peut s'arrêter près d'un arbre si le seul passage est plus étroit qu'une tuile, comme dans le Java. Raison : 19 poursuites sur 2 400, trop peu pour toucher à toute la recherche de chemin. À 30 images/s, une touche peut être lue un pas de 1/60 s plus tôt qu'à 60 : le trajet du joueur peut alors différer, parfois beaucoup près d'un obstacle. Limite : jamais dans un mur, jamais plus vite que la vitesse normale. Points : MOB-14, JOU-05.
- [ ] **CHOIX-77** (validé) Java : rien ne borne la carte en dehors des objets de collision. Portage : le bord de la carte bloque aussi le joueur (`CollisionMap.cs:31`). Raison : une position hors de la carte n'a pas de sens. Limite : sans effet en jeu, le bord est inaccessible à pied. Points : MAP-11.
- [ ] **CHOIX-47** (validé) Java : deux touches opposées tenues ensemble donnent la marche sur place, orientée à gauche ou en haut ; avec une troisième, le joueur monte ou descend en regardant à gauche. Portage : deux touches opposées s'annulent, repos sans changer d'orientation ; l'orientation suit le déplacement réel. Raison : le joueur regarde où il va. Limite : seuls les essais avec cette entrée précise peuvent différer. Points : JOU-12, JOU-13.
- [ ] **CHOIX-48** (validé) Java : un clic à l'image même où la direction change frappe dans l'ancienne orientation. Portage : le joueur se tourne d'abord, le coup part dans la nouvelle. Raison : le coup suit la direction tenue. Limite : seuls les essais avec cette entrée précise peuvent différer. Points : CBT-05, CBT-08.
- [ ] **CHOIX-55** (validé) Java : une recharge de 1 s dure 61 images à 60 images par seconde, celle de 2,2 s en dure 133 : le retrait répété de 1/60 laisse un résidu (`PlayerCharacter.java:469-480`). Portage : 60 et 132 images. Raison : durée déclarée exacte. Limite : une image. Points : CBT-05.
- [ ] **CHOIX-56** (validé) Java : une zone de coup, ou un mur en polygone, qui touche exactement le bord sans le recouvrir compte comme un contact (`AttackingState.java:172`, `CollisionManager.java:60`) ; les murs en rectangle demandent un recouvrement (`CollisionManager.java:42`). Portage : un vrai recouvrement partout. Raison : une seule règle. Limite : l'écart porte sur 0 px. Points : CBT-08, JOU-05.
- [ ] **CHOIX-49** (validé) Java : appuyer sur la touche du set déjà tenu interrompt l'attaque et remet le combo à zéro. Portage : sans effet. Raison : rien ne change, donc rien n'est interrompu. Limite : seuls les essais avec cette entrée précise peuvent différer. Points : CBT-02.
- [ ] **CHOIX-43** (validé) Java : sauvegarde du nom, de la position et des PV. Portage : tout l'état dans un fichier JSON versionné avec copie de secours : aussi set d'armes, orientation, herbes, heure et temps de jeu. Limite : ni les monstres (position, PV, mort, délai de réapparition), ni l'attaque en cours, ni les recharges, ni les flèches en vol. Tout chargement remet donc les monstres à leur point d'apparition, avec tous leurs PV ; le Java ne le fait qu'après une relance du jeu (SAV-03). Raison : complète BUG-11, qui ne porte que sur l'inventaire et les quêtes (DEC-07). Points : SAV-01, SAV-02, SAV-03.
- [ ] **CHOIX-54** (validé) Java : une sauvegarde présente mais illisible affiche « Aucune sauvegarde trouvée », comme un fichier absent ; la cause ne va que dans la console, et il n'y a pas de copie de secours (`SaveManager.java:21-33`, `MainMenuScreen.java:175-178`). Portage : un écran dit pourquoi le chargement a échoué et propose « Annuler » et, selon la cause, « Réessayer » ou « Charger la copie de secours » ; « Aucune sauvegarde trouvée » reste réservé à l'absence de fichier. Raison : le joueur croyait sa partie disparue, et sauvegarder ensuite écrasait le fichier. Ajout (validé) : quand la copie de secours est chargée d'office, un écran le dit avant de lancer la partie (« Sauvegarde abîmée ou absente : une copie plus ancienne a été chargée. »), avec « Continuer » pour seul choix. Raison : le joueur ne savait pas que sa dernière partie était perdue. Points : MEN-02, MEN-04, SAV-01.
- [ ] **CHOIX-61** (validé) Java : la position sauvegardée est reprise sans contrôle (`Main.java:554`). Portage : une position lue dans un obstacle ou hors de la carte est ramenée au point libre le plus proche accessible à pied depuis le Port ; une position non finie renvoie au Port. Un joueur placé malgré tout dans un mur peut en sortir, alors que le Java refuse chacun de ses pas tant qu'il touche le mur (1 essai). Raison : une partie chargée doit toujours être jouable. Points : SAV-01, SAV-03.
- [ ] **CHOIX-70** (validé) Java : rien n'empêche d'ouvrir le jeu deux fois ; les deux écrivent le même `savegame.dat` (`SaveManager.java:6`). Portage : une seule instance à la fois. Raison : deux jeux ouverts écraseraient la même sauvegarde. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : SYS-01, SAV-01.
- [ ] **CHOIX-58** (validé) Java : tout est chargé d'un bloc dans `Main.create` (`Main.java:126-247`), aucune image n'est rendue pendant ce temps ; durée non mesurée. Portage : pendant le chargement de la carte, aucune image ne dure plus de 100 ms. Raison : « sans image figée » n'avait jamais été chiffré. Mesure : la pire image, dans le jeu construit, trois passages, processeur sous 95 % ; pas encore faite. Points : SYS-03.
- [ ] **CHOIX-59** (validé) Java : même chargement d'un bloc, durée non mesurée. Portage : la carte se charge en moins d'une seconde, de l'appel au chargement jusqu'à deux images après la création du décor. Raison : attente du joueur. Mesure : mêmes conditions que CHOIX-58 ; pas encore faite. Points : SYS-03.
- [ ] **CHOIX-44** (validé) Java : mode debug ouvert à tous par F1. Portage : retiré de la version finale, présent dans l'éditeur et les versions de développement, où O s'arrête à 1 PV. Raison : P rend des PV : ce serait une triche. [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main). Points : DBG-01, DBG-02.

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
- [ ] **DAT-04 Sons orphelins** : `Deco/feu`, `Deco/forgeron`, `Menu/boom-cinematic-trailer`, `Weapon/HIT`, `ONE_PARRY`, `BO2`, `BOW_SHOOT1-`, `BOW_SHOOT1--`. `feu`, `forgeron`, `HIT` et `ONE_PARRY` servent dans le portage (CHOIX-24).
- [ ] **DAT-05 Images orphelines** : `player.png`, `red_cube.png`, `Images/QuestBoard.png`, `Player/Null.png` ; `PNJ/` : Choipeau, PNJ03, 05, 07, 08, 09, 11, 12, 14, ethan, jean-claude, pol-mattis, radagast ; `UI/` : item_slot, money_interface, player_armor_bar, icônes AP01 et HP01, icônes d'armes hors sets.
- [ ] **DAT-06 Animations de monstres orphelines** : `mobs/orc*/` death, hurt, walk, run_attack, walk_attack ; `Rabbit_Horned_Attack.png` ; `lucas/demon1.png`, `demon2.png`.
- [ ] **DAT-07 Tilesets hors carte** : Big_Drawbridge_Animated, Big_Misc, Big_Trees_Red, Diagonal_Water, Door_Fence, Fantasy_Chest, Fantasy_Door_Fence, Fantasy_Outside_A1, Fantasy_Outside_A2, Fantasy_Outside_B_Red, Fantasy_Switches, Flags_Banner, Gate_Wood1, Statue.

## 16. Décisions prises et points non déterminés

- [ ] **DEC-01** Quêtes : règles de progression et de rendu. Herbes de soin et oreilles de gobelin n'existent nulle part ; Théon, Boucher, Alchimiste, Capitaine Jean-Claude, Fermiers et Archéologue n'ont pas de PNJ. Décision : CHOIX-34, CHOIX-35 et BUG-02.
- [ ] **DEC-02** Lien entre objets d'inventaire (lance, épée, arc…) et les trois sets d'armes. Effet des armures, potions et nourriture. Décision : BUG-12.
- [ ] **DEC-03** Arc (dégâts, portée, munitions) et blocage (réduction, durée). Décision : BUG-06 et BUG-07.
- [ ] **DEC-04** Équilibrage après correction de BUG-04 et BUG-05, Lucas surtout (95 dégâts, vitesse 400 contre 300 pour la course du joueur). Décision : aucun réglage de difficulté. Les règles déclarées du Java sont gardées, sauf les dégâts de Lucas (CHOIX-36). Le portage est donc nettement plus dur que le Java joué, où 94 à 96 % des monstres n'attaquent jamais (BUG-04, BUG-38) ; c'est voulu. Mesures hors Unity, 200 combats, équipement de départ : 3 gobelins, 200 victoires et 38 PV perdus (Java joué : 200 et 3) ; 3 ogres, 189 et 76 (200 et 4) ; gobelin, 2 ogres et orc, 58 et 97, puis 167 et 82 avec armure et bouclier de niveau 2 ; Lucas, aucune victoire au départ (Java joué : 160), 119 avec l'équipement complet de niveau 3. Quête 1 d'une traite : 100 réussites sur 100. Mesures faites avant la correction du départ des monstres en errance, à rejouer.
- [ ] **DEC-05** Inventaire de départ : les 1760 pièces et 86 boeufs semblent être un reste de test. Décision : CHOIX-31.
- [ ] **DEC-06** Diaporama PPT, tuiles Epitech (calque mur-1, colonnes 168-175, lignes 53-54 depuis le bas) et monstre Lucas : à garder ou non. Décision : tout est gardé.
- [ ] **DEC-07** Prix de revente, réapparition des monstres, pénalité de mort, contenu de la sauvegarde. Décision : CHOIX-30, CHOIX-37 et CHOIX-43.
- [ ] **DEC-08** Accès à la zone Île, sans monstre ni PNJ. Décision : gardée inaccessible (MAP-12).
- [ ] **DEC-09** Monstres figés hors écran : optimisation à garder ou comportement à changer. Décision : CHOIX-38.
- [ ] **NDT-01** Non vérifié en exécution : rendu exact des couleurs et polices, équilibre sonore, fréquence réelle de BUG-17, comportement précis des collisions sur les 7 polygones concaves. Équilibre sonore du portage : [À vérifier à la main](validation-visuelle.md#à-vérifier-à-la-main).
- [ ] **NDT-02** Intention d'origine inconnue pour : `type` de quête (2 pour la quête 2, sinon 0, jamais lu), et la position du tableau (2205 ou 2160).

# Sons : comparaison avec le jeu Java

Comparaison faite par lecture des deux codes, mesure des fichiers et mixage simulé, pas encore à l'écoute dans Unity.

Sources : `SoundManager.java`, `AttackingState.enter()` et `IntroScreen.render()` pour le Java ; `Data/audio.json`, `GameSounds.cs` et `AudioService.cs` pour Unity.

## Sons présents dans le Java

Le Java joue chaque fichier tel quel : volume 1, hauteur 1, au centre, sans boucle ni limite de superposition, et rien ne le coupe.
Niveaux en LUFS (momentané maximal), réglages de volume à 100 %.

| Événement | Déclenchement | Clip | Niveau Java | Niveau Unity (volume) | Hauteur Unity | Boucle | Coupé dans Unity par |
|---|---|---|---|---|---|---|---|
| `intro` | 0,1 s après le début de l'intro | `introScreen` | -8,2 | -14,0 (0,97) | 1 | non | passer l'intro |
| `ONE_SLASH1` | lancement de l'attaque | `ONE_SLASH1` | -22,4 | -20,0 (1,00) | 0,96 à 1,04 | non | retour au menu |
| `ONE_SLASH2` | lancement de l'attaque | `ONE_SLASH2` | -25,0 | -20,0 (1,00) | 0,96 à 1,04 | non | retour au menu |
| `ONE_DODGE` | lancement du blocage | `ONE_DODGE` | -29,3 | -20,0 (1,00) | 1 | non | retour au menu |
| `POL_SLASH1` | lancement de l'attaque | `POL_SLASH1` | -11,0 | -19,0 (0,40) | 0,96 à 1,04 | non | retour au menu |
| `BOW_SHOOT1` | lancement du tir | `BOW_SHOOT1` | -29,7 | -21,7 (1,00) | 1 | non | tir interrompu avant le départ de la flèche, retour au menu |

Déclenchements et clips sont identiques. Écarts :

| Écart | Classement | Raison |
|---|---|---|
| Niveaux rapprochés | voulu | 18,7 dB séparaient `POL_SLASH1` de `BOW_SHOOT1` ; il en reste 2,7. L'intro saturait (crête à +4,4 dBTP). |
| Hauteur variable des coups au corps à corps | voulu | Évite l'effet mécanique d'un son répété. |
| Tir interrompu : son arrêté en 0,05 s | voulu | Le clip finit sur le lâcher de la corde, qui n'a alors pas lieu. |
| Pause ou écran ouvert : effets suspendus, puis repris | voulu | Le monde est arrêté (BUG-24). Dans le Java, le son continue. |
| Fenêtre quittée : jeu et sons suspendus, puis repris au même endroit | voulu | Ne pas mourir pendant un Alt+Tab (CHOIX-60). Dans le Java, le jeu et ses sons continuent. |
| Aucun son d'attaque derrière l'intro et le menu | voulu | Conséquence de la correction de BUG-01. |
| Intro que l'on peut passer, son arrêté avec elle | voulu | Impossible dans le Java. Sans saut, le son finit sur le menu dans les deux jeux. |
| Deux voix au plus par attaque | sans effet | Chaque clip est plus court que la recharge de son attaque. |
| Trois réglages de volume | voulu | Absents du Java (SON-01). |

## Sons ajoutés

Muets dans le Java (SON-01). Les clips viennent de `assets/Audio/SFX`, où le Java ne les utilisait pas. Tous ces écarts sont voulus.

| Événement | Déclenchement | Clip | Niveau (volume) | Hauteur | Boucle | Portée en tuiles | Coupé par |
|---|---|---|---|---|---|---|---|
| `hit` | monstre blessé | `HIT` | -18,0 (0,95) | 0,92 à 1,08 | non | 3 à 14 | retour au menu |
| `death` | mort d'un monstre, à la place de `hit` | `HIT` | -18,0 (0,95) | 0,62 à 0,70 | non | 3 à 14 | retour au menu |
| `hurt` | joueur blessé | `HIT` | -18,0 (0,95) | 0,92 à 1,08 | non | - | retour au menu |
| `playerDeath` | mort du joueur, à la place de `hurt` | `HIT` | -18,0 (0,95) | 0,62 à 0,70 | non | - | retour au menu |
| `parry` | coup reçu de face en bloquant | `ONE_PARRY` | -18,0 (0,47) | 0,92 à 1,08 | non | - | retour au menu |
| `fire` | proximité d'un des 29 feux, 4 au plus à la fois | `feu` | -27,0 (0,43) | 1 | oui | 1,5 à 8 | distance, pause, retour au menu |
| `forge` | proximité de la forge | `forgeron` | -23,9 (0,33) | 0,97 à 1,03 | relancé après 0 à 1,2 s | 2 à 12 | distance, pause, retour au menu |

- Portée : plein volume jusqu'à la première distance, silence à partir de la seconde.
- Feux et forge continuent quand un écran est ouvert en jeu ; la pause les suspend.
- Coups reçus par le joueur : un seul son par image, le plus grave (mort, puis blessure, puis parade).
- Aucun clip de mort n'existe : `death` et `playerDeath` sont `HIT` ralenti.

## Écarts faux

Deux, trouvés en mixant les vrais fichiers hors d'Unity, et corrigés.

| Écart | Mesure | Correction |
|---|---|---|
| Le mixage saturait en combat | crête jusqu'à +5,7 dBFS | `MixLimiter`, sur l'AudioListener : la sortie ne dépasse pas -0,3 dBFS |
| Un coup porté moins de 40 ms avant rendait muet un coup reçu : même événement, donc même délai minimal | 4,9 % des coups reçus à l'épée, 2,1 % à l'arc | événements `hurt` et `playerDeath`, réservés au joueur |

## Cas chargés

Combat contre trois monstres, collé à la forge et à son feu, à l'épée, à la hallebarde et à l'arc : 30 combats simulés de 12 s par arme, réglages de volume à 100 %. `MixTests` rejoue ces cas avec `Data/audio.json` et les vrais clips.

- Limiteur : au plus 6,0 dB de baisse sur les crêtes, 1,1 dB de niveau moyen perdu, actif au plus 23 % d'un combat. Sous le plafond, il ne change rien ; il retarde le son de 2 ms.
- Coup reçu : au pire 2,7 dB sous tout le reste réuni, sur ses 200 premières ms (niveau pondéré K). Le test refuse 6 dB, seuil choisi pour ce contrôle.
- Raccord du feu : saut de -33,7 dB, contre +2,7 dB au plus fort de ses propres crépitements. Aucun clic. Un feu qui démarre au milieu de sa boucle reste aussi sous ses crépitements.
- Empilement borné : 12 voix d'effets, 1 à 3 par événement, 4 feux, 1 forge.

## À juger à l'oreille

- L'intro, 4 à 8 dB au-dessus des effets.
- Les ambiances, 2 à 9 dB sous les effets.
- `HIT` pour les coups portés comme pour les coups reçus, et ralenti pour les morts.
- L'ampleur des variations de hauteur.
- L'effet du limiteur sur les coups les plus forts.

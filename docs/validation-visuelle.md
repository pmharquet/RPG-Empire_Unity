# Validation visuelle du portage

Compare le rendu Unity à la carte 2D d'origine et à la référence de style, sur des vues fixes. La première, `validation-port`, est
celle qui se juge d'abord : le Port, colonnes 164 à 187, lignes 48 à 73.

```powershell
pwsh -File unity/tools/captures/valider.ps1                      # capture dans Unity puis mesure
pwsh -File unity/tools/captures/valider.ps1 -Vues pont,falaise   # quelques vues
pwsh -File unity/tools/captures/valider.ps1 -Vues zone-*,ecran-* # les 12 zones à toute heure et les écrans du jeu
pwsh -File unity/tools/captures/valider.ps1 -Vues nuit-*         # les lampes de chaque zone
pwsh -File unity/tools/captures/valider.ps1 -Vues carte-*        # toute la carte, en neutre
pwsh -File unity/tools/captures/valider.ps1 -SansMesure          # images seules, pour rendre l'éditeur au plus vite
pwsh -File unity/tools/captures/valider.ps1 -SansCapture         # mesure seule, sur les images déjà écrites
```

`-Essais <classe ou test>,…` passe d'abord ces tests EditMode, dans la même session : si l'un échoue ou ne tourne pas, aucune
image n'est prise. Un changement de carte se vérifie ainsi sans payer deux fois son import.

Tout se fait dans une seule session Unity : les vues d'abord, puis les écrans du jeu en mode Play. `captures/manifest.json`
donne la durée du rendu de chacun, en secondes, et dans `times` le temps de jeu de chaque image d'une vue.

Résultats dans `unity/tools/captures/sortie/`, ignoré par git : `rapport.md` (tableau, échecs en tête), `diff/<vue>.png`
(erreurs en rouge, pixels animés ignorés en bleu), `captures/`, `unity.log`. Code de sortie : 0 tout est réussi,
1 au moins un contrôle échoue ou n'a pas pu être mesuré, 2 capture ou mesure impossible.

Pour voir ce qu'un changement modifie, garder les images d'une prise, en refaire une, puis :

```powershell
python unity/tools/captures/avant_apres.py <avant> <apres>   # dossiers des deux prises
```

`sortie/avant_apres/avant_apres.md` classe les images de la plus à la moins changée, avec les cases touchées. À côté, une
planche par image changée : avant, après, changements en rouge. Les pixels animés sont ignorés.

Il faut un GPU, le projet fermé dans l'éditeur, Python 3.10 avec numpy et Pillow, et `unity/tools/reference`.

## Critères

Le calage, les couleurs neutres, la fidélité et l'image de jour sont jugés par `unity/tools/reference/comparer.py`,
avec les seuils écrits dans ce fichier : les deux outils rendent le même verdict, aux écarts acceptés près. Les autres seuils sont dans `criteria` de
`unity/Assets/RpgEmpire/Data/captures.json`.

| Critère | Seuil | Mesure |
|---|---|---|
| Aucun trou | 0 px | fond de caméra magenta, absent de l'art |
| Calage | décalage (0, 0) | `comparer.py` |
| Couleurs neutres | gain 1 ± 0,02 | `comparer.py`, lumière neutre |
| Fidélité au pixel | ≤ 0,1 % de pixels faux, à 3/255 près | lumière neutre contre carte 2D sans ombres portées |
| Pixels opaques | aucun à plus de 3 niveaux | lumière neutre ; dans les vues `carte-*`, tuiles animées comprises |
| Pixels semi-transparents | ≤ 15 niveaux, 24 sur une tuile animée ; ≤ 5 % d'une case à plus de 6 niveaux | idem : l'import les approche par une seule transparence, voir `docs/rendu.md` |
| Jour : art éclairé ou à l'ombre | ≤ 0,1 % de pixels faux, à 8/255 près, transition de 2 px | `comparer.py --ombres --neutre`, avec la capture neutre de la même vue |
| Ciel et lampes | ≤ 0,1 % de pixels inexpliqués, à 3/255 près | à chaque heure, image éclairée contre image neutre |
| Pleine lumière | 1 ± 0,03 fois celle du ciel de cette heure | image éclairée / image neutre, en linéaire, loin des lampes |
| Rapport ombre/lumière | celui du ciel de cette heure ± 0,05 (0,48 à midi) | idem |
| Teinte de l'ombre | écart entre canaux ≤ 0,03 | idem |
| Ombres sans bord de tuile | aucune ombre arrêtée net sur deux bords d'une tuile, dont un vertical, hors des murs | à chaque heure : le soleil vient de biais, une telle plaque est un défaut du relief, sauf le long d'un dénivelé pair |
| Lampes allumées | la plus faible donne ≥ 1,2 fois le ciel, à minuit | dernier quartile de la lumière à 1,5 tuile de la source |
| Direction de l'ombre | 0,5 ± 0,03 px vers la droite par px vers le haut | témoin de `zone-plaine` |
| Longueur de l'ombre | bout à la hauteur du sommet, ± 2 px | idem |
| Ombre collée au pied | ± 2 px | idem |
| Bord de l'ombre | 1,5 à 2 px entre 10 et 90 % | idem, échantillonnage déduit : un bord dur vaut 0 |
| Ordre d'affichage | ≤ 5 % du témoin diffère du jeu Java | `deco-3` et toits devant, le reste derrière |
| Pieds au sol | bords visibles du témoin à ± 1 px | idem |
| Animations | ≤ 0,5 % des pixels animés faux, à 3/255 près, pour un même instant | deux images neutres à 0,7 s d'écart, qui montrent des états différents |
| Animations à l'heure | l'état affiché est celui du temps de jeu, à 30 ms près | temps noté dans `manifest.json`, rapporté aux durées de la carte : 0,1 ou 0,4 s par image |
| Barres de vie | aucun pixel devant un calque du haut, aucun pixel visible faux | vues avec personnages, image neutre ; les pixels que le GPU tranche au hasard sont écartés |
| Sans tremblement | ≤ 0,1 % de pixels changés | caméra déplacée de (7,3 ; 3,3) px, soit (7, 3) après calage |
| Lampadaire visible | lumière proche ≥ 2 fois la lointaine | image de nuit / image neutre |
| Nuit lisible | lumière loin des lampes entre 0,08 et 0,40 | idem |
| Points de contrôle | lumière à la tolérance du point près, moins de 10 % sur chaque canal | couleur sRGB attendue contre couleur mesurée |

**Fidélité.** De 0,1 à 9,5 % des pixels d'une vue ont une transparence partielle dans l'art. Seul le rendu mélangé, comme dans
le jeu d'origine, est juste : une découpe à 0,5 est refusée.

**Tuile absente ou décalée.** Éprouvé sur les 85 952 tuiles de la carte, retirées une à une : 27 retraits visibles passent
inaperçus, 24 d'eau ou de cascade, 2 de l'arbre lumineux et 1 d'herbe. Ces tuiles, presque transparentes ou presque
couvertes, ne changent nettement que de petites surfaces. Leur présence est garantie ailleurs :
`RealMapImportTests.RepaintsEveryCell` compare chaque case de l'import à Tiled, tuile par tuile. Une case décalée de 4 px
échoue toujours ; de 1 ou 2 px, seules des cases d'eau passent, et « calage » surveille l'image entière.

**Écarts acceptés.** `unity/tools/captures/exceptions.json` nomme, case par case, les halos que le mélange linéaire ne peut pas
rendre exactement : 15 lampadaires et l'arbre lumineux, voir `docs/rendu.md`. Chaque case a son écart maximal, en niveaux.
Ses pixels semi-transparents passent jusqu'à cette valeur ; un seul pixel au-dessus fait échouer « écarts acceptés ». Ses
pixels opaques et toutes les autres cases gardent les seuils du tableau. Quand un halo devient plus juste, baisser son maximum.

**Ombres coupées au bord d'une tuile.** Dans l'image, une ombre se décale d'une demi-tuile vers la droite par niveau. Un
dénivelé d'un nombre pair de niveaux, lu dans `Data/relief/relief.json`, donne donc une ombre qui finit pile au bord d'une
tuile : c'est normal. Les autres cases acceptées, au pied de maisons et d'une berge, sont nommées dans `exceptions.json`.

**Ciel et lampes.** `skies` donne la lumière du ciel à chaque heure, au soleil et à l'ombre ; un test la compare à
`DayNightCurve`. Loin des lampes, chaque pixel doit être l'art éclairé par une lumière comprise entre les deux. À portée d'une
lampe de `Data/lights.json`, il doit seulement ne pas être plus sombre que l'ombre ni plus clair que l'art. À midi, torches,
feux et lave brûlent aussi : `comparer.py`, qui ne connaît pas les lampes, ne juge que le reste de l'image. Un toit en pente
peut recevoir jusqu'à 1,5 fois le soleil d'un sol : les niveaux se mesurent donc hors des toits. L'ombre n'est exigée que si
un décor plus haut que le joueur, loin des lampes, couvre 1 % de la vue.

**Carte entière.** Les 25 vues `carte-<x>-<ligne>` couvrent chaque case une fois, en neutre. `sortie/carte.md` donne le nombre
de pixels hors tolérance, vue par vue, puis la liste de toutes les cases concernées, les pires d'abord. Les pixels animés, 9 %
de la carte, y sont jugés aussi, à l'instant d'animation qui explique le mieux l'image.

**Personnages.** `port-personnages` montre le cadre de `validation-port` avec monstres, PNJ et joueur à leur position de
départ, sur leur première image. La référence les dessine comme le portage : triés par profondeur, une ombre ronde aux pieds.
`barre-sous-arbre` montre un lapin dont la barre de vie passe sous les feuilles, cœur visible. Les autres vues ne montrent
que le décor.

**Écrans du jeu.** Images à montrer, interface comprise, en 1920×1080, plus la pause en 4:3 et en 21:9. Rien ne leur est
comparé : on vérifie leur taille, l'absence de trou, qu'elles ne sont pas unies et, hors du 16:9, que l'image garde ses
proportions entre deux bandes noires égales. La place des boutons se juge à l'œil.

**Référence.** La carte 2D, moins ce que l'ombre dynamique remplace : les 914 tuiles `ombresPortees` de
`Data/tiles/ombres-ambiantes.json` et les ombres peintes sous les arbres et la corde à linge (1 148 poses, 90 types), dont
`Data/tiles/ombres-peintes.json` donne les pixels à effacer. Le voile de la Forêt Interdite reste attendu, mélangé comme
dans le jeu d'origine. Sept poses gardent leur ombre peinte : elles dentellent ce voile ou assombrissent l'eau sous un pont.

**Témoins.** Un rectangle vert uni, posé aux pieds d'un personnage fictif, remplace le héros : son placement, ce qui le
cache et son ombre se mesurent sans dépendre des sprites. Il n'apparaît jamais dans l'image neutre. Il utilise le shader
des personnages, donc le même ordre de profondeur (`DepthOrder`), et son origine est au sol, à la hauteur du relief.

**Points de contrôle.** Une couleur attendue à un endroit et à une heure. Elle vient de la courbe de lumière et de l'art,
jamais d'une capture. Une tolérance de 10 % ou plus est refusée : une lumière fausse d'autant doit toujours se voir. Un
éclairage qui a des points n'est pas jugé par les critères généraux du plein jour, qui ignorent les lampes.

## Origine des valeurs

La référence est la vidéo « Converting our Godot JRPG from 2D to 3D » (Megalukes).

| Sujet | Vidéo | Portage |
|---|---|---|
| Caméra | 40° ; sol ×1,5, murs ×1,25 ; écrasement de 4 % | 45° compensée, aucun écrasement |
| Direction du soleil au sol | 30° à droite du fond | 26,6° : soleil (0,5 ; -1 ; 1) |
| Longueur d'ombre au sol | 1,09 × hauteur | 1,12 × hauteur |
| Rapport ombre/lumière | 0,47 herbe, 0,50 terre | 0,48 |
| Bord d'ombre | 1,5 à 2 pixels d'art, lissé | 1,5 à 2 px, un pixel d'écran valant un pixel d'art |
| Ombre du personnage | ronde, 1 m sur une tuile de 2 m, suit la surface pendant un saut | contrôle à l'œil |
| Brouillard | fond des creux et plateaux voilés | coupé par défaut, et dans toutes les captures |

## Vues

`validation-port`, `port-personnages`, une par zone (12), puis `falaise`, `escalier`, `pont`, `sous-toit`, `derriere-arbre`, `eau`, `nuit-lampadaire`, `jour-egout`, `jour-bord-sud`, `jour-ville-48-46` et `barre-sous-arbre`.
Les zones se jugent en neutre, à midi, à 19 h 45 et à minuit.
`lumiere-port` et `lumiere-lampadaire` portent les points de contrôle, à midi, 19 h 45 et minuit. Leurs valeurs sont
celles de `unity/tools/lights/expected_light.json` : les recopier quand il change, un test compare les deux.

Une vue de `captures.json` : `id`, `title`, centre `x` et `row` en tuiles (multiples de 1/48), `lightings` et au besoin
les champs ci-dessous. `lightings` contient `neutral`, obligatoire, et des heures : `day` (midi), `night` (minuit) ou
`"19:45"`, dont l'image se nomme `<vue>_19h45.png`. L'heure est fixée avant la capture et n'avance pas.
- `width`, `height` : taille en tuiles, un nombre pair de pixels ; l'écran du jeu, 20 × 11,25, par défaut.
- `shake` : ajoute l'image décalée pour le tremblement.
- `witnesses` : `id`, `x`, `row`, et si besoin `width`, `height`, `measureShadow`.
- `characters` : ajoute monstres, PNJ et joueur.
- `lamp` : position du lampadaire mesuré à minuit.
- `points` : `id`, `lighting`, `x`, `row`, `color` (sRGB de 0 à 255, moyenne en linéaire du carré), `tolerance` (écart
  relatif de lumière), `reason`, et si besoin `radius` (demi-côté du carré en pixels, 3 par défaut).

Toute heure exige un ciel dans `skies`, ou des points : sinon rien ne la jugerait.

Un écran de `screens` : `id`, `title`, position du joueur `x` et `row`, heure `lighting`, taille `width` et `height` en
pixels, 1920 × 1080 par défaut, et `open` (`inventory` ou `pause`) pour l'écran d'interface ouvert par-dessus.

## Ce que l'outil met dans l'image

La capture se fait hors mode Play : `Awake` et `Start` ne s'exécutent pas. `CaptureScene`, abonné à
`CaptureSession.Preparing(vue, éclairage)`, fait donc le travail du jeu avant chaque éclairage de chaque vue :
- au premier appel, il réimporte la carte, crée tout le décor et renseigne `CaptureSession.Ground`, le relief où se posent
  les témoins ;
- il crée les personnages quand une vue les demande, et les cache pour les autres ;
- il allume les lampes à l'heure de l'éclairage. Elles sont éteintes en neutre.

La scène doit contenir soleil et lampes, voir `unity/tools/remplir-scene.ps1`. Une image importée en cubemap arrête la vue.

`scene` et `content` de `captures.json` donnent la scène ouverte et d'éventuels prefabs à y ajouter.

L'outil règle ensuite la lumière. En neutre, l'ambiante vaut 1, soleil et lampes sont éteints. Aux autres éclairages, le
soleil et l'ambiante sont ceux de `DayNightCurve` à l'heure demandée. Le scintillement aléatoire de l'eau est coupé.

L'outil s'arrête si `m_LightsUseLinearIntensity` ne vaut pas 1 dans `ProjectSettings/GraphicsSettings.asset` : à 0, les
images seraient trop sombres au soleil.

## Brancher le jeu

Les écrans (`screens` de `captures.json`) montrent ce que voit le joueur : monde, personnages et interface. En mode Play,
`GameScreenArranger` y amène la vraie scène, sans rien ajouter au code du jeu :
1. intro passée, puis « Nouvelle partie » par le menu. Sans `-rpgSaveDir`, il refuse : la partie s'écrirait dans celles du
   joueur. `valider.ps1` donne un dossier vide ;
2. joueur posé en (`x`, `row`), à l'heure de `lighting`, le temps que la bannière et les fondus finissent ;
3. jeu figé, toujours au même instant : monstres à leur point de départ, tuiles animées et personnages à leur première image,
   lampes sans scintillement ;
4. écran `open` ouvert par-dessus : `inventory`, `pause`, ou rien.

`GameScreenCapture` le photographie. Au-delà de 60 s, l'écran est en erreur, et les suivants sont quand même pris. Chaque
écran est pris deux fois, les autres entre les deux : si les deux fichiers ne sont pas identiques à l'octet près, il est en
erreur et la seconde prise reste dans `<écran>_again.png`.

**Ces images se jugent à l'œil** : le jeu Java n'en donne aucune au pixel. Le rapport les marque « À JUGER À L'ŒIL », jamais
« OK », et cela ne change pas le code de sortie. Il ne refuse que ce qui se mesure : capture absente, mauvaise taille, trou,
image unie, bandes noires inégales.

Une tuile animée de durée nouvelle demande de revoir `TileCycleSeconds` : `GameScreenTimeTests` le signale.

## Dernier jugement

Du 22 décembre 2026, en deux prises qui n'ont ni la même carte ni les mêmes lampes : leurs verdicts ne se comparent pas.

**23 h 18, commit `1250672a`** (import version 7, lumières de nuit) : 9 vues, 213 contrôles réussis sur 213. Ce sont
`nuit-port`, `nuit-ville`, `nuit-ville-chargee`, `nuit-plaine`, `zone-village`, `zone-cimetiere`, `escalier`,
`port-personnages` et `jour-ville-18-24`. Deux échecs de 20 h ont disparu sans que l'image change :
- `nuit-port` et `nuit-plaine` : 720 pixels semi-transparents, 9 niveaux au plus, sur le bord d'un toit autour de (164, 63).
  `comparer.py` y admet maintenant 6 niveaux ; 31 pixels dépassent encore. Rien ne se voit à taille normale ;
- `port-personnages` : la référence plaçait mal un lapin né dans un obstacle, elle suit maintenant le portage.

**20 h, import version 6, lampes d'avant `53f567d7`** : toutes les autres vues, non reprises depuis. Sur 841 contrôles, 822
réussis, 4 échecs et 15 non mesurés, avec le `comparer.py` d'alors.

| Vue | Résultat de 20 h |
|---|---|
| `zone-foret-sanglante` | échec, art éclairé ou à l'ombre : 0,114 % pour 0,1 % |
| `zone-foret-interdite` | échec, fidélité au pixel : 1 316 px, 0,254 % pour 0,1 % |
| `carte-120-160` | échec, fidélité au pixel : 14 110 px, 0,383 % pour 0,1 % |
| `nuit-lampadaire` | échec, lampadaire visible : 1,9 fois l'ambiante pour 2 |
| `zone-ville`, `zone-port`, `pont`, `eau` | animations à l'heure non mesurées : temps de jeu absent du manifeste |
| `jour-bord-sud`, `jour-ville-48-46`, `barre-sous-arbre` | jamais photographiées |
| les 8 écrans du jeu | absents de cette prise |

`lumiere-lampadaire` a réussi à 20 h avec les lampes d'avant : dix de ses points, à 19 h 45 et la nuit, ont changé depuis et
restent à photographier.

## À vérifier à l'œil

Sur les images de jour et de nuit, puis en jeu :
- ombre ronde sous les personnages, centrée sur les pieds, sans clignotement ;
- une seule ombre par arbre, de jour comme de nuit. `python unity/tools/captures/ombres_peintes.py` dessine une planche
  (ombre peinte gardée, atténuée, retirée) ; avec `--regle`, il réécrit `ombres-peintes.json` ;
- volumes lisibles : falaises, toits et marches se détachent du sol ;
- eau et cascade fluides, sans saut entre les tuiles ni scintillement gênant ;
- Forêt Interdite sombre, sans bord visible au voile ;
- marche en diagonale sans tremblement du héros par rapport au décor ;
- passage progressif derrière un arbre et sous un toit, sans clignotement à la limite.

## À vérifier à la main

Ce que les tests ne peuvent pas montrer : ils simulent les touches et la souris, et tournent surtout dans l'éditeur. À
faire dans le jeu publié, lancé avec `-rpgSaveDir "D:\dossier-de-test"` pour épargner sa propre partie. Le jeu n'a pas de
musique.

| Geste | Ce qu'on doit voir ou entendre | Points |
|---|---|---|
| Lancer le jeu et regarder l'intro en entier, son allumé | elle s'ouvre directement, sans écran « Made with Unity » ; l'image est fluide et le son calé dessus | INT-01, CHOIX-71 |
| Regarder l'icône du fichier, de la fenêtre et de la barre des tâches | celle du jeu, nette partout, jamais celle d'Unity | SYS-01 |
| Relancer le jeu alors qu'il est déjà ouvert | aucun second jeu ne s'ouvre | CHOIX-70 |
| En plein écran, sur le vrai écran : regarder l'image, fermer le jeu, le relancer | image entière, nette, ni coupée ni étirée ; la même après relance | SYS-01, CHOIX-08 |
| Alt+Tab en plein combat, attendre un peu, revenir d'un clic dans la fenêtre | combat et sons suspendus pendant l'absence, puis repris au même endroit ; le clic du retour n'attaque pas | CHOIX-60, SON-01 |
| Options, « Affichage » sur « Fenêtré » ; relancer le jeu ; revenir à « Plein écran » | fenêtre de 1280×720, gardée au lancement suivant ; puis tout l'écran, à la résolution du bureau | CHOIX-08 |
| En plein écran, courir de gauche à droite devant des murs | aucune coupure horizontale de l'image | SYS-01 |
| Vraie souris, dans l'inventaire puis la boutique : un clic, un double-clic, la molette | le clic choisit la ligne ou l'onglet, le double-clic équipe, achète ou vend une seule fois, la molette défile dans le bon sens | CHOIX-06, INV-03, SHP-03 |
| Vraie manette : la brancher en pleine partie, marcher, frapper, ouvrir un cadre, la débrancher | tout répond ; les touches affichées portent le nom gravé sur la manette, puis celui du clavier dès qu'il sert | CHOIX-01, CHOIX-12 |
| Vrai clavier AZERTY : nommer le joueur « Zoé » sans cliquer dans le champ, au lancement puis après un retour au menu, marcher avec ZQSD, ouvrir le tableau | l'accent s'écrit, le joueur avance, les touches affichées sont celles du clavier | CHOIX-01, CHOIX-09 |
| Se battre à l'épée, à la hallebarde et à l'arc, puis marcher autour d'un feu et de la forge | aucun son ne couvre les autres, un coup reçu s'entend toujours ; feu et forge montent en approchant, du bon côté | NDT-01, SON-01, CHOIX-24 |
| Chronométrer dix cycles de l'eau, puis dix de la roue à aubes | environ 12 s dans les deux cas | MAP-05 |
| Fermer la session Windows avec une partie non sauvegardée | le jeu se ferme sans question et ne retient pas Windows | CHOIX-05 |
| En partie, F1, puis O et P | rien ne s'affiche et la barre de vie ne bouge pas | CHOIX-44 |

## Limites

- Les pixels animés sont ignorés, sauf dans les vues `carte-*` et dans les vues `animated`, qui montrent ensemble les neuf jeux de tuiles animées.
- La lumière se juge sur les vues des zones, qui couvrent une petite partie de la carte ; seul le neutre la couvre toute.
- Le jugement de l'ordre d'affichage suppose que le portage garde la règle du jeu Java. S'en écarter volontairement
  demande de déplacer le témoin.

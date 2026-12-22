# Relief et maillage de la carte

`RpgEmpire.Domain.Relief` transforme les calques peints de `assets/rpg-map.tmx` en géométrie 3D, sans changer l'image. C# pur, sans Unity ni lecteur Tiled. Les volumes d'ombre sont ailleurs (`Domain/Shadows`).

## Principe

Une surface de hauteur h, peinte à la ligne S, est en (x, y = h, z = S − h). Donc :

- **Position à l'écran** : `y + z = S`, quelle que soit h. Une tuile couvre toujours son carré, même si le relief est faux ; deux tuiles voisines partagent la même arête à l'écran, donc pas de fissure.
- **Profondeur** : `z − y = S − 2h`. À un pixel donné, elle ne dépend que de h : **le plus haut est devant**.

L'ordre entre deux tuiles ne se joue donc qu'à l'intérieur d'une même case.

## Utilisation

```csharp
GroundRelief ground = GroundSolver.Solve(map, survey);
ReliefSurfaces surfaces = ReliefSurfaces.Build(map, ground, objects, constructions);
List<ReliefMeshBlock> blocks = ReliefMeshBuilder.Build(map, surfaces);   // 100 blocs de 20 × 20
float h = ground.HeightAt(x, L);                                         // personnage en (x, h, L − h)
```

| Entrée | Source |
|---|---|
| `ReliefMap` : calques, `TileDefinition` partagées | carte Tiled + `Data/tiles`. `sols-murs` pour `sol-*` et `mur-*`, `toits-decors` pour `deco-*` et `toit-*` |
| `ReliefLayer.AboveCharacters` | vrai pour `deco-3` et `toit-*` |
| `TileDefinition.LowSides` | `LedgeTiles.LowSidesOf(tileset, id)`, pour la nature `Top` |
| `TileDefinition.Opacity` | `TileAlpha.Classify` sur l'alpha réel de l'image, **toutes frames**, une fois à l'import |
| `ReliefSurvey` | clé `niveaux` de `Data/relief/relief.json` |
| `SurveyedConstruction` | `Data/relief/constructions.json` : `Building`, `Tower`, `Rampart` ou `Canopy`. Sans elles, les toits sont déduits du dessin et passent sous les volumes d'ombre |
| `PaintedObject` | `objets.json` ; `Lying` pour la pose `couche` |
| voile sombre de la forêt | clé `voile` de `Data/tiles/ombres-ambiantes.json`, à donner avec la nature `Overlay` ; les autres `PM_Shadows` sont de nature `Shadow`. La tuile 33 (231 cases) est vide : inutile de la poser |
| pixels d'ombre à effacer | `Data/tiles/ombres-peintes.json`. `reste` = `rien` : nature `Shadow`, sauf les poses d'`exceptions`, à garder telles quelles |

`Tests/EditMode/Relief/GameMap.cs` fait cette conversion et sert d'exemple.

### Préparer à l'import

Solveur, surfaces et maillages se calculent à l'import, pas au lancement du jeu. Mesures sur la carte entière (.NET 9 Release, hors Unity) :

| Étape | Premier calcul | Mémoire allouée |
|---|---|---|
| `GroundSolver.Solve` | 213 à 335 ms | 25 Mo |
| `ReliefSurfaces.Build`, avant les constructions relevées | 35 à 48 ms | 12,5 Mo |
| `ReliefMeshBuilder.Build`, 100 blocs | 110 à 156 ms | 51 Mo |

Le maillage pèse 23,5 Mo : 332 788 sommets, 499 182 indices.

`GroundReliefFile.Write` et `Read` gardent le sol pour `HeightAt`, sans le solveur. Fichier binaire petit-boutiste de 640 016 octets : « GRND », version, largeur, hauteur, puis quatre flottants par case (bas gauche, haut gauche, haut droite, bas droite), ligne du bas d'abord. `Conflicts` n'est pas gardé.

Unity ne relance pas de lui-même un import en échec. Une fois le fichier fautif corrigé, réimporter `Assets/RpgEmpire/Content/Map/World.worldmap` à la main (clic droit, Reimport). D'ici là, le build s'arrête et signale la carte.

## Hauteurs

**Le relevé manuel prime.** Le solveur suit chaque niveau relevé, complète les cases sans symbole connu et contrôle le tout. Sans relevé, il déduit les hauteurs :

- cases plates voisines : même hauteur ;
- colonne de n tuiles verticales : dénivelé de n ;
- escalier : une demi-tuile par ligne, faute de falaise voisine pour le fixer ;
- liseré de plateau : saut libre du côté bas ;
- mur sous un toit : aucune contrainte sur le sol caché derrière.

Il minimise la somme pondérée des écarts (flot de coût minimal, résolu exactement). Le résultat est entier et ne dépend que de l'entrée. Les souhaits non respectés sont dans `GroundRelief.Conflicts` : `StepMismatch` et `Seam`.

Cas particuliers :

- **Eau** : 0,25 sous sa berge, sauf au niveau −1 (canal, fossé). Vue entre des créneaux, dans une case de mur, elle garde le niveau de l'eau voisine : dressée avec le mur, elle sortirait de son ombre.
- **Falaise plus courte que son dénivelé** : elle garde sa hauteur peinte, le niveau du dessus suit le relevé.
- **Escalier du château** : 6 lignes pour 6 niveaux, donc z constant. Le personnage monte en y.
- **Flanc est ou ouest**, large d'une tuile : relie le sol de gauche à celui de droite.
- **Falaise au pied caché** par un coin de son propre plateau : elle est posée depuis le haut, si le sol d'à côté est plus bas de sa hauteur peinte.
- **Rebord de plateau** : dessiné au niveau du plateau, même là où `niveaux` donne celui du bas.
  - Le joueur passe derrière le rebord, au niveau du bas. `GroundRelief` garde donc ce niveau : les pieds ne sautent pas.
  - La tuile, elle, montre le plateau. Posée en bas, elle recevait l'ombre de la case voisine : un carré sombre sur le plateau.
  - Le plateau se lit sur les cases voisines, hors du côté des pierres (`LedgeTiles`). Un rebord peint au-dessus des personnages garde le même niveau d'un bout à l'autre, dessus d'une arche compris.
  - `ReliefSurfaces.Ledges` donne ces cases, avec les deux niveaux.

Ce qui est posé sur le terrain se dresse depuis sa ligne de pied. Les objets de `objets.json` suivent leur ligne relevée, les autres la case la plus basse de leur colonne. Le dessus de la masse forestière est plat, 2 au-dessus de son sol.

### Bâtiments, tours, remparts et auvents

`constructions.json` fait foi, comme pour les volumes d'ombre : une tuile posée plus bas que son volume serait à l'ombre à tort. L'égout est à `niveauPied` + `hauteurFacade`.

| Dessus | Hauteur |
|---|---|
| Faîtage est-ouest | pan avant à 45° depuis l'égout, une demi-tuile par ligne |
| Faîtage nord-sud | constante par colonne : égout, puis +1 par colonne vers le faîte, au plus égout + `hauteurPignon` − 1 |
| Cône | pan à 45° depuis le haut du fût |
| Couronne | créneaux d'une tuile, puis plat à fût + 1 |
| Chemin de ronde | plat, à `niveauPied` + `hauteur` |
| Terrasse | celle du sol, donnée par `relief.json` |

- **Débord** d'une colonne : à égout − 1 pour un faîtage nord-sud. Le débord, et la ligne d'un toit qui mord sur sa façade, ne comptent que là où aucun autre toit n'est au-dessus de ses propres murs.
- **Deux toits sur une case** : le calque du dessus est au bâtiment de devant, celui du dessous au bâtiment de derrière.
- **Toit sous un toit plat qui passe par-dessus** et continue plus loin : visible seulement par ses trous, il en prend la hauteur. S'ils finissent ensemble, chacun garde la sienne.
- **Versant est-ouest derrière un pignon voisin** : tant que son dessin continue sur le même calque, il garde la hauteur de sa ligne, jusqu'à sa tuile de bout.
- **Débord peint sur le toit d'un voisin** : il reste au bâtiment de devant s'il est plus haut.
- **Petit toit peint sur un pignon** : dans le plan du pignon.
- **Cône** : peint dans un seul calque, celui du toit au bas du cône. Les tuiles des autres calques restent au toit voisin.
- **Anneau d'une tour à cône** : le dernier dessus de mur peint sur la dernière ligne du fût suit la façade de la tour. Ceux d'en dessous restent au chemin de ronde.
- **À bas égal** entre deux toits, la tuile est à celui qui monte : le toit plat d'une aile s'arrête là où le pan de derrière commence.
- **Rempart vu de face** (`pied` relevé) : les murs sous sa boîte suivent sa façade, même au-dessus d'une porte. `pied` nul : pas de façade.
- **Bâtiment crénelé** : les murs peints une colonne à côté, jusqu'à une ligne au-dessus du toit, suivent le plan de sa façade (cornes du mausolée).
- **Auvent** : `pan` à 45° ou `plat`, à `niveauPied` + `hauteur`, bord avant au-dessus de `pied`. Ses poteaux ne comptent que là où aucune façade n'est relevée. Le débord d'un toit voisin plus haut passe devant.
- **Chemins de ronde** : ils sont peints au-dessus des personnages. Le joueur passe dessous ou derrière, `GroundRelief` ne les connaît pas.
- **Toit absent du relevé** : pan à 45° si l'égout est droit, horizontal derrière un pignon.

### Corriger

L'import et les tests lisent les mêmes fichiers générés. On corrige donc le script, jamais le JSON, puis on relance le script :

| À corriger | Script | Écrit |
|---|---|---|
| Hauteur du sol, palier, passage, bâtiment, tour, rempart, auvent | `unity/tools/relief_releve/releve.py`, puis `controler.py` | `Data/relief/relief.json` et `constructions.json` |
| Nature d'une tuile de `sol-*` ou `mur-*` | `unity/tools/tiles/sols_murs/generer.py` | `Data/tiles/sols-murs` |
| Nature d'une tuile de `deco-*` ou `toit-*` | `unity/tools/tiles/toits_decors/classer.py` | `Data/tiles/toits-decors` |

`releve.py` compte les lignes depuis le haut, comme Tiled. Détails dans `docs/releve-relief.md`.

## Ordre de profondeur

**Tuiles entre elles.** Dans une case, chaque surface est relevée, coin par coin, au moins à la hauteur de la précédente. Toutes partagent la même diagonale : l'inégalité aux quatre coins vaut donc partout. Le calque k ajoute `k / 256` en y et le retire en z. Le calque supérieur est ainsi strictement plus haut, donc devant, en tout point.

**Personnages.** Dans le jeu d'origine, ils passent après `deco-2` et avant `deco-3`, sans condition. Les positions seules ne le garantissent pas : un sprite de 2,7 tuiles debout au pied nord d'un muret serait coupé par lui. Le maillage fournit donc une **avance de profondeur** par sommet, `DepthOffsets`, qui remplace la hauteur par un niveau de tri :

| Élément | Niveau de tri |
|---|---|
| calque k sous les personnages | `k / 256`, soit moins de 0,05 |
| point d'un personnage, à t au-dessus des pieds | `2 + t` |
| barres de vie (`OverheadLevel`) | `7,5`, plus `1/256` par élément empilé |
| calque k au-dessus | `8 + k / 256` |

Un personnage est donc devant tous les calques du bas si t > −1,95, et derrière tous ceux du haut si t < 6 ; la limite retenue, 5, laisse la place des barres de vie. Un sprite de 2,7 tuiles, avec 0,8 sous les pieds, a t entre −0,8 et 2,7. Le relief n'intervient pas : mur, pente ou hauteur fausse, le résultat est le même. Entre deux personnages, à un pixel donné, t = S − L : le plus au sud est devant. À même ligne de pieds, `MonsterBias` (0), `NpcBias` (1/1024) et `PlayerBias` (2/1024) s'ajoutent à l'avance.

**Dans les shaders** : seule la profondeur est décalée ; la vraie position sert à l'éclairage et aux ombres ([rendu.md](rendu.md#avance-de-profondeur)).

```hlsl
float3 sorted = positionWS + float3(0, 1, -1) * depthOffset;
output.positionCS = TransformWorldToHClip(positionWS);
output.positionCS.z = TransformWorldToHClip(sorted).z;   // caméra orthographique : w = 1
```

`depthOffset` vient du sommet pour le décor, et vaut `DepthOrder.CharacterOffset(h)` pour un personnage. Toutes les passes écrivant la profondeur caméra doivent l'appliquer, pas `ShadowCaster`. Les plans de coupe de la caméra doivent laisser 8 unités de marge.

## Maillage

- Quatre sommets par tuile : bas gauche, haut gauche, haut droit, bas droit. Triangles en sens horaire vus de la caméra.
- `TilePositions` correspond à `TEXCOORD0.xy` de `docs/rendu.md`, retournements compris. `Tiles[i / 4]` donne les frames et leur durée. L'atlas et l'emballage des frames restent à l'import.
- Une tuile opaque supprime tout ce qu'elle recouvre dans sa case.
- Les ombres peintes (nature `Shadow`) sont retirées : 914 tuiles `PM_Shadows` et 768 tuiles d'autres tilesets. Les tuiles qui mêlent une ombre à autre chose (30 types) gardent le reste : leurs pixels d'ombre sont effacés de l'image **avant** `TileAlpha.Classify`.
- Le voile de la forêt (6859 tuiles) se mélange comme les autres tuiles à demi transparentes, trié avec elles : 71 tuiles sont peintes par-dessus.
- Les hauteurs sont arrondies à 1/256 : `y + z` tombe exactement sur la ligne en simple précision.

### Découpe et mélange

Un pixel à demi transparent ne supporte pas la découpe : elle le rend opaque ou invisible. Chaque bloc a donc deux sortes de parties, dans l'ordre de dessin :

| | Découpe (`Blended` = false) | Mélange (`Blended` = true) |
|---|---|---|
| Tuiles | `Opaque`, `Cutout`, `Blended` | `Blended`, `Translucent` |
| Pixels gardés | alpha ≥ `TileAlpha.OpaqueThreshold` (254,5/255) | 0 < alpha < même seuil |
| Profondeur | écrite | testée, pas écrite |
| Ordre | libre, la profondeur suffit | par `Layer` croissant |
| Matériau Decor | `_Blended` 0, `_Cutoff` 0,998 | `_Blended` 1, `_ZWrite` 0, `_Cutoff` 0,998, file 2600 sous les personnages, 3000 au-dessus |

Une tuile `Blended` est dans les deux, avec les mêmes sommets et la même avance : chaque pixel est dessiné une fois et une seule. Un seuil plus bas changerait l'image. Images sans compression ni mipmap. Aucune des deux ne projette d'ombre : c'est le rôle des volumes (`docs/volumes-ombre.md`).

Un mélange ne réunit jamais des tuiles des deux côtés : `ReliefMeshPart.AboveCharacters` dit lequel, et l'ombre ovale des personnages (file 2900) passe entre les deux.

`Layer` est un rang de dessin, pas un calque de la carte. Il croît du dessous vers le dessus des personnages. Deux quads ne se recouvrent à l'écran que dans une même case : l'ordre des calques n'est tenu que là, ce qui regroupe les tilesets en peu de parties.

## Preuve au pixel

Un rasteriseur logiciel (`Tests/EditMode/Relief/PaintedScene.cs`) projette le maillage par la caméra à 45° en simple précision, avec sous-pixels, règle « haut gauche » et tampon de profondeur. Le résultat est comparé à la superposition 2D des calques, privée des mêmes ombres peintes.

```
dotnet run --project unity/tools/relief -c Release -- pixels
dotnet run --project unity/tools/relief -c Release -- personnage 8
dotnet run --project unity/tools/relief -c Release -- rapport
dotnet run --project unity/tools/relief -c Release -- visible
dotnet run --project unity/tools/relief -c Release -- temps
dotnet run --project unity/tools/relief -c Release -- image 40 130 26 24 sortie.png
```

Résultats, toute la carte, 92 160 000 pixels, frames 0 et 1 :

| Rendu | Pixels faux |
|---|---|
| découpe et mélange, avec avance de profondeur | 0 |
| découpe et mélange, positions seules | 0 |
| tout en découpe à 50 % | 22,9 % |

- **Personnages** : sprite de 2,67 × 2,7 tuiles sur 776 positions libres, 12,9 millions de pixels visibles. Avec l'avance, 0 pixel faux. Avec les positions seules, 13,1 % : l'avance est indispensable.
- **Référence indépendante** : même image que `unity/tools/reference/carte.py` (ombres peintes retirées de la même façon) sur le Port, une montagne, l'arbre lumineux et le bord du voile, au pixel près.
- **Témoins** : deux calques inversés, et un personnage dessiné sans l'avance de profondeur, sont bien détectés (`ComparisonDetects…`).
- **Caméra du jeu** : `FeetOnReliefTests` compare les pieds et la tuile vue aux hauteurs du relevé, en six endroits (quai, mer, escalier, falaise, plateau, auvent). Une demi-tuile d'erreur le fait échouer. Il ne tourne que dans l'éditeur Unity.
- **Hauteurs** : sans le relevé, le solveur retrouve 395 des 396 colonnes de falaise marquées fiables.

Le contrôle contre les volumes d'ombre liste les tuiles visibles posées sous un volume :

```
dotnet run --project unity/tools/relief -c Release -- surfaces surfaces.txt
python unity/tools/relief/sous_volumes.py surfaces.txt 163 187 48 73
```

**Écart accepté** : l'ombre d'une maison à faîtage nord-sud peut être plus courte que dans le dessin, de 16 px au plus partout, et de 25 px à la pointe du faîte, à l'égout avant et à l'aile ouest du château. Son volume suit les marches que le relief donne au toit (`SteppedGable`) : plus haut, il les mettrait à tort à l'ombre, ce qui se voit bien plus. Maisons concernées : [volumes-ombre.md](volumes-ombre.md#écarts-admis). Au-delà, ou sur une autre construction, c'est un défaut, que cherche `unity/tools/reference/ombres_constructions.py`.

**Écart accepté** : une bande d'ombre à tort sur la berge au pied du pont-levis ouest, 14 % de la case (35, 57). La berge est relevée à −1, car le mur du pont fait une tuile de haut. La rivière voisine n'est enfoncée que de 0,25 : le volume de l'eau, plus haut que la berge, l'ombre.

**Écart accepté** : 97 colonnes de petits décors sans rapport entre eux (plantes, rochers, souches, clôtures), peints l'un au-dessus de l'autre, sont dressées d'un seul tenant. Ceux du haut sont donc éclairés comme s'ils étaient une à trois tuiles plus haut et plus au sud. Les séparer demande de comparer les pixels des tuiles, que l'import ne donne pas à `ReliefSurfaces`.

**Écart accepté** : sur les rebords (10, 123) et (11, 118), à midi, le joueur garde les jambes à l'ombre alors que la tuile sous lui est au soleil. Il marche deux niveaux plus bas que le plateau dessiné.

Les positions des personnages sont tirées hors des boîtes englobantes des collisions : quelques endroits libres ne sont pas essayés. Le rendu dans Unity n'est pas couvert par cette preuve : la référence mélange en sRGB, comme le jeu d'origine, alors qu'Unity mélange en linéaire avec un alpha corrigé (`RpgToBlend`). Les pixels à demi transparents y diffèrent donc un peu.

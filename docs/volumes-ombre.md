# Volumes d'ombre

Le décor visible est fait de plaques : seules, elles projetteraient des ombres trouées. `RpgEmpire.Domain.Shadows` produit les volumes invisibles qui projettent à leur place.

## Utilisation

Les volumes de toute la carte sont livrés dans `Data/ombres/volumes.txt` :

```csharp
IReadOnlyList<ShadowBlock> blocs = ShadowVolumeText.Read(new StringReader(texte));
```

Pour les recalculer depuis les relevés : `ShadowVolumeGenerator.Generate(sources)`. Le test explicite `WriteDataFile` réécrit le fichier.

Par bloc de 20×20 tuiles, rangé par coordonnées logiques du pied (`Column`, `Row`) :

- `Mesh` : sommets et triangles en coordonnées du monde (`z = L − h`), sens horaire vu de l'extérieur. À poser à l'origine.
- `Plates` : plaques à découper avec le dessin de l'objet (alpha clip), sur le même motif de tuiles.

Ne pas créer un objet par plaque, encore moins par tuile : chacun coûte un appel à la passe d'ombre. `PlateMeshBuilder` réunit celles d'un bloc en un maillage par planche, sans changer un pixel de la découpe :

```csharp
// motifs : id d'objets.json -> new PlateTile(dx, dy, planche, numéro) pour chaque élément de « tuiles »
// EstSurLaCarte(colonne, ligne, tuile) : un calque de la carte porte cette tuile dans cette case, ligne 0 en bas
foreach (PlateMesh maillage in PlateMeshBuilder.Build(bloc.Plates, motifs, EstSurLaCarte))
{
    // maillage.Tileset : matière ; maillage.Mesh : sommets et triangles ;
    // maillage.Texels : par sommet, U et V dans la tuile, et numéro de la tuile
}
```

Une tuile seule (`Fantasy_Outside_C:217`, `Waterwheel:0`) est reconnue sans motif ; un autre id inconnu lève `ArgumentException`.

Côté rendu :

- volumes et plaques en `ShadowCastingMode.ShadowsOnly` ; décor visible en `Off`, sinon il s'ombre lui-même et le retrait ne sert plus ;
- **ne pas calculer de normales** : le biais de normale d'URP écarterait les faces et ouvrirait des fentes ;
- cheminées et lucarnes (pose `toit`) ne sont pas dans ce fichier : leur `z` dépend du toit construit. Leur propre dessin projette (`ShadowCasters.AddRoofObjects`), sauf la fumée.

## Format du fichier

Texte UTF-8, un élément par ligne, champs séparés par une espace, point décimal. La lecture refuse, avec le numéro de la ligne, tout type inconnu, tout champ de trop ou manquant et tout miroir autre que 0 ou 1.

| Ligne | Contenu |
|---|---|
| `ombres 1 20` | en-tête : version du format, côté d'un bloc |
| `b colonne rang` | début d'un bloc ; tout ce qui suit lui appartient, jusqu'au `b` suivant |
| `s x y z` | sommet |
| `t a b c` | triangle, rangs des sommets dans le bloc à partir de 0, sens horaire vu de l'extérieur |
| `p objet x bas z largeur hauteur miroir` | plaque verticale à découper avec le dessin de `objet` : id de `objets.json`, ou `planche:numéro` pour une tuile seule (`Fantasy_Outside_C:217`, le linge ; `Waterwheel:0`, la roue du moulin) ; `x` est son bord gauche, `miroir` vaut 0 ou 1 |

- **Unité** : la tuile (48 px).
- **Repère du monde** : `x` vers la droite, `y` vers le haut, `z` vers le fond. Origine au coin bas gauche de la carte. Un point se dessine à la ligne `L = y + z`, comptée depuis le bas ; ligne Tiled = `199 − L`.
- **Hauteur absolue, pas mesurée depuis le sol local** : 0 est la plaine. Un arbre sur un plateau de niveau 6 commence à `y = 6`.
- **Bas à −2** : les volumes pleins descendent sous le sol. Ponts, débords de toit, cônes, auvents et objets ont un dessous réel ; maisons et remparts s'arrêtent à leur pied.
- **Retrait compris** : tout est décalé de (+0,0208 ; −0,0417 ; +0,0417). Le retirer pour comparer aux positions du relevé.
- Un volume est rangé dans le bloc de son pied et peut en dépasser : pour une zone, trier sur les sommets, pas sur le bloc. Le Port (colonnes 164 à 187, `L` 48 à 73) est dans les blocs (8, 2), (8, 3) et (9, 3).

## Entrées

`ShadowSources` est rempli hors du domaine. `Tests/EditMode/Shadows/SurveyReader.cs` est la lecture de référence.

| Propriété | Origine |
|---|---|
| `Levels`, `WaterDepth`, `Slopes`, `Bridges` | `relief.json` ; `Slopes` réunit les escaliers et les raccords de type `pente` |
| `Buildings`, `Towers`, `Walls`, `Awnings` | `constructions.json` |
| `Objects` | `objets.json`, poses `debout` et `falaise` ; linge pendu et roue du moulin lus dans les calques de la carte |
| `Cover` | tuiles posées, une chaîne par ligne L (ci-dessous). Obligatoire |

| Symbole de `Cover` | Cases |
|---|---|
| `~` | dernière tuile de sol de genre `water`, et niveau différent de −1. Sans lui, l'eau, enfoncée de 0,25, serait à l'ombre de son propre plateau |
| `.` | le reste |

Le linge et la roue du moulin ne figurent ni dans `constructions.json` ni dans `objets.json` : chaque tuile posée devient une occurrence de 1×1, nommée `planche:numéro`. Celles de la roue (`Waterwheel`, calque `mur-3`) se dressent au même plan, `z` = 82,25 : `FootPixels` = 12 − 48 × rang de la rangée depuis le bas.

## Volumes

| Élément | Volume |
|---|---|
| Palier, falaise | boîtes de même niveau, du bas commun (−2) au sol. Les cases cachées derrière un plateau prennent le niveau du bas ; là où deux cases dessinées se superposent, la plus basse l'emporte |
| Falaise oblique | le coin avant de chaque marche est coupé en biais : un escalier de boîtes s'ombrerait lui-même. Les deux angles du bloc est du château aussi (`WallOutlines.CutCornersOf`) |
| Berge | au sud et à l'ouest d'une eau enfoncée, à la hauteur de l'eau : la berge et son ombre sont déjà peintes dans la tuile d'eau. Au nord, reculée de 0,25 : l'eau se dessine jusque-là |
| Plaine | seulement à moins de 2 tuiles d'un creux (canal, fossé) |
| Forêt | rien : l'ombre de feuillage peinte au pied des lisières suffit. Des parois l'assombrissaient une seconde fois, en rectangles |
| Escalier, pente | coin plein, 0,25 sous la ligne de pente à cause des marches |
| Maison | corps, du pied à l'égout, et toit à 45°. Pas plus bas : l'eau enfoncée se dessine jusque sous la façade. Terrasse : rien, le relief la porte |
| Pignon | une couche par marche du relief, aussi haute qu'elle et reculée jusqu'à la dernière ligne dessinée (`SteppedGable`). Un volume au vrai faîte ombrerait le pan, que le relief découpe en marches. Aile ouest du château, qui finit dans le toit de son annexe : rampants à 45° une tuile sous l'égout. Ombre un peu courte par endroits, voir « Écarts admis » |
| Égout droit de pignon | une lame d'un pixel, cachée sous la tuile de débord, et un coin contre chaque mur collé au flanc droit (`SteppedGable.AddEavesShade`). Pleins, ils ombreraient le débord |
| Rive de pignon | débord de 9 px de chaque côté, sur 0,2 d'épaisseur, une ligne derrière la façade : plus près, le dessin est coupé en biais. À droite, elle finit derrière le pignon arrière, en biais elle aussi |
| Halle, appentis, auvent | toit de 0,2 d'épaisseur, plat ou à 45°, rien dessous. À plat, il s'arrête à 0,2 du mur du fond, visible entre les faîtes |
| Mausolée | prisme sous sa terrasse octogonale, contour dans `WallOutlines`. Ses cornes ne projettent rien |
| Tour | fût arrondi devant, profond de 1,7 ; couronne de 1 de haut et 0,7 de profondeur, ou cône de 2 dont le pan avant est à 45° et qui déborde de 0,29 (0,33 pour `tour-chateau-ouest`, dessinée plus large) |
| Rempart | prisme sous le chemin de ronde, du pied au parapet nord (0,33 de la dernière ligne). Tronçons obliques, raccords et porte sud ouverte : contours dans `WallOutlines` |
| Pont | tablier de 0,2 d'épaisseur, rien dessous ; sa tranche avant fuit à 45°, sinon elle dépasserait sur l'eau |
| Arbre, objet | plaque découpée dans le dessin, au plan de ses pieds ou de son tronc |
| Linge pendu | plaque d'une tuile, dressée au sol de sa ligne |
| Ras du sol, couché, flamme, clôture | rien |

Les surfaces visibles doivent suivre la même géométrie : pan avant d'un toit est-ouest en `y = H + (z − z_façade)`, sprites au `z` de leurs pieds. Un toit construit plus bas que son volume serait à l'ombre.

### Écarts admis

L'ombre d'un pignon peut être plus courte que celle du vrai toit, jamais plus longue de plus de 2 px :

- **16 px au plus** partout ;
- **25 px au plus** à la pointe du faîte, sous l'égout contre trois murs voisins et à l'aile ouest du château. Pour les combler, le volume devrait dépasser les marches du relief : il remettrait le toit à l'ombre.

Écarts de plus de 16 px, mesurés sur les volumes livrés. Après la flèche, la construction qui reçoit l'ombre ; sans flèche, le sol.

| Endroit | Maisons |
|---|---|
| Pointe, 23 px au plus | `village-91-95`, `village-118-90`, `ville-0-3`, `ville-8-11`, `ville-20-30`, `ville-21-3`, `ville-32-36` (17 px), `ville-48-31` ; `ville-0-34` → `ville-0-40`, `ville-1-21` → `ville-0-27`, `ville-1-52` → `ville-0-58`, `ville-3-1` → `ville-4-4`, `ville-6-26` → `ville-4-33`, `ville-6-39` → `ville-4-46`, `ville-6-57` → `ville-4-64`, `ville-14-19` → `ville-12-26`, `ville-15-39` → `ville-14-44`, `ville-36-34` → `ville-37-37`, `ville-44-38` → `rempart-nord` (17 px), `ville-54-23` → `ville-52-30`, `ville-54-38` → `rempart-nord` et `rempart-est`, `cathedrale-nef` → `rempart-nord-ouest` |
| Égout sur un mur voisin, 25 px au plus | `ville-30-20` → `ville-34-21` (12 lignes de pixels), `ville-44-38` → `ville-48-46` et `cathedrale-nef` → `cathedrale-transept` (4 lignes) |
| Aile ouest du château, 25 px au plus | égout → `chateau-corps`, pointe → `chateau-annexe-ouest` |

`ville-0-65`, `ville-10-37`, `ville-40-21` et `village-102-85` n'en ont aucun.

Autres écarts admis :

- **Rebord nord d'un plateau** : là où le relief le dessine plus haut que le niveau de marche, l'ombre du plateau s'arrête une case trop tôt à l'est. Les volumes suivent `niveaux`, donc le niveau de marche.
- **Mausolée** : ombre trop étroite de 18 px à droite, de 23 px à gauche et de 29 px au plus à la pointe, et détachée du pied du mur d'une demi-case. Le volume suit sur toute sa hauteur la terrasse octogonale (`x` de 19,34 à 21,64), alors que la façade est dessinée de 19 à 22. Piste, non essayée : ajouter une paroi mince de 19 à 22 au plan de la façade, en vérifiant qu'elle ne passe devant aucune surface vue en haut du mur.
- **Neuf objets retournés sur la carte**, dont l'ombre garde le sens d'origine, 16 px d'écart au plus : `tonneaux-couches` en (49, 44), (11, 35) et (45, 29), `tonneau-et-caisse` en (48, 44), (10, 35) et (44, 29), `peau-tendue-profil` en (27, 27), `caisse-couvercle` en (26, 16), et le coin haut gauche de `meule-de-foin` en (162, 57). Cause : `objets.py` ignore le miroir des motifs d'une seule colonne, et `miroir` vaut pour tout l'objet, pas pour une tuile. Correction possible : lire le sens de chaque tuile sur la carte en construisant la plaque.

## Contrôle sur la carte

`VisibleSurfaces_AreNeverBehindAVolume` parcourt ce que la caméra voit, 36 points par tuile, sur le maillage réel du relief. Il échoue si un volume passe devant une surface visible, et donne la tuile, la hauteur de la surface et celle du volume. Un point isolé par tuile est admis : contour en polygone contre dessin en pixels.

## Retrait

Un volume confondu avec la surface visible s'y ombrerait par endroits : la carte d'ombre ne connaît la profondeur qu'au centre de ses texels.

**Principe** : tout volume est translaté le long du rayon, de `d / 24` avec `d = (0,5 ; −1 ; 1)`. Soit 1 px à droite, 2 px en bas, 2 px au fond, et `δ = 1,5 / 24 = 1/16` de tuile sur le rayon.

**Aucune ombre fausse ne peut en naître.** Un point `P` est à l'ombre du volume `V` reculé si le rayon qui part de `P` vers le soleil touche `V` au-delà de `δ`. C'est une partie du rayon d'origine : on ne peut que perdre de l'ombre, et seulement là où le rayon quitte `V` à moins de `δ` de `P`, au contact. Plus loin, le contour de l'ombre ne bouge pas. Un retrait face par face déplacerait ce contour et ouvrirait des fentes entre colonnes ; une translation commune les garde jointives.

**Valeur.** Erreur de profondeur d'un texel de côté `t` : `t · (√2 / 2) · tan θ`, avec `θ` l'angle entre soleil et normale. Champ de 20 × 8 × 80 tuiles, donc sphère de 82,9 de diamètre, sur 4096 texels : `t = 0,0202`.

| Face | cos θ | Recul minimal | Marge à 0,0625 |
|---|---|---|---|
| Sol, façade | 2/3 | 0,016 | ×3,9 |
| Flanc ouest | 1/3 | 0,040 | ×1,5 |
| Pan est d'un toit à 45° | 0,236 | 0,059 | ×1,06 |

Si la portée des ombres augmente ou si la carte passe à 2048, le retrait doit croître d'autant (paramètre `setback`).

## Budget

| | Budget (testé) | Carte livrée |
|---|---|---|
| Triangles de volumes | 30 000 | 14 234 en 80 blocs |
| Bloc le plus lourd | 1 500 | 828 |
| Plaques | | 865, soit 4 245 tuiles réunies en 156 maillages |

Vue de 20 × 11,25 tuiles, avec 2 tuiles de marge : 12 appels de plaques au pire (coin 104, 116), contre 209 une par une (coin 178, 138). Calculé sur les boîtes englobantes, non mesuré dans Unity.

Un motif d'`objets.json` liste parfois plusieurs tuiles pour une même case : ce sont des variantes (6 pour `tonneau`). `PlateMeshBuilder` ne garde que celle qui est posée sur la carte ; une tuile du motif absente de la carte, ou hors de ses bords, ne projette rien. Une plaque dont aucune tuile n'est posée est refusée.

## Ombres peintes

Les ombres de `PM_Shadows` tombent du même côté que les nôtres, vers la droite. Elles diffèrent en longueur : une bande de 0,5 à 0,75 tuile quelle que soit la hauteur, contre `h / 2` ici, soit trois à quatre fois plus pour une maison. Les laisser sous les ombres calculées assombrirait deux fois : `ombres-ambiantes.json` sépare le voile de forêt, à garder, des ombres portées, à retirer. Les ronds sous les arbres sont dans `Fantasy_Outside_D`, classés `shadow`.

## Limites

- Premier éperon d'une falaise oblique qui monte vers l'est : ouvert des deux côtés, il ombre sa voisine.
- Arbres et objets : la plaque n'a pas d'épaisseur. Vue de profil par le soleil, son ombre serait plus fine que celle d'un vrai volume ; avec le soleil fixe du jeu, elle garde la silhouette du dessin.
- Clôtures et poteaux de hangar : aucune ombre, écart accepté.
- Lumières ponctuelles : le retrait est calculé pour le soleil seul.
- Là où le relief pose un toit plus bas que `constructions.json`, le volume dépasse et l'ombre à tort : le contrôle ci-dessus le signale. Relief et relevé se livrent ensemble.

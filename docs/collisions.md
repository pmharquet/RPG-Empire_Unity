# Collisions, grille de marche et zones

Code : `unity/Assets/RpgEmpire/Domain/World/`, C# pur. Tests : `Tests/EditMode/World/`.

## Repère

Tout est en tuiles dans le plan logique (x, L), L vers le haut de la carte, en `double`. `MapCoordinates.FromTiled` convertit les pixels Tiled (axe vers le bas) ; `MapCoordinates.ToTiles` convertit une valeur du jeu Java (axe déjà vers le haut).

La position logique du joueur est celle de ses pieds, 24 px sous sa position Java (le centre du sprite). `Footprint.Player` part donc de ce point : 30×20 px, de x−15 à x+15 et de L à L+20. L'apparition est en (8300, 2506).

## Construire la carte

```csharp
var coordinates = new MapCoordinates(200, 200);
var builder = new CollisionMapBuilder(coordinates);
builder.AddRectangle(id, x, y, width, height);   // pixels du TMX
builder.AddEllipse(id, x, y, width, height);
builder.AddPolygon(id, x, y, points);            // points relatifs à (x, y)
CollisionMap map = builder.Build();
```

- Rectangles : ceux qui sont inclus dans un autre sont retirés, ceux de même bande qui se touchent sont soudés. 1790 rectangles valides deviennent 1717, surface couverte identique.
- Ellipses : 441 cercles et 29 ellipses exactes (MAP-07).
- Polygones : les 7 concaves sont découpés en morceaux convexes, surface identique.
- `builder.Rejected` liste les formes sans surface ou croisées. Sur la carte actuelle : le rectangle 1649 seul.

## Déplacer une entité

```csharp
MoveResult move = map.Move(Footprint.Player.At(position), deltaX, deltaL);
position = new TilePoint(position.X + move.DeltaX, position.L + move.DeltaL);
```

- X est résolu avant L, l'axe libre continue (JOU-05).
- Différence avec le Java : l'axe bloqué avance jusqu'au contact au lieu d'annuler tout le pas, et le trajet entier est testé. Le résultat dépend moins de la durée de frame et aucun mur fin n'est traversé.
- L'arrêt laisse 0,001 tuile (`ContactSkin`), pour que la position puisse être stockée en `float`. Une entité qui vise un point collé à un mur s'arrête donc à 0,001 tuile de lui : la tolérance d'arrivée doit être supérieure.
- Une boîte déjà dans un obstacle ne bouge que si l'arrivée est libre.
- Hors de la carte, tout est bloqué. Deux boîtes qui se touchent ne se chevauchent pas.

`map.IsBlocked(rect)` teste une boîte, `map.Query(rect, results)` donne les formes touchées. Les monstres et les PNJ ne font pas partie de cette carte.

## Grille de marche

```csharp
var grid = new CollisionGrid(map);               // Domain/Monsters, une fois au chargement
bool walkable = grid.IsWalkable(x, y);           // colonne, ligne depuis le bas
bool free = new Footprint(boxSize).CanSweep(grid, from, to);
```

Une tuile est bloquée dès qu'un obstacle la touche, avec sa forme exacte ; un simple contact de bord ne suffit pas. Hors de la carte, tout est bloqué. La même grille sert à toutes les tailles de monstre : `Footprint.CanSweep` et `PathFinder` tiennent compte de la boîte. Un trajet droit autorisé par `CanSweep` est libre dans la géométrie exacte, diagonales comprises.

## Zones

`ZoneMap.FindAt(point)` renvoie la première zone qui contient le point, dans l'ordre du calque, ou `null`.

## Volumes 3D

`shape.Extrude(height, baseHeight)` décrit un volume droit posé au sol, où L devient z :

| Forme | Volume | Données utiles |
|---|---|---|
| rectangle | `Box` | `Footprint` |
| cercle | `Cylinder` | `Footprint.Center`, `Radius` |
| ellipse | `ConvexPrism` à 64 côtés, resserrés aux pôles | `Outline` |
| polygone | `ConvexPrism` par morceau convexe | `Outline`, sens trigonométrique dans (x, L) |

Le jeu ne crée pas ces volumes : `CollisionMap` décide seule des déplacements et des arrêts de flèche (raisons et mesures dans `architecture-unity.md`, § 6). `ObstacleVolumes.Create(map)`, dans `Tests/PlayMode/World/Collisions`, les pose dans la scène pour contrôler le domaine : un objet par bloc de 25×25 tuiles, plus quatre boîtes au bord de la carte, sur la couche `Obstacle`.

- Un point au sol (x, L) à la hauteur h s'interroge en `(x, h, L)`, avec h entre 0 et `ObstacleVolumes.Height` (2 tuiles). Ne pas passer par `WorldProjection.ToWorld`, qui recule le visuel selon sa hauteur.
- `SweepRule` juge chaque arrêt de la physique : jamais après le contact exact, et toujours contre un obstacle à portée de la marge de PhysX, soit 0,5 % de la plus petite demi-dimension de la boîte.
- Contre un prisme seulement, `PrismTolerance` admet deux écarts de plus :
  - **trop tard**, si PhysX a pu rogner le contour : 1,5 × T au plus, avec T = 0,0007 × max(1, (largeur + profondeur + hauteur) / 2). Il abandonne les sommets à moins de T de l'enveloppe, puis fusionne les faces presque alignées. Sur la carte, cela concerne les 29 ellipses (0,0029 tuile au plus) et un triangle ; les 87 autres prismes gardent tous leurs sommets et n'ont droit à rien ;
  - **trop tôt**, de 0,0001 tuile au plus : PhysX traite comme plats quatre points de contact presque coplanaires.
- Ces seuils viennent du code public de PhysX 4.1. Ils n'ont pas été lus dans la version d'Unity ; les arrêts mesurés dans l'éditeur concordent.
- Le rapport `ARRETS` donne la plus grande part de la borne utilisée, et une ligne `ECART` détaille chaque écart.
- `VolumeFaultTests` vérifie que la borne ne cache pas une panne : chaque obstacle rétréci de 0,01 tuile, puis absent, doit être vu à chaque tir. Seule exception, un triangle large de 0,0004 tuile, plus mince que la borne.
- Le prisme d'une ellipse est inscrit dans la forme exacte : une flèche s'y arrête au plus 0,35 px trop loin (calcul sur les 29 ellipses de la carte). Les tests comparent donc la physique au prisme, pas à l'ellipse.

## Accessibilité (MAP-12)

Simulation depuis l'apparition, avec la boîte du joueur :

- les 12 PNJ, le tableau et la boutique sont atteints, au pas de 12 px ;
- toutes les zones sont atteintes, sauf l'Île ;
- l'Île et les bords de carte sont hors d'atteinte, même par un passage étroit. Le test utilise un pas de 4 px et une boîte rognée de 2 px par côté : tout trajet continu du joueur aurait un équivalent sur ce réseau.

## Apparition des monstres

Le point du calque `mob` est le coin bas gauche du monstre (MAP-09). Ses pieds sont à ce point plus `feetOffset` (`Data/animations.json`). Si la boîte y touche une tuile bloquée, `Monster` part de la tuile libre la plus proche, à moins de 1,5 tuile sur la carte actuelle.

## Herbes de soin

`Data/herbs.json` propose 12 emplacements, 6 en Forêt et 6 en Plaine : `x` et `l` sont en tuiles, au pied de l'herbe. Chacun est au centre d'une tuile d'herbe sans obstacle, à plus de 5 tuiles des autres, et le joueur peut marcher dessus.

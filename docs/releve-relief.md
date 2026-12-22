# Relevé du relief

Vérité terrain des hauteurs de `assets/rpg-map.tmx`, relevée à l'œil et contrôlée par script. Elle sert d'entrée de correction au solveur de relief et de test de ses résultats.

- Données : `unity/Assets/RpgEmpire/Data/relief/relief.json` et `constructions.json`, **générées**. Les corrections se font dans `unity/tools/relief_releve/releve.py`.
- Outils (Python, Pillow, numpy), depuis `unity/tools/relief_releve/` : `python releve.py` écrit les JSON, `python controler.py` les contrôle (code 1 si erreur), `python couleurs.py <dossier>` rend neuf images en fausses couleurs.

## Repère

- `x` : colonne, de 0 à 199. `L` : ligne depuis le **bas**, soit `199 − ligne Tiled`. Toutes les bornes sont incluses.
- `pied` : `L` de la dernière case verticale. La ligne de contact avec le sol est son bord bas, `y = pied`.
- Niveaux entiers en tuiles, absolus. 0 est la plaine (Ville, Port, Village, champs, mer). La case `(x, L)` de niveau `h` se place en `z = L − h`.
- Les cases sont celles où le sol est **dessiné**, pas son emprise au monde.
- Là où le joueur passe derrière un rebord de plateau, le niveau est celui où il **marche**, pas celui du plateau dessiné. `ReliefSurfaces` relève la tuile (voir `relief.md`).

## `relief.json`

| Clé | Contenu |
|---|---|
| `niveaux` | 200 chaînes de 200 symboles, `niveaux[L][x]`. Chiffre = niveau, `-` = −1, `\|` = falaise ou cascade, `/` = pente ou escalier, `#` = mur ou quai |
| `paliers` | régions planes : niveau, boîte, nombre de cases, surface dominante, `praticable` |
| `raccords` | passages sans escalier ni falaise peinte. `cases` = `[x0, x1, L]`. `pente` : rampe à construire. `falaise-non-dessinee` : dénivelé imposé par les voisins, rien n'est peint |
| `escaliers` | cases, niveaux bas et haut. `profondeur` = lignes dessinées − dénivelé, soit la profondeur `z` disponible |
| `ponts` | `niveauTablier`, `niveauDessous`, `dessous` (eau ou fosse), `passageDessous` pour le joueur |
| `falaises` | colonnes voisines identiques regroupées : `pied`, `hauteurDessinee`, niveaux haut et bas |
| `flancs` | dénivelés sans face dessinée, par côté. `lisere` faux : le plateau n'a pas de bord peint, la limite vient des collisions |
| `enfoncementEaux` | retrait visuel sous le niveau du palier, en tuiles |

**Falaises** : `type` vaut `falaise`, `cascade` ou `flanc` (colonne vue de côté, même niveau au-dessus et au-dessous : sa longueur n'est pas une hauteur). `fiable` est vrai si `hauteurDessinee` égale le dénivelé, hors diagonales. Un test du solveur doit se limiter aux entrées fiables ; ailleurs, les niveaux priment.

**Eaux** : le canal de la ville est à −1, comme le fossé de la porte sud. Les rivières, la mer et la lave gardent le niveau de leur berge, car celle-ci est peinte dans la tuile d'eau : un niveau −1 décalerait l'image d'une tuile. Leur creux est donné par `enfoncementEaux`, estimé à l'œil.

## `constructions.json`

| Clé | Contenu |
|---|---|
| `batiments` | `x0`, `x1`, `pied`, `niveauPied`, `hauteurFacade` (hors pignon, `null` si coupée par la carte), `toit`, `toitL1` (dernière ligne du toit), `hauteurPignon` ou `lignesToit`, `profondeurEstimee` |
| `tours` | `hauteurFut` hors couronne, `sommet` : `couronne` ou `cone` |
| `remparts` | boîte du chemin de ronde **à l'écran**, `hauteur`, `pied` de la façade visible (`null` si aucune) |
| `auvents` | toits ouverts dessous : `pied` des poteaux, `hauteur` du bord avant, `toit` : `plat` ou `pan` (45°, montant vers le fond), `toitL1` |
| `canalCouvert` | tronçons où le canal passe sous une rue ou un rempart |

`profondeurEstimee` n'est pas mesurable sur une vue de face. Faîtage est-ouest : pente de 45° supposée, profondeur = lignes de toit visibles. Faîtage nord-sud : longueur visible du faîtage derrière le pignon.

## Contrôles

- Grille complète, sans case indéterminée.
- Zone praticable recalculée depuis l'apparition au pas de 6 px, avec la boîte du joueur arrondie à 24×24 px : aucun changement de niveau hors pente ou escalier.
- Chaque escalier et chaque raccord touche ses deux niveaux.
- Constructions confrontées au dessin sur les douze calques (`controler_constructions.py`, utilisable seul) :
  - chaque façade a au moins une colonne en mur sur toute sa hauteur ;
  - le mur dessiné s'arrête à la ligne où le relevé place le toit ; un rempart a sous ses planches les lignes de mur relevées ;
  - tout mur ou toit dessiné appartient à une construction, une falaise ou un objet ; toute case relevée est dessinée ;
  - deux toits peints sur une même case demandent deux constructions.
- Une fausse alerte se range dans `EXCEPTIONS`, avec sa raison. Le texte exact fait foi : si l'alerte change, elle ressort.
- **Limites** : les constructions sans passage visible du mur au toit sont listées à part, leur hauteur reste à contrôler à l'œil. Une erreur d'une colonne sur la largeur échappe au contrôle une fois sur trois environ, une erreur d'une ligne sur la façade une fois sur quinze.

## Écarts connus dans la carte

- **Falaises trop basses** : `x` 77 à 85, `L` 168 à 170, une tuile dessinée pour un dénivelé de 3 (corniche est vers Forêt Interdite). Le niveau 3 est confirmé par la falaise voisine de la grotte et par deux autres chemins.
- **Escalier du château** : 6 lignes pour un dénivelé de 6, donc `profondeur` 0. Projeté tel quel, il est vertical : il faut lui donner de la profondeur en trichant.
- **Extérieur ouest de la montagne** : 8 au nord, 6 au sud, sans transition peinte (raccord `falaise-omise-exterieur`).
- **Trois coins de liseré** peints dans `deco-3`, au-dessus des personnages : `terrain.py` ne lit les liserés que sur `sol-1`, `COUPES` les ajoute. **Trois cases** de bord où le joueur mord sur un palier plus haut, ramenées au niveau où il marche par `EXCEPTIONS`.
- **Bords nord de plateau** : la plupart sont peints dans `deco-3` ou `toit-1`, et le joueur passe derrière. Leur limite suit les collisions.
- **Liserés sans dénivelé** : talus autour des remparts nord, est et ouest, et bord de l'île de la porte ouest. Ils sont traités comme décoratifs.

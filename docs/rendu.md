# Rendu : shaders du monde

Shaders URP dans `unity/Assets/RpgEmpire/Runtime/Rendering/Shaders/`, pour Forward+ et le SRP Batcher.

| Shader | Usage | File |
|---|---|---|
| `RpgEmpire/Decor` | sols, murs, toits, végétation | AlphaTest (2450) |
| `RpgEmpire/Character` | joueur, PNJ, monstres | AlphaTest+10 (2460) |
| `RpgEmpire/GroundShadow` | ombre ovale au sol | Transparent-100 (2900) |

Fichiers communs : `RpgLighting.hlsl` (lumière, brouillard), `RpgPasses.hlsl` (passes Forward, ShadowCaster, DepthOnly, DepthNormals), `RpgTile.hlsl` (format de vertex des tuiles). Toutes les passes partagent la même découpe et la même frame.

## Aperçu

Le Port, même cadre, à midi et à minuit. Dans le jeu Java, la lumière ne change pas.

| Midi | Minuit |
|---|---|
| ![Le Port à midi](images/port-jour.jpg) | ![Le Port à minuit, éclairé par ses torches](images/port-nuit.jpg) |

Vue `nuit-port` de `unity/tools/captures/valider.ps1`, convertie en JPEG.

## Couleur exacte

```
lumière = min(1, ambiante + soleil × N·L × ombre + lampes)
lumière = lerp(lumière, 1, émission)
couleur = texture × lumière
```

La lumière voyage selon (0,5 ; −1 ; 1), de longueur 1,5. Un sol (normale +Y) et un mur (normale −Z) ont donc le même N·L = 1 / 1,5 = 2/3. Le **gain de 3/2** qui le compense est porté par l'intensité du soleil :

```
intensité du soleil = (1 − ambiante) × 3/2
```

Une surface éclairée reçoit alors exactement 1, une surface à l'ombre reçoit l'ambiante. Le minimum à 1 empêche un toit à 45° (N·L = 0,94), ou un sol près d'un feu en plein jour, de dépasser sa texture.

| Réglage | Défaut conseillé |
|---|---|
| Rapport ombre / lumière, en linéaire | **0,48**, neutre |
| `RenderSettings.ambientMode` | `Flat` |
| `RenderSettings.ambientLight` | `new Color(0.48f, 0.48f, 0.48f).gamma` |
| Intensité du soleil, blanc | (1 − 0,48) × 1,5 = **0,78** |

L'ambiante est lue dans `unity_AmbientSky`, qu'URP remplit depuis `RenderSettings`. Pour la nuit, baisser les deux valeurs : la règle ci-dessus ne s'applique qu'à la lumière neutre.

### Unités des lumières

- **Intensités** : linéaires, pour le soleil, la lune et les lampes. `m_LightsUseLinearIntensity` doit valoir 1. URP l'impose à chaque rendu, mais à 0 dans les réglages du projet, une image de test peut encore lire 0,78 comme 0,57 et 2,1 comme 5,1.
- **Couleurs de `DayNightCurve`** (soleil, lune, ambiante) : **linéaires**, donc après conversion. `SunController` les passe en sRGB (`.gamma`) avant de les donner à `Light.color` et `RenderSettings.ambientLight`, et Unity les reconvertit. À la main dans l'inspecteur, saisir la valeur sRGB.
- **Couleurs de `lights.json`** : sRGB, en `#RRGGBB`, données telles quelles à `Light.color`.
- Le « plafond 0,83 » n'est pas une intensité : c'est la lumière linéaire maximale que les lampes peuvent ajouter à une surface. Le shader le garantit la nuit (`RPG_LAMP_LIMIT`) : une lampe garde donc les réglages de son type, sans être affaiblie près d'un mur.

| Minuit | Linéaire (code) | sRGB (inspecteur) |
|---|---|---|
| Ambiante | 0,06 / 0,07 / 0,10 | 0,272 / 0,293 / 0,349 |
| Lune, intensité 0,15 | 0,66 / 0,80 / 1,00 | 0,832 / 0,906 / 1,000 |

Couleur affichée d'un sol blanc loin de toute lampe, en sRGB de 0 à 255 :

| Heure | Au soleil ou à la lune | À l'ombre | Au soleil si l'intensité est lue en gamma |
|---|---|---|---|
| 12 h | 255, 255, 255 | 184, 184, 184 | 239, 239, 239 |
| 19 h 45 | 196, 175, 173 | 133, 124, 134 | 164, 149, 153 |
| 0 h | 99, 108, 124 | 69, 75, 89 | 74, 80, 94 |

`unity/tools/lights/expected_light.py` calcule ces valeurs depuis `DayNightCurve.cs`, ainsi que la couleur attendue en onze points du Port et d'un lampadaire isolé, à 7 % de lumière près ; `--check` les compare aux captures.

`unity/tools/lights/judge_night.py` juge une image du Port cadrée comme `port-personnages`, à n'importe quelle heure : lumière obtenue et attendue au pied des torches, entre elles, loin de toute lampe, à l'ombre, sur une vitre et sur trois personnages.

### Lampes la nuit

Deux règles de `RpgLighting.hlsl`, dosées par `_RpgNightFactor` : pleines la nuit, partielles au crépuscule, nulles le jour, où des feux restent allumés.

- **Lampe derrière ou au-dessus** : un objet dressé est un plan face au sud. Son N·L devient `max(N·L ; 0,6 × L.y ; 0,4 × L.z)`, L allant vers la lampe et +z vers le nord ; sinon un banc devant un lampadaire est noir sur un sol éclairé. Seules les faces verticales des calques `deco-1` à `toit-3` sont concernées : une lampe sans ombre éclairerait une façade à travers sa maison, et la distance ne les départage pas (des lampadaires sont à 0,6 case derrière un mur, ceux des bancs à 2,5). Le calque se lit dans le niveau de tri, hauteur + TEXCOORD2.z (`DepthOrder.TileLevel`). Pour une lampe placée derrière, l'ombre se lit 0,9 unité plus près d'elle, sur le même rayon : l'objet n'est pas dans l'ombre de sa propre plaque, mais un bâtiment arrête toujours la lumière.
- **Borne** : la somme des lampes d'un pixel est réduite pour que son canal le plus fort ne dépasse pas 0,83, sans changer la teinte. Décor et personnages.

Les réglages de `KINDS` (`extract_lights.py`) comptent sur elles :

- **Lumière près de sa source** : `forward` l'avance vers la caméra de 0,6 pour un lampadaire et de 0,8 pour une fenêtre. Plus loin, elle passe devant les tonneaux, bancs et caisses posés au pied du mur, et ne les éclaire plus que de dos.
- **Brasero à 5,0** : à 2,2, sur son pilier, il éclaire à peine le sol. La borne empêche l'excès.
- **Lave avec un `lift` de 0,4** : à 1,2, la lumière est près du haut des parois voisines, plus claires alors qu'à leur pied, pourtant le plus proche de la lave.
- **Plan proche des ombres à 1 unité** (`PointLightPool.ShadowNearPlane`) : le poteau, à 0,6 de sa lumière, projetterait sinon sa silhouette agrandie sur le sol. Un personnage à moins d'une unité de la lumière ne projette pas non plus son ombre.

### Place des lampes

`unity/tools/lights/check_lights.py` croise les tuiles, le masque émissif et `lights.json`, et sort en erreur au premier écart : chaque source peinte a sa lampe, centrée sur elle à 4 px près, et chaque lampe a sa source. À relancer après `extract_lights.py` ou `extract_emissive.py`. Les cheminées n'ont pas de lampe : seule leur fumée est peinte. Deux fenêtres de la Ville, dont un toit cache le centre, brillent sans éclairer.

### Charge des lampes

Calculée par `unity/tools/lights/light_cost.py`, caméra centrée tour à tour sur chaque case de la carte, la nuit. Ce sont des nombres d'objets, pas des temps mesurés.

| Par image | Médiane (vues éclairées) | 99e centile | Pire vue |
|---|---|---|---|
| Lampes dont le halo touche l'image | 2 | 26 | 35, en (19,5 ; 17,5) |
| Lampes qui atteignent un même pixel, au plus | 1 | 6 | 7 |
| Lampes parcourues par pixel par Forward+, en moyenne | 0,5 | 5,5 | 6,8, en (10,5 ; 7,5) |
| Lampes à ombre dont le halo touche l'image | 1 | 10 | 13, en (19,5 ; 24,5) |
| Lampes à ombre retenues | 1 | 2 | 2 |
| Faces d'ombre redessinées | 6 | 12 | 12 |
| Objets dessinés dans ces faces, sans les personnages | 26 | 68 | 76, en (45,5 ; 55,5) |

- **Réserve de 64 lampes** (`PointLightPool`), attribuées d'abord aux halos qui touchent l'image, puis aux plus proches. Hors de l'image, une lampe s'allume ou s'éteint d'un coup ; à l'image, toujours en fondu. Aucun halo ne s'allume donc sous les yeux du joueur. Quand la caméra ou l'heure saute (téléportation, partie chargée, jour permanent quitté), toute la réserve est replacée sans fondu. Au pire, 39 places servent, en Ville ; ailleurs, 23 au plus.
- **Vacillement sous les seuils de WCAG 2.3.1** (au plus 3 éclairs par seconde, un éclair étant un aller-retour d'au moins 0,10 de luminance relative) : calculé avec les vraies graines, sur une carte toute blanche, donc un majorant du décor. Le pire endroit, près d'une torche du Port, varie de 0,085 à minuit et de 0,080 à l'ombre à 19 h 45. La nuit, la borne des lampes limite un feu seul à 0,83 × amplitude × luminance de sa couleur, soit 0,093 pour une torche : refaire ce calcul avant d'augmenter l'amplitude d'un feu, même sans toucher à son intensité.
- **Deux ombres au plus**, de 6 faces de 512 pixels : l'atlas de 2048 a 16 places de cette taille. À trois, URP passerait toutes les faces à 256, d'un coup. Une ombre qui en remplace une autre attend que celle-ci se soit effacée en fondu.
- **Palier haut de l'asset URP à 512** (`m_AdditionalLightsShadowResolutionTierHigh`) : une lampe créée par le code demande toujours ce palier. À 1024, URP le ramène à 512 dès la première lampe, donc pour la même image, mais il l'écrit au journal à chaque fois que le nombre d'ombres change.
- **Pas d'ombre gardée d'une image à l'autre** : URP 17 recrée et efface l'atlas à chaque image et redessine toutes les faces. `ShadowUpdateMode`, qui sépare décor et personnages, n'existe que dans HDRP. L'imiter demande une passe maison avec son atlas, ses matrices et sa lecture dans le shader.
- **Si la mesure dépasse le budget** : activer `Rendering Layers` dans l'asset URP et limiter l'ombre des lampes aux personnages (`UniversalAdditionalLightData.shadowRenderingLayers`). Le décor ne projetterait alors plus d'ombre sous les lampes.

## Format de vertex des tuiles (Decor)

Un quad par tuile, sans fusion de tuiles voisines. Tout en `Float32`. Dans l'exécutable, le réglage Vertex Compression du projet passe en demi-précision les canaux qu'il liste, et elle n'est exacte que jusqu'à 2048 : TEXCOORD0, TEXCOORD1 et TEXCOORD2 doivent en rester exclus. La dernière colonne donne la source dans `ReliefMeshPart` (`Domain/Relief/ReliefMesh.cs`), dont les données se reprennent telles quelles.

| Attribut | API | Contenu | `ReliefMeshPart` |
|---|---|---|---|
| POSITION | `SetVertices` | position | `Positions` |
| NORMAL | `SetNormals` | normale de la face visible : sol (0, 1, 0), mur (0, 0, −1) | `Normals` |
| TEXCOORD0 `Vector4` | `SetUVs(0, …)` | x, y : position dans la tuile, de 0 à 1, (0, 0) en bas à gauche ; z : nombre de frames (0 ou 1 : fixe, 12 au plus) ; w : durée d'une frame en secondes | `TilePositions`, `Tiles[i / 4].Frames.Count`, `.FrameDuration` |
| TEXCOORD1 `Vector4` | `SetUVs(1, …)` | frames 0 à 7, deux par composante | `Tiles[i / 4].Frames` |
| TEXCOORD2 `Vector3` | `SetUVs(2, …)` | x, y : frames 8 à 11 ; z : **avance de profondeur** | `Tiles[i / 4].Frames`, `DepthOffsets` |

- **Paire de frames** : `a + 4096 * b`, a étant la frame paire et b la suivante. La valeur reste sous 2^24, donc exacte en `Float32` : la lire sans ajouter 0,5. Une tuile fixe n'utilise que `TEXCOORD1.x`.
- **Numéro de tuile** : dans la texture, de gauche à droite puis de **haut en bas**, de 0 à 4095. C'est l'id local de Tiled : `_BaseMap` peut être l'image d'un tileset, sans atlas.
- **Suite de frames** : libre, répétitions comprises. 0,1,2,1 s'écrit `(f0 + 4096*f1, f2 + 4096*f1, 0, 0)`.
- **Durée** : la même pour toute la suite, ce qui est le cas de toute la carte. Toutes les tuiles suivent `_Time.y`, donc `Time.timeScale`.
- **Retournements Tiled** : dans les x, y de TEXCOORD0 seulement, comme `ReliefMeshBuilder.SourcePoint`. Ne pas toucher à la position ni à la normale.
- **Tuile coupée** : x, y intermédiaires, proportionnels à la partie gardée.
- **Bords** : deux quads voisins doivent partager exactement les mêmes coordonnées de sommet.
- **Sens des triangles** : indifférent, les deux faces sont dessinées.
- TEXCOORD1 sert aux frames : ni lightmap, ni `Contribute GI`, ni UV2 générés.

### Avance de profondeur

L'ordre suit `Domain/Relief/DepthOrder.cs` : calques du bas, personnages, calques du haut. La profondeur écrite et testée est celle du point monté et avancé de d, soit (x, y + d, z − d), sans changer sa place à l'image.

| Shader | Où | Valeur |
|---|---|---|
| Decor | TEXCOORD2.z, par sommet | `ReliefMeshPart.DepthOffsets` |
| Character | calculée par le shader, par sommet | niveau 2 (`DepthOrder.CharacterLevel`) + hauteur affichée au-dessus des pieds : le personnage le plus bas à l'écran passe devant, rabat au sol compris. Calque de sol : niveau constant lu dans TEXCOORD0.z |
| GroundShadow | calculée par le shader | 1 − hauteur monde de l'origine : entre les calques du bas et les personnages |

Pour ces deux derniers, l'**origine de l'objet est aux pieds, au sol** : rien d'autre à renseigner. Elle est lue dans la matrice de l'objet, avec le SRP Batcher comme avec le GPU instancing. Les shaders refusent la fusion statique et dynamique, qui la perdrait.

Les passes principale, DepthOnly, DepthNormals et Silhouette partagent la même avance. La passe d'ombre, la lumière, la réception d'ombre et le brouillard gardent la position réelle.

TEXCOORD2 porte donc l'ordre de tri en plus des frames : ne jamais remettre TEXCOORD0 à 2 dans Vertex Compression (masque 3974 dans `ProjectSettings`), `PreparedMapTests` échouerait.

### Atlas ou tileset

- Tuiles de 48 px jointives, sans marge. Un atlas de 3072 × 3072 contient les 4096 tuiles adressables ; la carte en utilise 2361, plus les frames d'animation.
- Import : sRGB, sans compression, sans mipmaps, `Non-Power of 2 = None`, **Max Size au moins égale à l'atlas** (le défaut, 2048, le réduirait).
- Le shader lit le texel par ses coordonnées entières, borné à sa tuile. Ni filtrage ni débordement sur la tuile voisine ne sont possibles.

### Texels semi-transparents

849 des 2361 tuiles utilisées en contiennent, surtout `PM_Shadows`, `Glowing_Tree`, `A2_Terrain_And_Misc` et `Waterfall_Animation`. Elles se dessinent deux fois, avec les mêmes positions et la même avance de profondeur :

| Matériau Decor | Garde | `_Blended` | `_ZWrite` | `_Cutoff` | File | Ombre portée |
|---|---|---|---|---|---|---|
| découpe | alpha ≥ seuil | 0 | 1 | 0,998 | du shader | non ([volumes-ombre.md](volumes-ombre.md)) |
| mélange, calques du bas | 0 < alpha < seuil | 1 | 0 | 0,998 | 2600 | non |
| mélange, calques du haut | 0 < alpha < seuil | 1 | 0 | 0,998 | 3000 | non |

L'ombre ovale est à 2900 : elle couvre les texels mélangés du sol, et les calques du haut la recouvrent. Chaque bloc a donc un maillage mélangé par côté (`ReliefMeshPart.AboveCharacters`). Dans un maillage, l'ordre de dessin est celui des triangles : les ranger par `ReliefMeshPart.Layer` croissant. Deux blocs ne se recouvrent jamais à l'écran.

Le seuil commun, 254,5/255 (`TileAlpha.OpaqueThreshold`), partage les texels sans doublon ni trou. À 0,5 (défaut, sans seconde passe), un texel à 60 % deviendrait opaque.

Le voile de forêt (`ombres-ambiantes.json`) utilise le matériau de mélange, à `DepthOrder.TileLevel(calque, true)` : au-dessus des personnages, mais trié par calque avec les autres parties mélangées, car 71 tuiles se peignent par-dessus.

Le jeu d'origine mélange en sRGB, le GPU en linéaire. Convertir l'alpha dans le shader ne suffirait pas : c'est exact pour du noir, mais jusqu'à 61 niveaux d'écart sur 255 pour les couleurs. L'import ajuste donc la texture de mélange.

### Mélange ajusté à l'import

La carte est fixe : l'import connaît les fonds de chaque texel semi-transparent. La texture du matériau de mélange contient, par texel, **S** (RVB, encodé en sRGB) et **1 − k** (A, sans conversion) :

```
image = S × lumière + image dessous × k      (Blend One OneMinusSrcAlpha)
```

Le résultat reste juste sous toute lumière commune à la tuile et à son fond. Calcul, par texel de chaque frame, sur toutes les poses de la tuile :

1. Composer la pile de la case comme le jeu d'origine (sRGB, arrondi à 8 bits à chaque calque). D est le fond sous la tuile et T le résultat, en linéaire. Pile animée : la frame i de toutes les tuiles à la fois, pour chaque i.
2. Calques du haut : ajouter 27 fonds, un par combinaison de 32, 96 et 192 en R, V et B, pour 25 % du poids des poses. Ce sont les personnages.
3. Trouver S et k, k commun aux trois canaux, qui minimisent Σ w (S + k D − T)², avec w = 1 / lin'(T)² (erreur comptée en sRGB) et S ≥ 0. Si les fonds varient trop peu pour fixer k, le tirer vers la pente du mélange sRGB au fond moyen.
4. Arrondir 1 − k à 8 bits, entre 1 et 254, **puis** recalculer S avec ce k. Texels opaques et vides : tout à 0. À 254, il reste 1/255 du fond : un canal sombre sur un fond clair peut s'écarter de 6 niveaux.
5. Mesurer. Une pose (tuile, miroirs et tuiles dessous jusqu'à la première opaque) qui totalise au moins 200 pixels à plus de 3 niveaux reçoit sa propre copie des frames. Refaire alors l'ajustement.

Ranger ces texels dans une **texture à part**, avec sa numérotation et sa propre `_EmissionMap` : l'atlas de découpe garde l'alpha d'origine, que lit aussi la découpe des ombres portées.

| Pixels à plus de 3 niveaux, calcul | Alpha converti | Ajusté |
|---|---|---|
| carte entière | 5,09 % | 0,043 % |
| Port | 2,20 % | 0,045 % |
| voile de forêt sur un personnage | 16,7 % | 0,16 % |
| autres calques du haut sur un personnage | 29 % | 10 % |

Limite en lumière neutre, sans personnage : 6 niveaux sur 255. Les écarts au jeu d'origine acceptés au-delà, comptés sur les photos de toute la carte (92 millions de pixels, import en version 6), chaque tuile animée à l'heure de sa photo :

| Écart accepté | Pixels à plus de 6 niveaux | Maximum | Où |
|---|---|---|---|
| halo de `Glowing_Tree` | 1 399 | 11 | 13 cases, colonnes 183 à 190, lignes 188 à 196 |
| halo animé de `Lamp` 0 | 543 | 18 | 15 lampadaires, le pire en (44, 35) |
| autres pixels fixes | 504 | 15 | dispersés ; pire case (40, 16), 80 pixels de `Fantasy_Outside_B` 243 |
| autres pixels animés | 390 | 18 | 346 sur des tuiles de `Decoration`, le pire en (13, 56) et (20, 56) |

La cause commune est le mélange linéaire du GPU, là où le jeu d'origine mélange en sRGB : une image ajustée est un compromis entre tous ses fonds.

- **Calques du haut :** le compromis se fait avec les personnages qui passent derrière. C'est le cas de l'arbre et des 15 lampadaires. Les 8 autres, sur `deco-1` et `deco-2`, n'ont que leur décor pour fond et sont exacts à 2 niveaux près. Pour l'arbre, régler k sur le seul décor annule l'écart, mais porte celui des 27 fonds de personnage de 15,3 à 19,8 niveaux en moyenne.
- **Images partagées :** la même image sert à des poses de fonds différents, trop peu fausses pour l'étape 5. C'est le cas des 504 pixels fixes, que 39 poses à part et 50 images de plus corrigeraient, et d'une partie des pixels animés.

`RealMapBlendTests` recompose la carte par le calcul et échoue si l'un de ces écarts augmente. Un pixel animé y compte pour la pire de ses images, et non pour celle de la photo : le test en trouve donc davantage, 1 114 pour les deux lignes animées, à 24 niveaux au plus.

Deux exceptions acceptées, quand un personnage passe derrière un calque du haut. Écart en niveaux sur 255 (le plus grand des trois canaux), calculé aux seuls endroits où le joueur peut aller ; cases en (colonne, ligne depuis le bas) :

| Planche | Écart moyen | Cases les plus fausses |
|---|---|---|
| `Fantasy_Chimney` (fumée) | 7,7 | (25, 37) 8,4 ; (13, 12) 8,3 ; (25, 36) 8,3 |
| `Glowing_Tree` (halo) | 3,4 | (186, 189) 24,6 ; (189, 189) 17,3 ; (187, 189) 17,0 |

La cause est le mélange linéaire du GPU : une seule droite ne suit pas la courbe sRGB à la fois pour le fond et pour un personnage clair. Un ajustement propre à ces trois cases ne fait pas mieux (26,9 ; 18,7 ; 19,4), et un poids plus fort pour les personnages fait repasser le Port au-dessus de 0,1 %.

Coût : 1332 images, copies des 150 poses comprises, et toujours une seule lecture de couleur par pixel. À 64 colonnes, la texture fait 3072 × 1008 : 11,8 Mio, plus 5,9 Mio pour son émission en RG16. Un alpha par canal demanderait deux passes : ShaderLab n'a pas de mélange à double source.

## Propriétés

### Communes à Decor et Character

| Propriété | Défaut | Rôle |
|---|---|---|
| `_BaseMap`, `_BaseColor` | blanc | texture, teinte |
| `_Cutoff` | 0,5 | seuil d'alpha |
| `_Backlight` | 0 ; personnages 0,5 | part de lumière reçue quand la source est derrière le quad ; 0,5 convient aussi à la végétation |
| `_SunShadowOffset` | 1/48 | décalage du point où l'ombre du soleil est lue, en unités |
| `_LampShadowOffset` | 2/48 | même chose pour les lampes |
| `_ShadowSoftness` | 0,03 | largeur ajoutée au bord d'ombre, en unités ; 0 : bord net |

Decor a en plus `_TileSize` (48), `_Blended`, `_ZWrite` et `_EmissionMap`.

### Émission (Decor)

`_EmissionMap` a la **même taille et la même disposition que `_BaseMap`** : le shader y lit le même texel. Importer en linéaire (sRGB décoché), sans mipmap ni compression. Noire par défaut, donc sans effet.

| Canal | Texels allumés | `activation` dans `emissif.json` |
|---|---|---|
| R | toujours | `always` |
| G | la nuit, selon le global `_RpgNightFactor` (0 le jour, 1 la nuit) | `night` |

**Halo coupé** : quand la carte ne pose pas la suite d'un halo dans la case voisine, `extract_emissive.py` éteint l'émission vers ce bord, sur une longueur proportionnelle à l'alpha coupé (`CUT_FADE`). Sinon le halo, à pleine lumière sur un fond sombre, s'arrête net la nuit : cas de l'arbre lumineux, colonne 191. L'image neutre ne change pas. Après avoir relancé l'outil, réimporter la carte.

### Character

- **Maillage** : celui de `CharacterSpriteRenderer`. Origine aux pieds, normale inutile. `SpriteRenderer` n'est pas pris en charge.
- **Frame** : dans les UV du maillage ; `_BaseMap` est l'atlas entier. Le Tiling/Offset du matériau est ignoré.
- **Calques** : des quads du même sous-maillage, aux mêmes sommets, du fond vers l'avant. Ils ont tous la même profondeur : l'ordre des triangles décide. Un écart entre calques le long de l'axe de vue est sans effet.
- **Calque de sol** (motte de l'herbe de soin) : TEXCOORD0 `Vector3`, z = niveau de tri constant, 0,5 (`SpriteQuadLayout.GroundLevel`). Il passe au-dessus des calques du bas (12/256 au plus), sous les ombres ovales (1) et sous tous les personnages. z = 0, ou des UV à deux composantes : trié depuis les pieds.
- **Sous une lampe** : la lumière de lampe d'un pixel est la plus forte de deux valeurs, canal par canal : la somme des lampes sur le quad, orienté vers la caméra, et la somme des lampes sur le sol à l'origine de l'objet. Sans la seconde, une lampe à la même profondeur que le personnage l'éclaire par la tranche : près d'une torche du Port, 0,02 de rouge sur lui contre 0,25 au sol. Elle se calcule par sommet, une fois par lampe, et ne change rien sans lampe. Son ombre se lit au sol, en neuf points étalés sur 0,4 unité du côté de la lampe : pas de clignotement au bord d'une ombre, et le personnage ne s'assombrit pas lui-même.
- **Même ligne de pieds** : `_SortBias` s'ajoute au niveau pour départager deux personnages, par matériau. Monstres 0 (défaut), PNJ 1/1024, joueur 2/1024 (constantes de `DepthOrder`).
- **Flash de coup** : `_HitFlash` à 1 multiplie par 3 la couleur affichée, éclairage compris ; 0 au repos.
- **File de rendu** : garder celle du shader (`renderQueue = -1`), la silhouette doit passer après le décor.
- **Silhouette** : `_SilhouetteColor`, alpha 0 pour la couper (défaut). Visible derrière le décor, jamais derrière un autre personnage. Elle utilise le bit 0 du stencil.

Le matériau est partagé. Pour le flash, un `MaterialPropertyBlock` convient, à retirer à la fin (`SetPropertyBlock(null)`) : tant qu'il est posé, l'objet sort du SRP Batcher.

### GroundShadow

Quad horizontal posé sous les pieds, au-dessus des calques de sol, origine à la hauteur du sol. `_BaseColor` : noir à 45 %. `_PixelSize` : 30 × 16 px, à accorder à la taille du quad (30/48 × 16/48 unité). Contour d'un pixel à demi-opacité.

## Brouillard par hauteur

Global et **coupé par défaut** : sans réglage, `_RpgFogParams` vaut zéro.

```
opacité = max(plancher ; 1 − exp(−densité × (haut − y)))
```

```csharp
Shader.SetGlobalColor("_RpgFogColor", new Color32(0x73, 0x7C, 0x88, 0xFF));
Shader.SetGlobalVector("_RpgFogParams", new Vector4(3.35f, 0.84f, 0f, 1f)); // haut, densité, plancher, actif
```

Ces valeurs viennent de la vidéo de référence, où une tuile vaut 2 unités : 6,7 / 2 et 0,42 × 2. Le plancher est à 0 pour ne pas délaver les plateaux. Avec elles, un sol à y = 0 est couvert à 94 % : la hauteur 0 doit être le fond d'un creux, sinon baisser `haut`.

## Ombres et auto-ombrage

Un quad n'a pas d'épaisseur : il se projette sur lui-même au moindre écart d'arrondi. Trois mesures y répondent.

1. **Décalage du récepteur** : l'ombre est lue un peu en avant du quad, du côté de la source.
2. **Normale côté caméra** : elle est choisie d'après la vue, pas d'après le sens des triangles. Un quad miroir ou vu de dos est éclairé correctement.
3. **Biais de normale du côté éclairé** dans la passe ShadowCaster, qui dessine les deux faces.

Le bord est adouci par neuf lectures réparties **dans le plan du quad**, ce qui n'exige pas de biais supplémentaire.

Le décalage nécessaire dépend de la taille d'un texel d'ombre. La lecture bilinéaire touche des texels jusqu'à une diagonale plus loin, soit 1,58 texel de profondeur pour N·L = 2/3. Le décalage d en apporte 1,5 × d et le biais d'URP le reste. Avec une carte de 4096 et une distance de 80, un texel vaut environ 0,02 unité : 1/48 suffit. Si la carte est réduite ou la distance augmentée, augmenter `_SunShadowOffset` d'autant.

Écart accepté : 46 tuiles de feuillage, au-dessus de l'eau et des ponts, ne projettent aucune ombre, car les forêts n'ont pas de volume d'ombre. Le jeu d'origine n'y peint pas d'ombre non plus.

## Réglages URP requis

| Réglage | Valeur | Raison |
|---|---|---|
| Espace colorimétrique | Linear | formule d'éclairage |
| Rendering Path | Forward+ | lampes par pixel sans limite par objet |
| SRP Batcher | activé | |
| HDR | **désactivé** (sinon 64 bits) | le format 32 bits arrondit les couleurs |
| MSAA, post-traitement, SSAO | désactivés | ils modifient les couleurs |
| Lights Use Linear Intensity (Graphics) | activé | sinon une image demandée par `SubmitRenderRequest` avant tout rendu normal lit le soleil en gamma : 0,86 au lieu de 1 en pleine lumière |
| Depth Priming | désactivé | il remplacerait le test de profondeur inversé de la silhouette |
| Render Scale | 1 | |
| Main Light Shadows | activé, 4096 | |
| Shadow Distance / Cascades | 80 / 1 | la caméra orthographique n'a pas besoin de cascades |
| Depth Bias / Normal Bias | 0,5 / 0 | un biais de normale décollerait les murs du sol |
| Additional Light Shadows | activé | |
| Soft Shadows | au choix | n'agit ici que sur le biais ; le bord vient de `_ShadowSoftness` |
| Screen Space Shadows, Light Layers, Light Cookies | non pris en charge | variantes non compilées |

La cible de rendu doit avoir un stencil (24 ou 32 bits) pour la silhouette, et la caméra rester calée sur 1/48 d'unité pour que chaque pixel tombe au centre d'un texel.

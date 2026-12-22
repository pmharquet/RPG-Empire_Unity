"""Écrit Data/tiles/sols-murs/<tileset>.json à partir de la classification ci-dessous.

La classification est faite à l'œil (planches.py puis extrait.py). Les notes commençant par
« CONTEXTE : » portent une règle à appliquer selon les voisins, celles commençant par
« DOUTEUX : » un choix à confirmer.
"""
import json
import xml.etree.ElementTree as ET

from carte import ASSETS, RACINE, Carte

SORTIE = RACINE / "unity/Assets/RpgEmpire/Data/tiles/sols-murs"

LISERE_SUD = "crête sud de plateau, au niveau haut, toujours suivie d'une falaise sur la ligne du dessous"
LISERE = ("CONTEXTE : liseré nord ou latéral de plateau, au niveau haut ; s'il n'y a aucune falaise en contact "
          "le long du liseré, c'est une bordure décorative sans dénivelé")
LISERE_ANGLE = LISERE.replace("liseré nord ou latéral", "coin rentrant du liseré", 1)
FALAISE_DIAG_HAUT = ("CONTEXTE : crête de falaise en diagonale, coin haut au niveau du plateau, reste vertical ; "
                     "fausse la hauteur si la colonne est comptée en tuiles entières")
FALAISE_DIAG_BAS = ("CONTEXTE : pied de falaise, un coin bas montre le sol inférieur ; "
                    "compte comme vertical dans la colonne")
FALAISE = "CONTEXTE : sur un flanc est ou ouest, la colonne suit la longueur du flanc et non sa hauteur"
PONT = "tablier de pont, plat ; CONTEXTE : au-dessus de l'eau du calque inférieur, à la hauteur des berges"
FENETRE = "ouverture plaquée sur la façade"
LIERRE = "lierre ; CONTEXTE : plaqué sur la façade ou la falaise, garde le plan vertical voisin s'il déborde sur le sol"
RONCE = "tronc grimpant ; CONTEXTE : plaqué sur la façade, garde le plan de la tuile du dessus s'il déborde sur le sol"
HERBES = "touffe d'herbes hautes à bords transparents, plaquée sur le sol"
TOUR = "tour ronde, volume complété par les calques toit-* sur certaines tours"
MARGELLE = "couronnement vu de face"
OBLIQUE = "façade oblique, dessinée en perspective"
OMBRE_INCLUSE = "ombre peinte incluse dans l'image"


def plage(*bornes):
    res = []
    for b in bornes:
        res += range(b[0], b[1] + 1) if isinstance(b, tuple) else [b]
    return res


# tileset -> [(ids, kind, surface, note)] ; le dernier qui cite un id l'emporte.
R = {}

R["Fantasy_Outside_A5"] = [
    ([97], "floor", "herbe", "CONTEXTE : intérieur, au niveau du palier qui l'entoure"),
    ([102], "floor", "terre", "CONTEXTE : intérieur, au niveau du palier qui l'entoure"),
    ([10], "floor", "pierre", "pavés de la ville"),
    ([1], "overlay", "bois", "trappe grillagée posée au sol"),
    ([16, 18, 19], "stairs", "pierre", "marches taillées dans la falaise, chemin en haut et en bas"),
    ([57, 58], "stairs", "pierre", "grand escalier du château, monte vers la terrasse"),
    ([88, 89, 90, 96, 98], "top", "herbe", LISERE),
    ([104, 105], "top", "herbe", LISERE_SUD),
    ([93, 94, 95, 101, 103], "top", "terre", LISERE),
    ([109, 110, 111], "top", "terre", LISERE_SUD),
    ([76, 77, 84, 85], "top", "herbe", LISERE_ANGLE),
    ([78, 79, 86, 87], "top", "terre", LISERE_ANGLE),
    ([72, 74, 80, 100, 113, 114, 117, 118, 119, 121, 126], "cliff", "pierre", FALAISE),
    ([75], "cliff", "pierre", "trou sombre décoratif ; " + FALAISE),
    ([91, 92, 116], "cliff", "pierre", FALAISE_DIAG_HAUT),
    ([107, 108, 120, 122, 123, 125, 127], "cliff", "pierre", FALAISE_DIAG_BAS),
]
R["Fantasy_Outside_A5_Red"] = [
    ([97], "floor", "herbe", "herbe rouge ; CONTEXTE : intérieur, au niveau du palier qui l'entoure"),
    ([88, 89, 96, 98], "top", "herbe", LISERE),
    ([104, 105, 106], "top", "herbe", LISERE_SUD),
    ([76, 77, 84, 85], "top", "herbe", LISERE_ANGLE),
    ([72, 74, 80, 82, 112, 113, 114, 121], "cliff", "pierre", FALAISE),
    ([75], "cliff", "pierre", "trou sombre décoratif ; " + FALAISE),
    ([91], "cliff", "pierre", FALAISE_DIAG_HAUT),
    ([120, 122], "cliff", "pierre", FALAISE_DIAG_BAS),
]
R["A2_Terrain_And_Misc"] = [
    (plage((13, 24), (65, 74), (117, 128), (170, 180)), "floor", "terre", "chemin de terre bordé d'herbe"),
    ([105], "floor", "herbe", ""),
    (plage((273, 284), (325, 336), (377, 388), (430, 440)), "overlay", "herbe", HERBES),
    (plage((299, 310), (351, 362), (403, 414), (455, 466)), "overlay", "pierre",
     "dallage usé à bords fondus, plaqué sur les pavés"),
    (plage((547, 557), 598, (602, 607), 650, (654, 661), (704, 713)), "floor", "terre", "chemin de terre sombre"),
    ([1053, 1061, 1063, 1064, 1157], "floor", "bois", PONT),
    ([1192], "floor", "pierre", "allée pavée du château"),
    (plage((1339, 1347), (1391, 1399), (1443, 1452), (1495, 1506)), "overlay", "terre",
     "plaque de terre à bords fondus, plaquée sur le sol"),
    ([1699], "top", "pierre", "terrasse du château, dessus du volume, desservie par l'escalier A5 57-58"),
    ([1856, 1903, 1904, 1906, 1955, 1956, 1961, 2011], "overlay", "pierre", "bordure de pierre plate au sol"),
    ([1860, 1963, 1966], "overlay", "pierre", "pavés épars au sol"),
]
R["A2_Terrain_Red"] = [
    (plage((21, 24), (69, 72), (120, 126), (174, 177)), "floor", "terre", "chemin de terre bordé d'herbe rouge"),
    (plage((268, 279), (319, 330), (370, 381), (422, 432)), "overlay", "herbe", HERBES),
]
R["A1_Liquids_And_Misc"] = [
    (plage((8, 119)), "water", "eau", "rivière ou mer, berge d'herbe dessinée dans les tuiles de bord"),
    (plage((180, 191), (224, 227), (252, 263), (288, 291)), "floor", "bois", PONT),
    (plage((540, 551), (576, 585), (613, 623), (650, 659)), "water", "eau",
     "voile translucide d'eau profonde, posé sur l'eau du calque inférieur au même niveau"),
    (plage((728, 731), 761, 764, 798, 803, (836, 839)), "water", "eau",
     "canal de la ville, en contrebas des quais ; bords sombres = pied des quais"),
    (plage((1263, 1271), (1296, 1305), (1333, 1343), (1370, 1379)), "water", "eau",
     "rivière, berge de terre dessinée dans les tuiles de bord"),
    (plage((1448, 1451), (1481, 1487), (1512, 1523), (1549, 1559)), "water", "lave",
     "lac de lave, plat, berge de terre dessinée dans les tuiles de bord"),
    ([1630, 1631, 1632], "waterfall", "eau", ""),
]
R["A1_Liquids_And_Misc_Red"] = [
    (plage((8, 119)), "water", "eau", "rivière, berge d'herbe rouge dessinée dans les tuiles de bord"),
]
R["Waterfall_Animation"] = [
    ([96, 99, 120, 123], "overlay", "eau", "brume sur l'eau plate, juste en amont de la chute"),
    ([108, 111, 132, 135], "overlay", "eau", "brume du haut de la chute, dans le plan vertical de la cascade"),
    ([0, 3, 24, 27], "overlay", "eau", "écume du bas de la chute, dans le plan vertical de la cascade"),
    ([12, 15, 36, 39], "overlay", "eau", "écume sur l'eau plate, au pied de la chute"),
]
R["PM_Wheat_Field"] = [
    (plage((0, 17)), "overlay", "herbe",
     "champ de blé, à plat, infranchissable partout"),
]
R["PM_Shadows"] = [([17, 65], "shadow", "autre", "")]
R["Big_drawbridge"] = [
    ([41, 42, 53, 54, 65, 66], "floor", "bois",
     "pont-levis baissé, tablier plat praticable ; CONTEXTE : garde le niveau de la porte (ligne 180) sur ses trois lignes"),
]
R["Fantasy_Outside_D"] = [
    ([4, 20], "prop", "bois", "souche"),
    ([56], "cliff", "pierre", "haut d'entrée de grotte dans la falaise"),
    ([72], "cliff", "pierre", "bas d'entrée de grotte dans la falaise"),
    ([59], "prop", "pierre", "rocher"),
    ([77], "overlay", "pierre", "cailloux"),
    ([91], "overlay", "pierre", "pierres plates"),
    ([78, 94, 95, 107], "prop", "bois", "tronc couché"),
    ([132], "shadow", "autre", "ombre sur le canal, sous l'arche"),
    ([142, 172], "overlay", "herbe", "fleurs vues de dessus"),
    ([174, 175, 206, 207], "prop", "autre", "champignons ; " + OMBRE_INCLUSE),
]
R["Decoration_Vegetation"] = [
    (plage((0, 71)), "overlay", "herbe", "fleurs vues de dessus"),
    ([72, 78, 96, 102], "prop", "herbe", "haut de plante bleue, base sur la tuile du dessous"),
    ([84, 90, 108, 114], "prop", "herbe", "bas de plante bleue"),
    ([120, 126, 168, 174], "prop", "herbe", "haut de buisson d'herbes, base sur la tuile du dessous"),
    ([132, 138, 156, 162, 180, 186], "prop", "herbe", "buisson d'herbes ; " + OMBRE_INCLUSE),
    ([177], "prop", "autre", "haut de champignon, base sur la tuile du dessous"),
    ([189], "prop", "autre", "grand champignon ; " + OMBRE_INCLUSE),
]
R["Fantasy_Outside_B"] = [
    ([1, 2, 3, 4, 5, 17, 18, 19, 20, 21], "overlay", "bois", FENETRE),
    (plage((32, 39), (48, 55), 102, 103, 113, 118, 119), "overlay", "bois", FENETRE),
    ([64, 65, 68, 69, 80, 81, 84, 85, 96, 97, 100, 116, 129, 132, 145, 148], "overlay", "pierre", FENETRE),
    ([7, 16, 23], "overlay", "herbe", "jardinière plaquée sur la façade"),
    ([9], "wall", "pierre", "merlon au bord nord de la terrasse du château"),
    ([13, 14], "wall", "pierre", "merlon arrière ; " + TOUR),
    ([29, 30, 45, 46], "top", "pierre",
     "DOUTEUX : couronne de tour vue de dessus, avec merlons et parement avant dressés dans la même tuile ; " + TOUR),
    ([61, 62, 77, 78, 93, 94, 109, 110], "wall", "pierre", TOUR),
    ([89], "overlay", "autre", "tuile entièrement transparente, à ignorer"),
    ([91, 92], "wall", "pierre",
     "CONTEXTE : parement de quai, descend du niveau de la rue vers le canal ; seule la moitié haute est peinte"),
    ([120, 122], "wall", "pierre", "arche du canal, la rue passe au-dessus"),
    ([121], "overlay", "pierre", MARGELLE + ", plaqué en haut de la façade"),
    ([140, 156], "wall", "pierre", "rempart ; " + OBLIQUE),
    ([183, 199, 215], "overlay", "bois", RONCE),
    (plage((192, 198), (208, 214), 229), "overlay", "herbe", LIERRE),
    ([200, 201], "prop", "bois", "poteau"),
    ([204, 206], "wall", "pierre", "parapet de pierre et de bois au bout du canal"),
    ([216, 217], "prop", "bois", "barrière"),
    ([224, 225, 240, 241], "overlay", "herbe", "bordure d'herbe plaquée au sol"),
    ([243], "overlay", "herbe", "CONTEXTE : touffes au pied d'une falaise ou d'un mur, dans son plan vertical"),
]
R["Fantasy_Outside_C"] = [
    ([5, 21], "prop", "herbe", "arbuste en bac"),
    ([6, 22], "prop", "pierre", "bac à fleurs"),
    ([48, 64, 80], "prop", "bois", "échelle appuyée contre la façade"),
    ([34, 50], "prop", "bois", "cadre à peau tendue"),
    ([82], "prop", "bois", "pieds de tréteau"),
    ([77, 88, 91, 94, 95, 110, 111, 127, 143], "prop", "bois", "bois empilé ; " + OMBRE_INCLUSE),
    ([92], "prop", "bois", "billot et hache"),
    ([96, 112, 145], "prop", "bois", "râtelier d'armes"),
    (plage(98, (100, 103), (114, 119), 133, (147, 149), 163, 183, (194, 196), 227, 228, 246), "prop", "bois",
     "caisses, tonneaux ou sacs ; " + OMBRE_INCLUSE),
    ([152, 153], "prop", "pierre", "avant de puits"),
    ([138, 154, 155, 156, 157], "prop", "bois", "charrette ; " + OMBRE_INCLUSE),
    ([160, 176], "prop", "bois", "mannequin d'entraînement"),
    ([161, 177], "prop", "bois", "cible de tir"),
    ([159], "overlay", "autre", "corde accrochée à la façade"),
    ([206], "overlay", "herbe", "brins de paille au sol"),
]
R["A4_Walls"] = [
    ([4, 5, 6, 50, 51, 52, 92, 93, 94, 138, 139, 140, 96, 97, 98, 142, 143, 144], "wall", "autre", "colombage"),
    ([8, 9, 10, 12, 13, 54, 55, 56, 58, 59], "wall", "pierre", "brique"),
    (plage((100, 106)), "wall", "pierre", MARGELLE + " en haut de tuile"),
    (plage((123, 129), (146, 152), (192, 198), (219, 221), (238, 244)), "wall", "pierre", ""),
    (plage((319, 321), (342, 344)), "wall", "pierre",
     "DOUTEUX : écailles sombres à pointes du mausolée, lues comme façade autour de la grille"),
    (plage((472, 482), (518, 528)), "wall", "pierre", ""),
    (plage((556, 558), (602, 604), (648, 650), (694, 696)), "wall", "autre", "enduit et poutres"),
    (plage((560, 562), (606, 608), (652, 657), (675, 680), (698, 703)), "wall", "pierre", ""),
    (plage((644, 646), (690, 692)), "wall", "bois", ""),
    ([572, 573, 574], "prop", "bois",
     "haut de tronc de lisière ; fond de feuillage opaque ; CONTEXTE : le feuillage se prolonge dans les calques toit-*"),
    ([595, 597], "prop", "bois", "milieu de tronc de lisière ; fond de feuillage opaque"),
    ([618, 619, 620], "prop", "bois", "pied de tronc de lisière ; herbe du sol peinte dans le bas de l'image"),
]
R["A3_Walls_And_Floors"] = [
    ([350, 366], "roof", "autre", "pan de toit en bardeaux au-dessus de la forge"),
    (plage((384, 398), (416, 430)), "wall", "bois", ""),
    (plage((448, 462), (480, 494)), "wall", "autre", "enduit sur poutre ou soubassement"),
]
R["Fantasy_Outside_A4"] = [
    (plage(0, (16, 21), (32, 37), (48, 51), (64, 67)), "wall", "autre", "colombage"),
    (plage((60, 63), (76, 79)), "wall", "autre", "enduit et poutres"),
    ([24, 25, 40, 41, 30, 31, 46, 47], "wall", "bois", ""),
    ([96, 97, 112, 113, 128, 129, 144, 145], "wall", "pierre", "brique"),
    ([106, 107, 122, 123, 170, 186, 187, 202, 203, 218, 219, 234, 235], "wall", "pierre", ""),
]
R["Fantasy_Roofs"] = [
    (plage((144, 147), (160, 163)), "wall", "bois", "pignon sous le toit"),
    (plage((148, 151), (164, 167), (180, 183)), "wall", "autre", "pignon à colombage sous le toit"),
]
R["Diagonal_Walls_Top"] = [
    ([76, 77, 103, 110, 111, 115, 122, 123, 134, 135], "wall", "pierre", "tour d'angle du château ; " + OBLIQUE),
]
R["Big_Decoration"] = [(plage((169, 207)), "wall", "pierre", "tour de la cathédrale, verrières")]
R["Epitech_Pixel"] = [
    (plage((0, 15)), "overlay", "autre", "logo EPITECH peint au sol devant le château")]
R["Smith"] = [([18, 19, 20, 27, 28, 29], "prop", "pierre", "forge, foyer allumé")]
R["Fantasy_Door1"] = [(plage((0, 113)), "overlay", "bois", "porte plaquée sur la façade")]
R["Fantasy_Door2"] = [
    ([0, 12], "overlay", "autre", "grille plaquée sur la façade du mausolée"),
    ([3, 6, 8, 15, 18, 20, 102, 114], "overlay", "bois", "porte plaquée sur la façade"),
    ([99, 108, 111], "prop", "bois", "DOUTEUX : meuble à deux portes adossé au mur, posé dans la rue"),
]
R["Gate_Cathedral1"] = [(plage((0, 28)), "overlay", "bois", "portail plaqué sur la façade de la cathédrale")]
R["Waterwheel"] = [(plage((0, 20)), "prop", "bois", "roue du moulin, bas dans la rivière")]
R["Decoration"] = [([33, 45, 105, 117], "overlay", "autre", "torche ou lanterne accrochée au mur, source de lumière")]


def animees(ts):
    racine = ET.parse(ASSETS / ts.source).getroot()
    return {int(t.get("id")) for t in racine.findall("tile") if t.find("animation") is not None}


def main():
    carte = Carte()
    poses = carte.poses()
    SORTIE.mkdir(parents=True, exist_ok=True)
    for ts in carte.tilesets:
        if ts.nom not in poses:
            continue
        anim = animees(ts)
        lignes = []
        for ident in sorted(poses[ts.nom]):
            choix = [r for r in R[ts.nom] if ident in r[0]]
            if not choix:
                raise SystemExit(f"{ts.nom} {ident} : non classé")
            _, kind, surface, note = choix[-1]
            if ident in anim:
                note = f"{note} ; animée" if note else "animée"
            entree = {"kind": kind, "surface": surface, "note": note}
            lignes.append(f'    "{ident}": {json.dumps(entree, ensure_ascii=False)}')
        texte = f'{{\n  "tileset": "{ts.nom}",\n  "tiles": {{\n' + ",\n".join(lignes) + "\n  }\n}\n"
        (SORTIE / f"{ts.nom}.json").write_text(texte, encoding="utf-8", newline="\n")


if __name__ == "__main__":
    main()

"""Écrit unity/Assets/RpgEmpire/Data/tiles/toits-decors/<tileset>.json à partir de la table décidée à l'œil.

Sélecteur d'ids : "5" (un id), "5-9" (suite), "5..23" (rectangle de coins opposés
dans la planche). Une ligne plus basse remplace une ligne plus haute. Seuls les ids
posés sont écrits ; un id posé sans règle fait échouer le script.
"""
import json
import sys
from collections import Counter, defaultdict

import numpy as np

from carte import CALQUES, SORTIE, Carte
from planches import tuile

COUCHE = "couché dans l'axe z : à poser à plat, ne pas dresser"
LISIERE = "arbre isolé si le motif d'objets.json est complet, sinon lisière de forêt"
FALAISE = "pan de falaise en arche"
DIAG = "parapet en diagonale"

R = {
    "A3_Walls_And_Floors": [
        ("0..366", "roof", "tuile", ""),
        ("132..166,256..294", "roof", "bois", "planches ou rondins"),
        ("140..174,268..302", "roof", "autre", "chaume"),
    ],
    "Fantasy_Outside_A3": [("14,74,75,90,91", "roof", "tuile", "")],
    "Smith": [("0..11", "roof", "tuile", "auvent de la forge, cadre en bois")],
    "Fantasy_Roofs": [
        ("0-2", "prop", "autre", "pointes de faîtage, dressées sur le toit"),
        ("9-12,24-29,40-45,56-61,72,73,76,77", "roof", "bois", "pignon à deux pans"),
        ("74,75,88-93,104-109,120-125,136,137,140,141", "roof", "tuile", "pignon à deux pans"),
        ("138,139,153-156,168-173,184-189,200,201,204,205", "roof", "tuile", "pignon à deux pans"),
        ("178,179,192-197,208-213,224-229,240-245", "roof", "tuile", "pignon à deux pans"),
        ("142,143,158,159,174,175,190,191", "roof", "tuile", "noue : raccord entre deux toits"),
        ("32,33", "shadow", "autre", "ombre de l'arbre mort"),
        ("36..55,84..101", "roof", "autre", "toile d'auvent"),
        ("68-71,116,117", "roof", "autre", "bas de toile d'auvent et haut du poteau"),
        ("133,134", "prop", "bois", "poteau d'auvent"),
        ("48..83,98", "prop", "bois", "arbre mort"),
        ("96,97,99", "prop", "bois", "arbre mort"),
        ("114,130", "prop", "bois", "souche racinaire : pied de l'arbre mort et des chênes larges"),
        ("145,146,160-163", "wall", "bois", "triangle de pignon sous le toit"),
        ("165,166", "wall", "autre", "triangle de pignon à colombages"),
    ],
    "Roof_Windows": [
        ("0..55", "prop", "bois", "lucarne : se dresse sur la pente du toit"),
        ("72..121", "prop", "tuile", "lucarne : se dresse sur la pente du toit"),
        ("146..195", "prop", "tuile", "lucarne : se dresse sur la pente du toit"),
        ("216..265", "prop", "tuile", "lucarne : se dresse sur la pente du toit"),
        ("32,33,56,57", "prop", "bois", "lucarne de profil sur pan latéral"),
        ("100..127,172..197,244..271", "prop", "tuile", "lucarne de profil sur pan latéral"),
    ],
    "Fantasy_Chimney": [
        ("0..18", "prop", "autre", "fumée animée, translucide, sans ombre portée"),
        ("24..30", "prop", "pierre", "cheminée, dressée sur le toit"),
    ],
    "Decoration_Vegetation": [
        ("0..66", "overlay", "feuillage", "fleurs au ras du sol"),
        ("72..114", "prop", "feuillage", "plante à fleurs bleues"),
        ("120..186", "prop", "feuillage", "touffe d'herbes hautes"),
        ("177,189", "prop", "autre", "champignon"),
    ],
    "Fantasy_Outside_B": [
        ("7,16,23", "overlay", "feuillage", "jardinière plaquée sur la façade"),
        ("9,12,25,41,43,44,47", "wall", "pierre", "créneaux vus de face"),
        ("13,14", "wall", "pierre", "créneau du fond de la tour"),
        ("27,28,40,56", "top", "pierre", "parapet longeant l'axe z, vu de dessus"),
        ("29,30", "top", "pierre", "plate-forme de tour ronde"),
        ("45,46", "top", "pierre", "plate-forme de tour ronde, avec le créneau avant"),
        ("61..110", "wall", "pierre", "fût de tour ronde"),
        ("72-74,90", "wall", "bois", "charpente et poteaux d'abri"),
        ("75,76", "wall", "pierre", "pilier et écusson de rempart"),
        ("113", "overlay", "bois", "trappe ou volet plaqué"),
        ("115", "overlay", "pierre", "meurtrière plaquée"),
        ("120-122", "wall", "pierre", "arche ou mâchicoulis"),
        ("141,142,157,158", "wall", "pierre", DIAG),
        ("143,159", "wall", "pierre", "mur en diagonale"),
        ("152..217,232,233,248", "prop", "bois", "clôture"),
        ("154..171", "roof", "bois", "toit d'étable"),
        ("186,187,202,203", "wall", "bois", "charpente et poteaux d'abri"),
        ("184,185", "prop", "bois", "clôture longeant l'axe z : plan YZ, pas face caméra"),
        ("200,201", "prop", "bois", "clôture longeant l'axe z, extrémité"),
        ("162..182", "prop", "pierre", "cheminée, dressée sur le toit"),
        ("167", "prop", "pierre", "cheminée à deux conduits"),
        ("193,194,196-198,208-210,212,213,245", "overlay", "feuillage", "lierre translucide plaqué au mur"),
        ("183,199,215", "overlay", "feuillage", "plante grimpante plaquée au mur"),
        ("204,206", "wall", "pierre", "parapet de pont"),
    ],
    "Fantasy_Outside_C": [
        ("0..255", "prop", "bois", ""),
        ("0,16,32", "prop", "pierre", "colonne de brasero"),
        ("5,21", "prop", "feuillage", "buisson en bac"),
        ("8,24,231,247", "prop", "autre", "cage métallique"),
        ("9", "top", "eau", "abreuvoir, " + COUCHE),
        ("25", "prop", "bois", "face avant de l'abreuvoir"),
        ("33,34,49,50", "prop", "bois", "peau tendue sur cadre"),
        ("35,51", "prop", "autre", "enclume"),
        ("36,52", "top", "feuillage", "massif de fleurs, " + COUCHE),
        ("40,56", "top", "bois", "rondin, " + COUCHE),
        ("43,59", "top", "bois", "table longue, " + COUCHE),
        ("75", "prop", "bois", "face avant de la table longue"),
        ("48,64,80", "prop", "bois", "échelle appuyée au mur"),
        ("96,97,112,113,128,129,144", "prop", "autre", "râtelier d'armes"),
        ("104..153", "prop", "pierre", "puits couvert"),
        ("104,105,120,121", "prop", "tuile", "puits couvert"),
        ("106-108,122-124,140,141,156,157", "prop", "bois", "charrette"),
        ("138,139,154,155", "prop", "autre", "charrette de foin"),
        ("159", "overlay", "autre", "corde plaquée au mur"),
        ("160,176,192", "prop", "autre", "mannequin ou épouvantail"),
        ("173-175,189-191,207", "prop", "autre", "meule de foin"),
        ("168,169,184,185,200,201", "prop", "pierre", "puits à auvent de bois"),
        ("168,169", "prop", "bois", "puits à auvent de bois"),
        ("165,166,167,181-183,199", "prop", "autre", "sacs"),
        ("171,187", "prop", "bois", "croix de tombe"),
        ("172,188,203,204", "prop", "pierre", "stèle de tombe"),
        ("186,202", "prop", "bois", "pied de croix fleuri"),
        ("217-222,234-238,251-253", "prop", "autre", "linge sur corde, suspendu"),
        ("243", "prop", "feuillage", "pied de panneau avec buisson"),
        ("249,250", "shadow", "autre", "ombre de la corde à linge"),
    ],
    "Fantasy_Outside_A5": [
        ("40,42", "stairs", "bois", "marches du chemin de ronde"),
        ("79,87,102", "top", "terre", "plateau de falaise"),
        ("93-95,110,111", "top", "terre", "bord de plateau de falaise"),
        ("118,119", "cliff", "pierre", ""),
    ],
    "Fantasy_Outside_A5_Red": [
        ("76,84,97", "top", "herbe", "plateau de falaise"),
        ("88-90,105", "top", "herbe", "bord de plateau de falaise"),
        ("91,115", "cliff", "pierre", "coin mixte : falaise et herbe du plateau"),
        ("113", "cliff", "pierre", ""),
    ],
    "A4_Walls": [
        ("104..152,146..148", "wall", "pierre", "rempart"),
        ("293..339,319,321", "wall", "pierre", "façade de la tour noire"),
        ("591..593", "canopy", "feuillage", "dessus de la masse forestière"),
        ("614..616", "canopy", "feuillage", "bord avant de la masse forestière"),
    ],
    "Diagonal_Walls_Top": [
        ("48,50,51,86,87", "wall", "pierre", DIAG),
        ("60", "top", "pierre", "dallage bordé d'un " + DIAG),
        ("62,63,71", "top", "bois", "chemin de ronde bordé d'un " + DIAG),
    ],
    "Fantasy_Door2": [
        ("21", "overlay", "bois", "trappe posée au sol sous l'arbre lumineux"),
        ("96,101,113", "prop", "bois", "armoire"),
    ],
    "Big_drawbridge": [
        ("5..71,40,52,64", "prop", "autre", "chaîne du pont-levis"),
        ("5,7,16..31", "wall", "pierre", "montant du pont-levis et sa chaîne"),
        ("20..23,32..35", "prop", "autre", "chaîne du pont-levis"),
        ("44..71", "floor", "bois", "tablier du pont-levis abaissé, chaîne peinte dessus"),
        ("92,105,118,131", "prop", "autre", "chaîne du pont-levis"),
    ],
    "PM_Shadows": [("0..255", "shadow", "autre", "")],
    "Big_Decoration": [
        ("0..71", "roof", "tuile", "toit conique de tour"),
        ("145..159", "wall", "pierre", "couronnement de clocher"),
        ("148..212", "wall", "pierre", "tour noire"),
    ],
    "Signs": [
        ("0,3,9", "overlay", "bois", "enseigne plaquée, vue de face"),
        ("29,31,32", "prop", "bois", "enseigne sur potence latérale"),
    ],
    "Lamp": [("0..25", "prop", "autre", "lampadaire")],
    "Gate_Stone1": [
        ("9..29", "wall", "pierre", "porte du fort"),
        ("19,28", "wall", "autre", "herse"),
    ],
    "Big_Trees": [
        ("0..43", "canopy", "feuillage", "arbre accroché à la falaise"),
        ("28-30,36,37", "prop", "bois", "tronc accroché à la falaise, avec un morceau de roche"),
        ("41..67,48..67", "shadow", "autre", "ombre de l'arbre de falaise"),
    ],
    "Giant_Tree_No_Glowing": [
        ("975..1259", "canopy", "feuillage", "arbre géant"),
        ("1291..1373", "shadow", "autre", "ombre de l'arbre géant"),
        ("1293,1331-1333", "prop", "bois", "tronc de l'arbre géant"),
    ],
    "Glowing_Tree": [
        ("13..335", "canopy", "feuillage", "arbre lumineux, halo translucide"),
        ("368..450", "shadow", "autre", "ombre de l'arbre lumineux"),
        ("370,408-410", "prop", "bois", "tronc de l'arbre lumineux"),
    ],
    "Decoration": [
        ("0,12", "prop", "autre", "feu de brasero, animé"),
        ("3", "waterfall", "eau", "déversoir, animé"),
        ("15", "water", "eau", "remous du déversoir, animé"),
        ("30,39,42,54,66", "prop", "autre", "feu de camp, animé"),
        ("39", "prop", "pierre", "feu de camp éteint"),
        ("129,141", "prop", "autre", "lanterne suspendue"),
    ],
    "A1_Liquids_And_Misc": [("220..258", "top", "bois", "chemin de ronde")],
    "A2_Terrain_And_Misc": [("1063", "top", "bois", "chemin de ronde")],
}

EXTERIEUR = [
    ("0..35", "canopy", "feuillage", "petit chêne"),
    ("5..23", "canopy", "feuillage", "gros buisson sans tronc, pieds sur la rangée du bas"),
    ("35..71", "canopy", "feuillage", "chêne large"),
    ("49,65", "prop", "bois", "tronc du petit chêne"),
    ("85,101", "prop", "bois", "tronc du chêne large"),
    ("48,50,64,66,84,86,100,102,116-118,132", "shadow", "autre", "ombre d'arbre"),
    ("130,131,144..212,224,227,240", "canopy", "feuillage", LISIERE),
    ("2,3,19", "canopy", "feuillage", LISIERE),
    ("165..231", "canopy", "feuillage", "sapin"),
    ("230,246", "prop", "bois", "tronc du sapin"),
    ("4,20,80,96,112", "prop", "bois", "souche"),
    ("28,30,61,62", "prop", "pierre", "gros rocher isolé"),
    ("57..74,59,75,76,88-90,105,106", "prop", "pierre", "rocher"),
    ("77,91", "overlay", "pierre", "cailloux ou dalles au ras du sol"),
    ("78,94,95,107,110,111,126,127", "prop", "bois", "tronc couché"),
    ("92,93,108,109", "top", "bois", "tronc " + COUCHE),
    ("87,103", "prop", "feuillage", "arbuste"),
    ("121,122", "prop", "feuillage", "buisson"),
    ("124", "prop", "feuillage", "plante à fleurs bleues"),
    ("157-159,174,175,206", "prop", "autre", "champignons"),
    ("200..218", "top", "herbe", "plateau au-dessus de l'arche"),
    ("232-234,248-250", "cliff", "pierre", FALAISE),
]
R["Fantasy_Outside_D"] = R["Fantasy_Outside_D_Red"] = EXTERIEUR


def ids(spec, colonnes):
    for s in spec.split(","):
        if ".." in s:
            a, b = map(int, s.split(".."))
            c0, c1 = sorted((a % colonnes, b % colonnes))
            for r in range(a // colonnes, b // colonnes + 1):
                yield from (r * colonnes + c for c in range(c0, c1 + 1))
        else:
            a, _, b = s.partition("-")
            yield from range(int(a), int(b or a) + 1)


def poses(carte):
    n = defaultdict(Counter)
    for c in CALQUES:
        for g in carte.calques[c]:
            r = carte.resoudre(g)
            if r:
                n[r[0].nom][r[1]] += 1
    return n


def pixels(ts, i):
    """"vide", "ombre" (noir translucide seul), "melange" (dessin et ombre) ou ""."""
    a = np.array(tuile(ts, i))
    alpha, clair = a[..., 3], a[..., :3].max(2) >= 40
    ombre = int(((alpha > 0) & (alpha < 250) & ~clair).sum())
    dessin = int((alpha > 0).sum()) - ombre
    if not alpha.any():
        return "vide"
    return "ombre" if not dessin else "melange" if ombre > 20 else ""


def main():
    carte = Carte()
    SORTIE.mkdir(parents=True, exist_ok=True)
    manquants, total, bilan = [], 0, Counter()
    for nom, n in poses(carte).items():
        ts = next(t for t in carte.tilesets if t.nom == nom)
        table = {}
        for spec, kind, surface, note in R.get(nom, []):
            for i in ids(spec, ts.colonnes):
                table[i] = (kind, surface, note)
        tuiles = {}
        for i in sorted(n):
            if i not in table:
                manquants.append((nom, i))
                continue
            kind, surface, note = table[i]
            p = pixels(ts, i)
            if p == "vide":
                kind, surface, note = "overlay", "autre", "tuile vide : à ignorer"
            elif p == "ombre" and kind != "shadow":
                kind, surface, note = "shadow", "autre", "ombre peinte"
            elif p == "melange":
                note = (note + " ; " if note else "") + "ombre peinte incluse à détourer"
            tuiles[str(i)] = {"kind": kind, "surface": surface, "note": note}
            bilan[kind] += 1
        total += len(n)
        lignes = ",\n".join('    "%s": %s' % (k, json.dumps(v, ensure_ascii=False)) for k, v in tuiles.items())
        (SORTIE / (nom + ".json")).write_text(
            '{\n  "tileset": "%s",\n  "tiles": {\n%s\n  }\n}\n' % (nom, lignes), encoding="utf-8", newline="\n")
    print(total, "ids posés", dict(bilan))
    if manquants:
        sys.exit("sans classification : %s" % manquants)


if __name__ == "__main__":
    main()

"""Bâtiments : chaque pan de toit, le mur qui descend dessous et sa ligne de pieds."""
from collections import Counter

from carte import CALQUES

FAITE = {10: "bois", 74: "orange", 138: "ardoise", 178: "bleu"}
PIGNONS = {
    "bois": {*range(9, 13), *range(24, 30), *range(40, 46), *range(56, 62), 72, 73, 76, 77},
    "orange": {74, 75, *range(88, 94), *range(104, 110), *range(120, 126), 136, 137, 140, 141},
    "ardoise": {138, 139, *range(153, 157), *range(168, 174), *range(184, 190), 200, 201, 204, 205},
    "bleu": {178, 179, *range(192, 198), *range(208, 214), *range(224, 230), *range(240, 246)},
}
PENTES = {
    (0, 0): "tuiles-orange", (0, 1): "ardoise-bleue", (0, 3): "tuiles-roses", (1, 0): "tuiles-canal",
    (1, 3): "tuiles-rouges", (2, 1): "rondins", (2, 3): "chaume-sombre", (3, 0): "ardoise-noire",
    (3, 3): "tuiles-brunes", (4, 0): "planches", (4, 1): "planches-ajourees", (4, 2): "bardeaux",
    (4, 3): "chaume-clair", (5, 0): "ecailles-brunes", (5, 1): "ecailles-grises", (5, 2): "tuiles-bleues",
    (5, 3): "bardeaux-cadre",
}
# Relevé à l'œil là où le parcours automatique se trompe : (x, yToitHaut) -> champs.
CORRECTIONS = {
    (53, 167): {"yPieds": 176, "note": "bas du mur caché par les créneaux du rempart sud"},
    (163, 130): {"yPieds": 138, "note": "aile ouest du fort, en partie sous le toit voisin"},
    (163, 132): {"yPieds": 142, "xFaite": [166],
                 "note": "faîte raccordé par une noue au toit de l'aile ouest"},
    (30, 172): {"yPieds": 178, "note": "seules les colonnes 34 et 35 dépassent du pignon voisin"},
    (37, 156): {"yPieds": 162, "note": "seules les colonnes 40 et 41 dépassent du pignon voisin"},
    (4, 189): {"yPieds": 195, "note": "seules les colonnes 7 et 8 dépassent du pignon voisin"},
    (14, 153): {"yPieds": 163, "note": "pignon arrière de la maison dont le toit commence au rang 157"},
    (44, 147): {"yPieds": 153, "note": "corps central ; ses extrémités sont sous les pignons des ailes"},
    (13, 127): {"note": "cathédrale : nef et croisée, deux pignons à la suite sur le même faîte"},
    (11, 131): {"note": "cathédrale : transept"},
    (16, 138): {"note": "cathédrale : porche entre les clochers"},
    (116, 113): {"nom": "moulin", "roue": {"calque": "mur-3", "tileset": "Waterwheel"}},
    (23, 156): {"nom": "forge", "note": "auvent ouvert au centre"},
    (168, 125): {"nom": "fort"},
    (168, 129): {"note": "abri de bois adossé au fort, poteaux Fantasy_Outside_B 72 à 90"},
}
# Tours rondes ou carrées : toit posé sur un fût, x et rangs TMX.
TOURS = [
    {"nom": "tour-rempart-nord", "xFut": 31, "largeurFut": 2, "yHaut": 131, "yPieds": 141,
     "toit": {"x": 30, "largeur": 4, "yHaut": 132, "yBas": 137},
     "note": "deux fûts empilés ; tour du pont-levis latéral"},
    {"nom": "tour-porte-sud-ouest", "xFut": 48, "largeurFut": 2, "yHaut": 174, "yPieds": 180,
     "toit": {"x": 47, "largeur": 4, "yHaut": 172, "yBas": 177}},
    {"nom": "tour-porte-sud-est", "xFut": 54, "largeurFut": 2, "yHaut": 174, "yPieds": 180, "toit": None},
    {"nom": "tour-fort-ouest", "xFut": 166, "largeurFut": 2, "yHaut": 138, "yPieds": 144,
     "toit": {"x": 165, "largeur": 4, "yHaut": 135, "yBas": 140}},
    {"nom": "tour-fort-est", "xFut": 177, "largeurFut": 2, "yHaut": 137, "yPieds": 143,
     "toit": {"x": 176, "largeur": 4, "yHaut": 134, "yBas": 139}},
    {"nom": "tour-fort-nord", "xFut": 176, "largeurFut": 1, "yHaut": 125, "yPieds": 131, "toit": None,
     "note": "seule la moitié est de la tour est dessinée ; posée sur la terrasse du fort"},
    {"nom": "clocher-ouest", "xFut": 13, "largeurFut": 3, "yHaut": 136, "yPieds": 146, "toit": None},
    {"nom": "clocher-est", "xFut": 18, "largeurFut": 3, "yHaut": 136, "yPieds": 146, "toit": None},
    {"nom": "tour-noire", "xFut": 19, "largeurFut": 3, "yHaut": 84, "yPieds": 98, "toit": None,
     "note": "cornes et pointes débordent d'une colonne de chaque côté"},
    {"nom": "tour-bord-sud", "xFut": 10, "largeurFut": 2, "yHaut": 198, "yPieds": None,
     "toit": {"x": 9, "largeur": 4, "yHaut": 198, "yBas": 199}, "note": "coupée par le bord de la carte"},
]
MURS = {"A3_Walls_And_Floors", "A4_Walls", "Fantasy_Outside_A4", "Fantasy_Outside_B", "Fantasy_Roofs",
        "Gate_Cathedral1", "Big_Decoration", "Smith"}


def famille(nom, i):
    if nom == "Fantasy_Roofs":
        for f, s in PIGNONS.items():
            if i in s:
                return "pignon", f
    if nom == "A3_Walls_And_Floors" and i < 384:
        return "pente", PENTES[i // 64, i % 16 // 4]
    if nom == "Smith":
        return "pente", "bardeaux-cadre"
    if nom == "Fantasy_Outside_A3":
        return "pente", "tuiles-rouges" if i == 14 else "ecailles-grises"
    return None


def batiments(carte):
    cases = {}
    faites = {}
    for c in CALQUES:
        for k, g in enumerate(carte.calques[c]):
            r = carte.resoudre(g)
            f = r and famille(r[0].nom, r[1])
            if f:
                x, y = k % carte.l, k // carte.l
                cases.setdefault(f, set()).add((x, y))
                if f[0] == "pignon" and r[1] in FAITE:
                    faites.setdefault(f, []).append((x, y))
    mur = {}
    for k, g in enumerate(carte.calques["mur-1"]):
        r = carte.resoudre(g)
        if r and r[0].nom in MURS:
            mur[k % carte.l, k // carte.l] = r
    toits = set().union(*cases.values())
    sortie = []
    for (genre, materiau), points in cases.items():
        reste = set(points)
        while reste:
            pile, bloc = [reste.pop()], set()
            while pile:
                x, y = pile.pop()
                bloc.add((x, y))
                for v in ((x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)):
                    if v in reste:
                        reste.remove(v)
                        pile.append(v)
            if len(bloc) < 4:
                continue
            sommets = sorted(s for s in faites.get((genre, materiau), []) if s in bloc)
            xs, ys = [p[0] for p in bloc], [p[1] for p in bloc]
            pieds = Counter()
            # mur-1 continue sous le toit de la maison de devant et s'arrête avant la suivante :
            # ses pieds se lisent même quand ils sont cachés. Les colonnes extrêmes d'un pignon
            # sont l'avancée du toit, leur mur est celui du voisin.
            avancee = genre == "pignon"
            for x in range(min(xs) + avancee, max(xs) + 1 - avancee):
                y = max((q for p, q in bloc if p == x), default=None)
                if y is None or (x, y) not in mur and (x, y + 1) not in mur:
                    continue
                while (x, y + 1) in mur:
                    y += 1
                pieds[y] += 1
            b = {"type": genre, "materiau": materiau, "x": min(xs), "largeur": max(xs) - min(xs) + 1,
                 "yToitHaut": min(ys), "yToitBas": max(ys)}
            if genre == "pignon":
                b["xFaite"] = sorted({s[0] + 1 for s in sommets})
            if pieds:
                y, n = pieds.most_common(1)[0]
                b.update(yPieds=y, accord="%d/%d" % (n, sum(pieds.values())))
            else:
                b["yPieds"] = None
            b.update(CORRECTIONS.get((b["x"], b["yToitHaut"]), {}))
            caches = sum((x, b["yPieds"]) in toits - bloc for x in range(min(xs), max(xs) + 1))
            if caches:
                b["colonnesCachees"] = caches
            b["ligne"] = None if b["yPieds"] is None else carte.h - 1 - b["yPieds"]
            sortie.append(b)
    return sorted(sortie, key=lambda b: (b["yToitHaut"], b["x"]))


def tours(carte):
    return [dict(t, ligne=None if t["yPieds"] is None else carte.h - 1 - t["yPieds"]) for t in TOURS]

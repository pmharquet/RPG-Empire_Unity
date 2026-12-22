"""Écrit unity/Assets/RpgEmpire/Data/tiles/toits-decors/objets.json : objets de plusieurs tuiles et leurs pieds.

Un motif est une grille : lignes séparées par "/", cellules par un espace, "." = sans
importance, "a|b" = variantes, "a+b" = tuiles superposées. "R:114" va chercher l'id dans un autre tileset (ALIAS).
La première cellule d'une ligne est en x = 0. Un motif est reconnu miroir compris.
"""
import json
import sys
from collections import Counter, defaultdict

import numpy as np

from batiments import batiments, famille, tours
from carte import CALQUES, SORTIE, Carte
from classer import pixels
from planches import tuile

ALIAS = {
    "D": "Fantasy_Outside_D", "E": "Fantasy_Outside_D_Red", "C": "Fantasy_Outside_C",
    "B": "Fantasy_Outside_B", "R": "Fantasy_Roofs", "W": "Roof_Windows", "V": "Decoration_Vegetation",
    "F": "Fantasy_Chimney", "K": "Decoration", "L": "Lamp", "P": "Fantasy_Door2", "T": "Big_Trees",
    "G": "Giant_Tree_No_Glowing", "Y": "Glowing_Tree",
}


def bloc(a, b, col):
    """Rectangle de coins a et b écrit en grille."""
    return " / ".join(" ".join(str(r * col + c) for c in range(a % col, b % col + 1))
                      for r in range(a // col, b // col + 1))


# nom, tileset, pose, grille, ligne des pieds. Les plus grands motifs d'abord.
MOTIFS = [
    ("arbre-geant", "G", "debout", bloc(975, 1337, 39), 9),
    ("arbre-lumineux", "Y", "debout", bloc(13, 414, 39), 10),
    ("arbre-falaise-bas", "T", "falaise", bloc(0, 39, 12), 3),
    ("arbre-falaise-haut", "T", "falaise", bloc(4, 31, 12), 2),
]
for s, suffixe in (("D", ""), ("E", "-rouge")):
    MOTIFS += [
        ("chene-rond" + suffixe, s, "debout",
         ". . 130 131 . / 144 145 146 147 148 / 160 161 162 163 164 / 176 177 178 179 180 / "
         "67 68 69 70 71 / . . 85 . . / . . 101|R:114|R:130 . .", 6),
        ("chene-large" + suffixe, s, "debout",
         "35 36 37 38 39 / 51 52 53 54 55 / 67 68 69 70 71 / . . 85 . . / . . 101|R:114|R:130 . .", 4),
        ("petit-chene" + suffixe, s, "debout",
         "0 1 2 3 / 16 17 18 19 / 32 33 34 . / . 49 . . / . 65 . .", 4),
        ("sapin" + suffixe, s, "debout",
         "165 166 167 / 181 182 183 / 197 198 199 / 213 214 215 / 229 230 231 / . 246 .", 5),
        ("gros-buisson" + suffixe, s, "debout", "5 6 7 / 21 22 23", 1),
        ("arbuste" + suffixe, s, "debout", "87 / 103", 1),
        ("tronc-couche-z-champignons" + suffixe, s, "couche", "93 / 109", 1),
    ]
MOTIFS += [
    ("arbre-mort", "R", "debout",
     "48 49 50 51 / 64 65 66 67 / 80 81 82 83 / . . 98 . / . . 114|130 .", 4),
    ("rocher-isole", "D", "debout", "28 30 / 61 62", 1),
    ("rocher-large", "D", "debout", "57 58 / 73 74", 1),
    ("rocher-plat", "D", "debout", "75 76", 0),
    ("rocher-dresse", "D", "debout", "89 / 105", 1),
    ("tronc-couche", "D", "debout", "94 95", 0),
    ("tronc-couche-oblique", "D", "debout", "110 111 / 126 127", 1),
    ("tronc-couche-z", "D", "couche", "92 / 108", 1),
    ("souche-haute", "D", "debout", "80|96 / 112", 1),
    ("auvent-bleu", "R", "debout", "36 37 / 52 53 / 68 69 / . 133", 3),
    ("auvent-rouge", "R", "debout", "38 39 / 54 55 / 70 71 / 134 .", 3),
    ("auvent-beige", "R", "debout", "84 85 / 100 101 / 116 117 / . 133", 3),
    ("puits-couvert", "C", "debout", "104 105 / 120 121 / 136 137 / 152 153", 3),
    ("puits-auvent-plein", "C", "debout", "168 / 184 / 200", 2),
    ("puits-auvent-vide", "C", "debout", "169 / 185 / 201", 2),
    ("colonne-brasero", "C", "debout", "K:0 / 0+K:12 / 16 / 32", 3),
    ("feu-de-camp", "K", "debout", "30 / 42", 1),
    ("feu-de-camp-marmite", "K", "debout", "54 / 66", 1),
    ("lanterne-suspendue", "K", "suspendu", "129 / 141", 1),
    ("lampadaire", "L", "debout", "0 / 12 / 24", 2),
    ("lampadaire-2", "L", "debout", "1 / 13 / 25", 2),
    ("armoire", "P", "debout", "96|101 / 108|113", 1),
    ("charrette-tonneaux", "C", "debout", "140 141+125 / 156 157", 1),
    ("charrette-sacs", "C", "debout", "108 107 / 124 123", 1),
    ("charrette", "C", "debout", "106 107 / 122 123", 1),
    ("charrette-foin", "C", "debout", "138 139 / 154 155", 1),
    ("meule-de-foin", "C", "debout", "173|207 174 175|207 / 189 190 191", 1),
    ("pile-tonneaux", "C", "debout", "178 179 180 / 194 195 196", 1),
    ("trois-tonneaux", "C", "debout", "197 198 / 213 214", 1),
    ("tas-de-bois", "C", "debout", "72 73 74 / 88 89 90", 1),
    ("table-large", "C", "debout", "44 45 / 60 61", 1),
    ("banc", "C", "debout", "10 11 / 26 27", 1),
    ("banc-2", "C", "debout", "12 13 / 28 29", 1),
    ("caisse-inclinee", "C", "debout", "67 68 / 83 84", 1),
    ("rondin", "C", "debout", "57 58", 0),
    ("table-longue-z", "C", "couche", "43 / 59 / 75", 2),
    ("abreuvoir-z", "C", "couche", "9 / 25", 1),
    ("massif-fleurs-z", "C", "couche", "36 / 52", 1),
    ("rondin-z", "C", "couche", "40 / 56", 1),
    ("echelle", "C", "debout", "48 / 64 / 80", 2),
]
for nom, g in [
    ("buisson-en-bac", "5 / 21"), ("cage", "8 / 24"), ("cage-suspendue", "231 / 247"),
    ("peau-tendue", "33 / 49"), ("peau-tendue-profil", "34 / 50"), ("enclume", "35 / 51"),
    ("meule-a-aiguiser", "65 / 81"), ("meule-a-aiguiser-2", "66 / 82"), ("caisse", "69 / 85"),
    ("coffre", "71 / 87"), ("tabouret", "63 / 79"), ("hache-sur-souche", "76 / 92"),
    ("ratelier-haches", "96 / 112"), ("ratelier-epees", "97 / 113"), ("ratelier-bas", "128 / 144"),
    ("caisse-drap", "98|99 / 115"), ("tonneau-et-sacs", "100 / 116"), ("caisse-ouverte", "102 / 118"),
    ("caisse-couvercle", "103 / 118|119"), ("tonneau-ouvert", "131|163|164 / 147"),
    ("tonneau", "132|229|230|244|245|246 / 147|148"), ("caisse-et-sac", "133 / 149"),
    ("caisse-fermee", "134 / 150"), ("caisse-remplie", "135 / 151"), ("roue", "142 / 158"),
    ("planches-dressees", "127 / 143"), ("mannequin", "160|192 / 176"), ("cible", "161|162 / 177"),
    ("sacs", "165 / 181"), ("sacs-2", "166 / 182"), ("tombe-croix", "171 / 186|187|202"),
    ("tombe-stele", "172|203 / 188|204"), ("tonneaux-couches", "211 / 227"),
    ("tonneau-et-caisse", "212 / 228"), ("panneau-affichage", "208 / 240"),
    ("panneau-direction", "225|226|241 / 242|243"),
]:
    MOTIFS.append((nom, "C", "debout", g, 1))
MOTIFS += [
    ("cheminee-fumante-haute", "F", "toit", "0|2|4|6 / 12|14|16|18 / 24|26|28|30 / B:178|B:179|B:180|B:181|B:182", 3),
    ("cheminee-fumante", "F", "toit", "0|2|4|6 / 12|14|16|18 / 24|26|28|30", 2),
    ("cheminee-haute", "B", "toit", "162|163|164|165|166|167 / 178|179|180|181|182", 1),
]
for nom, a, b in [("bois", 0, 49), ("bois-eclairee", 2, 51), ("cintree", 4, 53), ("cintree-eclairee", 6, 55),
                  ("ardoise", 72, 121), ("bleue-eclairee", 146, 195), ("orange", 216, 265),
                  ("profil-bois", 32, 57), ("profil-ardoise-gauche", 100, 125),
                  ("profil-ardoise-droite", 102, 127), ("profil-bleue", 172, 197),
                  ("profil-orange-gauche", 244, 269), ("profil-orange-droite", 246, 271)]:
    MOTIFS.append(("lucarne-" + nom, "W", "toit", bloc(a, b, 24), b // 24 - a // 24))
for nom, a in [("fleur-bleue", 72), ("fleur-bleue-rouge", 78), ("fleur-bleue-2", 96), ("fleur-bleue-2-rouge", 102),
               ("herbes", 120), ("herbes-rouge", 126), ("herbes-2", 168), ("herbes-2-rouge", 174), ("champignon", 177)]:
    MOTIFS.append((nom, "V", "debout", "%d / %d" % (a, a + 12), 1))

POSES = {
    "debout": "tout le motif dans un seul plan vertical, au z de la ligne des pieds",
    "couche": "allongé dans l'axe z : reste à plat, hauteur faible ; seule la rangée du bas a une face avant",
    "toit": "vertical, posé sur la pente du toit au point des pieds ; le z vient de la hauteur du toit",
    "falaise": "le tronc sort de la paroi : au z de la paroi, pas du sol en dessous",
    "suspendu": "accroché à un mur : au z du mur, les pieds ne touchent pas le sol",
}
REGLES = [
    {"tileset": "Fantasy_Outside_D", "ids": [2, 3, 19, 130, 131] + [i for r in range(144, 241, 16) for i in range(r, r + 5)],
     "calques": ["toit-1", "toit-2"],
     "regle": "Case membre d'un chene-rond ou petit-chene de ce fichier : dresser avec l'objet. Sinon lisière de "
              "forêt (souvent tournée ou en miroir) : dessus de la masse forestière, à la hauteur de A4_Walls 592."},
    {"tileset": "A4_Walls", "ids": [614, 615, 616], "calques": ["toit-1"],
     "regle": "Rangée la plus au sud d'une masse de feuillage : arête avant du volume, au-dessus des troncs de mur-1. "
              "591 à 593 : dessus, à la hauteur de la canopée."},
    {"tileset": "Fantasy_Roofs", "ids": [114, 130], "calques": ["deco-1"],
     "regle": "Pied partagé : sous Fantasy_Roofs 98 c'est l'arbre mort, sous l'id 85 un chêne large ou rond."},
    {"tileset": "Fantasy_Outside_B", "ids": [27, 28, 40, 56], "calques": ["deco-1", "deco-3", "toit-1", "toit-2"],
     "regle": "Parapet nord-sud : volume bas longeant z sur le bord du chemin de ronde, pas une façade."},
    {"tileset": "Fantasy_Outside_B", "ids": [9, 12, 25, 41, 43, 44, 47],
     "calques": ["deco-1", "deco-3", "toit-1", "toit-2"],
     "regle": "Créneau de face : 9 et 12 sur le parapet nord (dos visible), 25, 41, 43, 44, 47 sur le parapet sud, "
              "dans le plan de la façade du rempart qui commence une ligne plus bas."},
    {"tileset": "Fantasy_Outside_B", "ids": [184, 185, 200, 201],
     "calques": ["deco-1", "deco-2", "deco-3", "toit-1", "toit-2", "toit-3"],
     "regle": "Clôture nord-sud : une suite verticale de ces ids est une seule clôture dans le plan YZ. "
              "Ne pas empiler les tuiles en hauteur."},
    {"tileset": "Fantasy_Outside_B", "ids": [152, 153], "calques": ["deco-3", "toit-2", "toit-3"],
     "regle": "Haut de poteau : appartient à la clôture de la rangée du dessous (232, 233, 184, 185 ou 201), "
              "à dresser dans son plan."},
    {"tileset": "Big_drawbridge", "ids": [44, 45, 46, 47, 56, 57, 58, 59, 68, 69, 70, 71], "calques": ["deco-2"],
     "regle": "Tablier à plat au-dessus de l'eau ; la chaîne peinte sur 45, 46, 57, 58 est redoublée par "
              "92, 105, 118, 131 de deco-3, à tendre de la tour au bout du tablier."},
    {"tileset": "PM_Shadows", "ids": [17], "calques": ["toit-3"],
     "regle": "En forêt (x >= 75, y TMX < 66) l'id 17 forme un voile continu d'assombrissement, pas une ombre "
              "portée. Voile et ombres portées sont séparés dans ombres-ambiantes.json."},
]
DOUTEUX = [
    "Statues : aucune dans ces calques ; les objets les plus proches sont les colonnes à brasero et les tombes.",
    "Moulin : seul son toit est ici ; murs dans mur-1, roue dans mur-3 (tileset Waterwheel).",
    "Big_Decoration 160 à 212, tour noire : dessinée en légère plongée, traitée en façade ; 162-163 et 173-175 "
    "montrent aussi un dessus.",
    "Fantasy_Outside_B 45, 46 : dessus de tour et créneau avant dans la même tuile, classées top.",
    "Diagonal_Walls_Top 60, 62, 63, 71 : sol et parapet diagonal dans la même tuile, classées top.",
    "Fantasy_Outside_A5_Red 91, 115 : falaise et herbe du plateau dans la même tuile, classées cliff.",
    "Fantasy_Outside_C 25, 75 : dessus et face avant dans la même tuile, classées prop.",
    "Fantasy_Door2 21 : trappe posée à plat près de l'arbre lumineux, seule de son espèce.",
    "Fantasy_Outside_A5 79, 87, 102 : terre de plateau sans bord ; indiscernable du sol, d'où top par voisinage.",
]


def lire_grille(texte, defaut):
    cellules = []
    for dy, ligne in enumerate(texte.split("/")):
        for dx, mot in enumerate(ligne.split()):
            for couche in mot.split("+") if mot != "." else []:
                variantes = []
                for v in couche.split("|"):
                    a, _, i = v.rpartition(":")
                    variantes.append((ALIAS[a or defaut], int(i)))
                cellules.append((dx, dy, variantes))
    return cellules


def pieds_px(ts, i):
    """Pixels vides sous le dessin opaque de la tuile des pieds (ombre exclue)."""
    a = np.array(tuile(ts, i))
    lignes = np.nonzero((a[..., 3] >= 250).any(1))[0]
    return int(47 - lignes[-1]) if len(lignes) else 0


def main():
    carte = Carte()
    ts = {t.nom: t for t in carte.tilesets}
    kinds = {}
    for f in SORTIE.glob("*.json"):
        d = json.loads(f.read_text(encoding="utf-8"))
        if "tiles" in d:
            kinds.update({(d["tileset"], int(i)): v for i, v in d["tiles"].items()})
    lieux, cases, ailleurs = defaultdict(list), defaultdict(list), set()
    # Une moitié d'objet est parfois posée dans un calque de sol ou de mur : on l'y retrouve,
    # mais seuls les ids des calques deco et toit servent de point de départ.
    for c in carte.ordre:
        for k, g in enumerate(carte.calques[c]):
            r = carte.resoudre(g)
            if r:
                x, y, miroir = k % carte.l, k // carte.l, g >> 28 == 8
                ailleurs.add((r[0].nom, r[1]))
                if c in CALQUES:
                    lieux[r[0].nom, r[1]].append((c, x, y, miroir))
                cases[x, y].append((c, (r[0].nom, r[1]), miroir))

    def utile(v):
        if v not in kinds:  # moitié posée seulement dans un calque de sol ou de mur
            return v in ailleurs and pixels(ts[v[0]], v[1]) not in ("vide", "ombre")
        return kinds[v]["kind"] != "shadow" and not kinds[v]["note"].startswith("tuile vide")

    def cachee(x, y):
        if not (0 <= x < carte.l and 0 <= y < carte.h):
            return True
        return any(famille(*v) for c, v, _ in cases[x, y] if c in CALQUES)

    pris, objets, connus = set(), [], set()
    for nom, s, pose, grille, pied in MOTIFS:
        cel = [(dx, dy, [v for v in vs if utile(v)]) for dx, dy, vs in lire_grille(grille, s)]
        cel = [c for c in cel if c[2]]
        if not cel:
            continue
        connus.update(v for c in cel for v in c[2])
        larg = max(c[0] for c in cel)
        candidats = {}
        for dx, dy, vs in cel:
            for v in vs:
                for _, x, y, m in lieux[v]:
                    m = m and larg > 0
                    o = (x - (larg - dx if m else dx), y - dy, m)
                    if o in candidats:
                        continue
                    trouve = []
                    for ex, ey, ws in cel:
                        cx = o[0] + (larg - ex if m else ex)
                        t = [(c, w, cx, o[1] + ey) for c, w, mm in cases.get((cx, o[1] + ey), [])
                             if w in ws and (mm == m or not larg) and (c, cx, o[1] + ey) not in pris]
                        if t:
                            trouve.append(t[-1])
                    candidats[o] = trouve
        # Un motif tronqué par le bord de carte ou une autre tuile reste valable à 60 %.
        seuil = max(1, -(-len(cel) * 6 // 10)) if len(cel) > 2 else len(cel)
        if nom in ("cheminee-fumante-haute", "colonne-brasero"):
            seuil = len(cel)
        poses = []
        for (x, y, m), trouve in sorted(candidats.items(), key=lambda e: (-len(e[1]), e[0])):
            trouve = [t for t in trouve if (t[0], t[2], t[3]) not in pris]
            if len(trouve) < seuil:
                vus = {(t[2], t[3]) for t in trouve}
                manque = [(x + (larg - dx if m else dx), y + dy) for dx, dy, _ in cel]
                manque = [q for q in manque if q not in vus]
                if pose == "toit" or len(cel) > 6 or not trouve or not all(cachee(*q) for q in manque):
                    continue
            pris.update((t[0], t[2], t[3]) for t in trouve)
            p = {"x": x, "y": y, "ligne": carte.h - 1 - y - pied}
            if m:
                p["miroir"] = True
            if len(trouve) < len(cel):
                p["absentes"] = len(cel) - len(trouve)
            poses.append(p)
        if not poses:
            print("motif sans occurrence :", nom)
            continue
        bas = [v for dx, dy, vs in cel if dy == pied for v in vs] or cel[-1][2]
        objets.append({
            "id": nom, "pose": pose, "largeur": larg + 1, "hauteur": max(c[1] for c in cel) + 1,
            "lignePieds": pied, "piedsPx": min(pieds_px(ts[t], i) for t, i in bas),
            "tuiles": [{"dx": dx, "dy": dy, "tuiles": ["%s:%d" % v for v in vs]} for dx, dy, vs in cel],
            "occurrences": sorted(poses, key=lambda p: (p["y"], p["x"])),
        })
    restes = Counter()
    for v in connus:
        for c, x, y, _ in lieux[v]:
            if (c, x, y) not in pris:
                restes[v] += 1
    sortie = {
        "conventions": {
            "x": "colonne de gauche du motif", "y": "rangée du haut, comptée depuis le haut (TMX)",
            "ligne": "L de la rangée des pieds, comptée depuis le bas de la carte ; z = ligne - hauteur du sol porteur "
                     "(terrasse, falaise, rempart), donc z = ligne au niveau 0",
            "lignePieds": "dy de la rangée des pieds", "piedsPx": "pixels vides sous les pieds dans cette rangée",
            "miroir": "motif retourné : dx devient largeur - 1 - dx",
            "batiments": "yToitHaut, yToitBas, yPieds sont des rangs TMX ; accord = colonnes de mur d'accord sur "
                         "yPieds ; colonnesCachees = pieds sous le toit de devant ; xFaite = abscisse du faîte ; pente = faîte au rang yToitHaut, égout en yToitBas",
            "tuilesHorsMotif": "tuiles posées seules, moitié d'objet masquée ou lisière de forêt : voir leur kind",
            "absentes": "cellules du motif non posées ici : cachées par un toit, hors carte ou jamais dessinées ; "
                        "x ou y peut être négatif, les pieds restent justes",
        },
        "poses": POSES, "objets": objets, "batiments": batiments(carte), "tours": tours(carte),
        "reglesContexte": REGLES, "casDouteux": DOUTEUX,
        "tuilesHorsMotif": {"%s:%d" % v: n for v, n in sorted(restes.items())},
    }
    texte = json.dumps(sortie, ensure_ascii=False, indent=1)
    (SORTIE / "objets.json").write_text(texte + "\n", encoding="utf-8", newline="\n")
    print(len(objets), "motifs,", sum(len(o["occurrences"]) for o in objets), "occurrences,",
          len(sortie["batiments"]), "bâtiments")
    if "-v" in sys.argv:
        for o in objets:
            print(o["id"], len(o["occurrences"]), "tronqués", sum("absentes" in p for p in o["occurrences"]),
                  "pieds", o["piedsPx"])
        print(dict(restes))


if __name__ == "__main__":
    main()

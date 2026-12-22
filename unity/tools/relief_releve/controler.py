"""Contrôle Data/relief contre la carte ; code de sortie 1 en cas d'erreur."""
import collections
import json
import sys

import numpy as np

from controler_constructions import bilan
from praticable import N, PAS, T, cases_atteintes
from releve import SORTIE
from terrain import Terrain

r = json.loads((SORTIE / "relief.json").read_text(encoding="utf-8"))
c = json.loads((SORTIE / "constructions.json").read_text(encoding="utf-8"))
t = Terrain()
H, G = t.H, r["niveaux"]
erreurs, avis = [], []


def case(x, y):
    return G[H - 1 - y][x]


def niveau(s):
    return -1 if s == "-" else int(s) if s.isdigit() else None


if len(G) != H or any(len(g) != t.L for g in G) or set("".join(G)) - set("-0123456789|/#"):
    erreurs.append("grille incomplète ou symbole inconnu")

# 1. Zone praticable : deux points voisins ne changent de niveau que par une pente ou un escalier.
atteintes, points = cases_atteintes()
k = T // PAS
sauts, faces = collections.Counter(), collections.Counter()
for dy, dx in ((0, 1), (1, 0)):
    for j, i in zip(*np.nonzero(points[:N - dy, :N - dx] & points[dy:, dx:])):
        a, b = (int(i) // k, int(j) // k), (int(i + dx) // k, int(j + dy) // k)
        if a != b:
            na, nb = niveau(case(*a)), niveau(case(*b))
            if na is not None and nb is not None and na != nb:
                sauts[a, b] += 1
for j, i in zip(*np.nonzero(points)):
    p = int(i) // k, int(j) // k
    if case(*p) == "|":
        faces[p] += 1
# Le centre de la boîte du joueur peut mordre sur le bord d'une case : moins de deux points de profondeur, ce
# n'est pas un passage.
par_case = points.reshape(200, k, 200, k).sum((1, 3))
for (a, b), n in sorted(sauts.items()):
    texte = f"{case(*a)}->{case(*b)} entre {a} et {b} (lignes Tiled), {n} points"
    if min(par_case[a[1], a[0]], par_case[b[1], b[0]]) <= 2 * k:
        avis.append("frôlement " + texte)
    else:
        erreurs.append("saut " + texte)

# 2. Escaliers et raccords.
for e in r["escaliers"]:
    if e["niveauHaut"] is None or e["niveauBas"] is None or e["niveauHaut"] <= e["niveauBas"]:
        erreurs.append(f"escalier sans dénivelé {e}")
    if e["profondeur"] <= 0:
        avis.append(f"escalier vertical à l'écran, x {e['x0']}-{e['x1']} L {e['l0']}-{e['l1']}")
for e in r["raccords"]:
    vus = set()
    for x0, x1, l in e["cases"]:
        for x in range(x0, x1 + 1):
            for dx, dl in ((0, 1), (0, -1), (1, 0), (-1, 0)):
                if 0 <= x + dx < t.L and 0 <= l + dl < H:
                    vus.add(niveau(G[l + dl][x + dx]))
    if not {e["niveauBas"], e["niveauHaut"]} <= vus:
        erreurs.append(f"raccord {e['id']} ne touche pas ses deux niveaux : {vus}")

# 3. Falaises : hauteur dessinée contre dénivelé relevé.
frontales = [f for f in r["falaises"] if not f["diagonale"] and f["type"] != "flanc"]
largeur = lambda fs: sum(f["x1"] - f["x0"] + 1 for f in fs)  # noqa: E731
ecarts = [f for f in frontales if not f["fiable"]]
print(f"falaises : {largeur(r['falaises'])} colonnes, dont {largeur(frontales)} frontales sans diagonale, "
      f"{largeur(f for f in frontales if f['fiable'])} égales au dénivelé relevé")
for f in r["falaises"]:
    if None not in (f["niveauHaut"], f["niveauBas"]) and f["niveauHaut"] <= f["niveauBas"] and f["type"] != "flanc":
        erreurs.append(f"falaise à l'envers ou nulle {f}")
for f in ecarts:
    avis.append(f"falaise dessinée {f['hauteurDessinee']}, relevée {f['niveauHaut']}->{f['niveauBas']}, "
                f"x {f['x0']}-{f['x1']} pied L{f['pied']}")

# 4. Constructions, sur les douze calques.
erreurs += bilan(c)

print("niveaux :", dict(sorted(collections.Counter("".join(G)).items())))
print(f"praticable : {len(atteintes)} cases, sauts de niveau : {len(sauts)}, cases de falaise effleurées : {len(faces)}")
print(f"{len(c['batiments'])} bâtiments, {len(c['tours'])} tours, {len(c['remparts'])} remparts")
print(f"avis ({len(avis)}) :", *avis, sep="\n  ")
print("erreurs :", *(erreurs or ["aucune"]), sep="\n  ")
sys.exit(bool(erreurs))

"""Nature du terrain par case et découpage en régions planes. Ligne 0 en haut (repère Tiled)."""
import collections
import json
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / "tiles/sols_murs"))
from carte import MASQUE, RACINE, Carte  # noqa: E402

TUILES = RACINE / "unity/Assets/RpgEmpire/Data/tiles/sols-murs"
# Côtés portant des pierres de liseré : la case est du côté haut.
BORDS = {88: "ON", 89: "N", 90: "NE", 93: "ON", 94: "N", 95: "NE", 96: "O", 98: "E", 101: "O", 103: "E",
         104: "OS", 105: "S", 106: "SE", 109: "OS", 110: "S", 111: "SE"}
DIAGONALES = {91, 92, 107, 108, 116, 123}
VOISINS = {"N": (0, -1), "S": (0, 1), "O": (-1, 0), "E": (1, 0)}
OPPOSE = {"N": "S", "S": "N", "O": "E", "E": "O"}
PLATS = {"floor", "top", "water"}


class Terrain:
    def __init__(self):
        self.carte = c = Carte()
        self.L, self.H = c.largeur, c.hauteur
        defs = {f.stem: json.loads(f.read_text(encoding="utf-8"))["tiles"] for f in TUILES.glob("*.json")}
        self.kind = {}
        self.surface = {}
        self.a5 = {}
        self.pont = set()
        self.mur = {}
        for y in range(self.H):
            for x in range(self.L):
                for nom in ("sol-1", "sol-2", "sol-3", "mur-1", "mur-2", "mur-3"):
                    gid = c.calques[nom][y * self.L + x]
                    if not gid & MASQUE:
                        continue
                    ts, i = c.resoudre(gid)
                    d = defs[ts.nom][str(i)]
                    if nom == "sol-1" and ts.nom.startswith("Fantasy_Outside_A5"):
                        self.a5[x, y] = i
                    if d["kind"] in ("overlay", "shadow", "prop"):
                        continue
                    if "pont" in d["note"] and d["surface"] == "bois":
                        self.pont.add((x, y))
                    if nom.startswith("mur") and d["kind"] in ("wall", "roof", "top"):
                        self.mur[x, y] = (d["kind"], d["surface"], ts.nom, i)
                    elif d["kind"] == "wall":
                        self.mur[x, y] = ("quai", d["surface"], ts.nom, i)
                    elif (x, y) not in self.pont or "pont" in d["note"]:
                        self.kind[x, y], self.surface[x, y] = d["kind"], d["surface"]

    def bords(self, p):
        return BORDS.get(self.a5.get(p), "") if self.kind.get(p) == "top" else ""

    def separes(self, p, sens):
        dx, dy = VOISINS[sens]
        q = p[0] + dx, p[1] + dy
        return sens in self.bords(p) or OPPOSE[sens] in self.bords(q)

    def regions(self):
        """{case plate: numéro}, propagation à quatre voisins sans traverser de liseré."""
        num, n = {}, 0
        for y in range(self.H):
            for x in range(self.L):
                if (x, y) in num or self.kind[x, y] not in PLATS:
                    continue
                file = collections.deque([(x, y)])
                num[x, y] = n
                while file:
                    p = file.popleft()
                    for s, (dx, dy) in VOISINS.items():
                        q = p[0] + dx, p[1] + dy
                        if q in self.kind and q not in num and self.kind[q] in PLATS and not self.separes(p, s):
                            num[q] = n
                            file.append(q)
                n += 1
        return num

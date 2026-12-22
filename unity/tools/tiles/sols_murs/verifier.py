"""Vérifie la couverture et la cohérence des JSON ; code de sortie 1 en cas d'erreur.

--contexte liste aussi, pour chaque id, les natures trouvées dessous quand il y en a plusieurs.
"""
import collections
import json
import sys

from carte import CALQUES, MASQUE, Carte
from generer import SORTIE

KINDS = {"floor", "wall", "cliff", "stairs", "water", "waterfall", "roof", "top", "prop", "canopy", "overlay", "shadow"}
SURFACES = {"herbe", "terre", "pierre", "bois", "eau", "lave", "neige", "autre"}
VERTICAL = {"wall", "cliff", "waterfall", "prop", "roof", "stairs"}

carte = Carte()
poses = carte.poses()
erreurs = []
defs = {}
for f in sorted(SORTIE.glob("*.json")):
    d = json.loads(f.read_text(encoding="utf-8"))
    if d["tileset"] != f.stem:
        erreurs.append(f"{f.name} : tileset {d['tileset']}")
    defs[d["tileset"]] = {int(k): v for k, v in d["tiles"].items()}
total = couverts = 0
for ts in carte.tilesets:
    attendus = set(poses.get(ts.nom, ()))
    connus = defs.get(ts.nom, {})
    total += len(attendus)
    couverts += len(attendus & set(connus))
    erreurs += [f"{ts.nom} {i} : manquant" for i in sorted(attendus - set(connus))]
    erreurs += [f"{ts.nom} {i} : jamais posé" for i in sorted(set(connus) - attendus)]
    for i, v in connus.items():
        if set(v) != {"kind", "surface", "note"} or v["kind"] not in KINDS or v["surface"] not in SURFACES:
            erreurs.append(f"{ts.nom} {i} : entrée invalide {v}")
        if v["kind"] == "floor" and v["surface"] != "bois" and ts.tuile(i).getchannel("A").getextrema()[0] < 255:
            erreurs.append(f"{ts.nom} {i} : sol non opaque")

print(f"couverture : {couverts}/{total} ids, {len(defs)} tilesets")
print("natures :", dict(collections.Counter(v["kind"] for t in defs.values() for v in t.values())))

dessous = collections.defaultdict(collections.Counter)
if not erreurs:
    for i in range(carte.largeur * carte.hauteur):
        base = "vide"
        for nom in CALQUES:
            gid = carte.calques[nom][i]
            if gid & MASQUE:
                ts, ident = carte.resoudre(gid)
                v = defs[ts.nom][ident]
                dessous[ts.nom, ident][base] += 1
                if v["kind"] not in ("overlay", "shadow"):
                    base = v["kind"]
    voile = [k for k, c in dessous.items()
             if k[0] == "A1_Liquids_And_Misc" and 540 <= k[1] < 700 and set(c) != {"water"}]
    erreurs += [f"{k} : voile d'eau hors de l'eau {dict(dessous[k])}" for k in voile]
    if "--contexte" in sys.argv:
        for (nom, ident), c in sorted(dessous.items()):
            v = defs[nom][ident]
            if v["kind"] in ("overlay", "shadow") and set(c) & VERTICAL and set(c) - VERTICAL:
                print(f"  {nom} {ident} ({v['kind']}) sur {dict(c)}")
douteux = [(n, i) for n, t in defs.items() for i, v in t.items() if "DOUTEUX" in v["note"]]
print(f"douteux : {len(douteux)} ids, avec règle de contexte :",
      sum("CONTEXTE" in v["note"] for t in defs.values() for v in t.values()))
print("\n".join(erreurs) or "aucune erreur")
sys.exit(bool(erreurs))

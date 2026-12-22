"""Contrôle les données écrites par classer.py et objets.py. Code de sortie 1 si une règle est violée."""
import json
import sys

from carte import CALQUES, SORTIE, Carte
from classer import pixels, poses

KINDS = {"floor", "wall", "cliff", "stairs", "water", "waterfall", "roof", "top", "prop", "canopy", "overlay", "shadow"}
SURFACES = {"herbe", "terre", "pierre", "bois", "feuillage", "tuile", "eau", "autre"}


def main():
    carte, erreurs, total = Carte(), [], 0
    ts = {t.nom: t for t in carte.tilesets}
    n = poses(carte)
    fichiers = {f.stem for f in SORTIE.glob("*.json")} - {"objets"}
    if fichiers != set(n):
        erreurs.append("fichiers et tilesets posés diffèrent : %s" % (fichiers ^ set(n)))
    for nom in sorted(fichiers & set(n)):
        d = json.loads((SORTIE / (nom + ".json")).read_text(encoding="utf-8"))
        tuiles = {int(i): v for i, v in d["tiles"].items()}
        total += len(n[nom])
        if d["tileset"] != nom or set(tuiles) != set(n[nom]):
            erreurs.append("%s : ids manquants ou en trop %s" % (nom, set(tuiles) ^ set(n[nom])))
        for i, v in tuiles.items():
            if set(v) != {"kind", "surface", "note"} or v["kind"] not in KINDS or v["surface"] not in SURFACES:
                erreurs.append("%s %d : format %s" % (nom, i, v))
            p = pixels(ts[nom], i)
            if p == "ombre" and v["kind"] != "shadow":
                erreurs.append("%s %d : ombre pure classée %s" % (nom, i, v["kind"]))
    ombres = {i: pixels(ts["PM_Shadows"], i) for i in n["PM_Shadows"]}
    if set(ombres.values()) - {"ombre", "vide"}:
        erreurs.append("PM_Shadows contient du dessin : %s" % ombres)
    toit3 = [carte.resoudre(g) for g in carte.calques["toit-3"] if g]
    toit3 = [i for t, i in toit3 if t.nom == "PM_Shadows"]
    print("PM_Shadows toit-3 : %d tuiles, dont %d vides" % (len(toit3), sum(ombres[i] == "vide" for i in toit3)))

    objets = json.loads((SORTIE / "objets.json").read_text(encoding="utf-8"))
    for o in objets["objets"]:
        for p in o["occurrences"]:
            vus = 0
            for t in o["tuiles"]:
                dx = o["largeur"] - 1 - t["dx"] if p.get("miroir") else t["dx"]
                x, y = p["x"] + dx, p["y"] + t["dy"]
                if 0 <= x < carte.l and 0 <= y < carte.h:
                    ici = {"%s:%d" % (r[0].nom, r[1]) for c in carte.ordre
                           if (r := carte.resoudre(carte.calques[c][y * carte.l + x]))}
                    vus += bool(ici & set(t["tuiles"]))
            if vus < len(o["tuiles"]) - p.get("absentes", 0):
                erreurs.append("%s en %s : motif non retrouvé" % (o["id"], p))
    print("%d ids posés dans %s, %d erreurs" % (total, ", ".join(CALQUES), len(erreurs)))
    if erreurs:
        sys.exit("\n".join(erreurs))


if __name__ == "__main__":
    main()

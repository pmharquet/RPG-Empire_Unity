"""Écrit l'entrée de extraire/ : carte, classement, relevé, objets et sources C# du relief.

    python preparer.py <dossier>
    dotnet run -c Release --project extraire -p:Relief=<dossier>/relief/ -- \
        <dossier>/entree.json <dossier>/maillage.bin <dossier>/sol.bin
"""
import json
import sys
from pathlib import Path

from sources import RELIEF, RPG, Carte, Images, calques_java, dossier, lire_json


def classement(famille):
    fiches = (json.loads(c) for nom, c in dossier(RPG + "Data/tiles/" + famille).items() if nom != "objets.json")
    return {(f["tileset"], int(i)): t["kind"] for f in fiches for i, t in f["tiles"].items()}


def objets(carte, rang):
    """Tuiles réellement posées de chaque objet relevé."""
    sortie = []
    for motif in lire_json(RPG + "Data/tiles/toits-decors/objets.json")["objets"]:
        for o in motif["occurrences"]:
            tuiles = []
            for t in motif["tuiles"]:
                x = o["x"] + (motif["largeur"] - 1 - t["dx"] if o.get("miroir") else t["dx"])
                y = o["y"] + t["dy"]
                if 0 <= x < carte.l and 0 <= y < carte.h:
                    for nom in t["tuiles"]:
                        tileset, i = nom.rsplit(":", 1)
                        tuiles.append([x, carte.h - 1 - y, rang[tileset], int(i)])
            sortie.append({"ligne": o["ligne"], "couche": motif["pose"] == "couche", "tuiles": tuiles})
    return sortie


def main(sortie):
    carte = Carte()
    images = Images(carte)
    rang = {ts.nom: i for i, ts in enumerate(carte.tilesets)}
    kinds = {"sol": classement("sols-murs"), "deco": classement("toits-decors")}
    kinds["mur"], kinds["toit"] = kinds["sol"], kinds["deco"]
    dessous, dessus = calques_java()
    if dessous + dessus != carte.ordre:
        raise SystemExit(f"calques de la carte et du Java différents : {carte.ordre}")

    definitions, numeros, calques = [], {}, []
    for nom in carte.ordre:
        famille = nom.split("-")[0]
        cases = []
        for L in range(carte.h):
            for g in carte.calques[nom][(carte.h - 1 - L) * carte.l:(carte.h - L) * carte.l]:
                trouve = carte.resoudre(g)
                if not trouve:
                    cases.append(-1)
                    continue
                ts, i = trouve
                kind = kinds[famille][ts.nom, i]
                if (rang[ts.nom], i, kind) not in numeros:
                    numeros[rang[ts.nom], i, kind] = len(definitions)
                    definitions.append({"tileset": rang[ts.nom], "id": i, "kind": kind,
                                        "opacite": images.opacite(ts, i)})
                cases.append(numeros[rang[ts.nom], i, kind] * 8 + (g >> 31 & 1) + (g >> 30 & 1) * 2 + (g >> 29 & 1) * 4)
        calques.append({"nom": nom, "dessus": nom in dessus, "cases": cases})

    sortie.mkdir(parents=True, exist_ok=True)
    (sortie / "entree.json").write_text(json.dumps({
        "taille": carte.l, "tilesets": list(rang), "definitions": definitions, "calques": calques,
        "niveaux": lire_json(RPG + "Data/relief/relief.json")["niveaux"], "objets": objets(carte, rang),
    }), encoding="utf-8")
    (sortie / "relief").mkdir(exist_ok=True)
    for nom, contenu in dossier(RELIEF).items():
        (sortie / "relief" / nom).write_bytes(contenu)
    print(f"{len(definitions)} définitions, calques sous les personnages : {', '.join(dessous)} ; dessus : {', '.join(dessus)}")


if __name__ == "__main__":
    main(Path(sys.argv[1]))

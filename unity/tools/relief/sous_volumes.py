"""Tuiles visibles que le relief pose sous un volume d'ombre : le soleil les ombrerait à tort.

Depuis la racine du dépôt :
    dotnet run --project unity/tools/relief -c Release -- surfaces surfaces.txt
    python unity/tools/relief/sous_volumes.py surfaces.txt [x0 x1 ligne0 ligne1]

Volumes et relief sont vus par la caméra : un point de hauteur y et de profondeur z est à la ligne y + z. À un pixel
donné, une surface plus basse que le volume est derrière lui.
"""
import collections
import json
import pathlib
import sys
import xml.etree.ElementTree as ET

import numpy as np
from PIL import Image

RACINE = pathlib.Path(__file__).resolve().parents[3]
DONNEES = RACINE / "unity/Assets/RpgEmpire/Data"
CARTE = RACINE / "assets/rpg-map.tmx"
COTE = 200
T = 48
N = 8  # points par côté de tuile
RETRAIT = (1 / T, -2 / T, 2 / T)  # décalage des volumes, voir docs/volumes-ombre.md
TOLERANCE = 0.13
MINIMUM = 6  # points sur 64 : en dessous, bord de silhouette


def hauteur_des_volumes():
    haut = np.full((COTE * N, COTE * N), -99.0)
    points = []
    for ligne in open(DONNEES / "ombres/volumes.txt", encoding="utf-8-sig"):
        champs = ligne.split()
        if not champs:
            continue
        if champs[0] == "b":
            points = []
        elif champs[0] == "s":
            x, y, z = (float(v) - r for v, r in zip(champs[1:4], RETRAIT))
            points.append((x, y + z, y))
        elif champs[0] == "t":
            remplir(haut, *(points[int(i)] for i in champs[1:4]))
    return haut


def remplir(haut, a, b, c):
    (x0, l0, h0), (x1, l1, h1), (x2, l2, h2) = a, b, c
    aire = (x1 - x0) * (l2 - l0) - (x2 - x0) * (l1 - l0)
    if abs(aire) < 1e-9:
        return
    i0, i1 = max(0, int(min(x0, x1, x2) * N) - 1), min(COTE * N, int(max(x0, x1, x2) * N) + 2)
    j0, j1 = max(0, int(min(l0, l1, l2) * N) - 1), min(COTE * N, int(max(l0, l1, l2) * N) + 2)
    if i0 >= i1 or j0 >= j1:
        return
    x, ligne = np.meshgrid((np.arange(i0, i1) + .5) / N, (np.arange(j0, j1) + .5) / N)
    u = ((x - x0) * (l2 - l0) - (x2 - x0) * (ligne - l0)) / aire
    v = ((x1 - x0) * (ligne - l0) - (x - x0) * (l1 - l0)) / aire
    dedans = (u >= -1e-9) & (v >= -1e-9) & (u + v <= 1 + 1e-9)
    zone = haut[j0:j1, i0:i1]
    zone[dedans] = np.maximum(zone[dedans], (h0 + u * (h1 - h0) + v * (h2 - h0))[dedans])


def lire_planches():
    planches = []
    for tileset in ET.parse(CARTE).getroot().findall("tileset"):
        source = CARTE.parent / tileset.get("source")
        image = source.parent / ET.parse(source).getroot().find("image").get("source")
        alpha = np.asarray(Image.open(image).convert("RGBA"))[:, :, 3]
        planches.append((source.stem, alpha))
    return planches


def tuiles_visibles(fichier, planches):
    """Hauteur et rang de la tuile vue en chaque point, et liste des tuiles."""
    hauteur = np.full((COTE * N, COTE * N), np.nan)
    rang = np.full(hauteur.shape, -1)
    tuiles = []
    pas = np.array([int((k + .5) * T / N) for k in range(N)])
    v, u = np.meshgrid((np.arange(N) + .5) / N, (np.arange(N) + .5) / N, indexing="ij")
    pleins = {}
    for ligne in open(fichier, encoding="utf-8-sig"):
        champs = ligne.split()
        calque, x, l, tileset, numero = map(int, champs[:5])
        bg, bd, hg, hd = map(float, champs[6:10])
        nom, alpha = planches[tileset]
        if (tileset, numero) not in pleins:
            colonnes = alpha.shape[1] // T
            y0, x0 = numero // colonnes * T, numero % colonnes * T
            pleins[tileset, numero] = (alpha[y0 + pas][:, x0 + pas] >= 128)[::-1]
        plein = pleins[tileset, numero]
        h = np.where(v >= u, bg + v * (hg - bg) + u * (hd - hg), bg + u * (bd - bg) + v * (hd - bd))
        zone = np.s_[l * N:l * N + N, x * N:x * N + N]
        hauteur[zone][plein] = h[plein]
        rang[zone][plein] = len(tuiles)
        tuiles.append((x, l, calque, f"{nom}:{numero}", champs[5], f"{bg:g}>{hg:g}"))
    return hauteur, rang, tuiles


def lire_constructions():
    """[(id, x0, x1, première ligne, dernière ligne)], débord d'une colonne compris."""
    donnees = json.loads((DONNEES / "relief/constructions.json").read_text(encoding="utf-8"))
    boites = [(b["id"], b["x0"] - 1, b["x1"] + 1, b["pied"], b.get("toitL1") or b["pied"] + b["hauteurFacade"])
              for b in donnees["batiments"]]
    boites += [(t["id"], t["x0"] - 1, t["x1"] + 1, t["pied"], t["pied"] + t["hauteurFut"] + 5) for t in donnees["tours"]]
    boites += [(r["id"], r["x0"], r["x1"], min(r["l0"], r["pied"] or r["l0"]), r["l1"]) for r in donnees["remparts"]]
    return boites


def main():
    zone = [int(a) for a in sys.argv[2:6]] or [0, COTE - 1, 0, COTE - 1]
    volumes = hauteur_des_volumes()
    hauteur, rang, tuiles = tuiles_visibles(sys.argv[1], lire_planches())
    ecart = volumes - hauteur
    dessous = ecart > TOLERANCE
    boites = lire_constructions()
    lignes = []
    for r, n in collections.Counter(rang[dessous].tolist()).items():
        x, l, calque, tuile, nature, surface = tuiles[r]
        noms = "+".join(b[0] for b in boites if b[1] <= x <= b[2] and b[3] <= l <= b[4])
        if n < MINIMUM or not noms or not (zone[0] <= x <= zone[1] and zone[2] <= l <= zone[3]):
            continue
        points = np.s_[l * N:l * N + N, x * N:x * N + N]
        mediane = np.median(ecart[points][(rang[points] == r) & dessous[points]])
        lignes.append((nature, noms, x, l, calque, tuile, surface, f"{mediane:.2f}", f"{n}/64"))
    for ligne in sorted(lignes):
        print(*ligne)
    print(len(lignes), "tuiles de constructions sous un volume :",
          dict(collections.Counter(ligne[0] for ligne in lignes)))


if __name__ == "__main__":
    main()

"""Place prise par chaque sprite autour de ses pieds, en pixels de carte, contre les limites de DepthOrder.

    python sprites.py <dossier>
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

from maillage import Maillage
from sources import RACINE, RPG, T, lire_json

# Position Java dans la cellule affichée, depuis son coin bas gauche (JOU-03, MOB-03, PNJ-01).
ORIGINES = {"player": (64, 64), "npc": (0, 0), "monster": (30, 30)}
LAPINS = (95, 80)
CALQUES_MAX = 7  # flat, body, outfit, hair, hat, tool1, tool2
AVANCE_MAX = (8 + CALQUES_MAX - 1) / 512  # SpriteQuadLayout : (rang + FirstLayer) × LayerSpacing


def emprise_java(perso, planches):
    """[gauche, droite, sous, dessus] de tous les pixels visibles de toutes les cellules des planches utilisées."""
    ox, oy = LAPINS if perso["id"].startswith("rabbit") else ORIGINES[perso["kind"]]
    px, py = ox + perso["feetOffset"][0] * T, oy + perso["feetOffset"][1] * T
    boites = []
    for nom in {n for c in perso["clips"] for n in c["sheets"].values()}:
        cote = planches[nom]["cellSize"]
        alpha = np.asarray(Image.open(RACINE / "assets" / planches[nom]["source"]).convert("RGBA"))[..., 3]
        if perso["kind"] == "npc":
            alpha = alpha[:cote, :cote]  # le Java ne lit que la première cellule
        h, l = (n // cote for n in alpha.shape)
        cellules = (alpha[:h * cote, :l * cote] > 0).reshape(h, cote, l, cote).any((0, 2))
        lignes, colonnes = np.nonzero(cellules.any(1))[0], np.nonzero(cellules.any(0))[0]
        s = perso["scale"]
        boites.append((colonnes[0] * s - px, (colonnes[-1] + 1) * s - px,
                       (cote - 1 - lignes[-1]) * s - py, (cote - lignes[0]) * s - py))
    b = np.array(boites)
    return [b[:, 0].min(), b[:, 1].max(), b[:, 2].min(), b[:, 3].max()]


def emprise_unity(perso):
    (l, h), (px, py), s = perso["cell"], perso["pivot"], perso["scale"]
    return [-px * s, (l - px) * s, -py * s, (h - py) * s]


def emprises():
    """{id: emprise} réunissant le dessin du Java et la case d'atlas d'Unity."""
    catalogue = lire_json(RPG + "Data/animations.json")
    planches = {p["id"]: p for p in catalogue["sheets"]}
    sortie = {}
    for perso in catalogue["characters"]:
        a = emprise_unity(perso)
        b = emprise_java(perso, planches) if perso["kind"] in ORIGINES else a
        sortie[perso["id"]] = [min(a[0], b[0]), max(a[1], b[1]), min(a[2], b[2]), max(a[3], b[3])]
    return sortie


def boite():
    """Boîte qui contient tous les sprites, en pixels entiers : gauche, droite, sous, dessus."""
    e = np.array(list(emprises().values()))
    return [int(np.floor(e[:, 0].min())), int(np.ceil(e[:, 1].max())), int(np.floor(e[:, 2].min())),
            int(np.ceil(e[:, 3].max()))]


def joueur():
    """Joueur au repos, de face, alpha franc : pixels [ligne depuis le bas, colonne, canal] dans boite()."""
    gauche, droite, sous, dessus = boite()
    image = np.zeros((dessus - sous, droite - gauche, 4), np.uint8)
    catalogue = lire_json(RPG + "Data/animations.json")
    planches = {p["id"]: p for p in catalogue["sheets"]}
    perso = next(p for p in catalogue["characters"] if p["id"] == "player")
    px, py = (int(o + d * T) for o, d in zip(ORIGINES["player"], perso["feetOffset"]))
    repos = next(c for c in perso["clips"] if c["id"] == "idle")
    for calque in repos["layers"]:
        planche = Image.open(RACINE / "assets" / planches[repos["sheets"][calque]]["source"]).convert("RGBA")
        cellule = np.asarray(planche.crop((0, 0, 64, 64)).resize((128, 128), Image.Resampling.NEAREST))[::-1]
        ici = image[-py - sous:-py - sous + 128, -px - gauche:-px - gauche + 128]
        ici[cellule[..., 3] >= 128] = cellule[cellule[..., 3] >= 128]
    image[image[..., 3] > 0, 3] = 255
    return image


def limites(ordre):
    """Limites exactes, en tuiles, d'après les niveaux des calques réellement utilisés (0 à 7 dessous, 8 à 11 dessus)."""
    return ordre["niveau"] - 7 * ordre["pas"], ordre["dessus"] + 8 * ordre["pas"] - ordre["niveau"] - AVANCE_MAX


def main(dossier):
    ordre = Maillage(dossier).ordre
    sous_max, dessus_max = limites(ordre)
    print(f"annoncé : {ordre['sous_max']:.2f} sous les pieds, {ordre['dessus_max']:.2f} au-dessus ; "
          f"exact, calques de sprite compris : {sous_max:.4f} et {dessus_max:.4f}")
    erreurs = int(ordre["sous_max"] >= sous_max) + int(ordre["dessus_max"] >= dessus_max)
    for nom, (gauche, droite, sous, dessus) in emprises().items():
        correct = -sous / T <= ordre["sous_max"] and dessus / T <= ordre["dessus_max"]
        erreurs += not correct
        print(f"{nom:14} sous {-sous / T:5.2f}  dessus {dessus / T:5.2f}  gauche {-gauche / T:5.2f}  "
              f"droite {droite / T:5.2f}  {'' if correct else 'HORS LIMITE'}")
    print(f"{erreurs} dépassement(s)")
    return int(erreurs > 0)


if __name__ == "__main__":
    sys.exit(main(Path(sys.argv[1])))

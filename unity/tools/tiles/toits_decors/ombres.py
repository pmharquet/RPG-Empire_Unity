"""Écrit unity/Assets/RpgEmpire/Data/tiles/ombres-ambiantes.json depuis PM_Shadows.

Le voile de forêt (assombrissement de zone, à garder) est séparé des ombres portées
(à retirer, remplacées par les ombres dynamiques).
"""
import json

import numpy as np

from carte import DONNEES, Carte
from planches import tuile

FICHIER = DONNEES / "ombres-ambiantes.json"
VIDE = 33
# Forêt Interdite, en rangs TMX : le voile y est d'un seul tenant, coupé seulement par
# les deux grands arbres, sous lesquels il continue en toit-1 et toit-2.
FORET = {"calques": ("toit-1", "toit-2", "toit-3"), "x": 77, "y": 65}


def est_voile(calque, x, y, i):
    """Tuile pleine ou bord dentelé, dans la forêt. Les ids géométriques sont des ombres portées."""
    return (calque in FORET["calques"] and x >= FORET["x"] and y <= FORET["y"]
            and (i == 17 or i % 16 >= 11))


def masque(ts, i):
    """Alphas de la tuile, ligne par ligne depuis le haut : [alpha, longueur, ...]."""
    a = np.array(tuile(ts, i))[..., 3].ravel()
    coupes = np.flatnonzero(np.diff(a)) + 1
    debuts = np.concatenate(([0], coupes))
    longueurs = np.diff(np.concatenate((debuts, [a.size])))
    return [int(v) for paire in zip(a[debuts], longueurs) for v in paire]


def plages(carte, garder):
    """{calque: [[x, ligne, longueur, id, orientation], ...]}, lignes de haut en bas."""
    sortie = {}
    for calque in carte.ordre:
        liste, avant = [], None
        for k, g in enumerate(carte.calques[calque]):
            r = carte.resoudre(g)
            x, y = k % carte.l, k // carte.l
            if not r or r[0].nom != "PM_Shadows" or r[1] == VIDE or not garder(calque, x, y, r[1]):
                continue
            cle = (carte.h - 1 - y, r[1], g >> 28)
            if avant == (x - 1, cle):
                liste[-1][2] += 1
            else:
                liste.append([x, cle[0], 1, cle[1], cle[2]])
            avant = (x, cle)
        if liste:
            sortie[calque] = liste
    return sortie


def main():
    carte = Carte()
    ts = next(t for t in carte.tilesets if t.nom == "PM_Shadows")
    voile = plages(carte, est_voile)
    portees = plages(carte, lambda *a: not est_voile(*a))
    ids = sorted({p[3] for part in (voile, portees) for liste in part.values() for p in liste})
    opacites = {}
    for i in ids:
        m = masque(ts, i)
        opacites[i] = {"moyenne": round(sum(a * n for a, n in zip(m[::2], m[1::2])) / 2304 / 255, 4), "alphas": m}
    conventions = {
        "plage": "[x, ligne, longueur, id, orientation] ; x vers la droite, ligne comptée depuis le bas de la carte",
        "orientation": "bits du gid Tiled : 8 miroir horizontal, 4 miroir vertical, 2 transposition, appliquée d'abord",
        "facteur": "éclairage ambiant du pixel = 1 - alpha / 255, à multiplier à la couleur",
        "alphas": "tuile de 48 x 48 lue ligne par ligne depuis le haut : alpha, longueur, alpha, longueur...",
        "moyenne": "opacité moyenne de la tuile, de 0 à 1, si une valeur unique par tuile suffit",
        "calques": "une plage n'assombrit que son calque et ceux du dessous ; voile en toit-1 et toit-2 : "
                   "passe sous le feuillage des deux grands arbres",
        "voile": "assombrissement de zone à garder", "ombresPortees": "à retirer, remplacées par les ombres dynamiques",
    }

    def bloc(d):
        return "{\n" + ",\n".join("  %s: %s" % (json.dumps(str(k)), json.dumps(v, ensure_ascii=False, separators=(",", ":")))
                                 for k, v in d.items()) + "\n }"

    parties = {"conventions": conventions, "opacites": opacites, "voile": voile, "ombresPortees": portees}
    texte = '{\n "largeur": %d,\n "hauteur": %d,\n ' % (carte.l, carte.h)
    texte += ",\n ".join('"%s": %s' % (k, bloc(v)) for k, v in parties.items()) + "\n}\n"
    json.loads(texte)
    FICHIER.write_text(texte, encoding="utf-8", newline="\n")
    for nom, part in (("voile", voile), ("ombres portées", portees)):
        print(nom, {c: (sum(p[2] for p in v), len(v)) for c, v in part.items()}, "(tuiles, plages)")


if __name__ == "__main__":
    main()

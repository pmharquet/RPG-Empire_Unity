"""Compare la carte 2D avec PM_Shadows à la carte sans PM_Shadows assombrie par ombres-ambiantes.json.

Le fichier JSON est la seule source d'ombre du second rendu. Code de sortie 1 si un pixel
s'écarte de plus d'un niveau sur 255, ou si une tuile posée manque dans le fichier.
"""
import json
import sys
from collections import defaultdict

import numpy as np

from carte import Carte
from ombres import FICHIER, VIDE
from planches import orienter, tuile


def poser(fond, rgb, alpha):
    a = alpha[..., None].astype(np.float32) / 255
    return np.rint(fond * (1 - a) + rgb * a)


def main():
    carte = Carte()
    d = json.loads(FICHIER.read_text(encoding="utf-8"))
    alphas = {int(i): np.repeat(v["alphas"][::2], v["alphas"][1::2]).reshape(48, 48) for i, v in d["opacites"].items()}
    cases = {"voile": defaultdict(dict), "ombresPortees": defaultdict(dict)}
    for partie, par_case in cases.items():
        for calque, liste in d[partie].items():
            for x, ligne, n, i, o in liste:
                a = alphas[i].T if o & 2 else alphas[i]
                a = a[:, ::-1] if o & 8 else a
                a = a[::-1] if o & 4 else a
                for dx in range(n):
                    if calque in par_case[x + dx, d["hauteur"] - 1 - ligne]:
                        sys.exit("plages superposées dans %s en %s" % (calque, (x + dx, ligne)))
                    par_case[x + dx, d["hauteur"] - 1 - ligne][calque] = a

    images, vides, total, bilan = {}, 0, 0, defaultdict(lambda: [0, 0, 0])
    for y in range(carte.h):
        for x in range(carte.l):
            k = y * carte.l + x
            voile, portees = cases["voile"].get((x, y), {}), cases["ombresPortees"].get((x, y), {})
            pile, ombre = [], False
            for calque in carte.ordre:
                g = carte.calques[calque][k]
                r = carte.resoudre(g)
                if not r:
                    continue
                if g not in images:
                    im = np.array(orienter(tuile(*r), g))
                    images[g] = im[..., :3].astype(np.float32), im[..., 3]
                pm = r[0].nom == "PM_Shadows"
                ombre |= pm
                total += pm
                vides += pm and r[1] == VIDE
                pile.append((calque, pm, *images[g]))
            if not ombre and not voile and not portees:
                continue
            avec = sans = np.zeros((48, 48, 3), np.float32)
            for calque, pm, rgb, alpha in pile:
                avec = poser(avec, rgb, alpha)
                if not pm:
                    sans = poser(sans, rgb, alpha)
                for part in (voile, portees):
                    if calque in part:
                        sans = np.rint(sans * (1 - part[calque][..., None].astype(np.float32) / 255))
            nom = "voile et ombre portée" if voile and portees else "voile" if voile else \
                "ombre portée" if portees else "tuile vide"
            b = bilan[nom]
            b[0] += 1
            b[1] = max(b[1], int(np.abs(avec - sans).max()))
            b[2] += int((avec != sans).any(-1).sum())
    ecrites = sum(p[2] for part in cases for liste in d[part].values() for p in liste)
    for nom, (n, ecart, px) in bilan.items():
        print("%s : %d cases, écart maximal %d niveau(x), %d pixels différents" % (nom, n, ecart, px))
    print("%d tuiles PM_Shadows posées = %d dans le fichier + %d vides" % (total, ecrites, vides))
    if total != ecrites + vides or max(b[1] for b in bilan.values()) > 1:
        sys.exit("ÉCHEC")


if __name__ == "__main__":
    main()

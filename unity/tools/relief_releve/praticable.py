"""Zone atteinte par le joueur, d'après le calque collision : parcours au pas de 6 px depuis l'apparition."""
import collections
import xml.etree.ElementTree as ET

import numpy as np

import terrain  # noqa: F401  (ajoute carte au chemin)
from carte import ASSETS, T

PAS = 6
N = 200 * T // PAS
# Boîte de 30 x 20 px (JOU-04), arrondie à 24 x 24 ; son centre est 14 px sous la position.
DEMI = 2
DEPART = (8300, 200 * T - 2530 + 14)


def points_bloques():
    """Tableau [ligne, colonne] des points de la grille couverts par un objet de collision."""
    bloque = np.zeros((N, N), bool)
    grille = np.arange(N) * PAS
    racine = ET.parse(ASSETS / "rpg-map.tmx").getroot()
    groupe = next(g for g in racine.findall("objectgroup") if g.get("name") == "collision")
    for o in groupe.findall("object"):
        x, y, w, h = (float(o.get(k, 0)) for k in ("x", "y", "width", "height"))
        poly = o.find("polygon")
        pts = None
        if poly is not None:
            pts = [tuple(map(float, p.split(","))) for p in poly.get("points").split()]
            pts = [(x + a, y + b) for a, b in pts]
            x, y = min(p[0] for p in pts), min(p[1] for p in pts)
            w, h = max(p[0] for p in pts) - x, max(p[1] for p in pts) - y
        i0, i1 = np.searchsorted(grille, (x, x + w + .01))
        j0, j1 = np.searchsorted(grille, (y, y + h + .01))
        gx, gy = np.meshgrid(grille[i0:i1], grille[j0:j1])
        if pts:
            m = np.zeros(gx.shape, bool)
            for (x1, y1), (x2, y2) in zip(pts, pts[1:] + pts[:1]):
                if y1 != y2:
                    m ^= ((y1 > gy) != (y2 > gy)) & (gx < (x2 - x1) * (gy - y1) / (y2 - y1) + x1)
        elif o.find("ellipse") is not None:
            m = np.hypot(gx - x - w / 2, gy - y - h / 2) <= min(w, h) / 2
        else:
            m = np.ones(gx.shape, bool)
        bloque[j0:j1, i0:i1] |= m
    return bloque


def points_atteints(bloque):
    large = np.ones((N, N), bool)
    c = np.pad(np.cumsum(np.cumsum(bloque, 0), 1), ((1, 0), (1, 0)))
    k = 2 * DEMI + 1
    somme = c[k:, k:] - c[:-k, k:] - c[k:, :-k] + c[:-k, :-k]
    large[DEMI:N - DEMI, DEMI:N - DEMI] = somme > 0
    occupe = bytearray(large.astype(np.uint8).tobytes())
    s = round(DEPART[1] / PAS) * N + round(DEPART[0] / PAS)
    if occupe[s]:
        raise SystemExit("apparition bloquée")
    vu = bytearray(N * N)
    vu[s] = 1
    file = collections.deque([s])
    while file:
        p = file.popleft()
        for q in (p - 1, p + 1, p - N, p + N):
            if not occupe[q] and not vu[q]:
                vu[q] = 1
                file.append(q)
    return np.frombuffer(bytes(vu), np.uint8).reshape(N, N).astype(bool)


def cases_atteintes():
    """{(colonne, ligne)} dont le centre de la boîte du joueur peut occuper un point ; et les points."""
    v = points_atteints(points_bloques())
    k = T // PAS
    par_case = v.reshape(200, k, 200, k).sum((1, 3))
    return {(int(x), int(y)) for y, x in zip(*np.nonzero(par_case))}, v

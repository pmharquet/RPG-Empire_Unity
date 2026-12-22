"""Positions praticables par le joueur : sa boîte de 30 × 20 px ne touche aucun obstacle.

Les pieds sont au bas du sprite, 24 px sous la position Java (JOU-04) : la boîte va de 0 à 20 px au-dessus d'eux.
"""
import xml.etree.ElementTree as ET

import numpy as np

from sources import RACINE, T

DEMI = np.array([15.0, 10.0])
CENTRE = np.array([0.0, 10.0])  # de la boîte, depuis les pieds


def formes():
    racine = ET.parse(RACINE / "assets/rpg-map.tmx").getroot()
    hauteur = int(racine.get("height")) * T
    groupe = next(g for g in racine.findall("objectgroup") if g.get("name") == "collision")
    for o in groupe.findall("object"):
        x, y, l, h = (float(o.get(k, 0)) for k in ("x", "y", "width", "height"))
        polygone = o.find("polygon")
        if polygone is not None:
            points = np.array([p.split(",") for p in polygone.get("points").split()], float) + (x, y)
            points[:, 1] = hauteur - points[:, 1]
            yield "polygone", points
        elif l > 0 and h > 0:
            bas = hauteur - y - h
            yield ("cercle" if o.find("ellipse") is not None else "rectangle"), np.array([[x, bas], [x + l, bas + h]])


def touche(genre, points, p):
    """Vrai où la boîte centrée en p, tableau [n, 2], chevauche la forme."""
    if genre == "rectangle":
        return ((p + DEMI > points[0]) & (p - DEMI < points[1])).all(1)
    if genre == "cercle":  # rayon du Java, le plus petit : aucune position praticable n'est oubliée
        centre, rayon = points.mean(0), (points[1] - points[0]).min() / 2
        ecart = np.maximum(np.abs(p - centre) - DEMI, 0)
        return (ecart ** 2).sum(1) < rayon ** 2
    dedans = np.zeros(len(p), bool)
    coupe = np.zeros(len(p), bool)
    for a, b in zip(points, np.roll(points, -1, 0)):
        if a[1] != b[1]:
            passe = (a[1] > p[:, 1]) != (b[1] > p[:, 1])
            dedans ^= passe & (p[:, 0] < (b[0] - a[0]) * (p[:, 1] - a[1]) / (b[1] - a[1]) + a[0])
        # Segment contre boîte : séparés sur x, sur y, ou selon la normale du segment.
        n = np.array([b[1] - a[1], a[0] - b[0]])
        coupe |= ((np.maximum(a, b) > p - DEMI) & (np.minimum(a, b) < p + DEMI)).all(1) \
            & (np.abs((p - a) @ n) < np.abs(n) @ DEMI)
    return dedans | coupe


def praticables(x, L, l, h, taille=200):
    """Pieds libres d'un rectangle de cases, au pas d'une demi-tuile ; tableau [n, 2] en demi-tuiles (2x, 2L)."""
    gx, gL = np.meshgrid(np.arange(2 * x, 2 * (x + l)), np.arange(2 * L, 2 * (L + h)))
    demis = np.stack([gx.ravel(), gL.ravel()], 1)
    p = demis * (T / 2) + CENTRE
    libre = ((p - DEMI >= 0) & (p + DEMI <= taille * T)).all(1)
    for genre, points in formes():
        proches = libre & (p + DEMI > points.min(0)).all(1) & (p - DEMI < points.max(0)).all(1)
        if proches.any():
            libre[proches] = ~touche(genre, points, p[proches])
    return demis[libre]

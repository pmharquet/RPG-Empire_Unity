"""Contrôle d'une capture éclairée par le soleil (option --ombres de comparer.py).

Un pixel comparé est juste s'il vaut la couleur de référence (éclairé), cette couleur
multipliée par le facteur d'ombre en lumière linéaire (à l'ombre), ou une valeur
intermédiaire située dans une bande de transition d'au plus `bande` pixels entre les deux.
Un pixel d'art vaut ici un pixel de la référence, à 48 px par tuile.

Dans la portée d'une source allumée le jour (torches, feux, lave), le pixel peut recevoir en plus sa lumière :
sa couleur à elle, et pas plus que son intensité à cette distance. Une autre teinte reste un écart.

Une ombre peinte (77/255 de noir en sRGB) reste à quelques niveaux du facteur 0,48 : la couleur ne
les sépare pas. comparer.py exige donc aussi une capture neutre, jugée sans ce module.

Ce contrôle ignore où une ombre DOIT tomber : une ombre nette mais mal placée est acceptée.
Un éclat de lumière ou d'ombre plus fin que la transition n'atteint aucune des deux couleurs :
ses quelques pixels sont signalés.
"""
import json
from pathlib import Path

import numpy as np

SOURCES = Path(__file__).resolve().parents[2] / "Assets/RpgEmpire/Data/lights.json"
FACTEUR = 0.48
BANDE = 2


def vers_lineaire(v):
    v = np.asarray(v, np.float32) / 255
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


def vers_srgb(v):
    v = np.clip(v, 0, 1)
    return 255 * np.where(v <= 0.0031308, v * 12.92, 1.055 * v ** (1 / 2.4) - 0.055)


LINEAIRE = vers_lineaire(np.arange(256)).astype(np.float32)


def estimer_gain(ref, cap, valide, facteur=FACTEUR):
    """Gain linéaire RVB. Un rapport proche du facteur est ramené à la lumière avant la médiane."""
    gains = []
    for k in range(3):
        r, c = ref[..., k][valide], cap[..., k][valide]
        utiles = (r >= 64) & (c < 255)
        if utiles.sum() < 100:
            gains.append(1.0)
            continue
        rapport = LINEAIRE[c[utiles]] / LINEAIRE[r[utiles]]
        gains.append(float(np.median(np.where(rapport < facteur ** 0.5, rapport / facteur, rapport))))
    return np.array(gains)


def etendre(masque, n):
    """Dilatation carrée de n pixels."""
    res = masque
    for axe in (0, 1):
        cumul = np.cumsum(np.pad(res, [(n + 1, n) if a == axe else (0, 0) for a in (0, 1)]), axis=axe, dtype=np.int32)
        taille = masque.shape[axe]
        res = np.take(cumul, np.arange(taille) + 2 * n + 1, axe) > np.take(cumul, np.arange(taille), axe)
    return res


def lueur_des_sources(rect, forme, chemin=SOURCES):
    """Lumière linéaire que les sources du jour peuvent ajouter au plus à chaque pixel, et leur couleur.

    La hauteur de la surface n'est pas connue : on prend, sur la ligne d'écran du pixel, le point le plus proche de
    la source. Renvoie (maximum, couleur) ; la couleur est celle de la source la plus forte. Deux sources de même
    type s'ajoutent. Atténuation d'URP : 1 / d², ramenée à 0 au bord de la portée.
    """
    donnees = json.loads(Path(chemin).read_text(encoding="utf-8"))
    x0, l0, _, h = rect
    pas = h / forme[0]
    x, l = np.meshgrid(x0 + (np.arange(forme[1]) + 0.5) * pas, l0 + h - (np.arange(forme[0]) + 0.5) * pas)
    maximum, forte = np.zeros(forme, np.float32), np.zeros(forme, np.float32)
    couleur = np.ones((*forme, 3), np.float32)
    for source in donnees["lights"]:
        genre = donnees["kinds"][source["kind"]]
        if genre["activation"] != "always":
            continue
        ligne = source["y"] + source["height"] + genre.get("lift", 0) - source.get("forward", genre.get("forward", 0))
        d2 = (x - source["x"]) ** 2 + (l - ligne) ** 2 / 2
        force = source.get("intensity", genre["intensity"]) * (1 + genre["flickerAmplitude"])
        recu = (force * np.clip(1 - (d2 / genre["range"] ** 2) ** 2, 0, 1) ** 2 / np.maximum(d2, 0.01)).astype(np.float32)
        maximum += recu
        plus = recu > forte
        forte[plus] = recu[plus]
        couleur[plus] = vers_lineaire([int(genre["color"][i:i + 2], 16) for i in (1, 3, 5)])
    return maximum, couleur


def sans_lueur(cible, pleine, facteur, lueur):
    """Lumière de source la plus vraisemblable : (ajout pour un pixel éclairé, pour un pixel à l'ombre)."""
    maximum, couleur = lueur
    ajout = pleine * couleur
    libre = cible < 1  # Un canal saturé ne dit plus combien de lumière il reçoit.
    norme = np.maximum((ajout ** 2 * libre).sum(axis=2), 1e-9)
    return [np.clip(((cible - pleine * f) * ajout * libre).sum(axis=2) / norme, 0, maximum)[..., None] * ajout
            for f in (1, facteur)]


def classer(ref, cap, compare, gain, tolerance, facteur=FACTEUR, bande=BANDE, lueur=None):
    """Renvoie (faux, delta, classes). delta : distance à la plus proche des deux couleurs admises."""
    pleine = LINEAIRE[ref] * gain.astype(np.float32)
    cible = LINEAIRE[cap]
    au_soleil, a_l_ombre = sans_lueur(cible, pleine, facteur, lueur) if lueur else (0, 0)
    d_eclaire = np.abs(cap - vers_srgb(pleine + au_soleil)).max(axis=2)
    d_ombre = np.abs(cap - vers_srgb(pleine * facteur + a_l_ombre)).max(axis=2)
    eclaire, ombre = d_eclaire <= tolerance, d_ombre <= tolerance
    # Pixel intermédiaire : même teinte, éclairement compris entre l'ombre et la lumière.
    k = (cible * pleine).sum(axis=2) / np.maximum((pleine ** 2).sum(axis=2), 1e-9)
    teinte = np.abs(cap - vers_srgb(pleine * np.clip(k, facteur, 1)[..., None])).max(axis=2) <= tolerance
    if lueur:
        # Entre les deux, la part d'ombre et la lumière reçue sont inconnues : on essaie les ombres intermédiaires.
        for part in np.linspace(facteur, 1, 12)[1:-1]:
            ajout = sans_lueur(cible, pleine, part, lueur)[1]
            teinte |= np.abs(cap - vers_srgb(pleine * part + ajout)).max(axis=2) <= tolerance
    entre = compare & teinte & ~eclaire & ~ombre

    # Trop sombres pour trancher, ou non comparés : ils prolongent la lumière comme l'ombre,
    # mais une transition exige aussi, tout près, un pixel franchement éclairé et un à l'ombre.
    neutre = (eclaire & ombre) | ~compare
    franc_eclaire, franc_ombre = compare & eclaire & ~ombre, compare & ombre & ~eclaire
    transition = np.zeros_like(entre)
    if bande and entre.any():
        for i in range(1, bande + 1):
            transition |= etendre(franc_eclaire | neutre, i) & etendre(franc_ombre | neutre, bande + 1 - i)
        transition &= entre & etendre(franc_eclaire, 4 * bande) & etendre(franc_ombre, 4 * bande)
    faux = compare & ~eclaire & ~ombre & ~transition
    classes = {"eclaire": franc_eclaire, "ombre": franc_ombre, "indecis": compare & eclaire & ombre,
               "transition": transition}
    return faux, np.minimum(d_eclaire, d_ombre).astype(np.float32), classes

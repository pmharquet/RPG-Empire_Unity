"""Zones de contrôle des personnages : une par zone de la carte, avec la commande de comparaison.

  python zones.py                 liste, références dans sortie/zones/ et commandes
  python zones.py --liste         liste et commandes seulement

Chaque cadre est en tuiles entières, centré dans sa zone. Il montre d'abord les types de
personnages encore jamais vus, puis le plus de types possible ; un personnage compte s'il est dans la zone
et absent des cadres précédents. Aucun sprite n'en touche
le bord, sauf mention AU BORD : une scène réduite à ce cadre montre donc la même chose que la carte
entière. Le Port garde le cadre de validation du portage.
"""
import argparse
import sys

import numpy as np
from PIL import Image

import personnages
from carte import PEINTES, PORTEES, SORTIE, Carte
from planches import polygone, sans_accents

DOSSIER = SORTIE / "zones"
PORT = (164, 48, 24, 26)
TAILLE = PORT[2:]
SANS = (PORTEES, PEINTES)


def boites(carte):
    """[(nom, gauche, bas, droite, haut)] en tuiles : pixels visibles de chaque personnage, barre et ombre comprises."""
    res = {}
    for s in personnages.lister(carte, portage=True):
        (cw, ch), (aw, ah) = s.cellule, s.taille
        if s.genre == "corps":
            alpha = np.zeros((ch, cw), bool)
            with Image.open(carte.assets / s.planche) as im:
                px = np.asarray(im.convert("RGBA"))[:ch, :cw * s.images, 3] > 0
            for i in range(s.images):
                alpha |= px[:, i * cw:(i + 1) * cw]
            ys, xs = np.nonzero(alpha)
            x0, x1 = xs.min() * aw / cw, (xs.max() + 1) * aw / cw
            y0, y1 = ah - (ys.max() + 1) * ah / ch, ah - ys.min() * ah / ch
        else:
            x0, y0, x1, y1 = 0, 0, aw, ah
        a = res.get((s.nom, s.origine), (np.inf, np.inf, -np.inf, -np.inf))
        res[s.nom, s.origine] = (min(a[0], s.x + x0), min(a[1], s.y + y0), max(a[2], s.x + x1), max(a[3], s.y + y1))
    return [(nom, *(v / carte.t for v in b)) for (nom, _), b in res.items()]


def contenu(cadre, personnes):
    """(masque des personnages dans le cadre, masque de ceux qui en touchent le bord)."""
    x, l, w, h = cadre
    x0, y0, x1, y1 = np.array([p[1:] for p in personnes]).T
    dedans = (x0 >= x) & (x1 <= x + w) & (y0 >= l) & (y1 <= l + h)
    return dedans, (x1 > x) & (x0 < x + w) & (y1 > l) & (y0 < l + h) & ~dedans


def interieur(points, sommets):
    """Points [(x, y)] dans le polygone, par lancer de rayon."""
    x, y = np.asarray(points, float).T
    dedans = np.zeros(len(x), bool)
    for (x0, y0), (x1, y1) in zip(sommets, sommets[1:] + sommets[:1]):
        coupe = (y0 > y) != (y1 > y)
        dedans ^= coupe & (x < (x1 - x0) * (y - y0) / ((y1 - y0) or 1) + x0)
    return dedans


def choisir(carte, sommets, personnes, comptes, types_vus):
    """Cadre centré dans la zone qui montre le plus de types nouveaux, de types, puis de personnages, parmi les `comptes`."""
    w, h = TAILLE
    xs, ys = zip(*sommets)
    milieu = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
    centres = [(x + w / 2, l + h / 2) for x in range(carte.colonnes - w + 1) for l in range(carte.lignes - h + 1)]
    noms, meilleur = np.array([p[0] for p in personnes]), None
    for (cx, cy), ok in zip(centres, interieur(centres, sommets)):
        if not ok:
            continue
        cadre = int(cx - w / 2), int(cy - h / 2), w, h
        dedans, au_bord = contenu(cadre, personnes)
        vus = noms[dedans & comptes]
        note = -int(au_bord.sum()), len(set(vus) - types_vus), len(set(vus)), len(vus), -abs(cx - milieu[0]) - abs(cy - milieu[1])
        if meilleur is None or note > meilleur[0]:
            meilleur = note, cadre
    return meilleur[1]


def zones(carte):
    """[(nom, cadre, noms des personnages, noms de ceux au bord)], dans l'ordre de la carte."""
    personnes, res, rangs = boites(carte), [], {}
    noms = np.array([p[0] for p in personnes])
    centres = [((x0 + x1) / 2, (y0 + y1) / 2) for _, x0, y0, x1, y1 in personnes]
    deja = contenu(PORT, personnes)[0]
    for o in carte.objets["zone"]:
        nom = sans_accents(o.get("name")).lower().replace(" ", "-")
        rangs[nom] = rangs.get(nom, 0) + 1
        if rangs[nom] > 1:
            nom += f"-{rangs[nom]}"
        sommets = [(x / carte.t, carte.lignes - y / carte.t) for x, y in polygone(o)]
        cadre = PORT if nom == "port" else choisir(carte, sommets, personnes, interieur(centres, sommets) & ~deja, set(noms[deja]))
        dedans, au_bord = contenu(cadre, personnes)
        deja |= dedans
        res.append((nom, cadre, list(noms[dedans]), list(noms[au_bord])))
    return res


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--liste", action="store_true", help="sans écrire les références")
    o = p.parse_args(argv)
    carte = Carte()
    for nom, cadre, dedans, au_bord in zones(carte):
        noms = sorted(set(dedans))
        print(f"{nom} : {', '.join(f'{dedans.count(n)} {n}' for n in noms) or 'aucun personnage'}"
              + (f" ; AU BORD : {', '.join(au_bord)}" if au_bord else ""))
        print(f"  python comparer.py {nom}.png --rect {' '.join(map(str, cadre))} "
              f"--sans {PORTEES} --sans {PEINTES} --portage")
        if not o.liste:
            DOSSIER.mkdir(parents=True, exist_ok=True)
            Image.fromarray(carte.composer(cadre, sans=SANS, portage=True).image).save(DOSSIER / f"{nom}.png")
    if not o.liste:
        print(f"références : {DOSSIER}")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

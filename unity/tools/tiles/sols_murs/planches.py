"""Planches annotées des tuiles posées : python planches.py <dossier de sortie> [tileset...]

Une planche garde la disposition du tileset, sans les lignes ni colonnes inutilisées.
"""
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

from carte import Carte, T

ZOOM = 2
ETIQUETTE = 16
MAX_LIGNES = 9
MAX_COLONNES = 14


def planche(ts, idents, poses, sortie):
    lignes = sorted({i // ts.colonnes for i in idents})
    case = T * ZOOM + 4
    police = ImageFont.load_default(13)
    fichiers = []
    for bl in range(0, len(lignes), MAX_LIGNES):
        colonnes = sorted({i % ts.colonnes for i in idents if i // ts.colonnes in lignes[bl:bl + MAX_LIGNES]})
        for bc in range(0, len(colonnes), MAX_COLONNES):
            ls, cs = lignes[bl:bl + MAX_LIGNES], colonnes[bc:bc + MAX_COLONNES]
            img = Image.new("RGB", (len(cs) * case, len(ls) * (case + ETIQUETTE)), (255, 0, 255))
            d = ImageDraw.Draw(img)
            vide = True
            for y, l in enumerate(ls):
                for x, c in enumerate(cs):
                    ident = l * ts.colonnes + c
                    if ident not in idents:
                        continue
                    vide = False
                    px, py = x * case, y * (case + ETIQUETTE)
                    t = ts.tuile(ident).resize((T * ZOOM,) * 2, Image.Resampling.NEAREST)
                    d.rectangle((px, py, px + case - 4, py + ETIQUETTE - 1), fill="black")
                    d.text((px + 2, py), f"{ident} x{len(poses[ident])}", fill="white", font=police)
                    img.paste(t, (px, py + ETIQUETTE), t)
            if not vide:
                f = sortie / f"{ts.nom}_{bl // MAX_LIGNES}_{bc // MAX_COLONNES}.png"
                img.save(f)
                fichiers.append(f.name)
    return fichiers


if __name__ == "__main__":
    dossier = pathlib.Path(sys.argv[1])
    dossier.mkdir(parents=True, exist_ok=True)
    carte = Carte()
    poses = carte.poses()
    for ts in carte.tilesets:
        if ts.nom in poses and (len(sys.argv) < 3 or ts.nom in sys.argv[2:]):
            print(*planche(ts, set(poses[ts.nom]), poses[ts.nom], dossier))

"""Extrait de carte : python extrait.py <sortie.png> <col> <ligne> <largeur> <hauteur> [--calques a,b] [--ids a,b] [--zoom n]

Ligne 0 en haut. --ids écrit l'id des tuiles des calques cités (le dernier non vide l'emporte).
"""
import argparse

from PIL import Image, ImageDraw, ImageFont

from carte import CALQUES, Carte, MASQUE, T


def rendre(carte, col, lig, larg, haut, calques=CALQUES, ids=(), zoom=1.0):
    img = Image.new("RGBA", (larg * T, haut * T), (255, 0, 255, 255))
    for nom in calques:
        for y in range(haut):
            for x in range(larg):
                gid = carte.calques[nom][(lig + y) * carte.largeur + col + x]
                if gid & MASQUE:
                    img.alpha_composite(carte.image_tuile(gid), (x * T, y * T))
    n = max(2, int(T * zoom))
    img = img.convert("RGB").resize((larg * n, haut * n), Image.Resampling.NEAREST if zoom >= 1 else Image.Resampling.BOX)
    d = ImageDraw.Draw(img)
    police = ImageFont.load_default(12)
    for y in range(haut):
        for x in range(larg):
            for nom in reversed(ids):
                gid = carte.calques[nom][(lig + y) * carte.largeur + col + x]
                if gid & MASQUE:
                    ts, ident = carte.resoudre(gid)
                    d.rectangle((x * n, y * n, x * n + n - 1, y * n + n - 1), outline=(255, 255, 0))
                    d.text((x * n + 2, y * n + 1), f"{ts.nom[:2] + ts.nom[-1]}\n{ident}", fill="white", font=police,
                           stroke_width=2, stroke_fill="black", spacing=0)
                    break
    return img


if __name__ == "__main__":
    p = argparse.ArgumentParser()
    p.add_argument("sortie")
    p.add_argument("zone", nargs=4, type=int)
    p.add_argument("--calques", default=",".join(CALQUES))
    p.add_argument("--ids", default="")
    p.add_argument("--zoom", type=float, default=1.0)
    a = p.parse_args()
    rendre(Carte(), *a.zone, a.calques.split(","), a.ids.split(",") if a.ids else (), a.zoom).save(a.sortie)

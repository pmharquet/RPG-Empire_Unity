"""Aperçu réduit de la carte entière et planche annotée par zone, dans sortie/.

Grille tous les 10 tuiles, étiquetée en colonnes et en lignes depuis le bas.
  python planches.py                      toutes les planches
  python planches.py --rect 164 48 24 26  une planche libre
Points rouges : monstres ; points jaunes : PNJ.
"""
import argparse
import sys
import unicodedata

from PIL import Image, ImageDraw, ImageFont

from carte import SORTIE, Carte, nom_rect
from personnages import PNJ

MARGE = 26


def reduire(carte, rect, echelle, sans=()):
    """Compose par blocs de 20 tuiles pour borner la mémoire."""
    x, l, w, h = rect
    image = Image.new("RGB", (w * echelle, h * echelle))
    for bx in range(0, w, 20):
        for by in range(0, h, 20):
            bw, bh = min(20, w - bx), min(20, h - by)
            bloc = Image.fromarray(carte.composer((x + bx, l + h - by - bh, bw, bh), sans=sans).image)
            image.paste(bloc.resize((bw * echelle, bh * echelle), Image.BOX), (bx * echelle, by * echelle))
    return image


def planche(carte, rect, echelle, pas=10, zones=False, sans=()):
    x, l, w, h = rect
    image = Image.new("RGB", (w * echelle + MARGE, h * echelle + MARGE), "black")
    image.paste(reduire(carte, rect, echelle, sans), (MARGE, 0))
    d, police = ImageDraw.Draw(image, "RGBA"), ImageFont.load_default(11)

    def ecran(px, py):  # pixels de carte, y vers le bas
        return MARGE + (px / carte.t - x) * echelle, (py / carte.t - (carte.lignes - l - h)) * echelle

    for c in range(-(-x // pas) * pas, x + w, pas):
        sx = MARGE + (c - x) * echelle
        d.line([(sx, 0), (sx, h * echelle)], fill=(255, 255, 255, 90))
        d.text((sx + 2, h * echelle + 6), str(c), fill="white", font=police)
    for ligne in range(-(-l // pas) * pas, l + h, pas):
        sy = (l + h - ligne) * echelle
        d.line([(MARGE, sy), (image.width, sy)], fill=(255, 255, 255, 90))
        d.text((2, sy - 13), str(ligne), fill="white", font=police)
    if zones:
        for o in carte.objets["zone"]:
            pts = [ecran(*p) for p in polygone(o)]
            d.line(pts + pts[:1], fill=(255, 0, 255, 255), width=2)
            # La police intégrée n'a pas toutes les accentuées.
            d.text((sum(p[0] for p in pts) / len(pts), sum(p[1] for p in pts) / len(pts)), sans_accents(o.get("name")),
                   fill="white", font=ImageFont.load_default(16), stroke_width=2, stroke_fill="black")
    rayon = max(2, echelle // 6)
    haut_carte = carte.lignes * carte.t
    marques = [(o.get("name"), float(o.get("x")) + 24, float(o.get("y")) - 24, (255, 0, 0, 255))
               for o in carte.objets["mob"]]
    marques += [(n, px + 48, haut_carte - py - 48, (255, 255, 0, 255)) for n, (px, py, _) in PNJ.items()]
    for nom, px, py, teinte in marques:
        sx, sy = ecran(px, py)
        if MARGE <= sx < image.width and 0 <= sy < h * echelle:
            d.ellipse([sx - rayon, sy - rayon, sx + rayon, sy + rayon], fill=teinte, outline="black")
            if echelle >= 14:
                d.text((sx + rayon + 1, sy - 6), nom, fill=teinte, font=police, stroke_width=1, stroke_fill="black")
    return image


def sans_accents(texte):
    return unicodedata.normalize("NFD", texte).encode("ascii", "ignore").decode()


def polygone(objet):
    ox, oy = float(objet.get("x")), float(objet.get("y"))
    for p in objet.find("polygon").get("points").split():
        px, py = map(float, p.split(","))
        yield ox + px, oy + py


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--rect", nargs=4, type=int, metavar=("X", "L", "W", "H"))
    p.add_argument("--sans", action="append", default=[])
    p.add_argument("--echelle", type=int, help="pixels par tuile")
    o = p.parse_args(argv)
    carte = Carte()
    SORTIE.mkdir(exist_ok=True)

    def ecrire(nom, *args, **kw):
        planche(carte, *args, sans=o.sans, **kw).save(SORTIE / f"{nom}.png")
        print(SORTIE / f"{nom}.png")

    if o.rect:
        ecrire(f"planche_{nom_rect(o.rect)}", o.rect, o.echelle or 32, pas=5)
        return 0
    ecrire("carte_entiere", (0, 0, carte.colonnes, carte.lignes), o.echelle or 8, zones=True)
    for i, objet in enumerate(carte.objets["zone"], 1):
        xs, ys = zip(*polygone(objet))
        x0, x1 = int(max(0, min(xs)) // carte.t), int(-(-min(max(xs), carte.colonnes * carte.t) // carte.t))
        y0, y1 = int(max(0, min(ys)) // carte.t), int(-(-min(max(ys), carte.lignes * carte.t) // carte.t))
        rect = (x0, carte.lignes - y1, x1 - x0, y1 - y0)
        nom = sans_accents(objet.get("name")).lower().replace(" ", "-")
        ecrire(f"zone_{i:02}_{nom}", rect, o.echelle or max(8, min(24, 1500 // max(rect[2:]))))
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

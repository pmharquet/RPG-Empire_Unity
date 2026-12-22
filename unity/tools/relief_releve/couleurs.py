"""Images de contrôle en fausses couleurs, une par zone : python couleurs.py <dossier de sortie> [zone...]"""
import json
import pathlib
import sys

from PIL import Image, ImageDraw, ImageFont

from releve import SORTIE
from terrain import Terrain
from extrait import rendre

# Colonnes et lignes Tiled : x, y, largeur, hauteur, zoom.
ZONES = {
    "port": (155, 118, 45, 40, .6), "ville-nord": (0, 124, 62, 42, .5), "ville-sud": (0, 160, 62, 40, .5),
    "montagne-nord": (0, 0, 92, 56, .34), "montagne-sud": (0, 50, 92, 80, .34),
    "foret-sanglante": (148, 40, 52, 95, .33), "foret-interdite": (76, 0, 124, 70, .25),
    "village-plaine": (28, 84, 132, 72, .24), "champs-ile": (28, 140, 172, 60, .19),
}
COULEURS = {"-": (20, 40, 160), "0": (70, 160, 90), "1": (0, 200, 200), "2": (160, 210, 60), "3": (240, 230, 40),
            "4": (250, 170, 30), "5": (240, 100, 30), "6": (220, 40, 60), "7": (200, 40, 150), "8": (150, 60, 200),
            "9": (230, 190, 255), "|": (40, 25, 15), "/": (255, 255, 255), "#": (110, 110, 110)}


def image(t, r, c, x0, y0, larg, haut, zoom):
    k = max(4, int(48 * zoom))
    fond = rendre(t.carte, x0, y0, larg, haut, zoom=zoom)
    calque = fond.copy()
    d = ImageDraw.Draw(calque)
    for y in range(haut):
        for x in range(larg):
            s = r["niveaux"][t.H - 1 - y0 - y][x0 + x]
            d.rectangle((x * k, y * k, x * k + k - 1, y * k + k - 1), fill=COULEURS[s])
    img = Image.blend(fond, calque, .55)
    d = ImageDraw.Draw(img)
    police = ImageFont.load_default(11)

    def cadre(e, haut_l, bas_l, couleur):
        a, b = (e["x0"] - x0) * k, (e["x1"] + 1 - x0) * k
        d.rectangle((a, (t.H - 1 - haut_l - y0) * k, b, (t.H - bas_l - y0) * k), outline=couleur, width=2)

    for b in c["batiments"]:
        h = (b["hauteurFacade"] or 1) + b.get("hauteurPignon", 0)
        cadre(b, b["pied"] + h - 1, b["pied"], "yellow")
        if "toitL1" in b:
            cadre(b, b["toitL1"], b["pied"] + (b["hauteurFacade"] or 1), "orange")
    for b in c["tours"]:
        cadre(b, b["pied"] + b["hauteurFut"] - 1, b["pied"], "cyan")
    for b in c["remparts"]:
        cadre(b, b["l1"], b["l0"], "magenta")
    for b in r["ponts"]:
        cadre(b, b["l1"], b["l0"], "white")
    for f in r["flancs"]:
        x, y = (f["x0"] - x0) * k, (t.H - 1 - f["l1"] - y0) * k
        x1, y1 = (f["x1"] + 1 - x0) * k, (t.H - f["l0"] - y0) * k
        ligne = {"est": (x1, y, x1, y1), "ouest": (x, y, x, y1), "nord": (x, y, x1, y), "sud": (x, y1, x1, y1)}
        d.line(ligne[f["cote"]], fill="black" if f["lisere"] else "red", width=2)
    for p in r["paliers"]:
        if p["id"] != "plaine-basse":
            pos = ((p["x0"] + p["x1"]) / 2 - x0) * k, (t.H - 1 - (p["l0"] + p["l1"]) / 2 - y0) * k
            d.text(pos, str(p["niveau"]), fill="white", font=police, stroke_width=2, stroke_fill="black")
    return img


if __name__ == "__main__":
    sortie = pathlib.Path(sys.argv[1])
    sortie.mkdir(parents=True, exist_ok=True)
    terrain = Terrain()
    relief, construit = (json.loads((SORTIE / f).read_text(encoding="utf-8"))
                         for f in ("relief.json", "constructions.json"))
    for nom in sys.argv[2:] or ZONES:
        image(terrain, relief, construit, *ZONES[nom]).save(sortie / f"{nom}.png")

"""Planches annotées des ids posés et rendus de zones de la carte.

  python planches.py planche <tileset> <sortie.png> [ligne_min ligne_max]
  python planches.py zone <x> <y> <l> <h> <sortie.png> [calque,calque...] [echelle]
  python planches.py ou <tileset> <id> [id...]
Les coordonnées de zone sont en tuiles, y vers le bas (ligne du TMX).
"""
import sys
from collections import Counter, defaultdict

from PIL import Image, ImageDraw

from carte import CALQUES, Carte

_images = {}


def tuile(ts, i):
    if ts.nom not in _images:
        _images[ts.nom] = Image.open(ts.image).convert("RGBA")
    x, y = (i % ts.colonnes) * ts.tw, (i // ts.colonnes) * ts.th
    return _images[ts.nom].crop((x, y, x + ts.tw, y + ts.th))


def orienter(im, gid):
    if gid & 0x20000000:
        im = im.transpose(Image.Transpose.TRANSPOSE)
    if gid & 0x80000000:
        im = im.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
    if gid & 0x40000000:
        im = im.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    return im


def planche(carte, nom, sortie, r0=0, r1=None):
    ts = next(t for t in carte.tilesets if t.nom == nom)
    n = Counter()
    for c in CALQUES:
        for g in carte.calques[c]:
            r = carte.resoudre(g)
            if r and r[0] is ts:
                n[r[1]] += 1
    lignes = [r for r in range(r0, r1 or -(-ts.nombre // ts.colonnes))
              if any(i // ts.colonnes == r for i in n)]
    cols = sorted({i % ts.colonnes for i in n if i // ts.colonnes in lignes})
    cols = list(range(cols[0], cols[-1] + 1))
    t, h = 72, 88
    im = Image.new("RGBA", (len(cols) * t, len(lignes) * h), (40, 40, 40, 255))
    d = ImageDraw.Draw(im)
    for a, r in enumerate(lignes):
        for b, c in enumerate(cols):
            i = r * ts.colonnes + c
            if i >= ts.nombre:
                continue
            x, y = b * t, a * h
            fond = (200, 120, 200, 255) if i in n else (70, 70, 70, 255)
            d.rectangle((x, y + 15, x + t - 2, y + h - 2), fill=fond)
            v = tuile(ts, i).resize((t - 2, t - 2), Image.Resampling.NEAREST)
            if i not in n:
                v.putalpha(v.getchannel("A").point(lambda p: p // 4))
            else:
                d.text((x + 2, y + 1), "%d x%d" % (i, n[i]), fill=(255, 255, 0))
            im.alpha_composite(v, (x, y + 15))
    im.convert("RGB").save(sortie)


def zone(carte, x0, y0, l, h, sortie, calques=None, echelle=1.0):
    im = Image.new("RGBA", (l * 48, h * 48), (255, 0, 255, 255))
    for c in calques or carte.ordre:
        for y in range(max(0, y0), min(carte.h, y0 + h)):
            for x in range(max(0, x0), min(carte.l, x0 + l)):
                g = carte.calques[c][y * carte.l + x]
                r = carte.resoudre(g)
                if r:
                    im.alpha_composite(orienter(tuile(*r), g), ((x - x0) * 48, (y - y0) * 48))
    im = im.resize((int(l * 48 * echelle), int(h * 48 * echelle)))
    d = ImageDraw.Draw(im)
    p = 48 * echelle
    pas = 1 if p >= 24 else 5
    for x in range(0, l, pas):
        d.text((x * p + 1, 0), str(x0 + x), fill=(255, 255, 0), stroke_width=1, stroke_fill=(0, 0, 0))
    for y in range(0, h, pas):
        d.text((0, y * p + 10), str(y0 + y), fill=(255, 255, 0), stroke_width=1, stroke_fill=(0, 0, 0))
    im.convert("RGB").save(sortie)


def ou(carte, nom, ids):
    pos = defaultdict(list)
    for c in CALQUES:
        for k, g in enumerate(carte.calques[c]):
            r = carte.resoudre(g)
            if r and r[0].nom == nom and r[1] in ids:
                pos[r[1], c].append((k % carte.l, k // carte.l))
    for k in sorted(pos):
        print(*k, len(pos[k]), pos[k][:12])


if __name__ == "__main__":
    a, m = sys.argv[1:], Carte()
    if a[0] == "planche":
        planche(m, a[1], a[2], *map(int, a[3:5]))
    elif a[0] == "zone":
        zone(m, *map(int, a[1:5]), a[5], a[6].split(",") if len(a) > 6 and a[6] != "-" else None,
             float(a[7]) if len(a) > 7 else 1.0)
    else:
        ou(m, a[1], set(map(int, a[2:])))

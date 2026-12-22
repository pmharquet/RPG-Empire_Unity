"""Croise les sources peintes sur la carte, le masque émissif et les lampes. Code de sortie 1 s'il reste un écart.

Usage : python check_lights.py [--unmasked planche.png]
Dépendances : numpy, Pillow.

Une source peinte est une tache de texels qui émettent, animation comprise. Elle compte dès qu'un quart en est visible
derrière les tuiles de devant, et se mesure alors en entier.
- Chaque source doit avoir sa lampe, centrée sur elle à 4 px près. Des fenêtres voisines partagent la lampe posée au
  milieu de leur groupe. La lave et l'arbre lumineux, trop étendus, demandent une lampe sur eux et à portée de chaque case.
- Chaque lampe doit avoir une source peinte.
- Une animation ne doit pas s'éteindre sur certaines images.
Une source dont le centre est caché brille sans éclairer autour d'elle : elle est listée, sans compter comme un écart.
Une tuile qui brille sans être dans le masque échappe à ce contrôle : `--unmasked` les dessine, à regarder.
La place d'une lampe est celle de sa source, (x, y + height) ; forward et lift l'en éloignent exprès.
"""
import argparse
import json
import xml.etree.ElementTree as ET
from collections import Counter, defaultdict
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from extract_emissive import COLUMNS, OUT as MASKS, animations, ramp
from extract_lights import GID_MASK, OUT as LIGHTS, TILE, TMX, TiledMap, WINDOW_GAP, WINDOW_SPAN

TOLERANCE = 4           # pixels
CELL = 6                # deux taches séparées de moins de 6 px n'en font qu'une
WIDE = "lava", "glowing-tree"
GROUPED = "window",
LIT = 127 / 4            # un texel allumé sur une image d'animation sur quatre
SHOWN = 0.25
NO_ZONE = "hors zone"


class Zones:
    def __init__(self, path):
        self.zones = []
        for group in ET.parse(path).getroot().findall("objectgroup"):
            if group.get("name") == "zone":
                for item in group:
                    x, y = float(item.get("x")), float(item.get("y"))
                    points = [tuple(map(float, p.split(","))) for p in item.find("polygon").get("points").split()]
                    self.zones.append((item.get("name"), np.array(points) / TILE + (x / TILE, y / TILE)))

    @property
    def names(self):
        return list(dict.fromkeys(name for name, _ in self.zones))

    def at(self, x, row):
        """Zone d'un point, ligne comptée depuis le haut. La première qui le contient l'emporte (MAP-10)."""
        for name, points in self.zones:
            after = np.roll(points, -1, axis=0)
            crosses = (points[:, 1] > row) != (after[:, 1] > row)
            a, b = points[crosses], after[crosses]
            if (x < a[:, 0] + (row - a[:, 1]) * (b[:, 0] - a[:, 0]) / (b[:, 1] - a[:, 1])).sum() % 2:
                return name
        return NO_ZONE


class Masks:
    """Masque de chaque tuile posée, moyenne de ses images d'animation."""

    def __init__(self, tiled):
        data = json.loads((MASKS / "emissif.json").read_text(encoding="utf-8"))
        sheet = np.asarray(Image.open(MASKS / "emissif.png"))
        cells = {(t["tileset"], t["id"]): (t["kind"], t["cell"]) for t in data["tiles"]}
        frames = animations(tiled)
        self.tiles, self.dark = {}, []
        for key in {tiled.resolve(gid) for _, _, _, gid in tiled.placed()}:
            ids = frames.get(key, [key[1]])
            found = [cells.get((key[0], i)) for i in ids]
            if not any(found):
                continue
            images = [np.zeros((TILE, TILE)) if f is None else
                      sheet[f[1] // COLUMNS * TILE:, f[1] % COLUMNS * TILE:][:TILE, :TILE].astype(float) for f in found]
            lit = [(image > 127).sum() for image in images]
            if max(lit) > 40 and min(lit) < max(lit) / 4:
                self.dark.append((key, lit))
            self.tiles[key] = next(f[0] for f in found if f), np.mean(images, axis=0)


def flip(gid, image):
    for bit, turn in ((29, np.transpose), (31, np.fliplr), (30, np.flipud)):
        if gid >> bit & 1:
            image = turn(image)
    return image


def painted(tiled, masks):
    """Émission par type : {type: {(colonne, ligne): (image de la case, texels cachés)}}."""
    result = defaultdict(dict)
    for col, row in {(c, r) for _, c, r, gid in tiled.placed() if tiled.resolve(gid) in masks.tiles}:
        hidden = np.zeros((TILE, TILE), dtype=bool)
        for _, gid in reversed(tiled.at(col, row)):
            found = masks.tiles.get(tiled.resolve(gid))
            if found and (col, row) not in result[found[0]]:
                result[found[0]][col, row] = flip(gid, found[1]), hidden.copy()
            hidden |= tiled.opaque(gid)
    return result


def spots(cells):
    """Taches visibles : (centre x, centre y, centre caché) en pixels de la carte, ligne comptée depuis le haut."""
    blocks = defaultdict(list)
    for (col, row), (image, hidden) in cells.items():
        for y, x in zip(*np.nonzero(image > LIT)):
            blocks[(col * TILE + x) // CELL, (row * TILE + y) // CELL].append(
                (col * TILE + x + 0.5, row * TILE + y + 0.5, image[y, x], hidden[y, x]))
    found = []
    while blocks:
        todo, texels = [next(iter(blocks))], []
        while todo:
            x, y = todo.pop()
            if (x, y) in blocks:
                texels += blocks.pop((x, y))
                todo += [(x + i, y + j) for i in (-1, 0, 1) for j in (-1, 0, 1)]
        x, y, weight, hidden = np.array(texels, dtype=float).T
        if 1 - hidden.mean() >= SHOWN:
            cx, cy = np.average(x, weights=weight), np.average(y, weights=weight)
            near = np.maximum(abs(x - cx), abs(y - cy)) <= 8
            found.append((cx, cy, bool(near.any() and hidden[near].mean() > 0.5)))
    return sorted(found)


def groups(found):
    """Suites de fenêtres d'un même étage qui peuvent partager une lampe."""
    for i, first in enumerate(found):
        run = [first]
        yield run
        for spot in found[i + 1:]:
            if abs(spot[1] - first[1]) <= TOLERANCE and spot[0] - run[-1][0] <= WINDOW_GAP * TILE \
                    and spot[0] - first[0] <= WINDOW_SPAN * TILE:
                run = [*run, spot]
                yield run


def compare(tiled, data, sources):
    """(écarts, sources sans lampe car leur centre est caché), chacun : (nature, type, lampe, x, ligne à l'écran, détail,
    ligne au sol), en tuiles depuis le haut."""
    gaps, glowing = [], []

    def add(target, nature, kind, spot, detail=""):
        target.append((nature, kind, "-", spot[0] / TILE, spot[1] / TILE, detail, spot[1] / TILE))

    for kind in sorted({light["kind"] for light in data["lights"]} | set(sources)):
        cells = sources.get(kind, {})
        found = [] if kind in WIDE else spots(cells)
        runs = list(groups(found)) if kind in GROUPED else [[spot] for spot in found]
        served, places = set(), []
        for light in data["lights"]:
            if light["kind"] != kind:
                continue
            x, row = light["x"], tiled.height - light["y"] - light["height"]
            places.append((x, row))

            def gap(nature, detail=""):
                gaps.append((nature, kind, light["id"], x, row, detail, tiled.height - light["y"]))

            if kind in WIDE:
                if (int(x), int(row)) not in cells:
                    gap("lampe hors de sa source")
                continue
            offsets = [(x * TILE - (run[0][0] + run[-1][0]) / 2, row * TILE - np.mean([s[1] for s in run]), run) for run in runs]
            fitting = [run for dx, dy, run in offsets if max(abs(dx), abs(dy)) <= TOLERANCE]
            if fitting:
                served.update(spot for run in fitting for spot in run)
                continue
            dx, dy, run = min(offsets, key=lambda o: max(abs(o[0]), abs(o[1])), default=(TILE, TILE, []))
            if max(abs(dx), abs(dy)) < TILE / 2:
                served.update(run)
                gap("lampe décalée", f"{dx:+.0f} ; {dy:+.0f} px")
            else:
                gap("lampe sans source")
        for spot in found:
            if spot not in served:
                if spot[2]:
                    add(glowing, "émission seule, centre caché", kind, spot)
                else:
                    add(gaps, "source sans lampe", kind, spot)
        if kind in WIDE:
            for col, row in sorted(cells):
                if all(np.hypot(x - col - 0.5, y - row - 0.5) > data["kinds"][kind]["range"] for x, y in places):
                    add(gaps, "source sans lampe", kind, ((col + 0.5) * TILE, (row + 0.5) * TILE))
    return gaps, glowing


def draw_unmasked(tiled, masks, path):
    """Tuiles posées, hors du masque, qui ont la couleur d'une flamme ou d'un verre allumé."""
    first = {name: gid for gid, name, _, _ in tiled.tilesets}
    found = []
    for key in sorted({tiled.resolve(gid) for _, _, _, gid in tiled.placed()} - set(masks.tiles)):
        pixels = np.asarray(tiled.tile_image(first[key[0]] + key[1]), dtype=np.float32) / 255
        r, g, b = pixels[..., 0], pixels[..., 1], pixels[..., 2]
        flame, glass = ramp(r, 0.7, 0.9) * ramp(r - b, 0.35, 0.55), ramp(np.minimum(r, g), 0.7, 0.85) * ramp(r - b, 0.05, 0.12)
        if ((np.maximum(flame, glass) > 0.5) & (pixels[..., 3] > 0.5)).sum() >= 6:
            found.append(key)
    wide, step = 24, 64
    sheet = Image.new("RGB", (wide * step, -(-len(found) // wide) * step), (60, 60, 75))
    draw = ImageDraw.Draw(sheet)
    for i, key in enumerate(found):
        x, y, tile = i % wide * step, i // wide * step, tiled.tile_image(first[key[0]] + key[1])
        sheet.paste(tile, (x, y), tile)
        draw.text((x, y + TILE), f"{key[0][:4]} {key[1]}", fill="white")
    sheet.save(path)
    print(f"{len(found)} tuiles à regarder -> {path}")


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--unmasked", type=Path, help="planche des tuiles brillantes absentes du masque")
    args = parser.parse_args()
    tiled, zones = TiledMap(TMX), Zones(TMX)
    masks = Masks(tiled)
    data = json.loads(LIGHTS.read_text(encoding="utf-8"))
    sources = painted(tiled, masks)
    gaps, glowing = compare(tiled, data, sources)

    count = Counter(light["kind"] for light in data["lights"])
    print("Sources peintes / lampes : " + ", ".join(
        f"{kind} {f'{len(sources[kind])} cases' if kind in WIDE else len(spots(sources.get(kind, {})))}/{count[kind]}"
        for kind in sorted(set(count) | set(sources))))
    for key, lit in masks.dark:
        print(f"Animation qui s'éteint : {key[0]} {key[1]}, texels allumés par image {lit}")
    by_zone = defaultdict(list)
    for gap in gaps + glowing:
        by_zone[zones.at(gap[3], gap[6])].append(gap)
    for zone in [*zones.names, NO_ZONE]:
        print(f"{zone} : {sum(gap in gaps for gap in by_zone[zone])} écart(s)")
        for (nature, kind), number in sorted(Counter(gap[:2] for gap in by_zone[zone]).items()):
            print(f"  {nature}, {kind} : {number}")
            for gap in by_zone[zone]:
                if gap[:2] == (nature, kind):
                    print(f"    {gap[2]:12} ({gap[3]:.2f} ; {tiled.height - gap[4]:.2f}) {gap[5]}")
    if args.unmasked:
        draw_unmasked(tiled, masks, args.unmasked)
    raise SystemExit(1 if gaps or masks.dark else 0)


if __name__ == "__main__":
    main()

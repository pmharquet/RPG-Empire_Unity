"""Extrait les sources lumineuses de assets/rpg-map.tmx vers Data/lights.json.

Usage : python extract_lights.py [--preview image.png]
Dépendances : Pillow, numpy.

Repère de sortie, en tuiles : x vers la droite, y = ligne au pied de l'objet (axe vers
le haut, origine en bas à gauche), height = hauteur au-dessus du sol. À l'écran, la
source est en y + height : une erreur sur le pied d'une façade masquée ne déplace donc
la lumière que le long de l'axe de vue.
"""
import argparse
import json
import xml.etree.ElementTree as ET
from collections import Counter
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ROOT = Path(__file__).resolve().parents[3]
TMX = ROOT / "assets" / "rpg-map.tmx"
OUT = ROOT / "unity" / "Assets" / "RpgEmpire" / "Data" / "lights.json"
TILE = 48
GID_MASK = 0x1FFFFFFF

# Réglages par type. La nuit, le shader borne la somme des lampes d'un pixel (RPG_LAMP_LIMIT) : une source peut
# donc être près d'une façade ou d'un objet sans les brûler, et aucune n'a besoin d'un réglage à elle.
# forward et lift éloignent la lumière de l'objet, vers la caméra et vers le haut, en tuiles. Trop loin vers la
# caméra, elle passe devant les objets posés à son pied, qui ne la reçoivent plus que de dos.
# Un lift négatif rapproche la lumière du sol : le halo du lampadaire y est plus fort et plus serré.
KINDS = {
    "lamp":          dict(color="#FFCB73", range=7.0, intensity=2.1, flickerAmplitude=0.05, flickerSpeed=2.0, shadows=True,  activation="night",  forward=0.6, lift=-0.6),
    "lantern":       dict(color="#FFC766", range=5.5, intensity=1.2, flickerAmplitude=0.08, flickerSpeed=2.5, shadows=False, activation="night",  forward=1.4, lift=0.0),
    "torch":         dict(color="#FF9A45", range=5.5, intensity=1.4, flickerAmplitude=0.25, flickerSpeed=7.0, shadows=False, activation="always", forward=1.3, lift=0.4),
    "brazier":       dict(color="#FF9A3C", range=8.0, intensity=5.0, flickerAmplitude=0.22, flickerSpeed=6.0, shadows=True,  activation="always", forward=1.8, lift=0.0),
    "campfire":      dict(color="#FF8C38", range=6.0, intensity=1.8, flickerAmplitude=0.25, flickerSpeed=6.5, shadows=True,  activation="always", forward=0.2, lift=1.1),
    "forge":         dict(color="#FF7A2E", range=6.0, intensity=1.1, flickerAmplitude=0.18, flickerSpeed=4.0, shadows=True,  activation="always", forward=1.2, lift=0.0),
    "window":        dict(color="#FFE2A8", range=5.0, intensity=0.9, flickerAmplitude=0.0,  flickerSpeed=0.0, shadows=False, activation="night",  forward=0.8, lift=0.3),
    "lava":          dict(color="#FF5A1F", range=6.0, intensity=1.6, flickerAmplitude=0.12, flickerSpeed=0.8, shadows=False, activation="always", forward=0.0, lift=0.4),
    "glowing-tree":  dict(color="#FFC02E", range=13.0, intensity=14.0, flickerAmplitude=0.05, flickerSpeed=0.5, shadows=False, activation="always", forward=2.0, lift=0.0),
}

# (tileset, id de la tuile haute) -> (type, x px, y px de la source, y px du pied), depuis le coin
# haut gauche de la tuile. Pied None : pied de la façade ou du bâtiment, cherché dans la carte.
# Les cheminées n'y sont pas : elles ne montrent que de la fumée, sans braise.
# Lamp 1 est une image de l'animation posée telle quelle : lampadaire allumé, mais figé.
OBJECTS = {
    ("Lamp", 0): ("lamp", 24, 24, 130),
    ("Lamp", 1): ("lamp", 24, 24, 130),
    ("Decoration", 0): ("brazier", 24, 48, 190),     # vasque posée sur un pilier de pierre
    ("Decoration", 30): ("campfire", 24, 58, 82),
    ("Decoration", 54): ("campfire", 24, 58, 82),    # avec chaudron
    ("Decoration", 33): ("torch", 24, 44, None),
    ("Decoration", 105): ("lantern", 24, 46, None),
    ("Decoration", 129): ("lantern", 24, 48, None),
    ("Smith", 19): ("forge", 24, 18, 94),
}
# La lanterne sur potence pend à côté du mur : on cherche le pied dans la colonne de droite.
WALL_COLUMN_OFFSET = {("Decoration", 129): 1}

# Fenêtres allumées : tuile d'ancrage -> centre (x px, y px). Les moitiés jumelles sont omises.
WINDOWS = {
    ("Fantasy_Outside_B", 18): (24, 4),      # carreaux ; seule la moitié basse est toujours posée
    ("Fantasy_Outside_B", 20): (24, 0),
    ("Fantasy_Outside_B", 34): (48, 46),
    ("Fantasy_Outside_B", 54): (48, 0),      # volets clos, lumière filtrante
    ("Fantasy_Outside_B", 81): (24, 5),
    ("Fantasy_Outside_B", 85): (24, 0),
    ("Fantasy_Outside_B", 96): (24, 30),
    ("Fantasy_Outside_B", 103): (24, 42),
    ("Fantasy_Roofs", 164): (48, 24),        # fenêtre de pignon
    ("Roof_Windows", 50): (48, 6),
    ("Roof_Windows", 54): (48, 0),
    ("Roof_Windows", 194): (48, 6),
}

FIELDS = "id", "kind", "x", "y", "height"

WINDOW_GAP = 2.1     # écart maximal entre fenêtres voisines d'un même groupe
WINDOW_SPAN = 3.1    # largeur maximale d'un groupe
LAVA_BLOCK = 5       # une lumière par bloc de 5 x 5 tuiles
LAVA_MIN_TILES = 5

LAVA_IDS = range(1440, 1584)
TREE_WALLS = set(range(572, 575)) | set(range(591, 598)) | set(range(614, 621))
GABLE_WALLS = set(range(144, 152)) | set(range(160, 168)) | set(range(176, 184))
CANOPY_IDS = {17, 18, 19, 20}


class TiledMap:
    def __init__(self, path):
        root = ET.parse(path).getroot()
        self.width, self.height = int(root.get("width")), int(root.get("height"))
        self.tilesets = []
        self.sources = {}     # nom du tileset -> fichier .tsx
        for node in root.findall("tileset"):
            source = path.parent / node.get("source")
            tileset = ET.parse(source).getroot()
            image = source.parent / tileset.find("image").get("source")
            self.sources[tileset.get("name")] = source
            self.tilesets.append((int(node.get("firstgid")), tileset.get("name"), int(tileset.get("columns")), image))
        self.tilesets.sort()
        self.layers = [(layer.get("name"), [int(v) for v in layer.find("data").text.split(",")])
                       for layer in root.findall("layer")]
        self._images, self._tiles = {}, {}
        self._opaque = {}

    def resolve(self, gid):
        gid &= GID_MASK
        first, name, _, _ = next(t for t in reversed(self.tilesets) if t[0] <= gid)
        return name, gid - first

    def at(self, col, row):
        """Tuiles d'une case, du fond vers l'avant : (indice de calque, gid)."""
        if not (0 <= col < self.width and 0 <= row < self.height):
            return []
        cell = row * self.width + col
        return [(i, data[cell]) for i, (_, data) in enumerate(self.layers) if data[cell]]

    def placed(self):
        for index, (_, data) in enumerate(self.layers):
            for cell, gid in enumerate(data):
                if gid:
                    yield index, cell % self.width, cell // self.width, gid

    def tile_image(self, gid):
        if gid not in self._tiles:
            name, tile_id = self.resolve(gid)
            _, _, columns, path = next(t for t in self.tilesets if t[1] == name)
            if name not in self._images:
                self._images[name] = Image.open(path).convert("RGBA")
            x, y = tile_id % columns * TILE, tile_id // columns * TILE
            tile = self._images[name].crop((x, y, x + TILE, y + TILE))
            for bit, flip in ((29, Image.Transpose.TRANSPOSE), (31, Image.Transpose.FLIP_LEFT_RIGHT),
                              (30, Image.Transpose.FLIP_TOP_BOTTOM)):
                if gid >> bit & 1:
                    tile = tile.transpose(flip)
            self._tiles[gid] = tile
        return self._tiles[gid]

    def covered(self, layer, col, row, px, py):
        """Vrai si la source est cachée par une tuile opaque d'un calque supérieur."""
        col, px = col + px // TILE, px % TILE
        row, py = row + py // TILE, py % TILE
        hidden = total = 0
        for x in range(max(0, px - 5), min(TILE, px + 6)):
            for y in range(max(0, py - 5), min(TILE, py + 6)):
                total += 1
                hidden += any(self.tile_image(gid).getpixel((x, y))[3] > 200
                              for index, gid in self.at(col, row) if index > layer)
        return hidden > total * 0.75

    def opaque(self, gid):
        """Texels pleins de la tuile."""
        if gid not in self._opaque:
            self._opaque[gid] = np.asarray(self.tile_image(gid))[..., 3] > 127
        return self._opaque[gid]

    def building(self, index, gid):
        """'wall', 'roof' ou None pour une seule tuile."""
        name, tile_id = self.resolve(gid)
        if self.layers[index][0].startswith("sol"):
            return None
        if name == "A3_Walls_And_Floors":
            return "roof" if tile_id < 384 else "wall"
        if name == "Fantasy_Roofs":
            return "wall" if tile_id in GABLE_WALLS else "roof" if tile_id % 16 >= 8 else None
        if name == "Fantasy_Outside_A3" or (name == "Big_Decoration" and tile_id < 72):
            return "roof"
        if name in ("Fantasy_Outside_A4", "Diagonal_Walls_Top") or (name == "A4_Walls" and tile_id not in TREE_WALLS):
            return "wall"
        return None

    def surface(self, col, row, solid=False):
        """'wall', 'roof' ou None, d'après la tuile de bâtiment la plus en avant.

        solid : ignore les tuiles découpées, comme un bord de toit qui dépasse au-dessus du sol.
        """
        found = None
        for index, gid in self.at(col, row):
            kind = self.building(index, gid)
            if kind and not (solid and not self.opaque(gid).all()):
                found = kind
        return found

    def facade_base(self, col, row, on_roof):
        """Ligne Tiled du pied de la façade sous (col, row), et si elle a dû être estimée."""
        if on_roof:
            while self.surface(col, row) == "roof":
                row += 1
        # Du plus proche au plus loin : un mur mitoyen ou le toit d'une maison de devant
        # peut masquer le pied dans la colonne de la fenêtre.
        ends = []
        for step in (1, -1):
            c = col if step == 1 else col - 1
            while abs(c - col) <= 6 and (self.surface(c, row) == "wall" or c == col):
                r = row
                while self.surface(c, r) == "wall":
                    r += 1
                if r > row:
                    ends.append((abs(c - col), r, self.surface(c, r) is None))
                c += step
        ends.sort()
        visible_end = ends[0][1] if ends else row + 1
        for _, end, on_ground in ends:
            if on_ground and end >= visible_end:
                return end, False
        return visible_end + 1, True     # rez-de-chaussée masqué par le toit de devant


def make(kind, x, source_row, foot_row, height_map):
    return dict(kind=kind, x=round(x, 2), y=round(height_map - foot_row, 2),
                height=round(max(0.3, foot_row - source_row), 2))


def group_windows(windows):
    """Fusionne les fenêtres voisines d'un même étage : une lumière au centre du groupe."""
    groups = []
    for window in sorted(windows, key=lambda w: (w["x"], w["y"], w["height"])):
        for group in groups:
            if group[0]["y"] == window["y"] and abs(group[0]["height"] - window["height"]) < 0.6 \
                    and window["x"] - group[-1]["x"] <= WINDOW_GAP and window["x"] - group[0]["x"] <= WINDOW_SPAN:
                group.append(window)
                break
        else:
            groups.append([window])
    return [dict(kind="window", x=round((g[0]["x"] + g[-1]["x"]) / 2, 2), y=g[0]["y"],
                 height=round(sum(w["height"] for w in g) / len(g), 2)) for g in groups]


def extract(tiled):
    lights, windows, lava, canopy = [], [], {}, []
    hidden, estimated, raw = Counter(), Counter(), Counter()
    for layer, col, row, gid in tiled.placed():
        key = tiled.resolve(gid)
        if key[0] == "A1_Liquids_And_Misc" and key[1] in LAVA_IDS:
            lava.setdefault((col // LAVA_BLOCK, row // LAVA_BLOCK), set()).add((col, row))
            continue
        if key[0] == "Glowing_Tree":
            canopy.append((col, row))
            continue
        if key in OBJECTS:
            kind, px, py, foot = OBJECTS[key]
        elif key in WINDOWS:
            kind, (px, py), foot = "window", WINDOWS[key], None
        else:
            continue
        raw[kind] += 1
        if tiled.covered(layer, col, row, px, py):
            hidden[kind] += 1
            continue
        if foot is None:
            base, guessed = tiled.facade_base(col + WALL_COLUMN_OFFSET.get(key, 0), row,
                                               key[0] == "Roof_Windows")
            estimated[kind] += guessed
        else:
            base = row + foot / TILE
        light = make(kind, col + px / TILE, row + py / TILE, base, tiled.height)
        (windows if kind == "window" else lights).append(light)

    lights += group_windows(windows)
    for cells in lava.values():
        if len(cells) >= LAVA_MIN_TILES:
            x = sum(c for c, _ in cells) / len(cells) + 0.5
            row = sum(r for _, r in cells) / len(cells) + 0.5
            lights.append(dict(kind="lava", x=round(x, 2), y=round(tiled.height - row, 2), height=0.6))
    if canopy:
        # Le tronc touche le sol une tuile au-dessus du bas de l'ombre portée, au centre de celle-ci.
        bottom = max(r for _, r in canopy)
        shade = [c for c, r in canopy if r == bottom]
        x, foot = (min(shade) + max(shade) + 1) / 2, bottom
        lights.append(make("glowing-tree", x, min(r for _, r in canopy) + 5, foot, tiled.height))

    lights.sort(key=lambda l: (list(KINDS).index(l["kind"]), l["x"], l["y"], l["height"]))
    counters = Counter()
    for light in lights:
        counters[light["kind"]] += 1
        light["id"] = f"{light['kind']}-{counters[light['kind']]:03d}"
    return lights, raw, hidden, estimated


def preview(tiled, lights, path):
    canvas = Image.new("RGBA", (tiled.width * TILE, tiled.height * TILE))
    for _, col, row, gid in tiled.placed():
        canvas.alpha_composite(tiled.tile_image(gid), (col * TILE, row * TILE))
    draw = ImageDraw.Draw(canvas)
    for light in lights:
        x, foot = light["x"] * TILE, (tiled.height - light["y"]) * TILE
        top, color = foot - light["height"] * TILE, KINDS[light["kind"]]["color"]
        draw.line((x, foot, x, top), fill="#FF00FF", width=3)
        draw.line((x - 12, foot, x + 12, foot), fill="#00FFFF", width=4)
        draw.ellipse((x - 9, top - 9, x + 9, top + 9), fill=color, outline="#FF00FF", width=3)
    canvas.convert("RGB").save(path)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--preview", type=Path, help="image de contrôle : carte et lumières superposées")
    args = parser.parse_args()
    tiled = TiledMap(TMX)
    lights, raw, hidden, estimated = extract(tiled)

    lines = ",\n".join("    " + json.dumps({k: l[k] for k in FIELDS}) for l in lights)
    kinds = ",\n".join(f"    {json.dumps(name)}: {json.dumps(value)}" for name, value in KINDS.items())
    OUT.write_text(f'{{\n  "version": 1,\n  "kinds": {{\n{kinds}\n  }},\n  "lights": [\n{lines}\n  ]\n}}\n',
                   encoding="utf-8", newline="\n")

    counts = Counter(l["kind"] for l in lights)
    print(f"{len(lights)} lumières -> {OUT}")
    for kind in KINDS:
        print(f"  {kind:13} {counts[kind]:3}  (posées {raw[kind]}, masquées {hidden[kind]}, pied estimé {estimated[kind]})")
    if args.preview:
        preview(tiled, lights, args.preview)


if __name__ == "__main__":
    main()

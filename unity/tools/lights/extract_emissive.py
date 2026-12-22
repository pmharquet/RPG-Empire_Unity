"""Extrait le masque émissif des tuiles lumineuses vers Data/tiles/emissif/.

Usage : python extract_emissive.py [--preview image.png]
Dépendances : Pillow, numpy.

Pour chaque source d'extract_lights.py, le masque combine la couleur du texel et sa position dans
l'objet. Quand la couleur ne suffit pas, emissive_overrides.json corrige à la main. Un halo que la carte
coupe au bord d'une case s'éteint vers ce bord : à pleine lumière sur un fond sombre, la coupure se verrait.

Sortie : emissif.png (gris 8 bits, tuiles de 48 px, cases numérotées de gauche à droite puis de haut en
bas) et emissif.json. Les cases sont triées, toujours allumées d'abord : si l'atlas de la carte place ces
tuiles en tête dans le même ordre, le numéro de tuile de l'atlas est aussi la case du masque. Le shader
n'a alors besoin d'aucune donnée par sommet :

    poids  = tuile < alwaysCount ? 1 : tuile < count ? facteur de nuit : 0
    lumière = lerp(min(1, lumière), 1, masque * poids)

Le facteur de nuit est le global _RpgNightFactor, tenu à jour par SunController. Le min(1) final empêche
aussi les feux, allumés en plein jour, de brûler une surface déjà éclairée par le soleil.
"""
import argparse
import json
import xml.etree.ElementTree as ET
from pathlib import Path

import numpy as np
from PIL import Image

from extract_lights import KINDS, LAVA_IDS, ROOT, TILE, TMX, TiledMap

OUT = ROOT / "unity" / "Assets" / "RpgEmpire" / "Data" / "tiles" / "emissif"
OVERRIDES = Path(__file__).with_name("emissive_overrides.json")
COLUMNS = 64     # comme un atlas de 3072 px
CUT_FADE = 200   # fondu d'un halo coupé, en px pour un alpha de 1 : 28 px là où il est coupé à 14 %

# type -> (tileset, première tuile, largeur, hauteur) de chaque objet, en tuiles de la planche source.
OBJECTS = {
    "lamp": [("Lamp", 0, 1, 1), ("Lamp", 1, 1, 1)],
    "lantern": [("Decoration", 105, 1, 2), ("Decoration", 129, 1, 2)],
    "brazier": [("Decoration", 0, 1, 2)],
    "campfire": [("Decoration", 30, 1, 2), ("Decoration", 54, 1, 2)],
    "torch": [("Decoration", 33, 1, 2)],
    "forge": [("Smith", 18, 3, 1)],
    "window": [("Fantasy_Outside_B", 2, 1, 2), ("Fantasy_Outside_B", 4, 1, 2), ("Fantasy_Outside_B", 34, 2, 2),
               ("Fantasy_Outside_B", 38, 2, 2), ("Fantasy_Outside_B", 65, 1, 2), ("Fantasy_Outside_B", 69, 1, 2),
               ("Fantasy_Outside_B", 96, 1, 1), ("Fantasy_Outside_B", 103, 1, 2), ("Fantasy_Roofs", 164, 1, 1),
               ("Fantasy_Roofs", 167, 1, 1), ("Roof_Windows", 26, 2, 2), ("Roof_Windows", 30, 2, 2),
               ("Roof_Windows", 170, 2, 2)],
}


def ramp(value, low, high):
    t = np.clip((value - low) / (high - low), 0, 1)
    return t * t * (3 - 2 * t)


def glow(kind, rgb):
    """Émission d'après la couleur sRGB, de 0 à 1."""
    r, g, b = rgb[..., 0], rgb[..., 1], rgb[..., 2]
    if kind == "window":
        return ramp(np.minimum(r, g), 0.62, 0.85) * ramp(r - b, 0.02, 0.08)
    if kind == "lava":
        return ramp(r, 0.55, 0.90) * ramp(r - b, 0.25, 0.45)
    if kind == "glowing-tree":
        return ramp(r, 0.60, 0.90) * ramp(r - b, 0.35, 0.55)
    flame = ramp(r, 0.62, 0.90) * ramp(r - b, 0.22, 0.42)
    if kind in ("lamp", "lantern"):      # le cœur du verre est presque blanc
        return np.maximum(flame, ramp(np.minimum(r, g), 0.60, 0.80) * ramp(r - b, 0.04, 0.12))
    return flame


def animations(tiled):
    frames = {}
    for name, source in tiled.sources.items():
        for tile in ET.parse(source).getroot().findall("tile"):
            animation = tile.find("animation")
            if animation is not None:
                frames[(name, int(tile.get("id")))] = [int(f.get("tileid")) for f in animation.findall("frame")]
    return frames


def candidates(tiled):
    """(tileset, id) -> type, pour les tuiles posées sur la carte et toutes leurs frames."""
    columns = {name: count for _, name, count, _ in tiled.tilesets}
    wanted = {}
    for kind, objects in OBJECTS.items():
        for name, first, width, height in objects:
            for dy in range(height):
                for dx in range(width):
                    wanted[(name, first + dy * columns[name] + dx)] = kind
    frames, found = animations(tiled), {}
    for key in {tiled.resolve(gid) for _, _, _, gid in tiled.placed()}:
        kind = wanted.get(key)
        if key[0] == "A1_Liquids_And_Misc" and key[1] in LAVA_IDS:
            kind = "lava"
        elif key[0] == "Glowing_Tree":
            kind = "glowing-tree"
        if kind:
            for tile_id in [key[1], *frames.get(key, [])]:
                found[(key[0], tile_id)] = kind
    return found


def load_overrides():
    rules = {}
    for rule in json.loads(OVERRIDES.read_text(encoding="utf-8"))["rules"]:
        for tile_id in rule["ids"]:
            rules.setdefault((rule["tileset"], tile_id), []).append(rule)
    return rules


def apply_overrides(mask, rules):
    for rule in rules:
        x0, y0, x1, y1 = rule["rect"]
        inside = np.zeros_like(mask, dtype=bool)
        inside[y0:y1, x0:x1] = True
        if rule["action"] == "keep-only":
            mask = np.where(inside, mask, 0)
        elif rule["action"] == "clear":
            mask = np.where(inside, 0, mask)
        else:
            raise ValueError(f"action inconnue : {rule['action']}")
    return mask


def cut_halos(tiled, masks, shown):
    """(colonne, ligne, tuile) -> texels où le halo s'arrête net : x, y dans la case, longueur du fondu.

    Le halo est coupé quand la carte ne pose pas, dans la case voisine, la suite du dessin de la planche.
    """
    columns = {name: count for _, name, count, _ in tiled.tilesets}
    placed = {(col, row, tiled.resolve(gid)) for _, col, row, gid in tiled.placed()}
    last, cuts = TILE - 1, {}
    for col, row, key in placed:
        if not shown.get(key):
            continue
        halo = np.max([np.where(masks[k] > 0, halo_alpha(tiled, k), 0) for k in shown[key]], axis=0)
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if (col + dx, row + dy, (key[0], key[1] + dx + dy * columns[key[0]])) in placed:
                continue
            ys, xs = np.nonzero(halo)
            edge = (xs == (last if dx > 0 else 0)) if dx else (ys == (last if dy > 0 else 0))
            xs, ys = xs[edge], ys[edge]
            if len(xs):
                lengths = np.minimum(TILE, CUT_FADE * halo[ys, xs])
                cuts.setdefault((col, row, key), []).append(np.stack([xs, ys, lengths], axis=1))
    return {place: np.concatenate(texels) for place, texels in cuts.items()}


def halo_alpha(tiled, key):
    """Alpha des texels semi-transparents, 0 ailleurs."""
    first = next(first for first, name, _, _ in tiled.tilesets if name == key[0])
    alpha = np.asarray(tiled.tile_image(first + key[1]), dtype=np.float32)[..., 3] / 255
    return np.where(alpha < 1, alpha, 0)


def fade_cut_halos(tiled, masks):
    """Éteint les halos coupés, selon la distance à la coupure, y compris dans les autres tuiles du dessin.

    Le masque vaut pour toutes les poses d'une tuile : une seule pose coupée suffit à l'éteindre.
    """
    columns = {name: count for _, name, count, _ in tiled.tilesets}
    frames = animations(tiled)
    shown = {key: [k for k in {key, *((key[0], i) for i in frames.get(key, []))} if k in masks]
             for key in {tiled.resolve(gid) for _, _, _, gid in tiled.placed()}}
    ys, xs = np.mgrid[0:TILE, 0:TILE]
    faded = dict(masks)
    for (_, _, (name, tile_id)), texels in cut_halos(tiled, masks, shown).items():
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                fade = np.ones((TILE, TILE))
                for x, y, length in texels:
                    fade = np.minimum(fade, ramp(np.hypot(xs + dx * TILE - x, ys + dy * TILE - y), 0, length))
                for key in shown.get((name, tile_id + dx + dy * columns[name]), []):
                    dimmed = np.round(masks[key] * fade).astype(np.uint8)
                    faded[key] = np.where(halo_alpha(tiled, key) > 0, np.minimum(faded[key], dimmed), faded[key])
    return faded


def build(tiled):
    gids = {name: first for first, name, _, _ in tiled.tilesets}
    rules, tiles = load_overrides(), []
    unused = set(rules)
    for key, kind in candidates(tiled).items():
        pixels = np.asarray(tiled.tile_image(gids[key[0]] + key[1]), dtype=np.float32) / 255
        mask = glow(kind, pixels[..., :3]) * (pixels[..., 3] > 0.03)
        unused.discard(key)
        mask = np.round(apply_overrides(mask, rules.get(key, [])) * 255).astype(np.uint8)
        if (mask > 127).sum() >= 4:
            tiles.append((KINDS[kind]["activation"], key, kind, mask))
    if unused:
        raise SystemExit(f"Retouches sans tuile correspondante : {sorted(unused)}")
    faded = fade_cut_halos(tiled, {key: mask for _, key, _, mask in tiles})
    tiles = [(activation, key, kind, faded[key]) for activation, key, kind, _ in tiles]
    # Toujours allumées d'abord : deux bornes suffisent au shader pour connaître le type.
    return sorted(tiles, key=lambda t: (t[0] != "always", t[1]))


def translucent(tiled, key, mask):
    """Vrai si l'alpha d'origine est utile là où la tuile émet : il ne peut alors pas porter le masque."""
    first = next(first for first, name, _, _ in tiled.tilesets if name == key[0])
    alpha = np.asarray(tiled.tile_image(first + key[1]))[..., 3]
    return bool(((mask > 0) & (alpha < 255)).any())


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--preview", type=Path, help="image de contrôle : tuile, masque et tuile de nuit")
    args = parser.parse_args()
    tiled = TiledMap(TMX)
    tiles = build(tiled)

    rows = -(-len(tiles) // COLUMNS)
    sheet = np.zeros((rows * TILE, COLUMNS * TILE), dtype=np.uint8)
    for cell, (_, _, _, mask) in enumerate(tiles):
        x, y = cell % COLUMNS * TILE, cell // COLUMNS * TILE
        sheet[y:y + TILE, x:x + TILE] = mask
    OUT.mkdir(parents=True, exist_ok=True)
    Image.fromarray(sheet).save(OUT / "emissif.png", optimize=True)

    entries = ",\n".join("    " + json.dumps(dict(tileset=key[0], id=key[1], cell=cell, activation=activation, kind=kind))
                         for cell, (activation, key, kind, _) in enumerate(tiles))
    always = sum(t[0] == "always" for t in tiles)
    (OUT / "emissif.json").write_text(
        f'{{\n  "version": 1,\n  "image": "emissif.png",\n  "tileSize": {TILE},\n  "columns": {COLUMNS},\n'
        f'  "count": {len(tiles)},\n  "alwaysCount": {always},\n  "tiles": [\n{entries}\n  ]\n}}\n',
        encoding="utf-8", newline="\n")
    soft = sum(translucent(tiled, key, mask) for _, key, _, mask in tiles)
    print(f"{soft} tuiles emettent sur des texels semi-transparents")
    print(f"{len(tiles)} tuiles, dont {always} toujours allumees ; planche {sheet.shape[1]}x{sheet.shape[0]}, "
          f"{sheet.size / 1024:.0f} Ko en R8")
    if args.preview:
        preview(tiled, tiles, args.preview)


def preview(tiled, tiles, path):
    gids = {name: first for first, name, _, _ in tiled.tilesets}
    per_row, scale = 24, 2
    canvas = Image.new("RGB", (per_row * TILE, -(-len(tiles) // per_row) * TILE * 3), (70, 70, 90))
    for i, (_, key, _, mask) in enumerate(tiles):
        x, y = i % per_row * TILE, i // per_row * TILE * 3
        tile = tiled.tile_image(gids[key[0]] + key[1])
        canvas.paste(tile, (x, y), tile)
        canvas.paste(Image.fromarray(mask), (x, y + TILE))
        rgba = np.asarray(tile, dtype=np.float32) / 255
        light = np.maximum(np.array([0.16, 0.20, 0.34]), mask[..., None] / 255.0)
        night = Image.fromarray((np.power(np.power(rgba[..., :3], 2.2) * light, 1 / 2.2) * 255).astype(np.uint8))
        canvas.paste(night, (x, y + 2 * TILE), tile)
    canvas.resize((canvas.width * scale, canvas.height * scale), Image.Resampling.NEAREST).save(path)


if __name__ == "__main__":
    main()

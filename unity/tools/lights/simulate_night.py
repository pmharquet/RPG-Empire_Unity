"""Rendu logiciel de contrôle : la carte sous l'éclairage du jeu, sans Unity.

Usage : python simulate_night.py --out dossier [--scene ville ...]
Dépendances : Pillow, numpy.

Reprend la formule de RpgLighting.hlsl et l'atténuation d'URP : diffus pur, min(1, ambiante + soleil) + lampes.
La nuit, la somme des lampes est bornée et un objet dressé reçoit une part de celles placées derrière ou au-dessus.
Les ombres portées sont ignorées : la lumière calculée est donc un majorant. Les ombres peintes
(PM_Shadows) sont retirées comme dans le jeu, y compris le voile de la Forêt Interdite. Le relief est approché :
voir relief.py. Un premier contrôle cumule toutes les sources sur la carte entière.
"""
import argparse
import json
import re
from pathlib import Path

import numpy as np
from PIL import Image

from extract_lights import KINDS, OUT as LIGHTS, ROOT, TILE, TMX, TiledMap
from extract_emissive import OUT as EMISSIVE
from relief import NORMALS, received, surfaces

CURVE = ROOT / "unity" / "Assets" / "RpgEmpire" / "Domain" / "Lighting" / "DayNightCurve.cs"
REFERENCE = ROOT / "unity" / "Assets" / "RpgEmpire" / "Runtime" / "World" / "WorldLighting.cs"
SHADER = ROOT / "unity" / "Assets" / "RpgEmpire" / "Runtime" / "Rendering" / "Shaders" / "RpgLighting.hlsl"
ABOVE, BEHIND, LIMIT = (float(re.search(rf"#define RPG_LAMP_{name} ([\d.]+)", SHADER.read_text(encoding="utf-8")).group(1))
                        for name in ("ABOVE", "BEHIND", "LIMIT"))
VIEW = (20, 11.25)     # tuiles visibles en 960 x 540
SCENES = {             # centre de la vue : colonne, ligne Tiled
    "ville": (12, 180), "forge": (27, 158), "cour": (52, 156), "chateau": (172, 140),
    "clairiere": (186, 12), "feu": (106, 78), "lave": (22, 38),
}
SUN = np.array([-0.5, 1.0, -1.0]) / 1.5


def sky_at(hour):
    """(couleur du soleil, intensité, ambiante) d'une clé de DayNightCurve.cs, en linéaire."""
    for line in re.findall(r"new Key\((.*)\),", CURVE.read_text(encoding="utf-8")):
        values = [float(v) for v in re.findall(r"(\d+(?:\.\d+)?)f", line)]
        if values[0] == hour:
            return values[1:4], values[4], values[5:8]
    raise ValueError(f"aucune clé à {hour} h")


def full_day():
    """Plein jour : le rapport d'ombre du socle, soleil + ambiante = 1 sur un sol comme sur un mur."""
    if REFERENCE.exists():
        ratio = float(re.search(r"const float Ambient = ([\d.]+)f", REFERENCE.read_text(encoding="utf-8")).group(1))
    else:
        ratio = 0.48
        print("WorldLighting.cs absent de cette branche : rapport d'ombre de 0,48 suppose")
    return (1, 1, 1), (1 - ratio) * 1.5, (ratio, ratio, ratio)


def to_linear(c):
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def to_srgb(c):
    c = np.clip(c, 0, 1)
    return np.where(c <= 0.0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - 0.055)


def sky_light(normal, sky):
    color, intensity, ambient = (np.array(v) for v in sky)
    return np.minimum(1, ambient + color * intensity * np.clip(normal @ SUN, 0, None)[..., None])


def lamp(light, position, normal, wrap=0):
    """Lumière reçue d'une source et sa couleur linéaire ; wrap : facteur de nuit d'un objet dressé, 0 ailleurs."""
    kind = {**KINDS[light["kind"]], **light}
    source = light["x"], light["height"] + kind["lift"], light["y"] - kind["forward"]
    color = to_linear(np.array([int(kind["color"][i:i + 2], 16) for i in (1, 3, 5)]) / 255)
    amount = received(position, normal, source, kind["range"], wrap, ABOVE, BEHIND)
    return kind["intensity"] * amount, color


def limit(lamps, night):
    """Somme des lampes, réduite la nuit pour que son canal le plus fort ne dépasse pas LIMIT, à teinte égale."""
    return lamps * (1 + (LIMIT / np.maximum(LIMIT, lamps.max(-1, keepdims=True)) - 1) * night)


def check_map(tiled, lights, sky, samples=5):
    """Cumul de toutes les sources, de nuit, sur la carte entière : surfaces bornées, et au-delà de 1."""
    position, normal = surfaces(tiled, 0, 0, tiled.width, tiled.height, samples, edges=True)
    total = np.zeros(position.shape)
    for light in lights:
        reach = int(KINDS[light["kind"]]["range"]) + 1
        col, row = int(light["x"]), int(tiled.height - light["y"] - light["height"])
        area = (slice(max(0, row - reach) * samples, (row + reach + 1) * samples),
                slice(max(0, col - reach) * samples, (col + reach + 1) * samples))
        amount, color = lamp(light, position[area], normal[area])
        total[area] += amount[..., None] * color
    level = (sky_light(normal, sky) + limit(total, 1)).max(-1)
    print(f"carte entiere, nuit : max {level.max():.2f}, {(level > 1).sum()} points sur {level.size} au-dela de 1, "
          f"{(total.max(-1) > LIMIT).sum()} ou les lampes sont bornees")


class Scene:
    def __init__(self, tiled, center, masks, uprights, size=VIEW):
        self.size = size
        self.x0 = int(round(center[0] - size[0] / 2))
        self.y0 = int(round(center[1] - size[1] / 2))
        cols, rows = int(size[0]), int(np.ceil(size[1]))
        shape = (rows * TILE, cols * TILE)
        self.albedo = np.zeros(shape + (3,))
        self.emissive = np.zeros(shape)
        self.night_only = np.zeros(shape, dtype=bool)
        layer = np.zeros(shape, dtype=int)     # calque du texel le plus en avant
        self.position, self.normal = surfaces(tiled, self.x0, self.y0, cols, rows, TILE)
        px = (np.arange(TILE) + 0.5) / TILE
        for r in range(rows):
            for c in range(cols):
                col, row = self.x0 + c, self.y0 + r
                area = (slice(r * TILE, (r + 1) * TILE), slice(c * TILE, (c + 1) * TILE))
                line = (tiled.height - row - px)[:, None]      # y_écran = hauteur + profondeur
                for index, gid in tiled.at(col, row):
                    if tiled.resolve(gid)[0] == "PM_Shadows":
                        continue
                    tile = np.asarray(tiled.tile_image(gid), dtype=np.float64) / 255
                    alpha = tile[..., 3:]
                    self.albedo[area] = self.albedo[area] * (1 - alpha) + to_linear(tile[..., :3]) * alpha
                    mask, night = masks.get(tiled.resolve(gid), (None, False))
                    glow = 0 if mask is None else mask
                    self.emissive[area] = self.emissive[area] * (1 - alpha[..., 0]) + glow * alpha[..., 0]
                    if mask is not None:
                        self.night_only[area] = np.where(alpha[..., 0] > 0.1, night, self.night_only[area])
                    layer[area] = np.where(alpha[..., 0] > 0.5, index, layer[area])
                    base = uprights.get((col, row))
                    # Un toit ou un mur dans la même case appartient au bâtiment, pas à l'objet.
                    owned = tiled.resolve(gid)[0] in ("Lamp", "Decoration") or tiled.surface(col, row) is None
                    if base is not None and owned and not tiled.layers[index][0].startswith("sol"):
                        solid = alpha[..., 0] > 0.5
                        tall = np.maximum(np.broadcast_to(line - base, solid.shape), 0)
                        point = np.stack([np.broadcast_to(col + px[None, :], solid.shape), tall,
                                          np.broadcast_to(line, solid.shape) - tall], axis=-1)
                        self.position[area] = np.where(solid[..., None], point, self.position[area])
                        self.normal[area] = np.where(solid[..., None], NORMALS["wall"], self.normal[area])

        # Comme RpgIsProp dans RpgTile.hlsl : face verticale d'un calque deco ou toit.
        first = next(index for index, (name, _) in enumerate(tiled.layers) if name.startswith("deco"))
        self.prop = (np.abs(self.normal[..., 1]) < 0.5) & (layer >= first)

    def lamps(self, lights, night):
        """Lumière ajoutée, et part maximale de chaque type prise seule ; night : facteur de nuit, de 0 à 1."""
        total, peaks = np.zeros(self.albedo.shape), {}
        for light in lights:
            weight = night if KINDS[light["kind"]]["activation"] == "night" else 1
            if weight == 0:
                continue
            row = 200 - light["y"] - light["height"]
            if self.x0 - 8 < light["x"] < self.x0 + self.size[0] + 8 and self.y0 - 8 < row < self.y0 + self.size[1] + 8:
                amount, color = lamp(light, self.position, self.normal, self.prop * night)
                total += amount[..., None] * weight * color
                peaks[light["kind"]] = max(peaks.get(light["kind"], 0), float(amount.max()))
        return limit(total, night), peaks

    def shade(self, light, night, clamp):
        glow = np.where(self.night_only & (not night), 0, self.emissive)[..., None]
        light = np.minimum(light, 1) if clamp else light
        return to_srgb(self.albedo * (light + (1 - light) * glow))


def load_masks():
    data = json.loads((EMISSIVE / "emissif.json").read_text(encoding="utf-8"))
    sheet = np.asarray(Image.open(EMISSIVE / data["image"]), dtype=np.float64) / 255
    masks = {}
    for tile in data["tiles"]:
        x, y = tile["cell"] % data["columns"] * TILE, tile["cell"] // data["columns"] * TILE
        masks[(tile["tileset"], tile["id"])] = sheet[y:y + TILE, x:x + TILE], tile["activation"] == "night"
    return masks


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--out", type=Path, required=True)
    parser.add_argument("--scene", nargs="*", choices=SCENES, default=list(SCENES))
    args = parser.parse_args()
    args.out.mkdir(parents=True, exist_ok=True)
    tiled, masks = TiledMap(TMX), load_masks()
    lights = json.loads(LIGHTS.read_text(encoding="utf-8"))["lights"]
    night_sky, day_sky = sky_at(0), full_day()
    check_map(tiled, lights, night_sky)
    uprights = {}
    for light in lights:
        if light["kind"] in ("lamp", "brazier", "campfire"):
            for step in range(int(light["height"]) + 2):
                uprights[(int(light["x"]), int(tiled.height - light["y"] - 0.01) - step)] = light["y"]

    for name in args.scene:
        scene = Scene(tiled, SCENES[name], masks, uprights)
        lamps, peaks = scene.lamps(lights, night=1)
        night = sky_light(scene.normal, night_sky) + lamps
        day_lamps, _ = scene.lamps(lights, night=0)
        day = sky_light(scene.normal, day_sky) + day_lamps
        shots = scene.shade(night, True, False), scene.shade(day, False, True)
        image = (np.concatenate(shots, axis=1) * 255).round().astype(np.uint8)
        Image.fromarray(image).save(args.out / f"{name}.png")
        burnt = np.argwhere(night.max(-1) > 1)
        if len(burnt):
            r, c = burnt.mean(0) / TILE
            print(f"  depassement autour de la colonne {scene.x0 + c:.1f}, ligne {scene.y0 + r:.1f}")
        dark, bright = (np.percentile(shot @ (0.2126, 0.7152, 0.0722), (5, 50)) for shot in shots)
        print(f"{name:10} nuit max {night.max():.2f}, {(night.max(-1) > 1).mean() * 100:.2f} % au-dela de 1 | "
              f"luminance affichee p5/p50 : nuit {dark[0]:.2f}/{dark[1]:.2f}, jour {bright[0]:.2f}/{bright[1]:.2f} | "
              f"jour sans borne finale {(day.max(-1) > 1.001).mean() * 100:.1f} % | "
              + " ".join(f"{k}={v:.2f}" for k, v in sorted(peaks.items())))


if __name__ == "__main__":
    main()

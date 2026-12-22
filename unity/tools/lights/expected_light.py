"""Couleur attendue dans Unity à quelques points de deux vues, et comparaison avec les captures.

Usage : python expected_light.py                  écrit expected_light.json
        python expected_light.py --check dossier  compare les images <vue>_<éclairage>.png aux points
        python expected_light.py --render dossier écrit les mêmes images avec le simulateur, pour essai
Dépendances : Pillow, numpy.

Le JSON suit le format des vues de captures.json. « color » est la couleur affichée, en sRGB de 0 à 255 :
la moyenne, en linéaire, de l'art multiplié par la lumière dans un carré de demi-côté « radius » pixels.
« tolerance » est l'écart relatif de lumière admis, en linéaire et par canal. x et row sont en tuiles, row
comptée depuis le bas de la carte. Dans un nom de fichier, 19:45 s'écrit 19h45.

Un point ne touche que des texels opaques, fixes et sans ombre peinte.
Tous sont dégagés du soleil, sauf « ombre-portee », dans l'ombre d'un témoin : le rayon vers le soleil reste
sur la même ligne d'écran et monte de 2 tuiles par tuile vers la gauche, où rien n'est assez haut.

« whiteGround » donne la couleur affichée d'un sol blanc loin de toute lampe.
"""
import argparse
import json
import math
import re
import sys
import xml.etree.ElementTree as ET
from functools import cache
from pathlib import Path

import numpy as np
from PIL import Image

from extract_lights import KINDS, OUT as LIGHTS, TILE, TMX, TiledMap
from simulate_night import CURVE, NORMALS, Scene, full_day, load_masks, sky_light, to_linear, to_srgb

OUT = Path(__file__).with_name("expected_light.json")
WIDTH, HEIGHT = 20, 11.25                  # vue de 960 x 540
HOURS = {"day": 12, "19:45": 19.75, "night": 0}
TOLERANCE = 0.07                           # une lumière fausse de 10 % est refusée, arrondi des images compris
DARK = 0.004                               # canal attendu presque noir : ignoré
PATCH, GLOW_PATCH = 3, 1                   # demi-côté mesuré autour du point, en pixels ; une vitre est petite

# glow : le point est recalé sur le texel émissif fixe le plus proche, et demande le masque.
VIEWS = [
    {"id": "lumiere-port", "title": "Lumière : Port, torches du château", "x": 176, "row": 60,
     "witnesses": [{"id": "ombre", "x": 171.5, "row": 56, "height": 2}],
     "points": [
         {"id": "terrain-decouvert", "x": 180.417, "row": 55.625, "reason": "ciel seul"},
         {"id": "ombre-portee", "x": 172.483, "row": 57.475, "shadow": True, "reason": "ambiante seule, ombre du témoin"},
         {"id": "sous-la-torche", "x": 174.375, "row": 58.513, "reason": "intensité ; à midi, borne finale de la lumière"},
         {"id": "entre-les-torches", "x": 172.479, "row": 58.479, "reason": "atténuation, cumul de deux sources"},
         {"id": "mur-pres-de-la-torche", "x": 173.871, "row": 61.4, "reason": "normale des murs"},
     ]},
    {"id": "lumiere-lampadaire", "title": "Lumière : lampadaire isolé", "x": 44, "row": 33,
     "witnesses": [],
     "points": [
         {"id": "halo-1-tuile", "x": 45.542, "row": 31.804, "reason": "position et intensité"},
         {"id": "halo-2-tuiles", "x": 46.271, "row": 31.679, "reason": "atténuation"},
         {"id": "halo-3-tuiles", "x": 47.25, "row": 30.67, "reason": "atténuation"},
         {"id": "hors-halo", "x": 37.625, "row": 30.521, "reason": "ciel et fenêtres"},
         {"id": "lucarne", "x": 49.79, "row": 34.79, "glow": True, "reason": "masque, nuit seulement"},
         {"id": "vitre", "x": 36.5, "row": 34.9, "glow": True, "reason": "masque, nuit seulement"},
     ]},
]


@cache
def sky(hour):
    """((couleur, intensité, ambiante), facteur de nuit) à une heure quelconque, comme DayNightCurve.Evaluate."""
    keys = []
    for name, body in re.findall(r"(new Key|FullDay)\((\d.*)\),", CURVE.read_text(encoding="utf-8")):
        values = [float(v) for v in re.findall(r"(\d+(?:\.\d+)?)f", body)]
        if name == "FullDay":
            color, power, ambient = full_day()
            values = [values[0], *color, power, *ambient, 0]
        keys.append(np.array(values))
    after = next((i for i, key in enumerate(keys) if key[0] > hour), len(keys))
    start, end = keys[after - 1], keys[after % len(keys)]
    t = (hour - start[0]) / ((end[0] if after < len(keys) else 24) - start[0])
    mix = start + (end - start) * t * t * (3 - 2 * t)
    return (mix[1:4], mix[4], mix[5:8]), float(mix[8])


class View:
    """Lumière du simulateur dans une vue. Les points sont au niveau 0 : le relief approché y est exact."""

    def __init__(self, tiled, lights, masks, view):
        self.view = view
        self.scene = Scene(tiled, (view["x"], tiled.height - view["row"]), masks, {})
        self.top = tiled.height - view["row"] - HEIGHT / 2 - self.scene.y0
        self.lamps = {hour: self.scene.lamps(lights, sky(hour)[1])[0] for hour in HOURS.values()}
        self.steady = steady_texels(tiled, self.scene)

    def pixel(self, x, row):
        """(ligne, colonne) dans la scène, qui commence un peu au-dessus de l'image."""
        line, column = pixel(self.view, x, row)
        return line + round(self.top * TILE), column

    def light(self, hour, sun=1):
        """Lumière de chaque pixel à une heure de HOURS ; sun : 0 à l'ombre, 1 au soleil."""
        (color, power, ambient), night = sky(hour)
        lit = np.minimum(1, sky_light(self.scene.normal, (color, power * sun, ambient)) + self.lamps[hour])
        glow = (self.scene.emissive * np.where(self.scene.night_only, night, 1))[..., None]
        return lit + (1 - lit) * glow

    def image(self, light):
        start = round(self.top * TILE)
        shot = to_srgb(self.scene.albedo * light)[start:start + round(HEIGHT * TILE)]
        return Image.fromarray((shot * 255).round().astype(np.uint8))


def pixel(view, x, row):
    return round((view["row"] + HEIGHT / 2 - row) * TILE), round((x - view["x"] + WIDTH / 2) * TILE)


@cache
def animated(path):
    """Tuiles animées d'un tileset."""
    return {int(tile.get("id")) for tile in ET.parse(path).getroot().findall("tile")
            if tile.find("animation") is not None}


def steady_texels(tiled, scene):
    """Texels dont la couleur est sûre : opaques, sans animation ni ombre peinte."""
    steady = np.zeros(scene.emissive.shape, dtype=bool)
    for r in range(steady.shape[0] // TILE):
        for c in range(steady.shape[1] // TILE):
            cell = steady[r * TILE:(r + 1) * TILE, c * TILE:(c + 1) * TILE]
            for _, gid in tiled.at(scene.x0 + c, scene.y0 + r):
                name, tile_id = tiled.resolve(gid)
                alpha = np.asarray(tiled.tile_image(gid))[..., 3]
                if tile_id in animated(tiled.sources[name]):
                    cell[:] = False
                else:
                    cell[alpha > 0] = ((alpha == 255) & (name != "PM_Shadows"))[alpha > 0]
    return steady


def around(array, line, column, half=PATCH):
    return array[line - half:line + half + 1, column - half:column + half + 1]


def snap_to_glow(model, point):
    """Recale le point sur le texel émissif voisin dont le voisinage est fixe et émet le plus."""
    line, column = model.pixel(point["x"], point["row"])
    best = None
    for r in range(line - TILE, line + TILE):
        for c in range(column - TILE // 2, column + TILE // 2):
            if not around(model.steady, r, c, GLOW_PATCH + 1).all():
                continue
            score = around(model.scene.emissive, r, c, GLOW_PATCH + 1).min() - 0.001 * math.hypot(r - line, c - column)
            if best is None or score > best[0]:
                best = score, r, c
    _, r, c = best
    point["x"] = round(point["x"] + (c - column) / TILE, 3)
    point["row"] = round(point["row"] - (r - line) / TILE, 3)


def center(view, point):
    """Recale le point à l'intérieur d'un pixel : arrondir ou tronquer sa position donne le même."""
    line, column = pixel(view, point["x"], point["row"])
    point["x"] = round(view["x"] - WIDTH / 2 + (column + 0.25) / TILE, 3)
    point["row"] = round(view["row"] + HEIGHT / 2 - (line + 0.25) / TILE, 3)


def build(models):
    views = []
    for model in models:
        points = []
        for name, hour in HOURS.items():
            for source in model.view["points"]:
                point = dict(source)
                reason, shadow = point.pop("reason"), point.pop("shadow", False)
                half = PATCH
                if point.pop("glow", False):
                    half = GLOW_PATCH
                    snap_to_glow(model, point)
                center(model.view, point)
                where = (*model.pixel(point["x"], point["row"]), half)
                if not around(model.steady, *where).all():
                    raise SystemExit(f"{point['id']} : texel animé, semi-transparent ou ombre peinte")
                color = around(model.scene.albedo * model.light(hour, 0 if shadow else 1), *where).mean((0, 1))
                points.append({"id": point["id"], "lighting": name, "x": point["x"], "row": point["row"],
                               "color": (to_srgb(color) * 255).round(1).tolist(), "tolerance": TOLERANCE,
                               "reason": reason, "radius": half})
        views.append({**model.view, "lightings": ["neutral", *HOURS], "points": points})
    return {"version": 1, "whiteGround": {name: white_ground(hour) for name, hour in HOURS.items()}, "views": views}


def white_ground(hour):
    """Couleur affichée, en sRGB de 0 à 255, d'un sol blanc loin de toute lampe."""
    (color, power, ambient), _ = sky(hour)
    shades = {"lit": np.minimum(1, ambient + np.array(color) * power / 1.5), "shadow": np.array(ambient)}
    return {name: (to_srgb(light) * 255).round().astype(int).tolist() for name, light in shades.items()}


def image_name(view, lighting):
    return f"{view['id']}_{lighting.replace(':', 'h')}.png"


def check(folder):
    wrong = missing = 0
    for view in json.loads(OUT.read_text(encoding="utf-8"))["views"]:
        shots = {}
        for lighting in view["lightings"]:
            path = folder / image_name(view, lighting)
            if path.exists():
                shots[lighting] = to_linear(np.asarray(Image.open(path).convert("RGB")) / 255)
            else:
                print(f"ABSENT  {path.name}")
                missing += 1
        for point in view["points"]:
            if point["lighting"] not in shots:
                continue
            shot = around(shots[point["lighting"]], *pixel(view, point["x"], point["row"]), point["radius"])
            expected = to_linear(np.array(point["color"]) / 255)
            usable = expected >= DARK
            error = shot.mean((0, 1)) / np.maximum(expected, DARK) - 1
            good = (np.abs(error[usable]) <= point["tolerance"]).all()
            wrong += not good
            shown = " ".join(f"{e:+7.1%}" if u else "     --" for e, u in zip(error, usable))
            print(f"{'ok   ' if good else 'ECART'} {view['id']:19} {point['lighting']:6} {point['id']:22} {shown}  "
                  f"{point['reason']}")
    print(f"{wrong} ecart(s), {missing} image(s) absente(s) ; ecart de lumiere par canal")
    return 1 if wrong or missing else 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--check", type=Path)
    parser.add_argument("--render", type=Path)
    args = parser.parse_args()
    if args.check:
        return check(args.check)
    tiled, masks = TiledMap(TMX), load_masks()
    lights = json.loads(LIGHTS.read_text(encoding="utf-8"))["lights"]
    models = [View(tiled, lights, masks, view) for view in VIEWS]
    if args.render:
        args.render.mkdir(parents=True, exist_ok=True)
        for model in models:
            model.image(np.ones(3)).save(args.render / image_name(model.view, "neutral"))
            for name, hour in HOURS.items():
                light, shaded = model.light(hour), model.light(hour, 0)
                for point in model.view["points"]:
                    if point.get("shadow"):
                        where = model.pixel(point["x"], point["row"])
                        around(light, *where, 9)[:] = around(shaded, *where, 9)
                model.image(light).save(args.render / image_name(model.view, name))
        return 0
    OUT.write_text(json.dumps(build(models), ensure_ascii=False, indent=2) + "\n", encoding="utf-8", newline="\n")
    print(f"{sum(len(v['points']) for v in VIEWS)} points, {len(HOURS)} heures -> {OUT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())

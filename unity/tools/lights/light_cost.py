"""Charge des lumières ponctuelles, vue par vue, la nuit : la caméra est centrée sur chaque case de la carte.

Usage : python light_cost.py [--volumes volumes.txt]
Dépendances : numpy, Pillow. Aucun temps n'est mesuré : ce sont des nombres d'objets, pas des millisecondes.

« visibles » : lumières dont la sphère de portée touche le champ de la caméra, celles qu'URP garde.
« reserve » : les mêmes, plus celles qui en sont assez près pour garder leur place dans LightBudget.
« utiles » : lumières dont la portée atteint la surface d'un pixel ; maximum de l'image.
« parcourues » : celles que Forward+ y parcourt au plus, d'après la projection de leur sphère ; maximum et moyenne.
« a ombre » : lumières visibles qui peuvent projeter une ombre ; « ombres », celles que la réserve retient.
« appels » : objets projetant une ombre à dessiner dans les 6 faces de chaque lampe à ombre, personnages non compris.

La seconde table donne, pour les vues centrées dans chaque zone, les lumières visibles et celles que la réserve coupe.
"""
import argparse
import json
from pathlib import Path

import numpy as np

from check_lights import NO_ZONE, Zones
from extract_lights import OUT as LIGHTS, TMX, TiledMap
from relief import surfaces

WIDTH, HEIGHT = 20, 11.25          # image de 960 x 540
MAX_LIGHTS, MAX_SHADOWS = 64, 2    # PointLightPool
KEEP_MARGIN = 1.5                  # LightBudget : avance des sources déjà actives, en tuiles
SAMPLES = 4                        # points par tuile
CLUSTER = 0.5                      # demi-côté d'une case de Forward+, en tuiles, arrondi vers le haut


class Lights:
    def __init__(self, size):
        data = json.loads(LIGHTS.read_text(encoding="utf-8"))
        kinds, lights = data["kinds"], data["lights"]
        self.ids = np.array([light["id"] for light in lights])
        kind = [kinds[light["kind"]] for light in lights]
        forward = np.array([light.get("forward", k["forward"]) for light, k in zip(lights, kind)])
        self.range = np.array([k["range"] for k in kind])
        self.shadows = np.array([k["shadows"] for k in kind])
        self.x = np.array([light["x"] for light in lights])
        self.height = np.array([light["height"] + k["lift"] for light, k in zip(lights, kind)])
        self.depth = np.array([light["y"] for light in lights]) - forward
        self.anchor = np.array([light["y"] + light["height"] for light in lights])   # LightBudget.ScreenY
        self.size = size

    def gap(self, cx, cy):
        """PointLightDefinition.GapToView. Un sol surélevé ne change pas la place à l'écran."""
        return np.maximum(np.abs(self.x - cx) - self.range - WIDTH / 2,
                          np.abs(self.height + self.depth - cy) - self.range * 2 ** 0.5 - HEIGHT / 2)

    def shadowed(self, cx, cy):
        """Sources à ombre retenues par LightBudget.Snap, la nuit."""
        order = np.argsort(np.hypot(self.x - cx, (self.anchor - cy) * WIDTH / HEIGHT), kind="stable")
        return order[self.shadows[order]][:MAX_SHADOWS]


def per_pixel(tiled, lights):
    """(utiles, parcourues) pour chaque point de la carte, ligne du haut en premier."""
    position, _ = surfaces(tiled, 0, 0, tiled.width, tiled.height, SAMPLES)
    useful = np.zeros(position.shape[:2], dtype=np.int16)
    looped = np.zeros_like(useful)
    row = tiled.height - (np.arange(useful.shape[0]) + 0.5) / SAMPLES
    column = (np.arange(useful.shape[1]) + 0.5) / SAMPLES
    for x, height, depth, reach in zip(lights.x, lights.height, lights.depth, lights.range):
        useful += ((position - (x, height, depth)) ** 2).sum(-1) < reach ** 2
        dx = np.maximum(np.abs(column - x) - CLUSTER, 0)
        dy = np.maximum(np.abs(row - height - depth) - CLUSTER, 0) / 2 ** 0.5
        looped += dx[None, :] ** 2 + dy[:, None] ** 2 < reach ** 2
    return useful, looped


def read_casters(path):
    """(bornes basses, bornes hautes, triangles) des objets qui projettent une ombre : volumes et plaques par bloc."""
    casters, points, triangles, plates = [], [], 0, []

    def close():
        if triangles:
            casters.append((np.min(points, 0), np.max(points, 0), triangles))
        if plates:
            casters.append((np.min([p[0] for p in plates], 0), np.max([p[1] for p in plates], 0), 2 * len(plates)))

    for line in path.read_text(encoding="utf-8").splitlines()[1:]:
        kind, *fields = line.split()
        if kind == "b":
            close()
            points, triangles, plates = [], 0, []
        elif kind == "s":
            points.append([float(v) for v in fields])
        elif kind == "t":
            triangles += 1
        elif kind == "p":
            x, y, z, width, height = (float(v) for v in fields[1:6])
            plates.append(((x, y, z), (x + width, y + height, z)))
    close()
    return tuple(np.array(part) for part in zip(*casters))


def shadow_draws(light, lights, casters):
    """(faces non vides, appels, triangles) pour les 6 faces d'une lampe."""
    low, high, triangles = casters
    source = np.array([lights.x[light], lights.height[light], lights.depth[light]])
    low, high, reach = low - source, high - source, lights.range[light]
    faces = draws = drawn = 0
    for axis in range(3):
        for sign in (1, -1):
            far = high[:, axis] if sign > 0 else -low[:, axis]        # au plus loin dans l'axe de la face
            near = low[:, axis] if sign > 0 else -high[:, axis]
            inside = (far > 0) & (near < reach)
            for other in {0, 1, 2} - {axis}:
                inside &= (far >= low[:, other]) & (far >= -high[:, other])
            faces += inside.any()
            draws += int(inside.sum())
            drawn += int(triangles[inside].sum())
    return faces, draws, drawn


def per_view(image, tiled, measure):
    """Maximum ou moyenne dans l'image de chaque vue centrée sur une case ; ligne du bas en premier."""
    high, wide = int(HEIGHT * SAMPLES), int(WIDTH * SAMPLES)
    image = np.pad(image, ((high, high), (wide, wide)))      # hors de la carte, rien n'est dessiné
    result = np.zeros((tiled.height, tiled.width))
    for line in range(tiled.height):
        top = int((tiled.height - line - 0.5) * SAMPLES) + high - high // 2
        rows = image[top:top + high]
        for x in range(tiled.width):
            left = int((x + 0.5) * SAMPLES) + wide - wide // 2
            result[line, x] = measure(rows[:, left:left + wide])
    return result


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--volumes", type=Path)
    args = parser.parse_args()
    tiled = TiledMap(TMX)
    lights = Lights((tiled.width, tiled.height))
    useful, looped = per_pixel(tiled, lights)
    pixels = [per_view(useful, tiled, np.max), per_view(looped, tiled, np.max), per_view(looped, tiled, np.mean)]
    cost = np.zeros((len(lights.x), 3))
    if args.volumes:
        casters = read_casters(args.volumes)
        cost[lights.shadows] = [shadow_draws(i, lights, casters) for i in np.flatnonzero(lights.shadows)]
    names = ["visibles", "reserve", "utiles", "parcourues", "parcourues, moyenne", "a ombre", "ombres", "faces", "appels", "triangles"]
    table = np.zeros((tiled.height, tiled.width, len(names)))
    for line in range(tiled.height):
        for x in range(tiled.width):
            gap = lights.gap(x + 0.5, line + 0.5)
            shadowed = lights.shadowed(x + 0.5, line + 0.5)
            shadowed = shadowed[gap[shadowed] <= 0]
            table[line, x] = ((gap <= 0).sum(), (gap <= KEEP_MARGIN).sum(), *(image[line, x] for image in pixels),
                              (gap[lights.shadows] <= 0).sum(), len(shadowed), 6 * len(shadowed), *cost[shadowed, 1:].sum(0))
    lit = table[..., 0] > 0
    print(f"{lit.size} vues, dont {lit.sum()} avec au moins une lumiere ({lit.mean():.0%}) ; "
          f"reserve de {MAX_LIGHTS}, {'suffisante' if table[..., 1].max() <= MAX_LIGHTS else 'TROP PETITE'}")
    print(f"{'':20}{'mediane':>9}{'mediane eclairee':>18}{'99e':>8}{'max':>8}  pire vue (x, ligne)")
    for i, name in enumerate(names):
        column = table[..., i]
        line, x = np.unravel_index(column.argmax(), column.shape)
        rest = ", ".join(f"{other} {value:.4g}" for other, value in zip(names, table[line, x]))
        print(f"{name:20}{np.median(column):9.4g}{np.median(column[lit]):18.4g}{np.percentile(column, 99):8.4g}"
              f"{column.max():8.4g}  ({x + 0.5}, {line + 0.5}) : {rest}")

    zones = Zones(TMX)
    place = np.array([[zones.at(x + 0.5, tiled.height - line - 0.5) for x in range(tiled.width)] for line in range(tiled.height)])
    print(f"\n{'zone':18}{'vues':>7}{'eclairees':>11}{'mediane':>9}{'max':>5}{'reserve':>9}{'coupees':>9}  pire vue (x, ligne)")
    for zone in [*zones.names, NO_ZONE]:
        inside = place == zone
        visible = np.where(inside, table[..., 0], -1)
        line, x = np.unravel_index(visible.argmax(), visible.shape)
        kept = table[inside, 1].max()
        print(f"{zone:18}{inside.sum():7}{lit[inside].mean():11.0%}{np.median(table[inside, 0]):9.4g}{visible.max():5.0f}"
              f"{kept:9.0f}{max(0, kept - MAX_LIGHTS):9.0f}  ({x + 0.5}, {line + 0.5})")


if __name__ == "__main__":
    main()

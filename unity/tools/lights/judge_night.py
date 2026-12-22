"""Juge une image du Port prise dans Unity : lumière obtenue et attendue aux points de contrôle.

Usage : python judge_night.py image.png 19:45 --neutral port-personnages_neutral.png [--flicker]
Dépendances : numpy, Pillow. Code de sortie 1 si un point est hors tolérance.

L'image est cadrée comme port-personnages : centre (176 ; 61), 24 x 26 tuiles, 1152 x 1248 pixels.
La lumière obtenue est l'image divisée par l'image neutre, en linéaire. Elle est donnée en niveaux de 0 à 255, ceux
qu'afficherait une surface blanche : un écart y a le même sens sur une texture sombre ou claire.
Sans --neutral, la couleur de base vient de la carte, et les personnages ne sont pas jugés.

Tolérances, en niveaux sur blanc : 8 sous le ciel seul, 5 sous une lampe.
Sous une lampe, une intensité fausse de 10 % déplace de 6 à 9 niveaux les points au pied d'une torche, et une torche
décalée de 4 pixels, de 6 niveaux le mur derrière elle : 8 laisserait passer la plupart de ces erreurs.
La nuit, la somme des lampes est bornée, comme dans RpgLighting.hlsl.
Un personnage reçoit des lampes le plus fort de deux totaux : sur sa surface face à la caméra, ou sur le sol à ses pieds.
--flicker, pour une image prise en jeu : les feux y vacillent, la lumière admise descend avec leur amplitude.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

from expected_light import sky
from extract_lights import OUT as LIGHTS, TILE, TMX, TiledMap
from relief import received
from simulate_night import ABOVE, BEHIND, Scene, limit, load_masks, sky_light, to_linear, to_srgb

CENTER, SIZE = (176, 61), (24, 26)
SKY, LAMP = 8, 5
LIT_BY_LAMP = 0.005     # lumière de lampe à partir de laquelle la tolérance des lampes s'applique
READABLE = 0.02         # couleur de base trop sombre pour en déduire la lumière
BACKLIGHT = 0.5         # RpgCharacter.shader : part reçue d'une source placée derrière
WALL, GROUND = np.array([0.0, 0.0, -1.0]), np.array([0.0, 1.0, 0.0])

# (nom, x, ligne à l'écran, au soleil) : texels fixes, sans objet devant.
PLACES = [
    ("pied de la torche ouest", 170.5, 58.2, True),
    ("pied de la torche est", 174.38, 58.52, True),
    ("mur sous la torche est", 173.87, 61.4, True),
    ("entre les deux torches", 172.48, 58.48, True),
    ("sol sous les vitres", 172.4, 67.2, True),
    ("bord du halo du brasero", 165.5, 53.6, True),
    ("loin des lampes, terre", 180.42, 55.62, True),
    ("loin des lampes, pavé", 172.4, 51.0, True),
    ("loin des lampes, à l'ombre", 180.65, 70.83, False),
    ("vitre", 172.48, 69.33, True),
]
# (nom, x, ligne des pieds) : Data/npcs.json.
PEOPLE = [
    ("Jean, entre les torches", 173.2083, 58.5),
    ("Paul, au bord du brasero", 166.9583, 54.3333),
    ("Luc, loin des lampes", 176.3333, 49.125),
]


def hour_of(text):
    hours, minutes = text.split(":")
    return int(hours) % 24 + int(minutes) / 60


def box(x, row, width, height):
    """Zone de l'image centrée sur un point de la carte, en pixels."""
    line, column = round((CENTER[1] + SIZE[1] / 2 - row) * TILE), round((x - CENTER[0] + SIZE[0] / 2) * TILE)
    return slice(line - height, line + height + 1), slice(column - width, column + width + 1)


def read_lights():
    """Lampes, chacune avec les réglages de son type."""
    data = json.loads(LIGHTS.read_text(encoding="utf-8"))
    return [{**data["kinds"][light["kind"]], **light} for light in data["lights"]]


def lamps(lights, position, normal, night, dimmed=False, backlight=0, wrap=0):
    """Lumière des lampes avant la borne ; dimmed : au plus bas du vacillement, wrap : voir relief.received."""
    total = np.zeros(position.shape)
    for light in lights:
        source = light["x"], light["height"] + light["lift"], light["y"] - light["forward"]
        amount = np.maximum(received(position, normal, source, light["range"], wrap, ABOVE, BEHIND),
                            backlight * received(position, -normal, source, light["range"]))
        power = light["intensity"] * (night if light["activation"] == "night" else 1)
        color = to_linear(np.array([int(light["color"][i:i + 2], 16) for i in (1, 3, 5)]) / 255)
        total += (amount * power * (1 - light["flickerAmplitude"] * dimmed))[..., None] * color
    return total


def controls(scene, lights, hour):
    """(nom, zone, ciel, lampes, lampes au plus bas, émission) de chaque point de contrôle."""
    (color, power, ambient), night = sky(hour)
    for name, x, row, sunny in PLACES:
        area = box(x, row, 3, 3)
        position, normal = scene.position[area], scene.normal[area]
        glow = scene.emissive[area] * np.where(scene.night_only[area], night, 1)
        added = [limit(lamps(lights, position, normal, night, low, wrap=scene.prop[area] * night), night)
                 for low in (False, True)]
        yield name, area, sky_light(normal, (color, power * sunny, ambient)), *added, glow[..., None]
    for name, x, feet in PEOPLE:
        area = box(x, feet + 0.6, 8, 14)
        lines, columns = np.mgrid[area]
        tall = CENTER[1] + SIZE[1] / 2 - (lines + 0.5) / TILE - feet
        across = CENTER[0] - SIZE[0] / 2 + (columns + 0.5) / TILE
        position = np.stack([across, tall, np.full(tall.shape, feet)], axis=-1)
        normal = np.broadcast_to(WALL, position.shape)
        added = [lamps(lights, position, normal, night, low, BACKLIGHT) for low in (False, True)]
        ground = np.array([[x, 0, feet]])
        added = [limit(np.maximum(body, lamps(lights, ground, GROUND, night, low)), night)
                 for body, low in zip(added, (False, True))]
        yield name, area, sky_light(normal, (color, power, ambient)), *added, 0


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("image", type=Path)
    parser.add_argument("hour", type=hour_of, help="heure de l'image, comme 19:45 ou 00:00")
    parser.add_argument("--neutral", type=Path)
    parser.add_argument("--flicker", action="store_true")
    args = parser.parse_args()

    tiled = TiledMap(TMX)
    lights = read_lights()
    scene = Scene(tiled, (CENTER[0], tiled.height - CENTER[1]), load_masks(), {}, SIZE)
    shot, base = to_linear(np.asarray(Image.open(args.image).convert("RGB")) / 255), scene.albedo
    if args.neutral:
        base = to_linear(np.asarray(Image.open(args.neutral).convert("RGB")) / 255)
    if shot.shape != base.shape:
        raise SystemExit(f"image de {shot.shape[1]} x {shot.shape[0]} pixels, {base.shape[1]} x {base.shape[0]} attendus")

    def median(light, readable):
        """Niveau médian sur blanc des texels lisibles, par canal."""
        return to_srgb(np.median(np.broadcast_to(light, readable.shape + (3,))[readable], axis=0)) * 255

    wrong = 0
    print(f"{'':28}{'obtenu':>14}{'attendu':>14}{'écart':>13}{'admis':>7}")
    for name, area, ground, added, dimmed, glow in controls(scene, lights, args.hour):
        if not args.neutral and name in [person[0] for person in PEOPLE]:
            continue
        readable = base[area].min(-1) > READABLE
        if readable.sum() < 10:
            raise SystemExit(f"{name} : texels trop sombres pour juger")
        high, low = (np.minimum(1, ground + part) for part in (added, dimmed if args.flicker else added))
        high, low = (median(light + (1 - light) * glow, readable) for light in (high, low))
        got = median(shot[area] / np.maximum(base[area], 1e-4), readable)
        gap = np.where(got > high, got - high, np.minimum(got - low, 0))
        allowed = LAMP if np.median(added.max(-1)) > LIT_BY_LAMP else SKY
        good = np.abs(gap).max() <= allowed
        wrong += not good
        shown = ("/".join(f"{v:.0f}" for v in values) for values in (got, high))
        print(f"{name:28}{next(shown):>14}{next(shown):>14}{'/'.join(f'{v:+.0f}' for v in gap):>13}{allowed:7}"
              f"{'' if good else '  HORS TOLÉRANCE'}")
    print(f"{wrong} point(s) hors tolérance ; niveaux R/V/B sur blanc")
    return 1 if wrong else 0


if __name__ == "__main__":
    sys.exit(main())

"""Données et carte communes. Repère : colonne x, ligne L depuis le bas, 1 tuile = 48 px."""
import json
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

import numpy as np

RACINE = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(RACINE / "unity/tools/tiles/toits_decors"))
from carte import Carte  # noqa: E402
from planches import tuile  # noqa: E402

T = 48
RPG = "unity/Assets/RpgEmpire/"
RELIEF = RPG + "Domain/Relief"


def present(chemin):
    if not (RACINE / chemin).exists():
        raise SystemExit(f"{chemin} manque dans ce dossier de travail.")
    return RACINE / chemin


def lire_json(chemin):
    return json.loads(present(chemin).read_bytes())


def dossier(chemin):
    """{nom: contenu} des fichiers d'un dossier, sans les .meta."""
    return {f.name: f.read_bytes() for f in sorted(present(chemin).iterdir()) if f.suffix != ".meta"}


def animations(carte):
    """{(tileset, id): [ids des frames]} des tuiles animées."""
    frames = {}
    racine = ET.parse(RACINE / "assets/rpg-map.tmx").getroot()
    for noeud, ts in zip(sorted(racine.findall("tileset"), key=lambda n: int(n.get("firstgid"))), carte.tilesets):
        tsx = ET.parse(RACINE / "assets" / noeud.get("source")).getroot() if noeud.get("source") else noeud
        for t in tsx.findall("tile"):
            suite = [int(f.get("tileid")) for f in t.findall("animation/frame")]
            if suite:
                frames[ts.nom, int(t.get("id"))] = suite
    return frames


class Images:
    """Pixels des tuiles, toutes frames d'animation comprises."""

    def __init__(self, carte):
        self.frames = animations(carte)
        self.cache = {}

    def frames_de(self, ts, i):
        cle = ts.nom, i
        if cle not in self.cache:
            self.cache[cle] = np.stack([np.asarray(tuile(ts, f)) for f in self.frames.get(cle, [i])])
        return self.cache[cle]

    def opacite(self, ts, i):
        alpha = self.frames_de(ts, i)[..., 3]
        return "Opaque" if (alpha == 255).all() else "Cutout" if ((alpha == 0) | (alpha == 255)).all() else "Blended"


def orienter(pixels, gid):
    """Même règle que Tiled : diagonale, puis horizontal, puis vertical. pixels : [..., ligne, colonne, canal]."""
    if gid & 0x20000000:
        pixels = pixels.swapaxes(-3, -2)
    if gid & 0x80000000:
        pixels = pixels[..., :, ::-1, :]
    if gid & 0x40000000:
        pixels = pixels[..., ::-1, :, :]
    return pixels


def calques_java():
    """Calques peints sous puis sur les personnages, lus dans MapManager.java et Main.java."""
    source = (RACINE / "core/src/main/java/com/empire/rpg/map/MapManager.java").read_text(encoding="utf-8")
    dessous, dessus = (
        [bout.split('"')[0] for bout in source.split(f"void {nom}(")[1].split("}")[0].split('getIndex("')[1:]]
        for nom in ("renderLowerLayers", "renderUpperLayers"))
    main = (RACINE / "core/src/main/java/com/empire/rpg/Main.java").read_text(encoding="utf-8")
    etapes = ["mapManager.renderLowerLayers(", "mob.getCurrentTexture(),", "pnj_duc.render(", "pnj_gaspard.render(",
              "player.render(batch)", "mobUI.render(", "mapManager.renderUpperLayers("]
    rangs = [main.index(e) for e in etapes]
    if rangs != sorted(rangs):
        raise SystemExit("ordre de dessin inattendu dans Main.java")
    return dessous, dessus

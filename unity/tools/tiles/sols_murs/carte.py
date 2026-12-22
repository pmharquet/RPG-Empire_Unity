"""Lecture de assets/rpg-map.tmx pour les calques sol-* et mur-*."""
import collections
import pathlib
import xml.etree.ElementTree as ET

from PIL import Image

RACINE = pathlib.Path(__file__).resolve().parents[4]
ASSETS = RACINE / "assets"
CALQUES = ("sol-1", "sol-2", "sol-3", "mur-1", "mur-2", "mur-3")
T = 48
MASQUE = 0x0FFFFFFF


class Tileset:
    def __init__(self, firstgid, source):
        self.firstgid = firstgid
        self.source = source
        self.nom = pathlib.Path(source).stem
        tsx = ASSETS / source
        racine = ET.parse(tsx).getroot()
        self.colonnes = int(racine.get("columns"))
        self.chemin_image = tsx.parent / racine.find("image").get("source")
        self._image = None

    def tuile(self, ident):
        if self._image is None:
            self._image = Image.open(self.chemin_image).convert("RGBA")
        y, x = divmod(ident, self.colonnes)
        return self._image.crop((x * T, y * T, x * T + T, y * T + T))


class Carte:
    """Cases indexées (colonne, ligne), ligne 0 en haut comme dans Tiled."""

    def __init__(self):
        racine = ET.parse(ASSETS / "rpg-map.tmx").getroot()
        self.largeur = int(racine.get("width"))
        self.hauteur = int(racine.get("height"))
        self.tilesets = [Tileset(int(t.get("firstgid")), t.get("source")) for t in racine.findall("tileset")]
        self.calques = {}
        for calque in racine.findall("layer"):
            gids = [int(g) for g in calque.find("data").text.replace("\n", "").split(",")]
            self.calques[calque.get("name")] = gids

    def resoudre(self, gid):
        gid &= MASQUE
        ts = [t for t in self.tilesets if t.firstgid <= gid][-1]
        return ts, gid - ts.firstgid

    def poses(self, calques=CALQUES):
        """{nom de tileset: {id: [(calque, colonne, ligne), ...]}}"""
        res = collections.defaultdict(lambda: collections.defaultdict(list))
        for nom in calques:
            for i, gid in enumerate(self.calques[nom]):
                if gid & MASQUE:
                    ts, ident = self.resoudre(gid)
                    res[ts.nom][ident].append((nom, i % self.largeur, i // self.largeur))
        return res

    def image_tuile(self, gid):
        ts, ident = self.resoudre(gid)
        img = ts.tuile(ident)
        if gid & 0x20000000:
            img = img.transpose(Image.Transpose.TRANSPOSE)
        if gid & 0x80000000:
            img = img.transpose(Image.Transpose.FLIP_LEFT_RIGHT)
        if gid & 0x40000000:
            img = img.transpose(Image.Transpose.FLIP_TOP_BOTTOM)
        return img

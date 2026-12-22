"""Lecture minimale de assets/rpg-map.tmx pour la classification des tuiles."""
import base64
import gzip
import struct
import xml.etree.ElementTree as ET
import zlib
from pathlib import Path

RACINE = Path(__file__).resolve().parents[4]
TMX = RACINE / "assets" / "rpg-map.tmx"
DONNEES = RACINE / "unity" / "Assets" / "RpgEmpire" / "Data" / "tiles"
SORTIE = DONNEES / "toits-decors"
CALQUES = ["deco-1", "deco-2", "deco-3", "toit-1", "toit-2", "toit-3"]
MASQUE = 0x0FFFFFFF


class Tileset:
    def __init__(self, noeud):
        self.premier = int(noeud.get("firstgid"))
        base = TMX.parent
        if noeud.get("source"):
            chemin = (TMX.parent / noeud.get("source")).resolve()
            base, noeud = chemin.parent, ET.parse(chemin).getroot()
        self.nom = noeud.get("name")
        self.nombre = int(noeud.get("tilecount") or 0)
        self.colonnes = int(noeud.get("columns") or 0)
        self.marge = int(noeud.get("margin") or 0)
        self.espace = int(noeud.get("spacing") or 0)
        self.tw = int(noeud.get("tilewidth"))
        self.th = int(noeud.get("tileheight"))
        image = noeud.find("image")
        self.image = (base / image.get("source")).resolve() if image is not None else None


class Carte:
    def __init__(self):
        racine = ET.parse(TMX).getroot()
        self.l, self.h = int(racine.get("width")), int(racine.get("height"))
        self.tilesets = sorted((Tileset(n) for n in racine.findall("tileset")), key=lambda t: t.premier)
        self.ordre, self.calques = [], {}
        for n in racine.iter("layer"):
            d = n.find("data")
            if d.get("encoding") == "csv":
                g = [int(v) for v in "".join(d.itertext()).replace("\n", "").split(",") if v.strip()]
            else:
                brut = base64.b64decode("".join(d.itertext()).strip())
                c = d.get("compression")
                brut = gzip.decompress(brut) if c == "gzip" else zlib.decompress(brut) if c == "zlib" else brut
                g = list(struct.unpack("<%dI" % (len(brut) // 4), brut))
            self.ordre.append(n.get("name"))
            self.calques[n.get("name")] = g

    def resoudre(self, gid):
        """gid brut -> (tileset, id local), ou None si vide."""
        g = gid & MASQUE
        if not g:
            return None
        ts = None
        for t in self.tilesets:
            if t.premier <= g:
                ts = t
        return ts, g - ts.premier

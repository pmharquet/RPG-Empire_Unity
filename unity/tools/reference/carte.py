"""Vérité terrain 2D : compose un rectangle de assets/rpg-map.tmx, au pixel.

Repère : colonne X depuis la gauche, ligne L depuis le BAS de la carte, en tuiles
(convention du portage). Le rectangle (X, L, W, H) couvre [X, X+W[ et [L, L+H[ ;
les fractions sont admises si elles tombent sur un pixel (multiples de 1/48).

Exemples :
  python carte.py --rect 166 58 20 11.25
  python carte.py --rect 22 52 30 20 --sans toit-3:PM_Shadows
  python carte.py --rect 164 48 24 26 --sans ombres-portees --sans ombres-peintes --personnages
  python carte.py --rect 164 48 24 26 --calques toit-1,toit-2 --fond transparent

Ombres peintes : Unity remplace par le soleil les ombres peintes, mais garde le voile de forêt.
Pour une référence comparable à Unity, exclure les deux, et non PM_Shadows, qui contient le voile :
  ombres-portees  tuiles de PM_Shadows posées contre les murs (ombres-ambiantes.json)
  ombres-peintes  pixels d'ombre dessinés dans les tuiles d'arbres et de corde à linge (ombres-peintes.json)
"""
import argparse
import json
import re
import sys
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path

import numpy as np
from PIL import Image

import personnages as persos
from ombres import vers_lineaire, vers_srgb

RACINE = Path(__file__).resolve().parents[3]
TMX = RACINE / "assets" / "rpg-map.tmx"
SORTIE = Path(__file__).resolve().parent / "sortie"
DONNEES = RACINE / "unity/Assets/RpgEmpire/Data/tiles"
# Exclusions propres à cet outil, à côté des calques et des tilesets.
PORTEES, PEINTES = "ombres-portees", "ombres-peintes"

BIT_H, BIT_V, BIT_D = 0x80000000, 0x40000000, 0x20000000
# Bit libre : les gid de la carte tiennent sur 16 bits. 0x10000000 est pris par captures/mesures.py, au sens inverse.
BIT_SANS_OMBRE = 0x08000000  # tuile privée de ses pixels d'ombre peinte
MASQUE_GID = 0x07FFFFFF
COULEUR_HALO = (255, 144, 0)  # arbre lumineux, dont l'ombre est sous le halo
AUCUN = 255  # indice de calque « aucun »


class ErreurReference(Exception):
    """Entrée invalide (rectangle, calque, image...)."""


@dataclass(frozen=True)
class Tuile:
    rgba: np.ndarray    # (t, t, 4) uint8, première frame, retournements appliqués
    animee: np.ndarray  # (t, t) bool : pixels qui changent au cours de l'animation
    opaque: bool


@dataclass
class Composition:
    image: np.ndarray    # (h, w, 3), ou (h, w, 4) sur fond transparent
    proprio: np.ndarray  # indice dans Carte.couches du calque visible (alpha >= 128) le plus haut
    voile: np.ndarray    # indice du calque semi-transparent posé au-dessus, sinon AUCUN
    animee: np.ndarray   # pixels visibles dépendant d'une animation
    indecis: np.ndarray  # pixels que le Java lui-même tranche au hasard (personnages.echantillonner)
    melange: np.ndarray  # pixels où une tuile semi-transparente se mélange à ce qu'elle recouvre

    def poser(self, zone, rgba, animee, indice, indecis=False, tuile=False):
        """Pose un bloc par-dessus : mélange 8 bits, arrondi au plus proche."""
        a = rgba[..., 3]
        self.melange[zone] = (self.melange[zone] & (a < 255)) | (tuile & (a > 0) & (a < 255))
        if self.image.shape[2] == 4:
            self.image[zone] = np.asarray(Image.alpha_composite(
                Image.fromarray(self.image[zone].copy(), "RGBA"), Image.fromarray(rgba.copy(), "RGBA")))
        else:
            a4 = a[..., None].astype(np.uint32)
            self.image[zone] = (rgba[..., :3] * a4 + self.image[zone] * (255 - a4) + 127) // 255
        self.proprio[zone][a >= 128] = indice
        self.voile[zone][a >= 128] = AUCUN
        self.voile[zone][(a > 0) & (a < 128)] = indice
        self.animee[zone] = (self.animee[zone] & (a < 255)) | animee
        self.indecis[zone] = (self.indecis[zone] & (a < 255)) | indecis

    def assombrir(self, zone, opacite):
        """Voile noir mélangé en lumière linéaire, comme le fait Unity."""
        rgb = self.image[zone][..., :3]
        rgb[:] = np.round(vers_srgb(vers_lineaire(rgb) * (1 - opacite[..., None])))


class Tileset:
    def __init__(self, premier, chemin):
        racine = ET.parse(chemin).getroot()
        self.premier = premier
        self.nom = racine.get("name")
        self.colonnes = int(racine.get("columns"))
        self.nombre = int(racine.get("tilecount"))
        if int(racine.get("margin", 0)) or int(racine.get("spacing", 0)) or racine.find("tileoffset") is not None:
            raise ErreurReference(f"{chemin} : marge, espacement ou décalage non gérés")
        self.chemin_image = chemin.parent / racine.find("image").get("source")
        self.frames = {
            int(t.get("id")): [int(f.get("tileid")) for f in t.findall("animation/frame")]
            for t in racine.findall("tile") if t.find("animation/frame") is not None
        }
        self._pixels = None

    @property
    def pixels(self):
        if self._pixels is None:
            with Image.open(self.chemin_image) as im:
                self._pixels = np.asarray(im.convert("RGBA"))
        return self._pixels


def retourner(px, gid):
    """Ordre de Tiled : diagonale (transposition), puis horizontal, puis vertical."""
    if gid & BIT_D:
        px = px.swapaxes(0, 1)
    if gid & BIT_H:
        px = px[:, ::-1]
    if gid & BIT_V:
        px = px[::-1]
    return px


class Carte:
    def __init__(self, chemin=TMX):
        chemin = Path(chemin)
        racine = ET.parse(chemin).getroot()
        self.colonnes, self.lignes = int(racine.get("width")), int(racine.get("height"))
        self.t = int(racine.get("tilewidth"))
        self.tilesets = [Tileset(int(ts.get("firstgid")), chemin.parent / ts.get("source"))
                         for ts in racine.findall("tileset")]
        # Ordre du fichier = ordre de rendu. Grilles indexées [rang depuis le haut, colonne].
        self.calques = {}
        for c in racine.findall("layer"):
            if float(c.get("opacity", 1)) != 1 or c.get("offsetx") or c.get("offsety") or c.get("tintcolor"):
                raise ErreurReference(f"calque {c.get('name')} : opacité, décalage ou teinte non gérés")
            self.calques[c.get("name")] = np.array(
                [int(v) for v in c.find("data").text.split(",")], dtype=np.uint32
            ).reshape(self.lignes, self.colonnes)
        # Indices de Composition.proprio et voile : les calques, puis les personnages.
        self.couches = [*self.calques, "personnages"]
        self.assets = chemin.parent
        self.objets = {g.get("name"): g.findall("object") for g in racine.findall("objectgroup")}
        self._tuiles = {}
        self._portees = self._peintes = None

    @property
    def portees(self):
        """{calque: masque [rang, colonne]} des ombres portées peintes, celles qu'Unity retire."""
        if self._portees is None:
            premier = next(ts.premier for ts in self.tilesets if ts.nom == "PM_Shadows")
            plages = json.loads((DONNEES / "ombres-ambiantes.json").read_text(encoding="utf-8"))["ombresPortees"]
            self._portees = {}
            for calque, liste in plages.items():
                masque = np.zeros((self.lignes, self.colonnes), bool)
                for x, ligne, longueur, local, orientation in liste:
                    zone = np.s_[self.lignes - 1 - ligne, x:x + longueur]
                    if (self.calques[calque][zone] != (orientation << 28 | premier + local)).any():
                        raise ErreurReference(f"ombres-ambiantes.json ne suit plus la carte : {calque}, ({x}, {ligne})")
                    masque[zone] = True
                self._portees[calque] = masque
        return self._portees

    @property
    def peintes(self):
        """({gid: (pixels à effacer, opacité du halo à garder)}, {calque: poses qui gardent leur ombre})."""
        if self._peintes is None:
            regle = json.loads((DONNEES / "ombres-peintes.json").read_text(encoding="utf-8"))
            premiers = {ts.nom: ts.premier for ts in self.tilesets}
            tuiles, gardees = {}, {n: np.zeros((self.lignes, self.colonnes), bool) for n in self.calques}
            for nom, liste in regle["tuiles"].items():
                for local, t in liste.items():
                    ombre, halo = np.zeros(self.t ** 2, bool), np.zeros(self.t ** 2, np.uint8)
                    for debut, longueur in zip(*[iter(t["pixels"])] * 2):
                        ombre[debut:debut + longueur] = True
                    for debut, longueur, alpha in zip(*[iter(t.get("halo", ()))] * 3):
                        halo[debut:debut + longueur] = alpha
                    tuiles[premiers[nom] + int(local)] = tuple(a.reshape(self.t, self.t) for a in (ombre, halo))
            for calque, poses in regle["exceptions"].items():
                for x, ligne, nom, local in poses:
                    case = self.lignes - 1 - ligne, x
                    if self.calques[calque][case] & MASQUE_GID != premiers[nom] + local:
                        raise ErreurReference(f"ombres-peintes.json ne suit plus la carte : {calque}, ({x}, {ligne})")
                    gardees[calque][case] = True
            self._peintes = tuiles, gardees
        return self._peintes

    def tileset(self, gid):
        gid = int(gid) & MASQUE_GID
        return max((ts for ts in self.tilesets if ts.premier <= gid), key=lambda ts: ts.premier)

    def tuile(self, gid):
        gid = int(gid)
        if gid not in self._tuiles and gid & BIT_SANS_OMBRE:
            origine = self.tuile(gid ^ BIT_SANS_OMBRE)
            ombre, halo = (retourner(a, gid) for a in self.peintes[0][gid & MASQUE_GID])
            rgba = origine.rgba.copy()
            rgba[ombre] = 0
            rgba[halo > 0, :3], rgba[halo > 0, 3] = COULEUR_HALO, halo[halo > 0]
            self._tuiles[gid] = Tuile(rgba, origine.animee, bool((rgba[..., 3] == 255).all()))
        if gid not in self._tuiles:
            ts = self.tileset(gid)
            local = (gid & MASQUE_GID) - ts.premier
            if local >= ts.nombre:
                raise ErreurReference(f"gid {gid & MASQUE_GID} hors de {ts.nom}")
            frames = []
            for i in ts.frames.get(local, [local]):
                y, x = divmod(i, ts.colonnes)
                px = ts.pixels[y * self.t:(y + 1) * self.t, x * self.t:(x + 1) * self.t].copy()
                px[px[..., 3] == 0] = 0
                frames.append(retourner(px, gid))
            animee = np.zeros((self.t, self.t), bool)
            for f in frames[1:]:
                animee |= (f != frames[0]).any(axis=2)
            self._tuiles[gid] = Tuile(frames[0], animee, bool((frames[0][..., 3] == 255).all()))
        return self._tuiles[gid]

    def rect_pixels(self, rect):
        """(X, L, W, H) en tuiles -> (gauche, haut, largeur, hauteur) en pixels, y vers le bas."""
        px = [v * self.t for v in rect]
        if any(abs(v - round(v)) > 1e-3 for v in px):
            raise ErreurReference("rectangle non aligné sur un pixel")
        x, l, w, h = (round(v) for v in px)
        if w <= 0 or h <= 0 or x < 0 or l < 0 or x + w > self.colonnes * self.t or l + h > self.lignes * self.t:
            raise ErreurReference(f"rectangle {tuple(rect)} vide ou hors de la carte")
        return x, self.lignes * self.t - l - h, w, h

    def selection(self, calques=None, sans=()):
        """[(indice, grille)] : grilles filtrées. `sans` : « calque », « tileset » ou « calque:tileset »,
        où « ombres-portees » et « ombres-peintes » tiennent lieu de tilesets."""
        noms = list(self.calques)
        tilesets = {ts.nom: ts for ts in self.tilesets}
        for n in calques or ():
            if n not in noms:
                raise ErreurReference(f"calque inconnu : {n}")
        garde = {n: g for n, g in self.calques.items() if calques is None or n in calques}
        for regle in sans:
            calque, _, nom = regle.rpartition(":")
            if not calque and nom in noms:
                garde.pop(nom, None)
                continue
            if nom not in (*tilesets, PORTEES, PEINTES) or (calque and calque not in noms):
                raise ErreurReference(f"exclusion inconnue : {regle}")
            for n in [calque] if calque else noms:
                if n not in garde:
                    continue
                if nom == PORTEES:
                    if n in self.portees:
                        garde[n] = np.where(self.portees[n], 0, garde[n])
                elif nom == PEINTES:
                    tuiles, gardees = self.peintes
                    ids = garde[n] & MASQUE_GID
                    garde[n] = np.where(np.isin(ids, list(tuiles)) & ~gardees[n], garde[n] | BIT_SANS_OMBRE, garde[n])
                else:
                    ts = tilesets[nom]
                    ids = garde[n] & MASQUE_GID
                    garde[n] = np.where((ids >= ts.premier) & (ids < ts.premier + ts.nombre), 0, garde[n])
        return [(noms.index(n), g) for n, g in garde.items()]

    def composer(self, rect, calques=None, sans=(), fond=(0, 0, 0), personnages=False, portage=False):
        """fond=None : RGBA sur fond transparent. Sinon, mélange 8 bits calque par calque,
        arrondi au plus proche, comme le tampon d'image du jeu Java (fond noir)."""
        gauche, haut, w, h = self.rect_pixels(rect)
        t = self.t
        c0, c1 = gauche // t, -(-(gauche + w) // t)
        r0, r1 = haut // t, -(-(haut + h) // t)
        H, W = (r1 - r0) * t, (c1 - c0) * t
        image = np.zeros((H, W, 4 if fond is None else 3), np.uint8)
        if fond is not None:
            image[:] = fond
        comp = Composition(image, np.full((H, W), AUCUN, np.uint8), np.full((H, W), AUCUN, np.uint8),
                           np.zeros((H, W), bool), np.zeros((H, W), bool), np.zeros((H, W), bool))
        selection = self.selection(calques, sans)
        coupure = list(self.calques).index(persos.DERNIER_CALQUE_DESSOUS)
        for indice, grille in selection:
            if indice <= coupure:
                self._poser_calque(comp, indice, grille[r0:r1, c0:c1])
        if personnages or portage:
            for sprite in persos.lister(self, portage):
                bloc = persos.echantillonner(sprite, self.assets, (c0 * t, r0 * t, W, H), self.lignes * t)
                if bloc and sprite.genre == "ombre":
                    comp.assombrir(*bloc[:2])
                elif bloc:
                    zone, rgba, animee, indecis = bloc
                    comp.poser(zone, rgba, animee, len(self.calques), indecis)
        for indice, grille in selection:
            if indice > coupure:
                self._poser_calque(comp, indice, grille[r0:r1, c0:c1])
        y, x = haut - r0 * t, gauche - c0 * t
        coupe = np.s_[y:y + h, x:x + w]
        return Composition(comp.image[coupe], comp.proprio[coupe], comp.voile[coupe], comp.animee[coupe], comp.indecis[coupe],
                           comp.melange[coupe])

    def _poser_calque(self, comp, indice, grille):
        t = self.t
        for r, c in zip(*np.nonzero(grille)):
            tuile = self.tuile(grille[r, c])
            zone = np.s_[r * t:(r + 1) * t, c * t:(c + 1) * t]
            if tuile.opaque:
                comp.image[zone] = tuile.rgba[..., :comp.image.shape[2]]
                comp.proprio[zone], comp.voile[zone], comp.animee[zone], comp.indecis[zone] = indice, AUCUN, tuile.animee, False
                comp.melange[zone] = False
            else:
                comp.poser(zone, tuile.rgba, tuile.animee, indice, tuile=True)

    def pile(self, col, ligne):
        """Tuiles empilées en (colonne, ligne depuis le bas) : [(calque, tileset, id local, bits)]."""
        r, res = self.lignes - 1 - ligne, []
        for nom, grille in self.calques.items():
            gid = int(grille[r, col])
            if gid:
                ts = self.tileset(gid)
                bits = "".join(l for l, b in (("H", BIT_H), ("V", BIT_V), ("D", BIT_D)) if gid & b)
                res.append((nom, ts.nom, (gid & MASQUE_GID) - ts.premier, bits))
        return res


def ajouter_options_carte(p):
    p.add_argument("--rect", nargs=4, type=float, required=True, metavar=("X", "L", "W", "H"),
                   help="rectangle en tuiles, L = ligne du bas comptée depuis le bas de la carte")
    p.add_argument("--calques", type=lambda s: s.split(","), help="calques à garder, séparés par des virgules")
    p.add_argument("--sans", action="append", default=[], metavar="[CALQUE:]TILESET|CALQUE",
                   help="exclusion, répétable. Ex. toit-3:PM_Shadows, ou ombres-portees et ombres-peintes "
                        "pour comparer à Unity")
    p.add_argument("--personnages", action="store_true",
                   help="ajoute monstres, barres de vie, PNJ et joueur à leur départ, première image d'attente")
    p.add_argument("--portage", action="store_true",
                   help="--personnages, plus ce que le portage change : tri par profondeur et ombres rondes")
    p.add_argument("--tmx", type=Path, default=TMX)


def nom_rect(rect):
    return "_".join(f"{v:g}" for v in rect)


def couleur(s):
    if s == "transparent":
        return None
    if not re.fullmatch(r"#?[0-9a-fA-F]{6}", s):
        raise argparse.ArgumentTypeError("attendu : RRGGBB ou transparent")
    return tuple(bytes.fromhex(s.lstrip("#")))


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ajouter_options_carte(p)
    p.add_argument("--fond", type=couleur, default=(0, 0, 0), help="RRGGBB ou transparent (défaut : noir)")
    p.add_argument("--sortie", type=Path)
    o = p.parse_args(argv)
    try:
        comp = Carte(o.tmx).composer(o.rect, o.calques, o.sans, o.fond, o.personnages, o.portage)
    except (ErreurReference, OSError) as e:
        print(f"erreur : {e}", file=sys.stderr)
        return 2
    sortie = o.sortie or SORTIE / f"reference_{nom_rect(o.rect)}{'_portage' if o.portage else '_personnages' if o.personnages else ''}.png"
    sortie.parent.mkdir(parents=True, exist_ok=True)
    Image.fromarray(comp.image).save(sortie)
    print(f"{sortie} ({comp.image.shape[1]}x{comp.image.shape[0]}), {comp.animee.mean():.1%} de pixels animés")
    return 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

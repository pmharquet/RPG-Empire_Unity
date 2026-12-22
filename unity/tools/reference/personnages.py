"""Personnages à leur position de départ, dans l'ordre de dessin du jeu Java.

Main.render dessine, entre les calques deco-2 et deco-3 : les monstres (ordre du calque
« mob »), les PNJ, le joueur, puis les barres de vie des monstres. L'invite F, qui dépend de la
distance au joueur, n'est pas dessinée : il n'est à portée de personne au départ.
Positions en pixels de carte, axe vers le haut.

Le portage s'en écarte sur quatre points, ajoutés par `portage=True` et rien d'autre :
- un monstre né dans un obstacle a les pieds au centre de la tuile libre la plus proche (BUG-35) ;
- les personnages sont triés, les plus bas devant (BUG-22) ;
- une ombre ronde est posée sous chacun (CHOIX-03), telle que la dessine RpgGroundShadow.shader ;
- les positions sont alignées sur la grille de pixels. Les corps n'en changent pas, OpenGL les y
  aligne déjà ; les barres de vie, si, d'une fraction de pixel.
"""
import json
from dataclasses import dataclass, replace
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image

DONNEES = Path(__file__).resolve().parents[2] / "Assets/RpgEmpire/Data"
ECHELLE = 2
PILE = 1e-3  # en texels : plus près d'une limite que cela, le texel choisi dépend des arrondis du GPU
OMBRE_RONDE, OPACITE_OMBRE = (30, 16), 0.45  # GroundShadow : _PixelSize et _BaseColor
DERNIER_CALQUE_DESSOUS = "deco-2"
APPARITION = (8300, 2530)
RECHERCHE, JEU = 4, 0.02  # Monster.SpawnSearchRadius et Footprint.Slack, en tuiles

# Ordre de dessin de Main.render ; le sprite est posé par son coin bas gauche.
PNJ = {"Duc_Michel": (8520, 3240, "michel"), "Jean-Benoit": (1265, 1831, "jean-benoit"),
       "Damien": (750, 2550, "damien"), "Morgane": (1200, 3145, "morgane"), "Fostine": (900, 580, "fostine"),
       "Pierre": (5300, 4600, "PNJ01"), "Marie": (5700, 4250, "PNJ06"), "Jean": (8250, 2800, "PNJ15"),
       "Luc": (8400, 2350, "PNJ10"), "Paul": (7950, 2600, "PNJ04"), "Claude": (5350, 2400, "PNJ02"),
       "Gaspard": (6350, 3000, "PNJ13")}

# type : (planche, cellule, décalage x, décalage y, nombre d'images d'attente vers le bas)
MONSTRES = {"goblin": ("orc1/orc1_idle_full", 64, -30, -30, 4), "ogre": ("orc2/orc2_idle_full", 64, -30, -30, 4),
            "orc": ("orc3/orc3_idle_full", 64, -30, -30, 4), "lucas": ("lucas/lucas", 64, -30, -30, 2),
            "rabbit": ("rabbit/Rabbit_Brown_Idle", 128, -95, -80, 4),
            "rabbit-horned": ("rabbit-horned/Rabbit_Horned_Idle", 128, -95, -80, 4)}

# MobUI.java : image, décalage x, décalage y, largeur, hauteur. Monstre indemne : la jauge est pleine.
BARRES = (("UI/enemy_health.png", 8.25, 80, 52.5, 16.5), ("UI/enemy_health_bar.png", 24.125, 85, 31.5, 6))

# Corps, tenue, cheveux (Renderer.java) ; le chapeau est vide et les outils absents hors attaque.
JOUEUR = ("0bas_humn_v00", "1out/char_a_p1_1out_pfpn_v05", "4har/char_a_p1_4har_bob1_v11")


@dataclass(frozen=True)
class Sprite:
    nom: str
    planche: str   # relative à assets/
    cellule: tuple # taille dans la planche
    x: float       # coin bas gauche affiché
    y: float
    images: int = 1  # images d'attente : colonnes 0..n-1 de la ligne 0
    affiche: tuple = None  # taille affichée ; par défaut, cellule à l'échelle 2
    origine: tuple = (0, 0)  # position du personnage dans le jeu Java
    genre: str = "corps"     # corps, barre ou ombre

    @property
    def taille(self):
        return self.affiche or tuple(v * ECHELLE for v in self.cellule)


def lister(carte, portage=False):
    """Sprites dans l'ordre de dessin."""
    hauteur = carte.lignes * carte.t
    corps, barres = [], []
    for o in carte.objets["mob"]:
        planche, cellule, dx, dy, images = MONSTRES[o.get("name")]
        x, y = float(o.get("x")), hauteur - float(o.get("y"))
        corps.append(Sprite(o.get("name"), f"mobs/{planche}.png", (cellule, cellule), x + dx, y + dy, images, origine=(x, y)))
        for image, bx, by, w, h in BARRES:
            with Image.open(carte.assets / image) as im:
                barres.append(Sprite(o.get("name"), image, im.size, x + bx, y + by, affiche=(w, h), origine=(x, y), genre="barre"))
    corps += [Sprite(nom, f"PNJ/{image}.png", (48, 48), x, y, origine=(x, y)) for nom, (x, y, image) in PNJ.items()]
    base = "Player/Character_Base/char_a_p1/"
    corps += [Sprite("joueur", base + (p if "/" in p else f"char_a_p1_{p}") + ".png", (64, 64),
                     APPARITION[0] - 64, APPARITION[1] - 64, origine=APPARITION) for p in JOUEUR]
    if not portage:
        return corps + barres
    corps, barres = ([aligner(s) for s in degager(carte, liste)] for liste in (corps, barres))
    corps.sort(key=lambda s: -pieds(s)[1])  # Tri stable : à égalité, l'ordre du Java.
    ombres = {pieds(s): s for s in corps}
    l, h = OMBRE_RONDE
    ombres = [Sprite(s.nom, "", (l, h), x - l / 2, y - h / 2, affiche=(l, h), origine=s.origine, genre="ombre")
              for (x, y), s in ombres.items()]
    return ombres + corps + barres


def degager(carte, sprites):
    """Déplace les monstres nés dans un obstacle, comme Monster.cs : un pas de tuile touché par une forme est bloqué."""
    boites, res, vus = boites_des_monstres(), [], {}

    def libre(x, l):
        if (x, l) not in vus:
            formes, bornes = obstacles(carte)
            pres = (bornes[:, 0] < x + 1) & (bornes[:, 2] > x) & (bornes[:, 1] < l + 1) & (bornes[:, 3] > l)
            vus[x, l] = 0 <= x < carte.colonnes and 0 <= l < carte.lignes and not any(touche(formes[i], x, l) for i in np.flatnonzero(pres))
        return vus[x, l]

    for s in sprites:
        boite = boites.get(identifiant(s.nom))
        if boite:
            x, l = (v / carte.t for v in pieds(s))
            dx, dl = (v / 2 - JEU for v in boite)
            cases = [range(int(np.floor(c - d)), int(np.floor(c + d)) + 1) for c, d in ((x, dx), (l, dl))]
            if not all(libre(a, b) for a in cases[0] for b in cases[1]):
                loin = [max(0, int(np.ceil(d - 0.5))) for d in (dx, dl)]
                autour = [range(int(np.floor(c)) - RECHERCHE, int(np.floor(c)) + RECHERCHE + 1) for c in (x, l)]
                places = [(np.hypot(a + 0.5 - x, b + 0.5 - l), b, a) for b in autour[1] for a in autour[0]
                          if all(libre(a + i, b + j) for i in range(-loin[0], loin[0] + 1) for j in range(-loin[1], loin[1] + 1))]
                if places:
                    _, b, a = min(places)
                    ex, ey = (a + 0.5 - x) * carte.t, (b + 0.5 - l) * carte.t
                    s = replace(s, x=s.x + ex, y=s.y + ey, origine=(s.origine[0] + ex, s.origine[1] + ey))
        res.append(s)
    return res


@lru_cache(maxsize=1)
def boites_des_monstres():
    """Boîte au sol de chaque monstre du portage, en tuiles."""
    monstres = json.loads((DONNEES / "monsters.json").read_text(encoding="utf-8"))["monsters"]
    return {m["id"]: (m["boxWidth"], m["boxHeight"]) for m in monstres}


@lru_cache(maxsize=4)
def obstacles(carte):
    """Formes du calque « collision », en tuiles, L vers le haut : [(genre, x0, l0, x1, l1, points)] et leurs bornes."""
    res = []
    for o in carte.objets["collision"]:
        x, y, w, h = (float(o.get(c, 0)) / carte.t for c in ("x", "y", "width", "height"))
        polygone = o.find("polygon")
        if polygone is not None:
            points = np.array([[float(v) for v in p.split(",")] for p in polygone.get("points").split()]) / carte.t
            points = np.stack([x + points[:, 0], carte.lignes - y - points[:, 1]], axis=1)
            res.append(("polygone", *points.min(axis=0), *points.max(axis=0), points))
        elif w > 0 and h > 0:
            res.append(("ellipse" if o.find("ellipse") is not None else "rectangle",
                        x, carte.lignes - y - h, x + w, carte.lignes - y, None))
    return res, np.array([f[1:5] for f in res])


def touche(forme, x, l):
    """Vrai si la forme empiète sur la tuile (x, l). Un simple contact ne compte pas."""
    genre, x0, l0, x1, l1, points = forme
    if min(x1, x + 1) - max(x0, x) <= 1e-9 or min(l1, l + 1) - max(l0, l) <= 1e-9:
        return False
    if genre == "ellipse":
        cx, cl = (x0 + x1) / 2, (l0 + l1) / 2
        return ((np.clip(cx, x, x + 1) - cx) / (x1 - cx)) ** 2 + ((np.clip(cl, l, l + 1) - cl) / (l1 - cl)) ** 2 < 1 - 1e-9
    if genre == "polygone":
        reste = list(points)
        for axe, borne, sens in ((0, x, 1), (0, x + 1, -1), (1, l, 1), (1, l + 1, -1)):  # Sutherland-Hodgman
            coupe = []
            for p, q in zip(reste, reste[1:] + reste[:1]):
                dp, dq = (p[axe] - borne) * sens, (q[axe] - borne) * sens
                if dp >= 0:
                    coupe.append(p)
                if dp * dq < 0:
                    coupe.append(p + (q - p) * dp / (dp - dq))
            reste = coupe
        if len(reste) < 3:
            return False
        a = np.array(reste)
        return abs((a[:, 0] * np.roll(a[:, 1], -1) - a[:, 1] * np.roll(a[:, 0], -1)).sum()) / 2 > 1e-9
    return True


def identifiant(nom):
    """Identifiant du personnage dans les données du portage."""
    return "player" if nom == "joueur" else nom.lower().replace("_", "-")


@lru_cache(maxsize=1)
def decalages_des_pieds():
    donnees = json.loads((DONNEES / "animations.json").read_text(encoding="utf-8"))["characters"]
    # En tuiles, arrondi à 6 décimales : le pixel est entier.
    return {c["id"]: tuple(round(v * 48) for v in c["feetOffset"]) for c in donnees}


def aligner(sprite):
    dx, dy = (np.floor(v + 0.5) - v for v in sprite.origine)
    return replace(sprite, x=sprite.x + dx, y=sprite.y + dy, origine=(sprite.origine[0] + dx, sprite.origine[1] + dy))


def pieds(sprite):
    return tuple(v + d for v, d in zip(sprite.origine, decalages_des_pieds()[identifiant(sprite.nom)]))


def opacite_ombre():
    """Opacité de l'ombre ronde, ligne par ligne : ellipse, contour d'un pixel à moitié (RpgGroundShadow.shader)."""
    taille = np.array(OMBRE_RONDE)
    x, y = np.meshgrid(*(np.arange(n) + 0.5 - n / 2 for n in taille))
    dehors, dedans = ((x / (l / 2 - r)) ** 2 + (y / (h / 2 - r)) ** 2 for r in (0, 1) for l, h in [taille])
    return np.where(dehors > 1, 0, np.where(dedans > 1, OPACITE_OMBRE / 2, OPACITE_OMBRE))


@lru_cache(maxsize=None)
def images_attente(chemin, cellule, nombre):
    l, h = cellule
    with Image.open(chemin) as im:
        px = np.asarray(im.convert("RGBA").crop((0, 0, l * nombre, h)))
    images = [px[:, i * l:(i + 1) * l].copy() for i in range(nombre)]
    for image in images:
        image[image[..., 3] == 0] = 0
    animee = np.zeros((h, l), bool)
    for image in images[1:]:
        animee |= (image != images[0]).any(axis=2)
    return images[0], animee


def echantillonner(sprite, assets, zone, hauteur_carte):
    """Partie visible du sprite dans zone = (gauche, haut, largeur, hauteur) en pixels, y vers le bas.

    Renvoie (tranches dans la zone, rgba, animee, indecis) ou None. Un pixel prend le texel sous son
    centre, comme le filtre Nearest d'OpenGL : la position peut être fractionnaire.

    `indecis` : une barre de vie est agrandie 1,5 fois, et le centre de certains pixels tombe pile entre
    deux texels. Le GPU tranche alors sur des arrondis : dans le vrai jeu, deux barres identiques à des
    hauteurs différentes n'ont pas les mêmes pixels. Aucune des deux valeurs n'est la bonne.
    """
    gauche, haut, largeur, hauteur = zone
    (cw, ch), (aw, ah) = sprite.cellule, sprite.taille
    if sprite.genre == "ombre":
        rgba, animee = opacite_ombre(), np.zeros((ch, cw), bool)
    else:
        rgba, animee = images_attente(assets / sprite.planche, sprite.cellule, sprite.images)
    haut_sprite = hauteur_carte - sprite.y - ah
    lignes = (np.arange(hauteur) + haut + 0.5 - haut_sprite) * ch / ah
    colonnes = (np.arange(largeur) + gauche + 0.5 - sprite.x) * cw / aw
    marge = PILE if sprite.genre == "barre" else 0
    ys, xs = (np.flatnonzero((v >= -marge) & (v < n + marge)) for v, n in ((lignes, ch), (colonnes, cw)))
    if not xs.size or not ys.size:
        return None

    def lire(image, dy=0, dx=0):
        l, c = np.floor(lignes[ys] + dy).astype(int), np.floor(colonnes[xs] + dx).astype(int)
        res = image[np.ix_(l.clip(0, ch - 1), c.clip(0, cw - 1))]
        res[(l < 0) | (l >= ch)] = 0
        res[:, (c < 0) | (c >= cw)] = 0
        return res

    pixels, indecis = lire(rgba), np.zeros((ys.size, xs.size), bool)
    if marge:
        for dy in (-marge, marge):
            for dx in (-marge, marge):
                indecis |= (lire(rgba, dy, dx) != pixels).any(axis=2)
    return np.s_[ys[0]:ys[-1] + 1, xs[0]:xs[-1] + 1], pixels, lire(animee), indecis

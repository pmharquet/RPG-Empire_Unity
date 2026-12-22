"""Ombre attendue des objets dressés (arbres, tonneaux, râteliers, cheminées) : la silhouette de leur dessin.

Les objets sont lus dans objets.json, leur dessin sur la carte et le niveau de leur pied dans le relevé. Rien n'est
repris des volumes d'ombre d'Unity.
"""
from dataclasses import dataclass, replace

import numpy as np

from carte import PEINTES, PORTEES

OBJETS = "unity/Assets/RpgEmpire/Data/tiles/toits-decors/objets.json"
T = 48
PAS = 4
OPAQUE = 128  # alpha à partir duquel un pixel du dessin arrête le soleil

# Sans ombre, voulu, sur décision : petites plantes, comme sur la capture de référence, barrières, rochers plats, rondins,
# troncs couchés et feux de camp. Les autres petits objets (sacs, caisses fermées, bancs, tabourets) ont une ombre courte.
MOTIFS_SANS_OMBRE = ("champignon", "feu-de-camp", "feu-de-camp-marmite", "fleur-bleue", "fleur-bleue-2", "fleur-bleue-2-rouge",
                     "fleur-bleue-rouge", "herbes", "herbes-2", "herbes-2-rouge", "herbes-rouge", "rocher-plat", "rondin",
                     "tronc-couche")
DEBOUT, SUR_UN_TOIT = "debout", "toit"  # poses d'objets.json jugées ; la seconde : cheminées et lucarnes
FUMEE = "fumée"  # partie d'une cheminée qui ne doit pas avoir d'ombre
TUILES_SANS_OMBRE = {
    "Decoration_Vegetation": (72, 78, 84, 90, 96, 102, 108, 114, 120, 126, 132, 138, 156, 162, 168, 174, 177, 180, 186, 189),
    "Fantasy_Chimney": (0, 2, 4, 6, 12, 14, 16, 18),  # la fumée ; la cheminée dessous a une ombre
    "Fantasy_Outside_B": (152, 153, 168, 169, 184, 185, 200, 201, 216, 217, 232, 233, 248),
    "Fantasy_Outside_D": (158, 159, 174, 175, 206, 207),
    "Fantasy_Outside_D_Red": (206,),
}


@dataclass
class Objet:
    """Dessin debout dans le plan z, ou dans un plan entre z et z + jeu, dont le coin bas gauche est en (x0, ligne l0)."""
    nom: str
    x0: int
    l0: int
    z: float
    dessin: np.ndarray  # (h, w) bool : arrête le soleil
    sur: np.ndarray     # (h, w) bool : faux là où un autre dessin cache l'objet
    jeu: float = 0
    pose: str = DEBOUT


def poses(carte, motif, grilles):
    """Pour chaque pose du motif : (pose, [(zone du dessin, [(calque, rang, colonne, gid)] posés là)])."""
    noms = {ts.nom: ts.premier for ts in carte.tilesets}
    cases = [(c["dx"], c["dy"], {noms[t.split(":")[0]] + int(t.split(":")[1]) for t in c["tuiles"]}) for c in motif["tuiles"]]
    for o in motif["occurrences"]:
        res = []
        for dx, dy, gids in cases:
            dx = motif["largeur"] - 1 - dx if o.get("miroir") else dx
            x, y = o["x"] + dx, o["y"] + dy
            res.append((np.s_[dy * T:(dy + 1) * T, dx * T:(dx + 1) * T],
                        [(nom, y, x, g[y, x]) for nom, g in grilles.items()
                         if 0 <= y < g.shape[0] and 0 <= x < g.shape[1] and int(g[y, x]) & 0x07FFFFFF in gids]))
        yield o, res


def tuiles_sans_ombre(carte):
    return [ts.premier + i for ts in carte.tilesets for i in TUILES_SANS_OMBRE.get(ts.nom, ())]


def sans_ombre(carte, donnees):
    """{calque: tuiles qui ne portent exprès aucune ombre}, en lignes depuis le bas."""
    voulus = {nom: np.isin(grille & 0x07FFFFFF, tuiles_sans_ombre(carte)) for nom, grille in carte.calques.items()}
    for motif in donnees["objets"]:
        if motif["id"] in MOTIFS_SANS_OMBRE:
            for _, cases in poses(carte, motif, carte.calques):
                for _, posees in cases:
                    for nom, y, x, _ in posees:
                        voulus[nom][y, x] = True
    return {nom: masque[::-1] for nom, masque in voulus.items()}


def couches(carte, donnees):
    """{calque: cases d'un objet couché, par ligne depuis le bas}. Son dessus n'est pas le sol : abreuvoir, tronc."""
    grilles = {list(carte.calques)[i]: grille for i, grille in carte.selection(None, (PORTEES, PEINTES))}
    pris = {nom: np.zeros(grille.shape, bool) for nom, grille in grilles.items()}
    for motif in donnees["objets"]:
        if motif["pose"] == "couche":
            for _, cases in poses(carte, motif, grilles):
                for _, posees in cases:
                    for nom, y, x, _ in posees:
                        pris[nom][y, x] = True
    return {nom: masque[::-1] for nom, masque in pris.items()}


def lire(carte, donnees, supports, rect):
    """(objets dont l'ombre peut tomber dans le cadre, cases qu'ils occupent par calque, cheminées et lucarnes du cadre
    sans toit connu).

    `supports[pose](x0, x1, ligne)` donne les hauteurs, la plus basse et la plus haute, de ce qui porte un pied dessiné là.
    """
    gauche, bas, largeur, hauteur = rect
    grilles = {list(carte.calques)[i]: grille for i, grille in carte.selection(None, (PORTEES, PEINTES))}
    pris = {nom: np.zeros(grille.shape, bool) for nom, grille in grilles.items()}
    res, sans_toit, muettes = [], [], tuiles_sans_ombre(carte)
    for motif in donnees["objets"]:
        if motif["pose"] not in supports or motif["id"] in MOTIFS_SANS_OMBRE:
            continue
        w, h = motif["largeur"], motif["hauteur"]
        for o, cases in poses(carte, motif, grilles):
            l0 = o["ligne"] + motif["lignePieds"] - h + 1
            # Une ombre va au plus à la moitié de sa chute, vers la droite, sur les mêmes lignes.
            if not (gauche - w - h < o["x"] < gauche + largeur and bas - h < l0 < bas + hauteur):
                continue
            pied = o["ligne"] + motif["piedsPx"] / T
            bas_du_pied, haut_du_pied = supports[motif["pose"]](o["x"], o["x"] + w, pied)
            if np.isnan(haut_du_pied):
                if motif["pose"] == SUR_UN_TOIT and o["x"] + w > gauche:
                    sans_toit.append({"objet": motif["id"], "colonne": o["x"], "ligne": o["ligne"]})
                continue
            dessin, fumee, sur = np.zeros((h * T, w * T), bool), np.zeros((h * T, w * T), bool), np.ones((h * T, w * T), bool)
            for zone, posees in cases:
                sur[zone] = bool(posees)
                for nom, y, x, gid in posees:
                    partie = fumee if int(gid) & 0x07FFFFFF in muettes else dessin
                    partie[zone] |= carte.tuile(gid).rgba[..., 3] >= OPAQUE
                    pris[nom][y, x] = True
            res.append(Objet(motif["id"], o["x"], l0, pied - haut_du_pied, dessin, sur, haut_du_pied - bas_du_pied, motif["pose"]))
            if motif["pose"] == SUR_UN_TOIT and fumee.any():
                res.append(replace(res[-1], dessin=fumee, pose=FUMEE))
    return res, {nom: masque[::-1] for nom, masque in pris.items()}, sans_toit


def ombre(objet, scene, dx=0.5):
    """(zone de l'image, ombre attendue, ombre possible) de l'objet sur les surfaces connues, ou None hors du cadre.

    Un point du dessin et son ombre restent sur la même ligne d'écran : elle glisse de dx par unité de chute.
    """
    h, w = objet.dessin.shape
    portee = dx * (objet.l0 + h / T - objet.z + 2)  # jusqu'à deux niveaux sous le sol
    zone = scene._zone(objet.x0, objet.x0 + w / T + max(0, portee), objet.l0, objet.l0 + h / T)
    if not scene.x[zone].size:
        return None
    x, l, y = scene.x[zone], scene.l[zone], scene.hauteur[zone]
    rang = np.floor((objet.l0 + h / T - l) * T).astype(int)
    lignes, rang = (rang >= 0) & (rang < h) & (scene.genre[zone] != 0), rang.clip(0, h - 1)
    attendue, possible = lignes.copy(), np.zeros_like(lignes)
    # Un plan tous les PAS pixels d'ombre : attendue ce que tous ombrent, possible ce qu'un seul ombre.
    for z in np.linspace(objet.z, objet.z + objet.jeu, 1 + int(np.ceil(objet.jeu * abs(dx) * T / PAS))):
        chute = np.nan_to_num(l - y - z, nan=-1)
        col = np.floor((x - dx * chute - objet.x0) * T).astype(int)
        dedans, col = lignes & (chute > 0) & (col >= 0) & (col < w), col.clip(0, w - 1)
        attendue &= dedans & objet.dessin[rang, col]
        possible |= dedans & (objet.dessin | ~objet.sur)[rang, col]
    return zone, attendue, possible

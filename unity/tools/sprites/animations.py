"""Décrit, mesure et recadre les personnages et petits objets du monde. Produit :
- unity/Assets/RpgEmpire/Data/animations.json ;
- un atlas par personnage dans unity/Assets/RpgEmpire/Content/Sprites/Characters/Textures/.

    python unity/tools/sprites/animations.py generer    # écrit le JSON et les atlas
    python unity/tools/sprites/animations.py verifier   # échoue s'ils ne sont plus à jour ou diffèrent du Java
    python unity/tools/sprites/animations.py rapport    # affiche les mesures et la mémoire

Dépendances : Python 3.9+, Pillow, NumPy, SciPy. Résultat déterministe.

Conventions du JSON :
- `cells` : cellules [ligne, colonne] de la planche d'origine, ligne 0 en haut ;
- `frames` : numéros des mêmes images dans l'atlas, de gauche à droite puis de haut en bas ;
- atlas : grille de `columns` colonnes ; chaque calque y occupe un bloc commençant à la ligne
  `layers[calque]`, et une image a le même numéro dans tous les blocs ;
- `cell` : taille [largeur, hauteur] d'une case, en pixels d'art, marge transparente de 1 px comprise ;
- `pivot` : pieds en pixels d'art depuis le coin BAS gauche de la case ;
- `height` : hauteur au repos au-dessus des pieds, en pixels d'art ;
- `feetOffset` : des pieds par rapport à la position Java, en tuiles, axe vers le haut ;
- calque `flat` : posé à plat, trié comme le reste du personnage, toujours le premier ;
- calque `ground` : posé à plat aussi, mais il fait partie du sol et passe sous les personnages et leurs ombres.
"""
import json
import math
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage

RACINE = Path(__file__).resolve().parents[3]
ASSETS = RACINE / "assets"
JAVA = RACINE / "core/src/main/java/com/empire/rpg"
SORTIE = RACINE / "unity/Assets/RpgEmpire/Data/animations.json"
ATLAS = RACINE / "unity/Assets/RpgEmpire/Content/Sprites/Characters/Textures"

PIXELS_PAR_UNITE = 48
ECHELLE = 2
SEUIL_ALPHA = 128  # même seuil que l'alpha clip du matériau (0,5)
TAILLE_MAX = 2048
DIRECTIONS = ("down", "up", "left", "right")
CALQUES_A_PLAT = ("ground", "flat")
CALQUES = (*CALQUES_A_PLAT, "body", "outfit", "hair", "hat", "tool1", "tool2")
HAUTEUR_PIEDS = 4  # lignes opaques du bas retenues pour centrer les pieds

MONSTRES_JAVA = {"goblin": "Goblin", "ogre": "Ogre", "orc": "Orc", "lucas": "Lucas",
                 "rabbit": "Rabbit", "rabbit-horned": "RabbitHorned"}
SANS_JAVA = {"hurt", "death"}  # clips des orcs ajoutés par le portage
# Écart voulu : {(monstre, clip): (colonnes du Java, colonnes corrigées)}. Foulée sautée de Lucas (BUG-34).
CORRECTIONS = {("lucas", "run"): ([0, 1, 3, 3, 4, 5], [0, 1, 2, 3, 4, 5])}

COULEUR_OMBRE = (24, 24, 24)
# Ombre peinte sous les foulées en l'air, dans la course seulement : {planche: cellules attendues}.
OMBRES_PEINTES = {
    "lucas": {(ligne, colonne) for ligne in range(4, 8) for colonne in (2, 5)},
    "player-p1-body": {(ligne, colonne) for ligne in range(4, 8) for colonne in (6, 7)},
    "player-p1-outfit": {(ligne, colonne) for ligne in range(4, 8) for colonne in (6, 7)},
}


def opaque(image):
    """RGBA à alpha franc. Élimine au passage l'ombre translucide des orcs (alpha 89)."""
    pixels = np.array(image.convert("RGBA"))
    visible = pixels[..., 3] >= SEUIL_ALPHA
    pixels[visible, 3] = 255
    pixels[~visible] = 0
    return pixels


def ombre_peinte(zone):
    """Masque de l'ombre : tache détachée du corps, d'une seule couleur, sur 3 lignes au plus tout en bas."""
    visible = zone[..., 3] > 0
    bas = np.nonzero(visible.any(1))[0].max()
    taches, nombre = ndimage.label(visible, np.ones((3, 3)))
    masque = np.zeros_like(visible)
    for i in range(1, nombre + 1):
        tache = taches == i
        lignes = np.nonzero(tache.any(1))[0]
        if nombre > 1 and lignes.min() > bas - 3 and lignes.max() == bas \
                and (zone[tache][:, :3] == COULEUR_OMBRE).all():
            masque |= tache
    return masque


class Catalogue:
    def __init__(self):
        self.planches = {}
        self.pixels = {}
        self.cellules = {}
        self.personnages = []

    def planche(self, identifiant, source, cellule):
        self.pixels[identifiant] = pixels = lire(source)
        hauteur, largeur = pixels.shape[:2]
        self.planches[identifiant] = {"id": identifiant, "source": source, "width": largeur, "height": hauteur,
                                      "cellSize": cellule}
        return identifiant

    def cellule(self, identifiant, ligne, colonne):
        """Cellule d'origine, sans son ombre peinte."""
        cle = (identifiant, ligne, colonne)
        if cle not in self.cellules:
            c = self.planches[identifiant]["cellSize"]
            zone = self.pixels[identifiant][ligne * c:(ligne + 1) * c, colonne * c:(colonne + 1) * c].copy()
            if zone.shape != (c, c, 4) or not zone.any():
                raise SystemExit(f"{identifiant} : cellule ({ligne}, {colonne}) vide ou hors de la planche")
            masque = ombre_peinte(zone)
            if masque.any() != ((ligne, colonne) in OMBRES_PEINTES.get(identifiant, ())):
                raise SystemExit(f"{identifiant} : ombre peinte inattendue ou absente en ({ligne}, {colonne})")
            zone[masque] = 0
            self.cellules[cle] = zone
        return self.cellules[cle]


def lire(source):
    with Image.open(ASSETS / source) as image:
        return opaque(image)


def clip(identifiant, boucle, durees, planches, lignes, colonnes):
    if len(durees) != len(colonnes):
        raise SystemExit(f"{identifiant} : {len(durees)} durées pour {len(colonnes)} cellules")
    return {
        "id": identifiant,
        "loop": boucle,
        "durations": durees,
        "sheets": planches,
        "cells": {d: [[lignes[d], c] for c in colonnes] for d in DIRECTIONS if d in lignes},
    }


# --- Joueur (JOU-14 à JOU-20) -------------------------------------------------------------------

def joueur(cat):
    dossiers = {"p1": "Character_Base", "pONE1": "Combat_One", "pONE3": "Combat_One",
                "pPOL3": "Combat_Pol", "pBOW3": "Combat_Bow"}
    base = {"body": "0bas_humn_v00", "outfit": "1out_pfpn_v05", "hair": "4har_bob1_v11"}
    epee = {"tool1": "6tla_sw01_v01", "tool2": "7tlb_sh01_v01"}

    def page(nom, outils=None):
        planches = {}
        for calque, fichier in {**base, **(outils or {})}.items():
            sous_dossier = "" if calque == "body" else fichier[:4] + "/"
            planches[calque] = cat.planche(
                f"player-{nom[1:].lower() if nom != 'p1' else 'p1'}-{calque}",
                f"Player/{dossiers[nom]}/char_a_{nom}/{sous_dossier}char_a_{nom}_{fichier}.png", 64)
        return planches

    p1, one1, one3 = page("p1"), page("pONE1", epee), page("pONE3", epee)
    pol3 = page("pPOL3", {"tool1": "6tla_hb01_v01"})
    bow3 = page("pBOW3", {"tool1": "6tla_bo02_v01", "tool2": "7tlb_qv01_v01"})

    hautes = {"up": 1, "down": 0, "left": 3, "right": 2}
    basses = {"up": 5, "down": 4, "left": 7, "right": 6}
    return {
        "id": "player", "kind": "player", "restartOnTurn": True,
        # Position Java = centre de la cellule (JOU-03).
        "_origine": lambda c: (c * ECHELLE / 2, c * ECHELLE / 2),
        "clips": [
            clip("idle", True, [1.0], p1, hautes, [0]),
            clip("walk", True, [0.135] * 6, p1, basses, [0, 1, 2, 3, 4, 5]),
            clip("run", True, [0.08, 0.055, 0.115, 0.08, 0.055, 0.115], p1, basses, [0, 1, 6, 3, 4, 7]),
            clip("ONE_SLASH1", False, [0.075] * 4, one3, hautes, [0, 1, 2, 3]),
            clip("ONE_SLASH2", False, [0.075] * 4, one3, hautes, [4, 5, 6, 7]),
            clip("ONE_DODGE", False, [1.0], one1, hautes, [4]),
            clip("POL_SLASH1", False, [0.075] * 4, pol3, hautes, [0, 1, 2, 3]),
            clip("BOW_SHOOT1", False, [0.18, 0.1, 0.1, 0.1, 0.4, 0.05, 0.05, 0.1], bow3, basses, list(range(8))),
        ],
    }


# --- Monstres (MOB-03 à MOB-07) -----------------------------------------------------------------

def monstre(identifiant, decalage, clips):
    # Position Java = coin bas gauche du dessin moins le décalage (MOB-03).
    return {"id": identifiant, "kind": "monster", "restartOnTurn": False,
            "_origine": lambda c: (-decalage[0], -decalage[1]), "clips": clips}


def orc(cat, identifiant, dossier):
    lignes = {"down": 0, "up": 1, "left": 2, "right": 3}

    def planche(action):
        return {"body": cat.planche(f"{identifiant}-{action}", f"mobs/{dossier}/{dossier}_{action}_full.png", 64)}

    return monstre(identifiant, (-30, -30), [
        clip("idle", True, [0.1] * 4, planche("idle"), lignes, list(range(4))),
        clip("run", True, [0.05] * 8, planche("run"), lignes, list(range(8))),
        clip("attack", True, [0.05] * 8, planche("attack"), lignes, list(range(8))),
        # Absents du jeu Java : planches complètes, durées choisies pour le portage.
        clip("hurt", False, [0.05] * 6, planche("hurt"), lignes, list(range(6))),
        clip("death", False, [0.1] * 8, planche("death"), lignes, list(range(8))),
    ])


def lucas(cat):
    planche = {"body": cat.planche("lucas", "mobs/lucas/lucas.png", 64)}
    hautes = {"down": 0, "up": 1, "right": 2, "left": 3}
    basses = {"down": 4, "up": 5, "right": 6, "left": 7}
    return monstre("lucas", (-30, -30), [
        clip("idle", True, [0.5] * 2, planche, hautes, [0, 1]),
        # Le Java enchaîne 0,1,3,3,4,5 (Lucas.java:92-103) : la foulée de la colonne 2 est sautée et
        # la 3 affichée deux fois. Corrigé (BUG-34).
        clip("run", True, [0.083] * 6, planche, basses, [0, 1, 2, 3, 4, 5]),
        clip("attack", True, [0.083] * 6, planche, hautes, [2, 3, 4, 5, 6, 7]),
    ])


def lapin(cat, identifiant, dossier, prefixe):
    lignes = {"down": 0, "left": 1, "right": 2, "up": 3}

    def planche(action, fichier):
        return {"body": cat.planche(f"{identifiant}-{action}", f"mobs/{dossier}/{prefixe}_{fichier}.png", 128)}

    return monstre(identifiant, (-95, -80), [
        clip("idle", True, [0.1] * 4, planche("idle", "Idle"), lignes, list(range(4))),
        clip("run", True, [0.05] * 6, planche("run", "Move"), lignes, list(range(6))),
    ])


# --- PNJ (PNJ-01) -------------------------------------------------------------------------------

PIEDS_PNJ = (32, 44)  # depuis le haut gauche : pieds de npcs.json, au coin du dessin Java + (64, 8) px

PNJ = {"duc-michel": "michel", "jean-benoit": "jean-benoit", "damien": "damien", "morgane": "morgane",
       "fostine": "fostine", "pierre": "PNJ01", "marie": "PNJ06", "jean": "PNJ15", "luc": "PNJ10",
       "paul": "PNJ04", "claude": "PNJ02", "gaspard": "PNJ13"}


def pnj(cat, identifiant, fichier):
    planche = {"body": cat.planche(f"npc-{identifiant}", f"PNJ/{fichier}.png", 48)}
    return {"id": identifiant, "kind": "npc", "restartOnTurn": False,
            "_origine": lambda c: (0, 0), "_pivot": PIEDS_PNJ,
            "clips": [clip("idle", True, [1.0], planche, {"down": 0}, [0])]}


# --- Petits objets du monde ---------------------------------------------------------------------

def objet(identifiant, source, clips, pivot, echelle=ECHELLE, eclaire=True):
    """clips : {nom: {calque: {direction: image}}}, images toutes de même taille ; pivot depuis le haut gauche."""
    return {"id": identifiant, "kind": "object", "restartOnTurn": False, "lit": eclaire, "scale": echelle,
            "source": source, "_pivot": pivot,
            "clips": [{"id": nom, "loop": True, "durations": [1.0], "_images": calques}
                      for nom, calques in clips.items()]}


def fleche():
    """Flèche en vol, à plat, pivot au milieu. La planche n'a en taille réelle que la gauche et le bas."""
    source = "Player/Combat_Bow/weapon_sprites/aro_comn_v01.png"
    planche = lire(source)
    gauche, bas = planche[16:32, 48:64], planche[0:16, 96:112]

    def centrer(image):
        g, h, d, b = emprise(image)
        case = np.zeros((18, 18, 4), np.uint8)
        y, x = (18 - (b - h)) // 2, (18 - (d - g)) // 2
        case[y:y + b - h, x:x + d - g] = image[h:b, g:d]
        return case

    images = {"down": bas, "up": bas[::-1], "left": gauche, "right": gauche[:, ::-1]}
    return objet("arrow", source, {"idle": {"flat": {d: centrer(i) for d, i in images.items()}}}, (8.5, 9))


def herbe():
    """Plant de fougère sur sa motte (tuile 55) ; cueilli, il reste la motte (53). Aucune des deux n'est sur la carte."""
    source = "Spritesheets/Fantasy_Outside_C.png"
    planche = lire(source)

    def tuile(numero):
        ligne, colonne = divmod(numero, 16)
        return planche[ligne * 48:ligne * 48 + 48, colonne * 48:colonne * 48 + 48]

    motte, plant = tuile(53), tuile(55).copy()
    plant[(plant == motte).all(2)] = 0  # ne garde debout que ce qui s'ajoute à la motte
    sol = {"ground": {"down": motte}}
    return objet("healing-herb", source, {"idle": {**sol, "body": {"down": plant}}, "picked": sol}, (24.5, 23))


def icone(identifiant, source, echelle):
    image = lire(source)
    hauteur, largeur = image.shape[:2]
    return objet(identifiant, source, {"idle": {"body": {"down": image}}}, (largeur / 2, hauteur), echelle, False)


def barre_de_vie(identifiant, source, repetitions=1):
    """Barre des monstres (MOB-22), origine en bas à gauche, à plat pour garder un niveau de profondeur constant.
    Échelle 1,5 du Java : sur une position calée au pixel, un tiers des centres de pixel tomberait entre deux
    pixels d'art, d'où le sixième de décalage."""
    image = np.repeat(lire(source), repetitions, axis=1)
    pivot = (1 / 6, image.shape[0] - 1 / 6)
    return objet(identifiant, source, {"idle": {"flat": {"down": image}}}, pivot, 1.5, False)


# --- Mesures ------------------------------------------------------------------------------------

def emprise(zone):
    lignes, colonnes = np.nonzero(zone[..., 3])
    return [int(colonnes.min()), int(lignes.min()), int(colonnes.max()) + 1, int(lignes.max()) + 1]


def union(emprises):
    e = list(emprises)
    return [min(x[0] for x in e), min(x[1] for x in e), max(x[2] for x in e), max(x[3] for x in e)]


def pieds(zone):
    """Milieu et bas des dernières lignes opaques, depuis le coin haut gauche."""
    bas = emprise(zone)[3]
    gauche, _, droite, _ = emprise(zone[bas - HAUTEUR_PIEDS:bas])
    return (gauche + droite) / 2, bas


def mesurer_pieds(images):
    """Pieds d'un personnage au repos, depuis le coin haut gauche de la cellule.

    Profils seulement pour x : de face, l'arme des orcs descend à côté des pieds. Pour y, le bas le
    plus haut des quatre directions évite qu'il flotte à l'arrêt ; ce qui dépasse est rabattu au sol.
    """
    mesures = {d: pieds(suite[0][1]) for d, suite in images.items()}
    cotes = [mesures[d][0] for d in ("left", "right") if d in mesures] or [mesures["down"][0]]
    return round(sum(cotes) / len(cotes) * 2) / 2, min(bas for _, bas in mesures.values())


def images_du_clip(cat, c):
    """{calque: {direction: [(clé, image)]}} ; la clé identifie l'image, quel que soit le calque."""
    if "_images" in c:
        return {calque: {d: [((c["id"], d), image)] for d, image in par_direction.items()}
                for calque, par_direction in c.pop("_images").items()}
    planche = c["sheets"]["body"]
    return {calque: {d: [((planche, *k), cat.cellule(identifiant, *k)) for k in cellules]
                     for d, cellules in c["cells"].items()}
            for calque, identifiant in c["sheets"].items()}


def mesurer_planches(cat, c, images):
    for calque, identifiant in c.get("sheets", {}).items():
        infos = cat.planches[identifiant]
        boites = [emprise(i) for suite in images[calque].values() for _, i in suite]
        infos["bounds"] = union(boites + ([infos["bounds"]] if "bounds" in infos else []))
        if calque == "body":
            bas = [b[3] for b in boites] + infos.get("feetRange", [])
            infos["feetRange"] = [min(bas), max(bas)]


def convertir(cat, perso):
    """Recadre et empaquette un personnage ; complète sa description et renvoie son atlas."""
    images = [images_du_clip(cat, c) for c in perso["clips"]]
    tout = [image for clip_ in images for calque in clip_.values() for suite in calque.values() for _, image in suite]
    if len({i.shape for i in tout}) != 1:
        raise SystemExit(f"{perso['id']} : tailles de cellule différentes")
    taille = tout[0].shape[0]
    pied_x, pied_y = perso.pop("_pivot", None) or mesurer_pieds(images[0]["body"])
    gauche, haut, droite, bas = union(emprise(i) for i in tout)
    largeur, hauteur = droite - gauche + 2, max(bas, int(pied_y)) - haut + 2

    # Les clips aux calques les plus nombreux d'abord : les blocs des outils restent courts.
    numeros, derniers = {}, {}
    for clip_ in sorted(images, key=len, reverse=True):
        for calque, par_direction in clip_.items():
            for suite in par_direction.values():
                for cle, _ in suite:
                    derniers[calque] = max(derniers.get(calque, 0), numeros.setdefault(cle, len(numeros)))

    def lignes(colonnes):
        return {k: derniers[k] // colonnes + 1 for k in CALQUES if k in derniers}

    def cout(colonnes):
        l, h = colonnes * largeur, sum(lignes(colonnes).values()) * hauteur
        return max(l, h) > TAILLE_MAX, l * h, abs(l - h)

    colonnes = min(range(1, len(numeros) + 1), key=cout)
    if cout(colonnes)[0]:
        raise SystemExit(f"{perso['id']} : atlas trop grand")
    blocs, total = {}, 0
    for calque, nombre in lignes(colonnes).items():
        blocs[calque] = total
        total += nombre

    atlas = np.zeros((total * hauteur, colonnes * largeur, 4), np.uint8)
    for clip_ in images:
        for calque, par_direction in clip_.items():
            for suite in par_direction.values():
                for cle, image in suite:
                    y = (blocs[calque] + numeros[cle] // colonnes) * hauteur + 1
                    x = numeros[cle] % colonnes * largeur + 1
                    atlas[y:y + bas - haut, x:x + droite - gauche] = image[haut:bas, gauche:droite]

    clips = perso.pop("clips")
    for c, clip_ in zip(clips, images):
        mesurer_planches(cat, c, clip_)
        c["layers"] = [k for k in CALQUES if k in clip_]
        c["frames"] = {d: [numeros[cle] for cle, _ in suite] for d, suite in next(iter(clip_.values())).items()}

    echelle = perso.setdefault("scale", ECHELLE)
    perso.setdefault("lit", True)
    decalage = [0.0, 0.0]
    if "_origine" in perso:
        origine = perso.pop("_origine")(taille)
        decalage = [round((pied_x * echelle - origine[0]) / PIXELS_PAR_UNITE, 6),
                    round(((taille - pied_y) * echelle - origine[1]) / PIXELS_PAR_UNITE, 6)]
    debout = [emprise(suite[0][1])[1] for k, v in images[0].items() if k not in CALQUES_A_PLAT for suite in v.values()]
    perso.update({
        "cell": [largeur, hauteur],
        "pivot": [round(pied_x - gauche + 1, 6), round(haut - 1 + hauteur - pied_y, 6)],
        "height": round(max([pied_y - y for y in debout], default=0), 6),
        "feetOffset": decalage,
        "atlas": {"width": atlas.shape[1], "height": atlas.shape[0], "columns": colonnes, "layers": blocs},
        "clips": clips,
    })
    return atlas


def construire():
    cat = Catalogue()
    cat.personnages = [
        joueur(cat),
        orc(cat, "goblin", "orc1"), orc(cat, "ogre", "orc2"), orc(cat, "orc", "orc3"),
        lucas(cat),
        lapin(cat, "rabbit", "rabbit", "Rabbit_Brown"),
        lapin(cat, "rabbit-horned", "rabbit-horned", "Rabbit_Horned"),
    ] + [pnj(cat, i, f) for i, f in PNJ.items()] + [
        fleche(), herbe(),
        icone("exclamation", "exclamation.png", 1),  # dessinée à l'échelle 1 par le Java (Main.java:388)
        icone("key-f", "Images/F_Key.png", ECHELLE),  # 24 px dans le Java pour 13 px d'art : 26 px, pixels égaux
        barre_de_vie("health-bar", "UI/enemy_health.png"),
        barre_de_vie("health-bar-fill", "UI/enemy_health_bar.png", 21),  # une colonne, étirée à 21 (MobUI.java)
    ]
    atlas = {perso["id"]: convertir(cat, perso) for perso in cat.personnages}
    verifier_atlas(cat, atlas, verifier_java(cat))
    return {
        "version": 2,
        "pixelsPerUnit": PIXELS_PAR_UNITE,
        "layerOrder": list(CALQUES),
        "sheets": list(cat.planches.values()),
        "characters": cat.personnages,
    }, atlas


def verifier_atlas(cat, atlas, coins):
    """Repose chaque image de l'atlas là où le jeu l'affiche et la compare au dessin du Java, pixel à pixel."""
    for perso in cat.personnages:
        for c in perso["clips"]:
            for calque, identifiant in c.get("sheets", {}).items():
                planche, cote = cat.pixels[identifiant], cat.planches[identifiant]["cellSize"]
                for d, numeros in c["frames"].items():
                    for numero, (ligne, colonne) in zip(numeros, c["cells"][d]):
                        dessin = planche[ligne * cote:(ligne + 1) * cote, colonne * cote:(colonne + 1) * cote].copy()
                        if (ligne, colonne) in OMBRES_PEINTES.get(identifiant, ()):
                            ombre = ombre_peinte(dessin)
                            if ombre.sum() > 25:
                                raise SystemExit(f"{identifiant} ({ligne}, {colonne}) : ombre peinte trop grande")
                            dessin[ombre] = 0
                        image = reposer(perso, atlas[perso["id"]], calque, numero, cote, coins[perso["id"]])
                        if not np.array_equal(image, np.pad(dessin, ((1, 1), (1, 1), (0, 0)))):
                            raise SystemExit(f"{perso['id']}/{c['id']}/{calque}/{d} : image ou place fausse")


def reposer(perso, pixels, calque, numero, cote, coin):
    """Image de l'atlas dans la case d'origine, entourée d'un pixel. `coin` : bas gauche du dessin Java, en pixels."""
    (largeur, hauteur), infos, echelle = perso["cell"], perso["atlas"], perso["scale"]
    y = (infos["layers"][calque] + numero // infos["columns"]) * hauteur
    x = numero % infos["columns"] * largeur
    gauche, bas = ((perso["feetOffset"][axe] * PIXELS_PAR_UNITE - coin[axe]) / echelle - perso["pivot"][axe] + 1
                   for axe in (0, 1))
    haut = cote + 2 - bas - hauteur
    if max(abs(gauche - round(gauche)), abs(haut - round(haut))) > 0.01:
        raise SystemExit(f"{perso['id']} : place hors de la grille des pixels du Java ({gauche}, {haut})")
    gauche, haut = round(gauche), round(haut)
    if min(gauche, haut) < 0 or gauche + largeur > cote + 2 or haut + hauteur > cote + 2:
        raise SystemExit(f"{perso['id']} : place hors du dessin du Java ({gauche}, {haut})")
    image = np.zeros((cote + 2, cote + 2, 4), np.uint8)
    image[haut:haut + hauteur, gauche:gauche + largeur] = pixels[y:y + hauteur, x:x + largeur]
    return image


# --- Source du jeu Java -------------------------------------------------------------------------

def verifier_java(cat):
    """Compare cases, durées et planches à la source du jeu Java.
    Renvoie le coin bas gauche de chaque dessin, en pixels depuis la position du personnage."""
    persos = {genre: [p for p in cat.personnages if p["kind"] == genre] for genre in ("player", "monster", "npc")}
    coins = {"player": verifier_joueur(cat, persos["player"][0])}
    if {p["id"] for p in persos["monster"]} != set(MONSTRES_JAVA):
        raise SystemExit("monstres différents de ceux du Java")
    for perso in persos["monster"]:
        coins[perso["id"]] = verifier_monstre(cat, perso)
    return {**coins, **verifier_pnj(cat, persos["npc"])}


def comparer(cat, nom, c, planches, cote, cellules, durees):
    """Compare un clip à ce que lit le Java : {calque: planches possibles} et {direction: cellules}."""
    for calque, identifiant in c["sheets"].items():
        infos = cat.planches[identifiant]
        if infos["source"] not in planches[calque] or infos["cellSize"] != cote:
            raise SystemExit(f"{nom}/{c['id']}/{calque} : planche différente du Java")
    if c["cells"] != cellules or c["durations"] != durees:
        raise SystemExit(f"{nom}/{c['id']} : cases ou durées différentes du Java")


def verifier_joueur(cat, perso):
    constantes = json.loads((ASSETS / "BDD/constants.json").read_text(encoding="utf-8"))
    chemins = json.loads((ASSETS / "Player/Player.json").read_text(encoding="utf-8"))
    java = constantes["animations"]
    noms = {"idle": "STANDING", "walk": "WALKING", "run": "RUNNING"}

    def fichier(etapes):
        valeur = chemins
        for etape in etapes:
            valeur = valeur[etape]
        return valeur

    vus = set()
    for c in perso["clips"]:
        page = constantes["attacks"][c["id"]]["toolId"] if c["id"] not in noms else "P1"
        planches = {calque: {fichier(e) for e in (valeur.values() if isinstance(valeur, dict) else [valeur])}
                    for calque, pages in constantes["spritesheets"].items() if (valeur := pages.get(page))}
        attendu = {d: java[f"{noms.get(c['id'], c['id'])}_{d.upper()}"] for d in c["cells"]}
        vus |= {f"{noms.get(c['id'], c['id'])}_{d.upper()}" for d in c["cells"]}
        for timings in (a["timings"] for a in attendu.values()):
            comparer(cat, "player", c, planches, 64, {d: a["frames"] for d, a in attendu.items()}, timings)
    if vus != set(java):
        raise SystemExit(f"animations de constants.json non reprises : {sorted(set(java) - vus)}")
    return -64, -64  # dessin de 128 px centré sur la position (Body.java, JOU-03)


def verifier_monstre(cat, perso):
    code = (JAVA / f"entity/mob/{MONSTRES_JAVA[perso['id']]}.java").read_text(encoding="utf-8")
    valeurs = {k: float(v) for k, v in re.findall(r"this\.(scale|offsetX|offsetY) = (-?[\d.]+)f;", code)}
    planches = dict(re.findall(r'(\w+)Texture = new Texture\("([^"]+)"\)', code))
    cotes = {k: (int(l), int(h))
             for k, l, h in re.findall(r"(\w+)Split = TextureRegion\.split\(\w+, (\d+), (\d+)\)", code)}
    clips = {}
    for nom, direction, duree, suite in re.findall(
            r"\b([a-z]+)(Up|Down|Left|Right) = new Animation<>\(([\d.]+)f,([^;]+)\);", code):
        cases = re.findall(r"(\w+)Split\[(\d+)\]\[(\d+)\]", suite)
        if {k for k, _, _ in cases} != {nom}:
            raise SystemExit(f"{perso['id']}/{nom} : animation Java illisible")
        clips.setdefault(nom, {})[direction.lower()] = float(duree), [[int(l), int(c)] for _, l, c in cases]
    for cas, direction in re.findall(r'case "(\w+)":\s*currentAnimation = [a-z]+(\w+);', code):
        if cas != direction.upper():
            raise SystemExit(f"{perso['id']} : le Java joue {direction} vers {cas}")

    if set(clips) != {c["id"] for c in perso["clips"]} - SANS_JAVA or perso["scale"] != valeurs["scale"]:
        raise SystemExit(f"{perso['id']} : clips ou échelle différents du Java")
    for c in perso["clips"]:
        if c["id"] in SANS_JAVA:
            continue
        java, corrigees = CORRECTIONS.get((perso["id"], c["id"]), (None, None))
        cellules = {}
        for d, (duree, cases) in clips[c["id"]].items():
            if java and [colonne for _, colonne in cases] != java:
                raise SystemExit(f"{perso['id']}/{c['id']} : la correction ne correspond plus au Java")
            cellules[d] = [[cases[0][0], k] for k in corrigees] if java else cases
        largeur, hauteur = cotes[c["id"]]
        if largeur != hauteur or len(cellules) != len(DIRECTIONS):
            raise SystemExit(f"{perso['id']}/{c['id']} : découpe Java illisible")
        comparer(cat, perso["id"], c, {"body": {planches[c["id"]]}}, largeur, cellules,
                 [duree] * len(cellules["down"]))
    return valeurs["offsetX"], valeurs["offsetY"]


def verifier_pnj(cat, persos):
    """Contrôle aussi npcs.json, qui place les PNJ par leurs pieds."""
    code = (JAVA / "Main.java").read_text(encoding="utf-8")
    largeur, hauteur, ligne, colonne, echelle = map(float, re.search(
        r"new TextureComponent\(new Texture\(texturePath\), (\d+), (\d+), (\d+), (\d+), ([\d.]+)f\)", code
    ).groups())
    java = {nom.lower().replace("_", "-"): (calcul(x), calcul(y), image) for nom, x, y, image in re.findall(
        r'^ *initializePNJ\("([^"]+)", ([^,]+), ([^,]+), "([^"]+)"\);', code, re.M)}
    places = {p["id"]: p for p in json.loads((SORTIE.parent / "npcs.json").read_text(encoding="utf-8"))["npcs"]}
    if {p["id"] for p in persos} != set(java) or largeur != hauteur:
        raise SystemExit("PNJ différents de ceux du Java")
    coins = {}
    for perso in persos:
        x, y, image = java[perso["id"]]
        if perso["scale"] != echelle:
            raise SystemExit(f"{perso['id']} : échelle différente du Java")
        comparer(cat, perso["id"], perso["clips"][0], {"body": {image}}, largeur, {"down": [[ligne, colonne]]}, [1.0])
        for java_px, axe, decalage in zip((x, y), ("x", "y"), perso["feetOffset"]):
            if abs(java_px + (decalage - places[perso["id"]][axe]) * PIXELS_PAR_UNITE) > 0.01:
                raise SystemExit(f"{perso['id']} : place de npcs.json différente du Java en {axe}")
        coins[perso["id"]] = 0, 0
    return coins


def calcul(expression):
    """Somme de produits du Java, comme « 177 * 48 + 24 » ou « 1265f »."""
    return sum(math.prod(float(facteur.strip().rstrip("f")) for facteur in terme.split("*"))
               for terme in expression.split("+"))


# --- Sorties ------------------------------------------------------------------------------------

def ecrire(valeur, marge=""):
    """JSON indenté, mais sur une seule ligne dès que l'élément tient dans la largeur."""
    ligne = json.dumps(valeur, ensure_ascii=False)
    if len(marge) + len(ligne) <= 120 or not isinstance(valeur, (dict, list)):
        return ligne
    dedans = marge + "  "
    if isinstance(valeur, dict):
        corps = [f"{dedans}{json.dumps(k)}: {ecrire(v, dedans)}" for k, v in valeur.items()]
        return "{\n" + ",\n".join(corps) + f"\n{marge}}}"
    return "[\n" + ",\n".join(dedans + ecrire(v, dedans) for v in valeur) + f"\n{marge}]"


def rapport(donnees, atlas):
    print("Planches : emprise [gauche, haut, droite, bas] et bas du corps [min, max], cellules référencées")
    for p in donnees["sheets"]:
        print(f"  {p['id']:<22} {p['width']}x{p['height']} /{p['cellSize']:<4} {p['bounds']} {p.get('feetRange', '')}")
    print("Personnages : case, pivot aux pieds (px, depuis le bas), décalage depuis la position Java, atlas")
    for c in donnees["characters"]:
        print(f"  {c['id']:<16} {c['cell']} {c['pivot']} {c['feetOffset']} "
              f"{c['atlas']['width']}x{c['atlas']['height']}")
    avant = sum(p["width"] * p["height"] * 4 for p in donnees["sheets"])
    apres = sum(a.size for a in atlas.values())
    print(f"Mémoire RGBA32 : {avant / 2**20:.2f} Mio de planches entières, {apres / 2**20:.2f} Mio d'atlas")


def main():
    commande = sys.argv[1] if len(sys.argv) == 2 else ""
    if commande not in ("generer", "verifier", "rapport"):
        raise SystemExit(__doc__)
    donnees, atlas = construire()
    texte = ecrire(donnees) + "\n"
    if commande == "rapport":
        rapport(donnees, atlas)
    elif commande == "generer":
        SORTIE.write_text(texte, encoding="utf-8", newline="\n")
        ATLAS.mkdir(parents=True, exist_ok=True)
        for identifiant, pixels in atlas.items():
            if not a_jour(identifiant, pixels):
                Image.fromarray(pixels).save(ATLAS / f"{identifiant}.png", optimize=True)
        print(f"{len(donnees['sheets'])} planches, {len(atlas)} atlas")
    elif not SORTIE.exists() or SORTIE.read_text(encoding="utf-8") != texte \
            or not all(a_jour(i, p) for i, p in atlas.items()):
        raise SystemExit("JSON ou atlas périmés : lancer « generer »")
    else:
        print("JSON et atlas à jour ; images, durées et places du joueur, des monstres et des PNJ conformes au Java")


def a_jour(identifiant, pixels):
    """Compare les pixels et non les octets, qui dépendent de la version de zlib."""
    chemin = ATLAS / f"{identifiant}.png"
    if not chemin.exists():
        return False
    with Image.open(chemin) as image:
        return np.array_equal(np.array(image.convert("RGBA")), pixels)


if __name__ == "__main__":
    main()

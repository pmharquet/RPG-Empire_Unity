"""Mesures sur les captures : fidélité, lumière, ombre, témoins, tremblement. Aucune ne connaît les seuils.

Images : tableaux (h, l, 3) uint8, y vers le bas. Positions en tuiles, ligne comptée depuis le bas de la carte.
"""
import json
import sys
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from functools import lru_cache
from pathlib import Path

import numpy as np
from PIL import Image

T = 48
TUILES = Path(__file__).resolve().parents[2] / "Assets/RpgEmpire/Data/tiles"
BORD_DUR = 0.98  # px : largeur mesurée d'un bord parfaitement dur, due au seul échantillonnage
OPACITE_PEINTE = 77  # sur 255 : ombre peinte sous un arbre
COULEUR_HALO = (255, 144, 0)  # arbre lumineux
INTACTE = 0x10000000  # bit d'un gid sans usage dans la carte : cette pose garde son ombre peinte
TEMOIN, TROU = (0, 255, 0), (255, 0, 255)  # couleurs posées par CaptureSession.cs, absentes de l'art
DECALAGE = (7, 3)                          # ShakeOffset calé au pixel, vers la droite et le haut
PENTE_MAX = 1.5  # soleil reçu de face, rapporté à celui du sol et des murs : 1 / DayNightCurve.SurfaceIncidence


def charger_reference(dossier):
    """Modules carte et comparer de l'outil de vérité terrain 2D."""
    if not (Path(dossier) / "comparer.py").exists():
        raise FileNotFoundError(f"outil de référence absent : {dossier}")
    sys.path.insert(0, str(dossier))
    import carte
    import comparer
    return carte, comparer


def rectangle(vue):
    """(X, L, W, H) en tuiles ; par défaut l'écran du jeu, 960×540."""
    l, h = vue.get("width", 20), vue.get("height", 11.25)
    return vue["x"] - l / 2, vue["row"] - h / 2, l, h


def taille(vue):
    """(hauteur, largeur) de l'image en pixels."""
    _, _, l, h = rectangle(vue)
    return round(h * T), round(l * T)


def pixel(vue, x, ligne):
    """Position de carte -> (x, y) dans l'image, en pixels continus."""
    gauche, bas, _, h = rectangle(vue)
    return (x - gauche) * T, (bas + h - ligne) * T


def lire(chemin, vue):
    with Image.open(chemin) as im:
        px = np.asarray(im.convert("RGB"))
    if px.shape[:2] != taille(vue):
        raise ValueError(f"{chemin} : {px.shape[1]}x{px.shape[0]}, attendu {taille(vue)[1]}x{taille(vue)[0]}")
    return px


def est_couleur(image, couleur, tolerance=2):
    return (np.abs(image.astype(int) - couleur) <= tolerance).all(axis=2)


def bandes(image):
    """Épaisseur des bords noirs (gauche, droite, haut, bas), en pixels."""
    clair = image.max(axis=2) > 2
    if not clair.any():
        return image.shape[1], 0, image.shape[0], 0
    x, y = (np.nonzero(clair.any(axis=a))[0] for a in (0, 1))
    return int(x[0]), int(image.shape[1] - 1 - x[-1]), int(y[0]), int(image.shape[0] - 1 - y[-1])


def lineaire(image):
    v = np.asarray(image, np.float64) / 255
    return np.where(v <= 0.04045, v / 12.92, ((v + 0.055) / 1.055) ** 2.4)


def srgb_continu(lumiere):
    """De 0 à 255, sans arrondi."""
    v = np.clip(lumiere, 0, 1)
    return 255 * np.where(v <= 0.0031308, v * 12.92, 1.055 * v ** (1 / 2.4) - 0.055)


def srgb(lumiere):
    return np.rint(srgb_continu(lumiere)).astype(np.uint8)


# --- Fidélité à la carte 2D ---

def masque(plages):
    """Pixels [début, longueur, ...] d'une tuile lue ligne par ligne depuis le haut, avant retournement."""
    plat = np.zeros(T * T, bool)
    for debut, longueur in zip(plages[::2], plages[1::2]):
        plat[debut:debut + longueur] = True
    return plat.reshape(T, T)


def sous_halo(halo, part=1.0):
    """RGBA du halo de l'arbre lumineux, d'opacité `halo` (0 à 255), posé sur `part` de l'ombre peinte."""
    halo, ombre = np.asarray(halo, float) / 255, OPACITE_PEINTE / 255 * part
    alpha = halo + ombre * (1 - halo)
    teinte = np.divide(halo, alpha, out=np.zeros_like(alpha), where=alpha > 0)
    return np.rint(np.concatenate((teinte[..., None] * COULEUR_HALO, alpha[..., None] * 255), axis=-1)).astype(np.uint8)


def carte_du_portage(module, arbres=0):
    """Classe de carte sans les ombres que l'ombre dynamique remplace : ombres portées de PM_Shadows et ombres
    peintes sous les arbres. `arbres` est la part d'opacité gardée à ces dernières. Le voile de forêt reste."""
    class Portage(module.Carte):
        def __init__(self):
            super().__init__()
            self._portage = {}
            for calque, portees in self.portees.items():
                self.calques[calque][portees] = 0
            regle = json.loads((TUILES / "ombres-peintes.json").read_text(encoding="utf-8"))
            self.ombres, self.halos = {}, {}
            for nom, tuiles in regle["tuiles"].items():
                for numero, t in tuiles.items():
                    self.ombres[self.gid(nom, numero)] = masque(t["pixels"])
                    halo = np.zeros(T * T, np.uint8)
                    for debut, longueur, alpha in zip(*[iter(t.get("halo", []))] * 3):
                        halo[debut:debut + longueur] = alpha
                    self.halos[self.gid(nom, numero)] = halo.reshape(T, T)
            for calque, poses in regle["exceptions"].items():
                for x, ligne, nom, numero in poses:
                    case = self.lignes - 1 - ligne, x
                    if self.calques[calque][case] & module.MASQUE_GID != self.gid(nom, numero):
                        raise ValueError(f"ombres-peintes.json ne correspond plus à la carte : {calque} ({x}, {ligne})")
                    self.calques[calque][case] |= INTACTE

        def gid(self, nom, numero):
            return next(t.premier for t in self.tilesets if t.nom == nom) + int(numero)

        def tuile(self, gid):
            gid = int(gid)
            if gid not in self._portage:
                t = super().tuile(gid)
                ombre = self.ombres.get(gid & module.MASQUE_GID)
                if ombre is not None and arbres < 1 and not gid & INTACTE:
                    rgba = t.rgba.copy()
                    ombre = module.retourner(ombre, gid)
                    halo = module.retourner(self.halos[gid & module.MASQUE_GID], gid)
                    rgba[ombre, 3] = np.rint(rgba[ombre, 3] * arbres).astype(np.uint8)
                    rgba[halo > 0] = sous_halo(halo[halo > 0], arbres)
                    t = module.Tuile(rgba, t.animee, t.opaque)
                self._portage[gid] = t
            return self._portage[gid]
    return Portage


@lru_cache
def carte_attendue(module):
    """La carte du portage, longue à lire, donc gardée."""
    return carte_du_portage(module)()


def durees_des_images(module):
    """{tileset: {tuile: durée d'une image, en ms}} des tuiles animées de la carte."""
    durees = {}
    for ts in ET.parse(module.TMX).getroot().findall("tileset"):
        racine = ET.parse(Path(module.TMX).parent / ts.get("source")).getroot()
        for tuile in racine.findall("tile"):
            images = [int(i.get("duration")) for i in tuile.findall("animation/frame")]
            if images:
                if len(set(images)) > 1:
                    raise ValueError(f"{racine.get('name')} {tuile.get('id')} : images de durées différentes")
                durees.setdefault(racine.get("name"), {})[int(tuile.get("id"))] = images[0]
    return durees


def cartes_animees(module):
    """Produit (temps en ms, carte) pour chaque état possible des tuiles animées, toutes synchronisées."""
    carte, durees = carte_du_portage(module)(), durees_des_images(module)
    origine = {ts.nom: dict(ts.frames) for ts in carte.tilesets}
    animees = [(ts, i, suite, durees[ts.nom][i]) for ts in carte.tilesets for i, suite in origine[ts.nom].items()]
    pas = int(np.gcd.reduce([d for *_, d in animees]))
    for temps in range(0, int(np.lcm.reduce([len(suite) * d for _, _, suite, d in animees])), pas):
        for ts, i, suite, duree in animees:
            k = temps // duree % len(suite)
            ts.frames[i] = suite[k:] + suite[:k]
        carte._tuiles.clear()
        carte._portage.clear()
        yield temps, carte


def instants(module, vue):
    """Produit (temps en ms, composition de la vue) pour chaque état possible des tuiles animées."""
    for temps, carte in cartes_animees(module):
        yield temps, carte.composer(rectangle(vue))


def transparence(carte, rect):
    """Pixels du cadre où une tuile laisse voir en partie celles du dessous : l'import les approche, les autres sont exacts."""
    gauche, haut, l, h = carte.rect_pixels(rect)
    c0, r0, c1, r1 = gauche // T, haut // T, -(-(gauche + l) // T), -(-(haut + h) // T)
    semi = np.zeros(((r1 - r0) * T, (c1 - c0) * T), bool)
    for grille in carte.calques.values():
        for r, c in zip(*np.nonzero(grille[r0:r1, c0:c1])):
            alpha, zone = carte.tuile(grille[r0 + r, c0 + c]).rgba[..., 3], np.s_[r * T:(r + 1) * T, c * T:(c + 1) * T]
            semi[zone] = (semi[zone] & (alpha < 255)) | ((alpha > 0) & (alpha < 255))
    return semi[haut - r0 * T:, gauche - c0 * T:][:h, :l]


def par_case(vue, masque):
    """[(pixels du masque, x, ligne)] des cases touchées, la plus touchée d'abord."""
    gauche, bas, _, hauteur = rectangle(vue)
    y, x = np.nonzero(masque)
    cases = np.stack([np.floor(gauche + (x + 0.5) / T), np.floor(bas + hauteur - (y + 0.5) / T)]).astype(int)
    (xs, lignes), nombres = np.unique(cases, axis=1, return_counts=True)
    return sorted(((int(n), int(x), int(l)) for n, x, l in zip(nombres, xs, lignes)), reverse=True)


@lru_cache
def etats_des_cases(module, cases):
    """{(x, ligne): [(image, pixels semi-transparents)]} : les aspects de chaque case au fil des animations."""
    etats = {case: {} for case in cases}
    for _, carte in cartes_animees(module):
        for (x, ligne), connus in etats.items():
            image = carte.composer((x, ligne, 1, 1)).image
            connus.setdefault(image.tobytes(), (image, transparence(carte, (x, ligne, 1, 1))))
    return {case: list(connus.values()) for case, connus in etats.items()}


def image_difference(capture, faux, ignores):
    """Capture en gris sombre, erreurs en rouge, pixels ignorés en bleu."""
    image = np.repeat((capture.mean(axis=2) * 0.35).astype(np.uint8)[..., None], 3, axis=2)
    image[ignores] = image[ignores] // 2 + np.array([0, 20, 90], np.uint8)
    image[faux] = (255, 30, 30)
    return image


# --- Lumière ---

def carte_lumiere(eclairee, neutre, ignores):
    """Lumière reçue par canal, en linéaire : l'art s'annule dans le rapport. NaN là où elle n'est pas mesurable."""
    base = lineaire(neutre)
    lumiere = np.full(base.shape, np.nan)
    np.divide(lineaire(eclairee), base, out=lumiere, where=base >= 0.02)
    lumiere[ignores | est_couleur(eclairee, TEMOIN)] = np.nan
    return lumiere


def luminance(lumiere):
    """Moyenne des canaux mesurables, NaN si aucun ne l'est."""
    mesures = ~np.isnan(lumiere)
    somme = np.where(mesures, lumiere, 0).sum(axis=2)
    return np.divide(somme, mesures.sum(axis=2), out=np.full(somme.shape, np.nan), where=mesures.any(axis=2))


@dataclass
class Ombre:
    eclaire: float      # médiane des pixels au soleil
    rapport: float      # ombre / soleil
    teinte: float       # écart maximal entre canaux du rapport
    part: float         # part de pixels à l'ombre


def ombre(lumiere, attendue, seuil=0.8):
    """`attendue` : rapport ombre/lumière de chaque canal, dont la teinte mesure l'écart."""
    clarte = lumiere.mean(axis=2)  # NaN si un seul canal n'est pas mesurable
    mesurables = ~np.isnan(clarte)
    sombre, clair = mesurables & (clarte < seuil), mesurables & (clarte >= seuil)
    if not sombre.any() or not clair.any():
        return Ombre(float(np.median(clarte[clair])) if clair.any() else 0.0, 1.0, 0.0,
                     float(sombre.sum() / max(1, mesurables.sum())))
    rapports = np.median(lumiere[sombre], axis=0) / np.median(lumiere[clair], axis=0)
    teinte = np.ptp(rapports / attendue * attendue.mean())
    return Ombre(float(np.median(clarte[clair])), float(rapports.mean()), float(teinte),
                 float(sombre.sum() / mesurables.sum()))


def _passages(profils, positions, niveau):
    """Première position où chaque profil, moyenné sur 3 pixels, franchit le niveau de l'ombre vers la lumière."""
    lisses = (profils[:, :-2] + profils[:, 1:-1] + profils[:, 2:]) / 3
    milieu = positions[1:-1]
    res = np.full(len(profils), np.nan)
    for i, p in enumerate(lisses):
        if np.isnan(p).any() or p[0] >= niveau:
            continue
        k = int(np.argmax(p >= niveau))
        if k:
            res[i] = milieu[k - 1] + (niveau - p[k - 1]) / (p[k] - p[k - 1]) * (milieu[k] - milieu[k - 1])
    return res


@dataclass
class FormeOmbre:
    pente: float      # décalage vers la droite par unité vers le haut de l'image
    depart: float     # écart en px, au pied du témoin, entre le bord de l'ombre et celui du témoin
    longueur: float   # hauteur du bout de l'ombre au-dessus des pieds, en px
    bord: float       # largeur 10-90 % du bord, en px, mesurée perpendiculairement ; 0 pour un bord dur
    lignes: int       # lignes exploitées


def forme_ombre(lumiere, vue, temoin):
    """Ombre au sol d'un rectangle vertical : son bord droit part du pied et monte en biais, son bout est
    à la hauteur du sommet du rectangle dans l'image. Les deux dépassent à droite du témoin, donc se voient."""
    clarte = luminance(lumiere)
    l, h = temoin.get("width", 1), temoin.get("height", 1.5)
    droite, pied = pixel(vue, temoin["x"] + l / 2, temoin["row"])
    droite, pied, haut = round(droite), round(pied), round(h * T)
    niveau = (1 + np.nanmin([1, ombre(lumiere, np.ones(3)).rapport])) / 2

    # Bord droit : une ligne d'image à la fois, assez haut pour que l'ombre dépasse du témoin.
    montees = np.arange(haut // 4, haut - T // 6)
    portee = haut + T
    profils = np.array([clarte[pied - 1 - m, droite:droite + portee] for m in montees])
    x = np.arange(portee) + 0.5
    bords = _passages(profils, x, niveau)
    ok = ~np.isnan(bords)
    if ok.sum() < 10:
        return None
    pente, depart = np.polyfit(montees[ok] + 0.5, bords[ok], 1)

    # Largeur du bord : profils recalés sur la droite ajustée, puis moyennés.
    ecarts = np.arange(-12, 12.25, 0.25)
    recales = [np.interp(pente * (m + 0.5) + depart + ecarts, x, p) for m, p in zip(montees[ok], profils[ok])]
    moyen = np.nanmean(recales, axis=0)
    bas, sommet = moyen[:8].mean(), moyen[-8:].mean()
    a, b = (np.interp(bas + q * (sommet - bas), np.maximum.accumulate(moyen), ecarts) for q in (0.1, 0.9))

    # Bout : colonnes à l'ombre juste sous le sommet.
    colonnes = np.arange(droite + 3, droite + max(4, round(pente * haut) - 6))
    depuis = haut - T // 4
    y = np.arange(depuis, haut + T // 2)
    verticaux = np.array([[clarte[pied - 1 - m, c] for m in y] for c in colonnes])
    bouts = _passages(verticaux, y + 0.5, niveau)
    longueur = float(np.nanmedian(bouts)) if (~np.isnan(bouts)).any() else float("nan")
    bord = np.sqrt(max(0, ((b - a) / np.hypot(1, pente)) ** 2 - BORD_DUR ** 2))
    return FormeOmbre(float(pente), float(depart), longueur, float(bord), int(ok.sum()))


CANAL_NOIR = 0.004  # en linéaire : dessous, un rapport de lumière n'a plus de sens sur 8 bits


def source(vue, lampe_, genre):
    """Pixel où s'affiche la source de lumière, comme PointLightDefinition.PositionAbove."""
    recul = lampe_.get("forward", genre["forward"])
    return pixel(vue, lampe_["x"], lampe_["y"] + lampe_["height"] + genre["lift"] - recul)


def lampes_allumees(lampes, nuit):
    """[(lampe, genre)]. Sans `nuit`, les lampes nocturnes sont éteintes."""
    genres = lampes["kinds"]
    return [(l, genres[l["kind"]]) for l in lampes["lights"] if nuit or genres[l["kind"]]["activation"] == "always"]


def portee_des_lampes(vue, lampes, nuit):
    """Pixels qu'une lampe peut éclairer, quel que soit leur relief. La hauteur du sol déplace la source sans la bouger à
    l'écran, et une sphère s'y voit √2 fois plus haute que large."""
    ys, xs = np.indices(taille(vue)) + 0.5
    portee = np.zeros(taille(vue), bool)
    for lampe_, genre in lampes_allumees(lampes, nuit):
        x, y = source(vue, lampe_, genre)
        rayon = genre["range"] * T
        portee |= ((xs - x) / rayon) ** 2 + ((ys - y) / rayon) ** 2 / 2 <= 1
    return portee


def barres_de_vie(carte, vue):
    """Barres de vie des monstres : elles gardent leur couleur à toute heure, comme l'interface."""
    import personnages  # à côté de carte.py, voir charger_reference
    masque = np.zeros(taille(vue), bool)
    for s in personnages.lister(carte, portage=True):
        if s.genre == "barre":
            gauche, bas = pixel(vue, s.x / T, s.y / T)
            largeur, hauteur = s.taille
            masque[max(0, int(bas - hauteur) - 1):max(0, int(bas) + 2),
                   max(0, int(gauche) - 1):max(0, int(gauche + largeur) + 2)] = True
    return masque


def barres_attendues(carte, vue, attendue, tolerance):
    """(nom, colonne, ligne, cachés, visibles, couleurs) de chaque barre de vie du cadre. Les deux masques séparent les
    pixels opaques de la barre selon qu'un calque du haut les recouvre ; les pixels que le GPU tranche au hasard et ceux
    où la barre a la couleur attendue sans elle n'y sont pas."""
    import personnages  # à côté de carte.py, voir charger_reference
    h, l = taille(vue)
    gauche, bas, _, hauteur = rectangle(vue)
    zone = (round(gauche * T), round((carte.lignes - bas - hauteur) * T), l, h)
    barres = {}
    for s in personnages.lister(carte, portage=True):
        bloc = personnages.echantillonner(s, carte.assets, zone, carte.lignes * T) if s.genre == "barre" else None
        if bloc:
            ou, rgba, _, indecis = bloc
            couleurs, sure = barres.setdefault((s.nom, s.origine), (np.zeros((h, l, 3), np.uint8), np.zeros((h, l), bool)))
            opaque = rgba[..., 3] == 255
            couleurs[ou][opaque] = rgba[..., :3][opaque]
            sure[ou] = (sure[ou] | opaque) & ~indecis
    for (nom, (x, y)), (couleurs, sure) in barres.items():
        dessus = attendue.proprio != len(carte.calques)
        distinct = np.abs(couleurs.astype(np.int16) - attendue.image).max(axis=2) > tolerance
        yield nom, int(x // T), int(y // T), sure & dessus & distinct, sure & ~dessus, couleurs


def lampe_la_plus_faible(vue, lampes, lumiere, rayon=1.5, intensite=0.5):
    """(identifiant, lumière) de la lampe visible la moins lumineuse : dernier quartile autour de sa source, 1 étant
    la pleine lumière du ciel. Les lueurs plus faibles que `intensite` ne comptent pas. None sans lampe."""
    clarte, trouvees = luminance(lumiere), []
    ys, xs = np.indices(taille(vue)) + 0.5
    for lampe_, genre in lampes_allumees(lampes, nuit=True):
        x, y = source(vue, lampe_, genre)
        if lampe_.get("intensity", genre["intensity"]) >= intensite and 0 <= x < xs.shape[1] and 0 <= y < xs.shape[0]:
            autour = clarte[np.hypot(xs - x, ys - y) <= rayon * T]
            if not np.isnan(autour).all():
                trouvees.append((lampe_["id"], float(np.nanpercentile(autour, 75))))
    return min(trouvees, key=lambda t: t[1], default=None)


def hors_du_ciel(eclairee, neutre, ciel, portee, toits, tolerance):
    """Pixels que l'éclairage n'explique pas. Loin des lampes : l'art entre l'ombre et la pleine lumière du ciel. À leur
    portée : jamais plus sombre que l'ombre, jamais plus clair que l'art. Un toit en pente, tourné vers le soleil, en
    reçoit plus que le sol et les murs, dont `lit` est la lumière."""
    art, recue = lineaire(neutre), lineaire(eclairee)
    sombre, soleil = np.array(ciel["shade"]), np.array(ciel["lit"]) - np.array(ciel["shade"])
    axe = art * soleil
    part = ((recue - art * sombre) * axe).sum(axis=2) / np.maximum((axe ** 2).sum(axis=2), 1e-12)
    part = np.clip(part, 0, np.where(toits, PENTE_MAX, 1))[..., None]
    attendue = srgb_continu(art * np.minimum(sombre + part * soleil, 1))
    loin = np.abs(eclairee - attendue).max(axis=2) > tolerance
    pres = ((eclairee < srgb_continu(art * sombre) - tolerance) | (eclairee > neutre + float(tolerance))).any(axis=2)
    return np.where(portee, pres, loin)


def hauteurs_visibles(relief):
    """Hauteur du sol ou de la falaise peints dans chaque case, en niveaux, indexée [ligne, x]. NaN : mur ou pente."""
    niveaux = relief["niveaux"]
    hauteurs = np.array([[-1 if s == "-" else int(s) if s.isdigit() else np.nan for s in ligne] for ligne in niveaux], float)
    for f in relief["falaises"]:
        if f["type"] != "flanc":  # une colonne vue de côté : sa longueur n'est pas une hauteur
            for ligne in range(f["pied"], min(len(niveaux), f["pied"] + f["hauteurDessinee"])):
                for x in range(f["x0"], f["x1"] + 1):
                    if niveaux[ligne][x] == "|":
                        hauteurs[ligne, x] = f["niveauBas"] + ligne - f["pied"]
    return hauteurs


def coupe_normale(hauteurs, x, ligne, a_droite):
    """L'ombre d'un dénivelé se décale d'une demi-tuile vers la droite par niveau, sur la même ligne d'image. Avec un nombre
    pair de niveaux, elle va donc du pied du dénivelé, bord gauche d'une case, jusqu'au bord droit d'une autre."""
    rang = hauteurs[ligne]
    if not a_droite:
        denivele = rang[x - 1] - rang[x] if x else 0
        return bool(denivele > 0 and denivele % 2 == 0)
    for n in range(1, x + 1):
        if rang[x - n] != rang[x]:
            return bool(rang[x - n] - rang[x] == 2 * n)
    return False


def plaques(vue, clarte, proprio, murs, hauteurs, part=0.5, contraste=0.85, plafond=0.9):
    """Cases (x, ligne) dont l'ombre s'arrête net sur au moins deux bords de tuile, dont un vertical. Le soleil vient de
    biais : hors d'un mur, et sauf `coupe_normale`, aucune ombre portée n'a de bord vertical au bord d'une tuile, c'est donc
    un défaut du relief. Le haut et le bas seuls ne prouvent rien : un objet haut d'une tuile peut les donner. Un bord compte
    s'il est net sur `part` de sa longueur ; un changement de calque l'explique, comme au pied d'un mur ou au ras d'un toit.
    `clarte` vaut 1 en pleine lumière. L'ombre se juge contre le pixel d'en face, à `contraste` près : une torche
    l'éclaircit sans effacer son bord. Au-dessus de `plafond`, c'est un toit plus ou moins tourné vers le soleil."""
    gauche, bas, _, haut = rectangle(vue)
    hauteur, largeur = clarte.shape
    libre = ~np.isin(proprio, murs)

    def bord(dedans, dehors):
        """Vrai si l'ombre s'arrête entre ces deux lignes de pixels, prises de part et d'autre du bord."""
        if min(dedans[0].start, dedans[1].start, dehors[0].start, dehors[1].start) < 0 \
                or max(dedans[0].stop, dehors[0].stop) > hauteur or max(dedans[1].stop, dehors[1].stop) > largeur:
            return False
        ombre_, lumiere = clarte[dedans].ravel(), clarte[dehors].ravel()  # NaN : comparaisons fausses
        nets = (ombre_ < plafond) & (ombre_ <= contraste * lumiere) & libre[dedans].ravel()
        return (nets & (proprio[dedans].ravel() == proprio[dehors].ravel())).sum() >= part * T

    trouvees = []
    for ligne in range(int(np.floor(bas)), int(np.ceil(bas + haut))):
        for x in range(int(np.floor(gauche)), int(np.ceil(gauche + largeur / T))):
            c0, l0 = round((x - gauche) * T), round((bas + haut - ligne - 1) * T)
            c1, l1 = c0 + T, l0 + T
            colonnes, lignes = slice(c0, c1), slice(l0, l1)
            # Un pixel d'écart de chaque côté : le bord d'une ombre est adouci.
            cotes = [((slice(l0 + 1, l0 + 2), colonnes), (slice(l0 - 2, l0 - 1), colonnes)),
                     ((slice(l1 - 2, l1 - 1), colonnes), (slice(l1 + 1, l1 + 2), colonnes)),
                     ((lignes, slice(c0 + 1, c0 + 2)), (lignes, slice(c0 - 2, c0 - 1))),
                     ((lignes, slice(c1 - 2, c1 - 1)), (lignes, slice(c1 + 1, c1 + 2)))]
            haut_bas = sum(bord(*cote) for cote in cotes[:2])
            verticaux = sum(bord(*cote) and not coupe_normale(hauteurs, x, ligne, bool(i)) for i, cote in enumerate(cotes[2:]))
            if verticaux and haut_bas + verticaux >= 2:
                trouvees.append((x, ligne))
    return trouvees


def carre(vue, point):
    """Tranches du carré mesuré autour d'un point de contrôle, de demi-côté `radius` pixels."""
    x, y = pixel(vue, point["x"], point["row"])
    x, y, r = round(x), round(y), point.get("radius", 3)
    return np.s_[y - r:y + r + 1, x - r:x + r + 1]


def ecart_de_lumiere(image, vue, point):
    """(couleur sRGB mesurée, écart relatif de lumière par canal ; NaN sur un canal presque noir)."""
    mesure = lineaire(image[carre(vue, point)]).mean(axis=(0, 1))
    attendu = lineaire(point["color"])
    ecart = np.where(attendu > CANAL_NOIR, mesure / np.maximum(attendu, CANAL_NOIR) - 1, np.nan)
    return srgb_continu(mesure), ecart


def lampe(lumiere, vue, position, proche=1.5, loin=6):
    """(lumière moyenne à moins de `proche` tuiles, lumière médiane à plus de `loin` tuiles)."""
    cx, cy = pixel(vue, position["x"], position["row"])
    ys, xs = np.mgrid[0:lumiere.shape[0], 0:lumiere.shape[1]] + 0.5
    distance = np.hypot(xs - cx, ys - cy) / T
    clarte = luminance(lumiere)
    return float(np.nanmean(clarte[distance < proche])), float(np.nanmedian(clarte[distance > loin]))


# --- Témoins et tremblement ---

@dataclass
class PlacementTemoin:
    visible: float         # part visible mesurée
    attendu: float         # part visible selon l'ordre de dessin du jeu Java
    ecart: float           # part du rectangle où visibilité mesurée et attendue diffèrent
    decalage: tuple        # (gauche, droite, haut, bas) en px, None si le bord est caché
    hors: int              # pixels du témoin hors de son rectangle


def cadre(vue, temoin):
    """Rectangle du témoin dans l'image : (x0, y0, x1, y1)."""
    l, h = temoin.get("width", 1), temoin.get("height", 1.5)
    x0, y1 = (round(v) for v in pixel(vue, temoin["x"] - l / 2, temoin["row"]))
    return x0, y1 - round(h * T), x0 + round(l * T), y1


def placement(capture, vue, temoin, composition, premier_calque_dessus):
    """Le jeu Java dessine deco-3 et les toits par-dessus les personnages, tout le reste dessous."""
    x0, y0, x1, y1 = cadre(vue, temoin)
    vert = est_couleur(capture, TEMOIN)
    dessus = (composition.proprio >= premier_calque_dessus) & (composition.proprio != 255)
    zone = np.s_[y0:y1, x0:x1]
    visible, attendu = vert[zone], ~dessus[zone]

    marge = 8
    large = vert[max(0, y0 - marge):y1 + marge, max(0, x0 - marge):x1 + marge]
    ys, xs = np.nonzero(large)
    decalage = (None,) * 4
    if ys.size:
        ax, ay = np.nonzero(attendu.any(axis=0))[0], np.nonzero(attendu.any(axis=1))[0]
        if ax.size and ay.size:
            ox, oy = max(0, x0 - marge), max(0, y0 - marge)
            decalage = (int(xs.min() + ox - (x0 + ax[0])), int(xs.max() + ox - (x0 + ax[-1])),
                        int(ys.min() + oy - (y0 + ay[0])), int(ys.max() + oy - (y0 + ay[-1])))
    return PlacementTemoin(float(visible.mean()), float(attendu.mean()), float((visible != attendu).mean()), decalage,
                           int(large.sum() - visible.sum()))


def tremblement(fixe, deplacee, ignores, tolerance):
    """Part de pixels qui changent quand la caméra bouge d'un nombre entier de pixels après calage."""
    dx, dy = DECALAGE
    a, b = fixe[:-dy, dx:].astype(int), deplacee[dy:, :-dx].astype(int)
    compares = ~ignores[:-dy, dx:]
    return float(((np.abs(a - b).max(axis=2) > tolerance) & compares).sum() / max(1, compares.sum()))

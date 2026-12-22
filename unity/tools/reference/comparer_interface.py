"""Compare les écrans d'interface Unity à ceux du jeu Java, élément par élément.

  python comparer_interface.py dossier_unity                 tous les états rendus par ecrans_java.py
  python comparer_interface.py dossier_unity --etats MEN-01,DIA-*

Le dossier Unity contient, par état, <nom>.png (1280x720) et <nom>.json, au format d'ecrans_java.py :
{"elements": [{"id", "type": "texte|image|cadre|trait", "x", "y", "largeur", "hauteur", "source",
"texte", "couleur", "police", "taille", "bordure", "epaisseur"}], "fond"}, en pixels, origine en haut à gauche.
Il contient aussi lancement.json, écrit par UiCaptureTests : la couleur unie et vive du monde derrière les écrans, et
l'empreinte de chaque fichier. Une capture qui n'y est pas vient d'un autre lancement : elle compte comme absente.
- image : `source` est le nom de sa texture, celui du Java ou celui d'Unity (table TEXTURES) ;
- cadre : fond ou panneau, `couleur` étant celle de son fond et `bordure` celle de son contour ; trait : filet de
  séparation. Une couleur translucide s'écrit #RRGGBBAA. Unity donne tout élément dont le fond ou le contour se voit :
  une ligne surlignée est donc un cadre en trop ;
- `fond`, à côté des éléments : couleur opaque qui couvre tout l'écran, sinon rien ;
- texte : un élément par ligne affichée, ou un seul avec "\\n" à chaque retour à la ligne affiché ;
  `police` est le nom de la police du Java (lsans, SinisterRegular), `couleur` s'écrit #RRGGBB ;
  `base`, facultatif : ordonnée de la ligne de base de sa première ligne.

Règle du portage, d'après la liste des éléments :
- image, cadre, trait : mêmes position et taille, à 1 px près ; mêmes fond et bordure, sauf l'habillage libGDX du champ
  de nom ;
- texte : contenu, police, taille, couleur et retours à la ligne exacts, et place à --tolerance-texte près. En largeur,
  ce sont les lettres dessinées qui sont mesurées, sur les deux images : Unity arrondit la boîte d'un texte au pixel
  supérieur. La boîte ne sert que si le fond n'est pas uni. La police des titres a 2,1 px en largeur ;
- un élément absent ou en trop, ou une liste dans un autre ordre, est un défaut ;
Et d'après l'image d'Unity :
- une image unie, ou un élément annoncé là où l'image n'a qu'une couleur, est un défaut : rien n'est dessiné ;
- la couleur la plus fréquente d'un cadre opaque, et de chaque texte qu'il contient, est celle de son fond ;
- le voile translucide d'une image donne sur le monde le mélange du Java, à 12 sur 255 près ;
- un écran où le monde ne se voit pas autour des cadres ne prouve rien : il compte comme absent.
Le reste des pixels n'est pas comparé, bord des lettres compris.
La référence Java versionnée est interface/java/. Les images du Java viennent de sortie/interface/ :
sans elles (lancer ecrans_java.py), la comparaison reste complète, seule la moitié gauche est vide.

Boîte d'un texte : sa première ligne et ses deux bords. La hauteur se compare sur la ligne de base si Unity
donne `base`, sinon sur le milieu de la ligne, moins sûr : le Java mesure les capitales, Unity la ligne entière. Si le texte ou la police diffère,
ce qui est déjà un défaut, la largeur diffère aussi, et seule compte la plus proche de ses trois attaches (gauche, centre, droite).

L'invite F et le point d'exclamation sont des sprites du monde : absents d'une capture, ils sont
signalés « non contrôlé », sauf si une entrée de ecarts_voulus.json les concerne.

Les différences voulues sont dans interface/ecarts_voulus.json, chacune avec son numéro (BUG-nn :
défaut du Java corrigé, CHOIX-nn : autre décision) inscrit dans docs/inventaire-jeu-java.md. Une entrée
n'excuse un écart que si son numéro y est et si elle porte "valide": true, ce que seul le coordinateur
accorde. Une entrée validée que rien ne constate est un défaut : Unity n'applique pas la décision ; sauf
pour un élément « en_trop », simplement signalé.
- "attendu" avec "ecart": "couleur" : la seule couleur acceptée.
- "attendu" avec "ecart": "deplace" : [dx, dy], du Java vers Unity, exigé pour valider l'entrée. L'élément doit
  arriver là, à la tolérance habituelle.
- "fragment" et "attendu" avec "ecart": "texte" : dans les états et les textes désignés, ce morceau du
  texte du Java devient "attendu", et c'est ce texte corrigé qu'Unity doit afficher.
- "zone", facultatif, avec "ecart": "en_trop" : [x, y, largeur, hauteur] où l'élément ajouté doit tenir.
Une description de quête ou d'objet prend la place que lui donne le vrai jeu, rendu avec le nouveau texte
dans interface/java/corrige/ (voir ecrans_java.py) : ni ligne de plus, ni élément poussé.

Écrit dans sortie/interface/comparaison/ : <nom>.png (Java à gauche, Unity à droite, défauts encadrés
en rouge, écarts voulus et validés en jaune) et rapport.json : par état, les écarts avec leurs boîtes
[x0, y0, x1, y1], et le plus grand décalage de ce qui n'est pas excusé, même sous la tolérance.
Codes de sortie : 0 aucun défaut, 1 au moins un défaut ou une capture absente, 2 entrée invalide.
"""
import argparse
import difflib
import functools
import hashlib
import json
import re
import sys
import unicodedata
from fnmatch import fnmatchcase
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from carte import RACINE, SORTIE

DOSSIER = SORTIE / "interface"
REFERENCE = Path(__file__).resolve().parent / "interface/java"
ETATS = Path(__file__).resolve().parent / "interface/etats.json"
VOULUS = Path(__file__).resolve().parent / "interface/ecarts_voulus.json"
INVENTAIRE = RACINE / "docs/inventaire-jeu-java.md"
TAILLE = (1280, 720)
TOLERANCE = 1
TOLERANCE_TEXTE = 8  # provisoire : à mesurer sur les premières images d'Unity
POLICE_DES_TITRES = "SinisterRegular"
LARGEUR_DES_TITRES = 2.1  # Unity en applique le crénage, que libGDX ignore ; le resserrage qui le compense est moyen.
MARGE_DES_LETTRES = 4
RAYON = 80  # au-delà, une boîte sans nom commun, ou un texte sans ressemblance, est un autre élément
CONTROLES = ("texte", "image", "cadre", "trait")
GENRES = ("absent", "en_trop", "deplace", "texte", "police", "taille", "couleur", "bordure", "lignes", "ordre", "invisible", "fond", "voile")
MANIFESTE = "lancement.json"
PLEIN_ECRAN = ("MEN-*", "PAU-*", "PPT-*")  # Le Java n'y montre pas le monde : tout l'écran a un fond noir.
FOND_PLEIN = "#000000"
ECART_DE_FOND = 3  # sur 255, arrondis compris
ECART_DE_VOILE = 12  # Unity mélange en linéaire : la conversion de ses images laisse jusqu'à 10,7 (UiBlend).
# Textures renommées dans Unity : nom du Java, sans dossier ni extension -> nom dans Unity.
TEXTURES = {"sw01-icon": "weapon-sw01", "hb01-icon": "weapon-hb01", "bo02-icon": "weapon-bo02",
            **{str(i): f"ppt-{i}" for i in range(1, 7)}}
# Dessinés dans le monde : une capture de l'interface seule ne les montre pas, leur absence n'y prouve rien.
SPRITES_DU_MONDE = ("f-key", "exclamation")
ROUGE, JAUNE = (255, 60, 60), (255, 200, 0)


class ErreurInterface(Exception):
    """Entrée invalide."""


def normaliser(texte):
    return " ".join(unicodedata.normalize("NFC", texte).split())


def nom_de_texture(source):
    nom = Path(source or "").stem.lower().replace("_", "-")
    return TEXTURES.get(nom, nom)


class Element:
    """Un élément, ou plusieurs textes consécutifs recollés."""

    def __init__(self, *morceaux):
        self.morceaux = morceaux
        premier = morceaux[0]
        self.type = premier["type"]
        self.x0 = min(m["x"] for m in morceaux)
        self.y0 = min(m["y"] for m in morceaux)
        self.x1 = max(m["x"] + m["largeur"] for m in morceaux)
        self.y1 = max(m["y"] + m["hauteur"] for m in morceaux)
        self.texte = normaliser(" ".join(m.get("texte") or "" for m in morceaux))
        self.police, self.taille = premier.get("police"), premier.get("taille")
        self.corrige = any(m.get("corrige") for m in morceaux)
        self.couleur = (premier.get("couleur") or "").upper()
        self.bordure, self.epaisseur = (premier.get("bordure") or "").upper(), premier.get("epaisseur")
        self.source = nom_de_texture(premier.get("source"))
        # Milieu de la première ligne, d'après la hauteur de ligne courante d'une police (1,2 fois sa taille).
        lignes = max(1, round(premier["hauteur"] / (1.2 * premier["taille"]))) if premier.get("taille") else 1
        self.milieu = premier["y"] + premier["hauteur"] / lignes / 2
        lettres = [m.get("lettres") for m in morceaux]
        self.lettres = (min(x for x, _ in lettres), max(x for _, x in lettres)) if all(lettres) else None
        self.base = premier.get("base")
        self.lignes, bas = [], None
        for m in morceaux:
            debut, *suite = (normaliser(ligne) for ligne in (m.get("texte") or "").split("\n"))
            if bas is not None and m["y"] < bas:  # Suite de la même ligne.
                self.lignes[-1] = normaliser(f"{self.lignes[-1]} {debut}")
            else:
                self.lignes.append(debut)
            self.lignes += suite
            bas = m["y"] + m["hauteur"] / 2

    @property
    def nom(self):
        return f"« {self.texte} »" if self.type == "texte" else f"{self.type} {self.source or self.morceaux[0]['id']}"

    def ecart(self, autre):
        """(dx, dy) de cet élément du Java vers `autre`."""
        if self.type == "texte":
            ici, la = (self.lettres, autre.lettres) if self.lettres and autre.lettres else ((self.x0, self.x1), (autre.x0, autre.x1))
            gauche, droite = la[0] - ici[0], la[1] - ici[1]
            meme_largeur = (self.police, self.texte) == (autre.police, autre.texte) and not self.corrige
            attaches = (gauche, droite) if meme_largeur else (gauche, (gauche + droite) / 2, droite)
            choisir = max if meme_largeur else min
            # Une ligne du Java s'arrête à sa ligne de base : sa boîte est celle des capitales.
            dy = autre.milieu - self.milieu if autre.base is None else autre.base - self.y0 - self.morceaux[0]["hauteur"]
            return choisir(attaches, key=abs), dy
        return (max(autre.x0 - self.x0, autre.x1 - self.x1, key=abs), max(autre.y0 - self.y0, autre.y1 - self.y1, key=abs))

    def distance(self, autre):
        return max(map(abs, self.ecart(autre)))


def charger(chemin):
    try:
        elements = json.loads(chemin.read_text(encoding="utf-8"))["elements"]
        for e in elements:
            if any(not isinstance(e[c], (int, float)) for c in ("x", "y", "largeur", "hauteur")) or e["type"] == "texte" and not e["texte"]:
                raise ErreurInterface(f"{chemin} : élément incomplet {e}")
    except (KeyError, TypeError, ValueError) as err:
        raise ErreurInterface(f"{chemin} : format invalide ({err!r})") from err
    elements = [dict(e) for e in elements if e["type"] in CONTROLES and not e.get("invisible")]
    for e in elements:
        # Champ de nom : habillage par défaut de libGDX. Seule sa boîte compte, comme son curseur.
        if e["type"] == "image" and nom_de_texture(e.get("source")) == "uiskin":
            e["type"] = "trait" if e["largeur"] <= 3 else "cadre"
            del e["source"]
    for cadre in [e for e in elements if e["type"] == "cadre"]:
        cotes = [e for e in elements if e["type"] == "trait" and borde(e, cadre)]
        if len(cotes) == 4:
            elements = [e for e in elements if not any(e is c for c in cotes)]
            if "couleur" in cotes[0]:
                cadre.update(bordure=cotes[0]["couleur"], epaisseur=min(cotes[0]["largeur"], cotes[0]["hauteur"]))
    return elements


def borde(trait, cadre):
    """Le trait longe un côté du cadre, sur toute sa longueur et à l'intérieur : c'est sa bordure."""
    for debut, taille, autre, epaisseur in (("x", "largeur", "y", "hauteur"), ("y", "hauteur", "x", "largeur")):
        meme_longueur = abs(trait[debut] - cadre[debut]) <= 0.1 and abs(trait[taille] - cadre[taille]) <= 0.1
        if meme_longueur and (abs(trait[autre] - cadre[autre]) <= 0.1 or
                              abs(trait[autre] + trait[epaisseur] - cadre[autre] - cadre[epaisseur]) <= 0.1):
            return True
    return False


def suites(textes):
    """Toutes les suites de textes consécutifs, des plus courtes aux plus longues."""
    for n in range(1, len(textes) + 1):
        for i in range(len(textes) - n + 1):
            yield textes[i:i + n]


def apparier_textes(java, unity):
    """Paires (Element, Element ou None), et textes Unity sans équivalent."""
    paires, reste = [], list(unity)
    libres = list(java)
    # Même texte. Entre plusieurs candidats identiques, le plus proche.
    while True:
        choix = [(Element(*a).distance(Element(*b)), len(a) + len(b), i, a, b)
                 for i, (a, b) in enumerate(correspondances(libres, reste))]
        if not choix:
            break
        _, _, _, a, b = min(choix, key=lambda c: c[:3])
        paires.append((Element(*a), Element(*b)))
        libres = [e for e in libres if not any(e is m for m in a)]
        reste = [e for e in reste if not any(e is m for m in b)]
    # Texte différent : ressemblant, ou à la même place.
    for a in sorted(libres, key=lambda e: -len(e["texte"])):
        ea = Element(a)
        proches = []
        for b in reste:
            eb = Element(b)
            ressemblance = difflib.SequenceMatcher(None, ea.texte, eb.texte).ratio()
            if ressemblance >= 0.6 or ea.distance(eb) <= TOLERANCE_TEXTE:
                proches.append((-ressemblance, ea.distance(eb), id(b), b))
        if proches:
            b = min(proches)[3]
            reste = [e for e in reste if e is not b]
            paires.append((ea, Element(b)))
        else:
            paires.append((ea, None))
    return paires, [Element(e) for e in reste]


def correspondances(java, unity):
    """Couples de suites au même texte, l'une au moins d'un seul élément."""
    par_texte = {}
    for suite in suites(unity):
        par_texte.setdefault(Element(*suite).texte, []).append(suite)
    for a in suites(java):
        for b in par_texte.get(Element(*a).texte, ()):
            if len(a) == 1 or len(b) == 1:
                yield a, b


def apparier_boites(java, unity):
    """Images et cadres : même nom de texture si Unity le donne, sinon la boîte la plus proche du même type."""
    paires, reste = [], [Element(e) for e in unity]
    libres = [Element(e) for e in java]
    couples = sorted(((not (a.source and a.source == b.source), a.distance(b), i, j)
                      for i, a in enumerate(libres) for j, b in enumerate(reste)
                      if a.type == b.type and (a.source == b.source or not a.source or not b.source)))
    pris_a, pris_b = {}, set()
    for autre_nom, distance, i, j in couples:
        # Sans nom commun, une boîte éloignée est une autre boîte, pas la même déplacée.
        if i in pris_a or j in pris_b or autre_nom and distance > RAYON:
            continue
        pris_a[i] = j
        pris_b.add(j)
    paires = [(a, reste[pris_a[i]] if i in pris_a else None) for i, a in enumerate(libres)]
    return paires, [b for j, b in enumerate(reste) if j not in pris_b]


def desordre(paires):
    """Éléments d'une colonne du Java que l'autre version affiche dans un autre ordre de lecture."""
    colonnes = {}
    for a, b in paires:
        if b is not None:
            colonnes.setdefault(round(a.x0), []).append((a, b))
    fautifs = []
    for colonne in colonnes.values():
        colonne.sort(key=lambda p: p[0].milieu)
        # Plus longue suite déjà dans l'ordre : ce qui n'en fait pas partie a changé de place.
        suites_ordonnees = []
        for i, (_, b) in enumerate(colonne):
            avant = [suite for suite in suites_ordonnees if apres(colonne[suite[-1]][1], b)]
            suites_ordonnees.append(max(avant, key=len, default=[]) + [i])
        gardes = max(suites_ordonnees, key=len)
        fautifs += [p for i, p in enumerate(colonne) if i not in gardes]
    return fautifs


def apres(b1, b2):
    """b2 se lit après b1 : plus bas, ou à droite sur la même ligne."""
    if abs(b1.milieu - b2.milieu) <= TOLERANCE_TEXTE:
        return b2.x0 >= b1.x0
    return b2.milieu > b1.milieu


def bord(colonnes):
    """Place, en px, où le dessin d'une ligne atteint la moitié de sa force."""
    i = int(np.argmax(colonnes >= 0.5))
    return i + 0.5 - (colonnes[i] - 0.5) / (colonnes[i] - colonnes[i - 1])


def mesurer_lettres(elements, image):
    """Note dans chaque texte les bords gauche et droit de ses lettres sur l'image, si rien d'autre n'est dessiné autour."""
    for e in (e for e in elements if e["type"] == "texte"):
        bas = e["y"] + e["hauteur"]
        if e.get("base") and "\n" not in e["texte"]:  # Comme la boîte du Java : sans ce qui descend sous la ligne.
            bas = min(bas, e["base"])
        gauche, haut = int(e["x"]) - MARGE_DES_LETTRES, max(0, int(e["y"]))
        droite, bas = int(e["x"] + e["largeur"]) + MARGE_DES_LETTRES + 1, min(TAILLE[1], int(bas) + 1)
        if gauche < 0 or droite > TAILLE[0] or haut >= bas or any(gene(o, gauche, haut, droite, bas) for o in elements if o is not e):
            continue
        pixels = np.asarray(image.crop((gauche, haut, droite, bas)), dtype=float)
        teintes, nombres = np.unique(pixels.reshape(-1, 3), axis=0, return_counts=True)
        dessin = np.abs(pixels - teintes[nombres.argmax()]).max(axis=(0, 2))
        if nombres.max() < 0.25 * nombres.sum() or max(dessin[0], dessin[-1]) >= 0.5 * dessin.max():
            continue
        dessin /= dessin.max()
        e["lettres"] = (gauche + bord(dessin), droite - bord(dessin[::-1]))


def gene(autre, x0, y0, x1, y1):
    """Vrai si un autre élément est dessiné dans la zone ; un cadre n'y est qu'un fond s'il la contient."""
    a0, b0, a1, b1 = autre["x"], autre["y"], autre["x"] + autre["largeur"], autre["y"] + autre["hauteur"]
    if autre["type"] in ("cadre", "image") and a0 < x0 and b0 < y0 and a1 > x1 and b1 > y1:
        return False
    return a0 < x1 and x0 < a1 and b0 < y1 and y0 < b1


def hors_tolerance(element, dx, dy, tolerance_texte):
    if element.type != "texte":
        return max(abs(dx), abs(dy)) > TOLERANCE
    largeur = max(tolerance_texte, LARGEUR_DES_TITRES) if element.police == POLICE_DES_TITRES else tolerance_texte
    return abs(dx) > largeur or abs(dy) > tolerance_texte


def comparer(java, unity, tolerance_texte=TOLERANCE_TEXTE):
    """Renvoie [(genre, Element Java ou None, Element Unity ou None, détail)], et les couples appariés."""
    ecarts, couples = [], []
    for apparier, est_texte in ((apparier_textes, True), (apparier_boites, False)):
        paires, reste = apparier(*([e for e in liste if (e["type"] == "texte") == est_texte] for liste in (java, unity)))
        ecarts += [("en_trop", None, b, "en trop dans Unity") for b in reste]
        for a, b in paires:
            if b is None:
                ecarts.append(("absent", a, None, "absent d'Unity"))
                continue
            couples.append((a, b))
            if a.texte != b.texte:
                ecarts.append(("texte", a, b, f"devient {b.nom}"))
            if est_texte:
                if a.police != b.police:
                    ecarts.append(("police", a, b, f"police {b.police} au lieu de {a.police}"))
                if abs((a.taille or 0) - (b.taille or 0)) > 0.1:
                    ecarts.append(("taille", a, b, f"taille {b.taille} au lieu de {a.taille}"))
                if a.couleur != b.couleur:
                    ecarts.append(("couleur", a, b, f"couleur {b.couleur or 'inconnue'} au lieu de {a.couleur}"))
                if a.texte == b.texte and a.lignes != b.lignes:
                    ecarts.append(("lignes", a, b, f"coupé en {' / '.join(b.lignes)}"))
            elif a.couleur:  # Ni les images, ni l'habillage du champ de nom.
                if a.couleur != b.couleur:
                    ecarts.append(("couleur", a, b, f"fond {b.couleur or 'inconnu'} au lieu de {a.couleur}"))
                if a.bordure != b.bordure:
                    ecarts.append(("bordure", a, b, f"bordure {b.bordure or 'absente'} au lieu de {a.bordure or 'rien'}"))
                elif a.epaisseur and abs(a.epaisseur - (b.epaisseur or 0)) > TOLERANCE:
                    ecarts.append(("bordure", a, b, f"bordure de {b.epaisseur or 0} px au lieu de {a.epaisseur}"))
            dx, dy = a.ecart(b)
            if hors_tolerance(a, dx, dy, tolerance_texte):
                ecarts.append(("deplace", a, b, f"déplacé de ({dx:+.1f}, {dy:+.1f}) px"))
        if est_texte:
            ecarts += [("ordre", a, b, "à un autre rang dans sa liste") for a, b in desordre(paires)]
    return ecarts, couples


def unie(image):
    return all(bas == haut for bas, haut in image.getextrema())


def invisibles(elements, image):
    """Éléments d'Unity dont la boîte n'a qu'une couleur sur l'image, 2 px autour compris."""
    ecarts = []
    for e in map(Element, elements):
        zone = (max(0, int(e.x0) - 2), max(0, int(e.y0) - 2), min(TAILLE[0], int(e.x1) + 3), min(TAILLE[1], int(e.y1) + 3))
        if zone[0] >= zone[2] or zone[1] >= zone[3] or unie(image.crop(zone)):
            ecarts.append(("invisible", None, e, "annoncé, mais rien n'est dessiné à cette place"))
    return ecarts


def canaux(couleur):
    return tuple(int(couleur[i:i + 2], 16) for i in (1, 3, 5))


def proches(a, b, tolerance):
    return all(abs(x - y) <= tolerance for x, y in zip(a, b))


def chevauche(a, b):
    return a.x0 < b.x1 and b.x0 < a.x1 and a.y0 < b.y1 and b.y0 < a.y1


def couleurs(image, element, retrait=0):
    """[(nombre de pixels, couleur)] dans la boîte d'un élément, sans son bord."""
    zone = (max(0, int(element.x0) + retrait), max(0, int(element.y0) + retrait),
            min(TAILLE[0], int(element.x1) - retrait), min(TAILLE[1], int(element.y1) - retrait))
    return image.crop(zone).getcolors(TAILLE[0] * TAILLE[1]) if zone[0] < zone[2] and zone[1] < zone[3] else []


def fonds_affiches(elements, fond, image):
    """Cadres opaques, et textes posés dessus, dont le fond n'a pas sur l'image la couleur annoncée."""
    elements = [Element(e) for e in elements]
    opaques = [e for e in elements if e.type == "cadre" and len(e.couleur) == 7]
    images = [e for e in elements if e.type == "image"]
    ecarts = []
    for e in elements:
        retrait, attendu = 0, None
        if any(e is c for c in opaques):
            retrait, attendu = int(e.epaisseur or 0) + 2, e.couleur
        elif e.type == "texte" and not any(chevauche(e, i) for i in images):
            x, y = (e.x0 + e.x1) / 2, (e.y0 + e.y1) / 2
            dessous = [c for c in opaques if c.x0 <= x <= c.x1 and c.y0 <= y <= c.y1]
            attendu = min(dessous, key=lambda c: (c.x1 - c.x0) * (c.y1 - c.y0)).couleur if dessous else fond
        vues = couleurs(image, e, retrait) if attendu else []
        if vues and not proches(max(vues)[1], canaux(attendu), ECART_DE_FOND):
            ecarts.append(("fond", None, e, f"affiché sur un fond #{'%02X%02X%02X' % max(vues)[1]} au lieu de {attendu}"))
    return ecarts


@functools.lru_cache(maxsize=None)
def voile(source):
    """(couleur RVBA, part de la surface) du plus grand aplat translucide d'une image du Java, ou None s'il est négligeable."""
    chemin = RACINE / "assets" / (source or "")
    if not chemin.is_file():
        return None
    with Image.open(chemin) as im:
        surface = im.width * im.height
        nombre, couleur = max((c for c in im.convert("RGBA").getcolors(surface) if 0 < c[1][3] < 255), default=(0, None))
    return (couleur, nombre / surface) if nombre >= 0.05 * surface else None


def voiles_affiches(couples, elements, image, monde):
    """Voiles qui ne donnent pas sur le monde le mélange du Java. Un cadre posé par-dessus empêche d'en juger."""
    cadres = [Element(e) for e in elements if e["type"] == "cadre"]
    ecarts = []
    for a, b in couples:
        aplat = voile(a.morceaux[0].get("source")) if a.type == "image" else None
        if aplat is None or a.source != b.source or any(chevauche(b, c) for c in cadres):
            continue
        (*couleur, alpha), part = aplat
        attendu = [(c * alpha + m * (255 - alpha)) / 255 for c, m in zip(couleur, monde)]
        justes = sum(n for n, c in couleurs(image, b) if proches(c, attendu, ECART_DE_VOILE))
        # Une icône peut en couvrir une partie.
        if justes < 0.2 * part * (b.x1 - b.x0) * (b.y1 - b.y0):
            ecarts.append(("voile", a, b, f"voile affiché autrement que #{'%02X%02X%02X' % tuple(map(round, attendu))}, le mélange du Java"))
    return ecarts


def empreinte(chemin):
    return hashlib.sha256(chemin.read_bytes()).hexdigest()


def charger_lancement(dossier):
    """Manifeste d'UiCaptureTests : date, couleur du monde, et empreintes des fichiers écrits par ce lancement."""
    chemin = dossier / MANIFESTE
    if not chemin.exists():
        raise ErreurInterface(f"{chemin} absent : rien ne dit de quel lancement viennent ces captures")
    lancement = json.loads(chemin.read_text(encoding="utf-8"))
    if not {"debut", "monde", "etats"} <= set(lancement) or not re.fullmatch(r"#(00|FF){3}", lancement["monde"]) \
            or lancement["monde"] in ("#000000", "#FFFFFF"):
        raise ErreurInterface(f"{chemin} : format invalide, ou monde sans couleur vive")
    return lancement


def lire_capture(dossier, nom, lancement):
    """(image, éléments, fond plein, None), ou (None, None, None, [ce qui manque])."""
    fichiers = [dossier / f"{nom}{s}" for s in (".png", ".json")]
    manquants = [f.name for f in fichiers if not f.exists()]
    manquants = manquants or [f"{f.name} (d'un autre lancement)" for f in fichiers
                              if lancement["etats"].get(nom, {}).get(f.suffix) != empreinte(f)]
    if manquants:
        return None, None, None, manquants
    image, elements = lire_image(fichiers[0]), charger(fichiers[1])
    if unie(image):
        return None, None, None, [f"{nom}.png (image unie)"]
    monde = canaux(lancement["monde"])
    if not plein_ecran(nom) and sum(n for n, c in image.getcolors(TAILLE[0] * TAILLE[1]) if c == monde) < 0.01 * TAILLE[0] * TAILLE[1]:
        return None, None, None, [f"{nom}.png (monde {lancement['monde']} invisible)"]
    return image, elements, json.loads(fichiers[1].read_text(encoding="utf-8")).get("fond"), None


def plein_ecran(nom):
    return any(fnmatchcase(nom, m) for m in PLEIN_ECRAN)


def fond_plein(nom, fond):
    """Le fond qui couvre tout l'écran : exigé pour les menus et le diaporama, de trop ailleurs."""
    attendu = FOND_PLEIN if plein_ecran(nom) else None
    if fond == attendu:
        return []
    ecran = Element({"id": "de tout l'écran", "type": "cadre", "x": 0, "y": 0, "largeur": TAILLE[0], "hauteur": TAILLE[1], "couleur": fond})
    return [("fond", None, ecran, f"fond {fond or 'absent'} au lieu de {attendu or 'rien : le monde doit se voir'}")]


def boite(element):
    return element and [round(v, 2) for v in (element.x0, element.y0, element.x1, element.y1)]


def charger_voulus(chemin=VOULUS):
    """Liste de {"numero", "etats", "ecart", "element", "raison", "valide", ...} ; etats et element acceptent * et ?.

    Une entrée dont le numéro n'est pas dans l'inventaire ne vaut pas mieux qu'une entrée non validée.
    """
    connus = set(re.findall(r"\*\*((?:BUG|CHOIX)-\d+)\*\*", INVENTAIRE.read_text(encoding="utf-8")))
    voulus = json.loads(chemin.read_text(encoding="utf-8"))["ecarts"]
    for v in voulus:
        manquants = {"numero", "etats", "ecart", "element", "raison", "valide"} - set(v)
        remplace = v["ecart"] == "texte"
        if (manquants or v["ecart"] not in GENRES or not isinstance(v["valide"], bool) or ("fragment" in v) != remplace
                or (("attendu" in v) != (remplace or v["ecart"] == "couleur") if v["ecart"] != "deplace"
                    else v["valide"] and len(v.get("attendu", ())) != 2)):
            raise ErreurInterface(f"écart voulu mal écrit : {v}")
        if "zone" in v and (v["ecart"] != "en_trop" or len(v["zone"]) != 4):
            raise ErreurInterface(f"écart voulu mal écrit : {v}")
        v["statut"] = "numéro absent de l'inventaire" if v["numero"] not in connus else "validé" if v["valide"] else "non validé"
    return voulus


def entree_voulue(voulus, etat, genre, a, b, tolerance_texte=TOLERANCE_TEXTE):
    """Entrée qui décrit l'écart entre a (Java) et b (Unity) ; une entrée validée passe avant une simple proposition."""
    element = a or b
    cle = element.texte if element.type == "texte" else element.source or element.type
    for v in sorted(voulus, key=lambda v: v["statut"] != "validé"):
        if genre == "couleur" and v["ecart"] == genre and b.couleur != v["attendu"].upper():
            continue
        if genre == "texte" and v["ecart"] == genre and b.texte != a.texte.replace(v["fragment"], v["attendu"]):
            continue
        if genre == "en_trop" and "zone" in v:
            x, y, l, h = v["zone"]
            if element.x0 < x or element.y0 < y or element.x1 > x + l or element.y1 > y + h:
                continue
        if genre == "deplace" and v["ecart"] == genre and "attendu" in v:
            if hors_tolerance(a, *(d - voulu for d, voulu in zip(a.ecart(b), v["attendu"])), tolerance_texte):
                continue
        if v["ecart"] == genre and fnmatchcase(etat, v["etats"]) and fnmatchcase(cle, v["element"]):
            return v
    return None


def corriger(elements, voulus, etat):
    """Applique les corrections de texte validées. Renvoie celles qui ont servi."""
    servies = []
    for v in voulus:
        if v["ecart"] != "texte" or v["statut"] != "validé" or not fnmatchcase(etat, v["etats"]):
            continue
        for e in elements:
            if e["type"] == "texte" and v["fragment"] in e["texte"] and fnmatchcase(normaliser(e["texte"]), v["element"]):
                servies.append((v, e["texte"]))
                e.update(texte=e["texte"].replace(v["fragment"], v["attendu"]), corrige=True)
    return servies


def excuse(ecart):
    return bool(ecart[4] and ecart[4]["statut"] == "validé")


def cote_a_cote(image_java, image_unity, ecarts):
    """Java à gauche, Unity à droite. `ecarts` : (genre, a, b, détail, entrée voulue)."""
    image = Image.new("RGB", (2 * TAILLE[0] + 8, TAILLE[1] + 24), (40, 40, 48))
    d = ImageDraw.Draw(image)
    for i, (titre, im) in enumerate((("JAVA", image_java), ("UNITY", image_unity))):
        image.paste(im, (i * (TAILLE[0] + 8), 24))
        d.text((i * (TAILLE[0] + 8) + 6, 6), titre, fill="white")
    for _, a, b, _, v in sorted(ecarts, key=lambda e: not excuse(e)):
        for i, e in enumerate((a, b)):
            if e:
                x, y = i * (TAILLE[0] + 8), 24
                d.rectangle((e.x0 + x - 3, e.y0 + y - 3, e.x1 + x + 3, e.y1 + y + 3), outline=JAUNE if v and v["statut"] == "validé" else ROUGE, width=2)
    return image


def image_du_java(images, java, nom):
    """Celle du jeu aux textes corrigés, s'il a rendu cet état une seconde fois."""
    return images / ("corrige" if (java / "corrige" / f"{nom}.json").exists() else "") / f"{nom}.png"


def lire_image(chemin):
    with Image.open(chemin) as im:
        if im.size != TAILLE:
            raise ErreurInterface(f"{chemin} : {im.size[0]}x{im.size[1]}, attendu {TAILLE[0]}x{TAILLE[1]}")
        return im.convert("RGB")


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("unity", type=Path, help="dossier des captures Unity")
    p.add_argument("--java", type=Path, default=REFERENCE, help="dossier des .json du Java")
    p.add_argument("--images", type=Path, default=DOSSIER, help="dossier des .png du Java, écrits par ecrans_java.py")
    p.add_argument("--etats", type=lambda s: s.split(","), default=["*"], help="noms séparés par des virgules, * et ? admis")
    p.add_argument("--tolerance-texte", type=float, default=TOLERANCE_TEXTE, help="boîte des textes, en px (défaut : 8, provisoire)")
    p.add_argument("--voulus", type=Path, default=VOULUS)
    p.add_argument("--sortie", type=Path, default=DOSSIER / "comparaison")
    o = p.parse_args(argv)
    defauts, rapport, servis = 0, {}, set()
    try:
        voulus = charger_voulus(o.voulus)
        monde = {e["nom"] for e in json.loads(ETATS.read_text(encoding="utf-8"))["etats"] if e.get("monde")}
        noms = sorted(c.stem for c in o.java.glob("*.json")
                      if c.stem not in monde and c.stem != "empreintes" and any(fnmatchcase(c.stem, m) for m in o.etats))
        if not noms:
            raise ErreurInterface(f"aucun état {','.join(o.etats)} dans {o.java}")
        lancement = charger_lancement(o.unity)
        print(f"Captures du lancement du {lancement['debut']}")
        o.sortie.mkdir(parents=True, exist_ok=True)
        for nom in noms:
            image_unity, elements, fond, manquants = lire_capture(o.unity, nom, lancement)
            if manquants:
                defauts += 1
                rapport[nom] = {"manquants": manquants}
                print(f"{nom} : MANQUE {', '.join(manquants)}")
                continue
            # Description changée : le vrai jeu l'a rendue à part, à la place qu'il lui donne.
            corrige = o.java / "corrige" / f"{nom}.json"
            java, servies = charger(corrige if corrige.exists() else o.java / f"{nom}.json"), []
            if corrige.exists():
                origine = normaliser(" ".join(e.get("texte", "") for e in charger(o.java / f"{nom}.json")))
                affiche = normaliser(" ".join(e.get("texte", "") for e in java))
                servies = [(v, v["fragment"]) for v in voulus if v.get("fragment", "\n") in origine and v["statut"] == "validé"
                           and fnmatchcase(nom, v["etats"]) and v["attendu"] in affiche]
            image_java = image_du_java(o.images, o.java, nom)
            image_java = lire_image(image_java) if image_java.exists() else None
            if image_java:
                mesurer_lettres(java, image_java)
                mesurer_lettres(elements, image_unity)
            servies += corriger(java, voulus, nom)
            servis |= {id(v) for v, _ in servies}
            ecarts, couples = comparer(java, elements, o.tolerance_texte)
            ecarts += invisibles(elements, image_unity) + fond_plein(nom, fond) + fonds_affiches(elements, fond, image_unity)
            ecarts += voiles_affiches(couples, elements, image_unity, canaux(lancement["monde"]))
            ecarts = [(*e, entree_voulue(voulus, nom, *e[:3], o.tolerance_texte)) for e in ecarts]
            servis |= {id(e[4]) for e in ecarts if e[4]}
            ignores = [e for e in ecarts if e[0] == "absent" and e[1].source in SPRITES_DU_MONDE and not e[4]]
            ecarts = [e for e in ecarts if not any(e is i for i in ignores)]
            cote_a_cote(image_java or Image.new("RGB", TAILLE, (70, 70, 80)), image_unity, ecarts).save(o.sortie / f"{nom}.png")
            mauvais = sum(not excuse(e) for e in ecarts)
            defauts += mauvais
            print(f"{nom} : {f'{mauvais} défaut(s)' if mauvais else 'conforme'}")
            for e in sorted(ecarts, key=excuse):
                _, a, b, detail, v = e
                note = f" ({v['raison']})" if excuse(e) else f" (proposé sous {v['numero']}, {v['statut']})" if v else ""
                print(f"  {'voulu ' + v['numero'] if excuse(e) else 'DÉFAUT'} : {(a or b).nom} {detail}{note}")
            for v, texte in servies:
                print(f"  voulu {v['numero']} : « {texte} » attendu avec « {v['attendu']} » ({v['raison']})")
            for e in ignores:
                print(f"  non contrôlé : {e[1].nom}, sprite du monde absent de la capture")
            voulus_ici = [(a, b) for g, a, b, d, v in ecarts if g == "deplace" and excuse((g, a, b, d, v))]
            decalages = [a.distance(b) for a, b in couples if not any(a is x and b is y for x, y in voulus_ici)]
            rapport[nom] = {
                "decalage_max": round(max(decalages, default=0), 2),
                "non_controles": [e[1].nom for e in ignores],
                "ecarts": [{"genre": g, "element": (a or b).nom, "detail": d, "java": boite(a), "unity": boite(b), "numero": v and v["numero"],
                            "excuse": excuse((g, a, b, d, v))} for g, a, b, d, v in ecarts]}
        compares = [n for n in noms if "ecarts" in rapport[n]]
        for v in voulus:
            if id(v) not in servis and any(fnmatchcase(n, v["etats"]) for n in compares):
                valide = v["statut"] == "validé" and v["ecart"] != "en_trop"
                defauts += valide
                print(f"{'DÉFAUT : ' if valide else ''}écart voulu jamais constaté : "
                      f"{v['numero']} {v['etats']} {v['ecart']} {v['element']}")
    except (ErreurInterface, OSError, ValueError) as e:
        print(f"erreur : {e}", file=sys.stderr)
        return 2
    (o.sortie / "rapport.json").write_text(json.dumps(rapport, ensure_ascii=False, indent=1), encoding="utf-8")
    print(f"{len(noms)} états, {defauts} défaut(s). Images : {o.sortie}")
    return 1 if defauts else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

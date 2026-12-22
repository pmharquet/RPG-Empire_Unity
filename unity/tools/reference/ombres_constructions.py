"""Contrôle la position des ombres des constructions et des objets sur une capture d'Unity.

  python ombres_constructions.py jour.png --neutre neutre.png --rect 164 48 24 26
  python ombres_constructions.py --captures dossier          toutes les vues et heures de captures.json
  python ombres_constructions.py 9h.png --rect ... --ciel 0.983 0.973 0.968 0.47 0.47 0.48

La forme attendue est recalculée à chaque lancement depuis Data/relief/constructions.json (murs, toits,
tours, remparts, auvents), les escaliers et les niveaux du sol de relief.json et la direction du soleil. Rien n'est repris des
volumes d'ombre d'Unity : c'est ce qui permet de les juger. --revision BRANCHE lit ces deux fichiers dans
une autre branche.

La capture neutre est la même scène sans soleil : la diviser efface l'art et ne laisse que la lumière.
Sans elle, l'art du Java en tient lieu : ce qui bouge n'est alors pas jugé. À une autre heure, seules les
couleurs changent : captures.json, ou --ciel, donne celles de la lumière puis de l'ombre, en linéaire.

Code de sortie : 0 aucun défaut, 1 au moins un défaut, 2 aucun défaut mais contrôle incomplet (une vue ou une heure
de captures.json sans capture, ou rien de mesurable), ou erreur.

Trois défauts, signalés à part, construction par construction :
  absente   la surface qui devrait être à l'ombre est en plein soleil (« en partie » au-delà d'un dixième) ;
  décalée   le bord existe, mais à plus de --tolerance pixels (dx vers la droite, dy vers le haut) ;
  posée     un toit ou un mur visible, que rien ne devrait ombrer, est à l'ombre.
Une ombre inattendue au sol, ou de moins d'une demi-case sur un mur ou un toit, est seulement comptée : une
flèche, un créneau ou un objet couché peut la porter.

Un écart local échoue aussi : le rapport donne le pire, et le nombre de lignes d'image hors tolérance.

Maisons à pignon, une par une dans PIGNONS : leur ombre peut être plus courte de 16 px, sur décision. Les
volumes d'Unity y suivent les marches du relief, sans quoi ils ombreraient à tort le versant est. ECARTS_PIGNONS nomme
les seuls endroits où il peut manquer davantage, 25 px au plus ; le rapport dit lesquels ont servi. ECARTS_CONSTRUCTIONS
et ECARTS_OBJETS font de même, un par un, pour ce qui ne se voit pas en jeu. Un écart accepté qui dépasse sa mesure est un
défaut.

Rebords de plateau derrière lesquels on marche (rebords.json) : leur tuile doit être au soleil, et l'ombre qui part vers
l'est peut avoir une case de moins, ou toute une ligne aux coins de RETARD_COINS, sur décision. Le reste des ombres du relief n'est pas jugé.

Objets dressés (arbres, tonneaux, râteliers, cheminées, lucarnes) : l'ombre attendue est la silhouette de leur dessin
sur la carte, posée au pied que donne objets.json. Chacun a son verdict ; il échoue si plus d'un dixième de son ombre
manque ou est en trop, à --tolerance pixels près. Une cheminée ou une lucarne sur un pan qui descend vers l'est ou
l'ouest n'a pas un pied unique : son ombre est calculée pour le plus haut et le plus bas, et rien n'est jugé entre les
deux.

Sans ombre, exprès : petites plantes, barrières, rochers plats, rondins, troncs couchés et feux de camp ; la liste est dans objets.py,
et une ombre à côté d'eux est inattendue. La fumée des cheminées aussi : son ombre est un défaut, à son nom.

Non contrôlés, et comptés comme tels : les ombres des falaises, des objets couchés ou suspendus, des cheminées dont le
toit n'est pas dans le relevé (nommées, à regarder à l'œil), celle que reçoit un objet, les remparts obliques et les
façades coupées par la carte (le relevé n'en donne pas la forme), tout pixel dont la hauteur est inconnue (objet,
falaise), et ceux qu'une lampe éclaire : leur couleur sort de celles du ciel.

Formes que le relevé ne donne pas : toits à 45°, comme dans le relief ; couronne de tour d'une ligne ; pied
de tour arrondi, mesuré dans le dessin. La profondeur d'une tour et la hauteur de son cône restent inconnues :
l'ombre est calculée pour la plus petite et la plus grande forme compatibles avec le dessin, et rien n'est jugé
entre les deux.

Écrit dans sortie/ombres/ : <nom>.png (rouge : ombre posée ou en trop, jaune : manquante, vert : juste,
bleu : non contrôlé) et rapport.json.
Codes de sortie : 0 tout est juste, 1 au moins un défaut, 2 entrée invalide.
"""
import argparse
import json
import subprocess
import sys
from dataclasses import dataclass, field
from pathlib import Path

import numpy as np
from PIL import Image

import objets
from carte import PEINTES, PORTEES, RACINE, SORTIE, Carte, ErreurReference
from ombres import LINEAIRE

DONNEES = "unity/Assets/RpgEmpire/Data"
T = 48
SOLEIL = (0.5, -1.0, 1.0)
JOUR = {"lit": [1, 1, 1], "shade": [0.48, 0.48, 0.48]}
TOLERANCE = 2        # px, shadowPositionTolerancePx de captures.json
RACCOURCI = 16       # px d'ombre en moins admis pour les seules maisons à pignon nommées ici
PIGNONS = (
    "cathedrale-nef", "chateau-aile-ouest", "village-102-85", "village-118-90", "village-91-95", "ville-0-3",
    "ville-0-34", "ville-0-65", "ville-1-21", "ville-1-52", "ville-10-37", "ville-14-19", "ville-15-39",
    "ville-20-30", "ville-21-3", "ville-3-1", "ville-30-20", "ville-32-36", "ville-36-34", "ville-40-21",
    "ville-44-38", "ville-48-31", "ville-54-23", "ville-54-38", "ville-6-26", "ville-6-39", "ville-6-57",
    "ville-8-11"
)
# Écarts nommés, sur décision : {maison: {(endroit, construction qui reçoit l'ombre): px en moins au plus}}. L'endroit est
# le bout arrière du faîte de la maison, ou le haut du mur voisin qui reçoit l'ombre, où le nombre de lignes est borné aussi :
# (px, lignes) ; l'aile ouest du château est admise d'un bout à l'autre. Au-delà d'une de ces mesures, à TOLERANCE près, la
# maison est en défaut.
FAITE, HAUT_DU_MUR, PARTOUT, AU_SOL = "faîte", "haut du mur", "toute la maison", "sol"
ECARTS_PIGNONS = {
    "cathedrale-nef": {(FAITE, "rempart-nord-ouest"): 23, (HAUT_DU_MUR, "cathedrale-transept"): (25, 4)},
    "chateau-aile-ouest": {(PARTOUT, "chateau-corps"): 25, (PARTOUT, "chateau-annexe-ouest"): 22},
    "village-118-90": {(FAITE, AU_SOL): 23},
    "village-91-95": {(FAITE, AU_SOL): 23},
    "ville-0-3": {(FAITE, AU_SOL): 23},
    "ville-0-34": {(FAITE, "ville-0-40"): 22},
    "ville-1-21": {(FAITE, "ville-0-27"): 22},
    "ville-1-52": {(FAITE, "ville-0-58"): 22},
    "ville-14-19": {(FAITE, "ville-12-26"): 22},
    "ville-15-39": {(FAITE, "ville-14-44"): 22},
    "ville-20-30": {(FAITE, AU_SOL): 23},
    "ville-21-3": {(FAITE, AU_SOL): 23},
    "ville-3-1": {(FAITE, "ville-4-4"): 23},
    "ville-30-20": {(HAUT_DU_MUR, "ville-34-21"): (24, 12)},
    "ville-32-36": {(FAITE, AU_SOL): 17},
    "ville-36-34": {(FAITE, "ville-37-37"): 23},
    "ville-44-38": {(FAITE, "rempart-nord"): 17, (HAUT_DU_MUR, "ville-48-46"): (25, 4)},
    "ville-48-31": {(FAITE, AU_SOL): 23},
    "ville-54-23": {(FAITE, "ville-52-30"): 22},
    "ville-54-38": {(FAITE, "rempart-nord"): 23, (FAITE, "rempart-est"): 18},
    "ville-6-26": {(FAITE, "ville-4-33"): 22},
    "ville-6-39": {(FAITE, "ville-4-46"): 22},
    "ville-6-57": {(FAITE, "ville-4-64"): 22},
    "ville-8-11": {(FAITE, AU_SOL): 23},
}
# Ombres trop courtes, acceptées parce qu'elles ne se voient pas à la taille du jeu, ou sur décision : px en moins au plus,
# mesurés sur les captures du 22/12/2026, ou dans les volumes pour le mausolée.
ECARTS_CONSTRUCTIONS = {
    "tour-porte-ouest-sud": 8,  # l'eau du bas du pont-levis (ligne 59) est restée au niveau du tablier
    "tour-porte-sud-ouest": 3,  # 2,5 px en moyenne, contre 1 px dans les volumes : le reste vient du rendu
    "mausolee": 29,             # le volume suit la terrasse, plus étroite que le mur : 18 px à droite, 23 à gauche, 29 en pointe
}
# Même règle pour des objets, un par un, ou sur décision : {(objet, colonne, ligne): (px manquants, px en trop)}
# au plus. À 0, la limite ordinaire vaut toujours : une ombre en trop acceptée n'excuse pas une ombre absente.
ECARTS_OBJETS = {
    ("arbuste", 44, 53): (0, 200),  # l'ombre continue entre deux créneaux, plus bas que le dessin
    ("echelle", 51, 30): (0, 80),   # traits d'un pixel sous les barreaux
    ("echelle", 99, 87): (0, 60),   # idem
    ("tonneaux-couches", 11, 35): (0, 630),  # retourné sur la carte, pas dans les volumes : son ombre est décalée de 16 px
    ("enclume", 53, 29): (485, 0),  # toute son ombre : elle tombe sous le bord du toit voisin, pris ici pour la façade
}
# Rebords de plateau derrière lesquels on marche : {(colonne, ligne): (niveau du sol, niveau dessiné)}. La tuile montre le
# plateau, mais les volumes s'arrêtent une case avant elle.
REBORDS = {(x, l): (sol, dessine) for x, l, sol, dessine in
           json.loads((Path(__file__).parent / "rebords.json").read_text(encoding="utf-8"))["rebords"]}
RETARD_REBORD = T    # px : ombre en moins à l'est d'un rebord, admise sur décision
# Coins nord-est de plateaux hauts de 3 niveaux : il y manque toute la ligne d'ombre. Celle du dessous doit être entière.
RETARD_COINS = {(26, 182): 72, (27, 159): 72, (30, 156): 72, (33, 155): 72, (64, 127): 72}
RAYON = 72           # px : décalage maximal cherché de part et d'autre du bord attendu
LARGEUR = 4          # px moyennés de chaque côté d'un bord
LAMPE = 0.1          # part de la pleine lumière hors des couleurs du ciel, au-delà de laquelle une lampe éclaire
DROITS = 8           # px : un bord n'est mesuré vers le haut que s'il est horizontal, l'oblique l'est vers la droite
BORD_MINIMAL = 24    # px de bord mesurés sous lesquels on ne juge pas une construction
ABSENCE_MINIMALE = T * T // 4  # px d'ombre attendue au-delà desquels son absence totale se juge
FONDU = 3            # px qu'un bord oblique adouci ajoute à la mesure d'une seule ligne
# Lignes, ou colonnes, hors tolérance qui font échouer une ombre juste ailleurs. Mesuré sur les vues de captures.json :
# 0 pour une ombre juste, 5 au plus de bruit (extrémité d'un auvent), 21 au moins pour un vrai écart.
LIGNES_AU_DELA = 8
SURFACE_MINIMALE = T * T // 2  # px d'ombre posée ou manquante : une flèche ou un créneau, non décrits, en fait moins
COURONNE = 1
HORS_CONTROLE = 99   # hauteur donnée à une emprise qui passe devant tout le reste
AUVENT = 0.1         # épaisseur minimale d'un toit ouvert dessous
ARRONDI = 0.65        # courbe du pied d'une tour de rayon 1, mesurée dans le dessin
DEBORD_CONE = (0.33, 0.46)  # le plus petit et le plus grand des cônes dessinés
ENFONCEMENT_EAU = 0.25
EPAISSEUR_TABLIER = 0.2  # au plus : on ne voit que le nez d'un pont, qui cache ou non l'ombre en dessous
HAUTEUR_PORTE = 2        # lignes sous le linteau d'une porte de rempart, au bout de son pont-levis
CRENEAUX = 0.65           # lignes de créneaux dessinées derrière un rempart est-ouest, au-delà de son mur
# Remparts nord-sud dont le bout sud-est est coupé en biais, d'une case, pour rejoindre le suivant.
COINS_COUPES = ("rempart-sud-interieur",)
# Pied d'une façade est oblique : (x, ligne) de ses deux bouts. Le relevé ne le dit que dans sa note.
OBLIQUES = {"chateau-bloc-est": ((181, 58), (182, 59))}
# Part de l'ombre d'un objet, manquante ou en trop, qui le fait échouer, si elle fait aussi plus de T px. Mesuré : 39 px au
# plus pour un objet juste sur la capture du Port du 22 décembre, 83 px et 14 % au moins pour un vrai écart.
ECART_OBJET = 0.1
OBJET_MINIMAL = 200  # px d'ombre visible sous lesquels on ne juge pas un objet
FOND = -2.0
RIEN, SOL, MUR, TOIT = range(4)


@dataclass
class Solide:
    """Convexe : a·x + b·y + c·z <= d pour chaque plan. x vers la droite, y vers le haut, z vers le fond."""
    nom: str
    plans: np.ndarray
    boite: tuple  # x0, x1, y1, z0, z1

    @classmethod
    def creer(cls, nom, x0, x1, y1, z0, z1, *autres):
        plans = [(-1, 0, 0, -x0), (1, 0, 0, x1), (0, -1, 0, -FOND), (0, 1, 0, y1), (0, 0, -1, -z0), (0, 0, 1, z1)]
        return cls(nom, np.array([*plans, *autres], float), (x0, x1, y1, z0, z1))


@dataclass
class Construction:
    nom: str
    solides: list
    surfaces: list  # (genre, x0, x1, ligne0, ligne1, hauteur(x, ligne))
    possibles: list = field(default_factory=list)  # solides de la plus grande forme, si elle est incertaine
    porte_des_objets: bool = False  # créneaux dressés sur le toit, absents du relevé
    en_pente: bool = False          # toit à deux pans, seul à porter cheminées et lucarnes
    pignon: bool = False
    endroits: dict = field(default_factory=dict)  # lignes d'image (bas, haut) des endroits d'ECARTS_PIGNONS


def lire_json(chemin, revision=None):
    if revision:
        lu = subprocess.run(["git", "show", f"{revision}:{chemin}"], cwd=RACINE, capture_output=True, encoding="utf-8",
                            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        if lu.returncode:
            raise ErreurReference(f"{revision} : {chemin} illisible")
        return json.loads(lu.stdout)
    try:
        return json.loads((RACINE / chemin).read_text(encoding="utf-8"))
    except FileNotFoundError:
        raise ErreurReference(f"{chemin} absent de cette branche : la fusionner, ou donner --revision") from None


def construire(releve, relief):
    """(constructions, noms de celles que le relevé ne décrit pas assez)."""
    res, ignorees = [], []
    for b in releve["batiments"]:
        construction = terrasse(b, relief["niveaux"]) if b["toit"] == "terrasse" else batiment(b)
        res.append(construction) if construction else ignorees.append(b["id"])
    res += [tour(t) for t in releve["tours"]] + [auvent(a) for a in releve.get("auvents", ())]
    res += [escalier(e, relief["niveaux"]) for e in relief["escaliers"] if e["sens"] == "monte vers le nord"]
    a_pignon = {b["id"] for b in releve["batiments"] if b["toit"] == "deux-pans-faitage-nord-sud"}
    for c in res:
        c.pignon = c.nom in PIGNONS and c.nom in a_pignon
    res += [pont(p) for p in relief["ponts"]]
    for r in releve["remparts"]:
        if r["axe"] == "oblique":
            ignorees.append(r["id"])
            # Son emprise, créneaux compris, n'est ni un sol ni une surface de hauteur connue.
            res.append(Construction(r["id"], [], [(RIEN, r["x0"], r["x1"] + 1, r["l0"], r["l1"] + 2, lambda x, l: HORS_CONTROLE)]))
            continue
        x0, x1, haut = r["x0"], r["x1"] + 1, r["niveauPied"] + r["hauteur"]
        surfaces = [(TOIT, x0, x1, r["l0"], r["l1"] + 1, lambda x, l, haut=haut: haut)]
        # Par morceaux : (x0, x1, ligne du bas de la façade, plan du dessous).
        murs = [(x0, x1, r["pied"], ())]
        for p in relief["ponts"]:
            if p["type"] == "pont-levis" and r["axe"] == "est-ouest" and p["l1"] + 1 == r["pied"] and x0 <= p["x0"] and p["x1"] < x1:
                # Sous le linteau, on voit le sol du passage, que les piédroits ombrent, pas la façade.
                g, d, linteau = p["x0"], p["x1"] + 1, r["niveauPied"] + HAUTEUR_PORTE
                murs = [(x0, g, r["pied"], ()), (g, d, r["pied"] + HAUTEUR_PORTE, [(0, -1, 0, -linteau)]), (d, x1, r["pied"], ())]
        if r["pied"] is not None:
            surfaces += [(MUR, g, d, bas, r["l0"], lambda x, l, r=r: l - r["pied"] + r["niveauPied"]) for g, d, bas, _ in murs]
        coin = [(1, 0, -1, x1 - (r["l0"] - haut) - 1)] if r["id"] in COINS_COUPES else []
        formes = [[Solide.creer(r["id"], g, d, haut, r["l0"] - haut, r["l1"] + 1 - haut - retrait, *plans, *biais) for g, d, _, plans in murs]
                  for retrait, biais in ((CRENEAUX if r["axe"] == "est-ouest" else 0, coin), (0, []))]
        res.append(Construction(r["id"], formes[0], surfaces, formes[1]))
    return res, ignorees


def pont(p):
    """Tablier plat, sans rien dessous : l'eau et le fossé sont plus bas que lui."""
    x0, x1, haut = p["x0"], p["x1"] + 1, p["niveauTablier"]

    def tablier(epaisseur):
        return Solide.creer(p["id"], x0, x1, haut, p["l0"] - haut, p["l1"] + 1 - haut, (0, -1, 0, epaisseur - haut))

    return Construction(p["id"], [tablier(0.01)], [(SOL, x0, x1, p["l0"], p["l1"] + 1, lambda x, l: haut)], [tablier(EPAISSEUR_TABLIER)])


def batiment(b):
    if b["hauteurFacade"] is None:
        return None
    nom, x0, x1, pied, bas = b["id"], b["x0"], b["x1"] + 1, b["pied"], b["niveauPied"]
    z0, egout, l1 = pied - bas, bas + b["hauteurFacade"], b.get("toitL1", pied) + 1
    toit = b["toit"]
    mur = (MUR, x0, x1, pied, pied + b["hauteurFacade"], lambda x, l: l - z0)
    if toit == "deux-pans-faitage-est-ouest":
        p = b["lignesToit"]
        solide = Solide.creer(nom, x0, x1, egout + p / 2, z0, z0 + p, (0, 1, -1, egout - z0), (0, 1, 1, egout + z0 + p))
        # Seul le pan avant se voit : l'autre est dans l'axe du regard.
        return Construction(nom, [solide], [mur, (TOIT, x0, x1, z0 + egout, z0 + egout + p, lambda x, l: egout + (l - z0 - egout) / 2)],
                            en_pente=True)
    if toit == "deux-pans-faitage-nord-sud":
        p, h = b["profondeurEstimee"], b["hauteurPignon"]
        # Maison coupée par le bord ouest de la carte : ses pans restent à 45°, son égout gauche est hors de la carte.
        gauche = min(x0, x1 - 2 * h) if x0 == 0 else x0
        pente = h / ((x1 - gauche) / 2)
        pans = [(pente, 1, 0, egout + pente * x1), (-pente, 1, 0, egout - pente * gauche)]

        def rampant(x, l):
            return egout + pente * np.minimum(x - gauche, x1 - x)

        pignon = (MUR, x0, x1, pied + b["hauteurFacade"], pied + b["hauteurFacade"] + h,
                  lambda x, l: np.where(l - z0 <= rampant(x, l), l - z0, np.nan))
        toiture = (TOIT, x0, x1, z0 + egout, l1,
                   lambda x, l: np.where((l - rampant(x, l) >= z0) & (l - rampant(x, l) <= z0 + p), rampant(x, l), np.nan))
        return Construction(nom, [Solide.creer(nom, gauche, x1, egout + h, z0, z0 + p, *pans)], [mur, pignon, toiture], en_pente=True, endroits={
            FAITE: (z0 + p + egout + h - 0.65, z0 + p + egout + h), PARTOUT: (0, np.inf)})
    # Créneaux, ou façade seule.
    p = b.get("profondeurEstimee") or max(1, l1 - pied - b["hauteurFacade"])
    dessus = (TOIT, x0, x1, z0 + egout, z0 + egout + p, lambda x, l: egout)
    # Profondeur lue dans l'image, faute de relevé : une case au moins.
    formes = [[Solide.creer(nom, x0, x1, egout, z0, z0 + fond)] for fond in (b.get("profondeurEstimee") or 1, p)]
    return Construction(nom, formes[0], [mur, dessus], formes[1])


def terrasse(b, niveaux):
    """Le relevé n'en donne que la boîte ; ses cases, dans relief.json, en donnent le contour."""
    nom, haut = b["id"], b["niveauPied"] + b["hauteurFacade"]
    solides, devant, coin = [], {}, []
    if nom in OBLIQUES:
        (xa, la), (xb, lb) = OBLIQUES[nom]
        biais = (lb - la) / (xb - xa)
        coin = [(biais, 0, -1, biais * xa - la + b["niveauPied"])]
    for l in range(b["pied"] + b["hauteurFacade"], b["toitL1"] + 1):
        cases = [x for x in range(b["x0"], b["x1"] + 1) if niveaux[l][x] == str(haut)]
        for x in cases:
            devant.setdefault(x, l)
        debuts = [x for x in cases if x - 1 not in cases]
        fins = [x + 1 for x in cases if x + 1 not in cases]
        solides += [Solide.creer(nom, x0, x1, haut, l - haut, l - haut + 1, *coin) for x0, x1 in zip(debuts, fins)]
    # Façade de chaque colonne, au droit de sa première case.
    surfaces = [(MUR, x, x + 1, l - b["hauteurFacade"], l, lambda _, ligne, l=l: ligne - l + haut) for x, l in devant.items()
                if not coin or not xa <= x < xb]
    if coin:
        def pan_coupe(x, l):
            y = l - la - biais * (x - xa) + b["niveauPied"]
            return np.where((y >= b["niveauPied"]) & (y <= haut), y, np.nan)
        surfaces.append((MUR, xa, xb, la, lb + b["hauteurFacade"], pan_coupe))
    dessus = [(TOIT, s.boite[0], s.boite[1], s.boite[3] + haut, s.boite[4] + haut, lambda x, l: haut) for s in solides]
    return Construction(nom, solides, surfaces + dessus, porte_des_objets=True)


def escalier(e, niveaux):
    """Escalier montant vers le fond, et le palier où il arrive, tant qu'il n'a pas le terrain à son niveau à sa droite."""
    nom, x0, x1, bas, haut = f"escalier-{e['x0']}-{e['l0']}", e["x0"], e["x1"] + 1, e["niveauBas"], e["niveauHaut"]
    z0, monte, fond = e["l0"] - bas, haut - bas, e["profondeur"]
    pente = [(0, 1, -monte / fond, bas - monte / fond * z0)] if fond else []
    solides = [Solide.creer(nom, x0, x1, haut, z0, z0 + max(fond, 0.05), *pente)]
    surfaces = [(MUR, x0, x1, e["l0"], e["l1"] + 1, lambda x, l: bas + (l - z0 - bas) * monte / (monte + fond))]
    l = e["l1"] + 1
    while l < len(niveaux) and set(niveaux[l][x0:x1]) == {str(haut)}:
        l += 1
    if l > e["l1"] + 1:
        fin = next((k for k in range(e["l1"] + 1, l) if niveaux[k][x1] == str(haut)), l)
        if fin > e["l1"] + 1:
            solides.append(Solide.creer(nom, x0, x1, haut, e["l1"] + 1 - haut, fin - haut))
        surfaces.append((TOIT, x0, x1, e["l1"] + 1, l, lambda x, _: haut))
    return Construction(nom, solides, surfaces)


def auvent(a):
    """Toit sur poteaux. Le relevé n'en donne pas l'épaisseur : au plus, son ombre est celle d'un volume plein."""
    nom, x0, x1, bas = a["id"], a["x0"], a["x1"] + 1, a["niveauPied"]
    z0, haut, lignes = a["pied"] - bas, bas + a["hauteur"], a["toitL1"] + 1 - a["pied"] - a["hauteur"]
    pan = a["toit"] == "pan"
    fond, monte = (lignes / 2, lignes / 2) if pan else (lignes, 0)
    dessus = [(0, 1, -1, haut - z0)] if pan else []
    dessous = (0, -1, 1, z0 - haut + AUVENT) if pan else (0, -1, 0, AUVENT - haut)
    boite = x0, x1, haut + monte, z0, z0 + fond
    surfaces = [(RIEN, x0, x1, a["pied"], z0 + haut, lambda x, l: haut + 3),
                (TOIT, x0, x1, z0 + haut, z0 + haut + lignes, lambda x, l: haut + (l - z0 - haut) / 2 if pan else haut)]
    return Construction(nom, [Solide.creer(nom, *boite, *dessus, dessous)], surfaces, [Solide.creer(nom, *boite, *dessus)])


def tour(t):
    nom, x0, x1, bas = t["id"], t["x0"], t["x1"] + 1, t["niveauPied"]
    z0, haut, cone = t["pied"] - bas, bas + t["hauteurFut"], t["sommet"] == "cone"
    # Une tour d'une colonne est la moitié droite d'une tour dont le reste est caché.
    axe = (x0 + x1) / 2 if x1 - x0 > 1 else x0
    r, arrondi = x1 - axe, ARRONDI * (x1 - axe)
    angles = np.linspace(0, np.pi, 13)

    def ovale(sens):
        """Plans tangents à la demi-ellipse de devant (sens -1) ou de derrière (1)."""
        return [(np.cos(v) / r, 0, sens * np.sin(v) / arrondi, 1 + np.cos(v) * axe / r + sens * np.sin(v) * (z0 + arrondi) / arrondi) for v in angles]

    sommet = haut if cone else haut + COURONNE
    fut = Solide.creer(nom, x0, x1, haut, z0, z0 + 2 * arrondi, *ovale(-1), *ovale(1))
    fut_large = Solide.creer(nom, x0, x1, sommet, z0, z0 + 2 * r, *ovale(-1))
    surfaces = [(MUR, x0, x1, t["pied"], z0 + sommet, lambda x, l: l - z0)]
    if not cone:
        dessus = (TOIT, x0, x1, z0 + sommet, z0 + sommet + 2 * r, lambda x, l: sommet)
        # Du crénelage, seul le devant est sûr.
        return Construction(nom, [fut, Solide.creer(nom, x0, x1, sommet, z0, z0 + arrondi, *ovale(-1))], [*surfaces, dessus], [fut_large])

    def toit(hauteur, fond, debord):
        """Pyramide dessinée sur 4 lignes : sa pointe est à la fois plus haute et plus près, ou l'inverse."""
        g, d, pente = x0 - debord, x1 + debord, hauteur / (r + debord)
        return Solide.creer(nom, g, d, haut + hauteur, z0 - debord, z0 + 2 * fond, (0, -1, 0, -haut), (-pente, 1, 0, haut - pente * g),
                            (pente, 1, 0, haut + pente * d), (0, 1, -hauteur / fond, haut - hauteur / fond * z0),
                            (0, 1, hauteur / fond, haut + hauteur / fond * (z0 + 2 * fond)))

    plat, dresse = toit(2, 2, DEBORD_CONE[0]), toit(3, 1, DEBORD_CONE[0])
    commun = Solide(nom, np.vstack([plat.plans, dresse.plans]), plat.boite)
    # Le cône dessiné n'est pas un plan : on ne sait pas la hauteur de ce qu'on y voit.
    autour = (RIEN, x0 - 1, x1 + 1, z0 + haut - 0.5, z0 + haut + 4.5, lambda x, l: haut + 3)
    return Construction(nom, [fut, commun], [*surfaces, autour], [fut_large, toit(2, 2, DEBORD_CONE[1]), toit(3, 1, DEBORD_CONE[1])])


class Scene:
    """Surfaces visibles et ombre attendue dans un cadre (colonne, ligne, largeur, hauteur), en tuiles."""

    def __init__(self, carte, constructions, relief, rect, soleil=SOLEIL, donnees=None):
        """`donnees` : objets.json ; sans lui, l'ombre des objets n'est pas jugée."""
        self.rect, self.constructions = rect, constructions
        x, l, w, h = rect
        W, H = round(w * T), round(h * T)
        self.objets = []  # (objet, zone, ombre attendue dans la zone)
        self.sans_toit = []  # cheminées et lucarnes qu'on ne peut pas juger
        self.fumees = []  # idem, pour une ombre que la fumée ne doit pas avoir
        self.rebords = {}  # {case de REBORDS : (zone, pixels de sa tuile dans la zone)}
        self.objets_attendus, self.objets_possibles, self.voulus = (np.zeros((H, W), bool) for _ in range(3))
        self.x = np.tile(x + (np.arange(W) + 0.5) / T, (H, 1))
        self.l = np.repeat((l + h - (np.arange(H) + 0.5) / T)[:, None], W, axis=1)
        self.comp = carte.composer(rect, sans=(PORTEES, PEINTES))
        self._surfaces(carte, relief, objets.couches(carte, donnees) if donnees else {})
        self._ombre(soleil)
        decrits = self._objets(carte, donnees, soleil) if donnees else {}
        self._autres_causes(carte, relief, decrits)

    def _zone(self, x0, x1, l0, l1):
        """Tranches de l'image qui couvrent ce rectangle, en tuiles."""
        x, l, w, h = self.rect
        H, W = self.x.shape
        a, b = (int(np.clip(round((v - x) * T), 0, W)) for v in (x0, x1))
        c, d = (int(np.clip(round((l + h - v) * T), 0, H)) for v in (l1, l0))
        return np.s_[c:d, a:b]

    def _surfaces(self, carte, relief, couches):
        forme = self.x.shape
        self.genre, self.proprietaire = np.zeros(forme, np.uint8), np.full(forme, -1, np.int16)
        self.hauteur = np.full(forme, np.nan)
        cols, rangs = self.x.astype(int).clip(0, carte.colonnes - 1), self.l.astype(int).clip(0, carte.lignes - 1)
        niveaux = np.array([[{"-": -1}.get(s, int(s) if s.isdigit() else np.nan) for s in ligne] for ligne in relief["niveaux"]], float)
        self.genres = genres_des_tuiles(carte)
        eau = np.zeros(niveaux.shape, bool)
        for nom, genres in self.genres.items():
            if nom.startswith("sol"):
                eau = (eau | (genres == "water")) & ~np.isin(genres, ("floor", "top"))
        niveaux[eau & (niveaux != -1)] -= ENFONCEMENT_EAU
        self.niveaux = niveaux
        sol = niveaux[rangs, cols]
        self.genre[~np.isnan(sol)] = SOL
        self.hauteur = sol.copy()
        for (x, l), (_, dessine) in REBORDS.items():
            z = self._zone(x, x + 1, l, l + 1)
            tuiles = [i for i, genres in enumerate(self.genres.values()) if genres[l, x] == "top"]
            if self.x[z].size and tuiles:
                self.rebords[x, l] = z, self.comp.proprio[z] == tuiles[-1]
                self.hauteur[z][self.rebords[x, l][1]] = dessine
        for i, c in enumerate(self.constructions):
            for genre, x0, x1, l0, l1, fonction in c.surfaces:
                z = self._zone(x0, x1, l0, l1)
                if not self.x[z].size:
                    continue
                y = np.broadcast_to(fonction(self.x[z], self.l[z]), self.x[z].shape)
                # À un pixel donné, le plus haut est devant.
                devant = ~np.isnan(y) & (~(self.hauteur[z] > y) | (self.proprietaire[z] == i))
                self.hauteur[z] = np.where(devant, y, self.hauteur[z])
                self.genre[z] = np.where(devant, genre, self.genre[z])
                self.proprietaire[z] = np.where(devant, i, self.proprietaire[z])
        # L'image doit montrer ce que dit le relevé : un sol au sol, un mur ou un toit sur une construction.
        # Un objet, même couché, ou un arbre n'a pas la hauteur de ce qui le porte, ni un créneau ou un parapet celle de sa terrasse :
        # elle est peinte dans les calques de sol, eux au-dessus.
        a_plat = ("floor", "top", "water", "overlay", "shadow")
        terrasse = (self.genre == TOIT) & np.array([c.porte_des_objets for c in self.constructions] + [False])[self.proprietaire]
        coherent = np.zeros(forme, bool)
        for i, nom in enumerate(carte.calques):
            vu = self.genres[nom][rangs, cols]
            couche = couches[nom][rangs, cols] if nom in couches else np.zeros(forme, bool)
            coherent |= (self.comp.proprio == i) & ~couche & np.where(self.genre == SOL, np.isin(vu, a_plat), np.isin(vu, ("wall", "roof", "top", "overlay", "stairs"))) \
                & (nom.startswith("sol") | ~terrasse)
        self.genre[~coherent] = RIEN

    def _ombre(self, soleil):
        # Au pied d'un mur, un sol plus bas que lui (eau, canal) est caché : ce qu'on y voit est encore le mur.
        self.enfouis = np.zeros(self.x.shape, bool)
        self.porteur = self._porteurs([c.solides for c in self.constructions], soleil)
        self.attendue = self.porteur >= 0
        self.incertaine = (self._porteurs([c.possibles for c in self.constructions], soleil) >= 0) & ~self.attendue
        self.genre[self.enfouis] = RIEN

    def _porteurs(self, formes, soleil):
        """Rang de la première construction qui cache le soleil à chaque pixel, sinon -1."""
        dx, dy, dz = (v / -soleil[1] for v in soleil)
        vers_soleil = np.array([-dx, 1.0, -dz])
        porteur = np.full(self.x.shape, -1, np.int16)
        connus = self.genre != RIEN
        for i, solides in enumerate(formes):
            for s in solides:
                x0, x1, y1, z0, z1 = s.boite
                portee = y1 - FOND
                # Chaque point du solide se dessine à la ligne y + z et son ombre glisse de (dx, dz - 1) par unité de chute.
                lignes = [y + z + (dz - 1) * p for y in (FOND, y1) for z in (z0, z1) for p in (0, portee)]
                zone = self._zone(x0 + min(0, dx) * portee, x1 + max(0, dx) * portee, min(lignes), max(lignes))
                if not self.x[zone].size:
                    continue
                y = self.hauteur[zone]
                point = (self.x[zone], y, self.l[zone] - y)
                debut, fin, dedans = np.full(y.shape, 1e-4), np.full(y.shape, np.inf), np.ones(y.shape, bool)
                for a, b, k, d in s.plans:
                    reste = d - (a * point[0] + b * point[1] + k * point[2])
                    dedans &= reste > 1e-3
                    pente = a * vers_soleil[0] + b * vers_soleil[1] + k * vers_soleil[2]
                    if abs(pente) < 1e-9:
                        fin = np.where(reste < 0, -np.inf, fin)
                    elif pente > 0:
                        fin = np.minimum(fin, reste / pente)
                    else:
                        debut = np.maximum(debut, reste / pente)
                self.enfouis[zone] |= dedans & (self.genre[zone] == SOL)
                touche = (fin - debut > 1e-4) & connus[zone] & (self.proprietaire[zone] != i) & ~dedans
                porteur[zone] = np.where(touche & (porteur[zone] < 0), i, porteur[zone])
        return porteur

    def _objets(self, carte, donnees, soleil):
        """Ombre de chaque objet dressé. Rend les cases qui n'ont plus d'autre ombre à expliquer, par calque."""
        dx = soleil[0] / -soleil[1]
        # Un pied dessiné sur un pan de toit ou un rempart est en fait au sol, derrière : seule une terrasse en porte.
        terrasses = [s[1:] for c in self.constructions if c.porte_des_objets for s in c.surfaces if s[0] == TOIT]
        toits = [[s[1:] for s in c.surfaces if s[0] == TOIT] for c in self.constructions if c.en_pente]

        # Un meuble contre une façade a son pied dans la case du mur, à la hauteur du sol d'à côté.
        voisines = np.pad(self.niveaux, ((0, 0), (1, 1)), constant_values=np.nan)
        niveaux = np.where(np.isnan(self.niveaux), np.fmin(voisines[:, :-2], voisines[:, 2:]), self.niveaux)

        def au_sol(x0, x1, l):
            """Hauteur du sol ou de la terrasse qui porte un pied dessiné là."""
            x = (x0 + x1) / 2
            sol = niveaux[min(int(l), carte.lignes - 1), min(int(x), carte.colonnes - 1)]
            return (np.fmax(sol, plus_haut(terrasses, x, l)),) * 2

        def sur_un_toit(x0, x1, l):
            """Hauteurs, sous ce pied, du toit qui en porte l'essentiel ; à égalité, de celui de devant."""
            pieds = [[plus_haut(pans, x, l) for x in (x0, (x0 + x1) / 2, x1 - 1 / T)] for pans in toits]
            pied = max(pieds, key=lambda h: (np.isfinite(h).sum(), np.nan_to_num(np.fmax.reduce(h), nan=-1)))
            return np.fmin.reduce(pied), np.fmax.reduce(pied)

        lus, cases, self.sans_toit = objets.lire(carte, donnees, {objets.DEBOUT: au_sol, objets.SUR_UN_TOIT: sur_un_toit}, self.rect)
        for objet in lus:
            trouvee = objets.ombre(objet, self, dx)
            if trouvee and objet.pose == objets.FUMEE:
                self.fumees.append((objet, *trouvee[:2]))
            elif trouvee:
                zone, attendue, possible = trouvee
                self.objets_possibles[zone] |= possible
                if attendue.any():
                    self.objets.append((objet, zone, attendue))
                    self.objets_attendus[zone] |= attendue
        voulus = objets.sans_ombre(carte, donnees)
        cols, rangs = self.x.astype(int), self.l.astype(int)
        for i, nom in enumerate(carte.calques):
            self.voulus |= (self.comp.proprio == i) & voulus[nom][rangs, cols]
        self.voulus &= self.genre == RIEN
        return {nom: cases[nom] | voulus[nom] for nom in carte.calques}

    def _autres_causes(self, carte, relief, decrits):
        """Pixels qu'un objet, un arbre ou un dénivelé peut ombrer : à sa droite, sur les mêmes lignes."""
        x, l, w, h = (int(np.floor(v)) for v in self.rect)
        c0, c1, l0, l1 = max(0, x - 8), min(carte.colonnes, x + w + 2), max(0, l - 8), min(carte.lignes, l + h + 2)
        decrites, nues = np.zeros((carte.lignes, carte.colonnes), bool), np.zeros((carte.lignes, carte.colonnes), bool)
        for c in self.constructions:
            for genre, a, b, bas, haut, _ in c.surfaces:
                ici = np.s_[int(max(0, np.floor(bas))):int(np.ceil(haut)), int(max(0, np.floor(a))):int(np.ceil(b))]
                decrites[ici] = True
                if not (c.porte_des_objets and genre == TOIT):
                    nues[ici] = True
        dresses = np.zeros_like(decrites)
        for nom, genres in self.genres.items():
            if nom in decrits:
                genres = np.where(decrits[nom], "", genres)
            batis = np.isin(genres, ("wall", "roof"))
            # Un objet caché sous un mur ou un toit n'ombre rien de visible.
            dresses = (dresses & ~batis) | np.isin(genres, ("prop", "canopy")) | (np.isin(genres, ("wall", "roof", "cliff", "stairs")) & ~nues)
        dresses |= np.isin(np.array([list(ligne) for ligne in relief["niveaux"]]), ("|", "/")) & ~nues
        au_sol, sur_toit = np.zeros(self.x.shape, bool), np.zeros(self.x.shape, bool)
        for col in range(c0, c1):
            k = 8 if l0 == 0 and dresses[0, col] else 0  # pied hors de la carte : hauteur inconnue
            for ligne in range(l0, l1):
                k = k + 1 if dresses[ligne, col] else 0
                if k:
                    # À k lignes de son pied, un objet n'est pas plus haut que k : son ombre va à k / 2, ou à k sur
                    # un rampant qui descend.
                    for masque, portee in ((au_sol, 0.5), (sur_toit, 1)):
                        masque[self._zone(col, col + 1.1 + portee * min(8, k), ligne, ligne + 1)] = True
        dressees = au_sol.copy()
        niveaux = np.where(decrites, np.nan, self.niveaux)  # une construction a déjà son ombre
        recus = self.niveaux.copy()
        for e in relief["escaliers"]:
            # Une falaise ombre aussi l'escalier qui la longe.
            recus[e["l0"]:e["l1"] + 1, e["x0"]:e["x1"] + 1] = e["niveauBas"]
        for droite in range(1, 6):
            chute = niveaux[:, :-droite] - recus[:, droite:]
            for ligne, col in zip(*np.nonzero((chute[l0:l1, c0:c1] > 0.5) & (droite - 1 <= 0.5 * chute[l0:l1, c0:c1]))):
                ligne, col = ligne + l0, col + c0
                au_sol[self._zone(col + droite, min(col + droite + 1, col + 1.1 + 0.5 * chute[ligne, col]), ligne, ligne + 1)] = True
        for (x, l), (sol, dessine) in REBORDS.items():
            au_sol[self._zone(x + 1, x + 1.1 + 0.5 * (dessine - sol), l, l + 1)] = True
        # La tuile d'un rebord est au niveau du plateau : il ne l'ombre pas.
        for z, tuile in self.rebords.values():
            au_sol[z] = np.where(tuile, dressees[z], au_sol[z])
        self.inexpliquees = np.where(self.genre == TOIT, sur_toit, au_sol) | self.incertaine
        # Un bord de construction n'est pas jugé contre l'ombre d'un objet, qui le prolonge.
        self.autres = self.inexpliquees | ~retirer(~self.objets_possibles, TOLERANCE + 1)


def plus_haut(surfaces, x, l):
    """Hauteur de la plus haute de ces surfaces (x0, x1, l0, l1, fonction) au point dessiné là, NaN s'il n'y en a pas."""
    hauteurs = [float(f(np.array(x), np.array(l))) for x0, x1, l0, l1, f in surfaces if x0 <= x < x1 and l0 <= l < l1]
    return np.fmax.reduce(hauteurs, initial=np.nan)


def genres_des_tuiles(carte):
    """{calque: genre de chaque case selon Data/tiles, par ligne depuis le bas ; "" sans tuile}."""
    connus = {}
    for chemin in (RACINE / DONNEES / "tiles").glob("*/*.json"):
        donnees = json.loads(chemin.read_text(encoding="utf-8"))
        if "tileset" in donnees:
            connus.setdefault(donnees["tileset"], {}).update({int(i): t["kind"] for i, t in donnees["tiles"].items()})
    genres = np.full(max(ts.premier + ts.nombre for ts in carte.tilesets), "", "U9")
    for ts in carte.tilesets:
        for i, genre in connus.get(ts.nom, {}).items():
            genres[ts.premier + i] = genre
    return {nom: genres[grille[::-1] & 0x07FFFFFF] for nom, grille in carte.calques.items()}


def lumiere(capture, neutre, ciel):
    """Lumière reçue : 1 au plein soleil de cette heure, moins le contraste à l'ombre. NaN là où l'art est trop
    sombre pour la mesurer, et là où une lampe l'explique mieux que le ciel."""
    c, n = LINEAIRE[capture], LINEAIRE[neutre]
    plein, ombre = (np.array(ciel[k], np.float32) for k in ("lit", "shade"))
    valide = n > 0.02
    recue = np.where(valide, c / np.maximum(n, 1e-6), 0) - ombre
    ecart = np.where(valide, plein - ombre, 0)
    norme = (ecart ** 2).sum(axis=2)
    part = np.where(norme > 0, (recue * ecart).sum(axis=2) / np.maximum(norme, 1e-9), np.nan)  # 0 à l'ombre, 1 au soleil
    reste = np.where(valide, recue - part[..., None] * (plein - ombre), 0)
    lampe = np.sqrt((reste ** 2).sum(axis=2)) > LAMPE * np.sqrt((plein ** 2).sum())
    return np.where(lampe, np.nan, 1 - contraste_du(ciel) * (1 - part)).astype(np.float32)


def contraste_du(ciel):
    return 1 - float(np.mean(np.array(ciel["shade"]) / np.array(ciel["lit"])))


def moyennes(l, n):
    """Moyenne des n pixels qui commencent à chaque position, sans les NaN ; NaN s'il en reste moins de la moitié."""
    bon = ~np.isnan(l)
    somme, nombre = (np.cumsum(np.pad(v, ((0, 0), (1, n)))[:, :], axis=1) for v in (np.where(bon, l, 0), bon.astype(np.float32)))
    somme, nombre = somme[:, n:] - somme[:, :-n], nombre[:, n:] - nombre[:, :-n]
    return np.where(nombre >= n / 2, somme / np.maximum(nombre, 1), np.nan)[:, :l.shape[1]]


def longs(masque, n):
    """Ne garde que les suites verticales d'au moins n pixels."""
    cumul = np.pad(masque, ((1, 0), (0, 0))).cumsum(axis=0)
    debuts = cumul[n:] - cumul[:-n] == n  # une suite de n pixels commence ici
    cumul = np.pad(debuts, ((n, n - 1), (0, 0))).cumsum(axis=0)
    return cumul[n:] > cumul[:-n]


def bords(scene, l, contraste, sens, droits=1):
    """Mesure chaque bord attendu d'une construction, ligne par ligne : [(construction, position, décalage)].

    `sens` : 1 pour un bord où l'ombre est à gauche, -1 à droite. `droits` : ne garde que les bords qui restent
    dans la même colonne sur autant de lignes. Un bord sans saut de lumière à moins de RAYON pixels n'est pas rendu, ni
    celui dont le saut le plus proche est le bord d'une autre ombre attendue : il manque, il n'est pas décalé.
    """
    a, connu = scene.attendue, scene.genre != RIEN
    avant, apres = (np.s_[:, :-1], np.s_[:, 1:]) if sens > 0 else (np.s_[:, 1:], np.s_[:, :-1])
    # Même surface des deux côtés : sinon c'est la forme de la surface qui arrête l'ombre, pas sa position.
    # Et rien d'autre qui puisse prolonger l'ombre au-delà du bord.
    bord = a[avant] & ~a[apres] & connu[avant] & connu[apres] & (scene.proprietaire[avant] == scene.proprietaire[apres]) \
        & (scene.genre[avant] == scene.genre[apres]) & (np.abs(scene.hauteur[avant] - scene.hauteur[apres]) < 0.1) \
        & ~scene.autres[avant] & ~scene.autres[apres]
    tous, d_objets = (m[avant] & ~m[apres] for m in (a, scene.objets_attendus))
    if droits > 1:
        bord = longs(bord, droits)
    apres_bord = moyennes(l, LARGEUR)  # apres_bord[x] : pixels x .. x+LARGEUR-1
    marche = np.full(l.shape, np.nan)  # marche[x] : saut de lumière à la frontière entre x-1 et x, un pixel sauté de chaque côté
    marche[:, LARGEUR + 1:-1] = (apres_bord[:, LARGEUR + 2:] - apres_bord[:, :-LARGEUR - 2]) * sens
    franche = np.nan_to_num(marche, nan=-1) > 0.6 * contraste
    # Un saut s'étale sur quelques positions : on garde son sommet.
    sommet = franche & (marche >= np.pad(marche, ((0, 0), (1, 0)))[:, :-1]) & (marche > np.pad(marche, ((0, 0), (0, 1)))[:, 1:])
    res = []
    for y, x in zip(*np.nonzero(bord)):
        x += 1
        g, d = max(0, x - RAYON), min(l.shape[1], x + RAYON + 1)
        trouves = np.flatnonzero(sommet[y, g:d]) + g
        porteur = int(scene.porteur[y, x - 1 if sens > 0 else x])
        if trouves.size:
            d = int(trouves[np.argmin(np.abs(trouves - x))] - x)
            debut = max(0, x + d - 1 - TOLERANCE)
            voisins = np.flatnonzero(tous[y, debut:x + d + TOLERANCE]) + debut + 1
            d_une_autre = d_objets[y, debut:x + d + TOLERANCE].any() or (scene.porteur[y, voisins - (1 if sens > 0 else 0)] != porteur).any()
            if abs(d) <= TOLERANCE or not d_une_autre:
                res.append((porteur, (y, x), d))
    return res


def longueurs(masque):
    """À chaque pixel vrai, la longueur de sa suite horizontale de pixels vrais ; 0 ailleurs."""
    sauts = np.diff(np.pad(masque, ((0, 0), (1, 1))).astype(np.int8), axis=1)
    suites = np.nonzero(sauts < 0)[1] - np.nonzero(sauts > 0)[1]
    res = np.zeros(masque.shape, np.int32)
    res[masque] = np.repeat(suites, suites)
    return res


def composantes(masque):
    """Régions d'un seul tenant (4-voisinage) : [tableau d'indices plats], par union de segments."""
    segments, parent, lignes = [], [], {}

    def racine(i):
        while parent[i] != i:
            parent[i] = parent[parent[i]]
            i = parent[i]
        return i

    for y in np.flatnonzero(masque.any(axis=1)):
        d = np.diff(np.pad(masque[y].astype(np.int8), 1))
        lignes[y] = []
        for a, b in zip(np.flatnonzero(d == 1), np.flatnonzero(d == -1)):
            i = len(segments)
            segments.append((y, a, b))
            parent.append(i)
            for j in lignes.get(y - 1, ()):
                if segments[j][1] < b and segments[j][2] > a:
                    parent[racine(j)] = racine(i)
            lignes[y].append(i)
    groupes = {}
    for i, s in enumerate(segments):
        groupes.setdefault(racine(i), []).append(s)
    return list(groupes.values())


def retirer(masque, n):
    """Érosion carrée de n pixels ; le bord de l'image n'érode pas."""
    faux = np.pad(~masque, ((n + 1, n), (n + 1, n))).cumsum(axis=0, dtype=np.int32).cumsum(axis=1)
    d = 2 * n + 1
    return faux[d:, d:] - faux[:-d, d:] - faux[d:, :-d] + faux[:-d, :-d] == 0


def controler(scene, capture, neutre, ciel, tolerance=TOLERANCE):
    """Renvoie (rapport sérialisable, image)."""
    l = lumiere(capture, neutre, ciel)
    contraste = contraste_du(ciel)
    sombre = np.nan_to_num(l, nan=1) < 1 - contraste / 2
    mesures = {"dx": [], "dy": []}
    transposee = Transposee(scene)
    for sens in (1, -1):
        mesures["dx"] += [(p, position, d, sens) for p, position, d in bords(scene, l, contraste, sens)]
        mesures["dy"] += [(p, (x, y), d, sens) for p, (y, x), d in bords(transposee, l.T, contraste, sens, DROITS)]
    larges_attendues = {"dx": longueurs(scene.attendue), "dy": longueurs(scene.attendue.T).T}
    rapport, defauts = {"constructions": {}, "posees": []}, 0
    mesurable = ~np.isnan(l) & (scene.genre != RIEN)
    for i, c in enumerate(scene.constructions):
        sienne = scene.porteur == i
        if not sienne.any():
            continue
        fiche = {"ombre_attendue_px": int(sienne.sum())}
        verdicts, pire, deplacee = [], 0, False
        nommes = {}
        moins = RACCOURCI if c.pignon else max(tolerance, ECARTS_CONSTRUCTIONS.get(c.nom, 0))

        def dans_la_limite(y, x, px):
            """Autant d'ombre en moins est-il admis là ? Un écart nommé qui sert est retenu, ligne par ligne."""
            if px <= max(moins, tolerance + FONDU):
                return True
            endroit, maximum, _ = nomme = ecart_nomme(scene, c, y, x)
            if endroit:
                mesures_la = nommes.setdefault(nomme, {})
                mesures_la[int(y)] = max(mesures_la.get(int(y), 0), int(px))
            return px <= maximum

        ecarts = {axe: {} for axe in mesures}
        for axe, signe in (("dx", 1), ("dy", -1)):
            siens = [m[1:] for m in mesures[axe] if m[0] == i]
            d = np.array([m[1] for m in siens]) * signe
            # Allongement de l'ombre, quel que soit le bord : négatif, elle est plus courte.
            longe = np.array([m[1] * m[2] for m in siens])
            hors = np.array([v > tolerance or v < -max(moins, ecart_nomme(scene, c, *m[0])[1]) for m, v in zip(siens, longe)])
            for ((y, x), v, sens), allonge in zip(siens, longe):
                dedans = (y, x - (sens > 0)) if axe == "dx" else (y - (sens > 0), x)
                large = int(larges_attendues[axe][dedans])
                if axe == "dx" and -allonge >= large:
                    continue  # Absente de la ligne : le bord trouvé est celui d'une autre ombre. Comptée plus bas.
                ecart = abs(v) if allonge > 0 else min(abs(v), large)
                if allonge > tolerance + FONDU or allonge < 0 and not dans_la_limite(y, x, ecart):
                    rang = y if axe == "dx" else x
                    ecarts[axe][rang] = max(ecarts[axe].get(rang, 0), ecart)
            if d.size >= BORD_MINIMAL:
                mediane = float(np.median(d))
                fiche[axe] = {"median": mediane, "au_dela": round(float(hors.mean()), 3), "px": int(d.size)}
                pire = max(pire, abs(mediane))
                # Une ombre décalée l'est partout d'autant ; sans ombre, on ne trouve que des bords épars.
                deplacee |= not -moins <= mediane <= tolerance and (np.abs(d - mediane) <= tolerance).mean() > 0.75
                # Un objet non décrit devant le bord en fausse quelques pixels, pas un quart.
                if fiche[axe]["au_dela"] > 0.25 and "décalée" not in verdicts:
                    verdicts.append("décalée")
        coeur = retirer(scene.attendue, tolerance) & sienne & mesurable
        if c.pignon:
            coeur[:, :-RACCOURCI] &= scene.attendue[:, RACCOURCI:]
        absente = float((coeur & ~sombre).sum() / max(1, coeur.sum()))
        if coeur.sum() >= ABSENCE_MINIMALE and absente > 0.9 and not deplacee:
            verdicts = ["absente"]
            fiche["absente"] = round(absente, 3)
        elif coeur.sum() >= SURFACE_MINIMALE:
            fiche["absente"] = round(absente, 3)
            # Un décalage éclaire une bande le long du bord : ce n'est pas une absence.
            manque = (retirer(scene.attendue, tolerance + round(pire)) & coeur & ~sombre).sum()
            if manque >= max(SURFACE_MINIMALE, 0.1 * coeur.sum()):
                verdicts.append("absente en partie")
        # Un défaut local se perd dans une médiane ou un pourcentage : on compte aussi les lignes qui dépassent.
        manque = scene.attendue & sienne & mesurable & ~sombre
        # Une ligne ou deux de moins en haut ou en bas restent dans la tolérance, si longues soient-elles.
        larges = np.where(longueurs(manque.T).T > tolerance, longueurs(manque), 0)
        for y in np.flatnonzero(larges.max(axis=1) > tolerance + FONDU):
            x = int(larges[y].argmax())
            if not dans_la_limite(y, x, larges[y, x]):
                ecarts["dx"][int(y)] = max(ecarts["dx"].get(int(y), 0), int(larges[y, x]))
        fiche["pire"] = max((v for e in ecarts.values() for v in e.values()), default=0)
        fiche["lignes_au_dela"] = max(len(e) for e in ecarts.values())
        if fiche["lignes_au_dela"] >= LIGNES_AU_DELA and not verdicts:
            verdicts.append("hors tolérance par endroits")
        for (_, maximum, lignes), par_ligne in nommes.items():
            trop_large, trop_longue = (sum(px > n + TOLERANCE for px in par_ligne.values()) for n in (maximum, moins))
            if not verdicts and (trop_large > TOLERANCE or trop_longue > lignes + TOLERANCE):
                verdicts.append("écart accepté dépassé")
        mesuree = "absente" in fiche or "dx" in fiche or "dy" in fiche
        fiche["verdict"] = ", ".join(verdicts) or ("juste" if mesuree else "non mesurable")
        fiche["pignon"] = c.pignon
        fiche["ecarts_nommes"] = {endroit: [max(par_ligne.values()), len(par_ligne)] for (endroit, _, _), par_ligne in nommes.items()}
        if c.nom in ECARTS_CONSTRUCTIONS:
            fiche["ecart_accepte"] = moins
        defauts += bool(verdicts)
        rapport["constructions"][c.nom] = fiche

    rapport["objets"] = juger_objets(scene, sombre, mesurable, tolerance)
    rapport["rebords"] = juger_rebords(scene, sombre, mesurable, tolerance)
    defauts += sum(f["verdict"] not in ("juste", "non mesurable") for f in rapport["objets"] + rapport["rebords"])

    dure = np.isin(scene.genre, (MUR, TOIT))
    libre = retirer(~scene.attendue & (scene.genre != RIEN), tolerance)
    en_trop = sombre & libre & ~scene.autres
    x0, l0, _, h = scene.rect
    rapport["petites_px"] = 0
    for groupe in composantes(en_trop & dure):
        aire = int(sum(b - a for _, a, b in groupe))
        if aire < SURFACE_MINIMALE:
            rapport["petites_px"] += aire
            continue
        haut, bas = groupe[0][0], max(y for y, _, _ in groupe)
        gauche, droite = min(a for _, a, _ in groupe), max(b for _, _, b in groupe)
        y, a, _ = groupe[len(groupe) // 2]
        rapport["posees"].append({
            "sur": f"{'toit' if scene.genre[y, a] == TOIT else 'mur'} de {scene.constructions[scene.proprietaire[y, a]].nom}", "px": aire,
            "colonnes": [round(x0 + gauche / T, 2), round(x0 + droite / T, 2)],
            "lignes": [round(l0 + h - (bas + 1) / T, 2), round(l0 + h - haut / T, 2)]})
    rapport["posees"].sort(key=lambda p: -p["px"])
    defauts += len(rapport["posees"])
    rapport["inattendue_au_sol_px"] = int((en_trop & (scene.genre == SOL)).sum())
    rapport["non_controle"] = round(float(((scene.genre == RIEN) & ~scene.voulus).mean()), 3)
    rapport["sans_ombre_voulu"] = round(float(scene.voulus.mean()), 3)
    rapport["a_l_oeil"] = scene.sans_toit
    rapport["defauts"] = defauts

    image = np.repeat((neutre.mean(axis=2) * 0.6).astype(np.uint8)[..., None], 3, axis=2)
    inconnu = scene.genre == RIEN
    image[inconnu] = image[inconnu] // 2 + np.array([0, 10, 60], np.uint8)
    dedans = retirer(scene.attendue & ~inconnu, tolerance)
    for masque, couleur in ((dedans & sombre, (0, 150, 60)), (dedans & ~sombre & ~np.isnan(l), (230, 200, 0)), (en_trop & dure, (235, 40, 40)),
                            (en_trop & (scene.genre == SOL), (150, 50, 50))):
        image[masque] = image[masque] // 3 + (np.array(couleur) * 2 // 3).astype(np.uint8)
    return rapport, image


def ecart_nomme(scene, c, y, x):
    """(nom, px au plus, lignes au plus) de l'écart d'ECARTS_PIGNONS admis au pixel (y, x) ; (None, 0, 0) s'il n'y en a pas."""
    ligne, mur = scene.l[y, x], scene.proprietaire[y, x]
    sur = scene.constructions[mur].nom if mur >= 0 else AU_SOL
    for (endroit, receveur), admis in ECARTS_PIGNONS.get(c.nom, {}).items():
        if receveur != sur:
            continue
        if endroit == HAUT_DU_MUR:
            haut = max(l1 for genre, _, _, _, l1, _ in scene.constructions[mur].surfaces if genre == MUR)
            bas = haut - 1.5  # le toit voisin en couvre la dernière tuile
        else:
            bas, haut = c.endroits[endroit]
        if bas <= ligne <= haut:
            return f"{endroit} sur {receveur}", *(admis if isinstance(admis, tuple) else (admis, np.inf))
    return None, 0, 0


def juger_objets(scene, sombre, mesurable, tolerance):
    """Un verdict par objet : sa silhouette d'ombre manque, déborde, ou se retrouve ailleurs sur les mêmes lignes."""
    fiches = []
    ailleurs = scene.attendue | scene.objets_possibles
    # Une ombre de construction, une lampe ou un objet non décrit empêche de dire à qui est ce qu'on voit.
    propre = mesurable & retirer(~scene.attendue, tolerance) & ~scene.inexpliquees
    pres = ~retirer(~sombre, tolerance)
    en_trop = sombre & propre & retirer(~ailleurs, tolerance)
    for objet, (lignes, colonnes), attendue in scene.objets:
        # Marge à droite et à gauche, où chercher une ombre décalée.
        a, b = max(0, colonnes.start - T), min(scene.x.shape[1], colonnes.stop + T)
        zone = np.s_[lignes, a:b]
        sienne = np.zeros(scene.x[zone].shape, bool)
        sienne[:, colonnes.start - a:colonnes.stop - a] = attendue
        sienne &= propre[zone]
        fiche = {"objet": objet.nom, "pose": objet.pose, "colonne": objet.x0, "ligne": objet.l0, "px": int(sienne.sum()), "verdict": "non mesurable"}
        fiches.append(fiche)
        if fiche["px"] < OBJET_MINIMAL:
            continue
        voisinage = ~retirer(~sienne, T // 2)
        fiche["manque"] = round(float((sienne & ~pres[zone]).sum() / fiche["px"]), 3)
        fiche["trop"] = round(float((en_trop[zone] & voisinage).sum() / fiche["px"]), 3)
        fiche["verdict"] = "juste"
        limite = max(T, ECART_OBJET * fiche["px"])
        if max(fiche["manque"], fiche["trop"]) * fiche["px"] > limite:
            # Ni l'ombre d'un voisin, ni ce qu'on ne voit pas, ne dit où est la sienne.
            connue = propre[zone] & (sienne | ~ailleurs[zone])
            glisse = {}
            for d in range(-T, T + 1):
                vue = decaler(sienne, d) & connue
                if vue.sum() > fiche["px"] / 2:
                    glisse[d] = (vue & sombre[zone]).sum() / vue.sum()
            d = max(glisse, key=lambda k: (glisse[k], -abs(k)))
            if fiche["manque"] > ECART_OBJET and abs(d) > tolerance and glisse[d] > 0.8:
                fiche["verdict"], fiche["dx"] = "décalée", d
            elif fiche["manque"] > 0.9:
                fiche["verdict"] = "absente"
            else:
                fiche["verdict"] = "absente en partie" if fiche["manque"] >= fiche["trop"] else "trop large"
            manquants, en_plus = ECARTS_OBJETS.get((objet.nom, objet.x0, objet.l0), (0, 0))
            if fiche["manque"] * fiche["px"] <= max(manquants, limite) and fiche["trop"] * fiche["px"] <= max(en_plus, limite):
                fiche["ecart_accepte"], fiche["verdict"] = fiche["verdict"], "juste"
    for objet, zone, interdite in scene.fumees:
        interdite = interdite & (propre & retirer(~ailleurs, tolerance))[zone]
        fiche = {"objet": f"fumée de {objet.nom}", "pose": objet.pose, "colonne": objet.x0, "ligne": objet.l0, "px": int(interdite.sum()),
                 "verdict": "non mesurable"}
        fiches.append(fiche)
        if fiche["px"] >= OBJET_MINIMAL:
            fiche["manque"], fiche["trop"] = 0, round(float((interdite & sombre[zone]).sum() / fiche["px"]), 3)
            fiche["verdict"] = "ombre interdite" if fiche["trop"] > 0.5 else "juste"
    return fiches


def juger_rebords(scene, sombre, mesurable, tolerance):
    """Un verdict par rebord de plateau : sa tuile est au soleil, et il ne manque pas plus d'ombre à l'est que ce qui est admis."""
    fiches = []
    libre = mesurable & ~scene.attendue & ~scene.inexpliquees & ~scene.objets_possibles
    for (x, l), (z, tuile) in scene.rebords.items():
        sol, dessine = REBORDS[x, l]
        fiche = {"colonne": x, "ligne": l, "verdict": "non mesurable"}
        fiches.append(fiche)

        def manque(ligne):
            """Px d'ombre en moins à l'est du plateau, par ligne d'image ; vide si l'on n'y voit pas assez de sol."""
            est = scene._zone(x + 1, x + 1 + (dessine - sol) / 2, ligne, ligne + 1)
            attendue = mesurable[est] & (scene.genre[est] == SOL) & (np.abs(scene.hauteur[est] - sol) <= ENFONCEMENT_EAU)
            return longueurs(attendue & ~sombre[est]).max(axis=1) if attendue.sum() >= SURFACE_MINIMALE else np.zeros(0, int)

        dessus = tuile & libre[z]
        if dessus.sum() >= SURFACE_MINIMALE:
            fiche["verdict"] = "carré sombre" if sombre[z][dessus].mean() > 0.5 else "juste"
        a_l_est = manque(l)
        if a_l_est.size:
            fiche["manque_px"], fiche["admis_px"] = int(a_l_est.max()), RETARD_COINS.get((x, l), RETARD_REBORD)
            trop = [(a_l_est > fiche["admis_px"] + tolerance).sum()]
            if (x, l) in RETARD_COINS:
                trop.append((manque(l - 1) > tolerance).sum())
            if max(trop) >= LIGNES_AU_DELA:
                fiche["verdict"] = "ombre trop courte" + (", carré sombre" if fiche["verdict"] == "carré sombre" else "")
            elif fiche["verdict"] == "non mesurable":
                fiche["verdict"] = "juste"
    return fiches


def decaler(masque, d):
    """Glisse le masque de d pixels vers la droite, sans revenir par l'autre bord."""
    res = np.zeros_like(masque)
    res[:, max(0, d):masque.shape[1] + min(0, d)] = masque[:, max(0, -d):masque.shape[1] - max(0, d)]
    return res


class Transposee:
    """La même scène, colonnes et lignes échangées, pour mesurer les bords horizontaux."""

    def __init__(self, scene):
        for nom in ("attendue", "genre", "proprietaire", "hauteur", "porteur", "autres", "objets_attendus"):
            setattr(self, nom, getattr(scene, nom).T)
        # Le long d'une colonne, la hauteur d'un mur ou d'un toit change à chaque ligne sans que la surface change.
        self.hauteur = np.where(self.genre == SOL, self.hauteur, 0)


def charger(chemin, rect):
    with Image.open(chemin) as im:
        image = np.asarray(im.convert("RGB"))
    attendu = round(rect[3] * T), round(rect[2] * T)
    if image.shape[:2] != attendu:
        raise ErreurReference(f"{chemin} : {image.shape[1]}x{image.shape[0]}, attendu {attendu[1]}x{attendu[0]}")
    return image


def afficher(nom, rapport):
    print(f"{nom} : {rapport['defauts']} défaut(s), {rapport['non_controle']:.0%} de l'image non contrôlé, "
          f"{rapport['sans_ombre_voulu']:.1%} sans ombre voulue, "
          f"ombres sans explication : {rapport['inattendue_au_sol_px']} px au sol, {rapport['petites_px']} px en petites taches")
    for construction, f in sorted(rapport["constructions"].items(), key=lambda c: c[1]["verdict"] in ("juste", "non mesurable")):
        mesures = [f"{axe} {f[axe]['median']:+.0f} px ({f[axe]['au_dela']:.0%} au-delà)" for axe in ("dx", "dy") if axe in f]
        if f["lignes_au_dela"]:
            mesures.append(f"pire écart {f['pire']} px, {f['lignes_au_dela']} lignes au-delà")
        if "absente" in f and f["absente"]:
            mesures.append(f"{f['absente']:.0%} de l'ombre manque")
        print(f"  {'DÉFAUT ' if f['verdict'] not in ('juste', 'non mesurable') else ''}{construction} : {f['verdict']}"
              + (f" ; {', '.join(mesures)}" if mesures else "")
              + (f" [pignon : {', '.join([f'{RACCOURCI} px de moins admis', *(f'{n} {px} px sur {k} lignes' for n, (px, k) in f['ecarts_nommes'].items())])}]"
                 if f["pignon"] else "")
              + (f" [écart accepté : {f['ecart_accepte']} px de moins]" if "ecart_accepte" in f else ""))
    for pose, titre in ((objets.DEBOUT, "objets"), (objets.SUR_UN_TOIT, "cheminées et lucarnes"), (objets.FUMEE, "fumées sans ombre")):
        verdicts = [f["verdict"] for f in rapport["objets"] if f["pose"] == pose]
        if verdicts:
            print(f"  {titre} : {verdicts.count('juste')} justes, {verdicts.count('non mesurable')} non mesurables")
    if rapport["rebords"]:
        manque = max((f.get("manque_px", 0) for f in rapport["rebords"]), default=0)
        print(f"  rebords de plateau : {sum(f['verdict'] == 'juste' for f in rapport['rebords'])} justes sur {len(rapport['rebords'])}"
              f" [écart accepté : ombre plus courte de {RETARD_REBORD} px au plus, {max(RETARD_COINS.values())} aux coins nommés ; ici {manque} px]")
        for f in rapport["rebords"]:
            if f["verdict"] not in ("juste", "non mesurable"):
                print(f"  DÉFAUT rebord ({f['colonne']}, {f['ligne']}) : {f['verdict']}")
    if rapport["a_l_oeil"]:
        print("  à regarder à l'œil, toit absent du relevé : "
              + ", ".join(f"{f['objet']} ({f['colonne']}, {f['ligne']})" for f in rapport["a_l_oeil"]))
    for f in rapport["objets"]:
        if f["verdict"] not in ("juste", "non mesurable"):
            print(f"  DÉFAUT objet {f['objet']} ({f['colonne']}, {f['ligne']}) : {f['verdict']}" + (f" de {f['dx']:+d} px" if "dx" in f else "")
                  + f" ; manque {f['manque']:.0%}, en trop {f['trop']:.0%} de {f['px']} px")
        elif "ecart_accepte" in f:
            print(f"  écart accepté : {f['objet']} ({f['colonne']}, {f['ligne']}), {f['ecart_accepte']} ; "
                  f"{round(max(f['manque'], f['trop']) * f['px'])} px fautifs")
    for p in rapport["posees"]:
        print(f"  DÉFAUT posée sur le {p['sur']} : {p['px']} px, colonnes {p['colonnes'][0]} à {p['colonnes'][1]}, "
              f"lignes {p['lignes'][0]} à {p['lignes'][1]}")


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("capture", type=Path, nargs="?")
    p.add_argument("--neutre", type=Path, help="même vue sans soleil (défaut : l'art du Java)")
    p.add_argument("--ciel", nargs=6, type=float, metavar="C", help="lumière puis ombre, en linéaire (défaut : plein jour)")
    p.add_argument("--rect", nargs=4, type=float, metavar=("X", "L", "W", "H"))
    p.add_argument("--captures", type=Path, help="dossier de <vue>_<heure>.png et <vue>_neutral.png")
    p.add_argument("--revision", help="branche où lire le relevé")
    p.add_argument("--soleil", nargs=3, type=float, default=SOLEIL, metavar=("DX", "DY", "DZ"))
    p.add_argument("--tolerance", type=int, default=TOLERANCE, help="décalage admis, en px (défaut : %(default)s)")
    p.add_argument("--sortie", type=Path, default=SORTIE / "ombres")
    o = p.parse_args(argv)
    manquantes = []
    try:
        if o.captures:
            catalogue = lire_json(f"{DONNEES}/captures.json")
            lots = []
            for vue in catalogue["views"]:
                w, h = vue.get("width", 20), vue.get("height", 11.25)
                rect = (vue["x"] - w / 2, vue["row"] - h / 2, w, h)
                heures = [(e, o.captures / f"{vue['id']}_{e.replace(':', 'h')}.png", catalogue["skies"][e])
                          for e in vue["lightings"] if e in catalogue["skies"]]
                manquantes += [chemin.stem for _, chemin, _ in heures if not chemin.exists()]
                lots.append((vue["id"], rect, o.captures / f"{vue['id']}_neutral.png", [h for h in heures if h[1].exists()]))
            lots = [lot for lot in lots if lot[3]]
            if not lots:
                raise ErreurReference(f"aucune capture au soleil dans {o.captures}")
        elif o.capture and o.rect:
            ciel = {"lit": o.ciel[:3], "shade": o.ciel[3:]} if o.ciel else JOUR
            lots = [(o.capture.stem, tuple(o.rect), o.neutre, [("", o.capture, ciel)])]
        else:
            raise ErreurReference("donner une capture et --rect, ou --captures")
        relief, carte = lire_json(f"{DONNEES}/relief/relief.json", o.revision), Carte()
        constructions, ignorees = construire(lire_json(f"{DONNEES}/relief/constructions.json", o.revision), relief)
        if o.soleil[1] >= 0:
            raise ErreurReference("le soleil doit descendre : DY < 0")
        donnees = lire_json(objets.OBJETS)
        rapports = {}
        o.sortie.mkdir(parents=True, exist_ok=True)
        for vue, rect, neutre, heures in lots:
            scene = Scene(carte, constructions, relief, rect, o.soleil, donnees)
            if neutre is None:
                neutre = scene.comp.image[..., :3]
                scene.genre[scene.comp.animee & (scene.genre != SOL)] = RIEN  # l'eau change trop peu pour gêner
            else:
                neutre = charger(neutre, rect)
            for heure, chemin, ciel in heures:
                nom = chemin.stem
                rapports[nom], image = controler(scene, charger(chemin, rect), neutre, ciel, o.tolerance)
                Image.fromarray(image).save(o.sortie / f"{nom}.png")
                afficher(nom, rapports[nom])
    except (ErreurReference, OSError, ValueError, KeyError) as e:
        print(f"erreur : {e}", file=sys.stderr)
        return 2
    print(f"formes absentes du relevé, non contrôlées : {', '.join(ignorees)}")
    (o.sortie / "rapport.json").write_text(json.dumps(rapports, ensure_ascii=False, indent=1), encoding="utf-8")
    if manquantes:
        print(f"captures manquantes : {', '.join(manquantes)}", file=sys.stderr)
    if any(r["defauts"] for r in rapports.values()):
        return 1
    if all(f["verdict"] == "non mesurable" for r in rapports.values() for f in [*r["constructions"].values(), *r["objets"], *r["rebords"]]):
        print(f"erreur : rien n'a pu être mesuré dans {', '.join(rapports)}", file=sys.stderr)
        return 2
    return 2 if manquantes else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

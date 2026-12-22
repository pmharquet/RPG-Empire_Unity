"""Écarts voulus entre le joueur du jeu Java et le nôtre : trajets, états et coups, image par image.

    python ecarts_joueur.py              refait ecarts/joueur.txt (environ deux minutes)
    python ecarts_joueur.py --verifier   échoue si les règles ne redonnent plus le fichier livré

Même principe qu'ecarts.py : les règles sont écrites une fois, chaque écart voulu est un interrupteur. Tous éteints,
elles doivent redonner l'enregistrement du jeu Java, sinon rien n'est écrit. Tous allumés, elles disent ce que notre jeu
doit faire. PlayerTrialTests compare notre jeu aux enregistrements et n'accepte que les écarts écrits ici.

Le fichier ne contient que les essais qui s'écartent de plus d'un pixel ou d'une image :
  S essai numéros                                  écarts en cause, aucun n'étant superflu
  P image x y dx dy état face set attaque          comme dans l'enregistrement, voir rejouer.py
  H image cible dégâts
"""
import argparse
import collections
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

import numpy as np

ICI = Path(__file__).resolve().parent
ENREGISTREMENT = ICI / "enregistrements/joueur.txt"
SORTIE = ICI / "ecarts/joueur.txt"
CARTE = ICI.parents[2] / "assets/rpg-map.tmx"

ECARTS = {
    "CHOIX-42": "un changement d'état ne coûte plus d'image",
    "CHOIX-46": "le joueur avance jusqu'au contact du mur",
    "CHOIX-46-angle": "en diagonale, il contourne un angle",
    "CHOIX-61-depart": "parti d'un mur, il peut en sortir",
    "CHOIX-41": "il glisse le long d'un monstre",
    "CHOIX-47": "deux touches opposées s'annulent",
    "CHOIX-48": "il se tourne avant de frapper",
    "CHOIX-49": "reprendre la même arme ne fait rien",
    "CHOIX-55": "recharges à leur durée exacte",
    "CHOIX-56": "toucher un bord n'est pas le recouvrir",
    "BUG-07": "l'arc tire une flèche",
    "BUG-08": "second coup possible pendant une demi-seconde",
    "BUG-19": "ellipses et polygones concaves exacts",
}
TOUS = frozenset(ECARTS)

f = np.float32
IMAGE = f(1) / f(60)
HAUTEUR_CARTE = 9600.0
TUILE = 48
CASE = 96  # maille de recherche des obstacles
MARCHE, COURSE = 150, 300
LARGEUR, PROFONDEUR = 30, 20  # emprise au sol ; son coin est à (-15, -24) du centre du sprite
DIAGONALE = f(1) / np.sqrt(f(2))
OPPOSEES = {"G": "D", "D": "G", "H": "B", "B": "H"}
VERS = {"H": (0, 1), "B": (0, -1), "G": (-1, 0), "D": (1, 0)}
DEMI_SECONDE = 0.5
PROGRES = 0.02  # part de l'avance que le recul doit laisser au joueur
# flèche : départ dans l'attaque, dégâts, portée, vitesse, rayon
DEPART_FLECHE, DEGATS_FLECHE, PORTEE_FLECHE, VITESSE_FLECHE, RAYON_FLECHE = 0.88, 12, 8 * TUILE, 16 * TUILE, 0.1 * TUILE
# durée, dégâts, recharge, largeur et portée de la zone
ATTAQUES = {"ONE_SLASH1": (0.3, 10, 1.0, 80, 40), "ONE_SLASH2": (0.3, 10, 1.0, 80, 40),
            "ONE_DODGE": (0.3, 0, 1.0, 50, 25), "POL_SLASH1": (0.3, 15, 1.0, 150, 50),
            "BOW_SHOOT1": (1.08, 0, 2.2, 0, 0)}
SETS = [(["ONE_SLASH1", "ONE_SLASH2"], "ONE_DODGE"), (["POL_SLASH1"], None), (["BOW_SHOOT1"], None)]


# Obstacles de la carte, en pixels, y vers le haut


class Obstacle:
    """Un objet du calque « collision » : test du Java, au bit près, et test exact."""

    AXES = np.array([[0, 1], [1, 0]], dtype=f)

    def __init__(self, element):
        x, y = float(element.get("x")), float(element.get("y"))
        self.largeur, self.hauteur = float(element.get("width") or 0), float(element.get("height") or 0)
        polygone = element.find("polygon")
        self.rond = element.find("ellipse") is not None
        self.points = None
        self.douteux = self.rond and abs(self.largeur - self.hauteur) > 1e-3
        if polygone is None:
            self.bornes = (x, HAUTEUR_CARTE - y - self.hauteur, x + self.largeur, HAUTEUR_CARTE - y)
            self.coin = f(x), f(f(f(HAUTEUR_CARTE) - f(y)) - f(self.hauteur))
            self.taille = f(self.largeur), f(self.hauteur)
            return
        ecarts = [tuple(map(float, p.split(","))) for p in polygone.get("points").split()]
        self.points = [(x + a, HAUTEUR_CARTE - (y + b)) for a, b in ecarts]
        abscisses, ordonnees = zip(*self.points)
        self.bornes = (min(abscisses), min(ordonnees), max(abscisses), max(ordonnees))
        self.sommets = np.array([[f(x) + f(a), f(f(HAUTEUR_CARTE) - f(y)) + f(-b)] for a, b in ecarts], dtype=f)
        cotes = np.roll(self.sommets, -1, 0) - self.sommets
        normales = np.stack([-cotes[:, 1], cotes[:, 0]], 1)
        with np.errstate(invalid="ignore"):  # un côté nul n'a pas de normale, le Java l'ignore aussi
            self.normales = (normales / np.sqrt((normales * normales).sum(1))[:, None]).astype(f)
        self.douteux = not self.est_convexe()

    def est_convexe(self):
        n = len(self.points)
        virages = []
        for i in range(n):
            a, b, c = self.points[i - 1], self.points[i], self.points[(i + 1) % n]
            virages.append((b[0] - a[0]) * (c[1] - b[1]) - (b[1] - a[1]) * (c[0] - b[0]))
        virages = [v for v in virages if abs(v) > 1e-6]
        return all(v > 0 for v in virages) or all(v < 0 for v in virages)

    def arrete_en_java(self, gauche, bas, largeur=LARGEUR, profondeur=PROFONDEUR):
        droite, haut = f(gauche + f(largeur)), f(bas + f(profondeur))
        if self.points is None:
            (x, y), (l, h) = self.coin, self.taille
            if not self.rond:
                return bool(gauche < f(x + l) and droite > x and bas < f(y + h) and haut > y)
            # Une ellipse devient un cercle de son plus petit rayon.
            cx, cy, rayon = f(x + l / f(2)), f(y + h / f(2)), f(min(l, h) / f(2))
            dx, dy = f(cx - max(gauche, min(cx, droite))), f(cy - max(bas, min(cy, haut)))
            return bool(f(dx * dx + dy * dy) < f(rayon * rayon))
        coins = np.array([[gauche, bas], [droite, bas], [droite, haut], [gauche, haut]], dtype=f)
        for axes in (self.normales, self.AXES):
            a = axes[:, :1] * coins[:, 0] + axes[:, 1:] * coins[:, 1]
            b = axes[:, :1] * self.sommets[:, 0] + axes[:, 1:] * self.sommets[:, 1]
            if ((a.max(1) < b.min(1)) | (b.max(1) < a.min(1))).any():
                return False
        return True

    def arrete(self, gauche, bas):
        """Vrai recouvrement ; toucher ne suffit pas."""
        droite, haut, marge = gauche + LARGEUR, bas + PROFONDEUR, 1e-5
        x0, y0, x1, y1 = self.bornes
        if self.points is not None:
            return aire_commune(self.points, gauche, bas, droite, haut) > 1e-4
        if not self.rond:
            return gauche < x1 - marge and droite > x0 + marge and bas < y1 - marge and haut > y0 + marge
        cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        dx = (max(gauche, min(cx, droite)) - cx) / (self.largeur / 2)
        dy = (max(bas, min(cy, haut)) - cy) / (self.hauteur / 2)
        return dx * dx + dy * dy < 1 - 1e-9


def aire_commune(points, gauche, bas, droite, haut):
    """Aire d'un polygone simple découpé par un rectangle (Sutherland-Hodgman)."""
    for axe, borne, sens in ((0, gauche, 1), (0, droite, -1), (1, bas, 1), (1, haut, -1)):
        gardes = []
        for i, fin in enumerate(points):
            debut = points[i - 1]
            a, b = (debut[axe] - borne) * sens, (fin[axe] - borne) * sens
            if (a > 0) != (b > 0):
                t = a / (a - b)
                gardes.append((debut[0] + (fin[0] - debut[0]) * t, debut[1] + (fin[1] - debut[1]) * t))
            if b > 0:
                gardes.append(fin)
        points = gardes
        if not points:
            return 0.0
    return abs(sum(points[i - 1][0] * p[1] - points[i - 1][1] * p[0] for i, p in enumerate(points)) / 2)


class Carte:
    def __init__(self):
        self.cases, self.connus = collections.defaultdict(list), {}
        for groupe in ET.parse(CARTE).getroot().iter("objectgroup"):
            if groupe.get("name") == "collision":
                for element in groupe:
                    self.ranger(Obstacle(element))

    def ranger(self, obstacle):
        x0, y0, x1, y1 = (int(v // CASE) for v in np.add(obstacle.bornes, (-2, -2, 2, 2)))
        for i in range(x0, x1 + 1):
            for j in range(y0, y1 + 1):
                self.cases[i, j].append(obstacle)

    def arrete(self, x, y, ecarts):
        """Le joueur, repéré par le centre de son sprite, serait-il dans un obstacle ?"""
        gauche, bas = f(x - f(15)), f(y - f(24))
        exacts = ("BUG-19" in ecarts, "CHOIX-56" in ecarts)
        cle = exacts, float(gauche), float(bas)
        if cle not in self.connus:
            self.connus[cle] = any(self.touche(o, gauche, bas, *exacts) for o in self.autour(*cle[1:]))
        return self.connus[cle]

    @staticmethod
    def touche(obstacle, gauche, bas, formes_exactes, bords_exacts):
        exact = formes_exactes if obstacle.douteux else bords_exacts and obstacle.points is not None
        return obstacle.arrete(float(gauche), float(bas)) if exact else obstacle.arrete_en_java(gauche, bas)

    def autour(self, gauche, bas, largeur=LARGEUR, profondeur=PROFONDEUR):
        droite, haut = gauche + largeur, bas + profondeur
        trouves = {}
        for i in range(int(gauche // CASE), int(droite // CASE) + 1):
            for j in range(int(bas // CASE), int(haut // CASE) + 1):
                for o in self.cases.get((i, j), ()):
                    x0, y0, x1, y1 = o.bornes
                    if gauche <= x1 + 1 and droite >= x0 - 1 and bas <= y1 + 1 and haut >= y0 - 1:
                        trouves[id(o)] = o
        return trouves.values()


# Règles du joueur


def sans_opposees(touches):
    return "".join(t for t in touches if OPPOSEES.get(t) not in touches)


class Joueur:
    def __init__(self, carte, essai, ecarts, x):
        self.carte, self.ecarts, self.cibles = carte, ecarts, essai.cibles
        self.x, self.y, self.face = x, f(essai.y), essai.face
        self.vies = {i: int(cible[4]) for i, cible in essai.cibles.items()}
        self.etat, self.attaque, self.arme = "R", None, 0
        self.demande, self.court = "", False
        self.ecoule, self.touchees = f(0), set()
        self.recharges, self.file, self.rang, self.attente, self.reste = {}, [], 0, f(0), None
        self.origine, self.fleches, self.coups = None, [], []

    def a(self, ecart):
        return ecart in self.ecarts

    def jouer(self, image, tenues, appuis):
        """Rend la position et l'état après l'image."""
        avant = self.etat
        self.combattre(image, tenues, appuis)
        if self.etat in "MC" and (self.etat == avant or self.a("CHOIX-42") and avant != "A"):
            self.avancer(tenues)
        return (float(self.x), float(self.y)), f"{self.etat} {self.face} {self.arme + 1} {self.attaque or '-'}"

    # États et attaques

    def combattre(self, image, tenues, appuis):
        directions, court = tenues.replace("+", ""), "+" in tenues
        self.demande, self.court = ("", False) if self.etat == "A" else (directions, court)
        for touche in appuis:
            if touche in "123":
                self.prendre(int(touche) - 1)
        if self.a("CHOIX-48") and self.etat != "A":
            self.tourner(directions)
        if "C" in appuis:
            self.enchainer() if self.a("BUG-08") else self.enchainer_en_java()
        parade = SETS[self.arme][1]
        if "P" in appuis and self.etat != "A" and parade and parade not in self.recharges:
            self.commencer(parade)
            self.recharges[parade] = self.recharge(parade)
        vient_de_finir = False
        if self.etat != "A":
            self.etat = self.allure()
            if self.etat != "R":
                self.tourner(self.demande)
        else:
            self.ecoule += IMAGE
            frappe = True
            duree = ATTAQUES[self.attaque][0]
            if self.ecoule >= f(duree) or self.a("CHOIX-55") and self.ecoule >= duree - 1e-6:
                frappe, vient_de_finir = self.finir(directions, court)
            if frappe and self.etat == "A":
                self.toucher(image)
                self.tirer()
        self.voler(image)
        self.recharger(vient_de_finir)

    def allure(self):
        demande = sans_opposees(self.demande) if self.a("CHOIX-47") else self.demande
        return ("C" if self.court else "M") if demande else "R"

    def tourner(self, directions):
        if self.a("CHOIX-47"):
            directions = sans_opposees(directions)
        self.face = next((d for d in "GDHB" if d in directions), self.face)

    def prendre(self, arme):
        if arme == self.arme and self.a("CHOIX-49"):
            return
        self.arme = arme
        self.oublier()
        if self.etat == "A":
            self.reposer()

    def oublier(self):
        """Combo remis à zéro."""
        self.rang, self.attente, self.reste = 0, f(0), None
        self.file.clear()

    def recharge(self, attaque):
        duree = ATTAQUES[attaque][2]
        return duree if self.a("CHOIX-55") else f(duree)

    def commencer(self, attaque):
        self.etat, self.attaque = "A", attaque
        self.ecoule, self.touchees = f(0), set()
        (dx, dy), arc = VERS[self.face], attaque == "BOW_SHOOT1" and self.a("BUG-07")
        self.origine = (float(self.x) + dx * 15, float(self.y) - 14 + dy * 10, self.face) if arc else None

    def reposer(self):
        self.etat, self.attaque = "R", None
        self.tourner(self.demande)

    def lancer_suivante(self):
        if self.etat != "A":
            self.commencer(self.file.pop(0))

    def enchainer(self):
        attaques = SETS[self.arme][0]
        attaque = attaques[self.rang % len(attaques)]
        if self.file or attaque in self.recharges:
            return
        self.recharges[attaque] = self.recharge(attaque)
        self.rang, self.reste = (self.rang + 1) % len(attaques), None
        self.file.append(attaque)
        self.lancer_suivante()

    def enchainer_en_java(self):
        attaques = SETS[self.arme][0]
        if self.rang >= len(attaques):
            self.oublier()
        attaque = attaques[self.rang]
        if attaque in self.recharges:
            self.oublier()
            return
        self.file.append(attaque)
        self.recharges[attaque] = self.recharge(attaque)
        self.rang, self.attente = self.rang + 1, f(0)
        self.lancer_suivante()

    def finir(self, directions, court):
        """Fin d'une attaque. Rend : la suivante frappe-t-elle déjà, et un combo reste-t-il ouvert."""
        if self.file:
            self.commencer(self.file.pop(0))
            return self.a("CHOIX-42"), False
        compte = self.attaque != "ONE_DODGE" and self.rang > 0
        self.reposer()
        if not self.a("BUG-08"):
            self.oublier()
        elif compte:
            self.reste = DEMI_SECONDE
        if self.a("CHOIX-42"):
            self.demande, self.court = directions, court
            self.tourner(directions)
            self.etat = self.allure()
        return False, self.a("BUG-08") and compte

    def recharger(self, vient_de_finir):
        for attaque, reste in list(self.recharges.items()):
            reste = reste - float(IMAGE) if self.a("CHOIX-55") else f(reste - IMAGE)
            if reste <= (1e-6 if self.a("CHOIX-55") else 0):
                del self.recharges[attaque]
            else:
                self.recharges[attaque] = reste
        if self.a("BUG-08"):
            if self.reste is not None and (self.etat == "A" or not vient_de_finir):
                self.reste -= float(IMAGE)
                if self.reste < -1e-6:
                    self.rang, self.reste = 0, None
        elif self.rang > 0 and self.etat != "A":
            self.attente = f(self.attente + IMAGE)
            if self.attente > f(DEMI_SECONDE):
                self.oublier()

    def toucher(self, image):
        _, degats, _, largeur, portee = ATTAQUES[self.attaque]
        if not degats or not largeur:
            return
        for numero, cible in self.cibles.items():
            if numero in self.touchees or self.vies[numero] <= 0:
                continue
            if self.zone_exacte(cible, largeur, portee) if self.a("CHOIX-56") else self.zone(cible, largeur, portee):
                self.touchees.add(numero)
                self.blesser(image, numero, degats)

    def blesser(self, image, numero, degats):
        retires = min(degats, self.vies[numero])
        self.vies[numero] -= retires
        self.coups.append((image, numero, retires))

    def tirer(self):
        if self.origine and self.ecoule >= DEPART_FLECHE - 1e-6:
            self.fleches.append([self.origine, float(self.ecoule) - DEPART_FLECHE - float(IMAGE)])
            self.origine = None

    def voler(self, image):
        """Chaque flèche avance et s'arrête sur la première cible ; les essais tirent en terrain libre."""
        for fleche in list(self.fleches):
            origine, vol = fleche
            fleche[1] = vol + float(IMAGE)
            debut, fin = max(0.0, vol) * VITESSE_FLECHE, min(PORTEE_FLECHE, fleche[1] * VITESSE_FLECHE)
            contacts = [(d, n) for n, c in self.cibles.items() if self.vies[n] > 0
                        for d in [self.contact(origine, c, debut, fin)] if d is not None]
            if contacts:
                self.blesser(image, min(contacts, key=lambda c: c[0])[1], DEGATS_FLECHE)
            if contacts or fin >= PORTEE_FLECHE:
                self.fleches.remove(fleche)

    @staticmethod
    def contact(origine, cible, debut, fin):
        """Distance parcourue par la flèche quand elle touche la cible, ou None."""
        x, y, face = origine
        dx, dy = VERS[face]
        ecarts = (cible[0] - x, cible[0] + cible[2] - x), (cible[1] - y, cible[1] + cible[3] - y)
        (pres, loin), (bas, haut) = ecarts if dx else reversed(ecarts)
        if dx + dy < 0:
            pres, loin = -loin, -pres
        cote = max(0.0, bas, -haut)
        if cote >= RAYON_FLECHE:
            return None
        marge = (RAYON_FLECHE ** 2 - cote ** 2) ** 0.5
        touche = max(debut, pres - marge)
        return touche if touche <= fin and loin + marge > debut else None

    def zone(self, cible, largeur, portee):
        """En Java, le bord touché compte."""
        (dx, dy), x, y = VERS[self.face], float(self.x), float(self.y) - 14
        if dy:
            gauche, bas = x - largeur / 2, y + 10 if dy > 0 else y - 10 - portee
            droite, haut = gauche + largeur, bas + portee
        else:
            gauche, bas = x + 15 if dx > 0 else x - 15 - portee, y - largeur / 2
            droite, haut = gauche + portee, bas + largeur
        return (gauche <= cible[0] + cible[2] and cible[0] <= droite
                and bas <= cible[1] + cible[3] and cible[1] <= haut)

    def zone_exacte(self, cible, largeur, portee):
        """En tuiles et décimaux simples, comme notre jeu : à 0 px du bord, l'arrondi décide."""
        def t(pixels):
            return f(pixels / TUILE)

        dx, dy = VERS[self.face]
        demi_l, demi_p = f(t(LARGEUR) / f(2)), f(t(PROFONDEUR) / f(2))
        cx = f(f(t(float(self.x)) - demi_l) + demi_l)
        cy = f(t(float(self.y) - 24) + demi_p)
        bx, by = f(cx + f(dx) * t(LARGEUR) / f(2)), f(cy + f(dy) * t(PROFONDEUR) / f(2))
        large, long = t(largeur), t(portee)
        if dy:
            gauche, bas, l, h = f(bx - large / f(2)), by if dy > 0 else f(by - long), large, long
        else:
            gauche, bas, l, h = bx if dx > 0 else f(bx - long), f(by - large / f(2)), long, large
        x, y, w, z = (t(v) for v in cible[:4])
        return gauche < f(x + w) and x < f(gauche + l) and bas < f(y + z) and y < f(bas + h)

    # Déplacement

    def avancer(self, tenues):
        dx, dy = ("D" in tenues) - ("G" in tenues), ("H" in tenues) - ("B" in tenues)
        if dx and dy:
            dx, dy = f(dx) * DIAGONALE, f(dy) * DIAGONALE
        vitesse = f(COURSE if self.etat == "C" else MARCHE)
        dx, dy = f(f(f(dx) * vitesse) * IMAGE), f(f(f(dy) * vitesse) * IMAGE)
        x0, y0 = self.x, self.y
        # Parti d'un mur, tout est permis pour en sortir.
        self.libre = self.a("CHOIX-61-depart") and self.carte.arrete(x0, y0, self.ecarts)
        voulu = f(x0 + dx), f(y0 + dy)
        for ax, ay in ((dx, f(0)), (f(0), dy)):
            if ax or ay:
                self.avancer_sur_un_axe(ax, ay)
        if self.a("CHOIX-46-angle"):
            self.contourner(dx, dy, f(voulu[0] - self.x), f(voulu[1] - self.y))
        if not self.a("CHOIX-41") and self.cible_touchee(self.x, self.y):
            self.x, self.y = x0, y0

    def avancer_sur_un_axe(self, ax, ay):
        if not self.est_arrete(f(self.x + ax), f(self.y + ay)):
            self.x, self.y = f(self.x + ax), f(self.y + ay)
            return
        monstre = self.a("CHOIX-41") and self.cible_touchee(f(self.x + ax), f(self.y + ay))
        if self.a("CHOIX-46") or monstre:
            part, _ = self.partager(lambda m: not self.est_arrete(f(self.x + ax * f(m)), f(self.y + ay * f(m))))
            if part:
                self.x, self.y = f(self.x + ax * f(part)), f(self.y + ay * f(part))

    @staticmethod
    def partager(oui):
        """Dichotomie en huit pas : dernière part acceptée, première refusée."""
        a, b = 0.0, 1.0
        for _ in range(8):
            milieu = (a + b) / 2
            if oui(milieu):
                a = milieu
            else:
                b = milieu
        return a, b

    def contourner(self, dx, dy, lx, ly):
        """Les deux axes sont arrêtés : l'un finit son pas, l'autre recule juste assez pour le laisser passer.

        Face à une pente, le recul annulerait l'avance : le joueur s'arrête."""
        if abs(lx) <= 1e-4 * TUILE or abs(ly) <= 1e-4 * TUILE:
            return
        recul_x = self.recul(f(0), ly, f(-dx), f(0), (dx, dy))
        recul_y = self.recul(lx, f(0), f(0), f(-dy), (dx, dy))
        if min(recul_x, recul_y) > 1:
            return
        if recul_x <= recul_y:
            self.x, self.y = f(self.x - dx * f(recul_x)), f(self.y + ly)
        else:
            self.x, self.y = f(self.x + lx), f(self.y - dy * f(recul_y))

    def recul(self, ax, ay, bx, by, voulu):
        def arrete(part):
            return self.est_arrete(f(self.x + ax + bx * f(part)), f(self.y + ay + by * f(part)))

        if arrete(1.0):
            return 9.0
        part = self.partager(arrete)[1]
        avance = ax * voulu[0] + ay * voulu[1]
        reste = avance + part * (bx * voulu[0] + by * voulu[1])
        return part if reste > PROGRES * avance else 9.0

    def est_arrete(self, x, y):
        if not self.libre and self.carte.arrete(x, y, self.ecarts):
            return True
        cible = self.cible_touchee(x, y) if self.a("CHOIX-41") else None
        if cible is None:
            return False
        cx, cy = cible[0] + cible[2] / 2, cible[1] + cible[3] / 2
        return bool(abs(x - cx) < abs(self.x - cx) or abs(y - 14 - cy) < abs(self.y - 14 - cy))

    def cible_touchee(self, x, y):
        x, y = float(x), float(y)
        return next((c for c in self.cibles.values()
                     if x - 15 < c[0] + c[2] and x + 15 > c[0] and y - 24 < c[1] + c[3] and y - 4 > c[1]), None)


# Essais


class Essai:
    def __init__(self, nom, x, y, face, images):
        self.nom, self.x, self.y, self.face, self.images = nom, float(x), float(y), face, int(images)
        self.touches, self.appuis, self.cibles = {}, collections.defaultdict(str), {}
        self.segments, self.coups = [], []

    def positions(self):
        trajet = []
        for rang, (debut, x, y, dx, dy, etat) in enumerate(self.segments):
            fin = self.segments[rang + 1][0] if rang + 1 < len(self.segments) else self.images
            trajet += [((x + dx * (i - debut), y + dy * (i - debut)), etat) for i in range(debut, fin)]
        return trajet


def lire_essais():
    essais = []
    for ligne in ENREGISTREMENT.read_text(encoding="utf-8").splitlines():
        genre, *champs = ligne.split()
        if genre == "S":
            essais.append(Essai(*champs))
            continue
        essai = essais[-1]
        if genre == "E":
            essai.touches[int(champs[0])] = champs[1].replace("-", "")
        elif genre == "A":
            essai.appuis[int(champs[0])] += champs[1]
        elif genre == "T":
            essai.cibles[int(champs[0])] = tuple(map(float, champs[1:]))
        elif genre == "P":
            essai.segments.append((int(champs[0]), *map(float, champs[1:5]), " ".join(champs[5:])))
        elif genre == "H":
            essai.coups.append(tuple(map(int, champs[:3])))
    return essais


def jouer(carte, essai, ecarts, x):
    joueur, tenues, trajet = Joueur(carte, essai, ecarts, x), "", []
    for image in range(essai.images):
        tenues = essai.touches.get(image, tenues)
        trajet.append(joueur.jouer(image, tenues, essai.appuis.get(image, "")))
    return trajet, joueur.coups


def ecart(a, b):
    return max(abs(a[0] - b[0]), abs(a[1] - b[1]))


def pareils(jeu, autre):
    """Un pixel et une image de marge dans les deux sens, dégâts exacts : la tolérance de PlayerTrialTests."""
    (trajet, coups), (trajet2, coups2) = jeu, autre
    if not suit(trajet, trajet2) or not suit(trajet2, trajet) or len(coups) != len(coups2):
        return False
    coups, coups2 = (sorted((cible, image, degats) for image, cible, degats in c) for c in (coups, coups2))
    return all(a[0] == b[0] and a[2] == b[2] and abs(a[1] - b[1]) <= 1 for a, b in zip(coups, coups2))


def suit(trajet, autre):
    for i, (position, etat) in enumerate(trajet):
        voisines = autre[max(0, i - 1):i + 2]
        if min(ecart(position, p) for p, _ in voisines) > 1 or all(etat != e for _, e in voisines):
            return False
    return True


def trouver_depart(carte, essai):
    """L'enregistrement arrondit le départ : on essaie les décimaux simples voisins jusqu'à redonner le Java."""
    java = essai.positions()
    for pas in (0, 1, 2, 3, 4, -1, -2, -3, -4):
        x = f(essai.x)
        for _ in range(abs(pas)):
            x = np.nextafter(x, f(9e9 if pas > 0 else -9e9))
        trajet, coups = jouer(carte, essai, frozenset(), x)
        if coups == essai.coups and all(
                ecart(a, b) < 0.05 and e == e2 for (a, e), (b, e2) in zip(trajet, java)):
            return x
    raise ValueError(f"{essai.nom} : les règles sans écart ne redonnent pas le jeu Java")


def causes(carte, essai, x, notre):
    """Retire un à un les écarts qui ne changent rien."""
    gardes = TOUS
    for e in reversed(list(ECARTS)):
        if pareils(jouer(carte, essai, gardes - {e}, x), notre):
            gardes -= {e}
    return [e for e in ECARTS if e in gardes]


def nombre(v):
    return f"{round(v, 3) + 0:g}" if abs(v) < 1000 else f"{round(v, 3):.3f}".rstrip("0").rstrip(".")


def ecrire(trajet, coups):
    lignes, i = [], 0
    while i < len(trajet):
        (x, y), etat = trajet[i]
        suivante = trajet[i + 1][0] if i + 1 < len(trajet) else (x, y)
        dx, dy = round(suivante[0] - x, 4), round(suivante[1] - y, 4)
        fin = i + 1
        while (fin < len(trajet) and trajet[fin][1] == etat
               and ecart(trajet[fin][0], (x + dx * (fin - i), y + dy * (fin - i))) < 0.02):
            fin += 1
        lignes.append(f"P {i} {nombre(x)} {nombre(y)} {dx:g} {dy:g} {etat}")
        i = fin
    return lignes + [f"H {image} {cible} {degats}" for image, cible, degats in coups]


def comparer():
    carte, lignes, vus = Carte(), [], set()
    for essai in lire_essais():
        x = trouver_depart(carte, essai)
        notre = jouer(carte, essai, TOUS, x)
        if pareils(notre, (essai.positions(), essai.coups)):
            continue
        en_cause = causes(carte, essai, x, notre)
        vus.update(en_cause)
        lignes += [f"S {essai.nom} {' '.join(en_cause)}", *ecrire(*notre)]
    return "\n".join(lignes) + "\n", vus


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--verifier", action="store_true", help="compare au fichier livré sans l'écrire")
    o = p.parse_args(argv)
    texte, vus = comparer()
    inutiles = TOUS - vus
    if inutiles:
        print(f"Écarts jamais vus dans les essais : {', '.join(sorted(inutiles))}")
        return 1
    if not o.verifier:
        SORTIE.parent.mkdir(exist_ok=True)
        SORTIE.write_text(texte, encoding="utf-8", newline="\n")
        return 0
    perime = not SORTIE.exists() or SORTIE.read_text(encoding="utf-8") != texte
    print("PÉRIMÉ" if perime else "IDENTIQUE")
    return int(perime)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

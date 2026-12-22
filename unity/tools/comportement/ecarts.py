"""Écarts voulus entre les menus du jeu Java et les nôtres, geste par geste.

    python ecarts.py [sujet...]              refait ecarts/<sujet>.txt ; sujets : quetes, sac, zones
    python ecarts.py --verifier [sujet...]   échoue si les règles ne redonnent plus les fichiers livrés

Les règles des menus sont écrites ici une seule fois, chaque écart voulu étant un interrupteur (ECARTS). Tous éteints,
elles doivent redonner l'enregistrement du jeu Java, sinon rien n'est écrit. Tous allumés, elles disent ce que notre jeu
doit faire. MenuGestureTests joue les mêmes gestes dans notre jeu et n'accepte que les écarts écrits ici.

Une ligne par geste qui diffère du jeu Java ; « = » pour une colonne identique :
  S nom                                             suite de gestes
  geste numéros | écrans | quêtes | sac | joueur    rang du geste dans la suite, écarts en cause, état attendu
  Quêtes : 0 disponible, 1,n en cours avec sa progression, P prête à rendre, R rendue.
Le nom du joueur (BUG-31) diffère partout : il est vérifié à part et n'est pas écrit.
"""
import argparse
import copy
import json
import math
import re
import sys
from pathlib import Path

ICI = Path(__file__).resolve().parent
ENREGISTREMENTS = ICI / "enregistrements"
SORTIES = ICI / "ecarts"
SUJETS = ("quetes", "sac", "zones")
NOM = "Essai"

ECARTS = {
    "BUG-01": "rien ne tourne derrière le menu principal",
    "BUG-02": "quêtes suivies, rendues et payées",
    "BUG-03": "butins",
    "BUG-09": "O et N seulement sur la question",
    "BUG-11": "inventaire et quêtes dans la partie",
    "BUG-12": "consommer rend des PV, sauf PV au maximum",
    "BUG-15": "plus de blocage au tableau",
    "BUG-16": "un seul inventaire",
    "BUG-20": "boutique ouverte dans la zone de l'invite",
    "BUG-21": "distance mesurée depuis les pieds du PNJ, plus depuis son coin",
    "BUG-26": "W sans sélection au tableau prend la dernière",
    "CHOIX-08": "Options au menu ; pause à cinq entrées, sur Reprendre",
    "CHOIX-09": "nom proposé, champ actif d'emblée, message si le nom est vide",
    "CHOIX-17": "F n'agit que sur la cible la plus proche ; le diaporama cède aux autres",
    "CHOIX-18/24": "un seul cadre à la fois",
    "CHOIX-19": "Échap ferme d'abord le cadre",
    "CHOIX-27": "répliques du Duc",
    "CHOIX-29": "prix selon le niveau",
    "CHOIX-30": "revente à 50 %",
    "CHOIX-31": "sac de départ",
    "CHOIX-32": "quête 8 payée 200",
    "CHOIX-33": "quêtes répétables",
    "CHOIX-34": "herbes à cueillir",
    "CHOIX-35": "oreilles de gobelin",
    "CHOIX-43": "arme et orientation sauvegardées",
    "CHOIX-45": "F ne relance pas le dialogue",
    "CHOIX-65": "Entrée et Espace valident partout",
    "CHOIX-66": "flèches et lettres partout",
    "CHOIX-67": "pas d'entrée dans une catégorie vide",
    "CHOIX-68": "W sans sélection au journal prend la dernière",
    "CHOIX-69": "vente refusée quand les pièces sont au maximum",
    "CHOIX-74": "la place gardée suit l'objet, pas le rang",
    "CHOIX-76": "la cible courante garde une marge",
}
TOUS = frozenset(ECARTS)

CATEGORIES = ["armes", "tenue", "consommable", "outil", "objet-de-quete", "divers"]
EQUIPABLES = ("armes", "tenue", "consommable")
PIECES = "piece-astrale"
PIECES_MAX = 2**31 - 1
LIGNES = {"inventaire": 11, "achat": 10, "vente": 10}
MENU_JAVA = ["Nouvelle Partie", "Charger la dernière partie", "Quitter le jeu"]
MENU = [*MENU_JAVA, "Options"]
NOM_PROPOSE = "Joueur"
LETTRES = {"HAUT": "W", "BAS": "S", "GAUCHE": "A", "DROITE": "D"}
PAUSE_JAVA = ["Reprendre", "Sauvegarder", "Quitter"]
PAUSE = ["Options", "Reprendre", "Sauvegarder", "Quitter", "Retour au menu"]
BUTINS = {"goblin": ["peau-gobelin", "oreille-gobelin"], "ogre": ["peau-ogre"], "orc": ["peau-orc"],
          "lucas": ["peau-lucas"], "rabbit": ["peau-lapin"], "rabbit-horned": ["peau-lapin-cornu"]}
DEPART_JAVA = [["boeuf", 86, False], [PIECES, 1760, False], ["lance-ferite", 7, False], ["lance-acier", 5, False]]
DUC, MARCHAND = "duc-michel", "jean-benoit"
# Zones de la touche F en pixels du Java, autour du centre du sprite du joueur ; un carré est donné par son coin.
PORTEE, MARGE_SORTIE, MARGE_CHOIX = 70, 4.8, 9.6
TABLEAU, DIAPORAMA, COMPTOIR, COTE = (2496, 2205), (8300, 2530), (1306, 1831), 48
PIEDS = (64, 32)  # du coin d'un PNJ au point où le joueur se tient sur ses pieds


def lire_donnees(nom):
    return json.loads((ICI.parents[1] / f"Assets/RpgEmpire/Data/{nom}.json").read_text(encoding="utf-8"))


OBJETS = {o["id"]: o for o in lire_donnees("items")["items"]}
ARTICLES = lire_donnees("shop")["itemIds"]
DIALOGUES = {d["id"]: d for d in lire_donnees("dialogues")["dialogues"]}
QUETES = {q["id"]: q for q in lire_donnees("quests")["quests"]}
DEPART = [[o["itemId"], o["quantity"], False] for o in lire_donnees("new-game")["inventory"]]
HERBES = {h["id"]: (h["x"] * 48, h["l"] * 48 + 24) for h in lire_donnees("herbs")["herbs"]}
PNJ = {p["id"]: (p["x"] * 48 - 64, p["y"] * 48 - 8) for p in lire_donnees("npcs")["npcs"]}


class Bloque(Exception):
    """Le jeu Java ne répondrait plus (BUG-15)."""


class Place:
    """Place gardée dans un catalogue : catégorie, colonne, rang, défilement, objet choisi."""

    def __init__(self):
        self.categorie, self.dans_liste = 0, False
        self.revenir()

    def revenir(self):
        self.rang = self.defilement = 0
        self.objet = None


def quantite(sac, objet):
    return next((pile[1] for pile in sac if pile[0] == objet), 0)


def poser(sac, objet, nombre):
    for pile in sac:
        if pile[0] == objet:
            pile[1] = nombre
            return
    sac.append([objet, nombre, False])


def sans_vides(sac):
    return [pile for pile in sac if pile[1] > 0]


def ecrire_pile(pile):
    return f"{pile[0]}={pile[1]}{'*' if pile[2] else ''}"


def quete_suivante(listees, choisie, pas):
    """Le Java parcourt les huit quêtes à partir du rang choisi, -1 compris."""
    rang = choisie
    while True:
        rang = (rang + pas) % 8
        if rang + 1 in listees:
            return rang


class Menu:
    """Menu principal : choix, nom demandé ou None, message."""

    def __init__(self):
        self.option, self.nom, self.message, self.ferme = MENU[0], None, "", False

    def __str__(self):
        nom = "" if self.nom is None else f" nom «{self.nom}»"
        return f"menu {self.option}{nom}" + (f" : {self.message}" if self.message else "") + (
            " : jeu fermé" if self.ferme else "")


class Jeu:
    def __init__(self, ecarts, sac, x, y):
        self.ecarts, self.pnj = ecarts, dict(PNJ)
        self.sac = []
        for pile in [] if sac == "-" else sac.split(" "):
            objet, nombre = pile.split("=")
            self.sac.append([objet, int(nombre.rstrip("*")), nombre.endswith("*")])
        self.quetes = dict.fromkeys(QUETES, "0")
        self.progres = dict.fromkeys(QUETES, 0)
        self.sauvegarde, self.cueillies, self.menu = None, set(), None
        self.renaitre()
        self.x, self.y = x, y
        self.fermer_tout()
        self.suivre_les_objets()

    def a(self, ecart):
        return ecart in self.ecarts

    def renaitre(self):
        self.pv, self.x, self.y, self.face, self.arme = 100, 8300, 2530, "B", 1

    def fermer_tout(self):
        """Partie neuve ou chargée : chaque cadre repart de zéro."""
        self.dialogue = self.boutique = None
        self.tableau = self.journal = self.inventaire = self.diapo = self.pause = False
        self.visees = []
        self.option, self.message = "Reprendre", ""
        self.quete_tableau, self.detail_tableau, self.texte_tableau = -1, False, False
        self.quete_journal, self.detail_journal = -1, False
        self.places = {"inventaire": Place(), "achat": Place(), "vente": Place()}
        self.copier_sacs()

    # Sac

    def copier_sacs(self, inventaire=True, boutique=True):
        """BUG-16 : l'inventaire et la boutique du Java travaillent chacun sur leur copie du fichier."""
        if inventaire:
            self.sac_inventaire = copy.deepcopy(self.sac)
        if boutique:
            self.sac_boutique = copy.deepcopy(self.sac)

    def sac_de(self, cadre):
        if self.a("BUG-16"):
            return self.sac
        return self.sac_boutique if cadre == "vente" else self.sac_inventaire

    def prix(self, objet):
        if self.a("CHOIX-29"):
            return OBJETS[objet]["value"]
        if objet not in ARTICLES:
            return 0
        return 30 if OBJETS[objet]["category"] in ("armes", "tenue", "outil") else OBJETS[objet]["value"]

    def revente(self, objet):
        if objet == PIECES:
            return 0
        return self.prix(objet) // 2 if self.a("CHOIX-30") else self.prix(objet)

    def ajouter(self, objet, nombre):
        poser(self.sac, objet, quantite(self.sac, objet) + nombre)
        self.sac = sans_vides(self.sac)
        self.suivre_les_objets()

    # Quêtes

    def suivre_les_objets(self):
        if not self.a("BUG-02"):
            return
        for numero, quete in QUETES.items():
            but = quete["objective"]
            if but["type"] == "collect" and self.quetes[numero] in ("1", "P"):
                self.avancer(numero, min(quantite(self.sac, but["targetId"]), but["quantity"]))

    def avancer(self, numero, progres):
        self.progres[numero] = progres
        self.quetes[numero] = "P" if progres >= QUETES[numero]["objective"]["quantity"] else "1"

    def accepter(self, numero):
        self.quetes[numero], self.progres[numero] = "1", 0
        self.suivre_les_objets()

    def rendre(self, numero):
        quete = QUETES[numero]
        but = quete["objective"]
        if but["type"] == "collect":
            poser(self.sac, but["targetId"], quantite(self.sac, but["targetId"]) - but["quantity"])
        self.quetes[numero] = "0" if self.a("CHOIX-33") and quete["repeatable"] else "R"
        self.progres[numero] = 0
        self.ajouter(PIECES, 50 if numero == 8 and not self.a("CHOIX-32") else quete["reward"]["quantity"])

    def quetes_du_tableau(self):
        return [n for n in QUETES if n != 1 and self.quetes[n] in ("0", "P")]

    def quetes_du_journal(self):
        return [n for n in QUETES if self.quetes[n] in ("1", "P")]

    # Gestes

    def faire(self, geste, x, y):
        self.jouer_geste(geste, x, y)
        libre = not (self.menu or self.pause or self.cadre_ouvert())
        self.visees = self.cibles() if libre else []

    def jouer_geste(self, geste, x, y):
        nom, _, valeur = geste.partition(":")
        if nom == "aller":
            self.x, self.y = x, y
        elif nom == "deplacer":
            pnj, *coin = valeur.split(",")
            self.pnj[identifiant(pnj)] = tuple(map(float, coin))
        elif nom == "tourner":
            self.face = valeur
        elif nom == "donner":
            objet, nombre = valeur.split("=")
            self.ajouter(objet, int(nombre))
            self.copier_sacs(boutique=False)
        elif nom == "tuer":
            self.tuer(valeur)
        elif nom == "pv":
            self.pv = int(valeur)
        elif nom == "set":
            self.arme = int(valeur)
        elif nom == "mourir":
            self.renaitre()
        elif nom == "nouvelle":
            self.menu = None
            self.commencer()
        elif nom == "menu" or nom == "charger" and self.sauvegarde is None:
            self.ouvrir_menu()
        elif nom == "charger":
            self.menu = None
            self.charger()
            self.fermer_tout()
        elif nom == "nom":
            for lettre in valeur.upper():
                self.appuyer(lettre)
            if self.menu and self.menu.nom is not None:
                self.menu.nom = valeur if self.a("CHOIX-09") else self.menu.nom + valeur
                self.menu.message = "" if self.a("CHOIX-09") else self.menu.message
        else:
            self.appuyer(geste)

    def tuer(self, espece):
        self.face = "D"  # le banc frappe un vrai coup vers la droite
        if self.a("BUG-03"):
            for objet in BUTINS[espece]:
                if objet != "oreille-gobelin" or self.a("CHOIX-35"):
                    self.ajouter(objet, 1)
        if self.a("BUG-02"):
            for numero, quete in QUETES.items():
                but = quete["objective"]
                if self.quetes[numero] == "1" and but["type"] == "kill" and but["targetId"] == espece:
                    self.avancer(numero, self.progres[numero] + 1)

    def commencer(self):
        if self.a("BUG-11"):
            self.sac = copy.deepcopy(DEPART if self.a("CHOIX-31") else DEPART_JAVA)
            self.quetes, self.progres = dict.fromkeys(QUETES, "0"), dict.fromkeys(QUETES, 0)
        self.fermer_tout()
        self.renaitre()

    def sauver(self):
        self.sauvegarde = copy.deepcopy(
            (self.pv, self.x, self.y, self.sac, self.quetes, self.progres, self.arme, self.face))

    def charger(self):
        self.renaitre()
        self.pv, self.x, self.y, sac, quetes, progres, arme, face = copy.deepcopy(self.sauvegarde)
        if self.a("BUG-11"):
            self.sac, self.quetes, self.progres = sac, quetes, progres
        if self.a("CHOIX-43"):
            self.arme, self.face = arme, face

    def cibles(self):
        """Ce que F atteint d'ici, dans l'ordre où le jeu Java le lit ; chez nous, une cible au plus."""
        def dans(coin):
            return all(0 <= a - b <= COTE for a, b in zip((self.x, self.y), coin))

        dx, dy = PIEDS if self.a("BUG-21") else (0, 0)
        points = {nom: (x + dx, y + dy) for nom, (x, y) in self.pnj.items()} | {"tableau": TABLEAU}
        if self.a("CHOIX-34"):
            points |= {nom: point for nom, point in HERBES.items() if nom not in self.cueillies}
        distances = {nom: math.dist((self.x, self.y), point) for nom, point in points.items()}
        if not self.a("BUG-20"):
            distances[MARCHAND] = 0 if dans(COMPTOIR) else math.inf
        visees = self.visees if self.a("CHOIX-76") else []
        atteintes = [nom for nom, d in distances.items() if d < PORTEE + (MARGE_SORTIE if nom in visees else 0)]
        if self.a("CHOIX-17") and atteintes:
            return [min(atteintes, key=lambda nom: distances[nom] - (MARGE_CHOIX if nom in visees else 0))]
        return atteintes + (["diaporama"] if dans(DIAPORAMA) else [])

    def cadre_ouvert(self):
        return bool(self.dialogue or self.tableau or self.journal or self.inventaire or self.boutique or self.diapo)

    def valide(self, touche, touche_java):
        return touche in ("ENTREE", "ESPACE") if self.a("CHOIX-65") else touche == touche_java

    def appuyer(self, touche):
        if not self.menu:
            self.dans_la_partie(touche)
            return
        if not self.a("BUG-01"):  # le menu ne lit rien tant que la pause est ouverte derrière lui
            en_pause = self.pause
            self.dans_la_partie(touche)
            if self.pause or en_pause and touche != "ECHAP":
                return
        self.dans_le_menu(touche)

    # Menu principal

    def ouvrir_menu(self):
        """Le jeu Java prépare une partie dès son lancement, derrière le menu."""
        self.fermer_tout()
        self.renaitre()
        self.menu = Menu()

    def dans_le_menu(self, touche):
        menu, options = self.menu, MENU if self.a("CHOIX-08") else MENU_JAVA
        saisie = menu.nom is not None and self.a("CHOIX-09")
        if saisie and touche == "ECHAP":
            menu.nom, menu.message = None, ""
        if saisie and touche != "ENTREE":
            return
        if self.a("CHOIX-66"):
            touche = {"W": "HAUT", "S": "BAS"}.get(touche, touche)
        if touche in ("HAUT", "BAS"):
            pas = 1 if touche == "BAS" else -1
            menu.option = options[(options.index(menu.option) + pas) % len(options)]
        elif self.valide(touche, "ENTREE"):
            {"Nouvelle Partie": self.demander_nom, "Charger la dernière partie": self.charger_du_menu,
             "Quitter le jeu": self.quitter, "Options": lambda: None}[menu.option]()

    def demander_nom(self):
        self.menu.message = ""
        if self.menu.nom is None:
            self.menu.nom = NOM_PROPOSE if self.a("CHOIX-09") else ""
        elif self.menu.nom:
            self.menu = None
            if self.a("BUG-01"):
                self.commencer()
        elif self.a("CHOIX-09"):
            self.menu.message = "Entrez un nom pour commencer"

    def charger_du_menu(self):
        if self.sauvegarde is None:
            self.menu.message = "Aucune sauvegarde trouvée"
            return
        self.menu = None
        self.charger()
        if self.a("BUG-01"):
            self.fermer_tout()

    def quitter(self):
        self.menu.ferme = True

    def dans_la_partie(self, touche):
        if self.pause:
            self.dans_pause(touche)
            return
        if touche == "ECHAP":
            if self.a("CHOIX-19") and self.cadre_ouvert():
                self.dialogue = self.boutique = None
                self.tableau = self.journal = self.inventaire = self.diapo = False
                return
            self.pause, self.message = True, ""
            if self.a("CHOIX-08"):
                self.option = "Reprendre"
            return
        if touche in LETTRES:
            if not self.a("CHOIX-66"):
                return
            touche = LETTRES[touche]
        if self.a("CHOIX-18/24"):
            self.appuyer_un_cadre(touche)
        else:
            self.appuyer_comme_le_java(touche)

    def appuyer_un_cadre(self, touche):
        atteintes = self.cibles() if touche == "F" else []
        if self.dialogue:
            if self.a("CHOIX-45") or not self.parler_a_un(atteintes):
                self.dans_dialogue(touche)
        elif self.inventaire:
            self.basculer_inventaire() if touche == "E" else self.dans_catalogue("inventaire", touche)
        elif self.boutique:
            self.basculer_boutique() if touche == "F" else self.dans_boutique(touche)
        elif self.tableau:
            self.basculer_tableau() if touche == "F" else self.dans_tableau(touche)
        elif self.journal:
            self.basculer_journal() if touche == "G" else self.dans_journal(touche)
        elif self.diapo:
            self.diapo = touche != "F"  # les suites n'y jouent pas d'autre touche
        elif touche == "E":
            self.basculer_inventaire()
        elif touche == "G":
            self.basculer_journal()
        else:
            self.parler_a_un(atteintes)
            self.agir_sur_un_lieu(atteintes)
            if MARCHAND in atteintes:
                self.basculer_boutique()

    def appuyer_comme_le_java(self, touche):
        """Chaque cadre lit les touches de son côté, dans l'ordre de Main.render."""
        atteintes = self.cibles() if touche == "F" else []
        if self.cadre_ouvert():
            atteintes = [nom for nom in atteintes if nom not in HERBES]
        if not (self.journal or self.tableau):  # Player.canMove
            if touche == "E" and not self.boutique:
                self.basculer_inventaire()
            elif MARCHAND in atteintes and not self.inventaire:
                self.basculer_boutique()
        if self.dialogue and self.a("CHOIX-45") or not self.parler_a_un(atteintes):
            if self.dialogue:
                self.dans_dialogue(touche)
        if self.inventaire:
            self.dans_catalogue("inventaire", touche)
        if self.boutique:
            self.dans_boutique(touche)
        self.agir_sur_un_lieu(atteintes)
        if touche == "G":
            self.basculer_journal()
        if self.journal:
            self.dans_journal(touche)
        if self.tableau and "tableau" not in atteintes:
            self.dans_tableau(touche)

    def parler_a_un(self, atteintes):
        """Chaque PNJ atteint ouvre son dialogue à la place du précédent : le dernier reste."""
        pnj = [nom for nom in atteintes if nom in self.pnj and nom != MARCHAND]
        if pnj:
            self.parler(pnj[-1])
        return bool(pnj)

    def agir_sur_un_lieu(self, atteintes):
        if "tableau" in atteintes:
            self.basculer_tableau()
        if "diaporama" in atteintes:
            self.diapo = not self.diapo
        for herbe in HERBES.keys() & set(atteintes):
            self.cueillies.add(herbe)
            self.ajouter("herbe-soin", 1)

    def dans_pause(self, touche):
        options = PAUSE if self.a("CHOIX-08") else PAUSE_JAVA
        if self.a("CHOIX-66"):
            touche = {"W": "HAUT", "S": "BAS"}.get(touche, touche)
        if touche == "ECHAP":
            self.pause = False
            if not self.a("CHOIX-19"):
                self.dialogue, self.tableau = None, False
        elif touche in ("HAUT", "BAS"):
            pas = 1 if touche == "BAS" else -1
            self.option = options[(options.index(self.option) + pas) % len(options)]
        elif self.valide(touche, "ENTREE"):
            if self.a("CHOIX-08"):
                self.message = ""
            if self.option == "Reprendre":
                self.pause = False
            elif self.option == "Sauvegarder":
                self.sauver()
                self.message = "Partie sauvegardée !"

    # Dialogue

    def parler(self, pnj):
        if pnj == DUC:
            etat = self.quetes[1] if self.a("CHOIX-27") and self.a("BUG-02") else "0"
            pnj += {"0": "-proposition", "1": "-en-cours", "P": "-a-rendre", "R": "-rendue"}[etat]
        self.dialogue = [pnj, 1]

    def dans_dialogue(self, touche):
        nom, replique = self.dialogue
        repliques = DIALOGUES[nom]["lines"]
        if touche in ("O", "N") and (repliques[replique - 1].get("choice", False) or not self.a("BUG-09")):
            self.dialogue = None
            if touche == "O":
                self.accepter(1)
        elif self.valide(touche, "ENTREE"):
            if replique < len(repliques):
                self.dialogue[1] += 1
            else:
                self.dialogue = None
                if DIALOGUES[nom]["outcome"] == "questTurnIn":
                    self.rendre(1)

    # Inventaire et boutique

    def basculer_inventaire(self):
        self.inventaire = not self.inventaire
        self.copier_sacs(boutique=False)
        if self.inventaire:
            self.retrouver_place("inventaire")

    def basculer_boutique(self):
        self.boutique = None if self.boutique else "achat"
        if self.boutique:
            self.retrouver_place("achat")

    def contenu(self, cadre):
        categorie = CATEGORIES[self.places[cadre].categorie]
        piles = [[a, 1, False] for a in ARTICLES] if cadre == "achat" else self.sac_de(cadre)
        return [pile for pile in piles if OBJETS[pile[0]]["category"] == categorie]

    def retrouver_place(self, cadre):
        """Le Java garde le rang, même sorti de la liste ; chez nous l'objet choisi, sinon son voisin."""
        place = self.places[cadre]
        if self.a("CHOIX-74") and place.dans_liste:
            piles = self.contenu(cadre)
            rangs = [r for r, pile in enumerate(piles) if pile[0] == place.objet]
            self.choisir(cadre, rangs[0] if rangs else place.rang)

    def choisir(self, cadre, rang):
        place, piles, lignes = self.places[cadre], self.contenu(cadre), LIGNES[cadre]
        if not piles and self.a("CHOIX-67"):
            place.dans_liste = False
            place.revenir()
            return
        place.rang = max(0, min(rang, len(piles) - 1))
        place.objet = piles[place.rang][0] if piles else None
        place.defilement = min(max(place.rang - lignes + 1, min(place.defilement, place.rang)),
                               max(0, len(piles) - lignes))

    def dans_boutique(self, touche):
        onglet = self.boutique
        self.dans_catalogue(onglet, touche)
        autre = {("achat", "E"): "vente", ("vente", "Q"): "achat"}.get((onglet, touche))
        if autre:
            self.boutique = autre
            self.copier_sacs(inventaire=False)
            self.retrouver_place(autre)

    def dans_catalogue(self, cadre, touche):
        place, piles = self.places[cadre], self.contenu(cadre)
        if touche in ("W", "S"):
            pas = 1 if touche == "S" else -1
            if not place.dans_liste:
                place.categorie = (place.categorie + pas) % len(CATEGORIES)
            elif 0 <= place.rang + pas < len(piles):
                self.choisir(cadre, place.rang + pas)
        elif touche == "D" and not place.dans_liste:
            if piles or not self.a("CHOIX-67"):
                place.dans_liste = True
                place.revenir()
                self.choisir(cadre, 0)
        elif touche == "A" and place.dans_liste:
            place.dans_liste = False
            place.revenir()
        elif self.valide(touche, "ESPACE") and place.dans_liste and place.rang < len(piles):
            {"inventaire": self.utiliser, "achat": self.acheter, "vente": self.vendre}[cadre](piles[place.rang])
            if cadre == "vente" or cadre == "inventaire" and self.a("BUG-12"):
                self.choisir(cadre, place.rang)

    def utiliser(self, pile):
        objet = pile[0]
        categorie = OBJETS[objet]["category"]
        if categorie == "consommable" and self.a("BUG-12"):
            if self.pv < 100:
                self.pv = min(100, self.pv + OBJETS[objet]["healAmount"])
                self.ajouter(objet, -1)
                self.copier_sacs(boutique=False)
            return
        sac = self.sac_de("inventaire")
        if categorie in EQUIPABLES:
            equipe = not pile[2]
            for autre in sac:
                if self.emplacement(autre[0]) == self.emplacement(objet):
                    autre[2] = False
            pile[2] = equipe
        if not self.a("BUG-16"):
            self.sac = copy.deepcopy(sans_vides(sac))

    @staticmethod
    def emplacement(objet):
        categorie = OBJETS[objet]["category"]
        return "consommable" if categorie == "consommable" else OBJETS[objet].get("equipSlot")

    def acheter(self, pile):
        objet, sac = pile[0], self.sac_de("achat")
        reste = quantite(sac, PIECES) - self.prix(objet)
        if reste < 0:
            return
        self.sac = copy.deepcopy(sac)
        poser(self.sac, PIECES, reste)
        self.sac = sans_vides(self.sac)
        self.ajouter(objet, 1)
        self.copier_sacs(boutique=False)

    def vendre(self, pile):
        gain, sac = self.revente(pile[0]), self.sac_de("vente")
        if gain <= 0:
            return
        pieces = quantite(sac, PIECES) + gain
        if pieces > PIECES_MAX:
            if self.a("CHOIX-69"):
                return
            pieces -= 2**32
        poser(sac, PIECES, pieces)
        pile[1] -= 1
        if pile[1] == 0:
            sac.remove(pile)
        self.sac = sac if self.a("BUG-16") else copy.deepcopy(sac)
        self.suivre_les_objets()

    # Tableau et journal

    def basculer_tableau(self):
        self.tableau = not self.tableau

    def basculer_journal(self):
        self.journal = not self.journal
        listees = self.quetes_du_journal()
        if self.a("CHOIX-74") and self.quete_journal >= 0 and self.quete_journal + 1 not in listees:
            # Une quête rendue (BUG-02) quitte le journal : sa voisine est choisie.
            suivantes = [n for n in listees if n > self.quete_journal + 1]
            self.quete_journal = (suivantes[0] if suivantes else listees[-1] if listees else 0) - 1

    def dans_tableau(self, touche):
        listees = self.quetes_du_tableau()
        if touche in ("W", "S"):
            if not listees:
                if self.quete_tableau == -1 and not self.a("BUG-15"):
                    raise Bloque
                return
            if touche == "W" and self.quete_tableau == -1 and self.a("BUG-26"):
                self.quete_tableau = listees[-1] - 1
            else:
                self.quete_tableau = quete_suivante(listees, self.quete_tableau, 1 if touche == "S" else -1)
            self.texte_tableau = True
        elif self.valide(touche, "ENTREE") and self.quete_tableau >= 0:
            numero = self.quete_tableau + 1
            self.quete_tableau, self.texte_tableau = -1, False
            self.rendre(numero) if self.quetes[numero] == "P" else self.accepter(numero)
        elif touche == "D" and self.quete_tableau >= 0:
            self.detail_tableau = not self.detail_tableau
            self.texte_tableau = self.texte_tableau or self.detail_tableau

    def dans_journal(self, touche):
        listees = self.quetes_du_journal()
        if touche in ("W", "S") and listees:
            if touche == "W" and self.quete_journal == -1 and self.a("CHOIX-68"):
                self.quete_journal = listees[-1] - 1
            else:
                self.quete_journal = quete_suivante(listees, self.quete_journal, 1 if touche == "S" else -1)
        elif touche == "D" and self.quete_journal >= 0:
            self.detail_journal = not self.detail_journal

    # État

    def ecrans(self):
        def liste(listees, choisie, detail):
            texte = ",".join(f"{n}{'*' if n == choisie + 1 else ''}" for n in listees) or "vide"
            return texte + (" detail" if detail and choisie >= 0 else "")

        def catalogue(cadre):
            p = self.places[cadre]
            piles = " ".join(map(ecrire_pile, self.contenu(cadre)))
            return f"{cadre} {p.categorie} {'o' if p.dans_liste else 'c'} {p.rang} {p.defilement} [{piles}]"

        ouverts = [str(self.menu)] if self.menu else []
        if self.dialogue:
            ouverts.append(f"dialogue {self.dialogue[0]} {self.dialogue[1]}")
        if self.tableau:
            ouverts.append("tableau " + liste(self.quetes_du_tableau(), self.quete_tableau,
                                              self.detail_tableau and self.texte_tableau))
        if self.journal:
            ouverts.append("journal " + liste(self.quetes_du_journal(), self.quete_journal, self.detail_journal))
        if self.inventaire:
            ouverts.append(catalogue("inventaire"))
        if self.boutique:
            ouverts.append(catalogue(self.boutique))
        if self.diapo:
            ouverts.append("diapo")
        if self.pause:
            ouverts.append(f"pause {self.option}" + (f" : {self.message}" if self.message else ""))
        return " + ".join(ouverts) or "-"

    def etat(self):
        if self.menu and self.a("BUG-01"):
            return (str(self.menu), "-", "-", "-")
        suivies = self.a("BUG-02")
        quetes = " ".join(f"{n}:1,{self.progres[n]}" if suivies and e == "1" else f"{n}:{e}"
                          for n, e in self.quetes.items())
        joueur = f"{self.pv} {self.x:g} {self.y:g} {self.face} {self.arme}"
        return (self.ecrans(), quetes, " ".join(map(ecrire_pile, self.sac)) or "vide", joueur)


BLOQUE = ("BLOQUE", "-", "-", "-")


def jouer(ecarts, suite):
    """État après chaque geste ; s'arrête sur un blocage."""
    jeu, etats = None, []
    for geste, x, y in suite["gestes"]:
        try:
            if jeu is None:
                jeu = Jeu(ecarts, suite["sac"], x, y)
            else:
                jeu.faire(geste, x, y)
        except Bloque:
            return etats + [BLOQUE]
        etats.append(jeu.etat())
    return etats


def lire_enregistrement(sujet):
    suites = {}
    for ligne in (ENREGISTREMENTS / f"{sujet}.txt").read_text(encoding="utf-8").splitlines():
        champs = ligne[2:].split(" | ")
        if ligne.startswith("S "):
            suite = suites[champs[0]] = {"sac": champs[1], "gestes": [], "etats": []}
        elif ligne.startswith("G "):
            geste, ecrans, *reste = champs
            if ecrans.startswith("BLOQUE"):
                suite["gestes"].append((geste, 0, 0))
                suite["etats"].append(BLOQUE)
                continue
            quetes, sac, joueur, _ = reste
            pv, x, y, face, arme = joueur.split(" ")
            suite["gestes"].append((geste, float(x), float(y)))
            ecrans = re.sub(r"dialogue (\S+)", lambda m: "dialogue " + identifiant(m[1], "-proposition"), ecrans)
            suite["etats"].append((ecrans, quetes, sac, f"{pv} {float(x):g} {float(y):g} {face} {arme}"))
    return suites


def identifiant(nom, suite_du_duc=""):
    """Duc_Michel : duc-michel ; sa seule conversation en Java est la proposition."""
    nom = nom.lower().replace("_", "-")
    return nom + suite_du_duc if nom == DUC else nom


def comparer(sujet):
    lignes, vus = [], set()
    for nom, suite in lire_enregistrement(sujet).items():
        java, attendu = suite["etats"], jouer(TOUS, suite)
        if jouer(frozenset(), suite) != java:
            raise ValueError(f"{sujet}, {nom} : les règles sans écart ne redonnent pas le jeu Java")
        # Un écart est en cause s'il change l'état quand on le retire du nôtre, à défaut quand on l'ajoute au Java.
        sans = {e: jouer(TOUS - {e}, suite) for e in ECARTS}
        avec = {e: jouer(frozenset({e}), suite) for e in ECARTS}
        differents = []
        for rang, etat in enumerate(attendu):
            origine = java[rang] if rang < len(java) else BLOQUE
            if etat == origine:
                continue
            causes = [e for e in ECARTS if sans[e][rang:rang + 1] != [etat]]
            causes = causes or [e for e in ECARTS if avec[e][rang:rang + 1] != [origine]]
            if not causes:
                raise ValueError(f"{sujet}, {nom}, geste {rang} : écart sans numéro")
            vus.update(causes)
            colonnes = " | ".join("=" if a == b else a for a, b in zip(etat, origine))
            differents.append(f"{rang} {' '.join(causes)} | {colonnes}")
        if differents:
            lignes += [f"S {nom}", *differents]
    return "\n".join(lignes) + "\n", vus


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("sujets", nargs="*", metavar="sujet", help="défaut : tous")
    p.add_argument("--verifier", action="store_true", help="compare aux fichiers livrés sans les écrire")
    o = p.parse_args(argv)
    sujets = o.sujets or SUJETS
    if set(sujets) - set(SUJETS):
        p.error(f"sujets possibles : {', '.join(SUJETS)}")
    perimes, vus = [], set()
    for sujet in sujets:
        texte, causes = comparer(sujet)
        vus |= causes
        fichier = SORTIES / f"{sujet}.txt"
        if not o.verifier:
            SORTIES.mkdir(exist_ok=True)
            fichier.write_text(texte, encoding="utf-8", newline="\n")
        elif not fichier.exists() or fichier.read_text(encoding="utf-8") != texte:
            perimes.append(sujet)
    if set(sujets) == set(SUJETS):
        inutiles = TOUS - vus
        if inutiles:
            print(f"Écarts jamais vus dans les suites : {', '.join(sorted(inutiles))}")
            return 1
    if o.verifier:
        print(f"PÉRIMÉ : {', '.join(perimes)}" if perimes else "IDENTIQUE")
    return int(bool(perimes))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

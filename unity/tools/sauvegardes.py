"""Fabrique des dossiers de sauvegarde pour contrôler l'exécutable, puis vérifie ce que le jeu en a fait.

    python unity/tools/sauvegardes.py creer DOSSIER                  un sous-dossier par cas, et attendus.txt
    python unity/tools/sauvegardes.py verifier DOSSIER CAS charge    après un chargement, sans sauvegarder
    python unity/tools/sauvegardes.py verifier DOSSIER CAS sauve     après une seule sauvegarde

Lancer le jeu sur un cas, toujours avec les deux options et des chemins absolus :

    "RPG Empire.exe" -rpgSaveDir "DOSSIER\\CAS" -logFile "DOSSIER\\CAS.log"

Sans -rpgSaveDir, le jeu lit et écrit les sauvegardes du joueur. Sans -logFile, Unity écrit son journal dans leur
dossier. Chaque essai demande un dossier neuf : le jeu modifie les fichiers.
"""
import argparse
import copy
import json
import sys
from dataclasses import dataclass, field
from pathlib import Path

VERSION = 1
PRINCIPALE = "savegame.json"
SECOURS = "savegame.bak.json"
VERSION_FUTURE = f"savegame.v{VERSION + 1}.json"

ABIMEE = "« La sauvegarde est abîmée, et aucune copie de secours ne peut être lue. », seul choix « Annuler »."
RECENTE = "« La sauvegarde vient d'une version plus récente du jeu. », seul choix « Annuler »."
COPIE = "« Sauvegarde abîmée ou absente : une copie plus ancienne a été chargée. », puis « Continuer »"


@dataclass
class Cas:
    nom: str
    fichiers: dict
    voit: str  # après « Charger la dernière partie »
    disque: str
    # Fichiers gardés après une sauvegarde, en plus de la principale : nouveau nom -> nom d'origine.
    gardes: dict = field(default_factory=lambda: {SECOURS: PRINCIPALE})


def partie(position, orientation, vie, armes, objets, quetes, herbes, heure, duree):
    """Une partie telle que le jeu l'écrit : objets dans l'ordre du catalogue, toutes les quêtes présentes."""
    return {
        "version": VERSION,
        "playerId": "5b0f7c52-8d0e-4c55-9a39-2f6d1c0e7a11",
        "playerName": "Éloïse",
        "position": {"x": position[0], "line": position[1]},
        "facing": orientation,
        "health": vie,
        "maxHealth": 100,
        "weaponSet": armes,
        "inventory": [{"itemId": nom, "quantity": nombre, "equipped": equipe} for nom, nombre, equipe in objets],
        "quests": [
            {"questId": numero, "state": etat, "progress": progres, "timesTurnedIn": rendues}
            for numero, (etat, progres, rendues) in enumerate(quetes, 1)
        ],
        "herbs": [{"herbId": nom, "remainingSeconds": reste} for nom, reste in herbes],
        "timeOfDay": heure,
        "playTimeSeconds": duree,
    }


LIBRE = ("available", 0, 0)

DEBUT = partie(
    (170.5, 52.5), "left", 100, 1,
    [("piece-astrale", 150, False), ("potion", 1, False), ("boeuf", 3, False)],
    [LIBRE] * 8, [], 0.375, 42.5)

MILIEU = partie(
    (115.5, 127.5), "up", 62, 2,
    [("piece-astrale", 412, False), ("peau-gobelin", 6, False), ("peau-lapin", 4, False), ("herbe-soin", 5, False),
     ("potion", 2, False), ("lance-ferite", 1, True), ("epee-acier", 1, True), ("bouclier-fer", 1, True),
     ("armure-fer", 1, True)],
    [("accepted", 6, 0), ("ready", 5, 1), ("accepted", 3, 0), LIBRE, LIBRE, LIBRE, LIBRE, LIBRE],
    [("herbe-foret-4", 84.5)], 0.625, 9150.25)

FIN = partie(
    (50.5, 110.5), "down", 87, 3,
    [("piece-astrale", 12840, False), ("peau-ogre", 14, False), ("peau-orc", 3, False), ("peau-lucas", 1, False),
     ("herbe-soin", 2, False), ("potion", 12, False), ("poulet", 4, False), ("hache", 1, False), ("pioche", 1, False),
     ("lance-carbone", 1, True), ("epee-carbone", 1, True), ("arc-carbone", 1, True), ("bouclier-carbone", 1, True),
     ("fleche-carbone", 1, True), ("armure-carbone", 1, True)],
    [("completed", 0, 1), ("available", 0, 9), ("available", 0, 6), ("available", 0, 5), ("available", 0, 8),
     ("accepted", 3, 4), ("available", 0, 3), ("completed", 0, 1)],
    [], 0.90625, 47520.75)


def ecrire(donnees):
    """Même texte que le jeu, au bit près : une partie saine rechargée puis sauvegardée sans jouer ne change pas."""
    return json.dumps(donnees, ensure_ascii=False, indent=2).replace("\n", "\r\n").encode("utf-8")


def modifier(donnees, changement):
    copie = copy.deepcopy(donnees)
    changement(copie)
    return ecrire(copie)


def tronquer(contenu):
    return contenu[:len(contenu) // 2]


def lister():
    debut, milieu, fin = ecrire(DEBUT), ecrire(MILIEU), ecrire(FIN)

    def objet_inconnu(donnees):
        donnees["inventory"].insert(1, {"itemId": "epee-mithril", "quantity": 1, "equipped": True})

    def quantite_negative(donnees):
        next(o for o in donnees["inventory"] if o["itemId"] == "potion")["quantity"] = -3

    def version_future(donnees):
        donnees["version"] = VERSION + 1
        donnees["monture"] = {"id": "cheval", "position": None}

    def placer(x, ligne):
        return lambda donnees: donnees.update(position={"x": x, "line": ligne})

    def retirer(section):
        return lambda donnees: donnees.pop(section)

    garde = "rien ne change ; à la sauvegarde, l'ancien fichier devient la copie de secours"
    perdu = "rien ne change ; la sauvegarde d'une nouvelle partie remplace le fichier abîmé, sans copie de secours"
    return [
        Cas("saine-debut", {PRINCIPALE: debut}, "Reprise au Port : 100 PV, 150 pièces, aucune quête en cours.", garde),
        Cas("saine-milieu", {PRINCIPALE: milieu},
            "Reprise en Forêt : 62 PV, 412 pièces, épée en acier ; quêtes 1 (6/10) et 3 (3/5) en cours, 2 à rendre.", garde),
        Cas("saine-fin", {PRINCIPALE: fin},
            "Reprise en Forêt, de nuit : 87 PV, 12840 pièces, équipement en carbone ; quêtes 1 et 8 terminées, 6 (3/5) en cours.", garde),
        Cas("vide", {PRINCIPALE: b""}, ABIMEE, perdu, {}),
        Cas("tronquee", {PRINCIPALE: tronquer(milieu)}, ABIMEE, perdu, {}),
        Cas("version-future", {PRINCIPALE: modifier(FIN, version_future)}, RECENTE,
            f"rien ne change ; à la sauvegarde d'une nouvelle partie, l'ancien fichier est gardé sous {VERSION_FUTURE}",
            {VERSION_FUTURE: PRINCIPALE}),
        Cas("objet-inconnu", {PRINCIPALE: modifier(MILIEU, objet_inconnu)},
            "Comme saine-milieu ; l'objet inconnu n'apparaît pas, l'épée en acier reste équipée.", garde),
        Cas("quantite-negative", {PRINCIPALE: modifier(MILIEU, quantite_negative)},
            "Comme saine-milieu, sans aucune potion.", garde),
        # Milieu du plus grand obstacle à l'intérieur de la carte (n° 287 de rpg-map.tmx).
        Cas("position-mur", {PRINCIPALE: modifier(MILIEU, placer(131.5, 25.0))},
            "Comme saine-milieu, mais replacé dans les Champs, au nord de l'obstacle (x 129,67 ; ligne 41,21).", garde),
        Cas("position-hors-carte", {PRINCIPALE: modifier(MILIEU, placer(250.0, -40.0))},
            "Comme saine-milieu, mais replacé près du Port (x 178,67 ; ligne 48,21).", garde),
        Cas("principale-abimee", {PRINCIPALE: tronquer(fin), SECOURS: milieu}, f"{COPIE} : reprise comme saine-milieu.",
            "rien ne change ; à la sauvegarde, la principale est remplacée et la copie de secours reste intacte",
            {SECOURS: SECOURS}),
        # Des zéros : ce que laisse souvent une coupure de courant.
        Cas("deux-abimees", {PRINCIPALE: tronquer(fin), SECOURS: bytes(len(milieu))}, ABIMEE,
            "rien ne change ; la sauvegarde d'une nouvelle partie remplace la principale, la copie abîmée reste",
            {SECOURS: SECOURS}),
        # Sections que le jeu écrit toujours : leur absence vient d'un fichier abîmé ou modifié.
        Cas("sections-absentes", {PRINCIPALE: ecrire({"version": VERSION}), SECOURS: milieu},
            f"{COPIE} : reprise comme saine-milieu.",
            "rien ne change ; à la sauvegarde, la principale est remplacée et la copie de secours reste intacte",
            {SECOURS: SECOURS}),
        Cas("quetes-absentes-sans-copie", {PRINCIPALE: modifier(FIN, retirer("quests"))},
            "Comme saine-fin, sans message, mais aucune quête en cours ni terminée.", garde),
        Cas("sections-absentes-partout",
            {PRINCIPALE: modifier(FIN, retirer("inventory")), SECOURS: modifier(MILIEU, retirer("quests"))},
            "Comme saine-fin, sans message, mais aucun objet ni aucune pièce ; quête 6 en cours (0/5).", garde),
    ]


def creer(dossier):
    if "locallow" in (element.lower() for element in dossier.parts):
        raise ValueError("refusé : c'est là que se trouvent les sauvegardes du joueur")
    if dossier.exists() and any(dossier.iterdir()):
        raise ValueError(f"refusé : {dossier} n'est pas vide")

    lignes = []
    for cas in lister():
        (dossier / cas.nom).mkdir(parents=True)
        for nom, contenu in cas.fichiers.items():
            (dossier / cas.nom / nom).write_bytes(contenu)
        lignes.append(f"{cas.nom} : {cas.voit} Disque : {cas.disque}.")
    (dossier / "attendus.txt").write_text("\n".join(lignes) + "\n", encoding="utf-8")
    return lignes


def verifier(dossier, nom, etape):
    """Rend les écarts. Les réglages, que le jeu écrit au même endroit, ne sont pas regardés."""
    cas = next(c for c in lister() if c.nom == nom)
    presents = {f.name: f.read_bytes() for f in (dossier / nom).glob("savegame*")}
    if etape == "charge":
        attendus = cas.fichiers
    else:
        attendus = {nouveau: cas.fichiers[origine] for nouveau, origine in cas.gardes.items()}
        principale = presents.pop(PRINCIPALE, b"")
        try:
            version = json.loads(principale.decode("utf-8"))["version"]
        except (ValueError, KeyError, TypeError):
            version = None
        if version != VERSION:
            return [f"{PRINCIPALE} : absent ou illisible après la sauvegarde"]

    ecarts = [f"{fichier} : fichier inattendu" for fichier in sorted(presents.keys() - attendus.keys())]
    for fichier, contenu in attendus.items():
        if fichier not in presents:
            ecarts.append(f"{fichier} : disparu")
        elif presents[fichier] != contenu:
            ecarts.append(f"{fichier} : modifié")
    return ecarts


def main(arguments=None):
    analyseur = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    actions = analyseur.add_subparsers(dest="action", required=True)
    actions.add_parser("creer").add_argument("dossier", type=Path)
    verification = actions.add_parser("verifier")
    verification.add_argument("dossier", type=Path)
    verification.add_argument("cas", choices=[cas.nom for cas in lister()])
    verification.add_argument("etape", choices=["charge", "sauve"])
    options = analyseur.parse_args(arguments)
    dossier = options.dossier.resolve()

    if options.action == "creer":
        try:
            print("\n".join(creer(dossier)))
        except ValueError as erreur:
            print(erreur)
            return 1
        return 0

    ecarts = verifier(dossier, options.cas, options.etape)
    print("\n".join(ecarts) or "conforme")
    return 1 if ecarts else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

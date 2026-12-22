"""Écarts voulus entre les monstres du jeu Java et les nôtres : qui réagit au joueur, quand et de combien il frappe.

    python ecarts_monstres.py              refait ecarts/monstres.txt
    python ecarts_monstres.py --verifier   échoue si les règles ne redonnent plus le fichier livré

Même principe qu'ecarts.py : interrupteurs éteints, les règles doivent redonner l'enregistrement du jeu Java, sinon rien
n'est écrit ; allumés, elles disent ce que notre jeu doit faire. L'errance est tirée au sort et la recherche de chemin a
changé : MonsterTrialTests compare donc des mesures, pas des trajets image par image.

Seuls les essais dont une mesure change y figurent :
  S essai numéros      écarts en cause, aucun n'étant superflu
  R oui|non            le monstre réagit-il au joueur, essais « reperage »
  J image dégâts       coups portés, essais « contact »
"""
import argparse
import math
import sys
from pathlib import Path

from ecarts_joueur import Carte, f

ICI = Path(__file__).resolve().parent
ENREGISTREMENT = ICI / "enregistrements/monstres.txt"
SORTIE = ICI / "ecarts/monstres.txt"

ECARTS = {
    "BUG-04": "distances mesurées entre les corps",
    "BUG-05": "recharge décomptée une fois par image",
    "BUG-14": "le lapin cornu fuit vers une tuile libre",
    "CHOIX-36": "dégâts de Lucas",
    "CHOIX-38": "actif un peu hors du cadre",
}
TOUS = frozenset(ECARTS)

IMAGE = f(1) / f(60)
TUILE = 48
REPERAGE = 300
FUITE = 6 * TUILE
CADRE = 427, 240  # du joueur, au centre de l'image, à ses bords
# dégâts, recharge, durée du coup ; les lapins n'attaquent pas
ATTAQUES = {"goblin": (10, 2, 0.5), "ogre": (15, 2, 0.5), "orc": (20, 2, 0.5), "lucas": (95, 1, 0.5)}
DEGATS_LUCAS = 45


class Essai:
    def __init__(self, nom, x, y, images):
        self.nom, self.joueur, self.images = nom, (float(x), float(y)), int(images)
        self.espece, self.monstre, self.positions, self.coups = None, None, [], []

    def reagit(self):
        """En Java, l'errance ne commence qu'après deux secondes : bouger ou frapper avant, c'est réagir."""
        return bool(self.coups) or any(math.dist(p, self.monstre) > 0.01 for p in self.positions)


def lire_essais():
    essais = []
    for ligne in ENREGISTREMENT.read_text(encoding="utf-8").splitlines():
        genre, *champs = ligne.split()
        if genre == "S":
            essais.append(Essai(*champs[:3], champs[4]))
        elif genre == "N":
            essais[-1].espece, essais[-1].monstre = champs[0], tuple(map(float, champs[1:3]))
        elif genre == "M":
            x, y, dx, dy = map(float, champs[1:5])
            essais[-1].positions += [(x, y), (x + dx, y + dy)] if int(champs[0]) + 1 < essais[-1].images else [(x, y)]
        elif genre == "J":
            essais[-1].coups.append((int(champs[0]), int(champs[1])))
    return essais


def reagit(carte, essai, ecarts):
    (mx, my), (jx, jy) = essai.monstre, essai.joueur
    if essai.espece == "rabbit":
        return False
    if "CHOIX-38" not in ecarts and (abs(mx - jx) > CADRE[0] or abs(my - jy) > CADRE[1]):
        return False
    if "BUG-04" in ecarts:
        distance = math.dist((mx + 32, my + (32 if essai.espece == "rabbit-horned" else 48)), (jx, jy - 14))
    else:
        distance = math.dist(essai.monstre, essai.joueur)
    if distance > REPERAGE:
        return False
    return essai.espece != "rabbit-horned" or "BUG-14" in ecarts or fuite_libre(carte, essai)


def fuite_libre(carte, essai):
    """Le Java vise un point à six tuiles, droit devant. Il ne tourne de 45° que si l'arrondi place ce point un peu trop
    loin, jamais pour un obstacle. Il ne cherche
    pas non plus de chemin à plus de six tuiles. Dans ces deux cas, le lapin reste sur place."""
    (mx, my), (jx, jy) = (tuple(map(f, p)) for p in (essai.monstre, essai.joueur))
    dx, dy = f(mx - jx), f(my - jy)
    longueur = f(math.hypot(dx, dy))
    dx, dy = f(f(dx / longueur) * f(FUITE)), f(f(dy / longueur) * f(FUITE))
    demi_droit = f(math.sqrt(0.5))
    for _ in range(8):
        x, y = f(mx + dx), f(my + dy)
        if f(math.hypot(f(mx - x), f(my - y))) <= FUITE:
            gauche, bas = int(x // TUILE) * TUILE, int(y // TUILE) * TUILE
            if math.dist((gauche, bas), (mx // TUILE * TUILE, my // TUILE * TUILE)) > FUITE:
                return False
            proches = carte.autour(gauche, bas, TUILE, TUILE)
            return not any(o.arrete_en_java(f(gauche), f(bas), TUILE, TUILE) for o in proches)
        dx, dy = f(f(dx * demi_droit) - f(dy * demi_droit)), f(f(dx * demi_droit) + f(dy * demi_droit))
    return False


def frapper(essai, ecarts):
    """Monstre collé à un joueur immobile : il frappe dès que sa recharge le permet."""
    if essai.espece not in ATTAQUES:
        return []
    degats, recharge, duree = ATTAQUES[essai.espece]
    if essai.espece == "lucas" and "CHOIX-36" in ecarts:
        degats = DEGATS_LUCAS
    reste, coup, coups = f(0), None, []
    for image in range(essai.images):
        for _ in range(1 if "BUG-05" in ecarts else 2):
            reste = max(f(0), f(reste - IMAGE))
            if reste <= 0 and coup is None:
                reste, coup = f(recharge), f(0)
                coups.append((image, degats))
        if coup is not None:
            coup = f(coup + IMAGE)
            coup = None if coup >= f(duree) else coup
    return coups


def mesurer(carte, essai, ecarts):
    if "reperage" in essai.nom:
        return "R oui" if reagit(carte, essai, ecarts) else "R non"
    return "\n".join(f"J {image} {degats}" for image, degats in frapper(essai, ecarts))


def enregistre(essai):
    if "reperage" in essai.nom:
        return "R oui" if essai.reagit() else "R non"
    return "\n".join(f"J {image} {degats}" for image, degats in essai.coups)


def comparer():
    carte, lignes, vus, faux = Carte(), [], set(), []
    for essai in lire_essais():
        if "reperage" not in essai.nom and "contact" not in essai.nom:
            continue
        java, notre = enregistre(essai), mesurer(carte, essai, TOUS)
        if mesurer(carte, essai, frozenset()) != java:
            faux.append(essai.nom)
        if notre == java:
            continue
        gardes = TOUS
        for e in reversed(list(ECARTS)):
            if mesurer(carte, essai, gardes - {e}) == notre:
                gardes -= {e}
        vus |= gardes
        lignes += [f"S {essai.nom} {' '.join(e for e in ECARTS if e in gardes)}", notre]
    if faux:
        raise ValueError(f"les règles sans écart ne redonnent pas le jeu Java : {', '.join(faux)}")
    return "\n".join(lignes) + "\n", vus


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--verifier", action="store_true", help="compare au fichier livré sans l'écrire")
    o = p.parse_args(argv)
    texte, vus = comparer()
    if TOUS - vus:
        print(f"Écarts jamais vus dans les essais : {', '.join(sorted(TOUS - vus))}")
        return 1
    if not o.verifier:
        SORTIE.write_text(texte, encoding="utf-8", newline="\n")
        return 0
    perime = not SORTIE.exists() or SORTIE.read_text(encoding="utf-8") != texte
    print("PÉRIMÉ" if perime else "IDENTIQUE")
    return int(perime)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

"""Rejoue des entrées fixes dans le jeu Java d'origine et enregistre son comportement.

    python rejouer.py [sujet...]               refait enregistrements/<sujet>.txt ; sujets : joueur, monstres,
                                               menus, quetes, sac, zones
    python rejouer.py --verifier [sujet...]    échoue si le jeu Java ne redonne pas les fichiers livrés

Compile core/ et java/ avec un JDK et des jars DÉJÀ présents (cache Gradle), sans Gradle ni réseau, puis appelle le vrai
Main.render() image par image, à 60 images par seconde, sans fenêtre ni carte graphique (java/Banc.java). Deux sujets
au plus tournent à la fois.

Une ligne par fait, en pixels du jeu d'origine, y vers le haut. Le joueur est repéré par le centre de son sprite, un
monstre par le coin de sa case. « image » compte à partir de 0 ; l'état est celui d'après l'image.
  S nom x y face images                       début d'un essai, joueur en (x, y)
  E image touches                             touches tenues à partir de cette image : H B G D, + pour courir
  A image appuis                              C clic gauche, P clic droit, 1 2 3
  T id x y largeur hauteur pv                 cible immobile
  N espèce x y                                monstre
  P image x y dx dy état face set attaque     joueur ; état : R repos, M marche, C course, A attaque
  M image x y dx dy boîteX boîteY attaque     monstre ; boîte de collision relative à (x, y) ; A s'il attaque
  H image cible dégâts pv                     coup reçu par une cible
  J image dégâts                              coup reçu par le joueur
Une ligne P ou M vaut jusqu'à la suivante, à la vitesse constante (dx, dy) par image.
  D pnj répliques                             longueur d'un dialogue
  Q étape id:statut...                        statuts des quêtes après l'étape
  R id pièces où titre                        récompense affichée
  ACHAT argent reste possédés article         achat tenté avec cet argent
  VENTE gain possédés article                 revente
  RENDU id statut gain possédés objet         quête acceptée, objets demandés en poche, après avoir parlé à tous les PNJ
                                              et tout essayé au tableau et au journal
  BUTIN espèce mort retiré objets             monstre tué à l'épée ; objets gagnés
  PARTIE moment x y pv pvMax état face set attaque pièces monstres statuts... nom
                                              avant et après sauvegarde, modification, chargement, mort
Les sujets quetes, sac et zones jouent les suites de gestes/<sujet>.txt, une touche par geste :
  S nom | sac de départ                       début d'une suite ; objet=quantité, * s'il est équipé
  G geste | écrans | quêtes | sac | pv x y face set | nom
                                              état après le geste. BLOQUE : le jeu ne répondrait plus
  Écrans ouverts, joints par + : dialogue PNJ réplique ; tableau et journal avec leurs quêtes (* choisie, detail) ;
  inventaire, achat et vente avec catégorie, colonne (c catégories, o objets), rang, défilement et [objets] ; diapo ;
  pause choix ;
  menu choix, « nom » s'il est demandé, message.
"""
import argparse
import os
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

ICI = Path(__file__).resolve().parent
RACINE = ICI.parents[2]
ENREGISTREMENTS = ICI / "enregistrements"
SUJETS = ("joueur", "monstres", "menus", "quetes", "sac", "zones")
GESTES = ICI / "gestes"
CACHE = Path.home() / ".gradle/caches/modules-2/files-2.1"
# groupe : début du nom des jars utiles
JARS = {"com.badlogicgames.gdx/gdx": "gdx-1.13.0", "com.badlogicgames.gdx/gdx-platform": "gdx-platform-1.13.0",
        "com.badlogicgames.gdx/gdx-jnigen-loader": "gdx-jnigen-loader-2.5.2",
        "com.badlogicgames.gdx/gdx-ai": "gdx-ai-1.8.2",
        "com.badlogicgames.gdx/gdx-tools": "gdx-tools-1.13.0",  # uiskin.json, pour le menu principal
        "com.badlogicgames.gdx/gdx-freetype": "gdx-freetype-1.13.0",
        "com.badlogicgames.gdx/gdx-freetype-platform": "gdx-freetype-platform-1.13.0",
        "com.fasterxml.jackson.core": "jackson", "com.google.code.gson": "gson-2.8.9"}
DONNEES = ("BDD/inventory.json", "dialogues.json", "quests.json")


def trouver_jdk():
    candidats = [os.environ.get("JAVA_HOME"), *sorted((Path.home() / ".jdks").glob("*"), reverse=True)]
    for c in filter(None, candidats):
        if any((Path(c) / "bin" / n).exists() for n in ("javac.exe", "javac")):
            return Path(c) / "bin"
    javac = shutil.which("javac")
    return Path(javac).parent if javac else None


def trouver_jars():
    return [j for groupe, debut in JARS.items() for j in (CACHE / groupe).rglob("*.jar")
            if j.name.startswith(debut) and "sources" not in j.name]


def rejouer(sujets, destination):
    jdk, jars = trouver_jdk(), trouver_jars()
    if not jdk or not jars:
        raise OSError("JDK ou jars libGDX absents de la machine")
    chemin = os.pathsep.join(map(str, jars))
    with tempfile.TemporaryDirectory(prefix="rejeu-") as dossier:
        dossier = Path(dossier)
        sources = dossier / "sources.txt"
        fichiers = [*(RACINE / "core/src/main/java").rglob("*.java"), *(ICI / "java").glob("*.java")]
        sources.write_text("\n".join(f'"{f.as_posix()}"' for f in fichiers), encoding="utf-8")
        subprocess.run([jdk / "javac", "-J-Xmx300m", "-nowarn", "-encoding", "UTF-8", "-cp", chemin, "-d",
                        dossier / "classes", f"@{sources}"], check=True)

        def lancer(sujet):
            travail = dossier / sujet
            for nom in DONNEES:  # le jeu les réécrit : il ne travaille que sur cette copie
                (travail / nom).parent.mkdir(parents=True, exist_ok=True)
                shutil.copy(RACINE / "assets" / nom, travail / nom)
            if (GESTES / f"{sujet}.txt").exists():
                shutil.copy(GESTES / f"{sujet}.txt", travail / "gestes.txt")
            subprocess.run([jdk / "java", "-Xmx256m", "-XX:+UseSerialGC", "-Dfile.encoding=UTF-8", "-cp",
                            f"{dossier / 'classes'}{os.pathsep}{chemin}", "Rejeu", RACINE / "assets", sujet,
                            destination / f"{sujet}.txt"], check=True, cwd=travail, timeout=900)

        with ThreadPoolExecutor(2) as deux:
            list(deux.map(lancer, sujets))


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("sujets", nargs="*", metavar="sujet", help="défaut : tous")
    p.add_argument("--verifier", action="store_true", help="compare aux fichiers livrés sans les écrire")
    o = p.parse_args(argv)
    sujets = o.sujets or SUJETS
    if set(sujets) - set(SUJETS):
        p.error(f"sujets possibles : {', '.join(SUJETS)}")
    with tempfile.TemporaryDirectory(prefix="verif-") as dossier:
        rejouer(sujets, Path(dossier))  # un passage interrompu ne remplace aucun enregistrement
        if not o.verifier:
            ENREGISTREMENTS.mkdir(exist_ok=True)
            for s in sujets:
                shutil.copy(Path(dossier) / f"{s}.txt", ENREGISTREMENTS / f"{s}.txt")
            return 0
        ecarts = [s for s in sujets
                  if (Path(dossier) / f"{s}.txt").read_bytes() != (ENREGISTREMENTS / f"{s}.txt").read_bytes()]
    print(f"ÉCART avec les fichiers livrés : {', '.join(ecarts)}" if ecarts else "IDENTIQUE")
    return int(bool(ecarts))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

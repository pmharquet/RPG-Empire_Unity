"""Confronte la référence au vrai rendu du jeu Java.

Compile core/ et java/RenduJava.java avec un JDK et des jars DÉJÀ présents (cache Gradle),
sans Gradle ni réseau, puis rend la carte hors écran et la compare à carte.py. Seuls sont écartés les
pixels de barre de vie que le GPU tranche au hasard (personnages.echantillonner).

  python rendu_java.py                    carte entière, avec et sans personnages
  python rendu_java.py --rect 164 48 24 26

Code de sortie : 0 si aucun écart ne dépasse la tolérance, 1 sinon, 2 si Java ou un jar manque.
"""
import argparse
import os
import shutil
import subprocess
import sys
from pathlib import Path

import numpy as np
from PIL import Image

from carte import RACINE, SORTIE, Carte
from personnages import PNJ

CACHE = Path.home() / ".gradle/caches/modules-2/files-2.1"
JARS = {"com.badlogicgames.gdx": "1.13.0", "com.badlogicgames.jlayer": "", "org.lwjgl": "3.3.4",
        "com.fasterxml.jackson.core": "2.13.5", "com.google.code.gson": "2.8.9"}
AUTRES = ("gdx-ai-1.8.2.jar", "gdx-jnigen-loader-2.5.2.jar")
ICI = Path(__file__).resolve().parent


def trouver_jdk():
    candidats = [os.environ.get("JAVA_HOME"), *sorted((Path.home() / ".jdks").glob("*"), reverse=True)]
    for c in filter(None, candidats):
        if any((Path(c) / "bin" / n).exists() for n in ("javac.exe", "javac")):
            return Path(c) / "bin"
    javac = shutil.which("javac")
    return Path(javac).parent if javac else None


def trouver_jars():
    jars = []
    for groupe, version in JARS.items():
        jars += [j for j in (CACHE / groupe).glob("*/*/*/*.jar")
                 if (version in j.name or j.name in AUTRES) and "sources" not in j.name
                 # Ancien moteur LWJGL 2 : ses classes doublent celles du moteur LWJGL 3.
                 and not j.name.startswith("gdx-backend-lwjgl-")]
    return jars


def lancer(commande, **options):
    """Lance un programme sans ouvrir de console. Sa sortie s'y perdrait : elle est relue, puis affichée."""
    fini = subprocess.run(commande, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                          creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0), **options)
    print(fini.stdout.decode("utf-8", "replace"), end="", flush=True)
    fini.check_returncode()


def compiler(dossier, *lanceurs):
    """Compile le jeu et les lanceurs. Renvoie (exécutable java, dossier des classes)."""
    jdk, jars = trouver_jdk(), trouver_jars()
    if not jdk or not any(j.name == "gdx-backend-lwjgl3-1.13.0.jar" for j in jars):
        raise FileNotFoundError("JDK ou jars libGDX absents de la machine")
    classes = dossier / "classes"
    classes.mkdir(parents=True, exist_ok=True)
    sources = dossier / "sources.txt"
    fichiers = [*(RACINE / "core/src/main/java").rglob("*.java"), *lanceurs]
    sources.write_text("\n".join(f'"{f.as_posix()}"' for f in fichiers), encoding="utf-8")
    lancer([jdk / "javac", "-J-Xmx384m", "-nowarn", "-encoding", "UTF-8", "-cp", os.pathsep.join(map(str, jars)),
            "-d", classes, f"@{sources}"])
    return jdk / "java", classes


def rendre(rects, dossier):
    java, classes = compiler(dossier, ICI / "java/RenduJava.java")
    lancer([java, "-Xmx512m", "-cp", os.pathsep.join(map(str, [classes, *trouver_jars()])), "RenduJava", dossier,
            *(f"PNJ/{image}.png,{nom},{x},{y}" for nom, (x, y, image) in PNJ.items()),
            *(",".join(map(str, r)) for r in rects)], cwd=RACINE / "assets", timeout=600)


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--rect", nargs=4, type=int, metavar=("X", "L", "W", "H"), help="défaut : toute la carte")
    p.add_argument("--tolerance", type=int, default=2, help="écart admis par canal, arrondis du GPU (défaut : 2)")
    o = p.parse_args(argv)
    rects = [tuple(o.rect)] if o.rect else [(x, y, 40, 40) for y in range(0, 200, 40) for x in range(0, 200, 40)]
    dossier = SORTIE / "java"
    try:
        rendre(rects, dossier)
    except (subprocess.SubprocessError, OSError) as e:
        print(f"rendu Java impossible : {e}", file=sys.stderr)
        return 2
    carte, code = Carte(), 0
    for mode in ("carte", "personnages"):
        pixels = differents = faux = maximum = indecis = 0
        for r in rects:
            with Image.open(dossier / f"{mode}_{'_'.join(map(str, r))}.png") as im:
                java = np.asarray(im.convert("RGB"))
            comp = carte.composer(r, personnages=mode == "personnages")
            delta = np.abs(java.astype(np.int16) - comp.image).max(axis=2)
            delta[comp.indecis] = 0
            indecis += int(comp.indecis.sum())
            pixels += delta.size
            differents += int((delta > 0).sum())
            maximum = max(maximum, int(delta.max()))
            mauvais = delta > o.tolerance
            faux += int(mauvais.sum())
            if mauvais.any():
                ys, xs = np.nonzero(mauvais)
                print(f"  {mode} {r} : {mauvais.sum()} px, premier en colonne {r[0] + xs[0] / 48:.2f}, "
                      f"ligne {r[1] + r[3] - ys[0] / 48:.2f}")
        print(f"{mode} : {pixels} px, {differents} différents ({differents / pixels:.4%}), écart maximal {maximum}, "
              f"{faux} au-delà de {o.tolerance}, {indecis} indécis écartés")
        code |= faux > 0
    print("ÉCART" if code else "CONFORME AU RENDU JAVA")
    return int(code)


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

"""Rend les écrans d'interface du vrai jeu Java, un par état de interface/etats.json.

Compile core/ et java/ avec le JDK et les jars déjà présents (voir rendu_java.py), puis lance
Main.create() et Main.render() hors écran, dans un dossier jetable : le jeu écrit quêtes,
inventaire et sauvegarde dans son dossier courant, assets/ n'est que lu. Les 152 images de
l'intro y sont remplacées par des images d'un pixel, et l'intro n'est jamais rendue.

  python ecrans_java.py                   tous les états
  python ecrans_java.py MEN-01 DIA-04     quelques états
  python ecrans_java.py --figer           tous les états, qui deviennent la référence versionnée

Écrit dans sortie/interface/ : <nom>.png (1280x720), <nom>.json (éléments : boîte, texte, couleur,
police, taille ; pixels 1280x720, origine en haut à gauche) et planche.png. Le menu et la pause,
écrits en pixels pour du 1920x1080 plein écran, sont rendus à cette taille puis réduits.

La référence versionnée est interface/java/ : les .json, et l'empreinte des pixels de chaque image
dans empreintes.json (les images pèsent 14 Mo et se refont avec ce script). Chaque rendu lui est comparé.

Descriptions changées par décision : la place qu'elles prennent est celle que leur donne le vrai jeu. Les
états qui en montrent une (quête ou objet) sont donc rendus une seconde fois, par le même jeu, avec les
quêtes corrigées (entrées "fragment" validées de ecarts_voulus.json) et les descriptions d'objets du
portage (Data/items.json) dans ses propres fichiers : c'est interface/java/corrige/.

"invisible": true marque un cadre ou un trait que rien ne distingue du fond, comme le rectangle noir
de la pause. Boîte d'un texte : largeur du tracé, hauteur du haut des capitales à la ligne de base.
Codes de sortie : 0 rendu identique à la référence, 1 rendu différent, 2 Java, un jar ou un état manque.
"""
import argparse
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
from fnmatch import fnmatchcase
from pathlib import Path

from PIL import Image, ImageDraw

from carte import RACINE, SORTIE
from rendu_java import ICI, compiler, lancer, trouver_jars

ETATS = ICI / "interface/etats.json"
DOSSIER = SORTIE / "interface"
REFERENCE = ICI / "interface/java"
VOULUS = ICI / "interface/ecarts_voulus.json"
OBJETS = RACINE / "unity/Assets/RpgEmpire/Data/items.json"
EMPREINTES = REFERENCE / "empreintes.json"
TAILLE = (1280, 720)


def charger_etats(noms=()):
    etats = json.loads(ETATS.read_text(encoding="utf-8"))["etats"]
    inconnus = set(noms) - {e["nom"] for e in etats}
    if inconnus:
        raise ValueError(f"états inconnus : {', '.join(sorted(inconnus))}")
    return [e for e in etats if not noms or e["nom"] in noms]


def fragments_voulus(quetes, chemin=VOULUS):
    """Corrections validées des textes de quêtes, celles des états `quetes` : [(texte du Java, texte voulu)].

    Les autres, comme le prix « 10 » d'un objet, changeraient aussi les nombres de quests.json.
    """
    return [(v["fragment"], v["attendu"]) for v in json.loads(chemin.read_text(encoding="utf-8"))["ecarts"]
            if v["valide"] and "fragment" in v and any(fnmatchcase(nom, v["etats"]) for nom in quetes)]


def montre_une_description(etat):
    return bool(etat.get("detail") or etat.get("liste"))


def descriptions_du_portage(chemin):
    """Nom d'un objet, sans casse ni ligature -> sa description dans Unity."""
    return {simplifier(o["name"]): o["description"] for o in json.loads(chemin.read_text(encoding="utf-8"))["items"]}


def simplifier(nom):
    return nom.lower().replace("œ", "oe")


def decrire(objets, descriptions):
    """Remplace les descriptions provisoires d'un fichier d'objets au format souple de libGDX."""
    morceaux = re.split(r"(?m)^(\tname: .*)$", objets)
    for i in range(1, len(morceaux), 2):
        nom = morceaux[i].split(": ", 1)[1].strip('"')
        texte = json.dumps(descriptions[simplifier(nom)], ensure_ascii=False)
        morceaux[i + 1] = re.sub(r"(?m)^\tdescription: .*$", lambda _: f"\tdescription: {texte}", morceaux[i + 1], count=1)
    return "".join(morceaux)


def preparer(jetable, noms, objets=OBJETS):
    """Fichiers que le jeu lit dans son dossier courant ou y écrit, et données de départ de chaque passe."""
    assets = RACINE / "assets"
    for passe in ("origine", "corrige"):
        shutil.copytree(assets / "BDD", jetable / passe / "BDD")
        shutil.copy(assets / "quests.json", jetable / passe)
        shutil.copy(ETATS, jetable / passe / "etats.json")
    quetes = (assets / "quests.json").read_text(encoding="utf-8")
    for fragment, attendu in fragments_voulus([e["nom"] for e in charger_etats(noms) if e.get("detail")]):
        quetes = quetes.replace(fragment, attendu)
    (jetable / "corrige/quests.json").write_text(quetes, encoding="utf-8", newline="\n")
    descriptions = descriptions_du_portage(objets)
    for nom in ("inventory.json", "shop.json"):
        fichier = jetable / "corrige/BDD" / nom
        fichier.write_text(decrire(fichier.read_text(encoding="utf-8"), descriptions), encoding="utf-8", newline="\n")
    etats = json.loads(ETATS.read_text(encoding="utf-8"))
    for objet in (o for inventaire in etats["inventaires"].values() for o in inventaire):
        objet["description"] = descriptions[simplifier(objet["name"])]
    (jetable / "corrige/etats.json").write_text(json.dumps(etats, ensure_ascii=False), encoding="utf-8")
    shutil.copytree(assets / "BDD", jetable / "BDD")
    for nom in ("quests.json", "dialogues.json"):
        shutil.copy(assets / nom, jetable / nom)
    intro = jetable / "Anim/RPG_Empire_launching_animation"
    intro.mkdir(parents=True)
    for i in range(1, 153):
        Image.new("RGB", (1, 1)).save(intro / f"frame_{i:04d}.png")


def rendre(noms, objets=OBJETS):
    """Renvoie les états rendus, « corrige/<nom> » compris."""
    java, classes = compiler(SORTIE / "java", ICI / "java/EcransJava.java", ICI / "java/Releve.java")
    # assets/ dans le chemin des classes : libGDX y cherche ce qui manque dans le dossier courant.
    chemin = os.pathsep.join(map(str, [classes, RACINE / "assets", *trouver_jars()]))
    details = [e["nom"] for e in charger_etats(noms) if montre_une_description(e)]
    rendus = []
    with tempfile.TemporaryDirectory(prefix="ecrans_java_") as jetable:
        jetable = Path(jetable)
        preparer(jetable, details, objets)
        for passe, demandes in (("origine", noms), ("corrige", details)):
            if not demandes:
                continue
            brut = jetable / "rendu" / passe
            brut.mkdir(parents=True)
            lancer([java, "-Xmx512m", "-Dfile.encoding=UTF-8", "-cp", chemin, "EcransJava",
                    jetable / passe / "etats.json", jetable / passe,
                    brut, *demandes], cwd=jetable, timeout=600)
            dossier = "corrige/" if passe == "corrige" else ""
            (DOSSIER / dossier).mkdir(parents=True, exist_ok=True)
            for nom in demandes:
                if (brut / f"{nom}.json").exists():
                    ranger(brut, nom, DOSSIER / dossier)
                    rendus.append(dossier + nom)
    return rendus


def ranger(brut, nom, dossier):
    with Image.open(brut / f"{nom}.png") as im:
        # L'alpha du tampon n'est pas affiché par le jeu.
        im = im.convert("RGB")
        im = im if im.size == TAILLE else im.resize(TAILLE, Image.LANCZOS)
        im.save(dossier / f"{nom}.png")
    releve = json.loads((brut / f"{nom}.json").read_text(encoding="utf-8"))
    marquer_invisibles(releve["elements"], im)
    lignes = ",\n".join(f"  {json.dumps(e, ensure_ascii=False)}" for e in releve["elements"])
    (dossier / f"{nom}.json").write_text(f'{{\n "nom": "{nom}",\n "elements": [\n{lignes}\n ]\n}}\n', encoding="utf-8", newline="\n")


def marquer_invisibles(elements, image):
    """Un cadre ou un trait est invisible si l'image est unie sur sa boîte et 2 px autour."""
    for e in elements:
        if e["type"] in ("cadre", "trait"):
            zone = image.crop((max(0, int(e["x"]) - 2), max(0, int(e["y"]) - 2),
                               min(TAILLE[0], int(e["x"] + e["largeur"]) + 3), min(TAILLE[1], int(e["y"] + e["hauteur"]) + 3)))
            if all(bas == haut for bas, haut in zone.getextrema()):
                e["invisible"] = True


def empreinte(chemin):
    with Image.open(chemin) as im:
        return hashlib.sha256(im.convert("RGB").tobytes()).hexdigest()


def figer(noms):
    (REFERENCE / "corrige").mkdir(parents=True, exist_ok=True)
    empreintes = {nom: empreinte(DOSSIER / f"{nom}.png") for nom in noms}
    for ancien in REFERENCE.rglob("*.json"):
        if ancien.relative_to(REFERENCE).with_suffix("").as_posix() not in empreintes and ancien != EMPREINTES:
            ancien.unlink()
    for nom in noms:
        shutil.copy(DOSSIER / f"{nom}.json", REFERENCE / f"{nom}.json")
    EMPREINTES.write_text(json.dumps(empreintes, indent=1) + "\n", encoding="utf-8", newline="\n")


def differents(noms):
    """États dont l'image ou les éléments ne sont plus ceux de la référence versionnée."""
    empreintes = json.loads(EMPREINTES.read_text(encoding="utf-8")) if EMPREINTES.exists() else {}
    lire = lambda dossier, nom: json.loads((dossier / f"{nom}.json").read_text(encoding="utf-8"))
    return [nom for nom in noms if empreintes.get(nom) != empreinte(DOSSIER / f"{nom}.png")
            or lire(REFERENCE, nom) != lire(DOSSIER, nom)]


def planche(noms, colonnes=3, largeur=640):
    hauteur, bande = largeur * 9 // 16, 22
    lignes = -(-len(noms) // colonnes)
    image = Image.new("RGB", (colonnes * (largeur + 6), lignes * (hauteur + bande)), (60, 60, 70))
    d = ImageDraw.Draw(image)
    for i, nom in enumerate(noms):
        x, y = i % colonnes * (largeur + 6), i // colonnes * (hauteur + bande)
        d.text((x + 4, y + 5), nom, fill="white")
        with Image.open(DOSSIER / f"{nom}.png") as im:
            image.paste(im.resize((largeur, hauteur), Image.LANCZOS), (x, y + bande))
    return image


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("noms", nargs="*", help="états à rendre (défaut : tous)")
    p.add_argument("--figer", action="store_true", help="remplace la référence versionnée ; tous les états")
    p.add_argument("--objets", type=Path, default=OBJETS, help="items.json du portage, s'il n'est pas encore dans cette branche")
    o = p.parse_args(argv)
    if o.figer and o.noms:
        p.error("--figer rend tous les états")
    try:
        noms = [e["nom"] for e in charger_etats(o.noms)]
        rendus = rendre(noms, o.objets)
    except subprocess.CalledProcessError as e:
        print(f"rendu Java impossible : {Path(e.cmd[0]).name} a rendu le code {e.returncode}", file=sys.stderr)
        return 2
    except (subprocess.SubprocessError, OSError, ValueError) as e:
        print(f"rendu Java impossible : {e}", file=sys.stderr)
        return 2
    if rendus:
        planche(rendus).save(DOSSIER / "planche.png")
    noms += [f"corrige/{e['nom']}" for e in charger_etats(noms) if montre_une_description(e)]
    manquants = [nom for nom in noms if nom not in rendus]
    print(f"{len(rendus)}/{len(noms)} états rendus dans {DOSSIER}")
    if manquants:
        print(f"états en échec : {', '.join(manquants)}", file=sys.stderr)
        return 2
    if o.figer:
        figer(noms)
        print(f"référence écrite dans {REFERENCE}")
        return 0
    changes = differents(noms)
    print(f"différents de la référence : {', '.join(changes)}" if changes else "identiques à la référence")
    return 1 if changes else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

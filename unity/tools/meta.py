"""Crée et contrôle les fichiers .meta du projet Unity, sans ouvrir l'éditeur.

    python unity/tools/meta.py                crée les .meta manquants
    python unity/tools/meta.py --verifier     contrôle sans rien écrire, code de sortie 1 en cas de défaut

Le GUID créé est le MD5 du chemin « Assets/… » : toutes les branches donnent donc le même au même fichier.
Un .meta existant n'est jamais modifié. Pour déplacer un fichier, déplacer aussi son .meta.
"""
import argparse
import hashlib
import json
import os
import re
import sys
import unicodedata
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

PROJET = Path(__file__).resolve().parents[1]
PAQUETS_INTEGRES = "Resources/PackageManager/BuiltInPackages"

EXTENSIONS_REFERENTES = {".unity", ".prefab", ".mat", ".asset", ".asmdef"}
GUID_META = re.compile(rb"^guid: *([0-9a-fA-F]{32})\s*$", re.MULTILINE)
REFERENCE = re.compile(rb"\bguid: *([0-9a-f]{32})\b", re.IGNORECASE)

# Référence vide, et ressources intégrées à l'éditeur (0000000000000000e000000000000000...).
GUID_RESERVE = re.compile(r"0{16}[0-9a-f]0{15}")


def est_ignore(nom):
    """Noms qu'Unity n'importe pas."""
    minuscule = nom.lower()
    return nom.startswith(".") or nom.endswith("~") or minuscule == "cvs" or minuscule.endswith(".tmp")


def lister(projet):
    """Rend les éléments à importer {chemin « Assets/… » : est un dossier} et les chemins des .meta."""
    elements, metas = {}, set()

    def parcourir(dossier, chemin):
        contient_un_fichier = False
        for entree in sorted(os.scandir(dossier), key=lambda e: e.name):
            if est_ignore(entree.name):
                continue
            enfant = f"{chemin}/{entree.name}"
            if entree.is_dir():
                if parcourir(entree.path, enfant):
                    elements[enfant] = True
                    contient_un_fichier = True
            elif entree.name.endswith(".meta"):
                metas.add(enfant)
            else:
                elements[enfant] = False
                contient_un_fichier = True
        # Git ne suit pas un dossier vide : son .meta serait orphelin chez les autres.
        return contient_un_fichier

    parcourir(projet / "Assets", "Assets")
    return elements, metas


def calculer_guid(chemin):
    return hashlib.md5(unicodedata.normalize("NFC", chemin).encode("utf-8")).hexdigest()


def lire_guid(fichier):
    trouve = GUID_META.search(Path(fichier).read_bytes())
    return trouve[1].decode().lower() if trouve else None


def lire_guids(projet, metas):
    """Rend {GUID : [chemins]} et la liste des .meta sans GUID lisible."""
    guids, illisibles = {}, []
    for meta in sorted(metas):
        guid = lire_guid(projet / meta)
        if guid:
            guids.setdefault(guid, []).append(meta[:-len(".meta")])
        else:
            illisibles.append(meta)
    return guids, illisibles


def creer(projet):
    """Écrit les .meta manquants. Rend les chemins créés et les conflits, laissés sans .meta."""
    elements, metas = lister(projet)
    guids, _ = lire_guids(projet, metas)
    crees, conflits = [], []
    for chemin, est_dossier in sorted(elements.items()):
        if chemin + ".meta" in metas:
            continue
        guid = calculer_guid(chemin)
        if guid in guids:
            conflits.append(f"{chemin} : GUID {guid} déjà pris par {guids[guid][0]}, sans doute déplacé avec son .meta")
            continue
        contenu = f"fileFormatVersion: 2\nguid: {guid}\n" + ("folderAsset: yes\n" if est_dossier else "")
        # Mode « x » : échoue plutôt que d'écraser un .meta apparu entre-temps.
        with open(projet / (chemin + ".meta"), "x", encoding="utf-8", newline="\n") as fichier:
            fichier.write(contenu)
        guids[guid] = [chemin]
        crees.append(chemin + ".meta")
    return crees, conflits


def trouver_donnees_editeur(projet, editeur=None):
    """Dossier Data de Unity.exe s'il est donné, sinon de la version du projet installée par Unity Hub. Peut manquer."""
    if editeur:
        return Path(editeur).parent / "Data"
    version = projet / "ProjectSettings/ProjectVersion.txt"
    trouve = version.exists() and re.search(r"m_EditorVersion: *(\S+)", version.read_text(encoding="utf-8"))
    programmes = os.environ.get("ProgramFiles")
    return Path(programmes, "Unity/Hub/Editor", trouve[1], "Editor/Data") if trouve and programmes else None


def trouver_paquets(projet, dossiers, editeur=None):
    """Rend {nom : dossier} pour les paquets du verrou, et les noms introuvables sur cette machine."""
    verrou = projet / "Packages/packages-lock.json"
    if not verrou.exists():
        return {}, ["(packages-lock.json absent)"]

    recherches = [projet / "Packages", projet / "Library/PackageCache", *map(Path, dossiers)]
    donnees = trouver_donnees_editeur(projet, editeur)
    if donnees:
        recherches.append(donnees / PAQUETS_INTEGRES)

    trouves, absents = {}, []
    for nom in json.loads(verrou.read_text(encoding="utf-8"))["dependencies"]:
        candidats = (c for r in recherches if r.is_dir() for c in [r / nom, *sorted(r.glob(nom + "@*"))])
        dossier = next((c for c in candidats if c.is_dir()), None)
        if dossier:
            trouves[nom] = dossier
        else:
            absents.append(nom)
    return trouves, absents


def lire_guids_paquets(paquets):
    """Rend {GUID : nom du paquet}. Plusieurs milliers de petits fichiers : lus en parallèle."""
    metas = [
        (nom, Path(racine, fichier))
        for nom, dossier in paquets.items()
        for racine, _, fichiers in os.walk(dossier)
        for fichier in fichiers if fichier.endswith(".meta")]
    with ThreadPoolExecutor(16) as fils:
        guids = fils.map(lambda element: lire_guid(element[1]), metas)
        return {guid: nom for guid, (nom, _) in zip(guids, metas) if guid}


def lister_references(projet, elements):
    """Rend {GUID : [fichiers qui le citent]}, réglages du projet compris."""
    chemins = [c for c, est_dossier in elements.items() if not est_dossier]
    reglages = projet / "ProjectSettings"
    if reglages.is_dir():
        chemins += [f"ProjectSettings/{f.name}" for f in reglages.iterdir() if f.is_file()]

    references = {}
    for chemin in sorted(chemins):
        if Path(chemin).suffix.lower() in EXTENSIONS_REFERENTES:
            for guid in {g.decode().lower() for g in REFERENCE.findall((projet / chemin).read_bytes())}:
                if not GUID_RESERVE.fullmatch(guid):
                    references.setdefault(guid, []).append(chemin)
    return references


def verifier(projet, dossiers_paquets=(), editeur=None):
    """Rend {titre : [défauts]} et les paquets introuvables. N'écrit rien."""
    elements, metas = lister(projet)
    guids, illisibles = lire_guids(projet, metas)
    paquets, absents = trouver_paquets(projet, dossiers_paquets, editeur)
    guids_paquets = lire_guids_paquets(paquets)

    doublons = [f"{guid} : {', '.join(chemins)}" for guid, chemins in sorted(guids.items()) if len(chemins) > 1]
    doublons += [
        f"{guid} : {', '.join(guids[guid])}, et le paquet {guids_paquets[guid]}"
        for guid in sorted(guids.keys() & guids_paquets.keys())]
    perdues = [
        f"{guid} cité par {', '.join(chemins)}"
        for guid, chemins in sorted(lister_references(projet, elements).items(), key=lambda r: r[1])
        if guid not in guids and guid not in guids_paquets]
    return {
        "GUID en double": doublons,
        ".meta sans GUID lisible": illisibles,
        ".meta orphelins": sorted(m for m in metas if m[:-len(".meta")] not in elements),
        ".meta manquants": sorted(c for c in elements if c + ".meta" not in metas),
        "Références introuvables": perdues,
    }, absents


def afficher(titre, lignes):
    print(f"{titre} : {len(lignes)}")
    for ligne in lignes:
        print(f"  {ligne}")


def main(arguments=None):
    analyseur = argparse.ArgumentParser(description="Crée ou contrôle les .meta du projet Unity.")
    analyseur.add_argument("--verifier", action="store_true", help="contrôle sans rien écrire")
    analyseur.add_argument("--projet", type=Path, default=PROJET, help="dossier contenant Assets")
    analyseur.add_argument("--paquets", type=Path, action="append", default=[], help="dossier PackageCache en plus")
    analyseur.add_argument("--editeur", type=Path, help="Unity.exe, par défaut celui du projet installé par Unity Hub")
    options = analyseur.parse_args(arguments)
    if not (options.projet / "Assets").is_dir():
        analyseur.error(f"pas de dossier Assets dans {options.projet}")

    if not options.verifier:
        crees, conflits = creer(options.projet)
        afficher(".meta créés", crees)
        if conflits:
            afficher("Conflits", conflits)
        return 1 if conflits else 0

    defauts, absents = verifier(options.projet, options.paquets, options.editeur)
    for titre, lignes in defauts.items():
        afficher(titre, lignes)
    if absents:
        afficher("Paquets absents de cette machine, leurs GUID sont inconnus", absents)
    return 1 if any(defauts.values()) else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

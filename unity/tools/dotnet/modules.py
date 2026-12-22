"""Liste les DLL de modules Unity que le projet ne déclare pas : l'éditeur ne les référence pas, le contrôle non plus.

Usage : python modules.py <fichier de sortie> [module à retirer en plus, ex. com.unity.modules.video] [--editeur Unity.exe]
Puis : dotnet build ... -p:UnityModulesAbsents=<fichier de sortie>
"""
import argparse
import json
import sys
from pathlib import Path

UNITY = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(UNITY / "tools"))
import meta  # noqa: E402

PREFIXE = "com.unity.modules."


def dependances(paquet, verrou, integres):
    """Les paquets intégrés font foi par leur package.json, les autres par packages-lock.json."""
    fiche = integres / paquet / "package.json"
    if fiche.is_file():
        return json.loads(fiche.read_text("utf-8-sig")).get("dependencies", {})
    if paquet not in verrou:
        raise SystemExit(f"{paquet} : ni intégré à l'éditeur, ni dans packages-lock.json")
    return verrou[paquet].get("dependencies", {})


def declares(integres, retire=None):
    manifest = json.loads((UNITY / "Packages/manifest.json").read_text("utf-8"))["dependencies"]
    verrou = json.loads((UNITY / "Packages/packages-lock.json").read_text("utf-8"))["dependencies"]
    vus, reste = set(), [p for p in manifest if p != retire]
    while reste:
        paquet = reste.pop()
        if paquet not in vus:
            vus.add(paquet)
            reste += dependances(paquet, verrou, integres)
    return vus


def main():
    analyseur = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    analyseur.add_argument("sortie", type=Path)
    analyseur.add_argument("retire", nargs="?", help="module à retirer en plus")
    analyseur.add_argument("--editeur", type=Path, help="Unity.exe, par défaut celui du projet installé par Unity Hub")
    options = analyseur.parse_args()
    donnees = meta.trouver_donnees_editeur(UNITY, options.editeur)
    if not donnees or not donnees.is_dir():
        analyseur.error(f"éditeur introuvable ({donnees}), préciser --editeur")
    integres = donnees / meta.PAQUETS_INTEGRES
    presents = declares(integres, options.retire)
    modules = {d.name[len(PREFIXE):] for d in integres.glob(PREFIXE + "*") if d.is_dir()}
    absents = []
    # Un module sans paquet (CoreModule, TextCore...) est toujours actif.
    for dll in sorted((donnees / "Managed/UnityEngine").glob("UnityEngine.*Module.dll")):
        nom = dll.name[len("UnityEngine."):-len("Module.dll")].lower()
        if nom in modules and PREFIXE + nom not in presents:
            absents.append(dll)
    options.sortie.write_text(";".join(d.as_posix() for d in absents), "utf-8")
    print("déclarés :", ", ".join(sorted(p[len(PREFIXE):] for p in presents if p.startswith(PREFIXE))))
    print("retirés :", ", ".join(d.name[len("UnityEngine."):-len("Module.dll")] for d in absents))


if __name__ == "__main__":
    main()

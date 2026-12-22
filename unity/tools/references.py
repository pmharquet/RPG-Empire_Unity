"""Trouve les références vides ou cassées du projet Unity, sans ouvrir l'éditeur.

    python unity/tools/references.py       code de sortie 1 en cas de défaut ou de contrôle impossible

- GUID cités par les scènes, prefabs, matériaux, .asset et .asmdef : présents dans le projet ou un paquet déclaré ;
- références internes d'un fichier : l'objet visé existe ;
- scripts des composants : le fichier existe et contient la classe de son nom ;
- champs sérialisés obligatoires : remplis, y compris dans les classes [Serializable] et les listes ;
- modules et paquets utilisés par le code et les .asmdef : atteints depuis Packages/manifest.json.

Un champ sérialisé est obligatoire, sauf s'il est annulable ou s'il a une valeur par défaut :

    [SerializeField] private Light _sun = null!;     obligatoire
    [SerializeField] private Light? _lamp;           facultatif

Une liste d'objets obligatoire contient au moins un élément, et aucun vide. Limite : un champ de prefab vidé par une
scène n'est pas vu ici, mais par le test EditMode SceneReferencesTests.
"""
import argparse
import glob
import json
import os
import re
import subprocess
import sys
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path

import meta

COMMENTAIRE_OU_TEXTE = re.compile(
    r'//[^\n]*|/\*.*?\*/|\$?@\$?"(?:""|[^"])*"|\$?"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])+\'', re.DOTALL)
TYPE_CS = re.compile(r"\b(class|struct|enum|interface)\s+(\w+)(?:<[^>{]*>)?(?:\s*:\s*([^{]*?))?(?:\s*\bwhere\b[^{]*)?\s*\{")
CHAMP_CS = re.compile(
    r"^\s*((?:\[[^\]]*\]\s*)*)((?:(?:public|private|protected|internal|static|readonly|const|volatile|new)\s+)*)"
    r"([\w.]+(?:<[^=;()]*>)?(?:\??\[\])?\??)\s+(\w+)\s*(?:=(?!>)\s*(.*))?$", re.DOTALL)
LISTE = re.compile(r"^(?:(.+)\[\]|(?:[\w.]+\.)?List<(.+)>)$")

# Types enregistrés par valeur : jamais vides. Les énumérations du projet s'y ajoutent.
VALEURS = set(
    "bool byte sbyte short ushort int uint long ulong float double char Vector2 Vector3 Vector4 Vector2Int Vector3Int "
    "Quaternion Matrix4x4 Color Color32 Rect RectInt RectOffset Bounds BoundsInt LayerMask AnimationCurve Gradient "
    "Hash128".split())

# Méthodes d'extension : le code qui les appelle ne nomme pas leur type.
EXTENSIONS = {nom: "com.unity.modules.imageconversion" for nom in (
    "EncodeToPNG", "EncodeToJPG", "EncodeToTGA", "EncodeToEXR", "LoadImage")}
MOTS_CLES = "new|typeof|is|as|return|in|out|ref|case|await|yield|throw|else"

SCRIPT = 11500000


# --- Fichiers YAML d'Unity ---

def lire_documents(texte):
    """Rend [(numéro de classe, identifiant, première ligne, lignes)] d'une scène, d'un prefab ou d'un .asset."""
    documents = []
    for numero, ligne in enumerate(texte.splitlines(), 1):
        entete = re.match(r"--- !u!(\d+) &(-?\d+)", ligne)
        if entete:
            documents.append((int(entete[1]), int(entete[2]), numero + 1, []))
        elif documents:
            documents[-1][3].append(ligne)
    return documents


def est_incomplete(ligne):
    """Vrai si Unity a coupé la ligne au milieu d'une accolade ou d'un texte entre guillemets."""
    valeur = re.sub(r"^\s*(?:- )*(?:[^\s{\"'][^:{]*:\s)?\s*", "", ligne)
    if valeur.startswith("{"):
        return valeur.count("{") > valeur.count("}")
    if valeur.startswith('"'):
        return not re.fullmatch(r'"(?:\\.|[^"\\])*"\s*', valeur, re.DOTALL)
    if valeur.startswith("'"):
        return not re.fullmatch(r"'(?:''|[^'])*'\s*", valeur, re.DOTALL)
    return False


def lire_valeur(texte):
    texte = texte.strip()
    if texte == "[]":
        return []
    if texte.startswith("{") and texte.endswith("}"):
        return {c.strip(): v.strip() for c, _, v in (p.partition(":") for p in texte[1:-1].split(",")) if c.strip()}
    return texte


def lire_yaml(lignes):
    """Lit le YAML simple qu'Unity écrit : dictionnaires, listes de tirets et valeurs sur une ligne."""
    entieres = []
    for ligne in lignes:
        if entieres and est_incomplete(entieres[-1]):
            entieres[-1] += " " + ligne.strip()
        elif ligne.strip():
            entieres.append(ligne)

    def retrait(i):
        return len(entieres[i]) - len(entieres[i].lstrip())

    def est_element(i):
        return entieres[i].lstrip().startswith("- ") or entieres[i].strip() == "-"

    def lire_liste(i, marge):
        elements = []
        while i < len(entieres) and retrait(i) == marge and est_element(i):
            reste = entieres[i].lstrip()[1:].strip()
            if re.match(r"[^\s{\"'\[][^{]*?:(\s|$)", reste):
                entieres[i] = " " * (marge + 2) + reste
                element, i = lire_dictionnaire(i, marge + 2)
            else:
                element, i = lire_valeur(reste), i + 1
            elements.append(element)
        return elements, i

    def lire_dictionnaire(i, marge):
        champs = {}
        while i < len(entieres) and retrait(i) >= marge:
            cle, separateur, reste = entieres[i].strip().partition(":")
            if retrait(i) > marge or not separateur:
                i += 1  # suite d'un texte coupé
                continue
            if est_element(i):
                break
            i += 1
            if reste.strip():
                champs[cle] = lire_valeur(reste)
            elif i < len(entieres) and retrait(i) >= marge and est_element(i):
                champs[cle], i = lire_liste(i, retrait(i))
            elif i < len(entieres) and retrait(i) > marge:
                champs[cle], i = lire_dictionnaire(i, retrait(i))
            else:
                champs[cle] = ""
        return champs, i

    return lire_dictionnaire(0, 0)[0]


def est_vide(reference):
    return isinstance(reference, dict) and reference.get("fileID") == "0"


# --- Code C# ---

class Champ:
    def __init__(self, nom, genre, valeur):
        self.nom = nom
        self.est_facultatif = genre.endswith("?") or valeur not in (None, "null!", "default!")
        genre = genre.rstrip("?")
        liste = LISTE.match(genre)
        self.est_liste = bool(liste)
        element = (liste[1] or liste[2]) if liste else genre
        self.element_facultatif = self.est_liste and element.endswith("?")
        self.genre = element.rstrip("?").split(".")[-1]


class TypeCs:
    def __init__(self, sorte, nom, bases, attributs):
        self.sorte, self.nom, self.attributs = sorte, nom, attributs
        self.bases = [re.sub(r"<.*", "", b).strip().split(".")[-1] for b in (bases or "").split(",")]
        self.corps = ""

    def lire_champs(self):
        """Champs qu'Unity enregistre, dans ce type seulement."""
        champs = []
        for instruction in re.split(r"[;}]", self.corps):
            trouve = CHAMP_CS.match(instruction)
            if not trouve:
                continue
            attributs, modificateurs, genre, nom, valeur = trouve.groups()
            modificateurs = modificateurs.split()
            est_declare = re.search(r"\bSerialize(?:Field|Reference)\b", attributs)
            est_public = "public" in modificateurs and "NonSerialized" not in attributs
            if (est_declare or est_public) and not {"static", "const", "readonly"} & set(modificateurs):
                champs.append(Champ(nom, genre, valeur.strip() if valeur else None))
        return champs


def nettoyer(texte):
    """Retire commentaires et textes, en gardant les lignes."""
    return COMMENTAIRE_OU_TEXTE.sub(lambda m: '""' if not m[0].startswith("/") else " ", texte)


def lire_types(texte):
    """Types d'un fichier déjà nettoyé. Le corps d'un type exclut les blocs qu'il contient."""
    types, pile, position = [], [], 0
    ouvertures = {}
    for t in TYPE_CS.finditer(texte):
        avant = re.search(r"(?:\[[^\]]*\]\s*)*(?:\w+\s+)*$", texte[:t.start()])
        ouvertures[t.end() - 1] = TypeCs(t[1], t[2], t[3], avant[0])
    for accolade in re.finditer(r"[{}]", texte):
        if pile and pile[-1]:
            pile[-1].corps += texte[position:accolade.end()]
        position = accolade.end()
        if accolade[0] == "{":
            pile.append(ouvertures.get(accolade.start()))
            if pile[-1]:
                types.append(pile[-1])
        elif pile:
            pile.pop()
            if pile and pile[-1]:
                pile[-1].corps += "}"
    return types


class Code:
    def __init__(self, projet, elements):
        fichiers = [c for c, est_dossier in elements.items() if not est_dossier and c.endswith(".cs")]
        with ThreadPoolExecutor(16) as fils:
            textes = fils.map(lambda fichier: (projet / fichier).read_text(encoding="utf-8-sig"), fichiers)
            self.textes = {fichier: nettoyer(texte) for fichier, texte in zip(fichiers, textes)}
        self.types_par_fichier = {chemin: lire_types(texte) for chemin, texte in self.textes.items()}
        self.types = {t.nom: t for types in self.types_par_fichier.values() for t in types}

    def trouver_composant(self, chemin):
        nom = Path(chemin).stem
        return next((t for t in self.types_par_fichier[chemin] if t.nom == nom and t.sorte == "class"), None)

    def lire_champs(self, type_cs):
        """Champs du type et de ses classes de base dans le projet."""
        champs, vus = [], set()
        while type_cs and type_cs.nom not in vus:
            vus.add(type_cs.nom)
            champs = type_cs.lire_champs() + champs
            type_cs = next((self.types[b] for b in type_cs.bases if b in self.types and self.types[b].sorte == "class"), None)
        return champs


def lister_champs_vides(code, type_cs, valeurs, prefixe=""):
    """Rend les champs obligatoires vides, au format « _assets._sprites »."""
    vides = []
    for champ in code.lire_champs(type_cs):
        nom = prefixe + champ.nom
        connu = code.types.get(champ.genre)
        if champ.genre in VALEURS or connu and connu.sorte == "enum":
            continue

        est_donnee = connu is not None and "Serializable" in connu.attributs
        if champ.nom not in valeurs:
            if not champ.est_facultatif:
                vides.append(f"{nom} (absent du fichier, enregistré avant l'ajout du champ)")
            continue

        valeur = valeurs[champ.nom]
        if champ.est_liste:
            if not valeur and not champ.est_facultatif and not est_donnee:
                vides.append(f"{nom} (liste vide)")
            for rang, element in enumerate(valeur if isinstance(valeur, list) else []):
                if est_donnee and isinstance(element, dict):
                    vides += lister_champs_vides(code, connu, element, f"{nom}[{rang}].")
                elif est_vide(element) and not champ.element_facultatif:
                    vides.append(f"{nom}[{rang}]")
        elif est_donnee and isinstance(valeur, dict):
            vides += lister_champs_vides(code, connu, valeur, nom + ".")
        elif not champ.est_facultatif and (est_vide(valeur) or champ.genre == "string" and valeur in ("", "''", '""')):
            vides.append(nom)
    return vides


# --- Paquets et modules ---

def lister_caches(projet):
    """Cache de paquets du dossier principal : un worktree neuf n'en a pas."""
    commande = ["git", "-C", str(projet), "rev-parse", "--path-format=absolute", "--git-common-dir", "--show-prefix"]
    try:
        commun, prefixe = subprocess.run(commande, capture_output=True, text=True, check=True,
                                         creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0)).stdout.split("\n")[:2]
    except (OSError, subprocess.CalledProcessError, ValueError):
        return []
    return [Path(commun).parent / prefixe / "Library/PackageCache"]


def lister_declares(projet, paquets):
    """Paquets de manifest.json et, de proche en proche, leurs dépendances."""
    a_voir = list(json.loads((projet / "Packages/manifest.json").read_text(encoding="utf-8"))["dependencies"])
    verrou = projet / "Packages/packages-lock.json"
    verrouilles = json.loads(verrou.read_text(encoding="utf-8"))["dependencies"] if verrou.exists() else {}
    declares = set()
    while a_voir:
        nom = a_voir.pop()
        if nom in declares:
            continue
        declares.add(nom)
        if nom in verrouilles:
            a_voir += verrouilles[nom].get("dependencies", {})
        elif nom in paquets:
            description = json.loads((paquets[nom] / "package.json").read_text(encoding="utf-8-sig"))
            a_voir += description.get("dependencies", {})
    return declares


def lire_types_modules(projet, editeur=None):
    """Rend {type complet : module} d'après la documentation livrée avec l'éditeur ; vide s'il n'est pas installé."""
    donnees = meta.trouver_donnees_editeur(projet, editeur)
    if not donnees:
        return {}
    integres = donnees / meta.PAQUETS_INTEGRES
    types = {}
    for fichier in glob.glob(f"{donnees}/Managed/UnityEngine/UnityEngine.*Module.xml"):
        module = "com.unity.modules." + os.path.basename(fichier)[len("UnityEngine."):-len("Module.xml")].lower()
        if (integres / module).is_dir():
            documentation = Path(fichier).read_text(encoding="utf-8-sig")
            types.update(dict.fromkeys(re.findall(r'name="T:([\w.]+)"', documentation), module))
    return types


def lister_modules_utilises(code, types_modules):
    """Rend {module : {type ou méthode : fichiers}}. Un nom ne compte que si son espace de noms est importé."""
    par_nom = {}
    for complet, module in types_modules.items():
        espace, _, nom = complet.rpartition(".")
        par_nom.setdefault(nom, []).append((espace, complet, module))

    utilises = {}
    for chemin, texte in code.textes.items():
        importes = set(re.findall(r"\busing\s+(?:static\s+|\w+\s*=\s*)?([\w.]+)\s*;", texte))
        texte = re.sub(r"\b(?:using|namespace)\s+[^;{(]*[;{]", " ", texte)
        # Membres et variables qui portent le nom d'un type, comme « SpriteAnimator Animator ».
        membres = set(re.findall(rf"(?!\b(?:{MOTS_CLES})\b)\b\w+[>\]?]*\s+(\w+)\s*(?:=|;|,|\)|\(|\{{)", texte))
        noms = set(re.findall(r"(?<![\w.])\w+", texte)) - membres - code.types.keys()
        complets = set(re.findall(r"\bUnityEngine(?:\.\w+)+", texte))
        for nom in noms & par_nom.keys():
            for espace, _, module in par_nom[nom]:
                if espace in importes:
                    utilises.setdefault(module, {}).setdefault(nom, []).append(chemin)
        for complet in complets | importes:
            if complet in types_modules:
                utilises.setdefault(types_modules[complet], {}).setdefault(complet, []).append(chemin)
        for methode in set(re.findall(r"\.(\w+)\s*\(", texte)) & EXTENSIONS.keys():
            utilises.setdefault(EXTENSIONS[methode], {}).setdefault(methode, []).append(chemin)
    return utilises


def lister_assemblies(paquets):
    """Noms des assemblies et des DLL fournis par ces paquets."""
    noms = set()
    for dossier in paquets.values():
        for racine, _, fichiers in os.walk(dossier):
            for fichier in fichiers:
                if fichier.endswith(".asmdef"):
                    noms.add(json.loads(Path(racine, fichier).read_text(encoding="utf-8-sig"))["name"])
                elif fichier.endswith(".dll"):
                    noms.add(fichier)
    return noms


# --- Contrôle ---

def verifier(projet, dossiers_paquets=(), editeur=None):
    """Rend {titre : [défauts]}. N'écrit rien."""
    elements, metas = meta.lister(projet)
    guids = meta.lire_guids(projet, metas)[0]
    chemin_par_guid = {guid: chemins[0] for guid, chemins in guids.items()}
    paquets, absents = meta.trouver_paquets(projet, [*dossiers_paquets, *lister_caches(projet)], editeur)
    declares = lister_declares(projet, paquets)
    paquets = {nom: dossier for nom, dossier in paquets.items() if nom in declares}
    code = Code(projet, elements)
    types_modules = lire_types_modules(projet, editeur)

    connus = chemin_par_guid.keys() | meta.lire_guids_paquets(paquets).keys()
    perdus = {guid: chemins for guid, chemins in meta.lister_references(projet, elements).items() if guid not in connus}
    defauts = {
        "GUID introuvables": lister_guids_perdus(projet, perdus),
        "Références internes cassées": [], "Scripts manquants": [], "Champs obligatoires vides": [],
        "Modules et paquets absents de manifest.json": lister_non_declares(
            projet, elements, code, types_modules, declares, paquets),
        "Contrôles impossibles": [f"paquet absent de cette machine : {nom}" for nom in absents if nom in declares]}
    if not types_modules:
        defauts["Contrôles impossibles"].append("modules utilisés par le code : éditeur du projet non installé")

    for chemin, est_dossier in sorted(elements.items()):
        if not est_dossier and Path(chemin).suffix.lower() in (".unity", ".prefab", ".mat", ".asset"):
            contenu = (projet / chemin).read_bytes()
            if contenu.startswith(b"%YAML"):
                verifier_fichier(chemin, contenu.decode("utf-8"), code, chemin_par_guid, defauts)
    return defauts


def lister_guids_perdus(projet, perdus):
    lignes = []
    for chemin in sorted({c for chemins in perdus.values() for c in chemins}):
        for numero, ligne in enumerate((projet / chemin).read_text(encoding="utf-8").splitlines(), 1):
            for guid in meta.REFERENCE.findall(ligne.encode("utf-8")):
                if guid.decode().lower() in perdus:
                    lignes.append(f"{chemin}:{numero} : {ligne.strip()[:140]}")
    return lignes


def verifier_fichier(chemin, texte, code, chemin_par_guid, defauts):
    documents = lire_documents(texte)
    identifiants = {identifiant for _, identifiant, _, _ in documents}
    noms = {}
    for classe, identifiant, _, lignes in documents:
        if classe == 1:
            nom = next((ligne for ligne in lignes if ligne.startswith("  m_Name:")), "")
            noms[identifiant] = nom.partition(":")[2].strip()

    for classe, identifiant, debut, lignes in documents:
        for numero, ligne in enumerate(lignes, debut):
            for vise in re.findall(r"\{fileID: (-?\d+)\}", ligne):
                if vise != "0" and int(vise) not in identifiants:
                    defauts["Références internes cassées"].append(f"{chemin}:{numero} : {ligne.strip()}")
        if classe == 21 and any(re.match(r"  m_Shader: \{fileID: 0\}", ligne) for ligne in lignes):
            defauts["Champs obligatoires vides"].append(f"{chemin} : m_Shader")
        if classe != 114:
            continue

        valeurs = next(iter(lire_yaml(lignes).values()), {})
        script = valeurs.get("m_Script")
        if not isinstance(script, dict):
            continue
        porteur = valeurs.get("m_GameObject", {}).get("fileID", "0")
        endroit = f"{chemin} : " + (f"{noms.get(int(porteur), '?')}/" if porteur != "0" else "")
        if est_vide(script):
            defauts["Scripts manquants"].append(f"{endroit}composant {identifiant} sans script")
            continue
        fichier = chemin_par_guid.get(script.get("guid", "").lower())
        if fichier is None or script.get("fileID") != str(SCRIPT):
            continue  # paquet, ou GUID déjà signalé
        composant = code.trouver_composant(fichier) if fichier in code.textes else None
        if composant is None:
            defauts["Scripts manquants"].append(f"{endroit}{fichier} ne contient pas la classe {Path(fichier).stem}")
            continue
        for champ in lister_champs_vides(code, composant, valeurs):
            defauts["Champs obligatoires vides"].append(f"{endroit}{composant.nom}.{champ}")


def lister_non_declares(projet, elements, code, types_modules, declares, paquets):
    lignes = []
    for module, usages in sorted(lister_modules_utilises(code, types_modules).items()):
        if module not in declares:
            fichiers = sorted({Path(f).name for chemins in usages.values() for f in chemins})
            lignes.append(f"{module} : {', '.join(sorted(usages)[:4])} dans {', '.join(fichiers[:4])}")

    definitions = {
        chemin: json.loads((projet / chemin).read_text(encoding="utf-8-sig"))
        for chemin in elements if chemin.endswith(".asmdef")}
    fournis = lister_assemblies(paquets) | {d["name"] for d in definitions.values()}
    fournis |= {Path(chemin).name for chemin in elements if chemin.endswith(".dll")}
    for chemin, definition in sorted(definitions.items()):
        cites = definition.get("references", []) + definition.get("precompiledReferences", [])
        lignes += [
            f"{nom} : cité par {chemin}, fourni par aucun paquet déclaré"
            for nom in cites if nom not in fournis and not nom.startswith("GUID:")]
    return lignes


def main(arguments=None):
    analyseur = argparse.ArgumentParser(description="Trouve les références vides ou cassées du projet Unity.")
    analyseur.add_argument("--projet", type=Path, default=meta.PROJET, help="dossier contenant Assets")
    analyseur.add_argument("--paquets", type=Path, action="append", default=[], help="dossier PackageCache en plus")
    analyseur.add_argument("--editeur", type=Path, help="Unity.exe, par défaut celui du projet installé par Unity Hub")
    options = analyseur.parse_args(arguments)
    if not (options.projet / "Assets").is_dir():
        analyseur.error(f"pas de dossier Assets dans {options.projet}")

    defauts = verifier(options.projet, options.paquets, options.editeur)
    for titre, lignes in defauts.items():
        meta.afficher(titre, lignes)
    return 1 if any(defauts.values()) else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

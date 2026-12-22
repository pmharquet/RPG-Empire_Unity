"""Contrôle qu'aucun fichier ni aucun texte du jeu Java ne manque dans Unity sans raison déclarée.

    python unity/tools/contenu/controler.py                     contrôle le dossier de travail
    python unity/tools/contenu/controler.py --refs a b c        contrôle la fusion des branches a, b et c, sans la faire
    python unity/tools/contenu/controler.py --tableau DOSSIER   écrit aussi fichiers.tsv et textes.tsv

Un fichier est justifié s'il a une destination dans Unity ou une déclaration ; un texte, s'il s'y retrouve au
caractère près ou s'il est déclaré. Ce que le Java charge et affiche est calculé depuis son code : une
déclaration qui le contredit, ou qui ne sert plus, est une erreur. Raisons : declarations.json, avec le numéro du
point de docs/inventaire-jeu-java.md. Un écart de texte dont le CHOIX y est refusé est une erreur ; un écart sans
numéro, ou dont le CHOIX reste à valider, est seulement listé.
"""
import argparse
import fnmatch
import html
import json
import posixpath
import os
import re
import subprocess
import sys
import xml.etree.ElementTree as ET
from collections import Counter
from functools import cached_property
from pathlib import Path
from typing import NamedTuple

RACINE = Path(__file__).resolve().parents[3]
DECLARATIONS = Path(__file__).with_name("declarations.json")
CODE = "core/src/main/java/com/empire/rpg/"
LANCEUR = "lwjgl3/src/main/java/com/empire/rpg/lwjgl3/"
# Dossiers de ressources du jeu : celui des assets, puis ceux du lanceur (icônes de la fenêtre et de l'exécutable).
RESSOURCES = ("assets/", "lwjgl3/src/main/resources/", "lwjgl3/icons/")
UNITY = "unity/Assets/RpgEmpire/"
INVENTAIRE = "docs/inventaire-jeu-java.md"

INUTILISE, NON_AFFICHE, AFFICHE = "jamais chargé", "chargé, jamais affiché", "utilisé"


def git(*arguments, entree=None, codes=(0,)):
    resultat = subprocess.run(["git", "-C", str(RACINE), *arguments], input=entree, capture_output=True,
                              creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    if resultat.returncode not in codes:
        sys.exit(f"git {arguments[0]} : {resultat.stderr.decode('utf-8', 'replace')}")
    return resultat.stdout


# --- Arbres de fichiers --------------------------------------------------------

class ArbreDisque:
    """Dossier de travail : fichiers suivis par git ou pas encore ajoutés. blobs : chemin -> empreinte git."""

    def __init__(self, *dossiers):
        self.blobs = {}
        for ligne in git("ls-files", "-z", "--stage", "--", *dossiers).decode().split("\0")[:-1]:
            infos, chemin = ligne.split("\t")
            self.blobs[chemin] = infos.split()[1]
        for chemin in self._noms("diff-files", "--name-only", "--diff-filter=D", dossiers=dossiers):
            del self.blobs[chemin]
        changes = self._noms("diff-files", "--name-only", "--diff-filter=d", dossiers=dossiers)
        changes += self._noms("ls-files", "--others", "--exclude-standard", dossiers=dossiers)
        empreintes = git("hash-object", "--stdin-paths", entree="\n".join(changes).encode()).decode().split()
        self.blobs.update(zip(changes, empreintes))

    @staticmethod
    def _noms(*commande, dossiers):
        return git(*commande, "-z", "--", *dossiers).decode().split("\0")[:-1]

    def lire(self, chemin):
        return (RACINE / chemin).read_bytes()


class ArbreRefs:
    """Fusion de plusieurs branches, calculée par git sans toucher ni aux branches ni au dossier de travail."""

    def __init__(self, refs, *dossiers):
        tete = refs[0]
        for ref in refs[1:]:
            # En cas de conflit, la dernière branche l'emporte : ce contrôle ne remplace pas la vraie fusion.
            sortie = git("merge-tree", "--write-tree", "--name-only", "--no-messages", "-X", "theirs", tete, ref, codes=(0, 1))
            arbre, *conflits = sortie.decode().splitlines()
            for conflit in conflits:
                print(f"Conflit entre {ref} et les précédentes : {conflit}", file=sys.stderr)
            tete = git("commit-tree", arbre, "-p", tete, "-p", ref, "-m", "contrôle du contenu").decode().strip()
        lignes = git("ls-tree", "-r", "-z", tete, "--", *dossiers).decode().split("\0")[:-1]
        self.blobs = {chemin: infos.split()[2] for infos, chemin in (ligne.split("\t") for ligne in lignes)}
        self._lus = {}

    def lire(self, chemin):
        if not self._lus:
            voulus = sorted({b for c, b in self.blobs.items() if not c.endswith(".meta")})
            sortie, pos = git("cat-file", "--batch", entree="\n".join(voulus).encode()), 0
            for blob in voulus:
                fin = sortie.index(b"\n", pos)
                taille = int(sortie[pos:fin].split()[2])
                self._lus[blob] = sortie[fin + 1:fin + 1 + taille]
                pos = fin + 2 + taille
        return self._lus[self.blobs[chemin]]


class ContenuAbsent(Exception):
    """Un fichier sans lequel rien ne peut être comparé, comme npcs.json ou un convertisseur."""


def texte(arbre, chemin):
    if chemin not in arbre.blobs:
        raise ContenuAbsent(f"{chemin} manque : le contrôle porte sur l'ensemble des données et des écrans réunis.")
    return arbre.lire(chemin).decode("utf-8-sig").replace("\r\n", "\n")


# --- Lecture du code et des données --------------------------------------------

JETONS = re.compile(r'//[^\n]*|/\*.*?\*/|\$?@?"(?:\\.|[^"\\\n])*"|\'(?:\\.|[^\'\\\n])*\'', re.S)
ECHAPPEMENTS = {"n": "\n", "t": "\t", "r": "\r"}


class Litteral(NamedTuple):
    ligne: int
    valeur: str
    instruction: str  # code qui précède, depuis le dernier point-virgule ou la dernière accolade
    interpole: bool


def litteraux(source):
    """Chaînes d'un source Java ou C#, commentaires exclus."""
    code = JETONS.sub(lambda m: m.group() if m.group()[0] in '"$@\'' else re.sub(r"[^\n]", " ", m.group()), source)
    for m in JETONS.finditer(code):
        brut = m.group()
        if brut[0] == "'":
            continue
        valeur = re.sub(r"\\(.)", lambda e: ECHAPPEMENTS.get(e.group(1), e.group(1)), brut[brut.index('"') + 1:-1])
        debut = max(code.rfind(c, 0, m.start()) for c in ";{}")
        yield Litteral(code.count("\n", 0, m.start()) + 1, valeur, code[debut + 1:m.start()], "$" in brut[:2])


def lire_libgdx(source):
    """JSON permissif de libGDX : clés et valeurs sans guillemets, virgules facultatives."""
    pos = 0

    def passer(caracteres):
        nonlocal pos
        while pos < len(source) and source[pos] in caracteres:
            pos += 1

    def mot(fins):
        nonlocal pos
        if source[pos] == '"':
            valeur, pos = json.decoder.scanstring(source, pos + 1)
            return valeur
        debut = pos
        while pos < len(source) and source[pos] not in fins:
            pos += 1
        return source[debut:pos].strip()

    def valeur():
        nonlocal pos
        passer(" \t\n")
        ouvrant = source[pos]
        if ouvrant not in "{[":
            return mot("\n,{}[]")
        pos += 1
        objet, liste = {}, []
        while True:
            passer(" \t\n,")
            if source[pos] in "}]":
                pos += 1
                return objet if ouvrant == "{" else liste
            if ouvrant == "[":
                liste.append(valeur())
            else:
                cle = mot(":\n")
                passer(" \t:")
                objet[cle] = valeur()

    return valeur()


# --- Ce que fait le jeu Java ---------------------------------------------------

class JeuJava:
    def __init__(self, arbre):
        self.arbre = arbre
        self.ressources = sorted(c for c in arbre.blobs if c.startswith(RESSOURCES))
        self.sources = {c: texte(arbre, c) for c in sorted(arbre.blobs) if c.endswith(".java")}
        self.litteraux = {c: list(litteraux(s)) for c, s in self.sources.items()}
        self.constantes = json.loads(texte(arbre, "assets/BDD/constants.json"))
        self.usages = {}
        self._relever_usages()

    def _noter(self, chemin, sort, par):
        if chemin in self.arbre.blobs and self.usages.get(chemin, ("",))[0] != AFFICHE:
            self.usages[chemin] = (sort, par)

    def _relever_usages(self):
        for source, chaines in self.litteraux.items():
            nom = posixpath.basename(source)
            for chaine in chaines:
                for dossier in RESSOURCES[:2]:
                    self._noter(dossier + chaine.valeur, AFFICHE, f"{nom}:{chaine.ligne}")
        self._relever_joueur()
        self._relever_carte()
        intro = f"{CODE}screen/IntroScreen.java"
        prefixe = next(c.valeur for c in self.litteraux[intro] if c.valeur.endswith("frame_"))
        for i in range(1, int(re.search(r"numberOfFrames = (\d+)", self.sources[intro]).group(1)) + 1):
            self._noter(f"assets/{prefixe}{i:04d}.png", AFFICHE, "IntroScreen.java")
        for m in re.finditer(r'project\.file\("([^"]+)"\)', texte(self.arbre, "lwjgl3/build.gradle")):
            self._noter("lwjgl3/" + m.group(1), AFFICHE, "lwjgl3/build.gradle")

    def _relever_joueur(self):
        """Player.json et constants.json donnent les images chargées ; les sets d'outils, celles qui s'affichent."""
        index = json.loads(texte(self.arbre, "assets/Player/Player.json"))
        planches, attaques, outils = (self.constantes[c] for c in ("spritesheets", "attacks", "tools"))

        def image(cles):
            noeud = index
            for cle in cles:
                noeud = noeud.get(cle, {}) if isinstance(noeud, dict) else {}
            return "assets/" + noeud if isinstance(noeud, str) else ""

        def chemin(calque, pose, outil=None):
            entree = planches[calque].get(pose)
            entree = entree.get(outil) if outil and entree else entree
            if not entree:
                return ""
            # Les outils sont rangés par pose puis par type, les autres calques par type, version puis pose.
            return image(entree) or image([entree[0], entree[2], entree[3], entree[1]])

        for calque, poses in planches.items():
            for pose, entree in poses.items():
                for outil in entree if isinstance(entree, dict) else [None]:
                    self._noter(chemin(calque, pose, outil), NON_AFFICHE, "Constants.java, par constants.json")

        joueur = self.sources[f"{CODE}entity/player/PlayerCharacter.java"]
        sets = [re.findall(r'TOOLS\.get\("(\w+)"\)', bloc) for bloc in re.findall(r"Tool\[\] set\d = \{(.*?)\};", joueur, re.S)]
        affichees = [("P1", [])]
        for outils_du_set in sets:
            for attaque in {a for o in outils_du_set for a in outils[o]["attackId"]}:
                affichees.append((attaques[attaque]["toolId"], outils_du_set))
                self._noter(f"assets/Audio/SFX/Weapon/{attaque}.mp3", AFFICHE, "SoundManager.java")
            self._noter(f"assets/UI/icon/weapon/{outils_du_set[0]}-icon.png", AFFICHE, "PlayerUI.java")
        for pose, outils_du_set in affichees:
            for calque in ("body", "outfit", "hair", "hat"):
                self._noter(chemin(calque, pose), AFFICHE, f"pose {pose}")
            for outil in outils_du_set:
                for calque in ("tool1", "tool2"):
                    self._noter(chemin(calque, pose, outil), AFFICHE, f"pose {pose}")

    def _relever_carte(self):
        carte = ET.fromstring(self.arbre.lire("assets/rpg-map.tmx"))
        self.jeux_de_tuiles = []
        for jeu in carte.findall("tileset"):
            tsx = posixpath.normpath("assets/" + jeu.get("source"))
            source = ET.fromstring(self.arbre.lire(tsx)).find("image").get("source")
            image = posixpath.normpath(posixpath.join(posixpath.dirname(tsx), source))
            self.jeux_de_tuiles += [tsx, image]
            for chemin in (tsx, image):
                self._noter(chemin, AFFICHE, "rpg-map.tmx")
        self.zones = [o.get("name") for g in carte.iter("objectgroup") if g.get("name") == "zone" for o in g]

    @cached_property
    def pnj(self):
        """Nom dans les dialogues -> image."""
        appels = re.findall(r'initializePNJ\("([^"]+)".*?"([^"]+)"\);', self.sources[f"{CODE}Main.java"])
        return dict(appels)

    @cached_property
    def dialogues(self):
        return json.loads(texte(self.arbre, "assets/dialogues.json"))

    @cached_property
    def quetes(self):
        return lire_libgdx(texte(self.arbre, "assets/quests.json"))

    @cached_property
    def objets(self):
        """(fichier, objet) pour chaque article de la boutique et de l'inventaire livré."""
        return [(fichier, objet) for fichier, racine in (("shop.json", "shop"), ("inventory.json", "inventory"))
                for objet in lire_libgdx(texte(self.arbre, "assets/BDD/" + fichier))[racine]]

    @cached_property
    def touches(self):
        """Touche ou bouton -> sources qui les lisent."""
        trouvees = {}
        for source in self.sources:
            code = JETONS.sub(" ", self.sources[source])
            for touche in re.findall(r"Input\.(?:Keys\.)?((?:Buttons\.)?\w+)", code):
                trouvees.setdefault(touche, set()).add(posixpath.basename(source))
        return trouvees


# --- Ce qu'il y a dans Unity ---------------------------------------------------

class JeuUnity:
    def __init__(self, arbre):
        self.arbre = arbre
        self.donnees, self.segments = {}, {}

    def json(self, nom):
        if nom not in self.donnees:
            self.donnees[nom] = json.loads(texte(self.arbre, f"{UNITY}Data/{nom}"))
        return self.donnees[nom]

    def textes_affiches(self, chemins):
        """Textes écrits dans des écrans UXML ou du C#, découpés aux valeurs insérées."""
        trouves = {}
        for chemin in sorted(self.arbre.blobs):
            if chemin.endswith((".uxml", ".cs")) and chemin.startswith(tuple(UNITY + c for c in chemins)):
                if chemin not in self.segments:
                    self.segments[chemin] = self._decouper(chemin)
                for segment in self.segments[chemin]:
                    trouves.setdefault(segment, chemin)
        return trouves

    def _decouper(self, chemin):
        source, segments = texte(self.arbre, chemin), set()
        if chemin.endswith(".uxml"):
            source = re.sub(r"<!--.*?-->", "", source, flags=re.S)
            for valeur in re.findall(r'\b(?:text|label|placeholder-text)="([^"]*)"', source):
                segments.update((html.unescape(valeur), *re.split(r"\{[^{}]*\}", html.unescape(valeur))))
        else:
            for chaine in litteraux(source):
                segments.add(chaine.valeur)
                if chaine.interpole or re.search(r"\{\d", chaine.valeur):
                    segments.update(re.split(r"\{[^{}]*\}", chaine.valeur))
        segments |= {re.sub(r" \([^()]*\)$", "", s) for s in segments}  # touche rappelée : « Achat (Q) »
        return {ligne.strip(" ") for s in segments for ligne in s.split("\n")} - {""}


def destinations(java, unity):
    """Ressource Java -> (fichiers Unity, comment). Une destination annoncée mais absente est rendue avec « absent »."""
    presents = unity.arbre.blobs
    resultat = {}

    def noter(source, cible, comment):
        existe = cible in presents
        ancien = resultat.get(source)
        if existe or not ancien:
            resultat[source] = (True, cible, comment) if existe else (False, cible, comment)

    # Copies octet pour octet : images d'interface, polices, icônes.
    copies = {blob: chemin for chemin, blob in sorted(presents.items()) if chemin.startswith(UNITY + "Content/")}
    for source in java.ressources:
        cible = copies.get(java.arbre.blobs[source])
        if cible:
            noter(source, cible, "copié à l'identique")

    # Planches des personnages et des petits objets, regroupées par personnage.
    animations = unity.json("animations.json")
    sources = {p["id"]: "assets/" + p["source"] for p in animations["sheets"]}
    for personnage in animations["characters"]:
        cible = f"{UNITY}Content/Sprites/Characters/Textures/{personnage['id']}.png"
        for source in {sources[c] for c in chaines(personnage) if c in sources} | {f"assets/{personnage.get('source')}"}:
            noter(source, cible, "repris dans une planche (CHOIX-28)")

    # Sons : le convertisseur donne la source de chaque clip, audio.json dit lesquels sont joués.
    joues = {clip for evenement in unity.json("audio.json")["events"] for clip in evenement["clips"]}
    convertisseur = texte(unity.arbre, "unity/tools/audio/convertir_clips.py")
    dossier = re.search(r'^CLIPS = UNITY / "([^"]+)"', convertisseur, re.M).group(1)
    for source in re.findall(r'Clip\("[^"]+", "([^"]+)"', convertisseur):
        clip = posixpath.basename(source)
        if clip in joues:
            noter(f"assets/Audio/{source}.mp3", f"{UNITY}{dossier}/{clip}.wav", "converti en WAV (CHOIX-28)")

    # Intro : 152 images en une vidéo.
    convertisseur = texte(unity.arbre, "unity/tools/intro/convertir_intro.py")
    dossier, sortie = (re.search(rf'^{nom} = RACINE / "([^"]+)"', convertisseur, re.M).group(1) for nom in ("SOURCES", "SORTIE"))
    for i in range(1, int(re.search(r"NB_IMAGES = (\d+)", convertisseur).group(1)) + 1):
        noter(f"{dossier}/frame_{i:04d}.png", f"{sortie}/intro.mp4", "converti en vidéo (CHOIX-28)")

    # Carte : World.worldmap désigne la carte Tiled, que l'éditeur lit avec ses jeux de tuiles. Le résultat reste dans Library.
    monde = UNITY + "Content/Map/World.worldmap"
    if monde in presents and json.loads(texte(unity.arbre, monde))["map"] == "assets/rpg-map.tmx":
        for source in ["assets/rpg-map.tmx", *java.jeux_de_tuiles]:
            noter(source, monde, "importé avec la carte")

    # Données : fichiers lus par le convertisseur, qui échoue si un champ n'est ni repris ni écarté.
    lus = re.findall(r'^\w+ = "(assets/[^"]+)"', texte(unity.arbre, "unity/tools/data/convertir.py"), re.M)
    produits = {"assets/quests.json": "quests.json", "assets/BDD/constants.json": "weapons.json"}
    for source in lus:
        noter(source, f"{UNITY}Data/{produits.get(source, 'items.json')}", "converti en données")
    noter("assets/dialogues.json", UNITY + "Data/dialogues.json", "converti en données")
    noter("assets/Player/Player.json", UNITY + "Data/animations.json", "converti en données")
    return resultat


def chaines(noeud):
    if isinstance(noeud, str):
        yield noeud
    elif isinstance(noeud, (dict, list)):
        for enfant in noeud.values() if isinstance(noeud, dict) else noeud:
            yield from chaines(enfant)


# --- Contrôle des fichiers -----------------------------------------------------

class LigneFichier(NamedTuple):
    source: str
    usage: str
    par: str
    sort: str
    cible: str
    raison: str


def controler_fichiers(java, unity, declarations, cibles=None):
    cibles, lignes, erreurs, servies = cibles or destinations(java, unity), [], [], set()
    motifs = [re.compile(fnmatch.translate(d["motif"])).match for d in declarations]
    for source in java.ressources:
        usage, par = java.usages.get(source, (INUTILISE, ""))
        existe, cible, comment = cibles.get(source, (False, "", ""))
        if existe:
            lignes.append(LigneFichier(source, usage, par, comment, cible, ""))
            continue
        choix = [i for i, motif in enumerate(motifs) if motif(source)]
        # Une destination prévue mais absente est toujours une perte, même si le Java n'utilisait pas le fichier.
        valable = next((i for i in choix if declarations[i]["usage"] == usage), None) if not cible else None
        if valable is not None:
            servies.add(valable)
            lignes.append(LigneFichier(source, usage, par, "absent, déclaré", "", declarations[valable]["raison"]))
            continue
        lignes.append(LigneFichier(source, usage, par, "PERDU", cible, ""))
        detail = f"{cible} manque" if cible else "aucune destination ni raison déclarée"
        if choix and not cible:
            detail += f" ; déclaré « {declarations[choix[0]]['usage']} » ({declarations[choix[0]]['motif']}), ce qui est faux"
        erreurs.append(f"fichier perdu : {source} [{usage}{', ' + par if par else ''}] : {detail}")
    for i, declaration in enumerate(declarations):
        if i not in servies:
            erreurs.append(f"déclaration de fichier sans objet : {declaration['motif']} [{declaration['usage']}]")
    return lignes, erreurs


# --- Contrôle des textes -------------------------------------------------------

class LigneTexte(NamedTuple):
    source: str
    texte: str
    sort: str
    unity: str
    ou: str
    raison: str
    statut: str


JAMAIS = "jamais affiché"

# Écran Java -> emplacements Unity où ses textes doivent se retrouver.
MENUS = ("Content/UI/Menus/", "Runtime/UI/Menus/")
BOUTIQUE = ("Content/UI/Shop/", "Runtime/UI/Shop/", "Runtime/UI/Inventory/")
ECRANS = {
    "quest/Quest.java": ("Content/UI/Quests/QuestBoard.uxml", "Runtime/UI/Quests/"),
    "quest/QuestPlayer.java": ("Content/UI/Quests/QuestJournal.uxml", "Runtime/UI/Quests/"),
    "entity/player/Inventory/Inventory.java": ("Content/UI/Inventory/", "Runtime/UI/Inventory/"),
    "shop/Shop.java": BOUTIQUE,
    "shop/Vente.java": BOUTIQUE,
    "screen/MainMenuScreen.java": MENUS,
    "screen/PauseScreen.java": MENUS,
    "DialogueManager.java": ("Content/UI/Dialogue/", "Runtime/UI/Dialogue/"),
    "debug/DebugRenderer.java": ("Runtime/Diagnostics/",),
}
REPERE = "Runtime/UI/Common/WindowText.cs"  # écrit « -> » devant la ligne choisie, pour les écrans qui l'appellent
REPONSES = "Runtime/UI/Dialogue/DialogueView.cs"  # écrit les réponses possibles à la suite de la question
# Clés, constantes, chemins et ponctuation JSON : jamais du texte lisible. Aucun des autres littéraux n'est écarté d'office.
TECHNIQUE = re.compile(r"[a-z0-9_.%/=-]*|[a-z]+([A-Z][a-z]*)+|[A-Z0-9_]+|[ \n]*|.*\.(png|mp3|json|tmx|ttf|dat)"
                       r"|Item-\w+|[\w/]*/[\w/]*|com\.empire\.[\w.]+|\{\"\w+\":|\}")
JOURNAL = re.compile(r"System\s*\.\s*(out|err)|Exception\s*\(")

TOUCHES = {
    "ALT_LEFT": "leftAlt", "SHIFT_LEFT": "leftShift", "SHIFT_RIGHT": "rightShift", "NUM_1": "1", "NUM_2": "2",
    "NUM_3": "3", "UP": "upArrow", "DOWN": "downArrow", "LEFT": "leftArrow", "RIGHT": "rightArrow",
    "Buttons.LEFT": "leftButton", "Buttons.RIGHT": "rightButton",
}


class ControleTextes:
    def __init__(self, java, unity, declarations):
        self.java, self.unity, self.declarations = java, unity, declarations
        self.lignes, self.erreurs, self.servies = [], [], set()
        inventaire = texte(unity.arbre, INVENTAIRE) if INVENTAIRE in unity.arbre.blobs else ""
        self.choix = dict(re.findall(r"\*\*(CHOIX-\d+)\*\* \((validé|à valider|refusé)\)", inventaire))

    def _statut(self, declaration):
        """Vide pour un écart acquis : jamais affiché, bug, point de l'inventaire ou choix validé."""
        numeros = re.findall(r"[A-Z]+-\d+", declaration["raison"])
        if not numeros:
            return "" if declaration["sort"] == JAMAIS else "sans numéro"
        attente = [n for n in numeros if n.startswith("CHOIX-") and self.choix.get(n) != "validé"]
        return ", ".join(f"{n} {self.choix.get(n, 'inconnu')}" for n in attente)

    def controler(self):
        self._code()
        self._dialogues()
        self._quetes()
        self._objets()
        self._monstres()
        self._zones()
        self._touches()
        for i, declaration in enumerate(self.declarations):
            if i not in self.servies:
                self.erreurs.append(f"déclaration de texte sans objet : {declaration['source']} « {declaration['texte']} »")
        return self.lignes, self.erreurs

    def _comparer(self, source, avant, apres, ou):
        """apres : texte Unity correspondant, ou None s'il n'y en a pas."""
        if apres == avant:
            self.lignes.append(LigneTexte(source, avant, "identique", apres, ou, "", ""))
            return
        for i, d in enumerate(self.declarations):
            if d["texte"] == avant and fnmatch.fnmatchcase(source.rsplit(":", 1)[0], d["source"]) and self._tient(d, apres, ou):
                self.servies.add(i)
                devenu = apres if d.get("unity") == "*" else d.get("unity", "")
                statut = self._statut(d)
                self.lignes.append(LigneTexte(source, avant, d["sort"], devenu, d.get("dans", ou), d["raison"], statut))
                if "refusé" in statut:
                    self.erreurs.append(f"écart refusé : {source} « {avant} », {statut}")
                return
        self.lignes.append(LigneTexte(source, avant, "PERDU", apres or "", ou, "", ""))
        self.erreurs.append(f"texte perdu : {source} « {avant} »" + (f", devenu « {apres} » dans {ou}" if apres else ""))

    def _tient(self, declaration, apres, ou):
        """Un texte déclaré modifié doit exister dans Unity sous la forme déclarée ; « * » accepte tout autre texte."""
        if declaration["sort"] != "modifié":
            return apres is None
        if "dans" in declaration:
            return declaration["unity"].strip(" ") in self.unity.textes_affiches([declaration["dans"]])
        return bool(apres) and declaration["unity"] in (apres, "*")

    def _code(self):
        """Toutes les chaînes du code : retrouvées dans l'écran correspondant, déclarées, ou manifestement techniques."""
        ailleurs = {f"{CODE}entity/mob/{c}.java" for c in MONSTRES} | {LANCEUR + "StartupHelper.java"}
        noms_des_pnj = self.java.pnj
        for chemin, chaines_du_fichier in self.java.litteraux.items():
            if chemin in ailleurs:
                continue  # monstres comparés aux données, plus bas ; StartupHelper relance Java sous macOS
            court = chemin.replace(CODE, "").replace(LANCEUR, "lwjgl3/")
            affiches = self._affiches(ECRANS[court]) if court in ECRANS else {}
            if chemin == LANCEUR + "Lwjgl3Launcher.java":  # titre de la fenêtre
                reglages = "unity/ProjectSettings/ProjectSettings.asset"
                affiches = {re.search(r"productName: (.*)", texte(self.unity.arbre, reglages)).group(1).strip(): reglages}
            vus = set()
            for chaine in chaines_du_fichier:
                if TECHNIQUE.fullmatch(chaine.valeur) or JOURNAL.search(chaine.instruction) or chaine.valeur in vus:
                    continue
                if court == "Main.java" and chaine.valeur in noms_des_pnj:
                    continue
                vus.add(chaine.valeur)
                net = chaine.valeur.strip(" ")
                trouve = net in affiches
                self._comparer(f"{court}:{chaine.ligne}", chaine.valeur, chaine.valeur if trouve else None, affiches.get(net, ""))

    def _affiches(self, chemins):
        emplacements = tuple(UNITY + c for c in chemins)
        marque = any("WindowText.Mark(" in texte(self.unity.arbre, c) for c in self.unity.arbre.blobs
                     if c.endswith(".cs") and c.startswith(emplacements))
        return self.unity.textes_affiches((*chemins, REPERE) if marque else chemins)

    def _dialogues(self):
        pnj = {n["image"]: n for n in self.unity.json("npcs.json")["npcs"]}
        reponses = next((t for t in self.unity.textes_affiches((REPONSES,)) if "= Oui" in t), "")
        parle = {}
        for dialogue in self.unity.json("dialogues.json")["dialogues"]:
            parle.setdefault(dialogue["npcId"], []).extend(
                f"{ligne['text']} {reponses}" if ligne.get("choice") else ligne["text"] for ligne in dialogue["lines"])
        images = self.java.pnj
        for nom, image in images.items():
            self._comparer("Main.java:initializePNJ", nom, pnj.get(image, {}).get("displayName"), "Data/npcs.json")
        for nom, repliques in self.java.dialogues.items():
            dites = parle.get(pnj.get(images.get(nom), {}).get("id"), [])
            reste = [r for r in dites if r not in repliques]
            rang = -1
            for i, replique in enumerate(repliques, 1):
                present = replique if replique in dites else next((r for r in reste if commun(r, replique)), None)
                self._comparer(f"dialogues.json/{nom}:{i}", replique, present, "Data/dialogues.json")
                if present and dites.index(present) <= rang:
                    self.erreurs.append(f"réplique déplacée : dialogues.json/{nom}, n° {i}")
                rang = dites.index(present) if present else rang

    def _quetes(self):
        quetes = {str(q["id"]): q for q in self.unity.json("quests.json")["quests"]}
        for source in self.java.quetes:
            quete = quetes.get(source["id"], {})
            for avant, apres in (("title", "title"), ("author", "giver"), ("description", "description")):
                self._comparer(f"quests.json/{avant}:{source['id']}", source[avant], quete.get(apres), "Data/quests.json")

    def _objets(self):
        donnees = self.unity.json("items.json")
        categories = {c["id"]: c["name"] for c in donnees["categories"]}
        self.objets = {o["name"].casefold().replace("œ", "oe"): o for o in donnees["items"]}
        for fichier, objet in self.java.objets:
            self._objet(fichier, objet["name"], objet["description"], objet["type"], categories)
        for classe in MONSTRES:
            butin = dict(re.findall(r'info\.put\("Item-(\w+)", "([^"]*)"\);', self.java.sources[f"{CODE}entity/mob/{classe}.java"]))
            self._objet(f"entity/mob/{classe}.java", butin["Name"], butin["Description"], butin["Type"], categories)

    def _objet(self, source, nom, description, categorie, categories):
        # Seul nom changé au-delà des majuscules : l'anglicisme « Horned ».
        objet = self.objets.get(nom.casefold().replace("horned", "cornu"), {})
        self._comparer(f"{source}/nom:{nom}", nom, objet.get("name"), "Data/items.json")
        self._comparer(f"{source}/description:{nom}", description, objet.get("description"), "Data/items.json")
        unity = categories.get(objet.get("category"))
        # Le Java compare et affiche la catégorie sans tenir compte des majuscules.
        meme = unity and unity.casefold() == categorie.casefold()
        self._comparer(f"{source}/catégorie:{nom}", categorie, categorie if meme else unity, "Data/items.json")

    def _monstres(self):
        noms = {m["id"]: m["name"] for m in self.unity.json("monsters.json")["monsters"]}
        for classe, monstre in MONSTRES.items():
            source = self.java.sources[f"{CODE}entity/mob/{classe}.java"]
            nom = re.search(r'super\(\s*"([^"]+)"|"((?!DOWN|UP|LEFT|RIGHT)[A-Z][^"]*)"', source)
            self._comparer(f"entity/mob/{classe}.java/nom:{classe}", nom.group(1) or nom.group(2), noms.get(monstre), "Data/monsters.json")

    def _zones(self):
        """Les noms viennent de la carte : on vérifie que l'import les transmet."""
        ecrivain = "Editor/Map/Planning/MapObjectsJson.cs"
        transmet = '"zones", "zone", WriteZone' in texte(self.unity.arbre, UNITY + ecrivain)
        for i, zone in enumerate(self.java.zones, 1):
            self._comparer(f"rpg-map.tmx/zone:{i}", zone, zone if transmet else None, ecrivain)

    def _touches(self):
        commandes = texte(self.unity.arbre, UNITY + "Runtime/Input/RpgEmpire.inputactions")
        liees = {m.lower() for m in re.findall(r'"<(?:Keyboard|Mouse)>/(\w+)"', commandes)}
        for touche, fichiers in sorted(self.java.touches.items()):
            nom = touche if TOUCHES.get(touche, touche).lower() in liees else None
            if not nom:  # touche remplacée : la nouvelle doit être liée
                nom = next((d["unity"] for d in self.declarations
                            if d["texte"] == touche and d["source"].startswith("touche/") and d["unity"].lower() in liees), None)
            self._comparer(f"touche/{', '.join(sorted(fichiers))}:{touche}", touche, nom, "RpgEmpire.inputactions")


# Classe Java -> monstre dans monsters.json.
MONSTRES = {"Goblin": "goblin", "Ogre": "ogre", "Orc": "orc", "Lucas": "lucas", "Rabbit": "rabbit", "RabbitHorned": "rabbit-horned"}


def commun(a, b):
    """Vrai si les deux textes ont le même début : réplique raccourcie, prolongée, ou à la fin différente."""
    debut = len(os.path.commonprefix((a, b)))
    return debut > 10 and debut > min(len(a), len(b)) / 2


# --- Programme -----------------------------------------------------------------

def controler(java, arbre_unity, declarations):
    unity = JeuUnity(arbre_unity)
    fichiers, erreurs = controler_fichiers(java, unity, declarations["fichiers"])
    textes, erreurs_textes = ControleTextes(java, unity, declarations["textes"]).controler()
    return fichiers, textes, erreurs + erreurs_textes


def lire_java():
    return JeuJava(ArbreDisque("assets", "core/src/main/java", "lwjgl3"))


def lire_unity(refs=None):
    return ArbreRefs(refs, "unity", INVENTAIRE) if refs else ArbreDisque("unity", INVENTAIRE)


def lire_declarations():
    return json.loads(DECLARATIONS.read_text(encoding="utf-8"))


def ecrire_tableau(chemin, colonnes, lignes):
    nettes = ("\t".join(str(v).replace("\n", " ") for v in ligne) for ligne in lignes)
    chemin.write_text("\n".join(["\t".join(colonnes), *nettes]) + "\n", encoding="utf-8")


def main():
    sys.stdout.reconfigure(encoding="utf-8")
    analyseur = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    analyseur.add_argument("--refs", nargs="+", help="branches à superposer, au lieu du dossier de travail")
    analyseur.add_argument("--tableau", type=Path, metavar="DOSSIER", help="écrit fichiers.tsv et textes.tsv")
    options = analyseur.parse_args()
    try:
        fichiers, textes, erreurs = controler(lire_java(), lire_unity(options.refs), lire_declarations())
    except ContenuAbsent as absence:
        print(f"ERREUR {absence}")
        return 1
    if options.tableau:
        ecrire_tableau(options.tableau / "fichiers.tsv", LigneFichier._fields, fichiers)
        ecrire_tableau(options.tableau / "textes.tsv", LigneTexte._fields, textes)
    for titre, lignes in (("Fichiers", fichiers), ("Textes", textes)):
        print(f"{titre} : {len(lignes)}, dont " + ", ".join(f"{n} {s}" for s, n in Counter(l.sort for l in lignes).most_common()))
    for ligne in textes:
        if ligne.statut:
            print(f"{ligne.statut} : {ligne.source} « {ligne.texte} » {ligne.sort}")
    for erreur in erreurs:
        print("ERREUR", erreur)
    print("Rien de perdu." if not erreurs else f"{len(erreurs)} erreur(s).")
    return 1 if erreurs else 0


if __name__ == "__main__":
    sys.exit(main())

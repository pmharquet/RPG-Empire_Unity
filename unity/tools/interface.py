"""Contrôle que l'interface ne cite que ce qui existe et ne garde aucun style mort, sans ouvrir l'éditeur.

    python unity/tools/interface.py       code de sortie 1 en cas de défaut

- noms et types cherchés en C# (Q, Require et tout assistant générique équivalent) : présents dans l'UXML de la vue ;
- classes posées ou cherchées en C#, classes des UXML, variables : définies dans une feuille que l'écran charge ;
- images, polices, feuilles et modèles cités : présents, à la casse près, avec leur .meta ;
- classes et variables définies dans une feuille : employées par le code ou par un écran qui la charge ;
- importateurs d'images (OnPreprocessTexture) : ils fixent la forme de la texture, sinon Unity peut la deviner ;
- textes affichés : écrits tels quels dans le Java, ou rangés dans textes_ajoutes.json sous le numéro du point de
  l'inventaire qui les admet. Un choix non validé et un texte rangé pour rien sont des défauts.

L'UXML d'une vue est celui que son composant lui donne : BootstrapScene.cs relie les champs VisualTreeAsset aux
fichiers, et le composant passe à la vue tout le modèle ou un de ses éléments, sous lequel les noms sont alors
cherchés. À défaut, une vue de Runtime/UI/<Sujet> est rapprochée du modèle de Content/UI/<Sujet> dont le nom commence
le sien, sinon de celui qui contient le plus de ses noms. Une vue hérite des demandes de ses classes de base.

Limites : une règle à plusieurs classes n'est pas comparée à l'arbre des éléments, seulement classe par classe ; les
classes « unity- » ne sont pas vérifiées ; le contenu d'un modèle inclus par <ui:Instance> n'est pas suivi. Un texte
est cherché dans tout le Java, pas dans le seul écran d'origine ; en C#, un mot isolé tout en minuscules ou tout en
capitales passe pour un nom technique. Le sens inverse, du Java vers Unity, est celui de contenu/controler.py.
"""
import argparse
import json
import os
import posixpath
import re
import sys
from pathlib import Path
from xml.parsers import expat

from contenu.controler import INVENTAIRE, JOURNAL, TECHNIQUE, litteraux

PROJET = Path(__file__).resolve().parents[1]
CODE = "Assets/RpgEmpire/Runtime/UI/"
CONTENU = "Assets/RpgEmpire/Content/UI/"
PREFIXE = "rpg-"

NOMS = "Noms cherchés en C# et absents"
CLASSES = "Classes absentes des feuilles chargées"
VARIABLES = "Variables non définies"
FICHIERS = "Fichiers cités et absents"
INUTILES = "Styles définis et jamais employés"
IMPORTATEURS = "Importateurs d'images sans forme de texture"
TEXTES = "Textes absents du Java et sans numéro valable"

JAVA = "core/src/main/java"
AJOUTS = "unity/tools/textes_ajoutes.json"
# Noms des touches : seuls textes affichés écrits hors de l'interface.
TOUCHES = "Assets/RpgEmpire/Runtime/Input/BindingLabels.cs"
# Tables de largeurs de caractères, pas des textes.
LARGEURS = CODE + "Common/WindowText.cs"

COMMENTAIRE_OU_TEXTE = re.compile(r'//[^\n]*|/\*.*?\*/|@"(?:""|[^"])*"|"(?:\\.|[^"\\\n])*"', re.DOTALL)
COMMENTAIRE_USS = re.compile(r"/\*.*?\*/", re.DOTALL)
TEXTE = re.compile(r'(\$?)"((?:\\.|[^"\\\n])*)"')
CONSTANTE = re.compile(r'\bconst\s+string\s+(\w+)\s*=\s*(?:(\w+)\s*\+\s*)?"([^"]*)"')
CLASSE_CS = re.compile(
    r"((?:\b(?:public|internal|private|protected|abstract|sealed|static|partial)\s+)*)"
    r"\bclass\s+(\w+)(?:<[^>]*>)?(?:\s*:\s*(\w+))?")
ASSISTANT = re.compile(r"\bT\??\s+(\w+)<T>\([^)]*\)\s*where\s+T\s*:\s*VisualElement")
CLASSE_AJOUTEE = re.compile(r'\b(?:AddToClassList|EnableInClassList|ToggleInClassList)\(\s*("[^"]*"|\w+)')
CLASSE_CHERCHEE = re.compile(
    r'\b(?:Q|Query)(?:<\w+>)?\(\s*(?:(?:null|"[^"]*")\s*,\s*(?:className:\s*)?|className:\s*)("[^"]*"|\w+)')
CONCATENATION = re.compile(r'\b(\w+)\s*\+\s*"([^"]+)"')
CHAMP_RELIE = re.compile(r'\(\s*typeof\((\w+)\)\s*,\s*"(\w+)"\s*\)\s*\]\s*=\s*(?:(\w+)\s*\+\s*)?"([^"]+\.uxml)"')
AFFECTATION = re.compile(r"\b(\w+)\s*=(?![=>])\s*([^;]+);")
CONSTRUCTION = re.compile(r"\bnew\s+(\w+)\(")
JAMAIS_AFFICHE = re.compile(r"Exception\s*\(|\bDebug\s*\.|\bnew\s+Regex\s*\(|\bname\s*[:=]\s*$|\bcase\s*$")
CLASSE_OU_FICHIER = re.compile(rf"{PREFIXE}.*|[\w./-]+\.[a-z]{{3,5}}|-rpg\w+")
SUITE = re.compile(r'"\s*\+\s*$')
INSERTION = re.compile(r"\{[^{}]*\}")
BALISE = re.compile(r"</?[a-z]+(?:=[^<>]*)?>")
POINT = re.compile(r"\*\*([A-Z]+-\d+)\*\*(?: \(([^)]*)\))?")

CLASSE_USS = re.compile(r"\.(-?[A-Za-z_][\w-]*)")
CITATION_USS = re.compile(r"""\b(url|resource)\(\s*["']?([^"')]+)["']?\s*\)""")
IMPORT_USS = re.compile(r"""@import\s+url\(\s*["']?([^"')]+)""")
VARIABLE_POSEE = re.compile(r"(?<![\w-])(--[\w-]+)\s*:")
VARIABLE_LUE = re.compile(r"var\(\s*(--[\w-]+)\s*([,)])")


def lire(projet, chemin):
    return (projet / chemin).read_text(encoding="utf-8-sig")


def lister(projet):
    """Chemins « Assets/… » de tous les fichiers, à la casse exacte."""
    return {
        (Path(dossier) / nom).relative_to(projet).as_posix()
        for dossier, _, noms in os.walk(projet / "Assets") for nom in noms}


def effacer(motif, texte, garder=lambda trouve: False):
    """Remplace ce que trouve le motif par des espaces : positions et lignes ne bougent pas."""
    return motif.sub(lambda m: m[0] if garder(m[0]) else re.sub(r"[^\n]", " ", m[0]), texte)


def numero(texte, position):
    return texte.count("\n", 0, position) + 1


def sujet(chemin, racine):
    """« Hud » pour Runtime/UI/Hud/HudView.cs, vide pour un fichier posé à la racine."""
    reste = chemin[len(racine):]
    return reste.split("/")[0] if "/" in reste else ""


def resoudre(citation, source):
    """Rend le chemin « Assets/… » d'une citation, ou None pour une ressource intégrée à Unity."""
    citation = re.split(r"[?#]", citation)[0]
    if citation.startswith("project://database/"):
        return citation[len("project://database/"):]
    if "://" in citation:
        return None
    if citation.startswith("/"):
        return citation[1:]
    return posixpath.normpath(posixpath.join(posixpath.dirname(source), citation))


def lire_constantes(texte):
    constantes = {}
    for nom, debut, suite in CONSTANTE.findall(texte):
        constantes[nom] = constantes.get(debut, "") + suite
    return constantes


def premier_argument(texte, debut):
    """Premier argument d'un appel dont la parenthèse s'ouvre juste avant debut."""
    profondeur = 0
    for i in range(debut, len(texte)):
        if texte[i] in "([{":
            profondeur += 1
        elif texte[i] in ")]}" and profondeur:
            profondeur -= 1
        elif texte[i] in "),":
            if not profondeur:
                return texte[debut:i]
    return ""


class Feuille:
    """Classes et variables gardent la ligne de leur première définition."""

    def __init__(self, chemin, texte):
        texte = effacer(COMMENTAIRE_USS, texte)
        self.citations = [(m[1], m[2].strip(), numero(texte, m.start())) for m in CITATION_USS.finditer(texte)]
        self.imports = [resoudre(c, chemin) for c in IMPORT_USS.findall(texte)]
        selecteurs = effacer(re.compile(r"@import[^;]*;|\{[^}]*\}"), texte)
        self.classes, self.variables = {}, {}
        for m in CLASSE_USS.finditer(selecteurs):
            self.classes.setdefault(m[1], numero(texte, m.start()))
        for m in VARIABLE_POSEE.finditer(texte):
            self.variables.setdefault(m[1], numero(texte, m.start()))
        self.variables_lues = {m[1] for m in VARIABLE_LUE.finditer(texte)}
        self.variables_exigees = [
            (m[1], numero(texte, m.start())) for m in VARIABLE_LUE.finditer(texte) if m[2] == ")"]


class Element:
    def __init__(self, balise, attributs, ligne):
        self.balise, self.attributs, self.ligne = balise, attributs, ligne
        self.nom = attributs.get("name")
        self.enfants = []

    def parcourir(self):
        """L'élément puis ses descendants : Q cherche aussi dans l'élément lui-même."""
        yield self
        for enfant in self.enfants:
            yield from enfant.parcourir()

    def trouver(self, nom, genre):
        return next((e for e in self.parcourir() if e.nom == nom and e.est_un(genre)), None)

    def est_un(self, genre):
        return (genre in ("VisualElement", "BindableElement", self.balise)
                or genre == "TextElement" and self.balise in ("Label", "Button"))


def lire_uxml(chemin, texte):
    racine = Element("", {}, 0)
    pile = [racine]
    analyseur = expat.ParserCreate()

    def ouvrir(balise, attributs):
        pile.append(Element(re.split(r"[:.]", balise)[-1], attributs, analyseur.CurrentLineNumber))
        pile[-2].enfants.append(pile[-1])

    analyseur.StartElementHandler = ouvrir
    analyseur.EndElementHandler = lambda balise: pile.pop()
    try:
        analyseur.Parse(texte, True)
    except expat.ExpatError as erreur:
        raise SystemExit(f"{chemin}:{erreur.lineno} : UXML illisible, {erreur}") from None
    return racine


class Modele:
    def __init__(self, chemin, texte):
        self.nom = posixpath.basename(chemin)[:-len(".uxml")]
        self.racine = lire_uxml(chemin, texte)
        self.classes, self.citations, self.feuilles, self.variables_lues = [], [], [], set()
        for element in self.racine.parcourir():
            attributs = element.attributs
            if element.balise in ("Style", "Template"):
                if attributs.get("src"):
                    self.citations.append(("url", attributs["src"], element.ligne))
                    if element.balise == "Style":
                        self.feuilles.append(resoudre(attributs["src"], chemin))
                if attributs.get("path"):
                    self.citations.append(("resource", attributs["path"], element.ligne))
                continue
            style = attributs.get("style", "")
            self.classes += [(classe, element.ligne) for classe in attributs.get("class", "").split()]
            self.citations += [(genre, cible, element.ligne) for genre, cible in CITATION_USS.findall(style)]
            self.variables_lues |= {variable for variable, _ in VARIABLE_LUE.findall(style)}

    def compter(self, demandes):
        return sum(self.racine.trouver(d.nom, d.genre) is not None for d in demandes)


class Demande:
    def __init__(self, nom, genre, chemin, ligne):
        self.nom, self.genre, self.chemin, self.ligne = nom, genre, chemin, ligne


class Vue:
    """Demandes d'un fichier C#, rattachées à sa première classe."""

    def __init__(self, chemin, texte, assistants):
        self.texte = texte = effacer(COMMENTAIRE_OU_TEXTE, texte, lambda trouve: not trouve.startswith("/"))
        self.constantes = lire_constantes(texte)
        classe = CLASSE_CS.search(texte)
        self.est_abstraite = bool(classe and "abstract" in classe[1])
        self.classe = classe[2] if classe else None
        self.base = classe[3] if classe else None

        appel = (
            rf'\b(?:{"|".join(sorted(assistants))})(?:<\s*(\w+)\s*>)?'
            r'\(\s*(?:(?!null\b)[\w.]+\s*,\s*)?(?:name:\s*)?("[^"]*"|\w+)\s*[,)]')
        self.demandes = [
            Demande(self.valeur(m[2]), m[1] or "VisualElement", chemin, numero(texte, m.start()))
            for m in re.finditer(appel, texte) if m[1] != "T" and self.valeur(m[2])]

        # Classe : (fichier, ligne) de sa première citation.
        self.classes, self.classes_cherchees = {}, {}
        for m in CLASSE_CHERCHEE.finditer(texte):
            self.classes_cherchees.setdefault(self.valeur(m[1]), (chemin, numero(texte, m.start())))
        for m in CLASSE_AJOUTEE.finditer(texte):
            self.classes.setdefault(self.valeur(m[1]), (chemin, numero(texte, m.start())))
        for m in TEXTE.finditer(texte):
            cite = m[2].split("{")[0] if m[1] else m[2]
            if cite.startswith(PREFIXE) and cite not in self.classes_cherchees:
                self.classes.setdefault(cite, (chemin, numero(texte, m.start())))
        self.classes.pop(None, None)
        self.classes_cherchees.pop(None, None)

        self.chemins = [
            (m[2], numero(texte, m.start())) for m in TEXTE.finditer(texte)
            if m[2].startswith("Assets/") and not m[2].endswith("/")]
        self.chemins += [
            (self.constantes[m[1]] + m[2], numero(texte, m.start())) for m in CONCATENATION.finditer(texte)
            if self.constantes.get(m[1], "").startswith("Assets/")]

    def valeur(self, argument):
        return argument[1:-1] if argument.startswith('"') else self.constantes.get(argument)


def classe_existe(classe, connues):
    """Une classe finissant par un tiret est un préfixe, complété à l'exécution."""
    if classe.startswith("unity-"):
        return True
    return any(c.startswith(classe) for c in connues) if classe.endswith("-") else classe in connues


def classe_employee(classe, posees):
    return classe in posees or any(p.endswith("-") and classe.startswith(p) for p in posees)


def lire_textes(source):
    """Groupes de chaînes collées par « + », sans les journaux ni les erreurs : (ligne, instruction, chaînes)."""
    groupes = []
    for chaine in litteraux(source):
        if groupes and SUITE.search(chaine.instruction):
            groupes[-1][2].append(chaine.valeur)
        else:
            groupes.append((chaine.ligne, chaine.instruction, [chaine.valeur]))
    return [g for g in groupes if not JOURNAL.search(g[1]) and not JAMAIS_AFFICHE.search(g[1])]


class Reference:
    """Ce qu'un texte affiché peut être : un texte du Java, ou un ajout rangé sous un point de l'inventaire."""

    def __init__(self, depot):
        self.java = set()
        for source in (depot / JAVA).rglob("*.java"):
            for _, _, chaines in lire_textes(source.read_text(encoding="utf-8")):
                self.java |= {texte.strip() for texte in (*chaines, "".join(chaines))}
        self.points = dict(POINT.findall((depot / INVENTAIRE).read_text(encoding="utf-8")))
        self.source = (depot / AJOUTS).read_text(encoding="utf-8")
        self.ajouts = json.loads(self.source)

    def est_du_java(self, texte):
        """Les valeurs insérées séparent des morceaux, à trouver un par un ou dans une même chaîne du Java."""
        morceaux = [m.strip() for m in INSERTION.split(texte)]
        if all(m in self.java for m in morceaux if m):
            return True
        motif = re.compile(".+".join(map(re.escape, INSERTION.split(texte.strip()))), re.DOTALL)
        return len(morceaux) > 1 and any(motif.fullmatch(java) for java in self.java)

    def refus(self, point):
        """Pourquoi ce point n'admet aucun texte, ou None."""
        if point not in self.points:
            return "absent de l'inventaire"
        etat = self.points[point]
        return etat or "sans état" if point.startswith("CHOIX-") and etat != "validé" else None

    def ligne(self, valeur):
        return numero(self.source, self.source.index(json.dumps(valeur, ensure_ascii=False)))


class Interface:
    """Sans référence, les textes ne sont pas contrôlés."""

    def __init__(self, projet, reference=None):
        self.projet, self.reference = projet, reference
        self.fichiers = lister(projet)
        par_type = {
            extension: sorted(f for f in self.fichiers if f.startswith(racine) and f.endswith(extension))
            for extension, racine in ((".cs", CODE), (".uss", CONTENU), (".tss", CONTENU), (".uxml", CONTENU))}
        self.defauts = {titre: set() for titre in (NOMS, CLASSES, VARIABLES, FICHIERS, INUTILES, IMPORTATEURS, TEXTES)}

        self.feuilles = {f: Feuille(f, lire(projet, f)) for f in par_type[".uss"] + par_type[".tss"]}
        self.modeles = {f: Modele(f, lire(projet, f)) for f in par_type[".uxml"]}
        textes = {f: lire(projet, f) for f in par_type[".cs"]}
        self.assistants = {"Q", "Query"} | {a for texte in textes.values() for a in ASSISTANT.findall(texte)}
        self.vues = {f: Vue(f, texte, self.assistants) for f, texte in textes.items()}
        self.vues_par_classe = {v.classe: v for v in self.vues.values() if v.classe}
        self.theme = self.charger(par_type[".tss"])

        self.code_editeur = {
            f: effacer(COMMENTAIRE_OU_TEXTE, lire(projet, f), lambda trouve: not trouve.startswith("/"))
            for f in sorted(self.fichiers) if f.endswith(".cs") and "/Editor/" in f}
        self.champs = self.lire_champs_relies()
        self.liens, self.deja_signalees = {}, set()
        for vue in self.vues.values():
            if vue.classe in self.champs:
                self.suivre(vue, self.champs[vue.classe])

    def signaler(self, titre, chemin, ligne, detail):
        self.defauts[titre].add((chemin, ligne, detail))

    def signaler_nom(self, demande, modele, element):
        sous = f", sous « {element.nom} »" if element.nom else ""
        self.signaler(
            NOMS, demande.chemin, demande.ligne, f"« {demande.nom} » ({demande.genre}) dans {modele.nom}.uxml{sous}")

    def charger(self, chemins):
        """Feuilles citées et celles qu'elles importent."""
        chargees, a_voir = set(), list(chemins)
        while a_voir:
            chemin = a_voir.pop()
            if chemin in self.feuilles and chemin not in chargees:
                chargees.add(chemin)
                a_voir += self.feuilles[chemin].imports
        return chargees

    def feuilles_de(self, modele):
        return self.theme | self.charger(modele.feuilles)

    def classes_de(self, feuilles):
        return {classe for f in feuilles for classe in self.feuilles[f].classes}

    def lignee(self, vue):
        lignee = []
        while vue and vue not in lignee:
            lignee.append(vue)
            vue = self.vues_par_classe.get(vue.base)
        return lignee

    # --- Lien entre un composant, ses modèles et ses vues ---

    def lire_champs_relies(self):
        """Rend {composant : {champ : modèle}}, d'après le code qui remplit la scène."""
        champs = {}
        for chemin, texte in self.code_editeur.items():
            constantes = lire_constantes(texte)
            for m in CHAMP_RELIE.finditer(texte):
                cible = constantes.get(m[3], "") + m[4]
                if cible in self.modeles:
                    champs.setdefault(m[1], {})[m[2]] = self.modeles[cible]
                else:
                    self.signaler(FICHIERS, chemin, numero(texte, m.start()), cible)
        return champs

    def suivre(self, composant, champs):
        """Suit dans l'ordre du texte les modèles et leurs éléments, jusqu'aux vues qui les reçoivent."""
        connus = {champ: (modele, modele.racine) for champ, modele in champs.items()}
        texte = composant.texte
        demande = rf'^(.+)\.(?:{"|".join(sorted(self.assistants))})<\s*(\w+)\s*>\(\s*("[^"]*"|\w+)\s*\)$'

        def evaluer(expression):
            expression = expression.strip()
            if expression in connus:
                return connus[expression]
            cherche = re.match(demande, expression, re.DOTALL)
            if cherche:
                origine, nom = evaluer(cherche[1]), composant.valeur(cherche[3])
                demandes = [d for d in composant.demandes if (d.nom, d.genre) == (nom, cherche[2])]
                if not origine or not demandes:
                    return None
                element = origine[1].trouver(nom, cherche[2])
                if not element:
                    self.signaler_nom(demandes[0], *origine)
                    self.deja_signalees.add(demandes[0])
                return element and (origine[0], element)
            appel = re.match(r"^[\w.]+\(", expression)
            return evaluer(premier_argument(expression, appel.end())) if appel else None

        etapes = [(m.start(), m) for motif in (AFFECTATION, CONSTRUCTION) for m in motif.finditer(texte)]
        for _, m in sorted(etapes, key=lambda etape: etape[0]):
            est_construction = m.re is CONSTRUCTION
            valeur = evaluer(premier_argument(texte, m.end()) if est_construction else m[2])
            if valeur and est_construction:
                self.liens.setdefault(m[1], []).append(valeur)
            elif valeur:
                connus[m[1]] = valeur

    def trouver_origines(self, chemin, vue, demandes):
        """Rend les [(modèle, élément)] où la vue cherche ses noms."""
        if vue.classe in self.liens:
            return self.liens[vue.classe]
        modeles = [m for f, m in self.modeles.items() if sujet(f, CONTENU) == sujet(chemin, CODE)]
        modeles = [m for m in modeles if vue.classe and vue.classe.startswith(m.nom)] or modeles
        if not modeles:
            return []
        modele = max(modeles, key=lambda m: (m.compter(demandes), len(m.nom)))
        return [(modele, modele.racine)]

    # --- Contrôles ---

    def verifier(self):
        for chemin, vue in self.vues.items():
            self.verifier_vue(chemin, vue)
        self.verifier_modeles()
        self.verifier_feuilles()
        self.verifier_emplois()
        self.verifier_importateurs()
        if self.reference:
            self.verifier_textes()
        return {titre: [f"{c}:{ligne} : {detail}" for c, ligne, detail in sorted(lignes)]
                for titre, lignes in self.defauts.items()}

    def verifier_vue(self, chemin, vue):
        for cite, ligne in vue.chemins:
            if cite not in self.fichiers:
                self.signaler(FICHIERS, chemin, ligne, cite)

        a_des_heritieres = any(vue in self.lignee(v)[1:] for v in self.vues.values())
        if vue.est_abstraite and a_des_heritieres:
            return

        lignee = self.lignee(vue)
        demandes = [d for v in lignee for d in v.demandes]
        modeles = [m for f, m in self.modeles.items() if sujet(f, CONTENU) == sujet(chemin, CODE)]
        if vue.classe in self.champs:
            modeles = list(self.champs[vue.classe].values())
            for d in demandes:
                if d not in self.deja_signalees and not any(m.racine.trouver(d.nom, d.genre) for m in modeles):
                    self.signaler_nom(d, modeles[0], modeles[0].racine)
        elif demandes or vue.classe in self.liens:
            origines = self.trouver_origines(chemin, vue, demandes)
            if not origines:
                self.signaler(NOMS, chemin, demandes[0].ligne, "aucun modèle UXML pour ce sujet")
                return
            for modele, element in origines:
                for d in demandes:
                    if not element.trouver(d.nom, d.genre):
                        self.signaler_nom(d, modele, element)
            modeles = [modele for modele, _ in origines]

        connues = self.classes_de(self.theme.union(*(self.feuilles_de(m) for m in modeles)))
        posees = {c for m in self.modeles.values() for c, _ in m.classes}.union(*(v.classes for v in self.vues.values()))
        for v in lignee:
            for classe, endroit in v.classes.items():
                if not classe_existe(classe, connues):
                    self.signaler(CLASSES, *endroit, classe)
            for classe, endroit in v.classes_cherchees.items():
                if not classe_existe(classe, posees):
                    self.signaler(CLASSES, *endroit, f"{classe}, cherchée mais posée nulle part")

    def verifier_modeles(self):
        cherchees = {c for v in self.vues.values() for c in v.classes_cherchees}
        for chemin, modele in self.modeles.items():
            connues = self.classes_de(self.feuilles_de(modele)) | cherchees
            for classe, ligne in modele.classes:
                if not classe_existe(classe, connues):
                    self.signaler(CLASSES, chemin, ligne, classe)
            self.verifier_citations(chemin, modele.citations)

    def verifier_feuilles(self):
        for ensemble in [self.theme, *(self.feuilles_de(m) for m in self.modeles.values())]:
            definies = {variable for f in ensemble for variable in self.feuilles[f].variables}
            for chemin in ensemble:
                for variable, ligne in self.feuilles[chemin].variables_exigees:
                    if variable not in definies and not variable.startswith("--unity-"):
                        self.signaler(VARIABLES, chemin, ligne, variable)
        for chemin, feuille in self.feuilles.items():
            self.verifier_citations(chemin, feuille.citations)

    def verifier_citations(self, chemin, citations):
        for genre, citation, ligne in citations:
            if genre == "resource":
                motif = re.compile(rf"(^|/)Resources/{re.escape(citation)}(\.\w+)?$")
                cible = next((f for f in self.fichiers if motif.search(f) and not f.endswith(".meta")), "")
            else:
                cible = resoudre(citation, chemin)
            if cible is None:
                continue
            if cible not in self.fichiers:
                self.signaler(FICHIERS, chemin, ligne, citation)
            elif cible + ".meta" not in self.fichiers:
                self.signaler(FICHIERS, chemin, ligne, f"{citation}, sans son .meta")

    def verifier_emplois(self):
        code = {c for v in self.vues.values() for c in (*v.classes, *v.classes_cherchees)}
        lues = {variable for f in (*self.feuilles.values(), *self.modeles.values()) for variable in f.variables_lues}
        lues |= {m[2] for v in self.vues.values() for m in TEXTE.finditer(v.texte)}
        for chemin, feuille in self.feuilles.items():
            ecrans = [m for m in self.modeles.values() if chemin in self.feuilles_de(m)]
            if not ecrans:
                self.signaler(INUTILES, chemin, 1, "feuille chargée par aucun écran")
                continue
            posees = code | {classe for m in ecrans for classe, _ in m.classes}
            for classe, ligne in feuille.classes.items():
                if not classe.startswith("unity-") and not classe_employee(classe, posees):
                    self.signaler(INUTILES, chemin, ligne, f".{classe}")
            for variable, ligne in feuille.variables.items():
                if variable not in lues and not variable.startswith("--unity-"):
                    self.signaler(INUTILES, chemin, ligne, variable)

    def verifier_importateurs(self):
        for chemin, texte in self.code_editeur.items():
            texte = effacer(COMMENTAIRE_OU_TEXTE, texte)
            methode = re.search(r"\bvoid\s+OnPreprocessTexture\s*\(", texte)
            if methode and not re.search(r"\btextureShape\s*=(?!=)", texte):
                self.signaler(
                    IMPORTATEURS, chemin, numero(texte, methode.start()), "OnPreprocessTexture ne fixe pas textureShape")


    def textes_affiches(self):
        for chemin, modele in self.modeles.items():
            for element in modele.racine.parcourir():
                for attribut in ("text", "label", "placeholder-text"):
                    yield chemin, element.ligne, element.attributs.get(attribut, "")
        for chemin in sorted((self.vues.keys() | {TOUCHES}) & self.fichiers - {LARGEURS}):
            for ligne, _, chaines in lire_textes(lire(self.projet, chemin)):
                texte = "".join(chaines)
                if not TECHNIQUE.fullmatch(texte) and not CLASSE_OU_FICHIER.fullmatch(texte):
                    yield chemin, ligne, BALISE.sub("", texte)

    def verifier_textes(self):
        admis = {texte for textes in self.reference.ajouts.values() for texte in textes}
        employes = set()
        for chemin, ligne, texte in self.textes_affiches():
            if self.reference.est_du_java(texte):
                continue
            employes.add(texte)
            if texte not in admis:
                self.signaler(TEXTES, chemin, ligne, f"« {texte} »")
        for point, textes in self.reference.ajouts.items():
            refus = self.reference.refus(point)
            if refus:
                self.signaler(TEXTES, AJOUTS, self.reference.ligne(point), f"{point} {refus}")
            for texte in textes:
                if texte not in employes:
                    self.signaler(TEXTES, AJOUTS, self.reference.ligne(texte), f"« {texte} » rangé pour rien")


def main(arguments=None):
    analyseur = argparse.ArgumentParser(description="Contrôle noms, classes, styles et fichiers de l'interface.")
    analyseur.add_argument("--projet", type=Path, default=PROJET, help="dossier contenant Assets")
    analyseur.add_argument(
        "--depot", type=Path, default=PROJET.parent, help="dossier du code Java, de l'inventaire et des textes ajoutés")
    options = analyseur.parse_args(arguments)
    interface = Interface(options.projet, Reference(options.depot))
    if not interface.modeles:
        analyseur.error(f"aucun UXML sous {options.projet / CONTENU}")

    defauts = interface.verifier()
    print(f"{len(interface.vues)} fichiers C#, {len(interface.modeles)} UXML, {len(interface.feuilles)} feuilles, "
          f"{len(interface.liens.keys() & interface.vues_par_classe.keys())} vues reliées à leur UXML par le code")
    for titre, lignes in defauts.items():
        print(f"{titre} : {len(lignes)}")
        for ligne in lignes:
            print(f"  {ligne}")
    return 1 if any(defauts.values()) else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

"""Contrôle ce qui deviendrait public en poussant des branches : fichiers, historique et messages de commit.

    python unity/tools/publication.py                             la branche courante
    python unity/tools/publication.py feat/integration feat/x     ces branches
    python unity/tools/publication.py --toutes                    toutes les branches locales de travail

Compare à origin/dev (--base). Un contenu supprimé ensuite reste public dans l'historique : il est signalé aussi.
Lecture seule. Les valeurs trouvées ne sont jamais affichées. Code de sortie 1 en cas de défaut,
2 si le contrôle n'a pas pu se faire.
"""
import argparse
import getpass
import json
import re
import subprocess
import sys
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path, PurePosixPath

TAILLE_MAX = 10 * 1000 * 1000
BRANCHES_IGNOREES = re.compile(r"(dev|main)$|worktree-")

# Règles sur le texte des fichiers, des chemins et des messages de commit.
CONTENU = {
    "adresse e-mail": rb"(?<![\w.+-])(?!git@)[\w.+-]{1,64}@(?!(?:[\w-]+\.)*(?:example\.\w+|noreply\.github\.com)\b)(?:[\w-]+\.)+[A-Za-z]{2,}\b",
    "chemin personnel":
        rb"(?i)(?:\b[a-z]:|/[a-z]|/mnt/[a-z])?[\\/]+users[\\/]+(?!public\b)\w[^\\/\s\"']*[\\/]|/home/\w+/",
    "dossier temporaire": rb"(?i)appdata[\\/]+local|[\\/]scratchpad\b|\.claude[\\/]+(?:worktrees|projects)",
    "dossier de travail":
        rb"(?i)\b[a-z]:[\\/]+(?:docker|documents|desktop|bureau|downloads|projets?|projects?|repos?|dev|code)[\\/]",
    "clé privée": rb"-----BEGIN [A-Z ]*PRIVATE KEY",
    "jeton": rb"\bgh[pousr]_\w{30,}|\bgithub_pat_\w{20,}|\bglpat-[\w-]{20,}|\bnpm_\w{36}|\bAKIA[0-9A-Z]{16}\b"
             rb"|\bxox[abprs]-[\w-]{10,}|\bAIza[\w-]{35}|\bsk-[\w-]{20,}|\beyJ[\w-]{10,}\.eyJ[\w-]{10,}",
    "mot de passe": rb"(?i)(?:password|passwd|mot_?de_?passe|secret|api_?key|token)[\"']?[ \t]*[:=][ \t]*"
                    rb"[\"'][^\"'\s{}$<>]{8,}[\"']|https?://[^/\s:@\"']+:[^/\s@\"']+@"
                    rb"|(?m:^ *\w*(?:Password|Passphrase|Secret|Keypass): *[^\s'\"]\S*)",
    "licence Unity": rb"\b[A-Z]{1,2}\d?-[A-Z0-9]{4}(?:-[A-Z0-9]{4}){4}\b|<Developer[D]ata|<Serial[M]asked",
    "compte Unity": rb"(?m)^ *(?:cloudProjectId|organizationId): *[^\s'\"]\S*",
    "journal Unity": rb"(?m)^COMMAND LINE ARGUMENTS:|^\[Licensing::",
    "code d'un tiers": rb"(?i)\bcopyright\b *(?:\(c\)|\xc2\xa9|\d{4})|SPDX-License-[I]dentifier|\blicensed[ ]under\b",
}
# Seules règles assez précises pour des octets quelconques (métadonnées d'une image, d'un son…).
BINAIRES = ("chemin personnel", "dossier temporaire", "dossier de travail", "clé privée")

CHEMINS = {
    "image ou fichier de la vidéo de référence": r"(^|/)\.?reference-video(/|$)",
    "fichier généré": r"^unity/(library|temp|logs|obj|builds?|usersettings|memorycaptures|recordings)/"
                      r"|(^|/)(__pycache__|\.gradle|\.idea|\.vs|\.claude)/|(^|/)inittestscene"
                      r"|\.(pyc|class|user|suo|pdb)$|(^|/)(\.ds_store|thumbs\.db|savegame\.dat)$",
    "sortie de tests ou journal": r"(^|/)testresults?/|\.(log|trx|dmp|binlog)$|(^|/)hs_err_pid|(^|/)test-?results?[^/]*\.xml$",
    "copie de travail": r"\.(orig|rej|bak|old|swp|tmp)$|~$|(^|[/ _.-])(copie|copy|backup)([ _.-][^/]*)?$",
    "archive": r"\.(zip|7z|rar|tar|tgz|gz|unitypackage)$",
    "fichier de secrets": r"(^|/)\.env(\.[^/]*)?$|\.(pem|key|pfx|p12|jks|keystore|ulf|alf)$",
}

A_LICENCE = re.compile(
    r"\.(ttf|otf|woff2?|fnt|wav|mp3|ogg|flac|aiff?|png|jpe?g|gif|bmp|tga|psd|exr|hdr|webp|svg"
    r"|mp4|webm|mov|mkv|avi|dll|so|dylib|jar|aar|fbx|obj|blend|glb|gltf)$", re.IGNORECASE)
FICHIER_LICENCE = re.compile(r"(licen[cs]e|copying|\bofl\b)", re.IGNORECASE)

# Sons et images calculés depuis le jeu Java : fichier Unity -> ses sources, déjà publiques dans la base. Une source qui
# finit par / est un dossier. Que le contenu vienne bien de là, les --verifier des scripts de conversion le contrôlent.
ORIGINES = json.loads(Path(__file__).with_name("origines.json").read_text(encoding="utf-8"))

TITRE = re.compile(
    r"(?P<type>feat|fix|refactor|chore|docs|test|style|perf|build|ci)(?P<portee>\([\w-]+\))?!?: (?P<sujet>\S.*)")
PROVISOIRE = re.compile(r"(wip|tmp|temp)\b|(fixup|squash|amend)!|.*\b(provisoire|brouillon|à finir)\b", re.I)
ANGLAIS = re.compile(r"\b(add(s|ed)?|removed?|updated?|fix(es|ed)|the|with|and|for|from|into|when)\b", re.I)
COAUTEUR = re.compile(r"^\s*co-authored-by\s*:|generated with \[?claude", re.I | re.M)


class Defaut(Exception):
    """Contrôle impossible."""


def git(depot, *options):
    essai = subprocess.run(["git", "-C", str(depot), "-c", "core.quotePath=false", *options], capture_output=True,
                           creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    if essai.returncode != 0:
        raise Defaut(f"git {options[0]} : {essai.stderr.decode('utf-8', 'replace').strip()}")
    return essai.stdout.decode("utf-8", "replace")


class Objets:
    """Lit les fichiers de git par un seul processus."""

    def __init__(self, depot):
        self._git = subprocess.Popen(
            ["git", "-C", str(depot), "cat-file", "--batch"], stdin=subprocess.PIPE, stdout=subprocess.PIPE,
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))

    def lire(self, objet):
        self._git.stdin.write(objet.encode() + b"\n")
        self._git.stdin.flush()
        entete = self._git.stdout.readline().split()
        if len(entete) != 3:
            raise Defaut(f"objet {objet} illisible")
        contenu = self._git.stdout.read(int(entete[2]))
        self._git.stdout.read(1)
        return contenu

    def fermer(self):
        self._git.communicate()


def noms_prives(depot):
    """Noms propres à cette machine, à ne jamais écrire dans ce fichier : le compte et les projets voisins."""
    noms = {getpass.getuser(), Path.home().name}
    commun = Path(git(depot, "rev-parse", "--path-format=absolute", "--git-common-dir").strip())
    projet = commun.parent
    voisins = [d.name for d in projet.parent.iterdir() if d.is_dir() and d != projet and not d.name.startswith(".")]
    # Plus court, un nom se confondrait avec un mot courant ; il reste repéré dans les chemins.
    return {nom for nom in noms | set(voisins) if len(nom) >= 5 and nom.lower() not in projet.name.lower()}


def regles_de_contenu(prives):
    regles = {nom: re.compile(motif) for nom, motif in CONTENU.items()}
    if prives:
        mots = b"|".join(re.escape(nom.encode()) for nom in sorted(prives))
        regles["nom de compte ou d'un autre projet"] = re.compile(rb"(?i)(?<![\w-])(?:" + mots + rb")(?![\w-])")
    return regles


class Controle:
    def __init__(self, depot, base, tetes, prives=()):
        self.depot, self.base, self.tetes = depot, base, tetes
        self.regles = regles_de_contenu(prives)
        self.defauts = defaultdict(dict)
        with ThreadPoolExecutor() as groupe:
            self.arbres = dict(zip(tetes, groupe.map(self._arbre, tetes)))
            self.avances = dict(zip(tetes, groupe.map(self._avance, tetes)))
        self.arbre_base = self._arbre(base)
        self.publics = {ligne.split(" ", 1)[0] for ligne in git(depot, "rev-list", "--objects", base).splitlines()}

    def _arbre(self, reference):
        arbre = {}
        for ligne in git(self.depot, "ls-tree", "-r", reference).splitlines():
            infos, chemin = ligne.split("\t", 1)
            arbre[chemin] = infos.split()[2]
        return arbre

    def _avance(self, tete):
        return set(git(self.depot, "rev-list", tete, "--not", self.base).split())

    def signaler(self, regle, lieu, commit, chemin="", objet=None):
        presentes = [t for t, arbre in self.arbres.items() if objet is not None and arbre.get(chemin) == objet]
        # Plusieurs versions du même fichier ont le même défaut : une ligne suffit, la version actuelle d'abord.
        cle = chemin or lieu
        ancien = self.defauts[regle].get(cle)
        if ancien is None or (presentes and not ancien[2]):
            self.defauts[regle][cle] = (lieu, commit, presentes)

    def executer(self):
        self._commits()
        versions = self._versions()
        self._chemins(versions)
        self._contenus(versions)
        self._droits(versions)
        return self.defauts

    def _intervalle(self):
        return [*self.tetes, "--not", self.base]

    def _commits(self):
        connus = set(git(self.depot, "log", "--format=%ae%n%ce", self.base).split())
        journal = git(self.depot, "log", "--format=%x1e%H%x1f%ae%x1f%ce%x1f%B", *self._intervalle())
        for bloc in journal.split("\x1e")[1:]:
            commit, auteur, valideur, message = bloc.split("\x1f")
            titre = message.strip().split("\n")[0]
            lieu = f"{commit[:9]} {titre[:70]}"
            if {auteur, valideur} - connus:
                self.signaler("commit : identité absente de la base", commit[:9], commit)
            forme = TITRE.fullmatch(titre)
            if PROVISOIRE.match(titre):
                self.signaler("commit : message provisoire", lieu, commit)
            elif forme is None:
                self.signaler("commit : titre hors convention", lieu, commit)
            else:
                sujet = forme["sujet"]
                if sujet[0].isupper() or sujet.endswith("."):
                    self.signaler("commit : titre hors convention", lieu, commit)
                if ANGLAIS.search(sujet):
                    self.signaler("commit : titre en anglais", lieu, commit)
            if COAUTEUR.search(message):
                self.signaler("commit : co-auteur", lieu, commit)
            for regle, motif in self.regles.items():
                if motif.search(message.encode()):
                    self.signaler(f"message de commit : {regle}", commit[:9], commit)

    def _versions(self):
        """Chaque (chemin, objet) nouveau, avec le premier commit qui l'apporte, fusions comprises."""
        journal = git(
            self.depot, "log", "--reverse", "--topo-order", "--format=%x1e%H", "--raw", "--no-abbrev", "--no-renames",
            "--diff-merges=separate", *self._intervalle())
        versions = {}
        for bloc in journal.split("\x1e")[1:]:
            commit, *lignes = bloc.splitlines()
            for ligne in lignes:
                if not ligne.startswith(":"):
                    continue
                infos, chemin = ligne.split("\t", 1)
                _, mode, _, objet, etat = infos.split()
                if etat != "D" and mode != "160000" and self.arbre_base.get(chemin) != objet:
                    versions.setdefault((chemin, objet), commit)
        return versions

    def _chemins(self, versions):
        motifs = {regle: re.compile(motif, re.IGNORECASE) for regle, motif in CHEMINS.items()}
        for (chemin, objet), commit in versions.items():
            for regle, motif in motifs.items():
                if motif.search(chemin):
                    self.signaler(regle, chemin, commit, chemin, objet)
            for regle, motif in self.regles.items():
                if motif.search(chemin.encode()):
                    self.signaler(f"nom de fichier : {regle}", chemin, commit, chemin, objet)

    def _contenus(self, versions):
        objets = Objets(self.depot)
        try:
            for (chemin, objet), commit in versions.items():
                if objet in self.publics:
                    continue
                contenu = objets.lire(objet)
                if len(contenu) > TAILLE_MAX:
                    self.signaler("plus de 10 Mo", chemin, commit, chemin, objet)
                deja_public = objets.lire(self.arbre_base[chemin]) if chemin in self.arbre_base else b""
                self._contenu(chemin, objet, commit, contenu, set(deja_public.splitlines()))
        finally:
            objets.fermer()

    def _contenu(self, chemin, objet, commit, contenu, lignes_publiques):
        binaire = b"\0" in contenu
        if binaire:
            # Un texte en UTF-16, ou une métadonnée dans ce codage, redevient lisible sans ses octets nuls.
            contenu = contenu + b"\n" + contenu.replace(b"\0", b"")
        for regle, motif in self.regles.items():
            if binaire and regle not in BINAIRES:
                continue
            if regle == "code d'un tiers" and FICHIER_LICENCE.search(PurePosixPath(chemin).name):
                continue
            for trouve in motif.finditer(contenu):
                debut = contenu.rfind(b"\n", 0, trouve.start()) + 1
                fin = contenu.find(b"\n", trouve.start())
                if contenu[debut:fin if fin >= 0 else None].rstrip(b"\r") in lignes_publiques:
                    continue
                numero = contenu.count(b"\n", 0, trouve.start()) + 1
                lieu = chemin if binaire else f"{chemin}:{numero}"
                self.signaler(regle, lieu, commit, chemin, objet)
                break

    def _droits(self, versions):
        for (chemin, objet), commit in versions.items():
            if not A_LICENCE.search(chemin) or objet in self.publics:
                continue
            if chemin in ORIGINES:
                if not all(self._est_publique(source) for source in ORIGINES[chemin]):
                    self.signaler("droits : source déclarée absente de la base", chemin, commit, chemin, objet)
                continue
            arbres = [arbre for arbre in self.arbres.values() if arbre.get(chemin) == objet]
            if not arbres or not all(self._a_une_licence(chemin, arbre) for arbre in arbres):
                self.signaler("droits : ni origine déclarée ni licence", chemin, commit, chemin, objet)

    def _est_publique(self, source):
        return source in self.arbre_base or source.endswith("/") and any(p.startswith(source) for p in self.arbre_base)

    @staticmethod
    def _a_une_licence(chemin, arbre):
        """Vrai si le dossier contient une licence qui nomme ce fichier : Inter-Regular.ttf -> Inter-LICENSE.txt."""
        fichier = PurePosixPath(chemin)
        nom = re.split(r"[-_. ]", fichier.name)[0].lower()
        voisins = (PurePosixPath(autre) for autre in arbre if PurePosixPath(autre).parent == fichier.parent)
        return any(
            FICHIER_LICENCE.search(v.name) and v.name.lower().startswith(nom) and v.suffix != ".meta" for v in voisins)

    def _masquer(self, texte):
        for motif in self.regles.values():
            texte = motif.sub(b"***", texte.encode()).decode("utf-8", "replace")
        return texte

    def _branche(self, commit):
        """La plus courte des branches contrôlées qui contiennent le commit : en général, celle où il a été fait."""
        noms = [tete for tete in self.tetes if commit in self.avances[tete]]
        return min(noms, key=lambda tete: len(self.avances[tete]))

    def afficher(self):
        for regle in sorted(self.defauts):
            print(f"\n{regle} ({len(self.defauts[regle])})")
            for lieu, commit, presentes in sorted(self.defauts[regle].values()):
                lieu, branche = self._masquer(lieu), self._branche(commit)
                if regle.startswith(("commit", "message de commit")):
                    print(f"  {lieu}  [{branche}]")
                else:
                    etat = "présent" if presentes else "historique seulement"
                    print(f"  {lieu}  [{etat}, {commit[:9]}, {branche}]")


def branches_de_travail(depot):
    noms = git(depot, "for-each-ref", "--format=%(refname:short)", "refs/heads").split()
    ignorees = [nom for nom in noms if BRANCHES_IGNOREES.match(nom)]
    if ignorees:
        print(f"Branches ignorées : {', '.join(ignorees)}")
    if len(ignorees) == len(noms):
        raise Defaut("Aucune branche de travail à contrôler.")
    return [nom for nom in noms if nom not in ignorees]


def main(options=None):
    analyse = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    analyse.add_argument("tetes", nargs="*", default=[], help="branches à publier")
    analyse.add_argument("--toutes", action="store_true", help="toutes les branches locales sauf dev, main et worktree-*")
    analyse.add_argument("--base", default="origin/dev", help="ce qui est déjà public")
    analyse.add_argument("--depot", type=Path, default=Path(__file__).resolve().parents[2])
    choix = analyse.parse_args(options)

    try:
        tetes = choix.tetes or (branches_de_travail(choix.depot) if choix.toutes else ["HEAD"])
        controle = Controle(choix.depot, choix.base, tetes, noms_prives(choix.depot))
        defauts = controle.executer()
    except Defaut as erreur:
        print(erreur, file=sys.stderr)
        return 2

    controle.afficher()
    nombre = sum(len(lieux) for lieux in defauts.values())
    print(f"\n{nombre} défaut(s), {len(tetes)} branche(s) contrôlée(s).")
    return 1 if nombre else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())

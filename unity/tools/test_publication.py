"""python -m unittest discover -s unity/tools -p test_publication.py"""
import contextlib
import io
import os
import shutil
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import publication  # noqa: E402

VOISIN = "projet-" + "voisin"
PNG = b"\x89PNG\r\n\x1a\n\0\0\0\r"

# Les exemples fautifs sont coupés en deux : entiers, ils feraient échouer le contrôle de ce fichier-ci.
CONTENUS = {
    "adresse e-mail": "contact : jeanne.martin" + "@" + "courrier-test.fr",
    "chemin personnel": "dossier = C:/" + "Users/jeanne/Images",
    "dossier temporaire": "%LOCAL%/App" + "Data/Local/Temp/essai",
    "dossier de travail": "projet = D:\\" + "Docker\\jeu",
    "clé privée": "-----BEGIN RSA " + "PRIVATE KEY-----",
    "jeton": "ghp" + "_" + "a1B2" * 9,
    "mot de passe": 'pass' + 'word = "correct-cheval"',
    "licence Unity": "F4-" + "-".join(["AB12"] * 5),
    "compte Unity": "  organization" + "Id: jeanne-studio",
    "journal Unity": "COMMAND LINE " + "ARGUMENTS:",
    "code d'un tiers": "// Copy" + "right (c) 2020 Quelqu'un",
    "nom de compte ou d'un autre projet": "voir aussi " + VOISIN,
}
CHEMINS = {
    "image ou fichier de la vidéo de référence": ".reference-video/image-12.txt",
    "fichier généré": "unity/Library/ArtifactDB",
    "sortie de tests ou journal": "unity/Editor.log",
    "copie de travail": "docs/rendu - copie.md",
    "archive": "docs/captures.zip",
    "fichier de secrets": "unity/cle.pfx",
}
COMMITS = {
    "commit : message provisoire": "wip menus",
    "commit : titre hors convention": "Ajoute les menus",
    "commit : titre en anglais": "feat(menus): add the pause menu",
    "commit : co-auteur": "feat(menus): ajoute la pause\n\nCo-Authored" + "-By: Quelqu'un",
}


class Depot(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        temporaire = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        cls.addClassCleanup(temporaire.cleanup)
        modele = cls("setUp")
        modele.depot = cls.modele = Path(temporaire.name) / "modele"
        modele.ecrire("README.md", "Jeu\n")
        modele.ecrire("assets/Audio/pas.mp3", b"\0son")
        modele.git("init", "-q", "-b", "travail")
        modele.commiter("chore: crée le jeu")
        modele.git("branch", "public")

    def setUp(self):
        temporaire = tempfile.TemporaryDirectory(ignore_cleanup_errors=True)
        self.addCleanup(temporaire.cleanup)
        self.depot = Path(temporaire.name) / "jeu"
        shutil.copytree(self.modele, self.depot)

    def git(self, *options, auteur="dev@example.com"):
        identite = {f"GIT_{role}_{champ}": valeur for role in ("AUTHOR", "COMMITTER")
                    for champ, valeur in (("NAME", "Dev"), ("EMAIL", auteur))}
        subprocess.run(
            ["git", "-C", str(self.depot), "-c", "core.autocrlf=false", "-c", "core.hooksPath=", *options],
            check=True, capture_output=True, env={**os.environ, **identite},
            creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))

    def ecrire(self, chemin, contenu):
        fichier = self.depot / chemin
        fichier.parent.mkdir(parents=True, exist_ok=True)
        fichier.write_bytes(contenu if isinstance(contenu, bytes) else contenu.encode("utf-8"))

    def commiter(self, message="feat(jeu): ajoute un élément", **options):
        self.git("add", "-A", "-f")
        self.git("commit", "-q", "--allow-empty", "-m", message, **options)

    def controler(self, *tetes):
        """Rend les défauts {règle: {chemin: état}} et le texte affiché."""
        controle = publication.Controle(self.depot, "public", list(tetes) or ["travail"], [VOISIN])
        defauts = controle.executer()
        sortie = io.StringIO()
        with contextlib.redirect_stdout(sortie):
            controle.afficher()
        return {regle: dict(lieux) for regle, lieux in defauts.items()}, sortie.getvalue()


class ChaqueRegleDetecteUnCasFautif(Depot):
    def test_aucune_regle_sans_exemple(self):
        self.assertEqual(set(CONTENUS), set(publication.regles_de_contenu([VOISIN])))
        self.assertEqual(set(CHEMINS), set(publication.CHEMINS))

    def test_contenu_des_fichiers_sans_afficher_la_valeur(self):
        for numero, (regle, texte) in enumerate(CONTENUS.items()):
            self.ecrire(f"docs/{numero}.md", f"titre\n{texte}\n")
        self.commiter()

        defauts, affichage = self.controler()

        for numero, (regle, texte) in enumerate(CONTENUS.items()):
            with self.subTest(regle):
                self.assertIn(f"docs/{numero}.md", defauts.get(regle, {}))
                self.assertIn(f"docs/{numero}.md:2", affichage)
                self.assertNotIn(texte, affichage)

    def test_messages_de_commit_sans_afficher_la_valeur(self):
        self.commiter("feat(jeu): corrige un défaut\n\n" + "\n".join(CONTENUS.values()))

        defauts, affichage = self.controler()

        for regle, texte in CONTENUS.items():
            with self.subTest(regle):
                self.assertIn(f"message de commit : {regle}", defauts)
                self.assertNotIn(texte, affichage)

    def test_valeur_privee_dans_un_nom_de_fichier(self):
        self.ecrire(f"docs/{VOISIN}.md", "texte\n")
        self.commiter()

        defauts, affichage = self.controler()

        self.assertIn("nom de fichier : nom de compte ou d'un autre projet", defauts)
        self.assertNotIn(VOISIN, affichage)

    def test_metadonnees_d_une_image(self):
        chemin = CONTENUS["chemin personnel"]
        self.ecrire("docs/a.png", PNG + chemin.encode("ascii"))
        self.ecrire("docs/b.png", PNG + chemin.encode("utf-16-le"))
        self.commiter()

        self.assertEqual({"docs/a.png", "docs/b.png"}, set(self.controler()[0]["chemin personnel"]))

    def test_chemins(self):
        for chemin in CHEMINS.values():
            self.ecrire(chemin, "x\n")
        self.commiter()

        defauts, _ = self.controler()

        for regle, chemin in CHEMINS.items():
            with self.subTest(regle):
                self.assertIn(chemin, defauts.get(regle, {}))

    def test_fichier_de_plus_de_dix_mo(self):
        self.ecrire("unity/carte.txt", b"0" * (publication.TAILLE_MAX + 1))
        self.commiter()

        self.assertIn("unity/carte.txt", self.controler()[0]["plus de 10 Mo"])

    def test_commits(self):
        for message in COMMITS.values():
            self.commiter(message)
        self.commiter("fix(jeu): corrige la pause", auteur="inconnu@example.com")

        defauts, _ = self.controler()

        self.assertEqual({*COMMITS, "commit : identité absente de la base"}, set(defauts))

    def test_formes_de_message_provisoire(self):
        for titre in ("wip", "WIP menus", "fixup! feat(jeu): ajoute", "feat(jeu): brouillon du menu"):
            self.assertRegex(titre, publication.PROVISOIRE)
        self.assertNotRegex("fix(jeu): corrige le temps de recharge", publication.PROVISOIRE)

    def test_fusion_au_message_de_git(self):
        # Deux commits vides de même titre, faits dans la même seconde, seraient un seul commit : rien à fusionner.
        self.git("checkout", "-q", "-b", "autre")
        self.commiter("feat(jeu): ajoute un autre élément")
        self.git("checkout", "-q", "travail")
        self.commiter()
        self.git("merge", "-q", "--no-ff", "autre")

        self.assertEqual({"commit : titre hors convention"}, set(self.controler()[0]))

    def test_police_image_et_bibliotheque_sans_licence(self):
        fichiers = {"unity/Encre-Gras.ttf", "unity/fond.png", "unity/outil.dll"}
        for fichier in fichiers:
            self.ecrire(fichier, PNG)
        # La licence d'un autre fichier du dossier ne vaut pas pour ceux-ci.
        self.ecrire("unity/Autre-LICENSE.txt", "licence\n")
        self.commiter()

        self.assertEqual(fichiers, set(self.controler()[0]["droits : ni origine déclarée ni licence"]))


class HistoriqueEtEtat(Depot):
    def test_un_contenu_retire_reste_signale(self):
        self.ecrire("notes.md", CONTENUS["adresse e-mail"])
        self.commiter()
        (self.depot / "notes.md").unlink()
        self.commiter("fix(jeu): retire les notes")

        defauts, affichage = self.controler()

        self.assertIn("notes.md", defauts["adresse e-mail"])
        self.assertIn("historique seulement", affichage)

    def test_un_contenu_ajoute_par_une_fusion_est_signale(self):
        self.git("checkout", "-q", "-b", "autre")
        self.commiter("feat(jeu): ajoute un autre élément")
        self.git("checkout", "-q", "travail")
        self.commiter()
        self.git("merge", "-q", "--no-ff", "--no-commit", "autre")
        self.ecrire("notes.md", CONTENUS["jeton"])
        self.commiter("chore(jeu): fusionne autre")

        self.assertIn("notes.md", self.controler()[0]["jeton"])

    def test_un_son_voisin_d_un_son_declare_est_signale(self):
        dossier = "unity/Assets/RpgEmpire/Content/Audio/Clips/"
        self.assertIn(dossier + "HIT.wav", publication.ORIGINES)
        self.ecrire(dossier + "inconnu.wav", b"\0wav")
        self.commiter()

        self.assertEqual({dossier + "inconnu.wav"}, set(self.controler()[0]["droits : ni origine déclarée ni licence"]))

    def test_une_source_declaree_doit_etre_dans_la_base(self):
        self.ecrire("unity/pas.wav", b"\0wav")
        self.ecrire("assets/Audio/neuf.mp3", b"\0neuf")  # ajouté par la branche : pas encore public
        self.commiter()

        for source in ("assets/Audio/neuf.mp3", "assets/Musique/"):
            origines = {"unity/pas.wav": ["assets/Audio/pas.mp3", source]}
            with self.subTest(source), mock.patch.dict(publication.ORIGINES, origines):
                self.assertIn("unity/pas.wav", self.controler()[0]["droits : source déclarée absente de la base"])

    def lancer(self, *options):
        """Rend le code de sortie et tout le texte affiché."""
        sortie = io.StringIO()
        with contextlib.redirect_stdout(sortie), contextlib.redirect_stderr(sortie):
            code = publication.main(["--base", "public", "--depot", str(self.depot), *options])
        return code, sortie.getvalue()

    def test_aucune_branche_a_controler_n_est_pas_un_succes(self):
        self.git("checkout", "-q", "-b", "worktree-essai")
        self.git("branch", "-D", "travail", "public")
        self.git("update-ref", "refs/remotes/origin/dev", "HEAD")

        code, texte = self.lancer("--toutes", "--base", "origin/dev")

        self.assertEqual(2, code)
        self.assertIn("worktree-essai", texte)

    def test_les_branches_ignorees_sont_nommees(self):
        self.git("branch", "worktree-essai")
        self.commiter()

        code, texte = self.lancer("--toutes")

        self.assertEqual(0, code, texte)
        self.assertIn("Branches ignorées : worktree-essai", texte)

    def test_la_branche_d_origine_est_nommee(self):
        self.git("checkout", "-q", "-b", "autre")
        self.ecrire("notes.md", CONTENUS["jeton"])
        self.commiter()
        self.git("checkout", "-q", "travail")
        self.commiter()
        self.git("merge", "-q", "--no-ff", "-m", "chore(jeu): fusionne autre", "autre")

        self.assertRegex(self.controler("travail", "autre")[1], r"notes\.md:1  \[présent, \w+, autre\]")


class CasPermis(Depot):
    def test_un_depot_propre_n_a_aucun_defaut(self):
        self.ecrire("docs/a.md", "Écrire à contact@example.com, dépôt git@github.com, C:/Program Files/Unity\n")
        self.ecrire("unity/regles.asset", "  organizationId: \n  keystorePassword: \n  suite: 1\n")
        self.ecrire("unity/pas.mp3", b"\0son")  # même contenu que le jeu Java
        self.ecrire("unity/pas.wav", b"\0wav")  # origine déclarée
        self.ecrire("unity/pas.png", PNG)  # origine déclarée, dossier entier
        self.ecrire("unity/Encre-Gras.ttf", PNG)
        self.ecrire("unity/Encre-LICENSE.txt", CONTENUS["code d'un tiers"])
        self.commiter()

        with mock.patch.dict(publication.ORIGINES, {"unity/pas.wav": ["assets/Audio/pas.mp3"], "unity/pas.png": ["assets/Audio/"]}):
            self.assertEqual({}, self.controler()[0])

    def test_une_ligne_deja_publique_n_est_pas_signalee(self):
        self.ecrire("notes.md", CONTENUS["adresse e-mail"] + "\n")
        self.commiter()
        self.git("branch", "-f", "public")
        self.ecrire("notes.md", CONTENUS["adresse e-mail"] + "\nsuite\n")
        self.commiter()

        self.assertEqual({}, self.controler()[0])

    def test_l_outil_et_ses_essais_ne_se_signalent_pas(self):
        for fichier in ("publication.py", "test_publication.py"):
            self.ecrire(f"unity/tools/{fichier}", (Path(__file__).parent / fichier).read_bytes())
        self.commiter()

        self.assertEqual({}, self.controler()[0])


if __name__ == "__main__":
    unittest.main()

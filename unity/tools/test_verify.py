"""python -m unittest discover -s unity/tools -p test_verify.py"""
import os
import re
import shutil
import subprocess
import tempfile
import unittest
from fnmatch import fnmatchcase
from pathlib import Path

OUTILS = Path(__file__).resolve().parent
PWSH = shutil.which("pwsh")


def tests_explicites():
    """Noms complets des tests [Explicit] du dépôt. Une classe marquée donne son nom suivi d'un point."""
    noms = []
    for fichier in sorted((OUTILS.parent / "Assets").rglob("*.cs")):
        code = fichier.read_text(encoding="utf-8-sig")
        for marque in re.finditer(r"^\s*\[(?:[^\]\n]*,\s*)?Explicit\b.*$", code, re.MULTILINE):
            # La déclaration est la première ligne suivante qui n'est ni un attribut ni un commentaire.
            declaration = next(ligne for ligne in code[marque.end():].splitlines()
                               if ligne.strip() and not ligne.strip().startswith(("[", "/")))
            espace = re.search(r"^namespace\s+([\w.]+)", code, re.MULTILINE)[1]
            classe = re.search(r"\bclass\s+(\w+)", declaration)
            if classe:
                noms.append(f"{espace}.{classe[1]}.")
            else:
                classe = re.findall(r"\bclass\s+(\w+)", code[:marque.start()])[-1]
                methode = re.search(r"(\w+)\s*[(<]", declaration)[1]
                noms.append(f"{espace}.{classe}.{methode}")
    return noms


class TestsALaDemandeTest(unittest.TestCase):
    """$manualTests de verify.ps1 face aux [Explicit] du dépôt : un oubli fait échouer un dépôt sain."""

    def setUp(self):
        verify = (OUTILS / "verify.ps1").read_text(encoding="utf-8")
        liste = re.search(r"^\$manualTests = @\((.*?)^\)", verify, re.MULTILINE | re.DOTALL)[1]
        self.motifs = re.findall(r"'([^']+)'", liste)
        self.tests = tests_explicites()
        self.assertTrue(self.motifs and self.tests)

    def test_chaque_explicit_est_dans_la_liste(self):
        absents = [test for test in self.tests if not any(fnmatchcase(test, motif) for motif in self.motifs)]
        self.assertEqual(absents, [])

    def test_chaque_nom_de_la_liste_est_explicit(self):
        perimes = [motif for motif in self.motifs if not any(fnmatchcase(test, motif) for test in self.tests)]
        self.assertEqual(perimes, [])


@unittest.skipUnless(PWSH, "pwsh introuvable dans le PATH")
class VerifyTest(unittest.TestCase):
    """Une copie de verify.ps1, lancée avec -Tools sur un faux dossier d'outils : sans Unity."""

    def setUp(self):
        dossier = tempfile.TemporaryDirectory()
        self.addCleanup(dossier.cleanup)
        self.outils = Path(dossier.name) / "tools"
        self.outils.mkdir()
        for nom in ("verify.ps1", "unity-session.ps1"):
            shutil.copy(OUTILS / nom, self.outils)

    def ecrire(self, chemin, texte):
        fichier = self.outils / chemin
        fichier.parent.mkdir(exist_ok=True)
        fichier.write_text(texte, encoding="utf-8")

    def lancer(self):
        return subprocess.run(
            [PWSH, "-NoProfile", "-File", str(self.outils / "verify.ps1"), "-Tools"], capture_output=True,
            encoding="utf-8", errors="replace", creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))

    def test_un_journal_par_controle(self):
        """Deux tests de même nom dans deux dossiers : chacun garde ses erreurs."""
        for nom in ("sols", "toits"):
            self.ecrire(f"{nom}/test_x.py", f"print('erreur des {nom}')\nraise SystemExit(1)\n")
        resultat = self.lancer()
        self.assertEqual(resultat.returncode, 1, resultat.stdout)
        journaux = dict(re.findall(r"ECHEC (\w+)/test_x .*voir (.+\.log)", resultat.stdout))
        self.assertEqual(sorted(journaux), ["sols", "toits"], resultat.stdout)
        for nom, journal in journaux.items():
            self.assertIn(f"erreur des {nom}", Path(journal.strip()).read_text(encoding="utf-8-sig"))

    def test_seul_hidden_cache_une_fenetre(self):
        """-NoNewWindow n'agit que sur la console : la fenêtre d'un programme graphique s'ouvre quand même."""
        self.ecrire("lancements.ps1", "Start-Process a -WindowStyle Hidden\nStart-Process b -WindowStyle:Hidden\n"
                    "Start-Process c -NoNewWindow\nStart-Process d\n")
        resultat = self.lancer()
        self.assertEqual(re.findall(r"lancements\.ps1:(\d+)", resultat.stdout), ["3", "4"], resultat.stdout)
        self.assertIn("2 lancement(s) visible(s)", resultat.stdout)


if __name__ == "__main__":
    unittest.main()

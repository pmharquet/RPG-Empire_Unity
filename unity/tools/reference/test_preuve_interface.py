"""Répétition de la preuve sans Unity : python -m unittest test_preuve_interface (depuis ce dossier)."""
import contextlib
import copy
import io
import json
import tempfile
import unittest
from pathlib import Path

from PIL import Image

import comparer_interface as ci
import preuve_interface
from test_interface import JAVA, dessiner, ecrire_lancement


class Preuve(unittest.TestCase):
    def setUp(self):
        dossier = tempfile.TemporaryDirectory()
        self.addCleanup(dossier.cleanup)
        self.dossier = Path(dossier.name)
        (self.dossier / "voulus.json").write_text('{"ecarts": []}', encoding="utf-8")

    def ecrire(self, cote, nom, elements):
        (self.dossier / cote).mkdir(exist_ok=True)
        (self.dossier / cote / f"{nom}.json").write_text(json.dumps({"elements": elements}), encoding="utf-8")
        dessiner(elements).save(self.dossier / cote / f"{nom}.png")

    def prouver(self, **unity):
        """Un état par argument : ses éléments dans Unity, ou None s'il manque. Renvoie le code et les lignes du tableau."""
        for nom, elements in unity.items():
            self.ecrire("java", nom.replace("_", "-"), JAVA)
            if elements is not None:
                self.ecrire("unity", nom.replace("_", "-"), elements)
        return self.juger()

    def juger(self, *sans_reference):
        (self.dossier / "unity").mkdir(exist_ok=True)
        ecrire_lancement(self.dossier / "unity")
        etats = [f.stem for f in (self.dossier / "java").glob("*.json")] + list(sans_reference)
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            code = preuve_interface.main([str(self.dossier / "unity"), "--java", str(self.dossier / "java"), "--images", str(self.dossier / "java"),
                                          "--etats", ",".join(etats),
                                          "--voulus", str(self.dossier / "voulus.json"), "--sortie", str(self.dossier / "preuve")])
        texte = (self.dossier / "preuve/tableau.md").read_text(encoding="utf-8") if code < 2 else ""
        return code, {ligne.split(" | ")[0][2:]: ligne for ligne in texte.splitlines() if "-0" in ligne}

    def agrandissements(self):
        return sorted(f.name for f in (self.dossier / "preuve").glob("*.png"))

    @staticmethod
    def deplacer(rang, dx, dy=0):
        elements = copy.deepcopy(JAVA)
        elements[rang]["x"] += dx
        elements[rang]["y"] += dy
        return elements

    def test_un_pixel_pour_tous(self):
        """Textes compris : 1 px passe, davantage non."""
        for rang in (0, 2, 4):
            for decalage, attendu in ((1, 0), (1.5, 1), (-2, 1)):
                with self.subTest(JAVA[rang]["id"], decalage=decalage):
                    code, lignes = self.prouver(DIA_02=self.deplacer(rang, 0, decalage))
                    self.assertEqual((code, f"| {abs(decalage):.2f} |" in lignes["DIA-02"]), (attendu, True), lignes)

    def test_lettres_dessinees(self):
        """Un texte se juge à ses lettres sur l'image, pas à sa boîte ; seule la largeur des titres a droit à 2,1 px."""
        def juger(police, dessin, liste):
            """Écarts (x, y, largeur) d'« Accepter » dans Unity : sur l'image, puis dans la liste."""
            def elements(dx=0, dy=0, dl=0):
                return [*JAVA[:-1], {**JAVA[-1], "police": police, "x": JAVA[-1]["x"] + dx, "y": JAVA[-1]["y"] + dy,
                                     "largeur": JAVA[-1]["largeur"] + dl}]
            self.ecrire("java", "DIA-02", elements())
            self.ecrire("unity", "DIA-02", elements(*liste))
            dessiner(elements(*dessin)).save(self.dossier / "unity/DIA-02.png")
            return self.juger()[0]
        titres = "SinisterRegular"
        for police, dessin, liste, attendu in (
                ("lsans", (0, 0, 0), (0, 0, 1.8), 0), ("lsans", (0, 0, 2), (0, 0, 0), 1), ("lsans", (2, 0, 0), (0, 0, 0), 1),
                (titres, (0, 0, 2), (0, 0, 3), 0), (titres, (0, 0, 3), (0, 0, 2), 1), (titres, (-3, 0, 0), (0, 0, 0), 1),
                (titres, (0, 2, 0), (0, 2, 0), 1)):
            with self.subTest(police=police, dessin=dessin, liste=liste):
                self.assertEqual(juger(police, dessin, liste), attendu)

    def test_tableau_et_agrandissements(self):
        code, lignes = self.prouver(DIA_02=JAVA, DIA_03=self.deplacer(1, 12), TAB_03=JAVA[:-1],
                                    TAB_04=[*JAVA, {**JAVA[0], "x": 900, "source": "intrus.png"}])
        self.assertEqual(code, 1)
        self.assertEqual(lignes, {
            "DIA-02": "| DIA-02 | 0.00 | 0 | 0 | 0 | 0 | 0 | conforme |",
            "DIA-03": "| DIA-03 | 12.00 | 0 | 0 | 1 | 0 | 0 | **1 défaut(s)** |",
            "TAB-03": "| TAB-03 | 0.00 | 1 | 0 | 0 | 0 | 0 | **1 défaut(s)** |",
            "TAB-04": "| TAB-04 | 0.00 | 0 | 1 | 0 | 0 | 0 | **1 défaut(s)** |"})
        self.assertEqual(self.agrandissements(), ["DIA-03-1.png", "TAB-03-1.png", "TAB-04-1.png"])
        self.assertEqual(self.prouver(DIA_03=JAVA, TAB_03=JAVA, TAB_04=JAVA)[0], 0)
        self.assertEqual(self.agrandissements(), [])

    def test_difference_visible(self):
        self.prouver(DIA_03=self.deplacer(1, 12))
        with Image.open(self.dossier / "preuve/DIA-03-1.png") as image:
            largeur = (image.width - 16) // 3
            difference = image.crop((2 * largeur + 16, 40, image.width, image.height))
            self.assertFalse(ci.unie(difference))

    def test_ecran_manquant(self):
        code, lignes = self.prouver(DIA_02=JAVA, TAB_03=None)
        self.assertEqual(code, 1)
        self.assertIn("manque TAB-03.png, TAB-03.json", lignes["TAB-03"])
        self.assertIn("conforme", lignes["DIA-02"])

    def test_capture_vide(self):
        self.prouver(DIA_02=JAVA)
        Image.new("RGB", ci.TAILLE).save(self.dossier / "unity/DIA-02.png")
        code, lignes = self.juger()
        self.assertEqual(code, 1)
        self.assertIn("image unie", lignes["DIA-02"])

    def test_etat_sans_reference(self):
        """Un état photographié mais jamais rendu par le Java ne passe pas pour conforme."""
        self.prouver(DIA_02=JAVA)
        code, lignes = self.juger("TAB-03")
        self.assertEqual(code, 1)
        self.assertIn("manque la référence du Java", lignes["TAB-03"])

    def test_aucune_capture(self):
        self.assertEqual(self.prouver(DIA_02=None, TAB_03=None)[0], 1)

    def test_image_du_java_absente(self):
        self.prouver(DIA_02=JAVA)
        (self.dossier / "java/DIA-02.png").unlink()
        self.assertEqual(self.juger()[0], 2)


if __name__ == "__main__":
    unittest.main()

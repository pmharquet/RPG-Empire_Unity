"""Preuves de avant_apres.py sur des images fabriquées : python test_avant_apres.py."""
import contextlib
import io
import json
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

import avant_apres
import mesures as m

ICI = Path(__file__).resolve().parent
VUES = {v["id"]: v for v in json.loads(
    (ICI.parents[1] / "Assets/RpgEmpire/Data/captures.json").read_text(encoding="utf-8"))["views"]}


class AvantApres(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        module, _ = m.charger_reference(ICI.parent / "reference")
        cls.comp = m.carte_du_portage(module)().composer(m.rectangle(VUES["zone-port"]))

    def setUp(self):
        dossier = tempfile.TemporaryDirectory()
        self.addCleanup(dossier.cleanup)
        self.avant, self.apres, self.sortie = (Path(dossier.name) / n for n in ("avant", "apres", "s"))
        self.avant.mkdir()
        self.apres.mkdir()

    def poser(self, nom, avant=None, apres=None):
        for dossier, image in ((self.avant, avant), (self.apres, apres)):
            if image is not None:
                Image.fromarray(image).save(dossier / nom)

    def lancer(self, *options):
        with contextlib.redirect_stdout(io.TextIOWrapper(io.BytesIO(), encoding="utf-8")), \
                contextlib.redirect_stderr(io.StringIO()):
            code = avant_apres.main([str(self.avant), str(self.apres), "--sortie", str(self.sortie), *options])
        rapport = self.sortie / "avant_apres.md"
        return code, rapport.read_text(encoding="utf-8").splitlines()[6:] if rapport.exists() else []

    def test_rien_n_a_change(self):
        """Un écart dans la tolérance, ou sur une tuile animée, n'est pas un changement."""
        image = self.comp.image
        voisine = np.clip(image.astype(int) + 3, 0, 255).astype(np.uint8)
        voisine[self.comp.animee] = 255 - image[self.comp.animee]
        self.poser("zone-port_neutral.png", image, voisine)
        self.assertEqual(self.lancer(), (0, ["| zone-port_neutral.png | identique | 0 | 0.000% |  |"]))

    def test_les_changements_sont_nommes_les_pires_d_abord(self):
        """La vue zone-port couvre les lignes 54,375 à 65,625 : une case est repérée malgré ce décalage."""
        image, change = self.comp.image, self.comp.image.copy()
        x, y = (round(p) for p in m.pixel(VUES["zone-port"], 176, 61))      # coin haut gauche de la case (176, 60)
        fixe = np.zeros(change.shape[:2], bool)
        fixe[y:y + 48, x:x + 48] = True
        fixe &= ~self.comp.animee
        change[fixe] = 255 - np.where(np.abs(image[fixe].astype(int) - 128) < 8, 0, image[fixe])
        self.poser("zone-port_neutral.png", image, image)
        self.poser("zone-port_day.png", image, change)
        self.poser("ecran-port.png", image, image[:100])
        self.poser("zone-port_night.png", image)
        code, lignes = self.lancer()
        self.assertEqual(code, 1)
        self.assertEqual([l.split(" | ")[0][2:] for l in lignes],
                         ["ecran-port.png", "zone-port_night.png", "zone-port_day.png", "zone-port_neutral.png"])
        self.assertIn("taille différente", lignes[0])
        self.assertIn("absente après", lignes[1])
        self.assertTrue(lignes[2].endswith(f"| (176, 60) : {fixe.sum()} |"), lignes[2])
        with Image.open(self.sortie / "zone-port_day.png") as planche:
            self.assertEqual(planche.width, 3 * image.shape[1])

    def test_comparaison_impossible(self):
        self.assertEqual(self.lancer()[0], 2)
        self.poser("zone-port_day.png", self.comp.image, self.comp.image)
        self.assertEqual(self.lancer("--vues", "pont*")[0], 2)
        self.assertEqual(self.lancer("--vues", "zone-*")[0], 0)


if __name__ == "__main__":
    unittest.main()

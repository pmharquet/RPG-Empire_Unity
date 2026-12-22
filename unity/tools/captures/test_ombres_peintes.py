"""Contrôle de Data/tiles/ombres-peintes.json : python test_ombres_peintes.py, depuis n'importe quel dossier."""
import json
import os
import unittest
from collections import Counter
from pathlib import Path

import numpy as np

import mesures as m
import ombres_peintes as oa

REFERENCE = Path(os.environ.get("CAPTURES_REFERENCE", Path(__file__).resolve().parents[1] / "reference"))


class RegleDesOmbresPeintes(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.module, _ = m.charger_reference(REFERENCE)
        cls.texte = (m.TUILES / "ombres-peintes.json").read_text(encoding="utf-8")
        cls.regle = json.loads(cls.texte)
        cls.origine, cls.portage = cls.module.Carte(), m.carte_du_portage(cls.module)()

    def tuiles(self):
        for nom, tuiles in self.regle["tuiles"].items():
            for numero, tuile in tuiles.items():
                gid = self.portage.gid(nom, numero)
                yield f"{nom} {numero}", tuile, self.origine.tuile(gid).rgba, self.portage.tuile(gid).rgba

    def test_fichier_a_jour(self):
        self.assertEqual(self.texte, oa.texte_regle(*oa.etablir_regle(self.module, oa.lire_objets())))

    def test_ni_tronc_ni_feuillage(self):
        """Tout pixel coloré ou opaque reste identique ; seul du noir à demi transparent disparaît, et en entier."""
        halos = 0
        for nom, tuile, avant, apres in self.tuiles():
            with self.subTest(nom):
                halo = np.zeros(m.T * m.T, bool)
                for debut, longueur, _ in zip(*[iter(tuile.get("halo", []))] * 3):
                    halo[debut:debut + longueur] = True
                halo = halo.reshape(m.T, m.T)
                halos += int(halo.sum())
                noir = (avant[..., :3].max(axis=2) == 0) & (avant[..., 3] <= 180)
                np.testing.assert_array_equal(avant[~noir & ~halo], apres[~noir & ~halo])
                self.assertTrue((avant[..., 3] != apres[..., 3]).any())
                self.assertFalse(oa.est_ombre(apres).any())
                # Le halo restitué, reposé sur l'ombre peinte, redonne l'art d'origine.
                self.assertTrue((apres[halo][:, :3] == m.COULEUR_HALO).all())
                ecart = np.abs(m.sous_halo(apres[halo][:, 3]).astype(int) - avant[halo])
                self.assertLessEqual(int(ecart.max(initial=0)), 1)
        self.assertEqual(halos, 587)

    def test_reste_annonce(self):
        for nom, tuile, _, apres in self.tuiles():
            alpha = apres[..., 3]
            attendu = "translucide" if oa.est_translucide(alpha) else "decoupe" if alpha.any() else "rien"
            self.assertEqual(tuile["reste"], attendu, nom)

    def test_poses(self):
        """Compte refait sur la carte : chaque pose est effacée ou intacte, et le voile n'est pas touché."""
        poses, intactes, voile = Counter(), 0, 0
        for grille in self.portage.calques.values():
            for gid in grille[grille > 0].tolist():
                if gid & m.INTACTE:
                    intactes += 1
                elif gid & self.module.MASQUE_GID in self.portage.ombres:
                    poses[gid & self.module.MASQUE_GID] += 1
                elif self.portage.tileset(gid).nom == "PM_Shadows" and self.portage.tuile(gid).rgba[..., 3].any():
                    voile += 1
        annoncees = {self.portage.gid(nom, i): t["poses"]
                     for nom, d in self.regle["tuiles"].items() for i, t in d.items()}
        self.assertEqual(poses, annoncees)
        self.assertEqual((len(poses), poses.total(), intactes, voile), (90, 1148, 7, 6859))

    def test_poses_intactes(self):
        """Le bord du voile au-dessus de l'eau, et le dessous du pont, gardent leur ombre."""
        for calque, poses in self.regle["exceptions"].items():
            for x, ligne, nom, numero in poses:
                rect = (x, ligne, 1, 1)
                np.testing.assert_array_equal(self.origine.composer(rect, [calque], fond=None).image,
                                              self.portage.composer(rect, [calque], fond=None).image)


if __name__ == "__main__":
    unittest.main()

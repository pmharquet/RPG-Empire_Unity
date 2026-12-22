"""Vérifie que preuve.py voit les erreurs qu'il est censé voir : chaque test en injecte une.

    OCCLUSION=<dossier> python -m unittest test_preuve
"""
import os
import unittest
from unittest import mock

import numpy as np

import collisions
import personnages
import preuve
import sprites
from sources import T

X, LIGNE, COTE = 166, 62, 8  # Port : terrasse, abri de planches et murs du château


@unittest.skipUnless("OCCLUSION" in os.environ, "OCCLUSION ne désigne aucun dossier préparé")
class PreuveTest(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.scene = preuve.Scene(os.environ["OCCLUSION"])
        cls.boite = sprites.boite()
        cls.joueur = sprites.joueur()
        cls.quads = cls.scene.maillage.quads.copy()
        cls.positions = collisions.praticables(X, LIGNE, COTE, COTE).tolist()

    def setUp(self):
        self.scene.maillage.quads = self.quads.copy()

    def mesurer(self, boite=None, avec_avance=True):
        """[pixels faux dessous, dessus, erreurs de maillage, pixels d'image différents]."""
        zone = preuve.Zone(self.scene, X - 2, LIGNE - 1, COTE + 4, COTE + 4)
        b = boite or self.boite
        total = np.zeros(4, int)
        for demi in self.positions:
            dessous, dessus, _, _ = preuve.comparer(zone, demi, b, avec_avance)
            image = preuve.comparer_images(zone, demi, self.joueur, self.boite, avec_avance)
            total += dessous, dessus, 0, image
        total[2] = len(zone.erreurs)
        return total.tolist()

    def choisir(self, dessus):
        """Quad opaque au pixel près devant ou derrière une position praticable."""
        q = self.scene.maillage.quads
        niveau = q["coins"][:, 0, 1] + q["coins"][:, 0, 3]
        cases = {(a // 2, c // 2 + d) for a, c in self.positions for d in (0, 1)}
        for k in np.nonzero((niveau >= 8) == dessus)[0]:
            if (int(q["x"][k]), int(q["L"][k])) in cases:
                alpha = self.scene.images.frames_de(self.scene.carte.tilesets[q["tileset"][k]], int(q["id"][k]))[..., 3]
                if (alpha[0] > 200).mean() > 0.5:
                    return k
        raise AssertionError("aucun quad utilisable")

    def test_temoin_sans_erreur(self):
        self.assertGreater(len(self.positions), 20)
        self.assertEqual(self.mesurer(), [0, 0, 0, 0])

    def test_calque_du_dessous_avance_devant_le_personnage(self):
        self.scene.maillage.quads["coins"][self.choisir(False), :, 3] += 8
        self.assertGreater(self.mesurer()[0], 0)

    def test_calque_du_dessus_recule_derriere_le_personnage(self):
        self.scene.maillage.quads["coins"][self.choisir(True), :, 3] -= 8
        faux = self.mesurer()
        self.assertGreater(faux[1], 0)
        self.assertGreater(faux[3], 0)

    def test_quad_manquant(self):
        self.scene.maillage.quads = np.delete(self.scene.maillage.quads, self.choisir(True))
        self.assertGreater(self.mesurer()[2], 0)

    def test_tuile_retournee(self):
        u = self.scene.maillage.quads["coins"][self.choisir(True)][:, 4]
        self.scene.maillage.quads["coins"][self.choisir(True), :, 4] = 1 - u
        self.assertGreater(self.mesurer()[2], 0)

    def test_profondeur_reelle_seule(self):
        zone = preuve.Zone(self.scene, X - 2, LIGNE - 1, COTE + 4, COTE + 4, avec_avance=False)
        faux = sum(sum(preuve.comparer(zone, demi, self.boite, False)[:2]) for demi in self.positions)
        self.assertGreater(faux, 0)

    def test_voile_sous_les_personnages(self):
        ordre = self.scene.maillage.ordre
        demi = next(d for d in collisions.praticables(180, 180, 12, 12).tolist()
                    if any((11, d[0] // 2, d[1] // 2 + n) in self.scene.voile for n in (0, 1)))
        for niveau, attendu in ((ordre["dessus"], 0), (0, 1)):
            with mock.patch.dict(ordre, dessus=niveau):
                zone = preuve.Zone(self.scene, demi[0] // 2 - 3, demi[1] // 2 - 2, 7, 6)
            self.assertEqual(zone.erreurs, [])
            self.assertEqual(preuve.comparer(zone, demi, self.boite)[1] > 0, bool(attendu))
            self.assertEqual(preuve.comparer_images(zone, demi, self.joueur, self.boite) > 0, bool(attendu))

    def test_formule_du_shader_dans_les_bornes(self):
        """comparer() borne la profondeur du sprite par deux géométries ; le shader doit rester entre elles."""
        sous, dessus = -self.boite[2] / T, self.boite[3] / T
        t = ((np.arange(self.boite[2], self.boite[3]) + 0.5) / T).astype(np.float32)
        for a, c in self.positions:
            sol = self.scene.maillage.sol[c, a]
            avance = self.scene.maillage.avance[c, a]
            fond = preuve.profondeur_personnage(c / 2, sol, avance, t, False, 0)
            avant = preuve.profondeur_personnage(c / 2, sol, avance, t, True, sprites.AVANCE_MAX)
            for calque in personnages.CALQUES[[0, -1]]:
                d = personnages.profondeurs(np.array([c / 2]), np.array([sol]), calque, personnages.shader,
                                            sous, dessus, t[None])[0]
                self.assertTrue((d <= np.maximum(fond, avant) + 2 / 1024).all())
                self.assertTrue((d >= np.minimum(fond, avant) - 2 / 1024).all())

    def test_limites_du_modele(self):
        """À l'intérieur des limites exactes, aucun écart ; un pixel au-delà, des écarts."""
        sous, dessus = sprites.limites(self.scene.maillage.ordre)
        zone = preuve.Zone(self.scene, 60, 60, 6, 14)  # marge verticale de plus de 6 tuiles
        demi = [2 * 62, 2 * 64]
        zone.devant_dessous[:] = np.float32(0)  # calque 7 partout sous le personnage, calque 8 partout devant
        niveaux = np.arange(zone.h * T, dtype=np.float32)[:, None] / T + zone.L + np.float32(0.5 / T)
        zone.devant_dessous[:] = niveaux - 2 * np.float32(7 * self.scene.maillage.ordre["pas"])
        zone.fond_dessus[:] = niveaux - 2 * np.float32(8 + 8 * self.scene.maillage.ordre["pas"])
        juste = [-1, 1, -int(sous * T), int(dessus * T)]
        self.assertEqual(preuve.comparer(zone, demi, juste)[:2], (0, 0))
        self.assertGreater(preuve.comparer(zone, demi, [-1, 1, juste[2] - 2, 1])[0], 0)
        self.assertGreater(preuve.comparer(zone, demi, [-1, 1, 0, juste[3] + 2])[1], 0)


if __name__ == "__main__":
    unittest.main()

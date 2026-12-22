"""python -m unittest discover -s unity/tools -p test_sauvegardes.py"""
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import sauvegardes  # noqa: E402

DONNEES = Path(__file__).resolve().parents[1] / "Assets/RpgEmpire/Data"


class Dossier(unittest.TestCase):
    def setUp(self):
        temporaire = tempfile.TemporaryDirectory()
        self.addCleanup(temporaire.cleanup)
        self.dossier = Path(temporaire.name).resolve()


class Creation(Dossier):
    def test_un_dossier_et_une_ligne_par_cas(self):
        lignes = sauvegardes.creer(self.dossier)
        noms = {cas.nom for cas in sauvegardes.lister()}
        self.assertEqual({d.name for d in self.dossier.iterdir() if d.is_dir()}, noms)
        self.assertEqual(len(lignes), len(noms))

    def test_refuse_un_dossier_deja_utilise(self):
        sauvegardes.creer(self.dossier)
        with self.assertRaises(ValueError):
            sauvegardes.creer(self.dossier)

    def test_refuse_le_dossier_du_joueur(self):
        joueur = self.dossier / "AppData" / "LocalLow" / "RPG Empire"
        with self.assertRaises(ValueError):
            sauvegardes.creer(joueur)
        self.assertFalse(joueur.exists())

    def test_les_parties_saines_ne_citent_que_les_donnees_du_jeu(self):
        def lire(nom):
            return json.loads((DONNEES / f"{nom}.json").read_text(encoding="utf-8"))[nom]

        ordre = [objet["id"] for objet in lire("items")]
        quetes = [quete["id"] for quete in lire("quests")]
        herbes = {herbe["id"] for herbe in lire("herbs")}
        for partie in (sauvegardes.DEBUT, sauvegardes.MILIEU, sauvegardes.FIN):
            objets = [objet["itemId"] for objet in partie["inventory"]]
            self.assertEqual(objets, sorted(objets, key=ordre.index))
            self.assertEqual([quete["questId"] for quete in partie["quests"]], quetes)
            self.assertLessEqual({herbe["herbId"] for herbe in partie["herbs"]}, herbes)


class Verification(Dossier):
    def setUp(self):
        super().setUp()
        sauvegardes.creer(self.dossier)

    def sauver(self, cas):
        """Ce que fait le jeu : la principale est remplacée, et l'ancienne gardée selon le cas."""
        dossier = self.dossier / cas.nom
        for nom in cas.fichiers:
            (dossier / nom).unlink()
        for nouveau, origine in cas.gardes.items():
            (dossier / nouveau).write_bytes(cas.fichiers[origine])
        (dossier / sauvegardes.PRINCIPALE).write_bytes(sauvegardes.ecrire(sauvegardes.DEBUT))

    def test_conforme(self):
        for cas in sauvegardes.lister():
            with self.subTest(cas.nom):
                self.assertEqual(sauvegardes.verifier(self.dossier, cas.nom, "charge"), [])
                self.sauver(cas)
                self.assertEqual(sauvegardes.verifier(self.dossier, cas.nom, "sauve"), [])

    def test_signale_un_fichier_modifie_disparu_ou_en_trop(self):
        dossier = self.dossier / "principale-abimee"
        (dossier / sauvegardes.PRINCIPALE).write_bytes(b"{}")
        (dossier / sauvegardes.SECOURS).unlink()
        (dossier / "savegame.tmp.json").write_bytes(b"")
        (dossier / "settings.json").write_bytes(b"{}")
        ecarts = sauvegardes.verifier(self.dossier, "principale-abimee", "charge")
        self.assertEqual(len(ecarts), 3, ecarts)

    def test_signale_une_sauvegarde_qui_n_a_pas_eu_lieu(self):
        self.assertTrue(sauvegardes.verifier(self.dossier, "tronquee", "sauve"))
        self.assertTrue(sauvegardes.verifier(self.dossier, "saine-milieu", "sauve"))


if __name__ == "__main__":
    unittest.main()

"""python -m unittest discover -s unity/tools -p test_meta.py"""
import contextlib
import hashlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import meta  # noqa: E402

A, B, C = "a" * 32, "b" * 32, "c" * 32


class Projet(unittest.TestCase):
    def setUp(self):
        temporaire = tempfile.TemporaryDirectory()
        self.addCleanup(temporaire.cleanup)
        self.projet = Path(temporaire.name)
        (self.projet / "Assets").mkdir()
        self.ecrire("Packages/packages-lock.json", '{"dependencies": {}}')

    def ecrire(self, chemin, contenu=""):
        fichier = self.projet / chemin
        fichier.parent.mkdir(parents=True, exist_ok=True)
        fichier.write_bytes(contenu.encode("utf-8"))

    def lire(self, chemin):
        return (self.projet / chemin).read_bytes().decode("utf-8")

    def contenu(self):
        return {f: f.read_bytes() for f in self.projet.rglob("*") if f.is_file()}

    def executer(self, *options):
        sortie = io.StringIO()
        with contextlib.redirect_stdout(sortie):
            code = meta.main(["--projet", str(self.projet), *options])
        return code, sortie.getvalue()

    def defauts(self):
        return {titre: lignes for titre, lignes in meta.verifier(self.projet)[0].items() if lignes}


class Creation(Projet):
    def test_guid_et_contenu_minimal(self):
        self.ecrire("Assets/Jeu/Épée 1.cs")
        self.assertEqual(self.executer()[0], 0)

        dossier = hashlib.md5("Assets/Jeu".encode()).hexdigest()
        fichier = hashlib.md5("Assets/Jeu/Épée 1.cs".encode()).hexdigest()
        self.assertEqual(self.lire("Assets/Jeu.meta"), f"fileFormatVersion: 2\nguid: {dossier}\nfolderAsset: yes\n")
        self.assertEqual(self.lire("Assets/Jeu/Épée 1.cs.meta"), f"fileFormatVersion: 2\nguid: {fichier}\n")
        self.assertFalse((self.projet / "Assets.meta").exists())

    def test_valeur_de_reference(self):
        # Figée : un changement de calcul casserait toutes les références déjà commitées.
        self.assertEqual(meta.calculer_guid("Assets/RpgEmpire"), "0526e47f808a16a855ef49fe18ea8551")
        self.assertNotEqual(meta.calculer_guid("Assets/rpgempire"), meta.calculer_guid("Assets/RpgEmpire"))

    def test_un_meta_existant_reste_intact(self):
        existant = f"fileFormatVersion: 2\r\nguid: {A}\r\nMonoImporter:\r\n  userData: x"
        self.ecrire("Assets/a.cs")
        self.ecrire("Assets/a.cs.meta", existant)
        self.ecrire("Assets/b.cs")
        self.ecrire("Assets/b.cs.meta", "illisible")
        avant = self.contenu()
        self.executer()
        self.assertEqual(self.contenu(), avant)

    def test_seconde_execution_sans_effet(self):
        self.ecrire("Assets/Jeu/a.cs")
        self.executer()
        avant = self.contenu()
        self.assertIn(".meta créés : 0", self.executer()[1])
        self.assertEqual(self.contenu(), avant)

    def test_ignore_ce_qu_unity_ignore(self):
        for chemin in (".cache/a.cs", "Exemples~/a.cs", "CVS/a.cs", ".gitkeep", "a.cs~", "b.TMP"):
            self.ecrire("Assets/" + chemin)
        (self.projet / "Assets/Vide/Sous").mkdir(parents=True)
        self.assertEqual(meta.creer(self.projet), ([], []))
        self.assertEqual(self.defauts(), {})

    def test_fichier_deplace_avec_son_meta_puis_recree(self):
        self.ecrire("Assets/nouveau.cs")
        self.ecrire("Assets/nouveau.cs.meta", f"guid: {meta.calculer_guid('Assets/ancien.cs')}\n")
        self.ecrire("Assets/ancien.cs")
        code, sortie = self.executer()
        self.assertEqual(code, 1)
        self.assertIn("Assets/nouveau.cs", sortie)
        self.assertFalse((self.projet / "Assets/ancien.cs.meta").exists())


class Verification(Projet):
    def ajouter(self, chemin, guid, contenu=""):
        self.ecrire(chemin, contenu)
        self.ecrire(chemin + ".meta", f"fileFormatVersion: 2\nguid: {guid}\n")

    def test_projet_sain_et_sans_ecriture(self):
        self.ajouter("Assets/a.cs", A)
        self.ajouter("Assets/s.unity", B, f"m_Script: {{fileID: 11500000, guid: {A}, type: 3}}\n")
        avant = self.contenu()
        self.assertEqual(self.executer("--verifier")[0], 0)
        self.assertEqual(self.contenu(), avant)

    def test_projet_cree_par_l_outil_est_sain(self):
        self.ecrire("Assets/Jeu/a.cs")
        self.executer()
        self.assertEqual(self.executer("--verifier")[0], 0)

    def test_doublon(self):
        self.ajouter("Assets/a.cs", A)
        self.ajouter("Assets/b.cs", A.upper())
        self.assertEqual(self.defauts(), {"GUID en double": [f"{A} : Assets/a.cs, Assets/b.cs"]})

    def test_orphelin_manquant_et_illisible(self):
        self.ecrire("Assets/parti.cs.meta", f"guid: {A}\n")
        self.ecrire("Assets/seul.cs")
        self.ajouter("Assets/casse.cs", "zzz")
        self.assertEqual(self.defauts(), {
            ".meta orphelins": ["Assets/parti.cs.meta"],
            ".meta manquants": ["Assets/seul.cs"],
            ".meta sans GUID lisible": ["Assets/casse.cs.meta"]})
        self.assertEqual(self.executer("--verifier")[0], 1)

    def test_reference_perdue_dans_chaque_type(self):
        for numero, extension in enumerate(("unity", "prefab", "mat", "asset")):
            self.ajouter(f"Assets/f.{extension}", f"{numero:032x}"[::-1], f"m: {{guid: {C}, type: 2}}")
        self.ajouter("Assets/f.asmdef", B, json.dumps({"references": ["RpgEmpire.Domain", f"GUID:{C}"]}))
        self.ajouter("Assets/f.txt", A, f"guid: {C}")
        self.ecrire("ProjectSettings/GraphicsSettings.asset", f"m: {{guid: {C}}}")
        self.assertEqual(self.defauts(), {"Références introuvables": [
            f"{C} cité par Assets/f.asmdef, Assets/f.asset, Assets/f.mat, Assets/f.prefab, Assets/f.unity, "
            "ProjectSettings/GraphicsSettings.asset"]})

    def test_references_vides_et_integrees_acceptees(self):
        self.ajouter("Assets/s.unity", A, "".join(
            f"m: {{guid: {guid}}}\n" for guid in ("0" * 32, "0000000000000000e" + "0" * 15, "0000000000000000f" + "0" * 15)))
        self.assertEqual(self.defauts(), {})

    def test_paquets_du_verrou_seulement(self):
        self.ecrire("Packages/packages-lock.json", '{"dependencies": {"com.un": {}, "com.absent": {}}}')
        self.ecrire("Library/PackageCache/com.un@123/a.cs.meta", f"guid: {A}\n")
        self.ecrire("Library/PackageCache/com.autre@1/b.cs.meta", f"guid: {B}\n")
        self.ajouter("Assets/m.mat", C, f"a: {{guid: {A}}}\nb: {{guid: {B}}}")
        defauts, absents = meta.verifier(self.projet)
        self.assertEqual(defauts["Références introuvables"], [f"{B} cité par Assets/m.mat"])
        self.assertEqual(absents, ["com.absent"])

    def test_guid_deja_pris_par_un_paquet(self):
        self.ecrire("Packages/packages-lock.json", '{"dependencies": {"com.un": {}}}')
        self.ecrire("Packages/com.un/a.cs.meta", f"guid: {A}\n")
        self.ajouter("Assets/a.cs", A)
        self.assertEqual(self.defauts(), {"GUID en double": [f"{A} : Assets/a.cs, et le paquet com.un"]})


if __name__ == "__main__":
    unittest.main()

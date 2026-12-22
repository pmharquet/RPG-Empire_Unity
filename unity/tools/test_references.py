"""python -m unittest discover -s unity/tools -p test_references.py"""
import contextlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path
from unittest import mock

sys.path.insert(0, str(Path(__file__).resolve().parent))
import references  # noqa: E402

SCRIPT, MATERIAU, PAQUET, FAUX = "a" * 32, "b" * 32, "c" * 32, "d" * 32
TYPES = {
    "UnityEngine.Video.VideoClip": "com.unity.modules.video", "UnityEngine.Animator": "com.unity.modules.animation",
    "UnityEngine.AudioSource": "com.unity.modules.audio"}

RACINE_CS = """
using UnityEngine;
namespace Jeu {
    /// <summary>[SerializeField] private Light _commentaire = null!;</summary>
    public sealed class Racine : Base
    {
        [Tooltip("Soleil ; { de la scène")]
        [SerializeField, Range(0, 1)] private Light _soleil = null!;
        [SerializeField] private Light? _lampe;
        [SerializeField] private float _vitesse = 2f;
        [SerializeField] private Reglages _reglages = null!;
        [SerializeField] private Material[] _materiaux = null!;
        [SerializeField] private Mode _mode;
        private Light _interne = null!;
        public Light Propriete => _soleil;
        public void Methode() { Light locale = null!; }
    }
    [System.Serializable] public sealed class Reglages { public Material sol = null!; public Material? ombre; }
    public enum Mode { Jour, Nuit }
}
"""
BASE_CS = "namespace Jeu { public abstract class Base : UnityEngine.MonoBehaviour { [SerializeField] string _titre = null!; } }"
SCENE = f"""%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &1
GameObject:
  m_Name: Jeu
--- !u!108 &2
Light:
  m_GameObject: {{fileID: 1}}
--- !u!114 &3
MonoBehaviour:
  m_GameObject: {{fileID: 1}}
  m_Script: {{fileID: 11500000, guid: {SCRIPT}, type: 3}}
  m_Name:{' '}
  _titre: "Un titre coup\\xE9
    sur deux lignes: ici"
  _soleil: {{fileID: 2}}
  _lampe: {{fileID: 0}}
  _vitesse: 2
  _reglages:
    sol: {{fileID: 2100000, guid: {MATERIAU},
      type: 2}}
    ombre: {{fileID: 0}}
  _materiaux:
  - {{fileID: 2100000, guid: {MATERIAU}, type: 2}}
  - {{fileID: 2100000, guid: {PAQUET}, type: 2}}
  _mode: 0
"""
MATERIAU_YAML = f"""%YAML 1.1
--- !u!21 &2100000
Material:
  m_Shader: {{fileID: 1, guid: {PAQUET}, type: 3}}
"""


class References(unittest.TestCase):
    def setUp(self):
        temporaire = tempfile.TemporaryDirectory()
        self.addCleanup(temporaire.cleanup)
        self.projet = Path(temporaire.name)
        remplacement = mock.patch.object(references, "lire_types_modules", return_value=TYPES)
        remplacement.start()
        self.addCleanup(remplacement.stop)

        self.declarer("com.jeu.rendu")
        self.ecrire("Packages/packages-lock.json", json.dumps({"dependencies": {
            "com.jeu.rendu": {"dependencies": {"com.unity.modules.audio": "1.0.0"}},
            "com.jeu.autre": {"dependencies": {}}}}))
        for nom in ("com.jeu.rendu", "com.jeu.autre", "com.unity.modules.audio"):
            self.ecrire(f"Packages/{nom}/package.json", "{}")
        self.ecrire("Packages/com.jeu.rendu/sol.mat.meta", f"guid: {PAQUET}\n")
        self.ecrire("Packages/com.jeu.rendu/Rendu.asmdef", '{"name": "Jeu.Rendu"}')
        self.ajouter("Assets/Racine.cs", RACINE_CS, SCRIPT)
        self.ajouter("Assets/Base.cs", BASE_CS, "1" * 32)
        self.ajouter("Assets/sol.mat", MATERIAU_YAML, MATERIAU)
        self.ajouter("Assets/Jeu.unity", SCENE, "2" * 32)

    def ecrire(self, chemin, contenu):
        fichier = self.projet / chemin
        fichier.parent.mkdir(parents=True, exist_ok=True)
        fichier.write_text(contenu, encoding="utf-8")

    def ajouter(self, chemin, contenu, guid):
        self.ecrire(chemin, contenu)
        self.ecrire(chemin + ".meta", f"guid: {guid}\n")

    def declarer(self, *paquets):
        self.ecrire("Packages/manifest.json", json.dumps({"dependencies": dict.fromkeys(paquets, "1.0.0")}))

    def modifier(self, chemin, avant, apres):
        texte = (self.projet / chemin).read_text(encoding="utf-8")
        self.assertEqual(texte.count(avant), 1, avant)
        self.ecrire(chemin, texte.replace(avant, apres))

    def defauts(self):
        return {titre: lignes for titre, lignes in references.verifier(self.projet).items() if lignes}

    def verifier_champ(self, attendu):
        self.assertEqual(self.defauts(), {"Champs obligatoires vides": [f"Assets/Jeu.unity : Jeu/Racine.{attendu}"]})

    def test_projet_sain(self):
        self.assertEqual(self.defauts(), {})
        sortie = io.StringIO()
        with contextlib.redirect_stdout(sortie):
            self.assertEqual(references.main(["--projet", str(self.projet)]), 0)
        self.assertIn("Champs obligatoires vides : 0", sortie.getvalue())

    def test_reference_videe(self):
        self.modifier("Assets/Jeu.unity", "_soleil: {fileID: 2}", "_soleil: {fileID: 0}")
        self.verifier_champ("_soleil")

    def test_champ_ajoute_apres_la_scene(self):
        self.modifier("Assets/Jeu.unity", "  _soleil: {fileID: 2}\n", "")
        self.verifier_champ("_soleil (absent du fichier, enregistré avant l'ajout du champ)")

    def test_champ_facultatif_absent(self):
        self.modifier("Assets/Jeu.unity", "  _lampe: {fileID: 0}\n", "")
        self.assertEqual(self.defauts(), {})

    def test_champ_herite(self):
        self.modifier("Assets/Jeu.unity", '"Un titre coup\\xE9\n    sur deux lignes: ici"', "")
        self.verifier_champ("_titre")

    def test_champ_d_une_classe_serialisable(self):
        self.modifier("Assets/Jeu.unity", f"sol: {{fileID: 2100000, guid: {MATERIAU},\n      type: 2}}", "sol: {fileID: 0}")
        self.verifier_champ("_reglages.sol")

    def test_element_de_liste_vide(self):
        self.modifier("Assets/Jeu.unity", f"  - {{fileID: 2100000, guid: {PAQUET}, type: 2}}", "  - {fileID: 0}")
        self.verifier_champ("_materiaux[1]")

    def test_liste_vide(self):
        self.modifier("Assets/Jeu.unity", f"""  _materiaux:
  - {{fileID: 2100000, guid: {MATERIAU}, type: 2}}
  - {{fileID: 2100000, guid: {PAQUET}, type: 2}}
""", "  _materiaux: []\n")
        self.verifier_champ("_materiaux (liste vide)")

    def test_materiau_sans_shader(self):
        self.modifier("Assets/sol.mat", f"{{fileID: 1, guid: {PAQUET}, type: 3}}", "{fileID: 0}")
        self.assertEqual(self.defauts(), {"Champs obligatoires vides": ["Assets/sol.mat : m_Shader"]})

    def test_guid_faux(self):
        self.modifier("Assets/sol.mat", PAQUET, FAUX)
        self.assertEqual(self.defauts(), {
            "GUID introuvables": [f"Assets/sol.mat:4 : m_Shader: {{fileID: 1, guid: {FAUX}, type: 3}}"]})

    def test_guid_d_un_paquet_non_declare(self):
        self.ecrire("Packages/com.jeu.autre/x.mat.meta", f"guid: {FAUX}\n")
        self.modifier("Assets/sol.mat", PAQUET, FAUX)
        self.assertEqual(list(self.defauts()), ["GUID introuvables"])
        self.declarer("com.jeu.rendu", "com.jeu.autre")
        self.assertEqual(self.defauts(), {})

    def test_reference_interne_cassee(self):
        self.modifier("Assets/Jeu.unity", "_soleil: {fileID: 2}", "_soleil: {fileID: 77}")
        self.assertEqual(self.defauts(), {"Références internes cassées": ["Assets/Jeu.unity:16 : _soleil: {fileID: 77}"]})

    def test_script_sans_sa_classe(self):
        self.modifier("Assets/Racine.cs", "class Racine", "class Renommee")
        self.assertEqual(self.defauts(), {
            "Scripts manquants": ["Assets/Jeu.unity : Jeu/Assets/Racine.cs ne contient pas la classe Racine"]})

    def test_composant_sans_script(self):
        self.modifier("Assets/Jeu.unity", f"{{fileID: 11500000, guid: {SCRIPT}, type: 3}}", "{fileID: 0}")
        self.assertEqual(self.defauts(), {"Scripts manquants": ["Assets/Jeu.unity : Jeu/composant 3 sans script"]})

    def test_module_retire(self):
        self.ajouter("Assets/Intro.cs", "using UnityEngine.Video; class Intro { VideoClip _film; }", "3" * 32)
        self.assertEqual(self.defauts(), {"Modules et paquets absents de manifest.json": [
            "com.unity.modules.video : VideoClip dans Intro.cs"]})
        self.declarer("com.jeu.rendu", "com.unity.modules.video")
        self.ecrire("Packages/com.unity.modules.video/package.json", "{}")
        self.assertEqual(self.defauts(), {})

    def test_methode_d_extension_d_un_module(self):
        self.ajouter("Assets/Photo.cs", "class Photo { byte[] F(Texture2D t) => t.EncodeToPNG(); }", "3" * 32)
        self.assertEqual(self.defauts(), {"Modules et paquets absents de manifest.json": [
            "com.unity.modules.imageconversion : EncodeToPNG dans Photo.cs"]})

    def test_module_transitif_et_homonyme(self):
        # AudioSource vient d'une dépendance ; Animator n'est ici que le nom d'une propriété.
        self.ajouter("Assets/Son.cs", """using UnityEngine;
            class Son { AudioSource _source; Lecteur Animator => _lecteur; void F() { Animator.Lire(); } }""", "3" * 32)
        self.assertEqual(self.defauts(), {})

    def test_assembly_d_un_paquet_non_declare(self):
        self.ajouter("Assets/Jeu.asmdef", '{"name": "Jeu", "references": ["Jeu.Rendu"]}', "3" * 32)
        self.assertEqual(self.defauts(), {})
        self.modifier("Assets/Jeu.asmdef", '"Jeu.Rendu"', '"Unity.Autre"')
        self.assertEqual(self.defauts(), {"Modules et paquets absents de manifest.json": [
            "Unity.Autre : cité par Assets/Jeu.asmdef, fourni par aucun paquet déclaré"]})

    def test_editeur_absent_n_est_pas_un_succes(self):
        with mock.patch.object(references, "lire_types_modules", return_value={}):
            self.assertEqual(list(self.defauts()), ["Contrôles impossibles"])


if __name__ == "__main__":
    unittest.main()

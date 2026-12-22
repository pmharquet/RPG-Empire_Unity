"""python -m unittest discover -s unity/tools -p test_interface.py"""
import contextlib
import io
import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import interface  # noqa: E402
from interface import (  # noqa: E402
    AJOUTS, CLASSES, CODE, CONTENU, FICHIERS, IMPORTATEURS, INUTILES, INVENTAIRE, JAVA, NOMS, TEXTES, VARIABLES)

VUE_HUD = CODE + "Hud/HudView.cs"
MODELE_HUD = CONTENU + "Hud/Hud.uxml"
FEUILLE_HUD = CONTENU + "Hud/Hud.uss"
FEUILLE_COMMUNE = CONTENU + "Common/Common.uss"
EDITEUR = "Assets/RpgEmpire/Editor/"


class ControleDeLInterface(unittest.TestCase):
    """Un HUD relié par son nom et un menu relié par son composant ; chaque test casse une chose."""

    def setUp(self):
        temporaire = tempfile.TemporaryDirectory()
        self.addCleanup(temporaire.cleanup)
        self.projet = Path(temporaire.name)
        self.contenu("Common/RpgEmpire.tss", '@import url("unity-theme://default");\n@import url("Common.uss");')
        self.contenu("Common/Common.uss", """
            :root { --rpg-font: url("Fonts/Sans.ttf"); -unity-font-definition: var(--rpg-font); }
            .rpg-row,
            .rpg-row--on:hover { }""")
        self.contenu("Common/Fonts/Sans.ttf")
        self.contenu("Hud/Hud.uss", """
            .rpg-hud { color: red; }
            .rpg-hud__weapon--HB01 { background-image: url("a.png"); }""")
        self.contenu("Hud/a.png")
        self.modele("Hud/Hud", '<ui:Label name="zone" class="rpg-hud" />\n<ui:VisualElement name="weapon" />')
        self.vue("Hud/HudView", """
            root.Require<Label>("zone"); root.Q<VisualElement>("weapon");
            Add("rpg-row", "rpg-row--on", "rpg-hud__weapon--");""")
        self.code("Common/Extensions.cs", """
            public static class Extensions {
                public static T Require<T>(this VisualElement parent, string name) where T : VisualElement =>
                    parent.Q<T>(name); }""")
        self.reference('String titre = "Nom : " + nom + " !";', {})

    def ecrire(self, chemin, texte):
        fichier = self.projet / chemin
        fichier.parent.mkdir(parents=True, exist_ok=True)
        fichier.write_text(texte, encoding="utf-8")
        fichier.with_name(fichier.name + ".meta").write_text("guid: 0\n", encoding="utf-8")

    def contenu(self, chemin, texte=""):
        self.ecrire(CONTENU + chemin, texte)

    def code(self, chemin, texte):
        self.ecrire(CODE + chemin, texte)

    def modele(self, chemin, corps, feuille=None):
        nom = feuille or chemin.split("/")[-1] + ".uss"
        self.contenu(
            chemin + ".uxml", f'<ui:UXML xmlns:ui="UnityEngine.UIElements">\n<Style src="{nom}" />\n{corps}\n</ui:UXML>')

    def vue(self, chemin, corps, base="", modificateurs="public sealed"):
        nom = chemin.split("/")[-1]
        heritage = f" : {base}" if base else ""
        self.code(chemin + ".cs", f"namespace X {{ {modificateurs} class {nom}{heritage} {{ void F() {{ {corps} }} }} }}")

    def reference(self, java, ajouts):
        self.ecrire(JAVA + "/Menu.java", f"class Menu {{ {java} }}")
        self.ecrire(INVENTAIRE, "- [ ] **CHOIX-01** (validé) a\n- [ ] **CHOIX-02** (refusé) b\n- [ ] **BUG-01** c\n")
        self.ecrire(AJOUTS, json.dumps(ajouts, ensure_ascii=False, indent=0))

    def modifier(self, chemin, avant, apres):
        fichier = self.projet / chemin
        texte = fichier.read_text(encoding="utf-8")
        self.assertEqual(texte.count(avant), 1, avant)
        fichier.write_text(texte.replace(avant, apres), encoding="utf-8")

    def ajouter_menus(self):
        """Deux écrans du même sujet, dont l'un est partagé entre deux vues qui reçoivent chacune leur élément."""
        self.contenu("Menus/Menus.uss")
        self.modele("Menus/Menus", """<ui:VisualElement name="main"><ui:Label name="title" /></ui:VisualElement>
            <ui:VisualElement name="pause"><ui:Label name="message" /></ui:VisualElement>""")
        self.modele("Menus/Leave", '<ui:Label name="question" />', "Menus.uss")
        self.vue("Menus/MainView", 'root.Require<Label>("title");')
        self.vue("Menus/PauseView", 'root.Require<Label>("message");')
        self.vue("Menus/ConfirmationView", 'root.Require<Label>("question");')
        self.vue("Menus/MenusRoot", """
            VisualElement root = _host.Add(_template, UiLayer.Menu);
            var main = root.Require<VisualElement>("main");
            _parts = new IDisposable[] {
                new MainView(main, Create(1, 2)), new PauseView(root.Require<VisualElement>("pause")),
                new ConfirmationView(Add(_leave)) };""")
        self.ecrire(EDITEUR + "Scenes/Scene.cs", """
            private const string Root = "Assets/RpgEmpire/";
            private const string Ui = Root + "Content/UI/";
            [(typeof(MenusRoot), "_template")] = Ui + "Menus/Menus.uxml",
            [(typeof(MenusRoot), "_leave")] = Ui + "Menus/Leave.uxml",""")

    def defauts(self):
        controle = interface.Interface(self.projet, interface.Reference(self.projet))
        return {t: lignes for t, lignes in controle.verifier().items() if lignes}

    def attendre(self, titre, *lignes):
        self.assertEqual(self.defauts(), {titre: list(lignes)})

    def executer(self):
        sortie = io.StringIO()
        with contextlib.redirect_stdout(sortie):
            return interface.main(["--projet", str(self.projet), "--depot", str(self.projet)]), sortie.getvalue()

    def test_projet_sain(self):
        self.ajouter_menus()
        self.assertEqual(self.defauts(), {})
        code, sortie = self.executer()
        self.assertEqual(code, 0)
        self.assertIn("3 vues reliées", sortie)

    # --- Noms ---

    def test_nom_absent(self):
        self.modifier(VUE_HUD, '"zone"', '"zonne"')
        self.attendre(NOMS, f"{VUE_HUD}:2 : « zonne » (Label) dans Hud.uxml")
        self.assertEqual(self.executer()[0], 1)

    def test_nom_present_mais_d_un_autre_type(self):
        self.modifier(VUE_HUD, 'Require<Label>("zone");', 'Require<Button>("zone"); root.Q<TextElement>("zone");')
        self.attendre(NOMS, f"{VUE_HUD}:2 : « zone » (Button) dans Hud.uxml")

    def test_toutes_les_formes_de_recherche(self):
        self.vue("Hud/HudView", """
            const string Name = "f1"; root.Q("f2"); root.Q(name: "f3"); root.Query<Label>("f4"); Find<Label>("f5");
            Require<Label>(root, "f6"); root.Q<Label>(Name); root.Q<Label>(parameter);
            // root.Q<Label>("commentaire");
            T Find<T>(string name) where T : VisualElement => root.Q<T>(name);""")
        noms = sorted(ligne.split("«")[1][1:3] for ligne in self.defauts()[NOMS])
        self.assertEqual(noms, ["f1", "f2", "f3", "f4", "f5", "f6"])

    def test_chaque_vue_a_son_modele(self):
        self.contenu("Quests/Quests.uss")
        self.modele("Quests/Board", '<ui:Label name="author" />', "Quests.uss")
        self.modele("Quests/Journal", '<ui:Label name="status" />', "Quests.uss")
        self.vue("Quests/JournalView", 'root.Q<Label>("author");')
        self.vue("Quests/Panel", 'root.Q<Label>("author");')
        self.attendre(NOMS, CODE + "Quests/JournalView.cs:1 : « author » (Label) dans Journal.uxml")

    def test_une_vue_herite_des_demandes_de_sa_base(self):
        self.vue("Hud/BaseView", 'root.Q<Label>("coins"); AddToClassList("rpg-tab");', modificateurs="public abstract")
        self.contenu("Shop/Shop.uss", ".rpg-tab { }")
        self.modele("Shop/Shop", '<ui:Label name="tab" />')
        self.vue("Shop/ShopView", 'root.Q<Label>("tab");', base="BaseView")
        self.attendre(NOMS, CODE + "Hud/BaseView.cs:1 : « coins » (Label) dans Shop.uxml")

    # --- Lien entre composant, modèle et vue ---

    def test_nom_present_hors_de_l_element_recu(self):
        self.ajouter_menus()
        self.modifier(CODE + "Menus/PauseView.cs", '"message"', '"title"')
        self.attendre(NOMS, CODE + "Menus/PauseView.cs:1 : « title » (Label) dans Menus.uxml, sous « pause »")

    def test_modele_echange(self):
        self.ajouter_menus()
        self.modifier(CODE + "Menus/MenusRoot.cs", "Add(_leave)", "Add(_template)")
        self.attendre(NOMS, CODE + "Menus/ConfirmationView.cs:1 : « question » (Label) dans Menus.uxml")

    def test_element_absent_cherche_par_le_composant(self):
        self.ajouter_menus()
        self.modifier(CODE + "Menus/MenusRoot.cs", '"pause"', '"pose"')
        self.attendre(NOMS, CODE + "Menus/MenusRoot.cs:5 : « pose » (VisualElement) dans Menus.uxml")

    def test_element_cherche_par_le_composant_sous_le_mauvais_parent(self):
        self.ajouter_menus()
        self.modifier(CODE + "Menus/MenusRoot.cs", "_parts =", 'main.Require<Label>("title");\nvar lost = main.Require<Label>("message"); _parts =')
        self.attendre(NOMS, CODE + "Menus/MenusRoot.cs:5 : « message » (Label) dans Menus.uxml, sous « main »")

    def test_modele_relie_absent(self):
        self.ajouter_menus()
        self.modifier(EDITEUR + "Scenes/Scene.cs", "Menus/Leave.uxml", "Menus/Lost.uxml")
        self.attendre(FICHIERS, f"{EDITEUR}Scenes/Scene.cs:5 : {CONTENU}Menus/Lost.uxml")

    # --- Classes ---

    def test_classes_du_code(self):
        self.modifier(VUE_HUD, 'Add("rpg-row", "rpg-row--on",', """
            const string On = "rpg-row--on"; const string Lost = "rpg-hud__arme--";
            row.AddToClassList("rpg-row"); row.EnableInClassList(On, true); row.AddToClassList("unity-label");
            row.AddToClassList("sans-prefixe"); Create("rpg-oubliee", $"rpg-hud__weapon--{id}",""")
        self.attendre(CLASSES, f"{VUE_HUD}:4 : rpg-hud__arme--", f"{VUE_HUD}:6 : rpg-oubliee", f"{VUE_HUD}:6 : sans-prefixe")

    def test_classe_retiree_de_la_feuille(self):
        self.modifier(FEUILLE_HUD, ".rpg-hud {", ".unity-label {")
        self.attendre(CLASSES, f"{MODELE_HUD}:3 : rpg-hud")

    def test_classe_definie_dans_une_feuille_non_chargee(self):
        self.contenu("Menus/Menus.uss")
        self.modele("Menus/Menus", '<ui:Label name="title" class="rpg-hud rpg-row" />')
        self.vue("Menus/MenusView", 'root.Q<Label>("title"); AddToClassList("rpg-hud");')
        self.attendre(CLASSES, CONTENU + "Menus/Menus.uxml:3 : rpg-hud", CODE + "Menus/MenusView.cs:1 : rpg-hud")

    def test_classe_cherchee(self):
        self.modifier(MODELE_HUD, 'class="rpg-hud"', 'class="rpg-hud rpg-slide"')
        self.modifier(VUE_HUD, "Add(", 'root.Query(className: "rpg-slide"); root.Q<Label>(null, "rpg-nulle-part"); Add(')
        self.attendre(CLASSES, f"{VUE_HUD}:3 : rpg-nulle-part, cherchée mais posée nulle part")

    # --- Variables et fichiers ---

    def test_variable_absente(self):
        self.modifier(FEUILLE_HUD, "color: red;", """--local: 1px; width: var(--local); color: var(--rpg-font);
            height: var(--perdue); left: var(--facultative, 0);""")
        self.attendre(VARIABLES, f"{FEUILLE_HUD}:3 : --perdue")

    def test_variable_d_une_autre_feuille_du_meme_ecran(self):
        self.contenu("Hud/Couleurs.uss", ":root { --partagee: red; }")
        self.modifier(FEUILLE_HUD, "red", "var(--partagee)")
        self.assertEqual(self.defauts()[VARIABLES], [f"{FEUILLE_HUD}:2 : --partagee"])
        self.modifier(MODELE_HUD, '<Style src="Hud.uss" />', '<Style src="Hud.uss" /><Style src="Couleurs.uss" />')
        self.assertEqual(self.defauts(), {})

    def test_image_ou_police_manquante(self):
        (self.projet / CONTENU / "Hud/a.png").unlink()
        (self.projet / CONTENU / "Common/Fonts/Sans.ttf.meta").unlink()
        self.attendre(
            FICHIERS, f"{FEUILLE_COMMUNE}:2 : Fonts/Sans.ttf, sans son .meta", f"{FEUILLE_HUD}:3 : a.png")

    def test_fichiers_cites_a_la_casse_exacte(self):
        self.modifier(FEUILLE_HUD, "color: red;", """
            /* url("commentaire.png") */
            background-image: url('A.png'); -unity-font: resource("Fonts/Lost"); cursor: url(a.png);
            background-image: url("project://database/Assets/RpgEmpire/Content/UI/Hud/a.png?fileID=1");
            background-image: url("/Assets/perdu.png");""")
        self.attendre(
            FICHIERS, *(f"{FEUILLE_HUD}:{c}" for c in ("4 : A.png", "4 : Fonts/Lost", "6 : /Assets/perdu.png")))

    def test_feuille_ou_modele_cite_et_absent(self):
        self.modifier(
            MODELE_HUD, '<ui:Label name="zone"', '<Style src="Hudd.uss" />\n<ui:Template name="Row" src="Row.uxml" />\n<ui:Label name="zone"')
        self.attendre(FICHIERS, f"{MODELE_HUD}:3 : Hudd.uss", f"{MODELE_HUD}:4 : Row.uxml")

    def test_chemins_du_code(self):
        self.modifier(VUE_HUD, "Add(", """
            const string folder = "Assets/RpgEmpire/Content/UI/Hud/";
            Load(folder + "Hud.uxml"); Load(folder + "Perdu.uxml"); Load("Assets/RpgEmpire/Content/UI/Common/RpgEmpire.tss");
            Add(""")
        self.attendre(FICHIERS, f"{VUE_HUD}:5 : {CONTENU}Hud/Perdu.uxml")

    def test_uxml_illisible(self):
        self.modifier(MODELE_HUD, "</ui:UXML>", "")
        with self.assertRaises(SystemExit) as arret:
            self.executer()
        self.assertTrue(str(arret.exception).startswith(f"{MODELE_HUD}:5 : UXML illisible"))

    # --- Styles jamais employés ---

    def test_style_mort(self):
        self.modifier(FEUILLE_HUD, "color: red;", "--morte: 1px; }\n.rpg-hud .rpg-morte, .rpg-hud .unity-label {")
        self.modifier(FEUILLE_COMMUNE, ".rpg-row--on:hover", ".rpg-row--on:hover, .rpg-row--off")
        self.attendre(
            INUTILES, f"{FEUILLE_COMMUNE}:4 : .rpg-row--off", f"{FEUILLE_HUD}:2 : --morte", f"{FEUILLE_HUD}:3 : .rpg-morte")

    def test_classe_employee_par_un_autre_ecran_seulement(self):
        self.contenu("Menus/Menus.uss", ".rpg-hud { }\n.rpg-panel { }")
        self.modele("Menus/Menus", '<ui:Label class="rpg-panel" />')
        self.attendre(INUTILES, CONTENU + "Menus/Menus.uss:1 : .rpg-hud")

    def test_feuille_jamais_chargee(self):
        self.contenu("Hud/Old.uss", ".rpg-old { }")
        self.attendre(INUTILES, CONTENU + "Hud/Old.uss:1 : feuille chargée par aucun écran")

    # --- Importateurs ---

    def test_importateur_sans_forme_de_texture(self):
        importateur = """class Images : AssetPostprocessor {
            // importer.textureShape = TextureImporterShape.Texture2D;
            void OnPreprocessTexture() {
                if (importer.textureShape == TextureImporterShape.TextureCube) { }
                importer.mipmapEnabled = false; } }"""
        self.ecrire(EDITEUR + "Sons.cs", "class Sons : AssetPostprocessor { void OnPreprocessAudio() { } }")
        self.ecrire(EDITEUR + "Images.cs", importateur)
        self.attendre(IMPORTATEURS, f"{EDITEUR}Images.cs:3 : OnPreprocessTexture ne fixe pas textureShape")
        self.ecrire(EDITEUR + "Images.cs", importateur.replace("mipmapEnabled = false", "textureShape = TextureImporterShape.Texture2D"))
        self.assertEqual(self.defauts(), {})

    # --- Textes ---

    def afficher(self, corps):
        self.code("Hud/Texts.cs", f"static class Texts {{ {corps} }}")

    def test_textes_du_java(self):
        self.reference('a("Nom : " + nom); b("Retour \\"G\\" au jeu"); c("Partie " + "finie");', {})
        self.modifier(MODELE_HUD, '<ui:Label name="zone"', '<ui:Label text="Partie finie" name="zone"')
        self.afficher("""
            string a = $"<b>Nom : {item.Name}</b>"; // "Un commentaire"
            string b = "Retour \\"{Back}\\" au jeu";
            string c = "Partie "
                + "finie";
            string d = "rpg-row"; var e = new Regex("Motif seul"); throw new Exception("Une erreur");""")
        self.assertEqual(self.defauts(), {})

    def test_texte_absent_du_java(self):
        self.reference('a("Nom : "); System.out.println("Journal du jeu");', {})
        self.modifier(MODELE_HUD, '<ui:Label name="zone"', '<ui:Label text="Nom :" name="zone"')
        self.afficher('string a = "Nom : {0} trouvé";\nstring b = "Journal du jeu";')
        self.attendre(TEXTES, CODE + "Hud/Texts.cs:1 : « Nom : {0} trouvé »", CODE + "Hud/Texts.cs:2 : « Journal du jeu »")
        self.assertEqual(self.executer()[0], 1)

    def test_texte_ajoute_sous_un_numero(self):
        self.afficher('string a = "Un ajout"; string b = "Une réparation";')
        self.reference("", {"CHOIX-01": ["Un ajout"], "BUG-01": ["Une réparation"]})
        self.assertEqual(self.defauts(), {})

    def test_numero_refuse_ou_inconnu(self):
        self.afficher('string a = "Un ajout";')
        self.reference("", {"CHOIX-02": ["Un ajout"], "CHOIX-99": []})
        self.attendre(TEXTES, f"{AJOUTS}:2 : CHOIX-02 refusé", f"{AJOUTS}:5 : CHOIX-99 absent de l'inventaire")

    def test_texte_range_pour_rien(self):
        self.reference('a("Un ajout");', {"CHOIX-01": ["Un ajout", "Disparu"]})
        self.afficher('string a = "Un ajout";')
        self.attendre(TEXTES, f"{AJOUTS}:3 : « Un ajout » rangé pour rien", f"{AJOUTS}:4 : « Disparu » rangé pour rien")


if __name__ == "__main__":
    unittest.main()

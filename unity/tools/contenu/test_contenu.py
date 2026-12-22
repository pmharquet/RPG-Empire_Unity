"""Rien du jeu Java ne manque dans Unity sans raison déclarée, et le contrôle voit bien ce qu'on retire.

    python -m unittest discover -s unity/tools/contenu

CONTENU_REFS="a b c" contrôle la fusion de ces branches au lieu du dossier de travail.
"""
import copy
import os
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import controler as c  # noqa: E402

UI, DONNEES = c.UNITY + "Runtime/UI/", c.UNITY + "Data/"


class ArbreModifie:
    """Un arbre dont on retire des fichiers ou remplace un texte."""

    def __init__(self, arbre, retires=(), remplacements=()):
        self.origine = arbre
        self.blobs = {chemin: blob for chemin, blob in arbre.blobs.items() if chemin not in retires}
        self.contenus = {}
        for chemin, avant, apres in remplacements:
            texte = self.contenus.get(chemin) or c.texte(arbre, chemin)
            if avant not in texte:
                raise AssertionError(f"{chemin} ne contient pas « {avant} »")
            self.contenus[chemin] = texte.replace(avant, apres)
            self.blobs[chemin] = "modifié"

    def lire(self, chemin):
        return self.contenus[chemin].encode() if chemin in self.contenus else self.origine.lire(chemin)


class TestContenu(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.java = c.lire_java()
        cls.unity = c.lire_unity(os.environ.get("CONTENU_REFS", "").split())
        cls.declarations = c.lire_declarations()

    def erreurs(self, retires=(), remplacements=(), declarations=None):
        arbre = ArbreModifie(self.unity, retires, remplacements)
        return c.controler(self.java, arbre, declarations or self.declarations)[2]

    def cible(self, source):
        existe, cible, _ = c.destinations(self.java, c.JeuUnity(self.unity))[source]
        self.assertTrue(existe, source)
        return cible

    def test_rien_ne_manque(self):
        self.assertEqual([], self.erreurs())

    def test_voit_un_fichier_retire(self):
        for source in ("assets/Audio/SFX/Weapon/ONE_SLASH1.mp3", "assets/PNJ/damien.png", "assets/PPT/3.png",
                       "assets/Anim/RPG_Empire_launching_animation/frame_0076.png", "assets/exclamation.png",
                       "assets/mobs/orc1/orc1_hurt_full.png", "assets/rpg-map.tmx"):
            with self.subTest(source):
                retire = self.unity.blobs[self.cible(source)]
                copies = {chemin for chemin, blob in self.unity.blobs.items() if blob == retire}
                self.assertIn(f"fichier perdu : {source} ", "\n".join(self.erreurs(retires=copies)))

    def test_voit_un_texte_change_ou_retire(self):
        cas = [
            (DONNEES + "dialogues.json", "Depuis que je suis arrivée à", "Depuis que je suis arrivee à", "dialogues.json/Morgane:1"),
            (DONNEES + "quests.json", "Une ouïe Gobeline", "Une ouie Gobeline", "quests.json/title:5"),
            (DONNEES + "quests.json", "Rapportez-lui 10 peaux", "Rapportez lui 10 peaux", "quests.json/description:1"),
            (DONNEES + "items.json", "Épée en fer", "Epée en fer", "shop.json/nom:Épée en fer"),
            (DONNEES + "npcs.json", "Jean-Benoit", "Jean Benoit", "Main.java:initializePNJ « Jean-Benoit »"),
            (c.UNITY + "Editor/Map/Planning/MapObjectsJson.cs", '"zone", WriteZone', '"mob", WriteZone', "rpg-map.tmx/zone:8 « Île »"),
            (UI + "Dialogue/DialogueView.cs", "= Oui", "= oui", "dialogues.json/Duc_Michel:7"),
            (UI + "Quests/QuestListView.cs", "WindowText.Mark(", "(", "quest/Quest.java"),
            (UI + "Menus/PausePresenter.cs", "Partie sauvegardée !", "Partie sauvegardée.", "screen/PauseScreen.java"),
            (c.UNITY + "Content/UI/Quests/QuestJournal.uxml", "Description :", "", "quest/QuestPlayer.java"),
            (c.UNITY + "Runtime/Input/RpgEmpire.inputactions", "<Keyboard>/g", "<Keyboard>/h", "touche/Main.java:G"),
        ]
        for chemin, avant, apres, attendu in cas:
            with self.subTest(attendu):
                self.assertIn(f"texte perdu : {attendu}", "\n".join(self.erreurs(remplacements=[(chemin, avant, apres)])))

    def test_refuse_une_absence_sans_raison(self):
        unity = c.JeuUnity(self.unity)
        cibles = c.destinations(self.java, unity)
        controles = {
            "fichiers": lambda reste: c.controler_fichiers(self.java, unity, reste, cibles)[1],
            "textes": lambda reste: c.ControleTextes(self.java, unity, reste).controler()[1],
        }
        for famille, controle in controles.items():
            for i, retiree in enumerate(self.declarations[famille]):
                with self.subTest(retiree.get("motif") or retiree["texte"]):
                    reste = self.declarations[famille][:i] + self.declarations[famille][i + 1:]
                    self.assertIn(f"{famille[:-1]} perdu : ", "\n".join(controle(reste)))

    def test_refuse_un_choix_refuse(self):
        inventaire = c.texte(self.unity, c.INVENTAIRE)
        self.assertRegex(inventaire, r"\*\*CHOIX-26\*\* \(validé\)")
        refus = [(c.INVENTAIRE, "**CHOIX-26** (validé)", "**CHOIX-26** (refusé)")]
        self.assertIn("écart refusé : shop.json/description:Porc « Blablabla », CHOIX-26 refusé", self.erreurs(remplacements=refus))

    def test_refuse_une_raison_fausse_ou_inutile(self):
        fausse, inutile = copy.deepcopy(self.declarations), copy.deepcopy(self.declarations)
        fausse["fichiers"] = [d for d in fausse["fichiers"] if d["motif"] != "assets/Player/Empty.png"]
        fausse["fichiers"].append({"motif": "assets/Player/Empty.png", "usage": c.INUTILISE, "raison": "faux"})
        self.assertIn("ce qui est faux", "\n".join(self.erreurs(declarations=fausse)))
        inutile["textes"].append({"source": "Main.java", "texte": "Bonjour", "sort": "retiré", "raison": "inutile"})
        self.assertIn("déclaration de texte sans objet : Main.java « Bonjour »", self.erreurs(declarations=inutile))


if __name__ == "__main__":
    unittest.main()

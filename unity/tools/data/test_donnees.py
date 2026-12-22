"""python -m unittest discover -s unity/tools/data"""
import copy
import re
import unittest

import convertir
import valider


class LectureLibgdx(unittest.TestCase):
    def test_syntaxe_permissive(self):
        texte = '{"a":[\n{\n\tb: L\'arc. Oui\n\tc: {}\n\td: "x, \\"y\\""\n\te: -3\n}\n{ f: true, g: null }\n]}'
        self.assertEqual(convertir.lire_libgdx(texte), {
            "a": [{"b": "L'arc. Oui", "c": {}, "d": 'x, "y"', "e": -3}, {"f": True, "g": None}]})

    def test_document_tronque(self):
        for texte in ("", "{a: 1", "[1", "{a}", "{} x", "{a: 1\na: 2}"):
            with self.subTest(texte), self.assertRaises(convertir.ErreurConversion):
                convertir.lire_libgdx(texte)


class Couverture(unittest.TestCase):
    def setUp(self):
        self.sources = convertir.charger_sources()
        self.sorties = convertir.convertir(self.sources)

    def refuse(self):
        with self.assertRaises(convertir.ErreurConversion):
            convertir.controler(self.sources, self.sorties)

    def test_toutes_les_valeurs_sont_comptees(self):
        lignes = convertir.controler(self.sources, self.sorties)
        attendu = sum(convertir.feuilles(source) for source in self.sources.values())
        self.assertEqual(sum(nombre for _, nombre, _, _ in lignes), attendu)

    def test_champ_inconnu(self):
        self.sources["quetes"][0]["nouveau"] = 1
        self.refuse()

    def test_prix_altere(self):
        self.sorties["items.json"]["items"][9]["value"] += 1
        self.refuse()

    def test_texte_altere(self):
        self.sorties["quests.json"]["quests"][2]["description"] += "."
        self.refuse()

    def test_fichiers_a_jour(self):
        for nom, donnees in self.sorties.items():
            texte = (convertir.SORTIE / nom).read_text(encoding="utf-8")
            self.assertEqual(texte, convertir.serialiser(donnees), nom)


VOISINS_ABSENTS = [nom for nom in valider.SCHEMAS_VOISINS if not (valider.DATA / f"{nom}.json").exists()]


@unittest.skipIf(VOISINS_ABSENTS, f"fichiers d'autres modules absents de Data/ : {VOISINS_ABSENTS}")
class Validation(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.donnees, cls.schemas = valider.charger(valider.DATA)

    def test_donnees_livrees(self):
        self.assertEqual(valider.valider(self.donnees, self.schemas), [])

    def test_description_nomme_la_cible_et_la_quantite(self):
        noms = {e["id"]: e["name"] for e in self.donnees["items"]["items"] + self.donnees["monsters"]["monsters"]}
        for quete in self.donnees["quests"]["quests"]:
            objectif, texte = quete["objective"], quete["description"].lower()
            for mot in [*re.findall(r"\w+", noms[objectif["targetId"]].lower()), str(objectif["quantity"])]:
                with self.subTest(quete=quete["id"], mot=mot):
                    self.assertRegex(texte, rf"\b{mot}[sx]?\b")

    def test_quete_repetable_a_prix_coutant(self):
        donnees = copy.deepcopy(self.donnees)
        donnees["quests"]["quests"][7].update(repeatable=True, reward={"itemId": "piece-astrale", "quantity": 150})
        self.assertEqual(valider.valider(donnees, self.schemas), [])

    def test_defauts_detectes(self):
        def objet(d, cle):
            return next(o for o in d["items"]["items"] if o["id"] == cle)

        def quete(d, cle):
            return next(q for q in d["quests"]["quests"] if q["id"] == cle)

        cas = {
            "type boolean attendu": lambda d: quete(d, 1).update(repeatable="oui"),
            "type integer attendu": lambda d: objet(d, "potion").update(value=True),
            "champ inconnu": lambda d: objet(d, "potion").update(prix=3),
            "champ name manquant": lambda d: objet(d, "potion").pop("name"),
            "inférieur à 0": lambda d: objet(d, "potion").update(value=-1),
            "supérieur à 3": lambda d: objet(d, "epee-fer").update(tier=4),
            "ne respecte pas": lambda d: objet(d, "potion").update(id="Potion"),
            "identifiant d'objet en double": lambda d: d["items"]["items"].append(objet(d, "potion")),
            "objet hache : manquant": lambda d: d["items"]["items"].remove(objet(d, "hache")),
            "hors du contrat": lambda d: objet(d, "hache").update(id="hachette"),
            "description provisoire": lambda d: objet(d, "hache").update(description="Blablabla"),
            "effet incohérent": lambda d: objet(d, "epee-fer").pop("damageBonus"),
            "paliers 1, 2 et 3": lambda d: objet(d, "epee-fer").update(tier=2),
            "healAmount est réservé": lambda d: objet(d, "potion").pop("healAmount"),
            "n'a pas de prix": lambda d: objet(d, "potion").update(value=0),
            "buyable contredit": lambda d: objet(d, "peau-orc").update(buyable=True),
            "champ buyable manquant": lambda d: objet(d, "peau-orc").pop("buyable"),
            "rentable par simple achat (200 pour 150)": lambda d: quete(d, 8).update(repeatable=True),
            "doublon 'potion'": lambda d: d["shop"]["itemIds"].append("potion"),
            "boutique : référence inconnue": lambda d: d["shop"]["itemIds"].append("inconnu"),
            "marchand : référence inconnue": lambda d: d["shop"].update(merchantId="inconnu"),
            "champ inconnu loot": lambda d: d["items"].update(loot=[]),
            "monstre orc : manquant": lambda d: d["monsters"]["monsters"].pop(2),
            "butin de goblin : référence inconnue": lambda d: d["monsters"]["monsters"][0]["loot"][0].update(itemId="x"),
            "peau-orc est impossible à obtenir": lambda d: d["monsters"]["monsters"][2]["loot"].clear(),
            "monsters.json.monsters[0] : champ loot manquant": lambda d: d["monsters"]["monsters"][0].pop("loot"),
            "herbe-soin est impossible à obtenir": lambda d: [h.update(itemId="potion") for h in d["herbs"]["herbs"]],
            "identifiant d'herbe en double": lambda d: d["herbs"]["herbs"].append(d["herbs"]["herbs"][0]),
            "quête 3 : référence inconnue": lambda d: quete(d, 3)["objective"].update(targetId="peau-lapin"),
            "quête 1 : référence inconnue": lambda d: quete(d, 1)["objective"].update(targetId="goblin"),
            "npcId va avec": lambda d: quete(d, 1)["turnIn"].pop("npcId"),
            "quête 8 : manquante": lambda d: d["quests"]["quests"].pop(),
            "nouvelle partie : référence inconnue": lambda d: d["new-game"]["inventory"][0].update(itemId="or"),
        }
        for message, alterer in cas.items():
            with self.subTest(message):
                donnees = copy.deepcopy(self.donnees)
                alterer(donnees)
                erreurs = valider.valider(donnees, self.schemas)
                self.assertTrue(any(message in e for e in erreurs), erreurs)


if __name__ == "__main__":
    unittest.main()

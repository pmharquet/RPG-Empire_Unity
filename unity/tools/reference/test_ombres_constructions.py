"""Preuves du contrôle des ombres des constructions : python -m unittest test_ombres_constructions (depuis ce dossier).

Les fausses captures sont peintes sur le vrai art du Port, avec le vrai relevé, lu là où il se trouve.
"""
import contextlib
import io
import json
import tempfile
import unittest
from dataclasses import replace
from pathlib import Path
from unittest import mock

import numpy as np
from PIL import Image

import objets
import ombres_constructions as oc
from carte import Carte, ErreurReference

PORT = (164, 55, 22, 18)
# Tant que le relevé n'est pas fusionné dans la branche courante.
BRANCHE = "feat/volumes-ombre"
CIELS = {
    "jour": oc.JOUR,
    "19h45": {"lit": [0.5512, 0.4303, 0.4194], "shade": [0.235, 0.2025, 0.2375]},
    "nuit": {"lit": [0.126, 0.15, 0.2], "shade": [0.06, 0.07, 0.1]},
}


def lire(nom):
    try:
        return oc.lire_json(f"{oc.DONNEES}/relief/{nom}.json")
    except ErreurReference:
        return oc.lire_json(f"{oc.DONNEES}/relief/{nom}.json", BRANCHE)


def srgb(lumiere):
    return np.round(255 * np.where(lumiere <= 0.0031308, 12.92 * lumiere, 1.055 * np.maximum(lumiere, 0) ** (1 / 2.4) - 0.055)).astype(np.uint8)


def flouter(ombre, largeur=3):
    """Bord d'ombre fondu, comme celui d'Unity."""
    marge = largeur // 2
    cumul = np.pad(ombre.astype(float), ((0, 0), (marge + 1, marge)), mode="edge").cumsum(axis=1)
    return (cumul[:, largeur:] - cumul[:, :-largeur]) / largeur


class Port(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        try:
            cls.relief, cls.releve = lire("relief"), lire("constructions")
        except ErreurReference as e:
            raise unittest.SkipTest(f"relevé introuvable : {e}")
        cls.constructions, _ = oc.construire(cls.releve, cls.relief)
        cls.carte = Carte()
        cls.donnees = oc.lire_json(objets.OBJETS)
        cls.scene = oc.Scene(cls.carte, cls.constructions, cls.relief, PORT, donnees=cls.donnees)
        cls.toutes = cls.scene.attendue | cls.scene.objets_attendus
        cls.neutre = cls.scene.comp.image[..., :3]

    def peindre(self, ombre, ciel=oc.JOUR):
        part = flouter(ombre)[..., None]
        return srgb(oc.LINEAIRE[self.neutre] * (part * ciel["shade"] + (1 - part) * ciel["lit"]))

    def juger(self, ombre, ciel=oc.JOUR, objets_vus=None):
        """`objets_vus` : ombre des objets, juste par défaut."""
        objets_vus = self.scene.objets_attendus if objets_vus is None else objets_vus
        return oc.controler(self.scene, self.peindre(ombre | objets_vus, ciel), self.neutre, ciel)[0]

    def verdicts(self, rapport):
        return {nom: f["verdict"] for nom, f in rapport["constructions"].items() if f["verdict"] != "non mesurable"}

    def case(self, x0, x1, l0, l1):
        masque = np.zeros(self.scene.x.shape, bool)
        masque[self.scene._zone(x0, x1, l0, l1)] = True
        return masque

    def test_ombre_juste_a_chaque_heure(self):
        for heure, ciel in CIELS.items():
            with self.subTest(heure):
                rapport = self.juger(self.scene.attendue, ciel)
                self.assertEqual((rapport["defauts"], rapport["posees"]), (0, []))
                verdicts = self.verdicts(rapport)
                self.assertGreaterEqual(len(verdicts), 5)
                self.assertEqual(set(verdicts.values()), {"juste"})

    def test_aucune_ombre(self):
        rien = np.zeros_like(self.scene.attendue)
        rapport = self.juger(rien, objets_vus=rien)
        self.assertEqual(set(self.verdicts(rapport).values()), {"absente"})
        self.assertLessEqual({f["verdict"] for f in rapport["objets"]}, {"absente", "non mesurable"})
        self.assertEqual(rapport["posees"], [])
        if "auvents" in self.releve:
            self.assertEqual(rapport["constructions"]["appentis-donjon"]["verdict"], "absente")  # la plus petite : 1272 px

    def test_une_construction_sans_ombre(self):
        """Les autres restent justes : le défaut porte le nom de la bonne construction."""
        i = next(i for i, c in enumerate(self.constructions) if c.nom == "chateau-aile-ouest")
        verdicts = self.verdicts(self.juger(self.scene.attendue & (self.scene.porteur != i)))
        self.assertEqual({n for n, v in verdicts.items() if v != "juste"}, {"chateau-aile-ouest"})
        self.assertEqual(verdicts["chateau-aile-ouest"], "absente")

    def test_ombre_decalee(self):
        """Un décalage de 2 px passe, 6 px non, et la mesure donne le bon signe."""
        for decalage, attendu in ((2, "juste"), (6, "décalée"), (30, "décalée"), (-6, "décalée"), (-20, "décalée")):
            with self.subTest(decalage=decalage):
                rapport = self.juger(np.roll(self.scene.attendue, decalage, axis=1))
                fiches = {nom: f for nom, f in rapport["constructions"].items() if "dx" in f}
                self.assertGreaterEqual(len(fiches), 4)
                for nom, fiche in fiches.items():
                    self.assertEqual(fiche["dx"]["median"], decalage)
                    # Un pignon déplacé vers la gauche déborde à gauche ou raccourcit à droite : autre verdict, même échec.
                    self.assertTrue(attendu in fiche["verdict"] or (attendu != "juste" and fiche["pignon"] and fiche["verdict"] != "juste"))

    def raccourcir(self, nom, n):
        """Ombre attendue, celle de cette construction plus courte de n px à droite, ou plus longue si n est négatif."""
        i = next(i for i, c in enumerate(self.constructions) if c.nom == nom)
        sienne, a = self.scene.porteur == i, self.scene.attendue
        if n < 0:
            allongee = a.copy()
            for k in range(1, -n + 1):
                allongee |= np.roll(sienne, k, axis=1) & (self.scene.genre != oc.RIEN)
            return allongee
        reste = a.copy()
        for k in range(1, n + 1):
            reste &= np.roll(a, -k, axis=1) | ~sienne
        return reste

    def test_raccourci_des_pignons(self):
        """Une maison à pignon nommée peut avoir une ombre plus courte de 16 px, jamais plus longue ; les autres, non."""
        for nom, n, juste in (("chateau-aile-ouest", 14, True), ("chateau-aile-ouest", 30, False), ("chateau-aile-ouest", -8, False),
                              ("chateau-bloc-est", 14, False)):
            with self.subTest(nom, n=n):
                fiche = self.juger(self.raccourcir(nom, n))["constructions"][nom]
                self.assertEqual(fiche["verdict"] == "juste", juste, fiche)

    def test_ecarts_nommes_des_pignons(self):
        """Jusqu'à 25 px de moins, mais seulement à l'endroit nommé ; le rapport dit lequel a servi."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (0, 1, 14, 12), donnees=self.donnees)
        maison = next(i for i, c in enumerate(self.constructions) if c.nom == "ville-3-1")
        faite, egout = self.constructions[maison].endroits[oc.FAITE], (4.5, 5.5)
        neutre = scene.comp.image[..., :3]
        for cas, (bas, haut), px, nommes in (("faîte", faite, 22, {"faîte sur ville-4-4"}), ("faîte trop court", faite, 40, None),
                                             ("égout avant", egout, 22, None),
                                             ("entre les deux", (egout[1] + 0.2, egout[1] + 1.2), 22, None)):
            with self.subTest(cas):
                ombre = scene.attendue | scene.objets_attendus
                lignes = (scene.l[:, 0] > bas) & (scene.l[:, 0] < haut)
                court = np.roll(scene.attendue, -px, axis=1) | (scene.porteur != maison)
                ombre[lignes] &= court[lignes]
                part = flouter(ombre)[..., None]
                jour = srgb(oc.LINEAIRE[neutre] * (part * oc.JOUR["shade"] + (1 - part) * oc.JOUR["lit"]))
                fiche = oc.controler(scene, jour, neutre, oc.JOUR)[0]["constructions"]["ville-3-1"]
                self.assertEqual(fiche["verdict"] == "juste", nommes is not None, fiche)
                if nommes:
                    self.assertEqual(set(fiche["ecarts_nommes"]), nommes)

    def test_haut_du_mur_voisin(self):
        """Là, l'écart est borné en px et en lignes : un peu plus de l'un ou de l'autre échoue."""
        assez, trop_de_lignes, trop_large = (24, 4, True), (24, 9, False), (31, 4, False)
        for nom, receveur, cas in (("ville-30-20", "ville-34-21", ((24, 12, True), (24, 17, False))),
                                   ("ville-44-38", "ville-48-46", (assez, trop_de_lignes, trop_large)),
                                   ("cathedrale-nef", "cathedrale-transept", (assez, trop_de_lignes, trop_large))):
            maison, mur = (next(i for i, c in enumerate(self.constructions) if c.nom == n) for n in (nom, receveur))
            haut = max(s[4] for s in self.constructions[mur].surfaces if s[0] == oc.MUR)
            x = next(b["x1"] for b in self.releve["batiments"] if b["id"] == nom) + 1
            scene = oc.Scene(self.carte, self.constructions, self.relief, (x - 2, haut - 4, 6, 6), donnees=self.donnees)
            neutre = scene.comp.image[..., :3]
            sienne = (scene.porteur == maison) & (scene.proprietaire == mur) & (scene.l < haut)
            for px, n, juste in cas:
                with self.subTest(nom, px=px, lignes=n):
                    lignes = np.flatnonzero(sienne.sum(axis=1) >= px)[:n]
                    self.assertEqual(lignes.size, n)
                    ombre = scene.attendue | scene.objets_attendus
                    for y in lignes:
                        ombre[y, np.flatnonzero(sienne[y])[-px:]] = False
                    part = flouter(ombre)[..., None]
                    jour = srgb(oc.LINEAIRE[neutre] * (part * oc.JOUR["shade"] + (1 - part) * oc.JOUR["lit"]))
                    fiche = oc.controler(scene, jour, neutre, oc.JOUR)[0]["constructions"][nom]
                    self.assertEqual(fiche["verdict"] == "juste", juste, fiche)

    def test_liste_des_ecarts_nommes(self):
        """25 px au plus, pour des maisons à pignon du relevé."""
        noms = {c.nom for c in self.constructions} | {oc.AU_SOL}
        self.assertLessEqual(set(oc.ECARTS_PIGNONS), set(oc.PIGNONS))
        for maison, ecarts in oc.ECARTS_PIGNONS.items():
            for (endroit, receveur), admis in ecarts.items():
                px = admis[0] if endroit == oc.HAUT_DU_MUR else admis
                self.assertIn(receveur, noms, maison)
                self.assertTrue(oc.RACCOURCI < px <= 25, maison)
                self.assertEqual(endroit == oc.PARTOUT, maison == "chateau-aile-ouest")
        en_lignes = {(maison, receveur): admis for maison, e in oc.ECARTS_PIGNONS.items() for (_, receveur), admis in e.items()
                     if isinstance(admis, tuple)}
        self.assertEqual(en_lignes, {("ville-30-20", "ville-34-21"): (24, 12), ("ville-44-38", "ville-48-46"): (25, 4),
                                     ("cathedrale-nef", "cathedrale-transept"): (25, 4)})

    def test_ecart_local(self):
        """Un défaut sur peu de lignes échoue, même si la médiane est juste, et le rapport dit combien."""
        i = next(i for i, c in enumerate(self.constructions) if c.nom == "escalier-182-60")
        for lignes, juste in ((4, True), (12, False)):
            with self.subTest(lignes=lignes):
                ombre = self.scene.attendue.copy()
                y = round((PORT[1] + PORT[3] - 62.5) * oc.T)
                ombre[y:y + lignes] &= np.roll(self.scene.attendue, -20, axis=1)[y:y + lignes] | (self.scene.porteur[y:y + lignes] != i)
                fiche = self.juger(ombre)["constructions"]["escalier-182-60"]
                self.assertEqual((fiche["verdict"] == "juste", fiche["lignes_au_dela"], fiche["dx"]["median"]), (juste, lignes, 0))
                self.assertAlmostEqual(fiche["pire"], 20, delta=2)

    def test_pignons_nommes(self):
        """La liste suit le relevé : ni maison d'une autre forme, ni pignon oublié."""
        a_pignon = [b["id"] for b in self.releve["batiments"] if b["toit"] == "deux-pans-faitage-nord-sud"]
        self.assertEqual(sorted(oc.PIGNONS), sorted(a_pignon))
        self.assertEqual({c.nom for c in self.constructions if c.pignon}, set(oc.PIGNONS) & {c.nom for c in self.constructions})

    def test_lampes_la_nuit(self):
        """Une lampe qui éclaire une ombre ne la fait pas croire absente, et ne cache pas les autres."""
        ciel = CIELS["nuit"]
        part = flouter(self.toutes)[..., None]
        lueur = np.zeros(self.scene.x.shape)
        for x, l in ((170.5, 61), (174.5, 61), (184, 71)):
            lueur += 1.5 * np.maximum(0, 1 - np.hypot(self.scene.x - x, self.scene.l - l) / 5) ** 2
        lumiere = part * ciel["shade"] + (1 - part) * ciel["lit"] + lueur[..., None] * oc.LINEAIRE[[255, 154, 69]]
        rapport = oc.controler(self.scene, srgb(np.minimum(1, oc.LINEAIRE[self.neutre] * lumiere)), self.neutre, ciel)[0]
        self.assertEqual(rapport["defauts"], 0)
        self.assertGreaterEqual(len(self.verdicts(rapport)), 3)

    def test_mauvais_soleil(self):
        """L'ombre d'un soleil plus rasant, juste par sa forme, n'est pas au bon endroit."""
        rasant = oc.Scene(self.carte, self.constructions, self.relief, PORT, (0.7, -1, 1))
        self.assertGreaterEqual(sum("décalée" in v for v in self.verdicts(self.juger(rasant.attendue)).values()), 4)

    def test_plaque_du_toit_ouest(self):
        """Celle des captures du 22 décembre : un rectangle sombre sur un toit en plein soleil."""
        rapport = self.juger(self.scene.attendue | self.case(164.06, 165, 64, 65.7))
        (plaque,) = rapport["posees"]
        self.assertEqual((plaque["sur"], rapport["defauts"]), ("toit de chateau-aile-ouest", 1))
        for mesure, voulu in zip(plaque["colonnes"] + plaque["lignes"], (164.06, 165, 64, 65.7)):
            self.assertAlmostEqual(mesure, voulu, delta=0.05)

    def test_ombre_sur_un_mur_visible(self):
        rapport = self.juger(self.scene.attendue | self.case(172, 174, 65, 66))
        self.assertEqual([p["sur"] for p in rapport["posees"]], ["mur de chateau-corps"])

    def test_forme_calculee_a_la_main(self):
        """Terrasse du bloc est : haute de 6, bord est en 182. Son ombre au niveau 0 s'arrête donc en 182 + 6 / 2."""
        ligne = round((PORT[1] + PORT[3] - 67.5) * oc.T)
        i = next(i for i, c in enumerate(self.constructions) if c.nom == "chateau-bloc-est")
        colonnes = np.flatnonzero(self.scene.porteur[ligne] == i)
        self.assertAlmostEqual(PORT[0] + (colonnes.max() + 1) / oc.T, 185, delta=0.03)

    def test_escalier_et_facade_oblique(self):
        """L'escalier du château, vertical en z = 60, porte l'ombre du bloc est et la sienne tombe à l'est.

        Le pied de la façade oblique va de (181, 58) à (182, 59) : à une tuile devant l'escalier, il l'ombre
        jusqu'en 182 + 1 / 2. L'eau de la ligne 63,5, à -0,25, est en z = 63,75 : l'escalier, large jusqu'en 184,
        l'ombre jusqu'en 184 + 3,75 / 2.
        """
        for nom, l, voulu in (("chateau-bloc-est", 62.5, 182.5), ("escalier-182-60", 63.5, 185.875)):
            with self.subTest(nom):
                i = next(i for i, c in enumerate(self.constructions) if c.nom == nom)
                colonnes = np.flatnonzero(self.scene.porteur[round((PORT[1] + PORT[3] - l) * oc.T)] == i)
                self.assertAlmostEqual(PORT[0] + (colonnes.max() + 1) / oc.T, voulu, delta=0.03)

    def test_auvent(self):
        """Un toit sur poteaux laisse passer le soleil dessous."""
        plat = {"id": "a", "x0": 0, "x1": 1, "pied": 10, "niveauPied": 0, "hauteur": 2, "toit": "plat", "toitL1": 13}
        for toit, points in (("plat", {(1, 1.95, 11): True, (1, 1, 11): False, (1, 1.95, 12.5): False}),
                             ("pan", {(1, 2.45, 10.5): True, (1, 2, 10.5): False, (1, 2.8, 10.5): False})):
            (solide,) = oc.auvent({**plat, "toit": toit}).solides
            for point, plein in points.items():
                with self.subTest(toit=toit, point=point):
                    self.assertEqual(all(np.dot(p[:3], point) <= p[3] + 1e-9 for p in solide.plans), plein)

    def test_maison_coupee_par_le_bord_de_la_carte(self):
        """ville-0-3 : le dessin montre le faîte entre les colonnes 0 et 1, et les deux pans à 45°."""
        maison = next(c for c in self.constructions if c.nom == "ville-0-3")
        toiture = next(f for genre, *_, f in maison.surfaces if genre == oc.TOIT)
        hauteurs = toiture(np.array([0.5, 1.0, 1.5, 2.5]), np.full(4, 10.0))
        self.assertEqual(hauteurs.tolist(), [5.5, 6, 5.5, 4.5])
        self.assertEqual(maison.solides[0].boite[:3], (-1, 3, 6))

    def test_rempart_oblique_hors_controle(self):
        """Le relevé ne donne pas sa forme : rien n'est jugé dessus, même là où un créneau cache le sol."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (25, 65, 9, 10))
        zone = scene._zone(27, 32, 67, 74)
        self.assertTrue((scene.genre[zone] == oc.RIEN).all())
        self.assertFalse(scene.attendue[zone].any())
        self.assertTrue((scene.genre[scene._zone(25, 27, 72, 74)] != oc.RIEN).any())

    def objet(self, nom, colonne):
        """(rang dans la scène, ombre attendue sur toute l'image)."""
        i, (_, zone, attendue) = next((i, o) for i, o in enumerate(self.scene.objets) if (o[0].nom, o[0].x0) == (nom, colonne))
        image = np.zeros(self.scene.x.shape, bool)
        image[zone] = attendue
        return i, image

    def test_objets_justes(self):
        """Arbres, râteliers et tonneaux du Port : leur silhouette d'ombre est jugée juste, à toute heure."""
        for heure, ciel in CIELS.items():
            with self.subTest(heure):
                rapport = self.juger(self.scene.attendue, ciel)
                self.assertEqual({f["verdict"] for f in rapport["objets"]}, {"juste", "non mesurable"})
                justes = {f["objet"] for f in rapport["objets"] if f["verdict"] == "juste"}
                self.assertLessEqual({"arbuste", "arbre-mort", "ratelier-haches", "ratelier-bas", "cible", "trois-tonneaux", "tonneau-et-sacs"}, justes)
                self.assertEqual(rapport["defauts"], 0)

    def test_objets_faux(self):
        """Absente, décalée ou en boîte : seul l'objet touché échoue, avec le bon mot."""
        i, sienne = self.objet("arbre-mort", 182)
        autres = self.scene.objets_attendus & ~sienne
        colonnes = np.flatnonzero(sienne.any(axis=0))
        boite = np.zeros_like(sienne)
        boite[:np.flatnonzero(sienne.any(axis=1))[-1], colonnes[0]:colonnes[-1]] = True
        cas = (("absente", np.zeros_like(sienne), None), ("juste", oc.decaler(sienne, 2), None), ("décalée", oc.decaler(sienne, 9), 9),
               ("décalée", oc.decaler(sienne, -9), -9), ("trop large", sienne | boite, None))
        for verdict, vue, dx in cas:
            with self.subTest(verdict, dx=dx):
                rapport = self.juger(self.scene.attendue, objets_vus=autres | (vue & (self.scene.genre != oc.RIEN)))
                self.assertEqual((rapport["objets"][i]["verdict"], rapport["objets"][i].get("dx")), (verdict, dx))
                self.assertEqual({f["verdict"] for j, f in enumerate(rapport["objets"]) if j != i}, {"juste", "non mesurable"})

    def test_pied_d_un_objet(self):
        """Un pied est au sol ou sur une terrasse, jamais sur un toit ou un rempart qui passe devant lui."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (28, 40, 8, 6), donnees=self.donnees)
        z = {(o.nom, o.x0): o.z for o, _, _ in scene.objets}
        self.assertEqual((z["tonneau-et-caisse", 30], z["tonneau-et-sacs", 34]), (43.4375, 44))  # devant, un toit
        port = {(o.nom, o.x0): o.z for o, _, _ in self.scene.objets}
        self.assertEqual(port["ratelier-haches", 173], 61.5)  # pied dessiné ligne 67,5, sur la terrasse de niveau 6

    def test_creneau_devant_une_terrasse(self):
        """Un créneau ou un parapet dressé n'est pas le sol de sa terrasse : l'ombre d'un tonneau n'y est pas exigée."""
        for x0, x1, l0, l1 in ((176.3, 176.4, 65.9, 66.2), (181.8, 182.0, 65.9, 66.5)):
            zone = self.scene._zone(x0, x1, l0, l1)
            self.assertTrue((self.scene.genre[zone] == oc.RIEN).all(), (x0, l0))
        rapport = self.juger(self.scene.attendue)
        verdicts = {(f["objet"], f["colonne"], f["ligne"]): f["verdict"] for f in rapport["objets"]}
        # Du premier, le créneau ne laisse pas assez d'ombre visible pour juger.
        self.assertEqual((verdicts["tonneau", 176, 65], verdicts["tonneau-et-caisse", 181, 65]), ("non mesurable", "juste"))

    def test_ecarts_acceptes(self):
        """Une tour ou un objet nommé garde son écart mesuré, pas davantage ; le rapport le dit."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (46, 19, 12, 13), donnees=self.donnees)
        neutre = scene.comp.image[..., :3]
        tour = next(i for i, c in enumerate(self.constructions) if c.nom == "tour-porte-sud-ouest")
        rangs = {(o.nom, o.x0, o.l0): i for i, (o, _, _) in enumerate(scene.objets)}
        enclume, echelle = rangs["enclume", 53, 29], rangs["echelle", 51, 30]
        for px, juste in ((3, True), (7, False)):
            with self.subTest(px=px):
                ombre = scene.attendue & (np.roll(scene.attendue, -px, axis=1) | (scene.porteur != tour)) | scene.objets_attendus
                for i in (enclume, echelle):
                    _, zone, sienne = scene.objets[i]
                    ombre[zone] &= ~sienne | scene.attendue[zone]
                part = flouter(ombre)[..., None]
                jour = srgb(oc.LINEAIRE[neutre] * (part * oc.JOUR["shade"] + (1 - part) * oc.JOUR["lit"]))
                rapport = oc.controler(scene, jour, neutre, oc.JOUR)[0]
                fiche = rapport["constructions"]["tour-porte-sud-ouest"]
                self.assertEqual((fiche["verdict"] == "juste", fiche["ecart_accepte"]), (juste, 3), fiche)
                self.assertEqual((rapport["objets"][enclume]["verdict"], rapport["objets"][enclume]["ecart_accepte"]), ("juste", "absente"))
                self.assertEqual(rapport["objets"][echelle]["verdict"], "absente", "l'écart accepté n'est que de quelques traits")

    def test_rebord_de_plateau(self):
        """Ombre plus courte d'une case à l'est d'un rebord : admise ; davantage, ou une tuile de rebord sombre : défaut."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (22, 161, 8, 4), donnees=self.donnees)
        neutre = scene.comp.image[..., :3]
        (zone, tuile), (sol, dessine) = scene.rebords[25, 163], oc.REBORDS[25, 163]
        for manque, dessus, verdict in ((0, False, "juste"), (48, False, "juste"), (60, False, "ombre trop courte"), (48, True, "carré sombre")):
            with self.subTest(manque=manque, dessus=dessus):
                ombre = scene.attendue | scene.objets_attendus
                ombre[scene._zone(26, 26 + (dessine - sol) / 2 - manque / 48, 163, 164)] = True
                ombre[zone] |= tuile & dessus
                part = flouter(ombre)[..., None]
                jour = srgb(oc.LINEAIRE[neutre] * (part * oc.JOUR["shade"] + (1 - part) * oc.JOUR["lit"]))
                fiches = {(f["colonne"], f["ligne"]): f for f in oc.controler(scene, jour, neutre, oc.JOUR)[0]["rebords"]}
                self.assertEqual(fiches[25, 163]["verdict"], verdict, fiches)
                self.assertAlmostEqual(fiches[25, 163]["manque_px"], manque, delta=2)

    def test_tonneaux_retournes(self):
        """L'ombre des tonneaux retournés peut déborder de sa mesure, pas de plus, et ne peut ni manquer ni glisser."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (6, 30, 14, 12), donnees=self.donnees)
        neutre = scene.comp.image[..., :3]
        rang = next(i for i, (o, _, _) in enumerate(scene.objets) if (o.nom, o.x0, o.l0) == ("tonneaux-couches", 11, 35))
        _, zone, sienne = scene.objets[rang]
        seule = np.zeros(scene.attendue.shape, bool)
        seule[zone] = sienne
        elargie = lambda px: np.logical_or.reduce([np.roll(seule, k, axis=1) for k in range(px + 1)])
        for cas, ombre, juste in (("élargie de 16 px", elargie(16), True), ("élargie de 24 px", elargie(24), False),
                                  ("absente", seule & False, False), ("décalée de 32 px", np.roll(seule, 32, axis=1), False)):
            with self.subTest(cas):
                ombre = scene.attendue | scene.objets_attendus & ~seule | ombre
                part = flouter(ombre)[..., None]
                jour = srgb(oc.LINEAIRE[neutre] * (part * oc.JOUR["shade"] + (1 - part) * oc.JOUR["lit"]))
                fiche = oc.controler(scene, jour, neutre, oc.JOUR)[0]["objets"][rang]
                self.assertEqual(fiche["verdict"] == "juste", juste, fiche)

    def test_coin_de_plateau(self):
        """À un coin nommé, toute la ligne d'ombre peut manquer ; celle du dessous, non ; ailleurs, ni l'une ni l'autre."""
        self.assertLessEqual(set(oc.RETARD_COINS), set(oc.REBORDS))
        scene = oc.Scene(self.carte, self.constructions, self.relief, (24, 179, 8, 6), donnees=self.donnees)
        neutre = scene.comp.image[..., :3]
        sans_exception = {c: px for c, px in oc.RETARD_COINS.items() if c != (26, 182)}
        for admis, dessous, juste in ((oc.RETARD_COINS, 0, True), (oc.RETARD_COINS, 24, False), (sans_exception, 0, False)):
            with self.subTest(dessous=dessous, nomme=(26, 182) in admis), mock.patch.object(oc, "RETARD_COINS", admis):
                ombre = scene.attendue | scene.objets_attendus
                ombre[scene._zone(27, 28.5 - dessous / 48, 179, 182)] = True
                part = flouter(ombre)[..., None]
                jour = srgb(oc.LINEAIRE[neutre] * (part * oc.JOUR["shade"] + (1 - part) * oc.JOUR["lit"]))
                fiches = {(f["colonne"], f["ligne"]): f for f in oc.controler(scene, jour, neutre, oc.JOUR)[0]["rebords"]}
                self.assertEqual(fiches[26, 182]["verdict"], "juste" if juste else "ombre trop courte", fiches)
                self.assertEqual(fiches[26, 182]["manque_px"], 72)

    def test_liste_des_ecarts_acceptes(self):
        """Des constructions et des objets qui existent, sous leur nom et à leur place."""
        self.assertLessEqual(set(oc.ECARTS_CONSTRUCTIONS), {c.nom for c in self.constructions})
        poses = {(m["id"], o["x"], o["ligne"] + m["lignePieds"] - m["hauteur"] + 1) for m in self.donnees["objets"] for o in m["occurrences"]}
        self.assertLessEqual(set(oc.ECARTS_OBJETS), poses)

    def test_formes_incertaines(self):
        """Là où le relevé ne dit pas la forme exacte, l'ombre n'est ni exigée ni interdite ; juste à côté, elle est exigée."""
        for cas, rect, (x, l), exigee in (("créneaux derrière un rempart", (58, 50, 5, 5), (60.5, 53.7), (60.5, 52.5)),
                                          ("coin coupé d'un rempart", (36, 8, 5, 6), (38.3, 9.1), (38.3, 12.5)),
                                          ("maison coupée par le bord sud", (8, 0, 8, 5), (13.2, 1.5), None)):
            with self.subTest(cas):
                scene = oc.Scene(self.carte, self.constructions, self.relief, rect, donnees=self.donnees)
                y, col = round((rect[1] + rect[3] - l) * oc.T), round((x - rect[0]) * oc.T)
                self.assertEqual((scene.attendue[y, col], scene.inexpliquees[y, col]), (False, True))
                if exigee:
                    self.assertTrue(scene.attendue[round((rect[1] + rect[3] - exigee[1]) * oc.T), round((exigee[0] - rect[0]) * oc.T)])

    def test_palier_d_escalier(self):
        """Le plateau où arrive un escalier n'est pas un volume : il n'ombre pas la rivière qui le borde plus loin."""
        i = next(i for i, c in enumerate(self.constructions) if c.nom == "escalier-13-126")
        scene = oc.Scene(self.carte, self.constructions, self.relief, (12, 136, 6, 6), donnees=self.donnees)
        self.assertFalse((scene.porteur == i).any())

    def test_porte_de_rempart(self):
        """Sous le linteau de la porte sud, on voit le sol du passage : le piédroit gauche l'ombre en biais."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (50, 19, 4, 4))
        for ligne in (20.5, 21, 21.5):
            y = int(np.argmin(np.abs(scene.l[:, 0] - ligne)))
            passage = (scene.x[y] > 51) & (scene.x[y] < 53) & (scene.genre[y] == oc.SOL)
            self.assertAlmostEqual(scene.x[y][passage & scene.attendue[y]].max(), 51 + (ligne - 20) / 2, delta=1.5 / oc.T)
        # À côté de l'ouverture, c'est toujours la façade.
        self.assertTrue((scene.genre[scene._zone(50.2, 50.8, 20.5, 21.5)] != oc.SOL).all())

    def test_tablier_d_un_pont(self):
        """Un pont est au-dessus de l'eau : il ne s'enfonce pas avec elle, et l'ombre."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (109, 81, 5, 6))
        self.assertTrue((scene.hauteur[scene._zone(110.1, 111.9, 82.1, 85.9)] == 0).all())
        bande = scene._zone(112.01, 112.03, 83.2, 83.8)
        self.assertTrue(((scene.hauteur[bande] == -oc.ENFONCEMENT_EAU) & scene.attendue[bande]).all())
        self.assertFalse(scene.attendue[scene._zone(112.2, 112.6, 83.2, 83.8)].any())

    def test_objet_couche(self):
        """Le dessus d'un abreuvoir n'est pas le sol."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (32, 46, 5, 5), donnees=self.donnees)
        self.assertTrue((scene.genre[scene._zone(34.35, 34.65, 48.1, 48.4)] == oc.RIEN).all())

    def test_ombre_d_un_objet_contre_celle_d_une_maison(self):
        """L'ombre d'un lampadaire prolonge la pointe de ville-8-11 : son bord n'est pas celui de la maison."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (5, 9, 20, 18), donnees=self.donnees)
        maison = next(i for i, c in enumerate(self.constructions) if c.nom == "ville-8-11")
        bas, haut = self.constructions[maison].endroits[oc.FAITE]
        ombre, pointe = scene.attendue.copy(), (scene.l > bas) & (scene.l < haut) & (scene.porteur == maison)
        ombre[pointe] &= np.roll(scene.attendue, -22, axis=1)[pointe]
        neutre = scene.comp.image[..., :3]
        part = flouter(ombre | scene.objets_attendus)[..., None]
        jour = srgb(oc.LINEAIRE[neutre] * (part * oc.JOUR["shade"] + (1 - part) * oc.JOUR["lit"]))
        fiche = oc.controler(scene, jour, neutre, oc.JOUR)[0]["constructions"]["ville-8-11"]
        self.assertEqual((fiche["verdict"], set(fiche["ecarts_nommes"])), ("juste", {"faîte sur sol"}), fiche)

    def test_escalier_le_long_d_une_falaise(self):
        """L'escalier de la cascade est à l'ombre de la falaise qui le longe : ce n'est pas un défaut."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (62, 176, 8, 6), donnees=self.donnees)
        marches = np.zeros(scene.x.shape, bool)
        marches[scene._zone(66.1, 66.9, 179.1, 180.5)] = True
        self.assertTrue(scene.autres[marches & (scene.genre != oc.RIEN)].all())
        self.assertTrue((marches & (scene.genre != oc.RIEN)).any())

    def test_cheminees_et_lucarnes(self):
        """Leur ombre est exigée. Sur un pan en pente, elle est juste d'un bout à l'autre du pied, et fausse au-delà."""
        for nom in ("cheminee-haute", "lucarne-profil-ardoise-droite"):
            i, sienne = self.objet(nom, 166)
            objet = self.scene.objets[i][0]
            self.assertGreater(objet.jeu, 0)
            autres = self.scene.objets_attendus & ~sienne
            for cas, z in (("haut", objet.z), ("bas", objet.z + objet.jeu), ("au-delà", objet.z - 1), ("absente", None)):
                with self.subTest(nom, pied=cas):
                    vue = np.zeros_like(sienne)
                    if z is not None:
                        zone, ombre, _ = objets.ombre(replace(objet, z=z, jeu=0), self.scene)
                        vue[zone] = ombre
                    rapport = self.juger(self.scene.attendue, objets_vus=autres | vue)
                    verdict = rapport["objets"][i]["verdict"]
                    self.assertEqual(verdict == "juste", cas in ("haut", "bas"), verdict)
                    self.assertEqual(rapport["defauts"] == 0, cas in ("haut", "bas"))
                    if cas == "absente":
                        self.assertEqual((verdict, rapport["defauts"]), ("absente", 1))

    def test_fumee_sans_ombre(self):
        """La cheminée a une ombre, sa fumée non, même quand elle tomberait au sol, où une ombre inattendue est seulement comptée."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (22, 33, 14, 11), donnees=self.donnees)
        objet, zone, interdite = next(f for f in scene.fumees if f[0].x0 == 25)
        neutre = scene.comp.image[..., :3]
        for fume in (False, True):
            with self.subTest(fumee=fume):
                ombre = scene.attendue | scene.objets_attendus
                ombre[zone] |= interdite & fume
                part = flouter(ombre)[..., None]
                jour = srgb(oc.LINEAIRE[neutre] * (part * oc.JOUR["shade"] + (1 - part) * oc.JOUR["lit"]))
                fiches = {(f["objet"], f["colonne"]): f["verdict"] for f in oc.controler(scene, jour, neutre, oc.JOUR)[0]["objets"]}
                self.assertEqual(fiches[f"fumée de {objet.nom}", 25], "ombre interdite" if fume else "juste")
                self.assertEqual(fiches[objet.nom, 25], "juste")

    def test_tuiles_de_fumee(self):
        """Des tuiles de toit, seules celles de la fumée n'ont aucun pixel opaque."""
        tuiles = {t for m in self.donnees["objets"] if m["pose"] == objets.SUR_UN_TOIT for c in m["tuiles"] for t in c["tuiles"]}
        premier = {ts.nom: ts.premier for ts in self.carte.tilesets}
        gids = {premier[t.split(":")[0]] + int(t.split(":")[1]) for t in tuiles}
        sans_opaque = {g for g in gids if self.carte.tuile(g).rgba[..., 3].max() < 255}
        self.assertEqual(sans_opaque, gids & set(objets.tuiles_sans_ombre(self.carte)))
        self.assertEqual(len(sans_opaque), 8)

    def test_toit_qui_porte_une_lucarne(self):
        """Ni la tour ni le pignon qui passe devant : les lucarnes de la nef sont sur la nef, celle de la ville sur son toit."""
        for rect, colonne, ligne, z in (((11, 58, 14, 12), 18, 62, 62.6875 - 8), ((1, 3, 10, 10), 4, 8, 4.25)):
            with self.subTest(colonne=colonne, ligne=ligne):
                scene = oc.Scene(self.carte, self.constructions, self.relief, rect, donnees=self.donnees)
                objet = next(o for o, _, _ in scene.objets if (o.x0, o.l0, o.pose) == (colonne, ligne, objets.SUR_UN_TOIT))
                self.assertAlmostEqual(objet.z, z, delta=0.03)

    def test_cheminees_sans_toit_connu(self):
        """Le rapport nomme celles qu'il ne peut pas juger, avec leur place : sept sur toute la carte."""
        scene = oc.Scene(self.carte, self.constructions, self.relief, (90, 88, 12, 12), donnees=self.donnees)
        self.assertEqual(scene.sans_toit, [{"objet": "cheminee-fumante", "colonne": 95, "ligne": 93}])
        neutre = scene.comp.image[..., :3]
        rapport, _ = oc.controler(scene, neutre, neutre, oc.JOUR)
        with contextlib.redirect_stdout(io.StringIO()) as sortie:
            oc.afficher("village", rapport)
        self.assertIn("toit absent du relevé : cheminee-fumante (95, 93)", sortie.getvalue())
        toits = [[s[1:] for s in c.surfaces if s[0] == oc.TOIT] for c in self.constructions if c.en_pente]
        sans = {(o["x"], o["ligne"]) for m in self.donnees["objets"] if m["pose"] == objets.SUR_UN_TOIT for o in m["occurrences"]
                if not any(np.isfinite(oc.plus_haut(t, o["x"] + dx, o["ligne"] + m["piedsPx"] / oc.T))
                           for t in toits for dx in (0, m["largeur"] / 2, m["largeur"] - 1 / oc.T))}
        self.assertEqual(sans, {(19, 2), (95, 93), (47, 53), (21, 1), (6, 1), (8, 1), (10, 1)})

    def test_petits_objets(self):
        """Rochers plats, rondins, troncs couchés et feux de camp n'ont pas d'ombre, exprès ; sacs, caisses, bancs et tabourets, si."""
        juges = {m["id"] for m in self.donnees["objets"] if m["pose"] == "debout" and m["id"] not in objets.MOTIFS_SANS_OMBRE}
        self.assertLessEqual({"sacs", "sacs-2", "caisse-et-sac", "caisse-fermee", "banc", "banc-2", "tabouret"}, juges)
        self.assertFalse({"rocher-plat", "rondin", "tronc-couche", "feu-de-camp", "feu-de-camp-marmite"} & juges)
        self.assertLessEqual(set(objets.MOTIFS_SANS_OMBRE), {m["id"] for m in self.donnees["objets"]})

    def test_sans_ombre_voulu(self):
        """Barrières, champignons et touffes : comptés à part, et une ombre à côté d'eux est inattendue."""
        rapport = self.juger(self.scene.attendue)
        self.assertGreater(rapport["sans_ombre_voulu"], 0.01)
        voulus = objets.sans_ombre(self.carte, self.donnees)
        barriere = np.argwhere(voulus["mur-1"] | voulus["deco-1"] | voulus["deco-2"] | voulus["deco-3"])
        self.assertGreater(len(barriere), 20)
        sans = oc.Scene(self.carte, self.constructions, self.relief, PORT)
        self.assertFalse(sans.voulus.any())
        self.assertLess((self.scene.inexpliquees & (self.scene.genre == oc.SOL)).sum(), (sans.autres & (sans.genre == oc.SOL)).sum() / 2)

    def test_ligne_de_commande(self):
        relief = {nom: (oc.RACINE / oc.DONNEES / f"relief/{nom}.json").exists() for nom in ("relief", "constructions")}
        revision = [] if all(relief.values()) else ["--revision", BRANCHE]
        with tempfile.TemporaryDirectory() as dossier:
            dossier = Path(dossier)
            Image.fromarray(self.neutre).save(dossier / "neutre.png")
            Image.fromarray(self.neutre[:-1]).save(dossier / "petite.png")
            Image.fromarray(self.peindre(self.toutes)).save(dossier / "jour.png")
            commun = ["--neutre", str(dossier / "neutre.png"), "--rect", *map(str, PORT), "--sortie", str(dossier / "s"), *revision]
            for capture, code in (("jour", 0), ("neutre", 1), ("petite", 2), ("absente", 2)):
                with self.subTest(capture), contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                    self.assertEqual(oc.main([str(dossier / f"{capture}.png"), *commun]), code)
            rapport = json.loads((dossier / "s/rapport.json").read_text(encoding="utf-8"))
            self.assertEqual([list(rapport), rapport["neutre"]["defauts"] > 0], [["neutre"], True])
            # Sans vue neutre, l'art du Java ; à une autre heure, ses couleurs.
            nuit = CIELS["19h45"]
            Image.fromarray(self.peindre(self.toutes, nuit)).save(dossier / "soir.png")
            for ciel, code in ((["--ciel", *map(str, nuit["lit"] + nuit["shade"])], 0), ([], 1)):
                with self.subTest(ciel=ciel), contextlib.redirect_stdout(io.StringIO()):
                    self.assertEqual(oc.main([str(dossier / "soir.png"), *commun[2:], *ciel]), code)

    @contextlib.contextmanager
    def dossier_du_port(self):
        """Un catalogue d'une seule vue à trois heures, et son dossier de captures, vide."""
        x, l, w, h = PORT
        catalogue = {"skies": {"day": oc.JOUR, "19:45": CIELS["19h45"], "night": CIELS["nuit"]}, "views": [
            {"id": "port", "x": x + w / 2, "row": l + h / 2, "width": w, "height": h, "lightings": ["neutral", "day", "19:45", "night"]}]}
        fichiers = {"captures": catalogue, "relief": self.relief, "constructions": self.releve, "objets": self.donnees}
        with tempfile.TemporaryDirectory() as dossier, \
                mock.patch.object(oc, "lire_json", lambda chemin, revision=None: fichiers[Path(chemin).stem]):
            yield Path(dossier)

    def juger_dossier(self, dossier):
        sortie, erreurs = io.StringIO(), io.StringIO()
        with contextlib.redirect_stdout(sortie), contextlib.redirect_stderr(erreurs):
            code = oc.main(["--captures", str(dossier), "--sortie", str(dossier / "s")])
        return code, erreurs.getvalue()

    def test_captures_manquantes(self):
        """Des captures justes mais incomplètes ne prouvent rien : code 2, et le nom de chaque capture manquante."""
        with self.dossier_du_port() as dossier:
            Image.fromarray(self.neutre).save(dossier / "port_neutral.png")
            Image.fromarray(self.peindre(self.toutes)).save(dossier / "port_day.png")
            code, erreurs = self.juger_dossier(dossier)
            self.assertEqual(code, 2)
            self.assertIn("port_19h45", erreurs)
            self.assertIn("port_night", erreurs)
            for heure, ciel in (("19h45", CIELS["19h45"]), ("night", CIELS["nuit"])):
                Image.fromarray(self.peindre(self.toutes, ciel)).save(dossier / f"port_{heure}.png")
            self.assertEqual(self.juger_dossier(dossier), (0, ""))

    def test_rien_de_mesure(self):
        """Un coin de mer, sans construction ni objet : « 0 défaut » n'y dit rien."""
        rect = (125, 10, 4, 3)
        neutre = oc.Scene(self.carte, self.constructions, self.relief, rect, donnees=self.donnees).comp.image[..., :3]
        with tempfile.TemporaryDirectory() as dossier:
            dossier = Path(dossier)
            Image.fromarray(neutre).save(dossier / "mer.png")
            erreurs = io.StringIO()
            with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(erreurs):
                code = oc.main([str(dossier / "mer.png"), "--rect", *map(str, rect), "--sortie", str(dossier / "s")])
            self.assertEqual(code, 2)
            self.assertIn("rien n'a pu être mesuré", erreurs.getvalue())

    def test_dossier_de_captures(self):
        """Chaque heure du catalogue est jugée avec ses propres couleurs, et le défaut porte le nom de sa capture."""
        with self.dossier_du_port() as dossier:
            Image.fromarray(self.neutre).save(dossier / "port_neutral.png")
            Image.fromarray(self.peindre(self.toutes)).save(dossier / "port_day.png")
            Image.fromarray(self.peindre(np.zeros_like(self.scene.attendue), CIELS["19h45"])).save(dossier / "port_19h45.png")
            # Un défaut l'emporte sur les captures manquantes, qui restent nommées.
            code, erreurs = self.juger_dossier(dossier)
            self.assertEqual(code, 1)
            self.assertIn("port_night", erreurs)
            rapport = json.loads((dossier / "s/rapport.json").read_text(encoding="utf-8"))
            self.assertEqual({nom: r["defauts"] > 0 for nom, r in rapport.items()}, {"port_day": False, "port_19h45": True})


class Masques(unittest.TestCase):
    def test_retirer_et_longs(self):
        """Mêmes résultats qu'un calcul naïf, pixel par pixel."""
        m = np.random.default_rng(1).random((40, 30)) < 0.9
        for n in (0, 1, 2):
            naif = [[m[max(0, y - n):y + n + 1, max(0, x - n):x + n + 1].all() for x in range(30)] for y in range(40)]
            np.testing.assert_array_equal(oc.retirer(m, n), naif)
        for n in (1, 3, 8):
            naif = np.zeros_like(m)
            for x in range(30):
                for y in range(41 - n):
                    if m[y:y + n, x].all():
                        naif[y:y + n, x] = True
            np.testing.assert_array_equal(oc.longs(m, n), naif)


if __name__ == "__main__":
    unittest.main()

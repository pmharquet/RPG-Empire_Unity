"""Preuves des mesures sur des captures synthétiques : python test_validation.py, depuis n'importe quel dossier.

Une capture parfaite est peinte à partir de la carte 2D, puis abîmée : chaque défaut doit faire échouer son
critère. La variable CAPTURES_REFERENCE remplace ../reference.
"""
import contextlib
import copy
import io
import json
import os
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

import mesures as m
import valider

REFERENCE = Path(os.environ.get("CAPTURES_REFERENCE", Path(__file__).resolve().parents[1] / "reference"))
CATALOGUE = json.loads(valider.CATALOGUE.read_text(encoding="utf-8"))
LUMIERES = Path(__file__).resolve().parents[1] / "lights/expected_light.json"
VUES = {v["id"]: v for v in CATALOGUE["views"]}
FLOU = 2.5  # rampe horizontale en px, soit 1,8 px entre 10 et 90 % en travers du bord
RAPPORT = CATALOGUE["criteria"]["shadowRatio"]
HEURES = ("day", "19:45", "night", "06:00")
CASES_RETIREES = (("décor opaque", "mur-2", 59, 20), ("eau animée", "sol-2", 91, 198), ("fumée", "toit-3", 25, 37))


class CapturesSynthetiques(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.module, cls.comparer = m.charger_reference(REFERENCE)
        cls.brute = cls.module.Carte()
        cls.carte = m.carte_attendue(cls.module)
        cls.dessus = list(cls.carte.calques).index("deco-3")

    def setUp(self):
        dossier = tempfile.TemporaryDirectory()
        self.addCleanup(dossier.cleanup)
        self.dossier = Path(dossier.name)
        self.poser_lampes({}, [])

    def poser_lampes(self, genres, lampes):
        (self.dossier / "lights.json").write_text(json.dumps({"kinds": genres, "lights": lampes}), encoding="utf-8")

    def art(self, vue, carte=None, dx=0, dy=0):
        x, l, w, h = m.rectangle(vue)
        return (carte or self.carte).composer((x + dx / m.T, l + dy / m.T, w, h))

    def ecrire(self, vue, suffixe, image):
        Image.fromarray(image).save(self.dossier / f"{vue['id']}_{suffixe.replace(':', 'h')}.png")

    def lancer(self, *vues, catalogue=CATALOGUE, eclairages=None, animations=False):
        """`eclairages` limite les vues du catalogue à ceux-là. `animations` exige la seconde image des vues animées."""
        if not animations:
            catalogue = {**catalogue, "views": [{**v, "animated": False} for v in catalogue["views"]]}
        if eclairages:
            catalogue = {**catalogue, "views": [{**v, "lightings": [l for l in v["lightings"] if l in eclairages]}
                                                for v in catalogue["views"]]}
        chemin = self.dossier / "catalogue.json"
        chemin.write_text(json.dumps(catalogue), encoding="utf-8")
        sortie = io.StringIO()
        flux = io.TextIOWrapper(io.BytesIO(), encoding="utf-8")
        with contextlib.redirect_stdout(flux), contextlib.redirect_stderr(sortie):
            code = valider.main(["--vues", ",".join(vues), "--captures", str(self.dossier), "--sortie",
                                 str(self.dossier / "s"), "--reference", str(REFERENCE), "--catalogue", str(chemin),
                                 "--lampes", str(self.dossier / "lights.json")])
        if code == 2:
            self.fail(sortie.getvalue())
        lignes = json.loads((self.dossier / "s/rapport.json").read_text(encoding="utf-8"))
        return code, {l["critere"] for l in lignes if l["etat"] not in (valider.OK, valider.A_L_OEIL)}, lignes

    def peindre_temoins(self, vue, image, composition, dy=0, ordre=True):
        for t in vue["witnesses"]:
            x0, y0, x1, y1 = m.cadre(vue, t)
            zone = np.s_[y0 + dy:y1 + dy, x0:x1]
            dessus = (composition.proprio >= self.dessus) & (composition.proprio != 255)
            image[zone][~dessus[zone] if ordre else np.ones_like(dessus[zone])] = m.TEMOIN

    def jour(self, vue, comp, rapport=RAPPORT, pente=0.5, longueur=1.0, flou=0.0, teinte=(1, 1, 1), eclairage="day",
             bande=60, ajout=0):
        """Éclairage exact : l'ombre d'un rectangle vertical et une bande d'ombre loin des témoins, sous le ciel de cette
        heure. `ajout` : lumière des lampes."""
        ys, xs = np.mgrid[0:comp.image.shape[0], 0:comp.image.shape[1]] + 0.5
        ombre = (xs < bande).astype(float)
        for t in vue.get("witnesses", []):
            l, h = t.get("width", 1) * m.T, t.get("height", 1.5) * m.T
            x, y = m.pixel(vue, t["x"], t["row"])
            montee = y - ys
            gauche = xs - (x - l / 2 + pente * montee)
            bord = lambda d: np.clip(d / flou + 0.5, 0, 1) if flou else (d > 0).astype(float)
            ombre = np.maximum(ombre, bord(gauche) * bord(l - gauche) * bord(montee) * bord(h * longueur - montee))
        ciel = {nom: np.array(CATALOGUE["skies"][eclairage][nom]) for nom in ("lit", "shade")}
        sombre = ciel["shade"] / ciel["lit"] if eclairage != "day" else rapport * np.array(teinte)
        lumiere = ciel["lit"] * (1 - ombre[..., None] * (1 - sombre)) + ajout
        image = m.srgb(m.lineaire(comp.image) * np.minimum(lumiere, 1))
        if vue.get("witnesses"):
            self.peindre_temoins(vue, image, comp)
        return image

    def plaine(self, **options):
        vue = VUES["zone-plaine"]
        comp, bougee = self.art(vue), self.art(vue, dx=7, dy=3)
        self.ecrire(vue, "neutral", comp.image)
        self.ecrire(vue, "neutral_shake", bougee.image)
        temoin = comp.image.copy()
        self.peindre_temoins(vue, temoin, comp)
        self.ecrire(vue, "witness", temoin)
        dx, dy = m.DECALAGE
        for heure in HEURES:
            image = self.jour(vue, comp, eclairage=heure, **options)
            self.ecrire(vue, heure, image)
            decalee = image.copy()
            decalee[dy:, :-dx] = image[:-dy, dx:]
            self.ecrire(vue, f"{heure}_shake", decalee)
        return vue, comp

    def zone(self, identifiant, **options):
        """Les quatre images parfaites d'une vue sans témoin."""
        vue = VUES[identifiant]
        comp = self.art(vue)
        self.ecrire(vue, "neutral", comp.image)
        images = {heure: self.jour(vue, comp, eclairage=heure, **options) for heure in HEURES}
        for heure, image in images.items():
            self.ecrire(vue, heure, image)
        return vue, comp, images

    def test_capture_parfaite_reussit(self):
        self.plaine(flou=FLOU)
        code, echecs, lignes = self.lancer("zone-plaine")
        self.assertEqual((code, echecs), (0, set()), lignes)
        self.assertEqual(len(lignes), 38, [l["critere"] for l in lignes])

    def test_meme_verdict_que_l_outil_de_reference(self):
        """La vue du Port abîmée d'un voile de 4 niveaux sur quelques tuiles : mêmes chiffres des deux côtés."""
        vue = VUES["validation-port"]
        image = self.art(vue).image.copy()
        image[300:420, 200:420] = np.clip(image[300:420, 200:420].astype(int) + 4, 0, 255)
        self.ecrire(vue, "neutral", image)
        rapport, _ = self.comparer.comparer(self.brute, m.rectangle(vue), self.dossier / "validation-port_neutral.png",
                                            sans=["ombres-portees", "ombres-peintes"])
        mesures = {l["critere"]: l for l in self.lancer("validation-port", eclairages=["neutral"])[2]}
        self.assertEqual(mesures["fidélité au pixel"]["mesure"],
                         f"{rapport['total']['ecarts']} px, {rapport['total']['taux']:.3%}")
        self.assertEqual({mesures[c]["etat"] for c in ("fidélité au pixel", "pixels opaques")}, {"ECHEC"})
        self.assertTrue(rapport["echecs"])

    def test_zone_juste_a_toute_heure(self):
        self.zone("zone-village")
        code, echecs, lignes = self.lancer("zone-village")
        self.assertEqual((code, echecs), (0, set()), lignes)
        self.assertEqual(len(lignes), 6 + 1 + 5 * len(HEURES), [l["critere"] for l in lignes])

    def test_defauts_du_ciel(self):
        """À chaque heure : une lumière fausse de 10 %, une teinte fausse, un intrus."""
        vue, comp, images = self.zone("zone-village")
        art = m.lineaire(comp.image)
        for heure in HEURES:
            suffixe = "" if heure == "day" else f" ({heure})"
            ciel = np.array(CATALOGUE["skies"][heure]["lit"])
            intrus = images[heure].copy()
            intrus[200:230, 200:230] = (0, 90, 200)
            for critere, image in (("pleine lumière", m.srgb(art * ciel * 0.9)),
                                   ("ciel et lampes", m.srgb(art * ciel * (1, 0.6, 1))),
                                   ("ciel et lampes", intrus)):
                with self.subTest(critere, heure=heure):
                    self.ecrire(vue, heure, image)
                    self.assertIn(critere + suffixe, self.lancer("zone-village")[1])
            self.ecrire(vue, heure, images[heure])

    def test_lampes_d_une_zone(self):
        """Une lampe au milieu de l'image : allumée, éteinte, ou qui éclaire plus loin que sa portée."""
        genre = {"range": 3, "intensity": 1, "activation": "night", "forward": 1, "lift": 0}
        vue = VUES["zone-foret"]
        self.poser_lampes({"lampe": genre}, [{"id": "lampe-1", "kind": "lampe", "x": 90, "y": 114, "height": 2}])
        hauteur, largeur = m.taille(vue)
        ys, xs = np.mgrid[0:hauteur, 0:largeur] + 0.5
        distance = np.hypot(xs - largeur / 2, ys - hauteur / 2)[..., None] / m.T
        for portee, force, echecs in ((3, 0.4, set()), (3, 0, {"lampes allumées"}), (6, 0.4, {"ciel et lampes (night)"})):
            with self.subTest(portee=portee, force=force):
                self.zone("zone-foret", ajout=0)
                halo = force * np.clip(1 - distance / portee, 0, 1)
                self.ecrire(vue, "night", self.jour(vue, self.art(vue), eclairage="night", ajout=halo))
                self.assertEqual(self.lancer("zone-foret")[1], echecs)

    def test_personnages(self):
        """Attendus à leur départ, et absents de la vue du décor seul. Leurs barres de vie ignorent la nuit."""
        vue, seul = VUES["port-personnages"], VUES["validation-port"]
        self.assertEqual(m.rectangle(vue), m.rectangle(seul))
        decor, comp = self.art(vue), self.carte.composer(m.rectangle(vue), portage=True)
        barres = m.barres_de_vie(self.carte, vue)
        self.assertTrue(barres.any())
        self.ecrire(vue, "neutral", comp.image)
        for heure in HEURES:
            image = self.jour(vue, comp, eclairage=heure)
            image[barres] = comp.image[barres]
            self.ecrire(vue, heure, image)
        self.assertEqual(self.lancer(vue["id"])[1], set())
        self.ecrire(vue, "neutral", decor.image)
        self.assertIn("fidélité au pixel", self.lancer(vue["id"], eclairages=["neutral"])[1])
        self.ecrire(seul, "neutral", comp.image)
        self.assertIn("fidélité au pixel", self.lancer(seul["id"], eclairages=["neutral"])[1])

    def test_barre_de_vie_sous_un_arbre(self):
        """Cachée par les feuilles sauf le cœur : passée devant, ou absente, elle est refusée."""
        vue = VUES["barre-sous-arbre"]
        comp = self.carte.composer(m.rectangle(vue), portage=True)
        [(nom, _, _, cache, visible, couleurs)] = m.barres_attendues(self.carte, vue, comp, 3)
        self.assertEqual(nom, "rabbit")
        self.assertGreater(cache.sum(), visible.sum())
        devant, absente = comp.image.copy(), comp.image.copy()
        devant[cache] = couleurs[cache]
        absente[visible] = self.art(vue).image[visible]
        for cas, image, echecs in (("juste", comp.image, set()),
                                   ("devant", devant, {"barres de vie sous les calques du haut"}),
                                   ("absente", absente, {"barres de vie visibles"})):
            with self.subTest(cas=cas):
                self.ecrire(vue, "neutral", image)
                barres = {c for c in self.lancer(vue["id"])[1] if c.startswith("barres")}
                self.assertEqual(barres, echecs)

    def test_ecarts_acceptes(self):
        """Une case d'exceptions.json passe à son maximum, échoue pour un pixel un niveau au-dessus, et garde le seuil sur
        ses pixels opaques."""
        vue, maximums = VUES["nuit-foret-interdite"], valider.lire_exceptions(valider.ICI / "exceptions.json", 3)[0]
        etats = m.etats_des_cases(self.module, tuple(maximums))
        art, (gauche, bas, l, h) = self.art(vue), m.rectangle(vue)
        fausser = lambda px, n: np.where(px < 128, px.astype(int) + n, px.astype(int) - n).astype(np.uint8)
        dedans = [(x, y) for x, y in maximums if gauche <= x <= gauche + l - 1 and bas <= y <= bas + h - 1]
        self.assertGreater(len(dedans), 20)
        juste, opaque = art.image.copy(), art.image.copy()
        for x, y in dedans:
            x0, y0 = (round(p) for p in m.pixel(vue, x, y + 1))
            zone, semi = np.s_[y0:y0 + m.T, x0:x0 + m.T], etats[x, y][0][1]
            for image, masque in ((juste, semi), (opaque, ~semi)):
                image[zone][masque] = fausser(image[zone][masque], maximums[x, y])
        trop, (dy, dx) = juste.copy(), np.argwhere(semi)[0]
        trop[y0 + dy, x0 + dx] = fausser(art.image[y0 + dy, x0 + dx], maximums[x, y] + 1)
        for cas, image, echecs in (("juste", juste, set()), ("trop", trop, {"écarts acceptés"}),
                                   ("opaque", opaque, {"pixels opaques", "fidélité au pixel"})):
            with self.subTest(cas=cas):
                self.ecrire(vue, "neutral", image)
                self.assertEqual(self.lancer(vue["id"], eclairages=["neutral"])[1], echecs)

    def test_exceptions_encore_utiles(self):
        """Chaque case acceptée montre bien le halo d'une lampe ou de l'arbre, avec des pixels semi-transparents."""
        maximums = valider.lire_exceptions(valider.ICI / "exceptions.json", 3)[0]
        for (x, y), etats in m.etats_des_cases(self.module, tuple(maximums)).items():
            jeux = {jeu for calque, jeu, *_ in self.carte.pile(x, y) if list(self.carte.calques).index(calque) >= self.dessus}
            self.assertTrue(jeux & {"Lamp", "Glowing_Tree"}, (x, y))
            self.assertTrue(all(semi.any() for _, semi in etats), (x, y))

    def test_torche_a_midi(self):
        """Elle éclaire les ombres à sa portée, sans jamais dépasser l'art. Plus loin, la même lueur est refusée."""
        genre = {"range": 3, "intensity": 1, "activation": "always", "forward": 0, "lift": 0}
        vue, comp, _ = self.zone("zone-foret")
        ys, xs = np.mgrid[0:comp.image.shape[0], 0:comp.image.shape[1]] + 0.5
        x, y = m.pixel(vue, 81, 115)
        halo = 0.3 * np.clip(1 - np.hypot(xs - x, ys - y) / (3 * m.T), 0, 1)[..., None]
        self.ecrire(vue, "day", self.jour(vue, comp, ajout=halo))
        self.assertIn("jour : art éclairé ou à l'ombre", self.lancer("zone-foret", eclairages=["neutral", "day"])[1])
        self.poser_lampes({"torche": genre}, [{"id": "torche-1", "kind": "torche", "x": 81, "y": 114, "height": 1}])
        self.assertEqual(self.lancer("zone-foret", eclairages=["neutral", "day"])[1], set())

    def test_toit_en_pente(self):
        """Le soir, une pente à 45° reçoit 1,41 fois le soleil d'un sol. Admis sur un toit, refusé au sol."""
        vue, comp, images = self.zone("zone-village")
        toits = np.isin(comp.proprio, [i for i, nom in enumerate(self.carte.calques) if nom.startswith("toit")])
        ciel = {nom: np.array(valeur) for nom, valeur in CATALOGUE["skies"]["19:45"].items()}
        pente = m.srgb(m.lineaire(comp.image) * np.minimum(ciel["shade"] + 2 ** 0.5 * (ciel["lit"] - ciel["shade"]), 1))
        self.assertGreater(toits.mean(), 0.1)
        for zone, echecs in ((toits, set()), (~toits, {"ciel et lampes (19:45)", "pleine lumière (19:45)"})):
            image = images["19:45"].copy()
            image[zone] = pente[zone]
            self.ecrire(vue, "19:45", image)
            self.assertLessEqual(echecs, self.lancer("zone-village")[1])
            if not echecs:
                self.assertEqual(self.lancer("zone-village")[1], set())

    def test_plaque_d_ombre(self):
        """Une ombre arrêtée net sur deux bords de tuile est refusée, sauf sur un mur. En biais ou décalée, elle passe."""
        vue, comp, images = self.zone("zone-foret")
        self.assertEqual(self.lancer("zone-foret", eclairages=["neutral", "day"])[1], set())
        ys, xs = np.mgrid[0:comp.image.shape[0], 0:comp.image.shape[1]]
        gauche, bas, _, haut = m.rectangle(vue)
        uni = {}  # cases d'un seul calque, comme leurs voisines
        for ligne in range(int(bas) + 2, int(bas + haut) - 2):
            for x in range(int(gauche) + 3, int(gauche) + int(vue.get("width", 20)) - 2):
                c, l = round((x - gauche) * m.T), round((bas + haut - ligne - 1) * m.T)
                autour = np.unique(comp.proprio[l - 2:l + m.T + 2, c - 2:c + m.T + 2])
                if len(autour) == 1 and not (comp.animee | comp.indecis)[l - 2:l + m.T + 2, c - 2:c + m.T + 2].any():
                    uni.setdefault(int(autour[0]), (x, ligne, c, l))
        calques = list(self.carte.calques)
        x, ligne, c, l = next(v for k, v in uni.items() if calques[k].startswith("sol"))
        sombre = m.srgb(m.lineaire(comp.image) * RAPPORT)
        tuile = (xs >= c) & (xs < c + m.T) & (ys >= l) & (ys < l + m.T)
        biais = (ys >= l) & (ys < l + m.T) & (xs - c >= (l + m.T - ys) / 2) & (xs - c < m.T + (l + m.T - ys) / 2)
        decalee = np.roll(tuile, (7, 7), (0, 1))
        nom = "ombres sans bord de tuile"
        for cas, zone, refusee in (("plaque", tuile, True), ("moitié haute", tuile & (ys < l + 30), True),
                                   ("en biais", biais, False), ("décalée", decalee, False)):
            with self.subTest(cas):
                image = images["day"].copy()
                image[zone] = sombre[zone]
                self.ecrire(vue, "day", image)
                _, echecs, lignes = self.lancer("zone-foret", eclairages=["neutral", "day"])
                self.assertEqual(echecs, {nom} if refusee else set())
                if refusee:
                    self.assertEqual(next(r["mesure"] for r in lignes if r["critere"] == nom), str((x, ligne)))
        clarte = np.where(tuile, RAPPORT, 1.0)
        proprio = comp.proprio.copy()
        plat = np.zeros((200, 200))
        self.assertEqual(m.plaques(vue, clarte, proprio, [], plat), [(x, ligne)])
        self.assertEqual(m.plaques(vue, clarte, proprio, [int(proprio[l, c])], plat), [])
        # Un plateau à gauche, sur la même ligne, l'explique s'il domine de 2 niveaux juste au bord, et seulement alors.
        for cas, colonnes, rang, niveaux, normale in (
                ("2 niveaux", np.s_[:x], ligne, 2, True), ("1 niveau", np.s_[:x], ligne, 1, False),
                ("3 niveaux", np.s_[:x], ligne, 3, False), ("4 niveaux, ombre trop courte", np.s_[:x], ligne, 4, False),
                ("2 niveaux, une tuile trop loin", np.s_[:x - 1], ligne, 2, False),
                ("2 niveaux, autre ligne", np.s_[:x], ligne + 1, 2, False), ("à droite", np.s_[x + 1:], ligne, 2, False),
                ("creux", np.s_[:x], ligne, -2, False), ("mur", np.s_[:x], ligne, np.nan, False)):
            with self.subTest(cas):
                relief = plat.copy()
                relief[rang, colonnes] = niveaux
                self.assertEqual(m.plaques(vue, clarte, proprio, [], relief), [] if normale else [(x, ligne)])
        proprio[~tuile] = 254
        self.assertEqual(m.plaques(vue, clarte, proprio, [], plat), [])

    def test_hauteurs_visibles(self):
        """Paliers, et falaise de 3 niveaux dont le pied recule de 2 lignes entre les colonnes 50 et 51."""
        hauteurs = m.hauteurs_visibles(json.loads(valider.RELIEF.read_text(encoding="utf-8")))
        self.assertEqual([hauteurs[171, x] for x in (49, 50, 51, 53)], [6, 5, 3, 3])
        for x, ligne in ((53, 151), (51, 171), (11, 170), (87, 121)):
            self.assertTrue(all(m.coupe_normale(hauteurs, x, ligne, cote) for cote in (False, True)), (x, ligne))
        for x, ligne in ((30, 57), (35, 57), (36, 25)):
            self.assertFalse(any(m.coupe_normale(hauteurs, x, ligne, cote) for cote in (False, True)), (x, ligne))

    def test_ombre_exigee_seulement_sous_un_decor_haut(self):
        for zone, echecs in (("zone-ile", set()),
                             ("zone-village", {f"rapport ombre/lumière{h}" for h in ("", " (19:45)", " (night)", " (06:00)")})):
            self.zone(zone, bande=0)
            self.assertEqual(self.lancer(zone)[1], echecs)

    def test_ecrans_de_jeu(self):
        ecran = {"id": "ecran-port"}
        bon = np.random.default_rng(1).integers(0, 200, (1080, 1920, 3), np.uint8)
        troue = bon.copy()
        troue[5, 5] = m.TROU
        self.assertEqual(self.lancer("ecran-port")[1], {"écran de jeu"})
        for image, code in ((bon, 0), (troue, 1), (bon[:720, :1280], 1), (np.zeros_like(bon), 1)):
            Image.fromarray(image).save(self.dossier / f"{ecran['id']}.png")
            obtenu, _, lignes = self.lancer("ecran-port")
            self.assertEqual((obtenu, [l["etat"] for l in lignes]), (code, [valider.ECHEC if code else valider.A_L_OEIL]))
            titre = (self.dossier / "s/rapport.md").read_text(encoding="utf-8").splitlines()[0]
            self.assertTrue(titre.endswith("0/1 contrôles réussis" if code else "0/0 contrôles réussis, 1 écran(s) à juger à l'œil"))

    def test_animations(self):
        """Deux instants justes passent. Une image figée, ou une seule sorte de tuile en retard, est refusée."""
        vue = VUES["eau"]
        etats = {t: c for t, c in m.instants(self.module, vue) if t in (0, 500, 900)}
        self.assertTrue(np.array_equal(etats[0].image, self.art(vue).image))
        manifeste = lambda second: (self.dossier / "manifest.json").write_text(json.dumps(
            {"times": {"eau_neutral.png": 48.005, "eau_neutral_later.png": second}}), encoding="utf-8")
        manifeste(48.59)
        cascade = etats[500].animee & (etats[500].image != etats[900].image).any(axis=2)
        retard = etats[500].image.copy()
        moitie = np.arange(retard.shape[0])[:, None] < retard.shape[0] // 2
        retard[cascade & moitie] = etats[900].image[cascade & moitie]
        self.ecrire(vue, "neutral", etats[0].image)
        self.assertEqual(self.lancer("eau", eclairages=["neutral"], animations=True)[1], {"animations"})
        for cas, image, echecs in (("juste", etats[500].image, set()), ("figée", etats[0].image, {"animations en marche"}),
                                   ("désaccordée", retard, {"animations, seconde image"})):
            with self.subTest(cas):
                self.ecrire(vue, "neutral_later", image)
                self.assertEqual(self.lancer("eau", eclairages=["neutral"], animations=True)[1],
                                 echecs | ({"animations à l'heure"} if cas == "figée" else set()))
        self.ecrire(vue, "neutral_later", etats[500].image)
        for second, echecs in ((48.495, set()), (48.95, {"animations à l'heure"})):
            manifeste(second)
            self.assertEqual(self.lancer("eau", eclairages=["neutral"], animations=True)[1], echecs, second)

    def test_carte_entiere(self):
        """Les carreaux se jugent ensemble : le total, et la liste de toutes les cases fausses."""
        vues = [VUES["carte-160-40"], VUES["carte-80-80"]]
        images = {v["id"]: self.art(v).image.copy() for v in vues}
        for v in vues:
            self.ecrire(v, "neutral", images[v["id"]])
        self.assertEqual(self.lancer("carte-160-40", "carte-80-80")[1], set())
        fausse = images["carte-80-80"]
        fausse[-48:, :48] = 255 - fausse[-48:, :48]          # case (80, 80), entière
        fausse[:10, -10:] = fausse[:10, -10:] // 2 + 100     # case (119, 119), 100 px dont 44 animés
        self.ecrire(vues[1], "neutral", fausse)
        self.lancer("carte-160-40", "carte-80-80")
        _, bilan, cases = (self.dossier / "s/carte.md").read_text(encoding="utf-8").split("|---|---|---|---|\n")
        self.assertEqual([l.split(" | ")[0] for l in cases.splitlines()], ["| (80, 80)", "| (119, 119)"])
        nom, fixes, animes, nombre, acceptes = bilan.splitlines()[0].strip("| ").split(" | ")
        self.assertEqual((nom, int(fixes) + int(animes), nombre, acceptes), ("carte-80-80", m.T ** 2 + 100, "2", "0"))
        self.assertEqual(bilan.splitlines()[1], "| carte-160-40 | 0 | 0 | 0 | 0 |")
        (self.dossier / "carte-160-40_neutral.png").unlink()
        _, echecs, lignes = self.lancer("carte-160-40", "carte-80-80")
        self.assertIn("carte entière", echecs)
        self.assertIn("1 carreaux sur 2", next(l["mesure"] for l in lignes if l["critere"] == "carte entière"))

    def test_formats_d_ecran(self):
        """L'image du jeu garde ses proportions, centrée : étirée ou décalée, elle est refusée."""
        for ident, (largeur, hauteur), (x, y) in (("ecran-4-3", (1440, 1080), (0, 135)), ("ecran-21-9", (2560, 1080), (320, 0))):
            juste = np.zeros((hauteur, largeur, 3), np.uint8)
            juste[y:hauteur - y, x:largeur - x] = np.indices((hauteur - 2 * y, largeur - 2 * x)).sum(axis=0)[..., None] % 200 + 20
            etiree = np.indices((hauteur, largeur)).sum(axis=0)[..., None].repeat(3, axis=2).astype(np.uint8) % 200 + 20
            for cas, image, echecs in (("juste", juste, set()), ("étirée", etiree, {"bandes égales"}),
                                       ("décalée", np.roll(juste, (40, 40), (0, 1)), {"bandes égales"}),
                                       ("16:9", juste[:1080, :1080], {"écran de jeu"})):
                with self.subTest(cas, ecran=ident):
                    Image.fromarray(image.astype(np.uint8)).save(self.dossier / f"{ident}.png")
                    _, obtenus, lignes = self.lancer(ident)
                    self.assertEqual(obtenus, echecs)
                    self.assertNotIn(valider.OK, [l["etat"] for l in lignes])

    def test_tuile_animee_absente_de_la_carte(self):
        """La comparaison ignore ce qui bouge : une case d'eau fausse là seulement doit être trouvée, à tout instant."""
        vue = VUES["carte-160-40"]
        comp = next(c for t, c in m.instants(self.module, vue) if t == 500)
        image = comp.image.copy()
        self.ecrire(vue, "neutral", image)
        self.assertEqual(self.lancer(vue["id"])[1], set())
        juges = comp.animee & ~comp.indecis
        par_case = juges.reshape(40, m.T, 40, m.T).sum(axis=(1, 3))
        y, x = np.unravel_index(par_case.argmax(), par_case.shape)
        case = np.s_[y * m.T:(y + 1) * m.T, x * m.T:(x + 1) * m.T]
        image[case][juges[case]] = 255 - image[case][juges[case]]
        self.ecrire(vue, "neutral", image)
        self.assertTrue(self.lancer(vue["id"])[1] & {"pixels opaques, tuiles animées", "pixels semi-transparents, tuiles animées"})
        self.assertIn(f"| ({160 + x}, {79 - y}) | {par_case[y, x]} | {par_case[y, x] / m.T ** 2:.1%} | tuile animée |",
                      (self.dossier / "s/carte.md").read_text(encoding="utf-8"))

    def test_case_manquante_ou_decalee(self):
        """Une tuile absente, ou une case décalée, échoue toujours : décor opaque, eau animée dont tout l'écart tient en 16
        niveaux, fumée. Un seul pixel opaque faux suffit."""
        criteres = {f"pixels {genre}{animes}" for genre in ("opaques", "semi-transparents") for animes in ("", ", tuiles animées")}
        for nom, calque, x, ligne in CASES_RETIREES:
            vue = {"id": "carte-essai", "title": nom, "x": x + 0.5, "row": ligne + 0.5, "width": 3, "height": 3, "lightings": ["neutral"]}
            catalogue, juste, sans = {**CATALOGUE, "views": [vue]}, self.art(vue).image, copy.copy(self.carte)
            sans.calques = {**self.carte.calques, calque: self.carte.calques[calque].copy()}
            self.assertTrue(sans.calques[calque][199 - ligne, x], nom)
            sans.calques[calque][199 - ligne, x] = 0
            decalee, milieu = juste.copy(), np.s_[m.T:2 * m.T, m.T:2 * m.T]
            decalee[milieu] = np.roll(juste[milieu], 4, axis=1)
            for cas, image in (("juste", juste), ("absente", self.art(vue, sans).image), ("décalée", decalee)):
                with self.subTest(nom, cas=cas):
                    self.ecrire(vue, "neutral", image)
                    self.assertEqual(bool(self.lancer(vue["id"], catalogue=catalogue)[1] & criteres), cas != "juste")

    def test_etoile_dans_le_filtre(self):
        vues = valider.choisir(CATALOGUE["views"] + CATALOGUE["screens"], ["zone-*", "ecran-port", "pont"])
        self.assertEqual(len(vues), 14)
        self.assertEqual(valider.choisir(vues, ["zone"]), [])

    def test_bords_semi_transparents_melanges_et_non_decoupes(self):
        vue = VUES["zone-foret"]
        carte = self.module.Carte()
        lire = self.carte.tuile

        def decoupee(gid):
            t = lire(gid)
            rgba = t.rgba.copy()
            rgba[..., 3] = np.where(rgba[..., 3] >= 128, 255, 0)
            return self.module.Tuile(rgba, t.animee, bool((rgba[..., 3] == 255).all()))
        carte.calques, carte.tuile = self.carte.calques, decoupee
        for rendu, echecs in ((self.carte, set()), (carte, {"fidélité au pixel", "pixels semi-transparents"})):
            self.ecrire(vue, "neutral", self.art(vue, rendu).image)
            self.assertEqual(self.lancer("zone-foret", eclairages=["neutral"])[1], echecs)

    def test_zone_de_validation_du_port(self):
        """Vue plus grande que l'écran du jeu. Ni les ombres portées de PM_Shadows ni celles peintes sous les arbres ne
        sont attendues ; rien d'autre ne change."""
        vue = VUES["validation-port"]
        self.assertEqual(m.rectangle(vue), (164, 48, 24, 26))
        comp = self.art(vue)
        avant = self.brute.composer(m.rectangle(vue), sans=["ombres-portees"]).image
        x, ligne, largeur, hauteur = map(int, m.rectangle(vue))
        haut = self.carte.lignes - ligne - hauteur
        arbres = np.zeros((hauteur, largeur), bool)
        for grille in self.carte.calques.values():
            arbres |= np.isin(grille[haut:haut + hauteur, x:x + largeur] & self.module.MASQUE_GID, list(self.carte.ombres))
        change = (comp.image != avant).any(axis=2)
        self.assertTrue(change.any())
        self.assertFalse((change & ~np.kron(arbres, np.ones((m.T, m.T), bool))).any())
        self.assertTrue((comp.image >= avant).all())
        self.ecrire(vue, "neutral", comp.image)
        self.ecrire(vue, "day", self.jour(vue, comp))
        self.assertEqual(self.lancer("validation-port")[:2], (0, set()))
        self.ecrire(vue, "neutral", self.art(vue, self.brute).image)
        self.assertIn("fidélité au pixel", self.lancer("validation-port")[1])

    def test_voile_de_la_foret_interdite_attendu(self):
        vue = VUES["zone-foret-interdite"]
        self.ecrire(vue, "neutral", self.art(vue).image)
        self.assertEqual(self.lancer("zone-foret-interdite", eclairages=["neutral"])[:2], (0, set()))
        self.ecrire(vue, "neutral", self.brute.composer(m.rectangle(vue), sans=["PM_Shadows"]).image)
        self.assertIn("fidélité au pixel", self.lancer("zone-foret-interdite")[1])

    def test_defauts_de_fidelite(self):
        vue = VUES["zone-foret"]
        art = self.art(vue).image
        opaque = np.argwhere(~m.transparence(self.carte, m.rectangle(vue)) & ~self.art(vue).animee)[1000]
        pixel = art.copy()
        pixel[tuple(opaque)] = pixel[tuple(opaque)] // 2 + 60
        couture, trou = art.copy(), art.copy()
        couture[:, 480] = 0
        trou[100:110, 100:110] = m.TROU
        cas = {
            "couture": (couture, "fidélité au pixel"),
            "trou": (trou, "aucun trou"),
            "un pixel": (pixel, "pixels opaques"),
            "sombre": (m.srgb(m.lineaire(art) * 0.85), "couleurs neutres"),
            "décalé": (np.roll(art, 1, axis=1), "calage"),
        }
        for nom, (image, critere) in cas.items():
            with self.subTest(nom):
                self.ecrire(vue, "neutral", image)
                code, echecs, _ = self.lancer("zone-foret")
                self.assertEqual(code, 1)
                self.assertIn(critere, echecs)

    def test_defauts_d_ombre(self):
        cas = [
            ("rapport ombre/lumière", {"rapport": 0.35}),
            ("teinte de l'ombre", {"teinte": (0.92, 0.96, 1.08)}),
            ("direction de l'ombre", {"pente": 0.6}),
            ("longueur de l'ombre", {"longueur": 0.9}),
            ("bord de l'ombre", {"flou": 0}),
            ("bord de l'ombre", {"flou": 1.5}),
            ("bord de l'ombre", {"flou": 3.5}),
        ]
        for critere, options in cas:
            with self.subTest(critere, **options):
                self.plaine(**{"flou": FLOU, **options})
                self.assertIn(critere, self.lancer("zone-plaine")[1])

    def test_ombre_du_temoin_a_portee_d_une_torche(self):
        """Une torche allumée à midi n'empêche pas de juger la forme de l'ombre."""
        genre = {"range": 6, "intensity": 1, "activation": "always", "forward": 0, "lift": 0}
        self.poser_lampes({"torche": genre}, [{"id": "torche-1", "kind": "torche", "x": 145, "y": 59, "height": 1}])
        for pente, echecs in ((0.5, set()), (0.6, {"direction de l'ombre"})):
            with self.subTest(pente=pente):
                self.plaine(flou=FLOU, pente=pente)
                formes = {"forme de l'ombre", "direction de l'ombre", "ombre collée au pied", "longueur de l'ombre",
                          "bord de l'ombre"}
                _, rates, lignes = self.lancer("zone-plaine", eclairages=["neutral", "day"])
                self.assertEqual(rates & formes, echecs, lignes)
                self.assertIn("direction de l'ombre", {l["critere"] for l in lignes})

    def test_intrus_visible_seulement_sous_le_soleil(self):
        """Ni l'art ni son ombre : la capture neutre est juste, seule celle de jour montre le défaut."""
        vue = VUES["zone-ville"]
        comp = self.art(vue)
        self.ecrire(vue, "neutral", comp.image)
        jour = self.jour(vue, comp)
        for intrus, echecs in ((False, set()), (True, {"jour : art éclairé ou à l'ombre", "ciel et lampes"})):
            if intrus:
                jour[200:230, 200:230] = (200, 40, 40)
            self.ecrire(vue, "day", jour)
            self.assertEqual(self.lancer("zone-ville", eclairages=["neutral", "day"])[1], echecs)

    def test_ombre_peinte_oubliee(self):
        """De jour elle passerait pour une ombre du soleil : la capture neutre la dénonce."""
        vue = VUES["validation-port"]
        oubliee = self.brute.composer(m.rectangle(vue), sans=["ombres-portees"])
        self.ecrire(vue, "neutral", oubliee.image)
        self.ecrire(vue, "day", self.jour(vue, oubliee))
        self.assertIn("fidélité au pixel", self.lancer("validation-port")[1])

    def test_temoin_devant_un_arbre_ou_mal_pose(self):
        vue = VUES["derriere-arbre"]
        comp = self.art(vue)
        self.ecrire(vue, "neutral", comp.image)
        for options, critere in (({"ordre": False}, "témoin derriere : ordre d'affichage"),
                                 ({"dy": 4}, "témoin devant : pieds au sol")):
            with self.subTest(critere):
                image = comp.image.copy()
                self.peindre_temoins(vue, image, comp, **options)
                self.ecrire(vue, "witness", image)
                self.assertIn(critere, self.lancer("derriere-arbre")[1])

    def test_tremblement(self):
        vue, comp = self.plaine(flou=FLOU)
        self.ecrire(vue, "neutral_shake", self.art(vue, dx=8, dy=3).image)
        self.assertIn("sans tremblement (neutral)", self.lancer("zone-plaine")[1])

    def test_nuit(self):
        vue = VUES["nuit-lampadaire"]
        comp = self.art(vue)
        self.ecrire(vue, "neutral", comp.image)
        cx, cy = m.pixel(vue, vue["lamp"]["x"], vue["lamp"]["row"])
        ys, xs = np.mgrid[0:comp.image.shape[0], 0:comp.image.shape[1]] + 0.5
        halo = 0.8 * np.clip(1 - np.hypot(xs - cx, ys - cy) / (5 * m.T), 0, 1)[..., None]
        for force, attendu in ((1, set()), (0, {"lampadaire visible"})):
            self.ecrire(vue, "night", m.srgb(m.lineaire(comp.image) * (0.2 + force * halo)))
            self.assertEqual(self.lancer("nuit-lampadaire")[1], attendu)

    def test_points_de_controle(self):
        """À 19 h 45 comme à minuit, une lumière fausse de 10 % est refusée à chaque point, dans les deux sens."""
        ciel = {"19:45": (0.55, 0.43, 0.42), "night": (0.126, 0.15, 0.2)}
        vue = {"id": "points", "x": 176, "row": 60, "lightings": ["neutral", *ciel], "points": []}
        art = self.art(vue)
        for eclairage, lumiere in ciel.items():
            for nom, x, ligne in (("quai", 180.5, 55.5), ("cour", 172.5, 58.5)):
                point = {"id": nom, "lighting": eclairage, "x": x, "row": ligne, "tolerance": 0.08, "reason": "ciel seul"}
                moyenne = m.lineaire(art.image[m.carre(vue, point)]).mean(axis=(0, 1))
                vue["points"].append({**point, "color": m.srgb_continu(moyenne * lumiere).round(1).tolist()})
        self.ecrire(vue, "neutral", art.image)
        for facteur in (1, 0.9, 1.1):
            for eclairage, lumiere in ciel.items():
                self.ecrire(vue, eclairage, m.srgb(m.lineaire(art.image) * np.array(lumiere) * facteur))
            _, echecs, lignes = self.lancer("points", catalogue={**CATALOGUE, "views": [vue]})
            attendus = set() if facteur == 1 else {f"{p['lighting']}, {p['id']}" for p in vue["points"]}
            self.assertEqual(echecs, attendus, (facteur, lignes))

    @unittest.skipUnless(LUMIERES.exists(), "tools/lights/expected_light.json absent")
    def test_points_du_catalogue_egaux_a_ceux_des_lumieres(self):
        for vue in json.loads(LUMIERES.read_text(encoding="utf-8"))["views"]:
            for champ in ("x", "row", "lightings", "witnesses", "points"):
                self.assertEqual(VUES[vue["id"]].get(champ, []), vue[champ], (vue["id"], champ))

    def test_points_du_catalogue(self):
        """Posés sur du décor fixe, ils acceptent la lumière attendue, arrondie à 8 bits, et refusent 10 % d'écart."""
        for vue in (v for v in VUES.values() if v.get("points")):
            comp = self.art(vue)
            for point in vue["points"]:
                carre = m.carre(vue, point)
                self.assertFalse(comp.animee[carre].any(), point)
                art = m.lineaire(comp.image[carre])
                lumiere = m.lineaire(point["color"]) / art.mean(axis=(0, 1))
                for facteur, juste in ((1, True), (0.9, False), (1.1, False)):
                    image = comp.image.copy()
                    # Un canal déjà au maximum ne peut pas dépasser : les autres doivent suffire.
                    image[carre] = m.srgb(art * lumiere * facteur)
                    _, ecart = m.ecart_de_lumiere(image, vue, point)
                    self.assertEqual(np.nanmax(np.abs(ecart)) <= point["tolerance"], juste, (facteur, point))

    def test_capture_absente_est_un_echec(self):
        code, echecs, _ = self.lancer("pont")
        self.assertEqual((code, echecs), (1, {"fidélité"}))

    def test_aucun_temoin_ne_tombe_sous_un_calque_par_erreur(self):
        """Les témoins du catalogue ont bien le rôle annoncé par leur vue, d'après la carte."""
        attendus = {"ombre": 1, "pied": 1, "marches": 1, "terrasse": 1, "tablier": 1, "abri": 0.09, "derriere": 0,
                    "devant": 1}
        for vue in VUES.values():
            for t in vue.get("witnesses", []):
                comp = self.art(vue)
                p = m.placement(comp.image, vue, t, comp, self.dessus)
                self.assertAlmostEqual(p.attendu, attendus[t["id"]], delta=0.02, msg=t["id"])
                self.assertEqual(p.visible, 0, "le vert du témoin existe dans l'art")


if __name__ == "__main__":
    unittest.main()

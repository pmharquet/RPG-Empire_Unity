"""Preuves de l'outil de référence : python -m unittest -v (depuis ce dossier)."""
import contextlib
import copy
import dataclasses
import functools
import io
import json
import re
import tempfile
import unittest
from pathlib import Path
from unittest import mock

import numpy as np
from PIL import Image

import comparer
import ombres
import personnages
import zones
from carte import BIT_D, BIT_H, BIT_SANS_OMBRE, BIT_V, MASQUE_GID, RACINE, Carte, ErreurReference, Tuile, retourner

RECT = (164, 48, 24, 26)  # zone de validation : Port
FORET = (79, 188, 14, 10)  # Forêt Interdite : voile et ombres portées mêlés
CARTE = Carte()


def barres_vues(rect):
    """Barres de vie entièrement dans le cadre."""
    x, l, w, h = rect
    return [s for s in personnages.lister(CARTE, True) if s.planche == "UI/enemy_health.png"
            and x <= s.x / 48 <= x + w - 1.1 and l <= s.y / 48 <= l + h - 0.4]


def copie_carte():
    """Copie modifiable qui partage les images déjà découpées."""
    carte = copy.copy(CARTE)
    carte.calques = {nom: grille.copy() for nom, grille in CARTE.calques.items()}
    carte._tuiles = dict(CARTE._tuiles)
    return carte


class Composition(unittest.TestCase):
    def test_retournements_identiques_aux_rotations_de_libgdx(self):
        # BaseTmxMapLoader.createTileLayerCell ; ses rotations sont antihoraires, comme np.rot90.
        px = np.arange(48 * 48 * 4).reshape(48, 48, 4)
        attendus = {
            0: px, BIT_H: px[:, ::-1], BIT_V: px[::-1], BIT_H | BIT_V: px[::-1, ::-1],
            BIT_D: np.rot90(px[::-1], 3),
            BIT_D | BIT_H: np.rot90(px, 3),
            BIT_D | BIT_V: np.rot90(px, 1),
            BIT_D | BIT_H | BIT_V: np.rot90(px[:, ::-1], 3),
        }
        for bits, attendu in attendus.items():
            with self.subTest(bits=hex(bits)):
                np.testing.assert_array_equal(retourner(px, bits), attendu)

    def test_composition_conforme_a_pillow(self):
        """Second moteur, indépendant : transpositions et mélange de Pillow (arrondis à ±2 près)."""
        for rect in (RECT, (22, 52, 30, 20), (28, 106, 30, 20)):
            x, l, w, h = rect
            image = Image.new("RGBA", (w * 48, h * 48), "black")
            for grille in CARTE.calques.values():
                for r in range(h):
                    for c in range(w):
                        gid = int(grille[200 - l - h + r, x + c])
                        if not gid:
                            continue
                        ts = CARTE.tileset(gid)
                        local = (gid & MASQUE_GID) - ts.premier
                        local = ts.frames.get(local, [local])[0]
                        gx, gy = local % ts.colonnes * 48, local // ts.colonnes * 48
                        tuile = Image.fromarray(ts.pixels[gy:gy + 48, gx:gx + 48].copy())
                        for bit, op in ((BIT_D, Image.TRANSPOSE), (BIT_H, Image.FLIP_LEFT_RIGHT),
                                        (BIT_V, Image.FLIP_TOP_BOTTOM)):
                            if gid & bit:
                                tuile = tuile.transpose(op)
                        image.alpha_composite(tuile, (c * 48, r * 48))
            ecart = np.abs(np.asarray(image)[..., :3].astype(int) - CARTE.composer(rect).image)
            self.assertLessEqual(ecart.max(), 2)

    def test_sous_rectangle_et_ligne_depuis_le_bas(self):
        grand = CARTE.composer((164, 48, 24, 26)).image
        petit = CARTE.composer((170.5, 50.25, 4, 3)).image
        haut = round((74 - 53.25) * 48)
        np.testing.assert_array_equal(petit, grand[haut:haut + 144, 312:504])

    def test_exclusion_des_ombres(self):
        zone = CARTE.selection(sans=["toit-3:PM_Shadows"])
        restantes = {CARTE.tileset(g).nom for g in np.unique(zone[11][1]) if g}
        self.assertNotIn("PM_Shadows", restantes)
        self.assertGreater(len(restantes), 0)
        porte = (22, 52, 30, 20)
        avec, sans = CARTE.composer(porte).image, CARTE.composer(porte, sans=["toit-3:PM_Shadows"]).image
        self.assertTrue((avec <= sans).all() and (avec < sans).any())

    def test_ombres_portees_separees_du_voile(self):
        """914 ombres portées retirées ; les 6 859 tuiles de voile et les 231 tuiles vides restent."""
        ts = next(ts for ts in CARTE.tilesets if ts.nom == "PM_Shadows")
        retirees, restantes = 0, []
        for (_, avant), (_, apres) in zip(CARTE.selection(), CARTE.selection(sans=["ombres-portees"])):
            change = avant != apres
            self.assertTrue((apres[change] == 0).all())
            self.assertEqual({CARTE.tileset(g).nom for g in np.unique(avant[change])} - {"PM_Shadows"}, set())
            retirees += int(change.sum())
            ids = (apres & MASQUE_GID).astype(int) - ts.premier
            restantes += ids[(ids >= 0) & (ids < ts.nombre)].tolist()
        self.assertEqual((retirees, len(restantes), restantes.count(33)), (914, 6859 + 231, 231))

    def test_ombres_portees_d_un_seul_calque(self):
        for (i, avant), (_, apres) in zip(CARTE.selection(), CARTE.selection(sans=["toit-1:ombres-portees"])):
            self.assertEqual((avant != apres).sum(), 46 if CARTE.couches[i] == "toit-1" else 0)

    def test_ombres_peintes_effacees(self):
        """90 types et 1148 poses privés de leur ombre, 7 poses intactes. Seul du noir translucide disparaît."""
        poses, types = 0, set()
        for (_, avant), (_, apres) in zip(CARTE.selection(), CARTE.selection(sans=["ombres-peintes"])):
            change = avant != apres
            np.testing.assert_array_equal(avant, apres & ~np.uint32(BIT_SANS_OMBRE))
            poses += int(change.sum())
            types |= set(np.unique(apres[change]).tolist())
        self.assertEqual((poses, len({g & MASQUE_GID for g in types})), (1148, 90))
        self.assertEqual(sum(int(g.sum()) for g in CARTE.peintes[1].values()), 7)
        for gid in types:
            avant, apres = CARTE.tuile(gid ^ BIT_SANS_OMBRE).rgba, CARTE.tuile(gid).rgba
            change = (avant != apres).any(axis=2)
            halo = retourner(CARTE.peintes[0][gid & MASQUE_GID][1], gid) > 0
            self.assertTrue(change.any())
            self.assertTrue((avant[change & ~halo][:, :3] == 0).all() and (avant[change & ~halo][:, 3] <= 180).all())
            self.assertTrue((apres[change & ~halo] == 0).all())

    def test_sans_ombre_le_rendu_ne_peut_que_s_eclaircir(self):
        rect = (22, 52, 30, 20)
        avant, apres = CARTE.composer(rect).image, CARTE.composer(rect, sans=["ombres-peintes"]).image
        self.assertTrue((apres >= avant).all() and (apres > avant).any())

    def test_plages_perimees_refusees(self):
        carte = copie_carte()
        carte._portees = carte._peintes = None
        for exclusion, masques in (("ombres-portees", CARTE.portees), ("ombres-peintes", CARTE.peintes[1])):
            calque, masque = next((c, m) for c, m in masques.items() if m.any())
            carte.calques[calque][tuple(np.argwhere(masque)[0])] = 0
            with self.assertRaisesRegex(ErreurReference, "ne suit plus la carte"):
                carte.selection(sans=[exclusion])

    def test_entrees_invalides(self):
        for rect in ((190, 0, 20, 5), (0, 0, 0, 1), (0.01, 0, 1, 1)):
            with self.assertRaises(ErreurReference):
                CARTE.composer(rect)
        with self.assertRaises(ErreurReference):
            CARTE.composer((0, 0, 1, 1), sans=["inconnu"])


class Personnages(unittest.TestCase):
    JAVA = RACINE / "core/src/main/java/com/empire/rpg"

    def lire(self, chemin):
        return (self.JAVA / chemin).read_text(encoding="utf-8")

    def test_pnj_conformes_a_main_java(self):
        source = self.lire("Main.java")
        crees = {}
        for nom, x, y, image in re.findall(r'initializePNJ\("([^"]+)", ([^,]+), ([^,]+), "PNJ/([^"]+)\.png"\)', source):
            crees[nom] = (*(eval(v.replace("f", ""), {}) for v in (x, y)), image)  # « 177 * 48 + 24 » ou « 1265f »
        self.assertEqual(crees, personnages.PNJ)
        variables = dict(re.findall(r'case "([^"]+)":\s+(pnj_\w+) = pnj;', source))
        rendus = re.findall(r"(pnj_\w+)\.render\(batch\)", source)
        self.assertEqual([variables[nom] for nom in personnages.PNJ], rendus)
        self.assertLess(source.index("mob.getCurrentTexture()"), source.index("pnj_duc.render"))
        self.assertLess(source.index("pnj_gaspard.render"), source.index("player.render(batch)"))
        self.assertLess(source.index("player.render(batch)"), source.index("mobUI.render(batch, mob)"))
        apparitions = re.findall(r"new PositionComponent\((\d+)f?, (\d+)f?\)\)", source)
        self.assertEqual({tuple(map(int, a)) for a in apparitions}, {personnages.APPARITION})

    def test_monstres_conformes_au_java(self):
        classes = dict(re.findall(r'case "([^"]+)":\s+mob = new (\w+)\(', self.lire("entity/mob/MobFactory.java")))
        self.assertEqual(set(classes), set(personnages.MONSTRES))
        for nom, (planche, cellule, dx, dy, images) in personnages.MONSTRES.items():
            with self.subTest(nom):
                source = self.lire(f"entity/mob/{classes[nom]}.java")
                self.assertIn(f'idleTexture = new Texture("mobs/{planche}.png")', source)
                self.assertIn(f"split(idleTexture, {cellule}, {cellule})", source)
                self.assertIn(f"offsetX = {dx}f", source)
                self.assertIn(f"offsetY = {dy}f", source)
                self.assertIn("scale = 2.0f", source)
                bas = re.search(r"idleDown = new Animation<>\([^;]+;", source).group()
                self.assertEqual(re.findall(r"idleSplit\[(\d)\]\[(\d)\]", bas), [("0", str(i)) for i in range(images)])

    def test_barres_de_vie_conformes_au_java(self):
        source = self.lire("ui/MobUI.java")
        v = {}
        for nom, calcul in re.findall(r"this\.((?:background|bar)\w+) = ([^;]*\d[^;]*);", source):
            v[nom] = eval(re.sub(r"(?<=\d)f", "", calcul), {}, v)
        images = re.findall(r'Gdx\.files\.internal\("([^"]+)"\)', source)
        self.assertEqual([(image, *(v[p + c] for c in ("OffsetX", "OffsetY", "Width", "Height")))
                          for image, p in zip(images, ("background", "bar"))], list(personnages.BARRES))

    def test_joueur_conforme_aux_donnees(self):
        planches = json.loads((RACINE / "assets/Player/Player.json").read_text(encoding="utf-8"))
        constantes = json.loads((RACINE / "assets/BDD/constants.json").read_text(encoding="utf-8"))
        chemins = []
        for partie in ("body", "outfit", "hair", "hat"):
            noeud = planches
            for cle in constantes["spritesheets"][partie]["P1"]:
                noeud = noeud[cle]
            chemins.append(noeud)
        self.assertEqual(constantes["animations"]["STANDING_DOWN"]["frames"], [[0, 0]])
        self.assertEqual(chemins[:3], [s.planche for s in personnages.lister(CARTE) if s.nom == "joueur"])
        with Image.open(RACINE / "assets" / chemins[3]) as chapeau:
            self.assertEqual(chapeau.convert("RGBA").getchannel("A").crop((0, 0, 64, 64)).getextrema(), (0, 0))

    def test_sprite_pose_au_bon_pixel(self):
        """Jean, position entière : image agrandie deux fois, coin bas gauche en (8250, 2800)."""
        with Image.open(RACINE / "assets/PNJ/PNJ15.png") as im:
            attendu = im.convert("RGBA").crop((0, 0, 48, 48)).resize((96, 96), Image.NEAREST)
        attendu = np.asarray(attendu)
        opaque = attendu[..., 3] == 255
        sous = [n for n in CARTE.calques if list(CARTE.calques).index(n) <= 7]
        comp = CARTE.composer((171.875, 2800 / 48, 2, 2), calques=sous, personnages=True)
        np.testing.assert_array_equal(comp.image[opaque], attendu[opaque][:, :3])
        self.assertTrue((comp.proprio[opaque] == 12).all())

    def test_portage(self):
        """--portage n'ajoute au Java que le tri par profondeur, l'ombre ronde, l'alignement et les départs dégagés."""
        java, unity = (personnages.lister(CARTE, p) for p in (False, True))
        corps = [s for s in unity if s.genre == "corps"]
        hauteurs = [personnages.pieds(s)[1] for s in corps]
        self.assertEqual(hauteurs, sorted(hauteurs, reverse=True))
        self.assertEqual(sorted((s.nom, s.planche) for s in corps), sorted((s.nom, s.planche) for s in java if s.genre == "corps"))
        self.assertEqual([s.planche for s in corps if s.nom == "joueur"], [s.planche for s in java if s.nom == "joueur"])
        genres = [s.genre for s in unity]
        self.assertEqual(genres, sorted(genres, key=["ombre", "corps", "barre"].index))
        self.assertEqual(genres.count("ombre"), len({(s.nom, s.origine) for s in corps}))
        # Jean, seul au milieu du quai : sous ses pieds, le noir à 0,45 en lumière linéaire.
        seul = [s for s in unity if s.nom == "Jean"]
        with mock.patch.object(personnages, "lister", lambda *_: seul[:1]):
            ombre = CARTE.composer(RECT, portage=True).image
        nu = CARTE.composer(RECT).image
        change = (ombre != nu).any(axis=2)
        ys, xs = np.nonzero(change)
        self.assertLessEqual((np.ptp(xs) + 1, np.ptp(ys) + 1), (30, 16))
        x, y = personnages.pieds(seul[0])
        c, l = int(x - RECT[0] * 48), int((RECT[1] + RECT[3]) * 48 - y)
        attendu = 255 * ((((nu[l, c] / 255 + 0.055) / 1.055) ** 2.4 * 0.55) ** (1 / 2.4) * 1.055 - 0.055)
        np.testing.assert_allclose(ombre[l, c], attendu, atol=1.5)

    def test_monstre_ne_dans_un_obstacle(self):
        """BUG-35 : pieds au centre de la tuile libre la plus proche, à 0,90 tuile au plus. Les autres ne bougent pas."""
        java = [s for s in personnages.lister(CARTE) if s.genre == "corps"]
        unity = personnages.degager(CARTE, java)
        deplaces = [(a, b) for a, b in zip(java, unity, strict=True) if a != b]
        self.assertEqual({s.nom for s, _ in deplaces} & (set(personnages.PNJ) | {"joueur"}), set())
        formes, _ = personnages.obstacles(CARTE)
        for avant, apres in deplaces:
            (x0, l0), (x, l) = (np.array(personnages.pieds(s)) / 48 for s in (avant, apres))
            np.testing.assert_allclose([x % 1, l % 1], 0.5, atol=1e-6)
            self.assertLessEqual(np.hypot(x - x0, l - l0), 0.9)
            self.assertFalse(any(personnages.touche(f, int(x), int(l)) for f in formes))
        # L'inventaire en compte 45 dans le Java, dont la boîte part du point du calque ; le portage la centre sur les
        # pieds et bloque des tuiles entières.
        boites = {nom: np.round(np.array(b) * 48) / 48 for nom, b in personnages.boites_des_monstres().items()}
        dans_le_java = 0
        for s in java:
            if personnages.identifiant(s.nom) in boites:
                boite, coin = boites[personnages.identifiant(s.nom)], np.array(s.origine) / 48
                # Ramenée à la tuile (0, 0), la boîte se teste comme une tuile.
                dans_le_java += any(personnages.touche(
                    (g, *(([x0, l0] - coin) / boite), *(([x1, l1] - coin) / boite), None if p is None else (p - coin) / boite), 0, 0)
                    for g, x0, l0, x1, l1, p in formes)
        self.assertEqual((dans_le_java, len(deplaces)), (45, 68))
        # Celui du Port, vérifié au pixel sur la capture d'Unity du 22 décembre.
        self.assertIn(((7971, 3466), (7944, 3480)), [tuple(tuple(map(round, personnages.pieds(s))) for s in p) for p in deplaces])

    def test_formes_des_obstacles(self):
        """Un contact ne compte pas ; un coin de tuile hors du cercle ou du triangle non plus."""
        points = np.array([[0, 0], [2, 0], [0, 2]], float)
        for forme, libres in ((("rectangle", 0, 0, 1, 2, None), {(1, 0), (1, 1)}), (("ellipse", 0.9, 0.9, 2.9, 2.9, None), {(0, 0)}),
                              (("polygone", 0, 0, 2, 2, points), {(1, 1)})):
            with self.subTest(forme[0]):
                self.assertEqual({(x, l) for x in (0, 1) for l in (0, 1) if not personnages.touche(forme, x, l)}, libres)

    def test_zones_de_controle(self):
        """Une zone par nom de la carte, tous les monstres représentés, personne au bord sauf au Port."""
        liste = zones.zones(CARTE)
        self.assertEqual(len(liste), len(CARTE.objets["zone"]))
        self.assertEqual([nom for nom, _, _, bord in liste if bord], ["port"])
        self.assertLessEqual(set(personnages.MONSTRES), {n for _, _, dedans, _ in liste for n in dedans})

    def test_calques_hauts_par_dessus(self):
        sans, avec = (CARTE.composer(RECT, personnages=p) for p in (False, True))
        change = (sans.image != avec.image).any(axis=2)
        self.assertTrue(change.any())
        visibles = (avec.proprio == 12) | (avec.voile == 12) | (avec.voile != 255)
        self.assertTrue(visibles[change].all())
        # Les tuiles opaques de deco-3 et des toits cachent toujours les personnages.
        self.assertTrue((avec.proprio[(sans.proprio >= 8) & (sans.proprio < 12)] < 12).all())


class Banc(unittest.TestCase):
    """Lance comparer.main sur une capture fabriquée et relit son rapport."""

    def setUp(self):
        dossier = tempfile.TemporaryDirectory()
        self.addCleanup(dossier.cleanup)
        self.dossier = Path(dossier.name)
        relecture = mock.patch.object(comparer, "Carte", lambda _: CARTE)
        relecture.start()
        self.addCleanup(relecture.stop)

    def lancer(self, image, *options, rect=RECT):
        chemin = self.dossier / "capture.png"
        Image.fromarray(np.asarray(image, np.uint8)).save(chemin)
        with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
            code = comparer.main([str(chemin), "--rect", *map(str, rect), "--sortie", str(self.dossier), *options])
        rapport = self.dossier / "capture_diff.json"
        return code, json.loads(rapport.read_text(encoding="utf-8")) if rapport.exists() else None

    def injecter(self, calque, col, ligne, gid=0, tuile=None, rect=RECT):
        """Capture fautive : la carte rendue avec une seule cellule modifiée."""
        carte = copie_carte()
        if tuile is not None:
            gid = 0x07FFFFF0
            carte._tuiles[gid] = tuile
        carte.calques[calque][199 - ligne, col] = gid
        return carte.composer(rect).image


class Comparaison(Banc):
    def verifier_detection(self, image, calque, col, ligne):
        code, rapport = self.lancer(image)
        self.assertEqual(code, 1, rapport)
        self.assertEqual([(t["col"], t["ligne"]) for t in rapport["tuiles"]], [(col, ligne)])
        self.assertEqual((rapport["decalage"], rapport["gain"]), ([0, 0], [1.0, 1.0, 1.0]))
        fautifs = {n.replace(" (voile)", "") for n, s in rapport["calques"].items() if s["ecarts"]}
        self.assertIn(calque, fautifs)

    def test_capture_identique(self):
        code, rapport = self.lancer(CARTE.composer(RECT).image)
        self.assertEqual((code, rapport["total"]["ecarts"]), (0, 0))

    def test_tuile_decalee_d_un_pixel(self):
        gid = CARTE.calques["mur-2"][199 - 64, 172]
        px = CARTE.tuile(gid).rgba
        decalee = np.zeros_like(px)
        decalee[:, 1:] = px[:, :-1]
        tuile = Tuile(decalee, np.zeros((48, 48), bool), False)
        self.verifier_detection(self.injecter("mur-2", 172, 64, tuile=tuile), "mur-2", 172, 64)

    def test_tuile_manquante(self):
        self.verifier_detection(self.injecter("mur-2", 172, 64), "mur-2", 172, 64)

    def test_retournement_faux(self):
        gid = int(CARTE.calques["mur-2"][199 - 64, 172]) ^ BIT_H
        self.verifier_detection(self.injecter("mur-2", 172, 64, gid), "mur-2", 172, 64)

    def test_ombre_manquante(self):
        # Au Port, les ombres peintes sont dans deco-3 et toit-1 ; aucune dans toit-3.
        code, rapport = self.lancer(CARTE.composer(RECT, sans=["PM_Shadows"]).image)
        self.assertEqual(code, 1)
        # Le reste est posé sur des pixels sombres : écart inférieur à la tolérance.
        self.assertGreater(rapport["calques"]["deco-3 (voile)"]["taux"], 0.8)

    def test_melange_lineaire_d_unity(self):
        """Une tuile semi-transparente peut s'écarter de 6 niveaux, pas de 7, et un pixel opaque de 3 seulement."""
        comp = CARTE.composer(RECT)
        juges = ~comp.animee & (comp.image.max(axis=2) < 240)
        for zone, ecart, code in ((comp.melange, 6, 0), (comp.melange, 7, 1), (~comp.melange, 4, 1), (~comp.melange, 3, 0)):
            with self.subTest(melange=zone is comp.melange, ecart=ecart):
                image = comp.image.copy()
                touches = np.zeros(zone.shape, bool)
                touches.flat[np.flatnonzero(zone & juges)[:5000]] = True
                image[touches, 2] += ecart
                obtenu, rapport = self.lancer(image)
                self.assertEqual((obtenu, rapport["total"]["ecarts"]), (code, 5000 if code else 0))
                self.assertEqual(rapport["melange_admis"], 5000 if ecart == 6 else 0)

    def test_melange_efface_par_une_tuile_opaque(self):
        """Seul compte ce qui se voit : un mélange recouvert par un pixel opaque n'a plus de tolérance."""
        comp = CARTE.composer(RECT)
        dernier = CARTE.composer(RECT, ["toit-3"], fond=None).image[..., 3]
        self.assertFalse(comp.melange[dernier == 255].any())
        self.assertTrue(comp.melange[(dernier > 0) & (dernier < 255)].all())

    def test_voile_de_foret_garde(self):
        """Capture juste de la Forêt Interdite : ombres portées retirées, voile gardé."""
        image = CARTE.composer(FORET, sans=["ombres-portees"]).image
        code, rapport = self.lancer(image, "--sans", "ombres-portees", rect=FORET)
        self.assertEqual((code, rapport["total"]["ecarts"]), (0, 0))
        self.assertEqual(self.lancer(image, "--sans", "PM_Shadows", rect=FORET)[0], 1)
        self.assertEqual(self.lancer(image, rect=FORET)[0], 1)
        voile_oublie = CARTE.composer(FORET, sans=["PM_Shadows"]).image
        self.assertEqual(self.lancer(voile_oublie, "--sans", "ombres-portees", rect=FORET)[0], 1)

    def test_decalage_global(self):
        image = np.roll(CARTE.composer(RECT).image, (-2, 3), axis=(0, 1))
        code, rapport = self.lancer(image)
        self.assertEqual((code, rapport["decalage"], rapport["total"]["ecarts"]), (1, [3, -2], 0))
        self.assertEqual(self.lancer(image, "--decalage-max", "3")[0], 0)

    def test_gain_global(self):
        image = np.rint(CARTE.composer(RECT).image * [0.8, 0.7, 0.9])
        code, rapport = self.lancer(image)
        self.assertEqual((code, rapport["total"]["ecarts"]), (1, 0))
        np.testing.assert_allclose(rapport["gain"], [0.8, 0.7, 0.9], atol=0.005)
        self.assertEqual(self.lancer(image, "--gain-max", "0.35")[0], 0)

    def test_seuils_du_portage(self):
        """Une tuile entière décalée de 3 niveaux passe, de 4 échoue ; un gain de 2 % passe, de 5 % échoue."""
        ref = CARTE.composer(RECT).image
        for ecart, code in ((3, 0), (4, 1)):
            image = ref.copy()
            zone = image[96:144, 96:144]
            zone[:] = np.where(zone < 128, zone + ecart, zone - ecart)
            with self.subTest(ecart=ecart):
                self.assertEqual(self.lancer(image)[0], code)
                # Un gain mesuré à 0,9999 ne change pas le verdict.
                with mock.patch.object(comparer, "estimer_gain", lambda *_: np.full(3, 0.9999)):
                    self.assertEqual(self.lancer(image)[0], code)
        for gain, code in ((0.99, 0), (0.95, 1)):
            self.assertEqual(self.lancer(np.rint(ref * gain))[0], code)

    def test_ecart_juge_avant_l_echelle(self):
        """Tant que le gain est admis, 3 niveaux d'écart restent 3, et 4 restent un défaut."""
        ref = CARTE.composer(RECT).image
        for gain in (0.981, 0.985, 1.01):
            for ecart, code in ((3, 0), (4, 1)):
                image = np.rint(np.clip(ref * np.float32(gain), 0, 255))
                zone = image[96:144, 96:144]
                zone[:] = np.where(zone < 128, zone + ecart, zone - ecart)
                with self.subTest(gain=gain, ecart=ecart), \
                        mock.patch.object(comparer, "estimer_gain", lambda *_: np.full(3, gain)):
                    obtenu, rapport = self.lancer(image)
                    self.assertEqual((obtenu, rapport["total"]["ecarts"] > 0), (code, bool(code)))
                    if not code:
                        self.assertEqual(rapport["melange_admis"], 0)

    def test_erreur_locale_malgre_decalage_et_gain(self):
        image = np.rint(np.roll(self.injecter("mur-2", 172, 64), (0, 2), axis=(0, 1)) * 0.6)
        code, rapport = self.lancer(image, "--decalage-max", "2", "--gain-max", "0.5")
        self.assertEqual((code, [(t["col"], t["ligne"]) for t in rapport["tuiles"]]), (1, [(172, 64)]))

    def test_personnages(self):
        image = CARTE.composer(RECT, personnages=True).image
        code, rapport = self.lancer(image, "--personnages")
        self.assertEqual((code, rapport["total"]["ecarts"]), (0, 0))
        self.assertGreater(rapport["calques"]["personnages"]["compares"], 5000)
        self.assertEqual(self.lancer(image)[0], 1)

    def test_barres_de_vie(self):
        """Seuls les pixels indécis sont ignorés : ni une barre absente, ni une barre décalée d'un pixel ne passe."""
        rect = (74, 110, 24, 26)  # Forêt : neuf monstres.
        options = ("--portage", "--sans", "ombres-portees", "--sans", "ombres-peintes")
        composer = functools.partial(CARTE.composer, rect, sans=("ombres-portees", "ombres-peintes"), portage=True)
        comp = composer()
        image = comp.image.copy()
        image[comp.indecis] = 255 - image[comp.indecis]
        self.assertEqual(self.lancer(image, *options, rect=rect)[0], 0)
        self.assertTrue(comp.indecis.any())
        sprites = personnages.lister(CARTE, True)
        barres = [s for s in sprites if s.genre == "barre"]
        self.assertLess(comp.indecis.sum(), len(barres_vues(rect)) * 52.5 * 16.5 / 3)  # Une rangée sur trois au plus.
        for modifier in (lambda s: [], lambda s: [dataclasses.replace(s, y=s.y + 1)]):
            modifies = [r for s in sprites for r in (modifier(s) if s in barres else [s])]
            with mock.patch.object(personnages, "lister", lambda *_: modifies):
                image = composer().image
            self.assertEqual(self.lancer(image, *options, rect=rect)[0], 1)

    def test_personnage_decale_ou_absent(self):
        for modifier in (lambda s: [], lambda s: [personnages.Sprite(s.nom, s.planche, s.cellule, s.x + 2, s.y)]):
            sprites = [r for s in personnages.lister(CARTE) for r in (modifier(s) if s.nom == "Jean" else [s])]
            with mock.patch.object(personnages, "lister", lambda *_: sprites):
                image = CARTE.composer(RECT, personnages=True).image
            code, rapport = self.lancer(image, "--personnages")
            self.assertEqual(code, 1)
            self.assertTrue(all(171 <= t["col"] <= 173 and 58 <= t["ligne"] <= 60 for t in rapport["tuiles"]))

    def test_capture_noire(self):
        self.assertEqual(self.lancer(np.zeros_like(CARTE.composer(RECT).image), "--gain-max", "0.5")[0], 1)

    def test_animations_masquees(self):
        carte = Carte()
        for ts in carte.tilesets:
            ts.frames = {k: v[1:] + v[:1] for k, v in ts.frames.items()}
        image = carte.composer(RECT).image
        self.assertEqual(self.lancer(image)[0], 0)
        self.assertEqual(self.lancer(image, "--sans-masque")[0], 1)

    def test_exclusion_d_un_personnage(self):
        image = CARTE.composer(RECT).image.copy()
        image[480:576, 480:576] = 255  # colonnes 174-175, lignes 62-63
        self.assertEqual(self.lancer(image)[0], 1)
        self.assertEqual(self.lancer(image, "--exclure", "174", "62", "2", "2")[0], 0)

    def test_capture_multiple_entier_et_taille_invalide(self):
        image = CARTE.composer(RECT).image
        self.assertEqual(self.lancer(image.repeat(2, axis=0).repeat(2, axis=1))[0], 0)
        self.assertEqual(self.lancer(image[:-1])[0], 2)


class Ombres(Banc):
    ZONE = (166, 57, 14, 10)

    @classmethod
    def setUpClass(cls):
        cls.ref = CARTE.composer(cls.ZONE).image
        h, w = cls.ref.shape[:2]
        y, x = np.mgrid[0:h, 0:w]
        # Ombre à bord oblique, bande verticale et disque : lumière 1, ombre 0.
        ombre = (x + y < 330) | ((x > 380) & (x < 460)) | ((x - 580) ** 2 + (y - 330) ** 2 < 90 ** 2)
        cls.nette = np.where(ombre, 0.0, 1.0)

    @staticmethod
    def adoucir(lumiere, largeur):
        """Rampe horizontale : largeur - 1 pixels intermédiaires sur un bord vertical."""
        bord = np.pad(lumiere, ((0, 0), (largeur // 2, largeur - 1 - largeur // 2)), mode="edge")
        return np.mean([bord[:, i:i + lumiere.shape[1]] for i in range(largeur)], axis=0)

    def eclairer(self, image, lumiere, facteur=0.48, teinte=(1, 1, 1)):
        k = facteur + (1 - facteur) * np.asarray(lumiere, float)[..., None]
        return np.rint(ombres.vers_srgb(ombres.vers_lineaire(image) * k * np.array(teinte)))

    def juger(self, image, *options, neutre=None, rect=ZONE):
        """Capture éclairée `image`, accompagnée d'une capture neutre, juste par défaut."""
        chemin = self.dossier / "neutre.png"
        Image.fromarray(self.ref if neutre is None else neutre).save(chemin)
        return self.lancer(image, "--ombres", "--neutre", str(chemin), *options, rect=rect)

    def test_conversion_lineaire(self):
        np.testing.assert_allclose(ombres.vers_srgb(ombres.vers_lineaire(np.arange(256))), np.arange(256), atol=0.01)
        self.assertAlmostEqual(float(ombres.vers_srgb(0.48 * ombres.vers_lineaire(200))), 143.6, delta=0.05)

    def test_ombres_justes_acceptees(self):
        for nom, lumiere in (("nette", self.nette), ("1 px", self.adoucir(self.nette, 2)),
                             ("2 px", self.adoucir(self.nette, 3)), ("soleil", np.ones_like(self.nette)),
                             ("tout à l'ombre", np.zeros_like(self.nette))):
            with self.subTest(nom):
                image = self.eclairer(self.ref, lumiere)
                code, rapport = self.juger(image)
                self.assertEqual((code, rapport["total"]["ecarts"], rapport["decalage"]), (0, 0, [0, 0]), rapport["echecs"])
                np.testing.assert_allclose(rapport["gain"], 1, atol=0.02)
        self.assertEqual(rapport["lumiere"]["eclaire"], 0)

    def test_sans_option_une_ombre_est_une_erreur(self):
        self.assertEqual(self.lancer(self.eclairer(self.ref, self.nette), rect=self.ZONE)[0], 1)

    def test_ombre_peinte_oubliee(self):
        """Capture : la carte avec ses ombres peintes. Référence : sans elles. Attendu : écart."""
        for rect in (RECT, FORET):
            with self.subTest(rect=rect):
                sans = ("--sans", "ombres-portees")
                peinte = CARTE.composer(rect).image
                propre = CARTE.composer(rect, sans=["ombres-portees"]).image
                code, rapport = self.juger(peinte, *sans, neutre=peinte, rect=rect)
                self.assertEqual(code, 1)
                self.assertTrue(rapport["echecs"] and all(e.startswith("capture neutre") for e in rapport["echecs"]),
                                rapport["echecs"])
                self.assertEqual(self.juger(propre, *sans, neutre=propre, rect=rect)[0], 0)
                # Sans capture neutre, l'outil refuse de conclure.
                self.assertEqual(self.lancer(peinte, "--ombres", *sans, rect=rect)[0], 2)

    def test_erreur_dans_la_seule_capture_neutre(self):
        neutre = self.injecter("mur-2", 172, 64, rect=self.ZONE)
        code, rapport = self.juger(self.eclairer(self.ref, self.nette), neutre=neutre)
        self.assertEqual((code, rapport["total"]["ecarts"]), (1, 0))
        self.assertEqual([(t["col"], t["ligne"]) for t in rapport["neutre"]["tuiles"]], [(172, 64)])

    def test_transition_trop_large(self):
        for largeur in (4, 6, 12):
            with self.subTest(largeur - 1):
                code, rapport = self.juger(self.eclairer(self.ref, self.adoucir(self.nette, largeur)))
                self.assertEqual(code, 1)
                self.assertGreater(rapport["total"]["ecarts"], 0)
        self.assertEqual(self.juger(self.eclairer(self.ref, self.adoucir(self.nette, 4)), "--bande", "3")[0], 0)

    def test_eclat_de_lumiere_plus_fin_que_la_transition(self):
        """Signalé, puisqu'il n'atteint jamais la pleine lumière, mais loin de faire échouer."""
        lumiere = np.zeros_like(self.nette)
        lumiere[200:230, 300] = 1
        code, rapport = self.juger(self.eclairer(self.ref, self.adoucir(lumiere, 3)))
        self.assertEqual(code, 0)
        self.assertTrue(0 < rapport["total"]["ecarts"] <= 90)

    def test_eclairement_faux_dans_un_carre(self):
        """Une tuile et demie mal éclairée : colonnes 170-171, lignes 63-64."""
        for nom, facteur, teinte in (("pénombre", 0.72, (1, 1, 1)), ("ombre double", 0.48 ** 2, (1, 1, 1)),
                                     ("trop claire", 1.5, (1, 1, 1)), ("teintée", 0.48, (1, 0.8, 1.3))):
            with self.subTest(nom):
                image = self.eclairer(self.ref, np.ones_like(self.nette))
                carre = np.s_[96:168, 192:264]
                image[carre] = np.clip(self.eclairer(self.ref[carre], np.zeros((72, 72)), facteur, teinte), 0, 255)
                code, rapport = self.juger(image)
                self.assertEqual(code, 1)
                # Les pixels sombres du carré restent sous la tolérance.
                self.assertGreater(rapport["total"]["ecarts"], 0.5 * 72 * 72)
                self.assertTrue(all(170 <= t["col"] <= 171 and 63 <= t["ligne"] <= 64 for t in rapport["tuiles"]))

    def test_mauvais_facteur_partout(self):
        code, rapport = self.juger(self.eclairer(self.ref, self.nette, facteur=0.3))
        self.assertEqual(code, 1)
        self.assertEqual(self.juger(self.eclairer(self.ref, self.nette, facteur=0.3), "--facteur-ombre", "0.3")[0], 0)

    def test_lumiere_des_torches(self):
        """Une torche éclaire un sol plat : admise de sa couleur et de son intensité, refusée autrement."""
        torche = {"color": "#FF9A45", "range": 5.5, "intensity": 1.1, "flickerAmplitude": 0.25, "activation": "always",
                  "forward": 1.3, "lift": 0.4}
        lampe = {**torche, "activation": "night"}
        fichiers = {}
        for nom, genre in (("torche", torche), ("lampe", lampe)):
            fichiers[nom] = self.dossier / f"{nom}.json"
            fichiers[nom].write_text(json.dumps({"kinds": {nom: genre}, "lights": [
                {"id": "a", "kind": nom, "x": 172.5, "y": 61, "height": 1.08}]}), encoding="utf-8")
        x0, l0, _, h = self.ZONE
        y, x = np.mgrid[0:self.ref.shape[0], 0:self.ref.shape[1]]
        haut = torche["lift"] + 1.08
        d2 = ((x + 0.5) / 48 + x0 - 172.5) ** 2 + (l0 + h - (y + 0.5) / 48 - (61 - torche["forward"])) ** 2 + haut ** 2
        recu = torche["intensity"] * np.clip(1 - (d2 / 5.5 ** 2) ** 2, 0, 1) ** 2 / d2 * haut / np.sqrt(d2)
        soleil = 0.48 + 0.52 * self.adoucir(self.nette, 3)[..., None]
        orange = ombres.vers_lineaire([255, 154, 69])
        for nom, couleur, force, sources, code in (
                ("juste", orange, 1, "torche", 0), ("vacillante", orange, 1.25, "torche", 0), ("éteinte", orange, 0, "torche", 0),
                ("bleue", orange[::-1], 1, "torche", 1), ("trop forte", orange, 12, "torche", 1), ("la nuit seulement", orange, 1, "lampe", 1)):
            with self.subTest(nom):
                image = np.rint(ombres.vers_srgb(ombres.vers_lineaire(self.ref) * (soleil + force * recu[..., None] * couleur)))
                vu, rapport = self.juger(image, "--sources", str(fichiers[sources]))
                self.assertEqual(vu, code, rapport["echecs"])

    def test_erreurs_de_tuile_sous_ombre_douce(self):
        gid = int(CARTE.calques["mur-2"][199 - 64, 172])
        decalee = np.zeros((48, 48, 4), np.uint8)
        decalee[:, 1:] = CARTE.tuile(gid).rgba[:, :-1]
        for lumiere in (self.adoucir(self.nette, 3), np.zeros_like(self.nette)):
            for nom, options in (("manquante", {}), ("retournée", {"gid": gid ^ BIT_H}),
                                 ("décalée", {"tuile": Tuile(decalee, np.zeros((48, 48), bool), False)})):
                with self.subTest(nom):
                    image = self.injecter("mur-2", 172, 64, rect=self.ZONE, **options)
                    code, rapport = self.juger(self.eclairer(image, lumiere))
                    self.assertEqual((code, [(t["col"], t["ligne"]) for t in rapport["tuiles"]]), (1, [(172, 64)]))

    def test_decalage_et_gain_sous_ombre(self):
        image = np.roll(self.eclairer(self.ref, self.adoucir(self.nette, 3), teinte=(0.9, 0.8, 0.85)), (1, -2), axis=(0, 1))
        code, rapport = self.juger(image)
        self.assertEqual((code, rapport["decalage"]), (1, [-2, 1]))
        np.testing.assert_allclose(rapport["gain"], [0.9, 0.8, 0.85], atol=0.02)
        self.assertEqual(self.juger(image, "--decalage-max", "2", "--gain-max", "0.25")[0], 0)


if __name__ == "__main__":
    unittest.main()

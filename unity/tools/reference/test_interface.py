"""Preuves du comparateur d'interface : python -m unittest test_interface (depuis ce dossier)."""
import contextlib
import copy
import io
import json
import re
import tempfile
import unittest
from fnmatch import fnmatchcase
from pathlib import Path

from PIL import Image, ImageDraw

import comparer_interface as ci
import ecrans_java

ASSETS = ecrans_java.RACINE / "assets"
REPLIQUES = json.loads((ASSETS / "dialogues.json").read_text(encoding="utf-8"))


def texte(t, x, y, largeur=200, hauteur=16, **autres):
    return {"id": t[:8], "type": "texte", "x": x, "y": y, "largeur": largeur, "hauteur": hauteur, "texte": t,
            "couleur": "#FFFFFF", "police": "lsans", "taille": 22.5, **autres}


def boite(genre, x, y, largeur, hauteur, source=None, **autres):
    return {"id": genre, "type": genre, "x": x, "y": y, "largeur": largeur, "hauteur": hauteur,
            **({"source": source} if source else {}), **autres}


JAVA = [
    boite("image", 0, 0, 332, 140, "UI/player_status.png"),
    boite("image", 46, 36, 48, 48, "UI/icon/weapon/SW01-icon.png"),
    boite("cadre", 300, 400, 680, 190, couleur="#000000", bordure="#FFFFFF"),
    boite("trait", 300, 440, 680, 1.5, couleur="#FFFFFF"),
    texte("Duc_Michel :", 315, 415),
    texte("Ah, un aventurier ! Vous tombez", 315, 460, 640),
    texte("à pic.", 315, 490, 90),
    texte("Accepter", 600, 560, 100),
]


MONDE = "#FF00FF"


def dessiner(elements, fond=MONDE):
    """Fausse capture : fond et contour de chaque élément, et l'image elle-même si c'en est une du jeu."""
    image = Image.new("RGB", ci.TAILLE, fond)
    dessin = ImageDraw.Draw(image, "RGBA")  # Ce mode mélange les couleurs translucides, comme le Java.
    for e in (e for e in elements if "hauteur" in e):
        if e["type"] == "image" and (ASSETS / (e.get("source") or "")).is_file():
            with Image.open(ASSETS / e["source"]) as source:
                source = source.convert("RGBA").resize((max(1, round(e["largeur"])), max(1, round(e["hauteur"]))), Image.NEAREST)
            image.paste(source, (round(e["x"]), round(e["y"])), source)
        plein = e.get("couleur") if e["type"] in ("cadre", "trait") else None
        dessin.rectangle((e["x"], e["y"], e["x"] + e["largeur"], e["y"] + e["hauteur"]), plein, e.get("bordure") or plein or "white")
    return image


def ecrire_lancement(dossier, monde=MONDE):
    """Manifeste d'un lancement qui aurait écrit toutes les captures du dossier."""
    etats = {f.stem: {s: ci.empreinte(f.with_suffix(s)) for s in (".png", ".json") if f.with_suffix(s).exists()} for f in dossier.glob("*.png")}
    (dossier / ci.MANIFESTE).write_text(json.dumps({"debut": "2026-01-01 00:00:00", "monde": monde, "etats": etats}), encoding="utf-8")


def lire_libgdx(chemin, classe):
    """Champs simples de chaque objet d'un fichier au format souple de libGDX."""
    blocs = (ASSETS / chemin).read_text(encoding="utf-8").split(f"class: com.empire.rpg.{classe}\n")[1:]
    return [dict(re.findall(r'^\t{1,2}(\w+): "?([^{\n]*?)"?$', bloc, re.M)) for bloc in blocs]


class Interface(unittest.TestCase):
    def setUp(self):
        dossier = tempfile.TemporaryDirectory()
        self.addCleanup(dossier.cleanup)
        self.dossier = Path(dossier.name)

    def ecrire(self, cote, elements, nom="DIA-02", image=None, **racine):
        (self.dossier / cote).mkdir(exist_ok=True)
        (self.dossier / cote / f"{nom}.json").write_text(json.dumps({"elements": elements, **racine}), encoding="utf-8")
        (image or dessiner(elements, racine.get("fond", MONDE))).save(self.dossier / cote / f"{nom}.png")

    def lancer(self, unity, java=JAVA, voulus=(), nom="DIA-02", **capture):
        """Compare un état. `capture` : son image si elle n'est pas celle des éléments, et son fond plein."""
        for ancien in self.dossier.glob("*/*.*"):
            ancien.unlink()
        self.ecrire("java", java, nom)
        (self.dossier / "unity").mkdir(exist_ok=True)
        if unity is not None:
            self.ecrire("unity", unity, nom, **capture)
        (self.dossier / "voulus.json").write_text(json.dumps({"ecarts": list(voulus)}), encoding="utf-8")
        return self.juger(nom=nom)

    def juger(self, lancement=True, nom="DIA-02"):
        if lancement:
            ecrire_lancement(self.dossier / "unity")
        sortie = io.StringIO()
        with contextlib.redirect_stdout(sortie), contextlib.redirect_stderr(sortie):
            code = ci.main([str(self.dossier / "unity"), "--java", str(self.dossier / "java"), "--voulus",
                            str(self.dossier / "voulus.json"), "--images", str(self.dossier / "java"), "--sortie", str(self.dossier / "sortie")])
        rapport = self.dossier / "sortie/rapport.json"
        ecarts = json.loads(rapport.read_text(encoding="utf-8"))[nom].get("ecarts") if code < 2 else None
        return code, ecarts and [(e["genre"], e["element"]) for e in ecarts], sortie.getvalue()

    def unity(self, **changements):
        """Copie du Java dont l'élément d'indice i est modifié, ou retiré si la valeur est None."""
        elements = copy.deepcopy(JAVA)
        for i, valeurs in changements.items():
            elements[int(i[1:])] = valeurs and {**elements[int(i[1:])], **valeurs}
        return [e for e in elements if e]

    def test_identique(self):
        self.assertEqual(self.lancer(self.unity())[:2], (0, []))

    def test_elements_absents(self):
        for i, nom in ((0, "image player-status"), (2, "cadre cadre"), (3, "trait trait"), (7, "« Accepter »")):
            with self.subTest(nom):
                self.assertEqual(self.lancer(self.unity(**{f"e{i}": None}))[:2], (1, [("absent", nom)]))
                java = [e for j, e in enumerate(JAVA) if j != i]
                self.assertEqual(self.lancer(self.unity(), java)[:2], (1, [("en_trop", nom)]))

    def test_deplacement(self):
        for i, nom in ((1, "image weapon-sw01"), (4, "« Duc_Michel : »"), (2, "cadre cadre"), (3, "trait trait")):
            e = JAVA[i]
            t = 8 if e["type"] == "texte" else 1
            for dx, dy, code in ((t, 0, 0), (0, -t, 0), (t + 1, 0, 1), (0, t + 1, 1), (-t - 1, 0, 1)):
                with self.subTest(nom, dx=dx, dy=dy):
                    resultat = self.lancer(self.unity(**{f"e{i}": {"x": e["x"] + dx, "y": e["y"] + dy}}))
                    self.assertEqual(resultat[:2], (code, [("deplace", nom)] if code else []), resultat[2])

    def test_taille_d_une_image(self):
        self.assertEqual(self.lancer(self.unity(e0={"largeur": 330}))[:2], (1, [("deplace", "image player-status")]))

    def test_texte_different(self):
        for faux in ("Accepter ?", "Refuser", "accepter"):
            with self.subTest(faux):
                self.assertEqual(self.lancer(self.unity(e7={"texte": faux}))[:2], (1, [("texte", "« Accepter »")]))

    def test_texte_different_et_deplace(self):
        code, ecarts, _ = self.lancer(self.unity(e7={"texte": "Accepter.", "x": 900}))
        self.assertEqual((code, set(ecarts)), (1, {("texte", "« Accepter »"), ("deplace", "« Accepter »")}))

    def test_retours_a_la_ligne(self):
        """Unity donne en un seul texte ce que le Java dessine ligne par ligne : les coupures doivent être les mêmes."""
        entier = "« Ah, un aventurier ! Vous tombez à pic. »"
        for t, attendu in (("Ah, un aventurier ! Vous tombez\nà pic.", (0, [])),
                           ("Ah, un aventurier ! Vous\ntombez à pic.", (1, [("lignes", entier)])),
                           ("Ah, un aventurier ! Vous tombez à pic.", (1, [("lignes", entier)]))):
            with self.subTest(t):
                un = texte(t, 313, 456, 646, 54)
                self.assertEqual(self.lancer([*self.unity(e5=None, e6=None), un])[:2], attendu)
        autre = texte("Ah, un aventurier ! Vous tombez\nà pic", 313, 456, 646, 54)
        self.assertEqual(self.lancer([*self.unity(e5=None, e6=None), autre])[0], 1)
        # Deux morceaux d'une même ligne ne sont pas un retour à la ligne.
        coupe = [texte("Duc_Michel", 315, 415, 180), texte(":", 507, 415, 8)]
        self.assertEqual(self.lancer([*self.unity(e4=None), *coupe])[:2], (0, []))

    def test_police_et_taille(self):
        self.assertEqual(self.lancer(self.unity(e7={"police": "Inter-Regular"}))[:2], (1, [("police", "« Accepter »")]))
        self.assertEqual(self.lancer(self.unity(e7={"taille": 22}))[:2], (1, [("taille", "« Accepter »")]))

    def test_couleur(self):
        """La sélection d'un menu ne se voit qu'à la couleur."""
        self.assertEqual(self.lancer(self.unity(e7={"couleur": "#ffff00"}))[:2], (1, [("couleur", "« Accepter »")]))
        self.assertEqual(self.lancer(self.unity(e7={"couleur": "#ffffff"}))[0], 0)

    def test_textures_renommees(self):
        renommees = {"e0": {"source": "player-status"}, "e1": {"source": "weapon-sw01"}}
        image = dessiner(JAVA)
        self.assertEqual(self.lancer(self.unity(**renommees), image=image)[:2], (0, []))
        self.assertEqual(self.lancer(self.unity(e1={"source": "weapon-hb01"}), image=image)[0], 1)

    def test_bordure_et_champ_de_nom(self):
        """La bordure tracée en quatre traits fait partie du cadre ; l'habillage du champ de nom est un cadre."""
        cadre = boite("cadre", 100, 100, 400, 200)
        cotes = [boite("trait", 100, 100, 400, 3), boite("trait", 100, 297, 400, 3),
                 boite("trait", 100, 100, 3, 200), boite("trait", 497, 100, 3, 200)]
        separation = boite("trait", 100, 150, 400, 3)
        self.assertEqual(self.lancer([cadre, separation], [cadre, *cotes, separation])[:2], (0, []))
        self.assertEqual(self.lancer([cadre], [cadre, *cotes, separation])[1], [("absent", "trait trait")])
        champ, curseur = boite("image", 380, 560, 266, 40, "uiskin.png"), boite("image", 500, 562, 2, 36, "uiskin.png")
        self.assertEqual(self.lancer([boite("cadre", 380, 560, 266, 40), boite("trait", 500, 562, 2, 36)], [champ, curseur])[0], 0)
        self.assertEqual(self.lancer([separation], [{**cadre, "invisible": True}, separation])[:2], (0, []))

    def test_boite_d_un_texte_plus_large(self):
        """Même police : les deux bords comptent. Autre police, déjà signalée : une seule attache suffit."""
        for x, meme, autre in ((570, True, False), (600, True, False), (540, True, False), (550, True, True)):
            for police, deplace in (("lsans", meme), ("Inter-Regular", autre)):
                with self.subTest(x=x, police=police):
                    ecarts = self.lancer(self.unity(e7={"x": x, "largeur": 160, "police": police}))[1]
                    self.assertEqual(("deplace", "« Accepter »") in ecarts, deplace)

    def test_ordre_d_une_liste(self):
        """L'ordre reste contrôlé quand la nouvelle disposition est un écart voulu et validé."""
        java = [texte(f"Objet {n}", 100, 100 + 30 * i) for i, n in enumerate("ABCDE")]
        disposition = {"numero": "BUG-23", "etats": "DIA-*", "ecart": "deplace", "raison": "essai", "valide": True}
        grille = [texte(f"Objet {n}", 500 + 250 * (i % 2), 200 + 60 * (i // 2)) for i, n in enumerate("ABCDE")]
        disposition = [{**disposition, "element": a["texte"], "attendu": [b["x"] - a["x"], b["y"] - a["y"]]}
                       for a, b in zip(java, grille)]
        self.assertEqual(self.lancer(grille, java, disposition)[0], 0)
        grille[1]["texte"], grille[3]["texte"] = grille[3]["texte"], grille[1]["texte"]
        code, ecarts, _ = self.lancer(grille, java, disposition)
        self.assertEqual((code, {g for g, _ in ecarts}), (1, {"deplace", "ordre"}))

    def test_textes_identiques_apparies_au_plus_proche(self):
        java = [texte("Pioche", 100, 100), texte("Pioche", 100, 300)]
        self.assertEqual(self.lancer(java[::-1], java)[:2], (0, []))
        self.assertEqual(self.lancer(java[1:], java)[:2], (1, [("absent", "« Pioche »")]))

    def test_images_sans_nom_appariees_par_position(self):
        sans_nom = [{c: v for c, v in e.items() if c != "source"} for e in self.unity()]
        self.assertEqual(self.lancer(sans_nom)[:2], (0, []))
        self.assertEqual(self.lancer(sans_nom[1:])[:2], (1, [("absent", "image player-status")]))

    def test_mauvaise_image_a_la_bonne_place(self):
        code, ecarts, _ = self.lancer(self.unity(e1={"source": "BO02-icon"}))
        self.assertEqual((code, sorted(ecarts)), (1, [("absent", "image weapon-sw01"), ("en_trop", "image weapon-bo02")]))

    def test_ecart_voulu(self):
        voulu = {"numero": "BUG-09", "etats": "DIA-*", "ecart": "absent", "element": "Accepter", "raison": "essai", "valide": True}
        unity = self.unity(e7=None)
        code, ecarts, sortie = self.lancer(unity, voulus=[voulu])
        self.assertEqual((code, ecarts), (0, [("absent", "« Accepter »")]))
        self.assertIn("voulu BUG-09", sortie)
        # Il ne couvre ni un autre état, ni un autre genre d'écart, ni un autre élément.
        for autre in ({"etats": "MEN-*"}, {"ecart": "taille"}, {"element": "Refuser"}):
            self.assertEqual(self.lancer(unity, voulus=[{**voulu, **autre}])[0], 1)
        # Décision validée que l'écran n'applique pas : un défaut, pas une simple proposition.
        for valide in (True, False):
            code, _, sortie = self.lancer(self.unity(), voulus=[{**voulu, "valide": valide}])
            self.assertEqual(code, int(valide))
            self.assertIn("jamais constaté", sortie)
        code, _, sortie = self.lancer(unity, voulus=[{**voulu, "numero": "BUG-99"}])
        self.assertEqual(code, 1)
        self.assertIn("proposé sous BUG-99, numéro absent de l'inventaire", sortie)
        # Proposée mais pas validée, une entrée n'excuse rien.
        code, _, sortie = self.lancer(unity, voulus=[{**voulu, "valide": False}])
        self.assertEqual(code, 1)
        self.assertIn("proposé sous BUG-09, non validé", sortie)
        self.assertEqual(self.lancer(unity, voulus=[{**voulu, "valide": False}, voulu])[0], 0)

    def test_texte_corrige(self):
        """Une correction validée fixe le texte attendu : ni l'ancien, ni un autre ne passe."""
        java = [texte("Valeur : 30", 724, 330, 105)]
        voulu = {"numero": "BUG-09", "etats": "DIA-*", "ecart": "texte", "element": "Valeur : 30", "fragment": "30",
                 "attendu": "120", "raison": "essai", "valide": True}
        for prix, x, code in (("120", 724, 0), ("60", 724, 1), ("30", 724, 1), ("120", 760, 1)):
            with self.subTest(prix=prix, x=x):
                unity = [texte(f"Valeur : {prix}", x, 330, 105 + 12.5 * (len(prix) - 2))]
                self.assertEqual(self.lancer(unity, java, [voulu])[0], code)
                # Non validée, elle ne change rien : le texte du Java reste attendu.
                self.assertEqual(self.lancer(unity, java, [{**voulu, "valide": False}])[0], int(prix != "30"))
        for incomplete in ({"ecart": "absent"}, {"ecart": "couleur"}):
            self.assertEqual(self.lancer(java, java, [{**voulu, **incomplete}])[0], 2)

    def test_coupures_d_un_texte_corrige(self):
        java = [texte("Blablabla", 724, 240, 90)]
        voulu = {"numero": "BUG-09", "etats": "DIA-*", "ecart": "texte", "element": "*", "fragment": "Blablabla",
                 "attendu": "Longue lance simple.", "raison": "essai", "valide": True}
        unity = [texte("Longue lance\nsimple.", 724, 235, 120, 54)]
        self.assertEqual(self.lancer(unity, java, [voulu])[1], [("lignes", "« Longue lance simple. »")])

    def test_couleur_attendue(self):
        voulu = {"numero": "BUG-09", "etats": "DIA-*", "ecart": "couleur", "element": "Accepter", "attendu": "#FFFF00",
                 "raison": "essai", "valide": True}
        for couleur, code in (("#FFFF00", 0), ("#FF0000", 1)):
            self.assertEqual(self.lancer(self.unity(e7={"couleur": couleur}), voulus=[voulu])[0], code)

    def test_deplacement_attendu(self):
        """Un déplacement validé n'excuse que le sien, et doit dire lequel."""
        voulu = {"numero": "BUG-09", "etats": "DIA-*", "ecart": "deplace", "element": "Accepter", "attendu": [0, 40],
                 "raison": "essai", "valide": True}
        for y, code in ((600, 0), (607, 0), (609, 1), (640, 1), (560, 1)):
            with self.subTest(y=y):
                self.assertEqual(self.lancer(self.unity(e7={"y": y}), voulus=[voulu])[0], code)
        del voulu["attendu"]
        self.assertEqual(self.lancer(self.unity(), voulus=[voulu])[0], 2)
        self.assertEqual(self.lancer(self.unity(), voulus=[{**voulu, "valide": False}])[0], 0)

    def test_ligne_de_base(self):
        """Boîte de toute la ligne, même ligne de base : aucun écart ; la ligne de base prime sur la boîte."""
        ligne = {"y": 554, "hauteur": 27}
        for base, code in ((576, 0), (583, 0), (585, 1), (567, 1)):
            with self.subTest(base=base):
                self.assertEqual(self.lancer(self.unity(e7={**ligne, "base": base}))[0], code)

    def test_zone_d_un_element_ajoute(self):
        """Le curseur admis dans son champ ne l'est pas ailleurs."""
        voulu = {"numero": "BUG-09", "etats": "DIA-*", "ecart": "en_trop", "element": "trait", "zone": [600, 640, 200, 40],
                 "raison": "essai", "valide": True}
        for x, y, code in ((700, 645, 0), (700, 620, 1), (810, 645, 1)):
            with self.subTest(x=x, y=y):
                self.assertEqual(self.lancer([*self.unity(), boite("trait", x, y, 2, 30)], voulus=[voulu])[0], code)
        self.assertEqual(self.lancer(self.unity(), voulus=[voulu])[0], 0)  # Il clignote : son absence est admise.
        self.assertEqual(self.lancer(self.unity(), voulus=[{**voulu, "ecart": "absent"}])[0], 2)

    def test_sprites_du_monde(self):
        """L'invite F absente n'est ni un défaut ni une réussite muette ; en trop, c'est un défaut."""
        invite = boite("image", 658, 147, 36, 36, "Images/F_Key.png")
        code, ecarts, sortie = self.lancer(self.unity(), [*JAVA, invite])
        self.assertEqual((code, ecarts), (0, []))
        self.assertIn("non contrôlé : image f-key", sortie)
        self.assertEqual(self.lancer([*self.unity(), invite])[:2], (1, [("en_trop", "image f-key")]))
        voulu = {"numero": "à attribuer", "etats": "DIA-*", "ecart": "absent", "element": "f-key", "raison": "essai", "valide": False}
        self.assertEqual(self.lancer(self.unity(), [*JAVA, invite], [voulu])[:2], (1, [("absent", "image f-key")]))

    def test_captures_absentes_ou_invalides(self):
        self.assertEqual(self.lancer(None)[0], 1)
        self.assertEqual(self.lancer([{"type": "image", "x": 0}])[0], 2)
        self.ecrire("unity", self.unity())
        Image.new("RGB", (1920, 1080)).save(self.dossier / "unity/DIA-02.png")
        ecrire_lancement(self.dossier / "unity")
        self.assertEqual(ci.main([str(self.dossier / "unity"), "--java", str(self.dossier / "java"),
                                  "--sortie", str(self.dossier / "sortie")]), 2)

    def test_captures_sans_dessin(self):
        """Une liste d'éléments juste ne suffit pas : chacun doit se voir sur l'image."""
        self.lancer(self.unity())
        capture = self.dossier / "unity/DIA-02.png"
        for elements, code, attendu in ((JAVA, 0, []), (JAVA[:-1], 1, [("invisible", "« Accepter »")]), ([], 1, None)):
            with self.subTest(dessines=len(elements)):
                dessiner(elements).save(capture)
                self.assertEqual(self.juger()[:2], (code, attendu))

    def test_fond_et_bordure_d_un_cadre(self):
        """BUG-23 : un cadre redevenu translucide, d'une autre couleur ou sans contour ne passe pas pour conforme."""
        for changement, genres in (({"couleur": "#000000C7"}, ["couleur"]), ({"couleur": "#00000000"}, ["couleur"]), ({"couleur": "#202020"}, ["couleur"]),
                                   ({"couleur": None}, ["couleur"]), ({"bordure": None}, ["bordure"]), ({"bordure": "- - - #FFC41B"}, ["bordure"]),
                                   ({"couleur": "#000000C7", "bordure": "#FFC41B"}, ["couleur", "bordure"])):
            with self.subTest(changement):
                image = dessiner(self.unity(e2={"couleur": changement.get("couleur") or "#000000", "bordure": "#FFFFFF"}))
                code, ecarts, _ = self.lancer(self.unity(e2=changement), image=image)
                self.assertEqual((code, ecarts), (1, [(g, "cadre cadre") for g in genres]))
        self.assertEqual(self.lancer(self.unity(e3={"couleur": "#FFFFFF59"}))[:2], (1, [("couleur", "trait trait")]))

    def test_bordure_en_quatre_traits(self):
        cadre = boite("cadre", 100, 100, 400, 200, couleur="#000000")
        java = [cadre, *(boite("trait", *b, couleur="#FFFFFF") for b in ((100, 100, 400, 3), (100, 297, 400, 3), (100, 100, 3, 200), (497, 100, 3, 200)))]
        for bordure, epaisseur, attendu in (("#FFFFFF", 3, []), ("#FFFFFF", 1, [("bordure", "cadre cadre")]), (None, None, [("bordure", "cadre cadre")])):
            with self.subTest(bordure=bordure, epaisseur=epaisseur):
                self.assertEqual(self.lancer([{**cadre, "bordure": bordure, "epaisseur": epaisseur}], java)[1], attendu)

    def test_fond_affiche(self):
        """La liste dit « opaque », l'image montre le monde au travers."""
        image = dessiner(self.unity(e2={"couleur": "#000000E6"}))
        code, ecarts, _ = self.lancer(self.unity(), image=image)
        self.assertEqual(code, 1)
        self.assertEqual({g for g, _ in ecarts}, {"fond"})
        self.assertIn(("fond", "cadre cadre"), ecarts)

    def test_ligne_surlignee(self):
        """CHOIX-07 : la ligne choisie sur fond jaune se voit dans la liste et sur l'image, et l'une suffit."""
        ligne = boite("cadre", 310, 455, 660, 30, couleur="#FFC41B29", id="ligne-1")
        reponse = "« Ah, un aventurier ! Vous tombez »"
        self.assertEqual(self.lancer([*JAVA, ligne])[1], [("en_trop", "cadre ligne-1"), ("fond", reponse)])
        self.assertEqual(self.lancer(self.unity(), image=dessiner([*JAVA, ligne]))[1], [("fond", reponse)])
        self.assertEqual(self.lancer([*JAVA, ligne], image=dessiner(JAVA))[1], [("en_trop", "cadre ligne-1")])

    def test_ecran_plein(self):
        """Un menu cache le monde ; ailleurs, le monde se voit."""
        menu = [texte("NOUVELLE PARTIE", 351, 361)]
        self.assertEqual(self.lancer(menu, menu, nom="MEN-01", fond="#000000")[:2], (0, []))
        self.assertEqual(self.lancer(menu, menu, nom="MEN-01", fond="#202020")[1], [("fond", "cadre de tout l'écran")])
        self.assertEqual(self.lancer(menu, menu, nom="MEN-01")[1], [("fond", "cadre de tout l'écran")])
        self.assertEqual(self.lancer(menu, menu, nom="MEN-01", fond="#000000", image=dessiner(menu))[1], [("fond", "« NOUVELLE PARTIE »")])
        code, ecarts, sortie = self.lancer(self.unity(), fond="#000000")
        self.assertEqual((code, ecarts), (1, None))
        self.assertIn("monde #FF00FF invisible", sortie)

    def test_voile_d_une_image(self):
        """Le voile du cadre des PV, mélangé en linéaire par Unity, est trop clair ; converti à l'import (UiBlend), il passe."""
        def lineaire(couleur, alpha):
            vers = lambda v: (v / 255 / 12.92 if v <= 10 else ((v / 255 + 0.055) / 1.055) ** 2.4)
            depuis = lambda v: round(255 * (12.92 * v if v <= 0.0031308 else 1.055 * v ** (1 / 2.4) - 0.055))
            return tuple(depuis((vers(c) * alpha + vers(m) * (255 - alpha)) / 255) for c, m in zip(couleur, ci.canaux(MONDE)))
        juste = tuple(round((c * 199 + m * 56) / 255) for c, m in zip((25, 21, 36), ci.canaux(MONDE)))
        for couleur, attendu in ((juste, []), (lineaire((26, 22, 39), 237), []), (lineaire((25, 21, 36), 199), [("voile", "image player-status")])):
            with self.subTest(couleur):
                image = dessiner(JAVA)
                image.putdata([couleur if p == juste else p for p in image.getdata()])
                self.assertEqual(self.lancer(self.unity(), image=image)[1], attendu)

    def test_lettres_non_mesurables(self):
        """Sur un décor, ou collé à un autre texte, un texte garde sa boîte ; sur un fond uni, ses lettres sont mesurées."""
        image = dessiner(JAVA)
        for x in range(0, 200, 2):
            for y in range(600, 640, 2):
                image.putpixel((x, y), (x, y % 256, 90))
        textes = [{**JAVA[-1]}, texte("Sur le décor", 40, 610, 100), texte("Collé", 698, 560, 60)]
        ci.mesurer_lettres(textes[:2], image)
        self.assertEqual([t.get("lettres") for t in textes[:2]], [(600.0, 701.0), None])
        voisin = {**JAVA[-1]}
        ci.mesurer_lettres([voisin, textes[2]], image)
        self.assertNotIn("lettres", voisin)

    def test_capture_d_un_autre_lancement(self):
        """L'écran a planté avant sa photo : celle du lancement d'avant est encore là, juste, mais ne compte pas."""
        self.assertEqual(self.lancer(self.unity())[0], 0)
        capture, manifeste = self.dossier / "unity/DIA-02.png", self.dossier / "unity" / ci.MANIFESTE
        lancement = json.loads(manifeste.read_text(encoding="utf-8"))
        for etats in ({}, {"DIA-02": {**lancement["etats"]["DIA-02"], ".json": "0"}}):
            with self.subTest(len(etats)):
                manifeste.write_text(json.dumps({**lancement, "etats": etats}), encoding="utf-8")
                code, ecarts, sortie = self.juger(lancement=False)
                self.assertEqual((code, ecarts), (1, None))
                self.assertIn("DIA-02.json (d'un autre lancement)", sortie)
        manifeste.write_text(json.dumps(lancement), encoding="utf-8")
        self.assertEqual(self.juger(lancement=False)[0], 0)
        dessiner(JAVA[:-1]).save(capture)
        self.assertIn("DIA-02.png (d'un autre lancement)", self.juger(lancement=False)[2])

    def test_manifeste_exige(self):
        self.lancer(self.unity())
        manifeste = self.dossier / "unity" / ci.MANIFESTE
        for contenu in ("{}", '{"debut": "", "monde": "#000000", "etats": {}}', "illisible"):
            with self.subTest(contenu):
                manifeste.write_text(contenu, encoding="utf-8")
                self.assertEqual(self.juger(lancement=False)[0], 2)
        manifeste.unlink()
        code, _, sortie = self.juger(lancement=False)
        self.assertEqual(code, 2)
        self.assertIn("rien ne dit de quel lancement", sortie)


class Etats(unittest.TestCase):
    def test_liste_des_ecarts_voulus(self):
        ci.charger_voulus()

    def test_corrections_presentes_dans_le_java(self):
        """Chaque correction validée vise un texte que le Java affiche vraiment dans les états désignés."""
        noms = [e["nom"] for e in ecrans_java.charger_etats()]
        for v in ci.charger_voulus():
            etats = [n for n in noms if fnmatchcase(n, v["etats"])]
            self.assertTrue(etats, v)
            if "fragment" in v:
                textes = [ci.normaliser(" ".join(e.get("texte", "") for e in ci.charger(ecrans_java.REFERENCE / f"{n}.json"))) for n in etats]
                self.assertTrue(any(v["fragment"] in t for t in textes), v)

    def test_corrections_des_quetes_seulement(self):
        """Un prix corrigé, comme « 10 » qui devient « 5 », ne change que les descriptions des quêtes."""
        with tempfile.TemporaryDirectory() as dossier:
            voulus = Path(dossier) / "voulus.json"
            voulus.write_text(json.dumps({"ecarts": [
                {"etats": etats, "fragment": fragment, "attendu": attendu, "valide": valide}
                for etats, fragment, attendu, valide in (("SHP-03-vente", "10", "5", True), ("TAB-*", "lui 5", "-lui 5", True),
                                                         ("JRN-02", "peau", "peaux", False))]}), encoding="utf-8")
            self.assertEqual(ecrans_java.fragments_voulus(["TAB-04", "JRN-02"], voulus), [("lui 5", "-lui 5")])
            ecrans_java.preparer(Path(dossier) / "jetable", [e["nom"] for e in ecrans_java.charger_etats()])
            avant, apres = ((Path(dossier) / "jetable" / passe / "quests.json").read_text(encoding="utf-8").splitlines()
                            for passe in ("origine", "corrige"))
            changees = [a.split(":")[0].strip() for a, b in zip(avant, apres, strict=True) if a != b]
            self.assertEqual(set(changees), {"description"})

    def test_descriptions_d_objets_dans_le_vrai_java(self):
        """Avec les descriptions du portage, le Java n'ajoute aucune ligne, ne pousse aucun élément et reste dans le cadre."""
        voulus = [v for v in ci.charger_voulus() if v["numero"] == "CHOIX-26"]
        etats = [e["nom"] for e in ecrans_java.charger_etats() if e.get("liste")]
        self.assertEqual(sorted(v["etats"] for v in voulus), sorted(etats))
        for v in voulus:
            with self.subTest(v["etats"]):
                avant, apres = (ci.charger(ecrans_java.REFERENCE / d / f"{v['etats']}.json") for d in ("", "corrige"))
                self.assertEqual([e["texte"] for e in apres if e.get("texte") == v["attendu"]], [v["attendu"]])
                rang = next(i for i, e in enumerate(avant) if e.get("texte") == "Blablabla")
                self.assertEqual([apres[rang][c] for c in "xy"], [avant[rang][c] for c in "xy"])
                self.assertEqual(apres[:rang] + apres[rang + 1:], avant[:rang] + avant[rang + 1:])
                bord = max(e["x"] + e["largeur"] for e in avant if e["type"] == "cadre") - 3
                self.assertLess(apres[rang]["x"] + apres[rang]["largeur"], bord)

    def test_etats_coherents(self):
        etats = ecrans_java.charger_etats()
        noms = [e["nom"] for e in etats]
        self.assertEqual(len(noms), len(set(noms)))
        points = ci.INVENTAIRE.read_text(encoding="utf-8")
        for e in etats:
            self.assertRegex(e["nom"], r"^[A-Z]{3}-\d\d(-[a-z0-9-]+)?$")
            self.assertIn(f"**{e['nom'][:6]}**", points)

    def test_reference_conforme_aux_donnees(self):
        """Ce que le Java affiche est bien ce qu'etats.json annonce à Unity."""
        etats = ecrans_java.charger_etats()
        empreintes = json.loads(ecrans_java.EMPREINTES.read_text(encoding="utf-8"))
        self.assertEqual(sorted(empreintes), sorted([e["nom"] for e in etats] + [f"corrige/{e['nom']}" for e in etats
                                                            if ecrans_java.montre_une_description(e)]))
        for etat in etats:
            with self.subTest(etat["nom"]):
                elements = ci.charger(ecrans_java.REFERENCE / f"{etat['nom']}.json")
                self.textes = [e for e in elements if e["type"] == "texte"]
                self.tout = ci.normaliser(" ".join(e["texte"] for e in self.textes))
                images = {ci.nom_de_texture(e.get("source")): e for e in elements if e["type"] == "image"}
                for attendu in filter(None, (etat.get("zone"), etat.get("zoneExpiree"), etat.get("message"), etat.get("saisie"))):
                    self.assertIn(attendu, self.tout)
                if etat["ecran"] != "jeu":
                    options = ("Reprendre", "Sauvegarder", "Quitter") if etat["ecran"] == "pause" else \
                        ("Nouvelle Partie", "Charger la dernière partie", "Quitter le jeu")
                    self.assertEqual([e["texte"] for e in self.textes if e["couleur"] == "#FFFF00"], [options[etat["selection"]]])
                elif "image" in etat:
                    self.assertEqual(list(images), [f"ppt-{etat['image'] + 1}"])
                else:
                    self.assertIn(("weapon-sw01", "weapon-hb01", "weapon-bo02")[etat.get("set", 1) - 1], images)
                    self.assertAlmostEqual(images["player-health-bar"]["largeur"], 180 * etat.get("pv", 100) / 100, delta=0.1)
                    self.assertEqual("banner-hud" in images, "zone" in etat or "zoneExpiree" in etat)
                if "replique" in etat:
                    self.assertIn(ci.normaliser(f"{etat['pnj']} : {REPLIQUES[etat['pnj']][etat['replique']]}"), self.tout)
                if "categorie" in etat:
                    self.verifier_objets(etat)
                if etat.get("tableau") or etat.get("journal"):
                    self.verifier_quetes(etat)

    def colonne(self, x):
        return [e["texte"] for e in self.textes if abs(e["x"] - x) < 1]

    def verifier_objets(self, etat):
        if etat.get("onglet") == "achat":
            objets = lire_libgdx("BDD/shop.json", "entity.Item")
        elif "inventaire" in etat:
            objets = json.loads(ecrans_java.ETATS.read_text(encoding="utf-8"))["inventaires"][etat["inventaire"]]
        else:
            objets = lire_libgdx("BDD/inventory.json", "entity.Item")
        objets = [o for o in objets if o["type"] == etat["categorie"]]
        self.assertEqual([c for c in self.colonne(143.89) if c.startswith("->")], [f"-> {etat['categorie']}"])
        if "onglet" in etat:
            self.assertIn({"achat": "->Achat<-", "vente": "->Vente<-"}[etat["onglet"]], self.tout)
        lignes = []
        for i, o in enumerate(objets):
            choisi = etat.get("liste") and i == etat["selection"]
            equipe = o.get("states") in (True, "true") or choisi and etat.get("equiper")
            lignes.append(f"{'-> ' if choisi else ''}{o['name']} (x{o['quantity']}){' <-' if equipe else ''}")
        visibles = 10 if "onglet" in etat else 11
        premier = max(0, etat["selection"] - visibles + 1) if etat.get("liste") else 0
        self.assertEqual(self.colonne(376.21), lignes[premier:premier + visibles])
        if etat.get("liste"):
            o = objets[etat["selection"]]
            self.assertIn(f"Nom : {o['name']} Description : {o['description']} Valeur : {o['valeur']}", self.tout)

    def verifier_quetes(self, etat):
        acceptees = [q for q in lire_libgdx("quests.json", "quest.QuestItem") if etat.get("quetes", {}).get(q["id"]) == 1]
        if etat.get("journal"):
            quetes, x = acceptees, 136.39
        else:
            quetes = [q for q in lire_libgdx("quests.json", "quest.QuestItem") if q not in acceptees and q.get("unique") != "true"]
            x = 128.9
        self.assertEqual(self.colonne(x), [("-> " if i == etat["selection"] else "") + q["title"] for i, q in enumerate(quetes)])
        if etat.get("detail"):
            self.assertIn(ci.normaliser(f"Description : {quetes[etat['selection']]['description']}"), self.tout)


if __name__ == "__main__":
    unittest.main()

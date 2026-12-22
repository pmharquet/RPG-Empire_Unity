"""Juge les captures de CaptureSession.cs selon les critères de Data/captures.json.

  python valider.py                       toutes les vues, captures dans sortie/captures
  python valider.py --vues pont,zone-*    * remplace n'importe quel texte

Écrit dans sortie/ : rapport.md, rapport.json et diff/<vue>.png (erreurs en rouge, pixels animés ignorés en bleu).
La fidélité est jugée par ../reference/comparer.py, avec ses propres seuils : les deux outils rendent le même verdict.
Les écrans du jeu n'ont pas d'image attendue : complets, ils restent à juger à l'œil, sans changer le code de sortie.
Codes de sortie : 0 tout est réussi, 1 au moins un échec ou une mesure impossible, 2 entrée invalide.
Critères et contrôles à l'œil : docs/validation-visuelle.md.
"""
import argparse
import json
import sys
from dataclasses import replace
from fnmatch import fnmatch
from pathlib import Path

import numpy as np
from PIL import Image

import mesures as m

ICI = Path(__file__).resolve().parent
UNITY = ICI.parents[1]
CATALOGUE = UNITY / "Assets/RpgEmpire/Data/captures.json"
LAMPES = CATALOGUE.with_name("lights.json")
RELIEF = CATALOGUE.with_name("relief") / "relief.json"
OK, ECHEC, IMPOSSIBLE, A_L_OEIL = "OK", "ECHEC", "NON MESURÉ", "À JUGER À L'ŒIL"
ECRAN = (1920, 1080)
IMAGE = 16 / 9  # proportions de l'image du jeu, gardées sur tout écran entre deux bandes noires égales
MARGE_TEMPS = 30  # ms entre la lecture du temps et le début du rendu
CARREAU = "carte-"  # début du nom des vues qui, ensemble, couvrent la carte


def couleur(srgb):
    return "(" + ", ".join(f"{c:.1f}" for c in srgb) + ")"


class Rapport:
    def __init__(self):
        self.lignes = []

    def noter(self, vue, critere, etat, mesure, attendu):
        self.lignes.append({"vue": vue, "critere": critere, "etat": etat, "mesure": mesure, "attendu": attendu})

    def juger(self, vue, critere, reussi, mesure, attendu):
        self.noter(vue, critere, OK if reussi else ECHEC, mesure, attendu)

    @property
    def reussi(self):
        return bool(self.lignes) and all(l["etat"] in (OK, A_L_OEIL) for l in self.lignes)

    @property
    def bilan(self):
        a_voir = sum(l["etat"] == A_L_OEIL for l in self.lignes)
        return (f"{sum(l['etat'] == OK for l in self.lignes)}/{len(self.lignes) - a_voir} contrôles réussis"
                + (f", {a_voir} écran(s) à juger à l'œil" if a_voir else ""))

    def markdown(self):
        entete = [f"# Validation visuelle : {self.bilan}", "",
                  "| État | Vue | Critère | Mesuré | Attendu |", "|---|---|---|---|---|"]
        # Les échecs d'abord, puis ce qui attend un regard : c'est ce qu'on vient lire.
        tri = sorted(self.lignes, key=lambda l: (l["etat"] == OK, l["etat"] == A_L_OEIL))
        return "\n".join(entete + [f"| {l['etat']} | {l['vue']} | {l['critere']} | {l['mesure']} | {l['attendu']} |"
                                   for l in tri]) + "\n"


class Validation:
    def __init__(self, catalogue, reference, lampes, captures, diff, exceptions):
        self.criteres, self.ciels = catalogue["criteria"], catalogue["skies"]
        self.captures, self.diff = captures, diff
        self.lampes = json.loads(lampes.read_text(encoding="utf-8"))
        self.module, self.comparer = m.charger_reference(reference)
        self.carte = m.carte_attendue(self.module)
        calques = list(self.carte.calques)
        self.premier_dessus = calques.index("deco-3")
        self.toits = [i for i, nom in enumerate(calques) if nom.startswith("toit")]
        self.murs = [i for i, nom in enumerate(calques) if nom.startswith("mur")]
        self.rapport = Rapport()
        self.carreaux = []
        self.maximums, self.coupes = lire_exceptions(exceptions, self.comparer.TOLERANCE)
        self.hauteurs = m.hauteurs_visibles(json.loads(RELIEF.read_text(encoding="utf-8")))

    def _lire(self, vue, suffixe, critere):
        chemin = self.captures / f"{vue['id']}_{suffixe.replace(':', 'h')}.png"
        if chemin.exists():
            return m.lire(chemin, vue)
        self.rapport.noter(vue["id"], critere, IMPOSSIBLE, "capture absente", chemin.name)
        return None

    def valider(self, vue):
        attendue = self.carte.composer(m.rectangle(vue), portage=vue.get("characters", False))
        attendue = replace(attendue, animee=attendue.animee | attendue.indecis)
        neutre = self._lire(vue, "neutral", "fidélité")
        if neutre is None:
            return
        self.diff.mkdir(parents=True, exist_ok=True)
        acceptes = self._accepter(vue, neutre, "")
        attendue = replace(attendue, image=np.where(acceptes[..., None], neutre, attendue.image))
        self._fidelite(vue, neutre, attendue, acceptes)
        self._pixels(vue, "", neutre, attendue.image, self._transparence(vue, attendue), ~attendue.animee,
                     self.criteres["maxBlendError"])
        if vue.get("characters"):
            self._barres(vue, neutre, attendue)
        if vue.get("shake"):
            self._tremblement(vue, "neutral", neutre, attendue.animee)
        if vue.get("animated"):
            self._animations(vue, neutre, acceptes)
        if vue.get("witnesses"):
            self._temoins(vue, attendue)
        # Un témoin à l'ombre n'a plus sa couleur : son rectangle entier est écarté des mesures de lumière.
        ignores = attendue.animee.copy()
        if vue.get("characters"):
            ignores |= m.barres_de_vie(self.carte, vue)
        for temoin in vue.get("witnesses", []):
            x0, y0, x1, y1 = m.cadre(vue, temoin)
            ignores[y0:y1, x0:x1] = True
        for eclairage in vue["lightings"]:
            if eclairage == "neutral":
                continue
            image = self._lire(vue, eclairage, f"lumière ({eclairage})")
            if image is None:
                continue
            points = [p for p in vue.get("points", []) if p["lighting"] == eclairage]
            for point in points:
                self._point(vue, image, point, attendue.animee)
            if eclairage == "night" and vue.get("lamp"):
                self._nuit(vue, m.carte_lumiere(image, neutre, ignores))
            elif not points:
                if eclairage == "day":
                    self._soleil(vue, attendue)
                self._ciel(vue, eclairage, image, neutre, attendue, ignores)
            if vue.get("shake"):
                self._tremblement(vue, eclairage, image, attendue.animee)

    def _accepter(self, vue, image, suffixe):
        """Pixels dont l'écart est accepté par exceptions.json : semi-transparents, dans une case nommée, et pas plus faux que
        son maximum. Une lampe est animée : ses pixels opaques, exacts, disent quel aspect est affiché."""
        acceptes, depasses, pire, vues = np.zeros(image.shape[:2], bool), [], 0, 0
        gauche, bas, _, hauteur = m.rectangle(vue)
        for (x, ligne), maximum in self.maximums.items():
            x0, y0 = round((x - gauche) * m.T), round((bas + hauteur - ligne - 1) * m.T)
            zone = np.s_[max(0, y0):max(0, y0 + m.T), max(0, x0):max(0, x0 + m.T)]
            vu = image[zone].astype(np.int16)
            if vue.get("characters") or not vu.size:
                continue
            coupe = np.s_[max(0, -y0):max(0, -y0) + vu.shape[0], max(0, -x0):max(0, -x0) + vu.shape[1]]
            etats = m.etats_des_cases(self.module, tuple(self.maximums))[x, ligne]
            ecart, semi = min(((np.abs(vu - etat[coupe]).max(axis=2), semi[coupe]) for etat, semi in etats),
                              key=lambda e: ((e[0][~e[1]] > self.comparer.TOLERANCE).sum(), e[0].sum()))
            acceptes[zone] = semi & (ecart > self.comparer.TOLERANCE) & (ecart <= maximum)
            mesure = int(ecart[semi].max(initial=0))
            vues, pire = vues + 1, max(pire, mesure)
            if mesure > maximum:
                depasses.append(f"({x}, {ligne}) : {mesure} au lieu de {maximum}")
        if vues:
            self.rapport.juger(vue["id"], f"écarts acceptés{suffixe}", not depasses, ", ".join(depasses) or
                               f"{vues} cases, {pire} niveaux au plus", "aucune case au-dessus de son maximum")
        return acceptes

    def _transparence(self, vue, attendue):
        semi = m.transparence(self.carte, m.rectangle(vue))
        if vue.get("characters"):
            # Un personnage opaque cache ce qu'il a dessous ; son ombre ronde, elle, se mélange au sol.
            devant = (attendue.proprio == len(self.carte.calques)) & (attendue.voile == self.module.AUCUN)
            ombre = (attendue.image != self.carte.composer(m.rectangle(vue)).image).any(axis=2)
            semi = (semi | ombre) & ~devant
        return semi

    def _pixels(self, vue, animes, image, attendue, semi, juges, maximum):
        """Un pixel opaque est exact ; un pixel semi-transparent est approché par l'import, mais pas sur toute une case : une
        tuile d'eau absente ne change que de 16 niveaux celle qu'elle cachait."""
        tolerance, c = self.comparer.TOLERANCE, self.criteres
        ecart = np.abs(image.astype(np.int16) - attendue).max(axis=2)
        faux = m.par_case(vue, juges & ~semi & (ecart > tolerance))
        self.rapport.juger(vue["id"], f"pixels opaques{animes}", not faux, f"{sum(n for n, *_ in faux)} px" + (
            f", dont {faux[0][0]} en {faux[0][1:]}" if faux else ""), f"aucun à plus de {tolerance} niveaux")
        semi, visible, part = semi & juges, c["visibleBlendError"], c["maxVisibleBlendErrorArea"]
        pire = int(ecart[semi].max(initial=0))
        etendue, *case = next(iter(m.par_case(vue, semi & (ecart > visible))), (0,))
        self.rapport.juger(vue["id"], f"pixels semi-transparents{animes}", pire <= maximum and etendue <= part * m.T ** 2,
                           f"{pire} niveaux au plus" + (f", {etendue / m.T ** 2:.1%} de {tuple(case)} à plus de {visible}" if case else ""),
                           f"≤ {maximum} niveaux, ≤ {part:.0%} d'une case à plus de {visible}")

    def _barres(self, vue, neutre, attendue):
        """Barres de vie : sous les calques du haut, devant le reste."""
        tolerance, caches, devant, visibles, fausses = self.comparer.TOLERANCE, 0, [], 0, []
        egal = lambda image: np.abs(neutre.astype(np.int16) - image).max(axis=2) <= tolerance
        juste = egal(attendue.image)
        for nom, x, y, cache, visible, couleurs in m.barres_attendues(self.carte, vue, attendue, tolerance):
            caches, visibles = caches + int(cache.sum()), visibles + int(visible.sum())
            for masque, defauts in ((cache & egal(couleurs) & ~juste, devant), (visible & ~juste, fausses)):
                if masque.any():
                    defauts.append(f"{nom} ({x}, {y}) : {int(masque.sum())} px")
        self.rapport.juger(vue["id"], "barres de vie sous les calques du haut", not devant,
                           ", ".join(devant) or f"{caches} px cachés", "aucun pixel devant")
        self.rapport.juger(vue["id"], "barres de vie visibles", not fausses,
                           ", ".join(fausses) or f"{visibles} px justes", "aucun pixel faux")

    def _fidelite(self, vue, neutre, attendue, acceptes):
        juger, seuils = self.rapport.juger, self.comparer
        trous = int(m.est_couleur(neutre, m.TROU).sum())
        juger(vue["id"], "aucun trou", trous == 0, f"{trous} px", "0 px")

        rapport, image = seuils.comparer(self.carte, m.rectangle(vue), self.captures / f"{vue['id']}_neutral.png",
                                         comp=attendue)
        if vue["id"].startswith(CARREAU):
            self.carreaux.append((vue["id"], rapport, self._tuiles_animees(vue, neutre, acceptes), int(acceptes.sum())))
        Image.fromarray(image).save(self.diff / f"{vue['id']}.png")
        juger(vue["id"], "calage", rapport["decalage"] == [0, 0], f"{tuple(rapport['decalage'])} px", "(0, 0) px")
        gain = max(abs(g - 1) for g in rapport["gain"])
        juger(vue["id"], "couleurs neutres", gain <= seuils.GAIN_MAX, f"gain {rapport['gain']}",
              f"1 ± {seuils.GAIN_MAX}")
        taux = rapport["total"]["taux"]
        juger(vue["id"], "fidélité au pixel", taux <= seuils.SEUIL, f"{rapport['total']['ecarts']} px, {taux:.3%}",
              f"≤ {seuils.SEUIL:.1%}")

    def carte_entiere(self, sortie, prevus):
        """Réunit les carreaux dans carte.md : pixels hors tolérance, animés compris, vue par vue puis case par case."""
        vues = [(nom, r["total"]["ecarts"], animes, r["total"]["compares"] + juges, self._reunir(r["tuiles"], cases), admis)
                for nom, r, (animes, juges, cases), admis in self.carreaux]
        cases = sorted((c for *_, liste, _ in vues for c in liste), key=lambda c: -c["taux"])
        fixes, animes, compares = (sum(v[i] for v in vues) for i in (1, 2, 3))
        faux = fixes + animes
        mesure = f"{faux} px sur {compares} ({faux / max(1, compares):.3%}), {len(cases)} cases"
        complet = len(vues) == prevus
        self.rapport.juger("carte", "carte entière", complet and faux <= self.comparer.SEUIL * compares,
                           mesure if complet else f"{len(vues)} carreaux sur {prevus} : {mesure}",
                           f"{prevus} carreaux, ≤ {self.comparer.SEUIL:.1%}")
        lignes = [f"# Carte entière : {mesure}", "", f"Tolérance : {self.comparer.TOLERANCE} niveaux sur 255. Une tuile compte "
                  f"{m.T ** 2} pixels.", "", "| Vue | Pixels fixes | Pixels animés | Cases | Pixels acceptés |", "|---|---|---|---|---|"]
        lignes += [f"| {nom} | {fixe} | {anime} | {len(liste)} | {admis} |"
                   for nom, fixe, anime, _, liste, admis in sorted(vues, key=lambda v: -v[1] - v[2])]
        lignes += ["", "| Case (x, ligne) | Pixels | Part | Tuiles, du fond vers l'avant |", "|---|---|---|---|"]
        for c in cases:
            pile = ", ".join(f"{calque} {jeu} {n}" for calque, jeu, n, *_ in c["pile"] or ()) or "tuile animée"
            lignes.append(f"| ({c['col']}, {c['ligne']}) | {round(c['taux'] * m.T ** 2)} | {c['taux']:.1%} | {pile} |")
        sortie.mkdir(parents=True, exist_ok=True)
        (sortie / "carte.md").write_text("\n".join(lignes) + "\n", encoding="utf-8")

    @staticmethod
    def _reunir(fixes, animees):
        """Une seule ligne par case, même si ses pixels fixes et ses pixels animés sont faux."""
        cases = {(c["col"], c["ligne"]): dict(c) for c in fixes}
        for c in animees:
            case = cases.setdefault((c["col"], c["ligne"]), {**c, "taux": 0})
            case["taux"] += c["taux"]
        return list(cases.values())

    def _soleil(self, vue, attendue):
        """L'image de jour ne contient que l'art, éclairé ou à l'ombre. La capture neutre du même cadre écarte une ombre
        peinte oubliée, qui a presque la couleur d'une ombre du soleil. Torches, feux et lave brûlent aussi à midi et
        éclairent les ombres : _ciel juge seul ce qui est à leur portée."""
        portee = m.portee_des_lampes(vue, self.lampes, nuit=False)
        if portee.all():
            return
        attendue = replace(attendue, animee=attendue.animee | portee)
        temoins = []
        for t in vue.get("witnesses", []):
            largeur, hauteur = t.get("width", 1), t.get("height", 1.5)
            temoins.append((t["x"] - largeur / 2, t["row"], largeur, hauteur))
        rapport, image = self.comparer.comparer(
            self.carte, m.rectangle(vue), self.captures / f"{vue['id']}_day.png", exclure=temoins, avec_ombres=True,
            facteur=self.criteres["shadowRatio"], neutre=self.captures / f"{vue['id']}_neutral.png", comp=attendue)
        Image.fromarray(image).save(self.diff / f"{vue['id']}_day.png")
        taux, maximum = rapport["total"]["taux"], self.comparer.SEUIL
        self.rapport.juger(vue["id"], "jour : art éclairé ou à l'ombre", taux <= maximum, f"{taux:.3%}",
                           f"≤ {maximum:.1%}")

    def _tremblement(self, vue, eclairage, fixe, ignores):
        nom = f"sans tremblement ({eclairage})"
        deplacee = self._lire(vue, f"{eclairage}_shake", nom)
        if deplacee is not None:
            taux = m.tremblement(fixe, deplacee, ignores, self.comparer.TOLERANCE)
            maximum = self.criteres["maxShakeMismatch"]
            self.rapport.juger(vue["id"], nom, taux <= maximum, f"{taux:.3%}", f"≤ {maximum:.1%}")

    def _tuiles_animees(self, vue, neutre, acceptes):
        """Juge les pixels que la comparaison ignore, à l'instant qui explique le mieux l'image. Renvoie (pixels faux,
        pixels jugés, cases fausses)."""
        meilleur = None
        for temps, comp in m.instants(self.module, vue):
            juges = comp.animee & ~comp.indecis
            faux = (np.abs(neutre.astype(np.int16) - comp.image).max(axis=2) > self.comparer.TOLERANCE) & juges & ~acceptes
            if meilleur is None or faux.sum() < meilleur[1].sum():
                meilleur = temps, faux, juges, comp.image
            if not faux.any():
                break
        temps, faux, juges, attendue = meilleur
        gauche, bas, _, h = m.rectangle(vue)
        par_case = faux.reshape(faux.shape[0] // m.T, m.T, -1, m.T).sum(axis=(1, 3))
        cases = [{"col": int(gauche + x), "ligne": int(bas + h - 1 - y), "taux": par_case[y, x] / m.T ** 2, "pile": None}
                 for y, x in zip(*np.nonzero(par_case))]
        carte = next(carte for t, carte in m.cartes_animees(self.module) if t == temps)
        self._pixels(vue, ", tuiles animées", neutre, np.where(acceptes[..., None], neutre, attendue),
                     m.transparence(carte, m.rectangle(vue)), juges, self.criteres["maxAnimatedBlendError"])
        return int(faux.sum()), int(juges.sum()), cases

    def _animations(self, vue, neutre, acceptes):
        """Un seul instant doit expliquer toutes les tuiles animées d'une image, et la seconde en montre un autre."""
        plus_tard = self._lire(vue, "neutral_later", "animations")
        if plus_tard is None:
            return
        images = (neutre, acceptes), (plus_tard, self._accepter(vue, plus_tard, ", seconde image"))
        taux = {}, {}
        for temps, comp in m.instants(self.module, vue):
            juges = comp.animee & ~comp.indecis
            for (image, admis), mesures in zip(images, taux):
                faux = (np.abs(image.astype(int) - comp.image).max(axis=2) > self.comparer.TOLERANCE) & ~admis
                mesures[temps] = float(faux[juges].mean()) if juges.any() else 1.0
        maximum, possibles = self.criteres["maxAnimationMismatch"], []
        for nom, mesures in zip(("première image", "seconde image"), taux):
            meilleur = min(mesures, key=mesures.get)
            possibles.append({t for t, v in mesures.items() if v <= maximum})
            self.rapport.juger(vue["id"], f"animations, {nom}", mesures[meilleur] <= maximum,
                               f"{mesures[meilleur]:.2%} des pixels animés, à {meilleur} ms", f"≤ {maximum:.1%}")
        if not all(possibles):
            return
        self.rapport.juger(vue["id"], "animations en marche", not possibles[0] & possibles[1],
                           "même état" if possibles[0] & possibles[1] else "état différent", "état différent")
        noms = [f"{vue['id']}_{suffixe}.png" for suffixe in ("neutral", "neutral_later")]
        temps = lire_manifeste(self.captures).get("times", {})
        if not all(nom in temps for nom in noms):
            self.rapport.noter(vue["id"], "animations à l'heure", IMPOSSIBLE, "temps de jeu absent du manifeste", "présent")
            return
        etats, cycle = sorted(taux[0]), max(taux[0]) + min(t for t in taux[0] if t)
        # L'image affichée est celle du temps lu au début du rendu, à quelques millisecondes près.
        prevus = [{max(t for t in etats if t <= (temps[nom] * 1000 + marge) % cycle) for marge in (0, MARGE_TEMPS)} for nom in noms]
        self.rapport.juger(vue["id"], "animations à l'heure", all(p & q for p, q in zip(prevus, possibles)),
                           f"{(temps[noms[1]] - temps[noms[0]]) * 1000:.0f} ms écoulés, images attendues à "
                           f"{' puis '.join('/'.join(map(str, sorted(p))) for p in prevus)} ms du cycle", "images de ce temps")

    def _temoins(self, vue, melangee):
        image = self._lire(vue, "witness", "témoins")
        if image is None:
            return
        for temoin in vue["witnesses"]:
            p = m.placement(image, vue, temoin, melangee, self.premier_dessus)
            maximum, tolerance = self.criteres["maxOcclusionMismatch"], self.criteres["witnessPositionTolerancePx"]
            self.rapport.juger(vue["id"], f"témoin {temoin['id']} : ordre d'affichage", p.ecart <= maximum,
                               f"visible {p.visible:.0%}, écart {p.ecart:.1%}",
                               f"visible {p.attendu:.0%}, écart ≤ {maximum:.0%}")
            if p.attendu > 0.5:
                pire = max((abs(d) for d in p.decalage if d is not None), default=None)
                self.rapport.juger(vue["id"], f"témoin {temoin['id']} : pieds au sol",
                                   pire is not None and pire <= tolerance, f"bords {p.decalage} px", f"± {tolerance} px")

    def _ciel(self, vue, eclairage, image, neutre, attendue, ignores):
        """Toute l'image s'explique par le ciel de cette heure et par les lampes. Le niveau est mesuré loin d'elles, sur les
        sols et les murs."""
        c, juger = self.criteres, self.rapport.juger
        heure = "" if eclairage == "day" else f" ({eclairage})"
        ciel, toits = self.ciels[eclairage], np.isin(attendue.proprio, self.toits)
        portee = m.portee_des_lampes(vue, self.lampes, nuit=eclairage != "day")
        faux = m.hors_du_ciel(image, neutre, ciel, portee, toits, self.comparer.TOLERANCE) & ~ignores
        taux, maximum = faux.sum() / max(1, (~ignores).sum()), self.comparer.SEUIL
        juger(vue["id"], f"ciel et lampes{heure}", taux <= maximum, f"{taux:.3%}", f"≤ {maximum:.1%}")
        nom = f"{vue['id']}_{eclairage.replace(':', 'h')}_ciel.png"
        Image.fromarray(m.image_difference(image, faux, ignores)).save(self.diff / nom)

        # 1 partout où le ciel éclaire pleinement, quelle que soit l'heure.
        plein = np.array(ciel["lit"])
        lumiere = m.carte_lumiere(image, neutre, ignores) / plein
        if eclairage == "night":
            faible = m.lampe_la_plus_faible(vue, self.lampes, lumiere)
            if faible:
                juger(vue["id"], "lampes allumées", faible[1] >= c["minLampLight"],
                      f"{faible[0]} : {faible[1]:.2f} fois le ciel", f"≥ {c['minLampLight']}")
        coupees = m.plaques(vue, m.luminance(lumiere), attendue.proprio, self.murs, self.hauteurs)
        cases = [case for case in coupees if case not in self.coupes]
        liste = ", ".join(map(str, cases[:8])) + (f" et {len(cases) - 8} autres" if len(cases) > 8 else "")
        juger(vue["id"], f"ombres sans bord de tuile{heure}", not cases,
              liste or "aucune" + (f", {len(coupees)} acceptées" if coupees else ""), "aucune")
        # Avant d'écarter la portée des lampes : une torche allumée à midi peut couvrir le témoin sans effacer son ombre.
        for temoin in vue.get("witnesses", []):
            if eclairage == "day" and temoin.get("measureShadow"):
                self._forme(vue, temoin, lumiere)
        lumiere[portee | toits] = np.nan
        if (~np.isnan(lumiere).any(axis=2)).mean() >= c["minSkyArea"]:
            haut = np.isin(attendue.proprio, range(self.premier_dessus, len(self.carte.calques))) & ~portee
            self._niveau(vue, heure, lumiere, np.array(ciel["shade"]) / plein, haut.mean())

    def _niveau(self, vue, heure, lumiere, ombre, decor_haut):
        c, juger = self.criteres, self.rapport.juger
        o = m.ombre(lumiere, ombre)
        juger(vue["id"], f"pleine lumière{heure}", abs(o.eclaire - 1) <= c["litTolerance"],
              f"{o.eclaire:.3f}", f"1 ± {c['litTolerance']}")
        critere, rapport = f"rapport ombre/lumière{heure}", float(ombre.mean())
        if o.part >= c["minShadowCoverage"]:
            juger(vue["id"], critere, abs(o.rapport - rapport) <= c["shadowRatioTolerance"],
                  f"{o.rapport:.3f}", f"{rapport:.2f} ± {c['shadowRatioTolerance']}")
            juger(vue["id"], f"teinte de l'ombre{heure}", o.teinte <= c["shadowTintTolerance"],
                  f"{o.teinte:.3f}", f"≤ {c['shadowTintTolerance']}")
        elif decor_haut >= c["minTallDecor"]:
            self.rapport.noter(vue["id"], critere, IMPOSSIBLE, f"{o.part:.2%} de l'image à l'ombre",
                               f"≥ {c['minShadowCoverage']:.1%}, un décor haut étant visible")

    def _forme(self, vue, temoin, lumiere):
        c, juger = self.criteres, self.rapport.juger
        f = m.forme_ombre(lumiere, vue, temoin)
        if f is None:
            self.rapport.noter(vue["id"], "forme de l'ombre", IMPOSSIBLE, "bord introuvable", "ombre à droite du témoin")
            return
        tolerance = c["shadowPositionTolerancePx"]
        juger(vue["id"], "direction de l'ombre", abs(f.pente - c["shadowSlope"]) <= c["shadowSlopeTolerance"],
              f"{f.pente:.3f} px/px", f"{c['shadowSlope']} ± {c['shadowSlopeTolerance']}")
        juger(vue["id"], "ombre collée au pied", abs(f.depart) <= tolerance, f"{f.depart:+.1f} px", f"± {tolerance} px")
        attendue = temoin.get("height", 1.5) * m.T
        juger(vue["id"], "longueur de l'ombre", abs(f.longueur - attendue) <= tolerance,
              f"{f.longueur:.1f} px", f"{attendue:g} ± {tolerance} px")
        minimum, maximum = c["shadowEdgePx"]
        juger(vue["id"], "bord de l'ombre", minimum <= f.bord <= maximum, f"{f.bord:.1f} px", f"{minimum} à {maximum} px")

    def _point(self, vue, image, point, animes):
        critere = f"{point['lighting']}, {point['id']}"
        attendu = f"{couleur(point['color'])} ± {point['tolerance']:.0%} : {point['reason']}"
        if animes[m.carre(vue, point)].any():
            self.rapport.noter(vue["id"], critere, IMPOSSIBLE, "pixels animés", attendu)
            return
        mesure, ecart = m.ecart_de_lumiere(image, vue, point)
        if np.isnan(ecart).all():
            self.rapport.noter(vue["id"], critere, IMPOSSIBLE, "art trop sombre", attendu)
            return
        ecarts = ", ".join("noir" if np.isnan(e) else f"{e:+.1%}" for e in ecart)
        self.rapport.juger(vue["id"], critere, np.nanmax(np.abs(ecart)) <= point["tolerance"],
                           f"{couleur(mesure)}, écart de lumière {ecarts}", attendu)

    def _nuit(self, vue, lumiere):
        c, juger = self.criteres, self.rapport.juger
        proche, loin = m.lampe(lumiere, vue, vue["lamp"])
        contraste = proche / loin if loin > 0 else float("inf")
        juger(vue["id"], "lampadaire visible", contraste >= c["nightLampContrast"],
              f"{contraste:.1f} fois l'ambiante", f"≥ {c['nightLampContrast']}")
        bas, haut = c["nightAmbientRange"]
        juger(vue["id"], "nuit lisible", bas <= loin <= haut, f"{loin:.2f}", f"{bas} à {haut}")

    def ecran(self, ecran):
        """Écran de jeu : le Java n'en donne aucune image au pixel. Complet et entre deux bandes égales, il reste à juger
        à l'œil ; sinon il échoue."""
        taille = ecran.get("width", ECRAN[0]), ecran.get("height", ECRAN[1])
        critere, chemin = "écran de jeu", self.captures / f"{ecran['id']}.png"
        attendu = f"{taille[0]}x{taille[1]}, sans trou"
        if not chemin.exists():
            self.rapport.noter(ecran["id"], critere, IMPOSSIBLE, "capture absente", chemin.name)
            return
        with Image.open(chemin) as im:
            image = np.asarray(im.convert("RGB"))
        trous, unie = int(m.est_couleur(image, m.TROU).sum()), bool((image == image[0, 0]).all())
        mesure = f"{image.shape[1]}x{image.shape[0]}, {trous} px de trou{', image unie' if unie else ''}"
        if image.shape[1::-1] != taille or trous or unie:
            self.rapport.noter(ecran["id"], critere, ECHEC, mesure, attendu)
            return
        if abs(taille[0] / taille[1] - IMAGE) > 0.01:
            bandes, prevue = m.bandes(image), (max(0, taille[0] - taille[1] * IMAGE) / 2, max(0, taille[1] - taille[0] / IMAGE) / 2)
            prevues = [prevue[0]] * 2 + [prevue[1]] * 2
            mesure = "{} et {} px de côté, {} et {} px en haut et en bas".format(*bandes)
            if any(abs(b - p) > 1 for b, p in zip(bandes, prevues)):
                self.rapport.noter(ecran["id"], "bandes égales", ECHEC, mesure,
                                   f"{prevue[0]:g} px de côté, {prevue[1]:g} px en haut et en bas, à 1 px près")
                return
        self.rapport.noter(ecran["id"], critere, A_L_OEIL, f"complet : {mesure}", "aucune image du Java au pixel")


def choisir(elements, motifs):
    """Éléments du catalogue dont l'identifiant suit un des motifs ; tous sans motif."""
    return [e for e in elements if motifs is None or any(fnmatch(e["id"], motif) for motif in motifs)]


def lire_exceptions(chemin, tolerance):
    """({(x, ligne): écart maximal accepté d'un halo, en niveaux}, {(x, ligne) des ombres coupées acceptées})."""
    maximums, exceptions = {}, json.loads(chemin.read_text(encoding="utf-8"))
    for nom, groupe in exceptions["halos"].items():
        for x, ligne, maximum in groupe["cases"]:
            if (x, ligne) in maximums or maximum <= tolerance:
                raise ValueError(f"{chemin.name}, {nom} : case ({x}, {ligne}) en double ou sous la tolérance")
            maximums[x, ligne] = maximum
    return maximums, {tuple(case) for groupe in exceptions["ombres coupées"].values() for case in groupe["cases"]}


def lire_manifeste(captures):
    """Bilan écrit par Unity, vide s'il manque."""
    manifeste = captures / "manifest.json"
    return json.loads(manifeste.read_text(encoding="utf-8")) if manifeste.exists() else {}


def erreurs_de_capture(captures, vues):
    """Erreurs notées par Unity pour les vues et les écrans demandés."""
    erreurs = lire_manifeste(captures).get("errors", {})
    return {i: e for i, e in erreurs.items() if any(v["id"] == i for v in vues)}


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--vues", type=lambda s: [v.strip() for v in s.split(",")],
                   help="identifiants séparés par des virgules, * admis")
    p.add_argument("--captures", type=Path, default=ICI / "sortie/captures")
    p.add_argument("--sortie", type=Path, default=ICI / "sortie")
    p.add_argument("--reference", type=Path, default=ICI.parent / "reference", help="dossier de carte.py et comparer.py")
    p.add_argument("--catalogue", type=Path, default=CATALOGUE)
    p.add_argument("--lampes", type=Path, default=LAMPES)
    p.add_argument("--exceptions", type=Path, default=ICI / "exceptions.json")
    o = p.parse_args(argv)
    for flux in (sys.stdout, sys.stderr):
        if hasattr(flux, "reconfigure"):
            flux.reconfigure(encoding="utf-8")
    try:
        catalogue = json.loads(o.catalogue.read_text(encoding="utf-8"))
        vues, ecrans = (choisir(catalogue[nom], o.vues) for nom in ("views", "screens"))
        inconnues = [motif for motif in o.vues or () if not choisir(vues + ecrans, [motif])]
        if inconnues:
            raise ValueError(f"vues inconnues : {', '.join(inconnues)}")
        validation = Validation(catalogue, o.reference, o.lampes, o.captures, o.sortie / "diff", o.exceptions)
        for identifiant, erreur in erreurs_de_capture(o.captures, vues + ecrans).items():
            validation.rapport.noter(identifiant, "capture", IMPOSSIBLE, erreur, "aucune erreur")
        for vue in vues:
            validation.valider(vue)
        carreaux = sum(vue["id"].startswith(CARREAU) for vue in vues)
        if carreaux:
            validation.carte_entiere(o.sortie, carreaux)
        for ecran in ecrans:
            validation.ecran(ecran)
    except (OSError, ValueError, KeyError) as e:
        print(f"erreur : {e}", file=sys.stderr)
        return 2

    rapport = validation.rapport
    o.sortie.mkdir(parents=True, exist_ok=True)
    (o.sortie / "rapport.md").write_text(rapport.markdown(), encoding="utf-8")
    (o.sortie / "rapport.json").write_text(json.dumps(rapport.lignes, ensure_ascii=False, indent=1), encoding="utf-8")
    for l in rapport.lignes:
        print(f"{l['etat']:<15} {l['vue']:<22} {l['critere']:<38} {l['mesure']}  (attendu {l['attendu']})")
    print(f"\n{rapport.bilan}. Rapport : {o.sortie / 'rapport.md'}")
    return 0 if rapport.reussi else 1


if __name__ == "__main__":
    sys.exit(main())

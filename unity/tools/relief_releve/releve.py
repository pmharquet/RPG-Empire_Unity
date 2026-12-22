"""Écrit Data/relief/relief.json et Data/relief/constructions.json (format : docs/releve-relief.md).

Les paliers, raccords et constructions sont relevés à l'œil sur la carte. Les falaises, flancs, escaliers
et ponts en sont déduits. Ici les lignes sont celles de Tiled (0 en haut) ; les JSON sont en L (0 en bas).
"""
import collections
import json

from praticable import cases_atteintes
from terrain import OPPOSE, PLATS, RACINE, VOISINS, Terrain

SORTIE = RACINE / "unity/Assets/RpgEmpire/Data/relief"
CARTE = (0, 0, 199, 199)


def rect(x0, y0, x1, y1):
    return {(x, y) for x in range(x0, x1 + 1) for y in range(y0, y1 + 1)}


# id, nom, niveau, graines, boîte (x0, y0, x1, y1), hors zone atteinte par le joueur.
# Propagation dans l'ordre : elle s'arrête aux liserés, aux raccords et aux paliers déjà posés.
PALIERS = [
    ("plateau-volcan-ouest", "Montagne Ardente", 9, [(22, 18), (20, 40)], (17, 17, 32, 49), True),
    ("butte-du-chemin", "Montagne Ardente", 9, [(39, 45)], (38, 45, 39, 46), False),
    ("epaule-de-la-butte", "Montagne Ardente", 7, [(37, 47)], (37, 46, 37, 48), False),
    ("plateau-volcan-est", "Montagne Ardente", 8, [(45, 45)], (41, 41, 57, 51), True),
    ("plateau-volcan-sud", "Montagne Ardente", 8, [(24, 63)], (18, 60, 31, 67), True),
    ("fosse-volcan", "Montagne Ardente", 5, [(40, 28)], (35, 21, 46, 32), False),
    ("fosse-corniche", "Montagne Ardente", 1, [(70, 31)], (66, 22, 75, 34), False),
    ("plateau-riviere", "Montagne Ardente", 5, [(58, 76)], (51, 73, 64, 80), True),
    ("contrefort-nord-est", "Montagne Ardente", 6, [(80, 3)], (77, 0, 89, 7), False),
    ("terrasse-lave-sud-ouest", "Montagne Ardente", 2, [(4, 120)], (0, 95, 10, 127), False),
    ("exterieur-sud-ouest", "Montagne Ardente", 6, [(4, 80)], (0, 74, 11, 92), False),
    ("exterieur-nord", "Montagne Ardente", 8, [(4, 10), (60, 3)], (0, 0, 78, 71), False),
    ("volcan", "Montagne Ardente", 6, [(39, 10)], (10, 10, 72, 73), False),
    ("terrasse-mausolee", "Montagne Ardente", 4, [(15, 80)], (10, 74, 27, 115), False),
    ("corniche-est", "Montagne Ardente", 3, [(81, 12)], (49, 9, 89, 53), False),
    ("vallee-montagne", "Montagne Ardente", 2, [(75, 58)], (25, 51, 86, 86), False),
    ("plateau-rouge-nord", "Forêt Sanglante", 2, [(172, 63)], (170, 62, 180, 66), True),
    ("plateau-rouge-centre", "Forêt Sanglante", 2, [(172, 84)], (168, 82, 180, 86), True),
    ("plateau-rouge-sud", "Forêt Sanglante", 2, [(172, 108)], (169, 107, 178, 110), True),
    ("plateau-rouge-est", "Forêt Sanglante", 2, [(195, 80)], (184, 47, 199, 129), True),
    ("terrasse-chateau", "Port", 6, [], CARTE, False),
    ("fosse-porte-sud", "Ville", -1, [(48, 182), (39, 186), (55, 182)], (39, 182, 60, 189), False),
    ("berge-pont-ouest", "Ville", -1, [(35, 141)], (35, 141, 35, 141), False),
    ("canal-ville", "Ville", -1, [], CARTE, False),
    ("plaine-basse", "Ville, Port, Village, forêts, champs, mer", 0, [(99, 11)], CARTE, False),
]

# Coins de liseré peints dans deco-3, que terrain.py ne lit pas : frontières ajoutées entre deux cases voisines.
COUPES = {frozenset(c) for c in (
    ((9, 27), (10, 27)), ((10, 28), (10, 27)), ((9, 59), (10, 59)), ((10, 60), (10, 59)),
    ((10, 34), (11, 34)), ((11, 35), (11, 34)))}

# Cases où le joueur mord sur un bord dessiné plus haut : elles prennent le niveau où il marche.
EXCEPTIONS = {(10, 76): "terrasse-mausolee", (11, 81): "terrasse-mausolee", (38, 45): "volcan"}

# Passages d'un palier à l'autre sans escalier ni falaise dessinée.
RACCORDS = [
    ("rampe-fosse-volcan", "pente", rect(37, 32, 43, 32), 5, 6, "nord", "ouverture du liseré, praticable"),
    ("rampe-fosse-corniche", "pente", rect(67, 33, 68, 34), 1, 3, "nord", "ouverture du liseré, praticable"),
    ("rampe-fosse-porte-sud-ouest", "pente", rect(49, 184, 50, 184), -1, 0, "nord", "ouverture du liseré, praticable"),
    ("rampe-fosse-porte-sud-est", "pente", rect(54, 183, 60, 183), -1, 0, "nord", "ouverture du liseré, praticable"),
    ("rampe-berge-pont-ouest", "pente", rect(35, 142, 35, 142), -1, 0, "nord", "berge au pied de la tour ouest"),
    ("falaise-omise-exterieur", "falaise-non-dessinee", rect(0, 72, 9, 73), 6, 8, "sud",
     "les falaises voisines imposent 8 au nord et 6 au sud ; rien n'est peint ; hors zone praticable, visible"),
]

EO, NS = "deux-pans-faitage-est-ouest", "deux-pans-faitage-nord-sud"
# x0, x1, ligne du pied, façade (hors pignon), toit, première ligne du toit, sommet du pignon (NS), note
MAISONS = [
    ("village", 108, 112, 101, 2, EO, 97, None, ""), ("village", 123, 128, 103, 2, EO, 99, None, "chaume"),
    ("village", 91, 94, 104, 2, NS, 98, 101, ""), ("village", 98, 102, 105, 2, EO, 101, None, ""),
    ("village", 104, 108, 108, 2, EO, 104, None, ""), ("village", 118, 121, 109, 2, NS, 103, 106, ""),
    ("village", 94, 99, 111, 2, EO, 107, None, "chaume"), ("village", 124, 128, 112, 2, EO, 108, None, ""),
    ("village", 102, 105, 114, 2, NS, 109, 111, "pignon dessiné dans les calques toit-*"),
    ("village", 116, 120, 116, 2, EO, 113, None, "moulin, roue dans la rivière"),
    ("ville", 0, 3, 134, 3, NS, 128, 130, ""), ("ville", 4, 9, 135, 4, EO, 129, None, ""),
    ("ville", 0, 5, 141, 4, EO, 135, None, ""), ("ville", 6, 9, 142, 4, NS, 133, 137, ""),
    ("ville", 1, 4, 147, 3, NS, 140, 143, ""), ("ville", 24, 29, 147, 4, EO, 141, None, ""),
    ("ville", 5, 10, 148, 4, EO, 142, None, ""), ("ville", 4, 9, 153, 4, EO, 147, None, ""),
    ("ville", 48, 53, 153, 4, EO, 147, None, "manoir en U, corps central ; masque le rempart nord"),
    ("ville", 14, 19, 155, 4, EO, 149, None, ""), ("ville", 23, 28, 156, 4, EO, 150, None, ""),
    ("ville", 0, 5, 159, 4, EO, 153, None, ""), ("ville", 6, 9, 160, 4, NS, 151, 155, ""),
    ("ville", 23, 31, 160, 2, EO, 156, None, "forge, travée centrale 26-28 ouverte"),
    ("ville", 44, 47, 161, 4, NS, 147, 156, "manoir en U, aile ouest"),
    ("ville", 54, 57, 161, 4, NS, 147, 156, "manoir en U, aile est"),
    ("ville", 10, 13, 162, 4, NS, 153, 157, ""),
    ("ville", 37, 41, 162, 4, EO, 156, None, "façade visible seulement en 40-41, le reste est masqué"),
    ("ville", 14, 19, 163, 4, EO, 157, None, "second faîtage nord-sud derrière, lignes 153 à 157"),
    ("ville", 32, 35, 163, 4, NS, 155, 158, ""), ("ville", 0, 3, 165, 3, NS, 159, 161, ""),
    ("ville", 36, 39, 165, 4, NS, 158, 160, ""), ("ville", 4, 9, 166, 4, EO, 160, None, ""),
    ("ville", 48, 51, 168, 3, NS, 162, 164, ""), ("ville", 52, 57, 169, 4, EO, 163, None, ""),
    ("ville", 20, 23, 169, 3, NS, 163, 165, ""), ("ville", 24, 29, 170, 4, EO, 164, None, ""),
    ("ville", 0, 5, 172, 4, EO, 166, None, ""), ("ville", 6, 9, 173, 4, NS, 164, 168, ""),
    ("ville", 12, 17, 173, 4, EO, 167, None, ""), ("ville", 18, 23, 175, 4, EO, 169, None, ""),
    ("ville", 36, 39, 176, 2, EO, 173, None, ""), ("ville", 44, 49, 176, 4, EO, 170, None, ""),
    ("ville", 54, 57, 176, 4, NS, 167, 171, ""), ("ville", 1, 4, 178, 3, NS, 171, 174, ""),
    ("ville", 34, 35, 178, 4, EO, 172, None, "annexe de la maison 30-33"),
    ("ville", 40, 43, 178, 3, NS, 171, 174, ""), ("ville", 30, 33, 179, 4, NS, 172, 174, ""),
    ("ville", 5, 10, 180, 4, EO, 174, None, ""), ("ville", 14, 17, 180, 4, NS, 171, 175, ""),
    ("ville", 2, 7, 186, 4, EO, 180, None, ""), ("ville", 15, 23, 186, 5, EO, 179, None, "grande salle à verrières"),
    ("ville", 8, 11, 188, 4, NS, 179, 183, ""), ("ville", 29, 34, 189, 4, EO, 183, None, ""),
    ("ville", 9, 14, 194, 4, EO, 188, None, ""),
    ("ville", 4, 8, 195, 4, EO, 189, None, "façade visible seulement en 6-8"),
    ("ville", 15, 20, 195, 4, EO, 189, None, ""), ("ville", 0, 2, 196, 4, NS, 188, 191, "coupée par le bord ouest"),
    ("ville", 21, 24, 196, 4, NS, 187, 191, ""), ("ville", 3, 6, 198, 4, NS, 191, 193, ""),
    ("ville", 15, 18, 160, 4, NS, 153, 155, "aile arrière de ville-14-36, façade masquée"),
    ("ville", 6, 11, 199, None, EO, 196, None, "façade coupée par le bord sud, 1 ligne visible"),
    ("ville", 18, 23, 199, None, EO, 196, None, "façade coupée par le bord sud, 1 ligne visible"),
]
# id, x0, x1, pied, niveau du pied, façade, toit, première ligne du toit, sommet du pignon, note
MONUMENTS = [
    ("cathedrale-transept", 11, 22, 139, 0, 6, EO, 131, None, "façade visible en 11-12 et 21-22"),
    ("cathedrale-nef", 14, 19, 145, 0, 6, NS, 127, 137, "portail en 16-17 ; pied de la nef masqué par les tours"),
    ("cathedrale-tour-ouest", 13, 15, 146, 0, 9, "crenele", 136, None, "flèche entre les créneaux"),
    ("cathedrale-tour-est", 18, 20, 146, 0, 9, "crenele", 136, None, "flèche entre les créneaux"),
    ("mausolee", 19, 21, 98, 4, 12, "crenele", 85, None, "terrasse octogonale, cornes aux angles"),
    ("chateau-corps", 168, 175, 139, 0, 6, "terrasse", 132, None, "porte à herse en 171-172, créneaux au bord sud"),
    ("chateau-bloc-est", 176, 181, 141, 0, 6, "terrasse", 130, None,
     "façades obliques, front en 177-180 ; pied de L60 à L59 en 176, de L58 à L59 en 181"),
    ("chateau-aile-ouest", 164, 167, 142, 0, 6, NS, 130, 135, "bute contre le toit de l'annexe, derrière elle"),
    ("chateau-annexe-ouest", 163, 167, 138, 0, 5, EO, 130, None, "façade visible en 163 ; toit de part et d'autre de l'aile"),
    ("chateau-donjon", 168, 175, 131, 6, 4, EO, 125, None, "posé sur la terrasse"),
]
# id, x0, x1, pied, niveau du pied, hauteur du fût, sommet, note
TOURS = [
    ("tour-donjon", 176, 176, 131, 6, 4, "couronne", "moitié droite seule, adossée au donjon"),
    ("tour-chateau-ouest", 166, 167, 144, 0, 5, "cone", "toit orange"),
    ("tour-chateau-est", 177, 178, 143, 0, 5, "cone", "toit bleu"),
    ("tour-porte-ouest-nord", 31, 32, 137, 0, 4, "couronne", "pied masqué par la tour suivante"),
    ("tour-porte-ouest-sud", 31, 32, 141, 0, 5, "cone", "fût visible lignes 137 à 141, coupé par la porte"),
    ("tour-porte-sud-ouest", 48, 49, 180, 0, 4, "cone", "dessinée dans les calques toit-*"),
    ("tour-porte-sud-est", 54, 55, 180, 0, 4, "couronne", ""),
]
# id, axe, x0, y0, x1, y1 du chemin de ronde, hauteur, pied de la façade visible, note
REMPARTS = [
    ("rempart-nord-ouest", "est-ouest", 0, 126, 26, 127, 2, 129, "façade vue de la ville"),
    ("rempart-oblique-nord", "oblique", 27, 127, 31, 132, 2, None, "pied de (27,130) à (29,132)"),
    ("rempart-ouest", "nord-sud", 30, 131, 31, 145, 2, None, "porte sous le chemin de ronde, lignes 138-139"),
    ("rempart-oblique-ouest", "oblique", 30, 145, 33, 148, 2, None, "pied de (30,147) à (32,149)"),
    ("rempart-nord", "est-ouest", 33, 146, 59, 147, 2, 149, "le canal passe dessous en 42-43"),
    ("rempart-est", "nord-sud", 58, 147, 59, 176, 2, None, "aucune façade visible"),
    ("rempart-sud", "est-ouest", 45, 175, 59, 176, 3, 179, "façade vue de l'extérieur, porte en 51-52"),
    ("rempart-oblique-sud", "oblique", 36, 176, 44, 183, 2, None, "façade extérieure en 40-42, pied ligne 181"),
    ("rempart-sud-interieur", "nord-sud", 36, 182, 37, 189, 2, None, "aucune façade visible"),
    ("rempart-sud-ouest-coude", "est-ouest", 31, 189, 35, 190, 2, 192, "façade vue de l'extérieur"),
    ("rempart-sud-ouest", "nord-sud", 29, 190, 30, 199, 2, None, "sort de la carte"),
]
# id, x0, x1, ligne du pied des poteaux, niveau du pied, hauteur du bord avant, toit, première ligne du toit, note
AUVENTS = [
    ("halle-rempart-nord", 35, 40, 151, 0, 2, "plat", 148, "trois petits faîtages nord-sud, contre le rempart"),
    ("appentis-donjon", 168, 170, 132, 6, 2, "pan", 129, "sur la terrasse du château"),
    ("auvent-forge", 26, 28, 161, 0, 2, "pan", 158, "contre ville-23-39"),
    ("abri-a-bois", 40, 41, 163, 0, 1, "pan", 162, "contre ville-37-37"),
]


def regroupe(colonnes):
    """Fusionne les colonnes voisines qui ne diffèrent que par x."""
    res = []
    cle = lambda e: tuple((k, str(v)) for k, v in e.items() if k not in ("x0", "x1"))  # noqa: E731
    for e in sorted(colonnes, key=lambda e: (cle(e), e["x0"])):
        if res and cle(res[-1]) == cle(e) and res[-1]["x1"] == e["x0"] - 1:
            res[-1]["x1"] = e["x1"]
        else:
            res.append(dict(e))
    return res


def lignes(cases, H):
    """Rectangles d'une ligne [x0, x1, L], triés."""
    res = []
    for x, y in sorted(cases, key=lambda p: (-p[1], p[0])):
        if res and res[-1][2] == H - 1 - y and res[-1][1] == x - 1:
            res[-1][1] = x
        else:
            res.append([x, x, H - 1 - y])
    return res


class Releve:
    def __init__(self):
        self.t = t = Terrain()
        self.atteint, self.points = cases_atteintes()
        self.rampes = {p: r[0] for r in RACCORDS for p in r[2]}
        self.murs = {p for p, v in t.mur.items() if v[0] != "quai"}
        self.quais = {p for p, v in t.mur.items() if v[0] == "quai"}
        self.palier = dict(EXCEPTIONS)
        for y in range(t.H):
            for x in range(t.L):
                gid = t.carte.calques["sol-1"][y * t.L + x]
                ts, i = t.carte.resoudre(gid)
                if ts.nom == "A1_Liquids_And_Misc" and 720 <= i < 860:
                    self.palier[x, y] = "canal-ville"
                gid = t.carte.calques["sol-3"][y * t.L + x]
                if gid and t.carte.resoudre(gid)[1] == 1699 and t.kind[x, y] == "top":
                    self.palier[x, y] = "terrasse-chateau"
        # Les ponts gardent le niveau des berges ; le pont-levis sud passe au-dessus du fossé.
        for p in rect(51, 180, 52, 182):
            self.palier[p] = "plaine-basse"
        for ident, _, _, graines, boite, hors in PALIERS:
            self.propage(ident, graines, boite, hors)
        self.niveau_palier = {p[0]: p[2] for p in PALIERS}
        self.comble()
        self.niveau = {p: self.niveau_palier[i] for p, i in self.palier.items()}

    def plat(self, p):
        return p in self.t.kind and self.t.kind[p] in PLATS and p not in self.rampes and p not in self.quais

    def propage(self, ident, graines, boite, hors):
        x0, y0, x1, y1 = boite
        file = [g for g in graines if self.plat(g) and g not in self.palier]
        self.palier.update((g, ident) for g in file)
        for p in file:
            for s, (dx, dy) in VOISINS.items():
                q = p[0] + dx, p[1] + dy
                if (self.plat(q) and q not in self.palier and x0 <= q[0] <= x1 and y0 <= q[1] <= y1
                        and frozenset((p, q)) not in COUPES and not self.t.separes(p, s) and not (hors and q in self.atteint)):
                    self.palier[q] = ident
                    file.append(q)

    def comble(self):
        """Cases plates isolées : palier du voisin plat le plus fréquent, sans traverser de liseré si possible."""
        self.combles = []
        reste = {p for p in self.t.kind if self.plat(p) and p not in self.palier}
        while reste:
            choix = {}
            for strict in (True, False):
                for p in reste:
                    c = collections.Counter()
                    for s, (dx, dy) in VOISINS.items():
                        q = p[0] + dx, p[1] + dy
                        if q in self.palier and self.palier[q] != "canal-ville" and not (strict and self.t.separes(p, s)):
                            c[self.palier[q]] += 1
                    if c:
                        choix[p] = c.most_common(1)[0][0]
                if choix:
                    break
            if not choix:
                raise SystemExit(f"cases sans palier : {sorted(reste)[:10]}")
            self.palier.update(choix)
            self.combles += choix
            reste -= set(choix)

    def symbole(self, p):
        if p in self.murs and self.palier.get(p) != "terrasse-chateau" or p in self.quais:
            return "#"
        if p in self.rampes or self.t.kind[p] == "stairs":
            return "/"
        if self.t.kind[p] in ("cliff", "waterfall"):
            return "|"
        n = self.niveau[p]
        return "-" if n == -1 else str(n)

    def colonnes(self, natures):
        """Suites verticales : (x, première ligne, dernière ligne, natures)."""
        for x in range(self.t.L):
            y = 0
            while y < self.t.H:
                if self.t.kind[x, y] in natures and (x, y) not in self.rampes:
                    a = y
                    while y < self.t.H and self.t.kind[x, y] in natures:
                        y += 1
                    yield x, a, y - 1
                y += 1

    def falaises(self):
        from terrain import DIAGONALES
        res = []
        for nature in ("cliff", "waterfall"):
            for x, a, b in self.colonnes((nature,)):
                haut, bas = self.niveau.get((x, a - 1)), self.niveau.get((x, b + 1))
                diag = any(self.t.a5.get((x, y)) in DIAGONALES for y in range(a, b + 1)) and nature == "cliff"
                res.append(dict(type="falaise" if nature == "cliff" else "cascade", x0=x, x1=x, pied=self.t.H - 1 - b,
                                hauteurDessinee=b - a + 1, niveauHaut=haut, niveauBas=bas, diagonale=diag))
        res = sorted(regroupe(res), key=lambda e: (-e["pied"], e["x0"]))
        for e in res:
            h, b = e["niveauHaut"], e["niveauBas"]
            if h == b:
                e["type"] = "flanc"
            e["fiable"] = h is not None and b is not None and h - b == e["hauteurDessinee"] and not e["diagonale"]
        return res

    def flancs(self):
        """Dénivelés entre deux cases plates voisines, sans face dessinée."""
        brut = collections.defaultdict(list)
        for p, n in self.niveau.items():
            if self.symbole(p) in "#|/":
                continue
            for s, (dx, dy) in VOISINS.items():
                q = p[0] + dx, p[1] + dy
                m = self.niveau.get(q)
                if m is None or m >= n or self.symbole(q) in "#|/":
                    continue
                nom = {"N": "nord", "S": "sud", "E": "est", "O": "ouest"}[s]
                lisere = s in self.t.bords(p) or OPPOSE[s] in self.t.bords(q)
                fixe, var = (p[0], p[1]) if s in "EO" else (p[1], p[0])
                brut[nom, fixe, n, m, lisere].append(var)
        res = []
        for (nom, fixe, n, m, lisere), vals in sorted(brut.items()):
            vals.sort()
            deb = prec = vals[0]
            for v in vals[1:] + [None]:
                if v is None or v != prec + 1:
                    if nom in ("est", "ouest"):
                        cases = dict(x0=fixe, x1=fixe, l0=self.t.H - 1 - prec, l1=self.t.H - 1 - deb)
                    else:
                        cases = dict(x0=deb, x1=prec, l0=self.t.H - 1 - fixe, l1=self.t.H - 1 - fixe)
                    res.append(dict(cote=nom, **cases, niveauHaut=n, niveauBas=m, lisere=lisere))
                    deb = v
                prec = v
        return res

    def escaliers(self):
        res = []
        for x, a, b in self.colonnes(("stairs",)):
            haut, bas = self.niveau.get((x, a - 1)), self.niveau.get((x, b + 1))
            e = dict(x0=x, x1=x, l0=self.t.H - 1 - b, l1=self.t.H - 1 - a, niveauBas=bas, niveauHaut=haut,
                     sens="monte vers le nord", profondeur=b - a + 1 - (haut - bas))
            res.append(e)
        return regroupe(res)

    def ponts(self):
        reste, res = set(self.t.pont) | rect(33, 138, 34, 139), []
        while reste:
            file = [min(reste)]
            reste -= set(file)
            for p in file:
                for dx, dy in VOISINS.values():
                    q = p[0] + dx, p[1] + dy
                    if q in reste:
                        reste.discard(q)
                        file.append(q)
            xs, ys = [p[0] for p in file], [p[1] for p in file]
            x0, x1, y0, y1 = min(xs), max(xs), min(ys), max(ys)
            n = self.niveau[file[0]]
            e = dict(id=f"pont-{x0}-{self.t.H - 1 - y1}", type="pont", x0=x0, x1=x1, l0=self.t.H - 1 - y1,
                     l1=self.t.H - 1 - y0, niveauTablier=n, niveauDessous=n, dessous="eau", passageDessous=False)
            eau = [p for p in file if self.t.carte.resoudre(self.t.carte.calques["sol-1"][p[1] * 200 + p[0]])[0]
                   .nom.startswith("A1_")]
            if (x0, y0) == (51, 180):
                e.update(type="pont-levis", niveauDessous=-1, dessous="fosse",
                         note="tablier plat au niveau de la porte, au-dessus du fossé")
            elif (x0, y0) == (33, 138):
                e.update(type="pont-levis", note="porte ouest, tablier dessiné en deco-2 sur les lignes 136 à 140")
            elif not eau:
                e.update(dessous="sol")
            res.append(e)
        return sorted(res, key=lambda e: (e["l0"], e["x0"]))


def construire(r):
    H = r.t.H
    paliers = []
    for ident, zone, niveau, *_ in PALIERS:
        cases = [p for p, i in r.palier.items() if i == ident and r.symbole(p) not in "#|/"]
        xs, ls = [p[0] for p in cases], [H - 1 - p[1] for p in cases]
        surfaces = collections.Counter(r.t.surface[p] for p in cases)
        paliers.append(dict(id=ident, zone=zone, niveau=niveau, x0=min(xs), l0=min(ls), x1=max(xs), l1=max(ls),
                            cases=len(cases), surface=surfaces.most_common(1)[0][0],
                            praticable=sum(p in r.atteint for p in cases) > len(cases) / 4))
    raccords = [dict(id=i, type=ty, cases=lignes(c, H), niveauBas=b, niveauHaut=h, descendVers=d, note=n)
                for i, ty, c, b, h, d, n in RACCORDS]
    return {
        "version": 1,
        "carte": {"largeur": r.t.L, "hauteur": H},
        "legende": {"-": -1, "0-9": "niveau", "|": "face naturelle", "/": "pente ou escalier", "#": "mur"},
        "enfoncementEaux": {"riviere": 0.25, "mer": 0.25, "lave": 0.25, "canal": 0},
        "paliers": paliers,
        "raccords": raccords,
        "escaliers": r.escaliers(),
        "ponts": r.ponts(),
        "falaises": r.falaises(),
        "flancs": r.flancs(),
        "niveaux": ["".join(r.symbole((x, y)) for x in range(r.t.L)) for y in reversed(range(H))],
    }


def constructions(H):
    def volume(ident, x0, x1, pied, niveau, facade, toit, haut, sommet, note):
        e = dict(id=ident, x0=x0, x1=x1, pied=H - 1 - pied, niveauPied=niveau, hauteurFacade=facade, toit=toit)
        if haut is not None:
            e["toitL1"] = H - 1 - haut
        if toit == NS:
            e["hauteurPignon"] = pied - (facade or 0) + 1 - sommet
            e["profondeurEstimee"] = max(1, sommet - haut)
        elif toit == EO:
            e["lignesToit"] = pied - (facade or 1) + 1 - haut
            e["profondeurEstimee"] = e["lignesToit"]
        elif toit == "terrasse":
            e["profondeurEstimee"] = pied - facade + 1 - haut
        if note:
            e["note"] = note
        return e

    bat = [volume(f"{z}-{x0}-{H - 1 - p}", x0, x1, p, 0, f, t, h, s, n) for z, x0, x1, p, f, t, h, s, n in MAISONS]
    bat += [volume(*m) for m in MONUMENTS]
    tours = [dict(id=i, x0=a, x1=b, pied=H - 1 - p, niveauPied=n, hauteurFut=h, sommet=s, note=o)
             for i, a, b, p, n, h, s, o in TOURS]
    remparts = [dict(id=i, axe=x, x0=a, l0=H - 1 - d, x1=c, l1=H - 1 - b, niveauPied=0, hauteur=h,
                     pied=None if p is None else H - 1 - p, note=n) for i, x, a, b, c, d, h, p, n in REMPARTS]
    auvents = [dict(id=i, x0=a, x1=b, pied=H - 1 - p, niveauPied=n, hauteur=h, toit=t, toitL1=H - 1 - y, note=o)
               for i, a, b, p, n, h, t, y, o in AUVENTS]
    return {"version": 1, "batiments": bat, "tours": tours, "remparts": remparts, "auvents": auvents,
            "canalCouvert": [dict(id=i, x0=a, l0=H - 1 - d, x1=c, l1=H - 1 - b) for i, a, b, c, d in CANAL_COUVERT]}


# Tronçons où le canal passe sous une rue ou un rempart (x0, y0, x1, y1), entre l'arche et le parapet.
CANAL_COUVERT = [("sous-rempart-nord", 42, 147, 43, 149), ("sous-rue-est", 42, 166, 43, 169),
                 ("sous-rue-ouest", 27, 179, 28, 182)]


def ecrire(nom, donnees):
    """Un objet par ligne dans les listes, pour des diffs lisibles."""
    blocs = []
    for cle, val in donnees.items():
        if isinstance(val, list):
            corps = ",\n".join("    " + json.dumps(v, ensure_ascii=False) for v in val)
            blocs.append(f'  "{cle}": [\n{corps}\n  ]')
        else:
            blocs.append(f'  "{cle}": {json.dumps(val, ensure_ascii=False)}')
    SORTIE.mkdir(parents=True, exist_ok=True)
    (SORTIE / nom).write_text("{\n" + ",\n".join(blocs) + "\n}\n", encoding="utf-8", newline="\n")


if __name__ == "__main__":
    releve = Releve()
    ecrire("relief.json", construire(releve))
    ecrire("constructions.json", constructions(releve.t.H))
    print("cases comblées :", len(releve.combles))

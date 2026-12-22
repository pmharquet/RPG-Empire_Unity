"""Confronte constructions.json au dessin, sur les douze calques. Lignes comptées depuis le bas, comme dans le relevé.

    python controler_constructions.py [constructions.json]

Seule la nature des tuiles compte (mur, toit, dessus), jamais une hauteur calculée ailleurs. Six questions :
- façade : une colonne au moins est-elle en mur du pied au haut de la façade relevée ?
- hauteur : le mur dessiné s'arrête-t-il à la ligne où le relevé place le toit ?
- rempart : combien de lignes de mur sous les planches du chemin de ronde ?
- sans relevé : quels murs et quels toits n'appartiennent à aucune construction ?
- sans dessin : où une construction couvre-t-elle des cases vides ?
- toits superposés : deux toits peints sur une case, mais une seule construction ?
"""
import collections
import json
import pathlib
import sys

from terrain import RACINE
from carte import MASQUE, Carte

DATA = RACINE / "unity/Assets/RpgEmpire/Data"
LETTRES = {"wall": "M", "roof": "T", "top": "D"}
CONE, COURONNE = 6, 3  # lignes au-dessus du fût
MINIMUM = 3  # cases voisines ; en dessous, une cheminée ou un bord de tuile

NOUE = "corps et aile d'un même bâtiment : leurs deux toits se rejoignent"
# {alerte exacte: raison}. Si le relevé ou le dessin change, l'alerte change aussi et ressort.
EXCEPTIONS = {
    "hauteur | ville-6-39 | mur dessiné : +0 ligne sur 1 colonnes, +1 ligne sur 2 colonnes":
        "façade juste : une fenêtre couvre le pignon en x 8, et la rive du toit manque en x 6, L 42",
    "sans relevé | (177, 70) | 7 murs, 0 toits, x 177-183, L 68-70, touche tour-donjon":
        "créneaux nord de la terrasse, sans façade visible ; la terrasse est dans relief.json",
    "sans dessin | chateau-bloc-est | 1 cases vides sur 42, x 176-176, L 58-58":
        "façade oblique : son pied monte vers l'ouest",
    "hauteur | cathedrale-nef | mur dessiné : -1 ligne sur 2 colonnes":
        "petit toit entre les tours, x 16-17, L 60-61 : il tient dans le volume de la nef",
    "façade | ville-15-39 | aucune colonne de mur de L 39 à 42":
        "aile arrière : le toit de ville-14-36, devant, cache toute sa façade",
    "rempart | rempart-sud-interieur | mur dessiné : +0 ligne sur 1 colonnes, +1 ligne sur 1 colonnes":
        "coin oblique, x 36 : le parapet ajoute une ligne de mur, la hauteur 2 est juste",
    "toits superposés | (30, 26) | 3 cases, x 30-32, L 26-27, seulement ville-30-20": NOUE,
    "toits superposés | (44, 51) | 3 cases, x 44-46, L 51-52, seulement ville-44-38": NOUE,
    "toits superposés | (55, 52) | 3 cases, x 55-57, L 51-52, seulement ville-54-38": NOUE,
}


class Dessin:
    """Tuiles de construction par case, du calque du bas à celui du haut, sans les objets posés."""

    def __init__(self):
        carte = Carte()
        self.L, self.H = carte.largeur, carte.hauteur
        familles = {famille: {f.stem: json.loads(f.read_text(encoding="utf-8")).get("tiles")
                              for f in (DATA / "tiles" / famille).glob("*.json")}
                    for famille in ("sols-murs", "toits-decors")}
        objets = self.objets()
        self.piles = collections.defaultdict(list)
        self.planches = set()
        for nom, gids in carte.calques.items():
            if nom.startswith("sol"):
                continue
            defs = familles["sols-murs" if nom.startswith("mur") else "toits-decors"]
            for i, gid in enumerate(gids):
                if not gid & MASQUE:
                    continue
                ts, ident = carte.resoudre(gid)
                p = i % self.L, self.H - 1 - i // self.L
                d = defs[ts.nom][str(ident)]
                if d["kind"] not in LETTRES or (*p, f"{ts.nom}:{ident}") in objets:
                    continue
                self.piles[p].append((LETTRES[d["kind"]], nom))
                if d["kind"] == "top" and ts.nom.startswith("A1_Liquids_And_Misc"):
                    self.planches.add(p)

    def objets(self):
        """{(x, ligne, tuile)} des objets de objets.json : auvents, puits, colonnes."""
        res = set()
        chemin = DATA / "tiles/toits-decors/objets.json"
        if not chemin.exists():
            sys.exit(f"Contrôle des constructions impossible : il manque {chemin}.")
        for o in json.loads(chemin.read_text(encoding="utf-8"))["objets"]:
            for pose in o["occurrences"]:
                for t in o["tuiles"]:
                    dx = o["largeur"] - 1 - t["dx"] if pose.get("miroir") else t["dx"]
                    res |= {(pose["x"] + dx, self.H - 1 - pose["y"] - t["dy"], n) for n in t["tuiles"]}
        return res

    def nature(self, x, ligne):
        """Nature de la tuile de construction du dessus, « . » sans."""
        return self.piles[x, ligne][-1][0] if (x, ligne) in self.piles else "."

    def sur_personnages(self, p):
        return self.piles[p][-1][1].startswith(("deco-3", "toit"))

    def toits(self, p):
        return sum(n == "T" for n, _ in self.piles.get(p, ()))


class Construction:
    """prevu : {(x, ligne): nature} ; debord : où un toit peut dépasser ; passage : {x: ligne où le mur finit}."""

    def __init__(self, donnees, genre):
        self.id, self.d, self.genre = donnees["id"], donnees, genre
        self.prevu, self.debord, self.passage, self.cornes = {}, set(), {}, set()
        lire = {"batiments": self.batiment, "tours": self.tour, "remparts": self.rempart, "auvents": self.auvent}
        lire[genre](donnees)
        self.prevu = {p: n for p, n in self.prevu.items() if p[1] >= 0}
        # Profondeur de la façade : à l'écran, la plus petite est devant.
        pied = donnees["l0"] - donnees["hauteur"] if genre == "remparts" else donnees["pied"]
        self.plan = pied - donnees["niveauPied"]

    def colonne(self, x, pied, passage, fin, dessus):
        for ligne in range(pied, fin + 1):
            self.prevu[x, ligne] = "M" if ligne < passage else dessus

    def batiment(self, b):
        x0, x1, pied, toit, fin = b["x0"], b["x1"], b["pied"], b["toit"], b.get("toitL1")
        egout = pied + b["hauteurFacade"] if b["hauteurFacade"] is not None else fin + 1 - b["lignesToit"]
        for x in range(x0, x1 + 1):
            if toit == "deux-pans-faitage-nord-sud":
                pignon = b["hauteurPignon"]
                coupe = x0 == 0 and pignon * 2 > x1 - x0 + 1
                pas = min(x1 - x if coupe else min(x - x0, x1 - x), pignon - 1)
                self.passage[x] = egout - 1 + pas
                self.colonne(x, pied, self.passage[x], fin - (pignon - 1 - pas), "T")
            elif toit == "deux-pans-faitage-est-ouest":
                self.passage[x] = egout
                self.colonne(x, pied, egout, fin, "T")
            elif toit == "crenele":
                self.colonne(x, pied, fin + 1, fin, "M")
                # Pointes et cornes : une colonne à côté des murs, jusqu'à une ligne au-dessus du toit.
                self.cornes = {(a, ligne) for a in (x0 - 1, x1 + 1) for ligne in range(pied, fin + 2)}
            else:
                # Terrasse : une ligne de créneaux au-dessus de la façade.
                self.colonne(x, pied, egout + 1, egout - (toit == "aucun"), "M")
        if toit.startswith("deux-pans"):
            self.debord = {(x, ligne) for x in (x0 - 1, x1 + 1) for ligne in range(egout - 1, fin + 1)}

    def tour(self, t):
        haut, cone = t["pied"] + t["hauteurFut"], t["sommet"] == "cone"
        for x in range(t["x0"], t["x1"] + 1):
            self.passage[x] = haut - 1 if cone else haut  # le bas du cône mord d'une ligne sur le fût
            self.colonne(x, t["pied"], self.passage[x], haut + (3 if cone else COURONNE - 1), "T" if cone else "D")
        lignes = range(haut - 1, haut + (CONE if cone else COURONNE))
        self.debord = {(x, ligne) for x in range(t["x0"] - 1, t["x1"] + 2) for ligne in lignes}

    def rempart(self, r):
        for x in range(r["x0"], r["x1"] + 1):
            self.colonne(x, r["l0"] - r["hauteur"], r["l0"], r["l1"], "D")

    def auvent(self, a):
        """Toit ouvert dessous. Ses poteaux sont peints sur des tuiles de mur, pas toujours sur chaque case."""
        bord = a["pied"] + a["hauteur"]
        for x in range(a["x0"], a["x1"] + 1):
            self.colonne(x, bord, bord, a["toitL1"], "T")
            self.debord |= {(x, ligne) for ligne in range(a["pied"], bord)}


def cases_couvertes(releve, toutes):
    relief = json.loads((DATA / "relief/relief.json").read_text(encoding="utf-8"))
    res = {p for c in toutes for p in (*c.prevu, *c.debord)}
    for f in relief["falaises"]:
        res |= {(x, f["pied"] + i) for x in range(f["x0"], f["x1"] + 1) for i in range(f["hauteurDessinee"])}
    for k in releve["canalCouvert"]:
        res |= {(x, y) for x in range(k["x0"], k["x1"] + 1) for y in range(k["l0"], k["l1"] + 1)}
    return res


def boite(cases):
    xs, ys = [p[0] for p in cases], [p[1] for p in cases]
    return f"x {min(xs)}-{max(xs)}, L {min(ys)}-{max(ys)}"


def groupes(cases):
    cases = set(cases)
    while cases:
        groupe, file = [], [cases.pop()]
        while file:
            x, y = p = file.pop()
            groupe.append(p)
            voisines = {(x + dx, y + dy) for dx in (-1, 0, 1) for dy in (-1, 0, 1)} & cases
            cases -= voisines
            file.extend(voisines)
        yield sorted(groupe)


def facade_dessinee(c, dessin):
    lignes = range(c.d["pied"], c.d["pied"] + (c.d["hauteurFacade"] or 1))
    return any(all("M" in {n for n, _ in dessin.piles.get((x, ligne), ())} for ligne in lignes)
               for x in range(c.d["x0"], c.d["x1"] + 1))


def votes_hauteur(c, dessin, devant):
    """{écart en lignes: colonnes}. Une ligne que cache une construction de devant ne vote que si elle confirme."""
    votes = collections.Counter()
    for x, attendu in c.passage.items():
        fin = max(ligne for (a, ligne) in c.prevu if a == x)
        for ligne in range(c.d["pied"] + 1, fin + 1):
            if dessin.nature(x, ligne - 1) == "M" and dessin.nature(x, ligne) in "TD" and (
                    ligne == attendu or not {(x, ligne - 1), (x, ligne)} & devant):
                votes[ligne - attendu] += 1
    return votes


def votes_rempart(c, dessin, devant):
    """Lignes de mur sous les planches, comptées dans les colonnes que rien ne cache."""
    votes = collections.Counter()
    for x in range(c.d["x0"], c.d["x1"] + 1):
        planches = [ligne for ligne in range(c.d["l0"], c.d["l1"] + 1) if (x, ligne) in dessin.planches]
        if planches:
            bas = min(planches)
            n = 0
            while dessin.nature(x, bas - 1 - n) == "M":
                n += 1
            if n and not {(x, bas - 1 - i) for i in range(n + 1)} & devant:
                votes[n - c.d["hauteur"]] += 1
    return votes


def controler(releve, dessin=None):
    """(alertes, constructions dont la hauteur ne se lit pas sur le dessin, groupes trop petits pour une alerte)."""
    dessin = dessin or Dessin()
    toutes = [Construction(d, genre) for genre in ("batiments", "tours", "remparts", "auvents")
              for d in releve.get(genre, ())]
    trouve, illisibles, petits = [], [], []

    for c in toutes:
        if c.genre == "auvents":
            continue
        devant = {p for a in toutes if a.plan < c.plan for p in (*a.prevu, *a.debord)}
        rempart = c.genre == "remparts"
        votes = votes_rempart(c, dessin, devant) if rempart else votes_hauteur(c, dessin, devant)
        if not votes:
            illisibles.append(c.id)
        elif votes[0] * 2 <= sum(votes.values()):
            detail = ", ".join(f"{e:+d} ligne sur {n} colonnes" for e, n in sorted(votes.items()))
            trouve.append(f"{'rempart' if rempart else 'hauteur'} | {c.id} | mur dessiné : {detail}")
        if c.genre == "batiments" and not facade_dessinee(c, dessin):
            trouve.append(f"façade | {c.id} | aucune colonne de mur de L {c.d['pied']} "
                          f"à {c.d['pied'] + (c.d['hauteurFacade'] or 1) - 1}")

    # Un toit devant une façade n'est pas à elle : il lui faut une construction qui prévoit un toit à cet endroit.
    couvert = cases_couvertes(releve, toutes)
    toits = [{p for p, n in c.prevu.items() if n == "T"} | c.debord for c in toutes]
    tous_toits = set().union(*toits)
    couvert |= {p for c in toutes for p in c.cornes if p in dessin.piles and dessin.sur_personnages(p)}
    libres = [p for p in dessin.piles if p not in {"M": couvert, "T": tous_toits, "D": dessin.piles}[dessin.nature(*p)]]
    for g in sorted(groupes(libres), key=len, reverse=True):
        if len(g) < MINIMUM:
            petits.append(boite(g))
            continue
        n = collections.Counter(dessin.nature(*p) for p in g)
        pres = sorted({c.id for c in toutes for x, y in g for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1))
                       if (x + dx, y + dy) in c.prevu})
        trouve.append(f"sans relevé | {g[0]} | {n['M']} murs, {n['T']} toits, {boite(g)}, "
                      f"touche {', '.join(pres) or 'rien'}")

    for c in toutes:
        if c.d.get("axe") != "oblique":
            vides = [p for p in c.prevu if p not in dessin.piles and p[0] < dessin.L]
            if vides:
                trouve.append(f"sans dessin | {c.id} | {len(vides)} cases vides sur {len(c.prevu)}, {boite(vides)}")

    doubles = [p for p in dessin.piles if dessin.toits(p) > max(1, sum(p in t for t in toits))]
    for g in sorted(groupes(doubles), key=len, reverse=True):
        if len(g) >= MINIMUM:
            noms = sorted({c.id for c, t in zip(toutes, toits) if t & set(g)})
            trouve.append(f"toits superposés | {g[0]} | {len(g)} cases, {boite(g)}, seulement {', '.join(noms)}")
    return trouve, illisibles, petits


def bilan(releve):
    """Affiche les alertes et rend celles qui ne sont pas des exceptions."""
    trouve, illisibles, petits = controler(releve)
    erreurs = [t for t in trouve if t not in EXCEPTIONS]
    print(f"constructions à vérifier ({len(erreurs)}) :", *(erreurs or ["aucune"]), sep="\n  ")
    print("exceptions :", *(f"{t} [{raison}]" for t, raison in EXCEPTIONS.items() if t in trouve), sep="\n  ")
    for t in EXCEPTIONS.keys() - set(trouve):
        print("exception devenue inutile :", t)
    print(f"hauteur illisible sur le dessin ({len(illisibles)}) :", ", ".join(illisibles))
    print(f"moins de {MINIMUM} cases sans relevé, ignorées ({len(petits)}) :", " ; ".join(petits))
    return erreurs


def main():
    chemin = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else DATA / "relief/constructions.json"
    sys.exit(bool(bilan(json.loads(chemin.read_text(encoding="utf-8")))))


if __name__ == "__main__":
    main()

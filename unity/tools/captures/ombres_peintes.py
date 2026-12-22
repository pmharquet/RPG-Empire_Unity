"""Ombres peintes sous les arbres et la corde à linge, hors PM_Shadows. L'ombre dynamique les remplace.

  python ombres_peintes.py --regle    écrit Data/tiles/ombres-peintes.json, la liste des pixels à effacer
  python ombres_peintes.py            affiche étendue et opacité par type d'arbre, écrit sortie/ombres-arbres.png

La planche montre l'art seul, puis l'ombre dynamique avec l'ombre peinte gardée, atténuée de moitié ou retirée. L'ombre dynamique est calculée pour le soleil (0,5 ; -1 ; 1) sur
un sol plat ; celle qui tomberait sur un autre objet debout n'est pas dessinée.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

import mesures as m

ICI = Path(__file__).resolve().parent
# Tuiles qui portent une ombre à effacer. Celles des rochers, cailloux et fleurs n'y sont pas : ce sont des ombres de
# contact, sans équivalent dynamique.
CHENES = (48, 49, 50, 64, 65, 66, 84, 85, 86, 100, 101, 102, 103, 116, 117, 118, 132, 230, 246)
FAMILLES = {
    "Fantasy_Outside_D": CHENES, "Fantasy_Outside_D_Red": CHENES, "Fantasy_Roofs": (32, 33, 114, 130),
    "Big_Trees": (29, 37, 41, 42, 49, 50, 51, 53, 54, 55, 61, 62, 63, 65, 66, 67),
    "Giant_Tree_No_Glowing": (*range(1291, 1296), *range(1330, 1335), *range(1369, 1374)),
    "Glowing_Tree": (*range(368, 373), *range(407, 412), *range(446, 451)),
    "Fantasy_Outside_C": (249, 250),
}
# Distance maximale entre l'ombre et un tronc, 2 cases par défaut. L'ombre d'un arbre de falaise tombe au pied de la
# paroi, une case plus loin. Celle de la corde à linge n'a pas de tronc.
PORTEES = {"Big_Trees": 3, "Fantasy_Outside_C": None}
TYPES = ("arbre-geant", "arbre-lumineux", "chene-rond", "chene-large", "petit-chene", "sapin", "arbuste", "arbre-mort",
         "chene-rond-rouge", "chene-large-rouge", "petit-chene-rouge", "sapin-rouge", "arbuste-rouge")
PLANCHE = ("chene-large", "sapin", "petit-chene-rouge", "arbuste", "arbre-mort", "arbre-geant")
COLONNES = (("Art seul", 1, False), ("Garder", 1, True), ("Atténuer de moitié", 0.5, True), ("Retirer", 0, True))


def est_ombre(rgba):
    """Noir à demi transparent. Les contours adoucis de l'art sont colorés ou presque opaques."""
    return (rgba[..., :3] == 0).all(axis=2) & (rgba[..., 3] >= 20) & (rgba[..., 3] <= 180)


def halo_sur_ombre(rgba):
    """Opacité du halo de l'arbre lumineux là où il recouvre l'ombre peinte, 0 ailleurs."""
    ecarts = np.abs(rgba[..., None, :].astype(int) - m.sous_halo(np.arange(256))).max(axis=-1)
    halo = np.where(ecarts.min(axis=-1) <= 1, ecarts.argmin(axis=-1), 0)
    return np.where((rgba[..., 3] >= m.OPACITE_PEINTE) & (rgba[..., 3] <= 180), halo, 0)


def est_translucide(alpha):
    return ((alpha > 0) & (alpha < 255)).sum() > 2


def plages(valeurs):
    """[(début, longueur, valeur)] des suites de pixels égaux et non nuls."""
    plat = np.concatenate(([0], valeurs.ravel().astype(int), [0]))
    bords = np.flatnonzero(np.diff(plat))
    return [(int(d), int(f - d), int(plat[d + 1])) for d, f in zip(bords[:-1], bords[1:]) if plat[d + 1]]


def lire_objets():
    return json.loads((m.TUILES / "toits-decors/objets.json").read_text(encoding="utf-8"))["objets"]


def distance_au_tronc(objets):
    """{(x, ligne): écart en cases avec le pied d'arbre le plus proche}, jusqu'à 3."""
    distances = {}
    for objet in objets:
        if objet["id"] not in TYPES and objet["pose"] != "falaise":
            continue
        for case in objet["tuiles"]:
            if case["dy"] != objet["lignePieds"]:
                continue
            for pose in objet["occurrences"]:
                x = pose["x"] + (objet["largeur"] - 1 - case["dx"] if pose.get("miroir") else case["dx"])
                for dx in range(-3, 4):
                    for dl in range(-3, 4):
                        cle, ecart = (x + dx, pose["ligne"] + dl), max(abs(dx), abs(dl))
                        distances[cle] = min(ecart, distances.get(cle, 9))
    return distances


def etablir_regle(module, objets):
    """Contenu de ombres-peintes.json. Une pose loin de tout tronc garde son ombre : la carte réemploie ces tuiles
    pour denteler le bord du voile de forêt et assombrir le dessous d'un pont."""
    carte, distances = module.Carte(), distance_au_tronc(objets)
    noms = {t.nom: t for t in carte.tilesets}
    tuiles, exceptions = {nom: {} for nom in FAMILLES}, {}
    for nom, numeros in FAMILLES.items():
        portee = PORTEES.get(nom, 2)
        for numero in numeros:
            gid, effacees = noms[nom].premier + numero, 0
            for calque, grille in carte.calques.items():
                for rang, x in zip(*np.nonzero(grille & module.MASQUE_GID == gid)):
                    x, ligne = int(x), int(carte.lignes - 1 - rang)
                    if portee is None or distances.get((x, ligne), 9) <= portee:
                        effacees += 1
                    else:
                        exceptions.setdefault(calque, []).append([x, ligne, nom, numero])
            if not effacees:
                continue
            rgba = carte.tuile(gid).rgba
            ombre = est_ombre(rgba)
            reste = np.where(ombre, 0, rgba[..., 3])
            halo = halo_sur_ombre(rgba) if nom == "Glowing_Tree" else np.zeros_like(reste)
            tuiles[nom][str(numero)] = {
                "poses": effacees,
                "reste": "rien" if not reste.any() else "translucide" if est_translucide(reste) else "decoupe",
                "pixels": [v for debut, longueur, _ in plages(ombre) for v in (debut, longueur)],
            }
            if halo.any():
                tuiles[nom][str(numero)]["halo"] = [v for plage in plages(halo) for v in plage]
    return tuiles, exceptions


def texte_regle(tuiles, exceptions):
    conventions = {
        "usage": "ombres peintes sous les arbres et la corde à linge, à effacer à l'import : l'ombre dynamique les remplace, "
                 "de jour comme de nuit",
        "pixels": "à rendre transparents ; tuile de 48 x 48 lue ligne par ligne depuis le haut, avant retournement : "
                  "début, longueur, début, longueur...",
        "halo": "arbre lumineux : ici l'ombre est sous le halo. Remplacer le pixel par (255, 144, 0) à l'opacité donnée "
                "sur 255 : début, longueur, opacité...",
        "poses": "nombre de poses concernées sur la carte",
        "reste": "ce que devient la tuile : rien (à ne pas poser), decoupe (alpha clip, donc projette son ombre ; 2 pixels à "
                 "demi transparents au plus), translucide",
        "exceptions": "[x, ligne, tileset, id] par calque, ligne comptée depuis le bas : ces poses gardent la tuile "
                      "d'origine. Bord du voile de la Forêt Interdite et dessous d'un pont, pas des ombres d'arbre",
        "voile": "les tuiles PM_Shadows de ombres-ambiantes.json ne sont pas concernées",
    }

    def ligne(v):
        return json.dumps(v, ensure_ascii=False, separators=(",", ":"))

    def bloc(d, retrait):
        marge = " " * retrait
        return "{\n" + ",\n".join(f"{marge} {ligne(k)}: {v}" for k, v in d.items()) + f"\n{marge}}}"

    return bloc({"conventions": bloc({k: ligne(v) for k, v in conventions.items()}, 1),
                 "tuiles": bloc({n: bloc({i: ligne(t) for i, t in d.items()}, 2) for n, d in tuiles.items()}, 1),
                 "exceptions": bloc({c: ligne(p) for c, p in exceptions.items()}, 1)}, 0) + "\n"


class Arbres:
    def __init__(self, module, objets):
        self.carte = m.carte_du_portage(module, 1)()
        self.noms = {t.nom: t for t in self.carte.tilesets}
        self.objets = objets
        self._motifs = {}

    def motif(self, objet):
        """(silhouette opaque, silhouette des seules tuiles sans pixel à demi transparent)."""
        if objet["id"] not in self._motifs:
            opaque = np.zeros((objet["hauteur"] * m.T, objet["largeur"] * m.T), bool)
            decoupe = opaque.copy()
            for case in objet["tuiles"]:
                zone = np.s_[case["dy"] * m.T:(case["dy"] + 1) * m.T, case["dx"] * m.T:(case["dx"] + 1) * m.T]
                for nom in case["tuiles"]:
                    tileset, numero = nom.split(":")
                    alpha = self.carte.tuile(self.noms[tileset].premier + int(numero)).rgba[..., 3]
                    opaque[zone] |= alpha >= 128
                    if not ((alpha > 0) & (alpha < 255)).any():
                        decoupe[zone] |= alpha == 255
            self._motifs[objet["id"]] = opaque, decoupe
        return self._motifs[objet["id"]]

    def ombre_peinte(self, rect, tilesets):
        """Opacité cumulée des ombres peintes par ces tilesets, tous calques confondus."""
        x, l, w, h = rect
        lumiere = np.ones((h * m.T, w * m.T))
        for grille in self.carte.calques.values():
            for r in range(h):
                for c in range(w):
                    gid = grille[self.carte.lignes - l - h + r, x + c]
                    if gid and self.carte.tileset(gid).nom in tilesets:
                        rgba = self.carte.tuile(gid).rgba
                        zone = np.s_[r * m.T:(r + 1) * m.T, c * m.T:(c + 1) * m.T]
                        lumiere[zone] *= 1 - np.where(est_ombre(rgba), rgba[..., 3] / 255, 0)
        return 1 - lumiere

    def silhouettes(self, rect):
        """(ce que cachent les objets debout, leur ombre dynamique au sol) dans le rectangle."""
        x, l, w, h = rect
        marge = 8 * m.T  # un arbre de dix tuiles projette son ombre cinq tuiles plus loin
        objets, ombre = (np.zeros((h * m.T, w * m.T + marge), bool) for _ in range(2))
        for objet in self.objets:
            if objet["pose"] != "debout":
                continue
            silhouette = self.motif(objet)[0]
            for pose in objet["occurrences"]:
                gauche = (pose["x"] - x) * m.T + marge
                haut = (l + h - pose["ligne"] - 1 - objet["lignePieds"]) * m.T
                image = silhouette[:, ::-1] if pose.get("miroir") else silhouette
                for i in range(max(0, -haut), min(len(image), h * m.T - haut)):
                    # À la hauteur t au-dessus des pieds, l'ombre tombe t / 2 plus à droite, sur la même rangée.
                    pieds = (objet["lignePieds"] + 1) * m.T
                    colonnes = np.flatnonzero(image[i]) + gauche
                    for cible, decalage in ((objets, 0), (ombre, max(0, pieds - i) // 2)):
                        k = colonnes + decalage
                        cible[haut + i, k[(k >= 0) & (k < cible.shape[1])]] = True
        return objets[:, marge:], (ombre & ~objets)[:, marge:]


def etaler(depart, masque):
    """Partie de `masque` d'un seul tenant avec `depart`."""
    zone, taille = depart & masque, -1
    while zone.sum() != taille:
        taille = zone.sum()
        for _ in range(8):
            large = zone.copy()
            large[1:] |= zone[:-1]
            large[:-1] |= zone[1:]
            large[:, 1:] |= zone[:, :-1]
            large[:, :-1] |= zone[:, 1:]
            zone = large & masque
    return zone


def mesurer(arbres, objet):
    """Médianes sur douze arbres entiers de ce type au plus, loin des bords de la carte."""
    pieds = [c["dx"] for c in objet["tuiles"] if c["dy"] == objet["lignePieds"]]
    tilesets = {nom.split(":")[0] for c in objet["tuiles"] for nom in c["tuiles"]}
    mesures = []
    for pose in [p for p in objet["occurrences"] if not (p.get("miroir") or p.get("absentes"))][:12]:
        rect = (pose["x"] + min(pieds) - 3, pose["ligne"] - 2, max(pieds) - min(pieds) + 7, 6)
        if rect[0] < 0 or rect[1] < 0 or rect[0] + rect[2] > arbres.carte.colonnes or rect[1] + 6 > arbres.carte.lignes:
            continue
        opacite = arbres.ombre_peinte(rect, tilesets)
        depart = np.zeros(opacite.shape, bool)
        depart[2 * m.T:4 * m.T, 3 * m.T:-3 * m.T] = True
        tache = etaler(depart, opacite > 0)
        if not tache.any():
            continue
        _, dynamique = arbres.silhouettes(rect)
        ys, xs = np.nonzero(tache)
        mesures.append((tache.sum(), np.ptp(xs) + 1, np.ptp(ys) + 1, np.median(opacite[tache]),
                        (dynamique & tache).sum() / tache.sum()))
    opaque, decoupe = arbres.motif(objet)
    return (np.median(mesures, axis=0) if mesures else None), 1 - decoupe.sum() / opaque.sum()


def exemple(arbres, objet):
    """Rectangle autour de l'arbre le plus dégagé de ce type."""
    choix = []
    for pose in objet["occurrences"]:
        rect = (pose["x"] - 1, pose["ligne"] - 2, objet["largeur"] + objet["hauteur"] // 2 + 2, objet["hauteur"] + 3)
        dedans = rect[0] >= 0 and rect[1] >= 0 and rect[0] + rect[2] <= 200 and rect[1] + rect[3] <= 200
        if dedans and not pose.get("miroir"):
            haut = 200 - rect[1] - rect[3]
            zone = np.s_[haut:haut + rect[3], rect[0]:rect[0] + rect[2]]
            pleins = sum((g[zone] > 0).sum() for n, g in arbres.carte.calques.items() if not n.startswith("sol"))
            choix.append((int(pleins), rect))
    return min(choix)[1]


def planche(module, arbres, types):
    cartes = {f: m.carte_du_portage(module, f)() for _, f, _ in COLONNES}
    police = ImageFont.truetype("arial.ttf", 20)
    rangees = []
    for identifiant in types:
        rect = exemple(arbres, next(o for o in arbres.objets if o["id"] == identifiant))
        _, ombre = arbres.silhouettes(rect)
        images = []
        for _, facteur, dynamique in COLONNES:
            lumiere = np.where(ombre & dynamique, 0.48, 1)[..., None]
            image = m.srgb(m.lineaire(cartes[facteur].composer(rect).image) * lumiere)
            echelle = min(1, 480 / image.shape[1])
            images.append(Image.fromarray(image).resize((round(image.shape[1] * echelle), round(image.shape[0] * echelle)),
                                                        Image.Resampling.LANCZOS))
        rangees.append((identifiant, rect, images))
    hauteur = sum(images[0].height + 34 for _, _, images in rangees) + 34
    sortie = Image.new("RGB", (490 * len(COLONNES), hauteur), (32, 32, 36))
    dessin = ImageDraw.Draw(sortie)
    for i, (titre, _, _) in enumerate(COLONNES):
        dessin.text((490 * i + 6, 6), titre, font=police, fill=(255, 255, 255))
    y = 34
    for identifiant, rect, images in rangees:
        dessin.text((6, y + 4), f"{identifiant}, rectangle {' '.join(map(str, rect))}", font=police, fill=(190, 190, 200))
        for i, image in enumerate(images):
            sortie.paste(image, (490 * i, y + 30))
        y += images[0].height + 34
    return sortie


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--regle", action="store_true", help="écrit ombres-peintes.json et s'arrête")
    options = p.parse_args()
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    module, _ = m.charger_reference(ICI.parent / "reference")
    objets = lire_objets()
    if options.regle:
        tuiles, exceptions = etablir_regle(module, objets)
        (m.TUILES / "ombres-peintes.json").write_text(texte_regle(tuiles, exceptions), encoding="utf-8", newline="\n")
        print(sum(len(d) for d in tuiles.values()), "types de tuile,",
              sum(t["poses"] for d in tuiles.values() for t in d.values()), "poses à effacer,",
              sum(map(len, exceptions.values())), "poses intactes")
        return
    arbres = Arbres(module, objets)
    print("type | posés | aire px | largeur x hauteur px | opacité | recouvert par l'ombre dynamique | arbre sans ombre")
    for objet in objets:
        if objet["id"] not in TYPES:
            continue
        mesure, sans_ombre = mesurer(arbres, objet)
        detail = "aucune ombre peinte" if mesure is None else (
            f"{mesure[0]:.0f} | {mesure[1]:.0f} x {mesure[2]:.0f} | {mesure[3]:.2f} | {mesure[4]:.0%}")
        print(f"{objet['id']} | {len(objet['occurrences'])} | {detail} | {sans_ombre:.0%}")
    chemin = ICI / "sortie/ombres-arbres.png"
    chemin.parent.mkdir(parents=True, exist_ok=True)
    planche(module, arbres, PLANCHE).save(chemin)
    print(chemin)


if __name__ == "__main__":
    main()

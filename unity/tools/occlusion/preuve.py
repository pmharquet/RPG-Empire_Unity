"""Prouve que le décor cache les personnages aux mêmes pixels que dans le jeu Java.

    python preuve.py <dossier> x L largeur hauteur [--image] [--sans-avance]

Référence : MapManager.java peint sol, mur, deco-1 et deco-2, puis les personnages, puis deco-3 et toit.
Modèle : le maillage produit par Domain/Relief, trié par le tampon de profondeur après l'avance de DepthOrder.
Pour chaque position des pieds, au pas d'une demi-tuile, et chaque pixel de la boîte qui contient tous les
sprites, tout pixel d'un calque du dessous doit être derrière le personnage, tout pixel d'un calque du dessus devant.
Le voile de forêt vient d'ombres-ambiantes.json, au niveau DepthOrder.TileLevel(calque, true). Les ombres portées
peintes sont retirées des deux côtés : le soleil les remplace.

--image : compare en plus l'image finale, avec le vrai sprite du joueur et la transparence.
--sans-avance : même calcul avec la profondeur réelle seule, sans DepthOffsets ni CharacterOffset.
"""
import json
import sys
from pathlib import Path

import numpy as np

import collisions
from maillage import Maillage
from sources import RPG, T, Carte, Images, calques_java, lire_json, orienter
from sprites import AVANCE_MAX, boite, joueur

BLOC = 20
CENTRES = (np.arange(T, dtype=np.float32) + np.float32(0.5)) / np.float32(T)
U, V = np.meshgrid(CENTRES, CENTRES)  # [ligne depuis le bas, colonne]
F = np.float32


def interpoler(coins):
    """Valeurs [n, 4] aux coins bas gauche, haut gauche, haut droit, bas droit -> [n, 48, 48], par triangles."""
    bg, hg, hd, bd = (coins[:, i, None, None].astype(F) for i in range(4))
    return np.where(V >= U, bg + V * (hg - bg) + U * (hd - hg), bg + U * (bd - bg) + V * (hd - bd))


class Scene:
    """Outils communs à toutes les zones."""

    def __init__(self, dossier):
        self.maillage = Maillage(dossier)
        self.carte = Carte()
        self.images = Images(self.carte)
        self.dessous, self.dessus = calques_java()
        entree = json.loads((Path(dossier) / "entree.json").read_text(encoding="utf-8"))
        self.ombres = {(entree["tilesets"][d["tileset"]], d["id"])
                       for d in entree["definitions"] if d["kind"] == "shadow"}
        ombres = lire_json(RPG + "Data/tiles/ombres-ambiantes.json")
        self.alphas = {int(i): np.repeat(np.array(o["alphas"][::2], np.uint8), o["alphas"][1::2]).reshape(T, T)
                       for i, o in ombres["opacites"].items()}
        calques = self.dessous + self.dessus
        self.voile = {(calques.index(nom), x + n, L): (i, sens) for nom, plages in ombres["voile"].items()
                      for x, L, longueur, i, sens in plages for n in range(longueur)}

    def pile(self, x, L):
        """Tuiles du Java dans une case, du fond vers l'avant : (rang du calque, tileset, id, gid)."""
        for rang, nom in enumerate(self.dessous + self.dessus):
            gid = self.carte.calques[nom][(self.carte.h - 1 - L) * self.carte.l + x]
            trouve = self.carte.resoudre(gid)
            if trouve:
                yield rang, trouve[0], trouve[1], gid


class Zone:
    """Pixels d'un rectangle de cases, ligne 0 en bas : profondeur, couleur et présence de chaque calque."""

    def __init__(self, scene, x, L, l, h, avec_avance=True):
        x1, L1 = min(x + l, 200), min(L + h, 200)
        self.x, self.L = max(x, 0), max(L, 0)
        self.l, self.h = x1 - self.x, L1 - self.L
        self.scene, self.erreurs, self.fonds = scene, [], None
        forme = (12, self.h * T, self.l * T)
        self.profondeur = np.full(forme, np.nan, F)
        self.couleur = np.zeros(forme + (4,), np.uint8)
        self.visible = np.zeros(forme, bool)  # toutes frames réunies
        self.melange = np.zeros(forme, bool)
        self.voile = np.zeros(forme[1:], bool)
        self.nb_dessous = len(scene.dessous)
        quads = scene.maillage.zone(self.x, self.L, self.l, self.h)
        for case in ((a, b) for b in range(self.L, L1) for a in range(self.x, x1)):
            self.remplir(case, quads.get(case, []), avec_avance)
        self.resumer()

    def remplir(self, case, quads, avec_avance):
        images = self.scene.images
        ici = (slice((case[1] - self.L) * T, (case[1] - self.L + 1) * T),
               slice((case[0] - self.x) * T, (case[0] - self.x + 1) * T))
        attendues, voiles = [], []
        for rang, ts, i, gid in self.scene.pile(*case):
            pixels = orienter(images.frames_de(ts, i), gid)[:, ::-1]
            if (ts.nom, i) in self.scene.ombres:
                if (rang, *case) in self.scene.voile:
                    voiles.append((rang, pixels))
                continue
            if (pixels[..., 3] == 255).all():
                attendues.clear()  # cache toute la pile : rien n'est visible dessous
                voiles.clear()
            attendues.append((rang, ts, i, pixels))
        for rang, pixels in voiles:
            self.poser_voile(case, ici, rang, pixels)
        if len(quads) != len(attendues):
            self.erreurs.append(f"case {case} : {len(quads)} quads pour {len(attendues)} tuiles visibles")
            return
        if not quads:
            return
        coins = np.stack([q["coins"] for q in quads])
        y, z = coins[..., 1], coins[..., 2]
        if avec_avance:
            y, z = y + coins[..., 3], z - coins[..., 3]
        ecran = np.array([case[1], case[1] + 1, case[1] + 1, case[1]], F)
        if (coins[..., 0] != np.array([0, 0, 1, 1]) + case[0]).any() or (y + z != ecran).any():
            self.erreurs.append(f"case {case} : quad déplacé à l'écran")
        profondeurs = interpoler(z - y)
        # Chaque quad est reconnu à son image, puis comparé au calque d'où elle vient, sans se fier à son ordre.
        restants = list(range(len(quads)))
        for rang, ts, i, pixels in attendues:
            candidats = [k for k in restants if self.nom(quads[k]) == (ts.nom, i)
                         and np.array_equal(self.texture(quads[k], ts, i), pixels)]
            if not candidats:
                self.erreurs.append(f"case {case} : {ts.nom}:{i} absente ou mal orientée")
                continue
            # Deux tuiles identiques superposées : la plus profonde d'abord.
            k = max(candidats, key=lambda n: float(profondeurs[n].mean()))
            restants.remove(k)
            self.profondeur[rang][ici] = profondeurs[k]
            self.couleur[rang][ici] = pixels[0]
            self.visible[rang][ici] = pixels[..., 3].any(0)
            self.melange[rang][ici] = bool(quads[k]["melange"])

    def poser_voile(self, case, ici, rang, pixels):
        """Tuile de voile lue dans ombres-ambiantes.json, comparée à celle de la carte."""
        i, sens = self.scene.voile[(rang, *case)]
        attendu = np.zeros_like(pixels)
        attendu[..., 3] = orienter(self.scene.alphas[i][..., None], sens << 28)[::-1, :, 0]
        if not np.array_equal(attendu[..., 3], pixels[..., 3]) or pixels[pixels[..., 3] > 0][:, :3].any():
            self.erreurs.append(f"case {case} : voile différent de la carte")
        ordre = self.scene.maillage.ordre
        ecran = (np.arange(T, dtype=F) + F(0.5))[:, None] / F(T) + F(case[1])
        self.profondeur[rang][ici] = ecran - F(2 * (ordre["dessus"] + rang * ordre["pas"]))
        self.couleur[rang][ici] = attendu[0]
        self.visible[rang][ici] = pixels[..., 3].any(0)
        self.melange[rang][ici] = True
        self.voile[ici] |= pixels[..., 3].any(0)

    def nom(self, quad):
        return self.scene.carte.tilesets[quad["tileset"]].nom, int(quad["id"])

    def texture(self, quad, ts, i):
        """Image de la tuile lue par les coordonnées de texture du quad, ligne 0 en bas."""
        bg, hg, hd, bd = quad["coins"][:, 4:6]
        uv = bg + U[..., None] * (bd - bg) + V[..., None] * (hg - bg)
        colonne = np.floor(uv[..., 0] * T).astype(int)
        ligne = T - 1 - np.floor(uv[..., 1] * T).astype(int)
        return self.scene.images.frames_de(ts, i)[:, ligne, colonne]

    def resumer(self):
        n = self.nb_dessous
        self.devant_dessous = np.where(self.visible[:n], self.profondeur[:n], np.inf).min(0)
        self.fond_dessus = np.where(self.visible[n:], self.profondeur[n:], -np.inf).max(0)

    def fenetre(self, demi, b):
        """Tranches de la boîte b = [gauche, droite, sous, dessus] autour des pieds, coupée au bord de la zone."""
        px, pL = demi[0] * T // 2 - self.x * T, demi[1] * T // 2 - self.L * T
        bas, gauche = max(pL + b[2], 0), max(px + b[0], 0)
        haut, droite = min(pL + b[3], self.h * T), min(px + b[1], self.l * T)
        t = (np.arange(bas, haut) - pL + 0.5).astype(F) / F(T)
        return (slice(bas, haut), slice(gauche, droite)), t, (bas - pL - b[2], gauche - px - b[0])


def profondeur_personnage(ligne, sol, avance, t, plie, calque):
    """z − y d'un sprite à t tuiles des pieds : vertical, ou rabattu au sol sous les pieds (SpriteQuadLayout)."""
    ligne, sol, avance, calque = F(ligne), F(sol), F(avance), F(calque)
    dessus = np.maximum(t, F(0)) if plie else t
    y = sol + dessus + calque + avance
    z = ligne - sol + (t - dessus) - calque - avance
    return z - y


def comparer(zone, demi, b, avec_avance=True):
    """Pixels faux [dessous, dessus] et marges, pour le sprite le plus au fond et le plus en avant possibles."""
    ici, t, _ = zone.fenetre(demi, b)
    m = zone.scene.maillage
    sol = m.sol[demi[1], demi[0]]
    avance = m.avance[demi[1], demi[0]] if avec_avance else 0
    fond = profondeur_personnage(demi[1] / 2, sol, avance, t, False, 0)[:, None]
    avant = profondeur_personnage(demi[1] / 2, sol, avance, t, True, AVANCE_MAX)[:, None]
    ecart_dessous = zone.devant_dessous[ici] - np.maximum(fond, avant)
    ecart_dessus = np.minimum(fond, avant) - zone.fond_dessus[ici]
    return (int((ecart_dessous <= 0).sum()), int((ecart_dessus <= 0).sum()),
            float(ecart_dessous.min()) / 2, float(ecart_dessus.min()) / 2)


def melanger(fond, pixels, ou):
    a = np.where(ou, pixels[..., 3], 0)[..., None].astype(F) / F(255)
    return pixels[..., :3].astype(F) * a + fond * (F(1) - a)


def peindre_fonds(zone):
    """Ce qui ne dépend pas du personnage : calques du dessous selon le Java, surfaces découpées selon le modèle."""
    forme = zone.couleur.shape[1:3]
    java, modele, z = np.zeros(forme + (3,), F), np.zeros(forme + (3,), F), np.full(forme, np.inf, F)
    for rang in range(12):
        couleur = zone.couleur[rang]
        if rang < zone.nb_dessous:
            java = melanger(java, couleur, True)
        passe = ~zone.melange[rang] & (couleur[..., 3] >= 128) & (zone.profondeur[rang] <= z)
        z = np.where(passe, zone.profondeur[rang], z)
        modele = np.where(passe[..., None], couleur[..., :3], modele)
    return java, modele, z


def comparer_images(zone, demi, sprite, b, avec_avance=True):
    """Pixels différents entre l'image du Java et celle du modèle, sprite opaque du joueur compris."""
    if zone.fonds is None:
        zone.fonds = peindre_fonds(zone)
    ici, t, (dL, dx) = zone.fenetre(demi, b)
    java, modele, z = (fond[ici] for fond in zone.fonds)
    perso = sprite[dL:dL + java.shape[0], dx:dx + java.shape[1]]
    java = np.where(perso[..., 3:] > 0, perso[..., :3], java)

    # Carte graphique : après les surfaces découpées, le personnage, puis les transparences par calque.
    m = zone.scene.maillage
    avance = m.avance[demi[1], demi[0]] if avec_avance else 0
    d = profondeur_personnage(demi[1] / 2, m.sol[demi[1], demi[0]], avance, t, True, 8 / 512)[:, None]
    passe = (perso[..., 3] > 0) & (d <= z)
    z = np.where(passe, d, z)
    modele = np.where(passe[..., None], perso[..., :3], modele)
    for rang in range(12):
        if zone.visible[rang][ici].any():
            couleur, melange = zone.couleur[rang][ici], zone.melange[rang][ici]
            if rang >= zone.nb_dessous:
                java = melanger(java, couleur, True)
            if melange.any():
                modele = melanger(modele, couleur, melange & (zone.profondeur[rang][ici] <= z))
    return int((java != modele).any(-1).sum())


def zones(scene, x, L, l, h, b, avec_avance=True):
    """Découpe en blocs, chacun avec la marge que les sprites peuvent recouvrir."""
    gauche, droite, sous, dessus = (int(np.floor(b[0] / T)), int(np.ceil(b[1] / T)),
                                    int(np.floor(b[2] / T)), int(np.ceil(b[3] / T)))
    for L0 in range(L, L + h, BLOC):
        for x0 in range(x, x + l, BLOC):
            l0, h0 = min(BLOC, x + l - x0), min(BLOC, L + h - L0)
            yield (x0, L0, l0, h0), Zone(scene, x0 + gauche, L0 + sous, l0 + droite - gauche + 1,
                                         h0 + dessus - sous + 1, avec_avance)


def main(arguments):
    options = {a for a in arguments if a.startswith("--")}
    dossier, *zone_demandee = [a for a in arguments if a not in options]
    x, L, l, h = map(int, zone_demandee)
    avec_avance = "--sans-avance" not in options
    scene = Scene(dossier)
    b, sprite = boite(), joueur() if "--image" in options else None
    positions = libres = fausses = pixels = faux_dessous = faux_dessus = sous_voile = images_fausses = pixels_image = 0
    marges, erreurs, pires = [np.inf, np.inf], [], []
    for (x0, L0, l0, h0), zone in zones(scene, x, L, l, h, b, avec_avance):
        erreurs += zone.erreurs
        libre = {tuple(p) for p in collisions.praticables(x0, L0, l0, h0).tolist()}
        for demi in ((a, c) for c in range(2 * L0, 2 * (L0 + h0)) for a in range(2 * x0, 2 * (x0 + l0))):
            dessous, dessus, m0, m1 = comparer(zone, demi, b, avec_avance)
            ici = zone.fenetre(demi, b)[0]
            positions += 1
            libres += demi in libre
            pixels += (ici[0].stop - ici[0].start) * (ici[1].stop - ici[1].start)
            faux_dessous, faux_dessus = faux_dessous + dessous, faux_dessus + dessus
            marges = [min(marges[0], m0), min(marges[1], m1)]
            sous_voile += demi in libre and bool(zone.voile[ici].any())
            image = comparer_images(zone, demi, sprite, b, avec_avance) if sprite is not None and demi in libre else 0
            images_fausses, pixels_image = images_fausses + (image > 0), pixels_image + image
            if dessous + dessus:
                fausses += demi in libre
                pires.append((dessous + dessus, demi[0] / 2, demi[1] / 2))
        del zone  # sinon deux zones en mémoire pendant la construction de la suivante
    print(f"zone x {x}-{x + l - 1}, L {L}-{L + h - 1}, boîte de sprite {b} px")
    print(f"{positions} positions au pas d'une demi-tuile, dont {libres} praticables ; {pixels} pixels comparés")
    print(f"maillage : {len(erreurs)} erreur(s) {erreurs[:5]}")
    print(f"pixels faux : {faux_dessous} sous le personnage, {faux_dessus} devant ; "
          f"{fausses} positions praticables touchées ; pires {sorted(pires, reverse=True)[:5]}")
    print(f"marge minimale : {marges[0]:.4f} tuile au-dessus du décor du dessous, {marges[1]:.4f} sous celui du dessus")
    if sprite is not None:
        print(f"image finale : {pixels_image} pixels différents, {images_fausses} positions praticables touchées")
    print(f"voile de forêt : {sous_voile} positions praticables recouvertes")
    return int(bool(erreurs or faux_dessous or faux_dessus or pixels_image))


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:]))

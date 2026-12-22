"""Ordre des personnages entre eux, calculé en simple précision comme la carte graphique.

    python personnages.py <dossier>

Pour chaque position praticable de toute la carte, un second personnage est posé 1 à 63 px plus haut (pieds plus
loin de la caméra), dans la même colonne et une tuile de chaque côté, à la vraie hauteur de sol de chacun : le
premier doit être devant sur toutes les lignes communes, rabats compris. Puis les cas à égalité : même ligne de
pieds, avec et sans départage, et calques superposés d'un même sprite.
"""
import sys
from pathlib import Path

import numpy as np

import collisions
from sources import T
from sprites import boite

F = np.float32
CALQUES = (8 + np.arange(7)) / 512  # SpriteQuadLayout : (rang + FirstLayer) × LayerSpacing
ECARTS = np.arange(1, 64)
DEPARTAGE_MIN, DEPARTAGE_MAX = 1 / 2048, 1 / 96  # en tuiles ; un pixel de carte vaut 1/48


def constante(y0, z0, y, z, biais):
    """Avance unique pour tout le sprite : 2 − hauteur du sol."""
    avance = F(2) - y0 + biais
    return (z - avance) - (y + avance)


def shader(y0, z0, y, z, biais):
    """RpgGetDepthPosition de RpgCharacter.shader : niveau 2 + hauteur affichée au-dessus des pieds."""
    au_dessus = np.round(((y - y0) + (z - z0)) * F(1024)) / F(1024)
    return (y0 + z0 - F(2) - biais) - (F(2) + au_dessus + biais)


def profondeurs(ligne, sol, calque, formule, dessous, dessus, t, plat=False, biais=0.0):
    """Profondeur z − y à t tuiles des pieds. ligne et sol : [n] ; t : [n, k] ; résultat [n, k]."""
    y0, z0 = F(sol)[:, None], (F(ligne) - F(sol))[:, None]
    calque, dessous, dessus = F(calque), F(dessous), F(dessus)
    haut_local = (calque, -calque + dessus) if plat else (calque + dessus, -calque)
    # Trois rangées de sommets : bas du rabat, pieds, haut (SpriteQuadLayout.GetPosition).
    bas, pieds, haut = (formule(y0, z0, y0 + y_local, z0 + z_local, F(biais))
                        for y_local, z_local in ((calque, -calque - dessous), (calque, -calque), haut_local))
    part = np.where(t < 0, t / dessous + F(1), t / dessus).astype(F)
    return np.where(t < 0, bas + part * (pieds - bas), pieds + part * (haut - pieds))


def comparer_paires(cas, formule, dessous, dessus, lignes, biais_b=0.0):
    """Paires où A, aux pieds plus bas, n'est pas strictement devant B partout ; et marge en tuiles."""
    faux, marge = 0, np.inf
    for bloc in np.array_split(cas, max(1, len(cas) // 5000)):
        tA = np.broadcast_to(lignes, (len(bloc), len(lignes)))
        tB = tA - ((bloc[:, 1] - bloc[:, 0]) / T)[:, None]
        # Pire cas : calque le plus au fond de A contre calque le plus en avant de B.
        a = np.maximum(*(profondeurs(bloc[:, 0] / T, bloc[:, 2], c, formule, dessous, dessus, tA)
                         for c in CALQUES[[0, -1]]))
        b = np.minimum(*(profondeurs(bloc[:, 1] / T, bloc[:, 3], c, formule, dessous, dessus, tB, biais=biais_b)
                         for c in CALQUES[[0, -1]]))
        ecart = np.where(tB >= -dessous, b - a, np.inf)
        faux += int((ecart <= 0).any(1).sum())
        marge = min(marge, float(ecart.min()) / 2)
    return faux, marge


def main(dossier):
    sol = np.fromfile(Path(dossier) / "sol.bin", "<f4").reshape(200 * T + 1, 401)
    demis = collisions.praticables(0, 0, 200, 200)
    b = boite()
    dessous, dessus = -b[2] / T, b[3] / T
    lignes = (np.arange(b[2], b[3]) + 0.5) / T  # hauteur d'écran depuis les pieds de A
    # Deux paires de mêmes lignes et hauteurs donnent le même calcul : on ne garde que les cas distincts.
    cas = []
    for cote in (-2, 0, 2):
        x = np.clip(demis[:, 0] + cote, 0, 400)
        pL = demis[:, 1] * T // 2
        for k in ECARTS:
            haut = np.minimum(pL + k, 200 * T)
            cas.append(np.unique(np.stack([pL, haut, sol[pL, demis[:, 0]], sol[haut, x]], 1), axis=0))
    cas = np.unique(np.concatenate(cas), axis=0)
    cas = cas[cas[:, 1] > cas[:, 0]]
    print(f"{len(demis)} positions praticables, {len(demis) * 3 * len(ECARTS)} paires, {len(cas)} cas distincts, "
          f"hauteurs {cas[:, 2].min():g} à {cas[:, 2].max():g}, dont {int((cas[:, 2] != cas[:, 3]).sum())} à "
          f"hauteurs différentes")
    for formule in (constante, shader):
        faux, marge = comparer_paires(cas, formule, dessous, dessus, lignes)
        print(f"avance {formule.__name__} : {faux} paires mal triées ou à égalité, marge {marge:.5f} tuile")
    faux_biais, marge = comparer_paires(cas, shader, dessous, dessus, lignes, DEPARTAGE_MAX)
    print(f"    avec un départage de {DEPARTAGE_MAX:.5f} en faveur du plus lointain : {faux_biais}, marge {marge:.5f}")

    # Cas à égalité : au pixel près en L, là où les personnages se posent.
    pL = (demis[:, 1:] * T // 2 + np.arange(0, 24, 5)).ravel()
    x = np.repeat(demis[:, 0], 5)
    meme = np.unique(np.stack([pL, sol[pL, x], sol[pL, np.minimum(x + 2, 400)]], 1), axis=0)
    t = np.broadcast_to(lignes, (len(meme), len(lignes)))

    def signes(biais):
        d = [profondeurs(meme[:, 0] / T, meme[:, i], CALQUES[0], shader, dessous, dessus, t, biais=v)
             for i, v in ((1, 0.0), (2, biais))]
        return np.sign(d[0] - d[1])

    s = signes(0.0)
    egaux, stables = (s == 0).all(1), (s > 0).all(1) | (s < 0).all(1)
    print(f"même ligne de pieds, {len(meme)} cas : {int(egaux.sum())} à égalité exacte, {int(stables.sum())} tranchés "
          f"par l'arrondi, {int((~egaux & ~stables).sum())} où l'ordre change d'une ligne à l'autre")
    rates = int((signes(DEPARTAGE_MIN) <= 0).any(1).sum())
    print(f"    avec un départage de {DEPARTAGE_MIN:.5f} : {rates} cas mal triés")

    seuls = np.unique(meme[:, :2], axis=0)
    t = np.broadcast_to(lignes, (len(seuls), len(lignes)))
    perces = np.zeros(len(seuls), bool)
    for premier_plat in (False, True):
        piles = [profondeurs(seuls[:, 0] / T, seuls[:, 1], c, shader, dessous, dessus, t, premier_plat and n == 0)
                 for n, c in enumerate(CALQUES)]
        # Le calque du dessus, dessiné après, passe s'il n'est pas plus loin (LEqual).
        perce = np.any([devant > fond for fond, devant in zip(piles, piles[1:])], 0).any(1)
        print(f"calques d'un même sprite, {'premier à plat' if premier_plat else 'tous debout'}, {len(seuls)} cas : "
              f"{int(perce.sum())} où un calque du dessous perce")
        if not premier_plat:  # à plat : l'herbe de soin seule, dont les 12 emplacements sont hors de ces cas
            perces |= perce
    return int(faux > 0 or faux_biais > 0 or rates > 0 or perces.any())


if __name__ == "__main__":
    sys.exit(main(sys.argv[1]))

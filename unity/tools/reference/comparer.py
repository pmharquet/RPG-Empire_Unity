"""Compare une capture Unity à la vérité terrain 2D, au pixel.

La référence est recomposée depuis la carte : passer le même rectangle et les mêmes
exclusions que la scène capturée : pour Unity, ombres-portees et ombres-peintes. La capture fait 48 px par tuile (ou un multiple entier).

  python comparer.py capture.png --rect 166 58 20 11.25 --sans ombres-portees --sans ombres-peintes
  python comparer.py jour.png --ombres --neutre neutre.png --rect 166 58 20 11.25 --sans ombres-portees --sans ombres-peintes

Le décalage et le gain globaux sont estimés puis compensés, pour que l'écart restant soit
local ; ils font malgré tout échouer la comparaison au-delà de --decalage-max / --gain-max.
Les pixels animés sont ignorés (--sans-masque pour une capture figée sur la première frame).
Personnages : --personnages les ajoute à la référence comme les dessine le Java, à leur position de
départ. Pour une capture Unity, --portage y ajoute ce que le portage change exprès : personnages triés
par profondeur (BUG-22) et ombre ronde sous leurs pieds (CHOIX-03). zones.py donne les commandes par zone.
Ceux qui ont bougé s'écartent avec --exclure X L W H.

Les pixels où une tuile semi-transparente se mélange à son fond ont 3 niveaux de tolérance de plus : Unity
mélange en linéaire, le Java en sRGB. Le rapport compte ceux qui en profitent.

Capture avec soleil : --ombres admet la couleur de référence, sa version à l'ombre (x 0,48 en
linéaire) et une transition de 2 px au plus. Le gain est alors exprimé en lumière linéaire.
Une ombre peinte oubliée dans Unity a presque la couleur d'une ombre du soleil : --ombres exige
donc --neutre, la même scène sans soleil ni ombres dynamiques, comparée au pixel comme sans --ombres.
Les sources allumées le jour (torches, feux, lave) ajoutent leur lumière, lue dans lights.json : de leur
couleur, et pas plus que leur intensité à cette distance.
Une ombre du soleil nette mais mal placée n'est pas détectée.

Codes de sortie : 0 conforme, 1 écart au-delà d'un seuil, 2 entrée invalide.
"""
import argparse
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

import ombres
from carte import AUCUN, SORTIE, Carte, ErreurReference, ajouter_options_carte

# Seuils du portage, lus aussi par unity/tools/captures/valider.py : même image, même verdict.
TOLERANCE = 3         # écart par canal, sur 255, en lumière neutre
# Une tuile semi-transparente se mélange en sRGB dans le Java, en linéaire dans Unity, qui ne fait qu'approcher le
# même résultat (docs/rendu.md, « Mélange ajusté à l'import ») : jusqu'à 6 niveaux d'écart là, et là seulement.
MARGE_MELANGE = 3     # s'ajoute à TOLERANCE
TOLERANCE_SOLEIL = 8  # idem pour l'image au soleil, dont la couleur passe par l'ombre et sa transition
GAIN_MAX = 0.02
SEUIL, SEUIL_TUILE = 0.001, 0.05


def charger_capture(chemin, taille):
    with Image.open(chemin) as im:
        px = np.asarray(im.convert("RGB"))
    h, w = taille
    k = px.shape[1] // w
    if k < 1 or px.shape[:2] != (h * k, w * k):
        raise ErreurReference(f"capture {px.shape[1]}x{px.shape[0]}, attendu {w}x{h} ou un multiple entier")
    return px[k // 2::k, k // 2::k]


def recouvrement(taille, dx, dy):
    """Tranches (référence, capture) telles que capture[y+dy, x+dx] corresponde à référence[y, x]."""
    h, w = taille
    ref = np.s_[max(0, -dy):h - max(0, dy), max(0, -dx):w - max(0, dx)]
    cap = np.s_[max(0, dy):h - max(0, -dy), max(0, dx):w - max(0, -dx)]
    return ref, cap


def estimer_decalage(ref, cap, valide, rayon, echantillon=20000):
    """Translation entière maximisant la corrélation normalisée, insensible au gain."""
    h, w = valide.shape
    rayon = min(rayon, (min(h, w) - 1) // 4)
    if rayon <= 0:
        return 0, 0
    points = np.flatnonzero(valide[rayon:h - rayon, rayon:w - rayon])
    if points.size == 0:
        return 0, 0
    points = np.random.default_rng(0).choice(points, min(echantillon, points.size), replace=False)
    ys, xs = np.divmod(points, w - 2 * rayon)
    position = (ys + rayon) * w + xs + rayon
    r = ref.sum(axis=2, dtype=np.float32).ravel()[position]
    gris = cap.sum(axis=2, dtype=np.float32).ravel()
    r -= r.mean()
    # Du plus petit décalage au plus grand : à score égal, le plus petit gagne.
    candidats = sorted(((dx, dy) for dx in range(-rayon, rayon + 1) for dy in range(-rayon, rayon + 1)),
                       key=lambda d: (abs(d[0]) + abs(d[1]), d))
    meilleur, score = (0, 0), -np.inf
    for dx, dy in candidats:
        c = gris[position + dy * w + dx]
        c -= c.mean()
        norme = float(np.linalg.norm(r) * np.linalg.norm(c))
        s = float(r @ c) / norme if norme else 0.0
        if s > score + 1e-6:
            meilleur, score = (dx, dy), s
    return meilleur


def estimer_gain(ref, cap, valide):
    """Gain RVB (capture / référence) : médiane, puis moindres carrés sur les pixels cohérents."""
    gains = []
    for k in range(3):
        r, c = ref[..., k][valide].astype(np.float64), cap[..., k][valide].astype(np.float64)
        utiles = (r >= 32) & (c < 255)
        r, c = r[utiles], c[utiles]
        if r.size < 100:
            gains.append(1.0)
            continue
        g = float(np.median(c / r))
        ok = np.abs(c - g * r) <= 3
        gains.append(float((r[ok] @ c[ok]) / (r[ok] @ r[ok])) if ok.any() else g)
    return np.array(gains)


def comparer(carte, rect, capture, calques=None, sans=(), personnages=False, tolerance=TOLERANCE, rayon=8, masquer=True,
             exclure=(), seuil=SEUIL, seuil_tuile=SEUIL_TUILE, decalage_max=0, gain_max=GAIN_MAX, avec_ombres=False,
             facteur=ombres.FACTEUR, bande=ombres.BANDE, neutre=None, comp=None, portage=False,
             tolerance_soleil=TOLERANCE_SOLEIL, sources=ombres.SOURCES):
    """Renvoie (rapport sérialisable, image de différence). Avec ombres, `neutre` est la capture sans
    soleil, obligatoire : son rapport est dans rapport["neutre"], sa différence à gauche de l'image."""
    if avec_ombres and neutre is None:
        raise ErreurReference("--ombres exige --neutre : sans elle, une ombre peinte oubliée passerait pour le soleil")
    comp = comp or carte.composer(rect, calques, sans, personnages=personnages, portage=portage)
    ref, taille = comp.image, comp.image.shape[:2]
    cap = charger_capture(capture, taille)
    gauche, haut, _, _ = carte.rect_pixels(rect)
    valide = ~(comp.animee | comp.indecis) if masquer else ~comp.indecis
    for e in exclure:
        x, y, w, h = carte.rect_pixels(e)
        valide[max(0, y - haut):max(0, y - haut + h), max(0, x - gauche):max(0, x - gauche + w)] = False
    if not valide.any():
        raise ErreurReference("aucun pixel à comparer : tout est masqué")

    dx, dy = estimer_decalage(ref, cap, valide, rayon)
    zr, zc = recouvrement(taille, dx, dy)
    compare = np.zeros(taille, bool)
    compare[zr] = valide[zr]
    delta, faux, classes = np.zeros(taille, np.float32), np.zeros(taille, bool), {}
    if avec_ombres:
        gain = ombres.estimer_gain(ref[zr], cap[zc], valide[zr], facteur)
        lueur = tuple(v[zr] for v in ombres.lueur_des_sources(rect, taille, sources)) if sources else None
        faux[zr], delta[zr], locales = ombres.classer(ref[zr], cap[zc], compare[zr], gain, tolerance_soleil, facteur, bande, lueur)
        for nom, masque in locales.items():
            classes[nom] = np.zeros(taille, bool)
            classes[nom][zr] = masque
    else:
        gain = estimer_gain(ref[zr], cap[zc], valide[zr])
        # Arrondi : la capture est en valeurs entières, un écart de 3 ne doit pas devenir 3,0003.
        prevu = np.rint(np.clip(ref[zr] * gain.astype(np.float32), 0, 255))
        # Ramené à l'échelle de la référence, sinon une capture sombre masquerait ses erreurs. Pas quand le gain est
        # admis : à 0,985, un écart de 3 deviendrait 3,05 et compterait comme faux.
        echelle = np.where(np.abs(gain - 1) <= GAIN_MAX, 1, np.clip(gain, 0.05, 1)).astype(np.float32)
        delta[zr] = (np.abs(cap[zc] - prevu) / echelle).max(axis=2)
        faux = compare & (delta > tolerance + MARGE_MELANGE * comp.melange)
        admis = int((compare & (delta > tolerance) & ~faux).sum())

    # Chaque pixel relève du voile posé dessus, sinon du calque opaque visible.
    n = len(carte.couches)
    etiquettes = np.where(comp.voile != AUCUN, comp.voile + n, np.minimum(comp.proprio, 2 * n)).astype(np.uint8)
    presents, compares, ecarts = (np.bincount(e, minlength=2 * n + 1)
                                  for e in (etiquettes.ravel(), etiquettes[compare], etiquettes[faux]))

    def stats(c, e):
        return {"compares": int(c), "ecarts": int(e), "taux": float(e / c) if c else 0.0}

    libelles = carte.couches + [f"{nom} (voile)" for nom in carte.couches]
    par_calque = {libelles[i + d]: stats(compares[i + d], ecarts[i + d])
                  for i in range(n) for d in (0, n) if presents[i + d]}

    t = carte.t
    ys, xs = np.nonzero(faux)
    cles, nombres = np.unique((ys + haut) // t * carte.colonnes + (xs + gauche) // t, return_counts=True)
    pires = []
    for i in np.argsort(-nombres, kind="stable"):
        rang, col = divmod(int(cles[i]), carte.colonnes)
        ligne = carte.lignes - 1 - rang
        pires.append({"col": col, "ligne": ligne, "taux": int(nombres[i]) / t ** 2, "pile": carte.pile(col, ligne)})

    total = stats(compares.sum(), ecarts.sum())
    echecs = []
    if total["taux"] > seuil:
        echecs.append(f"taux global {total['taux']:.3%} > {seuil:.3%}")
    mauvaises = sum(p["taux"] > seuil_tuile for p in pires)
    if mauvaises:
        echecs.append(f"{mauvaises} tuile(s) au-dessus de {seuil_tuile:.1%} d'écart")
    if max(abs(dx), abs(dy)) > decalage_max:
        echecs.append(f"décalage global ({dx}, {dy}) px")
    if np.abs(gain - 1).max() > gain_max:
        echecs.append(f"gain global {np.round(gain, 3).tolist()}")

    image = np.repeat((ref.mean(axis=2) * 0.35).astype(np.uint8)[..., None], 3, axis=2)
    if classes:
        image[classes["ombre"]] //= 2
        image[classes["transition"]] = (200, 180, 0)
    image[~compare] = image[~compare] // 2 + np.array([0, 20, 90], np.uint8)
    image[faux] = np.stack([np.clip(120 + delta[faux], 0, 255), np.zeros(faux.sum()),
                            np.zeros(faux.sum())], axis=1).astype(np.uint8)
    rapport = {"rect": list(rect), "decalage": [dx, dy], "gain": [round(float(g), 4) for g in gain],
               "tolerance": tolerance_soleil if avec_ombres else tolerance, "masque": float(1 - compare.mean()), "total": total,
               "calques": par_calque, "tuiles": pires, "echecs": echecs}
    if not avec_ombres:
        rapport["melange_admis"] = admis
    if classes:
        rapport["lumiere"] = {nom: float(m.sum() / max(1, compare.sum())) for nom, m in classes.items()}
    if avec_ombres:
        rapport["neutre"], image_neutre = comparer(
            carte, rect, neutre, calques, sans, personnages, tolerance, rayon, masquer, exclure, seuil, seuil_tuile,
            decalage_max, gain_max, comp=comp)
        echecs += [f"capture neutre : {e}" for e in rapport["neutre"]["echecs"]]
        image = np.hstack([image_neutre, image])
    return rapport, image


def afficher(rapport):
    print(f"décalage {tuple(rapport['decalage'])} px, gain {rapport['gain']}, ignorés {rapport['masque']:.1%}")
    if "lumiere" in rapport:
        print("  " + ", ".join(f"{nom} {taux:.1%}" for nom, taux in rapport["lumiere"].items()))
    for nom, s in {**rapport["calques"], "TOTAL": rapport["total"]}.items():
        print(f"  {nom:<19} {s['ecarts']:>8} / {s['compares']:<8} {s['taux']:.3%}")
    if rapport.get("melange_admis"):
        print(f"  {rapport['melange_admis']} px semi-transparents admis entre {rapport['tolerance'] + 1} et "
              f"{rapport['tolerance'] + MARGE_MELANGE} niveaux d'écart : mélange linéaire d'Unity")
    for tuile in rapport["tuiles"][:5]:
        pile = ", ".join(f"{c}={ts}#{i}{'/' + b if b else ''}" for c, ts, i, b in tuile["pile"])
        print(f"  tuile ({tuile['col']}, {tuile['ligne']}) {tuile['taux']:.1%} : {pile}")


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("capture", type=Path)
    ajouter_options_carte(p)
    p.add_argument("--tolerance", type=float, default=TOLERANCE,
                   help="écart admis par canal, sur 255, en lumière neutre (défaut : %(default)s)")
    p.add_argument("--tolerance-soleil", type=float, default=TOLERANCE_SOLEIL,
                   help="idem pour la capture au soleil de --ombres (défaut : %(default)s)")
    p.add_argument("--rayon", type=int, default=8, help="décalage maximal cherché, en px (défaut : 8)")
    p.add_argument("--seuil", type=float, default=SEUIL, help="taux global admis (défaut : %(default)s)")
    p.add_argument("--seuil-tuile", type=float, default=SEUIL_TUILE, help="taux admis dans une tuile (défaut : %(default)s)")
    p.add_argument("--decalage-max", type=int, default=0, help="décalage global admis, en px (défaut : 0)")
    p.add_argument("--gain-max", type=float, default=GAIN_MAX, help="écart de gain admis autour de 1 (défaut : %(default)s)")
    p.add_argument("--ombres", action="store_true", help="capture avec soleil : admet les pixels à l'ombre")
    p.add_argument("--neutre", type=Path, help="même scène sans soleil ni ombres dynamiques, exigée par --ombres")
    p.add_argument("--facteur-ombre", type=float, default=ombres.FACTEUR,
                   help="lumière restant à l'ombre, en linéaire (défaut : 0.48)")
    p.add_argument("--bande", type=int, default=ombres.BANDE, help="transition admise, en px (défaut : 2)")
    p.add_argument("--sources", type=Path, default=ombres.SOURCES,
                   help="lights.json dont la lumière du jour (torches, feux) s'ajoute au soleil de --ombres")
    p.add_argument("--sans-masque", action="store_true", help="compare aussi les pixels animés")
    p.add_argument("--exclure", nargs=4, type=float, action="append", default=[], metavar=("X", "L", "W", "H"),
                   help="rectangle en tuiles à ignorer, répétable")
    p.add_argument("--sortie", type=Path, default=SORTIE, help="dossier de l'image de différence et du rapport")
    o = p.parse_args(argv)
    try:
        rapport, image = comparer(
            Carte(o.tmx), o.rect, o.capture, o.calques, o.sans, o.personnages, o.tolerance, o.rayon, not o.sans_masque, o.exclure,
            o.seuil, o.seuil_tuile, o.decalage_max, o.gain_max, o.ombres, o.facteur_ombre, o.bande, o.neutre,
            portage=o.portage, tolerance_soleil=o.tolerance_soleil, sources=o.sources)
    except (ErreurReference, OSError) as e:
        print(f"erreur : {e}", file=sys.stderr)
        return 2
    o.sortie.mkdir(parents=True, exist_ok=True)
    diff = o.sortie / f"{o.capture.stem}_diff.png"
    Image.fromarray(image).save(diff)
    diff.with_suffix(".json").write_text(json.dumps(rapport, ensure_ascii=False, indent=1), encoding="utf-8")

    if "neutre" in rapport:
        print("CAPTURE NEUTRE")
        afficher(rapport["neutre"])
        print("CAPTURE ÉCLAIRÉE")
    afficher(rapport)
    print(f"différence : {diff}")
    print("ÉCART : " + " ; ".join(rapport["echecs"]) if rapport["echecs"] else "CONFORME")
    return 1 if rapport["echecs"] else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

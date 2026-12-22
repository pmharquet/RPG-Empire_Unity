"""Compare deux prises, vue par vue : python avant_apres.py <avant> <apres> [--sortie dossier] [--vues motifs].

Écrit avant_apres.md, les images les plus changées en tête, et pour chacune une planche avant | après | changements en rouge.
Les pixels animés sont ignorés : les deux prises n'ont pas lieu au même instant. Code de sortie : 0 rien n'a changé, 1 au moins
une image a changé, manque ou n'a pas la même taille, 2 comparaison impossible.
"""
import argparse
import json
import sys
from fnmatch import fnmatch
from pathlib import Path

import numpy as np
from PIL import Image

import mesures as m

ICI = Path(__file__).resolve().parent
CASES = 12  # cases citées par image


def vue_de(nom, vues):
    """Vue du catalogue d'une image, par le nom le plus long qui la commence ; None pour un écran du jeu."""
    return max((v for v in vues if nom.startswith(v["id"] + "_")), key=lambda v: len(v["id"]), default=None)


def changements(avant, apres, vue, animee, tolerance):
    """(masque des pixels changés, cases changées de la plus à la moins touchée)."""
    masque = np.abs(avant.astype(np.int16) - apres).max(axis=2) > tolerance
    if vue is None:
        return masque, []
    masque &= ~animee
    gauche, bas, _, h = m.rectangle(vue)
    y, x = np.nonzero(masque)
    cases, nombres = np.unique(np.stack([np.floor(gauche + (x + 0.5) / m.T), np.floor(bas + h - (y + 0.5) / m.T)]).astype(int),
                               axis=1, return_counts=True)
    ordre = np.argsort(-nombres, kind="stable")
    return masque, [(int(cases[0, i]), int(cases[1, i]), int(nombres[i])) for i in ordre]


def planche(avant, apres, masque):
    rouge = apres // 3
    rouge[masque] = (255, 0, 0)
    return Image.fromarray(np.concatenate([avant, apres, rouge], axis=1))


def comparer(avant, apres, sortie, vues, module, tolerance, motifs=None):
    """Lignes (nom, état, pixels changés, part, cases) des images des deux dossiers, les plus changées d'abord."""
    noms = sorted({f.name for d in (avant, apres) for f in d.glob("*.png")})
    noms = [n for n in noms if motifs is None or any(fnmatch(n, motif) for motif in motifs)]
    if not noms:
        raise ValueError("aucune image à comparer")
    carte, animees, lignes = m.carte_du_portage(module)(), {}, []
    sortie.mkdir(parents=True, exist_ok=True)
    for nom in noms:
        absent = [titre for titre, d in (("avant", avant), ("après", apres)) if not (d / nom).exists()]
        if absent:
            lignes.append((nom, f"absente {absent[0]}", 0, 0.0, []))
            continue
        a, b = (np.asarray(Image.open(d / nom).convert("RGB")) for d in (avant, apres))
        if a.shape != b.shape:
            lignes.append((nom, "taille différente", 0, 0.0, []))
            continue
        vue = vue_de(nom, vues)
        if vue and vue["id"] not in animees:
            animees = {vue["id"]: carte.composer(m.rectangle(vue)).animee}  # une seule à la fois : les noms sont triés
        masque, cases = changements(a, b, vue, animees[vue["id"]] if vue else None, tolerance)
        lignes.append((nom, "changée" if masque.any() else "identique", int(masque.sum()), float(masque.mean()), cases))
        if masque.any():
            planche(a, b, masque).save(sortie / nom)
    return sorted(lignes, key=lambda l: (l[1] == "identique", not l[1].startswith(("absente", "taille")), -l[3], l[0]))


def markdown(lignes, tolerance):
    changees = sum(l[1] != "identique" for l in lignes)
    texte = [f"# Avant / après : {changees} images changées sur {len(lignes)}", "",
             f"Un pixel compte s'il change de plus de {tolerance} niveaux sur 255. Les pixels animés sont ignorés.", "",
             "| Image | État | Pixels | Part | Cases (x, ligne) : pixels |", "|---|---|---|---|---|"]
    for nom, etat, pixels, part, cases in lignes:
        detail = ", ".join(f"({x}, {l}) : {n}" for x, l, n in cases[:CASES])
        reste = f" et {len(cases) - CASES} autres" if len(cases) > CASES else ""
        texte.append(f"| {nom} | {etat} | {pixels} | {part:.3%} | {detail}{reste} |")
    return "\n".join(texte) + "\n"


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("avant", type=Path)
    p.add_argument("apres", type=Path)
    p.add_argument("--sortie", type=Path, default=ICI / "sortie/avant_apres")
    p.add_argument("--vues", type=lambda s: [v.strip() for v in s.split(",")], help="motifs de noms d'image, * admis")
    p.add_argument("--reference", type=Path, default=ICI.parent / "reference")
    p.add_argument("--catalogue", type=Path, default=ICI.parents[1] / "Assets/RpgEmpire/Data/captures.json")
    o = p.parse_args(argv)
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    try:
        module, seuils = m.charger_reference(o.reference)
        vues = json.loads(o.catalogue.read_text(encoding="utf-8"))["views"]
        lignes = comparer(o.avant, o.apres, o.sortie, vues, module, seuils.TOLERANCE, o.vues)
    except (OSError, ValueError, KeyError) as e:
        print(f"erreur : {e}", file=sys.stderr)
        return 2
    rapport = markdown(lignes, seuils.TOLERANCE)
    (o.sortie / "avant_apres.md").write_text(rapport, encoding="utf-8")
    print(rapport.splitlines()[0][2:], ":", o.sortie / "avant_apres.md")
    return int(any(l[1] != "identique" for l in lignes))


if __name__ == "__main__":
    sys.exit(main())

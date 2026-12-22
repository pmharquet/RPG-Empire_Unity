"""Juge en une fois les captures de l'interface Unity : un tableau par écran, une image agrandie par défaut.

  python preuve_interface.py dossier_unity
  python preuve_interface.py dossier_unity --etats DIA-*,TAB-*

Lance comparer_interface.py à 1 px près, textes compris, avec les images du Java écrites par ecrans_java.py. Seule la
largeur des titres de menu a droit à 2,1 px.
Écrit dans sortie/interface/preuve/ :
- tableau.md : par écran, une ligne par état. « Décalage » : le plus grand de l'état, en px, écarts voulus exclus ;
- <état>-<rang>.png : chaque défaut agrandi, Java à gauche, Unity au milieu, différence des deux à droite ;
- comparaison/ : les images entières et rapport.json, de comparer_interface.py.
Codes de sortie : 0 aucun défaut, 1 au moins un défaut, une capture absente, vide ou d'un autre lancement, ou un état sans
référence du Java, 2 entrée invalide, ou aucun défaut mais une image du Java manque.
"""
import argparse
import json
import sys
from fnmatch import fnmatchcase
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw

import comparer_interface as ci

SORTIE = ci.DOSSIER / "preuve"
TOLERANCE = 1
ECRANS = {"MEN": "Menu principal", "HUD": "État du joueur et bannière", "DIA": "Dialogue", "PAU": "Pause", "INV": "Inventaire",
          "SHP": "Boutique", "TAB": "Tableau de quêtes", "JRN": "Journal", "PPT": "Diaporama"}
COLONNES = {"absent": "Absents", "en_trop": "En trop", "deplace": "Déplacés"}
MARGE = 12
LARGEUR = 560  # d'un volet agrandi, en px


def tableau(rapport):
    lignes = []
    for code, titre in ECRANS.items():
        etats = {nom: r for nom, r in rapport.items() if nom.startswith(f"{code}-")}
        if not etats:
            continue
        lignes += [f"## {titre}", "", "| État | Décalage | " + " | ".join(COLONNES.values()) + " | Autres défauts | Voulus | Verdict |",
                   "|---|---|" + "---|" * (len(COLONNES) + 3)]
        for nom, r in etats.items():
            if "manquants" in r:
                lignes.append(f"| {nom} | - |" + " - |" * (len(COLONNES) + 2) + f" **manque {', '.join(r['manquants'])}** |")
                continue
            defauts = [e for e in r["ecarts"] if not e["excuse"]]
            comptes = [sum(e["genre"] == genre for e in defauts) for genre in COLONNES]
            autres = sorted({e["genre"] for e in defauts} - set(COLONNES))
            lignes.append(f"| {nom} | {r['decalage_max']:.2f} | " + " | ".join(map(str, comptes)) + f" | {', '.join(autres) or 0} | "
                          f"{len(r['ecarts']) - len(defauts)} | {f'**{len(defauts)} défaut(s)**' if defauts else 'conforme'} |")
        lignes.append("")
    return "\n".join(lignes)


def sans_reference(rapport, motifs):
    """États d'etats.json que la comparaison ignore, faute de référence du Java."""
    etats = json.loads(ci.ETATS.read_text(encoding="utf-8"))["etats"]
    return [e["nom"] for e in etats if not e.get("monde") and e["nom"] not in rapport and any(fnmatchcase(e["nom"], m) for m in motifs)]


def agrandir(java, unity, ecart):
    """Java, Unity et leur différence, autour des boîtes de l'écart."""
    boites = [b for b in (ecart["java"], ecart["unity"]) if b]
    zone = (max(0, int(min(b[0] for b in boites)) - MARGE), max(0, int(min(b[1] for b in boites)) - MARGE),
            min(ci.TAILLE[0], int(max(b[2] for b in boites)) + MARGE), min(ci.TAILLE[1], int(max(b[3] for b in boites)) + MARGE))
    if zone[0] >= zone[2] or zone[1] >= zone[3]:  # Hors de l'écran.
        zone = (0, 0, *ci.TAILLE)
    echelle = max(1, LARGEUR // (zone[2] - zone[0]))
    taille = ((zone[2] - zone[0]) * echelle, (zone[3] - zone[1]) * echelle)
    volets = [("JAVA", java.crop(zone), ecart["java"]), ("UNITY", unity.crop(zone), ecart["unity"])]
    volets.append(("DIFFÉRENCE", ImageChops.difference(volets[0][1], volets[1][1]), None))
    image = Image.new("RGB", (3 * taille[0] + 16, taille[1] + 40), (40, 40, 48))
    dessin = ImageDraw.Draw(image)
    dessin.text((6, 4), f"{ecart['element']} : {ecart['detail']}", fill="white")
    for i, (titre, volet, boite) in enumerate(volets):
        x = i * (taille[0] + 8)
        dessin.text((x + 6, 22), titre, fill="white")
        image.paste(volet.resize(taille, Image.NEAREST), (x, 40))
        if boite:
            dessin.rectangle((x + (boite[0] - zone[0]) * echelle, 40 + (boite[1] - zone[1]) * echelle,
                              x + (boite[2] - zone[0]) * echelle, 40 + (boite[3] - zone[1]) * echelle), outline=ci.ROUGE)
    return image


def main(argv=None):
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("unity", type=Path, help="dossier des captures Unity")
    p.add_argument("--java", type=Path, default=ci.REFERENCE, help="dossier des .json du Java")
    p.add_argument("--images", type=Path, default=ci.DOSSIER, help="dossier des .png du Java")
    p.add_argument("--etats", default="*", help="noms séparés par des virgules, * et ? admis")
    p.add_argument("--voulus", type=Path, default=ci.VOULUS)
    p.add_argument("--sortie", type=Path, default=SORTIE)
    o = p.parse_args(argv)
    for ancienne in o.sortie.glob("*.png"):
        ancienne.unlink()
    comparaison = o.sortie / "comparaison"
    code = ci.main([str(o.unity), "--java", str(o.java), "--images", str(o.images), "--etats", o.etats, "--voulus", str(o.voulus),
                    "--tolerance-texte", str(TOLERANCE), "--sortie", str(comparaison)])
    if code == 2:
        return code
    rapport = json.loads((comparaison / "rapport.json").read_text(encoding="utf-8"))
    oublies = sans_reference(rapport, o.etats.split(","))
    rapport.update((nom, {"manquants": ["la référence du Java"]}) for nom in oublies)
    code = 1 if oublies else code
    sans_java = []
    for nom, r in rapport.items():
        defauts = [e for e in r.get("ecarts", ()) if not e["excuse"]]
        if nom in oublies:
            continue
        reference = ci.image_du_java(o.images, o.java, nom)
        if not reference.exists():
            sans_java.append(nom)
        elif defauts:
            java, unity = ci.lire_image(reference), ci.lire_image(o.unity / f"{nom}.png")
            for i, ecart in enumerate(defauts, 1):
                agrandir(java, unity, ecart).save(o.sortie / f"{nom}-{i}.png")
    texte = tableau(rapport)
    (o.sortie / "tableau.md").write_text(texte + "\n", encoding="utf-8", newline="\n")
    print(f"\n{texte}\nTableau et agrandissements : {o.sortie}")
    if sans_java:
        print(f"Sans image du Java (lancer ecrans_java.py) : {', '.join(sans_java)}", file=sys.stderr)
        return code or 2
    return code


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.stderr.reconfigure(encoding="utf-8")
    sys.exit(main())

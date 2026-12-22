"""Fabrique la police de texte du jeu, RpgEmpireSans-Regular.ttf, et sa licence.

    python unity/tools/police/generer.py "TMP Essential Resources.unitypackage" gdx-1.13.0.jar
    python unity/tools/police/generer.py --verifier gdx-1.13.0.jar

Le jeu Java écrit avec lsans-15, une image de Liberation Sans au corps 15 fournie par libGDX. Le portage garde les
contours vectoriels de Liberation Sans, livrée par Unity dans le paquet com.unity.ugui (dossier Package Resources), et
leur donne les avances et les crénages de l'image. Sans cela, une ligne est jusqu'à 5 % plus large que dans le Java.
La hauteur de ligne est celle de ses cadres : 20 px au corps 15, majuscules au milieu.

La licence OFL 1.1 réserve le nom « Liberation » : une version modifiée doit s'appeler autrement, d'où le nom.
Dépendance : fonttools.
"""
import argparse
import re
import sys
import tarfile
import zipfile
from io import BytesIO
from pathlib import Path

from fontTools.feaLib.builder import addOpenTypeFeaturesFromString
from fontTools.ttLib import TTFont

POLICES = Path(__file__).resolve().parents[2] / "Assets/RpgEmpire/Content/UI/Common/Fonts"
POLICE = POLICES / "RpgEmpireSans-Regular.ttf"
LICENCE = POLICES / "RpgEmpireSans-OFL.txt"
NOM = "Rpg Empire Sans"
CORPS = 15
# En fractions du corps : 120/90 par ligne, soit 20 px au corps 15. Entiers au corps 90, où Unity mesure la police.
MONTANTE, DESCENDANTE = 93 / 90, 27 / 90
TABLES_RETIREES = ("fpgm", "prep", "cvt ", "gasp", "kern", "GPOS", "GSUB", "GDEF", "FFTM")
AVANCE_DU_COMPOSANT = 0x0200


def lire_java(jar):
    """Rend les avances {caractère : px} et les crénages {(gauche, droite) : px} de lsans-15."""
    texte = zipfile.ZipFile(jar).read("com/badlogic/gdx/utils/lsans-15.fnt").decode("latin1")
    lignes = [(ligne.split(" ")[0], {k: int(v) for k, v in re.findall(r"(\w+)=(-?\d+)", ligne)})
              for ligne in texte.splitlines()]
    avances = {v["id"]: v["xadvance"] for genre, v in lignes if genre == "char" and v["id"] >= 32}
    return avances, {(v["first"], v["second"]): v["amount"] for genre, v in lignes if genre == "kerning"}


def extraire(paquet):
    """Rend la police et la licence rangées dans un .unitypackage."""
    with tarfile.open(paquet) as archive:
        contenus = {m.name: archive.extractfile(m).read() for m in archive.getmembers() if m.isfile()}
    chemins = {contenu.decode().split("\n")[0]: nom.rsplit("/", 1)[0]
               for nom, contenu in contenus.items() if nom.endswith("/pathname")}
    dossier = "Assets/TextMesh Pro/Fonts/LiberationSans"
    return (contenus[f"{chemins[dossier + '.ttf']}/asset"], contenus[f"{chemins[dossier + ' - OFL.txt']}/asset"])


def fabriquer(source, avances, crenages):
    police = TTFont(BytesIO(source))
    signes, unites = police.getBestCmap(), police["head"].unitsPerEm

    # Le hinting recalculerait les avances ; une police tracée en champ de distance ne s'en sert pas.
    for table in TABLES_RETIREES:
        if table in police:
            del police[table]
    for nom in police.getGlyphOrder():
        glyphe = police["glyf"][nom]
        glyphe.removeHinting()
        for composant in glyphe.components if glyphe.isComposite() else ():
            composant.flags &= ~AVANCE_DU_COMPOSANT

    for caractere, avance in avances.items():
        nom = signes[caractere]
        police["hmtx"][nom] = (round(avance * unites / CORPS), police["hmtx"][nom][1])
    paires = "".join(f"pos {signes[a]} {signes[b]} {round(px * unites / CORPS)};" for (a, b), px in crenages.items())
    addOpenTypeFeaturesFromString(police, f"feature kern {{ {paires} }} kern;")

    montante, descendante = round(MONTANTE * unites), round(DESCENDANTE * unites)
    police["hhea"].ascent, police["hhea"].descent, police["hhea"].lineGap = montante, -descendante, 0
    os2 = police["OS/2"]
    os2.sTypoAscender, os2.sTypoDescender, os2.sTypoLineGap = montante, -descendante, 0
    os2.usWinAscent, os2.usWinDescent = montante, descendante

    noms = {1: NOM, 3: f"{NOM} 1.0", 4: NOM, 5: "Version 1.0", 6: POLICE.stem,
            10: "Liberation Sans aux avances de lsans-15 (libGDX), sans hinting."}
    police["name"].names = [n for n in police["name"].names if n.nameID in (0, 2, 13, 14)]
    for numero, nom in noms.items():
        police["name"].setName(nom, numero, 3, 1, 0x409)
    # Même contenu, même fichier : la date de modification reste celle de l'original.
    police.recalcTimestamp = False
    return police


def verifier(avances, crenages):
    """Rend les différences entre la police enregistrée et lsans-15."""
    police = TTFont(POLICE)
    signes, unites = police.getBestCmap(), police["head"].unitsPerEm
    defauts = [f"avance de {chr(c)!r}" for c, avance in avances.items()
               if abs(police["hmtx"][signes[c]][0] * CORPS / unites - avance) > 0.01]
    paires = {}
    for lookup in police["GPOS"].table.LookupList.Lookup:
        for table in lookup.SubTable:
            for gauche, suite in zip(table.Coverage.glyphs, table.PairSet):
                paires.update({(gauche, p.SecondGlyph): p.Value1.XAdvance for p in suite.PairValueRecord})
    attendues = {(signes[a], signes[b]): round(px * unites / CORPS) for (a, b), px in crenages.items()}
    if paires != attendues:
        defauts.append(f"crénages : {len(paires)} au lieu de {len(attendues)}")
    if any("liberation" in n.toUnicode().lower() for n in police["name"].names if n.nameID in (1, 3, 4, 6)):
        defauts.append("nom réservé « Liberation »")
    return defauts


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("paquet", nargs="?", type=Path, help="TMP Essential Resources.unitypackage")
    p.add_argument("jar", type=Path, help="gdx-1.13.0.jar")
    p.add_argument("--verifier", action="store_true", help="contrôle la police enregistrée, sans rien écrire")
    o = p.parse_args()
    avances, crenages = lire_java(o.jar)
    if not o.verifier:
        if o.paquet is None:
            p.error("paquet manquant")
        source, licence = extraire(o.paquet)
        fabriquer(source, avances, crenages).save(POLICE)
        LICENCE.write_bytes(licence)
    defauts = verifier(avances, crenages)
    print("\n".join(defauts) or f"{POLICE.name} : {len(avances)} avances et {len(crenages)} crénages conformes")
    return 1 if defauts else 0


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    sys.exit(main())

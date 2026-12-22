"""Convertit les 152 images de l'intro en vidéo H.264 lisible par le VideoPlayer d'Unity sous Windows.

Usage, depuis n'importe quel dossier (ffmpeg et ffprobe dans le PATH) :
    python unity/tools/intro/convertir_intro.py                  convertit puis compare
    python unity/tools/intro/convertir_intro.py --verifier       compare seulement
    python unity/tools/intro/convertir_intro.py --planche a.png  ajoute une planche source / vidéo / écart x8

Le son est converti par unity/tools/audio/convertir_clips.py ; le jeu le lance 0,1 s après l'image, comme l'original.
"""
import argparse
import json
import re
import shutil
import subprocess
import sys
from pathlib import Path

RACINE = Path(__file__).resolve().parents[3]
SOURCES = RACINE / "assets/Anim/RPG_Empire_launching_animation"
SORTIE = RACINE / "unity/Assets/RpgEmpire/Content/UI/Menus"
VIDEO = SORTIE / "intro.mp4"

NB_IMAGES = 152
IPS = 30
PSNR_MIN = 35.0
# Images presque noires : le passage en 4:2:0, sans aucune compression, plafonne déjà à 0,957.
SSIM_MIN = 0.95
IMAGES_PLANCHE = (30, 76, 140)

ENTREE = ["-framerate", str(IPS), "-start_number", "1", "-i", str(SOURCES / "frame_%04d.png")]
VERS_RGB = "scale=in_color_matrix=bt709:in_range=tv:out_range=pc,format=gbrp"


def lancer(*commande):
    resultat = subprocess.run(commande, capture_output=True, text=True, encoding="utf-8", errors="replace",
                              creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    if resultat.returncode != 0:
        sys.exit(f"Échec de {commande[0]} :\n{resultat.stderr[-3000:]}")
    return resultat


def convertir():
    SORTIE.mkdir(parents=True, exist_ok=True)
    lancer(
        "ffmpeg", "-y", "-v", "error", *ENTREE, "-frames:v", str(NB_IMAGES),
        # 4:2:0 8 bits, BT.709 limité : le seul format que Media Foundation décode partout.
        "-vf", "scale=out_color_matrix=bt709:out_range=tv:flags=accurate_rnd+full_chroma_int,format=yuv420p",
        "-c:v", "libx264", "-preset", "veryslow", "-tune", "animation", "-crf", "12",
        "-profile:v", "high", "-level:v", "4.0", "-g", str(IPS),
        "-colorspace", "bt709", "-color_primaries", "bt709", "-color_trc", "bt709", "-color_range", "tv",
        # Un seul fil et aucune métadonnée datée : la sortie est identique d'une exécution à l'autre.
        "-threads", "1", "-map_metadata", "-1", "-fflags", "+bitexact", "-flags:v", "+bitexact",
        "-an", "-movflags", "+faststart", str(VIDEO))


def mesurer(filtre):
    graphe = f"[0:v]{VERS_RGB}[v];[1:v]format=gbrp[s];[v][s]{filtre}=stats_file=-"
    sortie = lancer("ffmpeg", "-v", "error", "-i", str(VIDEO), *ENTREE, "-lavfi", graphe, "-f", "null", "-").stdout
    cle = "psnr_avg" if filtre == "psnr" else "All"
    return [float(valeur) for valeur in re.findall(rf"\b{cle}:(inf|[\d.]+)", sortie)]


def verifier():
    flux = json.loads(lancer(
        "ffprobe", "-v", "error", "-count_frames", "-select_streams", "v:0", "-of", "json", "-show_entries",
        "stream=codec_name,profile,level,pix_fmt,width,height,r_frame_rate,nb_read_frames,duration,color_space",
        str(VIDEO)).stdout)["streams"][0]
    print("Vidéo :", ", ".join(f"{cle}={valeur}" for cle, valeur in flux.items()))

    fichiers = sorted(SOURCES.glob("frame_*.png"))
    poids_png = sum(fichier.stat().st_size for fichier in fichiers)
    poids_rgba = NB_IMAGES * flux["width"] * flux["height"] * 4
    print(f"Tailles : décompressé {poids_rgba / 1e6:.1f} Mo, PNG {poids_png / 1e6:.2f} Mo, "
          f"MP4 {VIDEO.stat().st_size / 1e6:.3f} Mo")

    psnr, ssim = mesurer("psnr"), mesurer("ssim")
    for nom, valeurs in (("PSNR (dB)", psnr), ("SSIM", ssim)):
        finies = [valeur for valeur in valeurs if valeur != float("inf")]
        pire = min(range(len(valeurs)), key=valeurs.__getitem__)
        print(f"{nom} : {len(valeurs)} images, moyenne {sum(finies) / len(finies):.4f}, "
              f"minimum {valeurs[pire]:.4f} (image {pire + 1})")

    correct = (int(flux["nb_read_frames"]) == len(fichiers) == len(psnr) == len(ssim) == NB_IMAGES
               and flux["r_frame_rate"] == f"{IPS}/1" and flux["pix_fmt"] == "yuv420p"
               and min(psnr) >= PSNR_MIN and min(ssim) >= SSIM_MIN)
    print("Conforme" if correct else "NON CONFORME")
    return correct


def planche(chemin):
    choix = "+".join(f"eq(n\\,{numero - 1})" for numero in IMAGES_PLANCHE)
    graphe = (
        f"[1:v]select='{choix}',format=gbrp,split[s1][s2];"
        f"[0:v]select='{choix}',{VERS_RGB},split[v1][v2];"
        "[s2][v2]blend=all_mode=difference,lutrgb=r=val*8:g=val*8:b=val*8[e];"
        f"[s1][v1][e]hstack=3,scale=1620:-1,tile=1x{len(IMAGES_PLANCHE)}")
    lancer("ffmpeg", "-y", "-v", "error", "-i", str(VIDEO), *ENTREE, "-lavfi", graphe, "-frames:v", "1", str(chemin))


if __name__ == "__main__":
    sys.stdout.reconfigure(encoding="utf-8")
    arguments = argparse.ArgumentParser(description="Convertit l'intro en vidéo et la compare aux images sources.")
    arguments.add_argument("--verifier", action="store_true", help="ne reconvertit pas")
    arguments.add_argument("--planche", type=Path, help="image de comparaison à écrire")
    options = arguments.parse_args()
    absents = [outil for outil in ("ffmpeg", "ffprobe") if not shutil.which(outil)]
    if absents:
        # Code 2 et non 1 : rien n'a été contrôlé.
        print(f"{' et '.join(absents)} introuvable dans le PATH", file=sys.stderr)
        sys.exit(2)
    if not options.verifier:
        convertir()
    if options.planche:
        planche(options.planche)
    sys.exit(0 if verifier() else 1)

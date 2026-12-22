"""Convertit les sons du jeu Java (assets/Audio, jamais modifié) en WAV pour Unity et règle leurs niveaux.

- Un clip trop faible est remonté vers son niveau visé, sans dépasser -1 dB de crête vraie : gain simple,
  ni limiteur ni écrêtage. Un clip qui dépasse déjà cette crête est abaissé.
- Le reste de l'équilibrage se fait par le volume de Data/audio.json, que ce script met à jour.
- Une boucle perd ses silences de bord et sa fin est fondue dans son début.

Usage, depuis n'importe où :
    python convertir_clips.py             convertit, met à jour audio.json, affiche avant et après
    python convertir_clips.py --verifier  échoue si les fichiers du projet ne sont pas ceux du script

Dépendances : ffmpeg dans le PATH, numpy.
"""
import argparse
import io
import os
import re
import shutil
import subprocess
import sys
import wave
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from typing import NamedTuple

os.environ.setdefault("OPENBLAS_NUM_THREADS", "1")
import numpy as np  # noqa: E402

ROOT = Path(__file__).resolve().parents[3]
SOURCES = ROOT / "assets/Audio"
UNITY = ROOT / "unity/Assets/RpgEmpire"
CLIPS = UNITY / "Content/Audio/Clips"
TABLE = UNITY / "Data/audio.json"

PEAK_CEILING = -1.0
# La mesure de crête vraie est arrondie au dixième de décibel.
PEAK_TARGET = PEAK_CEILING - 0.1
SILENCE = 10 ** (-50 / 20)
CROSSFADE_SECONDS = 0.25


class Clip(NamedTuple):
    event: str
    source: str
    target: float  # niveau joué visé, momentané maximal en LUFS
    loop: bool = False


SOUNDS = [
    Clip("intro", "introScreen", -14),
    Clip("ONE_SLASH1", "SFX/Weapon/ONE_SLASH1", -20),
    Clip("ONE_SLASH2", "SFX/Weapon/ONE_SLASH2", -20),
    Clip("ONE_DODGE", "SFX/Weapon/ONE_DODGE", -20),
    Clip("POL_SLASH1", "SFX/Weapon/POL_SLASH1", -19),
    Clip("BOW_SHOOT1", "SFX/Weapon/BOW_SHOOT1", -20),
    Clip("hit", "SFX/Weapon/HIT", -18),
    Clip("parry", "SFX/Weapon/ONE_PARRY", -18),
    Clip("death", "SFX/Weapon/HIT", -18),
    Clip("hurt", "SFX/Weapon/HIT", -18),
    Clip("playerDeath", "SFX/Weapon/HIT", -18),
    Clip("fire", "SFX/Deco/feu", -27, loop=True),
    Clip("forge", "SFX/Deco/forgeron", -24),
]


class Level(NamedTuple):
    loudness: float
    peak: float


def run(*arguments, data=None):
    return subprocess.run(["ffmpeg", "-hide_banner", "-nostats", *arguments], input=data, capture_output=True, check=True,
                          creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))


def decode(path):
    probe = run("-i", str(path), "-t", "0", "-f", "null", "-").stderr.decode("utf-8", "replace")
    rate = int(re.search(r"(\d+) Hz", probe).group(1))
    raw = run("-i", str(path), "-ac", "2", "-f", "f32le", "-").stdout
    return rate, np.frombuffer(raw, "<f4").reshape(-1, 2).astype(np.float64)


def measure(rate, samples):
    # Une seconde de silence complète la fenêtre de 400 ms des clips plus courts.
    log = run("-loglevel", "verbose", "-f", "f32le", "-ar", str(rate), "-ac", "2", "-i", "-",
              "-af", "apad=pad_dur=1,ebur128=framelog=verbose:peak=true", "-f", "null", "-",
              data=samples.astype("<f4").tobytes()).stderr.decode("utf-8", "replace")
    momentary = [float(v) for v in re.findall(r" M:\s*(-?[\d.]+)", log)]
    return Level(max(momentary), float(re.findall(r"Peak:\s*(-?[\d.]+)", log)[-1]))


def edges(samples):
    """Silence de tête et de queue, en échantillons."""
    loud = np.flatnonzero(np.abs(samples).max(axis=1) > SILENCE)
    return loud[0], len(samples) - 1 - loud[-1]


def seamless(rate, samples):
    head, tail = edges(samples)
    body = samples[head:len(samples) - tail]
    n = int(rate * CROSSFADE_SECONDS)
    angle = np.linspace(0, np.pi / 2, n, endpoint=False)[:, None]
    looped = body[:-n].copy()
    looped[:n] = body[:n] * np.sin(angle) + body[-n:] * np.cos(angle)
    return looped


def gain_for(level, target):
    """Remonte vers la cible dans la limite de la crête ; n'abaisse que pour respecter la crête."""
    return min(PEAK_TARGET - level.peak, max(0.0, target - level.loudness))


def to_wav(rate, samples):
    buffer = io.BytesIO()
    with wave.open(buffer, "wb") as output:
        output.setnchannels(2)
        output.setsampwidth(2)
        output.setframerate(rate)
        output.writeframes(np.round(samples * 32767).astype("<i2").tobytes())
    return buffer.getvalue()


def from_wav(data):
    with wave.open(io.BytesIO(data)) as source:
        raw = source.readframes(source.getnframes())
        return source.getframerate(), np.frombuffer(raw, "<i2").reshape(-1, 2) / 32767


def with_level(table, event, loudness, volume):
    pattern = re.compile(r'(\{"id": "%s",.*?"loudnessLufs": )-?[\d.]+(, "volume": )[\d.]+' % re.escape(event))
    updated, count = pattern.subn(lambda m: f"{m[1]}{loudness}{m[2]}{volume}", table)
    if count != 1:
        raise SystemExit(f"« {event} » introuvable dans {TABLE.name}")
    return updated


def convert(clip):
    """Renvoie le WAV, son niveau, son volume de jeu et la ligne du tableau."""
    rate, source = decode(SOURCES / f"{clip.source}.mp3")
    before = measure(rate, source)
    samples = seamless(rate, source) if clip.loop else source
    gain = gain_for(measure(rate, samples) if clip.loop else before, clip.target)
    data = to_wav(rate, samples * 10 ** (gain / 20))

    _, written = from_wav(data)
    after = measure(rate, written)
    if after.peak > PEAK_CEILING:
        raise SystemExit(f"{clip.source} : crête {after.peak} dB au-dessus de {PEAK_CEILING} dB")
    volume = round(min(1.0, 10 ** ((clip.target - after.loudness) / 20)), 2)
    silences = " -> ".join("{:.0f}+{:.0f}".format(*(1000 * e / rate for e in edges(s))) for s in (source, written))
    row = (f"{clip.event:<12} {before.loudness:>11.1f} {before.peak:>6.1f} {gain:>+6.1f} "
           f"{after.loudness:>9.1f} {after.peak:>6.1f} {volume:>7.2f} "
           f"{after.loudness + 20 * np.log10(volume):>9.1f}  {silences}")
    return data, after.loudness, volume, row


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--verifier", action="store_true")
    check = parser.parse_args().verifier
    if not shutil.which("ffmpeg"):
        # Code 2 et non 1 : rien n'a été contrôlé.
        print("ffmpeg introuvable dans le PATH", file=sys.stderr)
        sys.exit(2)
    table = original_table = TABLE.read_text(encoding="utf-8")
    different = []

    print(f"{'événement':<12} {'source LUFS':>11} {'crête':>6} {'gain':>6} {'WAV LUFS':>9} {'crête':>6} "
          f"{'volume':>7} {'joué LUFS':>9}  silences de bord (ms)")
    # Le temps passe dans ffmpeg, hors du verrou de Python : des fils suffisent.
    with ThreadPoolExecutor(4) as pool:
        for clip, (data, loudness, volume, row) in zip(SOUNDS, pool.map(convert, SOUNDS)):
            print(row)
            table = with_level(table, clip.event, loudness, volume)
            path = CLIPS / f"{Path(clip.source).name}.wav"
            if not check:
                path.write_bytes(data)
            elif not path.exists() or path.read_bytes() != data:
                different.append(path.name)

    if not check:
        TABLE.write_text(table, encoding="utf-8", newline="\n")
        return
    if table != original_table:
        different.append(TABLE.name)
    if different:
        raise SystemExit("À reconvertir : " + ", ".join(different))
    print("Fichiers conformes.")


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    main()

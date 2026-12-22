"""python -m unittest discover -s unity/tools -p test_conversions.py"""
import os
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

OUTILS = Path(__file__).resolve().parent
CONVERTISSEURS = ("audio/convertir_clips.py", "intro/convertir_intro.py")


class ConversionsTest(unittest.TestCase):
    def test_verify_controle_les_fichiers_convertis(self):
        verify = (OUTILS / "verify.ps1").read_text(encoding="utf-8")
        for script in CONVERTISSEURS:
            with self.subTest(script):
                self.assertIn(f"'{script}', '--verifier'", verify)

    def test_sans_ffmpeg_le_controle_n_a_pas_eu_lieu(self):
        """Code 2, « ABSENT » dans verify.ps1, et non 1, qui accuserait les fichiers du projet."""
        with tempfile.TemporaryDirectory() as vide:
            for script in CONVERTISSEURS:
                with self.subTest(script):
                    resultat = subprocess.run(
                        [sys.executable, str(OUTILS / script), "--verifier"], cwd=vide, capture_output=True,
                        env={**os.environ, "PATH": vide, "PYTHONUTF8": "1"}, encoding="utf-8",
                        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
                    self.assertEqual(resultat.returncode, 2, resultat.stderr)
                    self.assertIn("ffmpeg", resultat.stderr.splitlines()[-1])


if __name__ == "__main__":
    unittest.main()

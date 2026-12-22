"""Relit maillage.bin, écrit par extraire/ : ce que la carte graphique reçoit."""
from pathlib import Path

import numpy as np

QUAD = np.dtype([("x", "<i4"), ("L", "<i4"), ("tileset", "<i4"), ("id", "<i4"), ("melange", "<i4"),
                 ("calque", "<i4"), ("coins", "<f4", (4, 6))])  # coins : x, y, z, avance, u, v
COTE = 401  # points de sol au pas d'une demi-tuile, bords compris


class Maillage:
    def __init__(self, dossier):
        brut = (Path(dossier) / "maillage.bin").read_bytes()
        tete = np.frombuffer(brut, "<f4", 5)
        self.ordre = dict(zip(("pas", "niveau", "dessus", "sous_max", "dessus_max"), map(float, tete)))
        sol = np.frombuffer(brut, "<f4", COTE * COTE * 2, 20).reshape(COTE, COTE, 2)
        self.sol, self.avance = sol[..., 0], sol[..., 1]  # [2L, 2x] : hauteur du sol, CharacterOffset
        self.quads = np.frombuffer(brut, QUAD, offset=20 + COTE * COTE * 8)

    def zone(self, x, L, l, h):
        """Quads d'un rectangle de cases, groupés par case."""
        q = self.quads[(self.quads["x"] >= x) & (self.quads["x"] < x + l)
                       & (self.quads["L"] >= L) & (self.quads["L"] < L + h)]
        groupes = {}
        for quad in q:
            groupes.setdefault((int(quad["x"]), int(quad["L"])), []).append(quad)
        return groupes

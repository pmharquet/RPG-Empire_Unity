"""Relief approché de la carte et lumière reçue, communs à l'extraction et à la simulation.

Sols à plat, façades verticales, toits à 45°. La profondeur suit y_écran = hauteur + profondeur.
"""
import numpy as np

TILE = 48

NORMALS = {"ground": (0, 1, 0), "wall": (0, 0, -1), "roof": (0, 0.5 ** 0.5, -(0.5 ** 0.5))}


def cell_geometry(tiled, col, row, solid=False):
    """(surface, y du pied, y de l'égout du toit) de la case, en tuiles depuis le bas de la carte."""
    kind = tiled.surface(col, row, solid)
    if kind is None:
        return "ground", 0, 0
    end = row
    while tiled.surface(col, end, solid) == "roof":
        end += 1
    eave = tiled.height - end
    while tiled.surface(col, end, solid) == "wall":
        end += 1
    return kind, tiled.height - end, eave


def covering(tiled, col, row, kind):
    """Texels où la case montre vraiment cette surface, 'wall' ou 'roof'."""
    full = np.zeros((TILE, TILE), dtype=bool)
    for index, gid in tiled.at(col, row):
        if tiled.building(index, gid) == kind:
            full |= tiled.opaque(gid)
    return full


def cell_surface(tiled, col, row, line, solid=False):
    """Hauteur et normale le long de la case ; line : ordonnées à l'écran."""
    kind, foot, eave = cell_geometry(tiled, col, row, solid)
    if kind == "ground":
        height = np.zeros_like(line)
    elif kind == "wall":
        height = line - foot
    else:
        height = (eave - foot) + (line - eave) / 2
    return height, NORMALS[kind]


def surfaces(tiled, x0, y0, cols, rows, samples, edges=False):
    """Positions (x, hauteur, profondeur) et normales d'un bloc de cases, samples points par côté de tuile.

    edges : points répartis jusqu'aux bords, où la lumière d'une source voisine est la plus forte.
    """
    position = np.zeros((rows * samples, cols * samples, 3))
    normal = np.zeros_like(position)
    offsets = np.linspace(0.001, 0.999, samples) if edges else (np.arange(samples) + 0.5) / samples
    texels = np.ix_(*[(offsets * TILE).astype(int)] * 2)
    for r in range(rows):
        for c in range(cols):
            area = slice(r * samples, (r + 1) * samples), slice(c * samples, (c + 1) * samples)
            line = (tiled.height - (y0 + r) - offsets)[:, None]
            height, facing = cell_surface(tiled, x0 + c, y0 + r, line)
            normal[area] = facing
            front = tiled.surface(x0 + c, y0 + r)
            if front and not (full := covering(tiled, x0 + c, y0 + r, front)[texels]).all():
                # À travers les texels vides d'un bord de toit, on voit le sol ou le mur de derrière.
                behind, facing = cell_surface(tiled, x0 + c, y0 + r, line, solid=True)
                height = np.where(full, height, behind)
                normal[area] = np.where(full[..., None], normal[area], facing)
            position[area] = np.stack(np.broadcast_arrays(x0 + c + offsets[None, :], height, line - height), axis=-1)
    return position, normal


def received(position, normal, source, reach, wrap=0, above=0, behind=0):
    """Lumière reçue pour une intensité de 1 : diffus et atténuation d'URP (1/d², fenêtre de portée), sans ombre.

    wrap : part, de 0 à 1, où un objet dressé reçoit above d'une lampe au-dessus de lui et behind d'une derrière lui.
    """
    to_light = np.asarray(source) - position
    squared = np.maximum((to_light ** 2).sum(-1), 1e-4)
    window = np.clip(1 - (squared / reach ** 2) ** 2, 0, 1) ** 2
    direction = to_light / np.sqrt(squared)[..., None]
    diffuse = np.clip((normal * direction).sum(-1), 0, None)
    wrapped = np.maximum(above * direction[..., 1], behind * direction[..., 2])
    return window * (diffuse + (np.maximum(diffuse, wrapped) - diffuse) * wrap) / squared

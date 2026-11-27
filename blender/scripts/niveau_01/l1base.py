"""Base du générateur du niveau 1 « La grande forêt » (« Les passerelles de la grande forêt »).

Réutilise les bibliothèques du niveau 2 en les pointant sur LEVEL_01. Respecte la disposition de la greybox
validée par l'équipe (salles en ligne le long de +X, sol à 0 m), conservée telle quelle dans la collection
GREYBOX_REFERENCE (masquée, hors export) ; la fiche Figma « Niveau 1 — La grande forêt (détaillé) » fait foi
pour les mécaniques. Unités : mètres, Z vers le haut, progression vers +X.
"""
import importlib
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
L2_DIR = os.path.normpath(os.path.join(HERE, "..", "niveau_02"))
for _p in (HERE, L2_DIR):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import l2assets  # noqa: E402
import l2lib  # noqa: E402
import l2materiaux  # noqa: E402
import l2props  # noqa: E402

for _m in (l2lib, l2materiaux, l2assets, l2props):
    importlib.reload(_m)
L, MT, A, P = l2lib, l2materiaux, l2assets, l2props
import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

L.LEVEL = "LEVEL_01"
L.SCENE_NAME = "Chameleo_Niveau01"
L.CATEGORIES = ("ENVIRONMENT", "TERRAIN", "CLIFFS", "VEGETATION", "WATER", "WATERFALLS", "BRIDGES", "WOODEN_STRUCTURES",
                "PLATFORMS", "OBSTACLES", "INTERACTIVE_ELEMENTS", "HIDDEN_ELEMENTS", "ENEMY_ZONE", "PLAYER_SPAWNS",
                "TEMPORARY_CHARACTERS", "FINAL_AREA", "LIGHTING", "CAMERA", "COLLISIONS")
L.TEX_DIR = MT.TEX_DIR = os.path.join(L.BLENDER_DIR, "textures", "niveau_01")
L.RENDER_DIR = os.path.join(L.BLENDER_DIR, "renders", "niveau_01")
L.EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", "niveau_01")
LEVEL_FILE = os.path.join(L.BLENDER_DIR, "levels", "niveau_01.blend")
WALKABLE_CATS = ("TERRAIN", "BRIDGES", "PLATFORMS", "FINAL_AREA", "INTERACTIVE_ELEMENTS", "WOODEN_STRUCTURES")

# ------------------------------------------------------------------ plan (axe +X, comme la greybox)
CHAR_HEIGHT, CHAR_RADIUS = 1.0, 0.35
Z_DEEP, Z_RIVER = -22.0, -6.0
COLORS = {"Orange": "#FF8A2A", "Bleu": "#3D8BFF", "Vert": "#3DDC5A", "Violet": "#A44DFF"}
FLOORS = {
    "Z1_Rive_Depart": ([(-11, -8), (-2, -8), (-2, 8), (-11, 8)], 0.0),
    "Z1_Rive_Arrivee": ([(8.2, -6), (14, -6), (14, -2.4), (21, -2.4), (22, -6), (30, -6), (30, 6), (22, 6), (21, 2.4),
                         (14, 2.4), (14, 6), (8.2, 6)], 0.0),
    "Z2_Rive_Est": ([(34, -6), (42, -6), (43, -8), (61, -8), (61, 8), (43, 8), (42, 6), (34, 6)], 0.0),
    "Z4_Rive_Ouest": ([(66, -2.4), (70, -2.4), (70, -6), (76, -6), (76, 6), (70, 6), (70, 2.4), (66, 2.4)], 0.0),
    "Z4_Rive_Est": ([(81.0, -6), (88, -6), (88, -2.4), (100, -2.4), (100, 2.4), (88, 2.4), (88, 6), (81.0, 6)], 0.0),   # ravin de 5 m
    "Z5_Clairiere": ([(111, -8), (125, -8), (126, 0), (125, 8), (111, 8), (110.5, 0)], 0.0),
}
HEX = {"Bleu": (0.8, 1.8), "Vert": (0.8, -2.0), "Orange": (5.0, 1.8), "Violet": (5.0, -2.0)}   # plateformes de la salle 1
HEX_R, HEX_TOP = 1.6, 0.2
BRANCH_HOOK = (32.0, 0.0, 5.2)        # point d'accroche de la langue sur la branche (salle 2)
CAMO = {"Orange": (47.0, 4.0), "Bleu": (47.0, -4.0), "Vert": (55.0, 4.0), "Violet": (55.0, -4.0)}   # zones 4 × 4 m
LEVERS_Z4 = {"INT_Z4_Levier_01": (83.0, 2.2, True), "INT_Z4_Levier_02": (83.0, -2.6, False), "INT_Z4_Levier_03": (86.5, 0.0, False)}
WALKWAY_Z3 = ((60.5, 0.0, 0.0), (66.5, 0.0, 0.0))
BRIDGE_Z5 = ((99.6, 0.0, 0.0), (111.4, 0.0, 0.0))
CIRCLE = (118.0, 0.0, 4.6)            # cercle de pierre de la finale : centre x, y, rayon des socles
SOCLES = {"Orange": 180, "Bleu": 90, "Vert": 270, "Violet": 0}

MAIN_PATH = [
    (-8.0, 0.0, 0.0), (-2.5, 1.8, 0.0), (0.8, 1.8, 0.2), (5.0, 1.8, 0.2), (9.0, 1.8, 0.0), (21.0, 0.0, 0.0), (29.0, 0.0, 0.0),
    (35.0, 0.0, 0.0), (44.0, 0.0, 0.0), (51.0, 0.0, 0.0), (59.0, 0.0, 0.0), (66.0, 0.0, 0.0), (75.5, 0.0, 0.0),
    (82.5, 0.0, 0.0), (99.0, 0.0, 0.0), (111.0, 0.0, 0.0), (118.0, 0.0, 0.0),
]
SPAWNS = {
    "SPAWN": [(-8.0, -3.0), (-8.0, -1.0), (-8.0, 1.0), (-8.0, 3.0)],
    "SPAWN_Z1": [(-8.0, -3.0), (-8.0, -1.0), (-8.0, 1.0), (-8.0, 3.0)],
    "SPAWN_Z2": [(23.0, -3.0), (23.0, -1.0), (23.0, 1.0), (23.0, 3.0)],
    "SPAWN_Z3": [(44.5, -3.0), (44.5, -1.0), (44.5, 1.0), (44.5, 3.0)],
    "SPAWN_Z4": [(68.0, -1.8), (68.0, -0.6), (68.0, 0.6), (68.0, 1.8)],
    "SPAWN_Z5": [(98.0, -1.8), (98.0, -0.6), (98.0, 0.6), (98.0, 1.8)],
}
SPAWN_LEVEL = {k: 0.0 for k in SPAWNS}
CAM_OFFSET, CAM_LENS = (0.0, -13.0, 15.0), 35.0


def cam_offset(_y):
    return CAM_OFFSET


def coll(cat, tag):
    return L.tagged(cat, tag)


# ------------------------------------------------------------------ générateurs
def crystal_builder(center, count, size, seed, mat=0, spread=None, tilt=0.45):
    """Amas de cristaux : prismes hexagonaux à pointe, inclinés en éventail depuis une base commune."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    c = Vector(center)
    spread = size * 0.45 if spread is None else spread
    for k in range(count):
        h = size * rng.uniform(0.5, 1.15) * (1.0 if k else 1.35)
        r = h * rng.uniform(0.13, 0.2)
        a = rng.uniform(0, math.tau)
        base = c + Vector((math.cos(a), math.sin(a), 0)) * rng.uniform(0, spread) * (k > 0)
        axis = Vector((math.cos(a) * rng.uniform(0, tilt), math.sin(a) * rng.uniform(0, tilt), 1.0)).normalized()
        side = axis.orthogonal().normalized()
        side2 = axis.cross(side)
        rot = rng.uniform(0, math.tau)
        ring0, ring1 = [], []
        for i in range(6):
            t = rot + math.tau * i / 6
            d = side * math.cos(t) + side2 * math.sin(t)
            ring0.append(mb.vert(base - axis * 0.3 + d * r * 0.85))
            ring1.append(mb.vert(base + axis * h * 0.72 + d * r))
        tip = mb.vert(base + axis * h)
        for i in range(6):
            j = (i + 1) % 6
            mb.face((ring0[i], ring0[j], ring1[j], ring1[i]), mat)
            mb.face((ring1[i], ring1[j], tip), mat)
    return mb


def socle_builder(radius=0.9, height=0.3, seed=0):
    """Socle de pierre plat (praticable), dessus à `height`."""
    mb = L.MeshBuilder()
    A.tube(mb, [(0, 0, -0.2), (0, 0, height)], [radius * 1.08, radius], 10, 0, cap_end=True, cap_start=False)
    return mb


def pedestal_builder(seed=0):
    """Piédestal de pierre (mat 0) ; le cristal est ajouté à part."""
    mb = L.MeshBuilder()
    A.tube(mb, [(0, 0, -0.2), (0, 0, 0.25), (0, 0, 0.9), (0, 0, 1.05)], [0.55, 0.42, 0.34, 0.45], 8, 0)
    return mb


def hex_builder(radius=HEX_R, top=HEX_TOP, depth=6.5, seed=0):
    """Plateforme hexagonale de pierre sur pilier (mat 0 pierre, 1 dessus coloré, 2 motif)."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    ring_t = [mb.vert((radius * math.cos(math.tau * k / 6), radius * math.sin(math.tau * k / 6), top)) for k in range(6)]
    ring_b = [mb.vert((radius * 0.82 * math.cos(math.tau * k / 6), radius * 0.82 * math.sin(math.tau * k / 6), top - 0.6)) for k in range(6)]
    c = mb.vert((0, 0, top))
    for k in range(6):
        j = (k + 1) % 6
        mb.face((ring_t[k], ring_t[j], c), 1)
        mb.face((ring_b[k], ring_b[j], ring_t[j], ring_t[k]), 0)
    A.tube(mb, [(0, 0, top - 0.5), (0, 0, top - depth)], [radius * 0.55, radius * 0.7], 6, 0)
    inner = [mb.vert((radius * 0.55 * math.cos(math.tau * k / 6), radius * 0.55 * math.sin(math.tau * k / 6), top + 0.015)) for k in range(6)]
    for k in range(6):
        j = (k + 1) % 6
        p, q = Vector(mb.verts[inner[k]]), Vector(mb.verts[inner[j]])
        d = (q - p).normalized()
        n = Vector((-d.y, d.x, 0)) * 0.06
        mb.face((mb.vert(p - n), mb.vert(q - n), mb.vert(q + n), mb.vert(p + n)), 2)
    return mb


def spirit_builder(length=2.6):
    """Esprit invisible de la forêt : volutes fantomatiques et deux yeux (mat 0 corps, 1 yeux)."""
    mb = L.MeshBuilder()
    rng = random.Random(19)
    for i in range(6):
        t = i / 5
        A.blob_sphere(mb, (0.25 * math.sin(t * 5), -length / 2 + length * t, 1.0 + 0.6 * t), 0.55 - 0.35 * t, 0, rng, jitter=0.2)
    for x in (-0.18, 0.18):
        A.blob_sphere(mb, (x, length / 2 - 0.1, 1.75), 0.09, 1, rng, jitter=0.0)
    return mb


def lever_builder(seed=0):
    """Levier en bois sur socle de pierre (mat 0 pierre, 1 bois, 2 pommeau révélable)."""
    mb = L.MeshBuilder()
    A.box(mb, (0, 0, 0.25), Vector((0.45, 0, 0)), Vector((0, 0.35, 0)), Vector((0, 0, 0.25)), 0)
    A.tube(mb, [(0, 0, 0.45), (0.1, 0.0, 1.5)], [0.07, 0.06], 6, 1)
    A.blob_sphere(mb, (0.12, 0.0, 1.62), 0.17, 2, random.Random(seed), jitter=0.0)
    return mb

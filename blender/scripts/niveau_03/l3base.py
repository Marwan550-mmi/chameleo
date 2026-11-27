"""Base du générateur du niveau 3 « Les grottes de cristal ».

Réutilise les bibliothèques du niveau 2 (l2lib, l2materiaux, l2assets, l2props) en les pointant sur LEVEL_03,
et définit le plan du niveau et les générateurs propres aux grottes : cristaux, stalactites, prédateur, socles.
Unités : mètres, Z vers le haut, progression vers +Y ; corniches à 0 m (salles 1-2), 3,2 m puis 4 m (salles 3-5),
gouffres jusqu'à −40 m, fond lumineux de l'abîme à −30 m. Monde sombre : la lumière vient des cristaux.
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

L.LEVEL = "LEVEL_03"
L.SCENE_NAME = "Chameleo_Niveau03"
L.CATEGORIES = ("ENVIRONMENT", "CAVE_FLOORS", "CAVE_WALLS", "STALACTITES", "CRYSTALS", "WATERFALLS", "BRIDGES",
                "OBSTACLES", "INTERACTIVE_ELEMENTS", "HIDDEN_ELEMENTS", "PREDATOR_ZONE", "PLAYER_SPAWNS",
                "TEMPORARY_CHARACTERS", "FINAL_AREA", "LIGHTING", "CAMERA", "COLLISIONS")
L.TEX_DIR = MT.TEX_DIR = os.path.join(L.BLENDER_DIR, "textures", "niveau_03")
L.RENDER_DIR = os.path.join(L.BLENDER_DIR, "renders", "niveau_03")
L.EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", "niveau_03")
LEVEL_FILE = os.path.join(L.BLENDER_DIR, "levels", "niveau_03.blend")
WALKABLE_CATS = ("CAVE_FLOORS", "BRIDGES", "FINAL_AREA", "INTERACTIVE_ELEMENTS")

# ------------------------------------------------------------------ plan
CHAR_HEIGHT, CHAR_RADIUS = 1.0, 0.35
Z_DEEP, Z_ABYSS = -40.0, -30.0
COLORS = {"Orange": "#FF8A2A", "Bleu": "#3D8BFF", "Vert": "#3DDC5A", "Violet": "#A44DFF"}

# Corniches (contours parcourus dans le sens trigonométrique, dessus z)
FLOORS = {
    "Z1_Corniche_Depart": ([(-9, -12), (9, -12), (9.5, 13.8), (-9.5, 13.8)], 0.0),
    "Z1_Corniche_Nord": ([(-9.5, 21.2), (9.5, 21.2), (9, 39), (3.2, 40), (3.2, 47), (8.5, 48), (8.5, 56),
                          (-8.5, 56), (-8.5, 48), (-3.2, 47), (-3.2, 40), (-9, 39)], 0.0),
    "Z2_Corniche_Basse": ([(-6.5, 67), (6.5, 67), (6.5, 72.4), (-6.5, 72.4)], -0.6),   # sous l'arrivée du balancier
    "Z2_Corniche_Haute": ([(-8.5, 72), (8.5, 72), (8, 86), (-8, 86)], 3.2),
    "Z3_Caverne": ([(-11, 108), (11, 108), (11.5, 150), (-11.5, 150)], 4.0),
    "Z4_Corniche_Nord": ([(-8.5, 164), (8.5, 164), (8, 179), (2.6, 179.4), (2.6, 181.4), (-2.6, 181.4), (-2.6, 179.4),
                          (-8, 179)], 4.0),
}
DARK_PATH = [(0.0, 84.0, 3.2), (6.0, 90.5, 3.4), (2.0, 96.5, 3.6), (-4.0, 102.5, 3.8), (0.0, 109.5, 4.0)]
PLATEAU = (0.0, 191.0, 11.0, 4.0)                 # centre, rayon, dessus de la plate-forme finale
CHASMS = {"Z1": (14.0, 21.0), "Z2": (56.0, 67.0), "Z4": (150.0, 164.0)}   # y début / fin des gouffres

STALACTITE = (0.0, 61.5, 6.3)                     # anneau d'accroche (pointe de la stalactite)
NICHES = {"Orange": (-9.4, 115.0), "Bleu": (9.4, 121.5), "Vert": (-9.4, 128.0), "Violet": (9.4, 134.5)}
SOCLES = {"Orange": 270, "Bleu": 180, "Vert": 90, "Violet": 0}

MAIN_PATH = [
    (0.0, -8.0, 0.0), (0.0, 12.5, 0.0), (0.0, 22.5, 0.0), (0.0, 38.0, 0.0), (0.0, 44.0, 0.0), (0.0, 52.0, 0.0),
    (0.0, 55.5, 0.0), (0.0, 68.5, 0.0), (0.0, 74.0, 3.2), (0.0, 84.0, 3.2), (6.0, 90.5, 3.4), (2.0, 96.5, 3.6),
    (-4.0, 102.5, 3.8), (0.0, 109.5, 4.0), (0.0, 122.0, 4.0), (0.0, 136.0, 4.0), (0.0, 148.0, 4.0),
    (1.5, 157.0, 4.0), (0.0, 166.0, 4.0), (0.0, 178.0, 4.0), (0.0, 186.0, 4.0),
]
SPAWNS = {
    "SPAWN": [(-3.0, -6.0), (-1.0, -6.0), (1.0, -6.0), (3.0, -6.0)],
    "SPAWN_Z1": [(-3.0, -6.0), (-1.0, -6.0), (1.0, -6.0), (3.0, -6.0)],
    "SPAWN_Z2": [(-3.0, 50.5), (-1.0, 50.5), (1.0, 50.5), (3.0, 50.5)],
    "SPAWN_Z3": [(-3.0, 111.5), (-1.0, 111.5), (1.0, 111.5), (3.0, 111.5)],
    "SPAWN_Z4": [(-3.0, 145.0), (-1.0, 145.0), (1.0, 145.0), (3.0, 145.0)],
    "SPAWN_Z5": [(-3.0, 172.0), (-1.0, 172.0), (1.0, 172.0), (3.0, 172.0)],
}
SPAWN_LEVEL = {"SPAWN": 0.0, "SPAWN_Z1": 0.0, "SPAWN_Z2": 0.0, "SPAWN_Z3": 4.0, "SPAWN_Z4": 4.0, "SPAWN_Z5": 4.0}
CAM_OFFSET, CAM_LENS = (0.0, -12.0, 17.0), 35.0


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


def stalactite_builder(top, length, radius, seed, mat=0, sides=7):
    """Stalactite facettée : cône irrégulier pendu sous `top`."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    rows = 5
    rings = []
    for i in range(rows):
        t = i / rows
        rr = radius * (1 - t) ** 1.25 * rng.uniform(0.9, 1.1)
        z = top[2] - length * t
        off = Vector((rng.uniform(-0.1, 0.1), rng.uniform(-0.1, 0.1), 0)) * radius * t
        rings.append([mb.vert((top[0] + off.x + rr * math.cos(a), top[1] + off.y + rr * math.sin(a), z))
                      for a in (math.tau * k / sides + rng.uniform(-0.1, 0.1) for k in range(sides))])
    tip = mb.vert((top[0], top[1], top[2] - length))
    for ra, rb in zip(rings, rings[1:]):
        for k in range(sides):
            mb.face((ra[k], ra[(k + 1) % sides], rb[(k + 1) % sides], rb[k]), mat)
    for k in range(sides):
        mb.face((rings[-1][k], rings[-1][(k + 1) % sides], tip), mat)
    return mb


def predator_builder(length=5.5):
    """Prédateur des ténèbres : corps fuselé fantomatique, gueule, deux yeux (mat 0 corps, 1 yeux)."""
    mb = L.MeshBuilder()
    rng = random.Random(33)
    for i in range(7):
        t = i / 6
        r = length * 0.16 * math.sin(math.pi * (0.15 + 0.8 * t)) + 0.15
        A.blob_sphere(mb, (0.0, -length / 2 + length * t, 0.3 * math.sin(t * 3)), r, 0, rng, squash=(1.0, 1.2, 0.8), jitter=0.12)
    for x in (-0.35, 0.35):
        A.blob_sphere(mb, (x, length / 2 - 0.2, 0.45), 0.16, 1, rng, jitter=0.0)
    for k in range(4):
        A.tube(mb, [(0, -length / 2 + 0.6 * k, 0.4), (0.8 * (1 if k % 2 else -1), -length / 2 + 0.6 * k - 0.4, 1.2)],
               [0.12, 0.02], 4, 0)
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

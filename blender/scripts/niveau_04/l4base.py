"""Base du générateur du niveau 4 « La canopée ».

Réutilise les bibliothèques du niveau 2 (l2lib, l2materiaux, l2assets, l2props) en les pointant
sur LEVEL_04, et définit le plan du niveau et les générateurs propres à la canopée :
arbres géants, planchers autour des troncs, branches-passerelles, feuilles-plateformes,
nuages, traînées de vent et rapace.
Unités : mètres, Z vers le haut, progression vers +Y en montant (30 m → 48 m).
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

L.LEVEL = "LEVEL_04"
L.SCENE_NAME = "Chameleo_Niveau04"
L.CATEGORIES = ("ENVIRONMENT", "GIANT_TREES", "TREE_TRUNKS", "TREE_BRANCHES", "LEAVES", "LEAF_PLATFORMS",
                "WOODEN_STRUCTURES", "ROPE_BRIDGES", "VINES", "OBSTACLES", "INTERACTIVE_ELEMENTS", "WIND_ELEMENTS",
                "RAPTOR_ZONE", "CLOUDS", "PLAYER_SPAWNS", "TEMPORARY_CHARACTERS", "FINAL_AREA", "LIGHTING",
                "CAMERA", "COLLISIONS")
L.TEX_DIR = MT.TEX_DIR = os.path.join(L.BLENDER_DIR, "textures", "niveau_04")
L.RENDER_DIR = os.path.join(L.BLENDER_DIR, "renders", "niveau_04")
L.EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", "niveau_04")
LEVEL_FILE = os.path.join(L.BLENDER_DIR, "levels", "niveau_04.blend")
WALKABLE_CATS = ("WOODEN_STRUCTURES", "TREE_BRANCHES", "LEAF_PLATFORMS", "ROPE_BRIDGES", "FINAL_AREA")

# ------------------------------------------------------------------ plan
CHAR_HEIGHT, CHAR_RADIUS = 1.0, 0.35
JUMP_GAP_MAX, TONGUE_RANGE, CHAIN_LINK_MAX = 2.0, 9.0, 6.0
Z_CLOUDS = 18.0
TREES = {  # nom : (x, y, rayon du tronc au plancher, z du plancher, rayon extérieur du plancher)
    "T1": (0.0, 0.0, 4.5, 30.0, 11.0),
    "T2": (-6.0, 46.0, 5.0, 33.0, 10.0),
    "T3": (4.0, 78.0, 5.5, 36.0, 12.0),
    "T4": (-4.0, 112.0, 4.8, 38.0, 9.5),
    "T5": (6.0, 150.0, 5.2, 40.0, 10.5),
}
FINAL = (0.0, 190.0, 13.5, 48.0)   # souche monumentale : x, y, rayon du plateau, z
LEAF_COLORS = ("Orange", "Bleu", "Vert", "Violet")
RAMP_T5_FINAL = [(7.0, 159.8, 40.0), (13.0, 167.0, 42.6), (11.0, 174.0, 45.5), (4.0, 177.6, 48.0)]
BRIDGE_T3_T4 = ((2.0, 89.6, 36.0), (-3.0, 102.8, 38.0))
CAM_OFFSET, CAM_LENS = (0.0, -12.0, 17.0), 35.0
# Caméra de jeu par salle (plongée ≈ 50°) : vue de côté là où un tronc masquerait le groupe vu du sud
CAM_ZONES = [(44.0, (12.0, -6.0, 16.0)), (66.0, (14.0, -3.0, 14.0)), (92.0, (6.0, -11.0, 17.0)),
             (146.0, (13.0, -4.0, 15.0)), (1e9, (0.0, -12.0, 17.0))]   # (y maximal de la zone, décalage)
CAM_ROOMS = {"Z1": CAM_ZONES[0][1], "Z2": CAM_ZONES[1][1], "Z3": CAM_ZONES[2][1], "Z4": CAM_ZONES[3][1], "Z5": CAM_ZONES[4][1]}


def cam_offset(y):
    return next(off for y_max, off in CAM_ZONES if y <= y_max)
MAIN_PATH = [
    (0.0, -8.0, 30.0), (0.0, 9.5, 30.0), (-2.4, 13.9, 30.6), (-5.4, 17.7, 31.2), (-2.4, 21.5, 31.8),
    (0.6, 25.3, 32.4), (-2.4, 29.1, 33.0), (-2.4, 37.7, 33.0), (1.0, 46.0, 33.0), (0.3, 53.5, 33.0),
    (1.5, 69.5, 36.0), (11.0, 78.0, 36.0), (6.0, 88.0, 36.0), (2.0, 89.6, 36.0), (-3.0, 102.8, 38.0),
    (-2.0, 112.0, 38.0), (0.6, 120.0, 38.0), (5.8, 139.9, 40.0), (14.0, 150.0, 40.0), (7.0, 159.8, 40.0),
    (13.0, 167.0, 42.6), (11.0, 174.0, 45.5), (4.0, 177.6, 48.0), (0.0, 184.0, 48.0),
]
SPAWNS = {
    "SPAWN": [(-3.0, -8.0), (-1.0, -8.0), (1.0, -8.0), (3.0, -8.0)],
    "SPAWN_Z1": [(-3.0, -8.0), (-1.0, -8.0), (1.0, -8.0), (3.0, -8.0)],
    "SPAWN_Z2": [(-2.0, 38.8), (-0.5, 40.0), (0.6, 41.6), (1.4, 43.4)],
    "SPAWN_Z3": [(0.5, 69.6), (2.5, 69.0), (4.5, 68.8), (6.5, 69.2)],
    "SPAWN_Z4": [(-6.0, 104.2), (-4.4, 104.0), (-2.8, 104.2), (-1.2, 104.6)],
    "SPAWN_Z5": [(-3.0, 179.0), (-1.0, 178.4), (1.0, 178.4), (3.0, 179.0)],
}


def deck_z(name):
    return TREES[name][3]


# --------------------------------------------------------------- outils
def coll(cat, tag):
    return L.tagged(cat, tag)


def ring_pts(cx, cy, r, n, z, a0=0.0):
    return [Vector((cx + r * math.cos(a0 + math.tau * k / n), cy + r * math.sin(a0 + math.tau * k / n), z)) for k in range(n)]


def leaf_builder(length, width, seed, top=0, under=1, vein=2, cup=0.18, segs=9):
    """Feuille géante stylisée (pointe, nervure centrale en relief, légèrement creuse), pivot au centre."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    rows = []
    for i in range(segs + 1):
        t = i / segs
        y = (t - 0.5) * length
        w = width / 2 * (math.sin(math.pi * t) ** 0.75) * (1.0 - 0.25 * t)
        row = []
        for s in (-1.0, -0.5, 0.0, 0.5, 1.0):
            x = s * w
            z = cup * width * (abs(s) ** 2) - (0.06 if s == 0 else 0.0) * 0 + rng.uniform(-0.02, 0.02)
            row.append(mb.vert((x, y, z + (0.05 if s == 0 else 0.0))))
        rows.append(row)
    for i in range(segs):
        for j in range(4):
            mat = top
            mb.face((rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j]), mat)
    low = [[mb.vert((mb.verts[v][0], mb.verts[v][1], mb.verts[v][2] - 0.14)) for v in row] for row in rows]
    for i in range(segs):
        for j in range(4):
            mb.face((low[i][j], low[i + 1][j], low[i + 1][j + 1], low[i][j + 1]), under)
    for i in range(segs):
        for j in (0, 4):
            q = (rows[i][j], low[i][j], low[i + 1][j], rows[i + 1][j])
            mb.face(q if j == 0 else q[::-1], under)
    return mb


def leaf_mesh(name, length, width, seed, top_mat, under="M_Feuille_Dessous", vein="M_Nervure", cup=0.18):
    return A.asset(name, lambda: (leaf_builder(length, width, seed, cup=cup), [L.M(top_mat), L.M(under), L.M(vein)]))


def trunk_builder(x, y, r_deck, z_deck, z_top, seed, z_base=-45.0):
    """Tronc géant : évasé à la base, sillons d'écorce, légère courbure, mousse sur le dessus des renflements."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    sides, rows = 14, max(8, int((z_top - z_base) / 3.5))
    lean = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0.0)) * 1.2
    grid = []
    for i in range(rows + 1):
        t = i / rows
        z = z_base + (z_top - z_base) * t
        rz = r_deck * (1.0 + 0.9 * max(0.0, (0.35 - t)) / 0.35) * (1.0 - 0.45 * max(0.0, t - 0.75) / 0.25)
        c = Vector((x, y, z)) + lean * math.sin(t * math.pi)
        ring = []
        for k in range(sides):
            a = math.tau * k / sides
            groove = 1.0 + 0.09 * math.sin(5 * a + seed) + 0.05 * L.n3(a * 2, z * 0.15, seed)
            ring.append(mb.vert(c + Vector((math.cos(a), math.sin(a), 0.0)) * rz * groove))
        grid.append(ring)
    for i in range(rows):
        for k in range(sides):
            k1 = (k + 1) % sides
            mb.face((grid[i][k], grid[i][k1], grid[i + 1][k1], grid[i + 1][k]), 0)
    top = mb.vert((x, y, z_top + 0.6))
    for k in range(sides):
        mb.face((grid[-1][k], grid[-1][(k + 1) % sides], top), 1)
    return mb


def branch_builder(start, direction, length, radius, rise, seed, sides=8, mat=0):
    """Branche courbe qui s'affine (retourne aussi le point d'extrémité)."""
    rng = random.Random(seed)
    d = Vector(direction).normalized()
    pts, radii = [], []
    for i in range(7):
        t = i / 6
        p = Vector(start) + d * (length * t) + Vector((0, 0, rise * t * t)) + Vector((rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), 0))
        pts.append(p)
        radii.append(radius * (1.0 - 0.7 * t))
    mb = L.MeshBuilder()
    A.tube(mb, pts, radii, sides, mat)
    return mb, pts[-1]


def crown_builder(center, radius, seed, blobs=7):
    """Houppier : amas de blocs de feuillage facettés de 3 verts."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    c = Vector(center)
    for _ in range(blobs):
        off = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.35, 0.6))) * radius * 0.7
        A.blob_sphere(mb, tuple(c + off), radius * rng.uniform(0.45, 0.75), rng.choice((0, 1, 2)), rng,
                      squash=(1.0, 1.0, 0.72), jitter=0.16)
    return mb


def deck_builder(cx, cy, r_in, r_out, z, seed, openings=(), rail=True):
    """Plancher circulaire autour d'un tronc : planches rayonnantes, poutres, garde-corps avec ouvertures."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    n = int(math.tau * r_out / 0.55)
    for k in range(n):
        a0, a1 = math.tau * k / n + 0.008, math.tau * (k + 1) / n - 0.008
        ro = r_out * rng.uniform(0.96, 1.02)
        zz = z + rng.uniform(-0.03, 0.02)
        pts = [(r_in, a0), (ro, a0), (ro, a1), (r_in, a1)]
        top = [mb.vert((cx + r * math.cos(a), cy + r * math.sin(a), zz)) for r, a in pts]
        bot = [mb.vert((cx + r * math.cos(a), cy + r * math.sin(a), zz - 0.14)) for r, a in pts]
        mb.face(top, 0)
        for i in range(4):
            j = (i + 1) % 4
            mb.face((top[i], bot[i], bot[j], top[j]), 0)
    for k in range(8):
        a = math.tau * k / 8 + 0.2
        p0 = Vector((cx + r_in * math.cos(a), cy + r_in * math.sin(a), z - 2.6))
        p1 = Vector((cx + r_out * 0.92 * math.cos(a), cy + r_out * 0.92 * math.sin(a), z - 0.2))
        A.tube(mb, [p0, p1], [0.22, 0.16], 6, 1)
    if rail:
        posts = []
        steps = int(math.tau * r_out / 2.6)
        for k in range(steps):
            a = math.tau * k / steps
            if any(abs((math.degrees(a) - o + 180) % 360 - 180) < w for o, w in openings):
                posts.append(None)
                continue
            base = Vector((cx + (r_out - 0.3) * math.cos(a), cy + (r_out - 0.3) * math.sin(a), z))
            A.tube(mb, [base - Vector((0, 0, 0.3)), base + Vector((0, 0, 1.05))], [0.09, 0.08], 6, 1)
            posts.append(base)
        for k, p in enumerate(posts):
            q = posts[(k + 1) % len(posts)]
            if p is not None and q is not None:
                pts = [p.lerp(q, t) + Vector((0, 0, 0.95 - 0.12 * math.sin(math.pi * t))) for t in (0, 0.5, 1)]
                A.tube(mb, pts, 0.03, 4, 2, cap_end=False)
    return mb


def walkway_builder(points, half_w=2.3, thick=1.1, seed=0):
    """Branche-passerelle : grosse branche aplatie, dessus moussu marchable (largeur ≥ 3 m)."""
    pts = [Vector(p) for p in points]
    dense = [pts[0]]
    for a, b in zip(pts, pts[1:]):
        k = max(1, int((b - a).length / 1.2))
        dense.extend(a.lerp(b, j / k) for j in range(1, k + 1))
    mb = L.MeshBuilder()
    rings = []
    sides = 10
    for i, p in enumerate(dense):
        d = dense[min(i + 1, len(dense) - 1)] - dense[max(i - 1, 0)]
        d.z = 0
        d.normalize()
        side = Vector((-d.y, d.x, 0.0))
        taper = 1.0 + 0.25 * (1 - min(i, len(dense) - 1 - i) / max(1, len(dense) / 2))
        ring = []
        for k in range(sides):
            a = math.tau * k / sides
            off = side * (math.cos(a) * half_w * taper) + Vector((0, 0, (math.sin(a) - 1.0) * thick))
            if math.sin(a) > 0.5:
                off.z = -0.02 + 0.04 * L.n3(p.x * 0.5, p.y * 0.5, k)
            ring.append(mb.vert(p + off))
        rings.append(ring)
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(sides):
            k1 = (k + 1) % sides
            top = math.sin(math.tau * (k + 0.5) / sides) > 0.45
            mb.face((r0[k], r1[k], r1[k1], r0[k1]), 1 if top else 0)
    return mb


def cloud_builder(center, radius, seed, blobs=6):
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    c = Vector(center)
    for _ in range(blobs):
        off = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.2, 0.35))) * radius
        A.blob_sphere(mb, tuple(c + off), radius * rng.uniform(0.45, 0.8), 0, rng, squash=(1.3, 1.0, 0.55), jitter=0.12)
    return mb


def wind_streak_builder(start, direction, length, seed, width=0.35):
    """Traînée de vent stylisée : ruban courbe qui s'affine, UV v le long (opacité en dégradé)."""
    rng = random.Random(seed)
    d = Vector(direction).normalized()
    side = Vector((-d.y, d.x, 0.0))
    mb = L.MeshBuilder()
    prev = None
    n = 10
    for i in range(n + 1):
        t = i / n
        p = Vector(start) + d * length * t + side * math.sin(t * math.pi * 1.5 + seed) * 0.8 + Vector((0, 0, math.sin(t * math.pi) * 0.6))
        w = width * math.sin(math.pi * t)
        pair = (mb.vert(p + Vector((0, 0, w))), mb.vert(p - Vector((0, 0, w))))
        if prev:
            mb.face((prev[0], prev[1], pair[1], pair[0]), 0, [(t - 1 / n, 0), (t - 1 / n, 1), (t, 1), (t, 0)])
        prev = pair
    return mb


def raptor_builder(span=6.0):
    """Rapace stylisé (ailes déployées, regard vers +Y), silhouette facettée pâle."""
    mb = L.MeshBuilder()
    body = [(0.0, -1.6, 0.0, 0.15), (0.0, -0.8, 0.05, 0.45), (0.0, 0.3, 0.1, 0.55), (0.0, 1.2, 0.15, 0.35), (0.0, 1.8, 0.1, 0.12)]
    rings = []
    for x, y, z, r in body:
        rings.append([mb.vert((x + r * math.cos(a), y, z + r * 0.8 * math.sin(a))) for a in (math.tau * k / 6 for k in range(6))])
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(6):
            mb.face((r0[k], r1[k], r1[(k + 1) % 6], r0[(k + 1) % 6]))
    for s in (-1, 1):
        root_f, root_b = mb.vert((s * 0.4, 0.6, 0.2)), mb.vert((s * 0.4, -0.5, 0.2))
        mid_f, mid_b = mb.vert((s * span * 0.25, 0.7, 0.6)), mb.vert((s * span * 0.25, -0.7, 0.55))
        tip = mb.vert((s * span * 0.5, -0.4, 0.3))
        for q in ((root_f, mid_f, mid_b, root_b), (mid_f, tip, mid_b)):
            mb.face(q if s > 0 else q[::-1])
    tail = [mb.vert(p) for p in ((-0.5, -2.6, 0.0), (0.5, -2.6, 0.0), (0.0, -1.5, 0.05))]
    mb.face(tail)
    return mb

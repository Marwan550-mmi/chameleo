"""Outils communs des reprises artistiques (décembre 2026) des niveaux 1 et 3.

Tout ce qui est ajouté l'est dans des sous-collections REP_* (relançables) ; les décors sont fusionnés en quelques
maillages par salle et par matériau (peu d'objets pour Unity) et n'ont pas de collision, sauf les gros éléments
(souches, troncs, stalagmites) qui reçoivent une collision convexe. La couleur de base des matériaux est toujours
renseignée, car c'est elle que l'export FBX transmet à Unity.
"""
import math
import random

import bpy
from mathutils import Euler, Matrix, Vector, noise

L = MT = A = P = None       # bibliothèques du niveau 2, branchées par bind()


def bind(base):
    global L, MT, A, P
    L, MT, A, P = base.L, base.MT, base.A, base.P


# ------------------------------------------------------------------ matériaux

def ensure_material(name, color, **kw):
    """Crée (ou met à jour) un matériau M_* avec la même fabrique que les niveaux 2 à 4."""
    return MT.material(name, color, **kw)


def face_variation(objects, base_name, variants, scale=0.085, seed=0.0, min_nz=0.8):
    """Variation de teinte par facette sur les dessus (normale z > min_nz) qui portent `base_name`.

    variants : liste (nom_materiau, seuil_bas, seuil_haut) sur un bruit monde d'environ [-1, 1]. Les facettes hors
    seuils gardent le matériau de base. Idempotent : les facettes de la famille repartent du matériau de base.
    """
    counts = {name: 0 for name, _a, _b in variants}
    for ob in objects:
        me = ob.data
        names = [m.name if m else "" for m in me.materials]
        if base_name not in names:
            continue
        for name, _a, _b in variants:
            if name not in names:
                me.materials.append(L.M(name))
                names.append(name)
        ids = {n: i for i, n in enumerate(names)}
        family = {ids[base_name]} | {ids[n] for n, _a, _b in variants}
        mw = ob.matrix_world
        rot = mw.to_3x3()
        mats = []
        for p in me.polygons:
            idx = p.material_index
            if idx in family:
                idx = ids[base_name]
                if (rot @ p.normal).normalized().z > min_nz:
                    c = mw @ p.center
                    v = noise.noise(Vector((c.x * scale, c.y * scale, seed))) * 0.75 \
                        + noise.noise(Vector((c.x * scale * 3.1, c.y * scale * 3.1, seed + 7.0))) * 0.35
                    for name, lo, hi in variants:
                        if lo <= v < hi:
                            idx = ids[name]
                            counts[name] += 1
                            break
            mats.append(idx)
        me.polygons.foreach_set("material_index", mats)
        me.update()
    return counts


# ------------------------------------------------------------------ placement

def bbox_xy(ob):
    ws = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    return (min(w.x for w in ws), min(w.y for w in ws)), (max(w.x for w in ws), max(w.y for w in ws))


class Avoid:
    """Zones interdites aux décors : parcours, éléments interactifs, points d'apparition, objets déjà posés."""

    def __init__(self, main_path, path_band, root, extra_points=()):
        self.path = [(p[0], p[1]) for p in main_path]
        self.band = path_band
        self.boxes = []
        self.points = list(extra_points)
        for ob in root.all_objects:
            n = ob.name
            if ob.type == "MESH" and n.startswith(("INT_", "PLACEHOLDER_")):          # volumes TRIGGER_ : pas de gêne visuelle
                mn, mx = bbox_xy(ob)
                if (mx[0] - mn[0]) * (mx[1] - mn[1]) < 900:          # pas les grands volumes de chute
                    self.boxes.append((mn[0] - 1.2, mn[1] - 1.2, mx[0] + 1.2, mx[1] + 1.2))
            elif n.startswith(("INT_", "SPAWN")):
                t = ob.matrix_world.translation
                self.points.append((t.x, t.y, 1.6))
        self.placed = []

    def near_path(self, x, y, band=None):
        b = self.band if band is None else band
        return any(L.dist_to_segment(x, y, a, c)[0] < b for a, c in zip(self.path, self.path[1:]))

    def blocked(self, x, y, radius=0.6, band=None):
        if self.near_path(x, y, band):
            return True
        if any(x0 <= x <= x1 and y0 <= y <= y1 for x0, y0, x1, y1 in self.boxes):
            return True
        if any(math.hypot(x - px, y - py) < r + radius for px, py, r in self.points):
            return True
        return any(math.hypot(x - px, y - py) < r + radius for px, py, r in self.placed)

    def take(self, x, y, radius):
        self.placed.append((x, y, radius))


def existing_points(colls, radius=1.0, prefixes=None):
    """Positions des objets de décor déjà présents (arbres, buissons, rochers), pour ne pas les recouvrir."""
    out = []
    for c in colls:
        for ob in c.all_objects:
            if ob.type == "MESH" and (prefixes is None or ob.name.startswith(prefixes)):
                t = ob.matrix_world.translation
                out.append((t.x, t.y, radius))
    return out


class Merged:
    """Décors fusionnés : un maillage par clé (salle et famille), avec sa propre liste de matériaux."""

    def __init__(self):
        self.parts = {}

    def add(self, key, sub_mb, sub_mats, matrix):
        if key not in self.parts:
            self.parts[key] = (L.MeshBuilder(), [])
        mb, names = self.parts[key]
        for n in sub_mats:
            if n not in names:
                names.append(n)
        mb.add(sub_mb, matrix=matrix, mat_map={i: names.index(n) for i, n in enumerate(sub_mats)})

    def build(self, coll, props=None):
        made = []
        for key, (mb, names) in sorted(self.parts.items()):
            if not mb.faces:
                continue
            ob = L.mesh_object(key, mb, [L.M(n) for n in names], coll, (0, 0, 0), props=dict(props or {"collider": "none"}))
            L.shade_flat(ob.data)
            made.append(ob)
        return made


def place_matrix(x, y, z, rot=0.0, scale=1.0, tilt=(0.0, 0.0)):
    return Matrix.Translation((x, y, z)) @ Euler((tilt[0], tilt[1], rot)).to_matrix().to_4x4() @ Matrix.Scale(scale, 4)


# ------------------------------------------------------------------ générateurs de décor

def flower_cluster(rng, petal, heart="M_Fleur_Coeur", stem="M_Tige", count=7, radius=0.55):
    mb = L.MeshBuilder()
    for _ in range(count):
        a, r = rng.uniform(0, math.tau), radius * math.sqrt(rng.random())
        f = A.flower_builder(rng.randint(0, 99999), petal_mat=1, heart_mat=2, stem_mat=0, height=rng.uniform(0.22, 0.4))
        mb.add(f, matrix=place_matrix(math.cos(a) * r, math.sin(a) * r, 0.0, rng.uniform(0, math.tau), rng.uniform(1.2, 1.7)))
    return mb, [stem, petal, heart]


def mushroom_cluster(rng, cap, stalk="M_Champignon_Pied", count=4, radius=0.35, size=1.0):
    mb = L.MeshBuilder()
    for _ in range(count):
        a, r = rng.uniform(0, math.tau), radius * math.sqrt(rng.random())
        x, y = math.cos(a) * r, math.sin(a) * r
        h = rng.uniform(0.18, 0.42) * size
        A.tube(mb, [(x, y, -0.02), (x, y, h)], [0.05 * size, 0.04 * size], 6, 0, cap_end=False)
        A.blob_sphere(mb, (x, y, h - 0.02 * size), rng.uniform(0.12, 0.2) * size, 1, rng, squash=(1, 1, 0.55), jitter=0.08,
                      cut_below=-0.1)
    return mb, [stalk, cap]


def grass_tufts(rng, count=5, radius=0.6, mat="M_Herbe_Touffe"):
    mb = L.MeshBuilder()
    for _ in range(count):
        a, r = rng.uniform(0, math.tau), radius * math.sqrt(rng.random())
        g = A.grass_builder(rng.randint(0, 9999), blades=rng.randint(5, 8), height=rng.uniform(0.3, 0.6), mat=0)
        mb.add(g, matrix=place_matrix(math.cos(a) * r, math.sin(a) * r, 0.0, rng.uniform(0, math.tau)))
    return mb, [mat]


def stump(rng, radius=0.45, height=0.55, bark="M_Ecorce", wood="M_Souche"):
    mb = L.MeshBuilder()
    sides = 9
    ring0 = [mb.vert((math.cos(math.tau * k / sides) * radius * 1.25, math.sin(math.tau * k / sides) * radius * 1.25, -0.08))
             for k in range(sides)]
    ring1 = [mb.vert((math.cos(math.tau * k / sides) * radius * rng.uniform(0.95, 1.05),
                      math.sin(math.tau * k / sides) * radius * rng.uniform(0.95, 1.05), height * rng.uniform(0.85, 1.0)))
             for k in range(sides)]
    for k in range(sides):
        j = (k + 1) % sides
        mb.face((ring0[k], ring0[j], ring1[j], ring1[k]), 0)
    c = mb.vert((0, 0, height * 0.96))
    for k in range(sides):
        mb.face((ring1[k], ring1[(k + 1) % sides], c), 1)
    for k in range(3):        # racines
        a = math.tau * k / 3 + rng.uniform(-0.4, 0.4)
        A.tube(mb, [(math.cos(a) * radius * 0.8, math.sin(a) * radius * 0.8, 0.18),
                    (math.cos(a) * radius * 1.9, math.sin(a) * radius * 1.9, -0.05)], [0.13, 0.05], 5, 0)
    return mb, [bark, wood]


def log(rng, length=2.6, radius=0.28, bark="M_Ecorce", wood="M_Souche", moss="M_Mousse"):
    mb = L.MeshBuilder()
    A.tube(mb, [(-length / 2, 0, radius * 0.85), (length / 2, 0, radius * 0.8)], [radius, radius * 0.92], 8, 0,
           cap_end=True, cap_start=True)
    for sx in (-1, 1):        # cœur de bois clair aux extrémités
        x = sx * (length / 2 + 0.01)
        ring = [mb.vert((x, math.cos(math.tau * k / 8) * radius * 0.7, radius * 0.85 + math.sin(math.tau * k / 8) * radius * 0.7))
                for k in range(8)]
        cc = mb.vert((x + sx * 0.005, 0, radius * 0.85))
        for k in range(8):
            a, b = ring[k], ring[(k + 1) % 8]
            mb.face((a, b, cc) if sx > 0 else (b, a, cc), 1)
    for _ in range(4):        # touffes de mousse sur le dessus
        A.blob_sphere(mb, (rng.uniform(-length * 0.4, length * 0.4), rng.uniform(-0.05, 0.05), radius * 1.65),
                      rng.uniform(0.12, 0.2), 2, rng, squash=(1.4, 1.0, 0.5), jitter=0.1)
    return mb, [bark, wood, moss]


def flat_stone(rng, size=0.45, mat="M_Pierre_Gue", height=0.06):
    mb = L.MeshBuilder()
    n = 7
    top = [mb.vert((math.cos(math.tau * k / n + rng.uniform(-0.2, 0.2)) * size * rng.uniform(0.75, 1.1),
                    math.sin(math.tau * k / n + rng.uniform(-0.2, 0.2)) * size * rng.uniform(0.6, 0.95), height)) for k in range(n)]
    bot = [mb.vert((mb.verts[v][0] * 1.08, mb.verts[v][1] * 1.08, -0.06)) for v in top]
    c = mb.vert((0, 0, height + 0.015))
    for k in range(n):
        j = (k + 1) % n
        mb.face((top[k], top[j], c), 0)
        mb.face((bot[k], bot[j], top[j], top[k]), 0)
    return mb, [mat]


def leaf_litter(rng, count=10, radius=0.9, mats=("M_Feuillage_Automne", "M_Fleur_Jaune")):
    mb = L.MeshBuilder()
    for _ in range(count):
        a, r = rng.uniform(0, math.tau), radius * math.sqrt(rng.random())
        x, y = math.cos(a) * r, math.sin(a) * r
        d = rng.uniform(0, math.tau)
        u = Vector((math.cos(d), math.sin(d), 0)) * rng.uniform(0.09, 0.15)
        v = Vector((-u.y, u.x, 0)) * 0.6
        p = Vector((x, y, 0.03))
        mb.face((mb.vert(p - u), mb.vert(p + v), mb.vert(p + u), mb.vert(p - v)), rng.randint(0, len(mats) - 1))
    return mb, list(mats)


def ribbon(points, width, z_of, seed, amp=0.35, step=0.6, mat=0, taper=2.4, wander=0.35):
    """Sentier au sol : bords irréguliers, tracé qui ondule doucement, extrémités effilées, suit le relief.

    z_of(x, y) donne la hauteur du sol (None hors sol : le sentier s'interrompt, avec des bouts effilés).
    """
    rng = random.Random(seed)
    pts = [Vector((p[0], p[1], 0)) for p in points]
    dense = []
    for a, b in zip(pts, pts[1:]):
        n = max(1, int((b - a).length / step))
        dense += [a.lerp(b, k / n) for k in range(n)]
    dense.append(pts[-1])
    frames = []
    for i, p in enumerate(dense):
        q = dense[min(i + 1, len(dense) - 1)] - dense[max(i - 1, 0)]
        if q.length < 1e-6:
            q = Vector((1, 0, 0))
        side = Vector((-q.y, q.x, 0)).normalized()
        c = p + side * wander * noise.noise(Vector((p.x * 0.11, p.y * 0.11, seed + 3.0)))
        frames.append((c, side, z_of(c.x, c.y) is not None))
    runs, cur = [], []
    for f in frames:
        if f[2]:
            cur.append(f)
        elif cur:
            runs.append(cur)
            cur = []
    if cur:
        runs.append(cur)
    mb = L.MeshBuilder()
    for run in runs:
        dist = [0.0]
        for a, b in zip(run, run[1:]):
            dist.append(dist[-1] + (b[0] - a[0]).length)
        total = dist[-1]
        if total < 1.5:
            continue
        left, right = [], []
        for (c, side, _ok), d in zip(run, dist):
            k = min(1.0, d / taper, (total - d) / taper)
            k = k * k * (3 - 2 * k)
            for arr, s in ((left, 1), (right, -1)):
                w = width * 0.5 * max(0.05, k) * (1.0 + amp * noise.noise(Vector((c.x * 0.7 + s * 5.0, c.y * 0.7, seed))))
                o = c + side * s * w * rng.uniform(0.92, 1.08)
                z = z_of(o.x, o.y)
                arr.append(None if z is None else mb.vert((o.x, o.y, z)))
        for i in range(len(run) - 1):
            quad = (left[i], right[i], right[i + 1], left[i + 1])
            if any(v is None for v in quad):
                continue
            mb.face((quad[0], quad[1], quad[2]), mat)
            mb.face((quad[0], quad[2], quad[3]), mat)
    return mb


def rnd(seed):
    return random.Random(seed)


def floor_points(poly, count, min_dist, seed, margin):
    return L.scatter(L.ccw(L.resample(poly, 1.5)), count, min_dist, seed, margin=margin)


def edge_points(poly, step, seed, inset_min, inset_max):
    """Points le long du bord intérieur d'un sol (pour les décors de lisière)."""
    rng = random.Random(seed)
    loop = L.ccw(L.resample(poly, step))
    out = []
    for (x, y), n in zip(loop, L.vertex_normals(loop)):
        d = rng.uniform(inset_min, inset_max)
        out.append((x - n.x * d, y - n.y * d))
    return out


def purge():
    """Données orphelines (maillages, matériaux, images) : retirées avant l'export."""
    removed = 0
    for datas in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.curves, bpy.data.textures):
        for block in list(datas):
            if block.users == 0:
                datas.remove(block)
                removed += 1
    return removed

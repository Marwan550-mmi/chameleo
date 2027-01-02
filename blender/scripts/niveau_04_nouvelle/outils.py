"""Modelage de « L'archipel des vents » : géométrie à facettes franches, une couleur par face, une poignée de matériaux.

Tout le décor partage les mêmes matériaux ; la couleur est peinte par sommet (linéaire) et l'alpha porte le poids du vent
(0 : rigide, 1 : libre), lu par les shaders Chameleo/Archipel. Unités : mètres, Z vers le haut, on avance vers +Y.
"""
import math
import random

import bpy
import numpy as np
from mathutils import Vector, geometry, noise

DECOR, VENT, LUEUR, NUAGE, ORAGE = "M_Archipel_Decor", "M_Archipel_Vent", "M_Archipel_Lueur", "M_Archipel_Nuage", "M_Archipel_Orage"
COL = "M_Collision"
SINK = {}                                          # (morceau, matériau) -> blocs (sommets, faces, couleur par face, vent par sommet)


def rnd(seed):
    return random.Random(int(seed * 1009) % 1000003)


def lin(hex_str, k=1.0):
    h = hex_str.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return np.array([(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) * k for v in c])


def mix(a, b, t):
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def ramp(stops, t):
    """Dégradé [(position, couleur)…]."""
    if t <= stops[0][0]:
        return np.asarray(stops[0][1])
    for (a, ca), (b, cb) in zip(stops, stops[1:]):
        if t <= b:
            return mix(ca, cb, (t - a) / max(b - a, 1e-6))
    return np.asarray(stops[-1][1])


def n3(x, y, z=0.0, seed=0.0):
    return noise.noise(Vector((x + seed * 17.3, y + seed * 5.1, z + seed * 9.7)))


def put(chunk, mat, verts, faces, color, wind=0.0, jitter=0.05, seed=1.0, keep=None):
    """`color` : une couleur, ou une fonction (centre, normale) -> couleur. `jitter` : petite variation d'une facette à l'autre.
    `keep` : facettes gardées (les autres ne se voient jamais) ; la couleur des gardées ne change pas."""
    v = np.asarray(verts, dtype=float).reshape(-1, 3)
    faces = [tuple(int(i) for i in f) for f in faces]
    rng = rnd(seed + len(faces) * 0.13)
    cols = []
    for f in faces:
        if callable(color):
            p = v[list(f)]
            n = np.cross(p[1] - p[0], p[-1] - p[0])
            n = n / max(np.linalg.norm(n), 1e-9)
            c = color(p.mean(axis=0), n)
        else:
            c = color
        cols.append(np.asarray(c, dtype=float) * (1 + rng.uniform(-jitter, jitter)))
    w = np.full(len(v), float(wind)) if np.isscalar(wind) else np.asarray(wind, dtype=float)
    if keep is not None:
        faces, cols = [f for f, k in zip(faces, keep) if k], [c for c, k in zip(cols, keep) if k]
        if not faces:
            return
        used = sorted({i for f in faces for i in f})
        new = {i: k for k, i in enumerate(used)}
        v, w, faces = v[used], w[used], [tuple(new[i] for i in f) for f in faces]
    SINK.setdefault((chunk, mat), []).append((v, faces, np.asarray(cols).reshape(-1, 3), w))


def flush(collection, material_of, origin_of=None):
    """Un objet par (morceau, matériau), facettes plates ; les objets animés reçoivent leur pivot par `origin_of`."""
    for (chunk, mat), blocks in SINK.items():
        V, F, C, W, base = [], [], [], [], 0
        for v, f, c, w in blocks:
            V.append(v)
            F += [tuple(i + base for i in face) for face in f]
            C.append(c)
            W.append(w)
            base += len(v)
        V, C, W = np.vstack(V), np.vstack(C), np.concatenate(W)
        origin = np.asarray((origin_of or {}).get(chunk, (0, 0, 0)), dtype=float)
        me = bpy.data.meshes.new(f"{chunk}__{mat}")
        me.from_pydata((V - origin).tolist(), [], F)
        me.materials.append(material_of(mat))
        loops = np.empty(len(me.loops), dtype=np.int32)
        me.loops.foreach_get("vertex_index", loops)
        totals = np.empty(len(me.polygons), dtype=np.int32)
        me.polygons.foreach_get("loop_total", totals)
        poly = np.repeat(np.arange(len(totals)), totals)
        if mat != COL:
            face = C[poly]
            if mat in (NUAGE, ORAGE):                                  # nuages : couleur fondue d'une face à l'autre
                total, n = np.zeros((len(V), 3)), np.zeros(len(V))
                np.add.at(total, loops, face)
                np.add.at(n, loops, 1)
                face = (total / np.maximum(n, 1)[:, None])[loops]
            col = np.hstack([np.clip(face, 0, 1), np.clip(W[loops], 0, 1)[:, None]])
            me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="CORNER").data.foreach_set("color", col.ravel())
        me.polygons.foreach_set("use_smooth", np.full(len(me.polygons), mat in (NUAGE, ORAGE)))
        ob = bpy.data.objects.new(chunk if mat == COL else f"{chunk}__{mat.split('_')[-1]}", me)
        ob.location = origin
        collection.objects.link(ob)
    SINK.clear()


# ------------------------------------------------------------------ formes de base

_ICO = {}


def ico(subdiv):
    if subdiv not in _ICO:
        import bmesh
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
        bm.verts.index_update()
        _ICO[subdiv] = (np.array([v.co[:] for v in bm.verts]), [tuple(v.index for v in f.verts) for f in bm.faces])
        bm.free()
    return _ICO[subdiv]


def spin(v, a):
    c, s = math.cos(a), math.sin(a)
    v = np.asarray(v, dtype=float).reshape(-1, 3)
    return np.stack([v[:, 0] * c - v[:, 1] * s, v[:, 0] * s + v[:, 1] * c, v[:, 2]], axis=1)


def rock(chunk, center, radii, seed, color, mat=DECOR, cuts=9, depth=0.72, detail=2, wind=0.0, floor=None):
    """Bloc taillé : une sphère rabotée par des plans (grandes facettes nettes)."""
    dirs, faces = ico(detail)
    rng = rnd(seed + 0.37)
    v = dirs * np.array([1 + 0.12 * n3(d[0] * 1.3, d[1] * 1.3, d[2] * 1.3, seed) for d in dirs])[:, None]
    for k in range(cuts):
        z = rng.uniform(-0.3, 1.0) if k else 0.95
        a = rng.uniform(0, math.tau)
        s = math.sqrt(max(0, 1 - z * z))
        d = np.array([math.cos(a) * s, math.sin(a) * s, z])
        v = v - np.maximum(v @ d - rng.uniform(depth, 0.9), 0)[:, None] * d
    v = v * np.asarray(radii)
    if floor is not None:
        v[:, 2] = np.maximum(v[:, 2], floor)
    put(chunk, mat, v + np.asarray(center, dtype=float), faces, color, wind, seed=seed)


def ring(cx, cy, r, n, a0=0.0, ry=None):
    return [(cx + math.cos(a0 + math.tau * i / n) * r, cy + math.sin(a0 + math.tau * i / n) * (ry or r)) for i in range(n)]


def lathe(chunk, x, y, z, profile, sides, color, a0=0.0, mat=DECOR, wind=0.0, cap=True, squash=1.0):
    """Solide de révolution à pans : profil [(rayon, hauteur)…]."""
    V, F = [], []
    for r, h in profile:
        V += [(px, py, z + h) for px, py in ring(x, y, r, sides, a0, r * squash)]
    for i in range(len(profile) - 1):
        F += [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k) for k in range(sides)]
    if cap:
        F.append(tuple((len(profile) - 1) * sides + k for k in range(sides)))
    put(chunk, mat, V, F, color, wind, seed=x + y)


def box(chunk, center, size, color, turn=0.0, mat=DECOR, wind=0.0, taper=1.0, tilt=(0.0, 0.0)):
    """Pavé ; `taper` : dessus plus étroit ; `tilt` : décalage du dessus."""
    sx, sy, sz = (s / 2 for s in size)
    v = [(-sx, -sy, -sz), (sx, -sy, -sz), (sx, sy, -sz), (-sx, sy, -sz)]
    v += [(x * taper + tilt[0], y * taper + tilt[1], sz) for x, y, _ in v]
    put(chunk, mat, spin(v, turn) + np.asarray(center, dtype=float), [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)], color, wind,
        seed=center[0] + center[1] * 3)


def beam(chunk, a, b, r, color, sides=5, mat=DECOR, wind=0.0, r2=None):
    """Poutre, corde ou branche entre deux points."""
    path(chunk, [a, b], [r, r if r2 is None else r2], color, sides, mat, wind)


def path(chunk, pts, radii, color, sides=5, mat=DECOR, wind=0.0):
    pts = [Vector(p) for p in pts]
    n = len(pts)
    radii = [radii] * n if np.isscalar(radii) else radii
    V, W, ref = [], [], None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        r = ref if ref is not None else (Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0)))
        nn = (r - t * r.dot(t)).normalized()
        ref, bb = nn, t.cross(nn)
        V += [(p + (nn * math.cos(math.tau * k / sides) + bb * math.sin(math.tau * k / sides)) * radii[i])[:] for k in range(sides)]
        W += [wind[i] if not np.isscalar(wind) else wind] * sides
    F = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k) for i in range(n - 1) for k in range(sides)]
    F += [tuple(range(sides))[::-1], tuple((n - 1) * sides + k for k in range(sides))]
    put(chunk, mat, V, F, color, W, seed=pts[0].x + pts[0].y)


def inside(x, y, poly):
    r, j = False, len(poly) - 1
    for i in range(len(poly)):
        (xi, yi), (xj, yj) = poly[i], poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            r = not r
        j = i
    return r


def edge_dist(x, y, poly):
    best = 1e9
    for a, b in zip(poly, poly[1:] + poly[:1]):
        dx, dy = b[0] - a[0], b[1] - a[1]
        t = max(0.0, min(1.0, ((x - a[0]) * dx + (y - a[1]) * dy) / (dx * dx + dy * dy or 1e-9)))
        best = min(best, math.hypot(x - a[0] - t * dx, y - a[1] - t * dy))
    return best


def outline(cx, cy, rx, ry, seed, n=22, rough=0.1):
    """Contour d'île : ovale cassé, à grands pans."""
    rng = rnd(seed)
    return [(cx + math.cos(a) * rx * k, cy + math.sin(a) * ry * k)
            for a, k in ((math.tau * (i + rng.uniform(-0.22, 0.22)) / n, 1 + rng.uniform(-rough, rough)) for i in range(n))]


def band(line, half, seed, jag=0.14):
    """Ruban à bord cassé le long d'une ligne brisée (sentier)."""
    rng = rnd(seed)
    left, right = [], []
    for i, p in enumerate(line):
        a, b = Vector(line[max(i - 1, 0)]), Vector(line[min(i + 1, len(line) - 1)])
        t = (b - a).normalized()
        k = half * (1 + rng.uniform(-jag, jag))
        left.append((p[0] - t.y * k, p[1] + t.x * k))
        right.append((p[0] + t.y * k, p[1] - t.x * k))
    return left + right[::-1]

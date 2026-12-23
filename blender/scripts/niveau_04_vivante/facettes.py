"""Habillage de la map 4 dans le style des maps 1 à 3 : facettes franches, aplats, matériaux copiés de la grande forêt.

Remplace les formes de geo.py (`install`) sans toucher au plan : mêmes positions, mêmes noms d'objets, mêmes collisions.
Venon garde les formes d'origine de geo.py.
"""
import math
import random

import bpy
import numpy as np
from mathutils import Vector, geometry

import geo as G
from geo import n3

BARK, GRASS, LIGHT, DARK, EARTH = "M_Canopee_Ecorce", "M_Canopee_Sol", "M_Canopee_HerbeClaire", "M_Canopee_HerbeSombre", "M_Canopee_Terre"
ROCK, SLAB, SLAB_LIT, WOOD = "M_Canopee_Roche", "M_Canopee_Dalle", "M_Canopee_DalleClaire", "M_Canopee_Bois"
LEAVES, GOLD, FERN, TUFT = ("M_Canopee_FeuillageA", "M_Canopee_FeuillageB", "M_Canopee_FeuillageC"), "M_Canopee_FeuillageOr", "M_Canopee_Fougere", "M_Canopee_Touffe"
VEG, GLOW = "M_Canopee_Vegetal", "M_Canopee_Lueur"
PAINTED = {VEG, GLOW}                              # couleurs par sommet : un aplat par facette
WATER = ("M_Nappe", "M_Canopee_Rayon", "M_Canopee_Embrun")
UPRIGHT = {"M_Canopee_Touffe", "M_Canopee_Fougere", "M_Canopee_FeuillageOr"}
LIP = 0.34                                         # épaisseur de la bande d'herbe au bord des terrasses


def rnd(seed):
    return random.Random(int(seed * 1000) % 1000003)


# ------------------------------------------------------------------ objets : ombrage plat, UV en mètres

def flush(collection, material_of, origin_of=None):
    out = {}
    for (chunk, mat), blocks in G.SINK.items():
        verts, faces, cols, nrms, uvs = [], [], [], [], []
        base = 0
        for v, f, c, n, uv in blocks:
            verts.append(v)
            cols.append(c)
            faces += [tuple(int(i) + base for i in face) for face in f]
            nrms.append(n if n is not None else np.zeros_like(v))
            uvs.append(uv if uv is not None else np.full((len(v), 2), np.nan))
            base += len(v)
        V, C, N, U = np.vstack(verts), np.vstack(cols), np.vstack(nrms), np.vstack(uvs)
        origin = np.asarray((origin_of or {}).get(chunk, (0, 0, 0)), dtype=float)
        me = bpy.data.meshes.new(f"{chunk}__{mat}")
        me.from_pydata((V - origin).tolist(), [], faces)
        me.materials.append(material_of(mat))
        loops = np.empty(len(me.loops), dtype=np.int32)
        me.loops.foreach_get("vertex_index", loops)
        totals = np.empty(len(me.polygons), dtype=np.int32)
        me.polygons.foreach_get("loop_total", totals)
        pn = np.empty(len(me.polygons) * 3)
        me.polygons.foreach_get("normal", pn)
        pn = pn.reshape(-1, 3)
        poly = np.repeat(np.arange(len(totals)), totals)
        water = mat.startswith(WATER)
        ln = np.where(np.linalg.norm(N[loops], axis=1, keepdims=True) > 1e-6, N[loops], pn[poly]) if water else pn[poly]
        if mat in UPRIGHT:                             # brins et fougères : éclairés comme le sol, jamais noirs à contre-jour
            ln = pn[poly] * np.where(pn[poly][:, 2:] < 0, -0.45, 0.45) + np.array([0, 0, 1.0])
        ln = ln / np.maximum(np.linalg.norm(ln, axis=1, keepdims=True), 1e-9)
        axis = np.abs(pn).argmax(axis=1)[poly]
        p = V[loops]
        box = np.stack([np.where(axis == 0, p[:, 1], p[:, 0]), np.where(axis == 2, p[:, 1], p[:, 2])], axis=1)
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.where(np.isnan(U[loops]), box, U[loops]).ravel())
        if water or mat in PAINTED:
            tint = C[loops].copy()
            if mat in PAINTED:
                for k in range(3):
                    tint[:, k] = (np.bincount(poly, C[loops][:, k], len(totals)) / totals)[poly]
            attr = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="CORNER")
            attr.data.foreach_set("color", np.clip(tint, 0, 1).ravel())
        me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), dtype=bool))
        me.normals_split_custom_set(ln.tolist())
        name = chunk if chunk.startswith(("INT_", "SOL_")) and len([k for k in G.SINK if k[0] == chunk]) == 1 else f"{chunk}__{mat[10:] if mat.startswith('M_Canopee_') else mat[2:]}"
        ob = bpy.data.objects.new(name, me)
        ob.location = origin
        collection.objects.link(ob)
        out[name] = ob
    G.SINK.clear()
    return out


# ------------------------------------------------------------------ volumes taillés

def carve(center, radii, seed, cuts=9, depth=0.72, floor=None, detail=2):
    """Bloc taillé : une sphère à peu de faces, rabotée par des plans (grandes facettes nettes)."""
    dirs, faces = G.ico(detail)
    rng = rnd(seed + 0.37)
    v = dirs * np.array([1 + 0.12 * n3(d, seed, 1.3) for d in dirs])[:, None]
    for k in range(cuts):
        z = rng.uniform(-0.3, 1.0) if k else 0.95
        a = rng.uniform(0, math.tau)
        s = math.sqrt(max(0, 1 - z * z))
        d = np.array([math.cos(a) * s, math.sin(a) * s, z])
        over = v @ d - rng.uniform(depth, 0.9)
        v = v - np.maximum(over, 0)[:, None] * d
    v = v * np.asarray(radii)
    if floor is not None:
        v[:, 2] = np.maximum(v[:, 2], floor * radii[2])
    return v + np.asarray(center, dtype=float), faces


def split_top(chunk, v, faces, side, top, limit=0.72):
    """Le dessus d'un bloc est en herbe, ses flancs en roche : bord franc, aucune teinte intermédiaire."""
    up, rest = [], []
    for f in faces:
        a, b, c = v[f[0]], v[f[1]], v[f[2]]
        n = np.cross(b - a, c - a)
        (up if n[2] > limit * np.linalg.norm(n) else rest).append(f)
    if rest:
        G.put(chunk, side, v, rest, (1, 1, 1))
    if up:
        G.put(chunk, top, v, up, (1, 1, 1))


def blob(chunk, mat, center, radii, seed, color, top=None, subdiv=2, rough=0.3, freq=1.2, floor=None, wind=0.0, soft=False, ao=0.55):
    if mat in (ROCK, GRASS, BARK):
        v, f = carve(center, radii, seed, floor=floor)
        side = {ROCK: ROCK, GRASS: WOOD, BARK: BARK}[mat]
        if top is not None and mat != BARK and not chunk.startswith("INT_") and max(radii) > 0.6:
            split_top(chunk, v, f, side, GRASS if int(seed) % 3 else LIGHT)
        else:
            G.put(chunk, side, v, f, (1, 1, 1))
        return
    if mat == "M_Canopee_Embrun":                      # l'écume au pied des chutes : petits volumes blancs, opaques
        mat, color, top, radii = VEG, G.lin("#eefaf6"), None, [r * 0.8 for r in radii]
    dirs, faces = G.ico(1 if max(radii) < 0.45 else 2)
    k = np.array([1 + rough * 0.6 * G.fbm(d, seed, freq) for d in dirs])
    v = dirs * np.asarray(radii) * k[:, None]
    if floor is not None:
        v[:, 2] = np.maximum(v[:, 2], floor * radii[2])
    col = np.tile(np.asarray(color, dtype=float), (len(v), 1))
    if top is not None:
        col[dirs[:, 2] > 0.35] = top
    G.put(chunk, mat, v + np.asarray(center, dtype=float), faces, np.hstack([col, np.full((len(v), 1), wind)]))


def brownish(c):
    return c[0] >= c[1] * 1.05 >= c[2] and c[0] - c[2] > 0.02


def tube(chunk, mat, pts, radii, color, sides=8, seed=0.0, flute=0.0, flutes=5, moss=None, moss_at=0.35, wobble=0.12, soft=False,
         wind=0.0, tip=True, ao_base=0.0, twist=0.0):
    """Tronc, branche ou racine à pans : peu de côtés, cassures franches, bois brun sans mousse."""
    pts = [Vector(p) for p in pts]
    radii = list(radii)
    if mat == BARK:
        sides = min(sides, 8 if max(radii) > 1.5 else 6)
        if chunk.startswith("INT_") and not brownish(color):
            mat = VEG
        if len(pts) > 9:                               # moins d'anneaux : de vrais pans
            keep = sorted(set(list(range(0, len(pts), 2)) + [len(pts) - 1]))
            pts, radii = [pts[i] for i in keep], [radii[i] for i in keep]
    n = len(pts)
    V, ref = [], None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        t, nn, bb = G.frame(t, ref)
        ref = nn
        for k in range(sides):
            a = math.tau * k / sides + 0.35 * twist * i / max(n - 1, 1)
            d = nn * math.cos(a) + bb * math.sin(a)
            r = radii[i] * (1 + flute * 0.8 * n3((k * 1.7, i * 0.45, 0), seed) + min(wobble, 0.12) * n3((k * 3.1, i * 1.3, 4), seed))
            V.append((p + d * r)[:])
    F = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k) for i in range(n - 1) for k in range(sides)]
    if tip:
        V.append((pts[-1] + (pts[-1] - pts[-2]).normalized() * radii[-1] * 0.7)[:])
        F += [((n - 1) * sides + k, (n - 1) * sides + (k + 1) % sides, len(V) - 1) for k in range(sides)]
    else:
        F.append(tuple((n - 1) * sides + k for k in range(sides)))
    G.put(chunk, mat, V, F, (*np.clip(color, 0, 1), wind))
    return pts


# ------------------------------------------------------------------ végétation

def leaf_material(light, seed):
    if light[0] > light[1] * 0.95:                     # palier 3 : l'or n'est qu'un accent parmi les verts
        return (GOLD, LEAVES[2], LEAVES[0], LEAVES[2])[int(seed) % 4]
    return LEAVES[int(seed) % 3]


def foliage(chunk, center, radius, seed, dark, light, count=80, leaf=0.7, squash=0.72, wind=0.5, core=True, mat=VEG):
    """Houppier ou buisson : grosses masses anguleuses qui se chevauchent, chacune d'un seul vert."""
    rng = rnd(seed + 0.61)
    c = np.asarray(center, dtype=float)
    v, f = carve(c, (radius, radius * 0.95, radius * squash * 1.1), seed + 0.5, 11, 0.66, detail=1 if radius < 3 else 2)
    G.put(chunk, leaf_material(light, seed), v, f, (1, 1, 1))
    if radius < 0.8:
        return
    for k in range(2 if radius < 1.8 else 3):
        a = math.tau * (k + rng.uniform(0, 0.6)) / 3
        q = radius * rng.uniform(0.5, 0.66)
        o = c + np.array([math.cos(a) * radius * 0.72, math.sin(a) * radius * 0.72, radius * squash * rng.uniform(-0.2, 0.42)])
        v, f = carve(o, (q, q, q * squash * 1.15), seed + k * 1.9, 9, 0.66, detail=1)
        G.put(chunk, leaf_material(light, seed + k + 1), v, f, (1, 1, 1))


def fern(chunk, loc, size, seed, dark, light, fronds=8, wind=0.7):
    rng = rnd(seed + 0.2)
    lv, lf, _ = G.leaf_shape(1.0, 0.17, 3, 0.45, 0.55)
    for i in range(min(fronds, 8)):
        a = math.tau * i / min(fronds, 8) + rng.uniform(-0.2, 0.2)
        G.put(chunk, FERN if light[0] <= light[1] * 0.95 or int(seed) % 4 else GOLD, G.oriented(lv * size * rng.uniform(0.8, 1.15), loc, (math.cos(a), math.sin(a), 0.75), (0, 0, 1)), lf, (1, 1, 1))


def grass(chunk, loc, size, seed, dark, light, blades=9, spread=0.35, wind=1.0):
    rng = rnd(seed + 0.3)
    V, F = [], []
    for _ in range(min(blades, 6)):
        a, b = rng.uniform(0, math.tau), rng.uniform(0, math.tau)
        p = Vector(loc) + Vector((math.cos(a), math.sin(a), 0)) * spread * 0.6 * math.sqrt(rng.random())
        h = size * rng.uniform(0.7, 1.2)
        s, lean = Vector((-math.sin(b), math.cos(b), 0)) * size * 0.11, Vector((math.cos(b), math.sin(b), 0)) * h * rng.uniform(0.15, 0.5)
        i = len(V)
        V += [(p - s)[:], (p + s)[:], (p + lean + Vector((0, 0, h)))[:]]
        F.append((i, i + 1, i + 2))
    G.put(chunk, TUFT if light[0] <= light[1] * 0.95 or int(seed) % 4 else GOLD, V, F, (1, 1, 1))


def vine(chunk, pts, seed, bark, leafc, radius=0.05, leaf=0.26, step=1, wind=0.6):
    rng = rnd(seed + 0.4)
    path = G.curve(pts, 3)
    tube(chunk, BARK, path, [radius] * len(path), (0.3, 0.2, 0.1), 4, seed)
    lv, lf, _ = G.leaf_shape(leaf * 1.5, leaf * 0.5, 2, 0.4, 0.2)
    for i in range(1, len(path)):
        a = rng.uniform(0, math.tau)
        G.put(chunk, LEAVES[i % 3], G.oriented(lv, path[i], (math.cos(a), math.sin(a), -0.5), (0, 0, 1)), lf, (1, 1, 1))


# ------------------------------------------------------------------ sols

class Skin:
    """Habillage d'une terrasse : un matériau de fond et des surfaces à bord net (la dernière posée l'emporte)."""

    def __init__(self, base=GRASS, areas=(), marks=(), patches=True):
        self.base, self.areas, self.marks, self.patches = base, list(areas), list(marks), patches

    def at(self, x, y, areas):
        for poly, mat in reversed(areas):
            if G.inside(x, y, poly):
                return mat
        return self.base


def strip(line, half, seed, jag=0.16, step=1.5, ends=(1.0, 1.0)):
    """Bande à bord cassé le long d'une ligne (sentier, lit de ruisseau)."""
    path = G.curve([(x, y, 0) for x, y in line], 8)
    keep, run = [path[0]], 0.0
    for a, b in zip(path, path[1:]):
        run += (b - a).length
        if run >= step:
            keep.append(b)
            run = 0.0
    if (keep[-1] - path[-1]).length > 0.4:
        keep.append(path[-1])
    left, right = [], []
    w = [half * (ends[0] if i == 0 else ends[1] if i == len(keep) - 1 else 1) for i in range(len(keep))]
    for i, p in enumerate(keep):
        t = (keep[min(i + 1, len(keep) - 1)] - keep[max(i - 1, 0)]).normalized()
        s = Vector((-t.y, t.x, 0))
        left.append((p + s * w[i] * (1 + jag * 2 * n3((i * 1.9, 0, 0), seed)))[:2])
        right.append((p - s * w[i] * (1 + jag * 2 * n3((0, i * 1.9, 0), seed)))[:2])
    return left + right[::-1]


def ring(cx, cy, r, n=18, ry=None):
    return [(cx + math.cos(math.tau * i / n) * r, cy + math.sin(math.tau * i / n) * (ry or r)) for i in range(n)]


def patches_of(poly, seed, share=60.0):
    """Grands aplats d'herbe claire et sombre, comme dans la grande forêt."""
    rng = rnd(seed + 0.77)
    xs, ys = [p[0] for p in poly], [p[1] for p in poly]
    out = []
    for i in range(max(2, int((max(xs) - min(xs)) * (max(ys) - min(ys)) / share))):
        cx, cy, r, n = rng.uniform(min(xs), max(xs)), rng.uniform(min(ys), max(ys)), rng.uniform(2.2, 4.6), rng.randint(5, 7)
        a0 = rng.uniform(0, 6)
        out.append(([(cx + math.cos(a0 + math.tau * k / n) * r * rng.uniform(0.75, 1.2), cy + math.sin(a0 + math.tau * k / n) * r * rng.uniform(0.7, 1.1)) for k in range(n)], LIGHT if i % 2 else DARK))
    return out


def pillar(chunk, x, y, top, bottom, r, seed, cap=True):
    """Colonne de roche hexagonale coiffée d'herbe : la signature des falaises du jeu."""
    rng = rnd(seed + 0.9)
    n = rng.choice((5, 6, 6))
    a0 = rng.uniform(0, 6)
    base = [(math.cos(a0 + math.tau * k / n) * r * rng.uniform(0.85, 1.12), math.sin(a0 + math.tau * k / n) * r * rng.uniform(0.85, 1.12)) for k in range(n)]
    tilt = (rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12))
    rows = [(1.0, 0.0), (1.07, -0.3), (0.98, -0.32), (1.12, (bottom - top) * 0.45), (1.0, bottom - top)]
    V = [(x + px * k, y + py * k, top + dz + (px * tilt[0] + py * tilt[1] if i < 3 else 0)) for i, (k, dz) in enumerate(rows) for px, py in base]
    face = lambda i: [(i * n + k, (i + 1) * n + k, (i + 1) * n + (k + 1) % n, i * n + (k + 1) % n) for k in range(n)]
    green = (GRASS, LIGHT, GRASS)[int(seed) % 3] if cap else ROCK
    G.put(chunk, green, V, [tuple(range(n))] + face(0), (1, 1, 1))
    G.put(chunk, ROCK, V, face(1) + face(2) + face(3), (1, 1, 1))


def terrace(chunk, poly, height, bottom, paint, side, seed, grid=1.0, edge=0.9, bulge=0.6, taper=0.12, rows=6, side_mat=ROCK,
            top_mat=GRASS, moss=None, collide=True, holes=(), belt=None):
    skin = paint if isinstance(paint, Skin) else Skin()
    poly = G.resample(poly, 2.2)
    n = len(poly)
    rng = rnd(seed)
    areas = (patches_of(poly, seed) if skin.patches else []) + skin.areas
    pts, edges = [Vector(p) for p in poly], [(i, (i + 1) % n) for i in range(n)]
    for loop in [a for a, _ in areas] + skin.marks:
        i0 = len(pts)
        pts += [Vector(p) for p in loop]
        edges += [(i0 + k, i0 + (k + 1) % len(loop)) for k in range(len(loop))]
    xs, ys = [p[0] for p in poly], [p[1] for p in poly]
    step = max(grid, 1.0) * 2.0
    y = min(ys) + step * 0.5
    while y < max(ys):
        x = min(xs) + step * 0.5
        while x < max(xs):
            q = (x + rng.uniform(-0.3, 0.3) * step, y + rng.uniform(-0.3, 0.3) * step)
            if G.inside(*q, poly) and G.line_dist(*q, poly + [poly[0]])[0] > step * 0.4:
                pts.append(Vector(q))
            x += step
        y += step
    co, _, tris, *_ = geometry.delaunay_2d_cdt(pts, edges, [], 0, 1e-4)
    V = [(p.x, p.y, height(p.x, p.y)) for p in co]
    by = {}
    keep = []
    for t in tris:
        mx, my = sum(co[i].x for i in t) / 3, sum(co[i].y for i in t) / 3
        if not G.inside(mx, my, poly) or any(math.hypot(mx - hx, my - hy) < hr for hx, hy, hr in holes):
            continue
        a, b, c = (co[i] for i in t)
        if abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) < 1e-6:
            continue
        keep.append(t)
        by.setdefault(skin.at(mx, my, areas), []).append(t)
    for mat, f in by.items():
        G.put(chunk, mat, V, f, (1, 1, 1))
    if collide:
        G.put("COL_" + chunk, "M_Collision", V, keep, (1, 1, 1))
    # flancs : lèvre d'herbe épaisse, puis roche taillée en grands pans
    normals = []
    for i in range(n):
        d = (Vector(poly[(i + 1) % n]) - Vector(poly[i - 1])).normalized()
        normals.append(Vector((d.y, -d.x)))
    cx, cy = sum(xs) / n, sum(ys) / n
    tops = [height(*p) for p in poly]
    levels = 3 if bulge < 1.2 else 5
    S = []
    for r in range(levels + 2):
        for i, (px, py) in enumerate(poly):
            if r == 0:
                out, z, f = 0.0, tops[i], 0.0
            elif r == 1:
                out, z, f = 0.16, tops[i] - LIP * rng.uniform(0.8, 1.35), 0.0
            else:
                f = (r - 1) / levels
                z = tops[i] - LIP + (bottom - tops[i] + LIP) * f ** 1.2 + (rng.uniform(-0.6, 0.6) if r <= levels else 0)
                out = bulge * rng.uniform(-0.2, 1.3)
            S.append((px + normals[i].x * out + (cx - px) * taper * f, py + normals[i].y * out + (cy - py) * taper * f, z))
    band = lambda r: [(r * n + i, (r + 1) * n + i, (r + 1) * n + (i + 1) % n, r * n + (i + 1) % n) for i in range(n)]
    G.put(chunk, skin.base if skin.base in (GRASS, LIGHT, DARK) else side_mat, S, band(0), (1, 1, 1))
    G.put(chunk, side_mat, S, [t for r in range(1, levels + 1) for q in band(r) for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3]))], (1, 1, 1))
    if collide:
        G.put("COL_" + chunk, "M_Collision", S[:3 * n], band(0) + band(1), (1, 1, 1))
    if belt:                                            # colonnes en contrebas, tout autour
        for i, (px, py) in enumerate(poly):
            for k in range(2):
                r = rng.uniform(1.3, 2.3)
                o = r * 0.75 + 0.5 + k * 2.3
                x, y = px + normals[i].x * o + rng.uniform(-0.6, 0.6), py + normals[i].y * o + rng.uniform(-0.6, 0.6)
                if belt(x, y) and rng.random() < 0.8:
                    pillar(chunk + "_Colonnes", x, y, tops[i] - rng.uniform(1.3, 2.8) - k * rng.uniform(1.2, 3.0), bottom, r, seed * 100 + i * 3 + k)
    return poly


def slabs(chunk, line, z_of, seed, step=1.15, side=1.0, size=0.42):
    """Pas japonais : dalles de pierre à pans posées dans l'herbe, comme sur les rives des chutes."""
    rng = rnd(seed + 0.15)
    path = G.curve([(x, y, 0) for x, y in line], 8)
    run = 0.0
    for a, b in zip(path, path[1:]):
        run += (b - a).length
        if run < step:
            continue
        run = 0.0
        t = (b - a).normalized()
        q = a + Vector((-t.y, t.x, 0)) * rng.uniform(-0.45, 0.45) * side
        slab(chunk, q.x, q.y, z_of(q.x, q.y), size * rng.uniform(0.8, 1.3), rng.uniform(0, 6), SLAB if rng.random() < 0.6 else SLAB_LIT)


def slab(chunk, x, y, z, r, turn, mat, n=6, h=0.05):
    V = [(x + math.cos(turn + math.tau * k / n) * r * (1 if j else 1.06), y + math.sin(turn + math.tau * k / n) * r * (1 if j else 1.06), z + (h if j else -0.06)) for j in (0, 1) for k in range(n)]
    G.put(chunk, mat, V, [tuple(range(n, 2 * n))] + [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)], (1, 1, 1))


def pavement(chunk, cx, cy, z, rings, seed, gap=0.09, h=0.025):
    """Dallage rond : couronnes de pierres taillées séparées par des joints d'herbe."""
    rng = rnd(seed)
    for r0, r1, n in rings:
        turn = rng.uniform(0, 1)
        for i in range(n):
            a, b = turn + math.tau * i / n + gap / r1, turn + math.tau * (i + 1) / n - gap / r1
            m = (a + b) / 2
            top = [(r0, a), (r1, a), (r1 * 1.01, m), (r1, b), (r0, b), (r0, m)] if r0 > 0.1 else [(0, a), (r1, a), (r1 * 1.01, m), (r1, b)]
            k = len(top)
            V = [(cx + math.cos(t) * r, cy + math.sin(t) * r, z + dz) for dz in (h, -0.08) for r, t in top]
            G.put(chunk, SLAB_LIT if rng.random() < 0.35 else SLAB, V, [tuple(range(k)), *[(j, j + k, (j + 1) % k + k, (j + 1) % k) for j in range(k)]], (1, 1, 1))


def install():
    for f in (flush, blob, tube, foliage, fern, grass, vine, terrace):
        setattr(G, f.__name__, f)

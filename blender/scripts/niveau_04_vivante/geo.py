"""Modelage de la map 4 « La canopée vivante » : accumulateur de géométrie et formes organiques.

Chaque sommet porte une couleur linéaire (r, g, b) et un poids de vent (a) lus par le shader Chameleo/Canopee/Vegetal :
dégradés, ombres de contact et mousse sont peints dans la géométrie, et tout le décor tient dans une poignée de matériaux.
Unités : mètres, Z vers le haut, progression vers +Y.
"""
import math
import random

import bpy
import numpy as np
from mathutils import Vector, geometry, noise

SINK = {}                      # (morceau, matériau) -> listes de blocs
TILE = {"M_Canopee_Ecorce": 2.6, "M_Canopee_Sol": 4.0, "M_Canopee_Roche": 3.6}


def lin(hex_str, k=1.0):
    """Couleur #rrggbb (sRGB) en linéaire, multipliée par k."""
    h = hex_str.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return np.array([(v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) * k for v in c])


def mix(a, b, t):
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def n3(p, seed=0.0, f=1.0):
    return noise.noise(Vector((p[0] * f + seed * 17.3, p[1] * f + seed * 5.1, p[2] * f + seed * 9.7)))


def fbm(p, seed=0.0, f=1.0, octaves=3):
    s, a = 0.0, 1.0
    for _ in range(octaves):
        s += a * n3(p, seed, f)
        a *= 0.5
        f *= 2.1
    return s


def put(chunk, mat, verts, faces, colors, normals=None, uvs=None):
    """Ajoute un bloc. `normals` : par sommet (volumes doux, feuillages) ou None (facettes). `uvs` : par sommet (eau)."""
    v = np.asarray(verts, dtype=float).reshape(-1, 3)
    c = np.asarray(colors, dtype=float)
    if c.ndim == 1:
        c = np.tile(c, (len(v), 1))
    if c.shape[1] == 3:
        c = np.hstack([c, np.zeros((len(v), 1))])
    SINK.setdefault((chunk, mat), []).append((v, list(faces), c, None if normals is None else np.asarray(normals, dtype=float),
                                              None if uvs is None else np.asarray(uvs, dtype=float)))


def placed(verts, loc=(0, 0, 0), rot=0.0, scale=1.0):
    v = np.asarray(verts, dtype=float) * scale
    c, s = math.cos(rot), math.sin(rot)
    return np.stack([v[:, 0] * c - v[:, 1] * s, v[:, 0] * s + v[:, 1] * c, v[:, 2]], axis=1) + np.asarray(loc, dtype=float)


def turned(normals, rot):
    return placed(normals, rot=rot)


def flush(collection, material_of, origin_of=None):
    """Un objet par (morceau, matériau). Les objets animés reçoivent un pivot par origin_of."""
    out = {}
    for (chunk, mat), blocks in SINK.items():
        verts, faces, cols, nrms, uvs, has_n = [], [], [], [], [], []
        base = 0
        for v, f, c, n, uv in blocks:
            verts.append(v)
            cols.append(c)
            faces += [tuple(int(i) + base for i in face) for face in f]
            nrms.append(n if n is not None else np.zeros_like(v))
            has_n += [n is not None] * len(f)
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
        smooth = np.asarray(has_n)[poly]
        ln = np.where(smooth[:, None], N[loops], pn[poly])
        length = np.linalg.norm(ln, axis=1, keepdims=True)
        ln = np.where(length > 1e-6, ln / np.maximum(length, 1e-9), pn[poly])
        layer = me.uv_layers.new(name="UVMap")
        axis = np.abs(pn).argmax(axis=1)[poly]
        p = V[loops] / TILE.get(mat, 3.0)
        box = np.stack([np.where(axis == 0, p[:, 1], p[:, 0]), np.where(axis == 2, p[:, 1], p[:, 2])], axis=1)
        own = U[loops]
        layer.data.foreach_set("uv", np.where(np.isnan(own), box, own).ravel())
        attr = me.color_attributes.new(name="Col", type="FLOAT_COLOR", domain="CORNER")
        attr.data.foreach_set("color", np.clip(C[loops], 0, 1).ravel())
        me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), dtype=bool))
        me.normals_split_custom_set(ln.tolist())
        name = chunk if chunk.startswith(("INT_", "SOL_")) and len([k for k in SINK if k[0] == chunk]) == 1 else f"{chunk}__{mat[10:] if mat.startswith('M_Canopee_') else mat[2:]}"
        ob = bpy.data.objects.new(name, me)
        ob.location = origin
        collection.objects.link(ob)
        out[name] = ob
    SINK.clear()
    return out


# ------------------------------------------------------------------ volumes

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


def blob(chunk, mat, center, radii, seed, color, top=None, subdiv=2, rough=0.3, freq=1.2, floor=None, wind=0.0, soft=False, ao=0.55):
    """Volume organique : bruit fractal, dessus teinté `top` (mousse, lumière), dessous assombri."""
    dirs, faces = ico(subdiv)
    k = np.array([1 + rough * fbm(d, seed, freq) for d in dirs])
    v = dirs * np.asarray(radii) * k[:, None]
    if floor is not None:
        v[:, 2] = np.maximum(v[:, 2], floor * radii[2])
    up = np.clip(dirs[:, 2] * 0.5 + 0.5, 0, 1)
    shade = ao + (1 - ao) * up
    col = np.asarray(color)[None, :] * shade[:, None]
    if top is not None:
        t = np.clip((dirs[:, 2] + 0.25 * np.array([n3(d, seed + 3, 2.2) for d in dirs]) - 0.25) * 2.6, 0, 1)[:, None]
        col = col * (1 - t) + np.asarray(top)[None, :] * t
    col = np.hstack([col, np.full((len(v), 1), wind)])
    put(chunk, mat, v + np.asarray(center), faces, col, dirs if soft else None)


def frame(tangent, ref=None):
    t = Vector(tangent).normalized()
    r = Vector(ref) if ref is not None else (Vector((0, 0, 1)) if abs(t.z) < 0.92 else Vector((1, 0, 0)))
    n = (r - t * r.dot(t)).normalized()
    return t, n, t.cross(n)


def curve(pts, per=6):
    p = [Vector(v) for v in pts]
    p = [p[0] * 2 - p[1]] + p + [p[-1] * 2 - p[-2]]
    out = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1:i + 3]
        for k in range(per):
            t = k / per
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [p[-2].copy()]


def tube(chunk, mat, pts, radii, color, sides=8, seed=0.0, flute=0.0, flutes=5, moss=None, moss_at=0.35, wobble=0.12, soft=False,
         wind=0.0, tip=True, ao_base=0.0, twist=0.0):
    """Tube organique : cannelures (contreforts), torsion, mousse peinte sur le dessus."""
    pts = [Vector(p) for p in pts]
    n = len(pts)
    verts, cols, nrms = [], [], []
    ref = None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        t, nn, bb = frame(t, ref)
        ref = nn
        u = i / max(n - 1, 1)
        for k in range(sides):
            a = math.tau * k / sides
            d = nn * math.cos(a) + bb * math.sin(a)
            r = radii[i] * (1 + flute * (math.cos(flutes * a + twist * u + seed) * 0.6 + 0.4 * n3((math.cos(a) * 2, math.sin(a) * 2, u * 3), seed))
                            + wobble * n3(p + d, seed, 0.8))
            q = p + d * r
            c = np.asarray(color) * (0.82 + 0.32 * n3(q, seed + 2, 0.9))
            if flute:
                c = c * (0.78 + 0.3 * math.cos(flutes * a + twist * u + seed))
            c = c * (1 - ao_base * math.exp(-u * 9))
            if moss is not None:
                m = max(0.0, min(1.0, (d.z + 0.55 * n3(q, seed + 5, 0.55) - moss_at) * 3.0))
                c = mix(c, moss, m)
            verts.append(q)
            cols.append((*np.clip(c, 0, 1), wind * u))
            nrms.append(d)
    faces = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k)
             for i in range(n - 1) for k in range(sides)]
    if tip:
        verts.append(pts[-1] + (pts[-1] - pts[-2]).normalized() * radii[-1] * 0.7)
        cols.append(cols[-1])
        nrms.append((pts[-1] - pts[-2]).normalized())
        e = len(verts) - 1
        faces += [((n - 1) * sides + k, (n - 1) * sides + (k + 1) % sides, e) for k in range(sides)]
    put(chunk, mat, [tuple(v) for v in verts], faces, cols, [tuple(x) for x in nrms] if soft else None)
    return pts


# ------------------------------------------------------------------ feuilles et feuillages

VEG = "M_Canopee_Vegetal"


def leaf_shape(length, width, segs=3, fold=0.25, droop=0.3):
    """Feuille pointue pliée le long de sa nervure, vers +X ; renvoie sommets, faces, position 0..1 le long de la feuille."""
    v, f, t = [], [], []
    for i in range(segs + 1):
        u = i / segs
        w = width * math.sin(math.pi * min(0.97, u * 0.9 + 0.08)) ** 0.8 if i < segs else 0.0
        z = -droop * length * u * u
        v += [(u * length, -w, z + fold * w), (u * length, 0, z), (u * length, w, z + fold * w)]
        t += [u] * 3
    for i in range(segs):
        a, b = i * 3, i * 3 + 3
        f += [(a, b, b + 1, a + 1), (a + 1, b + 1, b + 2, a + 2)]
    return np.array(v, dtype=float), f, np.array(t)


def oriented(v, origin, forward, up):
    x = Vector(forward).normalized()
    u = Vector(up)
    y = u.cross(x)
    y = y.normalized() if y.length > 1e-5 else Vector((0, 1, 0))
    z = x.cross(y)
    m = np.array([x[:], y[:], z[:]])
    return v @ m + np.asarray(origin, dtype=float)


def foliage(chunk, center, radius, seed, dark, light, count=80, leaf=0.7, squash=0.72, wind=0.5, core=True, mat=VEG):
    """Houppier : cœur sombre et coquille de feuilles éclairées comme une sphère (normales radiales) : masse douce, bord découpé."""
    rng = random.Random(seed)
    c = np.asarray(center, dtype=float)
    if core:
        blob(chunk, mat, c, (radius * 0.8, radius * 0.8, radius * squash * 0.8), seed * 0.1, np.asarray(dark) * 0.75, None, 1, 0.22, 1.3, wind=wind * 0.6, soft=True)
    lv, lf, lt = leaf_shape(1.0, 0.34, 2)
    V, F, C, N = [], [], [], []
    for i in range(count):
        z = 1 - 1.75 * (i + 0.5) / count
        a = i * 2.39996 + rng.uniform(-0.3, 0.3)
        r = math.sqrt(max(0, 1 - z * z))
        d = Vector((math.cos(a) * r, math.sin(a) * r, z))
        bump = 1 + 0.22 * n3(d, seed * 0.13, 1.7)
        p = c + np.array([d.x, d.y, d.z * squash]) * radius * bump * rng.uniform(0.86, 1.04)
        out = (Vector((math.cos(a), math.sin(a), -0.35 + rng.uniform(-0.3, 0.3))) + d * 0.35).normalized()
        v = oriented(lv * leaf * rng.uniform(0.75, 1.3), p, out, d + Vector((0, 0, 0.35)))
        k = max(0.0, min(1.0, 0.5 + 0.55 * d.z + rng.uniform(-0.18, 0.18)))
        col = mix(dark, light, k)
        b = len(V) * len(lv)
        V.append(v)
        F += [tuple(q + b for q in fc) for fc in lf]
        C.append(np.hstack([col[None, :] * (0.86 + 0.24 * lt[:, None]), np.full((len(lv), 1), wind * 0.8) + 0.2 * lt[:, None] * wind]))
        N.append(np.tile((d + Vector((0, 0, 0.25))).normalized()[:], (len(lv), 1)))
    put(chunk, mat, np.vstack(V), F, np.vstack(C), np.vstack(N))


def fern(chunk, loc, size, seed, dark, light, fronds=8, wind=0.7):
    rng = random.Random(seed)
    for i in range(fronds):
        a = math.tau * i / fronds + rng.uniform(-0.25, 0.25)
        d, side = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        ln = size * rng.uniform(0.75, 1.15)
        V, F, C, N = [], [], [], []
        steps = 7
        for j in range(steps):
            t = (j + 0.6) / steps
            p = Vector(loc) + d * ln * t + Vector((0, 0, ln * (0.95 * t - 0.95 * t * t)))
            w = ln * 0.34 * math.sin(math.pi * min(0.96, t * 0.85 + 0.12))
            fw = (d + Vector((0, 0, 0.95 - 1.9 * t))).normalized()
            for s in (-1, 1):
                b = len(V)
                tipp = p + side * s * w + fw * w * 0.45 - Vector((0, 0, w * 0.22))
                V += [p - fw * w * 0.16, tipp, p + fw * w * 0.24]
                F.append((b, b + 1, b + 2) if s > 0 else (b + 2, b + 1, b))
                col = mix(dark, light, 0.25 + 0.7 * t)
                C += [(*(col * 0.7), wind * t * 0.5), (*col, wind * t), (*(col * 0.8), wind * t * 0.5)]
                N += [(Vector((0, 0, 1)) + d * 0.35)[:]] * 3
        put(chunk, VEG, [tuple(v) for v in V], F, C, N)


def grass(chunk, loc, size, seed, dark, light, blades=9, spread=0.35, wind=1.0):
    rng = random.Random(seed)
    V, F, C, N = [], [], [], []
    for _ in range(blades):
        a, r = rng.uniform(0, math.tau), spread * math.sqrt(rng.random())
        p = Vector(loc) + Vector((math.cos(a) * r, math.sin(a) * r, 0))
        b = rng.uniform(0, math.tau)
        lean = Vector((math.cos(b), math.sin(b), 0)) * rng.uniform(0.1, 0.45)
        h, w = size * rng.uniform(0.6, 1.2), size * 0.07
        s = Vector((-math.sin(b), math.cos(b), 0)) * w
        i = len(V)
        V += [p - s, p + s, p + lean * h * 0.45 + Vector((0, 0, h * 0.6)) + s * 0.7, p + lean * h * 0.45 + Vector((0, 0, h * 0.6)) - s * 0.7,
              p + lean * h * 1.1 + Vector((0, 0, h))]
        F += [(i, i + 1, i + 2, i + 3), (i + 3, i + 2, i + 4)]
        C += [(*dark, 0)] * 2 + [(*mix(dark, light, 0.6), wind * 0.5)] * 2 + [(*light, wind)]
        N += [(0, 0, 1)] * 5
    put(chunk, VEG, [tuple(v) for v in V], F, C, N)


def flower(chunk, loc, size, seed, petal, heart, petals=6, stem=1.0, tilt=None, mat=VEG, layers=1, open_k=1.0, stem_color=None):
    """Fleur à pétales pliés ; `open_k` 0 (bouton) à 1 (épanouie)."""
    rng = random.Random(seed)
    base = Vector(loc)
    top = base + Vector((rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), 1)) * stem * size * 2.0
    up = Vector(tilt) if tilt else Vector((rng.uniform(-0.3, 0.3), -0.45, 1)).normalized()
    if stem > 0:
        tube(chunk, VEG, [base, base.lerp(top, 0.5) + Vector((0.04, 0, 0)), top], [size * 0.07, size * 0.055, size * 0.05],
             stem_color if stem_color is not None else lin("#3f7d3a"), 4, wind=0.5, tip=False)
    t, nn, bb = frame(up)
    for layer in range(layers):
        lv, lf, lt = leaf_shape(size * (1 - 0.28 * layer), size * 0.36, 3, 0.35, 0.12)
        elev = 0.25 + 0.42 * layer + (1 - open_k) * (1.15 - 0.3 * layer)
        for i in range(petals):
            a = math.tau * (i + 0.5 * layer) / petals + rng.uniform(-0.06, 0.06)
            d = nn * math.cos(a) + bb * math.sin(a)
            fw = d * math.cos(elev) + t * math.sin(elev)
            v = oriented(lv, top, fw, t * math.cos(elev) - d * math.sin(elev))
            c = np.array([np.append(mix(np.asarray(heart) * 0.75 + np.asarray(petal) * 0.25, petal, min(1, x * 1.7)), 0.5) for x in lt])
            put(chunk, mat, v, lf, c, np.tile((t + d * 0.4)[:], (len(v), 1)))
    blob(chunk, mat, top + t * size * 0.08, (size * 0.17,) * 3, seed, heart, None, 1, 0.1, wind=0.5, soft=True, ao=0.8)


def mushroom(chunk, loc, size, seed, cap, under, stalk, spots=None, glow="M_Canopee_Lueur", lean=(0, 0), mat=VEG, squash=0.55):
    """Champignon : pied galbé, chapeau à bord ourlé, lamelles dessous (lumineuses), taches en relief."""
    rng = random.Random(seed)
    p = Vector(loc)
    h = size * 1.15
    top = p + Vector((lean[0], lean[1], 1)) * h
    mid = p.lerp(top, 0.5) + Vector((lean[0] * -0.15, lean[1] * -0.15, 0)) * size
    tube(chunk, mat, curve([p, mid, top], 3), [size * r for r in (0.27, 0.22, 0.18, 0.16, 0.15, 0.17, 0.2)], stalk, 8, seed, soft=True, wobble=0.1, tip=False, ao_base=0.4)
    sides, prof = 14, [(0.18, -0.02), (0.62, -0.13), (0.96, -0.16), (1.04, -0.04), (0.94, 0.2), (0.7, 0.42), (0.38, 0.55), (0.0, 0.6)]
    V, C, N, F = [], [], [], []
    for r, z in prof:
        for k in range(sides):
            a = math.tau * k / sides
            w = 1 + 0.05 * n3((math.cos(a), math.sin(a), 0), seed, 1.5)
            V.append((top.x + math.cos(a) * r * size * w, top.y + math.sin(a) * r * size * w, top.z + z * size * squash / 0.6))
            t = min(1, z / 0.5) if z > 0 else 0
            C.append((*(mix(np.asarray(cap) * 0.72, np.asarray(cap) * 1.15, t)), 0.12))
            N.append((math.cos(a) * r, math.sin(a) * r, 0.35 + z * 1.6))
    F = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k)
         for i in range(2, len(prof) - 1) for k in range(sides)]
    put(chunk, mat, V, F, C, N)
    gills = [(i * sides + k, i * sides + (k + 1) % sides, (i + 1) * sides + (k + 1) % sides, (i + 1) * sides + k) for i in range(2) for k in range(sides)]
    gc = [(*(np.asarray(under) * (0.7 + 0.5 * (k % 2))), 0.12) for _ in range(3) for k in range(sides)]
    put(chunk, glow or mat, V[:3 * sides], gills, gc, [(0, 0, -1)] * (3 * sides))
    if spots is not None:
        for _ in range(7):
            a, r = rng.uniform(0, math.tau), rng.uniform(0.15, 0.78)
            z = 0.6 * math.sqrt(max(0, 1 - (r / 1.04) ** 2)) - 0.03
            s = size * rng.uniform(0.07, 0.13)
            blob(chunk, glow or mat, (top.x + math.cos(a) * r * size, top.y + math.sin(a) * r * size, top.z + z * size * squash / 0.6), (s, s, s * 0.45), seed + a, spots, None, 1, 0.1, soft=True, wind=0.12, ao=0.9)


def vine(chunk, pts, seed, bark, leafc, radius=0.05, leaf=0.26, step=1, wind=0.6):
    rng = random.Random(seed)
    path = curve(pts, 4)
    tube(chunk, "M_Canopee_Ecorce", path, [radius * (1 - 0.5 * i / len(path)) for i in range(len(path))], bark, 5, seed, wind=wind)
    lv, lf, lt = leaf_shape(leaf, leaf * 0.38, 2)
    for i in range(1, len(path), step):
        for _ in range(2):
            a = rng.uniform(0, math.tau)
            d = Vector((math.cos(a), math.sin(a), rng.uniform(-0.8, 0.1)))
            c = np.asarray(leafc) * rng.uniform(0.7, 1.25)
            put(chunk, VEG, oriented(lv * rng.uniform(0.7, 1.3), path[i], d, (0, 0, 1)), lf,
                np.hstack([np.tile(np.clip(c, 0, 1), (len(lv), 1)), (0.5 + 0.5 * lt)[:, None] * wind]), np.tile((d.x * 0.5, d.y * 0.5, 1), (len(lv), 1)))


# ------------------------------------------------------------------ sols et eau

def inside(x, y, poly):
    r, j = False, len(poly) - 1
    for i in range(len(poly)):
        (xi, yi), (xj, yj) = poly[i], poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / (yj - yi) + xi:
            r = not r
        j = i
    return r


def line_dist(x, y, pts):
    best, at = 1e9, 0.0
    total = 0.0
    for a, b in zip(pts, pts[1:]):
        dx, dy = b[0] - a[0], b[1] - a[1]
        l2 = dx * dx + dy * dy or 1e-9
        t = max(0.0, min(1.0, ((x - a[0]) * dx + (y - a[1]) * dy) / l2))
        d = math.hypot(x - a[0] - t * dx, y - a[1] - t * dy)
        if d < best:
            best, at = d, total + t * math.sqrt(l2)
        total += math.sqrt(l2)
    return best, at


def outline(cx, cy, rx, ry, seed, n=40, rough=0.12, square=2.6):
    """Contour organique (superellipse bruitée), sens trigonométrique."""
    out = []
    for i in range(n):
        a = math.tau * i / n
        c, s = math.cos(a), math.sin(a)
        k = (abs(c) ** square + abs(s) ** square) ** (-1 / square)
        k *= 1 + rough * n3((c * 1.6, s * 1.6, 0), seed, 1.3)
        out.append((cx + c * k * rx, cy + s * k * ry))
    return out


def resample(poly, step):
    out = []
    for i in range(len(poly)):
        a, b = Vector(poly[i]), Vector(poly[(i + 1) % len(poly)])
        n = max(1, round((b - a).length / step))
        out += [tuple(a.lerp(b, k / n)) for k in range(n)]
    return out


def terrace(chunk, poly, height, bottom, paint, side, seed, grid=1.0, edge=0.9, bulge=0.6, taper=0.12, rows=6, side_mat="M_Canopee_Roche",
            top_mat="M_Canopee_Sol", moss=None, collide=True, holes=()):
    """Terrasse : dessus maillé finement (relief, lit de ruisseau, sentier peints), lèvre d'herbe, flancs rocheux striés et moussus."""
    poly = resample(poly, edge)
    n = len(poly)
    rng = random.Random(seed)
    xs, ys = [p[0] for p in poly], [p[1] for p in poly]
    pts = [Vector(p) for p in poly]
    edges = [(i, (i + 1) % n) for i in range(n)]
    y = min(ys) + grid * 0.5
    row = 0
    while y < max(ys):
        x = min(xs) + (row % 2) * grid * 0.5
        while x < max(xs):
            q = (x + rng.uniform(-0.2, 0.2) * grid, y + rng.uniform(-0.2, 0.2) * grid)
            if inside(*q, poly) and line_dist(*q, poly + [poly[0]])[0] > grid * 0.5:
                pts.append(Vector(q))
            x += grid
        y += grid * 0.87
        row += 1
    co, _, tris, orig, _, _ = geometry.delaunay_2d_cdt(pts, edges, [], 0, 1e-5)
    V = [(p.x, p.y, height(p.x, p.y)) for p in co]
    tris = [t for t in tris if inside(sum(co[i].x for i in t) / 3, sum(co[i].y for i in t) / 3, poly)
            and not any(math.hypot(sum(co[i].x for i in t) / 3 - hx, sum(co[i].y for i in t) / 3 - hy) < hr for hx, hy, hr in holes)]
    put(chunk, top_mat, V, tris, [paint(*v) for v in V], None)
    if collide:
        put("COL_" + chunk, "M_Collision", V, tris, (1, 1, 1))
    nrm = []
    for i in range(n):
        a, b = Vector(poly[i - 1]), Vector(poly[(i + 1) % n])
        d = (b - a).normalized()
        nrm.append(Vector((d.y, -d.x)))
    cx, cy = sum(xs) / n, sum(ys) / n
    SV, SC = [], []
    tops = [height(*p) for p in poly]
    for r in range(rows + 1):
        f = r / rows
        for i, (px, py) in enumerate(poly):
            z = tops[i] - (tops[i] - bottom) * f ** 1.15
            q = (px, py, z)
            off = 0.0 if r == 0 else bulge * (0.55 + 1.5 * fbm(q, seed, 0.22, 3)) * min(1, f * 5) + 0.25 * math.sin(z * 2.1 + n3(q, seed, 0.3) * 4)
            x2 = px + nrm[i].x * off + (cx - px) * taper * f
            y2 = py + nrm[i].y * off + (cy - py) * taper * f
            SV.append((x2, y2, z))
            c = np.asarray(side) * (0.75 + 0.5 * n3(q, seed + 1, 0.5) + 0.12 * math.sin(z * 3.3)) * (1 - 0.5 * f)
            if moss is not None:
                m = max(0, min(1, 1.25 - f * 3.2 + 0.9 * n3(q, seed + 8, 0.45)))
                c = mix(c, moss, m)
            SC.append((*np.clip(c, 0, 1), 0))
    F = [(r * n + i, (r + 1) * n + i, (r + 1) * n + (i + 1) % n, r * n + (i + 1) % n) for r in range(rows) for i in range(n)]
    put(chunk, side_mat, SV, F, SC)
    if collide:
        put("COL_" + chunk, "M_Collision", SV[:3 * n], F[:2 * n], (1, 1, 1))
    return poly


def ribbon(chunk, mat, pts, widths, z_of=None, seed=0.0, across=6, per=5, foam_edge=True, bulge=0.0, tint=(1, 1, 1), speed=1.0):
    """Eau qui suit une ligne : UV en mètres dans le sens du courant ; r = écume des bords, g = vitesse, a = opacité aux deux bouts."""
    path = curve(pts, per)
    n = len(path)
    ln = [0.0]
    for a, b in zip(path, path[1:]):
        ln.append(ln[-1] + (b - a).length)
    V, U, C, N = [], [], [], []
    for i, p in enumerate(path):
        t = (path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized()
        flat = Vector((t.x, t.y, 0))
        side = Vector((flat.y, -flat.x, 0)).normalized() if flat.length > (0.3 if i else 0.02) else (side if i else Vector((1, 0, 0)))
        if i and side.dot(before) < 0:                         # chute presque verticale : la nappe ne se retourne jamais
            side = -side
        before = side
        nn = side.cross(t).normalized()
        u = i / (n - 1) * (len(widths) - 1)
        k = min(int(u), len(widths) - 2)
        w = widths[k] + (widths[k + 1] - widths[k]) * (u - k)
        for j in range(across + 1):
            s = -1 + 2 * j / across
            e = 1 + 0.1 * n3((ln[i] * 0.35, s * 3, 0), seed)
            q = p + side * s * w * e + nn * (bulge * (1 - s * s) + bulge * 0.35 * n3((s * 2.5, ln[i] * 0.2, 0), seed + 2))
            if z_of:
                q.z = z_of(q.x, q.y)
            V.append(q[:])
            U.append((s * w, ln[i]))
            C.append((abs(s) ** 3 if foam_edge else 0.0, min(1, abs(t.z) * 1.2), 0, 1))
            N.append(nn[:])
    F = [(i * (across + 1) + j, i * (across + 1) + j + 1, (i + 1) * (across + 1) + j + 1, (i + 1) * (across + 1) + j)
         for i in range(n - 1) for j in range(across)]
    a, b, c = (Vector(V[k]) for k in F[0][:3])
    if (b - a).cross(c - a).dot(Vector(N[0])) < 0:
        F = [f[::-1] for f in F]
    put(chunk, mat, V, F, C, N, U)


def pool(chunk, mat, poly, z, seed=0.0, rim=1.0):
    """Nappe calme : éventail en anneaux ; r = écume de rive."""
    cx, cy = sum(p[0] for p in poly) / len(poly), sum(p[1] for p in poly) / len(poly)
    n, rings = len(poly), [0.0, 0.45, 0.8, 1.0]
    V, C, U = [], [], []
    for r in rings:
        for x, y in poly:
            q = (cx + (x - cx) * r, cy + (y - cy) * r)
            V.append((*q, z))
            U.append(q)
            C.append((max(0, (r - 0.75) * 4) * rim, 0.0, 0, 1))
    F = [(r * n + i, (r + 1) * n + i, (r + 1) * n + (i + 1) % n, r * n + (i + 1) % n) for r in range(len(rings) - 1) for i in range(n)]
    put(chunk, mat, V, F, C, [(0, 0, 1)] * len(V), U)

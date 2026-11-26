"""Générateurs d'éléments stylisés low-poly du niveau 2.

Chaque générateur renvoie un MeshBuilder (+ matériaux) ou un mesh partagé
(instances liées : même mesh pour plusieurs objets, échelle d'objet à 1).
"""
import math
import random

import bmesh
import bpy
from mathutils import Matrix, Vector

import l2lib as L

UP = Vector((0.0, 0.0, 1.0))


def asset(name, factory):
    """Mesh partagé (instances liées) : créé une seule fois puis réutilisé."""
    me = bpy.data.meshes.get(name)
    if me is None:
        mb, mats = factory()
        me = mb.build(name, mats)
    return me


def instance(name, me, coll, loc, rot_z=0.0, tilt=(0.0, 0.0), props=None):
    return L.new_object(name, me, coll, loc, (tilt[0], tilt[1], rot_z), props)


# ----------------------------------------------------------- primitives

_ICO = {}


def ico_data(subdiv):
    if subdiv not in _ICO:
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
        bm.verts.index_update()
        _ICO[subdiv] = ([tuple(v.co) for v in bm.verts], [tuple(v.index for v in f.verts) for f in bm.faces])
        bm.free()
    return _ICO[subdiv]


def blob_sphere(mb, center, radius, mat, rng, squash=(1.0, 1.0, 1.0), jitter=0.15, subdiv=1,
                uv_scale=None, cut_below=None):
    verts, faces = ico_data(subdiv)
    base = len(mb.verts)
    cx, cy, cz = center
    for x, y, z in verts:
        k = 1.0 + rng.uniform(-jitter, jitter)
        zz = z if cut_below is None else max(z, cut_below)
        mb.vert((cx + x * radius * squash[0] * k, cy + y * radius * squash[1] * k, cz + zz * radius * squash[2] * k))
    for f in faces:
        uv = None
        if uv_scale:
            uv = [(mb.verts[base + i][0] * uv_scale, mb.verts[base + i][2] * uv_scale) for i in f]
        mb.face([base + i for i in f], mat, uv)


def box(mb, c, ux, uy, uz, mat):
    """Boîte orientée : c centre, ux/uy/uz demi-axes (repère direct)."""
    c = Vector(c)
    ids = [mb.vert(c + ux * sx + uy * sy + uz * sz) for sz in (-1, 1) for sy in (-1, 1) for sx in (-1, 1)]
    for quad in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
        mb.face([ids[i] for i in quad], mat)


def tube(mb, pts, radii, sides, mat, cap_end=True, cap_start=False, closed=False):
    """Tube le long d'une polyligne 3D (troncs, cordes, tiges, anneaux si closed=True)."""
    pts = [Vector(p) for p in pts]
    count = len(pts)
    rad = list(radii) if isinstance(radii, (list, tuple)) else [radii] * count
    rings = []
    for i, p in enumerate(pts):
        if closed:
            d = pts[(i + 1) % count] - pts[i - 1]
        elif i == 0:
            d = pts[1] - p
        elif i == count - 1:
            d = p - pts[i - 1]
        else:
            d = pts[i + 1] - pts[i - 1]
        d.normalize()
        ref = Vector((1.0, 0.0, 0.0)) if abs(d.z) > 0.9 else UP
        a = d.cross(ref).normalized()
        b = d.cross(a).normalized()
        rings.append([mb.vert(p + (a * math.cos(t) + b * math.sin(t)) * rad[i])
                      for t in (math.tau * k / sides for k in range(sides))])
    spans = count if closed else count - 1
    for i in range(spans):
        r0, r1 = rings[i], rings[(i + 1) % count]
        for k in range(sides):
            k1 = (k + 1) % sides
            mb.face((r0[k], r0[k1], r1[k1], r1[k]), mat)
    if not closed:
        if cap_end:
            tip = mb.vert(pts[-1] + (pts[-1] - pts[-2]).normalized() * rad[-1] * 0.4)
            for k in range(sides):
                mb.face((rings[-1][k], rings[-1][(k + 1) % sides], tip), mat)
        if cap_start:
            tip = mb.vert(pts[0])
            for k in range(sides):
                mb.face((rings[0][(k + 1) % sides], rings[0][k], tip), mat)
    return rings


def circle_pts(center, radius, n, axis="Z"):
    cx, cy, cz = center
    out = []
    for k in range(n):
        t = math.tau * k / n
        c, s = radius * math.cos(t), radius * math.sin(t)
        if axis == "Z":
            out.append((cx + c, cy + s, cz))
        elif axis == "Y":
            out.append((cx + c, cy, cz + s))
        else:
            out.append((cx, cy + c, cz + s))
    return out


# --------------------------------------------------------------- îles

def island(name, outline, ztop, z_bottom, coll, *, materials=None, step=1.6, inner=2.4,
           top_amp=0.11, lip=0.35, lip_out=0.2, side_amp=0.35, taper=0.12, row_h=2.8,
           seed=0, point_bottom=False, top_mat_fn=None, top_mat=0, lip_mat=0, side_mat=1, props=None):
    """Île / falaise low-poly : dessus triangulé (marchable), rebord d'herbe, flancs rocheux."""
    mats = materials or [L.M("M_Herbe"), L.M("M_Roche")]
    zf = ztop if callable(ztop) else (lambda x, y, _z=ztop: _z)
    poly = L.ccw(L.resample(outline, step))
    n = len(poly)
    coords, tris, border = L.triangulate_polygon(poly, inner, seed)
    border_out = set(border.values())
    mb = L.MeshBuilder()
    ids = []
    for i, (x, y) in enumerate(coords):
        z = zf(x, y)
        if i not in border_out:
            z += top_amp * L.n3(x * 0.31, y * 0.31, seed * 0.71)
        ids.append(mb.vert((x, y, z)))
    for f in tris:
        cx_f = sum(coords[k][0] for k in f) / 3.0
        cy_f = sum(coords[k][1] for k in f) / 3.0
        mat = top_mat_fn(cx_f, cy_f) if top_mat_fn else top_mat
        mb.face([ids[k] for k in f], mat, [(coords[k][0] * 0.25, coords[k][1] * 0.25) for k in f])
    prev = [ids[border[i]] if i in border else mb.vert((poly[i][0], poly[i][1], zf(*poly[i]))) for i in range(n)]
    zt = [zf(*p) for p in poly]
    nrm = L.vertex_normals(poly)
    cx, cy = L.centroid(poly)
    depth = max(zt) - z_bottom
    n_rows = max(2, math.ceil(depth / row_h))
    perim = [0.0]
    for i in range(1, n + 1):
        perim.append(perim[-1] + L.dist2(poly[i - 1], poly[i % n]))
    prev_z = zt[:]
    for r in range(1, n_rows + 2):
        cur, cur_z = [], []
        for i, (x, y) in enumerate(poly):
            nx, ny = nrm[i]
            if r == 1:
                z = zt[i] - lip
                hx, hy = x + nx * lip_out, y + ny * lip_out
            else:
                f = (r - 1) / n_rows
                z = zt[i] - lip - f * (zt[i] - lip - z_bottom)
                off = lip_out + side_amp * 1.6 * L.n3(x * 0.23, y * 0.23, z * 0.29 + seed)
                hx = x + nx * off + (cx - x) * taper * f
                hy = y + ny * off + (cy - y) * taper * f
            cur.append(mb.vert((hx, hy, z)))
            cur_z.append(z)
        mat = lip_mat if r == 1 else side_mat
        for i in range(n):
            j = (i + 1) % n
            u0, u1 = perim[i] * 0.25, perim[i + 1] * 0.25
            mb.face((prev[i], cur[i], cur[j]), mat, [(u0, prev_z[i] * 0.25), (u0, cur_z[i] * 0.25), (u1, cur_z[j] * 0.25)])
            mb.face((prev[i], cur[j], prev[j]), mat, [(u0, prev_z[i] * 0.25), (u1, cur_z[j] * 0.25), (u1, prev_z[j] * 0.25)])
        prev, prev_z = cur, cur_z
    tip = mb.vert((cx, cy, z_bottom - (depth * 0.35 if point_bottom else 0.0)))
    for i in range(n):
        mb.face((prev[i], tip, prev[(i + 1) % n]), side_mat)
    p = {"collider": "mesh", "walkable": 1}
    p.update(props or {})
    return L.mesh_object(name, mb, mats, coll, (cx, cy, zf(cx, cy)), props=p)


# ----------------------------------------------------- roches et colonnes

COL_RADII = (0.8, 1.25, 1.8)
COL_HEIGHTS = (3.0, 6.0, 10.0, 16.0, 24.0, 38.0)


def column_mesh(r_idx, h_idx, shape):
    """Colonne de roche prismatique (basalte stylisé), sommet moussu, pivot à la base."""
    name = f"MSH_Colonne_R{r_idx}_H{h_idx}_{shape}"

    def factory():
        rng = random.Random(1000 + r_idx * 37 + h_idx * 11 + shape * 5)
        radius, height = COL_RADII[r_idx], COL_HEIGHTS[h_idx]
        sides = 6 if shape == 0 else 5
        angs = [math.tau * k / sides + rng.uniform(-0.18, 0.18) for k in range(sides)]
        rads = [radius * rng.uniform(0.85, 1.12) for _ in range(sides)]
        mb = L.MeshBuilder()
        bev_z = height - 0.3 * radius
        levels = max(1, int(bev_z // 6))
        rings = []
        for li in range(levels + 1):
            z = bev_z * li / levels
            inner = 0 < li < levels
            sc = 1.0 + (rng.uniform(-0.05, 0.06) if inner else 0.0)
            jit = 0.06 * radius if inner else 0.0
            rings.append([mb.vert((rads[k] * sc * math.cos(angs[k]) + rng.uniform(-jit, jit),
                                   rads[k] * sc * math.sin(angs[k]) + rng.uniform(-jit, jit), z))
                          for k in range(sides)])
        top = [mb.vert((rads[k] * 0.8 * math.cos(angs[k]), rads[k] * 0.8 * math.sin(angs[k]),
                        height + rng.uniform(-0.05, 0.05) * radius)) for k in range(sides)]
        for ra, rb, mat in [(rings[i], rings[i + 1], 0) for i in range(levels)] + [(rings[-1], top, 1)]:
            for k in range(sides):
                k1 = (k + 1) % sides
                mb.face((ra[k], ra[k1], rb[k1]), mat)
                mb.face((ra[k], rb[k1], rb[k]), mat)
        center = mb.vert((0.0, 0.0, height + 0.08 * radius))
        for k in range(sides):
            mb.face((top[k], top[(k + 1) % sides], center), 1)
        return mb, [L.M("M_Roche"), L.M("M_Mousse")]
    return asset(name, factory)


def column_for(length, radius_idx, shape):
    h_idx = next((i for i, h in enumerate(COL_HEIGHTS) if h >= length), len(COL_HEIGHTS) - 1)
    return column_mesh(radius_idx, h_idx, shape), COL_HEIGHTS[h_idx]


ROCK_SIZES = {"S": 0.6, "M": 1.3, "L": 2.6, "XL": 5.0}
ROCK_SHAPES = {"A": (1.0, 0.9, 0.72), "B": (1.35, 0.8, 0.6), "C": (0.9, 0.95, 1.05), "D": (1.2, 1.05, 0.5), "E": (1.0, 0.72, 0.85)}


def rock_mesh(shape, size, moss=True):
    """Rocher : icosphère → subdivision → displace (bruit) → decimate → bevel, pivot à la base."""
    name = f"MSH_Roche_{shape}_{size}{'' if moss else '_Nue'}"
    me = bpy.data.meshes.get(name)
    if me is not None:
        return me
    sx, sy, sz = ROCK_SHAPES[shape]
    s = ROCK_SIZES[size]
    seed = ord(shape) * 7 + len(size) * 13
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1.0)
    tmp_me = bpy.data.meshes.new("__tmp_rock")
    bm.to_mesh(tmp_me)
    bm.free()
    ob = bpy.data.objects.new("__tmp_rock", tmp_me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = (seed * 3.1, seed * 1.7, -500.0)
    ob.scale = (sx, sy, sz)
    sub = ob.modifiers.new("sub", "SUBSURF")
    sub.levels = sub.render_levels = 1
    tex1 = bpy.data.textures.new("__tx_r1", "CLOUDS")
    tex1.noise_scale = 0.65
    tex1.noise_depth = 2
    tex2 = bpy.data.textures.new("__tx_r2", "VORONOI")
    tex2.noise_scale = 0.45
    for tex, strength in ((tex1, 0.45), (tex2, 0.18)):
        disp = ob.modifiers.new("disp", "DISPLACE")
        disp.texture = tex
        disp.texture_coords = "GLOBAL"
        disp.strength = strength
    dec = ob.modifiers.new("dec", "DECIMATE")
    dec.ratio = 0.13
    bev = ob.modifiers.new("bev", "BEVEL")
    bev.width = 0.025
    bev.segments = 1
    bev.limit_method = "ANGLE"
    bev.angle_limit = math.radians(40)
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.meshes.remove(tmp_me)
    bpy.data.textures.remove(tex1)
    bpy.data.textures.remove(tex2)
    for v in me.vertices:
        v.co = Vector((v.co.x * sx * s, v.co.y * sy * s, v.co.z * sz * s))
    zs = [v.co.z for v in me.vertices]
    sink = min(zs) + 0.12 * (max(zs) - min(zs))
    for v in me.vertices:
        v.co.z -= sink
    me.name = name
    me.materials.clear()
    me.materials.append(L.M("M_Roche"))
    me.materials.append(L.M("M_Mousse"))
    me.update()
    if moss:
        me.polygons.foreach_set("material_index", [1 if p.normal.z > 0.55 else 0 for p in me.polygons])
    L.shade_flat(me)
    return me


# ----------------------------------------------------------- végétation

def tree_mesh(variant):
    """Feuillu stylisé : tronc penché, 2-3 branches, houppiers en blocs facettés."""
    name = f"MSH_Arbre_{variant}"

    def factory():
        rng = random.Random(300 + variant * 17)
        h = (6.5, 8.0, 5.5, 9.5)[variant % 4]
        mb = L.MeshBuilder()
        lean = Vector((rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), 0.0))
        trunk = [lean * (t * t * h * 0.2) + Vector((0.0, 0.0, t * h * 0.72)) for t in (0.0, 0.3, 0.6, 0.85, 1.0)]
        r0 = 0.05 * h
        tube(mb, trunk, [r0 * 1.25, r0, r0 * 0.8, r0 * 0.6, r0 * 0.45], 6, 0)
        tops = [trunk[-1]]
        for _ in range(rng.randint(2, 3)):
            ang = rng.uniform(0, math.tau)
            start = trunk[2] + Vector((0, 0, rng.uniform(-0.3, 0.5)))
            end = start + Vector((math.cos(ang), math.sin(ang), 0.85)).normalized() * h * rng.uniform(0.25, 0.33)
            tube(mb, [start, start.lerp(end, 0.5) + Vector((0, 0, 0.25)), end], [r0 * 0.5, r0 * 0.35, r0 * 0.2], 5, 0)
            tops.append(end)
        for t in tops:
            for _ in range(rng.randint(2, 3)):
                c = t + Vector((rng.uniform(-0.9, 0.9), rng.uniform(-0.9, 0.9), rng.uniform(0.1, 0.9))) * h / 7.0
                blob_sphere(mb, c, rng.uniform(1.3, 1.9) * h / 7.0, rng.choice((1, 2, 3)), rng, squash=(1, 1, 0.78), jitter=0.16)
        return mb, [L.M("M_Tronc"), L.M("M_Feuillage_A"), L.M("M_Feuillage_B"), L.M("M_Feuillage_C")]
    return asset(name, factory)


def pine_mesh(variant):
    name = f"MSH_Pin_{variant}"

    def factory():
        rng = random.Random(500 + variant * 13)
        h = (7.0, 10.0, 5.0)[variant % 3]
        mb = L.MeshBuilder()
        tube(mb, [(0, 0, 0), (0, 0, h * 0.4)], [0.18 * h / 7, 0.12 * h / 7], 5, 0, cap_end=False)
        for i in range(4):
            base_z = h * (0.16 + i * 0.19)
            r = h * (0.27 - i * 0.055)
            ring = []
            for k in range(7):
                a = math.tau * k / 7 + rng.uniform(-0.15, 0.15)
                rr = r * rng.uniform(0.88, 1.1)
                ring.append(mb.vert((rr * math.cos(a), rr * math.sin(a), base_z - rng.uniform(0.05, 0.25))))
            apex = mb.vert((rng.uniform(-0.1, 0.1), rng.uniform(-0.1, 0.1), base_z + h * 0.36))
            under = mb.vert((0, 0, base_z + h * 0.05))
            for k in range(7):
                k1 = (k + 1) % 7
                mb.face((ring[k], ring[k1], apex), 1)
                mb.face((ring[k1], ring[k], under), 1)
        return mb, [L.M("M_Tronc"), L.M("M_Pin")]
    return asset(name, factory)


def bush_mesh(variant):
    name = f"MSH_Buisson_{variant}"

    def factory():
        rng = random.Random(700 + variant * 7)
        mb = L.MeshBuilder()
        for _ in range(rng.randint(3, 5)):
            c = (rng.uniform(-0.6, 0.6), rng.uniform(-0.6, 0.6), rng.uniform(0.35, 0.7))
            blob_sphere(mb, c, rng.uniform(0.55, 0.9), rng.choice((0, 1, 2)), rng, squash=(1, 1, 0.75), jitter=0.18)
        return mb, [L.M("M_Feuillage_A"), L.M("M_Feuillage_B"), L.M("M_Feuillage_C")]
    return asset(name, factory)


def fern_builder(seed, size=1.0, fronds=8, mat=0):
    """Fougère : frondes arquées et dentelées (simple face, matériau double face)."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    for i in range(fronds):
        ang = math.tau * i / fronds + rng.uniform(-0.2, 0.2)
        length = size * rng.uniform(0.8, 1.15)
        lift = rng.uniform(0.45, 0.75)
        d = Vector((math.cos(ang), math.sin(ang), 0.0))
        side = Vector((-math.sin(ang), math.cos(ang), 0.0))
        segs = 6
        left, right = [], []
        for k in range(segs + 1):
            s = k / segs
            c = d * length * s + UP * (length * lift * math.sin(s * math.pi * 0.7) - length * 0.35 * s * s)
            w = length * 0.16 * math.sin(math.pi * min(1.0, s * 1.15 + 0.02)) * (1.0 if k % 2 == 0 else 0.55)
            left.append(mb.vert(c + side * w))
            right.append(mb.vert(c - side * w))
        for k in range(segs):
            mb.face((left[k], right[k], right[k + 1], left[k + 1]), mat)
    return mb


def fern_mesh(variant):
    return asset(f"MSH_Fougere_{variant}", lambda: (fern_builder(900 + variant, (1.1, 0.8, 1.4)[variant % 3]), [L.M("M_Fougere")]))


def grass_builder(seed, blades=7, height=0.5, mat=0):
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    for _ in range(blades):
        a = rng.uniform(0, math.tau)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        side = Vector((-d.y, d.x, 0.0))
        h = height * rng.uniform(0.6, 1.2)
        base = d * rng.uniform(0.0, 0.12)
        mid = base + d * h * 0.18 + UP * h * 0.55
        tip = base + d * h * 0.45 + UP * h
        ids = [mb.vert(base + side * 0.045), mb.vert(base - side * 0.045), mb.vert(mid - side * 0.03),
               mb.vert(mid + side * 0.03), mb.vert(tip)]
        mb.face((ids[0], ids[1], ids[2], ids[3]), mat)
        mb.face((ids[3], ids[2], ids[4]), mat)
    return mb


def flower_builder(seed, petal_mat=1, heart_mat=2, stem_mat=0, height=0.32):
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    top = Vector((rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03), height))
    tube(mb, [(0, 0, 0), top], [0.012, 0.01], 3, stem_mat, cap_end=False)
    heart = mb.vert(top + UP * 0.03)
    for k in range(6):
        a = math.tau * k / 6
        d = Vector((math.cos(a), math.sin(a), 0.12))
        side = Vector((-math.sin(a), math.cos(a), 0.0)) * 0.03
        tip = mb.vert(top + d * 0.11)
        mb.face((mb.vert(top + side), mb.vert(top - side), tip), petal_mat)
    ring = [mb.vert(top + Vector((math.cos(a) * 0.025, math.sin(a) * 0.025, 0.01))) for a in (0, 2.1, 4.2)]
    for k in range(3):
        mb.face((ring[k], ring[(k + 1) % 3], heart), heart_mat)
    return mb


def lily_pad_builder(radius, seed, top_mat=0, under_mat=1):
    """Nénuphar : disque échancré, légèrement creux, pivot au centre de la surface."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    notch = 0.22
    segs = 14
    angs = [notch + (math.tau - 2 * notch) * k / segs for k in range(segs + 1)]
    rim, low = [], []
    for a in angs:
        r = radius * rng.uniform(0.96, 1.04)
        rim.append(mb.vert((r * math.cos(a), r * math.sin(a), 0.0)))
        low.append(mb.vert((r * 0.97 * math.cos(a), r * 0.97 * math.sin(a), -0.06)))
    center = mb.vert((radius * 0.06, 0.0, -0.02))
    for k in range(segs):
        mb.face((center, rim[k], rim[k + 1]), top_mat)
        mb.face((rim[k], low[k], low[k + 1], rim[k + 1]), under_mat)
    mb.face((center, low[0], rim[0]), under_mat)
    mb.face((center, rim[-1], low[-1]), under_mat)
    bottom = mb.vert((radius * 0.06, 0.0, -0.07))
    for k in range(segs):
        mb.face((low[k + 1], low[k], bottom), under_mat)
    return mb


def lily_pad_mesh(size_idx):
    radius = (0.45, 0.75, 1.05)[size_idx]
    return asset(f"MSH_Nenuphar_Deco_{size_idx}", lambda: (lily_pad_builder(radius, 1200 + size_idx),
                 [L.M("M_Nenuphar"), L.M("M_Nenuphar_Dessous")]))


def water_lily_mesh(variant):
    """Fleur de nénuphar posée sur l'eau (blanche ou rose)."""
    def factory():
        rng = random.Random(1300 + variant)
        mb = L.MeshBuilder()
        heart = mb.vert((0, 0, 0.14))
        for ring_i, (n, rad, lift) in enumerate(((8, 0.26, 0.12), (6, 0.18, 0.24))):
            for k in range(n):
                a = math.tau * (k + 0.5 * ring_i) / n
                d = Vector((math.cos(a), math.sin(a), 0.0))
                side = Vector((-d.y, d.x, 0.0)) * 0.06
                base = d * 0.04 + UP * 0.03
                tip = d * rad + UP * (lift + rng.uniform(-0.02, 0.02))
                mb.face((mb.vert(base + side), mb.vert(base - side), mb.vert(tip)), 0)
        ring = [mb.vert((math.cos(a) * 0.04, math.sin(a) * 0.04, 0.08)) for a in (0, 2.1, 4.2)]
        for k in range(3):
            mb.face((ring[k], ring[(k + 1) % 3], heart), 1)
        return mb, [L.M("M_Fleur_Blanche" if variant == 0 else "M_Fleur_Rose"), L.M("M_Fleur_Coeur")]
    return asset(f"MSH_Lotus_{variant}", factory)


def reeds_mesh(variant):
    def factory():
        rng = random.Random(1400 + variant)
        mb = L.MeshBuilder()
        for _ in range(8):
            x, y = rng.uniform(-0.35, 0.35), rng.uniform(-0.35, 0.35)
            h = rng.uniform(1.1, 1.9)
            bend = Vector((rng.uniform(-0.15, 0.15), rng.uniform(-0.15, 0.15), 0.0))
            pts = [Vector((x, y, 0)), Vector((x, y, h * 0.5)) + bend * 0.3, Vector((x, y, h)) + bend]
            tube(mb, pts, [0.025, 0.02, 0.008], 3, 0)
            if rng.random() < 0.4:
                top = pts[-1] - Vector((0, 0, 0.25))
                tube(mb, [top - Vector((0, 0, 0.25)), top], [0.05, 0.05], 6, 1)
        return mb, [L.M("M_Roseau"), L.M("M_Massette")]
    return asset(f"MSH_Roseaux_{variant}", factory)


def glow_plant_mesh(glow_mat, variant=0):
    """Plante lumineuse : tiges courbes terminées par des bulbes émissifs."""
    def factory():
        rng = random.Random(1500 + variant * 31 + len(glow_mat))
        mb = L.MeshBuilder()
        for _ in range(3):
            a = rng.uniform(0, math.tau)
            h = rng.uniform(0.55, 1.15)
            out = Vector((math.cos(a), math.sin(a), 0.0)) * rng.uniform(0.1, 0.3)
            pts = [Vector((0, 0, 0)), out * 0.4 + UP * h * 0.5, out + UP * h]
            tube(mb, pts, [0.03, 0.025, 0.02], 4, 0)
            blob_sphere(mb, tuple(pts[-1] + UP * 0.05), rng.uniform(0.11, 0.17), 1, rng, jitter=0.1)
        for k in range(4):
            a = math.tau * k / 4 + rng.uniform(-0.3, 0.3)
            d = Vector((math.cos(a), math.sin(a), 0.0))
            side = Vector((-d.y, d.x, 0.0)) * 0.07
            mb.face((mb.vert(side), mb.vert(-side), mb.vert(d * 0.45 + UP * 0.12)), 0)
        return mb, [L.M("M_Tige"), L.M(glow_mat)]
    return asset(f"MSH_PlanteLumineuse_{glow_mat[2:]}_{variant}", factory)


def mushroom_mesh(glow_mat):
    def factory():
        rng = random.Random(1600 + len(glow_mat))
        mb = L.MeshBuilder()
        for _ in range(3):
            x, y = rng.uniform(-0.25, 0.25), rng.uniform(-0.25, 0.25)
            h = rng.uniform(0.18, 0.4)
            tube(mb, [(x, y, 0), (x, y, h)], [0.05, 0.04], 5, 0, cap_end=False)
            blob_sphere(mb, (x, y, h - 0.02), rng.uniform(0.12, 0.2), 1, rng, squash=(1, 1, 0.55), jitter=0.08, cut_below=-0.1)
        return mb, [L.M("M_Champignon_Pied"), L.M(glow_mat)]
    return asset(f"MSH_Champignon_{glow_mat[2:]}", factory)


def vine_builder(top, length, seed, mat=0):
    """Liane pendante : chapelet de feuilles le long d'une ligne légèrement ondulée."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    top = Vector(top)
    steps = max(3, int(length / 0.35))
    for k in range(steps):
        p = top + Vector((0.12 * math.sin(k * 0.7 + seed), 0.0, -length * k / steps))
        a = rng.uniform(0, math.tau)
        d = Vector((math.cos(a), math.sin(a), -0.3)).normalized() * rng.uniform(0.14, 0.22)
        side = d.cross(UP).normalized() * 0.07
        mb.face((mb.vert(p + side), mb.vert(p - side), mb.vert(p + d)), mat)
    return mb

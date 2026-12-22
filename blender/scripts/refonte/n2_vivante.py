"""Map 2 « Les chutes d'émeraude », version coopérative (décembre 2026), sur la copie de travail niveau_02_vivante.blend.

Décor (relançable, repart toujours de niveau_02_refonte.blend) :
  - les volumes de brume opaques au pied des cascades sont retirés (Unity y met des embruns légers) ;
  - les anneaux d'écume pleins deviennent des filets d'écume brisés ;
  - l'arbre et les buissons qui cachaient le bassin du lotus sont déplacés autour.
Kit coopératif (collection KIT_COOP, exportée à part) : lotus, nénuphars, rochers de gué, carpe, arche et nappe de la cascade,
rondin moussu, pontons. Chaque pièce est à l'origine, dessus à z = 0 quand on marche dessus.

Lancement : Blender -b levels/niveau_02_vivante.blend --python scripts/refonte/n2_vivante.py
"""
import importlib
import math
import os
import random
import sys
import types

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)
for _p in (HERE, os.path.join(SCRIPTS, "niveau_02"), os.path.join(SCRIPTS, "reprise")):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import l2assets  # noqa: E402
import l2lib  # noqa: E402
import l2materiaux  # noqa: E402
import l2props  # noqa: E402
import rflib  # noqa: E402
import rlib  # noqa: E402

for _m in (l2lib, l2materiaux, l2assets, l2props, rlib, rflib):
    importlib.reload(_m)
L = l2lib
rlib.bind(types.SimpleNamespace(L=l2lib, MT=l2materiaux, A=l2assets, P=l2props))
rflib.bind(L)
bpy = L.bpy
import bmesh  # noqa: E402
from mathutils import Matrix, Vector  # noqa: E402

PREFIX = "niveau_02_vivante"
KIT = "KIT_COOP"
SHORE = 0.6                                     # marge entre les filets d'écume et la berge (m)
EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", PREFIX)
POND = (19.0, 152.5, 6.6)                      # bassin du lotus : centre, rayon à garder libre
MOVES = {                                       # objet : nouvelle place (x, y), sol inchangé
    "Z4_Arbre_03": (9.6, 157.0),
    "Z4_Buisson_01": (13.0, 146.4),
    "Z4_Buisson_03": (24.9, 146.2),
}


def bounds(ob):
    pts = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    return [min(p[i] for p in pts) for i in range(3)], [max(p[i] for p in pts) for i in range(3)]


def uses(ob, name):
    return any(m and m.name == name for m in ob.data.materials)


# ------------------------------------------------------------------ décor

def remove_mist():
    names = [o.name for o in L.level_root().all_objects if o.type == "MESH" and uses(o, "M_Brume") and "Ilot_Fond" not in o.name]
    for n in names:
        bpy.data.objects.remove(bpy.data.objects[n], do_unlink=True)
    return names


def arc(mb, cx, cy, z, r, a0, a1, width, stretch=1.0, segs=9):
    """Filet d'écume : arc de cercle effilé aux deux bouts."""
    inner, outer = [], []
    for k in range(segs + 1):
        t = k / segs
        a = a0 + (a1 - a0) * t
        w = width * math.sin(math.pi * min(max(t, 0.04), 0.96))
        inner.append(mb.vert((cx + math.cos(a) * (r - w) * stretch, cy + math.sin(a) * (r - w), z)))
        outer.append(mb.vert((cx + math.cos(a) * (r + w) * stretch, cy + math.sin(a) * (r + w), z)))
    for k in range(segs):
        mb.face((inner[k], outer[k], outer[k + 1], inner[k + 1]), 0)


def foam_arcs(mb, cx, cy, z, radius, rng, rings=3):
    for i in range(rings):
        r = radius * (0.5 + 0.5 * (i + 1) / rings)
        parts = rng.randint(3, 5) + i
        start = rng.uniform(0, math.tau)
        for k in range(parts):
            a0 = start + math.tau * k / parts + rng.uniform(-0.1, 0.1)
            arc(mb, cx, cy, z, r * rng.uniform(0.93, 1.05), a0, a0 + math.tau / parts * rng.uniform(0.35, 0.72),
                min(0.2, 0.035 * radius + 0.03) * rng.uniform(0.7, 1.2))


def redraw_foam():
    mat = [L.M("M_Filets_Ecume")]
    count = 0
    for ob in list(L.level_root().all_objects):
        if ob.type != "MESH" or not ob.name.endswith("_Ecume_Surface"):
            continue
        lo, hi = bounds(ob)
        rng, mb = random.Random(ob.name), L.MeshBuilder()
        radius = (hi[0] - lo[0]) * 0.5
        foam_arcs(mb, 0.0, 0.0, 0.0, min(radius, 9.0) * 0.8, rng, 3 if radius < 6 else 4)
        ob.data = mb.build(ob.name + "_Filets", mat)
        ob.matrix_world = Matrix.Translation(((lo[0] + hi[0]) * 0.5, (lo[1] + hi[1]) * 0.5, hi[2] + 0.02))
        count += 1
    river = bpy.data.objects["Z4_Ecume_Courant"]
    z, rng, mb = bounds(river)[1][2] + 0.02, random.Random(4), L.MeshBuilder()
    for ob in L.level_root().all_objects:              # moustaches d'écume en aval de chaque rocher (le fleuve coule vers +x)
        if not ob.name.startswith("Z4_Rocher_Isole"):
            continue
        lo, hi = bounds(ob)
        cx, cy, r = (lo[0] + hi[0]) * 0.5, (lo[1] + hi[1]) * 0.5, (hi[1] - lo[1]) * 0.5
        if not (159.0 < cy < 183.5):
            continue
        for i in range(3):
            for side in (-1, 1):
                a0 = math.pi if side < 0 else math.pi * 0.35
                arc(mb, cx, cy, z, r * (0.95 + 0.17 * i), a0 - 0.1 * i, a0 + math.pi * 0.62, 0.09, 1.15)
    for _ in range(70):                                 # longues veines de courant
        x, y, ln = rng.uniform(-36, 38), rng.uniform(160.2, 181.6), rng.uniform(1.6, 4.5)
        w = rng.uniform(0.03, 0.08)
        a, b = mb.vert((x, y, z)), mb.vert((x + ln, y + rng.uniform(-0.15, 0.15), z))
        c, d = mb.vert((x + ln * 0.45, y + w, z)), mb.vert((x + ln * 0.45, y - w, z))
        mb.face((a, d, b, c), 0)
    river.data = mb.build("Z4_Ecume_Courant_Filets", mat)
    river.matrix_world = Matrix.Identity(4)
    keep_on_water(river, bpy.data.objects["Z4_Riviere"])
    return count


def keep_on_water(foam, water):
    """Retire les filets qui débordent sur la berge : chaque face doit avoir l'eau, et elle seule, juste dessous."""
    bpy.context.view_layer.update()
    inv_w = water.matrix_world.inverted()
    solids = [(ob, ob.matrix_world.inverted()) for ob in L.level_root().all_objects
              if ob.type == "MESH" and (ob.name == "Z4_Lit_Riviere" or "Rive_" in ob.name)]

    def top(ob, inv, p):
        hit, loc, _, _ = ob.ray_cast(inv @ (p + Vector((0, 0, 12))), inv.to_3x3() @ Vector((0, 0, -1)))
        return (ob.matrix_world @ loc).z if hit else -99.0

    bm = bmesh.new()
    bm.from_mesh(foam.data)
    off = []
    for f in bm.faces:
        pts = [foam.matrix_world @ v.co + Vector((0, d, 0)) for v in f.verts for d in (-SHORE, 0, SHORE)]
        if any(top(water, inv_w, p) < p.z - 0.6 or any(top(ob, inv, p) > p.z - 0.3 for ob, inv in solids) for p in pts):
            off.append(f)
    print("N2_ECUME faces hors de l'eau :", len(off), "/", len(bm.faces))
    bmesh.ops.delete(bm, geom=off, context="FACES")
    bm.to_mesh(foam.data)
    bm.free()


def clear_pond():
    for name, (x, y) in MOVES.items():
        ob = bpy.data.objects[name]
        lo, hi = bounds(ob)
        ob.location.x += x - (lo[0] + hi[0]) * 0.5
        ob.location.y += y - (lo[1] + hi[1]) * 0.5
    bpy.context.view_layer.update()
    gone = []
    for ob in list(L.level_root().all_objects):
        if ob.type != "MESH" or not ob.name.startswith(("Z4_Fougere", "Z4_Herbe", "Z4_Fleur", "Z4_Roseau")):
            continue
        lo, hi = bounds(ob)
        if hi[0] - lo[0] < 4 and math.hypot((lo[0] + hi[0]) * 0.5 - POND[0], (lo[1] + hi[1]) * 0.5 - POND[1]) < POND[2]:
            gone.append(ob.name)
            bpy.data.objects.remove(ob, do_unlink=True)
    return gone


# ------------------------------------------------------------------ kit coopératif

def kit_collection():
    old = bpy.data.collections.get(KIT)
    if old:
        for ob in list(old.all_objects):
            bpy.data.objects.remove(ob, do_unlink=True)
        bpy.data.collections.remove(old)
    coll = bpy.data.collections.new(KIT)
    bpy.context.scene.collection.children.link(coll)
    return coll


def disc_pad(mb, radius, seed, notch, rim=0.1, segs=28, z=0.0, top=0, vein=1, under=2):
    """Grande feuille : bord relevé, nervures plus claires, dessous plus sombre, échancrure facultative."""
    rng = random.Random(seed)
    a0 = notch
    step = (math.tau - 2 * notch) / segs
    centre = mb.vert((0, 0, z))
    loops = []
    for frac, h in ((0.55, 0.0), (0.9, 0.0), (1.0, rim)):
        loops.append([mb.vert((math.cos(a0 + step * k) * radius * frac * (1 + rng.uniform(-0.012, 0.012) * (frac > 0.9)),
                               math.sin(a0 + step * k) * radius * frac, z + h)) for k in range(segs + 1)])
    low = [mb.vert((math.cos(a0 + step * k) * radius * 0.94, math.sin(a0 + step * k) * radius * 0.94, z - 0.09)) for k in range(segs + 1)]
    for k in range(segs):
        m = vein if k % 4 == 0 else top
        mb.face((centre, loops[0][k], loops[0][k + 1]), m)
        mb.face((loops[0][k], loops[1][k], loops[1][k + 1], loops[0][k + 1]), m)
        mb.face((loops[1][k], loops[2][k], loops[2][k + 1], loops[1][k + 1]), vein)
        mb.face((loops[2][k], low[k], low[k + 1], loops[2][k + 1]), under)


def petal(mb, ang, r0, r1, width, lift, mat, tip_mat):
    d = Vector((math.cos(ang), math.sin(ang), 0))
    s = Vector((-d.y, d.x, 0))
    rows = []
    for t in (0.0, 0.35, 0.7, 1.0):
        w = width * (0.45 + 1.1 * t - 1.35 * t * t)
        p = d * (r0 + (r1 - r0) * t) + Vector((0, 0, lift * t ** 1.6 - 0.04))
        cup = Vector((0, 0, w * 0.28))
        rows.append((mb.vert(p - s * w + cup), mb.vert(p), mb.vert(p + s * w + cup)))
    for i in range(3):
        a, b = rows[i], rows[i + 1]
        m = tip_mat if i == 2 else mat
        mb.face((a[0], b[0], b[1], a[1]), m)
        mb.face((a[1], b[1], b[2], a[2]), m)


def lotus():
    mb = L.MeshBuilder()
    disc_pad(mb, 1.62, 7, 0.0, rim=0.07, segs=32)
    for k in range(12):
        petal(mb, math.tau * k / 12, 1.5, 2.25, 0.42, 0.34, 3, 4)
    for k in range(12):
        petal(mb, math.tau * (k + 0.5) / 12, 1.45, 2.5, 0.4, 0.12, 4, 4)
    return mb, ["M_Nenuphar", "M_Nenuphar_Sur", "M_Nenuphar_Dessous", "M_Lotus", "M_Lotus_Clair"]


def lotus_heart():
    mb = L.MeshBuilder()
    rflib.blob(mb, Vector((0, 0, 0.1)), (0.3, 0.3, 0.16), 3.0, 0, 2, 0.08)
    return mb, ["M_Lotus_Coeur"]


def pad(notch):
    mb = L.MeshBuilder()
    disc_pad(mb, 1.0, 11, notch, rim=0.1, segs=20)
    return mb, ["M_Nenuphar", "M_Nenuphar_Sur", "M_Nenuphar_Dessous"]


def ford_rock(seed):
    """Rocher de gué : dessus plat et moussu (rayon 0,95), flancs mouillés qui s'évasent sous l'eau."""
    rng, mb, n = random.Random(seed), L.MeshBuilder(), 11
    jitter = [rng.uniform(0.92, 1.08) for _ in range(n)]
    loops = []
    for r, z in ((0.62, 0.0), (0.96, -0.05), (1.12, -0.5), (1.3, -1.5), (1.55, -4.0)):
        loops.append([mb.vert((math.cos(math.tau * k / n) * r * (jitter[k] if r > 0.7 else 1), math.sin(math.tau * k / n) * r * (jitter[k] if r > 0.7 else 1),
                               z + (rng.uniform(-0.12, 0.12) if z < -0.3 else 0))) for k in range(n)])
    c = mb.vert((0, 0, 0.0))
    for k in range(n):
        j = (k + 1) % n
        mb.face((c, loops[0][k], loops[0][j]), 1)
        mb.face((loops[0][k], loops[1][k], loops[1][j], loops[0][j]), 1)
        for i in range(1, 4):
            mb.face((loops[i][k], loops[i + 1][k], loops[i + 1][j], loops[i][j]), 1 if i == 1 and rng.random() < 0.3 else 0)
    return mb, ["M_Roche_Mouillee", "M_Mousse"]


def koi():
    """Carpe, nez vers +y."""
    mb, n = L.MeshBuilder(), 8
    prof = [(-0.42, 0.05, 0.07), (-0.2, 0.13, 0.17), (0.05, 0.18, 0.21), (0.28, 0.15, 0.17), (0.42, 0.07, 0.09)]
    rings = [[mb.vert((math.cos(math.tau * k / n) * w, y, math.sin(math.tau * k / n) * h)) for k in range(n)] for y, w, h in prof]
    for i in range(len(rings) - 1):
        for k in range(n):
            j = (k + 1) % n
            mb.face((rings[i][j], rings[i][k], rings[i + 1][k], rings[i + 1][j]), 1 if k in (4, 5, 6, 7) or i == 2 and k < 2 else 0)
    nose, tail = mb.vert((0, 0.47, 0)), mb.vert((0, -0.44, 0))
    for k in range(n):
        j = (k + 1) % n
        mb.face((rings[-1][j], rings[-1][k], nose), 0)
        mb.face((rings[0][k], rings[0][j], tail), 0)

    def fin(pts):
        mb.face([mb.vert(p) for p in pts], 2)
        mb.face([mb.vert(p) for p in reversed(pts)], 2)
    fin([(0, -0.38, 0), (0, -0.8, 0.26), (0, -0.66, 0.0), (0, -0.8, -0.24)])
    fin([(0, 0.15, 0.19), (0, -0.05, 0.36), (0, -0.25, 0.15)])
    for s in (-1, 1):
        fin([(0.15 * s, 0.16, -0.05), (0.36 * s, 0.0, -0.13), (0.14 * s, 0.02, -0.08)])
        rflib.blob(mb, Vector((0.125 * s, 0.33, 0.06)), (0.035, 0.035, 0.035), 1.0, 3, 1, 0.0)
    return mb, ["M_Koi", "M_Koi_Blanc", "M_Koi_Nageoire", "M_Koi_Oeil"]


def arch():
    """Deux piliers moussus et un linteau creusé d'où tombe la cascade ; passage libre de 3,7 m."""
    mb, rng = L.MeshBuilder(), random.Random(21)
    for s in (-1, 1):
        for z, rx, rz in ((0.2, 0.62, 1.7), (2.0, 0.54, 1.5), (3.15, 0.58, 0.8)):
            first = rflib.blob(mb, Vector((s * (2.4 + rng.uniform(-0.06, 0.06)), rng.uniform(-0.06, 0.06), z)), (rx, rx * 1.1, rz), rng.random() * 50, 0, 2, 0.25, 1.1)
            rflib.paint_top(mb, first, 1, 0.55, 2.0)
    for x, rx in ((-1.45, 1.05), (0.0, 1.1), (1.45, 1.05)):
        first = rflib.blob(mb, Vector((x, 0.12, 3.75)), (rx, 0.62, 0.42), rng.random() * 50, 0, 2, 0.22, 1.1)
        rflib.paint_top(mb, first, 1, 0.5, 3.0)
    return mb, ["M_Roche_Mouillee", "M_Mousse"]


def water_panel(side):
    """Demi-nappe d'eau : pivot sur le pilier (x = 0), s'étend vers le centre ; Unity la resserre pour ouvrir le passage."""
    mb, cols, rows = L.MeshBuilder(), 6, 7
    grid = [[mb.vert((-side * 1.95 * c / cols, -0.35 - 0.12 * math.sin(c * 1.7) - 0.18 * r / rows, 3.75 - 4.3 * r / rows))
             for c in range(cols + 1)] for r in range(rows + 1)]
    for r in range(rows):
        for c in range(cols):
            uv = [(c / cols, 1 - r / rows), ((c + 1) / cols, 1 - r / rows), ((c + 1) / cols, 1 - (r + 1) / rows), (c / cols, 1 - (r + 1) / rows)]
            quad = [grid[r][c], grid[r][c + 1], grid[r + 1][c + 1], grid[r + 1][c]]
            if side < 0:                                   # panneau symétrique : même face vers l'équipe
                quad, uv = quad[::-1], uv[::-1]
            mb.face(tuple(quad), 0, uv)
    return mb, ["M_Cascade_Bleue"]


def big_log():
    """Rondin couché le long de x, centré à l'origine, rayon 0,85, longueur 3,2."""
    mb, rng, n, R, H = L.MeshBuilder(), random.Random(9), 16, 0.85, 1.6
    ridge = [1.0 if k % 2 else 0.93 for k in range(n)]
    xs = [-H, -0.9, -0.2, 0.55, 1.1, H]
    loops = [[mb.vert((x, math.cos(math.tau * k / n) * R * ridge[k] * rng.uniform(0.97, 1.02), math.sin(math.tau * k / n) * R * ridge[k])) for k in range(n)] for x in xs]
    for i in range(len(xs) - 1):
        for k in range(n):
            j = (k + 1) % n
            moss = k in (3, 4) or k in (2, 5) and i in (1, 2)       # un seul tapis de mousse continu sur le dessus
            mb.face((loops[i][k], loops[i][j], loops[i + 1][j], loops[i + 1][k]), 3 if moss else 0)
    for s, loop in ((-1, loops[0]), (1, loops[-1])):
        prev, x = loop, s * H
        for r, m in ((0.8, 2), (0.55, 1), (0.5, 2), (0.28, 1), (0.23, 2)):
            cur = [mb.vert((x + s * 0.01, math.cos(math.tau * k / n) * r * R, math.sin(math.tau * k / n) * r * R)) for k in range(n)]
            for k in range(n):
                j = (k + 1) % n
                f = (prev[k], prev[j], cur[j], cur[k])
                mb.face(f if s > 0 else tuple(reversed(f)), m)
            prev = cur
        mb.face(prev if s > 0 else list(reversed(prev)), 1)
    for x, a in ((-0.8, 0.9), (0.7, 2.3)):
        d = Vector((0, math.cos(a), math.sin(a)))
        rflib.tube(mb, [Vector((x, 0, 0)) + d * 0.75, Vector((x + 0.12, 0, 0)) + d * 1.12], [0.17, 0.12], 7, 0, cap=True)
    return mb, ["M_Tronc", "M_Bois", "M_Bois_Clair", "M_Mousse"]


def great_branch():
    """Grande branche noueuse au-dessus de la chute : le long de x, longueur 18, centrée ; les lianes pendent à z = 0."""
    mb = L.MeshBuilder()
    pts = [(-9, 0.5, -0.5), (-7, 0.25, -0.12), (-4.5, 0.05, 0.02), (-2, 0, 0.05), (0.5, 0.08, 0.0), (2.8, 0, 0.04), (5.2, -0.15, 0.1), (7.4, -0.1, -0.05), (9, 0.2, -0.45)]
    rad = [0.62, 0.5, 0.43, 0.46, 0.4, 0.42, 0.36, 0.42, 0.55]
    rflib.tube(mb, [Vector(p) for p in pts], rad, 9, 0, cap=True)
    for a, b, k in ((1, 3, 0.36), (4, 6, 0.31), (6, 8, 0.36)):                         # mousse posée sur le dessus
        rflib.tube(mb, [Vector(p) + Vector((0, 0, 0.16)) for p in pts[a:b + 1]], [k * 0.7] + [k] * (b - a - 1) + [k * 0.7], 8, 1, cap=True)
    for x, dy, dz in ((-5.6, 1.1, 0.7), (3.9, -1.0, 0.8), (6.3, 1.2, 0.5)):               # rameaux cassés
        rflib.tube(mb, [Vector((x, 0, 0)), Vector((x + 0.35, dy * 0.6, dz * 0.6)), Vector((x + 0.5, dy, dz))], [0.2, 0.13, 0.05], 6, 0, cap=True)
    return mb, ["M_Tronc", "M_Mousse"]


def box(mb, c, s, mat, yaw=0.0):
    m = Matrix.Translation(c) @ Matrix.Rotation(yaw, 4, "Z")
    v = [mb.vert(m @ Vector((x * s[0] / 2, y * s[1] / 2, z * s[2] / 2))) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
    for f in ((0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)):
        mb.face([v[i] for i in f], mat)


def dock(sx, sy, seed):
    """Ponton : planches en travers de la longueur, longerons, pieux encordés aux quatre coins. Dessus à z = 0."""
    mb, rng = L.MeshBuilder(), random.Random(seed)
    along_x = sx >= sy
    ln, w = (sx, sy) if along_x else (sy, sx)
    n = max(4, round(ln / 0.42))

    def place(u, v, z):
        return (u, v, z) if along_x else (v, u, z)

    def dims(u, v, z):
        return (u, v, z) if along_x else (v, u, z)
    for k in range(n):
        u = -ln / 2 + ln * (k + 0.5) / n
        box(mb, place(u, rng.uniform(-0.04, 0.04), -0.05), dims(ln / n - 0.05, w + rng.uniform(-0.1, 0.06), 0.1), rng.choice((0, 0, 1, 2)), rng.uniform(-0.015, 0.015))
    for v in (-w * 0.36, w * 0.36):
        box(mb, place(0, v, -0.18), dims(ln, 0.16, 0.16), 1)
    for u in (-ln / 2 + 0.12, ln / 2 - 0.12):
        for v in (-w / 2 - 0.05, w / 2 + 0.05):
            p = Vector(place(u, v, 0))
            rflib.tube(mb, [p + Vector((0, 0, -2.6)), p + Vector((0, 0, 0.32))], [0.13, 0.11], 7, 1, cap=True)
            rflib.tube(mb, [p + Vector((0, 0, 0.04)), p + Vector((0, 0, 0.18))], [0.155, 0.155], 7, 3, wobble=0.0, cap=False)
    return mb, ["M_Bois", "M_Bois_Sombre", "M_Bois_Clair", "M_Corde"]


def build_kit(coll):
    pieces = {
        "KIT_Lotus": lotus(), "KIT_Lotus_Coeur": lotus_heart(), "KIT_Nenuphar": pad(0.2), "KIT_Koi": koi(), "KIT_Arche": arch(),
        "KIT_Branche": great_branch(), "KIT_Nappe_G": water_panel(-1), "KIT_Nappe_D": water_panel(1),
        "KIT_Rondin": big_log(), "KIT_Ponton_Plaque": dock(5.0, 2.6, 1), "KIT_Ponton_Quai": dock(2.6, 6.8, 2), "KIT_Ponton_Source": dock(4.8, 2.4, 3),
        "KIT_Rampe": dock(2.6, 2.4, 4),
    }
    for i in range(3):
        pieces[f"KIT_Rocher_Gue_{i}"] = ford_rock(31 + i)
    obs = [L.mesh_object(name, mb, [L.M(m) for m in mats], coll) for name, (mb, mats) in pieces.items()]
    return obs


def export_kit(coll):
    os.makedirs(EXPORT_DIR, exist_ok=True)
    path, vl = os.path.join(EXPORT_DIR, f"{PREFIX}_kit.fbx"), bpy.context.view_layer
    prev = vl.active_layer_collection
    vl.active_layer_collection = vl.layer_collection.children[coll.name]
    bpy.ops.export_scene.fbx(filepath=path, check_existing=False, use_selection=False, use_visible=False, use_active_collection=True,
                             global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, object_types={"MESH"}, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                             use_tspace=False, add_leaf_bones=False, bake_anim=False, path_mode="RELATIVE", embed_textures=False)
    vl.active_layer_collection = prev
    return round(os.path.getsize(path) / 1e6, 2)


def main():
    if not bpy.data.filepath.endswith(f"{PREFIX}.blend"):
        raise SystemExit(f"n2_vivante : à lancer sur la copie de travail {PREFIX}.blend")
    if "M_Lotus" in bpy.data.materials:
        raise SystemExit("n2_vivante : copie déjà transformée ; repartir de niveau_02_refonte.blend")
    for name, color in (("M_Filets_Ecume", "#F2FFFC"), ("M_Lotus", "#F08FB8"), ("M_Lotus_Clair", "#FBD3E2"), ("M_Lotus_Coeur", "#FFD66B"),
                        ("M_Koi", "#F07A2E"), ("M_Koi_Blanc", "#FFF3E2"), ("M_Koi_Nageoire", "#FFC27A"), ("M_Koi_Oeil", "#1A1A22"),
                        ("M_Bois_Clair", "#C79A63")):
        rlib.ensure_material(name, color)
    report = {"brumes_retirees": len(remove_mist()), "ecumes": redraw_foam(), "bassin_degage": clear_pond()}
    coll = kit_collection()
    kit = build_kit(coll)
    rflib.box_uv(kit)
    report["export"] = rflib.export_split(EXPORT_DIR, PREFIX)
    report["kit"] = (len(kit), sum(len(o.data.polygons) for o in kit), export_kit(coll))
    L.save()
    print("N2_VIVANTE", report)


main()

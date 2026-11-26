"""Accessoires du niveau 2 : bois, pierre taillée, eau et cascades, effets, personnages.

S'appuie sur les primitives de l2assets (tube, boîte, sphère facettée).
"""
import math
import random

from mathutils import Matrix, Vector

import l2lib as L
from l2assets import UP, blob_sphere, box, circle_pts, tube


# ------------------------------------------------------------------ bois

def plank_bridge(p0, p1, width, sag, seed, broken=(), rails=True, posts=True):
    """Pont de planches avec cordes (coordonnées monde). Matériaux : bois, bois sombre, corde."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    a, b = Vector(p0), Vector(p1)
    flat = Vector((b.x - a.x, b.y - a.y, 0.0))
    length = flat.length
    d = flat.normalized()
    side = Vector((-d.y, d.x, 0.0))
    n = max(2, int(length / 0.36))

    def deck(t):
        return a.lerp(b, t) - UP * (sag * 4.0 * t * (1.0 - t))
    for i in range(n):
        if i in broken:
            continue
        t = (i + 0.5) / n
        c = deck(t)
        rot = Matrix.Rotation(rng.uniform(-0.05, 0.05), 3, "Z") @ Matrix.Rotation(rng.uniform(-0.03, 0.03), 3, d)
        w = width * rng.uniform(0.47, 0.53)
        box(mb, c - UP * 0.04, rot @ (d * 0.15), rot @ (side * w), UP * 0.04, 0)
    for s in (-1, 1):
        for i in range(4):
            c0, c1 = deck(i / 4), deck((i + 1) / 4)
            mid = (c0 + c1) / 2 + side * s * (width / 2 - 0.15) - UP * 0.12
            box(mb, mid, (c1 - c0) / 2, side * 0.06, UP * 0.05, 1)
    if posts:
        for t in (0.0, 1.0):
            for s in (-1, 1):
                base = deck(t) + side * s * (width / 2 + 0.1)
                tube(mb, [base - UP * 0.7, base + UP * 1.05], [0.09, 0.08], 6, 1)
    if rails:
        for s in (-1, 1):
            pts = [deck(k / 10) + side * s * (width / 2 + 0.1) + UP * (0.95 - 0.12 * math.sin(math.pi * k / 10)) for k in range(11)]
            tube(mb, pts, 0.03, 4, 2, cap_end=False)
            for k in range(1, 10, 2):
                tube(mb, [pts[k], deck(k / 10) + side * s * (width / 2 + 0.05)], 0.015, 3, 2, cap_end=False)
    return mb, [L.M("M_Bois"), L.M("M_Bois_Sombre"), L.M("M_Corde")]


def post_builder(height=1.6, radius=0.11, coil=True, ring=False, glow=False, lean=0.0):
    """Poteau de bois avec corde enroulée, anneau métallique (piton) et halo optionnels."""
    mb = L.MeshBuilder()
    top = Vector((lean, 0.0, height))
    tube(mb, [(0, 0, -0.4), (lean * 0.5, 0, height * 0.5), top], [radius * 1.1, radius, radius * 0.9], 6, 0)
    if coil:
        for z in (0.55, 0.62, 0.69):
            c = Vector((lean * z, 0.0, height * z))
            tube(mb, circle_pts(tuple(c), radius + 0.035, 8), 0.03, 4, 1, closed=True)
    if ring:
        c = top + Vector((radius + 0.22, 0.0, -0.18))
        tube(mb, circle_pts(tuple(c), 0.2, 12, axis="Y"), 0.035, 5, 2, closed=True)
    if glow:
        c = top - Vector((0, 0, 0.35))
        tube(mb, circle_pts(tuple(c), radius + 0.06, 10), 0.03, 4, 3, closed=True)
    return mb, [L.M("M_Bois_Sombre"), L.M("M_Corde"), L.M("M_Metal"), L.M("M_Lumiere_Doree")]


def lantern_post_builder(height=2.5):
    mb = L.MeshBuilder()
    tube(mb, [(0, 0, -0.3), (0, 0, height)], [0.1, 0.085], 6, 0)
    box(mb, (0.32, 0, height - 0.12), Vector((0.36, 0, 0)), Vector((0, 0.05, 0)), Vector((0, 0, 0.05)), 0)
    lc = Vector((0.58, 0.0, height - 0.5))
    tube(mb, [lc + UP * 0.33, Vector((0.58, 0, height - 0.12))], 0.012, 3, 1, cap_end=False)
    box(mb, lc + UP * 0.2, Vector((0.14, 0, 0)), Vector((0, 0.14, 0)), Vector((0, 0, 0.04)), 1)
    box(mb, lc - UP * 0.2, Vector((0.12, 0, 0)), Vector((0, 0.12, 0)), Vector((0, 0, 0.03)), 1)
    box(mb, lc, Vector((0.1, 0, 0)), Vector((0, 0.1, 0)), Vector((0, 0, 0.17)), 2)
    return mb, [L.M("M_Bois_Sombre"), L.M("M_Metal"), L.M("M_Lanterne")]


def dock_builder(p0, p1, width, z, seed, post_depth=2.5):
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    a, b = Vector((p0[0], p0[1], z)), Vector((p1[0], p1[1], z))
    d = (b - a).normalized()
    side = Vector((-d.y, d.x, 0.0))
    length = (b - a).length
    n = int(length / 0.34)
    for i in range(n):
        c = a.lerp(b, (i + 0.5) / n)
        rot = Matrix.Rotation(rng.uniform(-0.04, 0.04), 3, "Z")
        box(mb, c - UP * 0.04, rot @ (d * 0.15), rot @ (side * width * rng.uniform(0.47, 0.52)), UP * 0.045, 0)
    for t in (0.08, 0.5, 0.92):
        for s in (-1, 1):
            base = a.lerp(b, t) + side * s * (width / 2 - 0.05)
            tube(mb, [base - UP * post_depth, base + UP * 0.35], 0.11, 6, 1)
    for s in (-1, 1):
        box(mb, (a + b) / 2 + side * s * (width / 2 - 0.12) - UP * 0.14, d * (length / 2), side * 0.07, UP * 0.06, 1)
    return mb, [L.M("M_Bois"), L.M("M_Bois_Sombre")]


# ------------------------------------------------------------ pierre taillée

def ruin_wall_builder(length, height, depth, seed):
    """Mur de ruine en blocs, rangées irrégulières, sommet ébréché."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    rows = int(height / 0.45)
    for r in range(rows):
        x = -length / 2 + (0.35 if r % 2 else 0.0)
        z = r * 0.45 + 0.225
        top_row = r >= rows - 2
        while x < length / 2:
            bl = min(rng.uniform(0.7, 1.1), length / 2 - x)
            if bl > 0.2 and not (top_row and rng.random() < 0.35 + 0.3 * (r - rows + 2)):
                c = (x + bl / 2, rng.uniform(-0.03, 0.03), z)
                rot = Matrix.Rotation(rng.uniform(-0.04, 0.04), 3, "Z")
                box(mb, c, rot @ Vector((bl / 2 - 0.02, 0, 0)), rot @ Vector((0, depth / 2, 0)), Vector((0, 0, 0.21)), 0)
            x += bl
    return mb


def arch_builder(span, height, depth, seed):
    """Arche de pierre : deux piliers et une voûte de voussoirs."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    radius = span / 2.0
    spring = height - radius
    for sx in (-1, 1):
        z = 0.0
        while z < spring:
            h = min(0.5, spring - z)
            box(mb, (sx * (radius + 0.4), 0, z + h / 2), Vector((0.42 + rng.uniform(-0.04, 0.04), 0, 0)),
                Vector((0, depth / 2, 0)), Vector((0, 0, h / 2 - 0.02)), 0)
            z += h
    pieces = 9
    for k in range(pieces):
        a0 = math.pi * k / pieces
        a1 = math.pi * (k + 1) / pieces
        am = (a0 + a1) / 2
        c = Vector((math.cos(am) * (radius + 0.4), 0.0, spring + math.sin(am) * (radius + 0.4)))
        radial = Vector((math.cos(am), 0.0, math.sin(am)))
        tangent = Vector((-math.sin(am), 0.0, math.cos(am)))
        half_t = (radius + 0.4) * math.sin((a1 - a0) / 2) - 0.03
        box(mb, c, tangent * half_t, Vector((0, depth / 2, 0)), radial * 0.42, 0)
    return mb


def menhir_builder(height, seed, rune=True):
    """Menhir taillé (pivot à la base) ; losange de rune émissif sur la face -Y."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    sides = 6
    angs = [math.tau * k / sides + math.pi / sides for k in range(sides)]

    def ring(z, sc):
        return [mb.vert((0.55 * sc * math.cos(a) * rng.uniform(0.95, 1.05), 0.4 * sc * math.sin(a) * rng.uniform(0.95, 1.05), z)) for a in angs]
    rings = [ring(0.0, 1.0), ring(height * 0.5, 0.95), ring(height * 0.88, 0.72)]
    apex = mb.vert((rng.uniform(-0.08, 0.08), rng.uniform(-0.05, 0.05), height))
    for ra, rb in zip(rings, rings[1:]):
        for k in range(sides):
            k1 = (k + 1) % sides
            mb.face((ra[k], ra[k1], rb[k1]), 0)
            mb.face((ra[k], rb[k1], rb[k]), 0)
    for k in range(sides):
        mb.face((rings[-1][k], rings[-1][(k + 1) % sides], apex), 1)
    if rune:
        cz = height * 0.55
        y = -0.42
        ids = [mb.vert(p) for p in ((0, y, cz + 0.32), (0.18, y, cz), (0, y, cz - 0.32), (-0.18, y, cz))]
        mb.face((ids[0], ids[3], ids[2], ids[1]), 2)
    return mb, [L.M("M_Menhir"), L.M("M_Mousse"), L.M("M_Rune")]


# --------------------------------------------------------------- eau

def water_poly_builder(outline, z, step=2.0, inner=2.2, amp=0.05, seed=0, uv_scale=0.12, flow=(0.0, 1.0), mat=0):
    """Surface d'eau facettée (triangulation + légère houle), UV orientées dans le sens du courant."""
    poly = L.ccw(L.resample(outline, step))
    coords, tris, _border = L.triangulate_polygon(poly, inner, seed)
    fx, fy = flow
    mb = L.MeshBuilder()
    ids = [mb.vert((x, y, z + amp * L.n3(x * 0.4, y * 0.4, seed))) for x, y in coords]
    for f in tris:
        uv = [((coords[k][0] * fy - coords[k][1] * fx) * uv_scale, (coords[k][0] * fx + coords[k][1] * fy) * uv_scale) for k in f]
        mb.face([ids[k] for k in f], mat, uv)
    return mb


def water_ribbon_builder(points, width, step=1.6, cross=4, amp=0.05, seed=0, uv_scale=0.08, mat=0):
    """Ruban d'eau le long d'une polyligne 3D (rivières, ruisseaux), UV v = sens du courant."""
    pts = [Vector(p) for p in points]
    dense = [pts[0]]
    for a, b in zip(pts, pts[1:]):
        k = max(1, math.ceil((b - a).length / step))
        dense.extend(a.lerp(b, j / k) for j in range(1, k + 1))
    mb = L.MeshBuilder()
    rows = []
    dist = 0.0
    for i, p in enumerate(dense):
        if i:
            dist += (p - dense[i - 1]).length
        d = dense[min(i + 1, len(dense) - 1)] - dense[max(i - 1, 0)]
        d.z = 0
        d.normalize()
        side = Vector((-d.y, d.x, 0.0))
        w = width(i / (len(dense) - 1)) if callable(width) else width
        row = []
        for c in range(cross + 1):
            s = c / cross - 0.5
            q = p + side * (s * w)
            q.z += amp * L.n3(q.x * 0.45, q.y * 0.45, seed)
            row.append((mb.vert(q), (s * w * uv_scale, dist * uv_scale)))
        rows.append(row)
    for r0, r1 in zip(rows, rows[1:]):
        for c in range(cross):
            a, b, cc, d = r0[c], r0[c + 1], r1[c + 1], r1[c]
            mb.face((a[0], b[0], cc[0]), mat, [a[1], b[1], cc[1]])
            mb.face((a[0], cc[0], d[0]), mat, [a[1], cc[1], d[1]])
    return mb


def waterfall_builder(a, b, out_dir, z_bottom, curl=1.4, spread=0.2, thickness=0.8,
                      step_u=1.1, step_v=1.4, amp=0.28, seed=0, mat=0):
    """Cascade en volume : nappe avant + nappe arrière courbées, bords fermés, UV v vers le bas."""
    A, B = Vector(a), Vector(b)
    o = Vector((out_dir[0], out_dir[1], 0.0)).normalized()
    across = Vector((B.x - A.x, B.y - A.y, 0.0))
    width = across.length
    across.normalize()
    mid = (A + B) / 2
    drop = mid.z - z_bottom
    nu = max(2, math.ceil(width / step_u))
    nv = max(3, math.ceil((drop + curl) / step_v))
    mb = L.MeshBuilder()
    front, back = [], []
    for iv in range(nv + 1):
        t = iv / nv
        adv = curl * math.sqrt(t)
        z = mid.z + 0.12 - (drop + 0.12) * (t ** 1.15)
        spread_f = 1.0 + spread * t
        frow, brow = [], []
        for iu in range(nu + 1):
            s = iu / nu
            base = Vector((mid.x, mid.y, z)) + across * ((s - 0.5) * width * spread_f) + o * adv
            disp = amp * L.n3(s * width * 0.35 + seed, t * drop * 0.12, seed * 0.37) * (0.3 + t)
            uv = (s * width * spread_f / 3.0, t * (drop + curl) / 3.0)
            frow.append((mb.vert(base + o * disp), uv))
            brow.append((mb.vert(base - o * (thickness * (0.4 + 0.6 * t)) + o * disp * 0.5), uv))
        front.append(frow)
        back.append(brow)
    p00, p10, p01 = (Vector(mb.verts[front[0][0][0]]), Vector(mb.verts[front[1][0][0]]), Vector(mb.verts[front[0][1][0]]))
    flip = (p10 - p00).cross(p01 - p00).dot(o) < 0

    def quad(q, uvs):
        if flip:
            q, uvs = q[::-1], uvs[::-1]
        mb.face(q, mat, uvs)
    for iv in range(nv):
        for iu in range(nu):
            f = (front[iv][iu], front[iv + 1][iu], front[iv + 1][iu + 1], front[iv][iu + 1])
            quad([v[0] for v in f], [v[1] for v in f])
            bk = (back[iv][iu], back[iv][iu + 1], back[iv + 1][iu + 1], back[iv + 1][iu])
            quad([v[0] for v in bk], [v[1] for v in bk])
    for iv in range(nv):
        for col, rev in ((0, False), (nu, True)):
            q = [front[iv][col][0], back[iv][col][0], back[iv + 1][col][0], front[iv + 1][col][0]]
            uvs = [(0, iv / nv), (0.2, iv / nv), (0.2, (iv + 1) / nv), (0, (iv + 1) / nv)]
            if rev:
                q, uvs = q[::-1], uvs[::-1]
            quad(q, uvs)
    for iu in range(nu):
        q = [front[0][iu][0], front[0][iu + 1][0], back[0][iu + 1][0], back[0][iu][0]]
        quad(q, [(0, 0), (0.2, 0), (0.2, 0.1), (0, 0.1)])
    return mb


def foam_cluster_builder(center, radius, count, seed, z_scale=0.5, size=(0.45, 1.3), mat=0):
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    cx, cy, cz = center
    for _ in range(count):
        a = rng.uniform(0, math.tau)
        r = radius * math.sqrt(rng.random())
        s = rng.uniform(*size)
        blob_sphere(mb, (cx + r * math.cos(a), cy + r * math.sin(a), cz + rng.uniform(-0.1, 0.25) * s),
                    s, mat, rng, squash=(1, 1, z_scale), jitter=0.2)
    return mb


def foam_line_builder(a, b, width, count, seed, z, size=(0.35, 0.9), mat=0):
    """Écume en bande (pied de cascade allongé)."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    A, B = Vector((a[0], a[1], z)), Vector((b[0], b[1], z))
    d = B - A
    side = Vector((-d.y, d.x, 0.0)).normalized()
    for _ in range(count):
        p = A.lerp(B, rng.random()) + side * rng.uniform(-width / 2, width / 2)
        blob_sphere(mb, tuple(p), rng.uniform(*size), mat, rng, squash=(1, 1, 0.45), jitter=0.2)
    return mb


def ring_builder(center, r_in, r_out, segs=24, mat=0, uv_scale=0.25):
    """Anneau plat (écume de surface, remous, cercle de dallage)."""
    mb = L.MeshBuilder()
    cx, cy, cz = center
    inner = [mb.vert((cx + r_in * math.cos(math.tau * k / segs), cy + r_in * math.sin(math.tau * k / segs), cz)) for k in range(segs)]
    outer = [mb.vert((cx + r_out * math.cos(math.tau * k / segs), cy + r_out * math.sin(math.tau * k / segs), cz)) for k in range(segs)]
    for k in range(segs):
        k1 = (k + 1) % segs
        q = (inner[k], outer[k], outer[k1], inner[k1])
        mb.face(q, mat, [(mb.verts[i][0] * uv_scale, mb.verts[i][1] * uv_scale) for i in q])
    return mb


def mist_builder(center, radius, count, seed, size=(2.0, 4.5), mat=0):
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    cx, cy, cz = center
    for _ in range(count):
        a = rng.uniform(0, math.tau)
        r = radius * math.sqrt(rng.random())
        s = rng.uniform(*size)
        blob_sphere(mb, (cx + r * math.cos(a), cy + r * math.sin(a), cz + rng.uniform(0.0, 1.2) * s), s, mat, rng,
                    squash=(1, 1, 0.55), jitter=0.18, subdiv=2, uv_scale=0.08)
    return mb


def sparkles_builder(points, size, seed, mat=0):
    """Particules lumineuses statiques (octaèdres émissifs)."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    dirs = (Vector((1, 0, 0)), Vector((0, 1, 0)), Vector((-1, 0, 0)), Vector((0, -1, 0)), Vector((0, 0, 1.4)), Vector((0, 0, -1.4)))
    for p in points:
        s = size * rng.uniform(0.6, 1.4)
        c = Vector(p)
        ids = [mb.vert(c + v * s) for v in dirs]
        for k in range(4):
            k1 = (k + 1) % 4
            mb.face((ids[k], ids[k1], ids[4]), mat)
            mb.face((ids[k1], ids[k], ids[5]), mat)
    return mb


# ------------------------------------------------------------ personnages

def capsule_builder(radius=0.35, height=1.0, segs=12, body_mat=0, eye_mat=1):
    """Capsule provisoire (pivot à la base, regard vers +Y)."""
    mb = L.MeshBuilder()
    profile = []
    hemi = 4
    for i in range(hemi + 1):
        a = -math.pi / 2 + (math.pi / 2) * i / hemi
        profile.append((radius * math.cos(a), radius + radius * math.sin(a)))
    for i in range(1, hemi + 1):
        a = (math.pi / 2) * i / hemi
        profile.append((radius * math.cos(a), height - radius + radius * math.sin(a)))
    grid = []
    for r, z in profile:
        if r < 1e-6:
            grid.append([mb.vert((0, 0, z))] * segs)
        else:
            grid.append([mb.vert((r * math.cos(math.tau * k / segs), r * math.sin(math.tau * k / segs), z)) for k in range(segs)])
    for g0, g1 in zip(grid, grid[1:]):
        for k in range(segs):
            k1 = (k + 1) % segs
            uniq = []
            for v in (g0[k], g0[k1], g1[k1], g1[k]):
                if v not in uniq:
                    uniq.append(v)
            if len(uniq) >= 3:
                mb.face(uniq, body_mat)
    rng = random.Random(7)
    for sx in (-0.12, 0.12):
        blob_sphere(mb, (sx, radius * 0.88, height * 0.72), 0.075, eye_mat, rng, jitter=0.0)
    return mb


def fish_builder(length=4.2):
    """Silhouette de poisson-ombre (regard vers +Y), corps facetté et nageoires."""
    mb = L.MeshBuilder()
    stations = ((0.0, 0.04, 0.04), (0.12, 0.2, 0.16), (0.32, 0.42, 0.33), (0.55, 0.5, 0.4),
                (0.76, 0.42, 0.34), (0.9, 0.26, 0.22), (1.0, 0.06, 0.06))
    sides = 8
    rings = []
    for s, w, h in stations:
        y = -length / 2 + s * length
        rings.append([mb.vert((w * length * 0.25 * math.cos(math.tau * k / sides), y, h * length * 0.25 * math.sin(math.tau * k / sides)))
                      for k in range(sides)])
    for r0, r1 in zip(rings, rings[1:]):
        for k in range(sides):
            k1 = (k + 1) % sides
            mb.face((r0[k], r1[k], r1[k1], r0[k1]), 0)
    tail = -length / 2
    t0 = mb.vert((0, tail + 0.1, 0))
    t1 = mb.vert((0, tail - length * 0.22, length * 0.17))
    t2 = mb.vert((0, tail - length * 0.22, -length * 0.17))
    t3 = mb.vert((0, tail - length * 0.14, 0))
    mb.face((t0, t1, t3), 0)
    mb.face((t0, t3, t2), 0)
    top = length * 0.25 * 0.4
    mb.face((mb.vert((0, -0.1 * length, top * 0.95)), mb.vert((0, 0.15 * length, top * 0.9)),
             mb.vert((0, -0.15 * length, top + length * 0.12))), 0)
    for sx in (-1, 1):
        f0 = mb.vert((sx * length * 0.11, 0.12 * length, -0.02))
        f1 = mb.vert((sx * length * 0.11, 0.0, -0.05))
        f2 = mb.vert((sx * length * 0.28, -0.02 * length, -0.12))
        mb.face((f0, f1, f2) if sx > 0 else (f0, f2, f1), 0)
    return mb


# ------------------------------------------------------------- effets

def rainbow_builder(radius, width, segs=40, mat=0):
    """Arc-en-ciel : ruban semi-circulaire vertical (plan XZ), UV v de l'intérieur vers l'extérieur."""
    mb = L.MeshBuilder()
    for k in range(segs):
        a0, a1 = math.pi * k / segs, math.pi * (k + 1) / segs
        q, uv = [], []
        for a, r, v in ((a0, radius, 0.0), (a0, radius + width, 1.0), (a1, radius + width, 1.0), (a1, radius, 0.0)):
            q.append(mb.vert((r * math.cos(a), 0.0, r * math.sin(a))))
            uv.append((a / math.pi, v))
        mb.face(q, mat, uv)
    return mb


def beam_builder(height, r_top, r_bottom, sides=10, mat=0):
    """Rayon de lumière : cône ouvert, UV v = 0 en haut, 1 en bas."""
    mb = L.MeshBuilder()
    top = [mb.vert((r_top * math.cos(math.tau * k / sides), r_top * math.sin(math.tau * k / sides), height)) for k in range(sides)]
    bot = [mb.vert((r_bottom * math.cos(math.tau * k / sides), r_bottom * math.sin(math.tau * k / sides), 0.0)) for k in range(sides)]
    for k in range(sides):
        k1 = (k + 1) % sides
        mb.face((bot[k], bot[k1], top[k1], top[k]), mat, [(k / sides, 1.0), (k1 / sides, 1.0), (k1 / sides, 0.0), (k / sides, 0.0)])
    return mb


def merge_instances(base_mb, placements):
    """Fusionne des copies transformées d'un MeshBuilder (petits détails dispersés)."""
    out = L.MeshBuilder()
    for loc, rot_z, scale in placements:
        m = Matrix.Translation(loc) @ Matrix.Rotation(rot_z, 4, "Z") @ Matrix.Scale(scale, 4)
        out.add(base_mb, m)
    return out

"""Map 2, retouches du 23 décembre 2026 : pièces du kit refaites ou ajoutées, sans toucher au décor ni aux autres pièces.

  - KIT_Rondin : écorce en relief, bouts sciés à cernes clairs, mousse par plaques ; KIT_Ornieres : traces de terre dans le sens de la poussée ;
  - KIT_Arche_Racine : la branche du palier 3 devient une grande racine posée sur les deux rives ;
  - KIT_Chute_Lac_* : la grande chute du lac, de la rivière du haut à une vasque de rochers, puis de la vasque au lac ;
  - KIT_Chute_Fin_* : la chute de la dernière zone, raccordée au ruisseau de la Source ;
  - KIT_Resurgence : bouche de rocher d'où sortent les deux chutes latérales.
Les chutes sont modelées en coordonnées du niveau (pivot à l'origine) : Unity les pose en (0, 0, 0). Relançable.

Lancement : Blender -b levels/niveau_02_vivante.blend --python scripts/refonte/n2_finition.py
"""
import math
import os
import random
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
with open(os.path.join(HERE, "n2_vivante.py"), encoding="utf-8") as _f:        # mêmes outils, sans relancer la transformation du décor
    _source = re.sub(r"\nmain\(\)\s*$", "\n", re.sub(r'\nif __name__ == "__main__":[\s\S]*$', "\n", _f.read()))
exec(compile(_source, os.path.join(HERE, "n2_vivante.py"), "exec"))

from mathutils import noise  # noqa: E402

LAKE = -13.95                                   # surface du lac au pied des grandes chutes
WATER = {"M_Nappe_Chute", "M_Nappe_Filets", "M_Vasque", "M_Bouillon"}
COLOURS = {"M_Tronc_Rondin": "#8A5A34", "M_Tronc_Creux": "#4E301C", "M_Bois_Cerne_Clair": "#F0CF94", "M_Bois_Cerne": "#C08A4C", "M_Terre_Battue": "#9A7448",
           "M_Nappe_Chute": "#7FD6CF", "M_Nappe_Filets": "#F4FFFD", "M_Vasque": "#4FB8B4", "M_Bouillon": "#F7FFFE"}


# ------------------------------------------------------------------ rondins

def moss_pad(mb, x, angle, size, radius, mat, rng, sides=16):
    """Coussin de mousse au contour irrégulier qui épouse le rondin, bombé au centre."""
    outline = [size * (1 + 0.16 * math.sin(3 * math.tau * k / sides + x * 5) + rng.uniform(-0.07, 0.07)) for k in range(sides)]

    def at(share, k, lift):
        t = math.tau * k / sides
        a, r = angle + share * outline[k] * math.sin(t) * 0.8 / radius, radius + lift
        return mb.vert((x + share * outline[k] * math.cos(t) * 1.25, math.cos(a) * r, math.sin(a) * r))
    rings = [[at(share, k, lift) for k in range(sides)] for share, lift in ((1.0, -0.04), (0.85, 0.06), (0.45, 0.1))]
    centre = mb.vert((x, math.cos(angle) * (radius + 0.11), math.sin(angle) * (radius + 0.11)))

    def outward(ids):
        a, b, c = (Vector(mb.verts[i]) for i in ids[:3])
        up = Vector((0, math.cos(angle), math.sin(angle)))
        return ids if (b - a).cross(c - a).dot(up) >= 0 else tuple(reversed(ids))
    for low, high in zip(rings, rings[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            mb.face(outward((low[k], low[j], high[j], high[k])), mat)
    for k in range(sides):
        mb.face(outward((rings[-1][k], rings[-1][(k + 1) % sides], centre)), mat)


def bark_log():
    """Rondin couché le long de x : rayon 0,85, longueur 3,2, centré. Côtes d'écorce en relief, creux sombres, bouts clairs."""
    mb, rng, n, R, H = L.MeshBuilder(), random.Random(4), 28, 0.85, 1.6
    xs = [-H + 2 * H * i / 15 for i in range(16)]
    groove = {k for k in range(n) if k % 4 == 0}

    def cut(a, r=1.0):
        """Coupe en biseau : le dessus est plus court, les cernes se voient d'en haut."""
        return -0.62 * (math.sin(a) * r + 1) / 2

    def ring(x, i):
        out = []
        for k in range(n):
            a = math.tau * k / n
            r = R * ((0.88 if k in groove else 1.0) + rng.uniform(-0.025, 0.025))
            if i in (0, 15):
                r *= 0.95
            out.append(mb.vert((x * (1 + cut(a) / H), math.cos(a) * r, math.sin(a) * r)))
        return out
    loops = [ring(x, i) for i, x in enumerate(xs)]
    for i in range(15):
        for k in range(n):
            j = (k + 1) % n
            mb.face((loops[i][k], loops[i][j], loops[i + 1][j], loops[i + 1][k]), 1 if k in groove or j in groove else 0)
    for s, loop in ((-1, loops[0]), (1, loops[-1])):
        prev = loop
        for r, m in ((0.86, 0), (0.7, 2), (0.64, 3), (0.48, 2), (0.42, 3), (0.26, 2), (0.2, 3)):
            cur = [mb.vert((s * (H + 0.02 + cut(math.tau * k / n, r)), math.cos(math.tau * k / n) * r * R, math.sin(math.tau * k / n) * r * R)) for k in range(n)]
            for k in range(n):
                j = (k + 1) % n
                f = (prev[k], prev[j], cur[j], cur[k])
                mb.face(f if s > 0 else tuple(reversed(f)), m)
            prev = cur
        mb.face(prev if s > 0 else list(reversed(prev)), 2)
    for x, a in ((-0.9, 0.7), (0.75, 2.5)):                                              # chicots de branches sciées
        d = Vector((0, math.cos(a), math.sin(a)))
        rflib.tube(mb, [Vector((x, 0, 0)) + d * 0.7, Vector((x + 0.1, 0, 0)) + d * 1.08], [0.18, 0.14], 8, 0, cap=True)
        rflib.tube(mb, [Vector((x + 0.1, 0, 0)) + d * 1.075, Vector((x + 0.1, 0, 0)) + d * 1.1], [0.115, 0.11], 8, 2, wobble=0.0, cap=True)
    for x, a, size in ((-0.75, 1.2, 0.62), (0.1, 1.95, 0.5), (0.85, 1.35, 0.42)):         # coussins de mousse arrondis, posés sur l'écorce
        moss_pad(mb, x, a, size, R, 4, rng)
    return mb, ["M_Tronc_Rondin", "M_Tronc_Creux", "M_Bois_Cerne_Clair", "M_Bois_Cerne", "M_Mousse"]


def ruts():
    """Deux traces de terre battue qui filent vers l'eau (+y) : le rondin roule dans ce sens."""
    mb, rng = L.MeshBuilder(), random.Random(2)
    for cx in (-0.95, 0.95):
        left, right, steps = [], [], 9
        for i in range(steps + 1):
            y = -1.5 + 4.1 * i / steps
            w = 0.3 * (0.35 if i in (0, steps) else 1.0) * rng.uniform(0.8, 1.15)
            left.append(mb.vert((cx - w, y, 0.0)))
            right.append(mb.vert((cx + w, y, 0.0)))
        for i in range(steps):
            mb.face((left[i], right[i], right[i + 1], left[i + 1]), 0)
    return mb, ["M_Terre_Battue"]


def root_arch():
    """Racine géante en arche au-dessus du ravin : elle prend pied sur les deux rives. Portée à z = 0, sol 9,9 m plus bas."""
    mb = L.MeshBuilder()
    pts = [(-9.3, 4.6, -10.4), (-9.6, 4.2, -7.5), (-9.4, 3.1, -4.0), (-8.0, 1.4, -1.0), (-5.0, 0.2, 0.0), (-2, 0, 0.12), (0.5, 0.08, 0.05), (3.0, 0, 0.1),
           (5.6, 0.4, -0.2), (8.2, 1.8, -1.5), (9.4, 3.4, -4.6), (9.6, 4.3, -7.6), (9.2, 4.7, -10.4)]
    rad = [0.95, 0.7, 0.6, 0.54, 0.46, 0.44, 0.42, 0.44, 0.48, 0.55, 0.62, 0.72, 0.95]
    rflib.tube(mb, [Vector(p) for p in pts], rad, 10, 0, cap=True)
    for a, b, k in ((3, 5, 0.34), (6, 8, 0.32)):
        rflib.tube(mb, [Vector(p) + Vector((0, 0, 0.16)) for p in pts[a:b + 1]], [k * 0.7] + [k] * (b - a - 1) + [k * 0.7], 8, 1, cap=True)
    for foot, sx in ((pts[0], -1), (pts[-1], 1)):                                        # racines qui agrippent la rive
        f = Vector(foot)
        for ang in (0.4, 1.7, 2.9, 4.2, 5.4):
            d = Vector((math.cos(ang), math.sin(ang), 0))
            rflib.tube(mb, [f + Vector((0, 0, 1.2)), f + d * 0.9 + Vector((0, 0, 0.75)), f + d * 1.7 + Vector((0, 0, 0.3))], [0.4, 0.28, 0.1], 7, 0, cap=True)
    return mb, ["M_Tronc", "M_Mousse"]


# ------------------------------------------------------------------ eau et rochers

def smooth_path(pts, per=5):
    """Polyligne adoucie (Catmull-Rom)."""
    p = [Vector(v) for v in pts]
    p = [p[0] * 2 - p[1]] + p + [p[-1] * 2 - p[-2]]
    out = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
        for k in range(per):
            t = k / per
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [p[-2]]


def ripple(s, seed):
    return noise.noise(Vector((s * 1.7, seed, 0.0))) * 0.7 + noise.noise(Vector((s * 4.1, seed + 9.0, 0.0))) * 0.3


def sheet(mb, pts, side, half0, half1, seed, mat=0, veil=1, volume=0.5, strands=14):
    """Nappe d'eau : bombée au centre, plis verticaux, bords irréguliers ; puis des filets blancs par-dessus, effilés aux deux bouts."""
    path, side, nx = smooth_path(pts), Vector(side).normalized(), 18
    n = len(path)
    length = [0.0]
    for a, b in zip(path, path[1:]):
        length.append(length[-1] + (b - a).length)

    def normal(i):
        t = (path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized()
        return side.cross(t).normalized()
    up = normal(0)
    flip = -1.0 if up.z < 0 else 1.0

    def point(i, s, lift=0.0):
        k = length[i] / length[-1]
        half = half0 + (half1 - half0) * k
        edge = 1.0 + 0.06 * noise.noise(Vector((i * 0.35, seed + (5.0 if s > 0 else 0.0), 0.0)))
        depth = volume * min(1.0, k * 4.0) * (0.75 * (1 - s * s) + 0.9 * ripple(s * half, seed) + 0.12 * noise.noise(Vector((s * 3, i * 0.4, seed))))
        return path[i] + side * (s * half * edge) + normal(i) * flip * (depth + lift)
    def outward(ids, i):
        """Sens des faces : vers l'extérieur de la chute (sinon l'eau s'éclaire à l'envers)."""
        a, b, c = (Vector(mb.verts[k]) for k in ids[:3])
        return (b - a).cross(c - a).dot(normal(i) * flip) >= 0
    rows = [[mb.vert(point(i, -1 + 2 * j / nx)) for j in range(nx + 1)] for i in range(n)]
    for i in range(n - 1):
        for j in range(nx):
            uv = [((-1 + 2 * jj / nx) * half0 / 3.0, -length[ii] / 6.0) for ii, jj in ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))]
            f = (rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j])
            mb.face(*((f, mat, uv) if outward(f, i) else (f[::-1], mat, uv[::-1])))
    rng = random.Random(int(seed * 10) + 3)
    for k in range(strands):
        s = -0.93 + 1.86 * (k + rng.uniform(0.2, 0.8)) / strands
        i0 = rng.randint(0, max(1, n // 4))
        i1 = n - 1 if rng.random() < 0.6 else rng.randint(n // 2, n - 2)
        w = rng.uniform(0.03, 0.1)
        prev = None
        for i in range(i0, i1 + 1):
            t = (i - i0) / max(1, i1 - i0)
            ww = w * math.sin(math.pi * min(max(t, 0.06), 0.9)) / max(half0, 0.5) * 1.6
            cur = (mb.vert(point(i, s - ww, 0.07)), mb.vert(point(i, s + ww, 0.07)))
            if prev:
                uv = [(0, -length[i - 1] / 6), (0.2, -length[i - 1] / 6), (0.2, -length[i] / 6), (0, -length[i] / 6)]
                f = (prev[0], prev[1], cur[1], cur[0])
                mb.face(*((f, veil, uv) if outward(f, i) else (f[::-1], veil, uv[::-1])))
            prev = cur


def surface(mb, centre, rx, ry, seed, mat, segs=22):
    c = Vector(centre)
    ids = [mb.vert(c + Vector((math.cos(math.tau * k / segs) * rx * (1 + 0.1 * noise.noise(Vector((k * 0.7, seed, 0)))),
                               math.sin(math.tau * k / segs) * ry * (1 + 0.1 * noise.noise(Vector((k * 0.7, seed + 3, 0)))), 0))) for k in range(segs)]
    mb.face(ids, mat, [(mb.verts[i][0] / 5, mb.verts[i][1] / 5) for i in ids])


def boil(mb, a, b, depth, count, size, seed, mat=0):
    """Bouillon d'écume : boules serrées le long du pied de la chute, plus petites vers les bords et vers l'avant."""
    rng = random.Random(seed)
    a, b = Vector(a), Vector(b)
    front = Vector(depth)
    for k in range(count):
        t = (k + rng.uniform(0.1, 0.9)) / count
        q = rng.random() ** 1.6
        r = size * rng.uniform(0.6, 1.1) * (1 - 0.45 * abs(2 * t - 1)) * (1 - 0.55 * q)
        rflib.blob(mb, a.lerp(b, t) + front * q, (r * 1.25, r * 1.1, r * 0.75), seed + k, mat, subdiv=2, rough=0.2, freq=1.8)


def column(mb, x, y, top, bottom, radius, seed, rock=0, moss=1, wet=False):
    """Colonne de basalte comme celles du décor : six pans, léger fruit, dessus moussu (nu sous l'eau)."""
    rng = random.Random(seed)
    turn = rng.uniform(0, math.tau)
    def loop(z, k):
        return [mb.vert((x + math.cos(turn + math.tau * i / 6) * radius * k, y + math.sin(turn + math.tau * i / 6) * radius * k, z + (rng.uniform(-0.1, 0.1) if z > bottom else 0))) for i in range(6)]
    low, mid, high = loop(bottom, 1.12), loop(top - 0.35, 1.0), loop(top, 0.86)
    for i in range(6):
        j = (i + 1) % 6
        mb.face((low[i], low[j], mid[j], mid[i]), rock)
        mb.face((mid[i], mid[j], high[j], high[i]), rock if wet else moss)
    mb.face(high, rock if wet else moss)


def boulder(mb, x, y, z, r, seed):
    first = rflib.blob(mb, Vector((x, y, z)), (r * 1.15, r, r * 0.85), seed, 0, subdiv=2, rough=0.35, freq=1.1)
    rflib.paint_top(mb, first, 1, threshold=0.6, seed=seed)


def lake_fall():
    """Grande chute du lac : la rivière du plateau tombe dans une vasque de rochers, qui déborde dans le lac, loin devant la racine."""
    rock, water, foam = L.MeshBuilder(), L.MeshBuilder(), L.MeshBuilder()
    rng = random.Random(12)
    for i in range(7):                                                                   # socle de la vasque
        for j in range(3):
            x, y = -5.4 + i * 1.75 + (0.8 if j % 2 else 0.0), 75.6 + j * 1.75
            if x > 5.6:
                continue
            side = x < -4.4 or x > 3.7
            column(rock, x, y, (rng.uniform(1.7, 2.7) if side else 0.55), -20.0, 1.18, i * 5 + j, wet=not side)
    for x, y, z, r in ((-4.5, 74.8, 1.1, 0.95), (3.7, 74.8, 1.1, 0.9), (-4.9, 77.0, 1.8, 0.9), (4.2, 77.4, 1.8, 0.95), (-0.7, 74.7, 0.85, 0.5)):
        boulder(rock, x, y, z, r, int(x * 7 + y))
    surface(water, (-0.45, 76.9, 1.18), 4.1, 2.5, 1.0, 2)
    sheet(water, [(-0.4, 84.0, 16.62), (-0.4, 81.2, 16.72), (-0.4, 79.6, 16.45), (-0.4, 78.6, 14.6), (-0.4, 78.1, 10.0), (-0.4, 77.8, 5.0), (-0.4, 77.6, 1.15)],
          (1, 0, 0), 4.1, 3.5, 2.0, volume=0.55, strands=9)
    sheet(water, [(-0.4, 75.9, 1.2), (-0.4, 74.6, 1.22), (-0.4, 73.7, 0.75), (-0.4, 73.2, -1.0), (-0.4, 72.8, -5.0), (-0.4, 72.6, -9.5), (-0.4, 72.5, LAKE)],
          (1, 0, 0), 3.3, 3.9, 7.0, volume=0.7, strands=10)
    boil(foam, (-3.4, 77.2, 1.2), (2.6, 77.2, 1.2), (0, -0.9, 0), 13, 0.5, 40)
    boil(foam, (-4.2, 72.4, LAKE), (3.4, 72.4, LAKE), (0, -2.0, 0), 26, 0.95, 80)
    foam_arcs(foam, -0.4, 71.0, LAKE + 0.05, 5.2, random.Random(5), rings=3)
    return rock, water, foam


def last_fall():
    """Chute de la dernière zone : le ruisseau de la Source passe entre deux rochers et tombe d'un seul jet dans le lac."""
    rock, water, foam = L.MeshBuilder(), L.MeshBuilder(), L.MeshBuilder()
    d, s = Vector((0.707, -0.707, 0)), Vector((0.707, 0.707, 0))
    lip = Vector((11.2, 224.8, 0))

    def at(out, z, along=0.0):
        p = lip + d * out + s * along
        return (p.x, p.y, z)
    sheet(water, [at(-3.2, 15.98), at(-1.2, 16.02), at(0.4, 15.95), at(1.3, 14.9), at(1.7, 11.0), at(1.95, 3.0), at(2.1, -6.0), at(2.2, LAKE)],
          s, 1.75, 2.15, 4.0, volume=0.5, strands=7)
    # ruisseau : Z5_Rigole_Source a ses faces tournées vers le bas, il ne se voyait pas et la chute semblait sortir de l'herbe
    sheet(water, [at(-12.7, 15.96), at(-9.5, 15.96), at(-6.0, 15.96), at(-2.9, 15.97)], s, 1.45, 1.75, 4.0, volume=0.05, strands=5)
    for out, along, z, r in ((-0.3, -2.35, 15.9, 0.95), (-0.2, 2.35, 15.9, 1.0), (-2.0, -2.3, 15.95, 0.6), (-1.9, 2.4, 15.95, 0.65), (0.3, 0.55, 15.55, 0.42)):
        x, y, _ = at(out, 0, along)
        boulder(rock, x, y, z, r, int(along * 11 + out * 5 + 60))
    for out, along in ((-0.4, -1.9), (-0.5, 0.0), (-0.4, 1.9)):                          # la falaise porte la lèvre
        x, y, _ = at(out, 0, along)
        column(rock, x, y, 15.55, -20.0, 1.35, int(along * 3 + 30), wet=True)
    boil(foam, at(2.3, LAKE, -2.1), at(2.3, LAKE, 2.1), tuple(d * 1.6), 16, 0.8, 130)
    c = at(3.4, 0)
    foam_arcs(foam, c[0], c[1], LAKE + 0.05, 4.0, random.Random(8), rings=3)
    return rock, water, foam


def spring_mouth():
    """Bouche de rocher : l'eau sort d'un creux de la paroi. Sortie vers -y, lèvre à z = 0, ouverture de 2,4 m."""
    mb = L.MeshBuilder()
    for x, y, z, r in ((-1.75, 0.1, 0.1, 0.85), (1.75, 0.1, 0.05, 0.9), (-1.2, 0.2, 1.05, 0.75), (0.1, 0.15, 1.45, 0.85), (1.25, 0.2, 1.1, 0.75)):
        boulder(mb, x, y, z, r, int(x * 9 + z * 5 + 40))
    first = len(mb.faces)
    rflib.blob(mb, Vector((0, 0.75, 0.35)), (1.5, 0.4, 0.9), 3, 2, subdiv=2, rough=0.1)
    return mb, ["M_Roche", "M_Mousse", "M_Roche_Mouillee"], first


def build():
    water = ["M_Nappe_Chute", "M_Nappe_Filets", "M_Vasque"]
    mouth = spring_mouth()
    pieces = {"KIT_Rondin": bark_log(), "KIT_Ornieres": ruts(), "KIT_Arche_Racine": root_arch(), "KIT_Resurgence": mouth[:2]}
    for name, (rock, flow, foam) in (("KIT_Chute_Lac", lake_fall()), ("KIT_Chute_Fin", last_fall())):
        pieces[name + "_Roche"] = (rock, ["M_Roche", "M_Mousse"])
        pieces[name + "_Eau"] = (flow, water)
        pieces[name + "_Ecume"] = (foam, ["M_Bouillon"])
    return pieces


def finish():
    coll = bpy.data.collections[KIT]
    for name, colour in COLOURS.items():
        rlib.ensure_material(name, colour)
    done = []
    for name, (mb, mats) in build().items():
        old = bpy.data.objects.get(name)
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
        ob = L.mesh_object(name, mb, [L.M(m) for m in mats], coll)
        if set(mats) <= WATER:                                                           # l'eau est lisse, la roche reste à facettes
            ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
        done.append(ob)
    rflib.box_uv([o for o in done if not o.data.materials[0].name in WATER])
    print("N2_FINITION", [(o.name, len(o.data.polygons)) for o in done], "kit", export_kit(coll), "Mo")
    L.save()


finish()

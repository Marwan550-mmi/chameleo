"""Le jeu de pièces de l'archipel : îles, ruines, toiles, moulins, arbres, lanternes, nuages… Chaque pièce se pose avec (morceau, place)."""
import math

import numpy as np
from mathutils import Vector, geometry

from outils import (COL, DECOR, LUEUR, NUAGE, ORAGE, VENT, band, beam, box, edge_dist, ico, inside, lathe, lin, mix, n3, outline, path, put, ramp, ring,
                    rnd, rock, spin)

# sol clair et peu coloré : les quatre caméléons s'en détachent toujours
GRASS, GRASS_LIT, GRASS_DIM, LIP = lin("#e0cf8c"), lin("#a8cf95"), lin("#dd9a8e"), lin("#b08a5c")     # or, vert sauge, corail
GRASS_DEEP = lin("#c6b26a")
PATH, PATH_LIT, IVORY, IVORY_DIM = lin("#f7ead0"), lin("#fff6e2"), lin("#efe2cb"), lin("#cdb9a6")
CORAL, CORAL_DIM, GOLD, CREAM = lin("#f2694f"), lin("#c94b45"), lin("#f6b73c"), lin("#fbefd6")
WOOD, WOOD_DIM, ROPE, NIGHT, VIOLET = lin("#8a5a44"), lin("#62403a"), lin("#d8b98a"), lin("#2a2550"), lin("#6a4a8f")
TEAL = lin("#3f9c98")
CLIFF = [(0.0, lin("#c98f74")), (0.22, lin("#b4746a")), (0.5, lin("#7f5578")), (0.8, lin("#4b3a72")), (1.0, lin("#322a5a"))]
CALEO, CALEA, CALEON, CALEANE = lin("#ff8a1f"), lin("#2f8dff"), lin("#4bd15c"), lin("#a86bff")
TEAM = (CALEO, CALEA, CALEON, CALEANE)


# ------------------------------------------------------------------ îles

def island(name, cx, cy, rx, ry, top, depth, seed, areas=(), n=22, spikes=5, poly=None, collide=True, patches=True, chunk=None):
    """Île flottante : dessus plat peint par plages, lèvre d'herbe, falaise à pans qui s'effile, pointes de roche dessous."""
    rng = rnd(seed)
    chunk = chunk or name + "_Ile"
    poly = poly or outline(cx, cy, rx, ry, seed, n)
    n = len(poly)
    paint = list(areas)
    if patches:
        for i in range(max(3, int(rx * ry / 8))):                      # taches arrondies, coeur vif et pourtour plus sourd
            px, py, r = cx + rng.uniform(-rx, rx), cy + rng.uniform(-ry, ry), rng.uniform(1.0, 2.3)
            hue = (GRASS_LIT, GRASS_DEEP, GRASS_LIT, GRASS_DIM, GRASS_DEEP)[i % 5]
            sides, turn, flat = 11, rng.uniform(0, 6.28), rng.uniform(0.62, 0.95)
            wob = [rng.uniform(0.86, 1.12) for _ in range(sides)]
            blob = lambda q: [(px + math.cos(math.tau * k / sides + turn) * q * wob[k], py + math.sin(math.tau * k / sides + turn) * q * wob[k] * flat) for k in range(sides)]
            paint.insert(0, (blob(r * 0.62), hue))
            paint.insert(0, (blob(r), mix(GRASS, hue, 0.5)))
    pts, edges = [Vector(p) for p in poly], [(i, (i + 1) % n) for i in range(n)]
    for loop, _ in paint:
        i0 = len(pts)
        pts += [Vector(p) for p in loop]
        edges += [(i0 + k, i0 + (k + 1) % len(loop)) for k in range(len(loop))]
    for _ in range(int(rx * ry / 5)):
        q = (cx + rng.uniform(-rx, rx), cy + rng.uniform(-ry, ry))
        if inside(*q, poly) and edge_dist(*q, poly) > 0.6:
            pts.append(Vector(q))
    co, _, tris, *_ = geometry.delaunay_2d_cdt(pts, edges, [], 0, 1e-4)
    V = [(p.x, p.y, top) for p in co]
    keep, colors = [], []
    for t in tris:
        a, b, c = (co[i] for i in t)
        mx, my = (a.x + b.x + c.x) / 3, (a.y + b.y + c.y) / 3
        if abs((b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x)) < 1e-6 or not inside(mx, my, poly):
            continue
        keep.append(t)
        colors.append(next((col for loop, col in reversed(paint) if inside(mx, my, loop)), GRASS))
    look = dict(zip([tuple(np.round(np.mean([V[i] for i in t], axis=0), 3)) for t in keep], colors))
    put(chunk, DECOR, V, keep, lambda p, nn: look.get(tuple(np.round(p, 3)), GRASS), jitter=0.035, seed=seed)
    # lèvre, terre, falaise
    levels = [(0.0, 0.0), (0.22, -0.38), (-0.05, -0.42), (0.5, -1.5)] + [(None, f) for f in (0.22, 0.42, 0.64, 0.84)]
    S = []
    for off, z in levels:
        for px, py in poly:
            d = Vector((px - cx, py - cy))
            u = d.normalized()
            if off is not None:
                q = d + u * off * (rng.uniform(0.5, 1.3) if off > 0.3 else 1)
                S.append((cx + q.x, cy + q.y, top + z * (rng.uniform(0.85, 1.25) if z < 0 else 1)))
            else:
                k = (1 - z) ** 0.72 * rng.uniform(0.82, 1.12)
                S.append((cx + d.x * k, cy + d.y * k, top - depth * z * rng.uniform(0.86, 1.14)))
    S.append((cx + rng.uniform(-1, 1), cy + rng.uniform(-1, 1), top - depth))
    rows = len(levels)
    quad = lambda r: [(r * n + i, (r + 1) * n + i, (r + 1) * n + (i + 1) % n, r * n + (i + 1) % n) for i in range(n)]
    put(chunk, DECOR, S, quad(0), LIP, seed=seed + 1)
    side = [t for r in range(1, rows - 1) for q in quad(r) for t in ((q[0], q[1], q[2]), (q[0], q[2], q[3]))]
    side += [((rows - 1) * n + i, len(S) - 1, (rows - 1) * n + (i + 1) % n) for i in range(n)]
    cliff = lambda p, nn: ramp(CLIFF, (top - p[2]) / depth) * (1.0 + 0.16 * nn[2] - 0.1 * nn[0])
    put(chunk, DECOR, S, side, cliff, jitter=0.08, seed=seed + 2)
    for k in range(spikes):
        a, r = math.tau * k / max(spikes, 1) + rng.uniform(-0.4, 0.4), rng.uniform(0.35, 0.72)
        x, y, w = cx + math.cos(a) * rx * r, cy + math.sin(a) * ry * r, rng.uniform(0.14, 0.24) * min(rx, ry)
        z0, ln = top - depth * 0.3, depth * rng.uniform(0.45, 0.85)
        lathe(chunk, x, y, z0 - ln, [(0.05, 0), (w * 0.45, ln * 0.45), (w, ln)], 5, cliff, rng.uniform(0, 6), cap=False)
    if collide:
        put("COL_" + name, COL, V, keep, (1, 1, 1))
        put("COL_" + name, COL, S[:3 * n], quad(0) + quad(1), (1, 1, 1))
    return poly


def disc_areas(cx, cy, rings, seed):
    """Dallage rond : couronnes alternées de pierre ivoire."""
    out = []
    for r, col in rings:
        out.append((ring(cx, cy, r, 14, seed), col))
    return out


def slab(chunk, x, y, z, r, turn, color, h=0.07, n=6):
    lathe(chunk, x, y, z - 0.05, [(r * 1.05, 0), (r, h + 0.05)], n, color, turn)


def stepping(chunk, line, z, seed, size=0.46, step=1.15, side=0.35):
    rng = rnd(seed)
    run = 0.0
    for a, b in zip(line, line[1:]):
        d = Vector(b) - Vector(a)
        t = d.normalized()
        while run < d.length:
            p = Vector(a) + t * run
            s = rng.uniform(-side, side)
            slab(chunk, p.x - t.y * s, p.y + t.x * s, z, size * rng.uniform(0.8, 1.25), rng.uniform(0, 6), PATH_LIT if rng.random() < 0.5 else PATH)
            run += step
        run -= d.length


# ------------------------------------------------------------------ végétation

def tuft(chunk, x, y, z, size, seed, color=None, blades=6):
    rng = rnd(seed + 0.3)
    V, F, W = [], [], []
    for _ in range(blades):
        a, b = rng.uniform(0, math.tau), rng.uniform(0, math.tau)
        r = 0.22 * size
        px, py = x + math.cos(a) * r, y + math.sin(a) * r
        h, w = size * rng.uniform(0.7, 1.2), size * 0.1
        lean = 0.35 * h
        i = len(V)
        V += [(px - math.sin(b) * w, py + math.cos(b) * w, z), (px + math.sin(b) * w, py - math.cos(b) * w, z), (px + lean, py + 0.1 * h * math.cos(b), z + h)]
        W += [0, 0, 0.8]
        F.append((i, i + 1, i + 2))
    c = color if color is not None else (lin("#ffdf85"), lin("#9dbb8a"), lin("#e8b455"), lin("#ee7f63"))[int(seed) % 4]
    put(chunk, VENT, V, F, c, W, 0.12, seed)


def pinwheel(chunk, x, y, z, size, seed, color=None, petals=5):
    """Fleur-moulinet : pétales en hélice, la fleur de l'archipel."""
    rng = rnd(seed + 0.7)
    h = size * rng.uniform(1.3, 1.9)
    beam(chunk, (x, y, z), (x + 0.06, y, z + h), size * 0.05, lin("#7e9a5a"), 4, VENT, 0.25)
    c = np.array([x + 0.06, y - 0.05, z + h])
    col = color if color is not None else (CORAL, GOLD, lin("#f49ab0"), CREAM)[int(seed) % 4]
    up, right = np.array([0, -0.45, 0.9]), np.array([1, 0, 0])
    V, F = [], []
    for k in range(petals):
        a, b = math.tau * k / petals, math.tau * (k + 0.62) / petals
        p = lambda t, r: c + (right * math.cos(t) + up * math.sin(t)) * size * r
        i = len(V)
        V += [c, p(a, 0.95), p((a + b) / 2, 1.0) + np.array([0, -0.18 * size, 0]), p(b, 0.5)]
        F.append((i, i + 1, i + 2, i + 3))
    put(chunk, VENT, V, F, col, 0.35, 0.1, seed)
    rock(chunk, c + np.array([0, -0.06 * size, 0]), (size * 0.2,) * 3, seed, GOLD if col is not GOLD else CORAL, VENT, 3, detail=1, wind=0.35)


def parasol(chunk, x, y, z, h, seed, color=None, lean=0.35):
    """Arbre-parasol couché par le vent : tronc courbe, plateaux de feuillage corail."""
    rng = rnd(seed + 0.11)
    r = h * 0.055
    top = (x + lean * h * 0.55, y + rng.uniform(-0.1, 0.1) * h, z + h)
    mid = (x + lean * h * 0.1, y, z + h * 0.5)
    path(chunk, [(x - 0.06 * h, y, z - 0.3), (x, y, z + h * 0.2), mid, (x + lean * h * 0.32, y, z + h * 0.78), top], [r * 1.8, r * 1.2, r, r * 0.8, r * 0.5], WOOD, 6)
    base = color if color is not None else CORAL
    for i, (dx, dz, k) in enumerate(((0.0, 0.0, 1.0), (0.42, -0.14, 0.62), (-0.38, -0.1, 0.55), (0.1, 0.17, 0.6))):
        c = (top[0] + dx * h * 0.8, top[1] + rng.uniform(-0.15, 0.15) * h, top[2] + dz * h)
        rr = h * 0.42 * k
        rock(chunk, c, (rr * 1.15, rr, rr * 0.42), seed + i, lambda p, nn, b=base: mix(b * 0.62, mix(b, lin("#ffc59a"), 0.3), max(0, min(1, nn[2] * 0.7 + 0.4))),
             VENT, 8, 0.68, 1, 0.12)


def bush(chunk, x, y, z, r, seed, color=None):
    rng = rnd(seed + 0.21)
    base = color if color is not None else (lin("#f08f74"), lin("#e6c05e"), lin("#d98fae"))[int(seed) % 3]
    for i in range(3):
        a = math.tau * i / 3 + rng.uniform(0, 1)
        k = r * (1.0 if i == 0 else rng.uniform(0.55, 0.75))
        o = 0 if i == 0 else r * 0.75
        rock(chunk, (x + math.cos(a) * o, y + math.sin(a) * o, z + k * 0.45), (k, k, k * 0.72), seed + i,
             lambda p, nn, b=base: b * (0.72 + 0.42 * max(0, nn[2])), VENT, 7, 0.7, 1, 0.1, floor=-k * 0.5)


# ------------------------------------------------------------------ pierre et bois

def stone(chunk, x, y, z, r, seed, color=None, squash=0.75, collide=False):
    c = color if color is not None else lin("#b99a93")
    rock(chunk, (x, y, z + r * squash * 0.35), (r, r * 0.92, r * squash), seed, lambda p, nn: c * (0.78 + 0.3 * max(0, nn[2])), cuts=10)
    if collide:
        solid(x, y, z, r * 0.85, r * 1.1)


def solid(x, y, z, r, h, name="COL_Decor"):
    """Collision simple d'un volume : un prisme à huit pans."""
    V = [(px, py, zz) for zz in (z - 0.3, z + h) for px, py in ring(x, y, r, 8)]
    put(name, COL, V, [(k, (k + 1) % 8, 8 + (k + 1) % 8, 8 + k) for k in range(8)] + [tuple(range(8, 16))], (1, 1, 1))


def column(chunk, x, y, z, h, seed, r=0.5, broken=False, collide=True):
    rng = rnd(seed)
    lathe(chunk, x, y, z, [(r * 1.45, 0), (r * 1.45, 0.28), (r * 1.15, 0.34)], 8, IVORY_DIM)
    lathe(chunk, x, y, z + 0.3, [(r, 0), (r * 0.88, h - 0.3)], 8, lambda p, nn: IVORY * (0.9 + 0.1 * nn[0]))
    if broken:
        V = [(px, py, z + h + rng.uniform(-0.1, 0.55)) for px, py in ring(x, y, r * 0.88, 8)] + [(x, y, z + h)]
        put(chunk, DECOR, V + [(px, py, z + h - 0.05) for px, py in ring(x, y, r * 0.88, 8)], [(k, (k + 1) % 8, 8) for k in range(8)] + [(9 + k, 9 + (k + 1) % 8, (k + 1) % 8, k) for k in range(8)], IVORY)
    else:
        lathe(chunk, x, y, z + h, [(r * 0.95, 0), (r * 1.4, 0.2), (r * 1.4, 0.48)], 8, IVORY)
    if collide:
        solid(x, y, z, r * 1.3, h)


def arch(chunk, x, y, z, w, h, seed, turn=0.0, color=IVORY, thick=0.8, accent=None, pillars=True, crown=True):
    """Arche de pierre taillée, légèrement ouverte ; `accent` : clef de voûte colorée ; piliers et voûte peuvent être séparés."""
    rng = rnd(seed)
    c, s = math.cos(turn), math.sin(turn)
    at = lambda u: (x + u * c, y + u * s)
    for sg in (-1, 1) if pillars else ():
        px, py = at(sg * w / 2)
        for k in range(3):
            hh = h * 0.6 / 3
            box(chunk, (px, py, z + hh * (k + 0.5)), (thick * rng.uniform(0.95, 1.12), thick * rng.uniform(0.95, 1.1), hh * 0.97), color, turn + rng.uniform(-0.05, 0.05))
        solid(px, py, z, thick * 0.62, h * 0.6)
    n = 7
    for k in range(n if crown else 0):
        a = math.pi * (k + 0.5) / n
        u, v = math.cos(a) * w / 2, math.sin(a) * h * 0.4
        px, py = at(u)
        ln = math.pi * (w / 2 + h * 0.4) / 2 / n * 1.06
        vb = [(-thick / 2, -thick / 2, -ln / 2), (thick / 2, -thick / 2, -ln / 2), (thick / 2, thick / 2, -ln / 2), (-thick / 2, thick / 2, -ln / 2)]
        vb = np.array(vb + [(p[0], p[1], ln / 2) for p in vb])
        tx = np.array([-math.sin(a) * w / 2, math.cos(a) * h * 0.4])
        tx = tx / np.linalg.norm(tx)                                    # tangente (le long de l'arc), normale vers l'extérieur
        nx = np.array([tx[1], -tx[0]])
        uu = vb[:, 2] * tx[0] + vb[:, 0] * nx[0]
        zz = vb[:, 2] * tx[1] + vb[:, 0] * nx[1]
        world = np.stack([px + uu * c - vb[:, 1] * s, py + uu * s + vb[:, 1] * c, z + h * 0.6 + v + zz], axis=1)
        put(chunk, DECOR if accent is None or k != n // 2 else LUEUR, world, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)],
            accent if accent is not None and k == n // 2 else color, seed=seed + k)


def lantern(chunk, x, y, z, h, color=GOLD, post=True):
    """Lanterne de toile : mât de bois, lampion à huit pans qui luit."""
    if post:
        beam(chunk, (x, y, z - 0.2), (x, y, z + h), 0.07, WOOD, 5)
        beam(chunk, (x, y, z + h * 0.97), (x + 0.45, y, z + h * 1.02), 0.045, WOOD, 4)
        x, z = x + 0.42, z + h - 0.62
    lathe(chunk, x, y, z, [(0.1, 0), (0.24, 0.1), (0.27, 0.28), (0.1, 0.46)], 8, color, mat=LUEUR, wind=1.0)      # 1 : lanterne de veille, sa lueur suit l'orage (shader)
    lathe(chunk, x, y, z + 0.44, [(0.15, 0), (0.05, 0.12)], 6, WOOD_DIM)


def garland(chunk, a, b, sag, seed, count=9, colors=(CORAL, GOLD, CREAM, TEAL)):
    """Guirlande de fanions tendue entre deux points."""
    a, b = Vector(a), Vector(b)
    at = lambda t: a.lerp(b, t) + Vector((0, 0, -sag * 4 * t * (1 - t)))
    path(chunk, [at(i / 10) for i in range(11)], 0.03, ROPE, 3, VENT, [0.5 * math.sin(math.pi * i / 10) for i in range(11)])
    d = (b - a).normalized() * ((b - a).length / count * 0.34)
    for i in range(count):
        p = at((i + 0.5) / count)
        w = 0.5 * math.sin(math.pi * (i + 0.5) / count)
        put(chunk, VENT, [(p - d)[:], (p + d)[:], (p + Vector((0.1, 0, -d.length * 2.1)))[:]], [(0, 1, 2)], colors[i % len(colors)], [w, w, w + 0.45], seed=seed + i)


def flag(chunk, x, y, z, h, seed, color=CORAL, length=2.2, width=0.9, post=True):
    """Oriflamme : longue toile qui file dans le sens du vent (+X)."""
    if post:
        path(chunk, [(x, y, z - 0.3), (x, y, z + h)], [0.1, 0.06], WOOD, 6)
        rock(chunk, (x, y, z + h + 0.08), (0.14,) * 3, seed, GOLD, cuts=2, detail=1)
    n = 6
    V, W = [], []
    for i in range(n + 1):
        t = i / n
        ww = width * (1 - 0.55 * t) / 2
        drop = -0.25 * t * t * length
        V += [(x + t * length, y + 0.12 * math.sin(t * 5), z + h - width / 2 - 0.1 + drop + ww), (x + t * length, y + 0.12 * math.sin(t * 5), z + h - width / 2 - 0.1 + drop - ww)]
        W += [t, t]
    put(chunk, VENT, V, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)], lambda p, nn: color if int((p[0] - x) / length * 6) % 3 else mix(color, CREAM, 0.75), W, seed=seed)


def mill_tower(chunk, x, y, z, h, seed, r=1.7):
    """Tour de moulin : pierre ivoire, bandeau corail, toit de toile."""
    lathe(chunk, x, y, z - 0.1, [(r * 1.18, 0), (r * 1.12, 0.5)], 10, IVORY_DIM)
    lathe(chunk, x, y, z + 0.4, [(r, 0), (r * 0.74, h - 1.9)], 10, lambda p, nn: IVORY * (0.86 + 0.12 * nn[0] + 0.1 * max(0, nn[2])), cap=False)
    lathe(chunk, x, y, z + h - 1.6, [(r * 0.86, 0), (r * 0.86, 0.36)], 10, CORAL_DIM)
    lathe(chunk, x, y, z + h - 1.24, [(r * 0.98, 0), (r * 0.5, 1.1), (0.08, 2.0)], 10, lambda p, nn: CORAL if int(math.atan2(p[1] - y, p[0] - x) * 5 / math.pi + 20) % 2 else CREAM)
    box(chunk, (x + 0.1, y - r * 0.98, z + 0.95), (0.95, 0.3, 1.7), WOOD_DIM)
    for a, hh in ((-0.9, 2.6), (-2.3, 3.0), (-1.45, 3.5)):
        rr = r * (1 - 0.26 * hh / (h - 1.9)) * 0.985
        box(chunk, (x + math.cos(a) * rr, y + math.sin(a) * rr, z + hh), (0.16, 0.42, 0.62), GOLD, a, LUEUR)


def mill_sails(chunk, hub, radius, seed, color=CORAL, blades=4, offset=0.35):
    """Ailes de toile tournées vers la caméra (plan X-Z), axe selon Y."""
    hx, hy, hz = hub
    lathe(chunk, hx, hy, hz - 0.28, [(0.34, 0), (0.34, 0.56)], 8, WOOD)
    for k in range(blades):
        a = offset + math.tau * k / blades
        u, v = np.array([math.cos(a), 0, math.sin(a)]), np.array([-math.sin(a), 0, math.cos(a)])
        c = np.array(hub, dtype=float)
        beam(chunk, c, c + u * radius, 0.09, WOOD, 5, r2=0.05)
        for j in range(4):
            r0, r1 = radius * (0.2 + 0.19 * j), radius * (0.2 + 0.19 * (j + 1))
            w = radius * 0.27
            q = [c + u * r0 + v * 0.05, c + u * r1 * 0.995 + v * 0.05, c + u * r1 * 0.995 + v * w + np.array([0, 0.28, 0]), c + u * r0 + v * w + np.array([0, 0.28, 0])]
            put(chunk, VENT, q, [(0, 1, 2, 3)], color if (j + k) % 2 else CREAM, [0, 0, 0.12, 0.12], seed=seed + j + k * 7)
        beam(chunk, c + u * radius * 0.2 + v * radius * 0.27 + np.array([0, 0.28, 0]), c + u * radius * 0.96 + v * radius * 0.27 + np.array([0, 0.28, 0]), 0.035, WOOD_DIM, 4)


def crate(chunk, x, y, z, s, turn=0.0):
    box(chunk, (x, y, z + s / 2), (s, s, s), lin("#b07a55"), turn)
    for k in (-1, 1):
        box(chunk, (x, y, z + s / 2 + k * s * 0.36), (s * 1.05, s * 1.05, s * 0.14), WOOD_DIM, turn)


def jar(chunk, x, y, z, s, color=TEAL):
    lathe(chunk, x, y, z, [(0.28 * s, 0), (0.46 * s, 0.3 * s), (0.42 * s, 0.62 * s), (0.2 * s, 0.82 * s), (0.27 * s, 0.95 * s)], 8, lambda p, nn: color if p[2] - z < 0.55 * s else mix(color, CREAM, 0.6))


def chimes(chunk, x, y, z, h, seed):
    """Carillon éolien : portique, cinq tubes dorés."""
    w = 1.9
    for sg in (-1, 1):
        beam(chunk, (x + sg * w / 2, y, z - 0.2), (x + sg * w * 0.42, y, z + h), 0.09, WOOD, 6, r2=0.07)
    path(chunk, [(x - w * 0.62, y, z + h - 0.06), (x, y, z + h + 0.16), (x + w * 0.62, y, z + h - 0.06)], 0.09, WOOD, 6)
    for i in range(5):
        px, ln = x - 0.6 + 0.3 * i, h * (0.34 + 0.07 * ((i * 2) % 5))
        beam(chunk, (px, y, z + h), (px, y, z + h - 0.3), 0.02, ROPE, 3, VENT, 0.1)
        beam(chunk, (px, y, z + h - 0.3), (px, y, z + h - 0.3 - ln), 0.065, GOLD, 6, VENT, 0.2)


def lighthouse(chunk, x, y, z, h, seed):
    """Phare de pierre ; la lampe (interactive) se pose à z + h."""
    lathe(chunk, x, y, z - 0.1, [(1.5, 0), (1.42, 0.45), (1.2, 0.5)], 8, IVORY_DIM)
    for k in range(5):
        r0, r1 = 1.12 - 0.1 * k, 1.12 - 0.1 * (k + 1)
        lathe(chunk, x, y, z + 0.4 + (h - 0.9) * k / 5, [(r0, 0), (r1, (h - 0.9) / 5)], 8, VIOLET * 1.15 if k % 2 else IVORY, cap=False)
    lathe(chunk, x, y, z + h - 0.5, [(0.62, 0), (1.15, 0.28), (1.15, 0.5)], 8, IVORY)
    solid(x, y, z, 1.35, h)


# ------------------------------------------------------------------ nuages

def cog(chunk, x, y, z, r, teeth=10, thick=0.35, tilt=0.0, turn=0.0, color=IVORY_DIM, inner=CORAL_DIM):
    """Engrenage de pierre : couronne dentée, disque et moyeu ; tilt le dresse (0 : couché), turn l'oriente."""
    outline2, n = [], teeth * 4
    for k in range(n):
        q = r if k % 4 in (0, 1) else r * 0.82
        outline2.append((math.cos(math.tau * k / n) * q, math.sin(math.tau * k / n) * q))

    def place(pts):
        out = []
        for px, py, pz in pts:
            py, pz = py * math.cos(tilt) - pz * math.sin(tilt), py * math.sin(tilt) + pz * math.cos(tilt)
            out.append((x + px * math.cos(turn) - py * math.sin(turn), y + px * math.sin(turn) + py * math.cos(turn), z + pz))
        return out
    V = place([(a, b, 0) for a, b in outline2] + [(a, b, thick) for a, b in outline2])
    put(chunk, DECOR, V, [(k, (k + 1) % n, n + (k + 1) % n, n + k) for k in range(n)] + [tuple(range(n, 2 * n)), tuple(reversed(range(n)))], color, jitter=0.05, seed=x + y)
    for q, h, col in ((0.60, 0.03, inner), (0.44, 0.06, color), (0.2, 0.14, GOLD)):
        m = 12
        loop = [(math.cos(math.tau * k / m) * q * r, math.sin(math.tau * k / m) * q * r) for k in range(m)]
        W = place([(a, b, thick * 0.5) for a, b in loop] + [(a, b, thick + h) for a, b in loop])
        put(chunk, DECOR, W, [(k, (k + 1) % m, m + (k + 1) % m, m + k) for k in range(m)] + [tuple(range(m, 2 * m))], col, jitter=0.03, seed=x + q)


def puff(chunk, center, r, seed, lit=None, dim=None, mat=NUAGE, count=5, squash=0.62, detail=2, spread=1.0):
    """Nuage : grosses boules rondes et bombées, dessus doré, dessous rose."""
    rng = rnd(seed + 0.9)
    lit = lin("#ffeccb") if lit is None else lit
    dim = lin("#d99bbd") if dim is None else dim
    paint = lambda p, nn: mix(dim, lit, max(0.0, min(1.0, 0.5 + 0.62 * nn[2] - 0.18 * nn[0])))
    dirs, faces = ico(detail)
    for i in range(count):
        a = math.tau * i / max(count - 1, 1) + rng.uniform(-0.3, 0.3)
        k = 1.0 if i == 0 else rng.uniform(0.5, 0.78)
        o = 0 if i == 0 else r * 0.85 * spread
        c = np.array([center[0] + math.cos(a) * o * 1.25, center[1] + math.sin(a) * o * 0.8, center[2] + (0 if i == 0 else rng.uniform(-0.25, 0.1) * r)])
        v = dirs * np.array([1 + 0.07 * n3(*(d * 1.8), seed + i) for d in dirs])[:, None] * r * k * np.array([1, 1, squash])
        put(chunk, mat, v + c, faces, paint, 0.15, 0.03, seed + i)


def cumulus(blobs, center, r, tall, seed, lit, dim, buds=15, anvil=False):
    """Tour d'orage : un corps massif au dessous plat, couvert de boursouflures de toutes tailles, petites en haut ; sommet en enclume si on veut.
    Les boules s'ajoutent à `blobs` ; `settle` les pose sans ce qui ne se voit jamais."""
    rng = rnd(seed + 0.13)
    cx, cy, cz = center
    tint = lambda p, nn: mix(dim, lit, max(0.0, min(1.0, 0.12 + 0.46 * nn[2] + 0.5 * max(0.0, (p[2] - cz) / tall) - 0.16 * nn[0])))

    def blob(c, rx, ry, rz, flat, detail, sd):
        dirs, faces = ico(detail)
        v = dirs * np.array([1 + 0.09 * n3(*(d * 1.7), sd) for d in dirs])[:, None] * np.array([rx, ry, rz])
        v[:, 2] = np.where(v[:, 2] < 0, v[:, 2] * flat, v[:, 2])
        blobs.append((np.array(c, dtype=float), np.array([rx, ry, rz]), flat, v + np.array(c), faces, tint, sd))
    width = lambda t: (1.0 - 0.42 * t) * (0.9 + 0.1 * math.cos(t * 9 + seed))
    blob((cx, cy, cz), r, r * 0.8, tall * 0.94, 0.16, 3, seed)
    for k in range(buds):                                              # en spirale autour du corps, tourné vers nous ; de la grosse épaule au petit bouton
        t = (k + 0.6) / buds
        a = -math.pi / 2 + 2.35 * math.sin(k * 2.4 + seed)
        ring_r = r * width(t) * math.sqrt(max(0.05, 1 - (t * 0.93) ** 2))
        q = r * (0.20 + 0.34 * rng.random() ** 1.6) * (1.12 - 0.35 * t)
        c = (cx + math.cos(a) * ring_r * 0.96, cy + math.sin(a) * ring_r * 0.78, cz + tall * 0.94 * t * 0.97)
        blob(c, q * rng.uniform(0.95, 1.3), q, q * rng.uniform(0.72, 0.95), 0.55, 3 if q > r * 0.3 else 2, seed + 0.7 * k + 3)
    for k in range(3):                                                 # le sommet bouillonne
        q = r * rng.uniform(0.24, 0.4)
        blob((cx + (k - 1) * r * 0.3, cy - r * 0.1, cz + tall * rng.uniform(0.86, 1.0)), q * 1.15, q, q * 0.85, 0.6, 3, seed + 50 + k)
    if anvil:
        for k in range(6):
            u = (k - 2.5) / 2.5
            q = r * (0.95 - 0.3 * abs(u)) * rng.uniform(0.85, 1.1)
            blob((cx + u * r * 1.35 + r * 0.2, cy + rng.uniform(-0.2, 0.2) * r, cz + tall * rng.uniform(0.88, 0.95)), q, q * 0.8, q * 0.42, 0.5, 3, seed + 70 + k)


def settle(chunk, blobs, eyes, mat=ORAGE):
    """Pose les boules d'un front en retirant les facettes enfouies dans une autre boule ou tournées à l'opposé de toutes les caméras `eyes`.
    On garde une couronne de facettes autour des visibles : lissage et couleurs de ce qui se voit restent identiques."""
    eyes = np.asarray(eyes, dtype=float)
    for k, (c, radii, flat, v, faces, tint, sd) in enumerate(blobs):
        f = np.asarray(faces)
        a, b, d = v[f[:, 0]], v[f[:, 1]], v[f[:, 2]]
        mid, nn = (a + b + d) / 3, np.cross(b - a, d - a)
        seen = ((nn[:, None, :] * (eyes[None] - mid[:, None, :])).sum(2) > 0).any(1)
        corners = np.stack([a, b, d])
        for j, (c2, r2, flat2, *_) in enumerate(blobs):
            if j == k or np.linalg.norm(c2 - c) > radii.max() + r2.max():
                continue
            q = corners - c2
            q = q / np.where(np.stack([q[..., 0] * 0, q[..., 1] * 0, q[..., 2]], -1) < 0, r2 * np.array([1, 1, flat2]), r2)
            seen &= ~((q ** 2).sum(-1) < 0.88 ** 2).all(0)              # les trois coins bien enfouis
        near = np.zeros(len(v), dtype=bool)
        near[f[seen].ravel()] = True
        put(chunk, mat, v, faces, tint, 0.15, 0.02, sd, keep=near[f].any(1))


def kite(chunk, hub, size, color, seed=1.0):
    """Cerf-volant losange dans le plan X-Z incliné, longue queue de rubans."""
    hx, hy, hz = hub
    p = lambda u, v, d=0.0: (hx + u * size, hy + 0.35 * v * size + d * size, hz + v * size * 0.94)
    top, bot, left, right, mid = p(0, 0.9), p(0, -1.25), p(-0.85, 0.15), p(0.85, 0.15), p(0, 0.12, 0.16)
    cream = mix(color, CREAM, 0.72)
    V = [top, left, bot, right, mid]
    put(chunk, VENT, V, [(0, 1, 4)], color, 0.02, seed=seed)
    put(chunk, VENT, V, [(1, 2, 4)], cream, 0.02, seed=seed)
    put(chunk, VENT, V, [(2, 3, 4)], color, 0.02, seed=seed)
    put(chunk, VENT, V, [(3, 0, 4)], cream, 0.02, seed=seed)
    beam(chunk, top, bot, 0.035 * size, WOOD, 4)
    beam(chunk, left, right, 0.035 * size, WOOD, 4)
    for i in range(5):
        a = np.array(bot) + np.array([0.1 * math.sin(i), 0.62, -0.42 * size * (i + 0.6)])         # derrière le pilote, jamais devant lui
        w = 0.2 * (i + 1)
        put(chunk, VENT, [a, a + np.array([-0.26, 0, 0.14]) * size, a + np.array([-0.26, 0, -0.14]) * size, a + np.array([0.26, 0, 0.14]) * size, a + np.array([0.26, 0, -0.14]) * size],
            [(0, 1, 2), (0, 4, 3)], color if i % 2 else cream, w, seed=seed + i)


def bird(chunk, x, y, z, s, turn, color=CREAM):
    v = spin([(0, -0.5, 0), (0, 0.5, 0.05), (-1.3, 0.1, 0.42), (1.3, 0.1, 0.42), (-0.5, 0, 0.2), (0.5, 0, 0.2)], turn) * s + np.array([x, y, z])
    put(chunk, VENT, v, [(0, 5, 1), (0, 1, 4), (5, 3, 1), (4, 1, 2)], color, [0, 0, 1, 1, 0.3, 0.3], seed=x)

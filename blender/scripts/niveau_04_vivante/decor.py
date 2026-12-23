"""Décor de la map 4 « La canopée vivante » : cinq lieux distincts reliés par l'eau."""
import math
import random

import numpy as np
from mathutils import Vector

import facettes as X
import geo as G
import plan as P
from geo import lin, mix, n3

BARK, SOIL, ROCK, VEG, GLOW = "M_Canopee_Ecorce", "M_Canopee_Sol", "M_Canopee_Roche", "M_Canopee_Vegetal", "M_Canopee_Lueur"
STREAM, FALL, SHAFT = "M_Nappe_Ruisseau", "M_Nappe_Chute", "M_Canopee_Rayon"

MOSS, MOSS_LIT, EARTH, WET = lin("#4c8f3a"), lin("#8cc152"), lin("#a87f52"), lin("#5b4a35")
PAL = {  # sombre, clair des feuillages par lieu
    1: (lin("#1f5a34"), lin("#7fc24a")), 2: (lin("#143a55"), lin("#3f9d92")), 3: (lin("#6b7a22"), lin("#e4c94e")),
    4: (lin("#1c6a4c"), lin("#7fe08a")), 5: (lin("#1e6b45"), lin("#8fdc62")),
}
BROWN, BROWN_LIT, NIGHT = lin("#6d4a34"), lin("#9b7350"), lin("#3a3f63")
PETALS = [lin(h) for h in ("#ff9ec4", "#fff1c9", "#ffb14a", "#b98cff", "#7fd4ff")]
POWER = {"Caleo": lin("#ff8a2a"), "Calea": lin("#3fa9ff"), "Caleon": lin("#5fdc4a"), "Caleane": lin("#b45cff")}


def rnd(seed):
    return random.Random(seed)


def smooth(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def ground(z0, streams=(), trail=(), low=MOSS, high=MOSS_LIT, earth=EARTH, amp=0.03, seed=0.0, flat=(), width=1.35, depth=0.5, trail_w=1.5):
    """Fonctions hauteur et couleur d'une terrasse : lits de ruisseau creusés, sentier de terre, mousse en taches."""
    def height(x, y):
        z = z0 + amp * n3((x, y, 0), seed, 0.35)
        for s in streams:
            d, _ = G.line_dist(x, y, s)
            z -= depth * (1 - smooth(0.35 * width, width * 1.25, d))
        for fx, fy, fr, dz in flat:
            d = math.hypot(x - fx, y - fy)
            z += dz * (1 - smooth(fr * 0.75, fr * 1.15, d))
        return z

    joined = lambda p, k: any(G.line_dist(*p, t)[0] < 0.8 for j, t in enumerate(trail) if j != k)      # un bout libre s'effile, un carrefour reste large
    areas = [(X.strip(t, trail_w * 0.72, seed + k, ends=tuple(1.0 if joined(p, k) else 0.3 for p in (t[0], t[-1]))), X.EARTH) for k, t in enumerate(trail)]
    areas += [(X.strip(s, width * 0.95, seed + 20 + k), ROCK) for k, s in enumerate(streams)]
    marks = [X.strip(s, width * w, seed + 40, 0.04) for s in streams for w in (0.4, 1.35)]
    marks += [X.ring(fx, fy, fr * k) for fx, fy, fr, _ in flat for k in (0.4, 0.75, 1.15)]
    return height, X.Skin(areas=areas, marks=marks)


# ------------------------------------------------------------------ arbres et racines

def giant_trunk(chunk, x, y, r, z0, z1, seed, color=BROWN, moss=MOSS, lean=(0, 0), roots=7, root_len=3.2, sides=22, wisteria=None):
    """Tronc colossal à contreforts : évasement, cannelures, racines qui plongent, bosses et plaques de mousse."""
    n = 15
    pts, rad = [], []
    for i in range(n):
        u = i / (n - 1)
        z = z0 + (z1 - z0) * u ** 1.35
        w = Vector((n3((u * 2.2, 0, 0), seed), n3((0, u * 2.2, 0), seed), 0)) * r * 0.7 * u
        pts.append(Vector((x + lean[0] * u * u + w.x, y + lean[1] * u * u + w.y, z)))
        rad.append(r * (1 - 0.38 * u + 0.85 * math.exp(-(z - z0) / (r * 1.6))))
    G.tube(chunk, BARK, pts, rad, color, sides, seed, flute=0.17, flutes=7, moss=moss, moss_at=0.42, wobble=0.12, ao_base=0.45, twist=1.4, tip=False)
    rng = rnd(seed * 31 + 7)
    for k in range(roots):
        a = math.tau * k / roots + rng.uniform(-0.3, 0.3)
        d = Vector((math.cos(a), math.sin(a), 0))
        reach = r * root_len * rng.uniform(0.7, 1.15)
        s = Vector((-d.y, d.x, 0)) * rng.uniform(-0.5, 0.5) * r
        rp = [Vector((x, y, z0)) + d * r * 1.15 + Vector((0, 0, r * 1.5)), Vector((x, y, z0)) + d * (r * 1.5 + reach * 0.35) + s * 0.5 + Vector((0, 0, r * 0.62)),
              Vector((x, y, z0)) + d * (r * 1.5 + reach * 0.75) + s + Vector((0, 0, r * 0.2)), Vector((x, y, z0)) + d * (r * 1.5 + reach) + s * 1.3 - Vector((0, 0, r * 0.35))]
        path = G.curve(rp, 4)
        G.tube(chunk, BARK, path, [r * 0.42 * (1 - 0.75 * i / len(path)) for i in range(len(path))], color * 0.95, 9, seed + k, moss=moss, moss_at=0.3, wobble=0.18)
    return pts, rad


def crown(chunk, top, r, seed, dark, light, count=7, spread=1.0, leaves=70, bark=BROWN, leaf=None, limbs=True):
    """Houppier de géant : charpentières tordues, masses de feuilles étagées."""
    rng = rnd(seed)
    top = Vector(top)
    for i in range(count):
        a = math.tau * i / count + rng.uniform(-0.35, 0.35)
        k = rng.uniform(0.55, 1.0) if i else 0.0
        c = top + Vector((math.cos(a) * r * k * spread, math.sin(a) * r * k * spread, r * rng.uniform(0.05, 0.6) * (1 if i else 1.5)))
        if limbs and i:
            mid = top.lerp(c, 0.5) + Vector((0, 0, -r * 0.14))
            path = G.curve([top - Vector((0, 0, r * 0.45)), mid, c], 4)
            G.tube(chunk, BARK, path, [r * 0.13 * (1 - 0.7 * j / len(path)) for j in range(len(path))], bark, 8, seed + i, moss=MOSS, moss_at=0.35)
        R = r * rng.uniform(0.42, 0.6)
        G.foliage(chunk, c, R, seed * 7 + i, dark, light, leaves, leaf or R * 0.42)


def tree(chunk, x, y, z, h, seed, pal, r=None, leaves=60, count=5):
    r = r or h * 0.07
    pts, _ = giant_trunk(chunk, x, y, r, z - 0.4, z + h * 0.72, seed, roots=5, root_len=2.4, sides=12, lean=(n3((seed, 0, 0)) * h * 0.2, 0))
    crown(chunk, pts[-1], h * 0.3, seed, *pal, count=count, leaves=leaves)


def root_arc(chunk, a, b, height, r, seed, color=BROWN, moss=MOSS, sides=10):
    """Racine aérienne qui enjambe."""
    a, b = Vector(a), Vector(b)
    m = a.lerp(b, 0.5) + Vector((n3((seed, 0, 0)) * 1.4, n3((0, seed, 0)) * 1.4, height))
    path = G.curve([a, a.lerp(m, 0.55) + Vector((0, 0, height * 0.3)), m, b.lerp(m, 0.55) + Vector((0, 0, height * 0.3)), b], 5)
    G.tube(chunk, BARK, path, [r * (1.15 - 0.35 * math.sin(math.pi * i / len(path))) for i in range(len(path))], color, sides, seed, flute=0.12, flutes=5, moss=moss, moss_at=0.25, tip=False)
    return path


def rock(chunk, x, y, z, s, seed, color=lin("#7c7f86"), moss=MOSS, squash=0.7):
    G.blob(chunk, ROCK, (x, y, z + s * 0.15), (s, s * 0.85, s * squash), seed, color, moss, 2, 0.34, 1.0, floor=-0.5)


def fall(chunk, x, y, z0, z1, w, seed, out=(0, -1), throw=0.7, mist=True, mat=FALL):
    """Chute d'eau qui s'arque depuis la lèvre puis tombe droit ; anneau d'écume à l'arrivée."""
    o = Vector((*out, 0)).normalized()
    top, h = Vector((x, y, z0)), z0 - z1
    pts = [top - o * 0.9 + Vector((0, 0, 0.06)), top + Vector((0, 0, 0.02)), top + o * throw * 0.6 - Vector((0, 0, h * 0.1)), top + o * throw * 0.95 - Vector((0, 0, h * 0.42)), top + o * throw * 1.1 - Vector((0, 0, h))]
    G.ribbon(chunk, mat, pts, [w * 0.85, w * 0.92, w, w * 1.08, w * 1.22], seed=seed, across=9, per=5, bulge=0.28)
    if mist:
        c = pts[-1]
        rng = rnd(int(seed * 10) + 3)
        for i in range(7):
            s = rng.uniform(0.35, 0.7) * min(1.6, 0.5 + w * 0.4)
            G.blob(chunk, "M_Canopee_Embrun", (c.x + rng.uniform(-w, w) * 1.1, c.y + o.y * rng.uniform(0, 0.8), z1 + 0.05), (s, s, s * 0.5), seed + i, (1, 1, 1), None, 1, 0.25, soft=True, ao=0.9)
    return pts


def shaft(chunk, top, bottom, w0, w1, strength, color=(1.0, 0.86, 0.6)):
    """Rai de lumière : deux nappes croisées, opaques au centre, fondues aux bords (alpha du sommet)."""
    strength *= 0.4                                    # discrets : aucun voile sur l'image
    a, b = Vector(top), Vector(bottom)
    t = (b - a).normalized()
    for ref in ((0, 1, 0), (1, 0, 0.2)):
        s = t.cross(Vector(ref)).normalized()
        V, C, F = [], [], []
        for i in range(6):
            u = i / 5
            for j in range(5):
                e = j / 4 * 2 - 1
                V.append((a.lerp(b, u) + s * e * (w0 + (w1 - w0) * u))[:])
                C.append((*color, strength * (1 - e * e) * math.sin(math.pi * min(1, 0.12 + u * 0.88)) ))
        F = [(i * 5 + j, i * 5 + j + 1, i * 5 + j + 6, i * 5 + j + 5) for i in range(5) for j in range(4)]
        G.put(chunk, SHAFT, V, F, C, [t.cross(s)[:]] * len(V))


def scatter(poly, count, seed, avoid, margin=0.7, gap=0.6):
    """Points semés dans un contour, hors des zones de jeu `avoid` = [(ligne, demi-largeur)]."""
    rng, out = rnd(seed), []
    x0, x1 = min(p[0] for p in poly), max(p[0] for p in poly)
    y0, y1 = min(p[1] for p in poly), max(p[1] for p in poly)
    for _ in range(count * 14):
        if len(out) >= count:
            break
        x, y = rng.uniform(x0, x1), rng.uniform(y0, y1)
        if not G.inside(x, y, poly) or G.line_dist(x, y, poly + [poly[0]])[0] < margin:
            continue
        if any(G.line_dist(x, y, line if len(line) > 1 else [line[0], line[0]])[0] < w for line, w in avoid):
            continue
        if any(math.hypot(x - a, y - b) < gap for a, b in out):
            continue
        out.append((x, y))
    return out


def undergrowth(chunk, poly, height, seed, pal, avoid, ferns=30, tufts=90, blooms=26, petals=PETALS, fern_size=0.95, bloom_mat=VEG):
    """Sous-bois : fougères en lisière, touffes d'herbe partout, fleurs par bouquets."""
    rng = rnd(seed)
    dark, light = pal
    for i, (x, y) in enumerate(scatter(poly, ferns, seed + 1, avoid, 0.4, 1.0)):
        G.fern(chunk + "_Fougeres", (x, y, height(x, y) - 0.03), fern_size * rng.uniform(0.7, 1.35), seed + i, dark, light, rng.randint(7, 9))
    soft = [(l, w * 0.62 if w < 8 else w) for l, w in avoid]
    for i, (x, y) in enumerate(scatter(poly, tufts, seed + 2, soft, 0.15, 0.45)):
        G.grass(chunk + "_Herbes", (x, y, height(x, y) - 0.03), rng.uniform(0.28, 0.6), seed + i, dark, mix(light, MOSS_LIT, 0.4), rng.randint(6, 10))
    for i, (x, y) in enumerate(scatter(poly, blooms // 4 + 1, seed + 3, avoid, 0.5, 1.2)):
        pet = petals[i % len(petals)]
        for k in range(4):
            px, py = x + rng.uniform(-0.55, 0.55), y + rng.uniform(-0.55, 0.55)
            if G.inside(px, py, poly):
                G.flower(chunk + "_Fleurs", (px, py, height(px, py) - 0.03), rng.uniform(0.15, 0.24), seed + i * 5 + k, pet * rng.uniform(0.85, 1.0), lin("#ffd34d"), rng.choice((5, 6)), mat=bloom_mat)


# ------------------------------------------------------------------ 1. le sous-bois des racines

def zone1():
    pal = PAL[1]
    trail = [[(0, -13), (0.4, -6), (-0.6, 2), (-0.4, 9), (-1.6, 14.5)], [(-1, 8), (-5, 11.5), (-8.2, 12.6)], [(0.5, 7), (3, 10.4)]]
    h, paint = ground(P.Z_A, [P.STREAM_A], trail, seed=1.0)
    A = G.outline(0, -0.4, 13.6, 14.8, 1.0, 44, 0.1, 3.4)
    G.terrace("Z1_Sol", A, h, -9, paint, lin("#6f6a5e"), 11, 0.9, moss=MOSS, belt=lambda x, y: y < 11 or abs(x) > 15)
    G.ribbon("INT_Eau_Ruisseau_A", STREAM, [(x, y, 0) for x, y in [(6.6, 15.4)] + P.STREAM_A[1:]], [1.15, 1.1, 1.2, 1.1, 1.25], lambda x, y: -0.2, 1.3)
    # bassin tari : cuvette de vase claire, pierres polies ; il se remplira
    cx, cy, rx, ry = P.POOL
    bowl = G.outline(cx, cy, rx + 2.6, ry + 2.6, 2.0, 40, 0.07, 2.6)

    def bz(x, y):
        d = math.hypot((x - cx) / rx, (y - cy) / ry)
        bed = -3.0 + 1.5 * smooth(0.55, 1.15, d) + 0.12 * n3((x, y, 0), 3, 0.7)
        beach = -0.12 - max(0, y - 14.0) * 0.6 - max(0, abs(x - P.BEACH) - 1.9) * 1.3
        return max(bed, beach)
    G.terrace("Z1_Bassin", bowl, bz, -10, X.Skin(X.EARTH, patches=False), lin("#6f6a5e"), 12, 0.6, rows=3)
    rng = rnd(5)
    for i in range(34):
        a, r = rng.uniform(0, math.tau), math.sqrt(rng.random())
        x, y = cx + math.cos(a) * rx * r * 0.95, cy + math.sin(a) * ry * r * 0.95
        s = rng.uniform(0.16, 0.5)
        rock("Z1_Galets", x, y, bz(x, y) - 0.05, s, i, lin("#9a9385"), lin("#7d9a63"), 0.55)
    # la retenue : l'eau attend, visible, derrière son bouchon
    rz = P.RESERVOIR
    hr, pr = ground(2.1, (), (), seed=3.0, flat=[(*rz, 2.5, -0.9)], low=MOSS, high=MOSS_LIT)
    G.terrace("Z1_Retenue", G.outline(rz[0] - 0.4, rz[1], 4.0, 4.3, 3.0, 26, 0.12, 2.6), hr, -9, pr, lin("#77705f"), 13, 0.8, moss=MOSS, belt=lambda x, y: x < -13 and y < 14)
    G.pool("Z1_Eau_Retenue", STREAM, G.outline(*rz, 2.55, 2.6, 4.0, 22, 0.08, 2), 1.95)
    hc, pc = ground(8.6, [[(-15, 27), (-13.8, 20.4)]], (), seed=4.0, amp=0.25)
    G.terrace("Z1_Falaise", G.outline(-16.6, 26.6, 9.0, 7.4, 5.0, 34, 0.14, 2.8), hc, -10, pc, lin("#787264"), 14, 1.2, bulge=0.9, taper=0.03, rows=9, moss=MOSS, belt=lambda x, y: x < -20)
    fall("Z1_Chute_Retenue", -13.7, 19.1, 8.35, 1.98, 1.15, 1.0, throw=0.55)
    # rive est : butte de racines, contrepoids visuel de la falaise
    he, pe = ground(3.4, (), (), seed=6.0, amp=0.35)
    G.terrace("Z1_Butte", G.outline(17.5, 20, 6.0, 9.5, 6.0, 30, 0.16, 2.4), he, -10, pe, lin("#6d675a"), 15, 1.1, bulge=0.8, rows=6, moss=MOSS, belt=lambda x, y: x > 16)
    # deux géants encadrent l'entrée ; leurs racines passent au-dessus du sentier sans le couvrir
    giant_trunk("Z1_Geant_Ouest", -17.5, 4, 3.4, -3, 62, 21, roots=8, root_len=2.7, lean=(-6, 4))
    giant_trunk("Z1_Geant_Est", 18.5, 7.5, 3.0, -3, 60, 22, roots=8, root_len=2.6, lean=(6, 3))
    root_arc("Z1_Racines", (-15, 7, 1), (-9.6, 10.2, -0.4), 3.2, 0.62, 31)
    root_arc("Z1_Racines", (-13.6, 0, 0.4), (-9.2, -4.6, -0.4), 2.3, 0.5, 32)
    root_arc("Z1_Racines", (15.6, 3, 1), (10.6, -2.4, -0.3), 2.8, 0.55, 33)
    root_arc("Z1_Racines", (15, 11, 1), (11.8, 12.8, -0.4), 2.1, 0.42, 34)
    for i, (x, y, s) in enumerate([(-10.8, 7, 1.0), (-11.4, -9.5, 1.5), (11.6, -9.6, 1.3), (9.9, 6.2, 0.6), (4.6, 0.6, 0.55), (4.2, 5.8, 0.42), (9.4, -4.4, 0.5), (12.2, 13.4, 1.0), (-6.4, 14.4, 0.8), (3.6, -11.5, 0.8)]):
        rock("Z1_Rochers", x, y, h(x, y) - 0.1, s, 40 + i)
    avoid = [(t, 1.7) for t in trail] + [(P.STREAM_A, 1.55), ([P.FLOWERS_1[0]], 1.6), ([P.FLOWERS_1[1]], 1.6), ([P.DAM], 2.6)] + [([p], 1.0) for p in P.SPAWN[1]]
    undergrowth("Z1", A, h, 100, pal, avoid, 46, 320, 60)
    hedge("Z1_Lisiere", A, h, 700, pal, avoid + [([(-9, 14.2), (6, 14.6)], 1.6), ([(6, 14.6), (11, 14)], 1.4)], 1.7)
    banks("Z1_Berges", P.STREAM_A, h, 701, 1.35, reeds=pal)
    for i in range(26):
        a = math.radians(rng.uniform(0, 360))
        x, y = cx + math.cos(a) * (rx + 0.9), cy + math.sin(a) * (ry + 0.7)
        if y > 25.4 or y < 15.2 and abs(x) < 8.5:
            continue
        rock("Z1_Galets", x, y, -0.5, rng.uniform(0.4, 0.85), 300 + i, lin("#8d8f8c"))
    undergrowth("Z1_Haut", G.outline(-16.6, 26.6, 8.0, 6.4, 5.0, 24), hc, 130, pal, [([(-15, 27), (-13.8, 20.4)], 1.3)], 14, 26, 8)
    undergrowth("Z1_Rive", G.outline(17.5, 20, 5.0, 8.5, 6.0, 24), he, 150, pal, [], 16, 26, 12)
    for i, (x, y, s) in enumerate([(-10.2, 2.6, 0.62), (-9.3, 3.4, 0.4), (-10.9, 3.8, 0.34), (10.9, 1.2, 0.5), (11.6, 2.1, 0.34), (-4.6, -11.6, 0.42)]):
        G.mushroom("Z1_Champignons", (x, y, h(x, y) - 0.05), s, 60 + i, lin("#d9573f"), lin("#f0d9b0"), lin("#efe0c4"), lin("#fff3d8"), glow=None)
    for i, (x, y) in enumerate([(-14.5, 28), (-20, 24), (16.5, 25), (20.5, 16)]):
        tree("Z1_Arbre_%d" % i, x, y, (8.4 if x < 0 else 3.3), 10 + i, 70 + i, pal, 0.55, 46, 5)
    for i, (x, y, z, ln) in enumerate([(-13.0, 19.6, 8.3, 4.6), (-11.0, 20.0, 8.0, 3.6), (-17.5, 19.4, 8.2, 5.5), (13.4, 15.5, 3.0, 3.0), (12.6, 21.0, 3.1, 2.8)]):
        G.vine("Z1_Lianes", [(x, y - 0.2, z), (x + 0.3, y - 0.6, z - ln * 0.4), (x - 0.1, y - 0.6, z - ln)], 80 + i, lin("#4f6b35"), pal[1], 0.05, 0.3)
    shaft("Z1_Rais", (-9, 10, 26), (-2, 1, 0), 1.6, 3.4, 0.30)
    shaft("Z1_Rais", (3, 24, 26), (6, 17, 0), 1.2, 2.6, 0.26)


# ------------------------------------------------------------------ 2. le jardin de lune

def zone2():
    pal = PAL[2]
    low, high = lin("#1d4f5e"), lin("#3f8f7a")
    trail = [[(0.8, 27), (0, 32), (-2.5, 36.5), (-5.4, 39.4)], [(0, 32), (2.4, 36.5), (4.8, 39.4)]]
    pond = (-9.0, 31.6, 2.9)
    h, paint = ground(P.Z_B, [P.STREAM_B], trail, low, high, lin("#6d7f8c"), seed=11.0, flat=[(0.7, 25.8, 2.2, -0.4), (*pond[:2], pond[2] + 0.2, -0.75)])
    B = G.outline(0, 35.2, 14.6, 9.6, 12.0, 46, 0.08, 3.6)
    G.terrace("Z2_Sol", B, h, -10, paint, lin("#4d5672"), 21, 0.9, moss=lin("#2a6a62"), belt=lambda x, y: abs(x) > 15.5 and y > 27)
    X.slabs("Z2_Dalles", trail[0], h, 12)
    X.slabs("Z2_Dalles", trail[1], h, 13)
    G.pool("Z2_Eau_Mare", STREAM, G.outline(*pond[:2], pond[2], pond[2] * 0.85, 13.0, 24, 0.09, 2), 0.3)
    G.ribbon("Z2_Eau_Ruisseau", STREAM, [(x, y, 0) for x, y in P.STREAM_B], [1.05, 1.0, 1.05, 1.2], lambda x, y: 0.33, 2.3)
    fall("Z2_Chute_Est", 14.2, 30.1, 0.33, -9, 1.2, 2.0, out=(1, -0.55), mist=False)
    # la grande marche : falaise de racines torses, étages de champignons-consoles
    trail_c = [[(-4, 47), (-1.5, 52), (0, 60)], [(4, 47), (1.5, 52)], [(1.5, 52), P.MOON_LEAF]]
    hc, pc = ground(P.Z_C, [P.STREAM_C], trail_c, low, high, lin("#75838f"), seed=14.0)
    C = G.outline(0, 53, 12.6, 8.6, 14.0, 44, 0.07, 3.8)
    G.terrace("Z2_Haut", C, hc, -12, pc, lin("#4a5270"), 22, 0.9, bulge=0.35, taper=0.05, rows=10, moss=lin("#2a6a62"), belt=lambda x, y: abs(x) > 13.5 and y > 46)
    X.slabs("Z2_Dalles_Haut", trail_c[0], hc, 14)
    G.ribbon("Z2_Eau_Haut", STREAM, [(x, y, 0) for x, y in P.STREAM_C], [1.0, 1.05, 1.0, 1.0], lambda x, y: P.Z_C - 0.22, 2.6)
    fall("Z2_Grande_Chute", 9.2, 44.3, P.Z_C - 0.22, 0.34, 1.35, 3.0, throw=0.8)
    for i, (x0, x1, r) in enumerate([(-12.4, -11.2, 0.9), (-9.6, -10.4, 0.75), (-7.8, -7.4, 0.55), (-1.2, -0.4, 0.8), (1.4, 0.9, 0.6), (6.9, 7.2, 0.6), (11.8, 12.4, 0.9)]):
        path = G.curve([(x0, 47.4, P.Z_C - 0.9), (x0, 45.6, P.Z_C + 0.35), (x0 * 0.98, 44.0, 7.4), ((x0 + x1) / 2 + 0.5 * math.sin(i * 2), 43.6, 4.5), (x1, 43.2, 1.5), (x1 + 0.2, 41.8, 0.2), (x1 + 0.6 * math.sin(i), 40.4, 0.1)], 5)
        G.tube("Z2_Racines", X.WOOD, path, [r * (0.75 + 0.35 * math.sin(math.pi * k / len(path))) * (1 if k < len(path) - 6 else (len(path) - k) / 6) for k in range(len(path))], lin("#4b4a6e"), 7, 90 + i, flute=0.14, moss=lin("#2f7a6c"), moss_at=0.35)
    cap = [lin("#43c7d8"), lin("#c65fd0"), lin("#5a7df0")]
    rng = rnd(8)
    for i, (x, z, s) in enumerate([(-11.6, 6.4, 0.95), (-10.3, 4.5, 0.7), (-12.0, 3.0, 1.1), (-0.7, 6.4, 0.75), (0.7, 4.8, 0.6), (-0.4, 2.8, 0.8), (7.2, 3.6, 0.6), (7.0, 6.3, 0.75), (11.9, 5.4, 0.9), (12.2, 2.8, 0.75), (-8.3, 7.4, 0.55)]):
        G.mushroom("Z2_Consoles", (x, 43.9, z - s * 0.8), s, 110 + i, cap[i % 3] * 0.55, cap[i % 3], lin("#9aa6c9"), None, lean=(0, -0.55), squash=0.4)
    for i, (x, y, s) in enumerate([(-12, 38.4, 1.5), (-10.6, 36.6, 0.85), (-12.2, 34.4, 0.55), (12.2, 39.6, 1.7), (12.7, 36.9, 0.9), (6.2, 30.0, 0.5), (7.0, 29.2, 0.36), (-5.6, 28.4, 0.42), (-6.3, 29.1, 0.6), (-13, 29.6, 1.0)]):
        G.mushroom("Z2_Geants_%d" % (i // 5), (x, y, h(x, y) - 0.1), s, 130 + i, cap[i % 3] * 0.6, cap[i % 3], lin("#a9b4d6"), cap[i % 3] * 1.2, lean=(rng.uniform(-0.15, 0.15), -0.08))
    for i, (x, y, s) in enumerate([(-10.6, 50.5, 0.9), (-9.4, 48.6, 0.5), (-10.8, 56.4, 1.2), (11, 57, 0.8), (-7.4, 59.6, 0.6)]):
        G.mushroom("Z2_Geants_Haut", (x, y, hc(x, y) - 0.1), s, 150 + i, cap[(i + 1) % 3] * 0.6, cap[(i + 1) % 3], lin("#a9b4d6"), cap[(i + 1) % 3] * 1.2)
    glow = [lin("#7ff2ff"), lin("#ff9df2"), lin("#a9b0ff")]
    avoid = [(t, 1.7) for t in trail] + [(P.STREAM_B, 1.5), ([pond[:2]], pond[2] + 0.2)] + [([p[:2]], 2.0) for m in P.MUSH.values() for p in m] + [([p], 1.0) for p in P.SPAWN[2]]
    undergrowth("Z2", B, h, 200, pal, avoid, 38, 280, 70, glow, bloom_mat=GLOW)
    hedge("Z2_Lisiere", B, h, 710, pal, avoid + [([(-11, 25), (11, 25)], 2.4), ([(-12, 44), (12, 44)], 3.0), ([(13.6, 30.5), (15, 30)], 1.5)], 1.9, petals=glow)
    banks("Z2_Berges", P.STREAM_B, h, 711, 1.2, color=lin("#7a83a8"), moss=lin("#2f7a6c"), reeds=pal)
    avoid = [(t, 1.6) for t in trail_c] + [(P.STREAM_C, 1.5), ([P.MOON], 2.2), ([P.MOON_LEAF], 1.6)] + [([p], 1.0) for p in P.SPAWN[3]]
    undergrowth("Z2_Haut", C, hc, 230, pal, avoid, 30, 240, 50, glow, bloom_mat=GLOW)
    hedge("Z2_Lisiere_Haut", C, hc, 720, pal, avoid + [([(-9, 45), (12, 45)], 2.2), ([(-3.5, 61), (3.5, 61)], 2.0)], 1.9, petals=glow)
    banks("Z2_Berges_Haut", P.STREAM_C, hc, 721, 1.15, color=lin("#7a83a8"), moss=lin("#2f7a6c"), reeds=pal)
    for i in range(5):
        a = i * 1.35
        lily("Z2_Nenuphars", (pond[0] + math.cos(a) * 1.7, pond[1] + math.sin(a) * 1.5, 0.33), 0.5 + 0.12 * (i % 3), i, lin("#2f8f86"), glow[i % 3] if i % 2 else None)
    # voûte sombre : troncs serrés sur les côtés, lianes-lucioles
    giant_trunk("Z2_Geant_Ouest", -21, 37, 4.0, -6, 58, 41, lin("#464a6b"), lin("#2f7a6c"), (-5, 6), 8, 2.4)
    giant_trunk("Z2_Geant_Est", 21.5, 40, 3.7, -6, 60, 42, lin("#464a6b"), lin("#2f7a6c"), (6, 6), 8, 2.4)
    for i, (x, y) in enumerate([(-15, 46.5), (-14, 54), (14.6, 48.5), (14.4, 57)]):
        tree("Z2_Arbre_%d" % i, x, y, 6.5, 13, 170 + i, pal, 0.7, 50, 5)
    for i in range(16):
        x = -12 + i * 1.6 + rng.uniform(-0.4, 0.4)
        if abs(abs(x) - 4.6) < 1.8 or abs(x - 9.2) < 1.6:
            continue
        ln = rng.uniform(1.2, 3.6)
        G.vine("Z2_Lianes", [(x, 44.5, 8.9), (x, 43.8, 8.7 - ln * 0.4), (x + 0.15, 43.75, 8.7 - ln)], 190 + i, lin("#31556a"), pal[1], 0.04, 0.26)
        G.blob("Z2_Lianes", GLOW, (x + 0.15, 43.72, 8.62 - ln), (0.13, 0.13, 0.18), i, glow[i % 3], None, 1, 0.1, soft=True, wind=0.6, ao=0.9)
    shaft("Z2_Rais", (-2, 40, 24), (1, 33, 0.5), 1.4, 3.6, 0.20, (0.55, 0.75, 1.0))


def bush(chunk, x, y, z, r, seed, pal, blooms=None):
    """Buisson : deux ou trois masses feuillues au sol, fleurs piquées dessus."""
    rng = rnd(seed)
    for k in range(rng.randint(2, 3)):
        o = (x + rng.uniform(-0.7, 0.7) * r, y + rng.uniform(-0.5, 0.5) * r, z + r * rng.uniform(0.15, 0.4))
        q = r * rng.uniform(0.6, 0.95)
        G.foliage(chunk, o, q, seed * 5 + k, *pal, 58, max(0.3, q * 0.42), 0.8, wind=0.35)
        if blooms is not None:
            for j in range(4):
                v = Vector((rng.uniform(-1, 1), rng.uniform(-1.2, 0.2), rng.uniform(0.3, 1))).normalized()
                G.flower(chunk, (o[0] + v.x * q, o[1] + v.y * q, o[2] + v.z * q * 0.8), 0.2 + 0.05 * (j % 3), seed + j, blooms, lin("#ffe27a"), 5, 0.0, tilt=v[:])


def hedge(chunk, poly, height, seed, pal, avoid, step=2.0, inset=0.93, r=(0.7, 1.2), petals=PETALS, low_front=True):
    """Lisière touffue le long du bord d'une terrasse ; plus basse côté caméra pour ne cacher personne."""
    rng = rnd(seed)
    cx, cy = sum(p[0] for p in poly) / len(poly), sum(p[1] for p in poly) / len(poly)
    y0 = min(p[1] for p in poly)
    for i, (px, py) in enumerate(G.resample(poly, step)):
        x, y = cx + (px - cx) * inset, cy + (py - cy) * inset
        if any(G.line_dist(x, y, l if len(l) > 1 else [l[0], l[0]])[0] < w + 0.5 for l, w in avoid):
            continue
        q = rng.uniform(*r) * (0.55 if low_front and y < y0 + 4 else 1)
        if rng.random() < 0.3:
            G.fern(chunk, (x, y, height(x, y) - 0.05), q * 1.7, seed + i, *pal, 10)
        else:
            bush(chunk, x, y, height(x, y) - 0.1, q, seed + i, pal, petals[i % len(petals)] if i % 3 == 0 else None)


def banks(chunk, stream, z_of, seed, half=1.2, step=0.8, color=lin("#8d8f8c"), moss=MOSS, reeds=None):
    """Berges : galets moussus irréguliers et roseaux de part et d'autre d'un ruisseau."""
    rng = rnd(seed)
    path = G.curve([(x, y, 0) for x, y in stream], 6)
    run = 0.0
    for a, b in zip(path, path[1:]):
        run += (b - a).length
        if run < step:
            continue
        run = 0.0
        t = (b - a).normalized()
        for s in (-1, 1):
            if rng.random() < 0.25:
                continue
            q = a + Vector((-t.y, t.x, 0)) * s * (half + rng.uniform(-0.12, 0.3))
            if reeds is not None and rng.random() < 0.35:
                G.grass(chunk, (q.x, q.y, z_of(q.x, q.y) - 0.05), rng.uniform(0.7, 1.05), int(q.y * 91) % 9999, *reeds, 8, 0.25)
            else:
                rock(chunk, q.x, q.y, z_of(q.x, q.y) - 0.04, rng.uniform(0.16, 0.42), rng.random() * 90, color, moss, 0.62)


def lily(chunk, loc, r, seed, color, bloom=None, thick=0.0):
    """Nénuphar échancré, bord relevé, nervures peintes ; fleur facultative."""
    V, C, F, N = [], [], [], []
    seg, rings = 22, [0.0, 0.35, 0.7, 0.93, 1.0]
    notch, a0 = 0.32, seed * 1.7
    for k, q in enumerate(rings):
        for i in range(seg + 1):
            a = a0 + notch / 2 + (math.tau - notch) * i / seg
            rr = r * q * (1 + 0.03 * math.sin(a * 7 + seed))
            V.append((loc[0] + math.cos(a) * rr, loc[1] + math.sin(a) * rr, loc[2] + (0.1 * r if q == 1.0 else 0.012 * k)))
            vein = 0.82 + 0.3 * (abs(math.sin(a * 6)) ** 0.5)
            C.append((*np.clip(np.asarray(color) * vein * (0.8 + 0.35 * q) * (1.25 if q == 1.0 else 1), 0, 1), 0))
            N.append((math.cos(a) * 0.15, math.sin(a) * 0.15, 1))
    w = seg + 1
    F = [(k * w + i, (k + 1) * w + i, (k + 1) * w + i + 1, k * w + i + 1) for k in range(len(rings) - 1) for i in range(seg)]
    G.put(chunk, VEG, V, F, C, N)
    if bloom is not None:
        G.flower(chunk, (loc[0] + r * 0.45, loc[1] + r * 0.35, loc[2] + 0.02), r * 0.42, seed, bloom, lin("#ffe27a"), 8, stem=0.0, tilt=(0, -0.15, 1), layers=2, mat=GLOW if bloom[2] > 0.8 else VEG)


# ------------------------------------------------------------------ 3. le défilé des épines

def zone3():
    pal = PAL[3]
    bark, moss = lin("#8a6242"), lin("#8fae3c")
    path = G.curve(P.BOUGH, 8)
    # la grande branche : section ovale aplatie dessus, mousse au milieu, écorce sur les flancs
    prof = [(-1.0, -0.12), (-0.82, 0.0), (-0.62, 0.03), (0.0, 0.05), (0.62, 0.03), (0.82, 0.0), (1.0, -0.12), (0.96, -0.55), (0.6, -1.05), (0.0, -1.3), (-0.6, -1.05), (-0.96, -0.55)]
    V, C, n = [], [], len(path)
    for i, p in enumerate(path):
        t = (path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized()
        s = Vector((t.y, -t.x, 0)).normalized()
        w = P.BOUGH_W * (1 + 0.1 * n3((p.y * 0.25, 0, 0), 5)) * (1.25 if i < 3 or i > n - 9 else 1)
        for k, (a, b) in enumerate(prof):
            bump = 0.18 * n3((p.y * 0.6, k, 0), 6) if k > 6 or k == 0 else 0.03 * n3((p.y, k, 0), 6)
            q = p + s * a * w * (1 + bump) + Vector((0, 0, b * 1.5 + (bump * 0.6 if k > 6 else 0) - max(0, p.y - 104.4) * 0.6))   # le bout plonge sous la terrasse
            V.append(q[:])
            top = 1 <= k <= 5
            g = n3(q, 7, 0.45)
            c = mix(lin("#55762f"), lin("#86a047"), 0.5 + 0.7 * g) if top else bark * (0.75 + 0.4 * n3(q, 8, 0.7))
            if k == 3:
                c = mix(c, lin("#94683f"), 0.8)                      # l'écorce usée par les pas dessine le chemin
            C.append((*np.clip(c, 0, 1), 0))
    m = len(prof)
    F = [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for i in range(n - 1) for k in range(m)]
    a, b, c = (Vector(V[k]) for k in F[2][:3])                 # le dessus regarde vers le ciel (rendu, marche et navigation)
    if (b - a).cross(c - a).z < 0:
        F = [f[::-1] for f in F]
    grass = [f for i, f in enumerate(F) if i % m in (2, 3)]        # une bande d'herbe nette sur le bois
    G.put("Z3_Branche", X.GRASS, V, grass, (1, 1, 1))
    G.put("Z3_Branche", X.BARK, V, [f for i, f in enumerate(F) if i % m not in (2, 3)], (1, 1, 1))
    G.put("COL_Z3_Branche", "M_Collision", V, F, (1, 1, 1))
    # rameaux qui portent des houppiers dorés sous le chemin et derrière lui
    rng = rnd(9)
    for i, y in enumerate((65, 70, 76, 81, 87, 92, 98)):
        b = P.bough_at(y)
        s = -1 if i % 2 else 1
        end = b + Vector((s * rng.uniform(6.5, 9), rng.uniform(1.5, 4), rng.uniform(-4.2, -2.2)))
        limb = G.curve([b + Vector((s * 1.8, 0, -1.2)), b.lerp(end, 0.5) + Vector((0, 0, -0.9)), end], 4)
        G.tube("Z3_Rameaux", BARK, limb, [0.62 * (1 - 0.65 * k / len(limb)) for k in range(len(limb))], bark, 8, 200 + i, moss=moss)
        for k in range(3):
            c = end + Vector((rng.uniform(-1.6, 1.6), rng.uniform(-1.6, 1.6), rng.uniform(-0.9, 0.7)))
            G.foliage("Z3_Houppiers_%d" % (i // 3), c, rng.uniform(1.4, 2.2), 210 + i * 3 + k, *pal, 110, 0.55)
    # bord : fougères courtes, herbes et campanules, jamais dans la voie
    for i in range(150):
        y = rng.uniform(61, 105)
        b = P.bough_at(y)
        s = rng.choice((-1, 1))
        x = b.x + s * rng.uniform(1.5, 1.95)
        if i % 5 == 0:
            G.fern("Z3_Bords", (x, y, b.z - 0.02), rng.uniform(0.4, 0.7), i, *pal, 7)
        elif i % 5 == 1:
            G.flower("Z3_Bords", (x, y, b.z), rng.uniform(0.13, 0.2), i, PETALS[(i // 5) % 3], lin("#ffd34d"), 6)
        else:
            G.grass("Z3_Bords", (x, y, b.z - 0.02), rng.uniform(0.25, 0.5), i, *pal, 7)
    # la gorge : deux parois lointaines, cascades étagées, piliers des chardons
    for side, x, sd in ((-1, -27, 31), (1, 29, 33)):
        hw, pw = ground(15 if side < 0 else 17, (), (), lin("#6b8f34"), lin("#c9c25a"), seed=sd, amp=0.9)
        poly = G.outline(x, 84, 9, 25, sd, 46, 0.2, 2.6)
        G.terrace("Z3_Paroi_%s" % ("Ouest" if side < 0 else "Est"), poly, hw, -24, pw, lin("#a08361"), sd, 2.2, 1.6, bulge=1.6, taper=0.05, rows=11, moss=lin("#7f9a3a"), collide=False)
        undergrowth("Z3_Paroi_Ombre_%s" % ("O" if side < 0 else "E"), poly, hw, 300 + sd, pal, [], 22, 0, 0, fern_size=2.2)
        for i in range(5):
            tree("Z3_Arbre_%s%d" % ("O" if side < 0 else "E", i), x + side * rng.uniform(-3, 4), 64 + i * 10, hw(x, 64 + i * 10), rng.uniform(9, 14), 230 + i + sd, pal, 0.7, 44, 5)
    fall("Z3_Chute_Ouest", -19.6, 90, 15.0, -23, 2.8, 5.0, out=(1, -0.55), throw=1.6)
    fall("Z3_Chute_Ouest_B", -19.8, 76, 14.6, -23, 1.5, 6.0, out=(1, -0.5), throw=1.3)
    fall("Z3_Chute_Est", 21.6, 97, 16.8, -23, 2.2, 7.0, out=(-1, -0.6), throw=1.5)
    for i, (x, y, z) in enumerate(P.THORNS):
        hp, pp = ground(z, (), (), lin("#7f9a3a"), lin("#c9c25a"), seed=50 + i, amp=0.15)
        G.terrace("Z3_Pilier_%d" % i, G.outline(x, y, 3.4, 3.0, 50 + i, 22, 0.16, 2.2), hp, -24, pp, lin("#a08361"), 50 + i, 1.0, bulge=0.7, taper=0.25, rows=9, moss=lin("#7f9a3a"), collide=False)
        undergrowth("Z3_Pilier_Vert_%d" % i, G.outline(x, y, 3.0, 2.6, 50 + i, 18), hp, 320 + i, pal, [([(x, y)], 1.5)], 7, 14, 6)
    G.pool("Z3_Riviere_Gorge", STREAM, G.outline(0, 84, 24, 32, 61.0, 34, 0.06, 2.6), -22.8)
    # terrasse d'arrivée devant l'Arbre-Mère, et sol de sa chambre
    trail = [[(0, 104), (0, 114)]]
    hd, pd = ground(P.Z_D, (), trail, lin("#4d8f3e"), lin("#a5c955"), seed=21.0, flat=[(*P.LOTUS[:2], 5.3, -1.0)])
    D = G.outline(0, 118.5, 10.6, 15.2, 22.0, 44, 0.05, 3.0)
    G.terrace("Z4_Sol", D, hd, 2, pd, lin("#7a5a3e"), 41, 0.9, side_mat=BARK, moss=MOSS)
    G.pool("Z4_Eau_Puits", STREAM, G.outline(*P.LOTUS[:2], 5.25, 5.25, 23.0, 30, 0.03, 2), P.Z_D - 0.3)
    undergrowth("Z4", D, hd, 340, PAL[4], [(trail[0], 1.9), ([P.LOTUS[:2]], 5.7)] + [([p], 1.0) for p in P.SPAWN[4]], 26, 170, 44)
    hedge("Z4_Lisiere", D, hd, 730, PAL[4], [(trail[0], 3.2), ([P.LOTUS[:2]], 6.2), ([(-5, 133), (5, 133)], 2.5)], 1.9)
    shaft("Z3_Rais", (-12, 96, 40), (0, 88, 12), 2.0, 4.5, 0.26)
    shaft("Z3_Rais", (-10, 80, 38), (2, 72, 10), 1.6, 3.6, 0.22)


# ------------------------------------------------------------------ 4. l'Arbre-Mère (tronc creux ouvert vers le joueur)

def zone4():
    cx, cy, ri = P.TREE
    wood, wood_lit, sap = lin("#a56a3c"), lin("#e0a868"), lin("#9dffb0")
    a0, a1, na, nz = math.radians(-34), math.radians(214), 26, 14
    z0, z1 = 3.0, 43.0

    def wall(a, z, outer):
        f = math.exp(-(z - z0) / 7.0)
        g = max(0, (z - 32) / 11)
        ridge = 0.5 * math.cos(a * 11 + 0.6 * math.sin(z * 0.23)) + 0.45 * n3((math.cos(a) * 3, math.sin(a) * 3, z * 0.13), 3)
        r = (ri + 3.0 + 4.5 * f + 2.5 * g * g + ridge * 0.9) if outer else (ri + 0.55 * ridge + 0.35 * math.sin(z * 0.9 + a * 2) * 0.4 - 1.2 * g)
        return Vector((cx + math.cos(a) * r, cy + math.sin(a) * r * 0.98, z))
    for outer in (False, True):
        V, C = [], []
        for i in range(nz + 1):
            z = z0 + (z1 - z0) * i / nz
            for j in range(na + 1):
                a = a0 + (a1 - a0) * j / na
                p = wall(a, z, outer)
                V.append(p[:])
                if outer:
                    c = mix(BROWN * (0.8 + 0.4 * n3(p, 4, 0.4)), MOSS, max(0, min(1, 0.4 + 1.6 * n3(p, 5, 0.18) - i / nz * 0.4)))
                else:
                    ring = 0.5 + 0.5 * math.sin(z * 2.4 + 3 * n3(p, 6, 0.3))
                    c = mix(wood, wood_lit, 0.25 + 0.4 * ring + 0.35 * n3(p, 7, 0.25)) * (0.62 + 0.38 * math.sin((a - a0) / (a1 - a0) * math.pi) ** 0.5)
                C.append((*np.clip(c, 0, 1), 0))
        w = na + 1
        F = [(i * w + j, i * w + j + 1, (i + 1) * w + j + 1, (i + 1) * w + j) for i in range(nz) for j in range(na)]
        G.put("Z4_Tronc_Exterieur" if outer else "Z4_Tronc_Interieur", BARK if outer else X.WOOD, V, F if outer else [f[::-1] for f in F], C)
    for a, sgn in ((a0, 1), (a1, -1)):                      # lèvres épaisses de l'ouverture
        path = [wall(a, z0 + (z1 - z0) * i / 20, False).lerp(wall(a, z0 + (z1 - z0) * i / 20, True), 0.5) for i in range(21)]
        G.tube("Z4_Levres", BARK, path, [2.1 + 1.6 * math.exp(-i / 4) for i in range(21)], BROWN_LIT, 12, 5 + sgn, flute=0.16, flutes=6, moss=MOSS, moss_at=0.3, twist=3, tip=False)
        for k in range(2):
            b = path[0]
            d = Vector((math.cos(a) * 1.0 + 0.35 * (2 * k - 1) * sgn, -0.75 - 0.2 * k, 0)).normalized()
            rp = G.curve([b + Vector((0, 0, 8)), b + d * 3 + Vector((0, 0, 11.8)), b + d * (5.5 + k) + Vector((0, 0, 10.6)), b + d * (9 + k * 1.4) + Vector((0, 0, -26))], 5)
            G.tube("Z4_Levres", BARK, rp, [1.7 * (1 - 0.45 * i / len(rp)) for i in range(len(rp))], BROWN, 9, 60 + k, flute=0.12, moss=MOSS, moss_at=0.25)
    # veines de sève lumineuse qui montent en spirale
    for k in range(5):
        path = []
        for i in range(34):
            z = 14.5 + 28 * i / 33
            a = math.radians(8 + k * 40) + 0.34 * math.sin(z * 0.21 + k * 1.7) + z * 0.012
            path.append(wall(a, z, False) - Vector((math.cos(a), math.sin(a), 0)) * 0.12)
        G.tube("Z4_Seve", GLOW, path, [0.17 + 0.07 * math.sin(i * 0.9 + k) for i in range(34)], sap, 6, k, soft=True, wobble=0.3)
        for i in range(4, 34, 7):
            b = path[i]
            side = Vector((-(b.y - cy), b.x - cx, 0)).normalized() * (1 if (i + k) % 2 else -1)
            G.tube("Z4_Seve", GLOW, G.curve([b, b + side * 0.9 + Vector((0, 0, 0.8)), b + side * 1.5 + Vector((0, 0, 2.0))], 3), [0.1, 0.09, 0.08, 0.07, 0.05, 0.04, 0.02], sap * 0.8, 5, i, soft=True)
    # deux cascades intérieures, consoles moussues, champignons, lianes : chaque étage a son paysage
    for a, w, sd in ((math.radians(118), 1.35, 1.0), (math.radians(58), 0.95, 2.0)):
        t = wall(a, 41, False)
        b = wall(a, 14, False)
        o = (-math.cos(a), -math.sin(a))
        fall("Z4_Chutes", t.x + o[0] * 0.6, t.y + o[1] * 0.6, 41, 13.8, w, sd, out=o, throw=1.1)
    rng = rnd(12)
    for i in range(22):
        z = 16.5 + i * 1.18
        a = math.radians(rng.choice((-14, 4, 24, 88, 146, 170, 192)) + rng.uniform(-7, 7))
        p, d = wall(a, z, False), Vector((-math.cos(a), -math.sin(a), 0))
        stage = min(3, int((z - 14) / 7))
        G.blob("Z4_Consoles_%d" % stage, SOIL, p + d * 0.5, (1.5, 1.3, 0.5), 70 + i, lin("#6b4a30"), mix(MOSS, MOSS_LIT, rng.random()), 2, 0.25)
        q = p + d * 0.95 + Vector((0, 0, 0.35))
        kind = (i + stage) % 4
        if kind == 0:
            G.fern("Z4_Consoles_%d" % stage, q, 1.1, i, *PAL[4], 8)
        elif kind == 1:
            col = [lin("#ff9a5a"), lin("#ffd76a"), lin("#7fe0ff"), lin("#ff8ad0")][stage]
            for k in range(3):
                G.mushroom("Z4_Consoles_%d" % stage, q + Vector((k * 0.5 - 0.5, 0, -0.15)), 0.32 + 0.14 * k, i * 3 + k, col * 0.75, col, lin("#f0e2c8"), None)
        elif kind == 2:
            for k in range(3):
                G.flower("Z4_Consoles_%d" % stage, q + Vector((k * 0.45 - 0.45, 0.1 * k, 0)), 0.3, i * 3 + k, PETALS[(i + k) % 5], lin("#ffe27a"), 6)
        else:
            G.vine("Z4_Consoles_%d" % stage, [q, q + d * 0.4 - Vector((0, 0, 1.4)), q + d * 0.3 - Vector((0, 0, 3.2))], i, lin("#5b7a3a"), PAL[4][1], 0.05, 0.32)
    for i, (z, a) in enumerate([(22, 40), (28, 130), (35, 75)]):
        p = wall(math.radians(a), z, False)
        shaft("Z4_Rais", (p.x * 1.0, p.y, z + 3), (0, P.LOTUS[1] - 1, z - 7), 0.7, 2.8, 0.30)
    shaft("Z4_Rais", (0, 118, 60), (0, 120, 15), 3.0, 4.6, 0.16)


# ------------------------------------------------------------------ 5. la Couronne

def zone5():
    cx, cy, R = P.ARENA
    z0 = P.Z_CROWN
    pal = PAL[5]

    def h(x, y):
        d = math.hypot(x - cx, y - cy)
        z = z0
        z -= 0.42 * math.exp(-((d - 13.4) / 0.85) ** 2) * (1 - smooth(128.5, 136.5, 264 - y + 0) if False else smooth(133.5, 137.5, y))
        return z

    canal = X.strip([(cx + math.cos(a) * 13.4, cy + math.sin(a) * 13.4) for a in (math.radians(-38 + 256 * i / 26) for i in range(27))], 1.1, 72, 0.05)
    skin = X.Skin(areas=[(canal, ROCK), (X.ring(cx, cy, 10.9, 30), X.DARK), (X.strip([(0, 126), (0, 138)], 1.25, 73), X.EARTH)], marks=[X.ring(cx, cy, r, 40) for r in (12.3, 13.4, 14.5)])
    poly = []
    for i in range(72):
        a = math.tau * i / 72
        r = R * (1 + 0.03 * n3((math.cos(a) * 2, math.sin(a) * 2, 0), 76))
        if abs((a - 1.5 * math.pi + math.pi) % math.tau - math.pi) < 0.24:
            r = 21.7 / max(0.9, math.cos(a - 1.5 * math.pi))
        poly.append((cx + math.cos(a) * r, cy + math.sin(a) * r))
    X.pavement("Z5_Dallage", cx, cy, z0, [(0, 1.7, 6), (1.8, 3.9, 9), (4.0, 6.1, 14), (6.2, 8.3, 19), (8.4, 10.5, 24)], 78)
    G.terrace("Z5_Arene", poly, h, 36.5, skin, BROWN_LIT, 77, 0.85, 1.0, bulge=0.9, taper=0.3, rows=6, side_mat=BARK, moss=MOSS)
    arc = [(cx + math.cos(a) * 13.4, cy + math.sin(a) * 13.4, z0 - 0.17) for a in (math.radians(-38 + 256 * i / 26) for i in range(27))]
    G.ribbon("Z5_Eau_Anneau", STREAM, arc, [0.5, 1.0, 1.0, 1.0, 0.5], None, 8.0, per=3)
    # source : vasque de racines au nord, l'eau en sort et descend dans l'anneau
    sx, sy = P.SOURCE
    for i in range(9):
        a = math.radians(-20 + i * 27)
        b = Vector((sx + math.cos(a) * 3.0, sy + 1.6 + math.sin(a) * 2.2, z0 - 0.2))
        G.tube("Z5_Source", BARK, G.curve([b + Vector((math.cos(a) * 1.6, math.sin(a) * 1.4, -0.4)), b + Vector((0, 0, 1.0)), Vector((sx + math.cos(a) * 1.9, sy + 1.6 + math.sin(a) * 1.4, z0 + 2.4)), Vector((sx + math.cos(a + 0.5) * 2.2, sy + 1.6 + math.sin(a + 0.5) * 1.6, z0 + 3.4))], 4),
               [0.6, 0.6, 0.58, 0.56, 0.52, 0.48, 0.44, 0.4, 0.34, 0.28, 0.2, 0.14, 0.08], BROWN_LIT, 8, 400 + i, flute=0.1, moss=MOSS, moss_at=0.2)
    G.blob("Z5_Source", SOIL, (sx, sy + 1.7, z0 + 0.7), (2.2, 1.7, 1.3), 5, lin("#6b4a30"), MOSS_LIT, 3, 0.12, floor=-0.7)
    G.pool("Z5_Eau_Source", STREAM, G.outline(sx, sy + 1.7, 1.5, 1.15, 6.0, 18, 0.05, 2), z0 + 2.02)
    fall("Z5_Chute_Source", sx, sy + 0.65, z0 + 2.02, z0 - 0.15, 0.75, 9.0, throw=0.6)
    # grandes branches de la couronne : elles s'ouvrent comme une main, basses devant, hautes derrière
    rng = rnd(15)
    for i, deg in enumerate((-8, 22, 48, 74, 106, 132, 158, 188)):
        a = math.radians(deg)
        back = smooth(-0.3, 0.9, math.sin(a))
        d = Vector((math.cos(a), math.sin(a), 0))
        s = Vector((-d.y, d.x, 0)) * rng.uniform(-2.5, 2.5)
        b = Vector((cx, cy, z0)) + d * (R - 0.6)
        H = 6 + 13 * back
        tip = b + d * (7 + 3 * back) + s + Vector((0, 0, H))
        path = G.curve([b - d * 3 - Vector((0, 0, 5)), b + d * 0.6 - Vector((0, 0, 0.5)), b + d * 3.6 + s * 0.2 + Vector((0, 0, H * 0.35)), b + d * 5.0 + s * 0.6 + Vector((0, 0, H * 0.7)), tip], 5)
        G.tube("Z5_Couronne_%d" % i, BARK, path, [2.1 * (1 - 0.72 * k / len(path)) for k in range(len(path))], BROWN, 14, 420 + i, flute=0.15, flutes=6, moss=MOSS, moss_at=0.3, twist=2.0)
        for k in range(6 if back > 0.5 else 4):
            t = 0.55 + 0.45 * k / 5
            p = path[int(t * (len(path) - 1))]
            o = Vector((rng.uniform(-1, 1), rng.uniform(-0.3, 1), rng.uniform(-0.1, 0.6))) * 3.2
            G.tube("Z5_Couronne_%d" % i, BARK, G.curve([p, p + o * 0.5 + Vector((0, 0, -0.3)), p + o], 3), [0.42, 0.38, 0.32, 0.27, 0.22, 0.16, 0.1], BROWN, 6, 430 + k)
            mass = rng.uniform(1.9, 3.0)
            G.foliage("Z5_Feuillage_%d" % i, p + o, mass, 440 + i * 7 + k, *pal, 90, 0.95)
            if k % 2 == 0:
                for q in range(6):
                    v = Vector((rng.uniform(-1, 1), rng.uniform(-1, 0.2), rng.uniform(0, 1))).normalized() * mass * 0.82
                    G.flower("Z5_Feuillage_%d" % i, p + o + v, 0.42, 450 + q, PETALS[0] if i % 2 else PETALS[1], lin("#ffd34d"), 6, stem=0.0, tilt=v[:])
    avoid = [([(cx, cy)], 11.3), ([(0, 126), (0, 138)], 4.2), ([P.SOURCE], 4.0)] + [([P.crown_flower(i)], 1.7) for i in range(6)] + [([(cx + math.cos(a) * 13.4, cy + math.sin(a) * 13.4) for a in (math.radians(-40 + 13 * k) for k in range(21))], 1.25)]
    undergrowth("Z5", poly, h, 460, pal, avoid, 34, 260, 80)
    hedge("Z5_Lisiere", poly, h, 740, pal, avoid, 2.2, 0.95, (0.8, 1.4))
    banks("Z5_Berges", [(p[0], p[1]) for p in arc[2:-2]], h, 741, 1.15, 1.0)
    for sgn in (-1, 1):                                   # le seuil : deux racines-gardiennes
        root_arc("Z5_Seuil", (sgn * 4.0, 126.4, z0 - 0.8), (sgn * 5.4, 131.5, z0 - 0.4), 2.0, 0.5, 480 + sgn)


# ------------------------------------------------------------------ lointains

def far():
    pal_far = [(lin("#2d6b4a"), lin("#7fb85a")), (lin("#2f6f63"), lin("#77b98a")), (lin("#5c7a35"), lin("#c9bf5c"))]
    rng = rnd(20)
    spots = [(-34, -8, 3.6, 66), (36, -4, 3.4, 64), (-40, 24, 4.4, 72), (41, 28, 4.6, 74), (-38, 54, 4.0, 76), (40, 60, 4.4, 80), (-46, 92, 5.0, 84), (48, 100, 5.2, 88),
             (-34, 128, 4.4, 86), (36, 132, 4.6, 88), (-40, 166, 5.0, 94), (42, 170, 5.0, 96), (-17, 190, 4.6, 92), (19, 194, 5.0, 96), (0, 212, 6.0, 104), (-62, 140, 6, 96), (64, 150, 6, 98)]
    for i, (x, y, r, top) in enumerate(spots):
        pts, _ = giant_trunk("Loin_Arbre_%02d" % i, x, y, r, -34, top - 16, 500 + i, lean=(rng.uniform(-6, 6), rng.uniform(-3, 5)), roots=0, sides=16)
        crown("Loin_Cime_%02d" % i, pts[-1], 13 + r, 520 + i, *pal_far[i % 3], count=8, leaves=110, leaf=2.2)
        for k in range(3):
            z = rng.uniform(0, top - 26)
            a = rng.uniform(0, math.tau)
            q = pts[min(14, max(0, int((max(0, (z + 34) / (top + 18))) ** (1 / 1.35) * 14)))]
            e = Vector((q.x + math.cos(a) * r * 2.6, q.y + math.sin(a) * r * 2.6, q.z + 2.5))
            G.tube("Loin_Arbre_%02d" % i, BARK, G.curve([q, q.lerp(e, 0.6) + Vector((0, 0, 0.2)), e], 3), [r * 0.3, r * 0.27, r * 0.23, r * 0.18, r * 0.14, r * 0.1, r * 0.05], BROWN, 7, k)
            G.foliage("Loin_Cime_%02d" % i, e, r * 1.15, 560 + i * 3 + k, *pal_far[i % 3], 70, 1.6)
    for i in range(120):                                    # mer de cimes, sous le parcours
        x, y = rng.uniform(-85, 85), rng.uniform(-45, 225)
        if abs(x) < 26 and 52 < y < 116:
            continue
        near = abs(x) < 24 and -18 < y < 60
        r = rng.uniform(6.5, 11)
        G.foliage("Loin_Mer_%d%d" % (int((x + 85) / 57), int((y + 45) / 55)), (x, y, -27 + rng.uniform(-3, 5) + (-7 if near else 0) + max(0, (abs(x) - 40) * 0.2)), r, 600 + i, *pal_far[(i // 3) % 3], 100, 2.4, 0.5, wind=0.25)
    for i, (x, y, z, top) in enumerate([(-52, 70, 24, -20), (56, 124, 30, -18), (-30, 176, 52, -10), (31, 180, 50, -10)]):   # grandes chutes lointaines
        G.blob("Loin_Rochers", ROCK, (x, y + 7, z - 18), (13, 8, 20), i, lin("#8b8f94"), MOSS, 3, 0.35)
        fall("Loin_Chutes", x, y - 0.5, z, top, 3.6, 20.0 + i, throw=2.5, mist=False)


def build_all():
    for f in (zone1, zone2, zone3, zone4, zone5, far):
        f()

"""La vie de l'archipel : une petite histoire par île, des rubans et des herbes-plumeaux couchés par le vent, des lanternes de veille.

Tout est posé hors des chemins et des places de jeu, sans collision, et rien de haut ne se dresse entre la caméra et les joueurs.
Le vent souffle toujours vers +X, comme dans les shaders.
"""
import math

import numpy as np
from mathutils import Vector

import plan as P
from kit import CORAL, CORAL_DIM, CREAM, GOLD, IVORY, IVORY_DIM, ROPE, TEAL, VIOLET, WOOD, WOOD_DIM, lantern
from outils import DECOR, LUEUR, SINK, VENT, beam, box, lathe, lin, mix, path, put, rnd, rock

PLUM, ROSE, SKY = lin("#b98ac9"), lin("#f49ab0"), lin("#8fc3d8")


def clear(chunk, x, y, r):
    """Retire les herbes qui pousseraient au travers ; les autres ne bougent pas."""
    for key in [k for k in SINK if k[0] == chunk]:
        SINK[key] = [b for b in SINK[key] if math.hypot(b[0][:, 0].mean() - x, b[0][:, 1].mean() - y) > r]


def spot(x, y, z, turn):
    """Repère local : (u à droite, v vers l'avant, h en haut) -> monde."""
    c, s = math.cos(turn), math.sin(turn)
    return lambda u, v, h=0.0: (x + u * c - v * s, y + u * s + v * c, z + h)


def bird(chunk, at, turn, size, color, seed, wing=True):
    """Petit oiseau rond : corps, tête, bec, queue."""
    p = spot(*at, turn)
    rock(chunk, p(0, 0, 0.5 * size), (0.42 * size, 0.55 * size, 0.42 * size), seed, color, cuts=3, detail=1)
    rock(chunk, p(0, -0.34 * size, 0.98 * size), (0.3 * size,) * 3, seed + 1, color, cuts=2, detail=1)
    a, b, c, d = p(-0.1 * size, -0.58 * size, size), p(0.1 * size, -0.58 * size, size), p(0, -0.58 * size, 0.88 * size), p(0, -0.9 * size, 0.94 * size)
    put(chunk, DECOR, [a, b, c, d], [(0, 1, 3), (1, 2, 3), (2, 0, 3)], GOLD)
    if wing:
        q = [p(-0.12 * size, 0.4 * size, 0.55 * size), p(0.12 * size, 0.4 * size, 0.55 * size), p(0.16 * size, 1.05 * size, 0.75 * size), p(-0.16 * size, 1.05 * size, 0.75 * size)]
        put(chunk, DECOR, q, [(0, 1, 2, 3), (3, 2, 1, 0)], color * 0.75)


def cloth(chunk, a, b, drop, color, seed, blow=0.34, stripe=None):
    """Linge pincé sur la corde entre a et b : le bas flotte dans le sens du vent."""
    a, b = np.array(a, dtype=float), np.array(b, dtype=float)
    n, m, V, W = 3, 3, [], []
    for j in range(m + 1):
        t = j / m
        for i in range(n + 1):
            k = i / n
            V.append(a + (b - a) * k + np.array([blow * t * t, 0.1 * math.sin(k * 5 + seed) * t, -drop * t + 0.1 * t * t * k]))
            W.append(0.55 * t)
    F = [(j * (n + 1) + i, (j + 1) * (n + 1) + i, (j + 1) * (n + 1) + i + 1, j * (n + 1) + i + 1) for j in range(m) for i in range(n)]
    low = b[2] - drop * 0.66
    put(chunk, VENT, V, F, lambda p, nn: stripe if stripe is not None and p[2] < low else color, W, 0.03, seed)
    for q in (a, b):
        box(chunk, (q[0], q[1] - 0.02, q[2] + 0.02), (0.05, 0.05, 0.14), WOOD, mat=DECOR)


def streamer(chunk, x, y, z, seed, colors, length=2.0):
    """Rubans noués : ils filent vers +X et retombent un peu."""
    rng = rnd(seed + 0.4)
    for r, col in enumerate(colors):
        n, L, V, W = 6, length * rng.uniform(0.75, 1.1), [], []
        rise, ph = rng.uniform(-0.12, 0.2), rng.uniform(0, 6)
        for i in range(n + 1):
            t = i / n
            w = 0.085 * (1 - 0.6 * t)
            c = (x + 0.05 + t * L, y + 0.1 * math.sin(t * 5 + ph) - 0.05 * r, z - 0.13 * r + rise * t * L - 0.16 * L * t * t + 0.08 * math.sin(t * 7 + ph))
            V += [(c[0], c[1], c[2] + w), (c[0], c[1], c[2] - w)]
            W += [0.9 * t, 0.9 * t]
        put(chunk, VENT, V, [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(n)], col, W, 0.04, seed + r)


def plume(chunk, x, y, z, h, seed):
    """Herbe-plumeau : tige courbée et épi clair, tous couchés du même côté."""
    rng = rnd(seed + 0.9)
    for k in range(3):
        px, py, hh = x + rng.uniform(-0.25, 0.25), y + rng.uniform(-0.2, 0.2), h * rng.uniform(0.75, 1.1)
        lean = hh * rng.uniform(0.42, 0.55)
        tip, mid = np.array([px + lean, py, z + hh * 0.86]), np.array([px + lean * 0.35, py, z + hh * 0.62])
        put(chunk, VENT, [(px - 0.025, py, z), (px + 0.025, py, z), mid + [0.02, 0, 0], mid - [0.02, 0, 0], tip], [(0, 1, 2, 3), (3, 2, 4)], lin("#c9a962"), [0, 0, 0.35, 0.35, 0.75], 0.05, seed + k)
        d = (tip - mid) / np.linalg.norm(tip - mid)
        side, e = np.array([-d[2], 0, d[0]]), tip + d * hh * 0.3
        put(chunk, VENT, [tip - d * hh * 0.24, tip + side * hh * 0.1, e, tip - side * hh * 0.1], [(0, 1, 2, 3)], mix(lin("#ffe9c4"), ROSE, 0.35 * rng.random()), [0.6, 0.78, 1.0, 0.78], 0.05, seed + 7 + k)


# ------------------------------------------------------------------ une histoire par île

def picnic():
    """Île du Moulin : un banc face au couchant, la nappe du goûter, deux tasses encore là."""
    c, x, y = "Z1_Decor", -6.7, -4.7
    clear("Z1_Plantes", x, y, 1.9)
    clear("Z1_Plantes", x - 0.9, y + 1.9, 1.2)
    p, n = spot(x, y, 0.02, 0.28), 4
    V = [p(-1.25 + 2.5 * i / n, -0.9 + 1.8 * j / n, 0.03 + 0.03 * ((i * 3 + j * 5) % 3)) for j in range(n + 1) for i in range(n + 1)]
    for s, col in ((0, CREAM), (1, CORAL)):
        put(c, DECOR, V, [(j * 5 + i, j * 5 + i + 1, j * 5 + i + 6, j * 5 + i + 5) for j in range(n) for i in range(n) if (i + j) % 2 == s], col, jitter=0.02)
    bx, by, bz = p(-0.62, 0.3, 0.05)                                     # panier d'osier, anse, miche
    lathe(c, bx, by, bz, [(0.24, 0), (0.33, 0.3), (0.36, 0.34)], 8, lin("#b98550"))
    path(c, [(bx + math.cos(a) * 0.32, by, bz + 0.32 + math.sin(a) * 0.34) for a in (0, 0.8, 1.57, 2.35, math.pi)], 0.03, WOOD, 4)
    rock(c, (bx, by, bz + 0.4), (0.24, 0.16, 0.13), 5, lin("#e2a456"), cuts=3, detail=1)
    for u, v, col in ((0.25, 0.35, TEAL), (0.72, -0.2, GOLD)):
        q = p(u, v, 0.06)
        lathe(c, *q, [(0.08, 0), (0.1, 0.15)], 7, col)
    q = p(0.2, -0.3, 0.06)
    lathe(c, *q, [(0.28, 0), (0.3, 0.04)], 9, IVORY)
    for k in range(3):
        rock(c, (q[0] + 0.1 * math.cos(k * 2.1), q[1] + 0.1 * math.sin(k * 2.1), q[2] + 0.11), (0.085,) * 3, 8 + k, CORAL if k else GOLD, cuts=1, detail=1)
    b = spot(x - 0.95, y + 1.95, 0, 0.35)                                # banc bas, dossier de deux planches
    for h, v, hh in ((0.45, 0.0, 0.42), (0.78, 0.25, 0.14), (1.0, 0.3, 0.14)):
        box(c, b(0, v, h), (1.9, hh, 0.08) if h < 0.5 else (1.9, 0.07, hh), WOOD, 0.35)
    for sg in (-1, 1):
        box(c, b(0.75 * sg, 0, 0.2), (0.12, 0.4, 0.42), WOOD_DIM, 0.35)
        beam(c, b(0.75 * sg, 0.2, 0.3), b(0.75 * sg, 0.33, 1.12), 0.05, WOOD_DIM, 4)
    box(c, b(-0.45, 0.12, 0.6), (0.42, 0.3, 0.26), PLUM, 0.5, taper=0.8)   # coussin


def cloud_fisher():
    """Le palier : quelqu'un pêche des nuages ; une belle prise attend dans le seau."""
    c, x, y = "Z1_Decor", -4.7, 25.4
    clear("Z1_Plantes", x, y, 1.1)
    lathe(c, x, y, 0, [(0.24, 0), (0.3, 0.36), (0.33, 0.44)], 7, WOOD)     # tabouret
    path(c, [(x + 0.2, y + 0.3, 0.1), (x - 0.5, y + 0.3, 1.15), (x - 1.5, y + 0.3, 2.0), (x - 2.5, y + 0.3, 2.25)], [0.05, 0.04, 0.03, 0.018], WOOD_DIM, 5)
    beam(c, (x - 2.5, y + 0.3, 2.25), (x - 2.32, y + 0.3, -2.4), 0.012, ROPE, 3, VENT, 0.12)
    rock(c, (x - 2.32, y + 0.3, -2.4), (0.14, 0.14, 0.19), 3, CORAL, cuts=1, detail=1)
    lathe(c, x + 0.75, y - 0.35, 0, [(0.2, 0), (0.27, 0.36)], 8, TEAL, cap=False)
    for k, (dx, dz, r) in enumerate(((0, 0.4, 0.24), (0.17, 0.46, 0.16), (-0.15, 0.5, 0.17))):
        rock(c, (x + 0.75 + dx, y - 0.35, dz), (r,) * 3, 20 + k, lin("#fff1e2"), cuts=0, detail=1)


def nest():
    """Île de la Poulie : un nid sur la colonne brisée, trois petits le bec ouvert, le parent sur la colonne voisine."""
    c, x, y, z = "Z3_Decor", -8.9, 66.0, 2.12
    rng = rnd(6.1)
    lathe(c, x, y, z - 0.35, [(0.34, 0), (0.62, 0.3), (0.66, 0.42), (0.46, 0.34), (0.1, 0.24)], 9, lambda p, n: lin("#a9794a") * (0.85 + 0.25 * n[2]), cap=False)
    for k in range(12):
        a = math.tau * k / 12 + rng.uniform(-0.2, 0.2)
        u, v = np.array([math.cos(a), math.sin(a), 0]), np.array([-math.sin(a), math.cos(a), 0])
        m = np.array([x, y, z + rng.uniform(-0.16, 0.06)]) + u * rng.uniform(0.56, 0.68)
        beam(c, m - v * 0.34 + [0, 0, rng.uniform(-0.05, 0.1)], m + v * 0.34 + [0, 0, rng.uniform(-0.05, 0.1)], 0.026, WOOD if k % 2 else lin("#c79a5e"), 3)
    for k, (dx, dy) in enumerate(((-0.22, -0.05), (0.06, -0.2), (0.24, 0.1))):
        bird(c, (x + dx, y + dy, z - 0.16), 0.5 * (k - 1), 0.34, (GOLD, CREAM, ROSE)[k], 30 + 3 * k, wing=False)
    bird(c, (-8.8, 62.0, 4.02), -0.5, 0.62, CORAL, 44)


def laundry():
    """Pré des Moutons : la lessive sèche au fond, derrière le troupeau, face au soleil."""
    c = "Z4_Decor"
    a, b = np.array([4.9, 100.3, 9.15]), np.array([9.1, 99.8, 9.05])
    for q in (a, b):
        beam(c, (q[0], q[1], 6.8), (q[0], q[1], q[2] + 0.12), 0.075, WOOD, 6, r2=0.06)
        beam(c, (q[0] - 0.3, q[1], q[2]), (q[0] + 0.3, q[1], q[2]), 0.045, WOOD, 4)
    at = lambda t: a + (b - a) * t - np.array([0, 0, 0.2 * 4 * t * (1 - t)])
    path(c, [at(i / 8) for i in range(9)], 0.018, ROPE, 3)
    for k, (t0, t1, drop, col, stripe) in enumerate(((0.06, 0.27, 1.05, CREAM, CORAL), (0.33, 0.44, 0.6, TEAL, None), (0.5, 0.74, 1.15, lin("#f6c3b0"), CREAM), (0.79, 0.87, 0.45, GOLD, None), (0.89, 0.97, 0.45, GOLD, None))):
        cloth(c, at(t0), at(t1), drop, col, 50 + k, stripe=stripe)
    clear("Z4_Plantes", 7.9, 98.9, 0.7)
    lathe(c, 7.9, 98.9, 7, [(0.34, 0), (0.44, 0.34), (0.47, 0.38)], 8, lin("#b98550"))
    rock(c, (7.9, 98.9, 7.4), (0.36, 0.34, 0.16), 58, CREAM, cuts=4, detail=1)


def kite_bench():
    """Plateau des Phares : un petit cerf-volant en réparation, tout près du ponton où l'on va s'envoler."""
    c, x, y = "Z5_Decor", 5.3, 133.9
    clear("Z5_Plantes", x, y, 1.5)
    p = spot(x, y, 7, -0.25)
    box(c, p(0, 0, 0.66), (1.9, 0.9, 0.09), lin("#9a6a50"), -0.25)
    for sx in (-1, 1):
        for sy in (-1, 1):
            beam(c, p(0.8 * sx, 0.34 * sy, -0.1), p(0.74 * sx, 0.3 * sy, 0.64), 0.05, WOOD_DIM, 5)
    q = [p(0.0, 0.62, 1.12), p(-0.52, 0.18, 0.84), p(0.0, -0.44, 0.76), p(0.52, 0.18, 0.84)]   # losange calé contre un livre
    mid = p(0, 0.18, 0.96)
    for k, col in enumerate((CORAL, CREAM, CORAL, CREAM)):
        put(c, DECOR, [q[k], q[(k + 1) % 4], mid], [(0, 1, 2), (2, 1, 0)], col)
    path(c, [p(0.0, -0.44, 0.76), p(0.3, -0.5, 0.72), p(0.62, -0.5, 0.4), p(0.9, -0.62, 0.05)], 0.02, GOLD, 3)
    for k, (u, v) in enumerate(((0.47, -0.52), (0.72, -0.55))):
        o = p(u, v, 0.56 - 0.28 * k)
        put(c, DECOR, [(o[0] - 0.14, o[1], o[2] + 0.08), (o[0] - 0.14, o[1], o[2] - 0.08), (o[0] + 0.14, o[1], o[2] + 0.08), (o[0] + 0.14, o[1], o[2] - 0.08)], [(0, 1, 3, 2)], TEAL if k else GOLD)
    lathe(c, *p(-0.72, 0.2, 0.7), [(0.1, 0), (0.12, 0.2)], 7, SKY)
    lathe(c, *p(0.72, -0.15, 0.7), [(0.13, 0), (0.07, 0.04), (0.07, 0.2), (0.13, 0.24)], 7, GOLD)
    lathe(c, *p(-1.35, -0.25, 0), [(0.24, 0), (0.3, 0.42)], 7, WOOD)


def band_corner():
    """L'œil de l'orage : tambour, cor et luth attendent la fête."""
    c, x, y, z = "Z6_Decor", 5.4, 203.3, P.EYE[2]
    clear("Z6_Plantes", x, y, 1.7)
    lathe(c, x, y, z, [(0.42, 0), (0.52, 0.34), (0.5, 0.7)], 10, CORAL_DIM)
    lathe(c, x, y, z + 0.68, [(0.55, 0), (0.55, 0.08)], 10, CREAM)
    for k in range(5):
        a = math.tau * k / 5
        beam(c, (x + math.cos(a) * 0.5, y + math.sin(a) * 0.5, z + 0.04), (x + math.cos(a + 0.6) * 0.52, y + math.sin(a + 0.6) * 0.52, z + 0.68), 0.022, GOLD, 3)
    for sg in (-1, 1):
        beam(c, (x - 0.3, y + 0.1 * sg, z + 0.8), (x + 0.34, y + 0.16 * sg, z + 0.84), 0.025, WOOD, 4)
    lx, ly = x - 1.15, y + 0.25                                          # luth appuyé contre une pierre
    rock(c, (lx, ly + 0.3, z + 0.2), (0.42, 0.34, 0.36), 71, lin("#8f7596"), cuts=7, detail=1)
    rock(c, (lx, ly - 0.05, z + 0.42), (0.32, 0.15, 0.38), 72, lin("#c98a4a"), cuts=0, detail=1)
    beam(c, (lx, ly, z + 0.7), (lx + 0.06, ly + 0.2, z + 1.5), 0.045, WOOD_DIM, 4)
    hx, hy = x + 1.05, y - 0.2                                           # cor doré posé sur le pavillon
    path(c, [(hx, hy, z + 0.02), (hx, hy, z + 0.3), (hx + 0.05, hy, z + 0.6), (hx + 0.28, hy, z + 0.85), (hx + 0.5, hy, z + 0.82)], [0.33, 0.17, 0.09, 0.06, 0.05], GOLD, 8)


def wind():
    """Rubans et plumeaux : ils montrent le vent sur toutes les îles."""
    warm, cool = (CORAL, GOLD), (ROSE, CREAM)
    for k, (c, x, y, z, cols) in enumerate((
            ("Z1_Decor", 7.15, 0.0, 2.7, warm), ("Z1_Decor", 2.9, 29.4, 2.15, cool), ("Z3_Decor", -8.35, 62.0, 3.1, warm), ("Z3_Decor", 2.6, 58.8, 2.25, cool),
            ("Z4_Decor", -2.35, 102.2, 9.4, warm), ("Z4_Decor", 2.85, 102.2, 9.4, cool), ("Z4_Decor", 2.8, 84.0, 9.25, warm), ("Z5_Decor", -2.9, 142.7, 8.0, cool), ("Z5_Decor", 2.9, 142.7, 8.0, warm),
            ("Z5_Decor", 2.9, 136.95, 8.0, cool), ("Z6_Decor", -12.1, 209.6, 18.9, warm), ("Z6_Decor", 12.8, 209.4, 19.4, cool))):
        streamer(c, x, y, z, 120 + k, cols)
    rng, beds = rnd(8.8), (("Z1", 10, 34), ("Z1b", 4, 35), ("Z3", 9, 36), ("Z4", 12, 37), ("Z5", 8, 38), ("Z6", 12, 39))
    for key, count, seed in beds:
        cx, cy, rx, ry, top, _ = P.ISLES[key]
        done = tries = 0
        while done < count and tries < 400:
            tries += 1
            a = rng.uniform(0, math.tau)
            if abs(math.cos(a)) < 0.45:                                     # jamais devant la caméra ni sur les entrées et sorties
                continue
            x, y = cx + math.cos(a) * rx * 0.84, cy + math.sin(a) * ry * 0.84
            if any(math.hypot(x - bx, y - by) < 1.9 for bx, by in ((-6.7, -4.7), (-7.6, -2.8), P.MILL, (-4.7, 25.4), P.LAUNCH[2], *P.PLANKS, *P.LIGHTS, *P.SAILS, (7.0, 100.0))):
                continue
            done += 1
            plume(f"{key[:2]}_Plantes", x, y, top, rng.uniform(0.9, 1.35), 10 * seed + 11 * done)


def clear_arrival():
    """Au plus près de l'équipe, à l'arrivée, aucune fleur ne passe devant ses pieds."""
    for x in (-2.7, -1.3, 1.3, 2.7):
        clear("Z1_Plantes", x, -9.0, 0.85)


def watch_lights():
    """Lanternes de veille là où l'orage est le plus près : l'arrivée du plateau et le bout du ponton."""
    lantern("Z5_Decor", -2.7, 113.7, 7, 2.3)
    lantern("Z5_Decor", 2.4, 113.7, 7, 2.3)
    for sg in (-1, 1):
        lantern("Z5_Decor", sg * 2.9 - 0.42, 139.8, 7.0, 2.0)


def build_all():
    for f in (picnic, cloud_fisher, nest, laundry, kite_bench, band_corner, wind, clear_arrival, watch_lights):
        f()

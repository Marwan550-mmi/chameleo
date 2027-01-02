"""Décor fixe de l'archipel : six îles, leurs repères, les lointains et la mer de nuages."""
import math

import numpy as np

import plan as P
from kit import *                                                       # noqa: F401,F403
from kit import CLIFF                                                   # noqa: F401
from outils import COL, DECOR, LUEUR, NUAGE, ORAGE, VENT, band, beam, box, edge_dist, inside, lathe, lin, mix, n3, path, put, ring, rnd, rock


def scatter(poly, z, seed, chunk, count, avoid=(), margin=0.5, flowers=0.35, bushes=0.06):
    """Touffes, fleurs-moulinets et petits buissons, surtout près du bord ; jamais sur les chemins ni les places de jeu."""
    rng = rnd(seed + 0.77)
    xs, ys = [p[0] for p in poly], [p[1] for p in poly]
    done = tries = 0
    while done < count and tries < count * 30:
        tries += 1
        x, y = rng.uniform(min(xs), max(xs)), rng.uniform(min(ys), max(ys))
        if not inside(x, y, poly):
            continue
        d = edge_dist(x, y, poly)
        if d < margin or d > 3.2 and rng.random() < 0.72 or any(math.hypot(x - ax, y - ay) < ar for ax, ay, ar in avoid):
            continue
        done += 1
        k = rng.random()
        if k < bushes and d < 1.6:
            bush(chunk, x, y, z, rng.uniform(0.4, 0.7), seed + done)
        elif k < bushes + flowers:
            for j in range(rng.randint(1, 3)):
                pinwheel(chunk, x + rng.uniform(-0.5, 0.5), y + rng.uniform(-0.4, 0.4), z, rng.uniform(0.2, 0.3), seed + done + j)
        else:
            tuft(chunk, x, y, z, rng.uniform(0.3, 0.6), seed + done)


def lawn(poly, z, seed, chunk, count, areas):
    """Herbe rase partout sauf sur les chemins : petits brins de la couleur du sol, qui ondulent au vent."""
    rng = rnd(seed + 0.41)
    xs, ys = [p[0] for p in poly], [p[1] for p in poly]
    loops = [loop for loop, _ in areas]
    tones = (lin("#e9c982"), lin("#c99f55"), lin("#a5b989"), lin("#f0d79a"))
    done = tries = 0
    while done < count and tries < count * 20:
        tries += 1
        x, y = rng.uniform(min(xs), max(xs)), rng.uniform(min(ys), max(ys))
        if not inside(x, y, poly) or edge_dist(x, y, poly) < 0.3 or any(inside(x, y, l) or edge_dist(x, y, l) < 0.18 for l in loops):
            continue
        done += 1
        tuft(chunk, x, y, z, rng.uniform(0.2, 0.36), seed + done, tones[done % 4], 4)


def isle(key, seed, areas=(), **kw):
    cx, cy, rx, ry, top, depth = P.ISLES[key]
    return island(key, cx, cy, rx, ry, top, depth, seed, areas, **kw)


def zone1():
    """L'île du Moulin : grand moulin corail à gauche, trois départs de vent au bord, arche en ruine à droite."""
    way = [(0.0, -9.5), (0.3, -4.5), (0.0, 0.0), (0.4, 4.0), (1.4, 7.8)]
    areas = [(band(way, 1.25, 3), PATH), (band([(0.2, 1.2), (-2.6, 1.6), (-5.2, 2.0)], 1.0, 4), PATH), (band([(0.4, 4.6), (3.6, 6.6), (7.4, 5.2)], 0.9, 5), PATH)]
    areas += [(ring(0.1, 0.6, 2.6, 12), PATH), (ring(0.1, 0.6, 1.5, 9, 0.3), PATH_LIT)]
    poly = isle("Z1", 1.0, areas)
    c = "Z1_Decor"
    mx, my = P.MILL
    mill_tower(c, mx, my, 0, 7.6, 2)
    solid(mx, my, 0, 2.0, 7)
    arch(c, 8.6, 0.4, 0, 3.0, 4.6, 5, 0.25)
    column(c, 10.0, -4.0, 0, 2.2, 6, broken=True)
    column(c, 6.6, -6.6, 0, 1.1, 7, broken=True)
    stone(c, 5.2, -7.6, 0, 0.7, 8)
    parasol(c, 9.6, 3.9, 0, 4.6, 9)
    parasol(c, -10.0, -1.6, 0, 3.6, 10, lin("#f58a5c"))
    for k, (x, y) in enumerate(((-9.2, 1.2), (-3.6, 7.6))):
        crate(c, x, y, 0, 0.8, 0.3 + k)
    jar(c, -9.5, 2.4, 0, 1.1)
    jar(c, -2.8, 8.2, 0, 0.9, CORAL_DIM)
    lantern(c, -2.3, -5.6, 0, 2.3)
    lantern(c, 2.9, -2.4, 0, 2.3)
    flag(c, -11.0, 3.6, 0, 5.2, 11, CORAL)
    flag(c, 5.4, 8.9, 0, 4.0, 12, GOLD, 1.8)
    garland(c, (mx + 1.0, my + 0.9, 6.2), (5.4, 8.9, 3.9), 1.0, 13, 12)
    for k, (x, y) in enumerate(P.LAUNCH):
        for r, col in ((1.25, IVORY_DIM), (1.0, PATH_LIT)):
            lathe(c, x, y, -0.03 if r > 1.1 else 0.0, [(r, 0), (r * 0.97, 0.06)], 10, col, 0.3 * k)
    avoid = [(mx, my, 2.6), (8.6, 0.4, 1.6), (0.1, 0.6, 2.8), (P.STONE[0], P.STONE[1], 1.8)] + [(x, y, 1.6) for x, y in P.LAUNCH] + [(x, y, 1.5) for x, y in way]
    avoid += [(-2.6, 1.6, 1.3), (-5.2, 2.0, 1.5), (3.6, 6.6, 1.2), (0.3, -2.4, 1.4), (0.2, -7, 1.4)]
    scatter(poly, 0, 14, "Z1_Plantes", 110, avoid)
    lawn(poly, 0, 15, "Z1_Plantes", 230, areas + [(ring(x, y, 1.5, 8), 0) for x, y in P.LAUNCH] + [(ring(mx, my, 2.4, 8), 0)])
    # palier d'arrivée
    poly = isle("Z1b", 15.0, [(band([(0, 23.5), (0, 27), (0, 31.6)], 1.2, 16), PATH), (ring(0, 26.2, 1.8, 10), PATH_LIT)], n=16, spikes=3)
    flag("Z1_Decor", -4.3, 28.6, 0, 4.2, 17, CORAL)
    lantern("Z1_Decor", 2.9, 29.4, 0, 2.2)
    parasol("Z1_Decor", 4.6, 27.4, 0, 3.0, 18, lin("#f7a05e"))
    scatter(poly, 0, 19, "Z1_Plantes", 26, [(0, 25, 2.4), (0, 28, 1.7), (0, 31, 1.5)])


def zone2():
    """Autour de l'île penchée : son pivot de pierre, deux rochers-gardiens, et le mât du pont de toile."""
    c, (x, y, r) = "Z2_Decor", P.DISC
    lathe(c, x, y, -12.5, [(0.1, 0), (1.0, 3.2), (1.9, 7.5), (1.2, 10.4), (0.5, 11.6)], 7, lambda p, nn: ramp(CLIFF, -p[2] / 12.5) * (1 + 0.15 * nn[2] - 0.1 * nn[0]))
    for k, (ix, iy, ir, iz) in enumerate(((-12.5, 38.0, 2.7, -1.2), (12.2, 42.6, 3.0, -0.6), (-11.0, 48.5, 1.9, 0.8))):
        poly = island(f"Z2_Ilot{k}", ix, iy, ir, ir * 0.85, iz, ir * 2.1, 20 + k, n=12, spikes=2, collide=False)
        scatter(poly, iz, 24 + k, "Z2_Plantes", 9, margin=0.2)
    parasol(c, -12.6, 38.0, -1.2, 4.2, 28)
    column(c, 12.4, 42.4, -0.6, 3.6, 29, 0.6, collide=False)
    flag(c, 12.4, 42.4, 3.2, 1.6, 30, GOLD, 2.4, 1.0)
    stone(c, -11.0, 48.5, 0.8, 1.0, 31)


def gangway(y0, y1, x, z, width=2.2):
    """Petite passerelle de planches, avec sa collision : elle relie une île à une pièce mobile sans la toucher."""
    n = max(2, round((y1 - y0) / 0.42))
    step = (y1 - y0) / n
    for k in range(n):
        box("Passerelles", (x, y0 + step * (k + 0.5), z - 0.06), (width + 0.16 * (k % 2), step * 0.86, 0.12), WOOD if k % 3 else CORAL_DIM)
    for sg in (-1, 1):
        beam("Passerelles", (x + sg * width * 0.42, y0 - 0.2, z - 0.17), (x + sg * width * 0.42, y1, z - 0.17), 0.08, WOOD_DIM, 4)
    box("COL_Passerelles", (x, (y0 + y1) / 2, z - 0.14), (width, y1 - y0, 0.3), (1, 1, 1), mat=COL)


def gangways():
    lx, ly = P.LIFT
    gangway(31.5, P.DISC[1] - P.DISC[2] - 0.06, 0.0, 0.02, 2.6)        # palier du vent -> île penchée
    gangway(73.4, ly - 2.2, lx, 0.02)                                 # île de la Poulie -> plateau
    gangway(ly + 2.2, 81.2, lx, 7.02)                                 # plateau -> pré des Moutons


def zone3():
    """L'île de la Poulie : grande roue de pierre au bord, planches à bascule à droite."""
    way = [(0.0, 56.0), (0.0, 60.0), (-0.6, 65.0), (-2.2, 70.0), (-3.6, 74.6)]
    areas = [(band(way, 1.25, 33), PATH), (band([(0.0, 62.0), (4.0, 64.2), (6.6, 67.0), (5.0, 70.4)], 1.0, 34), PATH), (ring(0, 62.0, 2.3, 11), PATH_LIT)]
    poly = isle("Z3", 32.0, areas)
    c = "Z3_Decor"
    column(c, -8.8, 62.0, 0, 3.6, 35)
    column(c, -8.9, 66.0, 0, 1.6, 36, broken=True)
    column(c, -8.0, 58.4, 0, 2.5, 37, broken=True)
    parasol(c, -9.4, 69.2, 0, 4.4, 38)
    parasol(c, 9.6, 60.4, 0, 3.4, 39, lin("#f7a05e"))
    lantern(c, 2.6, 58.8, 0, 2.3)
    lantern(c, -5.6, 72.0, 0, 2.3)
    crate(c, -6.8, 70.2, 0, 0.9, 0.2)
    crate(c, -7.4, 71.3, 0, 0.7, 0.9)
    jar(c, 9.0, 65.4, 0, 1.0)
    garland(c, (-8.8, 62.0, 4.1), (-9.6, 69.2, 4.0), 0.6, 40, 6)
    avoid = [(x, y, 1.6) for x, y in way] + [(x, y, 1.9) for x, y in P.PLANKS] + [(0, 62, 2.6), (4, 64.2, 1.4), (-1.4, 67.6, 1.5), (-3, 72.6, 1.6), (0, 74, 1.5)]
    scatter(poly, 0, 41, "Z3_Plantes", 95, avoid)
    lawn(poly, 0, 42, "Z3_Plantes", 210, areas + [(ring(x, y, 1.7, 8), 0) for x, y in P.PLANKS])
    # l'atelier de la roue : rosace dentée où l'on arrive, engrenages de pierre, flèches d'or vers le panier
    cog(c, 0.0, 62.0, -0.33, 2.15, 14, 0.35, 0.0, 0.1, lin("#e9b64f"), lin("#f4e6c8"))
    cog(c, -7.3, 64.3, 0.95, 1.35, 10, 0.34, math.radians(74), 0.35, IVORY_DIM, CORAL_DIM)
    cog(c, -6.5, 66.0, 0.0, 0.85, 8, 0.3, 0.06, 0.6, IVORY, lin("#7f6aa8"))
    cog(c, 10.0, 68.9, 0.7, 1.0, 9, 0.3, math.radians(68), -0.7, IVORY_DIM, lin("#3f9c98"))
    solid(-7.3, 64.4, 0, 1.1, 2.2)
    solid(-6.5, 66.0, 0, 0.8, 0.6)
    for k, (ax, ay) in enumerate(((4.95, 72.4), (4.55, 73.15), (4.2, 73.9))):
        d = math.atan2(P.BASKET[1] - ay, P.BASKET[0] - ax)
        q = lambda u, v: (ax + math.cos(d) * u - math.sin(d) * v, ay + math.sin(d) * u + math.cos(d) * v, 0.022)
        put(c, DECOR, [q(0.26, 0), q(-0.12, 0.42), q(-0.34, 0.42), q(0.02, 0), q(-0.34, -0.42), q(-0.12, -0.42)], [(0, 1, 2, 3), (0, 3, 4, 5)], GOLD, jitter=0.0)
    meadow("Z3_Plantes", [(-5.6, 60.0, 1.3, 20), (9.5, 62.8, 1.0, 14), (-9.4, 71.2, 0.9, 12), (5.4, 58.6, 1.1, 14)], 0, 44, poly)
    # portique de la roue, ancré sur la falaise du pré
    for sg in (-1, 1):
        lathe(c, sg * 6.6, 81.6, 6.95, [(1.25, 0), (1.1, 0.55), (0.8, 0.6)], 8, IVORY)
        solid(sg * 6.6, 81.6, 7, 1.0, 2.5)


def meadow(chunk, spots, z, seed, poly):
    """Hautes herbes blondes : on s'y cache, elles s'écartent sous les pas."""
    rng = rnd(seed)
    for i, (x, y, r, n) in enumerate(spots):
        for j in range(n):
            a, d = rng.uniform(0, math.tau), r * math.sqrt(rng.random())
            px, py = x + math.cos(a) * d, y + math.sin(a) * d
            if inside(px, py, poly) and edge_dist(px, py, poly) > 0.5:
                tuft(chunk, px, py, z, rng.uniform(0.75, 1.1), seed + 31 * i + j, None, 7)


def zone4():
    """Le pré des Moutons : herbe claire, barrière basse, arche au bord du vide."""
    way = [(0.0, 82.0), (0.0, 86.0), (1.0, 92.0), (0.6, 98.0), (0.0, 103.0)]
    areas = [(band(way, 1.2, 43), PATH), (ring(0.2, 85.0, 2.0, 10), PATH_LIT), (ring(0.0, 101.0, 1.9, 10), PATH_LIT)]
    poly = isle("Z4", 42.0, areas, spikes=7)
    c = "Z4_Decor"
    gx, gy = P.GATE
    arch(c, gx, gy, 7, 4.6, 5.0, 44, crown=False)                        # la voûte est une pièce animée : elle s'envole
    for sg in (-1, 1):
        for k in range(4):
            x = sg * (3.6 + 1.9 * k)
            y = gy - 0.35 * k * k * 0.55
            if inside(x, y, poly):
                beam(c, (x, y, 6.9), (x + 0.05, y, 8.0), 0.09, WOOD, 5)
                x2, y2 = sg * (3.6 + 1.9 * (k + 1)), gy - 0.35 * (k + 1) ** 2 * 0.55
                if k < 3 and inside(x2, y2, poly):
                    for h in (7.45, 7.85):
                        beam(c, (x, y, h), (x2, y2, h), 0.05, ROPE, 4)
    parasol(c, -11.4, 91.0, 7, 5.0, 45)
    parasol(c, 11.0, 97.0, 7, 4.2, 46, lin("#f7a05e"))
    parasol(c, 11.8, 87.6, 7, 3.4, 47)
    chimes(c, -8.4, 99.6, 7, 2.7, 48)
    stone(c, 6.6, 99.6, 7, 0.9, 49, collide=True)
    stone(c, -5.4, 86.0, 7, 0.6, 50)
    lantern(c, 2.8, 84.0, 7, 2.3)
    avoid = [(x, y, 1.5) for x, y in way] + [(0.2, 85, 2.2), (0, 101, 2.2), (0.6, 89, 1.5), (0.8, 95, 1.5), (-3.7, 82, 2.0), (3.7, 82, 2.0), (-8.4, 99.6, 1.3)]
    meadow("Z4_Plantes", [(8.2, 94.6, 2.3, 46), (-9.0, 96.4, 2.1, 40), (-6.8, 89.6, 1.7, 22), (5.2, 87.6, 1.5, 18), (-4.4, 98.4, 1.5, 16), (8.8, 90.4, 1.6, 18)], 7, 52, poly)
    scatter(poly, 7, 51, "Z4_Plantes", 150, avoid, flowers=0.45)
    lawn(poly, 7, 52, "Z4_Plantes", 300, areas)


def zone5():
    """Le plateau des Phares : cercle de pierre fendu par la foudre, trois phares autour."""
    x, y, r = P.RING
    areas = [(band([(0, 110.5), (0, 118.0)], 1.3, 53), PATH), (ring(x, y, r + 0.9, 16), IVORY_DIM * 0.86), (ring(x, y, r, 16), lin("#8a78a0")), (ring(x, y, 3.9, 12), lin("#6a5a8c")), (ring(x, y, 1.5, 8), lin("#9c8ab4")),
             (band([(0, 128.6), (0, 138.5)], 1.2, 54), PATH)]
    poly = isle("Z5", 52.0, areas, spikes=7, patches=True)
    c = "Z5_Decor"
    for k, (lx, ly) in enumerate(P.LIGHTS):
        lighthouse(c, lx, ly, 7, 4.4 if k != 1 else 5.0, 55 + k)
    for k in range(10):
        a = math.tau * (k + 0.5) / 10
        px, py = x + math.cos(a) * (r + 1.6), y + math.sin(a) * (r + 1.6)
        if abs(px) < 1.9 or any(math.hypot(px - lx, py - ly) < 2.6 for lx, ly in P.LIGHTS):
            continue
        rock(c, (px, py, 7.5), (0.34, 0.3, 0.85 + 0.25 * (k % 3)), 60 + k, VIOLET * 1.1, detail=1)
        solid(px, py, 7, 0.4, 1.2)
    parasol(c, -12.0, 120.4, 7, 3.8, 71, lin("#c46a9a"))
    parasol(c, 12.2, 119.6, 7, 3.4, 72, lin("#a85fa8"))
    stone(c, 6.0, 115.6, 7, 0.8, 73, lin("#8f7596"), collide=True)
    stone(c, -6.6, 116.0, 7, 0.6, 74, lin("#8f7596"))
    avoid = [(x, y, r + 1.4), (0, 116, 1.8), (0, 132, 2.4)] + [(a, b, 2.0) for a, b in P.LIGHTS]
    scatter(poly, 7, 75, "Z5_Plantes", 85, avoid)
    lawn(poly, 7, 76, "Z5_Plantes", 210, areas + [(ring(a, b, 2.0, 8), 0) for a, b in P.LIGHTS])
    rng = rnd(5.5)                                                     # la foudre a marqué la pierre : éclairs pâles du centre vers le bord
    for k in range(7):
        a0, pts = math.tau * k / 7 + 0.2, []
        for j in range(7):
            a = a0 + (0.13 if j % 2 else -0.13) * rng.uniform(0.6, 1.4) * (j > 0)
            q = 1.5 + (r - 1.75) * j / 6
            pts.append((x + math.cos(a) * q, y + math.sin(a) * q, 0.15 * (1 - j / 6) + 0.015))
        V = []
        for j, (px, py, w) in enumerate(pts):
            nx, ny = -math.sin(a0) * w * 0.5, math.cos(a0) * w * 0.5
            V += [(px + nx, py + ny, 7.022), (px - nx, py - ny, 7.022)]
        put(c, DECOR, V, [(2 * j, 2 * j + 1, 2 * j + 3, 2 * j + 2) for j in range(6)], lin("#c9b4ee"), jitter=0.0)
    # ponton des cerfs-volants
    y0, y1 = P.DOCK
    n = 11
    for k in range(n):
        yy = y0 + (y1 - y0) * (k + 0.5) / n
        box(c, (0.04 * (k % 3 - 1), yy, 6.9), (5.6, (y1 - y0) / n * 0.9, 0.18), WOOD if k % 2 else lin("#9a6a50"), 0.02 * (k % 3 - 1))
    for sg in (-1, 1):
        for yy in (y0 + 0.4, (y0 + y1) / 2, y1 - 0.3):
            beam(c, (sg * 2.9, yy, 5.2), (sg * 2.9, yy, 8.1), 0.13, WOOD_DIM, 6)
        path(c, [(sg * 2.9, y0 + 0.4, 8.0), (sg * 2.9, (y0 + y1) / 2, 7.9), (sg * 2.9, y1 - 0.3, 8.0)], 0.05, ROPE, 4)
        beam(c, (sg * 2.2, y0 - 1.0, 3.6), (sg * 2.7, y1 - 1.2, 6.8), 0.16, WOOD_DIM, 5)
    put("COL_Ponton", COL, [(-2.8, y0 - 1.2, 7), (2.8, y0 - 1.2, 7), (2.8, y1, 7), (-2.8, y1, 7)], [(0, 1, 2, 3)], (1, 1, 1))


def zone6():
    """L'œil de l'orage : grande place ivoire, anneau de ruines, carillon géant au fond."""
    cx, cy, top = P.EYE
    areas = [(band([(0, 199.4), (0, 207.0)], 1.5, 80), PATH), (ring(cx, cy, 8.2, 18), IVORY_DIM), (ring(cx, cy, 7.2, 24), lin("#8d7aa0")), (ring(cx, cy, 1.6, 8), GOLD * 0.9)]
    poly = isle("Z6", 81.0, areas, n=26, spikes=9)
    c = "Z6_Decor"
    for k in range(4):
        a = math.radians((205, 180 + 52, 360 - 52, 335)[k])
        column(c, cx + math.cos(a) * 14.0, cy + math.sin(a) * 12.6, top, (3.6, 2.0, 1.5, 4.2)[k], 82 + k, 0.6, k in (1, 2))
    arch(c, -12.4, 222.0, top, 3.6, 6.0, 86, 0.9)
    arch(c, 12.4, 222.0, top, 3.6, 6.0, 87, -0.9)
    for k, (sx, sy) in enumerate(P.SAILS):
        lathe(c, sx, sy, top - 0.05, [(1.35, 0), (1.25, 0.3)], 10, IVORY_DIM)
        lathe(c, sx, sy, top + 0.25, [(0.95, 0), (0.9, 0.12)], 10, TEAM[k] * 0.9)
    parasol(c, -14.8, 212.6, top, 5.0, 88)
    parasol(c, 15.0, 211.0, top, 4.4, 89, lin("#f7a05e"))
    for k, (x, y) in enumerate(((-7.6, 226.0), (7.6, 226.0), (-11.6, 207.0), (11.6, 207.0))):
        lantern(c, x, y, top, 2.5)
    avoid = [(cx, cy, 8.8), (0, 202, 2.2), (0, 205, 2.0)] + [(x, y, 1.8) for x, y in P.SAILS]
    scatter(poly, top, 90, "Z6_Plantes", 150, avoid, flowers=0.5)
    lawn(poly, top, 91, "Z6_Plantes", 320, areas)


def sea():
    """Mer de nuages : nappe à grandes facettes, du pêche au mauve, et gros moutonnements."""
    rng = rnd(7.7)
    step, x0, x1, y0, y1 = 9.0, -190, 190, -70, 430
    nx, ny = int((x1 - x0) / step) + 1, int((y1 - y0) / step) + 1
    H = lambda x, y: P.SEA + 2.6 * n3(x * 0.035, y * 0.035, 0, 3) + 1.7 * n3(x * 0.09, y * 0.09, 0, 5)
    V = []
    for j in range(ny):
        for i in range(nx):
            x, y = x0 + i * step + rng.uniform(-2.6, 2.6), y0 + j * step + rng.uniform(-2.6, 2.6)
            V.append((x, y, H(x, y)))
    F = []
    for j in range(ny - 1):
        for i in range(nx - 1):
            a = j * nx + i
            F += [(a, a + 1, a + nx + 1), (a, a + nx + 1, a + nx)] if (i + j) % 2 else [(a, a + 1, a + nx), (a + 1, a + nx + 1, a + nx)]

    def tone(p, nn):
        k = max(0.0, min(1.0, 0.5 + 0.22 * (p[2] - P.SEA) - 0.9 * nn[0]))
        west = max(0.0, min(1.0, 0.5 - p[0] / 260))                     # le soleil se couche à gauche
        return mix(mix(lin("#b08fc0"), lin("#e3a5b4"), west), mix(lin("#f2c3c4"), lin("#ffdcae"), west), k)
    put("Loin_Mer", NUAGE, V, F, tone, 0.6, 0.03)
    for k in range(64):
        x, y = rng.uniform(-120, 120), rng.uniform(-20, 400)
        r = rng.uniform(5, 11)
        west = max(0.0, min(1.0, 0.5 - x / 200))
        puff(f"Loin_Houle{k % 8}", (x, y, H(x, y) + r * 0.1), r, 100 + k, mix(lin("#ffd9c4"), lin("#ffe9c0"), west), mix(lin("#b38cc4"), lin("#e0a0b0"), west), count=4, squash=0.42, detail=1, spread=1.15)


def far():
    """Lointains : îlots, arches, moulins et voiles, des deux côtés du chemin, sur trois distances."""
    rng = rnd(33.3)
    spots = [(-24, 14, 4.6, -5, "moulin"), (23, 20, 4.0, -7, "arbre"), (-21, 44, 2.6, -9, "ruine"), (26, 50, 5.2, -4, "arbre"), (-27, 66, 5.0, -6, "arbre"), (22, 76, 3.2, 0, "ruine"), (-25, 92, 4.2, 1, "moulin"),
             (28, 104, 4.8, -1, "arbre"), (-27, 120, 4.0, -2, "ruine"), (25, 134, 3.8, 2, "moulin"), (-18, 156, 3.4, 2, "arbre"), (20, 166, 4.0, 4, "ruine"), (-24, 184, 4.8, 7, "arbre"), (26, 196, 4.2, 9, "arbre"),
             (-34, 226, 6.5, 8, "moulin"), (34, 234, 6.0, 6, "ruine"), (-16, 252, 4.5, 9, "arbre"), (14, 262, 5.0, 11, "ruine"),
             (-48, 34, 8.0, -12, "arbre"), (52, 78, 9.0, -11, "ruine"), (-56, 118, 9.0, -9, "arbre"), (54, 168, 8.0, -5, "moulin"), (-60, 210, 10.0, -2, "ruine")]
    for k, (x, y, r, z, kind) in enumerate(spots):
        c = f"Loin_Ilots{k // 4}"
        poly = island(f"Loin{k}", x, y, r, r * 0.85, z, r * 2.0, 200 + k, n=12, spikes=3, collide=False, chunk=c)
        if kind == "arbre":
            parasol(c, x - r * 0.2, y, z, r * 1.15, 230 + k, (CORAL, lin("#f7a05e"), lin("#e2789a"))[k % 3])
            bush(c, x + r * 0.45, y - r * 0.2, z, r * 0.2, 240 + k)
        elif kind == "ruine":
            arch(c, x, y, z, r * 0.95, r * 1.25, 250 + k, 0.3 * (k % 3 - 1), thick=r * 0.22)
            column(c, x + r * 0.62, y - 0.2 * r, z, r * 0.45, 255 + k, r * 0.11, True, collide=False)
        else:
            h = r * 1.5
            mill_tower(c, x, y, z, h + 1.6, 260 + k, r * 0.34)
        scatter(poly, z, 270 + k, c, 6, margin=0.3, bushes=0)


def build_all():
    for f in (zone1, zone2, zone3, zone4, zone5, zone6, gangways, sea, far):
        f()

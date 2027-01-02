"""Pièces animées de l'archipel : un pivot chacune (ORIGIN), posées à leur place de départ."""
import math

import bpy

import plan as P
from kit import *                                                       # noqa: F401,F403
from outils import COL, DECOR, LUEUR, NUAGE, ORAGE, VENT, beam, box, lathe, lin, mix, path, put, ring, rnd, rock

ORIGIN = {}


def piece(name, origin):
    ORIGIN[name] = origin
    return name


def stage1():
    mill_sails(piece("INT_Ailes", P.MILL_HUB), P.MILL_HUB, 4.5, 1)
    x, y = P.STONE
    rock(piece("INT_Cale", (x, y, 0.95)), (x, y, 0.95), (1.15, 1.0, 1.0), 2, lambda p, nn: lin("#a9796f") * (0.8 + 0.3 * max(0, nn[2])), cuts=11)
    for k in range(3):                                                 # veine dorée : la pierre attend la Force
        a = 0.6 + 2.0 * k
        rock("INT_Cale", (x + math.cos(a) * 0.86, y + math.sin(a) * 0.78, 1.2), (0.16, 0.16, 0.3), 3 + k, CALEO, LUEUR, 4, detail=1)
    for k, (lx, ly) in enumerate(P.LAUNCH):                            # moulinet de chaque départ
        n = piece(f"INT_Depart_{k + 1}", (lx, ly, 0.1))
        for j in range(6):
            a = math.tau * j / 6
            q = [(lx, ly, 0.13), (lx + math.cos(a) * 0.86, ly + math.sin(a) * 0.86, 0.13), (lx + math.cos(a + 0.6) * 0.7, ly + math.sin(a + 0.6) * 0.7, 0.2)]
            put(n, LUEUR, q, [(0, 1, 2)], CREAM if j % 2 else GOLD, seed=j)


def stage2():
    x, y, r = P.DISC
    n = piece("INT_Disque", (x, y, -0.6))
    rng = rnd(5)
    sides = 20
    out = [(x + math.cos(math.tau * i / sides) * r * rng.uniform(0.97, 1.03), y + math.sin(math.tau * i / sides) * r * rng.uniform(0.97, 1.03)) for i in range(sides)]
    rows = [(1.0, 0.0), (1.015, -0.3), (0.97, -0.34), (0.9, -1.1), (0.45, -2.2), (0.12, -2.6)]
    V = [(x + (px - x) * k, y + (py - y) * k, z) for k, z in rows for px, py in out]
    quad = lambda i: [(i * sides + k, (i + 1) * sides + k, (i + 1) * sides + (k + 1) % sides, i * sides + (k + 1) % sides) for k in range(sides)]
    put(n, DECOR, V, quad(0), LIP)
    put(n, DECOR, V, [f for i in range(1, 5) for f in quad(i)], lambda p, nn: ramp(CLIFF, -p[2] / 3.4))
    for r0, r1, col in ((0.0, 1.5, GOLD * 0.95), (1.5, 3.1, PATH_LIT), (3.1, 3.5, CORAL), (3.5, 5.4, PATH), (5.4, 6.3, GRASS_LIT)):
        a, b = ring(x, y, r0, sides), ring(x, y, r1, sides)
        put(n, DECOR, [(*p, 0.0) for p in a + b], [(k, sides + k, sides + (k + 1) % sides, (k + 1) % sides) for k in range(sides)], col, jitter=0.03)
    a = ring(x, y, 6.3, sides)
    put(n, DECOR, [(*p, 0.0) for p in a + out], [(k, sides + k, sides + (k + 1) % sides, (k + 1) % sides) for k in range(sides)], GRASS)
    # rose des vents en mosaïque : quatre grandes pointes vers les fleurs, quatre petites entre elles
    for k in range(8):
        a, tip = math.pi / 4 * k, 3.0 if k % 2 == 0 else 2.15
        lit, dim = (CORAL, lin("#b8453c")) if k % 2 == 0 else (lin("#a88fd0"), lin("#6f5a9a"))
        hub, end = (x, y, 0.03), (x + math.cos(a) * tip, y + math.sin(a) * tip, 0.02)
        for sg, col in ((1, lit), (-1, dim)):
            e = a + sg * math.pi / 8
            side = (x + math.cos(e) * 0.95, y + math.sin(e) * 0.95, 0.02)
            put(n, DECOR, [hub, end, side], [(0, 1, 2) if sg > 0 else (0, 2, 1)], col, jitter=0.02)
    put(n, DECOR, [(*q, 0.04) for q in ring(x, y, 0.52, 10)], [tuple(range(10))], GOLD)
    for k in range(4):                                                 # volutes de vent peintes entre les fleurs
        b0 = math.pi / 4 + math.pi / 2 * k
        cx, cy = x + math.cos(b0) * 4.5, y + math.sin(b0) * 4.5
        for arm in range(2):
            pts = []
            for j in range(19):
                t = j / 18
                b = b0 + math.pi * arm + t * 4.6
                q = 0.16 + 0.8 * t
                pts.append((cx + math.cos(b) * q, cy + math.sin(b) * q, 0.05 + 0.10 * math.sin(math.pi * min(1, t * 1.05))))
            V = []
            for j, (px, py, w) in enumerate(pts):
                (ax, ay, _), (bx, by, _) = pts[max(j - 1, 0)], pts[min(j + 1, 18)]
                ln = math.hypot(bx - ax, by - ay) or 1
                nx, ny = -(by - ay) / ln * w * 0.5, (bx - ax) / ln * w * 0.5
                V += [(px + nx, py + ny, 0.025), (px - nx, py - ny, 0.025)]
            put(n, DECOR, V, [(2 * j, 2 * j + 1, 2 * j + 3, 2 * j + 2) for j in range(18)], lin("#b99ac6"), jitter=0.0)
    for k in range(4):                                                 # quatre pétales : où se placer selon le vent
        a = math.pi / 2 * k
        cx, cy = x + math.cos(a) * 4.5, y + math.sin(a) * 4.5
        m = piece(f"INT_Petale_{k + 1}", (cx, cy, 0.03))
        for j in range(7):                                             # une grande fleur au ras du sol
            b = a + math.tau * j / 7
            p = lambda t, q: (cx + math.cos(t) * q, cy + math.sin(t) * q, 0.05)
            put(m, LUEUR, [p(b, 0.3), p(b - 0.3, 0.85), p(b, 1.25), p(b + 0.3, 0.85)], [(0, 1, 2, 3)], CREAM, seed=j)
        put(m, LUEUR, [(*q, 0.06) for q in ring(cx, cy, 0.3, 8)], [tuple(range(8))], GOLD)
    for k, deg in enumerate((18, 52, 74, 106, 128, 162)):               # fanions du bord : ils claquent dans le sens du vent
        a = math.radians(deg)
        flag(n, x + math.cos(a) * r * 0.965, y + math.sin(a) * r * 0.965, 0, 1.25, 20 + k, TEAM[k % 4], 0.95, 0.42)
    for k in range(34):                                                # couronne d'herbes et de moulinets, hors des places de jeu
        a = math.tau * (k + rng.uniform(-0.3, 0.3)) / 34
        if abs(math.sin(2 * a)) < 0.3:
            continue
        px, py = x + math.cos(a) * r * rng.uniform(0.93, 0.975), y + math.sin(a) * r * rng.uniform(0.93, 0.975)
        if k % 3 == 0:
            pinwheel(n, px, py, 0, rng.uniform(0.17, 0.24), 60 + k)
        else:
            tuft(n, px, py, 0, rng.uniform(0.28, 0.45), 90 + k)
    # girouette au centre : mât fixe, flèche de toile qui tourne
    beam(n, (x, y, 0), (x, y, 2.5), 0.1, WOOD, 6)
    g = piece("INT_Girouette", (x, y, 2.5))
    beam(g, (x - 1.0, y, 2.55), (x + 0.9, y, 2.55), 0.06, WOOD, 5)
    put(g, VENT, [(x - 1.5, y, 2.55), (x - 0.9, y + 0.0, 2.95), (x - 0.9, y, 2.15)], [(0, 1, 2)], CALEA)
    for j in range(3):
        u = x + 0.5 + 0.55 * j
        put(g, VENT, [(u, y, 2.98 - 0.08 * j), (u + 0.5, y, 2.92 - 0.1 * j), (u + 0.5, y, 2.2 + 0.1 * j), (u, y, 2.12 + 0.08 * j)], [(0, 1, 2, 3)], CREAM if j % 2 else CALEA, [0.1 * j, 0.1 * j + 0.1, 0.1 * j + 0.1, 0.1 * j])
    # pont de toile : neuf lés
    y0, y1 = P.CLOTH
    for k in range(9):
        a, b = y0 + (y1 - y0) * k / 9, y0 + (y1 - y0) * (k + 1) / 9
        m = piece(f"INT_Toile_{k + 1}", (0, a, 0))
        sag = lambda t: -0.35 * math.sin(math.pi * t) + 0.0
        za, zb = sag(k / 9), sag((k + 1) / 9)
        box(m, (0, (a + b) / 2, (za + zb) / 2 - 0.06), (3.0, (b - a) * 0.94, 0.1), CORAL if k % 2 else CREAM)
        for sg in (-1, 1):
            beam(m, (sg * 1.55, a, za + 0.02), (sg * 1.55, b, zb + 0.02), 0.07, WOOD, 5)
            beam(m, (sg * 1.55, a, za), (sg * 1.6, a, za + 0.85), 0.045, WOOD, 4)


def stage3():
    for name, (x, y), z, col in (("INT_Plateau", P.LIFT, 0.0, PATH_LIT), ("INT_Panier", P.BASKET, 7.0, lin("#c58a5a"))):
        n = piece(name, (x, y, z))
        r = 2.15
        if name == "INT_Plateau":
            lathe(n, x, y, z - 0.5, [(r * 0.8, 0), (r, 0.2), (r, 0.5)], 10, lambda p, nn: col if nn[2] > 0.5 else WOOD)
            lathe(n, x, y, z + 0.0, [(r * 0.72, 0), (r * 0.72, 0.012)], 10, CORAL)
            lathe(n, x, y, z + 0.0, [(r * 0.56, 0), (r * 0.56, 0.02)], 10, PATH_LIT)
        else:
            lathe(n, x, y, z - 1.1, [(r * 0.55, 0), (r * 0.9, 0.5), (r, 1.1), (r * 1.04, 1.25)], 10, lambda p, nn: WOOD if int((p[2] - z + 1.1) * 3) % 2 else lin("#c58a5a"), cap=False)
            lathe(n, x, y, z - 1.05, [(r * 0.5, 0.0), (r * 0.5, 0.02)], 10, WOOD_DIM)
            lathe(n, x, y, z - 1.0, [(r * 0.97, 1.13), (r * 0.9, 1.0), (r * 0.8, 0.5), (r * 0.48, 0.05)], 10, WOOD_DIM, cap=False)
        for k in range(4):
            a = math.pi / 4 + math.pi / 2 * k
            beam(n, (x + math.cos(a) * r, y + math.sin(a) * r, z + 0.05), (x, y, z + 3.6), 0.05, ROPE, 4)
        rock(n, (x, y, z + 3.7), (0.22,) * 3, 3, GOLD, cuts=2, detail=1)
    n = piece("INT_Portique", (0, 81.6, 7.3))                            # il se replie vers le vide une fois tout le monde en haut
    for sg in (-1, 1):
        x = sg * 6.6
        path(n, [(x, 81.6, 7.3), (x * 1.02, 81.4, 10.6), (x * 0.9, 80.8, 13.4)], [0.5, 0.42, 0.36], WOOD, 6)
        path(n, [(x * 0.9, 80.8, 13.4), (x * 0.5, 79.4, 14.6), (0, 78.4, P.WHEEL_Z + 0.1)], [0.36, 0.3, 0.28], WOOD, 6)
        for z in (8.6, 10.4, 12.2):
            lathe(n, x * 1.0, 81.5, z, [(0.58, 0), (0.58, 0.28)], 8, CORAL)
    path(n, [(-6.4, 80.9, 12.9), (6.4, 80.9, 12.9)], 0.26, WOOD_DIM, 6)
    garland(n, (-6.2, 80.7, 12.8), (6.2, 80.7, 12.8), 0.9, 70, 13)
    w = piece("INT_Roue", (0, 77.6, P.WHEEL_Z))
    cx, cz, r = 0.0, P.WHEEL_Z, 3.7
    sides = 18
    for r0, r1, d, col in ((r * 0.84, r, 0.42, lin("#4b3470")), (0.0, 0.62, 0.55, GOLD)):
        V = [(cx + math.cos(math.tau * k / sides) * q, 77.6 + yy, cz + math.sin(math.tau * k / sides) * q) for yy in (-d, d) for q in (r0, r1) for k in range(sides)]
        F = []
        for k in range(sides):
            j = (k + 1) % sides
            F += [(k, sides + k, sides + j, j)[::-1], (2 * sides + k, 2 * sides + j, 3 * sides + j, 3 * sides + k)[::-1], (sides + k, 3 * sides + k, 3 * sides + j, sides + j)[::-1], (k, j, 2 * sides + j, 2 * sides + k)[::-1]]
        put(w, DECOR, V, F, lambda p, nn, c=col: c if int(math.atan2(p[2] - cz, p[0] - cx) * 9 / math.pi + 18) % 2 or c is GOLD else CORAL_DIM)
    for k in range(12):                                                # douze lampes d'or sur la jante : elle se lit de loin
        a = math.tau * (k + 0.5) / 12
        rock(w, (cx + math.cos(a) * r * 0.92, 77.6 - 0.5, cz + math.sin(a) * r * 0.92), (0.2, 0.14, 0.2), 90 + k, GOLD, LUEUR, 2, detail=1)
    for k in range(6):
        a = math.tau * k / 6
        beam(w, (cx + math.cos(a) * 0.4, 77.6, cz + math.sin(a) * 0.4), (cx + math.cos(a) * r * 0.88, 77.6, cz + math.sin(a) * r * 0.88), 0.17, WOOD, 6)
    for k, (x, y) in enumerate(P.PLANKS):                              # planche à bascule : pivot fixe, planche, rocher
        d = math.atan2(P.BASKET[1] - y, P.BASKET[0] - x)
        u = (math.cos(d), math.sin(d))
        lathe("Z3_Decor", x, y, 0, [(0.42, 0), (0.16, 0.5)], 6, IVORY_DIM)
        n = piece(f"INT_Bascule_{k + 1}", (x, y, 0.5))
        box(n, (x, y, 0.55), (3.0, 0.8, 0.12), WOOD, d)
        box(n, (x - u[0] * 1.2, y - u[1] * 1.2, 0.68), (0.5, 0.86, 0.12), CALEO, d, LUEUR)
        m = piece(f"INT_Rocher_{k + 1}", (x + u[0] * 1.05, y + u[1] * 1.05, 1.15))
        rock(m, (x + u[0] * 1.05, y + u[1] * 1.05, 1.15), (0.62, 0.58, 0.56), 7 + k, lambda p, nn: lin("#8d6a80") * (0.8 + 0.35 * max(0, nn[2])), cuts=10)
    for k in range(3):                                                 # trois nœuds de corde à tirer, en haut
        x = (-1.5, 0.0, 1.5)[k]
        n = piece(f"INT_Noeud_{k + 1}", (x, 79.4, 9.6))
        rock(n, (x, 79.4, 9.6), (0.3, 0.3, 0.36), 9 + k, GOLD, LUEUR, 4, detail=1)
        beam(n, (x, 79.4, 9.8), (x * 0.5, 78.0, 12.0), 0.05, ROPE, 4)


def stage4():
    gx, gy = P.GATE
    v = piece("INT_Voute", (gx, gy, 10.9))                              # elle s'envole quand le pont est fini : rien ne cache la traversée
    arch(v, gx, gy, 7, 4.6, 5.0, 44, accent=CALEANE, pillars=False)
    n = piece("INT_Mouton", (0, 0, 0))                                  # un mouton à l'origine : Unity en pose cinq
    wool, dim = lin("#ffffff"), lin("#cfc4ec")
    puff(n, (0, 0, 0.72), 0.5, 11, wool, dim, count=7, squash=0.82, detail=1, spread=0.72)
    f = lin("#5b4a78")
    rock(n, (0.0, 0.82, 0.86), (0.24, 0.3, 0.27), 12, f, cuts=4, detail=1)
    for sg in (-1, 1):
        put(n, DECOR, [(sg * 0.16, 0.72, 0.98), (sg * 0.5, 0.74, 0.88), (sg * 0.2, 0.84, 0.86)], [(0, 1, 2), (0, 2, 1)], f)
        rock(n, (sg * 0.13, 1.06, 0.95), (0.05, 0.04, 0.07), 13, CREAM, LUEUR, 1, detail=1)
        for yy in (-0.32, 0.36):
            beam(n, (sg * 0.24, yy, 0.42), (sg * 0.26, yy, 0.0), 0.075, f, 5)
    for k, (x, y) in enumerate(P.STEPS):                                # le nuage-marche
        m = piece(f"INT_Marche_{k + 1}", (x, y, 7))
        puff(m, (x, y, 6.42), 1.05, 20 + k, lin("#fff6e6"), lin("#e2b8cf"), count=6, squash=0.56, detail=2, spread=0.95)


def stage5():
    for k, (x, y) in enumerate(P.LIGHTS):
        h = 7 + (4.4 if k != 1 else 5.0)
        n = piece(f"INT_Lampe_{k + 1}", (x, y, h))
        lathe(n, x, y, h, [(0.62, 0), (0.78, 0.5), (0.62, 1.1)], 8, CREAM, mat=LUEUR)
        m = piece(f"INT_Toit_{k + 1}", (x, y, h))
        lathe(m, x, y, h + 1.08, [(0.98, 0), (0.5, 0.6), (0.06, 1.3)], 8, CORAL_DIM)
        for j in range(4):
            a = math.pi / 4 + math.pi / 2 * j
            beam(m, (x + math.cos(a) * 0.9, y + math.sin(a) * 0.9, h - 0.02), (x + math.cos(a) * 0.9, y + math.sin(a) * 0.9, h + 1.12), 0.05, WOOD_DIM, 4)
    n = piece("INT_Rideau", (0, 136.2, 7))                              # voile de brume qui ferme le ponton
    for k in range(5):
        puff(n, (-2.6 + 1.3 * k, 136.3, 7.7 + 0.25 * (k % 2)), 0.85, 30 + k, lin("#8f6fc0"), lin("#3d2c6e"), ORAGE, 4, 0.8, 1)


def stage6():
    for k in range(4):
        x = -2.1 + 1.4 * k
        n = piece(f"INT_Cerf_{k + 1}", (x, 142.0, 10.6))
        kite(n, (x, 142.0, 10.6), 1.35, TEAM[k], 40 + k)
    n = piece("INT_Anneau", (0, 0, 0))                                  # anneau à l'origine, teinté dans le jeu
    sides, r, t = 20, 1.7, 0.17
    V, F = [], []
    for i in range(sides):
        a = math.tau * i / sides
        for j in range(5):
            b = math.tau * j / 5
            rr = r + math.cos(b) * t
            V.append((math.cos(a) * rr, math.sin(b) * t, math.sin(a) * rr))
    F = [(i * 5 + j, i * 5 + (j + 1) % 5, ((i + 1) % sides) * 5 + (j + 1) % 5, ((i + 1) % sides) * 5 + j) for i in range(sides) for j in range(5)]
    put(n, LUEUR, V, F, (1, 1, 1), jitter=0)
    n = piece("INT_Nuage", (0, 0, 0))
    puff(n, (0, 0, 0), 1.0, 50, count=5)
    n = piece("INT_Nuage_Orage", (0, 0, 0))
    puff(n, (0, 0, 0), 1.0, 51, lin("#8a67b8"), lin("#2b2156"), ORAGE, 6, 0.72)
    n = piece("INT_Oiseau", (0, 0, 0))
    bird(n, 0, 0, 0, 0.5, 0)


def stage7():
    cx, cy, top = P.EYE
    for k, (x, y) in enumerate(P.SAILS):                                # quatre grands mâts ; la voile se déploie dans le jeu
        h = 9.5 if k in (1, 2) else 8.4
        path("Z6_Decor", [(x, y, top), (x, y, top + h)], [0.26, 0.15], WOOD, 8)
        rock("Z6_Decor", (x, y, top + h + 0.15), (0.3,) * 3, 60 + k, GOLD, cuts=3, detail=1)
        n = piece(f"INT_Voile_{k + 1}", (x, y, top + h - 0.5))
        sg = 1 if x > 0 else -1
        rows, cols = 7, 4
        V, W = [], []
        for i in range(rows):
            t = i / (rows - 1)
            for j in range(cols):
                u = j / (cols - 1)
                width = 3.9 * (0.28 + 0.72 * math.sin(math.pi * (0.16 + 0.68 * t)))
                V.append((x + sg * u * width, y - 1.1 * math.sin(math.pi * u) * math.sin(math.pi * t) - 0.1, top + h - 0.5 - t * (h - 2.2)))
                W.append(0.28 * u)
        F = [(i * cols + j, (i + 1) * cols + j, (i + 1) * cols + j + 1, i * cols + j + 1) for i in range(rows - 1) for j in range(cols - 1)]
        put(n, VENT, V, F, lambda p, nn, c=TEAM[k], t0=top + h: c if int((t0 - p[2]) * 0.75) % 2 else mix(c, CREAM, 0.6), W, 0.03, seed=k)
        m = piece(f"INT_Poignee_{k + 1}", (x, y - 0.9, top + 1.5))
        beam("Z6_Decor", (x, y - 0.9, top), (x, y - 0.9, top + 1.3), 0.08, WOOD, 6)
        rock(m, (x, y - 0.9, top + 1.5), (0.32, 0.32, 0.36), 64 + k, TEAM[k], LUEUR, 4, detail=1)
    spans = ((180.0, 270.0), (90.0, 180.0), (0.0, 90.0), (-90.0, 0.0))   # mosaïque : un quartier par couleur, allumé par sa voile
    for k, (a0, a1) in enumerate(spans):
        n = piece(f"INT_Mosaique_{k + 1}", (cx, cy, top))
        for band_i, (r0, r1, step) in enumerate(((1.75, 2.85, 22.5), (3.0, 4.5, 11.25), (4.65, 6.9, 11.25))):
            count = round((a1 - a0) / step)
            for j in range(count):
                u0, u1 = a0 + step * j + 1.0 * 3 / r1, a0 + step * (j + 1) - 1.0 * 3 / r1
                q = [(cx + math.cos(math.radians(u)) * r, cy + math.sin(math.radians(u)) * r, top + 0.035) for r, us in ((r0, (u0, (u0 + u1) / 2, u1)), (r1, (u1, (u0 + u1) / 2, u0))) for u in us]
                tone = mix(TEAM[k], lin("#a894b4"), 0.3 + 0.24 * ((j * 2 + band_i) % 3))
                put(n, DECOR, q, [(0, 5, 4, 1), (1, 4, 3, 2)], tone, jitter=0.05, seed=k * 31 + band_i * 7 + j)
    n = piece("INT_Coeur", (cx, cy, top + 2.2))                         # le cœur du vent, endormi au centre
    lathe("Z6_Decor", cx, cy, top, [(1.3, 0), (1.1, 0.35), (0.7, 0.4), (0.55, 1.0), (0.95, 1.2)], 10, IVORY)
    solid(cx, cy, top, 1.2, 2.0)
    for j in range(8):
        a = math.tau * j / 8
        q = [(cx, cy, top + 1.35), (cx + math.cos(a) * 0.9, cy + math.sin(a) * 0.9, top + 2.2), (cx + math.cos(a + 0.5) * 0.35, cy + math.sin(a + 0.5) * 0.35, top + 3.1)]
        put(n, LUEUR, q, [(0, 1, 2), (0, 2, 1)], CREAM if j % 2 else GOLD)


def storm():
    """L'orage : grandes tours violettes, trois épaisseurs ; Unity les fait reculer et, à la fin, les dissipe."""
    rng = rnd(77)
    lit, dim, deep = lin("#7d5fae"), lin("#3c2b70"), lin("#1c1742")
    for k in range(3):
        n = piece(f"INT_Orage_{k + 1}", (0, 0, P.SEA))
        for i in range(9):
            x = -128 + 32 * i + rng.uniform(-7, 7)
            y = 14 * k + rng.uniform(-5, 5) + 0.0016 * x * x
            r = rng.uniform(13, 19) * (1 + 0.14 * k)
            t = 0.24 * k
            tall = ((3, 3, 2, 3, 3, 2, 3, 3, 3), (2, 3, 3, 3, 4, 3, 3, 4, 3), (2, 2, 3, 4, 5, 4, 5, 3, 4))[k][i]      # basse vers le couchant, puis de grandes tours
            for lev in range(tall):
                s = r * max(0.5, 1.0 - 0.15 * lev)
                anvil = tall == 5 and lev == 4
                if anvil:
                    s = r * 1.25
                puff(n, (x + rng.uniform(-5, 5), y, P.SEA + 3 + lev * r * 0.88 + 4 * k), s, 300 + 30 * k + i * 3 + lev, mix(lit, dim, t + 0.1 * (2 - lev)), mix(dim, deep, t + 0.2), ORAGE, 5 if anvil else 4, 0.34 if anvil else 0.78, 3 if lev >= 2 else 2, 1.1 if anvil else 0.85)


def build_all():
    for f in (stage1, stage2, stage3, stage4, stage5, stage6, stage7, storm):
        f()


def empties(coll):
    for s, pts in P.SPAWN.items():
        for i, p in enumerate(pts):
            e = bpy.data.objects.new(f"PT_Depart_{s}_{i + 1}", None)
            e.location = p
            e.empty_display_size = 0.4
            coll.objects.link(e)

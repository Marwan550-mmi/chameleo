"""Mécanismes de la map 4 : objets animés par le jeu (préfixe INT_, pivot propre), et repères PT_* lus par le constructeur Unity."""
import math
import random

import bpy
import numpy as np
from mathutils import Vector

import decor as D
import geo as G
import plan as P
from geo import lin, mix

ORIGIN = {}
BARK, SOIL, ROCK, VEG, GLOW = D.BARK, D.SOIL, D.ROCK, D.VEG, D.GLOW


def disc_collider(name, loc, r, thick=0.35, n=18):
    V = [(loc[0] + math.cos(math.tau * i / n) * r, loc[1] + math.sin(math.tau * i / n) * r, loc[2] - z) for z in (0, thick) for i in range(n)]
    F = [tuple(range(n)), tuple(range(2 * n - 1, n - 1, -1))] + [(i, i + n, (i + 1) % n + n, (i + 1) % n) for i in range(n)]
    G.put("INT_COL_" + name, "M_Collision", V, F, (1, 1, 1))
    ORIGIN["INT_COL_" + name] = loc


def pressure_flower(name, loc, r, petal):
    """Large corolle au ras du sol : on monte dessus, elle s'enfonce."""
    ORIGIN[name] = loc
    x, y, z = loc
    for layer, (n, ln, w, el) in enumerate(((8, r * 1.12, r * 0.42, 0.10), (8, r * 0.8, r * 0.34, 0.2))):
        lv, lf, lt = G.leaf_shape(ln, w, 4, 0.18, 0.02)
        for i in range(n):
            a = math.tau * (i + layer * 0.5) / n
            d = Vector((math.cos(a), math.sin(a), el))
            c = np.array([np.append(mix(petal * 0.55, petal * 1.1, t), 0) for t in lt])
            G.put(name, VEG, G.oriented(lv, (x, y, z + 0.05 + 0.05 * layer), d, (0, 0, 1)), lf, np.clip(c, 0, 1), np.tile((d.x * 0.3, d.y * 0.3, 1), (len(lv), 1)))
    G.blob(name, GLOW, (x, y, z + 0.1), (r * 0.34, r * 0.34, 0.14), 3, lin("#ffe9a8"), None, 2, 0.06, soft=True, ao=0.9)


def zone1():
    dx, dy = P.DAM
    ORIGIN["INT_Bouchon"] = (dx, dy, 0)
    for i, (ox, oy, oz, s) in enumerate([(0, 0, 0.75, 1.25), (-0.5, 1.35, 0.5, 0.85), (-0.3, -1.25, 0.5, 0.8), (-0.6, 0.35, 1.75, 0.75), (0.5, 0.9, 0.35, 0.5)]):
        n = f"INT_Bouchon_{i + 1}"
        ORIGIN[n] = (dx + ox, dy + oy, oz)
        G.blob(n, ROCK, (dx + ox, dy + oy, oz), (s, s * 0.9, s * 0.8), 10 + i, lin("#9c7a5e"), D.MOSS, 2, 0.34)
    for k in range(3):                                       # fissure ambre : la marque de la Force
        a = -0.5 + k * 0.5
        G.tube("INT_Bouchon_1", GLOW, G.curve([(dx + 1.02 + 0.1 * k, dy - 0.35 + a * 0.6, 1.5), (dx + 1.2, dy - 0.2 + a, 1.0), (dx + 1.16, dy - 0.1 + a * 1.3, 0.45)], 3),
               [0.03, 0.05, 0.07, 0.06, 0.06, 0.04, 0.02], D.POWER["Caleo"], 5, k, soft=True)
    gx, gy = P.GATE
    ORIGIN["INT_Vanne"] = (gx, gy, -0.4)
    for i in range(9):
        x = gx - 1.6 + i * 0.4
        G.tube("INT_Vanne", BARK, G.curve([(x, gy, -2.4), (x + 0.12 * math.sin(i * 2), gy + 0.1, -1.2), (x - 0.1 * math.sin(i), gy, -0.1 + 0.18 * math.sin(i * 1.7))], 4), [0.24, 0.24, 0.23, 0.22, 0.21, 0.2, 0.18, 0.15, 0.1], D.BROWN_LIT, 7, i, moss=D.MOSS, moss_at=0.2)
    for i, (x, y) in enumerate(P.FLOWERS_1):
        pressure_flower(f"INT_Corolle_{i + 1}", (x, y, 0.02), 1.05, lin("#ffb14a"))
    cx, cy, rx, ry = P.POOL
    ORIGIN["INT_Eau_Bassin"] = (cx, cy, P.Z_POOL)
    G.pool("INT_Eau_Bassin", D.STREAM, G.outline(cx, cy, rx + 1.5, ry + 1.6, 2.0, 44, 0.06, 2.6), P.Z_POOL, rim=0.7)
    D.fall("INT_Eau_Gerbe", -10.6, 15.3, 1.75, -0.4, 1.5, 11.0, out=(1, 0.55), throw=2.0, mist=False)
    greens = [lin("#4fae4a"), lin("#3f9f55"), lin("#5bb84a"), lin("#46a65a")]
    for i, (x, y) in enumerate(P.PADS):
        n = f"INT_Nenuphar_{i + 1}"
        ORIGIN[n] = (x, y, P.Z_POOL)
        z = P.Z_POOL + 0.1 + 0.05 * i
        D.lily(n, (x, y, z), P.PAD_R, i + 2, greens[i], D.PETALS[i % 2] if i in (0, 2) else None)
        disc_collider(f"Nenuphar_{i + 1}", (x, y, z + 0.02), P.PAD_R * 0.98)
        b = f"INT_Bouton_{i + 1}"
        ORIGIN[b] = (x, y, -2.6)
        G.flower(b, (x, y, -2.75), 0.85, i, lin("#c79bff"), lin("#f3d8ff"), 6, 0.35, tilt=(0, -0.2, 1), mat=GLOW, open_k=0.15, layers=2)


def zone2():
    cols = {"G": (lin("#3bd6e6"), lin("#c8fbff")), "D": (lin("#e06ae0"), lin("#ffd6fb"))}
    for side, caps in P.MUSH.items():
        cap, spot = cols[side]
        for i, (x, y, top) in enumerate(caps):
            n = f"INT_Champi_{side}{i + 1}"
            s = 1.5
            h = s * 1.15
            base = Vector((x, y + (0.0 if i == 0 else 1.55), top - h - 0.55 * s))
            ORIGIN[n] = base[:]
            G.mushroom(n, base, s, 20 + i, cap * 0.75, cap, lin("#c6d2f2"), spot, lean=(0, 0 if i == 0 else -1.55 / h), squash=0.55)
    x, y = P.MOON
    ORIGIN["INT_Fleur_Lune"] = (x, y, P.Z_C)
    stem = G.curve([(x, y, P.Z_C - 0.3), (x + 0.5, y + 0.7, P.Z_C + 1.8), (x + 0.2, y + 0.4, P.Z_C + 3.9), (x, y - 1.2, P.Z_C + 4.7), (x, y - 2.1, P.Z_C + 4.1)], 5)
    G.tube("INT_Fleur_Lune", VEG, stem, [0.42 - 0.24 * i / len(stem) for i in range(len(stem))], lin("#3f8f7a"), 9, 3, soft=True, tip=False)
    for k in range(2):
        lv, lf, lt = G.leaf_shape(2.3, 0.6, 5, 0.3, 0.35)
        G.put("INT_Fleur_Lune", VEG, G.oriented(lv, stem[5 + k * 3], (0.9 - 1.8 * k, 0.25, 0.5), (0, 0, 1)), lf, np.array([np.append(mix(lin("#1f6a63"), lin("#5fc0a0"), t), 0.3 * t) for t in lt]), np.tile((0, -0.2, 1), (len(lv), 1)))
    G.flower("INT_Fleur_Lune", stem[-1], 1.75, 4, lin("#e8f0ff"), lin("#fff2b8"), 8, 0.0, tilt=(0, -0.55, -0.85), layers=2, mat=GLOW, open_k=0.55)
    G.blob("INT_Fleur_Lune", ROCK, (x, y, P.Z_C + 0.1), (0.95, 0.9, 0.7), 5, lin("#9c7a5e"), D.MOSS, 2, 0.3)
    pressure_flower("INT_Feuille_Lune", (*P.MOON_LEAF, P.Z_C + 0.04), 1.1, lin("#7fb8ff"))


def zone3():
    amber, shell = lin("#c9a13c"), lin("#7fae3e")
    for i, y in enumerate(P.SHELTERS):                       # coquilles : une grande feuille enroulée fait paravent côté chardons
        b = P.bough_at(y)
        n = f"INT_Coquille_{i + 1}"
        ORIGIN[n] = b[:]
        V, C, N, F = [], [], [], []
        rows, cols = 9, 13
        for r in range(rows):
            u = r / (rows - 1)
            for c in range(cols):
                a = math.radians(-72 + 144 * c / (cols - 1))
                w = 2.25 * (1 - 0.35 * u ** 3)
                top = 2.35 * (1 - 0.25 * (abs(a) / 1.26) ** 3)
                px = b.x + 0.35 + math.cos(a) * w * (1 - 0.42 * u * u)
                V.append((px, b.y + math.sin(a) * w * 0.95, b.z - 0.12 + top * u + 0.05 * math.sin(c * 1.6)))
                k = 0.45 + 0.5 * u + 0.12 * math.cos(c * math.pi)
                C.append((*np.clip(mix(shell * 0.6, amber * 1.25, k), 0, 1), 0.12 * u))
                N.append((-math.cos(a) * 0.6, -math.sin(a) * 0.6, 0.5))
        F = [(r * cols + c, r * cols + c + 1, (r + 1) * cols + c + 1, (r + 1) * cols + c) for r in range(rows - 1) for c in range(cols - 1)]
        G.put(n, VEG, V, F, C, N)
        rim = [Vector(V[(rows - 1) * cols + c]) for c in range(cols)]
        G.tube(n, VEG, rim, [0.09] * cols, amber * 1.1, 6, i, soft=True)
    b = P.bough_at(P.LOG_Y)
    ORIGIN["INT_Tronc"] = (b.x, b.y, b.z + 0.7)
    log = [Vector((b.x - 3.2 + 6.6 * i / 9, b.y + 0.2 * math.sin(i), b.z + 0.72 + 0.05 * math.sin(i * 2))) for i in range(10)]
    G.tube("INT_Tronc", BARK, log, [0.82, 0.78, 0.76, 0.74, 0.76, 0.72, 0.72, 0.7, 0.66, 0.6], D.BROWN_LIT, 12, 6, flute=0.1, moss=lin("#8fae3c"), moss_at=0.35)
    G.tube("INT_Tronc", GLOW, G.curve([(b.x - 0.5, b.y - 0.72, b.z + 1.05), (b.x, b.y - 0.82, b.z + 0.75), (b.x + 0.45, b.y - 0.74, b.z + 0.45)], 4), [0.03, 0.05, 0.06, 0.07, 0.07, 0.06, 0.05, 0.04, 0.02], D.POWER["Caleo"], 5, 1, soft=True)
    rng = random.Random(4)
    for i in range(16):
        q = log[rng.randint(1, 8)]
        a = rng.uniform(0.2, 2.9)
        d = Vector((rng.uniform(-0.3, 0.3), math.cos(a), math.sin(a)))
        G.tube("INT_Tronc", BARK, [q + d * 0.6, q + d * 1.0, q + d * 1.25], [0.09, 0.05, 0.015], lin("#d8b27a"), 5, i)
    for i, (x, y) in enumerate(P.TRAPS):                      # dionées endormies : mâchoires bordées de cils, au ras de la mousse
        b = P.bough_at(y)
        x = b.x + x * 0.55
        z = b.z + 0.06
        n = f"INT_Dionee_{i + 1}"
        ORIGIN[n] = (x, y, z)
        for s in (-1, 1):
            half = f"{n}_{'G' if s < 0 else 'D'}"
            ORIGIN[half] = (x, y, z)
            V, C, N, F = [], [], [], []
            for r in range(5):
                u = r / 4
                for c in range(9):
                    a = math.radians(-90 + 180 * c / 8)
                    q = (x + s * math.cos(a) * 0.95 * u, y + math.sin(a) * 1.0 * u, z + 0.16 * u * u)
                    V.append(q)
                    C.append((*np.clip(lin("#ff4f6e") if u < 0.6 else lin("#8fd04a"), 0, 1), 0))
                    N.append((-s * 0.4, 0, 1))
            F = [(r * 9 + c, r * 9 + c + 1, (r + 1) * 9 + c + 1, (r + 1) * 9 + c) for r in range(4) for c in range(8)]
            G.put(half, VEG, V, F if s > 0 else [f[::-1] for f in F], C, N)
            for c in range(9):
                a = math.radians(-80 + 160 * c / 8)
                p = Vector((x + s * math.cos(a) * 0.93, y + math.sin(a) * 0.98, z + 0.15))
                G.tube(half, VEG, [p, p + Vector((s * math.cos(a) * 0.2, math.sin(a) * 0.2, 0.1)), p + Vector((s * math.cos(a) * 0.34, math.sin(a) * 0.34, 0.26))], [0.035, 0.025, 0.008], lin("#f0e6a0"), 4, c)
    for i, (x, y, z) in enumerate(P.THORNS):                  # chardons-canons, puis leur version fleurie
        n = f"INT_Chardon_{i + 1}"
        ORIGIN[n] = (x, y, z)
        top = Vector((x - 1.4, y - 0.3, z + 2.6))
        for name, blossom in ((n, False), (f"INT_ChardonFleur_{i + 1}", True)):
            ORIGIN[name] = (x, y, z)
            G.tube(name, VEG, G.curve([(x, y, z - 0.2), (x + 0.4, y, z + 1.3), top], 5), [0.42, 0.38, 0.34, 0.31, 0.29, 0.27, 0.25, 0.24, 0.24, 0.26, 0.3], lin("#5f7a3a"), 8, i, soft=True, tip=False)
            for k in range(5):
                a = math.tau * k / 5 + i
                lv, lf, lt = G.leaf_shape(2.0, 0.42, 4, 0.3, 0.4)
                G.put(name, VEG, G.oriented(lv, (x, y, z + 0.1), (math.cos(a), math.sin(a), 0.7), (0, 0, 1)), lf, np.array([np.append(mix(lin("#4a6b2e"), lin("#b7c65a"), t), 0.3 * t) for t in lt]), np.tile((0, 0, 1), (len(lv), 1)))
            face = Vector((-1, -0.12, -0.12)).normalized()
            G.blob(name, VEG, top, (0.95, 0.95, 0.95), i, lin("#7a4a6e") if not blossom else lin("#6f9a4a"), None, 2, 0.08, soft=True, ao=0.5)
            dirs, _ = G.ico(2)
            for k, dv in enumerate(dirs):
                dv = Vector(dv)
                if blossom:
                    if dv.dot(face) < -0.5:
                        continue
                    lv, lf, lt = G.leaf_shape(1.25, 0.2, 2, 0.2, 0.1)
                    G.put(name, VEG, G.oriented(lv, top + dv * 0.75, (dv + face * 0.35).normalized(), (0, 0, 1)), lf, np.array([np.append(mix(lin("#e0489a"), lin("#ffc2e6"), t), 0.4 * t) for t in lt]), np.tile(dv[:], (len(lv), 1)))
                else:
                    G.tube(name, VEG, [top + dv * 0.8, top + dv * 1.35, top + dv * (1.7 + 0.25 * (k % 3))], [0.09, 0.055, 0.012], mix(lin("#8a3f6b"), lin("#f0d08a"), 0.35 + 0.3 * (k % 2)), 4, k)
    hx, hy = P.HEART
    hz = P.bough_at(hy).z
    ORIGIN["INT_Coeur_Epines"] = (hx, hy, hz)
    G.blob("INT_Coeur_Epines", GLOW, (hx, hy, hz + 0.75), (0.55, 0.55, 0.65), 4, lin("#ff5fae"), lin("#ffc0e4"), 2, 0.12, soft=True, ao=0.8)
    for k in range(7):
        a = math.tau * k / 7
        G.tube("INT_Coeur_Epines", BARK, G.curve([(hx + math.cos(a) * 1.0, hy + math.sin(a) * 1.0, hz - 0.1), (hx + math.cos(a) * 0.85, hy + math.sin(a) * 0.85, hz + 0.6), (hx + math.cos(a + 0.7) * 0.42, hy + math.sin(a + 0.7) * 0.42, hz + 1.35)], 4),
               [0.16, 0.16, 0.15, 0.14, 0.13, 0.11, 0.09, 0.06, 0.02], lin("#7a4a5e"), 6, k)
    g = P.bough_at(P.THORN_GATE)
    for name, blossom in (("INT_Porte_Epines", False), ("INT_Porte_Fleurs", True)):
        ORIGIN[name] = g[:]
        for k in range(3 if blossom else 9):
            if blossom:
                pts = [(g.x - 3.0 - 0.2 * k, g.y + 0.2 * k, g.z - 1.0), (g.x - 2.7, g.y + 0.15 * k, g.z + 2.4), (g.x, g.y + 0.1, g.z + 4.3 + 0.2 * k), (g.x + 2.7, g.y - 0.15 * k, g.z + 2.4), (g.x + 3.0 + 0.2 * k, g.y, g.z - 1.0)]
            else:
                s = -1 if k % 2 else 1
                pts = [(g.x - s * 3.0, g.y + 0.15 * (k % 3), g.z - 0.6 + 0.1 * k), (g.x - s * 1.2, g.y - 0.2, g.z + 0.6 + 0.22 * k), (g.x + s * 1.2, g.y + 0.2, g.z + 0.3 + 0.2 * k), (g.x + s * 3.0, g.y, g.z + 1.3 + 0.12 * k)]
            path = G.curve(pts, 5)
            G.tube(name, BARK, path, [0.2 if not blossom else 0.26] * len(path), lin("#6b4256") if not blossom else D.BROWN_LIT, 7, k, moss=None if not blossom else D.MOSS)
            for j in range(1, len(path) - 1):
                a = j * 2.4 + k
                d = Vector((0.3 * math.cos(a), math.cos(a), math.sin(a)))
                if not blossom:
                    G.tube(name, BARK, [path[j] + d * 0.12, path[j] + d * 0.5], [0.075, 0.012], lin("#e6c088"), 4, j)
                elif j % 2:
                    G.flower(name, path[j] + d * 0.2, 0.42, j + k, D.PETALS[(j + k) % 2], lin("#ffd34d"), 6, 0.0, tilt=(d.x, -0.8, d.z + 0.3))
    for i in range(6):                                        # une épine-projectile (réutilisée par le jeu)
        a = math.tau * i / 6
        ORIGIN["INT_Epine"] = (40, 70, 0)
        G.tube("INT_Epine", VEG, [Vector((40.55 - 0.03 * i, 70 + math.cos(a) * 0.1, math.sin(a) * 0.1)), Vector((39.75, 70 + math.cos(a) * 0.05, math.sin(a) * 0.05)), Vector((39.3, 70, 0))], [0.09, 0.07, 0.01], lin("#f2c27a"), 5, i)


def zone4():
    x, y, r = P.LOTUS
    z = P.Z_D + 0.05
    ORIGIN["INT_Lotus"] = (x, y, z)
    D.lily("INT_Lotus", (x, y, z), r, 1, lin("#4fb56a"))
    G.blob("INT_Lotus", VEG, (x, y, z - 0.75), (r * 0.72, r * 0.72, 0.6), 4, lin("#2f7d4f"), None, 3, 0.08, soft=True)
    for layer, (n, ln, el, col) in enumerate(((14, 2.1, 0.55, lin("#ff9ec4")), (14, 1.5, 0.95, lin("#ffd9ea")))):
        lv, lf, lt = G.leaf_shape(ln, 0.95 - 0.2 * layer, 4, 0.35, 0.0)
        for i in range(n):
            a = math.tau * (i + 0.5 * layer) / n
            d = Vector((math.cos(a), math.sin(a), 0))
            low = 0.55 if d.y < -0.3 else 1.0                 # devant (côté caméra) : pétales couchés, personne n'est caché
            e = el * low
            base = Vector((x, y, z)) + d * (r * 0.94 - 0.12 * layer)
            c = np.array([np.append(mix(col * 0.75 + lin("#4fb56a") * 0.25, col, min(1, 1.5 * t)), 0.1 * t) for t in lt])
            G.put("INT_Lotus", VEG, G.oriented(lv * (0.75 if low < 1 else 1), base, d * math.cos(e) + Vector((0, 0, math.sin(e))), Vector((0, 0, math.cos(e))) - d * math.sin(e)), lf, c, np.tile((-d * 0.5 + Vector((0, 0, 1)))[:], (len(lv), 1)))
    disc_collider("Lotus", (x, y, z + 0.06), r * 0.96, 0.5, 28)
    # étage 1 : racines nouées en travers du puits (le jeu les pose à la bonne hauteur ; ici centrées sur z = 0)
    for k in range(6):
        a = math.tau * k / 6 + 0.3
        n = f"INT_Noeud_Racine_{k + 1}"
        ORIGIN[n] = (x + math.cos(a) * 8, y + math.sin(a) * 8, 0)
        d, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        path = G.curve([Vector((x, y, 0.8)) + d * 8.8, Vector((x, y, 1.0)) + d * 5.5 + s * 0.9, Vector((x, y, 0.35)) + d * 2.6 - s * 0.6, Vector((x, y, 0.1)) + d * 0.6], 5)
        G.tube(n, BARK, path, [0.27 - 0.13 * i / len(path) for i in range(len(path))], D.BROWN_LIT, 9, k, flute=0.14, moss=D.MOSS, moss_at=0.3)
    ORIGIN["INT_Noeud_Coeur"] = (x, y, 0)
    G.blob("INT_Noeud_Coeur", BARK, (x, y, 0.1), (1.35, 1.35, 1.0), 3, D.BROWN_LIT, D.MOSS, 3, 0.35)
    for k in range(4):
        a = math.tau * k / 4 - 0.8
        G.tube("INT_Noeud_Coeur", GLOW, G.curve([(x + math.cos(a) * 0.5, y + math.sin(a) * 0.5, 0.95), (x + math.cos(a) * 1.15, y + math.sin(a) * 1.15, 0.45), (x + math.cos(a + 0.3) * 1.42, y + math.sin(a + 0.3) * 1.42, -0.1)], 3), [0.03, 0.05, 0.07, 0.07, 0.06, 0.04, 0.02], D.POWER["Caleo"], 5, k, soft=True)
    # étage 3 : deux lianes-amarres, bulbe à tirer à la langue
    for side, s in (("Ouest", -1), ("Est", 1)):
        n = f"INT_Amarre_{side}"
        ORIGIN[n] = (x + s * 5.2, y, 0)
        path = G.curve([(x + s * 9.4, y + 2.2, 5.6), (x + s * 7.6, y + 1.2, 3.4), (x + s * 6.0, y + 0.3, 1.9), (x + s * 5.2, y, 1.25)], 5)
        G.tube(n, BARK, path, [0.34 - 0.012 * i for i in range(len(path))], lin("#7d5a8a"), 8, s, flute=0.12)
        G.blob(n, GLOW, (x + s * 5.2, y, 1.15), (0.5, 0.5, 0.6), 2, D.POWER["Caleane"], lin("#ecd0ff"), 2, 0.1, soft=True, ao=0.85)
    for k in range(3):                                         # étage 4 : branches mortes qui tombent
        n = f"INT_Branche_{k + 1}"
        ORIGIN[n] = (x, y, 0)
        a = 0.5 + k * 1.1
        d = Vector((math.cos(a), math.sin(a), 0))
        path = [Vector((x, y, 0)) + d * (-2.4 + 4.8 * i / 7) + Vector((0, 0, 0.15 * math.sin(i * 1.3))) for i in range(8)]
        G.tube(n, BARK, path, [0.5, 0.55, 0.52, 0.5, 0.46, 0.42, 0.36, 0.26], lin("#8d8478"), 9, k, flute=0.12)
        for j in (2, 4, 6):
            e = Vector((-d.y, d.x, 0.35)) * (1 if j % 4 else -1)
            G.tube(n, BARK, [path[j], path[j] + e * 0.9, path[j] + e * 1.5], [0.2, 0.13, 0.03], lin("#8d8478"), 6, j)


def seed_of_light():
    """Graine de lumière au cœur de l'arène : les quatre s'y réunissent et fusionnent ; elle s'ouvre à la naissance."""
    x, y, z = P.ARENA[0], P.ARENA[1], P.Z_CROWN
    ORIGIN["INT_Graine"] = ORIGIN["INT_Graine_Coeur"] = (x, y, z)
    G.blob("INT_Graine_Coeur", GLOW, (x, y, z + 1.05), (0.62, 0.62, 0.95), 4, lin("#ffe7a0"), lin("#fff8dc"), 3, 0.05, soft=True, ao=0.95)
    for layer, (n, ln, w, el, a, b) in enumerate(((9, 2.0, 0.62, 0.35, "#3f9a63", "#a8dc7a"), (7, 2.1, 0.7, 0.95, "#f08a4a", "#ffd9a0"), (6, 2.0, 0.6, 1.2, "#ffc24a", "#fff0c0"))):
        lv, lf, lt = G.leaf_shape(ln, w, 6, 0.35, -0.25 if layer else 0.15)
        for i in range(n):
            t = math.tau * (i + 0.4 * layer) / n
            d = Vector((math.cos(t) * math.cos(el), math.sin(t) * math.cos(el), math.sin(el)))
            c = np.array([np.append(np.clip(mix(lin(a), lin(b), k), 0, 1), 0.12 * k) for k in lt])
            base = (x + math.cos(t) * 0.45, y + math.sin(t) * 0.45, z + 0.02)
            G.put("INT_Graine", VEG, G.oriented(lv, base, d, (0, 0, 1)), lf, c, np.tile((-d.x * 0.4, -d.y * 0.4, 0.9), (len(lv), 1)))


def zone5():
    seed_of_light()
    cols = [lin(h) for h in ("#ff8a2a", "#ffd23f", "#5fdc4a", "#3fd6ff", "#6a7bff", "#c65cff")]
    for i in range(6):
        x, y = P.crown_flower(i)
        z = P.Z_CROWN
        for name, k in ((f"INT_Couronne_Bouton_{i + 1}", 0.05), (f"INT_Couronne_Fleur_{i + 1}", 0.95)):
            ORIGIN[name] = (x, y, z)
            c = Vector((P.ARENA[0] - x, P.ARENA[1] - y, 0)).normalized()
            stem = G.curve([(x, y, z - 0.3), (x - c.x * 0.5, y - c.y * 0.5, z + 1.2), (x + c.x * 0.2, y + c.y * 0.2, z + 2.3)], 4)
            G.tube(name, VEG, stem, [0.3 - 0.015 * j for j in range(len(stem))], lin("#4f9a4a"), 8, i, soft=True, tip=False)
            for q in range(4):
                a = math.tau * q / 4 + i
                lv, lf, lt = G.leaf_shape(1.7, 0.4, 4, 0.3, 0.45)
                G.put(name, VEG, G.oriented(lv, (x, y, z), (math.cos(a), math.sin(a), 0.7), (0, 0, 1)), lf, np.array([np.append(mix(lin("#1f6a3f"), lin("#7fd05a"), t), 0.3 * t) for t in lt]), np.tile((0, 0, 1), (len(lv), 1)))
            G.flower(name, stem[-1], 1.35 if k > 0.5 else 1.1, i, cols[i] if k > 0.5 else cols[i] * 0.5 + lin("#3f7d4a") * 0.4, lin("#fff2b8"), 8, 0.0, tilt=(c.x * 0.7, c.y * 0.7 - 0.4, 0.8), layers=2, mat=GLOW if k > 0.5 else VEG, open_k=k)


def build_all():
    for f in (zone1, zone2, zone3, zone4, zone5):
        f()


def empties(coll):
    def pt(name, p):
        e = bpy.data.objects.new("PT_" + name, None)
        e.location = p
        e.empty_display_size = 0.4
        coll.objects.link(e)
    zs = {1: P.Z_A, 2: P.Z_B, 3: P.Z_C, 4: P.Z_D, 5: P.Z_CROWN}
    for z, pts in P.SPAWN.items():
        for i, p in enumerate(pts):
            pt(f"Depart_{z}_{i + 1}", (*p, zs[z] + 0.05))
    for i, y in enumerate(P.SHELTERS):
        pt(f"Abri_{i + 1}", P.bough_at(y))
    for y in range(61, 107, 3):
        pt(f"Branche_{y:03d}", P.bough_at(y))

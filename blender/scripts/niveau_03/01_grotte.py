"""Étape 01 (niveau 3) — la grotte : corniches et falaises, parois de colonnes basaltiques, sentier obscur,
plateau final, arche et stalactites, abîme lumineux (eau, brume), piliers et cristaux de fond, cascades
souterraines, éclairage d'appoint par salle. Relançable : supprime puis recrée les sous-collections GRO_*."""
import importlib
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l3base  # noqa: E402

importlib.reload(l3base)
B = l3base
L, A, P = B.L, B.A, B.P
bpy, Vector = B.bpy, B.Vector

TAG = "GRO"
FLOOR_MATS = ("M_Sol_Grotte", "M_Roche")
NO_DRESS = {"Z2_Corniche_Haute": [(-9, 71, 9, 73)], "Z2_Corniche_Basse": [(-7, 72, 7, 73)]}   # rectangles sans colonnes
NICHE_GAP = 2.4


def C(cat):
    return B.coll(cat, TAG)


def mats(names):
    return [L.M(n) for n in names]


def floors():
    defs = []
    for i, (name, (outline, z)) in enumerate(B.FLOORS.items()):
        A.island(name, L.resample(outline, 1.2), z, B.Z_DEEP, C("CAVE_FLOORS"), materials=mats(FLOOR_MATS), lip=0.22,
                 lip_out=0.12, taper=0.08, seed=30 + i, props={"collider": "mesh", "walkable": 1, "role": "sol de la grotte"})
        defs.append((name, outline, z))
    pts2 = [(x, y) for x, y, _z in B.DARK_PATH]
    zf = L.path_z(B.DARK_PATH)
    A.island("Z2_Sentier_Obscur", L.band(pts2, 2.6), zf, B.Z_DEEP, C("CAVE_FLOORS"), materials=mats(FLOOR_MATS), lip=0.18,
             lip_out=0.1, taper=0.05, seed=77, props={"collider": "mesh", "walkable": 1,
                                                       "role": "sentier étroit dans le noir, jalonné de cristaux-guides"})
    x, y, r, z = B.PLATEAU
    A.island("Z5_Plateau", L.blob(x, y, r, r, n=40, amp=0.03, seed=5), z + 0.03, B.Z_DEEP, C("FINAL_AREA"),
             materials=mats(("M_Dalle", "M_Roche")), lip=0.15, lip_out=0.1, taper=0.1, seed=91,
             props={"collider": "mesh", "walkable": 1, "role": "plateau de la fusion de lumière"})
    defs.append(("Z5_Plateau", L.blob(x, y, r, r, n=40, amp=0.0), z))
    return defs


def dress(defs):
    """Colonnes basaltiques : hautes sur les côtés (parois de la grotte), basses le long des gouffres."""
    rng = random.Random(4242)
    count = 0
    for name, outline, z in defs:
        poly = L.ccw(L.resample(outline, 2.0))
        for (x, y), n in zip(poly, L.vertex_normals(poly)):
            if any(x0 <= x <= x1 and y0 <= y <= y1 for x0, y0, x1, y1 in NO_DRESS.get(name, ())) or rng.random() < 0.12:
                continue
            side = abs(n.x) > 0.6 and name != "Z5_Plateau"
            if side and name == "Z3_Caverne" and any(abs(y - ny) < NICHE_GAP and (x > 0) == (nx > 0) for nx, ny in B.NICHES.values()):
                continue
            r_idx = rng.choice((1, 2)) if side else rng.choice((0, 1))
            radius = A.COL_RADII[r_idx]
            top = z + (rng.uniform(2.5, 7.5) if side else -rng.uniform(0.35, 1.3))
            me, h = A.column_for(top - B.Z_DEEP + 2.0, r_idx, rng.randint(0, 1))
            count += 1
            A.instance(f"GRO_Colonne_{count:04d}", me, C("CAVE_WALLS"), (x + n.x * radius * 0.6, y + n.y * radius * 0.6, top - h),
                       rng.uniform(0, math.tau), tilt=(rng.uniform(-0.03, 0.03), rng.uniform(-0.03, 0.03)),
                       props={"collider": "convex" if side else "none", "role": "paroi" if side else "falaise"})
    return count


def arch_and_stalactites():
    rng = random.Random(8)
    y = B.STALACTITE[1]
    mb = L.MeshBuilder()
    A.tube(mb, [(-17, y, 18.5), (-8, y + 0.6, 20.5), (0, y, 21.2), (8, y - 0.5, 20.4), (17, y, 18.8)], [3.0, 2.4, 2.2, 2.4, 3.0], 9, 0)
    for k in range(9):
        A.blob_sphere(mb, (rng.uniform(-15, 15), y + rng.uniform(-1.5, 1.5), rng.uniform(19.5, 22.5)), rng.uniform(1.4, 2.6), 0, rng, jitter=0.2)
    for x in (-15.5, 15.5):
        A.tube(mb, [(x, y, B.Z_DEEP), (x * 1.02, y, 0), (x, y, 19)], [3.4, 3.0, 3.2], 9, 0)
    L.mesh_object("Z2_Arche_Rocheuse", mb, mats(("M_Roche",)), C("STALACTITES"), (0, y, 19),
                  props={"collider": "none", "camera_fade": 1, "role": "arche naturelle au-dessus du gouffre ; porte la stalactite d'accroche"})
    deco = L.MeshBuilder()
    for k in range(14):
        x = rng.uniform(-14, 14)
        if abs(x) < 2.5:
            continue
        deco.add(B.stalactite_builder((x, y + rng.uniform(-1.6, 1.6), rng.uniform(18.0, 19.5)), rng.uniform(2.0, 5.5), rng.uniform(0.4, 0.9), 600 + k))
    for (y0, y1), zc in (((14.0, 21.0), 16.0), ((150.0, 164.0), 19.0)):
        for k in range(10):
            deco.add(B.stalactite_builder((rng.uniform(-14, 14), rng.uniform(y0 - 2, y1 + 2), zc + rng.uniform(0, 3)),
                                          rng.uniform(2.5, 6.0), rng.uniform(0.5, 1.1), 700 + int(y0) + k))
    L.mesh_object("GRO_Stalactites", deco, mats(("M_Stalactite",)), C("STALACTITES"), (0, 90, 14), props={"collider": "none", "camera_fade": 1})
    for i, (y0, y1, z) in enumerate(((14.0, 21.0, 17.0), (150.0, 164.0, 20.5))):
        beam = L.MeshBuilder()
        yc = (y0 + y1) / 2
        A.tube(beam, [(-18, yc, z - 1), (0, yc + 0.8, z + 1.2), (18, yc, z - 0.8)], [2.6, 2.0, 2.6], 9, 0)
        L.mesh_object(f"GRO_Arche_{i + 1:02d}", beam, mats(("M_Roche",)), C("STALACTITES"), (0, yc, z), props={"collider": "none", "camera_fade": 1})


def abyss():
    c = C("ENVIRONMENT")
    mb = P.water_poly_builder(L.rrect(-80, -40, 80, 240, r=20, amp=0, step=20), B.Z_ABYSS, step=16, inner=14, amp=0.15, seed=3, uv_scale=0.04)
    L.mesh_object("ENV_Eau_Abysse", mb, [L.M("M_Eau_Abysse")], c, (0, 100, B.Z_ABYSS), props={"collider": "none", "role": "fond lumineux de l'abîme"})
    for i, z in enumerate((-24.0, -13.0)):
        mb = P.water_poly_builder(L.rrect(-70, -30, 70, 230, r=20, amp=0, step=20), z, step=18, inner=16, amp=0.0, seed=9 + i, uv_scale=0.05)
        L.mesh_object(f"ENV_Brume_{i + 1:02d}", mb, [L.M("M_Brume_Grotte")], c, (0, 100, z), props={"collider": "none"})


def background():
    rng = random.Random(21)
    c, cc = C("ENVIRONMENT"), C("CRYSTALS")
    placed, count = [], 0
    for _ in range(500):
        if len(placed) >= 46:
            break
        x, y = rng.uniform(-60, 60), rng.uniform(-30, 225)
        if abs(x) < 19 or any(math.hypot(x - a, y - b) < 9 for a, b in placed):
            continue
        placed.append((x, y))
        top = rng.uniform(-6, 22)
        for k in range(rng.randint(2, 4)):
            r_idx = rng.choice((1, 2))
            me, h = A.column_for(top - B.Z_DEEP + 4, r_idx, rng.randint(0, 1))
            count += 1
            A.instance(f"ENV_Pilier_{count:03d}", me, c, (x + rng.uniform(-2.5, 2.5), y + rng.uniform(-2.5, 2.5), top - h - rng.uniform(0, 4)),
                       rng.uniform(0, math.tau), props={"collider": "none"})
    lights = []
    groups = {n: L.MeshBuilder() for n in B.COLORS}
    for i, (x, y) in enumerate(placed):
        color = rng.choice(list(B.COLORS))
        z = rng.uniform(-28, 18)
        groups[color].add(B.crystal_builder((x, y, z), rng.randint(4, 7), rng.uniform(2.5, 5.0), 900 + i))
        if i % 4 == 0:
            lights.append(((x, y, z + 2.0), color))
    for k in range(70):
        x, y = rng.uniform(-60, 60), rng.uniform(-30, 225)
        if abs(x) < 14:
            continue
        groups[rng.choice(list(B.COLORS))].add(B.crystal_builder((x, y, B.Z_ABYSS - 0.3), rng.randint(2, 5), rng.uniform(1.0, 2.5), 1200 + k))
    for color, mb in groups.items():
        L.mesh_object(f"ENV_Cristaux_Fond_{color}", mb, [L.M(f"M_Cristal_{color}")], cc, (0, 100, 0), props={"collider": "none"})
    for i, (p, color) in enumerate(lights):
        data = bpy.data.lights.new(f"LIGHT_Fond_{i + 1:02d}", "POINT")
        data.energy, data.color, data.shadow_soft_size = 2500.0, L.srgb(B.COLORS[color]), 2.0
        L.new_object(f"LIGHT_Fond_{i + 1:02d}", data, C("LIGHTING"), p)
    return count


def waterfalls():
    c = C("WATERFALLS")
    for i, (a, b, d, top) in enumerate((((-15.5, 28.0), (-15.5, 33.0), (1, 0), 9.0), ((16.0, 94.0), (16.0, 99.0), (-1, 0), 12.0),
                                         ((-14.5, 185.0), (-14.5, 190.0), (1, 0), 11.0), ((14.5, 192.0), (14.5, 197.0), (-1, 0), 10.0))):
        mb = P.waterfall_builder((a[0], a[1], top), (b[0], b[1], top), d, B.Z_ABYSS, curl=1.2, spread=0.25, thickness=0.6, seed=40 + i)
        L.mesh_object(f"ENV_Cascade_{i + 1:02d}", mb, [L.M("M_Cascade")], c, (a[0], a[1], top), props={"collider": "none"})
        bottom = (a[0] + d[0] * 2.0, (a[1] + b[1]) / 2, B.Z_ABYSS + 0.5)
        mb = P.mist_builder(bottom, 3.0, 6, 50 + i, size=(2.0, 4.0))
        L.mesh_object(f"ENV_Cascade_{i + 1:02d}_Brume", mb, [L.M("M_Brume_Grotte")], c, bottom, props={"collider": "none"})
        holder = L.MeshBuilder()
        A.tube(holder, [(a[0] - d[0] * 2.5, (a[1] + b[1]) / 2, B.Z_DEEP), (a[0] - d[0] * 2.0, (a[1] + b[1]) / 2, top + 1.5)], [3.2, 2.6], 8, 0)
        L.mesh_object(f"ENV_Cascade_{i + 1:02d}_Roche", holder, [L.M("M_Roche")], c, (a[0], a[1], top), props={"collider": "none"})


def room_lights():
    c = C("LIGHTING")
    for name, (x, y, z), size, energy, hx in (("Z1", (0, 18, 14), 26, 16000, "#9C8CFF"), ("Z2", (0, 66, 17), 26, 15000, "#7FA8FF"),
                                             ("Z2_Sentier", (1, 97, 15), 18, 6000, "#6F86FF"), ("Z3", (0, 129, 16), 26, 9000, "#5C6DD6"),
                                             ("Z4", (0, 157, 16), 26, 15000, "#7FD6FF"), ("Z5", (0, 190, 18), 28, 18000, "#FFE2C4")):
        data = bpy.data.lights.new(f"LIGHT_Appoint_{name}", "AREA")
        data.energy, data.color, data.size, data.use_shadow = energy, L.srgb(hx), size, False
        L.new_object(f"LIGHT_Appoint_{name}", data, c, (x, y, z), props={"role": "appoint doux : lisibilité du jeu dans le noir"})


def main():
    L.reset_tag(TAG)
    defs = floors()
    cols = dress(defs)
    arch_and_stalactites()
    abyss()
    pillars = background()
    waterfalls()
    room_lights()
    L.save()
    return {"colonnes": cols, "piliers": pillars,
            "objets": sum(len(c.all_objects) for c in bpy.data.collections if c.name.startswith(TAG + "_"))}


RESULT = main()

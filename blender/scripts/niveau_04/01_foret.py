"""Étape 01 (niveau 4) — la forêt : arbres géants jouables et planchers, souche finale, branche-passerelle,
pont suspendu, mer de nuages, forêt de fond, îlots et cascades lointains, soleil, rayons, lianes et végétation.
Relançable : supprime puis recrée les sous-collections FOR_*."""
import importlib
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l4base  # noqa: E402

importlib.reload(l4base)
B = l4base
L, A, P = B.L, B.A, B.P
bpy, Vector = B.bpy, B.Vector

TAG = "FOR"
OPENINGS = {"T1": [(90, 20), (270, 28)], "T2": [(273, 22), (66, 22)], "T3": [(265, 32), (100, 18)],
            "T4": [(276, 18), (65, 22)], "T5": [(270, 22), (84, 18)]}
TREE_MATS = ("M_Ecorce", "M_Mousse")
CROWN_MATS = ("M_Feuillage_A", "M_Feuillage_B", "M_Feuillage_C")
LIGHT_DIR = Vector((0.35, -0.9, -0.24)).normalized()


def mats(names):
    return [L.M(n) for n in names]


def obj(name, mb, materials, cat, pivot, props=None):
    p = {"collider": "none"}
    p.update(props or {})
    return L.mesh_object(name, mb, mats(materials), B.coll(cat, TAG), pivot, props=p)


def gameplay_tree(name, x, y, r, z_deck, r_out, seed):
    rng = random.Random(seed)
    z_top = z_deck + 24.0
    obj(f"ARB_{name}_Tronc", B.trunk_builder(x, y, r, z_deck, z_top, seed), TREE_MATS, "TREE_TRUNKS", (x, y, z_deck),
        {"collider": "mesh", "role": f"tronc de l'arbre géant {name}"})
    branches, crowns = L.MeshBuilder(), L.MeshBuilder()
    for k in range(6):
        ang = math.radians(rng.choice((10, 35, 60, 120, 145, 170)) + rng.uniform(-12, 12))
        high = k < 4
        z0 = z_deck + (rng.uniform(18, 25) if high else rng.uniform(-12, -4))
        d = Vector((math.cos(ang), math.sin(ang), 0.0))
        start = Vector((x, y, z0)) + d * r * 0.8
        mb, tip = B.branch_builder(start, d, rng.uniform(11, 18), rng.uniform(1.0, 1.5), rng.uniform(4, 8), seed + k)
        branches.add(mb)
        if high:
            crowns.add(B.crown_builder(tip + Vector((0, 0, 1.5)), rng.uniform(6.5, 9.0), seed * 7 + k, blobs=9))
    crowns.add(B.crown_builder((x, y, z_top + 4.0), 12.0, seed * 3, blobs=13))
    obj(f"ARB_{name}_Branches", branches, TREE_MATS, "TREE_BRANCHES", (x, y, z_deck), {"collider": "mesh"})
    obj(f"ARB_{name}_Houppier", crowns, CROWN_MATS, "LEAVES", (x, y, z_top),
        {"collider": "none", "camera_fade": 1, "role": "houppier : s'estompe quand il passe entre la caméra et les joueurs"})
    obj(f"{name}_Plancher", B.deck_builder(x, y, r + 0.25, r_out, z_deck, seed, OPENINGS[name]),
        ("M_Bois", "M_Bois_Sombre", "M_Corde"), "WOODEN_STRUCTURES", (x, y, z_deck),
        {"collider": "mesh", "walkable": 1, "role": f"plancher autour de l'arbre {name}"})
    vines = L.MeshBuilder()
    for k in range(10):
        a = rng.uniform(0, math.tau)
        vines.add(A.vine_builder((x + r_out * 0.97 * math.cos(a), y + r_out * 0.97 * math.sin(a), z_deck - 0.2),
                                 rng.uniform(3.0, 9.0), seed + 50 + k))
    obj(f"{name}_Lianes", vines, ("M_Feuillage_A",), "VINES", (x, y, z_deck))
    for k in range(9):
        a = math.radians(rng.uniform(0, 360))
        if any(abs((math.degrees(a) - o + 180) % 360 - 180) < w + 8 for o, w in OPENINGS[name]):
            continue
        rr = r_out - rng.uniform(0.8, 1.6)
        me = A.fern_mesh(rng.randint(0, 2)) if k % 2 else A.bush_mesh(rng.randint(0, 2))
        A.instance(f"{name}_Vegetation_{k + 1:02d}", me, B.coll("LEAVES", TAG),
                   (x + rr * math.cos(a), y + rr * math.sin(a), z_deck), rng.uniform(0, math.tau), props={"collider": "none"})


def final_stump():
    x, y, r, z = B.FINAL
    rng = random.Random(77)
    mb = L.MeshBuilder()
    sides, rows = 24, 16
    grid = []
    for i in range(rows + 1):
        t = i / rows
        zz = -45.0 + (z - 0.25 + 45.0) * t
        rz = r * (1.0 + 0.55 * max(0.0, 0.3 - t) / 0.3)
        grid.append([mb.vert((x + rz * math.cos(a) * (1 + 0.07 * math.sin(7 * a + i)), y + rz * math.sin(a) * (1 + 0.07 * math.sin(7 * a + i)), zz))
                     for a in (math.tau * k / sides for k in range(sides))])
    for i in range(rows):
        for k in range(sides):
            mb.face((grid[i][k], grid[i][(k + 1) % sides], grid[i + 1][(k + 1) % sides], grid[i + 1][k]), 0)
    radii = [r * f for f in (1.0, 0.97, 0.82, 0.68, 0.55, 0.42, 0.3, 0.18, 0.07)]
    rings = [[mb.vert((x + rr * math.cos(a), y + rr * math.sin(a), z + (0.0 if j else -0.25) + rng.uniform(-0.02, 0.02)))
              for a in (math.tau * k / sides for k in range(sides))] for j, rr in enumerate(radii)]
    for k in range(sides):
        k1 = (k + 1) % sides
        mb.face((grid[-1][k], grid[-1][k1], rings[0][k1], rings[0][k]), 0)
    for j in range(len(rings) - 1):
        for k in range(sides):
            k1 = (k + 1) % sides
            mb.face((rings[j][k], rings[j][k1], rings[j + 1][k1], rings[j + 1][k]), 1 + (j % 2))
    c = mb.vert((x, y, z + 0.02))
    for k in range(sides):
        mb.face((rings[-1][k], rings[-1][(k + 1) % sides], c), 2)
    obj("Z5_Souche_Monumentale", mb, ("M_Ecorce", "M_Souche", "M_Cernes"), "FINAL_AREA", (x, y, z),
        {"collider": "mesh", "walkable": 1, "role": "plateau circulaire au sommet de l'arbre monumental (cernes)"})
    roots = L.MeshBuilder()
    for k in range(5):
        a = math.tau * k / 5 + 0.3
        d = Vector((math.cos(a), math.sin(a), 0.0))
        mb2, tip = B.branch_builder(Vector((x, y, z - 6)) + d * r * 0.9, d, 16, 2.0, 7, 90 + k)
        roots.add(mb2)
        roots.add(B.crown_builder(tip + Vector((0, 0, 2)), 5.5, 300 + k))
    obj("Z5_Branches_Souche", roots, ("M_Ecorce", "M_Feuillage_A", "M_Feuillage_B", "M_Feuillage_C"), "TREE_BRANCHES",
        (x, y, z - 6), {"collider": "mesh", "camera_fade": 1})
    for k in range(14):
        a = math.tau * k / 14 + rng.uniform(-0.1, 0.1)
        if abs((math.degrees(a) - 255 + 180) % 360 - 180) < 22:
            continue
        A.instance(f"Z5_Buisson_Bord_{k + 1:02d}", A.bush_mesh(k % 3), B.coll("LEAVES", TAG),
                   (x + (r - 0.9) * math.cos(a), y + (r - 0.9) * math.sin(a), z), rng.uniform(0, math.tau), props={"collider": "none"})


def links():
    obj("Z5_Branche_Passerelle", B.walkway_builder(B.RAMP_T5_FINAL), ("M_Ecorce", "M_Mousse"), "TREE_BRANCHES",
        B.RAMP_T5_FINAL[0], {"collider": "mesh", "walkable": 1, "role": "branche-passerelle vers le sommet"})
    a, b = B.BRIDGE_T3_T4
    mb, ms = P.plank_bridge(a, b, 3.2, 0.7, 34)
    L.mesh_object("Z3_Pont_Suspendu", mb, ms, B.coll("ROPE_BRIDGES", TAG), a,
                  props={"collider": "mesh", "walkable": 1, "role": "pont suspendu entre les salles 3 et 4"})


def clouds():
    rng = random.Random(5)
    rows = {}
    for gx in range(-160, 170, 26):
        for gy in range(-120, 340, 26):
            x, y = gx + rng.uniform(-9, 9), gy + rng.uniform(-9, 9)
            row = rows.setdefault(gy // 104, L.MeshBuilder())
            row.add(B.cloud_builder((x, y, rng.uniform(6, B.Z_CLOUDS)), rng.uniform(8, 14), rng.randint(0, 9999), blobs=5))
    for k, mb in sorted(rows.items()):
        obj(f"NUA_Mer_De_Nuages_{len([1 for j in rows if j <= k]):02d}", mb, ("M_Nuage",), "CLOUDS", (0, 110, B.Z_CLOUDS))
    far = L.MeshBuilder()
    for k in range(10):
        a = math.radians(rng.uniform(40, 140))
        d = rng.uniform(380, 520)
        far.add(B.cloud_builder((d * math.cos(a), 110 + d * math.sin(a), rng.uniform(40, 90)), rng.uniform(25, 40), 700 + k))
    obj("NUA_Nuages_Lointains", far, ("M_Nuage",), "CLOUDS", (0, 500, 60))
    for i, z in enumerate((22.0, 26.0)):
        mb = P.water_poly_builder(L.rrect(-220, -160, 220, 420, r=40, amp=0, step=30), z, step=26, inner=24, amp=0.0, seed=9 + i, uv_scale=0.05)
        obj(f"NUA_Brume_{i + 1:02d}", mb, ("M_Brume_Vallee",), "CLOUDS", (0, 110, z))


def background():
    rng = random.Random(11)
    variants = []
    for v in range(4):
        h = 55 + v * 9
        mb = B.trunk_builder(0, 0, 4 + v * 0.6, 20, h, 400 + v)
        for k in range(4):
            a = math.tau * k / 4 + v
            d = Vector((math.cos(a), math.sin(a), 0))
            br, tip = B.branch_builder(Vector((0, 0, h - 16 + k * 2)) + d * 3, d, 13, 1.2, 6, 410 + k + v)
            mb.add(br)
            mb.add(B.crown_builder(tip + Vector((0, 0, 1.5)), 9.0, 420 + k + v, blobs=9), mat_map={0: 2, 1: 3, 2: 4})
        mb.add(B.crown_builder((0, 0, h + 4), 13, 430 + v, blobs=13), mat_map={0: 2, 1: 3, 2: 4})
        variants.append(A.asset(f"MSH_Arbre_Geant_{v}", lambda mb=mb: (mb, mats(("M_Ecorce", "M_Mousse", "M_Feuillage_A", "M_Feuillage_B", "M_Feuillage_Automne")))))
    placed = []
    for _ in range(400):
        if len(placed) >= 38:
            break
        x, y = rng.uniform(-150, 150), rng.uniform(-110, 330)
        if abs(x) < 34 and -25 < y < 215:
            continue
        if any(math.hypot(x - a, y - b) < 28 for a, b in placed):
            continue
        placed.append((x, y))
        A.instance(f"FOR_Arbre_Geant_{len(placed):02d}", rng.choice(variants), B.coll("GIANT_TREES", TAG),
                   (x, y, rng.uniform(-38, -12)), rng.uniform(0, math.tau), props={"collider": "none", "role": "forêt de fond"})
    for i, (x, y, zt, r) in enumerate(((-110, 265, 32, 14), (125, 235, 26, 12), (-95, 95, 22, 10), (135, 60, 30, 11))):
        A.island(f"ENV_Ilot_{i + 1:02d}", L.blob(x, y, r, r * 0.85, amp=0.08, seed=60 + i), zt, zt - r * 1.8,
                 B.coll("ENVIRONMENT", TAG), point_bottom=True, taper=0.3, seed=60 + i, props={"collider": "none"})
        out = Vector((x, y - 110, 0)).normalized()
        side = Vector((-out.y, out.x, 0))
        lip = Vector((x, y, zt - 0.2)) + out * r * 0.95
        obj(f"ENV_Ilot_{i + 1:02d}_Cascade", P.waterfall_builder(lip - side * 1.8, lip + side * 1.8, (out.x, out.y), zt - r * 3.5,
                                                                 curl=1.0, spread=0.6, thickness=0.5, seed=80 + i),
            ("M_Cascade",), "ENVIRONMENT", tuple(lip))
        for k in range(3):
            A.instance(f"ENV_Ilot_{i + 1:02d}_Arbre_{k + 1}", A.tree_mesh(k), B.coll("ENVIRONMENT", TAG),
                       (x + rng.uniform(-r, r) * 0.5, y + rng.uniform(-r, r) * 0.5, zt - 0.1), rng.uniform(0, math.tau), props={"collider": "none"})
    sun = L.MeshBuilder()
    A.blob_sphere(sun, tuple(-LIGHT_DIR * 900), 38, 0, rng, jitter=0.0, subdiv=2)
    obj("ENV_Soleil_Couchant", sun, ("M_Soleil",), "ENVIRONMENT", tuple(-LIGHT_DIR * 900))
    rot = (-LIGHT_DIR).to_track_quat("Z", "Y").to_euler()
    for i, (x, y, z) in enumerate(((-12, 30, 28), (10, 70, 30), (-10, 104, 32), (14, 146, 34), (-6, 182, 40))):
        L.mesh_object(f"ENV_Rayon_Soleil_{i + 1:02d}", P.beam_builder(34, 1.4, 3.6).translate((x, y, z)), [L.M("M_Rayon_Lumiere")],
                      B.coll("ENVIRONMENT", TAG), (x, y, z), rot, props={"collider": "none", "role": "rayon de lumière à travers les feuilles"})


def main():
    L.reset_tag(TAG)
    for i, (name, (x, y, r, z, ro)) in enumerate(B.TREES.items()):
        gameplay_tree(name, x, y, r, z, ro, 100 + i * 13)
    final_stump()
    links()
    clouds()
    background()
    L.save()
    return {"objets": sum(len(c.all_objects) for c in bpy.data.collections if c.name.startswith(TAG + "_"))}


RESULT = main()

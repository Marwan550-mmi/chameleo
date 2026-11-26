"""Étape 01 — terrain : îles et falaises du parcours, colonnes de roche, vallée et brume,
montagnes de fond, îlots flottants de décor avec cascades.

Relançable : supprime puis recrée les sous-collections TER_*.
"""
import importlib
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2assets  # noqa: E402
import l2layout  # noqa: E402
import l2props  # noqa: E402
import l2lib  # noqa: E402

for _mod in (l2lib, l2layout, l2assets, l2props):
    importlib.reload(_mod)
L, Y, A, P = l2lib, l2layout, l2assets, l2props

TAG = "TER"


def island_materials(kind):
    if kind == "lit":
        return [L.M("M_Lit_Riviere"), L.M("M_Roche")]
    return [L.M("M_Herbe"), L.M("M_Roche")]


def build_islands():
    coll = L.tagged("TERRAIN", TAG)
    defs = Y.islands()
    for i, d in enumerate(defs):
        A.island(d["name"], d["outline"], d["ztop"], d["zbot"], coll,
                 materials=island_materials(d.get("mats")), lip=d.get("lip", 0.35),
                 lip_out=d.get("lip_out", 0.2), taper=d.get("taper", 0.12),
                 point_bottom=d.get("point", False), seed=17 + i * 7,
                 props={"zone": d["name"][:2], "role": "sol / falaise"})
    return defs


def dress_columns(defs):
    """Habille les bords exposés des îles de colonnes de roche (instances liées)."""
    coll = L.tagged("CLIFFS", TAG)
    rng = random.Random(4242)
    outlines = {d["name"]: L.ccw(L.resample(d["outline"], 1.6)) for d in defs}
    count = 0
    for d in defs:
        if d.get("dress", True) is False:
            continue
        zf = d["ztop"] if callable(d["ztop"]) else (lambda x, y, _z=d["ztop"]: _z)
        poly = L.ccw(L.resample(d["outline"], 2.4))
        others = [p for name, p in outlines.items() if name != d["name"]]
        point = d.get("point", False)
        for (x, y), n in zip(poly, L.vertex_normals(poly)):
            if rng.random() < 0.18:
                continue
            r_idx = rng.choice((0, 1)) if point else rng.choice((1, 1, 2))
            radius = A.COL_RADII[r_idx]
            probe = (x + n.x * (radius + 0.8), y + n.y * (radius + 0.8))
            if any(L.point_in_poly(probe[0], probe[1], o) for o in others):
                continue
            if any(x0 <= x <= x1 and y0 <= y <= y1 for x0, y0, x1, y1 in d.get("dress_skip", ())):
                continue
            top = zf(x, y) - rng.uniform(0.3, 1.3)
            need = (zf(x, y) - d["zbot"]) * rng.uniform(0.45, 0.85) if point else top - d["zbot"] + 2.0
            me, h = A.column_for(need, r_idx, rng.randint(0, 1))
            count += 1
            A.instance(f"{d['name'][:2]}_Colonne_{count:04d}", me, coll,
                       (x + n.x * radius * 0.55, y + n.y * radius * 0.55, top - h), rng.uniform(0, math.tau),
                       tilt=(rng.uniform(-0.04, 0.04), rng.uniform(-0.04, 0.04)),
                       props={"collider": "convex"})
    return count


def build_valley():
    coll = L.tagged("WATER", TAG)
    mb = P.water_poly_builder(L.rrect(-320, -220, 320, 560, r=40, amp=0, step=30), Y.Z_VALLEY,
                              step=24, inner=20, amp=0.25, seed=5, uv_scale=0.05)
    L.mesh_object("Z0_Eau_Vallee", mb, [L.M("M_Eau_Vallee")], coll, (0.0, 120.0, Y.Z_VALLEY),
                  props={"collider": "trigger", "role": "fond du vide (chute = retour au checkpoint)"})
    for i, z in enumerate((-10.0, -6.5)):
        mb = P.water_poly_builder(L.rrect(-260, -160, 260, 480, r=40, amp=0, step=30), z,
                                  step=24, inner=22, amp=0.0, seed=9 + i, uv_scale=0.06)
        L.mesh_object(f"Z0_Brume_Vallee_{i + 1:02d}", mb, [L.M("M_Brume_Vallee")], coll, (0.0, 120.0, z),
                      props={"collider": "none"})


def mountain_builder(base_r, height, seed):
    """Massif low-poly : pic principal facetté + 1 ou 2 pics secondaires, neige au-dessus de mi-hauteur."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    peaks = [(0.0, 0.0, height, base_r)] + [
        (rng.uniform(-0.6, 0.6) * base_r, rng.uniform(-0.6, 0.6) * base_r, height * rng.uniform(0.45, 0.7),
         base_r * rng.uniform(0.45, 0.65)) for _ in range(rng.randint(1, 2))]

    def mat_for(zc):
        return 2 if zc < 0.16 * height else (1 if zc > 0.44 * height else 0)
    for px, py, h, r in peaks:
        sides = rng.randint(10, 12)
        rings = []
        for f, sc in ((0.0, 1.0), (0.25, 0.78), (0.5, 0.52), (0.74, 0.28)):
            ring = []
            for k in range(sides):
                a = math.tau * k / sides + rng.uniform(-0.15, 0.15)
                rr = r * sc * rng.uniform(0.74, 1.24)
                ring.append(mb.vert((px + rr * math.cos(a), py + rr * math.sin(a), h * f + rng.uniform(-0.03, 0.03) * h)))
            rings.append(ring)
        apex = mb.vert((px + rng.uniform(-0.08, 0.08) * r, py + rng.uniform(-0.08, 0.08) * r, h))
        for ra, rb in zip(rings, rings[1:]):
            for k in range(sides):
                k1 = (k + 1) % sides
                for tri in ((ra[k], ra[k1], rb[k1]), (ra[k], rb[k1], rb[k])):
                    mb.face(tri, mat_for(sum(mb.verts[i][2] for i in tri) / 3))
        for k in range(sides):
            tri = (rings[-1][k], rings[-1][(k + 1) % sides], apex)
            mb.face(tri, mat_for(sum(mb.verts[i][2] for i in tri) / 3))
    return mb


def build_mountains():
    coll = L.tagged("TERRAIN", TAG)
    rng = random.Random(77)
    mats = [L.M("M_Montagne"), L.M("M_Neige"), L.M("M_Pin")]
    cx, cy = 0.0, 130.0
    angles = [rng.uniform(math.radians(20), math.radians(160)) for _ in range(12)] + \
             [math.radians(a) for a in (-25, 195, 205, -15)]
    for i, ang in enumerate(angles):
        dist = rng.uniform(520, 660)
        x, y = cx + math.cos(ang) * dist, cy + math.sin(ang) * dist
        mb = mountain_builder(rng.uniform(60, 100), rng.uniform(70, 140), 900 + i)
        base = (x, y, Y.Z_VALLEY - 10.0)
        L.mesh_object(f"Z0_Montagne_{i + 1:02d}", mb.translate(base), mats, coll, base,
                      props={"collider": "none", "role": "décor lointain"})
    return len(angles)


BG_ISLANDS = [  # (x, y, z dessus, rayon, cascade ?)
    (-48.0, 20.0, 2.0, 9.0, True), (40.0, 40.0, -2.0, 8.0, False), (-55.0, 95.0, 8.0, 10.0, True),
    (52.0, 110.0, 5.0, 9.0, False), (-48.0, 132.0, 12.0, 7.0, False), (70.0, 150.0, 12.0, 11.0, True),
    (-40.0, 215.0, 20.0, 9.0, True), (40.0, 245.0, 24.0, 10.0, False), (-20.0, 285.0, 28.0, 12.0, True),
    (25.0, 292.0, 18.0, 9.0, False), (-75.0, 250.0, 30.0, 14.0, True), (70.0, 220.0, 6.0, 8.0, False),
]
BG_PILLARS = [(-36.0, 42.0), (33.0, 78.0), (-38.0, 112.0), (40.0, 132.0), (-30.0, 196.0), (38.0, 186.0),
              (-22.0, 262.0), (28.0, 262.0)]


def build_background():
    t_coll = L.tagged("TERRAIN", TAG)
    v_coll = L.tagged("VEGETATION", TAG)
    w_coll = L.tagged("WATERFALLS", TAG)
    c_coll = L.tagged("CLIFFS", TAG)
    rng = random.Random(31)
    cx, cy = 0.0, 130.0
    for i, (x, y, zt, r, falls) in enumerate(BG_ISLANDS):
        name = f"Z0_Ilot_Fond_{i + 1:02d}"
        A.island(name, L.blob(x, y, r, r * 0.85, amp=0.08, seed=600 + i), zt, zt - r * 1.6, t_coll,
                 point_bottom=True, taper=0.3, seed=600 + i, props={"zone": "Z0", "role": "décor", "collider": "none"})
        for k in range(rng.randint(2, 4)):
            a = rng.uniform(0, math.tau)
            rr = rng.uniform(0, r * 0.55)
            me = A.pine_mesh(rng.randint(0, 2)) if rng.random() < 0.5 else A.tree_mesh(rng.randint(0, 3))
            A.instance(f"{name}_Arbre_{k + 1:02d}", me, v_coll, (x + rr * math.cos(a), y + rr * math.sin(a), zt - 0.1),
                       rng.uniform(0, math.tau), props={"collider": "none"})
        if falls:
            out = L.Vector((x - cx, y - cy, 0.0)).normalized()
            side = L.Vector((-out.y, out.x, 0.0))
            lip = L.Vector((x, y, zt - 0.2)) + out * (r * 0.95)
            mb = P.waterfall_builder(lip - side * 1.4, lip + side * 1.4, (out.x, out.y), zt - r * 2.6,
                                     curl=0.8, spread=0.5, thickness=0.4, seed=700 + i)
            L.mesh_object(f"{name}_Cascade", mb, [L.M("M_Cascade")], w_coll, tuple(lip), props={"collider": "none"})
            bottom = lip + out * 1.2 - L.Vector((0, 0, r * 2.6))
            mb = P.mist_builder(tuple(bottom), 2.5, 5, 800 + i, size=(1.5, 3.0))
            L.mesh_object(f"{name}_Brume", mb, [L.M("M_Brume")], w_coll, tuple(bottom), props={"collider": "none"})
    count = 0
    for x, y in BG_PILLARS:
        for _ in range(rng.randint(3, 5)):
            r_idx = rng.choice((1, 2))
            me, h = A.column_for(38.0, r_idx, rng.randint(0, 1))
            top = rng.uniform(-7.0, 9.0)
            count += 1
            A.instance(f"Z0_Pilier_Fond_{count:03d}", me, c_coll,
                       (x + rng.uniform(-4, 4), y + rng.uniform(-4, 4), top - h), rng.uniform(0, math.tau),
                       props={"collider": "none"})
    return count


def main():
    L.reset_tag(TAG)
    defs = build_islands()
    columns = dress_columns(defs)
    build_valley()
    mountains = build_mountains()
    pillars = build_background()
    L.save()
    return {"islands": len(defs), "columns": columns, "mountains": mountains, "bg_pillars": pillars,
            "objects_TER": sum(len(c.all_objects) for c in L.bpy.data.collections if c.name.startswith("TER_"))}


RESULT = main()

"""Étape 01 (niveau 1) — la forêt : rives et falaises, colonnes de roche, végétation (hors des chemins),
rivière et brume au fond des ravins, forêt de fond, cascades. Relançable : sous-collections FOR_*."""
import importlib
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l1base  # noqa: E402

importlib.reload(l1base)
B = l1base
L, A, P = B.L, B.A, B.P
bpy, Vector = B.bpy, B.Vector

TAG = "FOR"
PATH_BAND = 3.2      # demi-largeur dégagée autour du parcours (pas d'arbre ni de buisson)


def C(cat):
    return B.coll(cat, TAG)


def near_path(x, y, band=PATH_BAND):
    pts = B.MAIN_PATH
    return any(L.dist_to_segment(x, y, (a[0], a[1]), (b[0], b[1]))[0] < band for a, b in zip(pts, pts[1:]))


def floors():
    defs = []
    for i, (name, (outline, z)) in enumerate(B.FLOORS.items()):
        A.island(name, L.resample(outline, 1.2), z, B.Z_DEEP, C("TERRAIN"), materials=[L.M("M_Herbe"), L.M("M_Roche")], lip=0.3,
                 lip_out=0.15, taper=0.1, seed=10 + i, props={"collider": "mesh", "walkable": 1, "role": "sol de la forêt"})
        defs.append((name, outline, z))
    return defs


def dress(defs):
    """Colonnes de roche : courtes côté caméra (sud) et le long des vides, plus hautes au nord (parois)."""
    rng = random.Random(77)
    count = 0
    for name, outline, z in defs:
        poly = L.ccw(L.resample(outline, 2.2))
        for (x, y), n in zip(poly, L.vertex_normals(poly)):
            if rng.random() < 0.18:
                continue
            north = n.y > 0.6 and y > 4.5
            r_idx = rng.choice((1, 2)) if north else rng.choice((0, 1))
            radius = A.COL_RADII[r_idx]
            top = z + (rng.uniform(0.6, 3.2) if north else -rng.uniform(0.3, 1.2))
            me, h = A.column_for(top - B.Z_DEEP + 2.0, r_idx, rng.randint(0, 1))
            count += 1
            A.instance(f"FOR_Colonne_{count:04d}", me, C("CLIFFS"), (x + n.x * radius * 0.6, y + n.y * radius * 0.6, top - h),
                       rng.uniform(0, math.tau), props={"collider": "convex" if north else "none"})
    return count


def vegetation(defs):
    rng = random.Random(5)
    coll, made = C("VEGETATION"), 0
    for name, outline, z in defs:
        poly = L.ccw(L.resample(outline, 1.5))
        for x, y in L.scatter(poly, 60, 2.6, rng.randint(0, 9999), margin=1.0):
            if near_path(x, y):
                continue
            if y > 3.8:
                me = A.tree_mesh(rng.randint(0, 3)) if rng.random() < 0.55 else A.pine_mesh(rng.randint(0, 2))
                kind, col = "Arbre", "capsule"
            elif rng.random() < 0.5:
                me, kind, col = A.bush_mesh(rng.randint(0, 2)), "Buisson", "none"
            else:
                me, kind, col = A.fern_mesh(rng.randint(0, 2)), "Fougere", "none"
            made += 1
            A.instance(f"FOR_{kind}_{made:03d}", me, coll, (x, y, z - 0.05), rng.uniform(0, math.tau), props={"collider": col})
        for x, y in L.scatter(poly, 14, 3.0, rng.randint(0, 9999), margin=0.8):
            if near_path(x, y, 2.6):
                continue
            made += 1
            A.instance(f"FOR_Rocher_{made:03d}", A.rock_mesh(rng.choice("ABCE"), "S"), coll, (x, y, z - 0.15), rng.uniform(0, math.tau),
                       props={"collider": "none"})
    return made


def river():
    c = C("WATER")
    mb = P.water_poly_builder(L.rrect(-60, -60, 170, 60, r=20, amp=0, step=20), B.Z_RIVER, step=14, inner=12, amp=0.12, seed=3, uv_scale=0.05)
    L.mesh_object("FOR_Riviere", mb, [L.M("M_Eau_Riviere")], c, (55, 0, B.Z_RIVER), props={"collider": "none", "role": "rivière au fond des ravins"})
    mb = P.water_poly_builder(L.rrect(-50, -50, 160, 50, r=20, amp=0, step=20), B.Z_RIVER + 1.6, step=16, inner=14, amp=0.0, seed=4, uv_scale=0.05)
    L.mesh_object("FOR_Brume_Riviere", mb, [L.M("M_Brume_Vallee")], c, (55, 0, B.Z_RIVER + 1.6), props={"collider": "none"})


def background():
    rng = random.Random(23)
    c, v = C("ENVIRONMENT"), C("VEGETATION")
    plates = [(-40, 14, 160, 60, -1.5), (-40, -60, 160, -24, -9.0), (-60, -30, -14, 14, -3.0), (130, -30, 170, 20, -2.0)]
    count = 0
    for i, (x0, y0, x1, y1, z) in enumerate(plates):
        A.island(f"ENV_Plateau_Fond_{i + 1:02d}", L.rrect(x0, y0, x1, y1, r=6, amp=1.0, seed=60 + i, step=4.0), z, B.Z_DEEP,
                 c, materials=[L.M("M_Herbe"), L.M("M_Roche")], step=4.0, inner=6.0, seed=60 + i, props={"collider": "none"})
        n = int((x1 - x0) * (y1 - y0) / 45)
        for k in range(n):
            x, y = rng.uniform(x0 + 2, x1 - 2), rng.uniform(y0 + 2, y1 - 2)
            if y0 > 0 and y < 15:
                continue
            me = A.pine_mesh(rng.randint(0, 2)) if rng.random() < 0.45 else A.tree_mesh(rng.randint(0, 3))
            count += 1
            A.instance(f"ENV_Arbre_Fond_{count:03d}", me, v, (x, y, z - 0.05), rng.uniform(0, math.tau), props={"collider": "none"})
    return count


def waterfalls():
    c = C("WATERFALLS")
    for i, (x0, x1, top) in enumerate(((9.0, 13.0, 4.0), (62.0, 65.5, 3.5), (89.5, 93.0, 4.5))):
        y = 9.6
        A.island(f"FOR_Falaise_Cascade_{i + 1:02d}", L.rrect(x0 - 2.5, y, x1 + 2.5, y + 7, r=1.5, amp=0.3, seed=80 + i), top, B.Z_DEEP,
                 c, materials=[L.M("M_Herbe"), L.M("M_Roche")], seed=80 + i, props={"collider": "none"})
        mb = P.waterfall_builder((x0, y + 0.2, top - 0.1), (x1, y + 0.2, top - 0.1), (0, -1), B.Z_RIVER, curl=1.1, spread=0.25, thickness=0.5, seed=40 + i)
        L.mesh_object(f"FOR_Cascade_{i + 1:02d}", mb, [L.M("M_Cascade")], c, (x0, y, top), props={"collider": "none"})
        bottom = ((x0 + x1) / 2, y - 2.0, B.Z_RIVER + 0.3)
        mb = P.mist_builder(bottom, 2.5, 6, 50 + i, size=(1.6, 3.2))
        L.mesh_object(f"FOR_Cascade_{i + 1:02d}_Brume", mb, [L.M("M_Brume")], c, bottom, props={"collider": "none"})


def main():
    L.reset_tag(TAG)
    defs = floors()
    cols = dress(defs)
    veg = vegetation(defs)
    river()
    bg = background()
    waterfalls()
    L.save()
    return {"colonnes": cols, "vegetation": veg, "fond": bg,
            "objets": sum(len(c.all_objects) for c in bpy.data.collections if c.name.startswith(TAG + "_"))}


RESULT = main()

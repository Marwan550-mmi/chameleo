"""Refonte graphique 3D de la map 4 « La canopée » (décembre 2026), sur la copie de travail niveau_04_refonte.blend.

Ajouts (sous-collections REF_*, relançable) :
  - îles flottantes : rochers suspendus au-dessus de la mer de nuages, dessus herbeux, racines pendantes (profondeur et
    vertige vus d'en haut) ;
  - nuages en volume : masses arrondies qui dérivent entre la canopée et la mer de nuages ;
  - lianes feuillues qui pendent sous les branches, hors du parcours (et donc hors de la trajectoire de la catapulte) ;
  - matières : UV boîte en mètres sur tout le décor, écorce, feuillage, bois et nuages texturés.
Le parcours, les plateformes, la catapulte, les collisions et les éléments interactifs ne changent pas.
Export : exports/niveau_04_refonte (préfixe niveau_04_refonte) ; les exports d'origine restent intacts.

Lancement : Blender -b levels/niveau_04_refonte.blend --python scripts/refonte/n4_refonte.py
"""
import importlib
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)
for _p in (HERE, os.path.join(SCRIPTS, "niveau_04"), os.path.join(SCRIPTS, "reprise")):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import l4base  # noqa: E402
import rflib  # noqa: E402
import rlib  # noqa: E402

for _m in (l4base, rlib, rflib):
    importlib.reload(_m)
B = l4base
L = B.L
rlib.bind(B)
rflib.bind(L)
bpy, Vector = B.bpy, B.Vector

TAG = "REF"
PREFIX = "niveau_04_refonte"
EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", PREFIX)
CLOUDS_Z = B.Z_CLOUDS
PATH_CLEAR = 5.0                     # rien de nouveau à moins de 5 m du parcours (ni sur la trajectoire de la catapulte)


def C(cat):
    return B.coll(cat, TAG)


def check_copy():
    if not bpy.data.filepath.endswith(f"{PREFIX}.blend"):
        raise SystemExit(f"n4_refonte : à lancer sur la copie de travail {PREFIX}.blend (les originaux ne sont pas touchés)")


def path_distance(x, y):
    pts = B.MAIN_PATH
    return min(L.dist_to_segment(x, y, a[:2], b[:2])[0] for a, b in zip(pts, pts[1:]))


def solid_objects():
    out = []
    for ob in L.level_root().all_objects:
        if ob.type != "MESH" or ob.hide_render or ob.name.startswith(("COL_", "SIM_", "REF_", "NUA_")):
            continue
        if any(c.name.startswith(("QA_", "FIN_TEMPORARY")) for c in ob.users_collection):
            continue
        out.append(ob)
    return out


def islands(hits):
    """Îles flottantes entre la canopée et la mer de nuages, de part et d'autre du parcours."""
    rng = rlib.rnd(4101)
    placed = []
    for _ in range(3000):
        if len(placed) >= 16:
            break
        x = rng.choice((-1, 1)) * rng.uniform(26.0, 85.0)
        y = rng.uniform(-25.0, 235.0)
        z = rng.uniform(CLOUDS_Z + 8.0, CLOUDS_Z + 30.0)
        radius = rng.uniform(3.0, 7.5) * (1.3 if abs(x) > 50 else 1.0)
        if path_distance(x, y) < 22.0 or any(math.hypot(x - px, y - py) < radius + pr + 10.0 for px, py, pr in placed):
            continue
        clear = all(hits.cast((x + dx, y + dy, z + radius), (0, 0, -1), radius * 2.2) is None
                    for dx, dy in ((0, 0), (radius, 0), (-radius, 0), (0, radius), (0, -radius)))
        if not clear:
            continue                                            # pas à travers un arbre géant
        mb, mats = rflib.island(rng, radius, radius * rng.uniform(1.1, 1.7))
        mb.translate((x, y, z))
        L.mesh_object(f"REF_Ile_Flottante_{len(placed) + 1:02d}", mb, [L.M(n) for n in mats], C("ENVIRONMENT"), (x, y, z),
                      props={"collider": "none", "role": "île flottante (décor)"})
        placed.append((x, y, radius))
    return len(placed)


def clouds():
    """Nuages en volume au-dessus de la mer de nuages, plus denses loin du parcours."""
    rng = rlib.rnd(4202)
    merged = rlib.Merged()
    n = 0
    for _ in range(400):
        if n >= 34:
            break
        x = rng.choice((-1, 1)) * rng.uniform(20.0, 120.0)
        y = rng.uniform(-40.0, 260.0)
        if path_distance(x, y) < 18.0:
            continue
        size = rng.uniform(5.0, 11.0)
        merged.add(f"REF_Nuages_{int(y // 90)}", rflib.cloud(rng, size, 0, rng.randint(5, 8)), ["M_Nuage"],
                   rlib.place_matrix(x, y, CLOUDS_Z + rng.uniform(2.0, 9.0), rng.uniform(0, math.tau)))
        n += 1
    merged.build(C("CLOUDS") if "CLOUDS" in L.CATEGORIES else C("ENVIRONMENT"))
    return n


def vines(hits):
    """Lianes feuillues sous les branches, loin du parcours : elles pendent dans le vide sans gêner ni la vue ni la catapulte."""
    rng = rlib.rnd(4303)
    mb = L.MeshBuilder()
    branches = [o for o in L.level_root().all_objects if o.type == "MESH"
                and any(c.name.endswith(("TREE_BRANCHES", "GIANT_TREES")) for c in o.users_collection)]
    count, placed = 0, []
    for ob in branches:
        mw, rot = ob.matrix_world, ob.matrix_world.to_3x3()
        for p in ob.data.polygons:
            if p.area < 0.4 or (rot @ p.normal).z > -0.4 or rng.random() > 0.08:
                continue
            c = mw @ p.center
            if path_distance(c.x, c.y) < PATH_CLEAR or c.z < CLOUDS_Z + 6.0 or any((c.xy - q).length < 2.5 for q in placed):
                continue
            length = rng.uniform(2.5, 7.0)
            below = hits.cast(c - Vector((0, 0, 0.3)), (0, 0, -1), length + 1.0)
            if below is not None:
                length = min(length, (c.z - below[0].z) - 1.2)
            if length < 1.5:
                continue
            pts = [c + Vector((math.sin(k * 0.8 + c.x) * 0.15, math.cos(k * 0.6 + c.y) * 0.15, -0.45 * k)) for k in range(int(length / 0.45) + 1)]
            rflib.hanging(mb, pts, rng, rng.uniform(0.03, 0.05), 0, leaf_mat=1, leaf_size=0.32)
            placed.append(c.xy.copy())
            count += 1
            if count >= 160:
                break
    L.mesh_object("REF_Lianes_Branches", mb, [L.M("M_Liane"), L.M("M_Feuillage_B")], C("TREE_BRANCHES"),
                  props={"collider": "none", "role": "lianes sous les branches"})
    return count


def main():
    check_copy()
    before = rflib.stats(L.level_root())
    L.reset_tag(TAG)
    rlib.ensure_material("M_Racine", "#6E4B33", rough=0.9)
    rlib.ensure_material("M_Liane", "#4F6B35", rough=0.85)
    hits = rflib.Hits(solid_objects())
    report = {"avant": before, "iles": islands(hits), "nuages": clouds(), "lianes": vines(hits)}
    report["materiaux_textures"] = rflib.texture_materials()
    report["faces_uv"] = rflib.box_uv([o for o in L.level_root().all_objects if o.type == "MESH"])
    report["apres"] = rflib.stats(L.level_root())
    report["export"] = rflib.export_split(EXPORT_DIR, PREFIX)
    L.save()
    print("N4_REFONTE", report)
    return report


RESULT = main()

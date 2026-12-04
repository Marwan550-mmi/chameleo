"""Refonte graphique 3D de la map 3 « Les grottes de lumière » (décembre 2026), sur la copie de travail niveau_03_refonte.blend.

Ajouts (sous-collections REF_*, relançable) :
  - abîme : aiguilles rocheuses qui montent de l'eau noire de part et d'autre du parcours (la profondeur se lit d'en haut) ;
  - parois : grappes de cristaux lumineux incrustées dans les faces tournées vers la caméra (ils s'illuminent au passage dans
    Unity), racines qui percent la roche et pendent le long des parois ;
  - matières : UV boîte en mètres sur tout le décor, roche de grotte stratifiée, cristaux facettés.
Le parcours, les sols, les collisions et les éléments interactifs ne changent pas.
Export : exports/niveau_03_refonte (préfixe niveau_03_refonte) ; les exports de la reprise restent intacts.

Lancement : Blender -b levels/niveau_03_refonte.blend --python scripts/refonte/n3_refonte.py
"""
import importlib
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)
for _p in (HERE, os.path.join(SCRIPTS, "niveau_03"), os.path.join(SCRIPTS, "reprise")):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import l3base  # noqa: E402
import rflib  # noqa: E402
import rlib  # noqa: E402

for _m in (l3base, rlib, rflib):
    importlib.reload(_m)
B = l3base
L = B.L
rlib.bind(B)
rflib.bind(L)
bpy, Vector = B.bpy, B.Vector
from mathutils import Matrix  # noqa: E402

TAG = "REF"
PREFIX = "niveau_03_refonte"
EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", PREFIX)
ABYSS_Z = B.Z_ABYSS
CRYSTALS = ("M_Cristal_Violet", "M_Cristal_Bleu", "M_Cristal_Vert", "M_Cristal_Orange")
BAND = 26.0


def C(cat):
    return B.coll(cat, TAG)


def check_copy():
    if not bpy.data.filepath.endswith(f"{PREFIX}.blend"):
        raise SystemExit(f"n3_refonte : à lancer sur la copie de travail {PREFIX}.blend (les originaux ne sont pas touchés)")


def path_distance(x, y):
    pts = B.MAIN_PATH
    return min(L.dist_to_segment(x, y, a[:2], b[:2])[0] for a, b in zip(pts, pts[1:]))


def solid_objects():
    out = []
    for ob in L.level_root().all_objects:
        if ob.type != "MESH" or ob.hide_render or ob.name.startswith(("COL_", "SIM_", "REF_", "ENV_Eau", "ENV_Brume", "ENV_Cristaux_Fond")):
            continue
        if any(c.name.startswith(("QA_", "FIN_TEMPORARY")) or c.name.endswith("_WATERFALLS") for c in ob.users_collection):
            continue
        out.append(ob)
    return out


def spires(hits):
    """Aiguilles rocheuses dressées depuis l'abîme, de part et d'autre de la grotte, hors des parois."""
    rng = rlib.rnd(3101)
    merged = rlib.Merged()
    placed = []
    for _ in range(4000):
        if len(placed) >= 46:
            break
        x = rng.choice((-1, 1)) * rng.uniform(15.0, 48.0)
        y = rng.uniform(-12.0, 215.0)
        top = hits.down(x, y, 40.0)
        if top and top[0].z > ABYSS_Z + 2.0:
            continue                                         # paroi ou sol au-dessus : pas dans le vide
        if any(math.hypot(x - px, y - py) < 7.0 for px, py in placed):
            continue
        length = rng.uniform(14.0, 27.0) * (0.8 if abs(x) > 32 else 1.0)
        mb = rflib.stalactite(rng, length, rng.uniform(1.3, 2.6), 0, up=True)
        placed.append((x, y))
        merged.add(f"REF_Abime_Aiguilles_{int(y // 70)}", mb, ["M_Stalagmite"], rlib.place_matrix(x, y, ABYSS_Z - 0.5, rng.uniform(0, math.tau)))
    merged.build(C("STALACTITES"))
    return len(placed)


def wall_crystals(hits):
    """Grappes de cristaux lumineux enchâssées dans les parois tournées vers la caméra, pointées vers l'extérieur."""
    rng = rlib.rnd(3202)
    walls = list(L.category("CAVE_WALLS").all_objects)
    near = lambda x, y: 2.0 < path_distance(x, y) < BAND  # noqa: E731
    faces = rflib.wall_faces(walls, (0, -1, 0), near, (-6.0, 12.0), 0.8) + rflib.wall_faces(walls, (1, 0, 0), near, (-6.0, 12.0), 0.8) \
        + rflib.wall_faces(walls, (-1, 0, 0), near, (-6.0, 12.0), 0.8)
    merged = rlib.Merged()
    placed = []
    for c, n, top in faces:
        if rng.random() > 0.16 or any((c.xy - q).length < 3.2 for q in placed):
            continue
        z = rng.uniform(max(c.z - 1.5, top - 5.0), top - 0.4)
        h = hits.cast(Vector((c.x, c.y, z)) + n * 2.0, -n, 4.0)
        if h is None:
            continue
        d = (h[1] + Vector((0, 0, rng.uniform(0.2, 0.7)))).normalized()
        rot = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
        size = rng.uniform(0.35, 0.95)
        mat = rng.choice(CRYSTALS)
        merged.add(f"REF_Parois_Cristal_{mat[11:]}_{int(c.y // 70)}", rflib.crystal_cluster(rng, rng.randint(4, 7), size, 0), [mat],
                   Matrix.Translation(h[0] - h[1] * 0.12) @ rot)
        placed.append(c.xy.copy())
    merged.build(C("CRYSTALS"))
    return len(placed)


def wall_roots(hits):
    """Racines venues de la surface qui percent le haut des parois et pendent dans la grotte."""
    rng = rlib.rnd(3303)
    walls = list(L.category("CAVE_WALLS").all_objects)
    near = lambda x, y: 2.0 < path_distance(x, y) < BAND  # noqa: E731
    mb = L.MeshBuilder()
    n = rflib.dress_walls(mb, hits, rflib.wall_faces(walls, (0, -1, 0), near, (-6.0, 14.0), 0.8), rng, 0.07, root=0, vine=0, leaves=0,
                          spacing=4.0)
    L.mesh_object("REF_Parois_Racines", mb, [L.M("M_Racine")], C("CAVE_WALLS"), props={"collider": "none", "role": "racines dans la grotte"})
    return n


def main():
    check_copy()
    before = rflib.stats(L.level_root())
    L.reset_tag(TAG)
    rlib.ensure_material("M_Racine", "#5B4232", rough=0.9)
    hits = rflib.Hits(solid_objects())
    report = {"avant": before, "aiguilles_abime": spires(hits), "cristaux_parois": wall_crystals(hits), "racines": wall_roots(hits)}
    report["materiaux_textures"] = rflib.texture_materials(cave=True)
    report["faces_uv"] = rflib.box_uv([o for o in L.level_root().all_objects if o.type == "MESH"], cave=True)
    report["apres"] = rflib.stats(L.level_root())
    report["export"] = rflib.export_split(EXPORT_DIR, PREFIX)
    L.save()
    print("N3_REFONTE", report)
    return report


RESULT = main()

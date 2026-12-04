"""Refonte graphique 3D de la map 2 « Les chutes d'émeraude » (décembre 2026), sur la copie de travail niveau_02_refonte.blend.

Ajouts (sous-collections REF_*, relançable) :
  - parois des falaises et des gradins vues par la caméra : racines et lianes feuillues qui épousent le relief ;
  - pied des cascades : rochers moussus éclaboussés là où l'eau tombe ;
  - vallée : rochers à demi immergés au pied des falaises, qui donnent l'échelle et la profondeur vue d'en haut ;
  - matières : UV boîte en mètres sur tout le décor, textures de la refonte branchées sur les matériaux.
Le parcours, les sols, les collisions, l'eau jouable et les éléments interactifs ne changent pas (rien n'est posé dans l'eau
où l'on peut tomber : un rocher n'y passerait pas pour un appui).
Export : exports/niveau_02_refonte (préfixe niveau_02_refonte) ; les exports d'origine restent intacts.

Lancement : Blender -b levels/niveau_02_refonte.blend --python scripts/refonte/n2_refonte.py
"""
import importlib
import math
import os
import sys
import types

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)
for _p in (HERE, os.path.join(SCRIPTS, "niveau_02"), os.path.join(SCRIPTS, "reprise")):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import l2assets  # noqa: E402
import l2layout  # noqa: E402
import l2lib  # noqa: E402
import l2materiaux  # noqa: E402
import l2props  # noqa: E402
import rflib  # noqa: E402
import rlib  # noqa: E402

for _m in (l2lib, l2materiaux, l2assets, l2props, l2layout, rlib, rflib):
    importlib.reload(_m)
L = l2lib
rlib.bind(types.SimpleNamespace(L=l2lib, MT=l2materiaux, A=l2assets, P=l2props))
rflib.bind(L)
bpy = L.bpy
from mathutils import Vector  # noqa: E402

TAG = "REF"
PREFIX = "niveau_02_refonte"
EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", PREFIX)
VALLEY_Z = -14.0
BAND = 28.0                         # habillage à moins de 28 m du parcours (ce que la caméra peut voir)


def C(cat):
    return L.tagged(cat, TAG)


def check_copy():
    if not bpy.data.filepath.endswith(f"{PREFIX}.blend"):
        raise SystemExit(f"n2_refonte : à lancer sur la copie de travail {PREFIX}.blend (les originaux ne sont pas touchés)")


def path_distance(x, y):
    pts = l2layout.MAIN_PATH
    return min(L.dist_to_segment(x, y, a[:2], b[:2])[0] for a, b in zip(pts, pts[1:]))


def in_colls(ob, prefixes):
    return any(c.name.startswith(prefixes) for c in ob.users_collection)


def solid_objects():
    out = []
    for ob in L.level_root().all_objects:
        if ob.type != "MESH" or ob.hide_render or ob.name.startswith(("COL_", "SIM_", "REF_", "Z0_Eau", "Z0_Brume", "Z0_Montagne")):
            continue
        if in_colls(ob, ("QA_", "CHR_", "FIN_TEMP")) or any(c.name.endswith(("_VEGETATION", "_WATER", "_WATERFALLS")) for c in ob.users_collection):
            continue
        out.append(ob)
    return out


def walls(hits):
    """Racines et lianes sur les parois tournées vers la caméra (face au sud) et, plus rares, sur les flancs."""
    rng = rlib.rnd(2101)
    objs = [o for o in L.category("CLIFFS").all_objects] + [o for o in L.category("TERRAIN").all_objects
                                                             if not o.name.startswith("Z0_Montagne")]
    near = lambda x, y: 2.5 < path_distance(x, y) < BAND  # noqa: E731
    mb = L.MeshBuilder()
    n = rflib.dress_walls(mb, hits, rflib.wall_faces(objs, (0, -1, 0), near, (-30.0, 30.0)), rng, 0.14, spacing=2.6)
    for side in ((1, 0, 0), (-1, 0, 0)):
        n += rflib.dress_walls(mb, hits, rflib.wall_faces(objs, side, near, (-30.0, 30.0)), rng, 0.05, spacing=3.2)
    L.mesh_object("REF_Parois_Racines", mb, [L.M("M_Racine"), L.M("M_Liane"), L.M("M_Feuillage_B")], C("CLIFFS"),
                  props={"collider": "none", "role": "racines et lianes sur les parois vues par la caméra"})
    return n


def waterfall_feet():
    """Rochers moussus au pied de chaque cascade, là où l'eau frappe."""
    rng = rlib.rnd(2202)
    merged = rlib.Merged()
    feet = 0
    for ob in L.category("WATERFALLS").all_objects:
        if ob.type != "MESH" or not any(m and m.name.startswith("M_Cascade") for m in ob.data.materials):
            continue
        corners = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        lo = min(c.z for c in corners)
        cx = sum(c.x for c in corners) / 8.0
        cy = sum(c.y for c in corners) / 8.0
        width = max(max(c.x for c in corners) - min(c.x for c in corners), 2.0)
        if path_distance(cx, cy) > BAND + 10.0:
            continue
        feet += 1
        for k in range(rng.randint(4, 7)):
            a = rng.uniform(0, math.tau)
            r = width * 0.5 + rng.uniform(0.6, 2.4)
            size = rng.uniform(0.5, 1.4)
            sub, mats = rflib.rock(rng, size, rng.uniform(0.55, 0.8), moss="M_Mousse", rock_mat="M_Roche_Mouillee")
            merged.add(f"REF_Pied_Cascades_{int(cy // 60)}", sub, mats,
                       rlib.place_matrix(cx + math.cos(a) * r, cy + math.sin(a) * r * 0.6, lo - size * 0.15, rng.uniform(0, math.tau)))
    merged.build(C("WATERFALLS"))
    return feet


def wall_distance(hits, x, y, z, reach=9.0):
    best = reach
    for k in range(8):
        a = math.tau * k / 8
        h = hits.cast((x, y, z), (math.cos(a), math.sin(a), 0.0), reach)
        if h:
            best = min(best, (h[0] - Vector((x, y, z))).length)
    return best


def valley(hits):
    """Rochers à demi immergés dans l'eau de la vallée, groupés au pied des falaises."""
    rng = rlib.rnd(2303)
    merged = rlib.Merged()
    placed = []
    for _ in range(6000):
        if len(placed) >= 110:
            break
        x, y = rng.uniform(-45.0, 55.0), rng.uniform(-12.0, 250.0)
        if path_distance(x, y) > BAND + 6.0:
            continue
        top = hits.down(x, y, 60.0)
        if top and top[0].z > VALLEY_Z + 0.5:
            continue
        near = wall_distance(hits, x, y, VALLEY_Z + 0.3)
        if near > 8.0 or rng.random() > 1.0 - near / 8.5:
            continue
        size = rng.uniform(0.6, 1.6) * (1.4 if near < 2.5 else 1.0)
        if any(math.hypot(x - px, y - py) < (size + ps) * 0.9 for px, py, ps in placed):
            continue
        placed.append((x, y, size))
        sub, mats = rflib.rock(rng, size, rng.uniform(0.5, 0.75), rock_mat="M_Roche_Mouillee")
        merged.add(f"REF_Vallee_Rochers_{int(y // 60)}", sub, mats, rlib.place_matrix(x, y, VALLEY_Z - 0.05 - size * 0.2, rng.uniform(0, math.tau)))
    merged.build(C("WATER"))
    return len(placed)


def main():
    check_copy()
    before = rflib.stats(L.level_root())
    L.reset_tag(TAG)
    rlib.ensure_material("M_Racine", "#6E4B33", rough=0.9)
    rlib.ensure_material("M_Liane", "#4F6B35", rough=0.85)
    hits = rflib.Hits(solid_objects())
    report = {"avant": before, "parois": walls(hits), "pieds_cascades": waterfall_feet(), "rochers_vallee": valley(hits)}
    report["materiaux_textures"] = rflib.texture_materials()
    report["faces_uv"] = rflib.box_uv([o for o in L.level_root().all_objects if o.type == "MESH"])
    report["apres"] = rflib.stats(L.level_root())
    report["export"] = rflib.export_split(EXPORT_DIR, PREFIX)
    L.save()
    print("N2_REFONTE", report)
    return report


RESULT = main()

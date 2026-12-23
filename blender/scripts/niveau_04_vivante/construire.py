"""Construit la map 4 « La canopée vivante » dans levels/niveau_04_vivante.blend (les anciens fichiers ne sont jamais ouverts en écriture).

Blender -b --python scripts/niveau_04_vivante/construire.py -- [export] [vue nom …]
"""
import importlib
import os
import sys
import time

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
BLENDER = os.path.normpath(os.path.join(HERE, "..", ".."))
import geo  # noqa: E402
import facettes  # noqa: E402
import plan  # noqa: E402
import decor  # noqa: E402
import interactifs  # noqa: E402
import rendu  # noqa: E402

for m in (geo, facettes, plan, decor, interactifs, rendu):
    importlib.reload(m)
facettes.install()
ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
LEVEL = os.path.join(BLENDER, "levels", "niveau_04_vivante.blend")
PREFIX = "niveau_04_vivante"


def collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    return c


def export(coll, suffix):
    out = os.path.join(BLENDER, "exports", PREFIX)
    os.makedirs(out, exist_ok=True)
    vl = bpy.context.view_layer
    vl.active_layer_collection = vl.layer_collection.children[coll.name]
    path = os.path.join(out, f"{PREFIX}_{suffix}.fbx")
    bpy.ops.export_scene.fbx(filepath=path, check_existing=False, use_active_collection=True, global_scale=1.0, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             object_types={"MESH", "EMPTY"}, use_mesh_modifiers=True, mesh_smooth_type="OFF", use_tspace=False,
                             colors_type="LINEAR", add_leaf_bones=False, bake_anim=False, path_mode="RELATIVE", embed_textures=False)
    return round(os.path.getsize(path) / 1e6, 1)


t0 = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.name = "Chameleo_Niveau04_Vivante"
env, inter, col = collection("DECOR"), collection("INTERACTIFS"), collection("COLLISIONS")
decor.build_all()
cols = {k: geo.SINK.pop(k) for k in list(geo.SINK) if k[0].startswith("COL_")}
water = {k: geo.SINK.pop(k) for k in list(geo.SINK) if k[0].startswith("INT_")}
geo.flush(env, rendu.material)
interactifs.build_all()
geo.SINK.update(water)
geo.flush(inter, rendu.material, interactifs.ORIGIN)
interactifs.empties(inter)
geo.SINK.update(cols)
for name, ob in geo.flush(col, rendu.material).items():
    ob.hide_render = True
    ob.name = name.split("__")[0]


def tris(c):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in c.objects if o.type == "MESH")


print(f"VIVANTE decor={tris(env)} tris / {len(env.objects)} objets ; interactifs={tris(inter)} / {len(inter.objects)} ; collisions={tris(col)} ; {time.time() - t0:.0f} s")
if "poids" in ARGS:
    from collections import Counter
    w = Counter()
    for o in env.objects:
        w[o.name.split("__")[0].rstrip("0123456789_")] += sum(len(p.vertices) - 2 for p in o.data.polygons)
    print("VIVANTE_POIDS", w.most_common(24))
if "export" in ARGS:
    print("VIVANTE_EXPORT", {n: export(c, n) for c, n in ((env, "environment"), (inter, "interactive"), (col, "collisions"))}, "Mo")
rendu.setup()
bpy.ops.wm.save_as_mainfile(filepath=LEVEL, compress=True)
for a in ARGS:
    if a.startswith("vue:"):
        rendu.view(a[4:])
print(f"VIVANTE_FIN {time.time() - t0:.0f} s")

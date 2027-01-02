"""Construit « L'archipel des vents » dans levels/niveau_04_nouvelle.blend, et l'exporte pour Unity.

blender -b --python blender/scripts/niveau_04_nouvelle/construire.py -- [export] [vue:nom …]
"""
import os
import sys
import time

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
BLENDER = os.path.normpath(os.path.join(HERE, "..", ".."))
import outils  # noqa: E402
import decor  # noqa: E402
import interactifs  # noqa: E402
import vie  # noqa: E402
import rendu  # noqa: E402

ARGS = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
PREFIX = "niveau_04_nouvelle"


def collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    return c


def export(coll, suffix):
    out = os.path.join(BLENDER, "exports", PREFIX)
    os.makedirs(out, exist_ok=True)
    vl = bpy.context.view_layer
    vl.active_layer_collection = vl.layer_collection.children[coll.name]
    target = os.path.join(out, f"{PREFIX}_{suffix}.fbx")
    bpy.ops.export_scene.fbx(filepath=target, check_existing=False, use_active_collection=True, global_scale=1.0, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                             object_types={"MESH", "EMPTY"}, use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=False,
                             colors_type="LINEAR", add_leaf_bones=False, bake_anim=False, path_mode="RELATIVE", embed_textures=False)
    return round(os.path.getsize(target) / 1e6, 1)


def tris(c):
    return sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in c.objects if o.type == "MESH")


t0 = time.time()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.name = "Chameleo_Niveau04_Nouvelle"
env, inter, col = collection("DECOR"), collection("INTERACTIFS"), collection("COLLISIONS")
decor.build_all()
if "sans_vie" not in ARGS:
    vie.build_all()
interactifs.build_all()
cols = {k: outils.SINK.pop(k) for k in list(outils.SINK) if k[0].startswith("COL_")}
moving = {k: outils.SINK.pop(k) for k in list(outils.SINK) if k[0].startswith("INT_")}
outils.flush(env, rendu.material)
outils.SINK.update(moving)
outils.flush(inter, rendu.material, interactifs.ORIGIN)
interactifs.empties(inter)
outils.SINK.update(cols)
outils.flush(col, rendu.material)
print(f"ARCHIPEL decor={tris(env)} tris / {len(env.objects)} objets ; interactifs={tris(inter)} / {len(inter.objects)} ; collisions={tris(col)} ; {time.time() - t0:.0f} s")
if "export" in ARGS:
    print("ARCHIPEL_EXPORT", {n: export(c, n) for c, n in ((env, "environment"), (inter, "interactive"), (col, "collisions"))}, "Mo")
rendu.setup()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLENDER, "levels", f"{PREFIX}.blend"), compress=True)
if "arrivee" in ARGS:
    rendu.opening()
for a in ARGS:
    if a.startswith("vue:"):
        rendu.view(a[4:])
print(f"ARCHIPEL_FIN {time.time() - t0:.0f} s")

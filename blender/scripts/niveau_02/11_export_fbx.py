"""Étape 11 — exports FBX pour Unity dans blender/exports/niveau_02/.

niveau_02_environment.fbx : décor (sans INT_, TRIGGER_, PATH_, SPAWN_, PLACEHOLDER_, COL_)
niveau_02_interactive.fbx : INT_, TRIGGER_, PATH_, SPAWN_, PLACEHOLDER_ (et leurs enfants)
niveau_02_collisions.fbx  : COL_
Réglages : échelle 1, « Apply Scalings: FBX All », Forward -Z / Up Y, « Apply Transform » coché,
sans personnages provisoires ni caméras, propriétés personnalisées incluses.
"""
import contextlib
import importlib
import io
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2lib  # noqa: E402

importlib.reload(l2lib)
L = l2lib
bpy = L.bpy

INTERACTIVE = ("INT_", "TRIGGER_", "PATH_", "SPAWN_", "PLACEHOLDER_")
EXCLUDED_CATEGORIES = ("TEMPORARY_CHARACTERS", "CAMERA")
EXPORT_TYPES = {"MESH", "EMPTY", "LIGHT"}


def is_interactive(ob):
    while ob is not None:
        if ob.name.startswith(INTERACTIVE):
            return True
        ob = ob.parent
    return False


def classify():
    excluded = set()
    for cat in EXCLUDED_CATEGORIES:
        excluded.update(L.category(cat).all_objects)
    sets = {"environment": [], "interactive": [], "collisions": []}
    for ob in L.level_root().all_objects:
        if ob in excluded or ob.type not in EXPORT_TYPES:
            continue
        if ob.name.startswith("COL_"):
            sets["collisions"].append(ob)
        elif is_interactive(ob):
            if ob.type != "LIGHT":
                sets["interactive"].append(ob)
        else:
            sets["environment"].append(ob)
    return sets


def find_layer(layer, name):
    if layer.collection.name == name:
        return layer
    for child in layer.children:
        found = find_layer(child, name)
        if found is not None:
            return found
    return None


def export(name, objects):
    path = os.path.join(L.EXPORT_DIR, f"niveau_02_{name}.fbx")
    tmp = bpy.data.collections.new(f"__EXPORT_{name}")
    bpy.context.scene.collection.children.link(tmp)
    view_layer = bpy.context.view_layer
    previous = view_layer.active_layer_collection
    try:
        for ob in objects:
            tmp.objects.link(ob)
        view_layer.active_layer_collection = find_layer(view_layer.layer_collection, tmp.name)
        log = io.StringIO()
        with contextlib.redirect_stdout(log):
            bpy.ops.export_scene.fbx(
                filepath=path, check_existing=False, use_selection=False, use_visible=False, use_active_collection=True,
                global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL",
                axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                object_types=EXPORT_TYPES, use_mesh_modifiers=True, mesh_smooth_type="FACE", use_tspace=False,
                use_custom_props=True, add_leaf_bones=False, bake_anim=False, path_mode="RELATIVE", embed_textures=False)
    finally:
        view_layer.active_layer_collection = previous
        bpy.data.collections.remove(tmp)
    lines = log.getvalue().splitlines()
    # L'exporteur signale chaque objet qui partage un mesh déjà exporté (instances liées), même quand
    # l'ordre des matériaux est identique : avertissement sans conséquence, compté plutôt qu'affiché.
    shared = sum("Cannot register a valid material index" in line for line in lines)
    others = [line for line in lines if "WARNING" in line and "Cannot register a valid material index" not in line]
    return path, shared, others


def main():
    os.makedirs(L.EXPORT_DIR, exist_ok=True)
    report = {}
    for name, objects in classify().items():
        path, shared, others = export(name, objects)
        report[name] = {"objets": len(objects), "Mo": round(os.path.getsize(path) / 1e6, 2),
                        "avertissements_instances_liees": shared, "autres_avertissements": others[:10]}
    return report


RESULT = main()

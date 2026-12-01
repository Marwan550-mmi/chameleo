"""Convertit un décor GLB (map 3 de l'équipe) en FBX pour Unity, avec les mêmes axes que les exports des maps 2 et 4.

Usage : Blender -b --factory-startup --python export_environment_fbx.py -- SOURCE.glb SORTIE.fbx [--articule]
--articule : modèle à hiérarchie (serpent) — sans « bake_space_transform », qui fausse l'orientation des objets imbriqués.
Le GLB d'origine n'est pas modifié.
"""
import sys

import bpy

args = sys.argv[sys.argv.index("--") + 1:]
src, out = args[:2]
articulated = "--articule" in args
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
bpy.ops.export_scene.fbx(filepath=out, object_types={"MESH", "EMPTY", "ARMATURE"}, apply_scale_options="FBX_SCALE_ALL",
                         axis_forward="-Z", axis_up="Y", bake_space_transform=not articulated, add_leaf_bones=False,
                         bake_anim=bool(bpy.data.actions), bake_anim_use_all_actions=True, path_mode="STRIP")
print("EXPORT_DONE", len(bpy.data.objects), "objets", len(bpy.data.actions), "animations")

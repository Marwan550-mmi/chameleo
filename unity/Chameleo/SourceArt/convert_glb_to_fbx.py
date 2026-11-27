"""Convertit un personnage GLB en FBX pour Unity (Blender en arrière-plan, sans paquet Unity supplémentaire).

Usage :
    Blender -b --factory-startup --python convert_glb_to_fbx.py -- SOURCE.glb DOSSIER_SORTIE NOM

Ce que fait le script :
- recentre le modèle (pieds à l'origine, centré en X/Y) sans toucher à ses proportions ;
- supprime les objets d'affichage des os (icosphères créées par l'import glTF) ;
- ne garde que les animations utiles au jeu (liste KEEP) et les renomme ;
- exporte NOM.fbx (squelette + maillage + animations) et les textures NOM_BaseColor.png / NOM_Normal.png
  (2048 px maximum).

Le GLB d'origine n'est jamais modifié. Pour le 4e personnage : déposer calea.glb dans SourceArt/Characters,
lancer ce script avec NOM=calea, puis « Chaméléo > Configurer les personnages » dans Unity.
"""
import os
import sys

import bpy
import mathutils

KEEP = {  # action du GLB -> nom du clip dans Unity
    "Idle": "Idle", "Walk": "Walk", "Run": "Run", "Jump": "Jump", "TongueAttack": "Tongue",
    "Camouflage": "Camouflage", "Hide": "Hide", "Lift": "Lift", "Magic": "Magic", "LeafShield": "LeafShield",
    "Expression_Happy": "Happy", "SmartRig_Dance": "Dance", "Crouch": "Crouch", "Dash": "Dash",
}
MAX_TEXTURE = 2048


def main():
    src, out_dir, name = sys.argv[sys.argv.index("--") + 1:][:3]
    os.makedirs(out_dir, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=src)
    for ob in [o for o in bpy.data.objects if o.type == "MESH" and o.parent is None]:
        bpy.data.objects.remove(ob)          # formes d'affichage des os
    arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    mesh = next(o for o in bpy.data.objects if o.type == "MESH")
    bpy.context.view_layer.update()
    corners = [mesh.matrix_world @ mathutils.Vector(c) for c in mesh.bound_box]
    lo = mathutils.Vector([min(v[i] for v in corners) for i in range(3)])
    hi = mathutils.Vector([max(v[i] for v in corners) for i in range(3)])
    arm.location -= mathutils.Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    kept = []
    for act in list(bpy.data.actions):
        if act.name in KEEP:
            act.name = KEEP[act.name] + "_tmp"
            kept.append(act)
        else:
            bpy.data.actions.remove(act)
    for act in kept:
        act.name = act.name[:-4]
        act.use_fake_user = True
    if arm.animation_data and kept:
        arm.animation_data.action = next((a for a in kept if a.name == "Idle"), kept[0])
    for img in bpy.data.images:
        if img.size[0] == 0:
            continue
        kind = "Normal" if "normal" in img.name.lower() else ("MetalRough" if "metal" in img.name.lower() else "BaseColor")
        if kind == "MetalRough":
            continue                          # glTF (G = rugosité, B = métal) : non utilisé par le matériau Unity
        if max(img.size) > MAX_TEXTURE:
            img.scale(MAX_TEXTURE, MAX_TEXTURE)
        img.filepath_raw = os.path.join(out_dir, f"{name}_{kind}.png")
        img.file_format = "PNG"
        img.save()
    bpy.ops.object.select_all(action="DESELECT")
    arm.select_set(True)
    mesh.select_set(True)
    bpy.context.view_layer.objects.active = arm
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(out_dir, f"{name}.fbx"), use_selection=True, object_types={"ARMATURE", "MESH"},
        apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", add_leaf_bones=False,
        bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.5, path_mode="STRIP", embed_textures=False)
    print("CONVERT_DONE", name, "height", round(hi.z - lo.z, 3), "clips", sorted(a.name for a in kept))


main()

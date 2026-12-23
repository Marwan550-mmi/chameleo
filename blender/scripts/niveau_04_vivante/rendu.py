"""Matériaux de contrôle (couleurs par sommet × textures) et vues : même cadrage que la caméra du jeu."""
import math
import os

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
TEX = os.path.normpath(os.path.join(HERE, "..", "..", "..", "unity/Chameleo/Assets/Chameleo/Art/Refonte/Textures"))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "renders", "niveau_04_vivante"))
TEXTURED = {"M_Canopee_Ecorce": "Ecorce", "M_Canopee_Roche": "Roche"}
FLAT = {"M_Canopee_Sol": (0.15, 0.4, 0.06), "M_Canopee_HerbeClaire": (0.25, 0.52, 0.09), "M_Canopee_HerbeSombre": (0.08, 0.27, 0.05), "M_Canopee_Terre": (0.45, 0.3, 0.14), "M_Canopee_Dalle": (0.4, 0.42, 0.42), "M_Canopee_DalleClaire": (0.55, 0.55, 0.52), "M_Canopee_Bois": (0.35, 0.2, 0.1), "M_Canopee_Ecorce": (0.19, 0.08, 0.03), "M_Canopee_Roche": (0.27, 0.3, 0.33), "M_Canopee_FeuillageA": (0.05, 0.37, 0.07), "M_Canopee_FeuillageB": (0.02, 0.25, 0.1), "M_Canopee_FeuillageC": (0.2, 0.46, 0.05), "M_Canopee_FeuillageOr": (0.75, 0.45, 0.06), "M_Canopee_Fougere": (0.06, 0.32, 0.06), "M_Canopee_Touffe": (0.15, 0.45, 0.06)}
VIEWS = {  # cible (x, y, z), recul, focale ; None = décalage de jeu
    "p1": ((0, 3, 0), 1.9), "p1b": ((0, 17, 0), 1.8), "p2": ((0, 36, 0.5), 1.8), "p2b": ((0, 45, 5), 1.8), "p3": ((0, 74, 10.5), 1.8), "p3b": ((0, 94, 13), 1.8),
    "p4": ((0, 119, 14), 1.8), "p4b": ((0, 120, 30), 1.8), "p5": ((0, 146, 44), 2.7),
    "ensemble": ((0, 95, 22), (-10, -118, 34)), "cote": ((0, 122, 26), (-20, -46, 14)),
}


def material(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt, bsdf = m.node_tree, m.node_tree.nodes["Principled BSDF"]
    if name in FLAT:
        bsdf.inputs["Base Color"].default_value = (*FLAT[name], 1)
        bsdf.inputs["Roughness"].default_value = 0.9
        return m
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    out = col.outputs["Color"]
    if name in TEXTURED:
        uv = nt.nodes.new("ShaderNodeTexImage")
        uv.image = bpy.data.images.load(f"{TEX}/T_{TEXTURED[name]}_A.png", check_existing=True)
        mx = nt.nodes.new("ShaderNodeMix")
        mx.data_type, mx.blend_type = "RGBA", "MULTIPLY"
        mx.inputs[0].default_value = 1.0
        nt.links.new(out, mx.inputs[6])
        nt.links.new(uv.outputs["Color"], mx.inputs[7])
        out = mx.outputs[2]
    bsdf.inputs["Roughness"].default_value = 0.85
    if name.startswith("M_Nappe"):
        bsdf.inputs["Base Color"].default_value = (0.1, 0.5, 0.55, 1) if "Ruisseau" in name else (0.6, 0.85, 0.9, 1)
        bsdf.inputs["Roughness"].default_value = 0.1
        bsdf.inputs["Alpha"].default_value = 0.75
    elif name in ("M_Canopee_Rayon", "M_Canopee_Embrun"):
        bsdf.inputs["Alpha"].default_value = 0.05 if "Rayon" in name else 0.35
    else:
        nt.links.new(out, bsdf.inputs["Base Color"])
        if name == "M_Canopee_Lueur":
            nt.links.new(out, bsdf.inputs["Emission Color"])
            bsdf.inputs["Emission Strength"].default_value = 1.6
    return m


def setup():
    s = bpy.context.scene
    s.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items} else "BLENDER_EEVEE_NEXT"
    s.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("Ciel")
    s.world = w
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.75, 0.72, 0.68, 1)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.8
    sun = bpy.data.objects.new("Soleil", bpy.data.lights.new("Soleil", "SUN"))
    sun.data.energy, sun.data.color, sun.data.angle = 3.2, (1, 0.86, 0.66), 0.02
    sun.rotation_euler = (math.radians(48), 0, math.radians(-38))
    s.collection.objects.link(sun)
    cam = bpy.data.objects.new("Camera_Jeu", bpy.data.cameras.new("Camera_Jeu"))
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(32.3)
    cam.data.clip_end = 600
    s.collection.objects.link(cam)
    s.camera = cam


def view(name):
    for o in bpy.data.objects:
        if "COL_" in o.name:
            o.hide_render = True
    s, cam = bpy.context.scene, bpy.context.scene.camera
    target, off = VIEWS[name]
    o = Vector((0, -10, 11)) * off if isinstance(off, (int, float)) else Vector(off)
    cam.location = Vector(target) + o
    cam.rotation_euler = (-o).to_track_quat("-Z", "Y").to_euler()
    s.render.resolution_x, s.render.resolution_y = 1280, 720
    s.eevee.taa_render_samples = 16
    os.makedirs(OUT, exist_ok=True)
    s.render.filepath = f"{OUT}/{name}.jpg"
    s.render.image_settings.file_format = "JPEG"
    bpy.ops.render.render(write_still=True)

"""Vues de contrôle dans Blender, au cadrage de la caméra du jeu (champ vertical 32,3°)."""
import math
import os

import bpy
from mathutils import Vector

import plan as P
from kit import TEAM

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "renders", "niveau_04_nouvelle"))
GAME = (0.0, -13.0, 7.6)                            # même sens que cameraOffset dans Unity : (x, recul, hauteur)
STORM = {1: 118, 2: 160, 3: 196, 4: 236, 5: 205, 6: 262, 7: 300}   # distance de l'orage (y) à chaque étape
VIEWS = {  # cible, recul (× GAME) ou décalage, étape, où poser les quatre
    "p1": ((0.0, -0.5, 1.0), 1.75, 1, (0, -3.5, 0)), "p1b": ((0.5, 12.0, 0.5), 1.9, 1, (2.0, 5.5, 0)),
    "p2": ((0.0, 40.0, 0.5), 1.75, 2, (0, 38.5, 0)), "p3": ((0.0, 72.5, 5.6), (0.0, -30.0, 12.5), 3, (-1.0, 66, 0)),
    "p4": ((0.0, 95.0, 7.5), 1.9, 4, (0.5, 89, 7)), "p5": ((0.0, 124.0, 8.5), 1.95, 5, (0, 121, 7)),
    "p6": ((0.0, 168.0, 21.0), 1.9, 6, None), "p7": ((0.0, 214.0, 18.0), 2.25, 7, (0, 209, 16)),
    "arrivee": ((0.0, 40.0, 6.0), (-9.0, -62.0, 12.0), 1, (0, -3.5, 0)), "ensemble": ((0, 105, 4), (-95, -125, 75), 1, None),
}


def material(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt, bsdf = m.node_tree, m.node_tree.nodes["Principled BSDF"]
    if name == "M_Collision":
        return m
    col = nt.nodes.new("ShaderNodeVertexColor")
    col.layer_name = "Col"
    nt.links.new(col.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    glow = {"Lueur": 1.4, "Nuage": 0.25, "Orage": 0.12}.get(name.split("_")[-1])
    if glow:
        nt.links.new(col.outputs["Color"], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = glow
    return m


def setup():
    s = bpy.context.scene
    s.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items} else "BLENDER_EEVEE_NEXT"
    s.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("Ciel")
    s.world = w
    w.use_nodes = True
    nt = w.node_tree
    bg = nt.nodes["Background"]
    geo, sep, rmp = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ"), nt.nodes.new("ShaderNodeValToRGB")
    nt.links.new(geo.outputs["Generated"], sep.inputs[0])
    nt.links.new(sep.outputs["Z"], rmp.inputs[0])
    nt.links.new(rmp.outputs[0], bg.inputs[0])
    el = rmp.color_ramp.elements
    el[0].position, el[0].color = 0.0, (1.0, 0.62, 0.36, 1)
    el[1].position, el[1].color = 0.55, (0.2, 0.14, 0.42, 1)
    e = el.new(0.18)
    e.color = (0.86, 0.34, 0.38, 1)
    bg.inputs[1].default_value = 0.55
    sun = bpy.data.objects.new("Soleil", bpy.data.lights.new("Soleil", "SUN"))
    sun.data.energy, sun.data.color, sun.data.angle = 3.4, (1, 0.83, 0.6), 0.03
    sun.rotation_euler = (math.radians(50), 0, math.radians(-52))
    s.collection.objects.link(sun)
    cam = bpy.data.objects.new("Camera_Jeu", bpy.data.cameras.new("Camera_Jeu"))
    cam.data.sensor_fit = "VERTICAL"
    cam.data.angle = math.radians(32.3)
    cam.data.clip_end = 900
    s.collection.objects.link(cam)
    s.camera = cam
    for i, c in enumerate(TEAM):                    # gabarits des quatre caméléons (1 m)
        me = bpy.data.meshes.new(f"Gabarit_{i}")
        import bmesh
        bm = bmesh.new()
        bmesh.ops.create_cone(bm, cap_ends=True, segments=10, radius1=0.38, radius2=0.26, depth=1.05)
        bm.to_mesh(me)
        bm.free()
        mat = bpy.data.materials.new(f"M_Gabarit_{i}")
        mat.use_nodes = True
        mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (*c, 1)
        me.materials.append(mat)
        s.collection.objects.link(bpy.data.objects.new(f"Gabarit_{i}", me))


def view(name):
    for ob in bpy.data.objects:                     # portique replié après l'étape 3
        if ob.name.startswith(("INT_Portique", "INT_Roue", "INT_Noeud", "INT_Plateau", "INT_Panier")):
            ob.hide_render = name in ("p4",)
    s, cam = bpy.context.scene, bpy.context.scene.camera
    target, off, stage, team = VIEWS[name]
    o = Vector(GAME) * off if isinstance(off, (int, float)) else Vector(off)
    cam.location = Vector(target) + o
    cam.rotation_euler = (-o).to_track_quat("-Z", "Y").to_euler()
    for i in range(3):
        ob = bpy.data.objects.get(f"INT_Orage_{i + 1}__Orage")
        if ob:
            ob.location.y = STORM[stage]
    for i in range(4):
        g = bpy.data.objects[f"Gabarit_{i}"]
        g.hide_render = team is None
        if team:
            g.location = (team[0] + (i - 1.5) * 1.25, team[1] + (0.5 if i % 2 else -0.3), team[2] + 0.52)
    for o2 in bpy.data.objects:
        if o2.name.startswith(("COL_", "INT_Mouton", "INT_Anneau", "INT_Nuage", "INT_Oiseau")):
            o2.hide_render = True
    s.render.resolution_x, s.render.resolution_y = 1280, 720
    s.eevee.taa_render_samples = 12
    os.makedirs(OUT, exist_ok=True)
    s.render.filepath = f"{OUT}/{name}.jpg"
    s.render.image_settings.file_format = "JPEG"
    s.render.image_settings.quality = 88
    bpy.ops.render.render(write_still=True)

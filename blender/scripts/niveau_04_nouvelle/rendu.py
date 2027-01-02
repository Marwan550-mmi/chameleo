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
    # la vie de chaque île, de plus près
    "v1": ((-6.9, -3.6, 0.6), (1.5, -7.5, 3.6), 1, None), "v1b": ((-5.0, 25.5, 0.8), (2.5, -7.0, 3.0), 2, None), "v3": ((-8.9, 64.5, 2.6), (2.5, -8.0, 3.2), 3, None),
    "v4": ((7.0, 99.8, 8.2), (-0.5, -9.0, 3.2), 4, None), "v5": ((4.0, 135.5, 8.0), (-1.0, -11.0, 4.5), 5, None), "v6": ((5.4, 203.6, 16.7), (-0.5, -7.0, 3.0), 7, None),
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
    if name.endswith("_Lueur"):                     # lanternes de veille (alpha 1) : plus l'orage est près, plus elles brûlent (même règle que le shader)
        pos, xyz, far, rng_, one = (nt.nodes.new("ShaderNode" + k) for k in ("NewGeometry", "SeparateXYZ", "Math", "MapRange", "Mix"))
        nt.links.new(pos.outputs["Position"], xyz.inputs[0])
        far.operation, far.name = "SUBTRACT", "Orage"
        nt.links.new(xyz.outputs["Y"], far.inputs[1])
        nt.links.new(far.outputs[0], rng_.inputs["Value"])
        for key, val in (("From Min", 130), ("From Max", 85), ("To Min", 0.35), ("To Max", 1.5)):
            rng_.inputs[key].default_value = val
        one.inputs[2].default_value = 1.4
        nt.links.new(col.outputs["Alpha"], one.inputs[0])
        nt.links.new(rng_.outputs[0], one.inputs[3])
        nt.links.new(one.outputs[0], bsdf.inputs["Emission Strength"])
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
    lamp = bpy.data.materials.get("M_Archipel_Lueur")
    if lamp:
        lamp.node_tree.nodes["Orage"].inputs[0].default_value = STORM[stage]
    s.render.resolution_x, s.render.resolution_y = 1280, 720
    s.eevee.taa_render_samples = 12
    os.makedirs(OUT, exist_ok=True)
    s.render.filepath = f"{OUT}/{name}.jpg"
    s.render.image_settings.file_format = "JPEG"
    s.render.image_settings.quality = 88
    bpy.ops.render.render(write_still=True)


# ------------------------------------------------------------------ arrivée : mêmes règles que OuvertureArchipel.cs

HOLD, GLIDE, MEET, SETTLE, NEAR, TILT = 1.6, 3.6, 1.5, 1.8, 9.0, 15.0


def ease(k):
    k = max(0.0, min(1.0, k))
    return k * k * k * (k * (k * 6 - 15) + 10)


def opening_at(t, zoom=1.0):
    """Place et orientation de la caméra à l'instant t (équipe immobile à l'arrivée)."""
    pts = [Vector((x, y, z)) for x, y, z in P.SPAWN[1]]
    lo, hi = (Vector([f(p[i] for p in pts) for i in range(3)]) for f in (min, max))
    team, centre = (lo + hi) / 2 + Vector((0, 0, 0.75)), (lo + hi) / 2 + Vector((0, 0, 0.6))
    offset = Vector((0, -13.3, 6.5)) * zoom
    look = lambda v: v.to_track_quat("-Z", "Y")
    game, game_turn = centre + offset, look(-offset)
    far = max(NEAR, min((hi - lo).length / 0.6, (game - team).length))
    close = team + Vector((0, -math.cos(math.radians(TILT)), math.sin(math.radians(TILT)))) * far
    back = ease((t - HOLD - GLIDE - MEET) / SETTLE)
    goal, goal_turn = close.lerp(game, back), look(team - close).slerp(game_turn, back)
    k = ease((t - HOLD) / GLIDE)
    eye = Vector((13, -41, 12.5)) + Vector((0.9, 0.6, -0.25)) * min(t, HOLD + GLIDE)
    return eye.lerp(goal, k) + Vector((0, 0, math.sin(math.pi * k) * 2.5)), look(Vector((-3, 40, 5)) - eye).slerp(goal_turn, k)


def opening():
    """Vues de l'arrivée, taille des caméléons à l'image, et contrôle : rien ne passe devant eux."""
    s, cam = bpy.context.scene, bpy.context.scene.camera
    for ob in bpy.data.objects:
        if ob.name.startswith(("COL_", "INT_Mouton", "INT_Anneau", "INT_Nuage", "INT_Oiseau")):
            ob.hide_render = True
    for i in range(3):
        bpy.data.objects[f"INT_Orage_{i + 1}__Orage"].location.y = STORM[1]
    bpy.data.materials["M_Archipel_Lueur"].node_tree.nodes["Orage"].inputs[0].default_value = STORM[1]
    for i, p in enumerate(P.SPAWN[1]):
        bpy.data.objects[f"Gabarit_{i}"].location = (p[0], p[1], p[2] + 0.52)
        bpy.data.objects[f"Gabarit_{i}"].hide_render = False
    bpy.context.view_layer.update()
    dg, tan, hidden, closest = bpy.context.evaluated_depsgraph_get(), math.tan(math.radians(32.3 / 2)), {}, 1e9
    end = HOLD + GLIDE + MEET + SETTLE
    for n in range(171):
        t = end * n / 170
        pos, turn = opening_at(t)
        for i, p in enumerate(P.SPAWN[1]):
            for h in (0.25, 0.9):
                goal = Vector(p) + Vector((0, 0, h))
                ok, hit, _, _, ob, _ = s.ray_cast(dg, pos, (goal - pos).normalized(), distance=(goal - pos).length - 0.45)
                if ok and not ob.name.startswith(("Gabarit", "COL_")):
                    hidden.setdefault(ob.name, []).append(round(t, 1))
        ok, hit, _, _, ob, _ = s.ray_cast(dg, pos, turn @ Vector((0, 0, -1)), distance=60)
        closest = min(closest, (hit - pos).length if ok else 1e9)
    print("OUVERTURE cachés par", {k: (min(v), max(v), len(v)) for k, v in hidden.items()}, "; obstacle le plus proche dans l'axe", round(closest, 1), "m")
    for name, t in (("a1_large", 0.8), ("a2_descente", HOLD + GLIDE * 0.5), ("a3_pres", HOLD + GLIDE + MEET * 0.5), ("a4_jeu", end)):
        pos, turn = opening_at(t)
        cam.location, cam.rotation_euler = pos, turn.to_euler()
        sizes = [1.05 / (2 * tan * abs((turn.inverted() @ (Vector(p) - pos)).z)) * 100 for p in P.SPAWN[1]]
        print(f"OUVERTURE {name} à {t:.1f} s : caméléons {min(sizes):.0f} à {max(sizes):.0f} % de la hauteur de l'image")
        s.render.resolution_x, s.render.resolution_y = 1280, 720
        s.eevee.taa_render_samples = 12
        s.render.filepath = f"{OUT}/{name}.jpg"
        s.render.image_settings.file_format, s.render.image_settings.quality = "JPEG", 88
        bpy.ops.render.render(write_still=True)

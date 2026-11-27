"""Étape 00 (niveau 3) — fichier niveau_03.blend, scène, monde souterrain sombre, lumières de base,
matériaux M_* (roche, cristaux allumés / éteints / révélables, pont de cristal, prédateur…), textures et
collections LEVEL_03. Relançable."""
import importlib
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l3base  # noqa: E402

importlib.reload(l3base)
B = l3base
L, MT = B.L, B.MT
bpy, Vector = B.bpy, B.Vector

TAG = "SETUP"


def open_level():
    if bpy.data.filepath != B.LEVEL_FILE:
        if os.path.exists(B.LEVEL_FILE):
            bpy.ops.wm.open_mainfile(filepath=B.LEVEL_FILE)
        else:
            bpy.ops.wm.read_homefile(use_empty=True)
            bpy.ops.wm.save_as_mainfile(filepath=B.LEVEL_FILE)


def setup_scene():
    sc = bpy.context.scene
    sc.name = L.SCENE_NAME
    sc.unit_settings.system, sc.unit_settings.scale_length = "METRIC", 1.0
    r = sc.render
    r.engine = "BLENDER_EEVEE"
    r.resolution_x, r.resolution_y, r.fps = 1920, 1080, 24
    sc.frame_start, sc.frame_end = 1, 720
    ee = sc.eevee
    ee.taa_render_samples, ee.use_raytracing, ee.use_shadows, ee.use_fast_gi = 48, True, True, True
    vs = sc.view_settings
    try:
        vs.view_transform, vs.look = "AgX", "AgX - Punchy"
    except TypeError:
        pass
    vs.exposure = 0.0


def setup_world():
    world = bpy.data.worlds.get("W_Grotte") or bpy.data.worlds.new("W_Grotte")
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    tc, sep = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ")
    mr, ramp = nt.nodes.new("ShaderNodeMapRange"), nt.nodes.new("ShaderNodeValToRGB")
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = -0.4, 0.8
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.0, (*L.srgb("#05060C"), 1)
    els[1].position, els[1].color = 1.0, (*L.srgb("#222B55"), 1)
    e = els.new(0.55)
    e.color = (*L.srgb("#0C1024"), 1)
    bg, out = nt.nodes.new("ShaderNodeBackground"), nt.nodes.new("ShaderNodeOutputWorld")
    bg.inputs["Strength"].default_value = 1.0
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    bpy.context.scene.world = world


def setup_bloom():
    sc = bpy.context.scene
    tree = bpy.data.node_groups.get("CMP_Niveau03") or bpy.data.node_groups.new("CMP_Niveau03", "CompositorNodeTree")
    tree.nodes.clear()
    if not any(getattr(s, "name", "") == "Image" for s in tree.interface.items_tree):
        tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    rl, glare, out = tree.nodes.new("CompositorNodeRLayers"), tree.nodes.new("CompositorNodeGlare"), tree.nodes.new("NodeGroupOutput")
    if hasattr(glare, "glare_type"):
        glare.glare_type = "BLOOM"
    if glare.inputs.get("Type") is not None:   # Blender 5.x : le type est une entrée du nœud (défaut « Streaks »)
        glare.inputs["Type"].default_value = "Bloom"
    for sock, value in (("Threshold", 0.55), ("Strength", 0.65), ("Size", 0.8)):
        if glare.inputs.get(sock) is not None:
            glare.inputs[sock].default_value = value
    tree.links.new(rl.outputs["Image"], glare.inputs["Image"])
    tree.links.new(glare.outputs["Image"], out.inputs["Image"])
    sc.compositing_node_group = tree
    sc.render.use_compositing = True


def build_materials():
    m = MT.material
    m("M_Roche", "#3B3650", rough=0.9, variation="#2A2640", var_scale=0.18)
    m("M_Sol_Grotte", "#4C4762", rough=0.92, variation="#3A3550", var_scale=0.25)
    m("M_Stalactite", "#4E4866", rough=0.85, variation="#37324B", var_scale=0.3)
    m("M_Mousse", "#2C3E4A", rough=0.95, variation="#22303A", var_scale=0.4)
    m("M_Pierre", "#5D5870", rough=0.85, variation="#4A4560", var_scale=0.3)
    m("M_Dalle", "#6E6880", rough=0.8, variation="#5A5470", var_scale=0.5)
    for name, hx in (("M_Bois", "#8A5E3C"), ("M_Bois_Sombre", "#5A3B26")):
        m(name, hx, rough=0.85)
    m("M_Corde", "#C9A46E", rough=0.9)
    m("M_Metal", "#59616C", rough=0.35, metal=0.85)
    m("M_Lanterne", "#FFB347", emission="#FFA436", strength=14.0)
    m("M_Rune", "#FFD36B", emission="#FFCC40", strength=8.0)
    m("M_Lumiere_Guide", "#9FF0FF", rough=0.1, emission="#7FE8FF", strength=7.0)
    for name, hx in B.COLORS.items():
        m(f"M_Cristal_{name}", hx, rough=0.08, emission=hx, strength=8.0, alpha=0.9)
        MT.reveal_material(f"M_Cristal_Eteint_{name}", "#2C2A3A", hx, strength=7.0, rough=0.1)
        MT.reveal_material(f"M_Cristal_Sur_{name}", hx, hx, strength=12.0, rough=0.1)
        m(f"M_Perso_{name}", hx, rough=0.5)
    m("M_Blanc", "#FFFFFF", rough=0.6)
    m("M_Pont_Cristal", "#B983FF", rough=0.05, emission="#A44DFF", strength=3.0, alpha=0.55)
    m("M_Predateur", "#1A1F33", rough=0.4, emission="#5B6CFF", strength=0.5, alpha=0.55)
    m("M_Yeux_Predateur", "#FF3B3B", emission="#FF3B3B", strength=10.0)
    MT.reveal_material("M_Trajet_Predateur", "#C9D6E8", "#FF5A4D", strength=6.0)
    MT.reveal_material("M_Alerte", "#FFE14D", "#FFE14D", strength=8.0)
    MT.reveal_material("M_Levier_Revele", "#3A2E52", "#C77DFF", strength=10.0)
    m("M_Bouclier", "#7DFF9A", rough=0.1, emission="#5CFF84", strength=2.0, alpha=0.25)
    m("M_Etincelles", "#FFF3C4", emission="#FFF3C4", strength=10.0)
    MT.waterfall_material("M_Cascade", "#9FD8FF", emission=1.4)
    MT.water_material("M_Eau_Abysse", "#031426", "#0E3E66", alpha=0.95, speed="frame*0.006", streak=0.08, emission=0.3)
    MT.alpha_texture_material("M_Brume_Grotte", "#6E7BFF", "T_Brume", alpha=0.10, emission=0.6, scale=(0.3, 0.3, 1.0))
    MT.water_material("M_Source_Eteinte", "#3A3D48", "#5C6070", alpha=0.9, speed="frame*0.004", streak=0.1, emission=0.1)
    MT.rainbow_material("M_Source_Coloree", alpha=0.95, emission=3.0, speed="frame*0.004", axis_uv=0)
    MT.rainbow_material("M_ArcEnCiel", alpha=0.5, emission=2.5, axis_uv=1, fade_ends=True)
    MT.beam_material("M_Rayon_Lumiere", "#BFD0FF", alpha=0.10, emission=2.0)
    return len([x for x in bpy.data.materials if x.name.startswith("M_")])


def build_lights():
    L.reset_tag(TAG)
    c = L.tagged("LIGHTING", TAG)
    for name, energy, hx, d, angle, shadow in (("SUN_Grotte", 1.2, "#8EA2FF", (0.15, 0.3, -1.0), 0.25, True),
                                               ("SUN_Contre", 0.4, "#FFB98A", (-0.4, -0.6, -0.7), 0.5, False)):
        data = bpy.data.lights.new(name, "SUN")
        data.energy, data.color, data.angle, data.use_shadow = energy, L.srgb(hx), angle, shadow
        L.new_object(name, data, c, (0, 90, 60), Vector(d).normalized().to_track_quat("-Z", "Y").to_euler(),
                     props={"role": "lumière zénithale faible (lisibilité de la roche)"})


def remove_default_objects():
    """Le fichier d'origine était la scène par défaut de Blender : retire Cube, Light, Camera et « Collection »."""
    for name in ("Cube", "Light", "Camera"):
        ob = bpy.data.objects.get(name)
        if ob is not None and all(c.name == "Collection" for c in ob.users_collection):
            bpy.data.objects.remove(ob, do_unlink=True)
    col = bpy.data.collections.get("Collection")
    if col is not None and not col.all_objects:
        bpy.data.collections.remove(col)


def main():
    open_level()
    remove_default_objects()
    setup_scene()
    setup_world()
    setup_bloom()
    textures = MT.generate_textures()
    count = build_materials()
    for _m in bpy.data.materials:  # matériaux d'état (révélé, source colorée…) gardés même sans utilisateur
        _m.use_fake_user = _m.name.startswith("M_")
    for cat in L.CATEGORIES:
        L.category(cat)
    build_lights()
    L.save()
    return {"fichier": bpy.data.filepath, "textures": len(textures), "materiaux": count}


RESULT = main()

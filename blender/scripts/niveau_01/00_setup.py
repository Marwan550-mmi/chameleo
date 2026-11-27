"""Étape 00 (niveau 1) — ouvre niveau_01.blend (greybox de l'équipe), range la greybox intacte dans
GREYBOX_REFERENCE (masquée, hors rendu et hors export), ciel de jour, lumières, matériaux M_* et collections
LEVEL_01. Relançable."""
import importlib
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l1base  # noqa: E402

importlib.reload(l1base)
B = l1base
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
    world = bpy.data.worlds.get("W_Foret") or bpy.data.worlds.new("W_Foret")
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    tc, sep = nt.nodes.new("ShaderNodeTexCoord"), nt.nodes.new("ShaderNodeSeparateXYZ")
    mr, ramp = nt.nodes.new("ShaderNodeMapRange"), nt.nodes.new("ShaderNodeValToRGB")
    mr.inputs["From Min"].default_value, mr.inputs["From Max"].default_value = -0.1, 0.7
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.0, (*L.srgb("#DDF0FF"), 1)
    els[1].position, els[1].color = 1.0, (*L.srgb("#5FA0E6"), 1)
    bg, out = nt.nodes.new("ShaderNodeBackground"), nt.nodes.new("ShaderNodeOutputWorld")
    bg.inputs["Strength"].default_value = 1.1
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    bpy.context.scene.world = world


def keep_greybox():
    """La greybox validée par l'équipe est conservée telle quelle, regroupée et masquée (référence de disposition)."""
    sc = bpy.context.scene
    ref = bpy.data.collections.get("GREYBOX_REFERENCE")
    if ref is None:
        ref = bpy.data.collections.new("GREYBOX_REFERENCE")
        sc.collection.children.link(ref)
    for name in ("Cameras", "Couloirs", "Decor_Fond", "Finale", "Lumieres", "Salle_1", "Salle_2", "Salle_3", "Salle_4"):
        col = bpy.data.collections.get(name)
        if col is not None and col.name not in ref.children:
            for parent in [p for p in [sc.collection] + list(bpy.data.collections) if col.name in p.children]:
                parent.children.unlink(col)
            ref.children.link(col)
    ref.hide_render = True
    ref["role"] = "greybox « jalon 1 » de l'équipe, conservée intacte comme référence de disposition (non exportée)"
    lc = bpy.context.view_layer.layer_collection.children.get("GREYBOX_REFERENCE")
    if lc is not None:
        lc.hide_viewport = True
    return len(ref.all_objects)


def setup_bloom():
    sc = bpy.context.scene
    tree = bpy.data.node_groups.get("CMP_Niveau01") or bpy.data.node_groups.new("CMP_Niveau01", "CompositorNodeTree")
    tree.nodes.clear()
    if not any(getattr(s, "name", "") == "Image" for s in tree.interface.items_tree):
        tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    rl, glare, out = tree.nodes.new("CompositorNodeRLayers"), tree.nodes.new("CompositorNodeGlare"), tree.nodes.new("NodeGroupOutput")
    if hasattr(glare, "glare_type"):
        glare.glare_type = "BLOOM"
    if glare.inputs.get("Type") is not None:   # Blender 5.x : le type est une entrée du nœud (défaut « Streaks »)
        glare.inputs["Type"].default_value = "Bloom"
    for sock, value in (("Threshold", 0.9), ("Strength", 0.45), ("Size", 0.7)):
        if glare.inputs.get(sock) is not None:
            glare.inputs[sock].default_value = value
    tree.links.new(rl.outputs["Image"], glare.inputs["Image"])
    tree.links.new(glare.outputs["Image"], out.inputs["Image"])
    sc.compositing_node_group = tree
    sc.render.use_compositing = True


def colorable(name, color, rough=0.8):
    """Feuillage dont la saturation suit la valeur « Couleurs » (0 = forêt éteinte, 1 = colorée)."""
    mat, nt, bsdf = MT._reset_material(name)
    col = L.srgb(color)
    luma = 0.3 * col[0] + 0.59 * col[1] + 0.11 * col[2]
    val = nt.nodes.new("ShaderNodeValue")
    val.name = val.label = "Couleurs"
    val.outputs[0].default_value = 1.0
    mix = nt.nodes.new("ShaderNodeMix")
    mix.data_type = "RGBA"
    a_in, b_in = [s for s in mix.inputs if s.type == "RGBA"][:2]
    a_in.default_value = (luma * 0.9, luma * 0.9, luma * 0.95, 1)
    b_in.default_value = (*col, 1)
    nt.links.new(val.outputs[0], mix.inputs[0])
    nt.links.new(next(s for s in mix.outputs if s.type == "RGBA"), bsdf.inputs["Base Color"])
    MT.set_input(bsdf, "Base Color", (*col, 1))
    MT.set_input(bsdf, "Roughness", rough)
    MT._finish(mat, col, 1.0, "DITHERED")
    return mat


def build_materials():
    m = MT.material
    for name, hx, var in (("M_Ecorce", "#7A5233", "#5A3B24"), ("M_Bois", "#A87448", None), ("M_Bois_Sombre", "#6B4529", None),
                          ("M_Tronc", "#7A5233", None), ("M_Roche", "#8D959B", "#6C757C"), ("M_Souche", "#D2A26C", "#B98952"),
                          ("M_Cernes", "#9C6B3E", None), ("M_Menhir", "#9BA3AA", None), ("M_Pierre_Ruine", "#A7A196", None)):
        m(name, hx, rough=0.85, variation=var, var_scale=0.2)
    m("M_Corde", "#D6B37A", rough=0.9)
    m("M_Metal", "#5E6873", rough=0.35, metal=0.85)
    m("M_Banniere", "#D9453C", rough=0.7)
    for name, hx in (("M_Mousse", "#86C94F"), ("M_Herbe", "#79C24E"), ("M_Feuillage_A", "#3FA34D"), ("M_Feuillage_B", "#2B8A5A"),
                     ("M_Feuillage_C", "#8BCB45"), ("M_Fougere", "#4DB04A"), ("M_Herbe_Touffe", "#7CCB4E"), ("M_Pin", "#2F6B4F"),
                     ("M_Feuille_Dessous", "#3D7F3A"), ("M_Nervure", "#B8E27A"), ("M_Tige", "#4E8F3A"), ("M_Feuillage_Automne", "#E0913C")):
        colorable(name, hx)
    for name, hx in (("Orange", "#FF8A2A"), ("Bleu", "#3D8BFF"), ("Vert", "#3DDC5A"), ("Violet", "#A44DFF")):
        colorable(f"M_Feuille_{name}", hx, rough=0.5)
        MT.reveal_material(f"M_Feuille_Sure_{name}", hx, hx, strength=5.0, rough=0.5)
        m(f"M_Cristal_{name}", hx, rough=0.15, emission=hx, strength=4.0)
        m(f"M_Perso_{name}", hx, rough=0.5)
    for name, hx in (("M_Fleur_Blanche", "#F7F5EE"), ("M_Fleur_Rose", "#F4A3C4"), ("M_Fleur_Jaune", "#FFD84A"), ("M_Blanc", "#FFFFFF")):
        m(name, hx, rough=0.6)
    m("M_Fleur_Coeur", "#FFC21A", emission="#FFC21A", strength=0.3)
    m("M_Lumiere_Doree", "#FFD36B", emission="#FFC94A", strength=5.0)
    m("M_Lanterne", "#FFB347", emission="#FFA436", strength=12.0)
    m("M_Rune", "#FFD36B", emission="#FFCC40", strength=8.0)
    m("M_Soleil", "#FFB46A", emission="#FFB060", strength=14.0)
    m("M_Nuage", "#FFF1EC", rough=0.9, emission="#FFD9C8", strength=0.45, variation="#F2C9C4", var_scale=0.02)
    m("M_Vent", "#FFFFFF", rough=0.5, emission="#FFFFFF", strength=1.2, alpha=0.3)
    m("M_Rapace", "#E8F2FF", rough=0.4, emission="#CFE4FF", strength=0.8, alpha=0.6)
    m("M_Etincelles", "#FFF3C4", emission="#FFF3C4", strength=10.0)
    for name, hx in (("Violet", "#B266FF"), ("Orange", "#FF9A3C"), ("Or", "#FFD34D"), ("Cyan", "#4DF0FF")):
        m(f"M_Lumineux_{name}", hx, emission=hx, strength=6.0)
    MT.reveal_material("M_Ancrage_Revele", "#6B4529", "#FFD24A", strength=6.0)
    MT.reveal_material("M_Trajet_Rapace", "#C9D6E8", "#FF5A4D", strength=6.0)
    MT.reveal_material("M_Alerte", "#FFE14D", "#FFE14D", strength=8.0)
    MT.waterfall_material("M_Cascade", "#BFE9F0")
    MT.alpha_texture_material("M_Brume", "#FFE9E2", "T_Brume", alpha=0.25, emission=0.35)
    MT.alpha_texture_material("M_Brume_Vallee", "#FFE3DA", "T_Brume", alpha=0.16, emission=0.3, scale=(0.25, 0.25, 1.0))
    m("M_Ecume", "#F2FBFA", rough=0.55, emission="#FFFFFF", strength=0.35)
    MT.water_material("M_Source_Eteinte", "#8C8F95", "#C9CDD2", alpha=0.9, speed="frame*0.004", streak=0.1, emission=0.1)
    MT.rainbow_material("M_Source_Coloree", alpha=0.95, emission=3.0, speed="frame*0.004", axis_uv=0)
    MT.rainbow_material("M_ArcEnCiel", alpha=0.5, emission=2.5, axis_uv=1, fade_ends=True)
    MT.beam_material("M_Rayon_Lumiere", "#FFD9A0", alpha=0.14, emission=2.5)
    return len([x for x in bpy.data.materials if x.name.startswith("M_")])


def build_lights():
    L.reset_tag(TAG)
    c = L.tagged("LIGHTING", TAG)
    for name, energy, hx, d, angle, shadow in (("SUN_Foret", 3.6, "#FFE6C2", (0.35, 0.55, -0.76), 0.05, True),
                                               ("SUN_Ciel", 0.9, "#A9CCFF", (-0.2, -0.3, -0.93), 0.6, False),
                                               ("SUN_Contre_Jour", 1.1, "#FFC877", (-0.5, -0.6, -0.6), 0.3, False)):
        data = bpy.data.lights.new(name, "SUN")
        data.energy, data.color, data.angle, data.use_shadow = energy, L.srgb(hx), angle, shadow
        L.new_object(name, data, c, (60, 0, 40), Vector(d).normalized().to_track_quat("-Z", "Y").to_euler(),
                     props={"role": "lumière de jour"})


def extra_materials():
    m = MT.material
    MT.water_material("M_Eau_Riviere", "#2E7FA0", "#7FD6E0", alpha=0.85, speed="frame*0.01")
    m("M_Lit_Riviere", "#5E6B5A", rough=0.9)
    m("M_Hex_Pierre", "#8D8F98", rough=0.85, variation="#74767F", var_scale=0.3)
    for name, hx in B.COLORS.items():
        MT.reveal_material(f"M_Hex_{name}", hx, hx, strength=6.0, rough=0.5)
    m("M_Esprit", "#C9A8FF", rough=0.3, emission="#9B5CFF", strength=1.2, alpha=0.45)
    m("M_Yeux_Esprit", "#FFF1A8", emission="#FFE36B", strength=9.0)
    MT.reveal_material("M_Trajet_Esprit", "#C9D6E8", "#C77DFF", strength=6.0)
    MT.reveal_material("M_Levier_Revele", "#8A6A3C", "#FFD24A", strength=8.0)
    m("M_Bouclier", "#7DFF9A", rough=0.1, emission="#5CFF84", strength=2.0, alpha=0.25)
    m("M_Champignon_Pied", "#E8DCC8", rough=0.8)
    m("M_Roseau", "#6F9A4A", rough=0.8)
    m("M_Massette", "#7A4E2E", rough=0.8)


def main():
    open_level()
    greybox = keep_greybox()
    setup_scene()
    setup_world()
    setup_bloom()
    textures = MT.generate_textures()
    count = build_materials()
    extra_materials()
    for _m in bpy.data.materials:  # matériaux d'état (révélé, source colorée…) gardés même sans utilisateur
        _m.use_fake_user = _m.name.startswith("M_")
    for cat in L.CATEGORIES:
        L.category(cat)
    build_lights()
    L.save()
    return {"fichier": bpy.data.filepath, "textures": len(textures), "materiaux": count, "greybox_conservee": greybox}


RESULT = main()

"""Étape 00 — scène, unités, rendu EEVEE, ciel, textures, matériaux M_*, collections, soleil.

Relançable : recrée les matériaux et le soleil (sous-collection SETUP_LIGHTING).
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2lib  # noqa: E402
import l2materiaux  # noqa: E402

for _mod in (l2lib, l2materiaux):
    importlib.reload(_mod)
L, MT = l2lib, l2materiaux

import bpy  # noqa: E402
from mathutils import Vector  # noqa: E402

TAG = "SETUP"


def remove_default_objects():
    for name in ("Cube", "Light", "Camera"):
        ob = bpy.data.objects.get(name)
        if ob is not None:
            bpy.data.objects.remove(ob, do_unlink=True)
    L.purge_orphans()


def setup_scene():
    sc = bpy.context.scene
    sc.name = L.SCENE_NAME
    us = sc.unit_settings
    us.system = "METRIC"
    us.scale_length = 1.0
    us.length_unit = "METERS"
    r = sc.render
    r.engine = "BLENDER_EEVEE"
    r.resolution_x, r.resolution_y = 1920, 1080
    r.fps = 24
    sc.frame_start, sc.frame_end = 1, 720
    ee = sc.eevee
    ee.taa_render_samples = 64
    ee.use_raytracing = True
    ee.use_shadows = True
    ee.use_fast_gi = True
    vs = sc.view_settings
    for transform, look in (("AgX", "AgX - Punchy"), ("AgX", "AgX - Medium High Contrast"), ("AgX", "None")):
        try:
            vs.view_transform = transform
            vs.look = look
            break
        except TypeError:
            continue
    vs.exposure = 0.0


def setup_world():
    world = bpy.data.worlds.get("W_Ciel_Chutes") or bpy.data.worlds.new("W_Ciel_Chutes")
    world.use_nodes = True
    nt = world.node_tree
    nt.nodes.clear()
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs["From Min"].default_value = -0.15
    mr.inputs["From Max"].default_value = 0.7
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    els = ramp.color_ramp.elements
    els[0].position, els[0].color = 0.0, (*L.srgb("#BFE6E0"), 1.0)
    els[1].position, els[1].color = 1.0, (*L.srgb("#4F9FE0"), 1.0)
    mid = els.new(0.22)
    mid.color = (*L.srgb("#E8F6F2"), 1.0)
    bg = nt.nodes.new("ShaderNodeBackground")
    bg.inputs["Strength"].default_value = 1.25
    out = nt.nodes.new("ShaderNodeOutputWorld")
    nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
    nt.links.new(sep.outputs["Z"], mr.inputs["Value"])
    nt.links.new(mr.outputs["Result"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
    nt.links.new(bg.outputs["Background"], out.inputs["Surface"])
    bpy.context.scene.world = world


def setup_bloom():
    """Halo lumineux (Glare « Bloom ») dans le compositeur ; ignoré si l'API diffère."""
    sc = bpy.context.scene
    try:
        tree = bpy.data.node_groups.get("CMP_Niveau02") or bpy.data.node_groups.new("CMP_Niveau02", "CompositorNodeTree")
        tree.nodes.clear()
        if not any(getattr(s, "name", "") == "Image" for s in tree.interface.items_tree):
            tree.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
        rl = tree.nodes.new("CompositorNodeRLayers")
        glare = tree.nodes.new("CompositorNodeGlare")
        for prop, value in (("glare_type", "BLOOM"), ("quality", "HIGH")):
            if hasattr(glare, prop):
                setattr(glare, prop, value)
        if glare.inputs.get("Type") is not None:   # Blender 5.x : le type est une entrée du nœud (défaut « Streaks »)
            glare.inputs["Type"].default_value = "Bloom"
        for sock, value in (("Threshold", 1.0), ("Strength", 0.35), ("Size", 0.6)):
            if glare.inputs.get(sock) is not None:
                glare.inputs[sock].default_value = value
        out = tree.nodes.new("NodeGroupOutput")
        tree.links.new(rl.outputs["Image"], glare.inputs["Image"])
        tree.links.new(glare.outputs["Image"], out.inputs["Image"])
        sc.compositing_node_group = tree
        sc.render.use_compositing = True
        return "bloom actif"
    except Exception as exc:  # API du compositeur variable selon les versions
        return f"bloom ignoré : {exc!r}"


def build_materials():
    m = MT.material
    # Sol, roche, pierre
    m("M_Herbe", "#6CC04A", rough=0.9, variation="#4F9E3A", var_scale=0.06)
    m("M_Mousse", "#7FD050", rough=0.95, variation="#5DAF3E", var_scale=0.3)
    m("M_Roche", "#8D959B", rough=0.85, variation="#6C757C", var_scale=0.15)
    m("M_Roche_Sombre", "#5E676D", rough=0.85)
    m("M_Roche_Mouillee", "#3F5459", rough=0.12, spec=0.8)
    m("M_Lit_Riviere", "#2E6E68", rough=0.7, variation="#24514F", var_scale=0.2)
    m("M_Fond_Bassin", "#3E8C7E", rough=0.8, variation="#2F6B63", var_scale=0.15)
    m("M_Fond_Ombre", "#173A3C", rough=0.9)
    m("M_Dalle", "#C2B9A6", rough=0.8, variation="#A39A88", var_scale=0.5)
    m("M_Pierre_Ruine", "#A7A196", rough=0.85, variation="#8B857B", var_scale=0.4)
    m("M_Menhir", "#9BA3AA", rough=0.8)
    m("M_Neige", "#F3F7FA", rough=0.7)
    m("M_Montagne", "#93A5BA", rough=0.9, emission="#C9D8E6", strength=0.1)
    # Bois et métal
    m("M_Bois", "#9A6A3E", rough=0.85)
    m("M_Bois_Sombre", "#64412A", rough=0.85)
    m("M_Corde", "#CDAA70", rough=0.9)
    m("M_Metal", "#5E6873", rough=0.35, metal=0.85)
    m("M_Tronc", "#7A5233", rough=0.9)
    # Végétation
    m("M_Feuillage_A", "#3FA34D", rough=0.8)
    m("M_Feuillage_B", "#2B8A5A", rough=0.8)
    m("M_Feuillage_C", "#86C443", rough=0.8)
    m("M_Pin", "#2F6B4F", rough=0.85)
    m("M_Fougere", "#4DB04A", rough=0.75)
    m("M_Herbe_Touffe", "#7CCB4E", rough=0.8)
    m("M_Tige", "#4E8F3A", rough=0.8)
    m("M_Roseau", "#7C9A45", rough=0.8)
    m("M_Massette", "#6B4428", rough=0.9)
    m("M_Nenuphar", "#4FAF4B", rough=0.45, variation="#3D8E3B", var_scale=1.5)
    m("M_Nenuphar_Dessous", "#2F7A3A", rough=0.6)
    m("M_Fleur_Blanche", "#F7F5EE", rough=0.6)
    m("M_Fleur_Rose", "#F4A3C4", rough=0.6)
    m("M_Fleur_Jaune", "#FFD84A", rough=0.6)
    m("M_Fleur_Coeur", "#FFC21A", rough=0.5, emission="#FFC21A", strength=0.3)
    m("M_Champignon_Pied", "#E8E0CC", rough=0.8)
    # Lumineux
    m("M_Lumiere_Doree", "#FFD36B", emission="#FFC94A", strength=5.0)
    m("M_Lanterne", "#FFB347", emission="#FFA436", strength=12.0)
    m("M_Rune", "#FFD36B", emission="#FFCC40", strength=8.0)
    for name, hx in (("Violet", "#B266FF"), ("Orange", "#FF9A3C"), ("Or", "#FFD34D"), ("Cyan", "#4DF0FF")):
        m(f"M_Lumineux_{name}", hx, emission=hx, strength=6.0)
    m("M_Etincelles", "#FFF3C4", emission="#FFF3C4", strength=10.0)
    for name, hx in (("Orange", "#FF8A2A"), ("Bleu", "#3D8BFF"), ("Vert", "#3DDC5A"), ("Violet", "#A44DFF")):
        m(f"M_Cristal_{name}", hx, rough=0.15, emission=hx, strength=4.0)
        m(f"M_Perso_{name}", hx, rough=0.5)
    m("M_Blanc", "#FFFFFF", rough=0.4)
    # Eau
    MT.water_material("M_Eau_Riviere", "#0E7F73", "#5FE3D0", alpha=0.82, speed="frame*0.02", uv_scale=(1.0, 0.3, 1.0))
    MT.water_material("M_Eau_Rapide", "#0F7C78", "#8AF2E4", alpha=0.86, speed="frame*0.05", streak=0.5, uv_scale=(1.0, 0.3, 1.0))
    MT.water_material("M_Eau_Bassin", "#0B6E66", "#58D6C6", alpha=0.5, speed="frame*0.004", streak=0.15)
    MT.water_material("M_Eau_Vallee", "#0C5E61", "#3FAFB0", alpha=0.96, speed="frame*0.003", streak=0.12, emission=0.08)
    MT.water_material("M_Eau_Violette", "#5B1FA8", "#C08CFF", alpha=0.86, speed="frame*0.03", streak=0.22, emission=0.35, uv_scale=(1.0, 0.3, 1.0))
    MT.water_material("M_Eau_Bleue", "#1346B8", "#7FB2FF", alpha=0.86, speed="frame*0.06", streak=0.3, emission=0.35, uv_scale=(1.0, 0.3, 1.0))
    MT.water_material("M_Eau_Verte", "#0F8A4A", "#7DF0A0", alpha=0.86, speed="frame*0.03", streak=0.22, emission=0.35, uv_scale=(1.0, 0.3, 1.0))
    MT.water_material("M_Source_Eteinte", "#7E8A8C", "#C9D1D2", alpha=0.85, speed="frame*0.004", streak=0.1, emission=0.05)
    MT.rainbow_material("M_Source_Coloree", alpha=0.95, emission=2.5, speed="frame*0.004", axis_uv=0)
    MT.waterfall_material("M_Cascade", "#3CCFC0")
    MT.waterfall_material("M_Cascade_Emeraude", "#22B07A")
    MT.waterfall_material("M_Cascade_Violette", "#9B5CFF", emission=0.9)
    MT.waterfall_material("M_Cascade_Bleue", "#3F7CFF", emission=0.9)
    MT.waterfall_material("M_Cascade_Verte", "#2FD46A", emission=0.9)
    m("M_Ecume", "#F2FBFA", rough=0.55, emission="#FFFFFF", strength=0.35)
    MT.alpha_texture_material("M_Ecume_Surface", "#F4FFFD", "T_Ecume", alpha=0.85, emission=0.4, speed="frame*0.004")
    MT.alpha_texture_material("M_Brume", "#F2FAFA", "T_Brume", alpha=0.17, emission=0.3)
    MT.alpha_texture_material("M_Brume_Vallee", "#DDF3F0", "T_Brume", alpha=0.22, emission=0.25, scale=(0.25, 0.25, 1.0))
    m("M_Remous", "#E6FFFB", rough=0.4, emission="#E6FFFB", strength=0.6, alpha=0.55)
    m("M_Poisson_Ombre", "#061A20", rough=0.6, alpha=0.75)
    # Révélables : émission pilotée par le nœud « Revele » (0 = éteint, 1 = révélé)
    MT.reveal_material("M_Nenuphar_Sur", "#4FAF4B", "#FFE070", strength=5.0)
    MT.reveal_material("M_RocherAppui_Revele", "#8D959B", "#FFD24A", strength=4.0)
    MT.reveal_material("M_Trajet_Gardien", "#1B4D57", "#FF5A4D", strength=6.0)
    MT.reveal_material("M_Alerte_Gardien", "#FFE14D", "#FFE14D", strength=8.0)
    # Effets
    MT.rainbow_material("M_ArcEnCiel", alpha=0.45, emission=1.6, axis_uv=1, fade_ends=True)
    MT.beam_material("M_Rayon_Lumiere", "#FFE6A0", alpha=0.16, emission=2.5)
    return sorted(mat.name for mat in bpy.data.materials if mat.name.startswith("M_"))


def build_collections():
    root = L.level_root()
    for cat in L.CATEGORIES:
        L.category(cat)
    return root


def _sun(coll, name, energy, color, direction, angle, shadow, role):
    data = bpy.data.lights.new(name, "SUN")
    data.energy = energy
    data.angle = angle
    data.color = L.srgb(color)
    data.use_shadow = shadow
    return L.new_object(name, data, coll, (0.0, 100.0, 80.0),
                        Vector(direction).normalized().to_track_quat("-Z", "Y").to_euler(), props={"role": role})


def build_sun():
    """Soleil chaud (ombres douces) + ciel bleuté sans ombre + contre-jour doré pour détacher les silhouettes."""
    L.reset_tag(TAG)
    coll = L.tagged("LIGHTING", TAG)
    _sun(coll, "SUN_Principal", 3.8, "#FFE6C2", (0.42, 0.62, -0.66), 0.04, True, "soleil, ombres douces")
    _sun(coll, "SUN_Ciel", 0.9, "#A9CCFF", (-0.35, -0.45, -0.82), 0.5, False, "lumière du ciel (débouche les ombres)")
    return _sun(coll, "SUN_Contre_Jour", 1.4, "#FFC877", (-0.2, -0.85, -0.35), 0.1, False, "contre-jour doré")


def main():
    remove_default_objects()
    setup_scene()
    setup_world()
    bloom = setup_bloom()
    textures = MT.generate_textures()
    mats = build_materials()
    build_collections()
    for _m in bpy.data.materials:  # matériaux d'état (révélé, source colorée…) gardés même sans utilisateur
        _m.use_fake_user = _m.name.startswith("M_")
    build_sun()
    L.save()
    vs = bpy.context.scene.view_settings
    return {"scene": bpy.context.scene.name, "textures": textures, "materials": len(mats), "bloom": bloom,
            "view": (vs.view_transform, vs.look)}


RESULT = main()

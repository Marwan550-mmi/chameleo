"""Matériaux M_* et textures procédurales du niveau 2 (utilisés par 00_setup.py).

Couleur de base toujours renseignée (reprise par l'export FBX), détails procéduraux
pour le rendu Blender, émission « Revele » pour les éléments révélables.
"""
import os

import bpy

from l2lib import TEX_DIR, srgb


def _reset_material(name):
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (700, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (350, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])
    return mat, nt, bsdf


def set_input(node, name, value):
    sock = node.inputs.get(name)
    if sock is not None:
        sock.default_value = value


def _finish(mat, color, alpha, method):
    mat.diffuse_color = (*color, alpha)
    mat.surface_render_method = method or ("BLENDED" if alpha < 1.0 else "DITHERED")


def _variation(nt, bsdf, color, dark, scale):
    """Variation douce de teinte en coordonnées monde (couleur de base gardée pour l'export)."""
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = scale
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.35
    ramp.color_ramp.elements[0].color = (*dark, 1.0)
    ramp.color_ramp.elements[1].position = 0.65
    ramp.color_ramp.elements[1].color = (*color, 1.0)
    nt.links.new(geo.outputs["Position"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])


def material(name, color, rough=0.8, metal=0.0, spec=0.35, emission=None, strength=0.0,
             alpha=1.0, method=None, variation=None, var_scale=0.08):
    mat, nt, bsdf = _reset_material(name)
    col = srgb(color)
    set_input(bsdf, "Base Color", (*col, 1.0))
    set_input(bsdf, "Roughness", rough)
    set_input(bsdf, "Metallic", metal)
    set_input(bsdf, "Specular IOR Level", spec)
    set_input(bsdf, "Alpha", alpha)
    if emission:
        set_input(bsdf, "Emission Color", (*srgb(emission), 1.0))
        set_input(bsdf, "Emission Strength", strength)
    if variation:
        _variation(nt, bsdf, col, srgb(variation), var_scale)
    _finish(mat, col, alpha, method)
    return mat


def reveal_material(name, color, glow, strength=6.0, rough=0.6):
    """Matériau dont l'émission s'active avec la valeur « Revele » (0 = éteint, 1 = révélé)."""
    mat, nt, bsdf = _reset_material(name)
    col = srgb(color)
    set_input(bsdf, "Base Color", (*col, 1.0))
    set_input(bsdf, "Roughness", rough)
    set_input(bsdf, "Emission Color", (*srgb(glow), 1.0))
    val = nt.nodes.new("ShaderNodeValue")
    val.name = val.label = "Revele"
    val.outputs[0].default_value = 0.0
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = strength
    nt.links.new(val.outputs[0], mul.inputs[0])
    nt.links.new(mul.outputs[0], bsdf.inputs["Emission Strength"])
    mat["revele_strength"] = strength
    _finish(mat, col, 1.0, "DITHERED")
    return mat


def set_revealed(mat, on):
    node = mat.node_tree.nodes.get("Revele")
    if node is not None:
        node.outputs[0].default_value = 1.0 if on else 0.0


def _frame_driver(socket, index, expression):
    fcurve = socket.driver_add("default_value", index)
    fcurve.driver.type = "SCRIPTED"
    fcurve.driver.expression = expression


def _scrolling_texture(nt, image_name, speed_expr, scale=(1.0, 1.0, 1.0)):
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = scale
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = load_texture(image_name)
    tex.interpolation = "Linear"
    nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
    nt.links.new(mp.outputs["Vector"], tex.inputs["Vector"])
    if speed_expr:
        _frame_driver(mp.inputs["Location"], 1, speed_expr)
    return tex


def _vmath(nt, op, a, b=None, scale=None):
    node = nt.nodes.new("ShaderNodeVectorMath")
    node.operation = op
    nt.links.new(a, node.inputs[0])
    if b is not None:
        if isinstance(b, (tuple, list)):
            node.inputs[1].default_value = b
        else:
            nt.links.new(b, node.inputs[1])
    if scale is not None:
        node.inputs[3].default_value = scale
    return node.outputs[0]


def _animated_ripples(nt, bsdf, scale, speed, strength):
    """Vaguelettes animées : bruit 4D (W piloté par #frame) → relief sur la normale de l'eau."""
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.noise_dimensions = "4D"
    tex.inputs["Scale"].default_value = scale
    tex.inputs["Detail"].default_value = 3.0
    fcurve = tex.inputs["W"].driver_add("default_value")
    fcurve.driver.type = "SCRIPTED"
    fcurve.driver.expression = speed
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = strength
    nt.links.new(geo.outputs["Position"], tex.inputs["Vector"])
    nt.links.new(tex.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])


def water_material(name, deep, shallow, alpha=0.8, flow="T_Eau_Ondes", speed="frame*0.012",
                   streak=0.28, emission=0.18, uv_scale=(1.0, 1.0, 1.0), rough=0.05):
    """Eau stylisée : dégradé de facing, reflets, stries de courant qui défilent."""
    mat, nt, bsdf = _reset_material(name)
    dcol, scol = srgb(deep), srgb(shallow)
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.45
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (*dcol, 1.0)
    ramp.color_ramp.elements[1].color = (*scol, 1.0)
    nt.links.new(lw.outputs["Facing"], ramp.inputs["Fac"])
    color = ramp.outputs["Color"]
    if flow:
        tex = _scrolling_texture(nt, flow, speed, uv_scale)
        streaks = _vmath(nt, "SCALE", tex.outputs["Color"], scale=streak)
        color = _vmath(nt, "ADD", color, streaks)
    nt.links.new(color, bsdf.inputs["Base Color"])
    nt.links.new(color, bsdf.inputs["Emission Color"])
    set_input(bsdf, "Base Color", (*dcol, 1.0))
    set_input(bsdf, "Emission Strength", emission)
    set_input(bsdf, "Roughness", rough)
    set_input(bsdf, "Specular IOR Level", 0.8)
    set_input(bsdf, "IOR", 1.33)
    amath = nt.nodes.new("ShaderNodeMath")
    amath.operation = "MULTIPLY_ADD"
    amath.inputs[1].default_value = 0.25
    amath.inputs[2].default_value = alpha
    amath.use_clamp = True
    nt.links.new(lw.outputs["Facing"], amath.inputs[0])
    nt.links.new(amath.outputs[0], bsdf.inputs["Alpha"])
    _animated_ripples(nt, bsdf, 0.9, "frame*0.025", 0.18)
    _finish(mat, dcol, alpha, "DITHERED")
    return mat


def waterfall_material(name, top, speed="-frame*0.035", alpha=0.62, emission=0.55):
    """Cascade : stries verticales qui défilent vers le bas, du turquoise au blanc."""
    mat, nt, bsdf = _reset_material(name)
    tcol = srgb(top)
    tex = _scrolling_texture(nt, "T_Cascade_Flux", speed)
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].position = 0.25
    ramp.color_ramp.elements[0].color = (*tcol, 1.0)
    ramp.color_ramp.elements[1].position = 0.85
    ramp.color_ramp.elements[1].color = (0.95, 1.0, 1.0, 1.0)
    nt.links.new(tex.outputs["Color"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    set_input(bsdf, "Base Color", (*tcol, 1.0))
    set_input(bsdf, "Emission Strength", emission)
    set_input(bsdf, "Roughness", 0.15)
    amath = nt.nodes.new("ShaderNodeMath")
    amath.operation = "MULTIPLY_ADD"
    amath.inputs[1].default_value = 1.0 - alpha
    amath.inputs[2].default_value = alpha
    amath.use_clamp = True
    nt.links.new(tex.outputs["Color"], amath.inputs[0])
    nt.links.new(amath.outputs[0], bsdf.inputs["Alpha"])
    _animated_ripples(nt, bsdf, 2.5, "frame*0.08", 0.25)
    _finish(mat, tcol, alpha, "DITHERED")
    return mat


def alpha_texture_material(name, color, image, alpha=1.0, emission=0.3, speed=None, scale=(1, 1, 1)):
    """Matériau blanc dont l'opacité vient d'une texture (écume en surface, brume)."""
    mat, nt, bsdf = _reset_material(name)
    col = srgb(color)
    tex = _scrolling_texture(nt, image, speed, scale)
    set_input(bsdf, "Base Color", (*col, 1.0))
    set_input(bsdf, "Emission Color", (*col, 1.0))
    set_input(bsdf, "Emission Strength", emission)
    set_input(bsdf, "Roughness", 0.6)
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = alpha
    nt.links.new(tex.outputs["Alpha"], mul.inputs[0])
    nt.links.new(mul.outputs[0], bsdf.inputs["Alpha"])
    _finish(mat, col, alpha, "BLENDED")
    return mat


RAINBOW = ("#FF4D4D", "#FF9A3C", "#FFE14D", "#5BE36B", "#3FD6E8", "#4D7CFF", "#B061FF")


def rainbow_material(name, alpha=1.0, emission=2.0, speed=None, axis_uv=1, fade_ends=False):
    """Dégradé arc-en-ciel le long d'un axe UV (source colorée, arc-en-ciel)."""
    mat, nt, bsdf = _reset_material(name)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    mp = nt.nodes.new("ShaderNodeMapping")
    nt.links.new(tc.outputs["UV"], mp.inputs["Vector"])
    if speed:
        _frame_driver(mp.inputs["Location"], 0, speed)
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(mp.outputs["Vector"], sep.inputs["Vector"])
    frac = nt.nodes.new("ShaderNodeMath")
    frac.operation = "FRACT"
    nt.links.new(sep.outputs[axis_uv], frac.inputs[0])
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    elems = ramp.color_ramp.elements
    while len(elems) < len(RAINBOW):
        elems.new(0.5)
    for i, hx in enumerate(RAINBOW):
        elems[i].position = i / (len(RAINBOW) - 1)
        elems[i].color = (*srgb(hx), 1.0)
    nt.links.new(frac.outputs[0], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Emission Color"])
    set_input(bsdf, "Base Color", (*srgb(RAINBOW[3]), 1.0))
    set_input(bsdf, "Emission Strength", emission)
    set_input(bsdf, "Roughness", 0.2)
    if fade_ends:
        other = 1 - axis_uv
        bell = nt.nodes.new("ShaderNodeMath")
        bell.operation = "PINGPONG"
        bell.inputs[1].default_value = 0.5
        nt.links.new(sep.outputs[other], bell.inputs[0])
        mul = nt.nodes.new("ShaderNodeMath")
        mul.operation = "MULTIPLY"
        mul.inputs[1].default_value = alpha * 2.0
        nt.links.new(bell.outputs[0], mul.inputs[0])
        nt.links.new(mul.outputs[0], bsdf.inputs["Alpha"])
    else:
        set_input(bsdf, "Alpha", alpha)
    _finish(mat, srgb(RAINBOW[3]), alpha, "BLENDED" if (alpha < 1 or fade_ends) else "DITHERED")
    return mat


def beam_material(name, color, alpha=0.22, emission=3.0):
    """Rayon de lumière : opacité qui s'efface vers le bas (UV v = 0 en haut)."""
    mat, nt, bsdf = _reset_material(name)
    col = srgb(color)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ")
    nt.links.new(tc.outputs["UV"], sep.inputs["Vector"])
    inv = nt.nodes.new("ShaderNodeMath")
    inv.operation = "SUBTRACT"
    inv.inputs[0].default_value = 1.0
    nt.links.new(sep.outputs[1], inv.inputs[1])
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = alpha
    nt.links.new(inv.outputs[0], mul.inputs[0])
    nt.links.new(mul.outputs[0], bsdf.inputs["Alpha"])
    set_input(bsdf, "Base Color", (*col, 1.0))
    set_input(bsdf, "Emission Color", (*col, 1.0))
    set_input(bsdf, "Emission Strength", emission)
    _finish(mat, col, alpha, "BLENDED")
    return mat


# ----------------------------------------------------------------- textures

def _tile_noise(np, res, cx, cy, rng):
    grid = rng.random((cy, cx))
    xs = np.arange(res) * cx / res
    ys = np.arange(res) * cy / res
    x0 = np.floor(xs).astype(int)
    y0 = np.floor(ys).astype(int)
    fx, fy = xs - x0, ys - y0
    sx, sy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    x1, y1 = (x0 + 1) % cx, (y0 + 1) % cy
    x0, y0 = x0 % cx, y0 % cy
    a, b = grid[np.ix_(y0, x0)], grid[np.ix_(y0, x1)]
    c, d = grid[np.ix_(y1, x0)], grid[np.ix_(y1, x1)]
    top = a + (b - a) * sx[None, :]
    bot = c + (d - c) * sx[None, :]
    return top + (bot - top) * sy[:, None]


def _fbm(np, res, cx, cy, octaves, rng, gain=0.5):
    total = np.zeros((res, res))
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        total += amp * _tile_noise(np, res, cx * 2 ** o, cy * 2 ** o, rng)
        norm += amp
        amp *= gain
    return total / norm


def _norm(np, a, lo=None, hi=None):
    lo = a.min() if lo is None else lo
    hi = a.max() if hi is None else hi
    return np.clip((a - lo) / (hi - lo + 1e-9), 0.0, 1.0)


def _save_png(np, name, gray, alpha=None, tint=(1.0, 1.0, 1.0)):
    res = gray.shape[0]
    rgba = np.ones((res, res, 4), dtype=np.float32)
    for c in range(3):
        rgba[:, :, c] = gray * tint[c]
    if alpha is not None:
        rgba[:, :, 3] = alpha
    img = bpy.data.images.new(f"__gen_{name}", res, res, alpha=True)
    img.pixels.foreach_set(rgba.ravel())
    path = os.path.join(TEX_DIR, f"{name}.png")
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    return path


def generate_textures(res=512, seed=2):
    """Textures procédurales raccordables, enregistrées en PNG dans blender/textures/niveau_02."""
    import numpy as np
    os.makedirs(TEX_DIR, exist_ok=True)
    rng = np.random.default_rng(seed)
    streak = _norm(np, _fbm(np, res, 48, 2, 3, rng))
    _save_png(np, "T_Cascade_Flux", _norm(np, streak, 0.25, 0.85) ** 1.4)
    ridged = 1.0 - np.abs(2.0 * _fbm(np, res, 5, 5, 4, rng) - 1.0)
    _save_png(np, "T_Eau_Ondes", _norm(np, ridged, 0.8, 1.0) ** 3.5)
    foam = _norm(np, _fbm(np, res, 7, 7, 5, rng))
    _save_png(np, "T_Ecume", np.ones((res, res)), alpha=_norm(np, foam, 0.45, 0.75))
    _save_png(np, "T_Brume", np.ones((res, res)), alpha=_norm(np, _fbm(np, res, 3, 3, 4, rng), 0.3, 0.8))
    _save_png(np, "T_Roche_Grain", 0.35 + 0.3 * _fbm(np, res, 8, 8, 5, rng))
    _save_png(np, "T_Herbe_Grain", 0.4 + 0.25 * _fbm(np, res, 16, 16, 4, rng))
    _save_png(np, "T_Bois_Fibres", 0.35 + 0.35 * _fbm(np, res, 3, 48, 3, rng))
    return sorted(f for f in os.listdir(TEX_DIR) if f.endswith(".png"))


def load_texture(name):
    filename = f"{name}.png"
    img = bpy.data.images.get(filename)
    if img is None:
        img = bpy.data.images.load(os.path.join(TEX_DIR, filename), check_existing=True)
        img.name = filename
    else:
        img.reload()
    if bpy.data.filepath:
        img.filepath = bpy.path.relpath(os.path.join(TEX_DIR, filename))
    return img

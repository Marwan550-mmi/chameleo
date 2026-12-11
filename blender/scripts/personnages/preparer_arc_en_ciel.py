"""Caméléon arc-en-ciel — préparation pour Unity à partir de chameleon_animkit.fbx (le fichier d'origine n'est jamais modifié).

Blender 5 en mode batch :
  Blender -b --python preparer_arc_en_ciel.py -- <fbx d'origine> <dossier Unity> <fichier .blend de travail>

Ce que le script produit :
- couleurs de sommets (attribut « Arc », exportées en sRGB, retrouvées telles quelles dans Unity) :
    R = position le long du corps (0 tête → 1 bout de la queue), tirée des poids des os : le dégradé suit l'anatomie ;
    G = cape (1) / peau (0) ; B = ventre et gorge (plus clairs) ; A = 1 ;
- arc_en_ciel_BaseColor.png : la texture d'origine, alpha = masque « à teinter » (0 sur les yeux, que l'on garde intacts) ;
- arc_en_ciel_Normal.png : relief d'écailles (Voronoï, coordonnées objet) cuit dans l'espace tangent ;
- arc_en_ciel.fbx : maillage + squelette + 12 animations (noms courts), sans feuilles d'os ajoutées ;
- un rapport (normales, UV, échelle, orientation) dans la sortie standard (lignes ARC_*).
"""
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
SRC, OUT_DIR, BLEND = args[0], args[1], args[2]
os.makedirs(OUT_DIR, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
rig = bpy.data.objects["chameleon_rig"]
body = bpy.data.objects["chameleon_mesh"]
rig.name, body.name = "Arc_Rig", "Arc_Corps"
for a in bpy.data.actions:
    a.name = a.name.split("|")[-1]
print("ARC_ACTIONS", sorted(a.name for a in bpy.data.actions))

# ------------------------------------------------------------------ contrôle : échelle, orientation, normales, UV
me = body.data
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
center = sum((v.co for v in bm.verts), Vector()) / len(bm.verts)
inward = sum(1 for f in bm.faces if f.normal.dot(f.calc_center_median() - center) < 0)
print("ARC_NORMALES faces vers l'intérieur (indicatif, corps non convexe)", inward, "sur", len(bm.faces))
# îlots retournés : la majorité des faces d'un îlot pointent vers son propre centre
islands, seen = [], set()
for f in bm.faces:
    if f.index in seen: continue
    stack, isl = [f], []
    seen.add(f.index)
    while stack:
        g = stack.pop(); isl.append(g)
        for e in g.edges:
            for h in e.link_faces:
                if h.index not in seen: seen.add(h.index); stack.append(h)
    islands.append(isl)
flipped = 0
for isl in islands:
    c = sum((g.calc_center_median() for g in isl), Vector()) / len(isl)
    neg = sum(1 for g in isl if g.normal.dot(g.calc_center_median() - c) < 0)
    if len(isl) > 30 and neg > 0.7 * len(isl):
        for g in isl: g.normal_flip()
        flipped += 1
print("ARC_ILOTS", len(islands), "retournés corrigés", flipped)
bm.to_mesh(me); bm.free()
zs = [(rig.matrix_world @ (body.matrix_world @ v.co)).z for v in me.vertices]
print("ARC_HAUTEUR", round(max(zs) - min(zs), 4), "m ; pieds", round(min(zs), 4))
head = rig.data.bones["head"].head_local; tail = rig.data.bones["tail_4"].tail_local
print("ARC_ORIENTATION tête", tuple(round(x, 3) for x in head), "queue", tuple(round(x, 3) for x in tail))

# ------------------------------------------------------------------ paramètre de dégradé le long du corps (poids des os)
BONE_T = {"head": 0.0, "jaw": 0.03, "tongue_tube": 0.03, "tongue_tip": 0.03, "chest": 0.2, "spine": 0.34, "arm_L": 0.46,
          "arm_R": 0.46, "hips": 0.5, "leg_L": 0.6, "leg_R": 0.6, "foot_L": 0.68, "foot_R": 0.68, "root": 0.5,
          "tail_1": 0.72, "tail_2": 0.8, "tail_3": 0.89, "tail_4": 0.98}
groups = {g.index: g.name for g in body.vertex_groups}
cape_z = [v.co.z for v in me.vertices if sum(g.weight for g in v.groups if groups[g.group].startswith("cape")) > 0.5]
cz0, cz1 = min(cape_z), max(cape_z)
xs = [v.co.x for v in me.vertices]; xspan = max(abs(min(xs)), abs(max(xs)))
head_y = [v.co.y for v in me.vertices if sum(g.weight for g in v.groups if groups[g.group] == "head") > 0.6]
hy0, hy1 = min(head_y), max(head_y)
col = np.zeros((len(me.vertices), 4), dtype=np.float32)
for v in me.vertices:
    wsum, tsum, cape = 0.0, 0.0, 0.0
    for g in v.groups:
        n = groups[g.group]
        if n.startswith("cape"): cape += g.weight; continue
        if n in BONE_T: wsum += g.weight; tsum += g.weight * BONE_T[n]
    t = tsum / wsum if wsum > 1e-4 else 0.3
    hw = sum(g.weight for g in v.groups if groups[g.group] in ("head", "jaw"))
    if hw > 0.3:
        # tête : du museau (orange vif) vers la nuque (orange doré), la crête un peu plus chaude
        k = min(1.0, max(0.0, (v.co.y - hy0) / max(1e-4, hy1 - hy0)))
        t = t * (1.0 - hw) + hw * (0.0 + 0.13 * k * k)
    if cape > 0.5:
        # la cape porte tout le spectre : du col (orange doré) à l'ourlet (violet), légèrement décalé d'un pan à l'autre
        k = 1.0 - (v.co.z - cz0) / max(1e-4, cz1 - cz0)
        t = 0.08 + 0.86 * k + 0.05 * (v.co.x / xspan)
    belly = max(0.0, -v.co.y) / 0.06 if cape < 0.5 else 0.0     # avant du corps (-Y) : ventre et gorge plus clairs
    col[v.index] = (min(1.0, max(0.0, t)), min(1.0, cape), min(1.0, belly * max(0.0, v.normal.y * -1.0)), 1.0)
attr = me.color_attributes.new("Arc", 'FLOAT_COLOR', 'POINT')
attr.data.foreach_set("color", col.ravel())
me.color_attributes.active_color = attr
print("ARC_DEGRADE t min/max", float(col[:, 0].min()), float(col[:, 0].max()), "cape", int((col[:, 1] > 0.5).sum()), "sommets")

# ------------------------------------------------------------------ texture : alpha = peau à teinter (yeux gardés)
skin = bpy.data.materials["chameleon_skin"]
base = next(n.image for n in skin.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image and n.image.colorspace_settings.name == 'sRGB')
W, H = base.size
px = np.empty(W * H * 4, dtype=np.float32); base.pixels.foreach_get(px); px = px.reshape(H, W, 4)
r, g, b = px[..., 0], px[..., 1], px[..., 2]
mx, mn = np.maximum(np.maximum(r, g), b), np.minimum(np.minimum(r, g), b)
sat = (mx - mn) / np.maximum(mx, 1e-4)
blue = (b >= r) & (b >= g) & (sat > 0.45) & (mx > 0.12)
dark = mx < 0.16
eye = blue | dark

def shift_max(m, r, axis):
    out = m.copy()
    for s in range(1, r + 1):
        out |= np.roll(m, s, axis) | np.roll(m, -s, axis)
    return out

def dilate(m, r): return shift_max(shift_max(m, r, 0), r, 1)
def erode(m, r): return ~dilate(~m, r)

eye = dilate(erode(eye, 2), 2)          # ouverture : retire les points isolés de la cape
eye = erode(dilate(eye, 14), 14)          # fermeture : garde les reflets blancs à l'intérieur des yeux
# yeux en 3D : les sommets qui portent du bleu d'iris forment deux calottes (gauche, droite) ; toute face dont le centre tombe
# dans l'une d'elles est gardée en entier (reflets blancs compris, même coupés par une couture d'UV)
uvl = me.uv_layers.active.data
iris = (b >= r) & (b >= g) & (sat > 0.45) & (mx > 0.2)
seeds = set()
for poly in me.polygons:
    for li in poly.loop_indices:
        u, v = uvl[li].uv
        if iris[min(H - 1, max(0, int(v * H))), min(W - 1, max(0, int(u * W)))]: seeds.add(me.loops[li].vertex_index)
eye_faces = 0
caps = []
for side in (-1, 1):
    pts = [me.vertices[i].co for i in seeds if me.vertices[i].co.x * side > 0.004]
    if len(pts) < 8: continue
    c = sum(pts, Vector()) / len(pts)
    caps.append((c, sorted((p - c).length for p in pts)[int(0.9 * (len(pts) - 1))]))
rad = min(r for _, r in caps) if caps else 0.0          # les deux yeux ont la même taille : le plus petit rayon, sans paupière
for c, _ in caps:
    print("ARC_OEIL centre", tuple(round(x, 4) for x in c), "rayon", round(rad, 4))
    for poly in me.polygons:
        if (poly.center - c).length > rad * 1.0: continue
        eye_faces += 1
        tri = [(uvl[li].uv[0] * W, uvl[li].uv[1] * H) for li in poly.loop_indices]
        for k in range(1, len(tri) - 1):
            (x0, y0), (x1, y1), (x2, y2) = tri[0], tri[k], tri[k + 1]
            bx0, bx1 = int(max(0, min(x0, x1, x2) - 1)), int(min(W - 1, max(x0, x1, x2) + 1))
            by0, by1 = int(max(0, min(y0, y1, y2) - 1)), int(min(H - 1, max(y0, y1, y2) + 1))
            gx, gy = np.meshgrid(np.arange(bx0, bx1 + 1) + 0.5, np.arange(by0, by1 + 1) + 0.5)
            d = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2)
            if abs(d) < 1e-9: continue
            l0 = ((y1 - y2) * (gx - x2) + (x2 - x1) * (gy - y2)) / d
            l1 = ((y2 - y0) * (gx - x2) + (x0 - x2) * (gy - y2)) / d
            inside = (l0 >= -0.02) & (l1 >= -0.02) & (1 - l0 - l1 >= -0.02)
            eye[by0:by1 + 1, bx0:bx1 + 1] |= inside
print("ARC_OEIL faces gardées", eye_faces)
keep = eye.astype(np.float32)
# bord adouci (deux pixels)
soft = (keep + np.roll(keep, 1, 0) + np.roll(keep, -1, 0) + np.roll(keep, 1, 1) + np.roll(keep, -1, 1)) / 5.0
out = px.copy(); out[..., 3] = 1.0 - soft
print("ARC_MASQUE pixels gardés (yeux, traits sombres)", int(eye.sum()), "sur", W * H)
img = bpy.data.images.new("arc_en_ciel_BaseColor", W, H, alpha=True)
img.pixels.foreach_set(out.ravel())
img.filepath_raw = os.path.join(OUT_DIR, "arc_en_ciel_BaseColor.png"); img.file_format = 'PNG'; img.save()
img.pack()

# ------------------------------------------------------------------ relief d'écailles cuit (espace tangent)
for m in body.modifiers: m.show_render = m.show_viewport = False        # pose de repos pour la cuisson
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 1; sc.cycles.device = 'CPU'
bake = bpy.data.materials.new("Cuisson_Ecailles"); bake.use_nodes = True
nt = bake.node_tree; nt.nodes.clear()
outn = nt.nodes.new("ShaderNodeOutputMaterial"); bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
tc = nt.nodes.new("ShaderNodeTexCoord"); vor = nt.nodes.new("ShaderNodeTexVoronoi"); bump = nt.nodes.new("ShaderNodeBump")
vor.feature = 'DISTANCE_TO_EDGE'; vor.inputs["Scale"].default_value = 230.0
nt.links.new(tc.outputs["Object"], vor.inputs["Vector"])
mp = nt.nodes.new("ShaderNodeMapRange"); mp.inputs["From Min"].default_value = 0.0; mp.inputs["From Max"].default_value = 0.12
nt.links.new(vor.outputs["Distance"], mp.inputs["Value"])
bump.inputs["Strength"].default_value = 0.55; bump.inputs["Distance"].default_value = 0.0015
nt.links.new(mp.outputs["Result"], bump.inputs["Height"]); nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
nt.links.new(bsdf.outputs["BSDF"], outn.inputs["Surface"])
nimg = bpy.data.images.new("arc_en_ciel_Normal", 1024, 1024, alpha=False, float_buffer=False)
nimg.colorspace_settings.name = 'Non-Color'
tex = nt.nodes.new("ShaderNodeTexImage"); tex.image = nimg; nt.nodes.active = tex
saved = [s.material for s in body.material_slots]
for s in body.material_slots: s.material = bake
bpy.ops.object.select_all(action='DESELECT'); body.select_set(True); bpy.context.view_layer.objects.active = body
bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT', margin=6, use_clear=True)
nimg.filepath_raw = os.path.join(OUT_DIR, "arc_en_ciel_Normal.png"); nimg.file_format = 'PNG'; nimg.save(); nimg.pack()
for s, m in zip(body.material_slots, saved): s.material = m
bpy.data.materials.remove(bake)
for m in body.modifiers: m.show_render = m.show_viewport = True
print("ARC_NORMAL_MAP cuite")

# ------------------------------------------------------------------ matériau d'aperçu Blender (approche du shader Unity)
nt = skin.node_tree
for n in list(nt.nodes):
    if n.type == 'TEX_IMAGE' and n.image and n.image.colorspace_settings.name == 'Non-Color': nt.nodes.remove(n)
bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
timg = next(n for n in nt.nodes if n.type == 'TEX_IMAGE'); timg.image = img
at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "Arc"
sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(at.outputs["Color"], sep.inputs["Color"])
ramp = nt.nodes.new("ShaderNodeValToRGB"); cr = ramp.color_ramp
keys = [(0.0, (1.0, 0.42, 0.08)), (0.17, (1.0, 0.72, 0.12)), (0.34, (0.32, 0.82, 0.22)), (0.5, (0.1, 0.72, 0.68)),
        (0.66, (0.18, 0.45, 1.0)), (0.84, (0.55, 0.3, 1.0)), (1.0, (0.78, 0.25, 0.9))]
cr.elements[0].position, cr.elements[0].color = keys[0][0], (*keys[0][1], 1)
cr.elements[1].position, cr.elements[1].color = keys[-1][0], (*keys[-1][1], 1)
for p, c in keys[1:-1]:
    e = cr.elements.new(p); e.color = (*c, 1)
nt.links.new(sep.outputs["Red"], ramp.inputs["Fac"])
mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'
nt.links.new(ramp.outputs["Color"], mix.inputs[6]); nt.links.new(timg.outputs["Color"], mix.inputs[7]); mix.inputs[0].default_value = 0.55
keep = nt.nodes.new("ShaderNodeMix"); keep.data_type = 'RGBA'
nt.links.new(timg.outputs["Alpha"], keep.inputs[0]); nt.links.new(timg.outputs["Color"], keep.inputs[6]); nt.links.new(mix.outputs[2], keep.inputs[7])
nt.links.new(keep.outputs[2], bsdf.inputs["Base Color"])
for l in list(nt.links):
    if l.to_socket == bsdf.inputs["Alpha"]: nt.links.remove(l)
bsdf.inputs["Roughness"].default_value = 0.42
ntex = nt.nodes.new("ShaderNodeTexImage"); ntex.image = nimg
nmap = next((n for n in nt.nodes if n.type == 'NORMAL_MAP'), None) or nt.nodes.new("ShaderNodeNormalMap")
nt.links.new(ntex.outputs["Color"], nmap.inputs["Color"]); nt.links.new(nmap.outputs["Normal"], bsdf.inputs["Normal"])

# ------------------------------------------------------------------ export
bpy.ops.object.select_all(action='DESELECT'); rig.select_set(True); body.select_set(True)
fbx = os.path.join(OUT_DIR, "arc_en_ciel.fbx")
# échelle appliquée (« FBX All ») : dans Unity le corps et le squelette ont une échelle de 1, pas 100
# couleurs de sommet en sRGB : Unity (espace linéaire) les relinéarise à l'import ; exportées en linéaire, le paramètre de
# dégradé arrivait élevé à la puissance 2,2 (buste orange, jambes vertes au lieu de vert et bleu)
bpy.ops.export_scene.fbx(filepath=fbx, use_selection=True, object_types={'ARMATURE', 'MESH'}, add_leaf_bones=False,
                         apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
                         bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                         bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, colors_type='SRGB',
                         path_mode='STRIP', embed_textures=False, mesh_smooth_type='FACE', use_tspace=True)
print("ARC_EXPORT", fbx, os.path.getsize(fbx))
bpy.ops.wm.save_as_mainfile(filepath=BLEND, compress=True)
print("ARC_BLEND", BLEND)

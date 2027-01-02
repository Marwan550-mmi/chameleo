"""Map 3, palier 5, côté gauche : la halte du porteur de lanternes (portique de bois, trois lanternes, caisse de cristaux, banc).

blender -b --factory-startup blender/levels/niveau_03_aventure.blend --python blender/scripts/niveau_03_halte/halte.py
Écrit la géométrie dans Art/Niveau03_Lumiere/halte_palier5.json (lue par MiseEnSceneBuilder) et rend les vues de contrôle.
Le fichier Blender de la map n'est jamais enregistré. Repère : X à droite, Y vers l'avant, Z en haut ; dans Unity : (x, z, y).
"""
import json
import math
import os
import random

import bpy
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.normpath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "blender", "renders", "niveau_03_halte")
DATA = os.path.join(ROOT, "unity", "Chameleo", "Assets", "Chameleo", "Art", "Niveau03_Lumiere", "halte_palier5.json")
AT, TURN = Vector((-8.15, 122.5, 4.02)), math.radians(-14)       # entre les deux niches ; tournée vers le passage
rng = random.Random(53)
R = rng.uniform
SHEETS = {}


def place(p):
    return AT + Matrix.Rotation(TURN, 3, "Z") @ Vector(p)


def put(mat, V, F):
    """Facettes franches, en repère local."""
    sheet = SHEETS.setdefault(mat, [])
    for f in F:
        p = [place(V[i]) for i in f]
        for k in range(1, len(p) - 1):
            sheet.append((p[0], p[k], p[k + 1]))


def beam(mat, a, b, r, sides=6, r2=None, cap=True):
    a, b = Vector(a), Vector(b)
    t = (b - a).normalized()
    n = (Vector((0, 0, 1)) if abs(t.z) < 0.9 else Vector((1, 0, 0))).cross(t).normalized()
    m = t.cross(n)
    V = [p + (n * math.cos(math.tau * k / sides) + m * math.sin(math.tau * k / sides)) * q for p, q in ((a, r), (b, r if r2 is None else r2)) for k in range(sides)]
    F = [(k, (k + 1) % sides, sides + (k + 1) % sides, sides + k) for k in range(sides)]
    put(mat, V, F + ([tuple(range(sides))[::-1], tuple(range(sides, 2 * sides))] if cap else []))


def box(mat, c, size, turn=0.0, tilt=0.0):
    sx, sy, sz = (s / 2 for s in size)
    q = Matrix.Rotation(turn, 3, "Z") @ Matrix.Rotation(tilt, 3, "Y")
    V = [Vector(c) + q @ Vector((x * sx, y * sy, z * sz)) for z in (-1, 1) for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    put(mat, V, [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)])


def crystal(mat, foot, up, h, w):
    """Même cristal que la mise en scène de la map : prisme à six pans, pointe décentrée."""
    q = Vector((0, 0, 1)).rotation_difference(Vector(up).normalized())
    ring = [R(0.82, 1.12) for _ in range(6)]
    at = lambda i, z, r: Vector(foot) + q @ Vector((math.cos(i * math.pi / 3) * w * r * ring[i % 6], math.sin(i * math.pi / 3) * w * r * ring[i % 6], z))
    s = R(0.68, 0.8)
    V = [at(i, -0.06 * h, 0.8) for i in range(6)] + [at(i, h * s, 1.0) for i in range(6)] + [Vector(foot) + q @ Vector((R(-0.3, 0.3) * w, R(-0.3, 0.3) * w, h))]
    put(mat, V, [(i, (i + 1) % 6, 6 + (i + 1) % 6, 6 + i) for i in range(6)] + [(6 + i, 6 + (i + 1) % 6, 12) for i in range(6)])


def stone(mat, c, size, turn, sides=7):
    """Dalle ou bloc taillé, dessus biseauté."""
    ring = [R(0.86, 1.1) for _ in range(sides)]
    at = lambda i, z, r: Vector(c) + Matrix.Rotation(turn, 3, "Z") @ Vector((math.cos(math.tau * i / sides) * size[0] * r * ring[i], math.sin(math.tau * i / sides) * size[1] * r * ring[i], z))
    V = [at(i, z, r) for z, r in ((-0.15, 0.96), (size[2] * 0.74, 1.0), (size[2], 0.84)) for i in range(sides)]
    F = [(j * sides + i, j * sides + (i + 1) % sides, (j + 1) * sides + (i + 1) % sides, (j + 1) * sides + i) for j in range(2) for i in range(sides)]
    put(mat, V, F + [tuple(range(2 * sides, 3 * sides))])


def lantern(x, y, top, drop, size=1.0):
    """La lanterne des salles, suspendue : cage de métal à six pans, toit pointu, cœur ambré."""
    z = top - drop
    beam("M_Racine", (x, y, top), (x, y, z + 0.5 * size), 0.018, 4, cap=False)
    beam("M_Metal", (x, y, z + 0.33 * size), (x, y, z + 0.52 * size), 0.2 * size, 6, 0.03 * size)
    beam("M_Metal", (x, y, z - 0.05 * size), (x, y, z + 0.01 * size), 0.17 * size, 6, 0.17 * size)
    for k in range(6):
        a = math.tau * k / 6
        c, s = math.cos(a) * 0.155 * size, math.sin(a) * 0.155 * size
        beam("M_Metal", (x + c, y + s, z), (x + c, y + s, z + 0.34 * size), 0.014 * size, 3, cap=False)
    beam("M_Lanterne", (x, y, z + 0.02 * size), (x, y, z + 0.32 * size), 0.115 * size, 6)


def crate(c, s, turn, tilt=0.0):
    """Caisse ouverte : fond, quatre côtés de deux planches, montants."""
    x, y, z = c
    q = Matrix.Rotation(turn, 3, "Z")
    on = lambda u, v, w: Vector((x, y, z)) + q @ Vector((u, v, w))
    box("M_Bois_Sombre", on(0, 0, 0.05), (s, s * 0.8, 0.06), turn)
    for h in (0.16, 0.36):
        for sg in (-1, 1):
            box("M_Bois_Sombre", on(0, sg * s * 0.4, h), (s, 0.05, 0.16), turn)
            box("M_Bois_Sombre", on(sg * s * 0.5, 0, h), (0.05, s * 0.8, 0.16), turn)
    for sx in (-1, 1):
        for sy in (-1, 1):
            box("M_Racine", on(sx * s * 0.5, sy * s * 0.4, 0.25), (0.09, 0.09, 0.52), turn)


def leaf(foot, turn, length, half, rise):
    """Feuille pliée de la mise en scène, vue des deux côtés."""
    q = Matrix.Rotation(turn, 3, "Z")
    at = lambda side, t: Vector(foot) + q @ Vector((side * half * math.sin(math.pi * t ** 0.75 * 0.97 + 0.05), length * t * math.cos(rise), length * (t * math.sin(rise) - t * t * 0.34) + abs(side) * half * 0.35 + 0.04))
    n = 3
    V = [at(s, i / n) for i in range(n + 1) for s in (-1, 0, 1)]
    F = [(3 * i + k, 3 * i + k + 1, 3 * i + k + 4, 3 * i + k + 3) for i in range(n) for k in (0, 1)]
    put("M_Mousse_Z5", V, F + [f[::-1] for f in F])


def halte():
    # portique : deux mâts un peu de travers, traverse, jambes de force
    a, b = Vector((-1.12, 0.35, 0)), Vector((1.1, 0.15, 0))
    ta, tb = Vector((-1.0, 0.3, 2.42)), Vector((1.02, 0.2, 2.28))
    for p, t in ((a, ta), (b, tb)):
        beam("M_Bois_Sombre", p - Vector((0, 0, 0.3)), t + (t - p).normalized() * 0.16, 0.085, 6, 0.07)
        for sg in (-1, 1):
            stone("M_Roche_Z5", (p.x + 0.16 * sg, p.y - 0.06 * sg, 0), (0.2, 0.17, R(0.16, 0.26)), R(0, 3), 6)
    d = (tb - ta).normalized()
    beam("M_Bois_Sombre", ta - d * 0.34, tb + d * 0.42, 0.07, 6, 0.06)
    for p, t, s in ((a, ta, 1), (b, tb, -1)):
        beam("M_Bois_Sombre", p.lerp(t, 0.74), t + d * s * 0.52, 0.045, 5)
        for k in range(3):                                          # cordage du noeud
            h = t - Vector((0, 0, 0.05 * k - 0.04))
            beam("M_Racine", h - Vector((0.1, 0.02, 0)), h + Vector((0.1, -0.02, 0.01)), 0.1, 6, cap=False)
    at = lambda k: ta.lerp(tb, k)
    for k, drop, size in ((0.2, 0.92, 1.15), (0.55, 1.38, 1.35), (0.86, 0.78, 1.05)):
        p = at(k)
        lantern(p.x, p.y - 0.02, p.z - 0.05, drop, size)
    # caisse de cristaux, petite récolte à côté
    crate((-0.72, -0.72, 0), 0.92, 0.3)
    for _ in range(7):
        x, y = -0.72 + R(-0.3, 0.3), -0.72 + R(-0.22, 0.22)
        crystal("M_Cristal_Z5", (x, y, 0.16), (x + 0.72 + R(-0.2, 0.2), y + 0.72 - 0.1, 1.5), R(0.42, 0.78), R(0.07, 0.11))
    for x, y, h in ((-1.42, -0.98, 0.3), (-0.1, -1.18, 0.24), (-1.28, -0.5, 0.2)):
        crystal("M_Cristal_Z5", (x, y, 0.02), (R(-0.9, 0.9), R(-0.9, 0.2), 0.7), h, 0.07)
    # banc de pierre et rouleau de mousse
    stone("M_Roche_Z5", (0.72, -0.78, 0), (0.24, 0.28, 0.3), 0.3, 6)
    stone("M_Roche_Z5", (1.5, -0.55, 0), (0.24, 0.28, 0.3), 1.1, 6)
    stone("M_Roche_Z5", (1.1, -0.68, 0.3), (0.84, 0.36, 0.17), 0.28, 8)
    beam("M_Mousse_Z5", (1.32, -0.5, 0.6), (1.6, -0.86 + 0.06, 0.6), 0.13, 7)
    # quelques feuilles au pied
    for x, y, s in ((-1.62, 0.32, 0.8), (1.58, 0.42, 0.9), (0.3, 0.55, 0.7)):
        t0 = R(0, 6)
        for k in range(6):
            leaf((x, y, 0), t0 + k * math.tau / 6 + R(-0.2, 0.2), s * R(0.75, 1.05), s * 0.14, math.radians(R(38, 60)))


def outward(name):
    """Normales vers l'extérieur, pièce par pièce (les feuilles ont déjà leurs deux faces)."""
    import bmesh
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    for t in SHEETS[name]:
        bm.faces.new([bm.verts.new(p) for p in t])
    if "Mousse" not in name:
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0004)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    return me


halte()
parts, objects = [], []
for name in sorted(SHEETS):
    me = outward(name)
    mat = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    if name == "M_Mousse_Z5":
        mat.use_nodes = True
        mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.03, 0.16, 0.09, 1)
    me.materials.append(mat)
    ob = bpy.data.objects.new("Halte_" + name[2:], me)
    bpy.context.scene.collection.objects.link(ob)
    objects.append(ob)
    v = [round(c, 3) for p in me.polygons for i in p.vertices for c in (me.vertices[i].co.x, me.vertices[i].co.z, me.vertices[i].co.y)]
    parts.append({"material": name, "corners": v})
with open(DATA, "w", encoding="utf-8", newline="\n") as f:
    json.dump({"parts": parts}, f, separators=(",", ":"))
pts = [v.co for o in objects for v in o.data.vertices]
print("HALTE", {p["material"]: len(p["corners"]) // 9 for p in parts}, "total", sum(len(p["corners"]) // 9 for p in parts), "triangles ; de",
      [round(min(p[i] for p in pts), 2) for i in range(3)], "à", [round(max(p[i] for p in pts), 2) for i in range(3)], ";", round(os.path.getsize(DATA) / 1024), "Ko")

# vues de contrôle, à la caméra du jeu (décalage 0, 16, -12) puis de près
s = bpy.context.scene
for o in bpy.data.objects:
    if o.type == "MESH" and (o.name.startswith(("COL_", "TRIGGER_", "PLACEHOLDER", "GRO_Stalactites")) or any(m and "Bouclier" in m.name for m in o.data.materials)):
        o.hide_render = True
    if o.type == "LIGHT":
        o.hide_render = True
ids = {e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
s.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in ids else "BLENDER_EEVEE_NEXT"
s.eevee.taa_render_samples = 16
s.view_settings.view_transform = "Standard"
s.view_settings.exposure = 0
w = bpy.data.worlds.new("Nuit")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.1, 0.13, 0.34, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.1
s.world = w


def light(kind, at, power, color, size=0.4):
    l = bpy.data.objects.new("Essai", bpy.data.lights.new("Essai", kind))
    l.data.energy, l.data.color, l.location = power, color, at
    if kind == "SUN":
        l.rotation_euler = (math.radians(38), 0, math.radians(-40))
    else:
        l.data.shadow_soft_size = size
    s.collection.objects.link(l)


light("SUN", (0, 0, 0), 2.6, (0.6, 0.72, 1.0))
light("POINT", AT + Vector((0.1, -1.0, 1.6)), 160, (1.0, 0.55, 0.2))
cam = bpy.data.objects.new("Vue", bpy.data.cameras.new("Vue"))
cam.data.sensor_fit, cam.data.clip_end = "VERTICAL", 400
s.collection.objects.link(cam)
s.camera = cam
s.render.resolution_x, s.render.resolution_y = 1280, 720
s.render.image_settings.file_format, s.render.image_settings.quality = "JPEG", 90
os.makedirs(OUT, exist_ok=True)
for name, target, off, fov in (("jeu", Vector((0, 121.5, 5)), Vector((0, -12, 16)), 50), ("pres", AT + Vector((0, 0, 1.1)), Vector((1.6, -6.6, 3.2)), 38)):
    cam.location, cam.rotation_euler, cam.data.angle = target + off, (-off).to_track_quat("-Z", "Y").to_euler(), math.radians(fov)
    for suffix, hidden in (("sans", True), ("avec", False)):
        if name == "pres" and hidden:
            continue
        for o in objects:
            o.hide_render = hidden
        s.render.filepath = f"{OUT}/{name}_{suffix}.jpg"
        bpy.ops.render.render(write_still=True)

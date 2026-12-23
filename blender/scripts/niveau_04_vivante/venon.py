"""Venon, le serpent endormi de la Couronne : modèle, squelette et textures d'écailles.

Repos : tête à l'origine tournée vers -Y, corps droit vers +Y sur 46 m. Os « Corps_00…47 » indépendants (le jeu les pose le long
d'une courbe), « Tete » avec « Machoire », « Collerette_G/D » et « Langue_1…3 ». Blender -b --python venon.py -- [vue]
"""
import importlib
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import facettes as X  # noqa: E402
import geo as G  # noqa: E402
import rendu  # noqa: E402
from geo import lin, mix, n3  # noqa: E402

importlib.reload(G)
importlib.reload(X)
BLENDER = os.path.normpath(os.path.join(HERE, "..", ".."))
ART = os.path.normpath(os.path.join(BLENDER, "..", "unity/Chameleo/Assets/Chameleo/Art/Niveau04_Canopee"))
BONES, LENGTH = 48, 46.0
SKIN, LIGHT = "M_Venon_Peau", "M_Venon_Lueur"
X.PAINTED |= {SKIN, LIGHT}                          # mêmes facettes franches que le reste du jeu
BACK, SIDE, BELLY, VENOM, MOUTH, THORN = lin("#1c1740"), lin("#2f5a6b"), lin("#c9c78a"), lin("#a6ff3d"), lin("#8a1f4f"), lin("#e8cf9a")


def loft(chunk, mat, rings, colors, uvs=None, closed=True, flip=False):
    """Peau lissée entre des anneaux de même nombre de points ; normales moyennées."""
    n, m = len(rings), len(rings[0])
    V = np.array([p for r in rings for p in r], dtype=float)
    span = m if closed else m - 1
    F = [(i * m + k, i * m + (k + 1) % m, (i + 1) * m + (k + 1) % m, (i + 1) * m + k) for i in range(n - 1) for k in range(span)]
    if flip:
        F = [f[::-1] for f in F]
    N = np.zeros_like(V)
    for f in F:
        a, b, c, d = (V[i] for i in f)
        nn = np.cross(c - a, d - b)
        for i in f:
            N[i] += nn
    G.put(chunk, mat, V, F, [c for r in colors for c in r], N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9), None if uvs is None else [u for r in uvs for u in r])


def radius(y):
    a = 0.86 + 0.64 * min(1, max(0, y / 11)) ** 1.3
    return a if y < 24 else 1.5 * max(0.035, 1 - ((y - 24) / 22.4) ** 1.7)


def body():
    m, step = 10, 0.92
    rings, cols, uvs = [], [], []
    for i in range(int(LENGTH / step) + 1):
        y = i * step
        r = radius(y)
        ring, col, uv = [], [], []
        for k in range(m + 1):
            a = math.tau * k / m - math.pi / 2                 # part du ventre
            up = math.sin(a)
            rr = r * (1 + 0.10 * max(0, up) ** 6 - 0.13 * max(0, -up) ** 2)
            p = (math.cos(a) * rr, y, up * rr)
            band = 0.5 + 0.5 * math.sin(y * 1.55 + 0.9 * math.cos(a * 2))
            c = mix(BACK, SIDE, max(0, min(1, 0.75 * band * (1 - up * 0.55))))
            c = mix(c, BELLY, max(0, min(1, (-up - 0.45) * 4)))
            ring.append(p)
            col.append((*np.clip(c * (0.9 + 0.2 * n3(p, 3, 0.9)), 0, 1), 0))
            uv.append((k / m * 8, y / 1.35))
        rings.append(ring)
        cols.append(col)
        uvs.append(uv)
    loft("CORPS", SKIN, rings, cols, uvs, closed=False)
    for i in range(34):                                         # crête dorsale d'épines-feuilles
        y = 1.0 + i * 1.22
        r = radius(y)
        h = r * (0.95 + 0.25 * math.sin(i * 1.3)) * (1 if y < 30 else 0.8)
        lv, lf, lt = G.leaf_shape(h, r * 0.2, 4, 0.5, -0.1)
        G.put("CORPS", SKIN, G.oriented(lv, (0, y, r * 1.02), (0, 0.75, 0.75), (0, -0.7, 0.7)), lf, np.array([np.append(mix(BACK * 1.5, lin("#7bdc6a"), t ** 1.6), 0) for t in lt]), np.tile((0.2, -0.6, 0.8), (len(lv), 1)))
    for i in range(24):                                         # chevrons de venin sur les flancs
        y = 1.6 + i * 1.55
        r = radius(y)
        for s in (-1, 1):
            pts = []
            for j in range(7):
                a = math.radians(-8 + 62 * j / 6)
                pts.append(Vector((s * math.cos(a) * r * 1.02, y + 0.55 * math.sin(j / 6 * math.pi) - 0.2, math.sin(a) * r * 1.02)))
            G.tube("CORPS", LIGHT, pts, [0.02, 0.07, 0.1, 0.11, 0.1, 0.07, 0.02], VENOM, 5, i, soft=True, wobble=0.05)


UPPER = [(0.9, 0.80, 0.84, -0.70), (0.2, 0.92, 0.92, -0.55), (-0.6, 1.32, 1.02, -0.34), (-1.3, 1.62, 1.14, -0.28), (-2.0, 1.52, 1.16, -0.24), (-2.7, 1.18, 0.98, -0.20),
         (-3.4, 0.92, 0.78, -0.16), (-4.0, 0.76, 0.66, -0.12), (-4.45, 0.54, 0.50, -0.04), (-4.7, 0.24, 0.30, 0.04), (-4.78, 0.02, 0.18, 0.16)]
LOWER = [(0.5, 0.80, -0.36, -0.86), (-0.5, 1.22, -0.36, -0.94), (-1.3, 1.46, -0.32, -0.92), (-2.0, 1.34, -0.28, -0.82), (-2.7, 1.04, -0.24, -0.70), (-3.4, 0.80, -0.20, -0.58),
         (-4.0, 0.62, -0.16, -0.48), (-4.35, 0.36, -0.13, -0.32), (-4.48, 0.02, -0.2, -0.22)]


def fine(sections, per=2):
    p = G.curve([Vector((a, b, c)) for a, b, c, _ in sections], per)
    q = G.curve([Vector((a, b, d)) for a, b, _, d in sections], per)
    return [(u.x, max(0.02, u.y), u.z, v.z) for u, v in zip(p, q)]


def half(chunk, sections, up, m=9):
    """Demi-crâne (calotte) et son palais."""
    rings, cols, roof, rcol, uvs = [], [], [], [], []
    for y, w, zt, zb in fine(sections):
        ring, col, uv = [], [], []
        edge = zb if up else zt
        far = zt if up else zb
        for k in range(m):
            a = math.pi * k / (m - 1)
            c, s = math.cos(a), math.sin(a)
            brow = 0.13 * math.exp(-((y + 2.25) / 0.55) ** 2) * math.exp(-((abs(c) - 0.72) / 0.2) ** 2) if up else 0
            keel = 0.07 * math.exp(-(c / 0.14) ** 2) * (1 if up else 0.4)
            p = (math.copysign(abs(c) ** 0.8, c) * w * (1 + brow), y, edge + (far - edge) * (s ** 0.72) * (1 + keel) + brow * 1.6)
            ring.append(p)
            t = s if up else 1 - s
            col.append((*np.clip(mix(SIDE * 1.1, BACK, min(1, s * 1.3)) if up else mix(SIDE, BELLY, min(1, s * 1.6)), 0, 1), 0))
            uv.append((k / (m - 1) * 5, y / 1.0))
        rings.append(ring)
        cols.append(col)
        uvs.append(uv)
        rr = [((-1 + 2 * k / 6) * w * 0.93, y + (0.05 if y < -4 else 0), edge + (0.22 if up else -0.16) * (1 - (-1 + 2 * k / 6) ** 2) * min(1, w)) for k in range(7)]
        roof.append(rr)
        d = max(0, min(1, (y + 3.4) / 3))
        rcol.append([(*np.clip(mix(lin("#e0608a"), MOUTH * 0.45, d), 0, 1), 0)] * 7)
    loft(chunk, SKIN, rings, cols, uvs, closed=False, flip=up)
    loft(chunk, SKIN, roof, rcol, [[(0, 0)] * 7] * len(roof), closed=False, flip=not up)


def head():
    half("Tete", UPPER, True)
    half("Machoire", LOWER, False)
    for s in (-1, 1):
        # yeux enfoncés sous l'arcade, pupille fendue, paupière d'écaille
        e = Vector((s * 1.14, -2.42, 0.62))
        out = Vector((s * 0.8, -0.52, 0.3)).normalized()
        G.blob("Tete", LIGHT, e, (0.33, 0.36, 0.33), 1, lin("#d8ff4a"), None, 3, 0.0, soft=True, ao=0.95)
        for k in range(5):
            u = (k - 2) / 2
            G.blob("Tete", SKIN, e + out * 0.30 + Vector((0, 0, u * 0.17)), (0.085 * (1.25 - abs(u)), 0.085 * (1.25 - abs(u)), 0.1), k, lin("#07040f"), None, 1, 0.0, soft=True)
        lid = G.curve([(s * 1.0, -3.0, 0.72), (s * 1.38, -2.75, 0.92), (s * 1.48, -2.25, 1.06), (s * 1.4, -1.7, 1.12), (s * 1.25, -1.2, 1.2)], 4)
        G.tube("Tete", SKIN, lid, [0.07 + 0.13 * math.sin(math.pi * i / len(lid)) for i in range(len(lid))], BACK * 1.6, 8, 2, soft=True)
        # cornes d'épine
        for (x, y, z, ln, r) in ((1.05, -1.2, 1.1, 2.3, 0.24), (0.55, -0.7, 1.12, 1.5, 0.17), (1.5, -0.85, 0.55, 1.5, 0.18)):
            horn = G.curve([(s * x, y, z), (s * (x + 0.2 * ln), y + 0.45 * ln, z + 0.4 * ln), (s * (x + 0.22 * ln), y + 0.95 * ln, z + 0.48 * ln)], 6)
            G.tube("Tete", SKIN, horn, [r * (1 - i / len(horn)) ** 0.8 + 0.01 for i in range(len(horn))], THORN, 7, 3, soft=True, wobble=0.05)
        # crocs et dents
        fang = G.curve([(s * 0.56, -3.75, -0.05), (s * 0.6, -3.95, -0.6), (s * 0.57, -3.85, -1.15), (s * 0.52, -3.6, -1.5)], 4)
        G.tube("Tete", SKIN, fang, [0.19 * (1 - i / len(fang)) ** 0.75 + 0.008 for i in range(len(fang))], lin("#fff6df"), 8, 4, soft=True, wobble=0.0)
        for i, y in enumerate((-3.2, -2.7, -2.2, -1.7)):
            w = 1.02 + 0.13 * i
            G.tube("Tete", SKIN, [Vector((s * w * 0.88, y, -0.12)), Vector((s * w * 0.88, y + 0.05, -0.4)), Vector((s * w * 0.86, y + 0.12, -0.55))], [0.08, 0.05, 0.01], lin("#fff6df"), 6, i, soft=True)
            G.tube("Machoire", SKIN, [Vector((s * w * 0.72, y - 0.1, -0.3)), Vector((s * w * 0.72, y - 0.06, 0.02)), Vector((s * w * 0.7, y, 0.16))], [0.07, 0.045, 0.01], lin("#fff6df"), 6, i, soft=True)
        G.blob("Tete", SKIN, (s * 0.34, -4.42, 0.36), (0.09, 0.07, 0.06), 2, lin("#0b0716"), None, 1, 0, soft=True)
        for i in range(3):
            G.tube("Machoire", SKIN, [Vector((s * (0.75 + 0.25 * i), -2.9 + i * 0.75, -0.72)), Vector((s * (0.85 + 0.28 * i), -2.6 + i * 0.75, -1.05)), Vector((s * (0.88 + 0.3 * i), -2.2 + i * 0.75, -1.25))], [0.13, 0.08, 0.01], THORN, 6, i, soft=True)
        # collerette : membrane tendue entre six rayons, comme une feuille morte veinée de venin
        bone = "Collerette_D" if s > 0 else "Collerette_G"
        root, rays = Vector((s * 1.05, 0.1, 0.2)), []
        for k in range(6):
            a = math.radians(-52 + 27 * k)
            ln = 3.1 - 0.24 * abs(k - 3)
            d = Vector((s * math.cos(a), 0.42, math.sin(a))).normalized()
            ray = G.curve([root + Vector((0, 0.1 * k - 0.2, 0.14 * k - 0.3)), root + d * ln * 0.5 + Vector((0, -0.12, 0.1)), root + d * ln + Vector((0, 0.35, 0))], 4)
            rays.append(ray)
            G.tube(bone, SKIN, ray, [0.13 * (1 - 0.85 * i / len(ray)) for i in range(len(ray))], THORN * 0.8, 6, k, soft=True)
        rings, cols = [], []
        for k in range(5):
            for q in range(4 if k < 4 else 5):
                t = q / 4
                row, col = [], []
                for i in range(len(rays[0])):
                    u = i / (len(rays[0]) - 1)
                    p = rays[k][i].lerp(rays[k + 1][i], t) - (rays[k][i] - root) * 0.2 * math.sin(math.pi * t) * u ** 2
                    row.append(p[:])
                    col.append((*np.clip(mix(lin("#3a1f52"), lin("#e2568f"), u ** 1.4) * (0.75 + 0.25 * abs(math.cos(t * math.pi))), 0, 1), 0))
                rings.append(row)
                cols.append(col)
        loft(bone, SKIN, rings, cols, [[(0, 0)] * len(rings[0])] * len(rings), closed=False)
    G.blob("Tete", LIGHT, (0, 0.0, -0.32), (0.55, 0.9, 0.22), 2, VENOM, None, 2, 0.1, soft=True, ao=0.9)     # gorge
    for i in range(3):                                          # rune du front : trois losanges de venin
        G.blob("Tete", LIGHT, (0, -1.0 - i * 0.62, 1.2 - 0.03 * i * i), (0.13 - 0.02 * i, 0.24, 0.05), i, VENOM, None, 1, 0, soft=True, ao=1)
    t = G.curve([(0, -1.6, -0.18), (0, -2.8, -0.12), (0, -3.9, -0.14), (0, -5.0, -0.2)], 5)
    for i, b in enumerate(("Langue_1", "Langue_2", "Langue_3")):
        seg = t[i * 5:i * 5 + 6]
        G.tube(b, SKIN, seg, [0.12 - 0.02 * i] * len(seg), lin("#ff3d7a"), 6, 0, soft=True, tip=False)
    for s in (-1, 1):
        G.tube("Langue_3", SKIN, G.curve([(0, -5.0, -0.2), (s * 0.14, -5.35, -0.2), (s * 0.34, -5.7, -0.12)], 4), [0.075, 0.07, 0.06, 0.05, 0.04, 0.03, 0.02, 0.015, 0.008], lin("#ff3d7a"), 6, 0, soft=True)


def scales():
    """Écailles en quinconce (512 px, raccordables) : couleur neutre et normales."""
    n, rep = 512, 4
    y, x = np.mgrid[0:n, 0:n] / n * rep
    h = np.zeros((n, n))
    for oy in range(-1, rep * 2 + 3):
        for ox in range(-1, rep + 2):
            cx, cy = ox + (oy % 2) * 0.5, oy * 0.5
            dx, dy = (x - cx) / 0.56, (y - cy) / 0.62
            d = np.abs(dx) ** 1.7 + np.abs(dy) ** 1.7
            z = np.where(d < 1, 0.35 + 0.65 * (1 - d) ** 0.55 + 0.32 * dy + 0.10 * np.exp(-(dx / 0.1) ** 2), 0)
            h = np.maximum(h, z)
    gx, gy = np.roll(h, -1, 1) - np.roll(h, 1, 1), np.roll(h, -1, 0) - np.roll(h, 1, 0)
    nrm = np.stack([-gx * 9, -gy * 9, np.ones_like(h)], -1)
    nrm /= np.linalg.norm(nrm, axis=-1, keepdims=True)
    a = np.clip(0.42 + 0.62 * h / h.max(), 0, 1)
    os.makedirs(ART + "/Textures", exist_ok=True)
    for name, data in (("T_Ecailles_A", np.stack([a, a, a], -1)), ("T_Ecailles_N", nrm * 0.5 + 0.5)):
        img = bpy.data.images.new(name, n, n)
        if name.endswith("N"):
            img.colorspace_settings.name = "Non-Color"
        img.pixels.foreach_set(np.concatenate([data, np.ones((n, n, 1))], -1).astype(np.float32).ravel())
        img.filepath_raw, img.file_format = f"{ART}/Textures/{name}.png", "PNG"
        img.save()


def skeleton(coll):
    arm = bpy.data.armatures.new("Venon_Squelette")
    ob = bpy.data.objects.new("Venon_Squelette", arm)
    coll.objects.link(ob)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")

    def bone(name, a, b, parent=None):
        e = arm.edit_bones.new(name)
        e.head, e.tail = a, b
        if parent:
            e.parent = arm.edit_bones[parent]
    bone("Racine", (0, 0, -3), (0, 1, -3))
    for i in range(BONES):
        y = LENGTH * i / (BONES - 1)
        bone(f"Corps_{i:02d}", (0, y, 0), (0, y + 0.6, 0), "Racine")
    bone("Tete", (0, 0, 0), (0, -1, 0), "Racine")
    bone("Machoire", (0, -0.2, -0.35), (0, -1.6, -0.5), "Tete")
    for s, n in ((1, "Collerette_D"), (-1, "Collerette_G")):
        bone(n, (s * 1.0, 0.1, 0.2), (s * 2.2, 0.5, 0.4), "Tete")
    bone("Langue_1", (0, -1.6, -0.18), (0, -2.7, -0.12), "Tete")
    bone("Langue_2", (0, -2.8, -0.12), (0, -3.8, -0.14), "Langue_1")
    bone("Langue_3", (0, -3.9, -0.14), (0, -4.9, -0.2), "Langue_2")
    bpy.ops.object.mode_set(mode="OBJECT")
    return ob


bpy.ops.wm.read_factory_settings(use_empty=True)
coll = bpy.data.collections.new("VENON")
bpy.context.scene.collection.children.link(coll)
scales()
body()
head()
parts = X.flush(coll, rendu.material)
rig = skeleton(coll)
for ob in parts.values():
    bone = ob.name.split("__")[0]
    ys = [v.co.y for v in ob.data.vertices]
    if bone != "CORPS":
        g = ob.vertex_groups.new(name=bone)
        zs = [v.co for v in ob.data.vertices]
        g.add(range(len(ys)), 1.0, "REPLACE")
        continue
    groups = [ob.vertex_groups.new(name=f"Corps_{i:02d}") for i in range(BONES)]
    for i, y in enumerate(ys):
        f = max(0.0, min(BONES - 1.001, y / LENGTH * (BONES - 1)))
        k = int(f)
        groups[k].add([i], 1 - (f - k), "REPLACE")
        groups[k + 1].add([i], f - k, "REPLACE")
bpy.ops.object.select_all(action="DESELECT")
obs = list(parts.values())
for ob in obs:
    ob.select_set(True)
bpy.context.view_layer.objects.active = obs[0]
bpy.ops.object.join()
mesh = bpy.context.view_layer.objects.active
mesh.name = "Venon"
mesh.parent = rig
mod = mesh.modifiers.new("Squelette", "ARMATURE")
mod.object = rig
print("VENON", sum(len(p.vertices) - 2 for p in mesh.data.polygons), "tris", len(mesh.data.materials), "matériaux")
out = os.path.join(BLENDER, "exports", "niveau_04_vivante")
os.makedirs(out, exist_ok=True)
vl = bpy.context.view_layer
vl.active_layer_collection = vl.layer_collection.children["VENON"]
bpy.ops.export_scene.fbx(filepath=out + "/venon.fbx", check_existing=False, use_active_collection=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                         object_types={"MESH", "ARMATURE"}, use_mesh_modifiers=False, mesh_smooth_type="OFF", colors_type="LINEAR", add_leaf_bones=False, bake_anim=False, armature_nodetype="NULL")
rendu.setup()
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(BLENDER, "levels", "venon.blend"), compress=True)
if "vue" in sys.argv:
    m = bpy.data.materials["M_Venon_Peau"]
    rendu.VIEWS.update(venon1=((0, -1, 0), (6.5, -10, 4.5)), venon2=((0, -1.6, 0), (0.5, -14, 1.5)), venon3=((0, 14, 0), (24, -14, 16)))
    pb = rig.pose.bones["Machoire"]
    pb.rotation_mode = "XYZ"
    pb.rotation_euler = (math.radians(34), 0, 0)
    for v in ("venon1", "venon2", "venon3"):
        rendu.view(v)

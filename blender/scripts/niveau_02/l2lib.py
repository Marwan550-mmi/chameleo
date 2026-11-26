"""Bibliothèque commune du générateur du niveau 2 de Chaméléo.

Collections, objets, maillages, géométrie 2D, matériaux, textures et rendus.
Aucune donnée de placement ici : voir l2layout.py.
"""
import math
import os
import random

import bpy
from mathutils import Vector, bvhtree, geometry, noise

LEVEL = "LEVEL_02"
SCENE_NAME = "Chameleo_Niveau02"
CATEGORIES = (
    "TERRAIN", "CLIFFS", "ROCKS", "WATER", "WATERFALLS", "VEGETATION",
    "WOODEN_STRUCTURES", "PLATFORMS", "OBSTACLES", "INTERACTIVE_ELEMENTS",
    "HIDDEN_ELEMENTS", "PLAYER_SPAWNS", "TEMPORARY_CHARACTERS", "FINAL_AREA",
    "LIGHTING", "CAMERA", "COLLISIONS",
)

SCRIPTS_DIR = os.path.dirname(os.path.abspath(__file__))
BLENDER_DIR = os.path.normpath(os.path.join(SCRIPTS_DIR, "..", ".."))
TEX_DIR = os.path.join(BLENDER_DIR, "textures", "niveau_02")
RENDER_DIR = os.path.join(BLENDER_DIR, "renders", "niveau_02")
EXPORT_DIR = os.path.join(BLENDER_DIR, "exports", "niveau_02")


# --------------------------------------------------------------- collections

def _ensure_child(parent, child):
    if parent.children.get(child.name) is None:
        parent.children.link(child)


def get_collection(name, parent=None):
    coll = bpy.data.collections.get(name) or bpy.data.collections.new(name)
    _ensure_child(parent if parent is not None else bpy.context.scene.collection, coll)
    return coll


def level_root():
    return get_collection(LEVEL)


def category(name):
    if name not in CATEGORIES:
        raise ValueError(f"Catégorie inconnue : {name}")
    return get_collection(name, level_root())


def tagged(cat_name, tag):
    """Sous-collection propre à un script : <tag>_<CATEGORIE>."""
    return get_collection(f"{tag}_{cat_name}", category(cat_name))


def reset_tag(tag):
    """Supprime toutes les sous-collections <tag>_* et leurs objets."""
    prefix = f"{tag}_"
    for coll in list(bpy.data.collections):
        if coll.name.startswith(prefix) and coll.name[len(prefix):] in CATEGORIES:
            for ob in list(coll.all_objects):
                bpy.data.objects.remove(ob, do_unlink=True)
            bpy.data.collections.remove(coll)
    purge_orphans()


def purge_orphans():
    for datas in (bpy.data.meshes, bpy.data.curves, bpy.data.lights, bpy.data.cameras):
        for block in list(datas):
            if block.users == 0:
                datas.remove(block)


# ------------------------------------------------------------------- objets

def new_object(name, data, coll, loc=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0), props=None):
    old = bpy.data.objects.get(name)
    if old is not None:
        bpy.data.objects.remove(old, do_unlink=True)
    ob = bpy.data.objects.new(name, data)
    ob.location = loc
    ob.rotation_euler = rot
    coll.objects.link(ob)
    for key, value in (props or {}).items():
        ob[key] = value
    return ob


def set_parent(child, parent):
    """Parente sans déplacer l'enfant (parent supposé sans parent lui-même)."""
    child.parent = parent
    child.matrix_parent_inverse = parent.matrix_basis.inverted()


def empty(name, coll, loc=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0), display="PLAIN_AXES",
          size=0.5, props=None, parent=None):
    ob = new_object(name, None, coll, loc, rot, props)
    ob.empty_display_type = display
    ob.empty_display_size = size
    if parent is not None:
        set_parent(ob, parent)
    return ob


def trigger_box(name, coll, center, size, props=None):
    """Volume de déclenchement : boîte filaire, jamais rendue."""
    sx, sy, sz = (s / 2.0 for s in size)
    mb = MeshBuilder()
    ids = [mb.vert((x, y, z)) for z in (-sz, sz) for y in (-sy, sy) for x in (-sx, sx)]
    for quad in ((0, 2, 3, 1), (4, 5, 7, 6), (0, 1, 5, 4), (2, 6, 7, 3), (0, 4, 6, 2), (1, 3, 7, 5)):
        mb.face([ids[i] for i in quad])
    ob = new_object(name, mb.build(name, []), coll, center, props=props)
    ob.display_type = "WIRE"
    ob.hide_render = True
    ob["collider"] = "trigger"
    return ob


# ------------------------------------------------------------------ maillages

class MeshBuilder:
    """Accumule sommets, faces, index de matériau et UV avant création du mesh."""

    def __init__(self):
        self.verts = []
        self.faces = []
        self.mats = []
        self.uvs = []

    def vert(self, co):
        self.verts.append((float(co[0]), float(co[1]), float(co[2])))
        return len(self.verts) - 1

    def face(self, idx, mat=0, uv=None):
        self.faces.append(tuple(idx))
        self.mats.append(mat)
        self.uvs.append(uv)

    def add(self, other, matrix=None, mat_map=None):
        base = len(self.verts)
        if matrix is None:
            self.verts.extend(other.verts)
        else:
            for co in other.verts:
                v = matrix @ Vector(co)
                self.verts.append((v.x, v.y, v.z))
        for f, m, uv in zip(other.faces, other.mats, other.uvs):
            self.faces.append(tuple(i + base for i in f))
            self.mats.append(mat_map[m] if mat_map else m)
            self.uvs.append(uv)

    def translate(self, offset):
        ox, oy, oz = offset
        self.verts = [(x + ox, y + oy, z + oz) for x, y, z in self.verts]
        return self

    def build(self, name, materials):
        me = bpy.data.meshes.get(name)
        if me is not None and me.users == 0:
            bpy.data.meshes.remove(me)
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.verts, [], self.faces)
        for mat in materials:
            me.materials.append(mat)
        if self.mats and materials:
            top = len(materials) - 1
            me.polygons.foreach_set("material_index", [min(m, top) for m in self.mats])
        if any(uv is not None for uv in self.uvs):
            flat = []
            for f, uv in zip(self.faces, self.uvs):
                if uv is None:
                    flat.extend((0.0, 0.0) * len(f))
                else:
                    for u, v in uv:
                        flat.extend((u, v))
            me.uv_layers.new(name="UVMap").data.foreach_set("uv", flat)
        me.validate(clean_customdata=False)
        me.update()
        shade_flat(me)
        return me


def shade_flat(me):
    if hasattr(me, "shade_flat"):
        me.shade_flat()
    else:
        me.polygons.foreach_set("use_smooth", [False] * len(me.polygons))


def mesh_object(name, mb, materials, coll, pivot=(0.0, 0.0, 0.0), rot=(0.0, 0.0, 0.0), props=None):
    """Crée un objet dont le pivot est `pivot` (sommets fournis en coordonnées monde)."""
    px, py, pz = pivot
    mb.translate((-px, -py, -pz))
    return new_object(name, mb.build(name, materials), coll, (px, py, pz), rot, props)


def mb_from_mesh(me):
    mb = MeshBuilder()
    mb.verts = [tuple(v.co) for v in me.vertices]
    uv_layer = me.uv_layers.active
    for poly in me.polygons:
        uv = [tuple(uv_layer.data[li].uv) for li in poly.loop_indices] if uv_layer else None
        mb.face(tuple(poly.vertices), poly.material_index, uv)
    return mb


# --------------------------------------------------------------- géométrie 2D

def n3(x, y, z=0.0):
    return noise.noise(Vector((x, y, z)))


def dist2(a, b):
    return math.hypot(a[0] - b[0], a[1] - b[1])


def resample(poly, step):
    out = []
    count = len(poly)
    for i in range(count):
        a, b = poly[i], poly[(i + 1) % count]
        k = max(1, math.ceil(dist2(a, b) / step))
        for j in range(k):
            t = j / k
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


def signed_area(poly):
    return 0.5 * sum(poly[i][0] * poly[(i + 1) % len(poly)][1] - poly[(i + 1) % len(poly)][0] * poly[i][1]
                     for i in range(len(poly)))


def ccw(poly):
    return list(poly) if signed_area(poly) > 0 else list(reversed(poly))


def centroid(poly):
    return (sum(p[0] for p in poly) / len(poly), sum(p[1] for p in poly) / len(poly))


def point_in_poly(x, y, poly):
    inside = False
    j = len(poly) - 1
    for i in range(len(poly)):
        xi, yi = poly[i]
        xj, yj = poly[j]
        if (yi > y) != (yj > y) and x < (xj - xi) * (y - yi) / ((yj - yi) or 1e-12) + xi:
            inside = not inside
        j = i
    return inside


def dist_to_segment(px, py, a, b):
    ax, ay = a
    bx, by = b
    dx, dy = bx - ax, by - ay
    length2 = dx * dx + dy * dy or 1e-12
    t = max(0.0, min(1.0, ((px - ax) * dx + (py - ay) * dy) / length2))
    return math.hypot(px - (ax + t * dx), py - (ay + t * dy)), t


def dist_to_poly(x, y, poly):
    return min(dist_to_segment(x, y, poly[i], poly[(i + 1) % len(poly)])[0] for i in range(len(poly)))


def vertex_normals(poly):
    """Normales extérieures (polygone CCW)."""
    count = len(poly)
    out = []
    for i in range(count):
        p0, p1, p2 = poly[i - 1], poly[i], poly[(i + 1) % count]
        n1 = Vector((p1[1] - p0[1], -(p1[0] - p0[0]))).normalized()
        n2 = Vector((p2[1] - p1[1], -(p2[0] - p1[0]))).normalized()
        n = n1 + n2
        out.append(n.normalized() if n.length > 1e-6 else n1)
    return out


def wobble(poly, amp, seed, freq=0.22):
    if amp <= 0:
        return list(poly)
    nrm = vertex_normals(poly)
    out = []
    s = 0.0
    for i, (x, y) in enumerate(poly):
        if i:
            s += dist2(poly[i - 1], poly[i])
        d = amp * 1.4 * n3(s * freq, seed * 3.17, 0.5)
        out.append((x + nrm[i].x * d, y + nrm[i].y * d))
    return out


def blob(cx, cy, rx, ry, n=36, rot=0.0, amp=0.07, seed=0):
    rng = random.Random(seed)
    ph = [rng.uniform(0.0, math.tau) for _ in range(3)]
    c, s = math.cos(rot), math.sin(rot)
    pts = []
    for i in range(n):
        t = math.tau * i / n
        k = 1.0 + amp * (math.sin(2 * t + ph[0]) + 0.6 * math.sin(3 * t + ph[1]) + 0.35 * math.sin(5 * t + ph[2]))
        x, y = rx * k * math.cos(t), ry * k * math.sin(t)
        pts.append((cx + x * c - y * s, cy + x * s + y * c))
    return pts


def rrect(x0, y0, x1, y1, r=2.5, amp=0.35, seed=0, step=1.5):
    r = max(0.2, min(r, (x1 - x0) / 2 - 0.05, (y1 - y0) / 2 - 0.05))
    pts = []
    for cx, cy, a0 in ((x1 - r, y0 + r, -90), (x1 - r, y1 - r, 0), (x0 + r, y1 - r, 90), (x0 + r, y0 + r, 180)):
        for k in range(5):
            a = math.radians(a0 + k * 22.5)
            pts.append((cx + r * math.cos(a), cy + r * math.sin(a)))
    return wobble(resample(pts, step), amp, seed)


def band(points, width, cap=6):
    """Contour CCW d'un chemin de largeur `width` autour d'une polyligne, bouts arrondis."""
    h = width / 2.0
    pts = [Vector(p[:2]) for p in points]
    left, right, dirs = [], [], []
    for i, p in enumerate(pts):
        if i == 0:
            d = (pts[1] - p).normalized()
        elif i == len(pts) - 1:
            d = (p - pts[i - 1]).normalized()
        else:
            d = ((p - pts[i - 1]).normalized() + (pts[i + 1] - p).normalized()).normalized()
        nl = Vector((-d.y, d.x))
        left.append(p + nl * h)
        right.append(p - nl * h)
        dirs.append(d)
    poly = [tuple(v) for v in right]
    a_end = math.atan2(dirs[-1].y, dirs[-1].x)
    for k in range(1, cap):
        a = a_end - math.pi / 2 + math.pi * k / cap
        poly.append((pts[-1].x + h * math.cos(a), pts[-1].y + h * math.sin(a)))
    poly.extend(tuple(v) for v in reversed(left))
    a_start = math.atan2(dirs[0].y, dirs[0].x)
    for k in range(1, cap):
        a = a_start + math.pi / 2 + math.pi * k / cap
        poly.append((pts[0].x + h * math.cos(a), pts[0].y + h * math.sin(a)))
    return ccw(poly)


def path_z(points3):
    """Fonction z(x, y) interpolée le long d'une polyligne 3D (rampes)."""
    segs = [(points3[i], points3[i + 1]) for i in range(len(points3) - 1)]

    def zf(x, y):
        best = None
        for a, b in segs:
            d, t = dist_to_segment(x, y, a[:2], b[:2])
            if best is None or d < best[0]:
                best = (d, a[2] + (b[2] - a[2]) * t)
        return best[1]
    return zf


def interior_points(poly, spacing, seed, margin_ratio=0.45):
    rng = random.Random(seed)
    xs = [p[0] for p in poly]
    ys = [p[1] for p in poly]
    pts = []
    y = min(ys) + spacing * 0.5
    row = 0
    while y < max(ys):
        x = min(xs) + spacing * (0.25 + 0.5 * (row % 2))
        while x < max(xs):
            jx = x + rng.uniform(-0.3, 0.3) * spacing
            jy = y + rng.uniform(-0.3, 0.3) * spacing
            if point_in_poly(jx, jy, poly) and dist_to_poly(jx, jy, poly) > spacing * margin_ratio:
                pts.append((jx, jy))
            x += spacing
        y += spacing * 0.87
        row += 1
    return pts


def triangulate_polygon(poly, spacing, seed):
    """Triangulation de Delaunay contrainte (contour + points intérieurs).

    Retourne (coords2d, triangles CCW, index de sortie des sommets du contour)."""
    count = len(poly)
    pts2 = [Vector(p) for p in poly] + [Vector(p) for p in interior_points(poly, spacing, seed)]
    vco, _edges, faces, origs, _oe, _of = geometry.delaunay_2d_cdt(pts2, [], [list(range(count))], 1, 1e-6, True)
    border = {}
    for i, ids in enumerate(origs):
        for o in ids:
            if o < count:
                border[o] = i
    tris = []
    for f in faces:
        f = list(f)
        a, b, c = vco[f[0]], vco[f[1]], vco[f[2]]
        if (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x) < 0:
            f.reverse()
        tris.append(f)
    return [(v.x, v.y) for v in vco], tris, border


# --------------------------------------------------------------------- sol

class Ground:
    """Lancer de rayons vers le bas sur les objets d'une ou plusieurs collections."""

    def __init__(self, collections):
        bpy.context.view_layer.update()
        verts, polys = [], []
        for coll in collections:
            for ob in coll.all_objects:
                if ob.type != "MESH" or ob.name.startswith("COL_"):
                    continue
                mw = ob.matrix_world
                base = len(verts)
                verts.extend(mw @ v.co for v in ob.data.vertices)
                polys.extend([base + i for i in p.vertices] for p in ob.data.polygons)
        self.tree = bvhtree.BVHTree.FromPolygons(verts, polys) if polys else None

    def hit(self, x, y, z_from=400.0):
        if self.tree is None:
            return None
        loc, nrm, _i, _d = self.tree.ray_cast(Vector((x, y, z_from)), Vector((0, 0, -1)))
        return (loc, nrm) if loc is not None else None

    def z(self, x, y, default=None):
        h = self.hit(x, y)
        return h[0].z if h else default


def scatter(poly, count, min_dist, seed, margin=0.6, avoid=(), tries=40):
    """Points aléatoires dans un polygone, espacés, hors des zones `avoid` (polygones)."""
    rng = random.Random(seed)
    xs = [p[0] for p in poly]
    ys = [p[1] for p in poly]
    pts = []
    for _ in range(count * tries):
        if len(pts) >= count:
            break
        x, y = rng.uniform(min(xs), max(xs)), rng.uniform(min(ys), max(ys))
        if not point_in_poly(x, y, poly) or dist_to_poly(x, y, poly) < margin:
            continue
        if any(point_in_poly(x, y, a) for a in avoid):
            continue
        if any(dist2((x, y), q) < min_dist for q in pts):
            continue
        pts.append((x, y))
    return pts


# --------------------------------------------------------------- matériaux

def srgb(hex_str):
    h = hex_str.lstrip("#")
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return tuple(out)


def M(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        raise KeyError(f"Matériau manquant : {name} (lancer 00_setup.py)")
    return mat


# ---------------------------------------------------------- caméras / rendus

def look_at(eye, target):
    return (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()


def camera(name, coll, eye, target, lens=35.0, ortho_scale=None, props=None):
    data = bpy.data.cameras.get(name)
    if data is not None and data.users == 0:
        bpy.data.cameras.remove(data)
    data = bpy.data.cameras.new(name)
    data.lens = lens
    data.clip_start = 0.1
    data.clip_end = 3000.0
    if ortho_scale:
        data.type = "ORTHO"
        data.ortho_scale = ortho_scale
    return new_object(name, data, coll, eye, look_at(eye, target), props)


def render_still(path, cam, res=(1920, 1080), samples=64):
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.resolution_percentage = 100
    sc.eevee.taa_render_samples = samples
    sc.render.image_settings.file_format = "PNG"
    sc.render.filepath = path
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.render.render(write_still=True)
    return path


def preview(path, eye, target, lens=35.0, res=(960, 540), samples=16):
    """Rendu rapide de contrôle depuis une caméra temporaire (supprimée ensuite)."""
    sc = bpy.context.scene
    previous = sc.camera
    cam = camera("__CAM_APERCU", sc.collection, eye, target, lens)
    try:
        render_still(path, cam, res, samples)
    finally:
        data = cam.data
        bpy.data.objects.remove(cam, do_unlink=True)
        bpy.data.cameras.remove(data)
        sc.camera = previous
    return path


def save():
    bpy.ops.wm.save_mainfile()
    return bpy.data.filepath

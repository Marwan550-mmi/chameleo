"""Bibliothèque de la refonte graphique des quatre maps (décembre 2026).

  - formes naturelles détaillées (MeshBuilder de l2lib) : rochers moussus, grands arbres à contreforts, conifères, fougères,
    racines et lianes qui épousent les falaises, stalactites, grappes de cristaux, îles flottantes, nuages ;
  - UV « boîte » en mètres sur tout le décor (projection selon l'axe dominant de chaque face) : les textures raccordables de
    Art/Refonte/Textures s'y posent sans étirement ; l'eau et les voiles gardent leurs UV ;
  - textures branchées sur les matériaux Blender (rendus de contrôle) avec le même pavage que dans Unity (SurfaceDetail.cs) ;
  - exécution d'un script d'étape existant (export) avec ses variables globales.
Utilisée par n1_refonte.py … n4_refonte.py ; ne modifie jamais les fichiers d'origine (travail sur niveau_0X_refonte.blend).
"""
import math
import os

import bmesh
import bpy
import numpy as np
from mathutils import Vector, bvhtree, noise

L = None                                                   # l2lib, lié par bind()
TEX_REL = "//../../unity/Chameleo/Assets/Chameleo/Art/Refonte/Textures"   # relatif aux .blend de blender/levels

# Familles de matières : préfixes de matériau -> (texture, mètres par motif, force du relief). Même table que SurfaceDetail.cs.
UNTEXTURED = ("M_Eau", "M_Cascade", "M_Ecume", "M_Brume", "M_Rayon", "M_Vent", "M_Etincelles", "M_Remous", "M_ArcEnCiel",
              "M_Lumi", "M_Rune", "M_Lanterne", "M_Fleur", "M_Esprit", "M_Yeux", "M_Trajet", "M_Alerte", "M_Source",
              "M_Metal", "M_Corde", "M_Banniere", "M_Soleil", "M_Poisson", "M_Predateur", "M_Rapace", "M_Flaque",
              "M_Pont_Cristal", "M_Champignon", "M_Bouclier", "M_Levier", "M_Ancrage", "M_RocherAppui", "M_Cernes")
FAMILIES = (
    (("M_Stalactite", "M_Stalagmite", "M_Roche_Grotte", "M_Paroi"), "Roche_Grotte", 3.0, 1.0),
    (("M_Sol_Grotte",), "Terre", 3.0, 0.9),
    (("M_Roche", "M_Menhir", "M_Pierre", "M_Caillou", "M_Montagne", "M_Hex_", "M_Dalle", "M_Rocher", "M_Fond_Bassin",
      "M_Lit_Riviere", "M_Falaise", "M_Fond_Ombre"), "Roche", 3.0, 1.0),
    (("M_Herbe",), "Herbe", 4.0, 0.8),
    (("M_Terre", "M_Chemin", "M_Sentier"), "Terre", 2.5, 1.0),
    (("M_Mousse",), "Mousse", 2.0, 0.8),
    (("M_Tronc", "M_Ecorce", "M_Racine", "M_Liane"), "Ecorce", 1.6, 1.0),
    (("M_Bois", "M_Souche", "M_Planche"), "Bois", 1.5, 0.8),
    (("M_Feuillage", "M_Feuille", "M_Pin", "M_Fougere", "M_Massette", "M_Roseau", "M_Nenuphar", "M_Tige"), "Feuillage", 2.0, 0.7),
    (("M_Nuage", "M_Neige"), "Nuage", 8.0, 0.5),
    (("M_Cristal",), "Cristal", 1.5, 0.8),
)


def bind(lib):
    global L
    L = lib


def family(name, cave=False):
    """(texture, mètres par motif, relief) d'un matériau, ou None (eau, voiles, lumineux, signaux de gameplay)."""
    if name.startswith(UNTEXTURED):
        return None
    for prefixes, tex, tile, bump in FAMILIES:
        if name.startswith(prefixes):
            return ("Roche_Grotte" if cave and tex == "Roche" else tex), tile, bump
    return None


# ------------------------------------------------------------------ bruit et conversions

def fbm(p, seed=0.0, octaves=3):
    s, a, f = 0.0, 1.0, 1.0
    off = Vector((seed * 17.31, seed * 9.77, seed * 4.13))
    for _ in range(octaves):
        s += a * noise.noise(p * f + off)
        a *= 0.5
        f *= 2.03
    return s


def bm_into(bm, mb, mat=0):
    base = len(mb.verts)
    bm.verts.index_update()
    for v in bm.verts:
        mb.vert(v.co)
    for f in bm.faces:
        mb.face([base + v.index for v in f.verts], mat)


def face_normal(mb, face):
    a, b, c = (Vector(mb.verts[i]) for i in face[:3])
    n = (b - a).cross(c - a)
    return n.normalized() if n.length > 1e-9 else Vector((0, 0, 1))


def paint_top(mb, first_face, mat, threshold=0.55, seed=0.0, jitter=0.18):
    """Matériau `mat` sur les faces tournées vers le ciel (mousse sur les rochers, herbe sur les îles)."""
    for i in range(first_face, len(mb.faces)):
        f = mb.faces[i]
        c = sum((Vector(mb.verts[k]) for k in f), Vector()) / len(f)
        if face_normal(mb, f).z > threshold + jitter * noise.noise(c * 0.8 + Vector((seed, 0, 0))):
            mb.mats[i] = mat


# ------------------------------------------------------------------ primitives organiques

def blob(mb, center, radii, seed, mat=0, subdiv=2, rough=0.28, freq=1.4, floor=None):
    """Volume organique : icosphère déformée par un bruit fractal ; `floor` aplatit le dessous (fraction du rayon vertical)."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)
    for v in bm.verts:
        d = v.co.normalized()
        k = 1.0 + rough * fbm(d * freq, seed, 3)
        p = Vector((d.x * radii[0], d.y * radii[1], d.z * radii[2])) * k
        if floor is not None:
            p.z = max(p.z, floor * radii[2])
        v.co = center + p
    first = len(mb.faces)
    bm_into(bm, mb, mat)
    bm.free()
    return first


def tube(mb, pts, radii, sides=8, mat=0, seed=0.0, wobble=0.12, cap=True):
    """Tube le long d'une polyligne (repère transporté), rayon variable, bosselé ; pointe fermée en bout."""
    n = len(pts)
    tangents = [(pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized() for i in range(n)]
    t0 = tangents[0]
    nrm = t0.cross(Vector((0, 0, 1)) if abs(t0.z) < 0.9 else Vector((1, 0, 0))).normalized()
    rings = []
    for p, t, r in zip(pts, tangents, radii):
        nrm = (nrm - t * nrm.dot(t)).normalized()
        bi = t.cross(nrm)
        ring = []
        for k in range(sides):
            a = math.tau * k / sides
            d = nrm * math.cos(a) + bi * math.sin(a)
            rr = r * (1.0 + wobble * noise.noise(p * 0.9 + d * 0.7 + Vector((seed, 0.0, 0.0))))
            ring.append(mb.vert(p + d * rr))
        rings.append(ring)
    for i in range(n - 1):
        for k in range(sides):
            k2 = (k + 1) % sides
            mb.face((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]), mat)
    if cap:
        tip = mb.vert(pts[-1] + tangents[-1] * radii[-1] * 0.8)
        for k in range(sides):
            mb.face((rings[-1][k], rings[-1][(k + 1) % sides], tip), mat)


def leaf(mb, base, direction, side, length, width, mat):
    """Feuille en losange (deux triangles), à double face côté Unity (matériaux de feuillage sans élimination)."""
    tip = base + direction * length
    mid = base + direction * length * 0.45
    a = mb.vert(base)
    b = mb.vert(mid + side * width)
    c = mb.vert(tip)
    d = mb.vert(mid - side * width)
    mb.face((a, b, c, d), mat)


# ------------------------------------------------------------------ éléments de décor

def rock(rng, size=1.0, squash=0.62, subdiv=2, moss="M_Mousse", rock_mat="M_Roche", rough=0.32):
    """Rocher facetté à la base aplatie ; dessus moussu si `moss`."""
    mb = L.MeshBuilder()
    seed = rng.random() * 100.0
    first = blob(mb, Vector((0, 0, size * squash * 0.3)), (size, size * rng.uniform(0.72, 1.05), size * squash), seed, 0,
                 subdiv, rough, 1.1, floor=-0.55)
    mats = [rock_mat]
    if moss:
        mats.append(moss)
        paint_top(mb, first, 1, 0.6, seed)
    return mb, mats


def big_tree(rng, height=16.0, trunk=0.8, leaves=("M_Feuillage_A", "M_Feuillage_B"), bark="M_Ecorce", roots=5, branches=4,
             canopy=1.0):
    """Grand arbre : tronc évasé, contreforts racinaires, branches et houppier en plusieurs masses."""
    mb = L.MeshBuilder()
    mats = [bark] + list(leaves)
    seed = rng.random() * 100.0
    lean = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0.0)) * 0.05 * height
    top = height * 0.68
    spine, radii = [], []
    for i in range(11):
        t = i / 10.0
        z = -0.6 + t * (top + 0.6)
        wig = Vector((noise.noise(Vector((t * 3.0, seed, 0.0))), noise.noise(Vector((seed, t * 3.0, 0.0))), 0.0)) * trunk * 0.3
        spine.append(Vector((lean.x * t * t + wig.x, lean.y * t * t + wig.y, z)))
        radii.append(trunk * (1.0 - 0.55 * t) * (1.0 + 1.1 * math.exp(-max(z, 0.0) / 1.1)))
    tube(mb, spine, radii, 12, 0, seed, 0.1, cap=False)
    for k in range(roots):
        a = math.tau * k / roots + rng.uniform(-0.35, 0.35)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        reach = trunk * rng.uniform(3.0, 4.6)
        pts = [d * (trunk * 0.55 + t * reach) + Vector((0, 0, trunk * 2.0 * (1.0 - t) ** 1.6 - 0.35 * t))
               for t in (j / 5.0 for j in range(6))]
        tube(mb, pts, [trunk * 0.5 * (1.0 - t) ** 0.9 + 0.05 for t in (j / 5.0 for j in range(6))], 7, 0, seed + k, 0.15)
    ends = [spine[-1] + Vector((0, 0, height * 0.06))]
    for k in range(branches):
        a = math.tau * k / branches + rng.uniform(-0.4, 0.4)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        h0 = rng.uniform(0.5, 0.78) * top
        u = (h0 + 0.6) / (top + 0.6)
        base = Vector((lean.x * u * u, lean.y * u * u, h0))
        length = height * rng.uniform(0.2, 0.32)
        pts = [base + d * length * t + Vector((0, 0, length * (0.55 * t + 0.15 * t * t))) for t in (j / 4.0 for j in range(5))]
        tube(mb, pts, [trunk * 0.36 * (1.0 - 0.7 * t) for t in (j / 4.0 for j in range(5))], 7, 0, seed + 10 + k, 0.1)
        ends.append(pts[-1])
    for e in ends:
        r = height * rng.uniform(0.15, 0.21) * canopy
        blob(mb, e + Vector((0, 0, r * 0.15)), (r, r * rng.uniform(0.85, 1.1), r * 0.7), seed + e.x, 1 + rng.randrange(len(leaves)),
             2, 0.3, 1.6)
        for _ in range(2):
            o = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-0.2, 0.5))).normalized() * r * 0.75
            blob(mb, e + o, (r * 0.62, r * 0.6, r * 0.5), seed + o.x, 1 + rng.randrange(len(leaves)), 2, 0.3, 1.8)
    return mb, mats


def pine(rng, height=9.0, bark="M_Ecorce", leaf_mat="M_Pin", tiers=5):
    """Conifère : tronc et étages de branches en couronnes dentelées qui retombent."""
    mb = L.MeshBuilder()
    seed = rng.random() * 100.0
    tube(mb, [Vector((0, 0, -0.3)), Vector((0, 0, height * 0.45))], [height * 0.035, height * 0.022], 6, 0, seed, 0.05, cap=False)
    for i in range(tiers):
        u = i / max(tiers - 1, 1)
        z0 = height * (0.2 + 0.62 * u)
        r = height * 0.3 * (1.0 - 0.72 * u) * rng.uniform(0.9, 1.1)
        h = height * (0.3 - 0.08 * u)
        apex = mb.vert((0, 0, z0 + h))
        ring = []
        for k in range(12):
            a = math.tau * k / 12 + rng.uniform(-0.08, 0.08)
            rr = r * (1.0 if k % 2 == 0 else 0.72)
            ring.append(mb.vert((math.cos(a) * rr, math.sin(a) * rr, z0 - (0.18 if k % 2 == 0 else 0.0) * r)))
        for k in range(12):
            mb.face((ring[k], ring[(k + 1) % 12], apex), 1)
        centre = mb.vert((0, 0, z0 + 0.05 * h))
        for k in range(12):
            mb.face((ring[(k + 1) % 12], ring[k], centre), 1)
    return mb, [bark, leaf_mat]


def fern(rng, fronds=8, length=0.9, mat="M_Fougere"):
    """Fougère : frondes arquées garnies de folioles de part et d'autre."""
    mb = L.MeshBuilder()
    for i in range(fronds):
        a = math.tau * i / fronds + rng.uniform(-0.25, 0.25)
        d = Vector((math.cos(a), math.sin(a), 0.0))
        side = Vector((-d.y, d.x, 0.0))
        ln = length * rng.uniform(0.75, 1.15)
        rise, droop = rng.uniform(0.5, 0.8), rng.uniform(0.45, 0.75)

        def at(t):
            return d * t * ln + Vector((0, 0, ln * (rise * math.sin(math.pi * t * 0.6) - droop * t * t * 0.6)))
        for j in range(1, 9):
            t = j / 9.0
            p, q = at(t), at(t + 1.0 / 9.0)
            fwd = (q - p).normalized()
            w = ln * 0.16 * (1.0 - t) + 0.02
            for s in (1, -1):
                leaf(mb, p, (side * s * 0.85 + fwd * 0.5).normalized(), fwd.cross(Vector((0, 0, 1))).normalized() * 0.4 + Vector((0, 0, 0.02)),
                     w * 1.6, w * 0.35, 0)
    return mb, [mat]


def hanging(mb, pts, rng, radius=0.09, mat=0, leaf_mat=None, leaf_size=0.22):
    """Racine ou liane le long d'une polyligne (qui épouse la falaise) ; feuilles alternées si `leaf_mat` (index)."""
    if len(pts) < 2:
        return
    n = len(pts)
    tube(mb, pts, [radius * (1.0 - 0.65 * i / (n - 1)) for i in range(n)], 5, mat, rng.random() * 50.0, 0.18)
    if leaf_mat is None:
        return
    for i in range(1, n):
        p = pts[i - 1].lerp(pts[i], rng.random())
        a = rng.uniform(0, math.tau)
        d = Vector((math.cos(a), math.sin(a), -0.4)).normalized()
        leaf(mb, p, d, Vector((-d.y, d.x, 0.0)).normalized(), leaf_size * rng.uniform(0.7, 1.2), leaf_size * 0.35, leaf_mat)


def stalactite(rng, length=3.0, radius=0.5, mat=0, up=False):
    """Stalactite (ou stalagmite si `up`) : cône annelé et bosselé, base évasée."""
    mb = L.MeshBuilder()
    sgn = 1.0 if up else -1.0
    steps = 7
    pts = [Vector((rng.uniform(-0.05, 0.05) * length * t, rng.uniform(-0.05, 0.05) * length * t, sgn * length * t - sgn * 0.3))
           for t in (i / steps for i in range(steps + 1))]
    radii = [radius * (1.0 - t) ** 1.25 * (1.0 + 0.6 * math.exp(-t * 6.0)) * (1.0 + 0.12 * math.sin(t * 19.0)) + 0.01
             for t in (i / steps for i in range(steps + 1))]
    tube(mb, pts, radii, 8, mat, rng.random() * 50.0, 0.16)
    return mb


def crystal_cluster(rng, count=5, size=1.0, mat=0):
    """Grappe de cristaux hexagonaux à pointe, inclinés en éventail."""
    mb = L.MeshBuilder()
    for i in range(count):
        a = math.tau * i / count + rng.uniform(-0.4, 0.4)
        tilt = 0.0 if i == 0 else rng.uniform(0.3, 0.75)
        d = Vector((math.cos(a) * math.sin(tilt), math.sin(a) * math.sin(tilt), math.cos(tilt)))
        ln = size * (1.6 if i == 0 else rng.uniform(0.6, 1.2))
        r = size * rng.uniform(0.16, 0.24) * (1.3 if i == 0 else 1.0)
        base = Vector((math.cos(a), math.sin(a), 0.0)) * size * 0.15 * (i > 0) - Vector((0, 0, 0.15 * size))
        tube(mb, [base, base + d * ln], [r, r * 0.92], 6, mat, 0.0, 0.0, cap=True)
    return mb


def island(rng, radius=4.0, depth=6.0, top="M_Herbe", rock_mat="M_Roche", roots="M_Racine"):
    """Île flottante : plateau herbeux bombé, cône rocheux renversé, racines qui pendent dessous."""
    mb = L.MeshBuilder()
    seed = rng.random() * 100.0
    first = blob(mb, Vector((0, 0, 0)), (radius, radius * rng.uniform(0.85, 1.0), radius * 0.22), seed, 1, 3, 0.18, 1.3, floor=-0.2)
    paint_top(mb, first, 0, 0.35, seed, 0.1)
    steps = 7
    spine = [Vector((rng.uniform(-0.1, 0.1) * radius * t, rng.uniform(-0.1, 0.1) * radius * t, -radius * 0.05 - depth * t))
             for t in (i / steps for i in range(steps + 1))]
    tube(mb, spine, [radius * 0.95 * (1.0 - t) ** 1.3 + 0.05 for t in (i / steps for i in range(steps + 1))], 14, 1, seed, 0.28)
    for k in range(rng.randint(3, 6)):
        a = rng.uniform(0, math.tau)
        r0 = radius * rng.uniform(0.25, 0.6)
        z0 = -depth * rng.uniform(0.15, 0.4)
        start = Vector((math.cos(a) * r0, math.sin(a) * r0, z0))
        ln = depth * rng.uniform(0.4, 0.9)
        pts = [start + Vector((math.sin(t * 3.0 + k) * 0.3, math.cos(t * 2.0 + k) * 0.3, -ln * t)) for t in (j / 5.0 for j in range(6))]
        hanging(mb, pts, rng, radius * 0.035, 2)
    return mb, [top, rock_mat, roots]


def cloud(rng, size=6.0, mat=0, puffs=7):
    """Nuage : masses arrondies aplaties, plus denses au centre."""
    mb = L.MeshBuilder()
    seed = rng.random() * 100.0
    for i in range(puffs):
        o = Vector((rng.uniform(-1, 1) * size, rng.uniform(-0.6, 0.6) * size, rng.uniform(0, 0.25) * size)) * (0.2 if i == 0 else 0.7)
        r = size * rng.uniform(0.35, 0.6) * (1.3 if i == 0 else 1.0)
        blob(mb, o, (r, r * 0.85, r * 0.55), seed + i, mat, 2, 0.12, 1.2, floor=-0.25)
    return mb


# ------------------------------------------------------------------ placement

class Hits:
    """Lancers de rayons (bas, horizontaux) sur des objets du décor, avec le nom de l'objet touché."""

    def __init__(self, objects):
        bpy.context.view_layer.update()
        verts, polys, owner = [], [], []
        for ob in objects:
            if ob.type != "MESH" or ob.name.startswith("COL_"):
                continue
            mw = ob.matrix_world
            base = len(verts)
            verts.extend(mw @ v.co for v in ob.data.vertices)
            for p in ob.data.polygons:
                polys.append([base + i for i in p.vertices])
                owner.append(ob.name)
        self.owner = owner
        self.tree = bvhtree.BVHTree.FromPolygons(verts, polys) if polys else None

    def cast(self, origin, direction, distance=1e4):
        if self.tree is None:
            return None
        loc, nrm, idx, _d = self.tree.ray_cast(Vector(origin), Vector(direction).normalized(), distance)
        return (loc, nrm, self.owner[idx]) if loc is not None else None

    def down(self, x, y, z_from=200.0):
        return self.cast((x, y, z_from), (0, 0, -1))


def hug(hits, x, y_far, toward, z_top, length, step=0.45, gap=0.1, max_reach=14.0):
    """Polyligne qui descend le long d'une paroi : lancers horizontaux depuis l'extérieur (`toward` : direction de la paroi)."""
    pts = []
    z = z_top
    toward = Vector(toward).normalized()
    origin = Vector((x, y_far, 0.0))
    while z > z_top - length:
        h = hits.cast(Vector((origin.x, origin.y, z)), toward, max_reach)
        if h is None:
            break
        pts.append(h[0] + h[1] * gap)
        z -= step
    return pts


# ------------------------------------------------------------------ UV boîte et textures

def textured(mat, cave=False):
    return mat is not None and family(mat.name, cave) is not None


def box_uv(objects, cave=False):
    """UV en mètres par projection boîte (axe dominant de chaque face, coordonnées monde) sur les faces de matériau texturé.
    Les autres faces (eau, voiles) gardent leurs UV. Un maillage partagé n'est traité qu'une fois."""
    done, faces = set(), 0
    for ob in objects:
        me = ob.data if ob.type == "MESH" else None
        if me is None or me.name in done or not me.polygons:
            continue
        done.add(me.name)
        flags = np.array([textured(m, cave) for m in me.materials] or [False], dtype=bool)
        mi = np.zeros(len(me.polygons), dtype=np.int32)
        me.polygons.foreach_get("material_index", mi)
        poly_on = flags[np.clip(mi, 0, len(flags) - 1)]
        if not poly_on.any():
            continue
        mw = np.array(ob.matrix_world)
        co = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3) @ mw[:3, :3].T + mw[:3, 3]
        nrm = np.empty(len(me.polygons) * 3)
        me.polygons.foreach_get("normal", nrm)
        nrm = nrm.reshape(-1, 3) @ mw[:3, :3].T
        totals = np.empty(len(me.polygons), dtype=np.int32)
        me.polygons.foreach_get("loop_total", totals)
        lv = np.empty(len(me.loops), dtype=np.int32)
        me.loops.foreach_get("vertex_index", lv)
        poly_of_loop = np.repeat(np.arange(len(me.polygons)), totals)
        p = co[lv]
        axis = np.abs(nrm).argmax(axis=1)[poly_of_loop]
        u = np.where(axis == 0, p[:, 1], p[:, 0])
        v = np.where(axis == 2, p[:, 1], p[:, 2])
        layer = me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap")
        uv = np.empty(len(me.loops) * 2)
        layer.data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        on = poly_on[poly_of_loop]
        uv[on, 0] = u[on]
        uv[on, 1] = v[on]
        layer.data.foreach_set("uv", uv.ravel())
        faces += int(poly_on.sum())
    return faces


def _image(name, data):
    path = f"{TEX_REL}/T_{name}_{'N' if data else 'A'}.png"
    img = bpy.data.images.get(os.path.basename(path)) or bpy.data.images.load(path, check_existing=True)
    img.colorspace_settings.name = "Non-Color" if data else "sRGB"
    return img


def _socket(sockets, name, kind):
    return next(s for s in sockets if s.name == name and s.type == kind)


def texture_materials(cave=False):
    """Branche couleur (multipliée) et relief des textures de la refonte sur les matériaux Blender (rendus de contrôle)."""
    count = 0
    for mat in bpy.data.materials:
        fam = family(mat.name, cave)
        if not fam or not mat.use_nodes or "REF_Albedo" in mat.node_tree.nodes:
            continue
        nt = mat.node_tree
        bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
        if bsdf is None:
            continue
        tex, tile, bump = fam
        uv = nt.nodes.new("ShaderNodeUVMap")
        uv.uv_map = "UVMap"
        mp = nt.nodes.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1.0 / tile, 1.0 / tile, 1.0)
        nt.links.new(uv.outputs["UV"], mp.inputs["Vector"])
        alb = nt.nodes.new("ShaderNodeTexImage")
        alb.name = "REF_Albedo"
        alb.image = _image(tex, False)
        nt.links.new(mp.outputs["Vector"], alb.inputs["Vector"])
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = "RGBA"
        mix.blend_type = "MULTIPLY"
        mix.inputs["Factor"].default_value = 1.0
        base = bsdf.inputs["Base Color"]
        a_in = _socket(mix.inputs, "A", "RGBA")
        if base.is_linked:
            nt.links.new(base.links[0].from_socket, a_in)
        else:
            a_in.default_value = base.default_value
        nt.links.new(alb.outputs["Color"], _socket(mix.inputs, "B", "RGBA"))
        nt.links.new(_socket(mix.outputs, "Result", "RGBA"), base)
        if not bsdf.inputs["Normal"].is_linked:
            nimg = nt.nodes.new("ShaderNodeTexImage")
            nimg.image = _image(tex, True)
            nt.links.new(mp.outputs["Vector"], nimg.inputs["Vector"])
            nm = nt.nodes.new("ShaderNodeNormalMap")
            nm.inputs["Strength"].default_value = bump
            nt.links.new(nimg.outputs["Color"], nm.inputs["Color"])
            nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        count += 1
    return count


# ------------------------------------------------------------------ étapes existantes

def run_step(path, **extra):
    """Exécute un script d'étape (ex. 03_finitions.py) avec ses variables globales (EXPORT_DIR, EXPORT_PREFIX…)."""
    g = {"__file__": path, "__name__": "__refonte__"}
    g.update(extra)
    with open(path, encoding="utf-8") as f:
        exec(compile(f.read(), path, "exec"), g)
    return g.get("RESULT")


def stats(root):
    objs = [o for o in root.all_objects if o.type == "MESH" and not o.hide_render]
    return {"objets": len(objs), "triangles": sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs)}


# ------------------------------------------------------------------ habillage générique des parois

def wall_faces(objects, facing, band, z_range, area_min=0.6, min_dot=0.35):
    """Faces verticales tournées vers `facing` (vers la caméra), dans la bande jouable `band(x, y)` : (centre, normale, haut)."""
    facing = Vector(facing).normalized()
    out = []
    for ob in objects:
        if ob.type != "MESH":
            continue
        mw = ob.matrix_world
        rot = mw.to_3x3()
        verts = ob.data.vertices
        for p in ob.data.polygons:
            n = (rot @ p.normal).normalized()
            if abs(n.z) > 0.35 or n.dot(facing) < min_dot or p.area < area_min:
                continue
            c = mw @ p.center
            if not (z_range[0] < c.z < z_range[1]) or not band(c.x, c.y):
                continue
            out.append((c, n, max((mw @ verts[i].co).z for i in p.vertices)))
    return out


def dress_walls(mb, hits, faces, rng, density=0.25, root=0, vine=1, leaves=2, spacing=1.3):
    """Racines (sans feuilles) et lianes feuillues qui descendent le long des parois choisies, en épousant leur relief."""
    placed, count = [], 0
    for c, n, top in faces:
        if rng.random() > density or any((c.xy - q).length < spacing for q in placed):
            continue
        side = Vector((-n.y, n.x, 0.0)) * rng.uniform(-0.4, 0.4)
        pts, z = [], top - 0.15
        length = rng.uniform(1.8, 6.0)
        while z > top - length:
            o = Vector((c.x, c.y, z)) + side + n * 2.0
            h = hits.cast(o, -n, 4.0)
            if h is None:
                break
            pts.append(h[0] + h[1] * 0.08 + Vector((math.sin(z * 1.7 + c.x) * 0.1, 0.0, 0.0)))
            z -= 0.45
        if len(pts) < 3:
            continue
        if rng.random() < 0.45:
            hanging(mb, pts, rng, rng.uniform(0.06, 0.12), root)
        else:
            hanging(mb, pts, rng, rng.uniform(0.025, 0.04), vine, leaf_mat=leaves, leaf_size=0.28)
        placed.append(c.xy.copy())
        count += 1
    return count


# ------------------------------------------------------------------ export vers un dossier de refonte

INTERACTIVE = ("INT_", "TRIGGER_", "PATH_", "SPAWN_", "PLACEHOLDER_")


def _interactive(ob):
    while ob is not None:
        if ob.name.startswith(INTERACTIVE):
            return True
        ob = ob.parent
    return False


def export_split(export_dir, prefix, excluded_categories=("TEMPORARY_CHARACTERS", "CAMERA")):
    """Décor / interactifs / collisions en trois FBX (mêmes réglages que les exports d'origine), vers `export_dir`."""
    os.makedirs(export_dir, exist_ok=True)
    excluded = set()
    for cat in excluded_categories:
        excluded.update(L.category(cat).all_objects)
    sets = {"environment": [], "interactive": [], "collisions": []}
    for ob in L.level_root().all_objects:
        if ob in excluded or ob.type not in {"MESH", "EMPTY", "LIGHT"}:
            continue
        if ob.name.startswith("COL_"):
            sets["collisions"].append(ob)
        elif _interactive(ob):
            if ob.type != "LIGHT":
                sets["interactive"].append(ob)
        else:
            sets["environment"].append(ob)
    report, vl = {}, bpy.context.view_layer
    for name, objects in sets.items():
        tmp = bpy.data.collections.new(f"__EXPORT_{name}")
        bpy.context.scene.collection.children.link(tmp)
        prev = vl.active_layer_collection
        try:
            for ob in objects:
                tmp.objects.link(ob)
            vl.active_layer_collection = vl.layer_collection.children[tmp.name]
            path = os.path.join(export_dir, f"{prefix}_{name}.fbx")
            bpy.ops.export_scene.fbx(filepath=path, check_existing=False, use_selection=False, use_visible=False,
                                     use_active_collection=True, global_scale=1.0, apply_unit_scale=True,
                                     apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True,
                                     object_types={"MESH", "EMPTY", "LIGHT"}, use_mesh_modifiers=True, mesh_smooth_type="FACE",
                                     use_tspace=False, use_custom_props=True, add_leaf_bones=False, bake_anim=False,
                                     path_mode="RELATIVE", embed_textures=False)
            report[name] = (len(objects), round(os.path.getsize(path) / 1e6, 2))
        finally:
            vl.active_layer_collection = prev
            bpy.data.collections.remove(tmp)
    return report

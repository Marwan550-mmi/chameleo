"""Map 1 « La grande forêt » : ruisseaux colorés, sources lumineuses et petites cascades (décembre 2026).

Couche de décor séparée, sur la copie de travail niveau_01_vivante.blend (copie de niveau_01_refonte.blend, qui reste intacte) :
  - quatre ruisseaux, un par couleur de la famille, sur les côtés des plateaux (jamais sur le chemin ni sur un mécanisme) ;
  - chacun naît d'une source : vasque bordée de pierres moussues et grappe de cristaux de sa couleur, qui éclaire l'eau ;
  - il serpente entre galets, mousses, fougères et fleurs de sa couleur, puis tombe du bord du plateau en petite cascade
    jusqu'à la rivière, où naît un rond d'écume ;
  - tracés relevés sur la carte réelle du sol (rayons vers le bas, collisions masquées), hors du chemin, des arbres et des
    mécanismes : bleu au départ, côté droit, jusqu'au canyon des pierres de couleur ; orange sur la rive d'arrivée, des rochers au
    creux du ravin ; vert au sud de la grande rive, jusqu'au rebord ; violet dans la clairière du cœur, qui tombe derrière le cristal.
  - toute eau sans sol dessous est refusée (le script s'arrête et liste les points) : aucun ruisseau ne flotte dans le vide.
Aucune collision, aucun changement du parcours. L'eau porte des UV en mètres le long du courant (v) et en travers (u) : le shader
« Chameleo/Ruisseau » de Unity y fait couler la lumière.

Lancement : Blender -b levels/niveau_01_vivante.blend --python scripts/refonte/n1_ruisseaux.py
Export : blender/exports/niveau_01_vivante/niveau_01_ruisseaux.fbx (mêmes réglages que 03_finitions.py).
"""
import importlib
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)
for _p in (HERE, os.path.join(SCRIPTS, "niveau_01"), os.path.join(SCRIPTS, "reprise")):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import l1base  # noqa: E402
import rflib  # noqa: E402
import rlib  # noqa: E402

for _m in (l1base, rlib, rflib):
    importlib.reload(_m)
B = l1base
L = B.L
rlib.bind(B)
rflib.bind(L)
bpy, Vector = B.bpy, B.Vector

TAG = "RUI"
COPY = "niveau_01_vivante"
EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", COPY)
EXPORT_NAME = "niveau_01_ruisseaux"
RIVER_Z = -6.0
STEP = 0.3                          # pas du tracé (m)

# tracés (x, y) en coordonnées Blender, de la source vers l'aval ; le dernier segment est prolongé jusqu'au bord du plateau.
# Le vert passe à l'est des buissons de camouflage (Z3_Decor_*), le violet au sud de la salle du cœur, à distance des socles.
STREAMS = [
    {"color": "Bleu", "hex": "#3E8BFF", "flower": "M_Fleur_Bleue", "width": 0.6, "seed": 1,
     "pts": [(-10.6, -6.0), (-9.4, -5.3), (-8.0, -6.0), (-6.6, -6.7), (-5.3, -7.5), (-4.2, -7.7), (-3.2, -7.3), (-2.6, -7.0)]},
    {"color": "Orange", "hex": "#FF8A2A", "flower": "M_Fleur_Orange", "width": 0.6, "seed": 2,
     "pts": [(29.2, -5.4), (28.0, -5.0), (26.6, -5.6), (25.0, -4.9), (23.6, -4.0), (22.4, -4.1)]},
    {"color": "Vert", "hex": "#45D45A", "flower": "M_Fleur_Jaune", "width": 0.65, "seed": 3,
     "pts": [(51.0, -2.4), (51.6, -3.4), (51.0, -4.6), (51.8, -5.6), (52.6, -6.6), (53.0, -7.6)]},
    {"color": "Violet", "hex": "#A766FF", "flower": "M_Fleur_Violette", "width": 0.6, "seed": 4,
     "pts": [(121.3, -2.9), (122.3, -2.3), (123.3, -2.1), (124.3, -1.6), (125.2, -1.4)]},
]


def C(cat):
    return B.coll(cat, TAG)


def check_copy():
    if not bpy.data.filepath.endswith(f"{COPY}.blend"):
        raise SystemExit(f"n1_ruisseaux : à lancer sur la copie de travail {COPY}.blend (les originaux ne sont pas touchés)")


def materials():
    for s in STREAMS:
        c = s["hex"]
        rlib.ensure_material(f"M1_Ruisseau_{s['color']}", c, rough=0.08, emission=c, strength=0.8, alpha=0.82, method="BLENDED")
        rlib.ensure_material(f"M1_Cascade_{s['color']}", c, rough=0.08, emission=c, strength=1.2, alpha=0.75, method="BLENDED")
        rlib.ensure_material(f"M1_Cristal_{s['color']}", c, rough=0.15, emission=c, strength=3.0)
    rlib.ensure_material("M1_Berge_Ruisseau", "#4A3A2C", rough=0.95, variation="#3B5A3A", var_scale=0.4)
    rlib.ensure_material("M1_Galet", "#9E9A92", rough=0.8, variation="#7F8A86", var_scale=0.5)
    rlib.ensure_material("M1_Ecume_Ruisseau", "#F4FBFF", rough=0.3, emission="#FFFFFF", strength=0.4, alpha=0.6, method="BLENDED")
    rlib.ensure_material("M_Fleur_Orange", "#FF9B45", rough=0.6)
    rlib.ensure_material("M_Champignon_Lumineux", "#9EF0FF", rough=0.4, emission="#7FE8FF", strength=1.5)


# ------------------------------------------------------------------ tracé

def catmull(pts, step):
    """Courbe lisse passant par les points, échantillonnée tous les `step` mètres."""
    P = [Vector((p[0], p[1], 0.0)) for p in pts]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        n = max(2, int((p2 - p1).length / step))
        for k in range(n):
            t = k / n
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    out.append(P[-2])
    return out


def ground_z(ground, x, y):
    """Hauteur du sol du plateau (|z| ≤ 0,6, pente douce acceptée), sinon None (vide, paroi, rebord)."""
    h = ground.hit(x, y, 2.0)
    if h is None or abs(h[0].z) > 0.6 or abs(h[1].z) < 0.45:
        return None
    return h[0].z


def check_ground(ground, s, fr):
    """Refuse un tracé dont le milieu de l'eau n'a pas de sol dessous."""
    missing = [(round(p.x, 1), round(p.y, 1)) for p, _side, _fwd in fr if ground_z(ground, p.x, p.y) is None]
    if missing:
        raise SystemExit(f"n1_ruisseaux : ruisseau {s['color']} sans sol en {len(missing)} points : {missing[:8]}")


def extend_to_edge(ground, pts):
    """Prolonge le tracé dans la direction du dernier segment jusqu'au bord du plateau : (tracé, point du bord, direction)."""
    a, b = Vector((*pts[-2], 0)), Vector((*pts[-1], 0))
    d = (b - a).normalized()
    p = b.copy()
    for _ in range(200):
        q = p + d * 0.1
        if ground_z(ground, q.x, q.y) is None:
            break
        p = q
    return pts + [(p.x, p.y)], p, d


def frames(dense):
    out = []
    for i, p in enumerate(dense):
        q = dense[min(i + 1, len(dense) - 1)] - dense[max(i - 1, 0)]
        if q.length < 1e-6:
            q = Vector((1, 0, 0))
        q.normalize()
        out.append((p, Vector((-q.y, q.x, 0)), q))
    return out


def width_at(s, base):
    """Mince à la source, plus large en aval ; ondulation douce."""
    k = min(1.0, s / 2.5)
    return base * (0.55 + 0.45 * k) * (1.0 + 0.12 * math.sin(s * 1.7))


# ------------------------------------------------------------------ eau, berges, cascade

def strip_faces(mb, rows, mat):
    for r0, r1 in zip(rows, rows[1:]):
        for k in range(2):
            a, b, c, d = r0[k], r0[k + 1], r1[k + 1], r1[k]
            mb.face((a[0], b[0], c[0], d[0]), mat, uv=[(a[1], a[2]), (b[1], b[2]), (c[1], c[2]), (d[1], d[2])])


def ribbon_mesh(ground, fr, base, lift, extra, mat):
    """Ruban qui épouse le sol : 3 sommets en travers (le milieu un peu plus bas), UV en mètres (v le long du courant)."""
    mb = L.MeshBuilder()
    rows, s, prev = [], 0.0, None
    for p, side, _fwd in fr:
        if prev is not None:
            s += (p - prev).length
        prev = p
        w = width_at(s, base) * 0.5 + extra
        row = []
        for k, off in enumerate((-1.0, 0.0, 1.0)):
            q = p + side * off * w
            z = ground_z(ground, q.x, q.y)
            if z is None:
                z = ground_z(ground, p.x, p.y)                 # berge au-dessus du vide : hauteur du milieu (vérifié)
            row.append((mb.vert((q.x, q.y, z + lift - (0.01 if k == 1 else 0.0))), k * 0.5, s))
        rows.append(row)
    strip_faces(mb, rows, mat)
    return mb, s


def pool_mesh(center, z, radius, mat, seed, fwd):
    """Vasque de la source : disque irrégulier ; UV dans le sens du ruisseau (u en travers, v vers l'aval), comme si le
    ruisseau s'élargissait : le courant sort de la vasque, les rives s'adoucissent, pas de couture."""
    rng = random.Random(seed)
    side = Vector((-fwd.y, fwd.x, 0.0))
    span = radius * 1.12 * 2.0

    def uv(p):
        rel = Vector((p[0] - center.x, p[1] - center.y, 0.0))
        return (0.5 + rel.dot(side) / span, rel.dot(fwd))

    mb = L.MeshBuilder()
    c = mb.vert((center.x, center.y, z))
    n = 14
    ring = []
    for i in range(n):
        a = math.tau * i / n
        r = radius * rng.uniform(0.85, 1.12)
        ring.append(mb.vert((center.x + math.cos(a) * r, center.y + math.sin(a) * r, z)))
    for i in range(n):
        j = (i + 1) % n
        mb.face((c, ring[i], ring[j]), mat, uv=[uv(center), uv(mb.verts[ring[i]]), uv(mb.verts[ring[j]])])
    return mb


def fall_point(edge, d, z0, t):
    """Trajectoire de la lame d'eau (t de 0 au bord à 1 dans la rivière) : elle bascule puis s'écarte un peu de la paroi."""
    out = 0.2 + 0.4 * math.sin(min(1.0, t * 4.0) * math.pi * 0.5) + 1.4 * t * t
    p = edge + d * out
    return Vector((p.x, p.y, z0 + 0.02 - (z0 - RIVER_Z + 0.1) * (t ** 1.35)))


def fall_end(landing, edge, d, z0):
    """Premier obstacle sur la trajectoire (corniche, rocher, fond du creux) ; sinon la rivière. Renvoie (t, z)."""
    n = 96
    prev = fall_point(edge, d, z0, 0.0)
    for i in range(1, n + 1):
        t = i / n
        p = fall_point(edge, d, z0, t)
        h = landing.hit(p.x, p.y, prev.z + 0.05)
        if h is not None and h[0].z >= p.z and t > 0.03:
            return t, h[0].z
        prev = p
    return 1.0, RIVER_Z


def cascade_path(landing, edge, d, z0):
    """Cascade en escalier : chute jusqu'au premier obstacle (sommet de colonne, rocher), traversée du replat, nouvelle chute…
    jusqu'à la rivière (au plus quatre marches). Renvoie la ligne médiane et la hauteur du pied."""
    pts, e, z = [], edge.copy(), z0
    for _step in range(4):
        t_end, z_hit = fall_end(landing, e, d, z)
        n = max(4, int(16 * t_end + 0.5))
        for i in range(n + 1):
            p = fall_point(e, d, z, t_end * i / n)
            if i == n:
                p.z = z_hit + 0.02
            pts.append(p)
        if t_end >= 1.0:
            return pts, RIVER_Z
        q = pts[-1].copy()
        for k in range(30):                                   # l'eau court sur le replat jusqu'à son bord
            nxt = q + d * 0.1
            h = landing.hit(nxt.x, nxt.y, q.z + 0.3)
            if h is None or h[0].z < q.z - 0.15:
                break
            q = Vector((nxt.x, nxt.y, h[0].z + 0.02))
            if k % 3 == 2:
                pts.append(q.copy())
        if (q - pts[-1]).length > 1e-3:
            pts.append(q.copy())
        e, z = Vector((q.x, q.y, 0.0)), q.z
    return pts, pts[-1].z - 0.02


def cascade_mesh(pts, d, base, mat):
    mb = L.MeshBuilder()
    side = Vector((-d.y, d.x, 0))
    rows, s, prev = [], 0.0, None
    z_top = pts[0].z
    for p in pts:
        if prev is not None:
            s += (p - prev).length
        prev = p
        w = base * 0.5 * (0.9 + 0.5 * min(1.0, (z_top - p.z) / 6.0))
        rows.append([(mb.vert(p + side * off * w), k * 0.5, s) for k, off in enumerate((-1.0, 0.0, 1.0))])
    strip_faces(mb, rows, mat)
    return mb


def foam_mesh(center, radius, mat, seed):
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    for k in range(3):
        c = center + Vector((rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), 0.02 * k))
        r = radius * rng.uniform(0.6, 1.0)
        n = 10
        ci = mb.vert(c)
        ring = [mb.vert((c.x + math.cos(math.tau * i / n) * r * rng.uniform(0.8, 1.1),
                         c.y + math.sin(math.tau * i / n) * r * rng.uniform(0.8, 1.1), c.z)) for i in range(n)]
        for i in range(n):
            mb.face((ci, ring[i], ring[(i + 1) % n]), mat, uv=[(0.5, 0.0), (0.0, r), (0.0, r)])
    return mb


# ------------------------------------------------------------------ habillage

def dress(ground, s, fr, merged, rng):
    """Galets sur les berges, mousse, fougères, fleurs de la couleur du ruisseau."""
    key_rock, key_veg = f"RUI_Galets_{s['color']}", f"RUI_Rives_{s['color']}"
    dist, prev = 0.0, None
    next_pebble, next_fern, next_flower = 0.3, 1.2, 0.8
    for p, side, fwd in fr:
        if prev is not None:
            dist += (p - prev).length
        prev = p
        w = width_at(dist, s["width"]) * 0.5
        if dist >= next_pebble:
            next_pebble = dist + rng.uniform(0.25, 0.55)
            for sgn in (-1, 1):
                if rng.random() < 0.75:
                    q = p + side * sgn * (w + rng.uniform(0.02, 0.18)) + fwd * rng.uniform(-0.12, 0.12)
                    z = ground_z(ground, q.x, q.y)
                    if z is None:
                        continue
                    sub, mats = rflib.rock(rng, rng.uniform(0.07, 0.17), squash=0.5, subdiv=1,
                                           moss="M_Mousse" if rng.random() < 0.35 else None, rock_mat="M1_Galet")
                    merged.add(key_rock, sub, mats, rlib.place_matrix(q.x, q.y, z - 0.02, rng.uniform(0, math.tau)))
        if dist >= next_fern:
            next_fern = dist + rng.uniform(1.4, 2.6)
            q = p + side * rng.choice((-1, 1)) * (w + rng.uniform(0.45, 0.9))
            z = ground_z(ground, q.x, q.y)
            if z is not None:
                sub, mats = rflib.fern(rng, fronds=rng.randint(6, 9), length=rng.uniform(0.45, 0.75))
                merged.add(key_veg, sub, mats, rlib.place_matrix(q.x, q.y, z, rng.uniform(0, math.tau)))
        if dist >= next_flower:
            next_flower = dist + rng.uniform(1.0, 2.0)
            q = p + side * rng.choice((-1, 1)) * (w + rng.uniform(0.3, 0.7))
            z = ground_z(ground, q.x, q.y)
            if z is not None:
                sub, mats = rlib.flower_cluster(rng, s["flower"], count=rng.randint(3, 6), radius=0.3)
                merged.add(key_veg, sub, mats, rlib.place_matrix(q.x, q.y, z, rng.uniform(0, math.tau)))
                if rng.random() < 0.5:
                    sub, mats = rlib.grass_tufts(rng, count=3, radius=0.3)
                    merged.add(key_veg, sub, mats, rlib.place_matrix(q.x + 0.3, q.y, z, rng.uniform(0, math.tau)))


def source(ground, s, start, fwd, merged, rng):
    """Vasque bordée de pierres moussues, grappe de cristaux de la couleur du ruisseau, champignons lumineux."""
    z = ground_z(ground, start.x, start.y) or 0.0
    center = start - fwd * 0.45
    pool = pool_mesh(center, z + 0.035, 0.7, 0, s["seed"], fwd)
    L.mesh_object(f"RUI_Source_Eau_{s['color']}", pool, [L.M(f"M1_Ruisseau_{s['color']}")], C("WATER"), (center.x, center.y, z),
                  props={"collider": "none", "role": f"source du ruisseau {s['color'].lower()}"})
    key = f"RUI_Source_{s['color']}"
    n = 8
    for i in range(n):
        a = math.tau * i / n + rng.uniform(-0.2, 0.2)
        dirv = Vector((math.cos(a), math.sin(a), 0))
        if dirv.dot(fwd) > 0.75:                               # l'eau sort par là : pas de pierre
            continue
        q = center + dirv * rng.uniform(0.78, 0.95)
        zz = ground_z(ground, q.x, q.y)
        if zz is None:
            continue
        sub, mats = rflib.rock(rng, rng.uniform(0.18, 0.32), squash=0.6, subdiv=1)
        merged.add(key, sub, mats, rlib.place_matrix(q.x, q.y, zz - 0.04, rng.uniform(0, math.tau)))
    back = center - fwd * 0.75
    zb = ground_z(ground, back.x, back.y) or z
    cry = rflib.crystal_cluster(rng, count=5, size=0.42, mat=0)
    merged.add(f"RUI_Cristaux_{s['color']}", cry, [f"M1_Cristal_{s['color']}"],
               rlib.place_matrix(back.x, back.y, zb, rng.uniform(0, math.tau)))
    side = Vector((-fwd.y, fwd.x, 0))
    for sgn in (-1, 1):
        q = back + side * sgn * 0.8
        zq = ground_z(ground, q.x, q.y)
        if zq is not None:
            sub, mm = rlib.mushroom_cluster(rng, "M_Champignon_Lumineux", count=3, radius=0.22, size=0.8)
            merged.add(f"RUI_Rives_{s['color']}", sub, mm, rlib.place_matrix(q.x, q.y, zq, rng.uniform(0, math.tau)))


def build_stream(ground, landing, s, merged):
    rng = random.Random(100 + s["seed"])
    pts, edge, d = extend_to_edge(ground, s["pts"])
    dense = catmull(pts, STEP)
    fr = frames(dense)
    check_ground(ground, s, fr[:-1])
    water, length = ribbon_mesh(ground, fr, s["width"], 0.045, 0.0, 0)
    L.mesh_object(f"RUI_Eau_{s['color']}", water, [L.M(f"M1_Ruisseau_{s['color']}")], C("WATER"), (dense[0].x, dense[0].y, 0),
                  props={"collider": "none", "role": f"ruisseau {s['color'].lower()} ({length:.0f} m)"})
    bed, _ = ribbon_mesh(ground, fr, s["width"], 0.028, 0.32, 0)          # lit et rives de terre mouillée, bien visibles
    L.mesh_object(f"RUI_Berge_{s['color']}", bed, [L.M("M1_Berge_Ruisseau")], C("TERRAIN"), (dense[0].x, dense[0].y, 0),
                  props={"collider": "none", "role": "berge humide du ruisseau"})
    z0 = ground_z(ground, edge.x - d.x * 0.15, edge.y - d.y * 0.15) or 0.0
    path, z_end = cascade_path(landing, edge, d, z0)
    fall, bottom = cascade_mesh(path, d, width_at(length, s["width"]), 0), path[-1]
    L.mesh_object(f"RUI_Cascade_{s['color']}", fall, [L.M(f"M1_Cascade_{s['color']}")], C("WATERFALLS"), (edge.x, edge.y, z0),
                  props={"collider": "none", "role": f"petite cascade {s['color'].lower()} jusqu'à la rivière"})
    foam = foam_mesh(Vector((bottom.x, bottom.y, z_end + 0.06)), 0.8, 0, s["seed"])
    L.mesh_object(f"RUI_Ecume_{s['color']}", foam, [L.M("M1_Ecume_Ruisseau")], C("WATERFALLS"), (bottom.x, bottom.y, z_end),
                  props={"collider": "none", "role": "écume au pied de la cascade"})
    source(ground, s, dense[0], fr[0][2], merged, rng)
    dress(ground, s, fr, merged, rng)
    return {"longueur": round(length, 1), "bord": (round(edge.x, 1), round(edge.y, 1)), "chute": round(z0 - z_end, 1)}


def export():
    os.makedirs(EXPORT_DIR, exist_ok=True)
    path = os.path.join(EXPORT_DIR, EXPORT_NAME + ".fbx")
    tmp = bpy.data.collections.new("_EXPORT_RUISSEAUX")
    bpy.context.scene.collection.children.link(tmp)
    objects = [o for c in bpy.data.collections if c.name.startswith(TAG + "_") for o in c.all_objects if o.type == "MESH"]
    for o in objects:
        tmp.objects.link(o)
    vl = bpy.context.view_layer
    prev = vl.active_layer_collection
    try:
        vl.active_layer_collection = vl.layer_collection.children[tmp.name]
        bpy.ops.export_scene.fbx(filepath=path, use_active_collection=True, use_visible=False, global_scale=1.0,
                                 apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                                 bake_space_transform=True, object_types={"MESH"}, use_mesh_modifiers=True,
                                 mesh_smooth_type="FACE", use_custom_props=True, add_leaf_bones=False, bake_anim=False,
                                 path_mode="RELATIVE")
    finally:
        vl.active_layer_collection = prev
        bpy.data.collections.remove(tmp)
    return path, len(objects), round(os.path.getsize(path) / 1e6, 2)


def main():
    check_copy()
    L.reset_tag(TAG)
    materials()
    ground = L.Ground([L.category(c) for c in ("TERRAIN", "FINAL_AREA")])
    merged = rlib.Merged()
    landing = L.Ground([L.category(c) for c in ("TERRAIN", "CLIFFS", "ENVIRONMENT", "FINAL_AREA")])   # creux, corniches, parois
    report = {s["color"]: build_stream(ground, landing, s, merged) for s in STREAMS}
    merged.build(C("VEGETATION"))
    report["orphelins_purges"] = rlib.purge()
    L.save()
    report["export"] = export()
    tris = 0
    for c in bpy.data.collections:
        if c.name.startswith(TAG + "_"):
            tris += sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in c.all_objects if o.type == "MESH")
    report["triangles"] = tris
    return report


RESULT = main()
print("RUISSEAUX_N1", RESULT)

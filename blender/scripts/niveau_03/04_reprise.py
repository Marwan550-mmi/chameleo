"""Étape 04 (niveau 3) — reprise artistique de décembre 2026, sur la copie de travail niveau_03_reprise.blend.

Le travail existant (corniches, colonnes basaltiques, abîme lumineux, cristaux) est conservé. Ajouts :
  - sol : teintes de roche variées par facette (claire / sombre) au lieu d'un violet uniforme ;
  - veines de cristal lumineuses qui partent des parois, flaques sombres qui reflètent les cristaux ;
  - lisières : éclats de cristal aux quatre couleurs, stalagmites (avec collision), cailloux, champignons lumineux ;
  - sentier obscur : veines cyan qui prolongent les cristaux-guides (on voit où marcher sans éclairer la salle) ;
  - nettoyage : doublons exacts retirés, données orphelines purgées.
Relançable : sous-collections REP_*. Ensuite : 03_finitions.py (collisions, vérification, export) avec EXPORT_DIR.
"""
import importlib
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.join(os.path.dirname(HERE), "reprise"))
import l3base  # noqa: E402
import rlib  # noqa: E402

importlib.reload(l3base)
importlib.reload(rlib)
B = l3base
L, MT, A, P = B.L, B.MT, B.A, B.P
rlib.bind(B)
bpy, Vector = B.bpy, B.Vector

TAG = "REP"
PATH_BAND = 2.2
CRYSTALS = ("M_Cristal_Violet", "M_Cristal_Bleu", "M_Lumineux_Veine", "M_Cristal_Violet", "M_Cristal_Orange", "M_Cristal_Vert")


def C(cat):
    return B.coll(cat, TAG)


def materials():
    rlib.ensure_material("M_Sol_Grotte_Clair", "#5A5574", rough=0.85, variation="#4F4A66", var_scale=0.12)
    rlib.ensure_material("M_Sol_Grotte_Sombre", "#3B374F", rough=0.85, variation="#34304A", var_scale=0.12)
    rlib.ensure_material("M_Lumineux_Veine", "#8FE9FF", rough=0.4, emission="#8FE9FF", strength=5.0)
    rlib.ensure_material("M_Lumineux_Champignon", "#7CFFD9", rough=0.5, emission="#7CFFD9", strength=4.0)
    rlib.ensure_material("M_Champignon_Pied_Grotte", "#8E86A8", rough=0.7)
    rlib.ensure_material("M_Flaque", "#141B33", rough=0.05, spec=0.9)
    rlib.ensure_material("M_Stalagmite", "#4A4462", rough=0.85, variation="#3D3853", var_scale=0.4)
    rlib.ensure_material("M_Caillou", "#625C7C", rough=0.9)


def floors():
    names = set(B.FLOORS) | {"Z2_Sentier_Obscur"}
    return [o for o in L.category("CAVE_FLOORS").all_objects if o.type == "MESH" and o.name in names]


def floor_variation():
    return rlib.face_variation(floors(), "M_Sol_Grotte", [("M_Sol_Grotte_Sombre", -9.0, -0.28), ("M_Sol_Grotte_Clair", 0.3, 9.0)],
                               scale=0.11, seed=4.2)


def room_of(y):
    for name, y0, y1 in (("Z1", -20, 56), ("Z2", 56, 107), ("Z3", 107, 150), ("Z4", 150, 182), ("Z5", 182, 210)):
        if y0 <= y < y1:
            return name
    return "Z0"


def stalagmite(rng, height, radius):
    mb = L.MeshBuilder()
    sides, rows = 7, 4
    rings = []
    for i in range(rows):
        t = i / rows
        rr = radius * (1 - t) ** 1.2 * rng.uniform(0.9, 1.1)
        rings.append([mb.vert((rr * math.cos(a), rr * math.sin(a), height * t - (0.15 if i == 0 else 0)))
                      for a in (math.tau * k / sides + rng.uniform(-0.12, 0.12) for k in range(sides))])
    tip = mb.vert((rng.uniform(-0.05, 0.05) * radius, rng.uniform(-0.05, 0.05) * radius, height))
    for ra, rb in zip(rings, rings[1:]):
        for k in range(sides):
            mb.face((ra[k], ra[(k + 1) % sides], rb[(k + 1) % sides], rb[k]), 0)
    for k in range(sides):
        mb.face((rings[-1][k], rings[-1][(k + 1) % sides], tip), 0)
    return mb, ["M_Stalagmite"]


def crystal_shards(rng, mat):
    mb = B.crystal_builder((0, 0, 0), rng.randint(2, 4), rng.uniform(0.45, 1.0), rng.randint(0, 99999), mat=0, tilt=0.6)
    return mb, [mat]


def puddle(rng, radius):
    mb = L.MeshBuilder()
    n = 10
    ring = [mb.vert((math.cos(math.tau * k / n) * radius * rng.uniform(0.7, 1.1), math.sin(math.tau * k / n) * radius * rng.uniform(0.55, 0.9), 0.025))
            for k in range(n)]
    c = mb.vert((0, 0, 0.025))
    for k in range(n):
        mb.face((ring[k], ring[(k + 1) % n], c), 0)
    return mb, ["M_Flaque"]


def pebbles(rng, count=6, radius=0.6):
    mb = L.MeshBuilder()
    for _ in range(count):
        a, r = rng.uniform(0, math.tau), radius * math.sqrt(rng.random())
        A.blob_sphere(mb, (math.cos(a) * r, math.sin(a) * r, 0.0), rng.uniform(0.07, 0.16), 0, rng, squash=(1.2, 1.0, 0.6), jitter=0.2,
                      cut_below=-0.2)
    return mb, ["M_Caillou"]


def vein(rng, start, inward, length):
    """Veine de cristal : ligne brisée lumineuse posée au sol, qui part de la paroi vers l'intérieur."""
    mb = L.MeshBuilder()
    p = Vector((start[0], start[1], 0))
    d = Vector((inward[0], inward[1], 0)).normalized()
    pts = [p]
    for _ in range(4):
        d = (d + Vector((rng.uniform(-0.6, 0.6), rng.uniform(-0.6, 0.6), 0))).normalized()
        p = p + d * (length / 4)
        pts.append(p)
    for a, b in zip(pts, pts[1:]):
        side = Vector((-(b - a).y, (b - a).x, 0)).normalized() * rng.uniform(0.04, 0.08)
        mb.face((mb.vert(a - side), mb.vert(b - side * 0.6), mb.vert(b + side * 0.6), mb.vert(a + side)), 0)
    return mb, ["M_Lumineux_Veine"]


def details(ground):
    rng = rlib.rnd(303)
    keep = rlib.existing_points([L.category("CRYSTALS"), L.category("OBSTACLES")], radius=0.8)
    avoid = rlib.Avoid(B.MAIN_PATH, PATH_BAND, L.level_root(), extra_points=keep)
    merged = rlib.Merged()
    counts, solid = {}, 0

    def on_ground(x, y, level):
        h = ground.hit(x, y, level + 1.5)
        return None if h is None or abs(h[0].z - level) > 0.8 or h[1].z < 0.8 else h[0].z

    def put(kind, x, y, level, sub, mats, radius, z_off=0.0):
        z = on_ground(x, y, level)
        if z is None:
            return False
        merged.add(f"REP_{room_of(y)}_{kind}", sub, mats, rlib.place_matrix(x, y, z + z_off, rng.uniform(0, math.tau)))
        avoid.take(x, y, radius)
        counts[kind] = counts.get(kind, 0) + 1
        return True

    for i, (_name, (outline, level)) in enumerate(B.FLOORS.items()):
        area = abs(L.signed_area(outline))
        loop = L.ccw(L.resample(outline, 2.2))
        for (x, y), n in zip(loop, L.vertex_normals(loop)):              # lisières : éclats, stalagmites, cailloux
            d = rng.uniform(0.5, 1.5)
            px, py = x - n.x * d, y - n.y * d
            if avoid.blocked(px, py, 0.35, band=1.8):
                continue
            r = rng.random()
            if r < 0.34:
                sub, mats = crystal_shards(rng, rng.choice(CRYSTALS))
                put("Eclats", px, py, level, sub, mats, 0.5)
            elif r < 0.5 and not avoid.near_path(px, py, 3.0):
                z = on_ground(px, py, level)
                if z is None:
                    continue
                solid += 1
                sub, mats = stalagmite(rng, rng.uniform(1.0, 2.4), rng.uniform(0.35, 0.6))
                ob = L.mesh_object(f"REP_Stalagmite_{solid:02d}", sub.translate((px, py, z)), [L.M(m) for m in mats], C("OBSTACLES"),
                                   (px, py, z), props={"collider": "convex", "role": "stalagmite de lisière"})
                L.shade_flat(ob.data)
                avoid.take(px, py, 1.0)
                counts["Stalagmites"] = counts.get("Stalagmites", 0) + 1
            elif r < 0.7:
                sub, mats = pebbles(rng, rng.randint(4, 8))
                put("Cailloux", px, py, level, sub, mats, 0.4)
            elif r < 0.85:
                sub, mats = rlib.mushroom_cluster(rng, "M_Lumineux_Champignon", stalk="M_Champignon_Pied_Grotte",
                                                  count=rng.randint(2, 5), size=rng.uniform(0.7, 1.1))
                put("Champignons", px, py, level, sub, mats, 0.4)
            elif rng.random() < 0.6:
                sub, mats = vein(rng, (0.0, 0.0), (-n.x, -n.y), rng.uniform(1.6, 3.2))
                put("Veines", x - n.x * 0.3, y - n.y * 0.3, level, sub, mats, 0.2)
        for x, y in rlib.floor_points(outline, int(area / 16), 2.5, 90 + i, margin=1.5):   # intérieur : flaques, cailloux
            if avoid.blocked(x, y, 0.9):
                continue
            if rng.random() < 0.45:
                sub, mats = puddle(rng, rng.uniform(0.6, 1.3))
                put("Flaques", x, y, level, sub, mats, 1.2)
            else:
                sub, mats = pebbles(rng, rng.randint(3, 6), 0.5)
                put("Cailloux", x, y, level, sub, mats, 0.6)
    for a, b in zip(B.DARK_PATH, B.DARK_PATH[1:]):                     # sentier obscur : veines le long des bords
        a3, b3 = Vector(a), Vector(b)
        dvec = b3 - a3
        side = Vector((-dvec.y, dvec.x, 0)).normalized()
        for t in (0.25, 0.7):
            for s in (-1, 1):
                p = a3.lerp(b3, t) + side * s * 0.95
                z = on_ground(p.x, p.y, p.z)
                if z is None:
                    continue
                sub, mats = vein(rng, (0.0, 0.0), (dvec.x, dvec.y), rng.uniform(1.2, 1.8))
                merged.add("REP_Z2_Veines_Sentier", sub, mats, rlib.place_matrix(p.x, p.y, z, 0.0))
                counts["Veines_Sentier"] = counts.get("Veines_Sentier", 0) + 1
    counts["objets_fusionnes"] = len(merged.build(C("ENVIRONMENT")))
    return counts


def dedupe():
    seen, removed = set(), []
    for ob in sorted(L.level_root().all_objects, key=lambda o: o.name):
        if ob.type != "MESH":
            continue
        key = (ob.data.name, tuple(round(v, 2) for v in ob.matrix_world.translation), tuple(round(v, 2) for v in ob.rotation_euler))
        if key in seen:
            removed.append(ob.name)
            bpy.data.objects.remove(ob, do_unlink=True)
        else:
            seen.add(key)
    return removed


def stats():
    obs = [o for o in L.level_root().all_objects if o.type == "MESH" and not o.hide_render]
    return {"objets": len(obs), "triangles": sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs),
            "materiaux": len({m.name for o in obs for m in o.data.materials if m})}


def main():
    before = stats()
    L.reset_tag(TAG)
    materials()
    report = {"avant": before, "sol": floor_variation()}
    ground = L.Ground([L.category(c) for c in ("CAVE_FLOORS", "FINAL_AREA")])
    report["details"] = details(ground)
    report["doublons_retires"] = dedupe()
    report["orphelins_purges"] = rlib.purge()
    report["apres"] = stats()
    L.save()
    return report


RESULT = main()
print("REPRISE_N3", RESULT)

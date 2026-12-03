"""Étape 04 (niveau 1) — reprise artistique de décembre 2026, sur la copie de travail niveau_01_reprise.blend.

Le travail existant est conservé ; on ajoute ce qui manquait pour la lisibilité et l'identité de « La grande forêt » :
  - sol : teintes d'herbe variées par facette (claire / sombre), au lieu d'un vert uniforme ;
  - chemin de terre et pierres plates le long du parcours (le joueur voit où aller), sauf dans la clairière de l'esprit ;
  - lisières : mousse et touffes au bord des rives ; détails dans les clairières : fleurs (les quatre couleurs des
    frères dans la salle des couleurs), champignons, feuilles mortes, souches et troncs couchés (avec collision) ;
  - rais de lumière (brume claire) au-dessus des clairières ;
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
import l1base  # noqa: E402
import rlib  # noqa: E402

importlib.reload(l1base)
importlib.reload(rlib)
B = l1base
L, MT, A, P = B.L, B.MT, B.A, B.P
rlib.bind(B)
bpy, Vector = B.bpy, B.Vector

TAG = "REP"
PATH_BAND = 2.0                       # demi-largeur sans décor autour du parcours
SPIRIT_CLEARING = (43.5, 60.5)        # x : clairière de l'esprit, sans chemin (le trajet révélé doit rester lisible)
FLOWER_COLORS = ("M_Fleur_Bleue", "M_Fleur_Orange", "M_Fleur_Violette", "M_Fleur_Blanche", "M_Fleur_Jaune", "M_Fleur_Rose")


def C(cat):
    return B.coll(cat, TAG)


def materials():
    rlib.ensure_material("M_Herbe_Claire", "#9BD866", rough=0.9, variation="#7CC24F", var_scale=0.08)
    rlib.ensure_material("M_Herbe_Sombre", "#5AA343", rough=0.9, variation="#559E3E", var_scale=0.08)
    rlib.ensure_material("M_Terre_Chemin", "#B39468", rough=0.95, variation="#A07548", var_scale=0.3)
    rlib.ensure_material("M_Pierre_Gue", "#B3ADA2", rough=0.85)
    rlib.ensure_material("M_Fleur_Bleue", "#5D9DFF", rough=0.6)
    rlib.ensure_material("M_Fleur_Orange", "#FF9B45", rough=0.6)
    rlib.ensure_material("M_Fleur_Violette", "#B577FF", rough=0.6)
    rlib.ensure_material("M_Champignon_Rouge", "#E2483C", rough=0.5)
    rlib.ensure_material("M_Brume_Rayon", "#FFF0C8", rough=1.0, emission="#FFE7B0", strength=0.6, alpha=0.16, method="BLENDED")


def floors():
    names = set(B.FLOORS)
    objs = [o for o in L.category("TERRAIN").all_objects if o.type == "MESH" and o.name in names]
    objs += [o for o in L.category("FINAL_AREA").all_objects if o.type == "MESH" and o.get("walkable") == 1]
    return objs


def grass_variation():
    targets = floors() + [o for o in L.category("ENVIRONMENT").all_objects if o.name.startswith("ENV_Plateau_Fond")]
    targets += [o for o in L.category("WATERFALLS").all_objects if o.name.startswith("FOR_Falaise_Cascade")]
    return rlib.face_variation(targets, "M_Herbe", [("M_Herbe_Sombre", -9.0, -0.3), ("M_Herbe_Claire", 0.32, 9.0)],
                               scale=0.09, seed=1.3)


def path(ground):
    """Chemin de terre : suit le sol réel (rien sur les ponts ni les plateformes), s'arrête avant le cœur de la finale."""
    def z_of(x, y):
        if SPIRIT_CLEARING[0] < x < SPIRIT_CLEARING[1]:
            return None
        h = ground.hit(x, y, 1.5)
        return None if h is None or abs(h[0].z) > 0.6 or h[1].z < 0.8 else h[0].z + 0.035
    pts = [p for p in B.MAIN_PATH if p[0] < B.CIRCLE[0] - 3.0] + [(B.CIRCLE[0] - 3.0, 0.0, 0.0)]
    mb = rlib.ribbon(pts, 1.5, z_of, seed=11)
    L.mesh_object("REP_Chemin", mb, [L.M("M_Terre_Chemin")], C("TERRAIN"), (0, 0, 0),
                  props={"collider": "none", "role": "chemin de terre : guide le regard le long du parcours"})
    stones = rlib.Merged()
    rng = rlib.rnd(12)
    dense = []
    for a, b in zip(pts, pts[1:]):
        a, b = Vector(a), Vector(b)
        n = max(1, int((b - a).length / 2.3))
        dense += [(a.lerp(b, k / n), (b - a).normalized()) for k in range(n)]
    for p, d in dense:
        if rng.random() < 0.45:
            continue
        q = p + Vector((-d.y, d.x, 0)) * rng.choice((-1, 1)) * rng.uniform(0.95, 1.35)
        z = z_of(q.x, q.y)
        if z is None:
            continue
        sub, mats = rlib.flat_stone(rng, rng.uniform(0.22, 0.38))
        stones.add("REP_Chemin_Pierres", sub, mats, rlib.place_matrix(q.x, q.y, z - 0.03, rng.uniform(0, math.tau)))
    stones.build(C("TERRAIN"))
    return len(mb.faces)


def room_of(x):
    for name, x0, x1 in (("Z1", -12, 21.5), ("Z2", 21.5, 43.5), ("Z3", 43.5, 63), ("Z4", 63, 105), ("Z5", 105, 130)):
        if x0 <= x < x1:
            return name
    return "Z0"


def details(ground):
    rng = rlib.rnd(2026)
    keep = rlib.existing_points([L.category("VEGETATION")], radius=0.9)
    avoid = rlib.Avoid(B.MAIN_PATH, PATH_BAND, L.level_root(), extra_points=keep)
    merged = rlib.Merged()
    solid = 0
    counts = {}

    def on_ground(x, y):
        h = ground.hit(x, y, 1.5)
        return None if h is None or abs(h[0].z) > 0.6 or h[1].z < 0.85 else h[0].z

    def put(kind, x, y, sub, mats, radius):
        z = on_ground(x, y)
        if z is None:
            return False
        merged.add(f"REP_{room_of(x)}_{kind}", sub, mats, rlib.place_matrix(x, y, z, rng.uniform(0, math.tau)))
        avoid.take(x, y, radius)
        counts[kind] = counts.get(kind, 0) + 1
        return True

    for i, (_name, (outline, _z)) in enumerate(B.FLOORS.items()):
        area = abs(L.signed_area(outline))
        for x, y in rlib.edge_points(outline, 1.7, 40 + i, 0.45, 1.2):          # lisières
            if rng.random() < 0.45 or avoid.blocked(x, y, 0.3, band=1.6):
                continue
            if rng.random() < 0.55:
                sub, mats = rlib.grass_tufts(rng, rng.randint(3, 6), 0.45)
                put("Touffes", x, y, sub, mats, 0.4)
            else:
                mb = L.MeshBuilder()
                A.blob_sphere(mb, (0, 0, 0.05), rng.uniform(0.25, 0.45), 0, rng, squash=(1.3, 1.0, 0.45), jitter=0.12)
                put("Mousse", x, y, mb, ["M_Mousse"], 0.4)
        for x, y in rlib.floor_points(outline, int(area / 3.2), 1.25, 70 + i, margin=0.9):   # intérieur
            if avoid.blocked(x, y, 0.5):
                continue
            room = room_of(x)
            r = rng.random()
            if r < 0.42:
                petal = rng.choice(FLOWER_COLORS[:3] + ("M_Fleur_Jaune",)) if room == "Z1" else \
                    rng.choice(FLOWER_COLORS[3:] * 2 + FLOWER_COLORS[:3])
                sub, mats = rlib.flower_cluster(rng, petal, count=rng.randint(5, 9), radius=rng.uniform(0.35, 0.6))
                put("Fleurs", x, y, sub, mats, 0.6)
            elif r < 0.62:
                sub, mats = rlib.grass_tufts(rng, rng.randint(4, 7), 0.6)
                put("Touffes", x, y, sub, mats, 0.6)
            elif r < 0.74:
                sub, mats = rlib.mushroom_cluster(rng, rng.choice(("M_Champignon_Rouge", "M_Champignon_Rouge", "M_Souche")),
                                                  count=rng.randint(2, 4), size=rng.uniform(0.8, 1.2))
                put("Champignons", x, y, sub, mats, 0.4)
            elif r < 0.86:
                sub, mats = rlib.leaf_litter(rng, rng.randint(8, 14), rng.uniform(0.6, 1.0))
                put("Feuilles", x, y, sub, mats, 0.7)
            elif not avoid.near_path(x, y, 3.6):
                z = on_ground(x, y)
                if z is None:
                    continue
                big = rng.random() < 0.5
                sub, mats = rlib.stump(rng, rng.uniform(0.35, 0.5), rng.uniform(0.4, 0.7)) if big else \
                    rlib.log(rng, rng.uniform(1.8, 2.8), rng.uniform(0.22, 0.32))
                solid += 1
                kind = "Souche" if big else "Tronc"
                ob = L.mesh_object(f"REP_{kind}_{solid:02d}", sub.translate((x, y, z)), [L.M(m) for m in mats], C("OBSTACLES"), (x, y, z),
                                   rot=(0, 0, rng.uniform(0, math.tau)), props={"collider": "convex", "role": "décor de sous-bois"})
                L.shade_flat(ob.data)
                avoid.take(x, y, 1.6)
                counts[kind] = counts.get(kind, 0) + 1
    counts["objets_fusionnes"] = len(merged.build(C("VEGETATION")))
    return counts


def sunbeams(ground):
    made = 0
    for x, y in ((3.0, 6.5), (27.0, 4.5), (39.0, 6.0), (73.0, 4.5), (93.0, -4.5), (116.0, 6.0)):
        h = ground.hit(x, y, 2.0)
        z = h[0].z if h else 0.0
        mb = P.beam_builder(17.0, 2.6, 1.1, sides=8, mat=0)
        made += 1
        ob = L.mesh_object(f"REP_Rai_Lumiere_{made:02d}", mb.translate((x, y, z - 0.2)), [L.M("M_Brume_Rayon")], C("ENVIRONMENT"),
                           (x, y, z - 0.2),
                           rot=(math.radians(-14), math.radians(9), 0),
                           props={"collider": "none", "camera_fade": 1, "role": "rai de lumière au-dessus de la clairière"})
        ob.visible_shadow = False
    return made


def dedupe():
    """Objets strictement superposés (même maillage, même place, même rotation) : seul le premier est gardé."""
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
    ground = L.Ground([L.category(c) for c in ("TERRAIN", "FINAL_AREA")])
    report = {"avant": before, "herbe": grass_variation(), "chemin_triangles": path(ground)}
    ground = L.Ground([L.category(c) for c in ("TERRAIN", "FINAL_AREA")])
    report["details"] = details(ground)
    report["rais"] = sunbeams(ground)
    report["doublons_retires"] = dedupe()
    report["orphelins_purges"] = rlib.purge()
    report["apres"] = stats()
    L.save()
    return report


RESULT = main()
print("REPRISE_N1", RESULT)

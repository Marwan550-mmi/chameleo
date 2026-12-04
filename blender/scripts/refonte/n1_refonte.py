"""Refonte graphique 3D de la map 1 « La grande forêt » (décembre 2026), sur la copie de travail niveau_01_refonte.blend.

Ajouts (sous-collections REF_*, relançable) :
  - falaises habillées côté caméra : racines et lianes feuillues qui épousent les parois, rochers moussus en saillie ;
  - rivière : rochers moussus à demi immergés, en grappes au pied des falaises (profondeur vue d'en haut) ;
  - lisière nord : grands arbres à contreforts racinaires et houppiers en plusieurs masses, le mur de la forêt ;
  - plateaux : fougères détaillées en lisière, hors du parcours et des mécanismes (elles ploient au passage dans Unity) ;
  - matières : UV boîte en mètres sur tout le décor, textures de la refonte branchées sur les matériaux.
Le parcours, les sols marchables, les collisions et les éléments interactifs ne changent pas.
Ensuite, 03_finitions.py (collisions, vérification, export) vers exports/niveau_01_refonte, préfixe niveau_01_refonte.

Lancement : Blender -b levels/niveau_01_refonte.blend --python scripts/refonte/n1_refonte.py
"""
import importlib
import math
import os
import shutil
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

TAG = "REF"
PREFIX = "niveau_01_refonte"
EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", PREFIX)
SOUTH = -20.0                      # lancers vers les parois sud (face caméra), entre le plateau du fond sud et les falaises
WALL_MIN_Y = -13.5                 # une paroi plus au sud n'appartient pas au parcours
WATER_Z = -6.0


def C(cat):
    return B.coll(cat, TAG)


def check_copy():
    if not bpy.data.filepath.endswith(f"{PREFIX}.blend"):
        raise SystemExit(f"n1_refonte : à lancer sur la copie de travail {PREFIX}.blend (les originaux ne sont pas touchés)")


def materials():
    rlib.ensure_material("M_Racine", "#6E4B33", rough=0.9)
    rlib.ensure_material("M_Liane", "#4F6B35", rough=0.85)
    rlib.ensure_material("M_Lit_Riviere", "#2C4A45", rough=0.9)


def in_colls(ob, prefixes):
    return any(c.name.startswith(prefixes) for c in ob.users_collection)


def solid_objects():
    """Reliefs (falaises, sols, plateaux, structures) : cibles des lancers de rayons. Sans eau, brume, végétation, personnages."""
    out = []
    for ob in L.level_root().all_objects:
        if ob.type != "MESH" or ob.hide_render or ob.name.startswith(("COL_", "SIM_", "REF_", "FOR_Riviere", "FOR_Brume")):
            continue
        if in_colls(ob, ("FOR_VEGETATION", "REP_VEGETATION", "SAL_VEGETATION", "QA_", "FIN_TEMPORARY", "FOR_WATER")):
            continue
        out.append(ob)
    return out


def cliffs(hits):
    """Racines, lianes et saillies rocheuses sur les parois sud (celles que la caméra voit), du départ à la finale."""
    rng = rlib.rnd(101)
    mb = L.MeshBuilder()                                        # 0 racine, 1 liane, 2 feuilles
    ledges = rlib.Merged()
    count = {"racines": 0, "lianes": 0, "saillies": 0}
    x = -12.5
    while x < 128.0:
        x += rng.uniform(0.9, 2.0)
        h = hits.cast((x, SOUTH, -0.35), (0, 1, 0), 20.0)
        if h is None or h[0].y < WALL_MIN_Y:
            continue
        kind = rng.random()
        if kind < 0.85:
            pts = rflib.hug(hits, x + rng.uniform(-0.2, 0.2), SOUTH, (0, 1, 0), -0.3, rng.uniform(2.0, 6.5), 0.45, 0.08, 20.0)
            pts = [p + Vector((math.sin(i * 0.9 + x) * 0.12, 0.0, 0.0)) for i, p in enumerate(pts) if p.y > WALL_MIN_Y]
            if len(pts) >= 3:
                if kind < 0.45:
                    rflib.hanging(mb, pts, rng, rng.uniform(0.06, 0.13), 0)
                    count["racines"] += 1
                else:
                    rflib.hanging(mb, pts, rng, rng.uniform(0.025, 0.04), 1, leaf_mat=2, leaf_size=0.28)
                    count["lianes"] += 1
        if rng.random() < 0.4:
            h2 = hits.cast((x, SOUTH, rng.uniform(-5.0, -1.2)), (0, 1, 0), 20.0)
            if h2 and h2[0].y > WALL_MIN_Y:
                sub, mats = rflib.rock(rng, rng.uniform(0.35, 0.8), 0.55)
                p = h2[0]
                ledges.add("REF_Falaises_Saillies", sub, mats, rlib.place_matrix(p.x, p.y - 0.15, p.z, rng.uniform(0, math.tau)))
                count["saillies"] += 1
    L.mesh_object("REF_Falaises_Racines", mb, [L.M("M_Racine"), L.M("M_Liane"), L.M("M_Feuillage_B")], C("CLIFFS"),
                  props={"collider": "none", "role": "racines et lianes sur les parois vues par la caméra"})
    ledges.build(C("CLIFFS"))
    return count


def wall_distance(hits, x, y, z, reach=9.0):
    best = reach
    for k in range(8):
        a = math.tau * k / 8
        h = hits.cast((x, y, z), (math.cos(a), math.sin(a), 0.0), reach)
        if h:
            best = min(best, (h[0] - Vector((x, y, z))).length)
    return best


def river(hits):
    """Rochers moussus à demi immergés, plus nombreux et plus gros au pied des falaises."""
    rng = rlib.rnd(202)
    merged = rlib.Merged()
    placed = []
    for _ in range(5000):
        if len(placed) >= 120:
            break
        x, y = rng.uniform(-18.0, 134.0), rng.uniform(-21.0, 21.0)
        top = hits.down(x, y, 40.0)
        if top and top[0].z > WATER_Z + 0.4:
            continue                                            # sol ou falaise au-dessus : pas dans l'eau libre
        near = wall_distance(hits, x, y, WATER_Z + 0.2)
        if near > 8.5 or rng.random() > 1.0 - near / 9.0:
            continue
        size = rng.uniform(0.5, 1.5) * (1.5 if near < 2.5 else 1.0)
        if any(math.hypot(x - px, y - py) < (size + ps) * 0.9 for px, py, ps in placed):
            continue
        placed.append((x, y, size))
        sub, mats = rflib.rock(rng, size, rng.uniform(0.5, 0.75))
        zone = "Ouest" if x < 40 else ("Centre" if x < 85 else "Est")
        merged.add(f"REF_Riviere_Rochers_{zone}", sub, mats, rlib.place_matrix(x, y, WATER_Z - 0.05 - size * 0.2, rng.uniform(0, math.tau)))
    merged.build(C("WATER"))
    return len(placed)


def riverbed(step=2.5):
    """Lit de la rivière : fond sombre et bosselé sous toute la nappe. Sans lui, l'eau transparente laissait voir le ciel
    noyé de brouillard sous la surface (rivière gris pâle) ; avec lui, la profondeur se lit à travers l'eau."""
    mb = L.MeshBuilder()
    x0, x1, y0, y1 = -60.0, 170.0, -60.0, 60.0
    nx, ny = int((x1 - x0) / step), int((y1 - y0) / step)
    idx = {}
    for i in range(nx + 1):
        for j in range(ny + 1):
            x, y = x0 + i * step, y0 + j * step
            idx[i, j] = mb.vert((x, y, WATER_Z - 1.6 + 0.6 * rflib.fbm(Vector((x * 0.05, y * 0.05, 0.0)), 3.0, 3)))
    for i in range(nx):
        for j in range(ny):
            mb.face((idx[i, j], idx[i + 1, j], idx[i + 1, j + 1], idx[i, j + 1]), 0)
    L.mesh_object("REF_Lit_Riviere", mb, [L.M("M_Lit_Riviere")], C("WATER"), props={"collider": "none", "role": "fond de la rivière"})
    return len(mb.faces)


def vegetation_points(min_size=2.5):
    out = []
    for ob in L.level_root().all_objects:
        if ob.type == "MESH" and in_colls(ob, ("FOR_VEGETATION", "REP_VEGETATION")) and max(ob.dimensions) > min_size:
            t = ob.matrix_world.translation
            out.append((t.x, t.y, max(ob.dimensions.x, ob.dimensions.y) * 0.5))
    return out


def north_trees():
    """Grands arbres à contreforts sur le plateau nord, au bord : le mur de la forêt en haut de l'image."""
    plateau = rflib.Hits([o for o in L.level_root().all_objects if o.name.startswith("ENV_Plateau_Fond_01")])
    falls = []
    for ob in L.category("WATERFALLS").all_objects:
        if ob.type == "MESH":
            mn, mx = rlib.bbox_xy(ob)
            falls.append((mn[0] - 5.0, mn[1] - 5.0, mx[0] + 5.0, mx[1] + 5.0))
    veg = vegetation_points()
    rng = rlib.rnd(303)
    placed = []
    for _ in range(800):
        if len(placed) >= 18:
            break
        x, y = rng.uniform(-30.0, 150.0), rng.uniform(13.5, 26.0)
        h = plateau.down(x, y, 80.0)
        if not h or h[1].z < 0.8:
            continue
        if any(x0 < x < x1 and y0 < y < y1 for x0, y0, x1, y1 in falls):
            continue
        if any(math.hypot(x - px, y - py) < 9.5 for px, py in placed) or any(math.hypot(x - px, y - py) < r + 3.0 for px, py, r in veg):
            continue
        height = rng.uniform(13.0, 21.0)
        leaves = rng.choice((("M_Feuillage_A", "M_Feuillage_B"), ("M_Feuillage_B", "M_Feuillage_C"), ("M_Feuillage_A", "M_Feuillage_C")))
        mb, mats = rflib.big_tree(rng, height, height * rng.uniform(0.05, 0.064), leaves, roots=rng.randint(4, 6),
                                  branches=rng.randint(3, 5))
        z = h[0].z
        mb.translate((x, y, z))
        L.mesh_object(f"REF_Arbre_Geant_{len(placed) + 1:02d}", mb, [L.M(n) for n in mats], C("VEGETATION"), (x, y, z),
                      props={"collider": "none", "role": "grand arbre de lisière (décor)"})
        placed.append((x, y))
    return len(placed)


def ferns():
    """Fougères détaillées en lisière des plateaux, hors du parcours, des mécanismes et du décor existant."""
    ground = L.Ground([L.category("TERRAIN"), L.category("FINAL_AREA")])
    keep = rlib.existing_points([L.category("VEGETATION")], radius=0.9)
    avoid = rlib.Avoid(B.MAIN_PATH, 2.2, L.level_root(), extra_points=keep)
    rng = rlib.rnd(404)
    n = 0
    for k, (name, (poly, _z)) in enumerate(sorted(B.FLOORS.items())):
        for x, y in rlib.edge_points(poly, 2.4, 500 + k, 0.6, 1.7):
            if rng.random() < 0.4 or avoid.blocked(x, y, 0.75):
                continue
            h = ground.hit(x, y, 1.5)
            if h is None or abs(h[0].z) > 0.6 or h[1].z < 0.85:
                continue
            mb, mats = rflib.fern(rng, rng.randint(7, 10), rng.uniform(0.7, 1.05))
            z = h[0].z
            mb.translate((x, y, z))
            n += 1
            L.mesh_object(f"REF_Fougere_{n:03d}", mb, [L.M(m) for m in mats], C("VEGETATION"), (x, y, z),
                          props={"collider": "none", "role": "fougère de lisière"})
            avoid.take(x, y, 0.8)
    return n


def export():
    os.makedirs(EXPORT_DIR, exist_ok=True)
    src = os.path.join(L.BLENDER_DIR, "exports", "niveau_01_reprise", "niveau_01_reprise_points_de_passage.json")
    dst = os.path.join(EXPORT_DIR, f"{PREFIX}_points_de_passage.json")
    if os.path.exists(src) and not os.path.exists(dst):
        shutil.copyfile(src, dst)
    return rflib.run_step(os.path.join(SCRIPTS, "niveau_01", "03_finitions.py"), EXPORT_DIR=EXPORT_DIR, EXPORT_PREFIX=PREFIX)


def main():
    check_copy()
    before = rflib.stats(L.level_root())
    L.reset_tag(TAG)
    materials()
    hits = rflib.Hits(solid_objects())
    report = {"avant": before, "falaises": cliffs(hits), "rochers_riviere": river(hits), "lit_riviere": riverbed(), "arbres_geants": north_trees(),
              "fougeres": ferns()}
    report["materiaux_textures"] = rflib.texture_materials()
    report["faces_uv"] = rflib.box_uv([o for o in L.level_root().all_objects if o.type == "MESH"])
    report["apres"] = rflib.stats(L.level_root())
    report["export"] = export()
    print("N1_REFONTE", report)
    return report


RESULT = main()

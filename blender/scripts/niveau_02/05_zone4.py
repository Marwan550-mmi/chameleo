"""Étape 05 — Zone 4 « La grande traversée » (une rivière trop large, courant rapide).

Fiche : les 4 (Bouton Langue) forment une chaîne fraternelle tendue d'une rive à l'autre ;
Caléane (violet) révèle les solutions, les rochers-appuis s'illuminent ;
Caléo (orange, Force) tire la chaîne pour amener tout le monde à bon port.
Relançable : supprime puis recrée les sous-collections Z4_*.
"""
import importlib
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2assets  # noqa: E402
import l2layout  # noqa: E402
import l2lib  # noqa: E402
import l2props  # noqa: E402
import l2zone  # noqa: E402

for _mod in (l2lib, l2layout, l2assets, l2props, l2zone):
    importlib.reload(_mod)
L, Y, A, P, Z = l2lib, l2layout, l2assets, l2props, l2zone
Vector = L.Vector
bpy = L.bpy

TAG = "Z4"
RY = (Y.Z4_RIVER_Y[0] + Y.Z4_RIVER_Y[1]) / 2
SUPPORTS = [(0.0, 163.5), (0.7, 168.5), (-0.4, 173.5), (0.4, 178.5)]  # 5 m : > saut, ≤ maillon de chaîne
SUPPORT_TOP = Y.Z4_WATER + 0.57
ANCHOR_S, ANCHOR_N = (0.0, 157.6), (0.0, 184.6)
DECOYS = [(-9.0, 166.5, "L"), (-14.5, 175.0, "M"), (-22.0, 168.0, "XL"), (8.5, 177.5, "L"), (13.0, 165.5, "M"),
          (21.0, 173.0, "XL"), (-6.5, 180.5, "M"), (6.0, 161.5, "S"), (-33.0, 176.0, "L"), (32.0, 163.0, "L")]
ROCK_RADIUS = {"S": 0.6, "M": 1.3, "L": 2.4, "XL": 4.6}


def build_river(z):
    x0, x1 = Y.Z4_RIVER_X
    z.ribbon("Z4_Riviere", [(x0 - 1.0, RY, Y.Z4_WATER), (x1 + 0.3, RY, Y.Z4_WATER)], 27.0, "M_Eau_Rapide",
             props={"role": "rivière trop large au courant rapide"}, step=2.0, cross=10, amp=0.08)
    z.ribbon("Z4_Eau_Amont", [(-82.0, RY, 25.6), (-62.4, RY, 25.6)], 21.0, "M_Eau_Riviere", step=2.0, cross=8)
    z.waterfall("Z4_Grande_Cascade_Amont", (-62.3, 160.8, 25.6), (-62.3, 181.2, 25.6), (1, 0), Y.Z4_WATER,
                curl=2.2, spread=0.08, thickness=1.2, step_u=1.3, step_v=1.6, amp=0.35)
    z.waterfall("Z4_Chute_Aval", (50.8, 159.2, Y.Z4_WATER), (50.8, 182.8, Y.Z4_WATER), (1, 0), Y.Z_VALLEY,
                curl=2.6, spread=0.3, thickness=1.2, step_u=1.3, step_v=1.6)
    z.trigger("TRIGGER_Z4_Courant", ((x0 + x1) / 2, RY, 7.3), (x1 - x0, 25.0, 3.0),
              "courant rapide : emporte vers la chute aval (retour au checkpoint SPAWN_Z4)", sens="+X", force="très forte")


def build_rocks(z):
    base = A.rock_mesh("A", "M")
    me = bpy.data.meshes.get("MSH_RocherAppui")
    if me is None:
        me = base.copy()
        me.name = "MSH_RocherAppui"
        me.materials[0] = L.M("M_RocherAppui_Revele")
    for i, (x, y) in enumerate(SUPPORTS):
        A.instance(f"INT_Z4_RocherAppui_{i + 1:02d}", me, z.coll("HIDDEN_ELEMENTS"), (x, y, Y.Z4_WATER - 0.12),
                   z.rng.uniform(0, math.tau),
                   props={"role": "rocher-appui : s'illumine quand Caléane révèle les solutions",
                          "personnage": "Caléane (violet)", "emission": "M_RocherAppui_Revele, nœud « Revele » 0/1",
                          "collider": "convex"})
    for x, y, size in DECOYS:
        z.rock(z.name("Rocher_Isole"), z.rng.choice("ABCE"), size, x, y, z=Y.Z4_WATER - 0.9 * ROCK_RADIUS[size] * 0.4)
    foam_flat, foam_blobs = L.MeshBuilder(), L.MeshBuilder()
    rocks = [(x, y, 1.3) for x, y in SUPPORTS] + [(x, y, ROCK_RADIUS[s]) for x, y, s in DECOYS]
    for i, (x, y, r) in enumerate(rocks):
        foam_flat.add(P.ring_builder((x, y, Y.Z4_WATER + 0.05), r * 0.85, r * 1.7, segs=18))
        foam_flat.add(P.ring_builder((x + r * 1.9, y, Y.Z4_WATER + 0.04), r * 0.3, r * 1.05, segs=14))
        foam_blobs.add(P.foam_cluster_builder((x - r * 0.9, y, Y.Z4_WATER + 0.05), r * 0.5, 4 + int(r * 2), 60 + i,
                                              z_scale=0.4, size=(0.25, 0.6)))
    L.mesh_object("Z4_Ecume_Courant", foam_flat, [L.M("M_Ecume_Surface")], z.coll("WATER"), (0.0, RY, Y.Z4_WATER),
                  props={"collider": "none", "role": "remous et zones de courant autour des rochers"})
    L.mesh_object("Z4_Ecume_Rochers", foam_blobs, [L.M("M_Ecume")], z.coll("WATER"), (0.0, RY, Y.Z4_WATER),
                  props={"collider": "none"})


def build_chain(z):
    chain = L.empty("INT_Z4_Chaine", z.coll("INTERACTIVE_ELEMENTS"), (ANCHOR_S[0], ANCHOR_S[1], Y.Z4_GROUND + 1.0),
                    display="PLAIN_AXES", size=1.0,
                    props={"role": "chaîne fraternelle : les 4 se tiennent par la langue d'une rive à l'autre (Bouton Langue) ; "
                                   "Caléo (Force) tire la chaîne pour amener tout le monde à bon port",
                           "personnage_force": "Caléo (orange)", "ecart_max_maillon_m": Y.CHAIN_LINK_MAX,
                           "longueur_m": round(ANCHOR_N[1] - ANCHOR_S[1], 1)})
    for side, (x, y), rot in (("Sud", ANCHOR_S, math.pi / 2), ("Nord", ANCHOR_N, -math.pi / 2)):
        mb, mats = P.post_builder(height=1.9, radius=0.15, coil=True, ring=True, glow=True)
        zz = z.gz(x, y)
        ob = L.mesh_object(f"INT_Z4_Chaine_Ancrage_{side}", mb.translate((x, y, zz)), mats, z.coll("INTERACTIVE_ELEMENTS"),
                           (x, y, zz), (0.0, 0.0, rot),
                           props={"role": f"point d'ancrage de la chaîne, rive {side.lower()}", "collider": "capsule"})
        L.set_parent(ob, chain)
    pts = [(ANCHOR_S[0], ANCHOR_S[1], Y.Z4_GROUND)] + [(x, y, SUPPORT_TOP) for x, y in SUPPORTS] + [(ANCHOR_N[0], ANCHOR_N[1], Y.Z4_GROUND)]
    z.path("PATH_Z4_Chaine", pts, "tracé de la chaîne fraternelle : rive sud → rochers-appuis → rive nord",
           cat="INTERACTIVE_ELEMENTS")


def build_structures(z):
    rng = random.Random(41)
    for name, x, y, length, height, rot in (("Z4_Ruine_Mur_01", -21.5, 191.5, 6.0, 2.4, 0.2),
                                            ("Z4_Ruine_Mur_02", -11.8, 193.5, 4.0, 1.6, 1.3),
                                            ("Z4_Ruine_Mur_03", -26.0, 196.5, 3.2, 1.2, 1.7)):
        zz = z.gz(x, y)
        L.mesh_object(name, P.ruin_wall_builder(length, height, 0.7, rng.randint(0, 999)).translate((x, y, zz - 0.05)),
                      [L.M("M_Pierre_Ruine")], z.coll("ROCKS"), (x, y, zz - 0.05), (0.0, 0.0, rot),
                      props={"collider": "mesh", "role": "ruines anciennes (décor)"})
    zz = z.gz(-17.5, 197.5)
    L.mesh_object("Z4_Ruine_Arche", P.arch_builder(3.4, 4.4, 0.8, 42).translate((-17.5, 197.5, zz - 0.05)),
                  [L.M("M_Pierre_Ruine")], z.coll("ROCKS"), (-17.5, 197.5, zz - 0.05), (0.0, 0.0, 0.15),
                  props={"collider": "mesh", "role": "arche en ruine (décor)"})
    for x, y in ((-3.6, 157.0), (3.6, 157.0), (-3.6, 185.2), (3.6, 185.2), (6.6, 193.5)):
        mb, mats = P.lantern_post_builder()
        zz = z.gz(x, y)
        rot = 0.0 if x < 0 else math.pi
        L.mesh_object(z.name("Lanterne"), mb.translate((x, y, zz)), mats, z.coll("WOODEN_STRUCTURES"), (x, y, zz),
                      (0.0, 0.0, rot), props={"collider": "capsule"})
        z.point_light(z.name("LIGHT_Lanterne"), (x + (0.58 if x < 0 else -0.58), y, zz + 2.0), "#FFB45A", 70.0)
    for name, pts in (("Z4_Garde_Corps_Sud_O", [(-16.0, 158.4), (-12.0, 158.4), (-8.0, 158.4), (-4.8, 158.4)]),
                      ("Z4_Garde_Corps_Sud_E", [(4.8, 158.4), (8.0, 158.4), (12.0, 158.4), (16.0, 158.4)]),
                      ("Z4_Garde_Corps_Nord_O", [(-14.0, 183.6), (-10.0, 183.6), (-5.0, 183.6)]),
                      ("Z4_Garde_Corps_Nord_E", [(5.0, 183.6), (10.0, 183.6), (14.0, 183.6)])):
        z.rope_fence(name, pts)
    for x, y in ((42.0, 151.5), (42.0, 191.0)):
        for k in range(3):
            z.column(z.name("Pilier_Pont"), x + rng.uniform(-1.5, 1.5), y + rng.uniform(-1.5, 1.5),
                     17.6 - k * rng.uniform(0.5, 2.0), 38.0, r_idx=2)
    mb, mats = P.plank_bridge((42.0, 153.2, 17.6), (42.0, 189.3, 17.6), 2.2, 2.4, 43)
    L.mesh_object("Z4_Pont_Suspendu_Fond", mb, mats, z.coll("WOODEN_STRUCTURES"), (42.0, 153.2, 17.6),
                  props={"collider": "none", "role": "pont suspendu en arrière-plan (décor)"})
    bx, by, bz = Y.BELVEDERE
    z.rope_fence("Z4_Garde_Corps_Belvedere", [(bx - 2.6, by + 2.4), (bx + 0.2, by + 3.4), (bx + 3.2, by + 1.5),
                                               (bx + 3.6, by - 1.4), (bx + 1.0, by - 3.2)])
    bench = L.MeshBuilder()
    P.tube(bench, [(bx - 1.6, by - 1.0, bz + 0.42), (bx + 0.6, by - 1.8, bz + 0.42)], 0.22, 7, 0)
    for t in (0.2, 0.8):
        p = Vector((bx - 1.6, by - 1.0, bz)).lerp(Vector((bx + 0.6, by - 1.8, bz)), t)
        P.box(bench, p + Vector((0, 0, 0.12)), Vector((0.12, 0, 0)), Vector((0, 0.25, 0)), Vector((0, 0, 0.14)), 1)
    L.mesh_object("Z4_Banc_Belvedere", bench, [L.M("M_Tronc"), L.M("M_Bois_Sombre")], z.coll("WOODEN_STRUCTURES"),
                  (bx, by, bz), props={"collider": "mesh", "role": "banc du belvédère (point de vue)"})


def build_vegetation(z):
    south, north = Z.outline_of("Z4_Rive_Sud"), Z.outline_of("Z4_Rive_Nord")
    south_center = L.rrect(-18.0, 145.0, 18.0, 161.0, r=1.0, amp=0.0)
    z.scatter(south, avoid=[south_center], trees=4, bushes=4, zrange=(10.0, 11.0), seed=400)
    z.scatter(south, avoid=[L.rrect(-5.0, 145.0, 5.0, 161.0, r=1.0, amp=0.0)], ferns=16, grass=90, flowers=30,
              zrange=(10.0, 11.0), seed=401)
    keep = [L.rrect(-4.0, 181.0, 11.0, 202.0, r=1.0, amp=0.0), L.rrect(-28.0, 188.0, -9.0, 200.0, r=1.0, amp=0.0)]
    z.scatter(north, avoid=keep, trees=9, pines=3, bushes=7, ferns=18, grass=100, flowers=36, glow=("M_Lumineux_Orange",),
              zrange=(10.0, 11.0), seed=402)
    z.scatter(Z.outline_of("Z4_Falaise_Amont"), avoid=[L.rrect(-90.0, 159.0, -60.0, 183.0, r=1.0, amp=0.0)],
              trees=4, pines=6, bushes=4, grass=40, zrange=(25.5, 26.5), seed=403)
    z.scatter(Z.outline_of("Z4_Belvedere"), bushes=2, ferns=4, flowers=14, grass=20, zrange=(12.0, 13.0), seed=404)
    reeds = A.reeds_mesh(0)
    for k, x in enumerate((-28.0, -20.0, -12.5, 10.0, 18.5, 26.0, -24.0, -16.0, 14.0, 22.0)):
        y = 159.4 if k < 6 else 182.6
        A.instance(z.name("Roseaux_Eau"), reeds, z.coll("VEGETATION"), (x, y, Y.Z4_WATER - 0.2), z.rng.uniform(0, math.tau),
                   props={"collider": "none"})


def main():
    z = Z.Zone(TAG)
    build_river(z)
    build_rocks(z)
    build_chain(z)
    build_structures(z)
    build_vegetation(z)
    for pts in ([(0.0, 148.5), (0.0, 152.0), (0.0, 156.4)], [(0.0, 185.8), (2.0, 190.0), (4.0, 196.0)],
                [(14.5, 206.2), (18.0, 206.8), (22.0, 207.4)]):
        z.stone_path(z.name("Chemin_Dalles"), pts)
    z.placeholder("PLACEHOLDER_Z4_Recompense", (-4.0, 195.5, Y.Z4_GROUND + 0.6), "récompense de fin de salle : +affection")
    L.save()
    return {"objets_Z4": sum(len(c.all_objects) for c in bpy.data.collections if c.name.startswith("Z4_"))}


RESULT = main()

"""Étape 03 — Zone 2 « Pont de langues sur la chute » (franchir une cascade, sans pont).

Fiche : Caléon (vert, Bouton Langue) s'accroche à un piton de l'autre côté de la chute ;
Caléo (orange, Force) stabilise la plateforme glissante pendant la traversée ;
les 4 se balancent un par un au-dessus du vide.
Le bouclier du vert (cité par le brief, absent de la fiche ici) reste un placeholder.
Relançable : supprime puis recrée les sous-collections Z2_*.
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

TAG = "Z2"
CY = Y.Z2_CROSS_Y
HINGE = (-6.3, CY, Y.Z2_GROUND - 0.05)
PLATFORM_LEN, PLATFORM_HALF_W, PLATFORM_TILT = 3.7, 2.0, math.radians(4.0)
PITON = (6.0, CY)


def build_falls(z):
    x0, x1 = Y.Z2_FALLS_X
    xm = (x0 + x1) / 2
    z.ribbon("Z2_Eau_Haute", [(xm, 95.5, Y.Z2_FALLS_LIP), (xm, Y.Z2_FALLS_Y - 0.2, Y.Z2_FALLS_LIP)], (x1 - x0) + 0.6,
             "M_Eau_Rapide", props={"role": "rivière qui alimente la grande chute"}, step=1.4, cross=6)
    z.waterfall("Z2_Grande_Chute", (x0, Y.Z2_FALLS_Y, Y.Z2_FALLS_LIP), (x1, Y.Z2_FALLS_Y, Y.Z2_FALLS_LIP), (0, -1),
                Y.Z_VALLEY, mat="M_Cascade_Emeraude", curl=2.6, spread=0.5, thickness=1.5, step_u=1.0, step_v=1.6, amp=0.4)
    for i, (x, top, w) in enumerate(((-10.5, 12.0, 1.6), (8.6, 13.0, 1.8))):
        y = 82.9
        z.waterfall(f"Z2_Chute_Laterale_{i + 1:02d}", (x - w / 2, y, top), (x + w / 2, y, top), (0, -1), Y.Z_VALLEY,
                    mat="M_Cascade", curl=0.8, spread=0.6, thickness=0.5, foam=False)
        z.rock(z.name("Roche_Source"), "D", "M", x, y + 0.6, z=top + 0.1)
    for i, (cx, cy, cz, r, n) in enumerate(((xm, 78.0, -6.0, 7.0, 9), (xm, 76.5, 1.5, 4.5, 6), (xm - 5.5, 74.0, -2.0, 3.5, 4))):
        L.mesh_object(f"Z2_Embruns_{i + 1:02d}", P.mist_builder((cx, cy, cz), r, n, 300 + i, size=(2.0, 4.2)),
                      [L.M("M_Brume")], z.coll("WATERFALLS"), (cx, cy, cz), props={"collider": "none"})
    rng = random.Random(9)
    drops = [(rng.uniform(x0 - 1, x1 + 1), rng.uniform(75.5, 79.5), rng.uniform(-5.0, 14.0)) for _ in range(45)]
    L.mesh_object("Z2_Gouttelettes", P.sparkles_builder(drops, 0.06, 4), [L.M("M_Etincelles")],
                  z.coll("WATERFALLS"), drops[0], props={"collider": "none"})


def slab(mb, length, half_w, thick, rng, mat_top, mat_side):
    """Dalle de pierre irrégulière : x de 0 (charnière) à length, dessus à z = 0."""
    xs = [length * i / 3 for i in range(4)]
    ys = [-half_w + 2 * half_w * j / 3 for j in range(4)]
    top = [[mb.vert((x, y, 0.0 if i == 0 else rng.uniform(-0.05, 0.04))) for y in ys] for i, x in enumerate(xs)]
    bot = [[mb.vert((x + rng.uniform(-0.08, 0.08), y, -thick + rng.uniform(-0.1, 0.06))) for y in ys] for x in xs]
    for i in range(3):
        for j in range(3):
            mb.face((top[i][j], top[i + 1][j], top[i + 1][j + 1]), mat_top)
            mb.face((top[i][j], top[i + 1][j + 1], top[i][j + 1]), mat_top)
            mb.face((bot[i][j], bot[i][j + 1], bot[i + 1][j + 1], bot[i + 1][j]), mat_side)
    order = [(i, 0) for i in range(4)] + [(3, j) for j in range(1, 4)] + [(i, 3) for i in (2, 1, 0)] + [(0, j) for j in (2, 1)]
    ring_t = [top[i][j] for i, j in order]
    ring_b = [bot[i][j] for i, j in order]
    n = len(ring_t)
    for k in range(n):
        k1 = (k + 1) % n
        mb.face((ring_t[k], ring_b[k], ring_b[k1], ring_t[k1]), mat_side)


def build_platform(z):
    rng = random.Random(5)
    mb = L.MeshBuilder()
    slab(mb, PLATFORM_LEN, PLATFORM_HALF_W, 0.6, rng, 0, 1)
    for y in (-1.4, 1.4):
        P.box(mb, (PLATFORM_LEN - 0.15, y, -0.12), Vector((0.12, 0, 0)), Vector((0, 0.22, 0)), Vector((0, 0, 0.2)), 2)
    L.mesh_object("INT_Z2_PlateformeGlissante", mb.translate(HINGE), [L.M("M_Roche_Mouillee"), L.M("M_Roche"), L.M("M_Bois_Sombre")],
                  z.coll("INTERACTIVE_ELEMENTS"), HINGE, (0.0, PLATFORM_TILT, 0.0),
                  props={"role": "plateforme glissante au-dessus du vide ; Caléo (Force) la stabilise pendant la traversée",
                         "personnage": "Caléo (orange)", "pivot": "charnière côté falaise (axe Y)", "collider": "convex"})
    beams = L.MeshBuilder()
    for y in (-1.3, 1.3):
        a = Vector((HINGE[0] - 1.6, CY + y, HINGE[2] - 2.4))
        b = Vector((HINGE[0] + 2.6, CY + y, HINGE[2] - 0.62))
        d = (b - a) / 2
        P.box(beams, (a + b) / 2, d, Vector((0, 0.13, 0)), d.cross(Vector((0, 1, 0))).normalized() * 0.13, 0)
        P.box(beams, (HINGE[0] + 0.4, CY + y, HINGE[2] - 0.75), Vector((0.5, 0, 0)), Vector((0, 0.15, 0)), Vector((0, 0, 0.12)), 1)
    L.mesh_object("Z2_Supports_Plateforme", beams, [L.M("M_Bois_Sombre"), L.M("M_Metal")], z.coll("WOODEN_STRUCTURES"),
                  HINGE, props={"collider": "mesh"})
    z.placeholder("PLACEHOLDER_Z2_Bouclier", (HINGE[0] - 2.0, CY, Y.Z2_GROUND + 0.6),
                  "bouclier de Caléon cité par le brief, absent de la fiche pour cette salle", personnage="Caléon (vert)")


def build_piton(z):
    mb, mats = P.post_builder(height=2.6, radius=0.16, coil=True, ring=True, glow=True, lean=0.35)
    zz = z.gz(*PITON)
    piton = L.mesh_object("INT_Z2_Piton_01", mb.translate((PITON[0], PITON[1], zz)), mats, z.coll("INTERACTIVE_ELEMENTS"),
                          (PITON[0], PITON[1], zz), (0.0, 0.0, math.pi),
                          props={"role": "piton de l'autre côté de la chute : Caléon s'y accroche (Bouton Langue), "
                                         "puis les 4 se balancent un par un au-dessus du vide",
                                 "personnage": "Caléon (vert)", "portee_langue_m": Y.TONGUE_RANGE, "collider": "capsule"})
    ring = (PITON[0] - (0.35 + 0.16 + 0.22), PITON[1], zz + 2.6 - 0.18)
    L.empty("INT_Z2_Piton_01_Accroche", z.coll("INTERACTIVE_ELEMENTS"), ring, display="SPHERE", size=0.25,
            props={"role": "point d'accroche de la langue"}, parent=piton)
    z.trigger("TRIGGER_Z2_Vide", ((Y.Z2_CHASM_X[0] + Y.Z2_CHASM_X[1]) / 2, 70.0, -4.5), (10.5, 22.0, 17.0),
              "chute dans le vide : retour au checkpoint SPAWN_Z2")


def hanging_bridge(z, name, x_edge, y, top_z, direction, seed):
    """Restes d'un ancien pont effondré : poteaux au bord, planches pendues le long de la paroi."""
    rng = random.Random(seed)
    mb = L.MeshBuilder()
    for s in (-1.2, 1.2):
        post, _m = P.post_builder(height=1.4, coil=False)
        mb.add(post.translate((x_edge - direction * 0.5, y + s, top_z)))
        rope = [(x_edge + direction * (0.15 + 0.05 * k), y + s * 0.9 + rng.uniform(-0.1, 0.1), top_z + 1.1 - k * 0.9) for k in range(9)]
        P.tube(mb, [(x_edge - direction * 0.5, y + s, top_z + 1.15)] + rope, 0.035, 4, 1, cap_end=False)
    for k in range(9):
        if rng.random() < 0.25:
            continue
        c = Vector((x_edge + direction * (0.3 + 0.05 * k), y + rng.uniform(-0.15, 0.15), top_z + 0.3 - k * 0.72))
        tilt = rng.uniform(-0.35, 0.35)
        P.box(mb, c, Vector((0.04, 0, 0)), Vector((0, 1.15 * math.cos(tilt), 1.15 * math.sin(tilt))),
              Vector((0, -0.14 * math.sin(tilt), 0.14 * math.cos(tilt))), 4)
    L.mesh_object(name, mb, [L.M("M_Bois_Sombre"), L.M("M_Corde"), L.M("M_Metal"), L.M("M_Lumiere_Doree"), L.M("M_Bois")],
                  z.coll("WOODEN_STRUCTURES"), (x_edge, y, top_z), props={"collider": "none", "role": "ancien pont effondré (décor)"})


def build_decor(z):
    hanging_bridge(z, "Z2_Pont_Effondre_Ouest", Y.Z2_CHASM_X[0] - 0.1, 75.6, Y.Z2_GROUND, 1, 21)
    hanging_bridge(z, "Z2_Pont_Effondre_Est", Y.Z2_CHASM_X[1] + 0.1, 75.6, Y.Z2_GROUND, -1, 22)
    z.rope_fence("Z2_Garde_Corps_Ouest", [(-6.9, 61.6), (-6.9, 63.4), (-6.9, 65.2)])
    z.rope_fence("Z2_Garde_Corps_Est", [(5.3, 60.6), (5.3, 62.6), (5.3, 64.6)])
    vines = L.MeshBuilder()
    rng = random.Random(23)
    for i, (x, y0, y1) in enumerate(((-6.2, 61.0, 78.0), (4.7, 60.0, 79.0))):
        for k in range(9):
            y = rng.uniform(y0, y1)
            if abs(y - CY) < 2.6:
                continue
            vines.add(A.vine_builder((x, y, Y.Z2_GROUND - 0.25), rng.uniform(2.0, 6.0), 40 + i * 10 + k))
    for i, (x, y, top, r) in enumerate(((-2.0, 61.8, 2.2, 1.5), (2.4, 63.0, -2.0, 1.8), (-4.2, 74.0, -0.5, 1.2))):
        A.island(f"Z2_Rocher_Suspendu_{i + 1:02d}", L.blob(x, y, r, r * 0.85, n=14, amp=0.12, seed=40 + i), top, top - r * 2.2,
                 z.coll("ROCKS"), point_bottom=True, taper=0.35, step=0.8, inner=1.2, seed=40 + i,
                 props={"collider": "convex", "role": "rocher suspendu (décor)", "walkable": 0})
        for k in range(3):
            vines.add(A.vine_builder((x + rng.uniform(-r, r) * 0.6, y + rng.uniform(-r, r) * 0.6, top - r * 0.8),
                                     rng.uniform(1.5, 3.0), 90 + i * 5 + k))
    L.mesh_object("Z2_Lianes", vines, [L.M("M_Feuillage_A")], z.coll("VEGETATION"), (-6.2, 61.0, Y.Z2_GROUND),
                  props={"collider": "none"})
    for x, y, shape, size in ((-24.0, 63.0, "A", "L"), (-23.5, 76.5, "C", "L"), (20.5, 61.5, "E", "L"), (21.0, 75.0, "A", "M"),
                              (-12.0, 77.5, "D", "M"), (9.0, 79.0, "B", "M")):
        z.rock(z.name("Rocher"), shape, size, x, y)


def build_vegetation(z):
    west, east = Z.outline_of("Z2_Corniche_Ouest"), Z.outline_of("Z2_Corniche_Est")
    z.scatter(west, avoid=[L.rrect(-20.0, 63.5, -6.0, 73.5, r=1.0, amp=0.0)], trees=4, bushes=5, ferns=12, grass=70,
              flowers=24, zrange=(3.5, 4.6), seed=200)
    z.scatter(east, avoid=[L.rrect(4.5, 64.0, 12.0, 73.0, r=1.0, amp=0.0), L.rrect(9.0, 70.0, 18.0, 81.5, r=1.0, amp=0.0)],
              trees=4, bushes=5, ferns=12, grass=70, flowers=24, zrange=(3.5, 4.6), seed=201)
    massif = Z.outline_of("Z2_Massif_Chute")
    z.scatter(massif, avoid=[L.rrect(-6.5, 78.0, 5.0, 97.0, r=1.0, amp=0.0)], trees=5, pines=4, bushes=4, ferns=10,
              grass=50, flowers=12, zrange=(16.6, 17.4), seed=202)
    z.scatter(massif, ferns=10, reeds=6, zrange=(16.0, 17.4), seed=203, edge_band=(0.0, 1.0))


def main():
    z = Z.Zone(TAG)
    build_falls(z)
    build_platform(z)
    build_piton(z)
    build_decor(z)
    build_vegetation(z)
    for pts in ([(-16.0, 66.0), (-12.0, CY), (-7.4, CY)], [(5.8, CY), (10.5, 72.0), (13.6, 76.5)]):
        z.stone_path(z.name("Chemin_Dalles"), pts)
    z.area_light("LIGHT_Z2_Gouffre", (-0.75, 70.0, 15.0), "#D6FFF6", 900.0, 12.0)
    z.point_light("LIGHT_Z2_Embruns", (-0.75, 77.0, -2.0), "#7DF5E1", 500.0, radius=2.0)
    z.placeholder("PLACEHOLDER_Z2_Recompense", (16.0, 79.0, Y.Z2_GROUND + 0.6), "récompense de fin de salle : +affection")
    L.save()
    return {"objets_Z2": sum(len(c.all_objects) for c in L.bpy.data.collections if c.name.startswith("Z2_"))}


RESULT = main()

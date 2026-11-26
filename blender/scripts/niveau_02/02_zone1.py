"""Étape 02 — Zone 1 « Le courant coloré » (des courants colorés : ne pas se faire emporter).

Fiche : Caléane (violet) révèle la solution, le nénuphar sûr se met à briller ;
les 4 (Bouton Couleur) prennent la teinte du courant pour le traverser sans être emportés ;
Caléo (orange, Force) pousse un rondin pour couper un courant trop fort.
Relançable : supprime puis recrée les sous-collections Z1_*.
"""
import importlib
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2assets  # noqa: E402
import l2layout  # noqa: E402
import l2props  # noqa: E402
import l2lib  # noqa: E402
import l2zone  # noqa: E402

for _mod in (l2lib, l2layout, l2assets, l2props, l2zone):
    importlib.reload(_mod)
L, Y, A, P, Z = l2lib, l2layout, l2assets, l2props, l2zone

TAG = "Z1"
STREAMS = {  # couleur : (eau, cascade, lumière, matériau des particules)
    "Violet": ("M_Eau_Violette", "M_Cascade_Violette", "#B266FF", "M_Lumineux_Violet"),
    "Bleu": ("M_Eau_Bleue", "M_Cascade_Bleue", "#4D8BFF", "M_Cristal_Bleu"),
    "Vert": ("M_Eau_Verte", "M_Cascade_Verte", "#3DDC6A", "M_Cristal_Vert"),
}
SPRING_X = -13.6
LOG_START = (-9.5, 20.0)
LOG_END = (-9.5, 26.8)
LOG_LENGTH, LOG_RADIUS = 6.8, 0.45


def build_streams(z):
    x0, x1 = Y.Z1_CHANNEL_X
    for name, y0, y1 in Y.Z1_STREAMS:
        water, fall, glow, sparkle = STREAMS[name]
        yc, w = (y0 + y1) / 2, y1 - y0
        strong = name == "Bleu"
        z.ribbon(f"Z1_Courant_{name}", [(x0, yc, Y.Z1_WATER), (x1, yc, Y.Z1_WATER)], w + 1.6, water,
                 props={"couleur": name, "role": "courant coloré"}, step=1.4, cross=5)
        z.waterfall(f"Z1_Cascade_Source_{name}", (SPRING_X, yc - 1.3, 3.3), (SPRING_X, yc + 1.3, 3.3), (1, 0),
                    Y.Z1_WATER, mat=fall, curl=0.9, spread=0.35, thickness=0.5, step_u=0.8, step_v=0.9)
        z.waterfall(f"Z1_Chute_Est_{name}", (18.7, y0 + 0.2, Y.Z1_WATER), (18.7, y1 - 0.2, Y.Z1_WATER), (1, 0),
                    Y.Z_VALLEY, mat=fall, curl=2.2 if strong else 1.5, spread=0.45, thickness=0.8)
        z.trigger(f"TRIGGER_Z1_Courant_{name}", ((x0 + x1) / 2, yc, -0.8), (x1 - x0, w, 1.8),
                  "courant : emporte un personnage, sauf s'il prend sa teinte (Bouton Couleur)",
                  couleur=name, sens="+X", force="forte" if strong else "normale")
        # Source magique : roches qui encadrent la sortie d'eau, halo coloré, particules
        for s in (-1, 1):
            z.rock(z.name("Roche_Source"), "E", "L", SPRING_X - 0.4, yc + s * 2.5, z=Y.Z1_BED)
        z.rock(z.name("Roche_Source"), "D", "M", SPRING_X - 0.5, yc, z=3.45)
        z.point_light(f"LIGHT_Z1_Source_{name}", (SPRING_X + 1.4, yc, 1.4), glow, 160.0, radius=0.8)
        pts = [(SPRING_X + 0.6 + z.rng.uniform(0, 2.5), yc + z.rng.uniform(-2.2, 2.2), z.rng.uniform(-0.2, 3.0))
               for _ in range(14)]
        L.mesh_object(f"Z1_Particules_Source_{name}", P.sparkles_builder(pts, 0.05, len(name)), [L.M(sparkle)],
                      z.coll("WATERFALLS"), pts[0], props={"collider": "none"})


def build_lily_pads(z):
    yc = 13.5
    zz = Y.Z1_WATER + 0.04
    me_sur = A.asset("MSH_Nenuphar_Sur", lambda: (A.lily_pad_builder(1.15, 78), [L.M("M_Nenuphar_Sur"), L.M("M_Nenuphar_Dessous")]))
    me_pad = A.asset("MSH_Nenuphar_Jeu", lambda: (A.lily_pad_builder(1.15, 77), [L.M("M_Nenuphar"), L.M("M_Nenuphar_Dessous")]))
    A.instance("INT_Z1_NenupharSur", me_sur, z.coll("INTERACTIVE_ELEMENTS"), (1.5, yc, zz), 0.4,
               props={"role": "nénuphar sûr : brille quand Caléane révèle la solution", "personnage": "Caléane (violet)",
                      "emission": "M_Nenuphar_Sur, nœud « Revele » 0/1", "collider": "mesh"})
    for i, (x, dy, rot) in enumerate(((-4.5, -0.2, 1.2), (6.5, 0.25, 2.6), (-10.2, 0.1, 4.0))):
        A.instance(f"INT_Z1_Nenuphar_{i + 1:02d}", me_pad, z.coll("OBSTACLES"), (x, yc + dy, zz), rot,
                   props={"role": "nénuphar non sûr (comportement à définir)", "sur": 0, "collider": "mesh"})
    lotus = (A.water_lily_mesh(0), A.water_lily_mesh(1))
    for name, y0, y1 in Y.Z1_STREAMS:
        if name == "Bleu":
            continue
        for k in range(7):
            x = z.rng.uniform(-12.0, 16.0)
            if any(abs(x - px) < 2.2 for px in (1.5, -4.5, 6.5, -10.2)):
                continue
            y = z.rng.choice((y0 + 0.7, y1 - 0.7)) + z.rng.uniform(-0.3, 0.3)
            A.instance(z.name("Nenuphar_Deco"), A.lily_pad_mesh(z.rng.randint(0, 1)), z.coll("VEGETATION"),
                       (x, y, zz - 0.01), z.rng.uniform(0, math.tau), props={"collider": "none"})
            if k % 2 == 0:
                A.instance(z.name("Lotus"), lotus[k % 4 == 0], z.coll("VEGETATION"),
                           (x + 0.25, y + 0.1, zz), z.rng.uniform(0, math.tau), props={"collider": "none"})


def build_log(z):
    """Rondin poussable : pivot sur son axe (il glisse le long de Y vers le courant bleu)."""
    mb = L.MeshBuilder()
    half = LOG_LENGTH / 2
    pts = [(0.04 * math.sin(i), -half + i * LOG_LENGTH / 4, 0.0) for i in range(5)]
    A.tube(mb, pts, [LOG_RADIUS * f for f in (0.95, 1.0, 1.03, 1.0, 0.92)], 8, 0, cap_end=False)
    for end_pt, sgn in ((pts[0], -1), (pts[-1], 1)):
        ring = A.circle_pts((end_pt[0], end_pt[1], 0.0), LOG_RADIUS * 0.93, 8, axis="Y")
        ids = [mb.vert(p) for p in ring]
        c = mb.vert((end_pt[0], end_pt[1] + sgn * 0.02, 0.0))
        for k in range(8):
            tri = (ids[(k + 1) % 8], ids[k], c) if sgn > 0 else (ids[k], ids[(k + 1) % 8], c)
            mb.face(tri, 1)
    A.tube(mb, [(LOG_RADIUS * 0.8, -1.2, 0.2), (LOG_RADIUS * 1.6, -1.0, 0.55)], [0.12, 0.07], 5, 0)
    A.tube(mb, [(-LOG_RADIUS * 0.7, 1.6, 0.25), (-LOG_RADIUS * 1.5, 1.9, 0.6)], [0.1, 0.06], 5, 0)
    pos = (LOG_START[0], LOG_START[1], Y.Z1_GROUND + LOG_RADIUS)
    L.mesh_object("INT_Z1_RondinPoussable", mb.translate(pos), [L.M("M_Tronc"), L.M("M_Bois")],
                  z.coll("INTERACTIVE_ELEMENTS"), pos,
                  props={"role": "rondin poussé par Caléo (Force) pour couper le courant bleu, trop fort",
                         "personnage": "Caléo (orange)", "deplacement": "glisse vers +Y de 6,8 m",
                         "collider": "convex", "ecart_brief": "brief : rocher poussé par le vert ; fiche : rondin poussé par Caléo"})
    L.empty("INT_Z1_RondinPoussable_Arrivee", z.coll("INTERACTIVE_ELEMENTS"),
            (LOG_END[0], LOG_END[1], Y.Z1_WATER + LOG_RADIUS * 0.35), display="CUBE", size=0.5,
            props={"role": "position d'arrivée du rondin : il flotte en travers du courant bleu (dessus à +0,16 m)",
                   "maintien": "Caléo (Force) le retient ; relais possible par une langue depuis la rive nord"})
    for x, y in ((-11.6, 23.3), (-7.4, 23.3)):
        z.post(z.name("Poteau"), x, y, height=1.3)


def build_rocks_and_platforms(z):
    for i, (x, y) in enumerate(((4.0, 27.0), (-3.0, 40.5))):
        z.rock(f"Z1_Plateforme_Rocher_{i + 1:02d}", "C", "S", x, y, z=Y.Z1_WATER - 0.2, cat="PLATFORMS",
               props={"role": "halte au milieu du courant (atteinte en Bouton Couleur)"})
    for _name, y0, y1 in Y.Z1_STREAMS:
        for _ in range(4):
            x = z.rng.uniform(-12.0, 17.5)
            if -11.5 < x < -7.5 or -6.5 < x < 9.0:
                continue
            y = z.rng.choice((y0 + 0.2, y1 - 0.2))
            z.rock(z.name("Rocher_Berge"), z.rng.choice("ABDE"), z.rng.choice(("M", "M", "L")), x, y, z=Y.Z1_BED)
    for x, y in ((-20.0, 2.0), (-22.5, 22.0), (-19.0, 31.0), (-24.0, 45.0), (15.0, -8.0), (16.0, 53.0)):
        z.rock(z.name("Rocher"), z.rng.choice("ACE"), "L", x, y)
    for _name, y0, y1 in Y.Z1_STREAMS:
        for s in (-1, 1):
            yc = (y0 + y1) / 2 + s * 3.4
            z.column(z.name("Colonne_Source"), -14.7, yc, Y.Z1_WEST_TOP + z.rng.uniform(-0.6, 0.6), 9.0, r_idx=0)


def build_shrine(z):
    z.column("Z1_Autel_Pilier", -18.5, 40.5, Y.Z1_WEST_TOP + 2.0, 3.0, r_idx=0, cat="ROCKS")
    L.mesh_object("Z1_Autel_Cristal", P.sparkles_builder([(-18.5, 40.5, Y.Z1_WEST_TOP + 2.8)], 0.42, 3),
                  [L.M("M_Cristal_Vert")], z.coll("ROCKS"), (-18.5, 40.5, Y.Z1_WEST_TOP + 2.8), props={"collider": "none"})
    z.point_light("LIGHT_Z1_Autel", (-18.5, 39.5, Y.Z1_WEST_TOP + 3.4), "#5CFF8A", 90.0)


def build_wood(z):
    mb, mats = P.plank_bridge((12.5, 10.4, 0.05), (12.5, 16.6, 0.05), 2.2, 0.3, 11, broken=(7, 8, 9, 10))
    L.mesh_object("Z1_Pont_Brise", mb, mats, z.coll("WOODEN_STRUCTURES"), (12.5, 10.4, 0.05),
                  props={"collider": "mesh", "role": "vieux pont cassé (décor)"})
    mb, mats = P.dock_builder((17.4, 49.5), (21.8, 49.5), 3.0, 0.05, 12, post_depth=3.5)
    L.mesh_object("Z1_Belvedere_Ponton", mb, mats, z.coll("WOODEN_STRUCTURES"), (17.4, 49.5, 0.05),
                  props={"collider": "mesh", "role": "point de vue sur la vallée"})
    for x, y in ((21.6, 48.1), (21.6, 50.9), (0.2, 10.3), (2.9, 10.3), (-0.6, 43.4), (2.6, 43.4)):
        z.post(z.name("Poteau"), x, y, height=1.4)


def build_vegetation(z):
    lane = L.rrect(-12.5, -12.0, 9.5, 57.0, r=1.0, amp=0.0)
    banks = ("Z1_Berge_Depart", "Z1_Berge_A", "Z1_Berge_B", "Z1_Berge_C")
    for i, bank in enumerate(banks):
        poly = Z.outline_of(bank)
        z.scatter(poly, avoid=[lane], trees=2, bushes=3, ferns=10, grass=60, flowers=26, reeds=5,
                  zrange=(-0.6, 0.6), seed=100 + i, edge_band=(0.3, 2.2))
    west = Z.outline_of("Z1_Falaise_Sources")
    z.scatter(west, trees=9, pines=3, bushes=8, ferns=14, grass=80, flowers=30, zrange=(4.5, 6.5), seed=150,
              glow=("M_Lumineux_Violet",))
    # Clairière de départ : décor au milieu, couloir des spawns laissé libre
    start = Z.outline_of("Z1_Berge_Depart")
    spawn_lane = L.rrect(-5.0, -7.0, 5.0, 11.5, r=1.0, amp=0.0)
    z.scatter(start, avoid=[spawn_lane], bushes=6, ferns=12, flowers=30, zrange=(-0.6, 0.6), seed=170,
              glow=("M_Lumineux_Or",))
    for x, y, shape, size in ((-8.5, -4.0, "A", "M"), (8.0, 1.5, "E", "M"), (-9.5, 6.5, "D", "S"), (11.0, -6.5, "C", "M")):
        z.rock(z.name("Rocher_Clairiere"), shape, size, x, y)


def build_paths(z):
    """Dalles qui guident vers chaque traversée (lisibilité à la TV)."""
    for pts in ([(0.0, -6.0), (0.6, 4.0), (1.5, 10.4)],
                [(1.5, 16.6), (-3.0, 19.5), (-6.5, 23.4)],
                [(-3.0, 30.4), (-2.5, 34.0), (-2.6, 37.6)],
                [(-2.6, 43.4), (-4.0, 47.0), (-6.0, 50.0)]):
        z.stone_path(z.name("Chemin_Dalles"), pts)


def main():
    z = Z.Zone(TAG)
    build_streams(z)
    build_lily_pads(z)
    build_log(z)
    build_rocks_and_platforms(z)
    build_shrine(z)
    build_wood(z)
    build_vegetation(z)
    build_paths(z)
    z.placeholder("PLACEHOLDER_Z1_Recompense", (2.0, 50.5, 0.6), "récompense de fin de salle : +affection")
    L.save()
    return {"objets_Z1": sum(len(c.all_objects) for c in L.bpy.data.collections if c.name.startswith("Z1_"))}


RESULT = main()

"""Étape 04 — Zone 3 « Le gardien invisible du bassin » (un poisson-ombre invisible patrouille).

Fiche : Caléa (bleu) anticipe le danger et révèle le gardien et son trajet (« ! ») ;
les 4 (Bouton Couleur), immobiles sur les nénuphars à la teinte de l'eau, deviennent invisibles ;
Caléon (vert, Bouclier) encaisse une vague si un frère bouge trop tôt.
Relançable : supprime puis recrée les sous-collections Z3_*.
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

TAG = "Z3"
CX, CY = Y.Z3_CENTER
RX, RY = Y.Z3_BASIN
PADS = [(4.0, 110.4), (6.2, 113.3), (3.4, 116.0), (6.0, 118.8), (3.2, 121.5), (5.6, 124.3), (3.6, 127.0)]
PAD_R = 1.2
GUARD = (9.5, 7.5, 5.2)          # demi-axes et altitude de la patrouille
GUARD_START = math.radians(200)
SOURCE_ROCK = (-6.3, 130.3)


def floor_z(x, y):
    nx, ny = (x - CX) / (RX + 0.8), (y - CY) / (RY + 0.8)
    return 2.7 + 1.9 * (nx * nx + ny * ny) + 0.25 * L.n3(x * 0.2, y * 0.2, 3.0)


def ellipse(rx, ry, n, z, start=0.0):
    return [(CX + rx * math.cos(start + math.tau * k / n), CY + ry * math.sin(start + math.tau * k / n), z) for k in range(n)]


def build_basin(z):
    A.island("Z3_Fond_Bassin", L.blob(CX, CY, RX + 0.8, RY + 0.8, n=40, amp=0.02, seed=301), floor_z, 0.0,
             z.coll("TERRAIN"), materials=[L.M("M_Fond_Bassin"), L.M("M_Fond_Ombre"), L.M("M_Roche")],
             top_mat_fn=lambda x, y: 1 if L.n3(x * 0.11, y * 0.11, 7.0) > 0.12 else 0,
             lip_mat=2, side_mat=2, inner=2.0, top_amp=0.15, seed=301,
             props={"walkable": 0, "role": "fond du bassin et zones d'ombre sous l'eau"})
    z.water_poly("Z3_Eau_Bassin", L.blob(CX, CY, RX + 0.6, RY + 0.6, n=44, amp=0.0), Y.Z3_WATER, "M_Eau_Bassin",
                 props={"role": "grand bassin transparent"}, step=1.8, inner=2.0, amp=0.03)
    z.ribbon("Z3_Exutoire", [(CX + RX - 0.5, CY, Y.Z3_WATER), (27.9, CY, Y.Z3_WATER)], 4.0, "M_Eau_Riviere",
             props={"role": "exutoire du bassin"}, step=1.2, cross=4)
    z.waterfall("Z3_Chute_Exutoire", (27.7, CY - 1.6, Y.Z3_WATER), (27.7, CY + 1.6, Y.Z3_WATER), (1, 0), Y.Z_VALLEY,
                curl=1.5, spread=0.6, thickness=0.6)
    mb, mats = P.plank_bridge((22.0, 115.0, Y.Z3_GROUND + 0.05), (22.0, 121.0, Y.Z3_GROUND + 0.05), 3.0, 0.15, 33)
    L.mesh_object("Z3_Pont_Exutoire", mb, mats, z.coll("WOODEN_STRUCTURES"), (22.0, 115.0, Y.Z3_GROUND + 0.05),
                  props={"collider": "mesh", "role": "passage pour contourner le bassin"})


def build_source(z):
    sx, sy = SOURCE_ROCK
    A.island("Z3_Rocher_Source", L.blob(sx, sy, 2.8, 2.4, n=18, amp=0.1, seed=302), 10.4, 6.0, z.coll("TERRAIN"),
             step=0.9, inner=1.2, seed=302, props={"walkable": 0, "role": "rocher d'où jaillit la source du bassin"})
    d = Vector((CX - sx, CY - sy, 0.0)).normalized()
    across = Vector((-d.y, d.x, 0.0))
    lip = Vector((sx, sy, 10.25)) + d * 2.6
    z.ribbon("Z3_Ruisseau_Source", [(sx, sy, 10.45), tuple(lip + Vector((0, 0, 0.2)))], 1.6, "M_Eau_Riviere", step=0.8, cross=3)
    z.waterfall("Z3_Cascade_Source", tuple(lip - across), tuple(lip + across), (d.x, d.y), Y.Z3_WATER,
                curl=1.2, spread=0.4, thickness=0.5, step_u=0.8, step_v=1.0)


def build_pads_and_dock(z):
    me = A.asset("MSH_Nenuphar_Bassin", lambda: (A.lily_pad_builder(PAD_R, 79), [L.M("M_Nenuphar"), L.M("M_Nenuphar_Dessous")]))
    for i, (x, y) in enumerate(PADS):
        A.instance(f"INT_Z3_Nenuphar_{i + 1:02d}", me, z.coll("INTERACTIVE_ELEMENTS"), (x, y, Y.Z3_WATER + 0.04),
                   z.rng.uniform(0, math.tau),
                   props={"role": "nénuphar : immobiles dessus, à la teinte de l'eau (Bouton Couleur), les 4 sont invisibles",
                          "collider": "mesh"})
    mb, mats = P.dock_builder((CX, 102.6), (CX, 108.4), 3.0, Y.Z3_GROUND + 0.02, 31, post_depth=3.0)
    L.mesh_object("Z3_Ponton", mb, mats, z.coll("WOODEN_STRUCTURES"), (CX, 102.6, Y.Z3_GROUND), props={"collider": "mesh"})
    for x in (CX - 2.0, CX + 2.0):
        mb, mats = P.lantern_post_builder()
        zz = z.gz(x, 103.2)
        L.mesh_object(z.name("Lanterne"), mb.translate((x, 103.2, zz)), mats, z.coll("WOODEN_STRUCTURES"), (x, 103.2, zz),
                      (0.0, 0.0, 0.0 if x > CX else math.pi), props={"collider": "capsule"})
        z.point_light(z.name("LIGHT_Lanterne"), (x + (0.58 if x > CX else -0.58), 103.2, zz + 2.0), "#FFB45A", 60.0)


def build_guardian(z):
    rx, ry, gz = GUARD
    pts = ellipse(rx, ry, 16, gz, GUARD_START)
    z.path("PATH_Z3_Gardien", pts, "trajet de patrouille du poisson-ombre (sens trigonométrique)", cyclic=True)
    fx, fy = pts[0][0], pts[0][1]
    t = Vector((-rx * math.sin(GUARD_START), ry * math.cos(GUARD_START), 0.0)).normalized()
    fish = L.mesh_object("INT_Z3_PoissonOmbre", P.fish_builder(4.2), [L.M("M_Poisson_Ombre")], z.coll("OBSTACLES"),
                         (0.0, 0.0, 0.0), props={"role": "gardien invisible : patrouille le bassin le long de PATH_Z3_Gardien",
                                                 "revele_par": "Caléa (bleu) : anticiper le danger", "collider": "trigger"})
    fish.location = (fx, fy, gz)
    fish.rotation_euler = (0.0, 0.0, math.atan2(-t.x, t.y))
    back = -t
    side = Vector((-t.y, t.x, 0.0))
    ws = Y.Z3_WATER + 0.03
    cues = L.MeshBuilder()
    for r0, r1 in ((0.6, 0.72), (1.3, 1.4), (2.1, 2.18)):
        cues.add(P.ring_builder((fx, fy, ws), r0, r1, segs=24))
    for s in (-1, 1):
        for k in range(4):
            a = Vector((fx, fy, ws)) + back * (1.6 + k * 0.75) + side * s * (0.35 + k * 0.32)
            b = a + back * 0.5 + side * s * 0.2
            n = (b - a).normalized().cross(Vector((0, 0, 1))) * (0.09 - k * 0.015)
            ids = [cues.vert(a + n), cues.vert(a - n), cues.vert(b - n), cues.vert(b + n)]
            cues.face(ids if s > 0 else ids[::-1])
    cue_ob = L.mesh_object("Z3_Remous_Sillage_Gardien", cues, [L.M("M_Remous")], z.coll("WATER"), (fx, fy, ws),
                           props={"collider": "none", "role": "remous et sillage : trahissent la présence du gardien"})
    shadow = L.MeshBuilder()
    fz = floor_z(fx, fy) + 0.08
    rim = [shadow.vert((fx + t.x * 2.2 * math.cos(a) + side.x * 0.9 * math.sin(a),
                        fy + t.y * 2.2 * math.cos(a) + side.y * 0.9 * math.sin(a), fz)) for a in (math.tau * k / 12 for k in range(12))]
    c = shadow.vert((fx, fy, fz))
    for k in range(12):
        shadow.face((rim[k], rim[(k + 1) % 12], c))
    shadow_ob = L.mesh_object("Z3_Ombre_Gardien", shadow, [L.M("M_Poisson_Ombre")], z.coll("WATER"), (fx, fy, fz),
                              props={"collider": "none", "role": "ombre du gardien sur le fond"})
    alert = L.MeshBuilder()
    rng = random.Random(4)
    top = Vector((fx, fy, Y.Z3_WATER + 1.7))
    P.blob_sphere(alert, tuple(top), 0.42, 0, rng, jitter=0.0)
    front = top + Vector((0, -0.4, 0))
    P.box(alert, front + Vector((0, 0, 0.08)), Vector((0.06, 0, 0)), Vector((0, 0.05, 0)), Vector((0, 0, 0.17)), 1)
    P.box(alert, front - Vector((0, 0, 0.2)), Vector((0.06, 0, 0)), Vector((0, 0.05, 0)), Vector((0, 0, 0.05)), 1)
    alert_ob = L.mesh_object("INT_Z3_Alerte", alert, [L.M("M_Alerte_Gardien"), L.M("M_Bois_Sombre")], z.coll("HIDDEN_ELEMENTS"),
                             tuple(top), props={"role": "« ! » au-dessus du gardien quand Caléa anticipe le danger",
                                                "personnage": "Caléa (bleu)", "collider": "none"})
    for ob in (cue_ob, shadow_ob, alert_ob):
        L.set_parent(ob, fish)
    dashes = L.MeshBuilder()
    for k in range(30):
        a = GUARD_START + math.tau * k / 30
        p = Vector((CX + rx * math.cos(a), CY + ry * math.sin(a), Y.Z3_WATER + 0.05))
        tg = Vector((-rx * math.sin(a), ry * math.cos(a), 0.0)).normalized()
        P.box(dashes, p, tg * 0.35, Vector((-tg.y, tg.x, 0.0)) * 0.1, Vector((0, 0, 0.02)), 0)
    L.mesh_object("INT_Z3_TrajetGardien", dashes, [L.M("M_Trajet_Gardien")], z.coll("HIDDEN_ELEMENTS"),
                  (CX, CY, Y.Z3_WATER + 0.05),
                  props={"role": "trajet du gardien révélé par Caléa (+1 s d'anticipation)", "personnage": "Caléa (bleu)",
                         "emission": "M_Trajet_Gardien, nœud « Revele » 0/1", "collider": "none"})
    z.trigger("TRIGGER_Z3_Vague", (CX, CY, Y.Z3_WATER + 0.5), (2 * RX, 2 * RY, 2.4),
              "un frère bouge trop tôt : une vague part ; Caléon (Bouclier) peut l'encaisser", personnage="Caléon (vert)")


def build_decor(z):
    rng = random.Random(77)
    A.instance("Z3_Arbre_Penche", A.tree_mesh(3), z.coll("VEGETATION"), (-9.0, 106.5, z.gz(-9.0, 106.5) - 0.1), 0.6,
               tilt=(-0.22, 0.18), props={"collider": "capsule"})
    for _ in range(12):
        a = math.radians(rng.uniform(0, 360))
        deg = math.degrees(a) % 360
        if deg < 12 or deg > 348 or 75 < deg < 105 or 255 < deg < 285 or 112 < deg < 138:
            continue
        x, y = CX + (RX - 0.2) * math.cos(a), CY + (RY - 0.2) * math.sin(a)
        z.rock(z.name("Rocher_Bord"), rng.choice("ABDE"), rng.choice(("M", "L")), x, y, z=Y.Z3_WATER - 0.7)
    lotus = (A.water_lily_mesh(0), A.water_lily_mesh(1))
    for k in range(26):
        a = rng.uniform(0, math.tau)
        r = math.sqrt(rng.uniform(0.15, 0.85))
        x, y = CX + RX * r * math.cos(a), CY + RY * r * math.sin(a)
        if abs(x - 4.8) < 3.4:
            continue
        A.instance(z.name("Nenuphar_Deco"), A.lily_pad_mesh(rng.randint(0, 2)), z.coll("VEGETATION"),
                   (x, y, Y.Z3_WATER + 0.03), rng.uniform(0, math.tau), props={"collider": "none"})
        if k % 3 == 0:
            A.instance(z.name("Lotus"), lotus[k % 2], z.coll("VEGETATION"), (x + 0.3, y, Y.Z3_WATER + 0.04),
                       rng.uniform(0, math.tau), props={"collider": "none"})
    algae = L.MeshBuilder()
    for k in range(46):
        a = rng.uniform(0, math.tau)
        r = math.sqrt(rng.uniform(0.05, 0.95))
        x, y = CX + RX * r * math.cos(a), CY + RY * r * math.sin(a)
        base = floor_z(x, y)
        h = min(rng.uniform(1.2, 2.6), Y.Z3_WATER - base - 0.4)
        if h < 0.5:
            continue
        prev = None
        for s in range(6):
            zz = base + h * s / 5
            off = Vector((0.15 * math.sin(s * 1.3 + k), 0.0, 0.0))
            w = 0.12 * (1 - s / 6)
            pair = (algae.vert(Vector((x, y, zz)) + off + Vector((w, 0, 0))), algae.vert(Vector((x, y, zz)) + off - Vector((w, 0, 0))))
            if prev:
                algae.face((prev[0], prev[1], pair[1], pair[0]))
            prev = pair
    L.mesh_object("Z3_Algues", algae, [L.M("M_Feuillage_B")], z.coll("VEGETATION"), (CX, CY, 3.0), props={"collider": "none"})
    flies = [(CX + rng.uniform(-RX, RX), CY + rng.uniform(-RY, RY), rng.uniform(7.2, 10.0)) for _ in range(34)]
    L.mesh_object("Z3_Lucioles", P.sparkles_builder(flies, 0.04, 6), [L.M("M_Lumineux_Or")], z.coll("WATER"),
                  flies[0], props={"collider": "none"})
    for x, y in ((-6.0, 133.5), (-1.5, 135.2), (12.5, 134.0), (-15.0, 121.0), (-14.0, 110.0)):
        A.instance(z.name("Champignon"), A.mushroom_mesh("M_Lumineux_Cyan"), z.coll("VEGETATION"),
                   (x, y, z.gz(x, y) - 0.02), rng.uniform(0, math.tau), props={"collider": "none"})
    for x, y, shape, size in ((-16.0, 112.0, "A", "L"), (-14.5, 128.0, "C", "M"), (21.5, 106.5, "E", "L"),
                              (20.0, 130.5, "A", "M"), (11.0, 136.0, "D", "M")):
        z.rock(z.name("Rocher"), shape, size, x, y)


def build_vegetation(z):
    ring = Z.outline_of("Z3_Berges_Bassin")
    inner_path = L.blob(CX, CY, RX + 3.2, RY + 3.2, n=40, amp=0.0)
    keep_clear = [inner_path, L.rrect(-3.0, 99.0, 16.0, 106.0, r=1.0, amp=0.0), L.rrect(-4.0, 128.0, 8.0, 138.0, r=1.0, amp=0.0)]
    camera_side = L.rrect(-24.0, 95.0, 30.0, 109.0, r=1.0, amp=0.0)   # pas de grands arbres entre la caméra et le bassin
    z.scatter(ring, avoid=keep_clear + [camera_side], trees=10, pines=2, zrange=(6.5, 7.5), seed=300)
    z.scatter(ring, avoid=keep_clear, bushes=8, ferns=24, grass=110, flowers=40, reeds=14,
              zrange=(6.5, 7.5), seed=301, edge_band=(0.2, 1.6))


def main():
    z = Z.Zone(TAG)
    build_basin(z)
    build_source(z)
    build_pads_and_dock(z)
    build_guardian(z)
    build_decor(z)
    build_vegetation(z)
    for pts in ([(12.5, 103.0), (8.0, 103.4), (5.6, 103.0)], [(3.6, 130.0), (2.6, 132.2), (2.0, 134.6)]):
        z.stone_path(z.name("Chemin_Dalles"), pts)
    z.area_light("LIGHT_Z3_Bassin", (CX, CY, 17.0), "#BFFFF0", 1100.0, 22.0)
    z.placeholder("PLACEHOLDER_Z3_Recompense", (0.0, 133.5, Y.Z3_GROUND + 0.6), "récompense de fin de salle : +affection")
    L.save()
    return {"objets_Z3": sum(len(c.all_objects) for c in L.bpy.data.collections if c.name.startswith("Z3_"))}


RESULT = main()

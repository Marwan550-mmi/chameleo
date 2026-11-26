"""Étape 02 (niveau 4) — les 5 salles : éléments interactifs, volumes, trajets, effets de vent et de magie.
Relançable : supprime puis recrée les sous-collections SAL_*."""
import importlib
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l4base  # noqa: E402

importlib.reload(l4base)
B = l4base
L, A, P = B.L, B.A, B.P
bpy, Vector = B.bpy, B.Vector

TAG = "SAL"
REWARD = "récompense de fin de salle : +affection"


def C(cat):
    return B.coll(cat, TAG)


def obj(name, mb, mats, cat, pivot, rot=(0.0, 0.0, 0.0), local=False, **props):
    """local=True : maillage construit autour de l'origine (sinon : coordonnées monde)."""
    if local:
        mb.translate(pivot)
    p = {"collider": "none"}
    p.update(props)
    return L.mesh_object(name, mb, [L.M(m) for m in mats], C(cat), pivot, rot, props=p)


def trigger(name, center, size, role, **props):
    return L.trigger_box(name, C("OBSTACLES"), center, size, props=dict(role=role, **props))


def placeholder(name, loc, role, **props):
    return L.empty(name, C("INTERACTIVE_ELEMENTS"), loc, display="SPHERE", size=0.6, props=dict(role=role, a_completer=1, **props))


def path(name, pts, role, cat="INTERACTIVE_ELEMENTS"):
    parent = L.empty(name, C(cat), pts[0], size=0.8, props={"role": role, "points": len(pts)})
    for i, p in enumerate(pts):
        L.empty(f"{name}_P{i:02d}", C(cat), p, display="SPHERE", size=0.25, parent=parent)
    curve = bpy.data.curves.new(f"{name}_Courbe", "CURVE")
    curve.dimensions = "3D"
    sp = curve.splines.new("POLY")
    sp.points.add(len(pts) - 1)
    for q, p in zip(sp.points, pts):
        q.co = (p[0] - pts[0][0], p[1] - pts[0][1], p[2] - pts[0][2], 1.0)
    ob = L.new_object(f"{name}_Courbe", curve, C(cat), pts[0])
    L.set_parent(ob, parent)
    ob.hide_render = True
    return parent


def hook(name, anchor, ring_z, cat="INTERACTIVE_ELEMENTS", **props):
    """Point d'accroche : corde qui pend d'une branche et anneau doré lumineux."""
    mb = L.MeshBuilder()
    a = Vector(anchor)
    ring = Vector((a.x, a.y, ring_z))
    A.tube(mb, [a, ring + Vector((0, 0, 0.35))], 0.04, 4, 0, cap_end=False)
    A.tube(mb, A.circle_pts(tuple(ring), 0.35, 14, axis="Y"), 0.06, 6, 1, closed=True)
    return obj(name, mb, ("M_Corde", "M_Lumiere_Doree"), cat, tuple(ring), collider="trigger", **props)


def high_branch(name, start, end, seed):
    d = Vector(end) - Vector(start)
    mb, _tip = B.branch_builder(start, d, d.length, 1.0, 0.0, seed)
    obj(name, mb, ("M_Ecorce",), "TREE_BRANCHES", start, collider="mesh")


def wind(name, center, size, direction, count, seed):
    rng = random.Random(seed)
    cx, cy, cz = center
    sx, sy, sz = size
    streaks, leaves = L.MeshBuilder(), L.MeshBuilder()
    d = Vector(direction).normalized()
    for k in range(count):
        p = Vector((cx + rng.uniform(-sx, sx) / 2, cy + rng.uniform(-sy, sy) / 2, cz + rng.uniform(-sz, sz) / 2))
        streaks.add(B.wind_streak_builder(p - d * 3, d, rng.uniform(5, 9), seed + k, width=rng.uniform(0.15, 0.3)))
    for k in range(count * 2):
        p = Vector((cx + rng.uniform(-sx, sx) / 2, cy + rng.uniform(-sy, sy) / 2, cz + rng.uniform(-sz, sz) / 2))
        leaves.add(A.vine_builder(p, 0.4, seed + 99 + k))
    obj(f"{name}_Traînees", streaks, ("M_Vent",), "WIND_ELEMENTS", center, role="courants d'air stylisés (sens du vent)")
    obj(f"{name}_Feuilles_Volantes", leaves, ("M_Feuillage_C",), "WIND_ELEMENTS", center, role="feuilles emportées par le vent")
    trigger(f"TRIGGER_{name}", center, size, "rafales : poussent les personnages dans le sens du vent",
            sens=f"{d.x:+.1f},{d.y:+.1f},{d.z:+.1f}")


# -------------------------------------------------------------------- salle 1
ROW_Y0, ROW_DY, ROW_DZ, ROW_X0 = 13.9, 3.8, 0.6, -2.4      # feuilles ovales 2,8 × 3,5 m : voisine (diagonale) ≤ 1,7 m
SOLID = (1, 0, 1, 2, 1)                                     # feuille solide de chaque rangée (0 gauche, 1 milieu, 2 droite)
FLEX_PIVOT, FLEX_LEN = (-2.4, 37.7, 32.45), 8.4             # axe 0,55 m sous le plancher de T2 : dessus au niveau du plancher
FLEX_REST, FLEX_BENT = math.radians(-35.0), math.radians(0.5)  # relevée / abaissée jusqu'à la 5e rangée (5,8 m de vide)


def salle1():
    rng = random.Random(41)
    support = L.MeshBuilder()
    spine = [Vector((1.5, 4.0, 26.5)), Vector((-1.6, 14.0, 27.8)), Vector((-2.4, 21.0, 28.6)), Vector((-2.4, 27.0, 29.4)),
             Vector((-2.4, 31.0, 30.0))]
    A.tube(support, spine, [1.3, 1.1, 1.0, 0.95, 1.1], 9, 0)
    for i in range(5):
        cx, y, z = ROW_X0, ROW_Y0 + ROW_DY * i, 30.0 + ROW_DZ * i
        colors = list(B.LEAF_COLORS)
        rng.shuffle(colors)
        for j, dx in enumerate((-3.0, 0.0, 3.0)):
            color = colors[j]
            good = j == SOLID[i]
            mat = f"M_Feuille_Sure_{color}" if good else f"M_Feuille_{color}"
            me = B.leaf_mesh(f"MSH_Feuille_Plateforme_{mat[2:]}_Plate", 3.4, 2.9, 7 + j, mat, cup=0.07)  # bord peu relevé
            x, zz = cx + dx, z + rng.uniform(-0.15, 0.15)
            A.instance(f"INT_Z1_Feuille_{i + 1}_{color}", me, C("LEAF_PLATFORMS"), (x, y, zz), rng.uniform(-0.15, 0.15),
                       tilt=(rng.uniform(-0.04, 0.04), rng.uniform(-0.04, 0.04)),
                       props={"role": "feuille-plateforme : ne porte qu'un personnage qui a pris sa couleur (Bouton Couleur)",
                              "couleur": color, "solide": int(good), "collider": "mesh", "walkable": 1,
                              "revele_par": "Caléane : la feuille solide brille (nœud « Revele »)" if good else ""})
            nearest = min(spine, key=lambda s: (s - Vector((x, y, 0))).length)
            A.tube(support, [Vector((x, y, zz - 0.15)), Vector((x, y, zz - 1.2)), nearest + Vector((0, 0, 0.6))], [0.16, 0.14, 0.2], 6, 0)
    obj("Z1_Branche_Support", support, ("M_Ecorce",), "TREE_BRANCHES", tuple(spine[0]), collider="mesh",
        role="branche qui porte les feuilles-couleurs")
    mb, _ = B.branch_builder((0, 0, 0), (0, -1, 0), FLEX_LEN, 0.75, 0.0, 55, sides=10)
    for k in range(3):   # feuillage sur les flancs, sous le dessus praticable
        mb.add(B.leaf_builder(1.6, 1.1, 60 + k, top=1, under=1, vein=1).translate((0.95 * (1 if k % 2 else -1), -FLEX_LEN + 1.2 + 1.4 * k, -0.25)))
    obj("INT_Z1_BrancheFlexible", mb, ("M_Ecorce", "M_Feuillage_C"), "INTERACTIVE_ELEMENTS", FLEX_PIVOT, (FLEX_REST, 0, 0), True,
        collider="mesh", walkable=1, personnage="Caléo (orange, Force)",
        role="branche relevée : Caléo l'abaisse (langue + Force) depuis la 5e rangée et la tient ; elle relie alors "
             "la 5e rangée au plancher de T2 (3 m de vide sinon)",
        coop="Caléo tient la branche pendant que les autres montent ; Caléon la retient ensuite à la langue depuis T2")
    L.empty("INT_Z1_BrancheFlexible_Pliee", C("INTERACTIVE_ELEMENTS"), FLEX_PIVOT, (FLEX_BENT, 0, 0), display="ARROWS", size=1.0,
            props={"role": "pose de la branche abaissée (passerelle 5e rangée → T2)"})
    tip = Vector(FLEX_PIVOT) + Vector((0, -math.cos(FLEX_REST), -math.sin(FLEX_REST))) * FLEX_LEN
    L.empty("INT_Z1_BrancheFlexible_Bout", C("INTERACTIVE_ELEMENTS"), tuple(tip), display="SPHERE", size=0.4,
            props={"role": "bout de la branche relevée : point d'accroche de la langue de Caléo"})
    trigger("TRIGGER_Z1_Vide", (-2.5, 23.0, 24.0), (28.0, 26.0, 10.0), "chute dans le vide : retour au checkpoint SPAWN_Z1")
    placeholder("PLACEHOLDER_Z1_Recompense", (0.5, 44.0, 33.6), REWARD)


# -------------------------------------------------------------------- salle 2
HOOK = (0.4, 57.5, 43.0)       # bout de la branche haute ; l'anneau pend 3 m plus bas (balancier T2 → y 61,6)
CATAPULT = (-1.5, 53.4, 33.0)


def salle2():
    high_branch("Z2_Branche_Haute_T2", (-3.4, 50.0, 45.5), HOOK, 71)
    high_branch("Z2_Branche_Haute_T3", (4.0, 72.5, 47.5), (2.0, 61.5, 47.0), 72)
    hook("INT_Z2_Accroche_01", HOOK, HOOK[2] - 3.0, personnage="tous (Bouton Langue)",
         role="accroche au-dessus du vide : on s'y balance depuis le bord nord de T2 jusqu'à la branche basse de T3",
         coop="Caléo traverse ainsi en dernier, au rythme donné par Caléa (rafales)")
    obj("Z2_Branche_Basse_T3", B.walkway_builder([(0.7, 61.2, 32.4), (3.2, 62.6, 33.3), (5.6, 63.8, 34.2), (7.6, 65.6, 35.3),
                                                  (8.4, 66.9, 36.0), (8.8, 67.6, 36.02)],
                                                 half_w=1.1, thick=0.8, seed=73),
        ("M_Ecorce", "M_Mousse"), "TREE_BRANCHES", (0.7, 61.2, 32.4), collider="mesh", walkable=1,
        role="branche basse de T3 : réception du balancier, rampe vers le plancher")
    mb = L.MeshBuilder()
    A.box(mb, (0, 2.0, 0.12), Vector((0.9, 0, 0)), Vector((0, 2.0, 0)), Vector((0, 0, 0.12)), 0)
    A.blob_sphere(mb, (0, 3.9, 0.35), 0.6, 1, random.Random(3), squash=(1.2, 1.0, 0.4), jitter=0.05)
    obj("INT_Z2_BrancheCatapulte", mb, ("M_Ecorce", "M_Feuillage_C"), "INTERACTIVE_ELEMENTS", CATAPULT,
        (math.radians(-6), 0, 0), True, collider="convex", personnage="Caléo (orange, Force)",
        role="branche-catapulte : Caléo propulse un frère vers T3 (pivot à la base)",
        coop="Caléo, au pied de la branche, propulse ses trois frères un par un")
    L.empty("INT_Z2_Catapulte_Arrivee", C("INTERACTIVE_ELEMENTS"), (1.5, 69.5, 36.0), display="CUBE", size=0.6,
            props={"role": "point d'arrivée du frère catapulté"})
    wind("Z2_Rafale", (0.5, 60.5, 37.0), (16.0, 10.0, 10.0), (1.0, 0.15, 0.05), 14, 200)
    trigger("TRIGGER_Z2_Vide", (0.0, 61.0, 24.0), (30.0, 12.0, 14.0), "chute dans le vide : retour au checkpoint SPAWN_Z2")
    placeholder("PLACEHOLDER_Z2_Recompense", (12.5, 72.0, 36.6), REWARD)


# -------------------------------------------------------------------- salle 3
def salle3():
    z = B.deck_z("T3")
    for i, (x, y, rot) in enumerate(((8.5, 70.5, 0.6), (13.0, 76.0, 1.4), (12.5, 83.0, 2.2), (7.0, 87.0, 3.0))):
        mb = L.MeshBuilder()
        A.tube(mb, [(0, 0, 0), (0.6, 0.2, 2.2), (0.2, 0.0, 3.6)], [0.2, 0.16, 0.12], 6, 0)
        mb.add(B.leaf_builder(6.2, 4.8, 90 + i, top=1, under=2, vein=3, cup=-0.12).translate((0.2, 0.0, 3.7)))
        obj(f"INT_Z3_Refuge_{i + 1:02d}", mb, ("M_Tige", "M_Feuillage_A", "M_Feuille_Dessous", "M_Nervure"), "LEAF_PLATFORMS",
            (x, y, z), (0, 0, rot), True, collider="capsule", camera_fade=1,
            role="feuillage-abri : les 4 immobiles dessous, à sa teinte (Bouton Couleur), sont camouflés")
    rng = random.Random(9)
    for k in range(12):
        a = rng.uniform(0, math.tau)
        r = rng.uniform(9.5, 11.3)
        x, y = 4.0 + r * math.cos(a), 78.0 + r * math.sin(a)
        A.instance(f"Z3_Buisson_Dense_{k + 1:02d}", A.bush_mesh(k % 3), C("LEAVES"), (x, y, z), rng.uniform(0, math.tau), props={"collider": "none"})
    dive = [(30.0, 60.0, 62.0), (22.0, 68.0, 52.0), (15.0, 75.0, 41.0), (12.2, 79.5, 37.4), (6.0, 92.0, 44.0), (-6.0, 100.0, 56.0)]
    raptor = obj("INT_Z3_Rapace", B.raptor_builder(6.5), ("M_Rapace",), "RAPTOR_ZONE", (0, 0, 0), collider="trigger",
                 role="rapace invisible : fond sur ce qui bouge", revele_par="Caléa (bleu) : anticiper le danger")
    raptor.location = dive[0]
    raptor.rotation_euler = (math.radians(-20), 0, math.atan2(-(dive[1][0] - dive[0][0]), dive[1][1] - dive[0][1]))
    path("PATH_Z3_Plongeon", dive, "trajet du plongeon du rapace (piqué puis remontée)", cat="RAPTOR_ZONE")
    dashes = L.MeshBuilder()
    for a, b in zip(dive, dive[1:]):
        a, b = Vector(a), Vector(b)
        for k in range(4):
            p = a.lerp(b, (k + 0.5) / 4)
            d = (b - a).normalized()
            A.box(dashes, p, d * 0.5, d.cross(Vector((0, 0, 1))).normalized() * 0.12, Vector((0, 0, 0.12)), 0)
    obj("INT_Z3_TrajetRapace", dashes, ("M_Trajet_Rapace",), "RAPTOR_ZONE", dive[0],
        role="trajet du plongeon révélé par Caléa (+1 s)", personnage="Caléa (bleu)")
    alert = L.MeshBuilder()
    A.blob_sphere(alert, (dive[0][0], dive[0][1], dive[0][2] + 3.0), 0.8, 0, random.Random(4), jitter=0.0)
    obj("INT_Z3_Alerte", alert, ("M_Alerte",), "RAPTOR_ZONE", (dive[0][0], dive[0][1], dive[0][2] + 3.0),
        role="« ! » quand Caléa anticipe le danger", personnage="Caléa (bleu)")
    trigger("TRIGGER_Z3_Impact", (12.2, 79.5, 37.5), (4.0, 5.0, 3.0), "zone d'impact du plongeon ; Caléon (Bouclier) peut le parer",
            personnage="Caléon (vert)")
    placeholder("PLACEHOLDER_Z3_Recompense", (6.5, 88.6, 36.6), REWARD)


# -------------------------------------------------------------------- salle 4
BRIDGE_A, BRIDGE_B = (0.6, 120.0, 38.0), (5.8, 139.9, 40.0)


def salle4():
    zs, zf = B.deck_z("T4"), B.deck_z("T5")
    winch = L.MeshBuilder()
    for x in (-0.9, 0.9):
        A.tube(winch, [(x, 0, -0.3), (x, 0, 1.2)], 0.12, 6, 0)
    A.tube(winch, [(-0.8, 0, 0.9), (0.8, 0, 0.9)], 0.32, 10, 1)
    A.tube(winch, [(0.9, 0, 0.9), (1.3, 0, 0.9), (1.3, 0, 0.4)], 0.05, 5, 2)
    obj("INT_Z4_Treuil", winch, ("M_Bois_Sombre", "M_Corde", "M_Metal"), "INTERACTIVE_ELEMENTS", (-1.5, 120.2, zs),
        local=True, collider="convex", personnage="Caléo (orange, Force)", role="treuil : Caléo y tend le pont de corde",
        coop="Caléo tourne le treuil et le tient pendant que les trois autres traversent")
    for name, x, good in (("INT_Z4_Ancrage_01", 1.0, False), ("INT_Z4_AncrageStable", 6.0, True), ("INT_Z4_Ancrage_02", 11.0, False)):
        mb, ms = P.post_builder(height=2.2, radius=0.16, coil=True, ring=True, glow=good)
        if good:
            ms[3] = L.M("M_Ancrage_Revele")
        y = 140.6 if x != 6.0 else 140.5
        L.mesh_object(name, mb.translate((x, y, zf)), ms, C("INTERACTIVE_ELEMENTS"), (x, y, zf), (0, 0, -math.pi / 2),
                      props={"role": "ancrage stable (s'illumine quand Caléane révèle)" if good else "ancrage instable (cède au vent)",
                             "stable": int(good), "collider": "capsule",
                             "coop": "Caléon y fixe le bout du pont à la langue pour que Caléo traverse" if good else ""})
    mb, ms = P.plank_bridge(BRIDGE_A, BRIDGE_B, 2.6, 1.0, 40)
    L.mesh_object("INT_Z4_PontDeCorde", mb, ms, C("ROPE_BRIDGES"), BRIDGE_A,
                  props={"role": "pont de corde dans le vent : mou (impraticable) tant qu'il n'est pas tendu au treuil "
                                 "ou fixé à l'ancrage stable", "collider": "mesh", "walkable": 1,
                         "coop": "Caléon protège les traversants des rafales (bouclier) ; Caléa annonce les accalmies"})
    high_branch("Z4_Branche_Support_T4", (-4.0, 116.0, 44.0), (1.5, 128.0, 43.0), 81)
    high_branch("Z4_Branche_Support_T5", (6.0, 145.0, 45.0), (5.0, 133.0, 43.5), 82)
    ropes = L.MeshBuilder()
    for x0, y0, z0 in ((1.5, 128.0, 42.6), (5.0, 133.0, 43.1), (0.5, 126.0, 42.8)):
        A.tube(ropes, [(x0, y0, z0), (x0 + 0.3, y0 + 0.2, z0 - 1.5), (x0 + 0.5, y0, z0 - 2.4)], 0.035, 4, 0, cap_end=False)
    obj("Z4_Vieux_Cordages", ropes, ("M_Corde",), "ROPE_BRIDGES", (1.5, 128.0, 42.6), role="vieux cordages pendants")
    for i, (x, y, z) in enumerate(((-6.5, 120.8, zs), (2.8, 121.0, zs), (-1.0, 139.6, zf), (13.5, 140.8, zf))):
        mb = L.MeshBuilder()
        A.tube(mb, [(0, 0, -0.3), (0, 0, 3.0)], 0.09, 6, 0)
        A.box(mb, (0.55, 0, 2.45), Vector((0.5, 0, 0)), Vector((0, 0.02, 0)), Vector((0, 0, 0.5)), 1)
        obj(f"Z4_Banniere_{i + 1:02d}", mb, ("M_Bois_Sombre", "M_Banniere"), "WOODEN_STRUCTURES", (x, y, z), (0, 0, 0.3),
            True, collider="capsule")
    wind("Z4_Rafale", (3.2, 130.0, 42.0), (22.0, 18.0, 12.0), (1.0, 0.1, 0.0), 20, 300)
    path("PATH_Z4_Pont", [(-1.5, 120.2, zs + 0.9), BRIDGE_A, (3.2, 130.0, 38.0), BRIDGE_B, (6.0, 140.5, zf + 1.0)],
         "axe du pont de corde : treuil → ancrage stable (au-dessus du gouffre)")
    trigger("TRIGGER_Z4_Vide", (4.0, 130.5, 26.0), (30.0, 20.0, 16.0), "chute dans le vide : retour au checkpoint SPAWN_Z4")
    placeholder("PLACEHOLDER_Z4_Recompense", (13.5, 154.0, zf + 0.6), REWARD)


# -------------------------------------------------------------------- salle 5
def salle5():
    x0, y0, r, z = B.FINAL
    rng = random.Random(51)
    basin = L.MeshBuilder()
    for k in range(12):
        a = math.tau * k / 12
        c = Vector((x0 + 2.7 * math.cos(a), y0 + 2.7 * math.sin(a), z + 0.25))
        rad = Vector((math.cos(a), math.sin(a), 0))
        A.box(basin, c, rad * 0.35, Vector((-rad.y, rad.x, 0)) * 0.7, Vector((0, 0, 0.28)), 0)
    obj("Z5_Source_Margelle", basin, ("M_Menhir",), "FINAL_AREA", (x0, y0, z), collider="mesh")
    water = P.water_poly_builder(L.blob(x0, y0, 2.5, 2.5, n=20, amp=0.0), z + 0.35, step=0.8, inner=0.8, uv_scale=0.3, amp=0.02)
    obj("INT_Z5_Source", water, ("M_Source_Eteinte",), "INTERACTIVE_ELEMENTS", (x0, y0, z + 0.35), collider="trigger",
        role="source lumineuse magique : les 4 s'y réunissent", materiau_eteint="M_Source_Eteinte", materiau_colore="M_Source_Coloree")
    spiral = L.MeshBuilder()
    prev = None
    for i in range(61):
        t = i / 60
        a = t * math.tau * 2.5
        rr = 1.2 + 3.0 * t
        c = Vector((x0 + rr * math.cos(a), y0 + rr * math.sin(a), z + 1.0 + 26.0 * t))
        side = Vector((0, 0, 0.9 + 0.6 * t))
        pair = (spiral.vert(c - side), spiral.vert(c + side))
        if prev:
            spiral.face((prev[0], pair[0], pair[1], prev[1]), 0, [(t, 0), (t, 0), (t, 1), (t, 1)])
        prev = pair
    obj("Z5_Entite_ArcEnCiel", spiral, ("M_ArcEnCiel",), "FINAL_AREA", (x0, y0, z + 1.0),
        role="entité arc-en-ciel qui s'élève vers le ciel (fiche : Fusion)")
    colors = {"Orange": (270, "Caléo", "J1 · Caléo · Déplacement"), "Bleu": (180, "Caléa", "J2 · Caléa · Saut"),
              "Vert": (90, "Caléon", "J3 · Caléon · Langue"), "Violet": (0, "Caléane", "J4 · Caléane · Couleur")}
    light_hex = {"Orange": "#FF9A3C", "Bleu": "#4D8BFF", "Vert": "#3DDC6A", "Violet": "#B266FF"}
    for color, (deg, who, note) in colors.items():
        a = math.radians(deg)
        x, y = x0 + 5.2 * math.cos(a), y0 + 5.2 * math.sin(a)
        mb = L.MeshBuilder()
        A.tube(mb, [(0, 0, 0), (0, 0, 0.4)], [0.8, 0.75], 6, 0)
        A.blob_sphere(mb, (0, 0, 0.75), 0.35, 1, rng, squash=(1, 1, 1.4), jitter=0.05)
        obj(f"INT_Z5_Socle_{color}", mb, ("M_Menhir", f"M_Cristal_{color}"), "INTERACTIVE_ELEMENTS", (x, y, z), local=True, collider="convex",
            role=f"emplacement de {who} autour de la source", couleur=color, personnage=who)
        placeholder(f"PLACEHOLDER_Z5_{color}", (x, y, z + 2.0), "action de la finale à définir", personnage=who, fiche_figma=note)
        data = bpy.data.lights.new(f"LIGHT_Z5_Socle_{color}", "POINT")
        data.energy, data.color = 250.0, L.srgb(light_hex[color])
        L.new_object(f"LIGHT_Z5_Socle_{color}", data, C("LIGHTING"), (x, y, z + 1.5))
    placeholder("PLACEHOLDER_Z5_Fusion", (x0, y0, z + 4.0), "« Les 4 · Fusion » : entité arc-en-ciel qui s'élève — mécanique à définir")
    placeholder("PLACEHOLDER_Z5_Recompense", (x0, y0, z + 1.6),
                "récompense : les couleurs se répandent sur toute la forêt (valeur « Couleurs » des feuillages 0 → 1)")
    for i in range(3):
        L.mesh_object(f"Z5_Rayon_Lumiere_{i + 1:02d}", P.beam_builder(30.0, 1.0, 3.0).translate((x0 + rng.uniform(-2, 2), y0 + rng.uniform(-2, 2), z)),
                      [L.M("M_Rayon_Lumiere")], C("FINAL_AREA"), (x0, y0, z), props={"collider": "none"})
    sparks = [(x0 + rng.uniform(-11, 11), y0 + rng.uniform(-11, 11), z + rng.uniform(0.6, 10)) for _ in range(110)]
    obj("Z5_Particules_Colorees", P.sparkles_builder(sparks, 0.06, 5), ("M_Etincelles",), "FINAL_AREA", sparks[0])
    data = bpy.data.lights.new("LIGHT_Z5_Source", "POINT")
    data.energy, data.color, data.shadow_soft_size = 2500.0, L.srgb("#FFD27A"), 1.5
    L.new_object("LIGHT_Z5_Source", data, C("LIGHTING"), (x0, y0, z + 3.5))
    for i, (x, y, zz) in enumerate(((-3.0, -10.5, 30.0), (3.0, -10.5, 30.0), (-1.0, 49.5, 33.0), (9.0, 160.0, 40.0), (12.5, 170.5, 43.8))):
        mb, ms = P.lantern_post_builder()
        L.mesh_object(f"Lanterne_{i + 1:02d}", mb.translate((x, y, zz)), ms, C("WOODEN_STRUCTURES"), (x, y, zz), props={"collider": "capsule"})
        data = bpy.data.lights.new(f"LIGHT_Lanterne_{i + 1:02d}", "POINT")
        data.energy, data.color = 80.0, L.srgb("#FFB45A")
        L.new_object(f"LIGHT_Lanterne_{i + 1:02d}", data, C("LIGHTING"), (x + 0.58, y, zz + 2.0))


def main():
    L.reset_tag(TAG)
    for build in (salle1, salle2, salle3, salle4, salle5):
        build()
    L.save()
    return {"objets": sum(len(c.all_objects) for c in bpy.data.collections if c.name.startswith(TAG + "_"))}


RESULT = main()

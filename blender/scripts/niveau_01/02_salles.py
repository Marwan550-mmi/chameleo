"""Étape 02 (niveau 1) — les 5 salles : plateformes de couleur, branche d'ancrage, lancer et pont-levis, clairière
de l'ennemi invisible (zones de camouflage), ravin de la chaîne fraternelle et leviers, cercle de la fusion.
Relançable : sous-collections SAL_*."""
import importlib
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l1base  # noqa: E402

importlib.reload(l1base)
B = l1base
L, A, P = B.L, B.A, B.P
bpy, Vector = B.bpy, B.Vector

TAG = "SAL"
REWARD = "récompense de fin de salle : +affection"


def C(cat):
    return B.coll(cat, TAG)


def obj(name, mb, mats, cat, pivot, rot=(0.0, 0.0, 0.0), local=False, **props):
    if local:
        mb.translate(pivot)
    p = {"collider": "none"}
    p.update(props)
    return L.mesh_object(name, mb, [L.M(m) for m in mats], C(cat), pivot, rot, props=p)


def trigger(name, center, size, role, **props):
    return L.trigger_box(name, C("OBSTACLES"), center, size, props=dict(role=role, **props))


def placeholder(name, loc, role, **props):
    return L.empty(name, C("INTERACTIVE_ELEMENTS"), loc, display="SPHERE", size=0.6, props=dict(role=role, a_completer=1, **props))


def light(name, loc, color, energy, radius=0.5):
    data = bpy.data.lights.new(name, "POINT")
    data.energy, data.color, data.shadow_soft_size = energy, L.srgb(color), radius
    return L.new_object(name, data, C("LIGHTING"), loc)


def path(name, pts, role, cat="INTERACTIVE_ELEMENTS"):
    parent = L.empty(name, C(cat), pts[0], size=0.8, props={"role": role, "points": len(pts)})
    for i, p in enumerate(pts):
        L.empty(f"{name}_P{i:02d}", C(cat), p, display="SPHERE", size=0.25, parent=parent)
    return parent


def lantern(name, x, y, z=0.0):
    mb, ms = P.lantern_post_builder()
    L.mesh_object(name, mb.translate((x, y, z)), ms, C("WOODEN_STRUCTURES"), (x, y, z), props={"collider": "capsule"})
    light(f"LIGHT_{name}", (x + 0.58, y, z + 2.0), "#FFB45A", 90.0)


def drawbridge(name, pivot, length, role):
    """Pont-levis de planches : pivot sur la rive d'arrivée, relevé (vertical) au repos ; pose abaissée dans <nom>_Abaisse."""
    mb = L.MeshBuilder()
    n = int(length / 0.55)
    for k in range(n):
        x = -length + (k + 0.5) * length / n
        A.box(mb, (x, 0, -0.08), Vector((length / n * 0.45, 0, 0)), Vector((0, 1.3, 0)), Vector((0, 0, 0.08)), 0)
    for y in (-1.25, 1.25):
        A.box(mb, (-length / 2, y, -0.2), Vector((length / 2, 0, 0)), Vector((0, 0.08, 0)), Vector((0, 0, 0.1)), 1)
        A.tube(mb, [(-length, y, 0.0), (-length, y, 0.9), (0, y, 0.9), (0, y, 0.0)], 0.04, 4, 2, cap_end=False)
    obj(name, mb, ("M_Bois", "M_Bois_Sombre", "M_Corde"), "BRIDGES", pivot, (0, math.radians(90), 0), local=True,
        collider="mesh", walkable=1, camera_fade=1, role=role)
    L.empty(f"{name}_Abaisse", C("BRIDGES"), pivot, (0, 0, 0), display="ARROWS", size=1.0,
            props={"role": "pose du pont abaissé (praticable)"})


# ---------------------------------------------------------------------------------------- salle 1
def salle1():
    for i, (color, (x, y)) in enumerate(B.HEX.items()):
        good = color in ("Bleu", "Orange")
        obj(f"INT_Z1_Plateforme_{color}", B.hex_builder(seed=i), ("M_Hex_Pierre", f"M_Hex_{color}", "M_Rune"), "PLATFORMS", (x, y, 0.0),
            local=True, collider="mesh", walkable=1, couleur=color, bonne=int(good),
            role=("bonne plateforme : brille quand Caléane révèle ; ne porte que sa couleur" if good else "plateforme piège (s'enfonce)"),
            coop=("Caléo y passe en premier en orange et la stabilise (Force) pour le groupe" if color == "Orange" else
                  "Caléane la révèle ; les quatre passent en bleu" if color == "Bleu" else ""))
    trigger("TRIGGER_Z1_Ruisseau", (3.1, 0.0, -3.5), (10.6, 16.0, 6.0), "chute dans le ruisseau : retour au checkpoint SPAWN_Z1")
    for i, (x, y) in enumerate(((-10.0, -6.8), (-10.0, 6.8), (9.0, 5.2))):
        lantern(f"Z1_Lanterne_{i + 1:02d}", x, y)
    placeholder("PLACEHOLDER_Z1_Recompense", (12.0, 4.0, 0.6), REWARD)


# ---------------------------------------------------------------------------------------- salle 2
def salle2():
    rng = random.Random(8)
    tree = L.MeshBuilder()
    A.tube(tree, [(27.0, 4.8, -0.3), (27.1, 4.7, 4.0), (27.0, 4.6, 9.0)], [1.0, 0.85, 0.7], 9, 0)
    for k in range(7):
        A.blob_sphere(tree, (27.0 + rng.uniform(-2.5, 2.5), 4.8 + rng.uniform(-1.5, 2.5), 9.5 + rng.uniform(-1, 2)), rng.uniform(1.8, 2.8), 1 + k % 2, rng, jitter=0.2)
    obj("Z2_Arbre_Branche", tree, ("M_Tronc", "M_Feuillage_A", "M_Feuillage_B"), "ENVIRONMENT", (27.0, 4.8, 0.0), collider="capsule",
        camera_fade=1, role="arbre dont la branche surplombe le trou")
    hx, hy, hz = B.BRANCH_HOOK
    branch = L.MeshBuilder()
    A.tube(branch, [(27.4, 4.2, 6.6), (29.8, 2.2, 6.0), (hx + 0.4, hy - 0.2, hz + 0.4)], [0.4, 0.3, 0.18], 7, 0)
    A.tube(branch, A.circle_pts((hx, hy, hz), 0.3, 12, axis="X"), 0.05, 5, 1, closed=True)
    obj("INT_Z2_Branche", branch, ("M_Tronc", "M_Lumiere_Doree"), "INTERACTIVE_ELEMENTS", (hx, hy, hz), collider="none",
        personnage="Caléon (vert, Bouton Langue)", role="branche au-dessus du trou : Caléon s'y accroche et crée le point d'ancrage",
        coop="Caléon tient l'ancrage pendant que Caléo lance un frère par-dessus le vide")
    L.empty("INT_Z2_PointDeLancer", C("INTERACTIVE_ELEMENTS"), (28.2, 0.0, 0.0), display="CUBE", size=0.6,
            props={"role": "Caléo soulève un frère et le lance par-dessus le trou (4 m)", "personnage": "Caléo (orange, Force)"})
    L.empty("INT_Z2_Lancer_Arrivee", C("INTERACTIVE_ELEMENTS"), (36.5, 0.0, 0.0), display="CUBE", size=0.6,
            props={"role": "réception du frère lancé (guidé par l'ancrage de Caléon)", "necessite": "tenu:INT_Z2_Branche"})
    obj("INT_Z2_Levier", B.lever_builder(1), ("M_Hex_Pierre", "M_Bois", "M_Levier_Revele"), "INTERACTIVE_ELEMENTS", (40.2, 3.4, 0.0),
        local=True, collider="convex", role="levier : abaisse le pont-levis", coop="le frère lancé l'actionne : le pont se forme")
    drawbridge("INT_Z2_Pont", (34.0, 0.0, 0.0), 4.4, "pont-levis relevé au repos ; le levier l'abaisse au-dessus du trou")
    trigger("TRIGGER_Z2_Vide", (32.0, 0.0, -3.5), (4.4, 14.0, 6.0), "chute dans le trou : retour au checkpoint SPAWN_Z2")
    lantern("Z2_Lanterne_01", 23.0, -5.0)
    lantern("Z2_Lanterne_02", 41.5, -5.0)
    placeholder("PLACEHOLDER_Z2_Recompense", (40.0, -3.0, 0.6), REWARD)


# ---------------------------------------------------------------------------------------- salle 3
def camo_decor(color, x, y, seed):
    rng = random.Random(seed)
    mb, mats = L.MeshBuilder(), []
    for k in range(18):
        px, py = x + rng.uniform(-1.8, 1.8), y + rng.uniform(-1.8, 1.8)
        if color == "Vert":
            mb.add(A.grass_builder(seed + k, blades=9, height=0.9).translate((px, py, 0.0)))
        elif color == "Violet":
            mb.add(A.fern_builder(seed + k, 0.7, 7, 0).translate((px, py, 0.0)))
        else:
            mb.add(A.fern_builder(seed + k, 0.9, 8, 0).translate((px, py, 0.0)))
    mat = {"Orange": "M_Feuillage_Automne", "Bleu": "M_Feuille_Bleu", "Vert": "M_Herbe_Touffe", "Violet": "M_Feuille_Violet"}[color]
    return mb, (mat,)


def salle3():
    for i, (color, (x, y)) in enumerate(B.CAMO.items()):
        mb, mats = camo_decor(color, x, y, 300 + 20 * i)
        obj(f"Z3_Decor_{color}", mb, mats, "VEGETATION", (x, y, 0.0), role=f"massif {color.lower()} du sous-bois")
        zone = L.MeshBuilder()
        A.box(zone, (x, y, 0.02), Vector((2.0, 0, 0)), Vector((0, 2.0, 0)), Vector((0, 0, 0.02)), 0)
        o = obj(f"INT_Z3_Zone_{color}", zone, (f"M_Hex_{color}",), "INTERACTIVE_ELEMENTS", (x, y, 0.0), couleur=color,
                role=f"zone de camouflage {color.lower()} (4 × 4 m) : immobile et à cette teinte, on est invisible",
                coop="refuge pendant la ronde de l'esprit, au signal de Caléa")
        o.hide_render = True
    pts = [(45.0, 0.0, 0.0), (49.0, 1.2, 0.0), (53.0, -1.2, 0.0), (57.0, 1.0, 0.0), (59.0, 0.0, 0.0), (55.0, -1.0, 0.0),
           (51.0, 1.0, 0.0), (47.0, -1.0, 0.0), (45.0, 0.0, 0.0)]
    sp = obj("INT_Z3_Esprit", B.spirit_builder(), ("M_Esprit", "M_Yeux_Esprit"), "ENEMY_ZONE", (0, 0, 0), collider="trigger",
             role="ennemi invisible qui fait sa ronde dans la clairière", revele_par="Caléa (bleu) : bulle « ! »")
    sp.location = pts[1]
    path("PATH_Z3_Ronde", pts, "ronde de l'esprit (boucle)", cat="ENEMY_ZONE")
    dashes = L.MeshBuilder()
    for a, b in zip(pts, pts[1:]):
        a, b = Vector(a), Vector(b)
        for k in range(4):
            p = a.lerp(b, (k + 0.5) / 4) + Vector((0, 0, 0.03))
            d = (b - a).normalized()
            A.box(dashes, p, d * 0.4, d.cross(Vector((0, 0, 1))).normalized() * 0.1, Vector((0, 0, 0.02)), 0)
    obj("INT_Z3_TrajetEsprit", dashes, ("M_Trajet_Esprit",), "ENEMY_ZONE", pts[0], role="ronde révélée par Caléa", personnage="Caléa (bleu)")
    alert = L.MeshBuilder()
    A.blob_sphere(alert, (pts[1][0], pts[1][1], 3.2), 0.5, 0, random.Random(4), jitter=0.0)
    obj("INT_Z3_Alerte", alert, ("M_Alerte",), "ENEMY_ZONE", (pts[1][0], pts[1][1], 3.2), role="bulle « ! » de Caléa", personnage="Caléa (bleu)")
    trigger("TRIGGER_Z3_Repere", (52.0, 0.0, 1.5), (17.5, 15.5, 3.0),
            "pendant la ronde, seul un personnage camouflé (zone à sa teinte, immobile) ou protégé par le bouclier est sauf")
    shield = L.MeshBuilder()
    A.blob_sphere(shield, (0, 0, 1.2), 2.5, 0, random.Random(1), jitter=0.0, subdiv=2)
    o = obj("PLACEHOLDER_Z3_BulleBouclier", shield, ("M_Bouclier",), "ENEMY_ZONE", (51.0, 0.0, 0.0), local=True, a_completer=1,
            role="aperçu du bouclier de Caléon (rayon 2,5 m proposé) : protège un frère repéré le temps qu'il se recache")
    o.hide_render = True
    mb, ms = P.dock_builder(B.WALKWAY_Z3[0], B.WALKWAY_Z3[1], 3.0, 0.0, 61)
    L.mesh_object("Z3_Passerelle", mb, ms, C("WOODEN_STRUCTURES"), B.WALKWAY_Z3[0],
                  props={"collider": "mesh", "walkable": 1, "role": "passerelle vers le ravin (greybox : trou de 5 m comblé)"})
    trigger("TRIGGER_Z3_Ruisseau", (63.5, 0.0, -3.5), (5.0, 14.0, 6.0), "chute sous la passerelle : retour au checkpoint SPAWN_Z3")
    lantern("Z3_Lanterne_01", 44.0, -6.8)
    lantern("Z3_Lanterne_02", 60.0, 6.8)
    placeholder("PLACEHOLDER_Z3_Recompense", (59.5, -6.0, 0.6), REWARD)


# ---------------------------------------------------------------------------------------- salle 4
def salle4():
    for i, (name, (x, y, good)) in enumerate(B.LEVERS_Z4.items()):
        obj(name, B.lever_builder(i), ("M_Hex_Pierre", "M_Bois", "M_Levier_Revele" if good else "M_Bois"), "INTERACTIVE_ELEMENTS",
            (x, y, 0.0), local=True, collider="convex", bon=int(good),
            role="bon levier : brille quand Caléane révèle ; abaisse le pont" if good else "levier sans effet (leurre)",
            coop="Caléo l'actionne après avoir franchi le ravin par la chaîne fraternelle" if good else "")
    drawbridge("INT_Z4_Pont", (81.0, 0.0, 0.0), 5.4, "pont-levis relevé au repos ; le bon levier l'abaisse au-dessus du ravin")
    posts = L.MeshBuilder()
    for x, y in ((76.6, 4.6), (76.6, -4.6), (80.6, 4.6), (80.6, -4.6)):
        A.tube(posts, [(x, y, -0.3), (x, y, 3.2)], [0.16, 0.13], 6, 0)
    for y in (4.6, -4.6):
        A.tube(posts, [(76.6, y, 3.0), (78.6, y, 2.4), (80.6, y, 3.0)], 0.04, 4, 1, cap_end=False)
    obj("Z4_Poteaux_Ancrage", posts, ("M_Bois_Sombre", "M_Corde"), "WOODEN_STRUCTURES", (76.6, 4.6, 0.0), collider="capsule",
        role="vieux poteaux d'ancrage du ravin (repère greybox Ancrage_S4)")
    trigger("TRIGGER_Z4_Ravin", (78.5, 0.0, -3.5), (5.4, 14.0, 6.0), "chute dans le ravin : retour au checkpoint SPAWN_Z4")
    lantern("Z4_Lanterne_01", 70.5, -5.0)
    lantern("Z4_Lanterne_02", 87.0, 5.0)
    placeholder("PLACEHOLDER_Z4_Recompense", (87.0, -4.5, 0.6), REWARD)


# ---------------------------------------------------------------------------------------- finale
def salle5():
    mb, ms = P.plank_bridge(B.BRIDGE_Z5[0], B.BRIDGE_Z5[1], 2.6, 0.5, 91)
    L.mesh_object("Z5_Pont_Planches", mb, ms, C("BRIDGES"), B.BRIDGE_Z5[0], props={"collider": "mesh", "walkable": 1,
                                                                                     "role": "pont vers la clairière (greybox : segments de la finale)"})
    trigger("TRIGGER_Z5_Gorge", (105.5, 0.0, -3.5), (11.0, 14.0, 6.0), "chute dans la gorge : retour au checkpoint SPAWN_Z5")
    cx, cy, rs = B.CIRCLE
    rng = random.Random(5)
    for k in range(10):
        a = math.tau * k / 10 + 0.15
        if abs(math.degrees(a) % 360 - 180) < 20:
            continue
        res = P.menhir_builder(rng.uniform(2.2, 3.2), 200 + k)
        mb, ms = res if isinstance(res, tuple) else (res, [L.M("M_Menhir"), L.M("M_Rune")])
        x, y = cx + 7.0 * math.cos(a), cy + 7.0 * math.sin(a)
        L.mesh_object(f"Z5_Menhir_{k + 1:02d}", mb.translate((x, y, 0.0)), ms, C("FINAL_AREA"), (x, y, 0.0), (0, 0, a + math.pi / 2),
                      props={"collider": "convex"})
    heart = L.MeshBuilder()
    A.tube(heart, [(0, 0, -0.2), (0, 0, 0.45)], [1.4, 1.2], 10, 0)
    heart.add(B.crystal_builder((0, 0, 0.45), 7, 2.2, 61, mat=1, spread=0.4, tilt=0.25))
    obj("INT_Z5_Coeur", heart, ("M_Menhir", "M_Source_Eteinte"), "INTERACTIVE_ELEMENTS", (cx, cy, 0.0), local=True, collider="convex",
        role="cœur de la forêt : éteint au départ, arc-en-ciel à la fusion", materiau_eteint="M_Source_Eteinte",
        materiau_colore="M_Source_Coloree")
    notes = {"Orange": ("Caléo", "J1 · Caléo · Déplacement"), "Bleu": ("Caléa", "J2 · Caléa · Saut"),
             "Vert": ("Caléon", "J3 · Caléon · Langue"), "Violet": ("Caléane", "J4 · Caléane · Couleur — les couleurs de la forêt se rallument")}
    for color, deg in B.SOCLES.items():
        a = math.radians(deg)
        x, y = cx + rs * math.cos(a), cy + rs * math.sin(a)
        who, note = notes[color]
        obj(f"INT_Z5_Socle_{color}", B.socle_builder(), ("M_Menhir",), "INTERACTIVE_ELEMENTS", (x, y, 0.0), local=True, collider="mesh",
            walkable=1, couleur=color, personnage=who, role=f"socle de {who}")
        placeholder(f"PLACEHOLDER_Z5_{color}", (x, y, 1.6), "action de la finale à définir", personnage=who, fiche_figma=note)
        light(f"LIGHT_Z5_Socle_{color}", (x, y, 2.6), B.COLORS[color], 150.0)
    spiral, prev = L.MeshBuilder(), None
    for i in range(61):
        t = i / 60
        a = t * math.tau * 2.5
        rr = 1.0 + 2.2 * t
        c = Vector((cx + rr * math.cos(a), cy + rr * math.sin(a), 2.0 + 14.0 * t))
        side = Vector((0, 0, 0.7 + 0.4 * t))
        pair = (spiral.vert(c - side), spiral.vert(c + side))
        if prev:
            spiral.face((prev[0], pair[0], pair[1], prev[1]), 0, [(t, 0), (t, 0), (t, 1), (t, 1)])
        prev = pair
    obj("Z5_Entite_ArcEnCiel", spiral, ("M_ArcEnCiel",), "FINAL_AREA", (cx, cy, 2.0), role="entité arc-en-ciel (fiche : Fusion)")
    placeholder("PLACEHOLDER_Z5_Fusion", (cx, cy, 4.0), "« Les 4 · FUSION » : une seule entité arc-en-ciel, quatre fonctions partagées — à définir")
    placeholder("PLACEHOLDER_Z5_Recompense", (cx, cy, 3.0),
                "« Les couleurs de la forêt se rallument » : valeur « Couleurs » des feuillages de 0 à 1")
    light("LIGHT_Z5_Coeur", (cx, cy, 3.5), "#FFE2B0", 600.0, 1.2)
    lantern("Z5_Lanterne_01", 111.5, -4.0)
    lantern("Z5_Lanterne_02", 111.5, 4.0)


def main():
    L.reset_tag(TAG)
    for build in (salle1, salle2, salle3, salle4, salle5):
        build()
    L.save()
    return {"objets": sum(len(c.all_objects) for c in bpy.data.collections if c.name.startswith(TAG + "_"))}


RESULT = main()

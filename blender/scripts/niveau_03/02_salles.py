"""Étape 02 (niveau 3) — les 5 salles : cristaux de couleur, pont de cristal, stalactite, sentier obscur, niches,
prédateur, levier-cristal et pont de pierre, plateau de la fusion. Relançable : sous-collections SAL_*."""
import importlib
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l3base  # noqa: E402

importlib.reload(l3base)
B = l3base
L, A, P, MT = B.L, B.A, B.P, B.MT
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


def lantern(name, x, y, z):
    mb, ms = P.lantern_post_builder()
    L.mesh_object(name, mb.translate((x, y, z)), ms, C("ENVIRONMENT"), (x, y, z), props={"collider": "capsule"})
    light(f"LIGHT_{name}", (x + 0.58, y, z + 2.0), "#FFB45A", 120.0)


def crystal_on_pedestal(name, x, y, z, color, mat, role, **props):
    mb = B.pedestal_builder()
    mb.add(B.crystal_builder((0, 0, 1.0), 5, 1.3, sum(map(ord, name)) % 1000, mat=1, spread=0.25, tilt=0.3))
    return obj(name, mb, ("M_Pierre", mat), "INTERACTIVE_ELEMENTS", (x, y, z), local=True, collider="convex",
               couleur=color, role=role, **props)


def decor_crystals(name, spots, color, mat=None, collider="convex"):
    """Un objet par amas : une collision convexe par amas (jamais une enveloppe commune à plusieurs amas)."""
    for i, (x, y, z, size) in enumerate(spots):
        mb = B.crystal_builder((x, y, z), 5, size, 3000 + i + sum(map(ord, name)) % 997)
        obj(f"{name}_{i + 1:02d}" if len(spots) > 1 else name, mb, (mat or f"M_Cristal_{color}",), "CRYSTALS", (x, y, z), collider=collider)


# ---------------------------------------------------------------------------------------- salle 1
def salle1():
    for x, color in ((-4.5, "Orange"), (-1.5, "Bleu"), (1.5, "Violet"), (4.5, "Vert")):
        good = color == "Violet"
        crystal_on_pedestal(f"INT_Z1_Cristal_{color}", x, 11.6, 0.0, color, "M_Cristal_Sur_Violet" if good else f"M_Cristal_Eteint_{color}",
                            "cristal à activer : tenu, il matérialise le pont de cristal violet" if good else "cristal sans effet (leurre)",
                            bon=int(good), personnage="Caléane (révèle) / tous (activent)",
                            coop="Caléane l'illumine ; un frère le tient pendant que les autres passent à la teinte violette" if good else "")
    mb = L.MeshBuilder()
    A.box(mb, (0.0, 17.5, -0.13), Vector((1.5, 0, 0)), Vector((0, 4.15, 0)), Vector((0, 0, 0.15)), 0)
    rng = random.Random(4)
    for k in range(12):
        side = 1 if k % 2 else -1
        mb.add(B.crystal_builder((1.55 * side, 13.8 + 0.65 * k, -0.4), 3, rng.uniform(0.7, 1.3), 40 + k, tilt=0.7))
    obj("INT_Z1_PontCristal", mb, ("M_Pont_Cristal",), "BRIDGES", (0.0, 17.5, 0.0), collider="mesh", walkable=1, couleur="Violet",
        role="pont de cristal : n'existe que tant qu'un cristal violet est tenu, et ne porte que les personnages violets",
        coop="Caléane révèle le bon cristal ; Caléo le tient ; les trois autres passent en violet ; Caléon tient le cristal "
             "relais de l'autre côté pour que Caléo passe")
    crystal_on_pedestal("INT_Z1_CristalRelais", 5.0, 24.6, 0.0, "Violet", "M_Cristal_Sur_Violet",
                        "cristal relais (même couleur) : tenu depuis la corniche nord, il garde le pont matérialisé")
    block = L.MeshBuilder()
    for k, (x, z, s) in enumerate(((-2.0, 0, 3.0), (0.0, 0, 3.6), (2.0, 0, 3.0), (-1.0, 0, 2.4), (1.2, 0, 2.6))):
        block.add(B.crystal_builder((x, 41.6 + 0.3 * (k % 2), z - 0.2), 6, s, 70 + k, spread=0.6, tilt=0.35))
    obj("INT_Z1_CristalBloquant", block, ("M_Cristal_Orange",), "OBSTACLES", (0.0, 41.6, 0.0), collider="convex",
        personnage="Caléo (orange, Force)", role="amas de cristal qui bloque le couloir : Caléo le brise",
        coop="Caléo le brise (contact) ; il disparaît et ouvre le couloir vers la salle 2")
    trigger("TRIGGER_Z1_Vide", (0.0, 17.5, -19.0), (26.0, 7.0, 38.0), "chute dans le vide : retour au checkpoint SPAWN_Z1")
    decor_crystals("Z1_Cristaux_Violets", [(-8.0, 8.0, 0, 2.6), (8.0, 4.0, 0, 2.2), (-8.2, 30.0, 0, 2.8), (7.8, 35.0, 0, 2.4)], "Violet")
    for i, (x, y) in enumerate(((-7.2, -9.0), (7.2, -9.0), (-7.0, 25.0), (6.8, 27.5))):
        lantern(f"Z1_Lanterne_{i + 1:02d}", x, y, 0.0)
    light("LIGHT_Z1_Cristal", (1.5, 11.6, 2.6), B.COLORS["Violet"], 300.0)
    light("LIGHT_Z1_Pont", (0.0, 17.5, 1.5), B.COLORS["Violet"], 500.0, 1.5)
    placeholder("PLACEHOLDER_Z1_Recompense", (5.0, 33.0, 0.6), REWARD)


# ---------------------------------------------------------------------------------------- salle 2
def salle2():
    x, y, z = B.STALACTITE
    mb = B.stalactite_builder((x, y, 19.5), 19.5 - (z + 0.5), 1.9, 11)
    obj("INT_Z2_Stalactite", mb, ("M_Stalactite",), "STALACTITES", (x, y, z + 0.5), camera_fade=1,
        role="stalactite : seul ancrage au-dessus du gouffre (s'estompe si elle masque un joueur)")
    ring = L.MeshBuilder()
    A.tube(ring, A.circle_pts((x, y, z), 0.4, 14, axis="Y"), 0.07, 6, 0, closed=True)
    obj("INT_Z2_Stalactite_Accroche", ring, ("M_Lumiere_Guide",), "INTERACTIVE_ELEMENTS", (x, y, z), collider="trigger",
        personnage="Caléon (Bouton Langue) puis chacun", role="point d'accroche de la langue (8,3 m du bord) : balancier jusqu'à la corniche basse",
        coop="Caléon passe le premier ; les autres suivent au même ancrage")
    light("LIGHT_Z2_Stalactite", (x, y, z - 0.5), "#7FE8FF", 400.0)
    L.empty("INT_Z2_PointDeLancer", C("INTERACTIVE_ELEMENTS"), (0.0, 68.8, -0.6), display="CUBE", size=0.6,
            props={"role": "Caléo lance un frère vers la corniche haute (+3,2 m)", "personnage": "Caléo (orange, Force)",
                   "coop": "Caléo lance ses trois frères ; ils le hissent ensuite à la langue"})
    L.empty("INT_Z2_Lancer_Arrivee", C("INTERACTIVE_ELEMENTS"), (0.0, 76.0, 3.2), display="CUBE", size=0.6,
            props={"role": "réception du frère lancé sur la corniche haute"})
    guides, rng = L.MeshBuilder(), random.Random(12)
    pts = B.DARK_PATH
    for (ax, ay, az), (bx, by, bz) in zip(pts, pts[1:]):
        d = Vector((bx - ax, by - ay, 0))
        n = max(1, int(d.length / 2.6))
        side = Vector((-d.y, d.x, 0)).normalized()
        for k in range(n):
            p = Vector((ax, ay, az)).lerp(Vector((bx, by, bz)), (k + 0.5) / n)
            s = 1 if k % 2 else -1
            guides.add(B.crystal_builder(p + side * s * 1.45 + Vector((0, 0, -0.1)), 3, rng.uniform(0.5, 0.8), 500 + k + int(ay)))
    obj("Z2_Cristaux_Guides", guides, ("M_Lumiere_Guide",), "CRYSTALS", pts[0], collider="none",
        role="cristaux-guides : leur lueur trace le sentier dans le noir")
    for i, p in enumerate(pts[1:-1]):
        light(f"LIGHT_Z2_Guide_{i + 1:02d}", (p[0], p[1], p[2] + 1.8), "#7FE8FF", 140.0)
    decor_crystals("Z2_Cristaux_Bleus", [(-7.0, 50.0, 0, 2.4), (7.2, 53.0, 0, 2.0), (-6.8, 82.0, 3.2, 2.6), (6.6, 84.0, 3.2, 2.2)], "Bleu")
    decor_crystals("Z2_Cristaux_Verts", [(-5.8, 69.0, 0, 1.6), (6.4, 76.0, 3.2, 2.0)], "Vert")
    trigger("TRIGGER_Z2_Vide", (0.0, 61.5, -19.0), (34.0, 11.0, 38.0), "chute dans le gouffre : retour au checkpoint SPAWN_Z2")
    trigger("TRIGGER_Z2_Vide_Sentier", (0.0, 97.0, -19.0), (30.0, 24.0, 38.0), "chute du sentier : retour au checkpoint SPAWN_Z2")
    for i, (x2, y2, z2) in enumerate(((-6.5, 49.0, 0.0), (6.8, 74.5, 3.2))):
        lantern(f"Z2_Lanterne_{i + 1:02d}", x2, y2, z2)
    placeholder("PLACEHOLDER_Z2_Recompense", (5.5, 80.0, 3.8), REWARD)


# ---------------------------------------------------------------------------------------- salle 3
def niche_builder(x, y, z, outward):
    """Alcôve de roche dans la paroi : deux piliers, linteau, fond (repère monde)."""
    mb = L.MeshBuilder()
    xb = x + outward * 1.2
    for dy in (-1.7, 1.7):
        A.tube(mb, [(x + outward * 0.4, y + dy, z - 0.3), (x + outward * 0.5, y + dy, z + 3.5)], [0.45, 0.4], 7, 0)
    A.box(mb, (x + outward * 0.4, y, z + 3.7), Vector((1.0, 0, 0)), Vector((0, 2.2, 0)), Vector((0, 0, 0.45)), 0)
    A.box(mb, (xb, y, z + 1.7), Vector((0.25, 0, 0)), Vector((0, 1.9, 0)), Vector((0, 0, 2.2)), 0)
    return mb


def salle3():
    z = 4.0
    for color, (x, y) in B.NICHES.items():
        out = 1 if x > 0 else -1
        obj(f"INT_Z3_Niche_{color}", niche_builder(x, y, z, out), ("M_Roche",), "INTERACTIVE_ELEMENTS", (x, y, z),
            collider="capsule", camera_fade=1, couleur=color,
            role=f"niche de cristaux {color.lower()}s : immobile et à sa teinte (Bouton Couleur), on se fond dans la paroi",
            coop="refuge pendant la patrouille du prédateur, au signal de Caléa")
        decor_crystals(f"Z3_Cristaux_Niche_{color}", [(x + out * 0.95, y + dy, z, 1.6) for dy in (-1.0, 0.2, 1.1)], color, collider="none")
        light(f"LIGHT_Z3_Niche_{color}", (x - out * 0.3, y, z + 2.4), B.COLORS[color], 180.0)
    loop = [(0, 113), (5, 121), (0, 129), (-5, 137), (0, 145), (5, 137), (0, 129), (-5, 121), (0, 113)]
    pts = [(px, py, z + 1.6) for px, py in loop]
    pred = obj("INT_Z3_Predateur", B.predator_builder(5.5), ("M_Predateur", "M_Yeux_Predateur"), "PREDATOR_ZONE", (0, 0, 0),
               collider="trigger", role="prédateur invisible qui rôde dans le noir", revele_par="Caléa (bleu) : bulle « ! » et lueur")
    pred.location = pts[1]
    pred.rotation_euler = (0, 0, math.atan2(-(pts[2][0] - pts[1][0]), pts[2][1] - pts[1][1]))
    path("PATH_Z3_Predateur", pts, "ronde du prédateur (boucle)", cat="PREDATOR_ZONE")
    dashes = L.MeshBuilder()
    for a, b in zip(pts, pts[1:]):
        a, b = Vector(a), Vector(b)
        for k in range(5):
            p = a.lerp(b, (k + 0.5) / 5) - Vector((0, 0, 1.55))
            d = (b - a).normalized()
            A.box(dashes, p, d * 0.45, d.cross(Vector((0, 0, 1))).normalized() * 0.12, Vector((0, 0, 0.03)), 0)
    obj("INT_Z3_TrajetPredateur", dashes, ("M_Trajet_Predateur",), "PREDATOR_ZONE", pts[0], role="ronde révélée par Caléa", personnage="Caléa (bleu)")
    alert = L.MeshBuilder()
    A.blob_sphere(alert, (pts[1][0], pts[1][1], pts[1][2] + 2.6), 0.6, 0, random.Random(4), jitter=0.0)
    obj("INT_Z3_Alerte", alert, ("M_Alerte",), "PREDATOR_ZONE", (pts[1][0], pts[1][1], pts[1][2] + 2.6),
        role="bulle « ! » quand Caléa anticipe le prédateur", personnage="Caléa (bleu)")
    trigger("TRIGGER_Z3_Chasse", (0.0, 129.0, z + 1.8), (23.0, 34.0, 4.0),
            "zone de chasse : pendant la ronde, seul un personnage camouflé dans une niche (à sa teinte) ou protégé est sauf")
    trigger("TRIGGER_Z3_Attaque", (0.0, 147.0, z + 1.8), (12.0, 5.0, 4.0),
            "attaque surprise à la sortie (pas de niche) : le bouclier de Caléon protège ceux qui sont dans sa bulle",
            personnage="Caléon (vert)")
    shield = L.MeshBuilder()
    A.blob_sphere(shield, (0, 0, 1.2), 2.5, 0, random.Random(1), jitter=0.0, subdiv=2)
    obj("PLACEHOLDER_Z3_BulleBouclier", shield, ("M_Bouclier",), "PREDATOR_ZONE", (0.0, 147.2, z), local=True,
        role="aperçu de la bulle de lumière de Caléon (rayon 2,5 m proposé)", a_completer=1)
    bpy.data.objects["PLACEHOLDER_Z3_BulleBouclier"].hide_render = True
    decor_crystals("Z3_Cristaux_Sombres", [(-9.0, 141.0, z, 1.8), (9.2, 143.0, z, 1.6), (-8.8, 110.0, z, 1.4)], "Bleu", mat="M_Cristal_Eteint_Bleu")
    placeholder("PLACEHOLDER_Z3_Recompense", (8.0, 149.0, z + 0.6), REWARD)


# ---------------------------------------------------------------------------------------- salle 4
def salle4():
    z = 4.0
    post = L.MeshBuilder()
    A.tube(post, [(0, 0, -0.3), (0, 0, 1.3)], [0.45, 0.3], 7, 0)
    obj("INT_Z4_Ancrage", post, ("M_Pierre",), "INTERACTIVE_ELEMENTS", (-1.2, 148.6, z), local=True, collider="capsule",
        personnage="Caléo (orange, Force)", role="roc où Caléo s'arc-boute pour ancrer la chaîne fraternelle")
    mb = B.pedestal_builder()
    mb.add(B.crystal_builder((0, 0, 1.0), 4, 1.5, 88, mat=1, spread=0.2, tilt=0.2))
    obj("INT_Z4_LevierCristal", mb, ("M_Pierre", "M_Levier_Revele"), "INTERACTIVE_ELEMENTS", (2.6, 165.6, z), local=True,
        collider="convex", personnage="Caléane (révèle) / Caléo (actionne via la chaîne)",
        role="levier-cristal invisible dans le noir : Caléane le révèle et l'atteint au bout de la chaîne ; Caléo tire",
        coop="Caléo ancre et tire, Caléa et Caléon forment les maillons, Caléane saisit le levier")
    bridge = L.MeshBuilder()
    A.box(bridge, (0, 0, -0.6), Vector((1.7, 0, 0)), Vector((0, 7.7, 0)), Vector((0, 0, 0.6)), 0)
    for k in range(8):
        A.box(bridge, (0, -6.6 + 1.9 * k, 0.02), Vector((1.6, 0, 0)), Vector((0, 0.85, 0)), Vector((0, 0, 0.03)), 1)
    A.tube(bridge, [(0, -7.6, -1.0), (0, 0, -3.2), (0, 7.6, -1.0)], [1.0, 1.8, 1.0], 8, 0)
    obj("INT_Z4_PontPierre", bridge, ("M_Pierre", "M_Dalle"), "BRIDGES", (0.0, 157.0, z - 12.0), local=True, collider="mesh", walkable=1,
        role="pont de pierre caché au fond de l'abîme ; le levier le fait remonter (pose : INT_Z4_PontPierre_Leve)")
    L.empty("INT_Z4_PontPierre_Leve", C("BRIDGES"), (0.0, 157.0, z), display="ARROWS", size=1.0,
            props={"role": "pose du pont levé (dessus au niveau des corniches)"})
    path("PATH_Z4_Chaine", [(-0.6, 149.4, z + 0.6), (0.4, 154.0, z + 0.6), (1.3, 158.7, z + 0.6), (2.0, 163.6, z + 0.6), (2.6, 165.6, z + 1.0)],
         "chaîne fraternelle : Caléo (ancre) → Caléa → Caléon → Caléane (levier)")
    trigger("TRIGGER_Z4_Vide", (0.0, 157.0, -18.0), (32.0, 14.0, 40.0), "chute dans l'abîme : retour au checkpoint SPAWN_Z4")
    decor_crystals("Z4_Cristaux", [(-7.0, 146.0, z, 2.4), (7.2, 145.0, z, 2.0), (-6.8, 168.0, z, 2.2), (6.9, 176.0, z, 2.6)], "Violet")
    lantern("Z4_Lanterne_01", -6.2, 142.5, z)
    lantern("Z4_Lanterne_02", 6.0, 169.0, z)
    light("LIGHT_Z4_Levier", (2.6, 165.6, z + 2.6), "#C77DFF", 250.0)
    placeholder("PLACEHOLDER_Z4_Recompense", (6.0, 172.0, z + 0.6), REWARD)


# ---------------------------------------------------------------------------------------- finale
def salle5():
    x0, y0, r, z = B.PLATEAU
    z += 0.03
    rng = random.Random(51)
    rings = L.MeshBuilder()
    for k, (ri, ro) in enumerate(((2.6, 3.0), (6.6, 7.0), (9.6, 10.0))):
        rings.add(P.ring_builder((x0, y0, z + 0.01), ri, ro, segs=40, mat=k % 2))
    obj("Z5_Dallage", rings, ("M_Rune", "M_Dalle"), "FINAL_AREA", (x0, y0, z))
    heart = L.MeshBuilder()
    A.tube(heart, [(0, 0, -0.2), (0, 0, 0.5)], [1.6, 1.4], 10, 0)
    heart.add(B.crystal_builder((0, 0, 0.5), 7, 2.6, 61, mat=1, spread=0.5, tilt=0.25))
    obj("INT_Z5_Coeur", heart, ("M_Pierre", "M_Source_Eteinte"), "INTERACTIVE_ELEMENTS", (x0, y0, z), local=True, collider="convex",
        role="cœur de lumière : éteint au départ, irradiant à la fusion", materiau_eteint="M_Source_Eteinte",
        materiau_colore="M_Source_Coloree")
    notes = {"Orange": ("Caléo", "J1 · Caléo · Déplacement"), "Bleu": ("Caléa", "J2 · Caléa · Saut"),
             "Vert": ("Caléon", "J3 · Caléon · Langue"), "Violet": ("Caléane", "J4 · Caléane · Couleur")}
    for color, deg in B.SOCLES.items():
        a = math.radians(deg)
        x, y = x0 + 5.6 * math.cos(a), y0 + 5.6 * math.sin(a)
        who, note = notes[color]
        obj(f"INT_Z5_Socle_{color}", B.socle_builder(), ("M_Pierre",), "INTERACTIVE_ELEMENTS", (x, y, z), local=True, collider="mesh",
            walkable=1, couleur=color, personnage=who, role=f"socle de {who} autour du cœur de lumière")
        decor_crystals(f"Z5_Cristal_Socle_{color}", [(x, y, z + 2.2, 0.9)], color, mat=f"M_Cristal_Eteint_{color}", collider="none")
        placeholder(f"PLACEHOLDER_Z5_{color}", (x, y, z + 1.6), "action de la finale à définir", personnage=who, fiche_figma=note)
        light(f"LIGHT_Z5_Socle_{color}", (x, y, z + 3.2), B.COLORS[color], 260.0)
    spiral, prev = L.MeshBuilder(), None
    for i in range(61):
        t = i / 60
        a = t * math.tau * 2.5
        rr = 1.2 + 2.6 * t
        c = Vector((x0 + rr * math.cos(a), y0 + rr * math.sin(a), z + 2.0 + 18.0 * t))
        side = Vector((0, 0, 0.8 + 0.5 * t))
        pair = (spiral.vert(c - side), spiral.vert(c + side))
        if prev:
            spiral.face((prev[0], pair[0], pair[1], prev[1]), 0, [(t, 0), (t, 0), (t, 1), (t, 1)])
        prev = pair
    obj("Z5_Entite_ArcEnCiel", spiral, ("M_ArcEnCiel",), "FINAL_AREA", (x0, y0, z + 2.0),
        role="entité arc-en-ciel irradiante dans le noir (fiche : Fusion)")
    placeholder("PLACEHOLDER_Z5_Fusion", (x0, y0, z + 4.0), "« Les 4 · FUSION » : entité arc-en-ciel irradiante — mécanique à définir")
    placeholder("PLACEHOLDER_Z5_Recompense", (x0, y0, z + 3.0),
                "« Tous les cristaux de la grotte se rallument » : nœud « Revele » des matériaux M_Cristal_Eteint_* de 0 à 1")
    big = {c: [] for c in B.COLORS}
    for k in range(16):
        a = math.tau * k / 16 + rng.uniform(-0.08, 0.08)
        if abs(math.degrees(a) - 270) < 18:
            continue
        rr = r - rng.uniform(0.6, 1.4)
        big[list(B.COLORS)[k % 4]].append((x0 + rr * math.cos(a), y0 + rr * math.sin(a), z, rng.uniform(2.2, 3.8)))
    for color, spots in big.items():
        decor_crystals(f"Z5_Grands_Cristaux_{color}", spots, color, mat=f"M_Cristal_Eteint_{color}")
    light("LIGHT_Z5_Coeur", (x0, y0, z + 4.0), "#FFE2B0", 1500.0, 1.5)
    for i, (x, y) in enumerate(((-4.0, 178.5), (4.0, 178.5))):
        lantern(f"Z5_Lanterne_{i + 1:02d}", x, y, 4.0)


def main():
    L.reset_tag(TAG)
    for build in (salle1, salle2, salle3, salle4, salle5):
        build()
    L.save()
    return {"objets": sum(len(c.all_objects) for c in bpy.data.collections if c.name.startswith(TAG + "_"))}


RESULT = main()

"""Étape 06 — Zone 5 « Salle finale : la Source des couleurs » (jeu d'affection au sommet des chutes).

Fiche : jauge d'affection pleine, au sommet des chutes ; « Les 4 · Fusion : une entité arc-en-ciel
remonte le courant » ; récompense : la source d'eau retrouve ses couleurs.
Les actions de la finale ne sont pas détaillées : un PLACEHOLDER_Z5_<couleur> par personnage.
Relançable : supprime puis recrée les sous-collections Z5_* (habille aussi la montée depuis la zone 4).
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

TAG = "Z5"
CX, CY = Y.Z5_CENTER
G = Y.Z5_GROUND
SOCLES = {  # couleur : (angle°, personnage, note de la fiche Figma)
    "Orange": (270, "Caléo", "J1 · Caléo · Déplacement"),
    "Bleu": (180, "Caléa", "J2 · Caléa · Saut"),
    "Vert": (90, "Caléon", "J3 · Caléon · Langue"),
    "Violet": (0, "Caléane", "J4 · Caléane · Couleur"),
}
LIGHT_HEX = {"Orange": "#FF9A3C", "Bleu": "#4D8BFF", "Vert": "#3DDC6A", "Violet": "#B266FF"}
SOCLE_R, MENHIR_R, SOURCE_R = 4.6, 9.2, 2.3
MENHIR_ANGLES = (22, 67, 112, 157, 202, 247)
RUN_A, RUN_B = Y.Z5_RUNNEL
RUN_DIR = Vector((RUN_B[0] - RUN_A[0], RUN_B[1] - RUN_A[1], 0.0)).normalized()
WATER_Z = G - 0.08
LIP = Vector((RUN_B[0], RUN_B[1], WATER_Z)) - RUN_DIR * 0.2


def polar(r, deg, z=G):
    a = math.radians(deg)
    return Vector((CX + r * math.cos(a), CY + r * math.sin(a), z))


def near_runnel(x, y, margin):
    return L.dist_to_segment(x, y, RUN_A, (LIP.x, LIP.y))[0] < Y.Z5_RUNNEL_HALF + margin


def build_circle(z):
    rng = random.Random(51)
    mb = L.MeshBuilder()
    for r0, r1, count in ((2.8, 4.0, 14), (4.1, 5.4, 20), (5.5, 6.8, 26)):
        for k in range(count):
            a0 = math.tau * k / count + 0.012
            a1 = math.tau * (k + 1) / count - 0.012
            am = (a0 + a1) / 2
            if near_runnel(CX + (r0 + r1) / 2 * math.cos(am), CY + (r0 + r1) / 2 * math.sin(am), 0.4):
                continue
            top_z = G + 0.08 + rng.uniform(-0.02, 0.02)
            pts = [(r0 + 0.03, a0), (r1 - 0.03, a0), (r1 - 0.03, a1), (r0 + 0.03, a1)]
            top = [mb.vert((CX + r * math.cos(a), CY + r * math.sin(a), top_z)) for r, a in pts]
            bot = [mb.vert((CX + r * math.cos(a), CY + r * math.sin(a), G - 0.12)) for r, a in pts]
            mb.face(top)
            for i in range(4):
                j = (i + 1) % 4
                mb.face((top[i], bot[i], bot[j], top[j]))
    L.mesh_object("Z5_Dallage_Cercle", mb, [L.M("M_Dalle")], z.coll("FINAL_AREA"), (CX, CY, G),
                  props={"collider": "mesh", "role": "zone centrale où les 4 se retrouvent"})
    runes = L.MeshBuilder()
    segs = 72
    for k in range(segs):
        a0, a1 = math.tau * k / segs, math.tau * (k + 1) / segs
        if near_runnel(CX + 7.0 * math.cos(a0), CY + 7.0 * math.sin(a0), 0.6):
            continue
        runes.face([runes.vert((CX + r * math.cos(a), CY + r * math.sin(a), G + 0.1))
                    for r, a in ((6.9, a0), (7.15, a0), (7.15, a1), (6.9, a1))])
    L.mesh_object("Z5_Cercle_Runes", runes, [L.M("M_Rune")], z.coll("FINAL_AREA"), (CX, CY, G + 0.1),
                  props={"collider": "none", "role": "cercle de runes dorées"})


def build_source(z):
    rng = random.Random(52)
    rim = L.MeshBuilder()
    run_angle = math.degrees(math.atan2(RUN_DIR.y, RUN_DIR.x)) % 360
    for k in range(12):
        deg = k * 30 + 15
        if abs((deg - run_angle + 180) % 360 - 180) < 22:
            continue
        c = polar(SOURCE_R + 0.3, deg, G + 0.2)
        rad = Vector((math.cos(math.radians(deg)), math.sin(math.radians(deg)), 0.0))
        tang = Vector((-rad.y, rad.x, 0.0))
        P.box(rim, c, rad * 0.3, tang * 0.55, Vector((0, 0, 0.24 + rng.uniform(0, 0.06))), 0)
    L.mesh_object("Z5_Source_Margelle", rim, [L.M("M_Menhir")], z.coll("FINAL_AREA"), (CX, CY, G),
                  props={"collider": "mesh", "role": "margelle de la source"})
    mb = P.water_poly_builder(L.blob(CX, CY, SOURCE_R + 0.1, SOURCE_R + 0.1, n=20, amp=0.0), G + 0.3, step=0.8,
                              inner=0.8, uv_scale=0.3, amp=0.02)
    source = L.mesh_object("INT_Z5_Source", mb, [L.M("M_Source_Eteinte")], z.coll("INTERACTIVE_ELEMENTS"), (CX, CY, G + 0.3),
                           props={"role": "source magique : récompense finale, la source d'eau retrouve ses couleurs",
                                  "materiau_eteint": "M_Source_Eteinte", "materiau_colore": "M_Source_Coloree",
                                  "collider": "trigger"})
    bubble = L.MeshBuilder()
    P.blob_sphere(bubble, (CX, CY, G + 0.3), 0.7, 0, rng, squash=(1, 1, 0.45), jitter=0.12, uv_scale=0.6)
    ob = L.mesh_object("INT_Z5_Source_Bouillon", bubble, [L.M("M_Source_Eteinte")], z.coll("INTERACTIVE_ELEMENTS"),
                       (CX, CY, G + 0.3), props={"role": "bouillonnement de la source (même matériau que la source)",
                                                 "collider": "none"})
    L.set_parent(ob, source)
    L.mesh_object("Z5_Cristal_Source", P.sparkles_builder([(CX, CY, G + 2.6)], 0.55, 1), [L.M("M_Lumineux_Or")],
                  z.coll("FINAL_AREA"), (CX, CY, G + 2.6), props={"collider": "none", "role": "cristal flottant au-dessus de la source"})
    z.placeholder("PLACEHOLDER_Z5_Recompense", (CX, CY, G + 1.4),
                  "récompense finale : la source retrouve ses couleurs (M_Source_Eteinte → M_Source_Coloree)")
    z.placeholder("PLACEHOLDER_Z5_Fusion", (CX, CY, G + 3.6),
                  "« Les 4 · Fusion » (fiche) : une entité arc-en-ciel remonte le courant — mécanique à définir")


def build_falls(z):
    start = Vector((RUN_A[0], RUN_A[1], WATER_Z))
    z.ribbon("Z5_Rigole_Source", [tuple(start), tuple(LIP + RUN_DIR * 0.2)], 3.0, "M_Eau_Riviere",
             props={"role": "rigole : la source s'écoule vers la grande cascade"}, step=1.0, cross=4)
    across = Vector((-RUN_DIR.y, RUN_DIR.x, 0.0))
    z.waterfall("Z5_Grande_Cascade", tuple(LIP - across * 1.6), tuple(LIP + across * 1.6), (RUN_DIR.x, RUN_DIR.y), Y.Z_VALLEY,
                curl=2.4, spread=1.2, thickness=1.2, step_u=1.0, step_v=1.6, amp=0.35)
    for k in range(5):
        p = start.lerp(LIP, 0.14 + 0.17 * k)
        for s in (-1, 1):
            q = p + across * s * (Y.Z5_RUNNEL_HALF + 0.3) + RUN_DIR * s * 0.4
            z.rock(z.name("Pierre_Rigole"), "D", "S", q.x, q.y, z=G - 0.12, moss=False)
    fall_base = LIP + RUN_DIR * 2.6
    pts = [(fall_base.x, fall_base.y, Y.Z_VALLEY + 1.0), (LIP.x + RUN_DIR.x * 2.0, LIP.y + RUN_DIR.y * 2.0, 1.0),
           (LIP.x, LIP.y, G + 0.3), tuple(start.lerp(LIP, 0.5) + Vector((0, 0, 0.3))), (CX, CY, G + 0.5)]
    z.path("PATH_Z5_RemonteeCourant", pts, "guide préparatoire : l'entité arc-en-ciel remonte le courant (fiche, Fusion)",
           cat="INTERACTIVE_ELEMENTS")


def socle_builder(gem_mat_index=1):
    mb = L.MeshBuilder()

    def ring(r, zz, off=0.0):
        return [mb.vert((r * math.cos(math.tau * k / 6 + off), r * math.sin(math.tau * k / 6 + off), zz)) for k in range(6)]
    bot, top, inner = ring(0.78, -0.1), ring(0.75, 0.35), ring(0.56, 0.35)
    gem = ring(0.44, 0.4, math.pi / 6)
    c = mb.vert((0, 0, 0.44))
    for k in range(6):
        k1 = (k + 1) % 6
        mb.face((bot[k], bot[k1], top[k1], top[k]), 0)
        mb.face((top[k], top[k1], inner[k1], inner[k]), 0)
        mb.face((inner[k], inner[k1], gem[k1], gem[k]), 0)
        mb.face((gem[k], gem[k1], c), gem_mat_index)
    return mb


def build_socles(z):
    for color, (deg, who, note) in SOCLES.items():
        p = polar(SOCLE_R, deg)
        zz = z.gz(p.x, p.y, G)
        L.mesh_object(f"INT_Z5_Socle_{color}", socle_builder().translate((p.x, p.y, zz)),
                      [L.M("M_Menhir"), L.M(f"M_Cristal_{color}")], z.coll("INTERACTIVE_ELEMENTS"), (p.x, p.y, zz),
                      props={"role": f"emplacement de {who} ({color.lower()}) autour de la source", "couleur": color,
                             "personnage": who, "collider": "convex"})
        z.placeholder(f"PLACEHOLDER_Z5_{color}", (p.x, p.y, zz + 1.6), "action de la finale à définir (non détaillée)",
                      personnage=who, fiche_figma=note)
        z.point_light(f"LIGHT_Z5_Socle_{color}", (p.x, p.y, zz + 1.2), LIGHT_HEX[color], 220.0, radius=0.5)


def crystal(mb, base, height, radius, mat, rng):
    b = Vector(base)
    ring = [mb.vert(b + Vector((radius * math.cos(math.tau * k / 6), radius * math.sin(math.tau * k / 6), height * 0.35))) for k in range(6)]
    tip = mb.vert(b + Vector((rng.uniform(-0.1, 0.1), rng.uniform(-0.1, 0.1), height)))
    foot = mb.vert(b)
    for k in range(6):
        k1 = (k + 1) % 6
        mb.face((ring[k], ring[k1], tip), mat)
        mb.face((ring[k1], ring[k], foot), mat)


def build_monuments(z):
    rng = random.Random(53)
    for i, deg in enumerate(MENHIR_ANGLES):
        p = polar(MENHIR_R, deg)
        zz = z.gz(p.x, p.y, G)
        d = Vector((CX - p.x, CY - p.y, 0.0)).normalized()
        mb, mats = P.menhir_builder(rng.uniform(3.0, 3.8), 60 + i)
        L.mesh_object(f"Z5_Menhir_{i + 1:02d}", mb.translate((p.x, p.y, zz - 0.1)), mats, z.coll("FINAL_AREA"),
                      (p.x, p.y, zz - 0.1), (0.0, 0.0, math.atan2(d.x, -d.y)),
                      props={"collider": "convex", "role": "menhir à rune dorée"})
    zz = z.gz(CX, CY + 11.0, G)
    L.mesh_object("Z5_Arche_Ancienne", P.arch_builder(5.0, 7.5, 2.0, 54).translate((CX, CY + 11.0, zz - 0.1)),
                  [L.M("M_Pierre_Ruine")], z.coll("FINAL_AREA"), (CX, CY + 11.0, zz - 0.1),
                  props={"collider": "mesh", "role": "arche ancienne au sommet des chutes"})
    for x, y, extra in ((-10.5, 242.5, 7.0), (-12.5, 239.0, 3.5), (10.5, 243.0, 9.0), (12.8, 239.5, 5.0), (-6.5, 247.0, 4.5)):
        z.column(z.name("Monolithe"), x, y, G + extra, 38.0, r_idx=2, cat="FINAL_AREA")
    for x, y, size in ((-12.0, 231.0, "L"), (12.6, 234.0, "M"), (-8.5, 226.8, "M")):
        z.rock(z.name("Rocher_Monumental"), z.rng.choice("ACE"), size, x, y, cat="FINAL_AREA")
    mb = L.MeshBuilder()
    for cx, cy in ((-4.6, 245.4), (5.6, 245.0), (-11.5, 236.5)):
        for _ in range(5):
            base = (cx + rng.uniform(-0.8, 0.8), cy + rng.uniform(-0.8, 0.8), z.gz(cx, cy, G) - 0.1)
            crystal(mb, base, rng.uniform(0.7, 1.8), rng.uniform(0.16, 0.3), rng.randint(0, 3), rng)
    L.mesh_object("Z5_Cristaux_Magiques", mb, [L.M(f"M_Cristal_{c}") for c in ("Orange", "Bleu", "Vert", "Violet")],
                  z.coll("FINAL_AREA"), (CX, CY + 9.0, G), props={"collider": "none", "role": "cristaux magiques"})


def build_magic(z):
    rng = random.Random(55)
    rainbow = L.mesh_object("Z5_ArcEnCiel", P.rainbow_builder(24.0, 3.2, 48), [L.M("M_ArcEnCiel")], z.coll("FINAL_AREA"),
                            (0.0, 0.0, 0.0), props={"collider": "none", "role": "arc-en-ciel dans les embruns de la grande cascade"})
    rainbow.location = (22.0, 214.0, Y.Z_VALLEY + 1.0)
    rainbow.rotation_euler = (0.0, 0.0, 0.35)
    for i in range(4):
        x, y = CX + rng.uniform(-3.0, 3.0), CY + rng.uniform(-2.0, 3.0)
        L.mesh_object(f"Z5_Rayon_Lumiere_{i + 1:02d}", P.beam_builder(26.0, rng.uniform(0.8, 1.3), rng.uniform(2.4, 3.4)).translate((x, y, G)),
                      [L.M("M_Rayon_Lumiere")], z.coll("FINAL_AREA"), (x, y, G),
                      (rng.uniform(-0.12, 0.12), rng.uniform(-0.12, 0.12), 0.0), props={"collider": "none"})
    sparks = []
    for _ in range(80):
        a, r = rng.uniform(0, math.tau), 9.0 * math.sqrt(rng.random())
        sparks.append((CX + r * math.cos(a), CY + r * math.sin(a), G + rng.uniform(0.6, 7.5)))
    L.mesh_object("Z5_Etincelles", P.sparkles_builder(sparks, 0.05, 7), [L.M("M_Etincelles")], z.coll("FINAL_AREA"),
                  sparks[0], props={"collider": "none", "role": "particules lumineuses"})
    z.point_light("LIGHT_Z5_Source", (CX, CY, G + 3.5), "#FFD27A", 1800.0, radius=1.5)
    z.area_light("LIGHT_Z5_Halo", (CX, CY, G + 14.0), "#FFE2A0", 1500.0, 14.0)


def build_vegetation(z):
    summit = Z.outline_of("Z5_Sommet_Chutes")
    circle = L.blob(CX, CY, 7.8, 7.8, n=32, amp=0.0)
    runnel = L.band([RUN_A, (LIP.x + RUN_DIR.x * 3, LIP.y + RUN_DIR.y * 3)], Y.Z5_RUNNEL_HALF * 2 + 1.4)
    south = L.rrect(-14.0, 222.0, 14.0, 232.0, r=1.0, amp=0.0)
    arrival = L.band([(2.0, 224.0), (0.0, 231.0)], 4.0)
    z.scatter(summit, avoid=[circle, runnel, south, L.rrect(-3.5, 244.0, 3.5, 250.0, r=1.0, amp=0.0)], trees=3, pines=3,
              bushes=4, zrange=(15.5, 16.6), seed=500)
    z.scatter(summit, avoid=[circle, runnel, arrival], ferns=14, grass=90, flowers=70,
              glow=("M_Lumineux_Or", "M_Lumineux_Violet", "M_Lumineux_Cyan", "M_Lumineux_Orange"),
              zrange=(15.5, 16.6), seed=501)
    ramp = Z.outline_of("Z4_Passage_Vers_Z5")
    z.scatter(ramp, ferns=10, grass=50, flowers=24, bushes=3, zrange=(10.0, 16.5), seed=502, edge_band=(0.2, 1.4))
    for x, y in ((13.6, 203.8), (11.8, 213.0), (5.8, 221.6)):
        mb, mats = P.lantern_post_builder()
        zz = z.gz(x, y)
        L.mesh_object(z.name("Lanterne"), mb.translate((x, y, zz)), mats, z.coll("WOODEN_STRUCTURES"), (x, y, zz),
                      (0.0, 0.0, math.pi), props={"collider": "capsule"})
        z.point_light(z.name("LIGHT_Lanterne"), (x - 0.58, y, zz + 2.0), "#FFB45A", 70.0)
    z.rope_fence("Z5_Garde_Corps_Montee", [(16.4, 204.4), (16.7, 207.0), (15.8, 209.6), (13.7, 212.8)])


def main():
    z = Z.Zone(TAG)
    build_circle(z)
    build_source(z)
    build_falls(z)
    build_socles(z)
    build_monuments(z)
    build_magic(z)
    build_vegetation(z)
    z.stone_path(z.name("Chemin_Dalles"), [(2.0, 226.4), (1.0, 228.8), (0.4, 230.8)])
    L.save()
    return {"objets_Z5": sum(len(c.all_objects) for c in bpy.data.collections if c.name.startswith("Z5_"))}


RESULT = main()

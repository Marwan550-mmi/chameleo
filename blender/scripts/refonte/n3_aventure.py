"""Map 3 « Les grottes de cristal » : l'aventure (23 décembre 2026), sur la copie de travail niveau_03_aventure.blend.

Principe : la couleur ne sert plus de décor. Orange, bleu, vert et violet n'appartiennent qu'aux mécanismes et aux pouvoirs ; chaque
galerie a sa propre matière et sa propre lumière, prises en dehors de ces quatre teintes :
  Z1 givre · Z2 quartz rose (orgues) · Z3 gouffre d'écume · Z4 nuit de perle · Z5 nid de miel · Z6 braise · Z7 lune (fusion)

  - teintes par galerie (faces des sols, parois, éclats, veines), voie de pierre claire le long du parcours ;
  - reliefs : orgues basaltiques en gradins et géodes en lisière (avec leurs collisions COL_AVN_*), dalles de la voie ;
  - cascades du gouffre, fleuve de braise au fond de l'abîme du pont vivant ;
  - pièces des nouvelles épreuves (INT_A*), modélisées à l'origine et placées par Unity.
Les fichiers niveau_03.blend, _reprise et _refonte ne sont pas touchés.

Lancement : Blender -b levels/niveau_03_aventure.blend --python scripts/refonte/n3_aventure.py
"""
import importlib
import math
import os
import shutil
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)
for _p in (HERE, os.path.join(SCRIPTS, "niveau_03"), os.path.join(SCRIPTS, "reprise")):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import l3base  # noqa: E402
import rflib  # noqa: E402
import rlib  # noqa: E402

for _m in (l3base, rlib, rflib):
    importlib.reload(_m)
B = l3base
L, A, P = B.L, B.A, B.P
rlib.bind(B)
rflib.bind(L)
bpy, Vector = B.bpy, B.Vector
from mathutils import Matrix, noise  # noqa: E402

TAG = "AVN"
PREFIX = "niveau_03_aventure"
EXPORT_DIR = os.path.join(L.BLENDER_DIR, "exports", PREFIX)

# galerie : (y de fin, sol sombre, sol clair, voie, roche, cristal, cristal profond)
ZONES = {
    1: (31.0, "#4A5B7C", "#5A6E92", "#8FA3C2", "#3C4662", "#DDF4FF", "#A9D3EE"),
    2: (53.0, "#5C4560", "#6F5472", "#A98BA6", "#4A3850", "#FFB3D2", "#E07FAE"),
    3: (82.0, "#2F5C60", "#3B7073", "#7FB0AC", "#2C484E", "#B9F5EA", "#6FCFC4"),
    4: (109.0, "#34365E", "#40436F", "#7D82AE", "#2B2C4C", "#EDEFFF", "#B9BEE6"),
    5: (142.0, "#5A4638", "#6E5644", "#A88C6C", "#46372F", "#FFE7A8", "#E9BE62"),
    6: (181.0, "#4C3436", "#5E4041", "#977070", "#3A292C", "#FF8F7E", "#D9483F"),
    7: (999.0, "#575A78", "#6A6E8E", "#A7ABC8", "#45475F", "#F4F2FF", "#C6C4E6"),
}
POWER = {"Orange": "#FF8A2A", "Bleu": "#3D8BFF", "Vert": "#3DDC5A", "Violet": "#A44DFF"}


def zone_of(y):
    for k, spec in ZONES.items():
        if y < spec[0]:
            return k
    return 7


def C(cat):
    return B.coll(cat, TAG)


def blend(a, b, k):
    """Mélange deux couleurs hexadécimales (k = part de la seconde)."""
    pair = [[int(c[i:i + 2], 16) for i in (1, 3, 5)] for c in (a, b)]
    return "#" + "".join(f"{round(x + (y - x) * k):02X}" for x, y in zip(*pair))


def materials():
    em = rlib.ensure_material
    for k, (_y, dark, light, way, rock, crystal, deep) in ZONES.items():
        em(f"M_Sol_Grotte_Z{k}", dark, rough=0.92)
        em(f"M_Sol_Grotte_Z{k}_Clair", blend(dark, light, 0.45), rough=0.9)      # deux tons proches : trop de contraste dessinait de grands éclats
        em(f"M_Sol_Grotte_Voie_Z{k}", way, rough=0.85)
        em(f"M_Roche_Z{k}", rock, rough=0.9)
        em(f"M_Dalle_Voie_Z{k}", way, rough=0.7)
        em(f"M_Cristal_Z{k}", crystal, rough=0.15)
        em(f"M_Cristal_Profond_Z{k}", deep, rough=0.2)
        em(f"M_Lumineux_Veine_Z{k}", crystal, rough=0.3)
    B.MT.waterfall_material("M_Cascade_Gouffre", "#5FA9BE", emission=0.0)
    em("M_Pont_Givre", "#8FC6E6", rough=0.1)
    em("M_Lumi_Braise", "#FF5A22", rough=0.6)
    em("M_Roche_Croute", "#2A1C1E", rough=0.95)
    em("M_Cristal_Coque", "#7E6A4C", rough=0.3)
    em("M_Lumi_Miel", "#FFC65A", rough=0.2)
    em("M_Roche_Gangue", "#55627E", rough=0.9)
    em("M_Dalle_Mecanisme", "#8C92A8", rough=0.6)
    em("M_Rune_Mecanisme", "#FFF1C4", rough=0.4)
    for name, hx in POWER.items():
        em(f"M_Cristal_Orgue_{name}", hx, rough=0.15)


# ------------------------------------------------------------------ teintes par galerie

def recolor(ob, chooser):
    """Change le matériau face par face : chooser(nom actuel, centre monde, normale monde) → nouveau nom, ou None pour garder."""
    me = ob.data
    if me.users > 1:
        me = ob.data = me.copy()
    names = [m.name if m else "" for m in me.materials]
    if not names:
        return 0
    mw, rot = ob.matrix_world, ob.matrix_world.to_3x3()
    ids, n = [], 0
    for p in me.polygons:
        cur = names[min(p.material_index, len(names) - 1)]
        new = chooser(cur, mw @ p.center, (rot @ p.normal).normalized())
        if new and new != cur:
            if new not in names:
                me.materials.append(L.M(new))
                names.append(new)
            ids.append(names.index(new))
            n += 1
        else:
            ids.append(p.material_index)
    if n:
        me.polygons.foreach_set("material_index", ids)
        used = sorted(set(ids))
        keep = [me.materials[i] for i in used]
        me.materials.clear()
        for m in keep:
            me.materials.append(m)
        me.polygons.foreach_set("material_index", [used.index(i) for i in ids])
        me.update()
    return n


def tint(name, c, nrm):
    k = zone_of(c.y + 1.2 * noise.noise(Vector((c.x * 0.3, c.y * 0.3, 2.0))))
    if name.startswith("M_Sol_Grotte") or (name == "M_Dalle" and k == 7):
        if nrm.z < 0.6:
            return f"M_Roche_Z{k}"
        return f"M_Sol_Grotte_Z{k}_Clair" if noise.noise(Vector((c.x * 0.16, c.y * 0.16, 9.0))) > 0.08 else f"M_Sol_Grotte_Z{k}"
    if name in ("M_Roche", "M_Stalagmite", "M_Stalactite", "M_Pilier"):
        return f"M_Roche_Z{k}"
    if name.startswith("M_Cristal_") and not name.startswith(("M_Cristal_Eteint", "M_Cristal_Orgue", "M_Cristal_Coque")):
        deep = noise.noise(Vector((c.x * 0.4, c.y * 0.4, c.z * 0.4))) > 0.0
        return f"M_Cristal_{'Profond_' if deep else ''}Z{k}"
    if name == "M_Cascade":
        return "M_Cascade_Gouffre"
    if name.startswith("M_Lumineux_Veine"):
        return f"M_Lumineux_Veine_Z{k}"
    return None


def recolor_all():
    n = 0
    for ob in list(L.level_root().all_objects):
        if ob.type != "MESH" or ob.name.startswith(("COL_", "SIM_", "PLAYER_", "BOT_", "TRIGGER_", "INT_", "PLACEHOLDER_")):
            continue
        if ob.name.startswith("Z3_Cristaux_Niche"):                # la niche appartient à son caméléon : elle garde sa couleur
            continue
        n += recolor(ob, tint)
    return n


# ------------------------------------------------------------------ reliefs

def hex_column(mb, x, y, z0, z1, r, rot, mat_side, mat_top, tilt=0.0):
    top, bottom = [], []
    for i in range(6):
        a = rot + math.tau * i / 6
        bottom.append(mb.vert((x + r * math.cos(a), y + r * math.sin(a), z0)))
        top.append(mb.vert((x + r * 0.96 * math.cos(a), y + r * 0.96 * math.sin(a), z1 + tilt * math.cos(a - rot) * r)))
    for i in range(6):
        j = (i + 1) % 6
        mb.face((bottom[i], bottom[j], top[j], top[i]), mat_side)
    mb.face(tuple(top), mat_top)


def basalt_steps(rng, height, spread):
    """Orgues basaltiques en gradins : la plus haute au fond, marches vers le bas. Même maillage pour la collision."""
    mb = L.MeshBuilder()
    r = 0.46
    for q in range(-3, 4):
        for s in range(-3, 4):
            x, y = r * 1.76 * (q + s * 0.5), r * 1.53 * s
            d = math.hypot(x, y)
            if d > spread or rng.random() < 0.12:
                continue
            h = height * (1.0 - 0.8 * d / spread) * rng.uniform(0.7, 1.12)
            hex_column(mb, x, y, -0.5, max(0.18, h), r * 0.985, math.pi / 6, 0, 1, rng.uniform(-0.08, 0.08))
    return mb


KEEP_CLEAR = [                                                        # places des mécanismes (x, y, rayon)
    (-5.2, 10.6, 2.2), (5.2, 10.6, 2.2), (4.6, 3.6, 2.2), (5.0, 24.6, 2.2), (0, 36, 6.0), (-6, 38, 2.4), (6, 38, 2.4), (0, 53, 6.0),
    (0, 69.5, 6.5), (0, 75, 5.0), (0, 145, 12.0), (0, 167, 5.0), (0, 180, 5.0),
    (-5.2, 118.5, 2.6), (5.2, 118.5, 2.6), (-5.4, 127.5, 2.6), (5.4, 127.5, 2.6), (-5.0, 136.5, 2.6), (5.0, 136.5, 2.6),
]


def reliefs(hits):
    rng = rlib.rnd(2312)
    root = L.level_root()
    avoid = rlib.Avoid(B.MAIN_PATH, 4.3, root, extra_points=[(x, y, r) for x, y, r in KEEP_CLEAR])
    avoid.points += rlib.existing_points([L.category("CRYSTALS"), L.category("OBSTACLES")], 1.2)
    avoid.points += rlib.existing_points([L.category("ENVIRONMENT")], 1.0, prefixes=("Z",))
    merged, solid = rlib.Merged(), rlib.Merged()
    counts = {"gradins": 0, "geodes": 0}
    for name, (poly, level) in B.FLOORS.items():
        ys = [p[1] for p in poly]
        for i, (x, y) in enumerate(rlib.edge_points(poly, 2.6, 50 + len(name), 0.9, 1.9)):
            if y < min(ys) + 1.6 or y > max(ys) - 1.6:             # jamais au bord d'un gouffre : on doit y sauter et y voir
                continue
            if avoid.blocked(x, y, 1.1):
                continue
            k = zone_of(y)
            z = hits.down(x, y, level + 1.0)
            if not z or abs(z[0].z - level) > 0.6:
                continue
            rot = rng.uniform(0, math.tau)
            if rng.random() < 0.68:
                mb = basalt_steps(rng, rng.uniform(1.0, 2.3), rng.uniform(1.0, 1.45))
                m = rlib.place_matrix(x, y, z[0].z, rot)
                merged.add(f"AVN_Orgues_Z{k}", mb, [f"M_Roche_Z{k}", f"M_Sol_Grotte_Z{k}_Clair"], m)
                solid.add(f"COL_AVN_Orgues_{name}", mb, [f"M_Roche_Z{k}", f"M_Sol_Grotte_Z{k}_Clair"], m)
                counts["gradins"] += 1
                avoid.take(x, y, 1.5)
                if rng.random() < 0.6:
                    c = rflib.crystal_cluster(rng, 5, rng.uniform(0.4, 0.7), 0)
                    merged.add(f"AVN_Geodes_Z{k}", c, [f"M_Cristal_{'Profond_' if rng.random() < 0.5 else ''}Z{k}"],
                               rlib.place_matrix(x + rng.uniform(-1.1, 1.1), y - 1.0, z[0].z, rot))
            else:                                                    # géode : coque de roche ouverte, cristaux dedans
                size = rng.uniform(0.8, 1.25)
                shell, mats = rflib.rock(rng, size, 0.6, 2, None, f"M_Roche_Z{k}", 0.3)
                m = rlib.place_matrix(x, y, z[0].z, rot)
                merged.add(f"AVN_Geodes_Z{k}", shell, mats, m)
                solid.add(f"COL_AVN_Geodes_{name}", shell, mats, m)
                c = rflib.crystal_cluster(rng, 7, size * 0.62, 0)
                merged.add(f"AVN_Geodes_Z{k}", c, [f"M_Cristal_Z{k}"], rlib.place_matrix(x, y - 0.25 * size, z[0].z + 0.35 * size, rot, 1.0, (0.35, 0.0)))
                counts["geodes"] += 1
                avoid.take(x, y, 1.4)
    merged.build(C("ENVIRONMENT"))
    solid.build(C("COLLISIONS"), props={"collider": "mesh"})
    return counts


def flagstones(hits):
    """Dalles usées de la voie : on lit d'un coup d'œil par où continuer."""
    rng = rlib.rnd(77)
    merged = rlib.Merged()
    n = 0
    for a, b in zip(B.MAIN_PATH, B.MAIN_PATH[1:]):
        a3, b3 = Vector(a), Vector(b)
        length = (b3 - a3).length
        d = (b3 - a3).normalized()
        side = Vector((-d.y, d.x, 0))
        t = 0.0
        while t < length:
            p = a3 + d * t + side * rng.uniform(-0.75, 0.75)
            t += rng.uniform(0.8, 1.5)
            k = zone_of(p.y)
            if k == 4 or any(y0 - 0.9 < p.y < y1 + 0.9 for y0, y1 in B.CHASMS.values()):
                continue
            h = hits.down(p.x, p.y, p.z + 1.5)
            if not h or abs(h[0].z - p.z) > 0.8 or h[1].z < 0.9:
                continue
            mb = L.MeshBuilder()
            r = rng.uniform(0.34, 0.6)
            ring = [mb.vert((r * rng.uniform(0.8, 1.1) * math.cos(v), r * rng.uniform(0.75, 1.0) * math.sin(v), 0.045))
                    for v in (math.tau * i / 7 for i in range(7))]
            low = [mb.vert((mb.verts[i][0] * 1.08, mb.verts[i][1] * 1.08, -0.03)) for i in ring]
            for i in range(7):
                mb.face((low[i], low[(i + 1) % 7], ring[(i + 1) % 7], ring[i]), 0)
            mb.face(tuple(ring), 0)
            merged.add(f"AVN_Voie_Z{k}", mb, [f"M_Dalle_Voie_Z{k}"], rlib.place_matrix(p.x, p.y, h[0].z, rng.uniform(0, math.tau)))
            n += 1
    merged.build(C("ENVIRONMENT"))
    return n


def trail(hits):
    """Voie de terre claire, au bord irrégulier, posée sur les sols : un ruban lisse au lieu des grandes facettes du terrain."""
    merged, n = rlib.Merged(), 0
    pts = [Vector(p) for p in B.MAIN_PATH]
    for a, b in zip(pts, pts[1:]):
        length, d = (b - a).length, (b - a).normalized()
        side = Vector((d.y, -d.x, 0)).normalized()
        steps, rows = max(1, round(length / 0.7)), []
        for i in range(steps + 1):
            p = a.lerp(b, i / steps)
            h = hits.down(p.x, p.y, p.z + 1.5)
            if zone_of(p.y) == 4 or not h or abs(h[0].z - p.z) > 0.5 or any(y0 - 0.35 < p.y < y1 + 0.35 for y0, y1 in B.CHASMS.values()):
                rows.append(None)
                continue
            w = [1.15 + 0.42 * noise.noise(Vector((p.x * 0.5 + s * 9.0, p.y * 0.55, 3.0))) for s in (-1, 1)]
            rows.append([Vector((p.x, p.y, h[0].z + 0.022)) + side * o for o in (-w[0], -w[0] * 0.5, 0.0, w[1] * 0.5, w[1])])
        for lo, hi in zip(rows, rows[1:]):
            if lo is None or hi is None:
                continue
            k = zone_of((lo[2].y + hi[2].y) * 0.5)
            mb = L.MeshBuilder()
            u, v = [mb.vert(q) for q in lo], [mb.vert(q) for q in hi]
            for j in range(4):
                mb.face((u[j], u[j + 1], v[j + 1], v[j]), 0)
            merged.add(f"AVN_Trace_Z{k}", mb, [f"M_Sol_Grotte_Voie_Z{k}"], Matrix.Identity(4))
            n += 1
    merged.build(C("ENVIRONMENT"))
    return n


def frost_bridge():
    """Le pont du palier 1 est de givre : le violet n'appartient qu'à Caléane."""
    for ob in L.level_root().all_objects:
        if ob.name.startswith("INT_Z1_PontCristal"):
            recolor(ob, lambda name, c, nrm: "M_Pont_Givre" if name in ("M_Pont_Cristal", "M_Cristal_Violet") else None)


def falls_and_embers():
    c = C("WATERFALLS")
    for i, (x, y0, y1, d, top) in enumerate(((-11.0, 58.5, 63.5, 1, 1.6), (11.0, 60.0, 65.0, -1, 2.2), (-10.5, 88.0, 92.0, 1, 4.0),
                                            (12.0, 100.0, 104.0, -1, 4.6))):
        mb = P.waterfall_builder((x, y0, top), (x, y1, top), (d, 0), B.Z_ABYSS, curl=1.0, spread=0.3, thickness=0.5, seed=140 + i)
        L.mesh_object(f"AVN_Cascade_{i + 1:02d}", mb, [L.M("M_Cascade_Gouffre")], c, (x, y0, top), props={"collider": "none"})
        lip = L.MeshBuilder()
        rng = rlib.rnd(300 + i)
        for k in range(9):
            hex_column(lip, x - d * rng.uniform(0.0, 2.2), y0 - 0.6 + (y1 - y0 + 1.2) * k / 8, B.Z_DEEP, top + rng.uniform(-0.5, 0.9) * (1 if k in (0, 8) else 0.25) - 0.3,
                       rng.uniform(0.7, 1.0), 0.5, 0, 1)
        kz = zone_of(y0)
        L.mesh_object(f"AVN_Cascade_{i + 1:02d}_Roche", lip, [L.M(f"M_Roche_Z{kz}"), L.M(f"M_Sol_Grotte_Z{kz}")], c, (x, y0, top), props={"collider": "none"})
    # fleuve de braise au fond de l'abîme du pont vivant : la chaleur se voit d'en haut, la croûte flotte dessus
    rng = rlib.rnd(909)
    river, crust = L.MeshBuilder(), L.MeshBuilder()
    nx, ny, x0, x1, y0, y1, z = 26, 7, -34.0, 34.0, 148.6, 165.4, -7.5
    grid = [[river.vert((x0 + (x1 - x0) * i / nx, y0 + (y1 - y0) * j / ny, z + 0.35 * noise.noise(Vector((i * 0.6, j * 0.7, 1.0))))) for i in range(nx + 1)]
            for j in range(ny + 1)]
    for j in range(ny):
        for i in range(nx):
            river.face((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]), 0)
    L.mesh_object("AVN_Fleuve_Braise", river, [L.M("M_Lumi_Braise")], C("ENVIRONMENT"), (0, 157, z), props={"collider": "none"})
    for _ in range(95):
        x, y, r = rng.uniform(-30, 30), rng.uniform(y0 + 1, y1 - 1), rng.uniform(0.6, 1.9)
        hex_column(crust, x, y, z - 1.0, z + rng.uniform(0.2, 0.75), r, rng.uniform(0, 1), 0, 0, rng.uniform(-0.05, 0.05))
    L.mesh_object("AVN_Fleuve_Croute", crust, [L.M("M_Roche_Croute")], C("ENVIRONMENT"), (0, 157, z), props={"collider": "none"})


# ------------------------------------------------------------------ pièces des épreuves (à l'origine, posées par Unity)

def piece(name, mb, mats, **props):
    return L.mesh_object(name, mb, [L.M(m) for m in mats], C("INTERACTIVE_ELEMENTS"), (0, 0, 0), props=dict({"collider": "none"}, **props))


def pieces():
    rng = rlib.rnd(4242)
    # A1 : gangue de roche, sans aucun signe extérieur ; le cristal ne se devine pas
    shell, mats = rflib.rock(rng, 1.15, 0.95, 2, None, "M_Roche_Gangue", 0.26)
    for k in range(5):
        a = math.tau * k / 5 + 0.4
        sub, _m = rflib.rock(rng, 0.42, 0.8, 1, None, "M_Roche_Gangue", 0.3)
        shell.add(sub, matrix=rlib.place_matrix(1.05 * math.cos(a), 1.0 * math.sin(a), 0.0, a))
    piece("INT_A1_Gangue", shell, mats, role="gangue de roche : Caléane voit laquelle abrite la dalle, Caléo la brise")
    # dalle de mécanisme : « tout le monde » (blanc doré), jamais une couleur de pouvoir
    mb = L.MeshBuilder()
    hex_column(mb, 0, 0, -0.1, 0.10, 0.98, 0, 0, 0)
    for i in range(6):
        a0, a1 = math.tau * i / 6, math.tau * (i + 1) / 6
        q = [mb.vert((r * math.cos(a), r * math.sin(a), 0.115)) for r, a in ((0.62, a0 + 0.08), (0.8, a0 + 0.08), (0.8, a1 - 0.08), (0.62, a1 - 0.08))]
        mb.face((q[0], q[1], q[2], q[3]), 1)
    piece("INT_A_Dalle_Tenue", mb, ["M_Dalle_Mecanisme", "M_Rune_Mecanisme"], role="dalle que n'importe qui tient")
    # A2 : orgues de cristal, un jeu de tuyaux par caméléon, et sa dalle
    for n, color in enumerate(POWER):
        base, pipes = L.MeshBuilder(), L.MeshBuilder()
        for i, h in enumerate((1.5, 2.1, 2.9, 2.4, 1.8)):
            x = (i - 2) * 0.43
            hex_column(pipes, x, 0.06 * (i % 2), 0.25, h * (1.0 + 0.07 * n), 0.2, 0.3 * i, 0, 0)
            tip = pipes.vert((x, 0.06 * (i % 2), h * (1.0 + 0.07 * n) + 0.32))
            top = len(pipes.verts) - 7
            for s in range(6):
                pipes.face((top + s, top + (s + 1) % 6, tip), 0)
        for i in range(4):
            hex_column(base, (i - 1.5) * 0.62, 0.0, -0.4, 0.34 + 0.06 * (i % 2), 0.42, 0.0, 0, 1)
        piece(f"INT_A2_Orgue_{color}", pipes, [f"M_Cristal_Orgue_{color}"], couleur=color)
        piece(f"INT_A2_Socle_{color}", base, ["M_Roche_Z2", "M_Sol_Grotte_Z2_Clair"])
    mb = L.MeshBuilder()
    hex_column(mb, 0, 0, -0.1, 0.07, 0.86, 0, 0, 0)
    piece("INT_A2_Dalle", mb, ["M_Dalle_Mecanisme"], role="dalle d'orgue, teintée par Unity à la couleur du caméléon")
    # A3 : deux piliers jumeaux, impossibles à distinguer ; l'un des chapeaux est creux
    shaft, cap = L.MeshBuilder(), L.MeshBuilder()
    for dx, dy, r, top in ((0, 0, 1.05, -0.35), (0.7, 0.3, 0.7, -1.6), (-0.65, 0.4, 0.72, -2.6), (0.1, -0.75, 0.66, -1.1)):
        hex_column(shaft, dx, dy, -40.0, top, r, 0.2, 0, 1)
    hex_column(cap, 0, 0, -0.42, 0.0, 1.42, 0.0, 0, 1)
    for k in range(6):
        a = math.tau * k / 6 + 0.52
        sub = rflib.crystal_cluster(rng, 3, 0.26, 2)
        cap.add(sub, matrix=rlib.place_matrix(1.28 * math.cos(a), 1.28 * math.sin(a), -0.2, a))
    piece("INT_A3_Fut", shaft, ["M_Roche_Z3", "M_Sol_Grotte_Z3"])
    piece("INT_A3_Chapeau", cap, ["M_Roche_Z3", "M_Sol_Grotte_Voie_Z3", "M_Cristal_Z3"])
    # A4 : aiguille qui se décroche de la voûte
    mb = rflib.stalactite(rng, 2.6, 0.55, 0)
    sub = rflib.crystal_cluster(rng, 5, 0.42, 1)
    mb.add(sub, matrix=Matrix.Translation((0, 0, 0.1)) @ Matrix.Rotation(math.pi, 4, "X"))
    piece("INT_A4_Aiguille", mb, ["M_Roche_Z4", "M_Cristal_Z4"], role="aiguille de la voûte : elle tremble, puis tombe")
    # A5 : cocon de cristal (coque sombre, lumière prisonnière au cœur) et rideau de cristal qui ferme la caverne
    coque = rflib.crystal_cluster(rng, 9, 1.05, 0)
    piece("INT_A5_Cocon_Coque", coque, ["M_Cristal_Coque"], role="cocon : la Force de Caléo l'ouvre quand la Lucioche est sonnée")
    heart = L.MeshBuilder()
    A.blob_sphere(heart, (0, 0, 0.75), 0.42, 0, rng, jitter=0.12, subdiv=2)
    piece("INT_A5_Cocon_Coeur", heart, ["M_Lumi_Miel"], role="la lumière volée à la Lucioche")
    curtain = L.MeshBuilder()
    x = -12.0
    while x < 12.0:
        h = rng.uniform(1.5, 2.7)
        curtain.add(rflib.crystal_cluster(rng, 5, h * 0.55, 0 if rng.random() < 0.55 else 1), matrix=rlib.place_matrix(x, rng.uniform(-0.35, 0.35), 0, rng.uniform(0, 6)))
        x += rng.uniform(0.75, 1.05)
    piece("INT_A5_Rideau", curtain, ["M_Cristal_Coque", "M_Cristal_Profond_Z5"], role="rideau de cristal : il se retire quand la Lucioche est libre")
    # A6 : évent de braise serti dans le tablier du pont
    vent = L.MeshBuilder()
    for i in range(9):
        a = math.tau * i / 9
        hex_column(vent, 0.92 * math.cos(a), 0.92 * math.sin(a), -0.3, 0.05 + 0.07 * (i % 2), 0.3, a, 0, 0)
    disc = [vent.vert((0.78 * math.cos(math.tau * i / 14), 0.78 * math.sin(math.tau * i / 14), 0.04)) for i in range(14)]
    vent.face(tuple(disc), 1)
    piece("INT_A6_Event", vent, ["M_Roche_Croute", "M_Lumi_Braise"], role="évent : la braise jaillit par à-coups")


REMOVED = ("INT_Z3_Predateur", "INT_Z3_TrajetPredateur", "INT_Z3_Alerte", "PATH_Z3_Predateur", "INT_Z1_Cristal_Orange", "INT_Z1_Cristal_Bleu",
           "INT_Z1_Cristal_Violet", "INT_Z1_Cristal_Vert", "COL_INT_Z1_Cristal_", "COL_INT_Z3_", "COL_INT_Z1_CristalRelais", "INT_Z1_CristalRelais",
           "INT_Z2_Stalactite_Accroche", "COL_INT_Z2_Stalactite")


def drop_old_pieces():
    """Retirés de cette copie seulement (toujours présents dans niveau_03_refonte.blend) : la larve translucide et les leurres colorés."""
    gone = []
    for ob in list(L.level_root().all_objects):
        if ob.name.startswith(REMOVED):
            gone.append(ob.name)
            bpy.data.objects.remove(ob, do_unlink=True)
    return len(gone)


def main():
    if not bpy.data.filepath.endswith(f"{PREFIX}.blend"):
        raise SystemExit(f"n3_aventure : à lancer sur la copie de travail {PREFIX}.blend")
    L.reset_tag(TAG)
    materials()
    report = {"retires": drop_old_pieces(), "faces_teintees": recolor_all()}
    ground = rflib.Hits([o for c in ("CAVE_FLOORS", "FINAL_AREA") for o in L.category(c).all_objects])
    report["reliefs"] = reliefs(ground)
    report["voie"] = trail(ground)
    report["dalles"] = flagstones(ground)
    frost_bridge()
    falls_and_embers()
    pieces()
    report["uv"] = rflib.box_uv([o for o in L.level_root().all_objects if o.type == "MESH"], cave=True)
    report["apres"] = rflib.stats(L.level_root())
    report["export"] = rflib.export_split(EXPORT_DIR, PREFIX)
    L.save()
    print("N3_AVENTURE", report)
    return report


RESULT = main()

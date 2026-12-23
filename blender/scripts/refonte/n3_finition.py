"""Finition de la map 3 (audit du 23 décembre 2026), sur niveau_03_aventure.blend. Relançable.

  - sols : la teinte passe d'une galerie à l'autre par bandes, au lieu de dents de scie triangle par triangle ;
  - flaques : contour organique, bord mouillé, eau et reflet, drapées sur le sol (c'étaient des aplats bleus) ;
  - anneaux de la finale : drapés sur le plateau (la moitié gauche était enfoncée sous le sol) ;
  - fleuve de braise : courant texturé, berges de basalte (il s'arrêtait net, au cordeau) ;
  - cascades : nappes bombées à filets blancs (c'étaient des blocs épais, pareils à des poutres).

Lancement : Blender -b levels/niveau_03_aventure.blend --python scripts/refonte/n3_finition.py
"""
import os
import re

HERE = os.path.dirname(os.path.abspath(__file__))
with open(os.path.join(HERE, "n3_aventure.py"), encoding="utf-8") as _f:      # mêmes outils, sans relancer l'aventure
    exec(compile(re.sub(r"\nRESULT = main\(\)\s*$", "\n", _f.read()), os.path.join(HERE, "n3_aventure.py"), "exec"))

import bmesh  # noqa: E402
from nappes import sheet  # noqa: E402

BANDS, FADE = 6, 4.8                              # bandes de fondu entre deux galeries, sur 4,8 m
BORDERS = {k: ZONES[k][0] for k in range(1, 7)}
FINAL = (0.0, 191.0)
PUDDLES = ((3.05, 3.1, 0.88), (6.05, -5.18, 0.89), (5.91, -8.6, 0.88), (5.39, 7.07, 0.91), (-6.55, 6.61, 0.9), (-2.51, 4.99, 1.21), (6.3, 34.6, 0.59),
           (-3.04, 34.56, 0.91), (-2.39, 24.84, 1.07), (-6.13, 26.41, 0.58), (-5.56, 29.3, 0.91), (3.31, 30.71, 0.86), (4.37, 69.66, 1.1),
           (-5.55, 73.7, 0.79), (3.12, 78.68, 0.86), (6.86, 133.72, 0.72), (6.36, 140.5, 1.01), (-8.24, 131.41, 1.1), (-5.18, 175.31, 0.77),
           (-2.38, 176.94, 0.57), (3.02, 176.22, 0.77))


def floors():
    return [o for c in ("CAVE_FLOORS", "FINAL_AREA") for o in L.category(c).all_objects if o.type == "MESH" and not o.name.startswith("COL_")]


def fade_name(y):
    """Matériau de sol à cette profondeur : une bande de fondu près d'une frontière, sinon None."""
    for k, border in BORDERS.items():
        t = (y - border) / FADE + 0.5
        if 0.0 <= t < 1.0:
            return f"M_Sol_Grotte_Fondu_Z{k}_{int(t * BANDS) + 1}"
    return None


def fade_floors():
    for k in BORDERS:
        for i in range(BANDS):
            rlib.ensure_material(f"M_Sol_Grotte_Fondu_Z{k}_{i + 1}", blend(ZONES[k][1], ZONES[k + 1][1], (i + 1) / (BANDS + 1)), rough=0.92)
    cuts, faces = 0, 0
    for ob in floors():
        if not any(m and m.name.startswith("M_Sol_Grotte") for m in ob.data.materials) or ob.name == "Z5_Dallage":
            continue
        mw = ob.matrix_world
        ys = [(mw @ v.co).y for v in ob.data.vertices]
        inv, bm = mw.inverted(), bmesh.new()
        bm.from_mesh(ob.data)
        for border in BORDERS.values():
            for i in range(BANDS + 1):
                y = border + FADE * (i / BANDS - 0.5)
                if not min(ys) < y < max(ys):
                    continue
                bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-4,
                                       plane_co=inv @ Vector((0, y, 0)), plane_no=(mw.to_3x3().transposed() @ Vector((0, 1, 0))).normalized())
                cuts += 1
        bm.to_mesh(ob.data)
        bm.free()

        def chooser(name, c, nrm):
            if not name.startswith("M_Sol_Grotte") or "_Voie_" in name:
                return None
            k = zone_of(c.y)
            return fade_name(c.y) or f"M_Sol_Grotte_Z{k}{'_Clair' if name.endswith('_Clair') else ''}"
        faces += recolor(ob, chooser)
    return cuts, faces


def ground_z(hits, x, y, fallback):
    h = hits.down(x, y, fallback + 2.0)
    return h[0].z if h and abs(h[0].z - fallback) < 0.6 else fallback


def replace_mesh(name, mb, mats, category, collider="none"):
    old = bpy.data.objects.get(name)
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    return L.mesh_object(name, mb, [L.M(m) for m in mats], C(category), props={"collider": collider})


def puddles(hits):
    """Trois couches : bord mouillé, eau, reflet en croissant. Le contour suit un cercle ondulé, étiré d'une flaque à l'autre."""
    for name, color, rough in (("M_Flaque_Bord", "#1E2740", 0.35), ("M_Flaque_Eau", "#31597A", 0.08), ("M_Flaque_Reflet", "#9CC4DC", 0.1)):
        rlib.ensure_material(name, color, rough=rough)
    for ob in list(L.level_root().all_objects):
        if re.match(r"REP_Z\d_Flaques", ob.name):
            bpy.data.objects.remove(ob, do_unlink=True)
    mb, sides = L.MeshBuilder(), 28
    for n, (x, y, size) in enumerate(PUDDLES):
        h = hits.down(x, y, 12.0)
        if not h:
            continue
        base, turn, stretch = h[0].z, n * 1.7, 1.15 + 0.3 * math.sin(n * 2.3)

        def outline(a):
            return size * (0.82 + 0.13 * math.sin(2 * a + n) + 0.09 * math.sin(3 * a + n * 2.1) + 0.04 * math.sin(5 * a + n * 0.7))

        def at(a, share, lift):
            u, v = math.cos(a) * outline(a) * share * stretch, math.sin(a) * outline(a) * share / stretch
            px, py = x + u * math.cos(turn) - v * math.sin(turn), y + u * math.sin(turn) + v * math.cos(turn)
            return mb.vert((px, py, ground_z(hits, px, py, base) + lift))
        for mat, shares, lift in ((0, (1.16, 0.95), 0.02), (1, (1.0, 0.5), 0.032)):
            rings = [[at(math.tau * k / sides, s, lift) for k in range(sides)] for s in shares]
            for k in range(sides):
                j = (k + 1) % sides
                mb.face((rings[0][k], rings[0][j], rings[1][j], rings[1][k]), mat)
            if mat == 1:
                mb.face(tuple(rings[1]), mat)
        arc = [2.0 - turn + 1.15 * i / 9 for i in range(10)]                             # reflet : fin croissant du côté du fond
        outer = [at(a, 0.8, 0.044) for a in arc]
        inner = [at(a, 0.8 - 0.13 * math.sin(math.pi * i / 9), 0.044) for i, a in enumerate(arc)]
        for i in range(9):
            mb.face((outer[i], outer[i + 1], inner[i + 1], inner[i]), 2)
    replace_mesh("REP_Flaques", mb, ["M_Flaque_Bord", "M_Flaque_Eau", "M_Flaque_Reflet"], "ENVIRONMENT")
    return len(PUDDLES)


def final_rings(hits):
    """Les deux anneaux de lune de la finale, d'un seul tenant et posés sur le plateau."""
    ob = bpy.data.objects["Z5_Dallage"]
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    rune = {i for i, m in enumerate(ob.data.materials) if m and m.name == "M_Rune"}
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in rune], context="FACES")
    bm.to_mesh(ob.data)
    bm.free()
    mb, sides = L.MeshBuilder(), 120
    for r0, r1 in ((2.65, 2.95), (9.65, 9.95)):
        rings = []
        for r in (r0, r1):
            row = []
            for k in range(sides):
                a = math.tau * k / sides
                x, y = FINAL[0] + r * math.cos(a), FINAL[1] + r * math.sin(a)
                row.append(mb.vert((x, y, ground_z(hits, x, y, 4.03) + 0.035)))
            rings.append(row)
        for k in range(sides):
            j = (k + 1) % sides
            mb.face((rings[0][k], rings[1][k], rings[1][j], rings[0][j]), 0)
    replace_mesh("FIN_Anneaux", mb, ["M_Rune"], "ENVIRONMENT")


# lèvre de chaque chute : (x, y0, y1, sens de sortie en x, hauteur)
FALLS = {"AVN_Cascade_01": (-11.0, 58.5, 63.5, 1, 1.6), "AVN_Cascade_02": (11.0, 60.0, 65.0, -1, 2.2),
         "AVN_Cascade_03": (-10.5, 88.0, 92.0, 1, 4.0), "AVN_Cascade_04": (12.0, 100.0, 104.0, -1, 4.6),
         "ENV_Cascade_01": (-15.6, 27.8, 33.2, 1, 9.0), "ENV_Cascade_02": (16.1, 93.8, 99.2, -1, 12.0),
         "ENV_Cascade_03": (-14.6, 184.8, 190.2, 1, 11.0), "ENV_Cascade_04": (14.5, 191.8, 197.2, -1, 10.0)}


def falls():
    rlib.ensure_material("M_Nappe_Gouffre", "#6FC0D0", rough=0.4)
    rlib.ensure_material("M_Nappe_Gouffre_Filets", "#E8FBFF", rough=0.4)
    for n, (name, (x, y0, y1, d, top)) in enumerate(FALLS.items()):
        mb, half = L.MeshBuilder(), (y1 - y0) / 2
        path = [(x + d * out, (y0 + y1) / 2, z) for out, z in ((-1.4, top + 0.1), (-0.3, top + 0.12), (0.5, top - 0.15), (1.1, top - 1.6), (1.5, top - 6.0),
                                                              (1.8, (top + B.Z_ABYSS) / 2), (2.0, B.Z_ABYSS))]
        sheet(mb, path, (0, 1, 0), half, half * 1.25, 3.0 + n * 2.7, volume=0.6, strands=11)
        ob = replace_mesh(name, mb, ["M_Nappe_Gouffre", "M_Nappe_Gouffre_Filets"], "WATERFALLS")
        ob.data.polygons.foreach_set("use_smooth", [True] * len(ob.data.polygons))
    return len(FALLS)


def ember_river():
    river = bpy.data.objects["AVN_Fleuve_Braise"]
    rlib.ensure_material("M_Lumi_Fleuve", "#FF5A22", rough=0.6)              # à part : les trous du pont gardent M_Lumi_Braise, qu'ils éteignent
    recolor(river, lambda name, c, nrm: "M_Lumi_Fleuve")
    me = river.data
    uv = me.uv_layers.get("UVMap") or me.uv_layers.new(name="UVMap")
    for loop in me.loops:
        p = river.matrix_world @ me.vertices[loop.vertex_index].co
        uv.data[loop.index].uv = (p.x / 8.0, p.y / 8.0)                      # 8 m par motif
    rng, mb = rlib.rnd(1212), L.MeshBuilder()
    for edge, inward in ((148.6, 1), (165.4, -1)):
        x = -35.0
        while x < 35.0:
            r = rng.uniform(1.0, 2.0)
            for row, chance in ((0.0, 1.0), (1.9, 0.45)):                     # une ligne continue, puis quelques avancées dans le courant
                if rng.random() < chance:
                    hex_column(mb, x + rng.uniform(-0.3, 0.3), edge + inward * (row + rng.uniform(-0.4, 0.7)), -12.0, -7.5 + rng.uniform(0.35, 1.9 - row * 0.5),
                               r, rng.uniform(0, 1), 0, 0, rng.uniform(-0.06, 0.06))
            x += r * 1.45
    replace_mesh("AVN_Fleuve_Berges", mb, ["M_Roche_Croute"], "ENVIRONMENT")
    rflib.box_uv([bpy.data.objects["AVN_Fleuve_Berges"]], cave=True)


def smooth_trail(hits):
    """La voie claire d'un seul trait : les segments se chevauchaient à chaque virage (encoches au bord) ; bouts arrondis aux gouffres."""
    for ob in list(L.level_root().all_objects):
        if ob.name.startswith("AVN_Trace_Z"):
            bpy.data.objects.remove(ob, do_unlink=True)
    raw, step = [Vector(p) for p in B.MAIN_PATH], 0.6
    line = [a.lerp(b, i / n) for a, b in zip(raw, raw[1:]) for n in (max(1, round((b - a).length / step)),) for i in range(n)] + [raw[-1]]
    soft = [sum((line[min(max(i + d, 0), len(line) - 1)] for d in range(-3, 4)), Vector()) / 7 for i in range(len(line))]
    rows = []
    for i, p in enumerate(soft):
        h = hits.down(p.x, p.y, p.z + 1.5)
        gap = any(y0 - 0.35 < p.y < y1 + 0.35 for y0, y1 in B.CHASMS.values())
        rows.append(None if gap or zone_of(p.y) == 4 or not h or abs(h[0].z - p.z) > 0.5 else h[0].z)
    mbs = {}
    previous = None
    for i, z in enumerate(rows):
        if z is None:
            previous = None
            continue
        p = soft[i]
        d = soft[min(i + 1, len(soft) - 1)] - soft[max(i - 1, 0)]
        side = Vector((d.y, -d.x, 0)).normalized()
        near_end = min((abs(k - i) for k in range(max(0, i - 3), min(len(rows), i + 4)) if rows[k] is None), default=4)
        round_off = (0.0, 0.72, 0.9, 0.98, 1.0)[min(near_end, 4)]
        w = [(1.15 + 0.3 * noise.noise(Vector((s * 9.0, p.y * 0.35, 3.0)))) * round_off for s in (-1, 1)]
        ring = []
        for o in (-w[0], -w[0] * 0.5, 0.0, w[1] * 0.5, w[1]):
            q = p + side * o
            ring.append(Vector((q.x, q.y, ground_z(hits, q.x, q.y, z) + 0.022)))
        if previous:
            mb = mbs.setdefault(zone_of(p.y), L.MeshBuilder())
            u, v = [mb.vert(q) for q in previous], [mb.vert(q) for q in ring]
            for j in range(4):
                mb.face((u[j], u[j + 1], v[j + 1], v[j]), 0)
        previous = ring
    for k, mb in mbs.items():
        replace_mesh(f"AVN_Trace_Z{k}", mb, [f"M_Sol_Grotte_Voie_Z{k}"], "ENVIRONMENT")
    rflib.box_uv([bpy.data.objects[f"AVN_Trace_Z{k}"] for k in mbs], cave=True)
    return sorted(mbs)


def heart_sides():
    """Cœur de la finale : chaque facette porte le nom du socle qu'elle regarde ; Unity l'allume à la couleur du rai qui arrive de là."""
    ob = bpy.data.objects["INT_Z5_Coeur"]
    socles = {k: bpy.data.objects[f"INT_Z5_Socle_{k}"].matrix_world.translation for k in POWER}
    centre = ob.matrix_world.translation
    for k in POWER:
        rlib.ensure_material(f"M_Source_Eteinte_{k}", "#8C8A96", rough=0.3).diffuse_color = L.M("M_Source_Eteinte").diffuse_color

    def side(name, c, nrm):
        if not name.startswith("M_Source_Eteinte"):
            return None
        flat = Vector((c.x - centre.x, c.y - centre.y, 0)) * 0.5 + Vector((nrm.x, nrm.y, 0))
        return "M_Source_Eteinte_" + max(POWER, key=lambda k: flat.dot((socles[k] - centre).normalized()))
    return recolor(ob, side)


def bridge_facets():
    """Tablier du pont de givre : des plaques de glace de deux teintes et quelques veines claires, au lieu d'un rectangle uni."""
    for name, color, rough in (("M_Pont_Givre_Plaque", "#6FAFD6", 0.12), ("M_Pont_Givre_Veine", "#E6F7FF", 0.2)):
        rlib.ensure_material(name, color, rough=rough)
    ob = bpy.data.objects["INT_Z1_PontCristal"]
    me, rng = ob.data, rlib.rnd(515)
    deck = [p for p in me.polygons if p.normal.z > 0.9 and p.area > 10.0]
    if not deck:                                                               # déjà taillé
        return 0
    corners = [me.vertices[i].co.copy() for i in deck[0].vertices]
    x0, x1, y0, y1 = (f(c[i] for c in corners) for i in (0, 1) for f in (min, max))
    z, nx, ny = corners[0].z, 4, 9
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[deck[0].index]], context="FACES_ONLY")
    slots = {}
    for name in ("M_Pont_Givre", "M_Pont_Givre_Plaque", "M_Pont_Givre_Veine"):
        if name not in me.materials:
            me.materials.append(L.M(name))
        slots[name] = me.materials.find(name)

    def corner(i, j):
        inside_x, inside_y = 0 < i < nx, 0 < j < ny
        return bm.verts.new((x0 + (x1 - x0) * i / nx + (rng.uniform(-0.28, 0.28) if inside_x else 0.0),
                             y0 + (y1 - y0) * j / ny + (rng.uniform(-0.3, 0.3) if inside_y else 0.0),
                             z + (rng.uniform(-0.035, 0.035) if inside_x and inside_y else 0.0)))
    grid = [[corner(i, j) for i in range(nx + 1)] for j in range(ny + 1)]
    seams = []
    for j in range(ny):
        for i in range(nx):
            a, b, c, d = grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]
            first = rng.random() < 0.5
            for tri in (((a, b, c), (a, c, d)) if first else ((a, b, d), (b, c, d))):
                face = bm.faces.new(tri)
                face.material_index = slots["M_Pont_Givre_Plaque" if rng.random() < 0.42 else "M_Pont_Givre"]
            if rng.random() < 0.38:
                seams.append((a, c) if first else (b, d))
    for a, b in seams:                                                          # veines : un trait effilé le long d'une arête
        p, q = a.co.copy(), b.co.copy()
        side = (q - p).cross(Vector((0, 0, 1))).normalized() * rng.uniform(0.018, 0.035)
        lift = Vector((0, 0, 0.012))
        mid = (p + q) / 2 + lift
        face = bm.faces.new([bm.verts.new(v) for v in (p + lift, mid + side, q + lift, mid - side)])
        face.material_index = slots["M_Pont_Givre_Veine"]
        face.normal_update()
        if face.normal.z < 0:
            face.normal_flip()
    bm.to_mesh(me)
    bm.free()
    return len(seams)


def finition():
    if not bpy.data.filepath.endswith(f"{PREFIX}.blend"):
        raise SystemExit(f"n3_finition : à lancer sur {PREFIX}.blend")
    report = {"fondu": fade_floors()}
    hits = rflib.Hits(floors())
    report["flaques"] = puddles(hits)
    final_rings(hits)
    report["voie"] = smooth_trail(hits)
    report["cascades"] = falls()
    ember_river()
    report["coeur"], report["pont"] = heart_sides(), bridge_facets()
    report["export"] = rflib.export_split(EXPORT_DIR, PREFIX)
    L.save()
    print("N3_FINITION", report)


finition()

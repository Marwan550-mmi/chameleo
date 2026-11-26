"""Étape 03 (niveau 4) — personnages provisoires, spawns, caméras, collisions, vérification,
exports FBX (Unity) et rendus. RENDUS = liste des numéros de rendus à produire (par défaut : aucun)."""
import importlib
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l4base  # noqa: E402

importlib.reload(l4base)
B = l4base
L, MT, A, P = B.L, B.MT, B.A, B.P
bpy, Vector = B.bpy, B.Vector
import bmesh  # noqa: E402

TAG = "FIN"
CHARS = (("PLAYER_01", "Orange", "Caléo", "Force"), ("PLAYER_02", "Bleu", "Caléa", "Anticiper le danger"),
         ("BOT_01", "Vert", "Caléon", "Bouclier"), ("BOT_02", "Violet", "Caléane", "Révéler les solutions"))
SHOTS = {  # numéro : (fichier, position, cible, focale, ortho)
    1: ("01_vue_generale.png", (95, -70, 100), (0, 100, 30), 28, None),
    2: ("02_vue_plongeante.png", (0, -75, 125), (0, 95, 30), 30, None),
    3: ("03_vue_dessus.png", (0, 95, 300), (0, 95, 0), 0, 300),
    4: ("04_salle1_feuilles_couleurs.png", (14, -8, 44), (-3, 21, 30.5), 32, None),
    5: ("05_salle2_cime_en_cime.png", (24, 44, 42), (0, 58, 37), 30, None),
    6: ("06_salle3_rodeur_des_nuages.png", (30, 62, 50), (8, 79, 38), 30, None),
    7: ("07_salle4_pont_dans_le_vent.png", (26, 116, 47), (3, 131, 40), 30, None),
    8: ("08_finale_couleurs.png", (20, 160, 60), (0, 190, 54), 30, None),
}
REVEAL = ("M_Feuille_Sure_Orange", "M_Feuille_Sure_Bleu", "M_Feuille_Sure_Vert", "M_Feuille_Sure_Violet",
          "M_Ancrage_Revele", "M_Trajet_Rapace", "M_Alerte")


def characters_and_spawns():
    ground = L.Ground([L.category(c) for c in B.WALKABLE_CATS])
    sp, ch = L.tagged("PLAYER_SPAWNS", TAG), L.tagged("TEMPORARY_CHARACTERS", TAG)
    for group, pts in B.SPAWNS.items():
        for i, (x, y) in enumerate(pts):
            z = ground.z(x, y, 30.0)
            L.empty(f"{group}_{i + 1:02d}", sp, (x, y, z), display="ARROWS", size=0.8,
                    props={"role": "point d'apparition" if group == "SPAWN" else f"checkpoint {group[-2:]}", "emplacement": i + 1})
    for (name, color, who, power), (x, y) in zip(CHARS, B.SPAWNS["SPAWN"]):
        z = ground.z(x, y, 30.0)
        L.mesh_object(name, P.capsule_builder(B.CHAR_RADIUS, B.CHAR_HEIGHT).translate((x, y, z)),
                      [L.M(f"M_Perso_{color}"), L.M("M_Blanc")], ch, (x, y, z),
                      props={"role": "personnage provisoire (capsule)", "personnage": who, "couleur": color, "pouvoir": power, "collider": "capsule"})


def cameras():
    c = L.tagged("CAMERA", TAG)
    ox, oy, oz = B.CAM_OFFSET
    pts = [(x + ox, y + oy, z + oz) for x, y, z in B.MAIN_PATH]
    curve = bpy.data.curves.new("PATH_Camera", "CURVE")
    curve.dimensions, curve.use_path, curve.path_duration = "3D", True, 720
    spl = curve.splines.new("POLY")
    spl.points.add(len(pts) - 1)
    for q, p in zip(spl.points, pts):
        q.co = (*p, 1.0)
    rail = L.new_object("PATH_Camera", curve, c, (0, 0, 0), props={"role": "rail de la caméra de jeu"})
    rail.hide_render = True
    pitch = math.degrees(math.atan2(oz, -oy))
    cam = L.camera("CAM_Gameplay", c, (0, 0, 0), (0, 1, 0), lens=B.CAM_LENS,
                   props={"role": "caméra de jeu plongeante qui suit le groupe", "plongee_deg": round(pitch, 1)})
    cam.rotation_euler = (math.radians(90 - pitch), 0, 0)
    con = cam.constraints.new("FOLLOW_PATH")
    con.target, con.use_fixed_location, con.use_curve_follow = rail, True, False
    prefs = bpy.context.preferences.edit
    old = prefs.keyframe_new_interpolation_type
    prefs.keyframe_new_interpolation_type = "LINEAR"
    for f, v in ((1, 0.0), (720, 1.0)):
        con.offset_factor = v
        con.keyframe_insert("offset_factor", frame=f)
    prefs.keyframe_new_interpolation_type = old
    for n, (fname, eye, aim, lens, ortho) in SHOTS.items():
        name = "CAM_Presentation" if n == 1 else f"CAM_Rendu_{n:02d}"
        cam2 = L.camera(name, c, eye, aim, lens=lens or 35, ortho_scale=ortho, props={"role": fname})
        if ortho:
            cam2.rotation_euler = (0, 0, math.radians(90))
    bpy.context.scene.camera = cam


def collisions():
    c = L.tagged("COLLISIONS", TAG)
    bpy.context.view_layer.update()
    merged = L.MeshBuilder()
    for ob in list(L.level_root().all_objects):
        if ob.type != "MESH" or ob.name.startswith("COL_") or ob.get("collider", "none") in ("none", "trigger", "capsule"):
            continue
        bm = bmesh.new()
        if ob.get("walkable") == 1 or ob.get("collider") == "mesh":
            bm.from_mesh(ob.data)
            bm.transform(ob.matrix_world)
            bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(5), verts=bm.verts[:], edges=bm.edges[:])
            bmesh.ops.triangulate(bm, faces=bm.faces[:])
        else:
            for v in ob.data.vertices:
                bm.verts.new(ob.matrix_world @ v.co)
            res = bmesh.ops.convex_hull(bm, input=bm.verts)
            bmesh.ops.delete(bm, geom=[g for g in dict.fromkeys(res["geom_interior"] + res["geom_unused"]) if isinstance(g, bmesh.types.BMVert)], context="VERTS")
        bm.verts.index_update()
        mb = L.MeshBuilder()
        for v in bm.verts:
            mb.vert(v.co)
        for f in bm.faces:
            mb.face([v.index for v in f.verts])
        bm.free()
        if ob.name.startswith("INT_") or ob.get("walkable") == 1:
            col = L.mesh_object(f"COL_{ob.name}", mb, [], c, (0, 0, 0), props={"collider": "mesh"})
            col.display_type, col.hide_render = "WIRE", True
        else:
            merged.add(mb)
    col = L.mesh_object("COL_Decor", merged, [], c, (0, 0, 0), props={"collider": "mesh"})
    col.display_type, col.hide_render = "WIRE", True


def verify():
    obs = list(L.level_root().all_objects)
    ground = L.Ground([L.category(c) for c in B.WALKABLE_CATS])
    narrow = []
    for a, b in zip(B.MAIN_PATH, B.MAIN_PATH[1:]):
        A_, B_ = Vector(a), Vector(b)
        d = Vector((B_.x - A_.x, B_.y - A_.y, 0))
        if d.length < 1e-3:
            continue
        side = Vector((-d.y, d.x, 0)).normalized()
        p = A_.lerp(B_, 0.5)
        zc = ground.z(p.x, p.y)
        if zc is None or abs(zc - p.z) > 0.8:
            continue
        if not all((lambda q: (lambda z: z is not None and abs(z - zc) < 0.7)(ground.z(q.x, q.y)))(p + side * s * 1.5) for s in (-1, 1)):
            narrow.append((round(p.x, 1), round(p.y, 1)))
    return {"objets": len(obs), "suffixes": [o.name for o in obs if o.name[-4:-3] == "." and o.name[-3:].isdigit()][:5],
            "echelles": [o.name for o in obs if any(abs(s - 1) > 1e-4 for s in o.scale)][:5],
            "spawns": sum(1 for o in obs if o.name.startswith("SPAWN")), "chemins_etroits": narrow,
            "triangles": sum(len(o.data.polygons) for o in obs if o.type == "MESH" and not o.hide_render)}


def export():
    os.makedirs(L.EXPORT_DIR, exist_ok=True)
    excluded = set(L.category("TEMPORARY_CHARACTERS").all_objects) | set(L.category("CAMERA").all_objects)
    inter = ("INT_", "TRIGGER_", "PATH_", "SPAWN_", "PLACEHOLDER_")

    def kind(ob):
        o = ob
        while o is not None:
            if o.name.startswith(inter):
                return "interactive"
            o = o.parent
        return "collisions" if ob.name.startswith("COL_") else "environment"
    sets = {"environment": [], "interactive": [], "collisions": []}
    for ob in L.level_root().all_objects:
        if ob not in excluded and ob.type in ("MESH", "EMPTY", "LIGHT"):
            k = kind(ob)
            if not (k == "interactive" and ob.type == "LIGHT"):
                sets[k].append(ob)
    report = {}
    vl = bpy.context.view_layer
    for name, objects in sets.items():
        tmp = bpy.data.collections.new(f"__EXPORT_{name}")
        bpy.context.scene.collection.children.link(tmp)
        prev = vl.active_layer_collection
        try:
            for ob in objects:
                tmp.objects.link(ob)
            vl.active_layer_collection = vl.layer_collection.children[tmp.name]
            path = os.path.join(L.EXPORT_DIR, f"niveau_04_{name}.fbx")
            bpy.ops.export_scene.fbx(filepath=path, use_active_collection=True, use_visible=False, global_scale=1.0,
                                     apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                                     bake_space_transform=True, object_types={"MESH", "EMPTY", "LIGHT"}, use_mesh_modifiers=True,
                                     mesh_smooth_type="FACE", use_custom_props=True, add_leaf_bones=False, bake_anim=False,
                                     path_mode="RELATIVE")
            report[name] = (len(objects), round(os.path.getsize(path) / 1e6, 2))
        finally:
            vl.active_layer_collection = prev
            bpy.data.collections.remove(tmp)
    return report


def renders(numbers):
    sc = bpy.context.scene
    prev = sc.camera
    for name in REVEAL:
        MT.set_revealed(L.M(name), True)
    src = bpy.data.objects.get("INT_Z5_Source")
    if src:
        src.data.materials[0] = L.M("M_Source_Coloree")
    try:
        for n in numbers:
            cam = bpy.data.objects["CAM_Presentation" if n == 1 else f"CAM_Rendu_{n:02d}"]
            L.render_still(os.path.join(L.RENDER_DIR, SHOTS[n][0]), cam, (1920, 1080), 48)
    finally:
        for name in REVEAL:
            MT.set_revealed(L.M(name), False)
        if src:
            src.data.materials[0] = L.M("M_Source_Eteinte")
        sc.camera = prev
    return len(numbers)


def main(numbers):
    if numbers:
        n = renders(numbers)
        L.save()
        return {"rendus": n}
    L.reset_tag(TAG)
    characters_and_spawns()
    cameras()
    collisions()
    report = verify()
    report["fbx"] = export()
    L.save()
    return report


RESULT = main(globals().get("RENDUS", []))

"""Étape 03 (niveau 3) — personnages provisoires, spawns, caméras, collisions, vérification,
exports FBX (Unity) et rendus. RENDUS = liste des numéros de rendus à produire (par défaut : aucun)."""
import importlib
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import l3base  # noqa: E402

importlib.reload(l3base)
B = l3base
L, MT, A, P = B.L, B.MT, B.A, B.P
bpy, Vector = B.bpy, B.Vector
import bmesh  # noqa: E402

TAG = "FIN"
CHARS = (("PLAYER_01", "Orange", "Caléo", "Force"), ("PLAYER_02", "Bleu", "Caléa", "Anticiper le danger"),
         ("BOT_01", "Vert", "Caléon", "Bouclier"), ("BOT_02", "Violet", "Caléane", "Révéler les solutions"))
SHOTS = {  # numéro : (fichier, position, cible, focale, ortho)
    1: ("01_vue_generale.png", (58, -32, 72), (0, 92, 0), 26, None),
    2: ("02_vue_plongeante.png", (42, 36, 62), (0, 100, 2), 28, None),
    3: ("03_vue_dessus.png", (0, 92, 300), (0, 92, 0), 0, 255),
    4: ("04_salle1_cristaux_de_couleur.png", (15, -7, 16), (0, 16, 0), 30, None),
    5: ("05_salle2_gouffre_stalactite.png", (17, 46, 17), (0, 66, 3), 30, None),
    6: ("06_salle3_chose_dans_le_noir.png", (0, 99, 22), (0, 130, 4), 28, None),
    7: ("07_salle4_pont_vivant.png", (17, 139, 20), (0, 158, 3), 30, None),
    8: ("08_finale_fusion_de_lumiere.png", (0, 167, 22), (0, 191, 5), 30, None),
}
REVEAL = ("M_Cristal_Sur_Violet", "M_Trajet_Predateur", "M_Alerte", "M_Levier_Revele") + tuple(
    f"M_Cristal_Eteint_{c}" for c in ("Orange", "Bleu", "Vert", "Violet"))


def clear_camera_corridor():
    """Retire la petite végétation qui masquerait un personnage (voir qa/camera_clear.py) ; les houppiers s'estompent."""
    qa = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "qa")
    if qa not in sys.path:
        sys.path.insert(0, qa)
    import camera_clear
    importlib.reload(camera_clear)
    wp = os.path.join(L.EXPORT_DIR, f"{PREFIX}_points_de_passage.json")
    return camera_clear.clear(L.level_root(), camera_clear.gameplay_points(B.MAIN_PATH, wp), B.CAM_OFFSET,
                              offset_for=lambda p: B.cam_offset(p.y))


# Reprise de décembre 2026 : export vers un autre dossier et un autre préfixe (copie de travail), sans toucher aux
# exports d'origine. Par défaut, comportement inchangé.
PREFIX = globals().get("EXPORT_PREFIX", "niveau_03")
if globals().get("EXPORT_DIR"):
    L.EXPORT_DIR = globals()["EXPORT_DIR"]

SPAWN_LEVEL = B.SPAWN_LEVEL


def foot_z(ground, x, y, level):
    """Sol sous l'empreinte d'une capsule, cherché juste au-dessus du plancher attendu (pas sur une haute branche)."""
    hits = [ground.hit(x + dx, y + dy, level + 1.5) for dx, dy in ((0, 0), (0.18, 0), (-0.18, 0), (0, 0.18), (0, -0.18))]
    zs = [h[0].z for h in hits if h is not None and h[0].z > level - 1.5]
    if not zs:
        raise ValueError(f"aucun sol sous le point d'apparition ({x}, {y})")
    return max(zs)


def characters_and_spawns():
    ground = L.Ground([L.category(c) for c in B.WALKABLE_CATS])
    sp, ch = L.tagged("PLAYER_SPAWNS", TAG), L.tagged("TEMPORARY_CHARACTERS", TAG)
    for group, pts in B.SPAWNS.items():
        for i, (x, y) in enumerate(pts):
            z = foot_z(ground, x, y, SPAWN_LEVEL[group])
            L.empty(f"{group}_{i + 1:02d}", sp, (x, y, z), display="ARROWS", size=0.8,
                    props={"role": "point d'apparition" if group == "SPAWN" else f"checkpoint {group[-2:]}", "emplacement": i + 1})
    for (name, color, who, power), (x, y) in zip(CHARS, B.SPAWNS["SPAWN"]):
        z = foot_z(ground, x, y, SPAWN_LEVEL["SPAWN"])
        L.mesh_object(name, P.capsule_builder(B.CHAR_RADIUS, B.CHAR_HEIGHT).translate((x, y, z)),
                      [L.M(f"M_Perso_{color}"), L.M("M_Blanc")], ch, (x, y, z),
                      props={"role": "personnage provisoire (capsule)", "personnage": who, "couleur": color, "pouvoir": power, "collider": "capsule"})


def cameras():
    c = L.tagged("CAMERA", TAG)
    def follow(ob, rail):
        con = ob.constraints.new("FOLLOW_PATH")
        con.target, con.use_fixed_location, con.use_curve_follow = rail, True, False
        for f, v in ((1, 0.0), (720, 1.0)):
            con.offset_factor = v
            con.keyframe_insert("offset_factor", frame=f)

    def poly_curve(name, pts, role):
        curve = bpy.data.curves.new(name, "CURVE")
        curve.dimensions, curve.use_path, curve.path_duration = "3D", True, 720
        spl = curve.splines.new("POLY")
        spl.points.add(len(pts) - 1)
        for q, p in zip(spl.points, pts):
            q.co = (*p, 1.0)
        ob = L.new_object(name, curve, c, (0, 0, 0), props={"role": role})
        ob.hide_render = True
        return ob

    eye_pts = [tuple(Vector(p) + Vector(B.cam_offset(p[1]))) for p in B.MAIN_PATH]
    rail = poly_curve("PATH_Camera", eye_pts, "rail de la caméra de jeu (décalage propre à chaque salle, voir l3base.cam_offset)")
    aim = poly_curve("PATH_Camera_Cible", [(x, y, z + 0.5) for x, y, z in B.MAIN_PATH], "tracé visé par la caméra (le groupe)")
    target = L.empty("CAM_Cible", c, B.MAIN_PATH[0], display="SPHERE", size=0.4, props={"role": "cible de la caméra de jeu"})
    cam = L.camera("CAM_Gameplay", c, (0, 0, 0), (0, 1, 0), lens=B.CAM_LENS,
                   props={"role": "caméra de jeu plongeante qui suit le groupe ; décalage par salle (CAM_ZONES)"})
    prefs = bpy.context.preferences.edit
    old = prefs.keyframe_new_interpolation_type
    prefs.keyframe_new_interpolation_type = "LINEAR"
    follow(cam, rail)
    follow(target, aim)
    prefs.keyframe_new_interpolation_type = old
    track = cam.constraints.new("TRACK_TO")
    track.target, track.track_axis, track.up_axis = target, "TRACK_NEGATIVE_Z", "UP_Y"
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
            path = os.path.join(L.EXPORT_DIR, f"{PREFIX}_{name}.fbx")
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
    src = bpy.data.objects.get("INT_Z5_Coeur")
    if src:
        src.data.materials[1] = L.M("M_Source_Coloree")
    faded = [o for o in L.level_root().all_objects if o.get("camera_fade") and not o.hide_render]
    try:
        for n in numbers:
            cam = bpy.data.objects["CAM_Presentation" if n == 1 else f"CAM_Rendu_{n:02d}"]
            for o in faded:   # vues de jeu (plongeante, dessus) : feuillages estompés comme par la caméra de jeu
                o.hide_render = n in (2, 3)
            L.render_still(os.path.join(L.RENDER_DIR, SHOTS[n][0]), cam, (1920, 1080), 48)
    finally:
        for o in faded:
            o.hide_render = False
        for name in REVEAL:
            MT.set_revealed(L.M(name), False)
        if src:
            src.data.materials[1] = L.M("M_Source_Eteinte")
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
    bpy.context.scene["camera_vegetation_retiree"] = ", ".join(clear_camera_corridor())
    collisions()
    report = verify()
    report["fbx"] = export()
    L.save()
    return report


RESULT = main(globals().get("RENDUS", []))

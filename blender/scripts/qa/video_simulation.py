"""Rend en images PNG la simulation coopérative d'un niveau (collection QA_SIMULATION), vue par la caméra de groupe.

Usage (Blender en arrière-plan, le fichier du niveau n'est jamais enregistré) :
    Blender -b niveau_0X.blend --python video_simulation.py -- NIVEAU PAS ECHANTILLONS DOSSIER [DEBUT FIN]

La caméra suit le centre du groupe avec le décalage de salle du scénario (CAM_OFFSETS) et recule pour garder
les quatre personnages dans le cadre sûr, comme dans la vérification caméra de simlib. Les objets marqués
« camera_fade » sont masqués seulement aux images où ils passent devant un personnage, pour simuler le fondu
prévu en jeu. Les trajets et marqueurs d'échec de la simulation restent cachés.
"""
import importlib
import os
import sys

import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import simlib  # noqa: E402

CAPSULES = ("PLAYER_01", "PLAYER_02", "BOT_01", "BOT_02")   # même ordre que simlib.CHARS (scénarios 1 à 4)
ABSOLUTE_TOLERANCE = 0.5  # m : écart toléré entre le départ simulé et la capsule source
JPEG_QUALITY = 92
SAMPLE_EVERY = 4          # images entre deux calculs de cadrage
SMOOTH_HALF = 6           # demi-fenêtre de lissage (en échantillons) ≈ 1 s
ZOOM_STEP = 0.1
SHADOW_SCALE = 0.25       # ombres allégées pour un rendu rapide
BAKE_MARGIN = 120
REMAP_OLD = 900           # valeur maximale admise par Blender pour frame_map_old         # images calculées de part et d'autre d'un segment rendu à part


def args():
    argv = sys.argv[sys.argv.index("--") + 1:]
    level, step, samples, out = int(argv[0]), int(argv[1]), int(argv[2]), argv[3]
    span = (int(argv[4]), int(argv[5])) if len(argv) > 5 else None
    return level, step, samples, out, span


def sim_objects():
    return [bpy.data.objects[f"SIM_{name}"] for name, _c in simlib.CHARS]


def room_at(frame, markers):
    room = "Z1"
    for f, name in markers:
        if f <= frame:
            room = name[:2]
    return room


def centers(obs, frame):
    """Centre visuel de chaque personnage à l'image donnée (évaluation de la scène)."""
    scene = bpy.context.scene
    if scene.frame_current != frame:
        scene.frame_set(frame)
    return [ob.matrix_world @ (sum((Vector(c) for c in ob.bound_box), Vector()) / 8) for ob in obs]


def frame_target(scene, cam, pos, offset):
    lo = Vector([min(p[i] for p in pos) for i in range(3)])
    hi = Vector([max(p[i] for p in pos) for i in range(3)])
    c = (lo + hi) / 2
    rot = (-offset).to_track_quat("-Z", "Y").to_matrix().to_4x4()
    k = 1.0
    while k <= simlib.CAM_ZOOM_MAX + 1e-6:
        cam.matrix_world = Matrix.Translation(c + offset * k) @ rot
        qs = [world_to_camera_view(scene, cam, p + Vector((0, 0, 0.5))) for p in pos]
        if all(simlib.SAFE_FRAME <= q.x <= 1 - simlib.SAFE_FRAME and simlib.SAFE_FRAME <= q.y <= 1 - simlib.SAFE_FRAME for q in qs):
            break
        k += ZOOM_STEP
    return c, min(k, simlib.CAM_ZOOM_MAX)


def smooth(values, half):
    out = []
    for i in range(len(values)):
        win = values[max(0, i - half): i + half + 1]
        total = win[0].copy() if isinstance(win[0], Vector) else win[0]
        for v in win[1:]:
            total = total + v
        out.append(total / len(win))
    return out


def fade_candidates():
    """Objets qui s'effacent devant la caméra en jeu : « camera_fade » et nuages (la caméra peut les traverser)."""
    clouds = {ob for c in bpy.data.collections if c.name.upper().endswith("CLOUDS") for ob in c.all_objects}
    return [ob for ob in list(bpy.data.objects) if ob.get("camera_fade") or ob in clouds]


def fade_trees(depsgraph):
    trees = []
    for ob in fade_candidates():
        if ob.type == "MESH" and not ob.hide_render:
            ev = ob.evaluated_get(depsgraph)
            trees.append((ob, BVHTree.FromObject(ev, depsgraph), ob.matrix_world.inverted()))
    return trees


def occluding(trees, eye, pos):
    hidden = set()
    for ob, tree, inv in trees:
        for p in pos:
            a, b = inv @ eye, inv @ (p + Vector((0, 0, 0.3)))
            d = b - a
            hit = tree.ray_cast(a, d.normalized(), d.length - 0.3)
            if hit[0] is not None:
                hidden.add(ob)
                break
    return hidden


def bake_camera(scene, level_mod, markers, span):
    data = bpy.data.cameras.new("VIDEO_CAM_Groupe")
    data.lens, data.sensor_fit, data.clip_end = simlib.CAM_LENS, "HORIZONTAL", 1000.0
    cam = bpy.data.objects.new("VIDEO_CAM_Groupe", data)
    scene.collection.objects.link(cam)
    cam.rotation_mode = "QUATERNION"
    scene.camera = cam
    offsets = getattr(level_mod, "CAM_OFFSETS", None) or {}
    obs = sim_objects()
    frames = list(range(scene.frame_start, scene.frame_end + 1, SAMPLE_EVERY))
    if span:   # même grille que le rendu complet : le lissage est identique à l'intérieur du segment
        frames = [f for f in frames if span[0] - BAKE_MARGIN <= f <= span[1] + BAKE_MARGIN]
    samples = []
    for f in frames:
        pos = centers(obs, f)
        off = Vector(offsets.get(room_at(f, markers), simlib.CAM_OFFSET))
        c, k = frame_target(scene, cam, pos, off)
        samples.append((c, k, off, pos))
    cs = smooth([s[0] for s in samples], SMOOTH_HALF)
    ks = smooth([s[1] for s in samples], SMOOTH_HALF * 2)
    offs = smooth([s[2] for s in samples], SMOOTH_HALF * 2)
    trees = fade_trees(bpy.context.evaluated_depsgraph_get())
    prev, faded = None, {}
    for f, c, k, off, s in zip(frames, cs, ks, offs, samples):
        q = (-off).to_track_quat("-Z", "Y")
        if prev is not None and prev.dot(q) < 0:
            q.negate()
        prev = q
        cam.location, cam.rotation_quaternion = c + off * k, q
        cam.keyframe_insert("location", frame=f)
        cam.keyframe_insert("rotation_quaternion", frame=f)
        hidden = occluding(trees, c + off * k, s[3])
        for ob, _t, _i in trees:
            state = ob in hidden
            if faded.get(ob.name) != state:
                ob.hide_render = state
                ob.keyframe_insert("hide_render", frame=f)
                faded[ob.name] = state
    return {"echantillons": len(frames), "recul_max": round(max(ks), 2), "fondus": len(trees)}


def fix_display_offset(scene):
    """L'animation QA_SIMULATION enregistre p − base (base = origine de la capsule source, maillage local aux pieds) :
    un parent à « base » replace chaque personnage sur sa vraie position simulée p."""
    scene.frame_set(scene.frame_start)
    for (name, _c), src in zip(simlib.CHARS, CAPSULES):
        ob, base = bpy.data.objects[f"SIM_{name}"], bpy.data.objects[src].matrix_world.translation.copy()
        if (ob.location - base).length < ABSOLUTE_TOLERANCE:   # animation déjà en positions absolues (simlib corrigé)
            continue
        holder = bpy.data.objects.new(f"VIDEO_Base_{name}", None)
        scene.collection.objects.link(holder)
        holder.location = base
        ob.parent, ob.matrix_parent_inverse = holder, Matrix.Identity(4)
    for c in bpy.data.collections:   # capsules sources restées au point d'apparition : doublons à l'image
        if c.name.endswith("TEMPORARY_CHARACTERS"):
            for ob in list(c.all_objects):
                ob.hide_render = True
    bpy.context.view_layer.update()


def prepare(level, step, samples, out, span):
    scene = bpy.context.scene
    fix_display_offset(scene)
    level_mod = importlib.import_module(f"scenario_n{level}")
    qa = bpy.data.collections["QA_SIMULATION"]
    qa.hide_render = False
    if qa.name not in scene.collection.children:
        scene.collection.children.link(qa)
    for ob in list(qa.all_objects):   # copie : changer hide_render invalide l'itérateur all_objects
        if not ob.name.startswith("SIM_Cale"):
            ob.hide_render = True
    markers = sorted((m.frame, m.name) for m in scene.timeline_markers if m.name[:2] in ("Z1", "Z2", "Z3", "Z4", "Z5"))
    info = bake_camera(scene, level_mod, markers, span)
    r = scene.render
    r.resolution_x, r.resolution_y, r.resolution_percentage = 1920, 1080, 100
    r.use_motion_blur = False
    r.image_settings.media_type = "IMAGE"
    r.image_settings.file_format = "JPEG"   # ≈ 0,3 Mo par image ; une écriture ratée ne perd qu'une image
    r.image_settings.color_mode = "RGB"
    r.image_settings.quality = JPEG_QUALITY
    r.filepath = os.path.join(out, "f_")
    r.use_file_extension = True
    r.use_overwrite = False                 # relancer la même commande reprend là où le rendu s'est arrêté
    mp4 = os.environ.get("VIDEO_MP4")
    if mp4:   # écriture directe en H.264 : quelques dizaines de Mo au lieu de ~2 Mo par image PNG
        r.image_settings.media_type = "VIDEO"
        r.image_settings.file_format = "FFMPEG"
        ff = r.ffmpeg
        ff.format, ff.codec, ff.constant_rate_factor, ff.ffmpeg_preset, ff.audio_codec = "MPEG4", "H264", "HIGH", "GOOD", "NONE"
        r.filepath, r.use_file_extension = mp4, False
    scene.eevee.taa_render_samples = samples
    scene.eevee.use_raytracing = False
    scene.eevee.shadow_resolution_scale = SHADOW_SCALE
    r.resolution_percentage = int(os.environ.get("VIDEO_PCT", "100"))
    scene.frame_step = step
    if span:
        scene.frame_start, scene.frame_end = span
    target = int(os.environ.get("VIDEO_FRAMES", "0"))
    if target:   # remappage du temps : toute la simulation tient en « target » images
        total = scene.frame_end - scene.frame_start + 1
        r.frame_map_old, r.frame_map_new = REMAP_OLD, max(1, round(REMAP_OLD * target / total))
        scene.frame_start, scene.frame_end, scene.frame_step = 1, target, 1
        info["remap"] = (r.frame_map_old, r.frame_map_new, total)
        info["marqueurs"] = [(round(f * r.frame_map_new / r.frame_map_old), n) for f, n in markers]
    info["images"] = (scene.frame_start, scene.frame_end, step)
    return info


if __name__ == "__main__":
    lvl, stp, smp, dst, rng = args()
    os.makedirs(dst, exist_ok=True)
    print("VIDEO_PREP", prepare(lvl, stp, smp, dst, rng), flush=True)
    bpy.ops.render.render(animation=True)
    print("VIDEO_DONE", flush=True)

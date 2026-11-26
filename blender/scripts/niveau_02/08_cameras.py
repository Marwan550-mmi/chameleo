"""Étape 08 — caméras.

CAM_Gameplay : plongée ≈ 55°, focale 35 mm, animée le long de PATH_Camera (aperçu du suivi du groupe, 30 s).
CAM_Presentation : vue d'ensemble. CAM_Rendu_* : cadrages des 7 rendus demandés.
Relançable : supprime puis recrée la sous-collection CAM_CAMERA.
"""
import importlib
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2layout  # noqa: E402
import l2lib  # noqa: E402

for _mod in (l2lib, l2layout):
    importlib.reload(_mod)
L, Y = l2lib, l2layout
bpy = L.bpy

TAG = "CAM"
FRAMES = (1, 720)
SHOTS = {  # nom : (position, cible, focale)
    "CAM_Presentation": ((92.0, -52.0, 105.0), (0.0, 114.0, -8.0), 30.0),
    "CAM_Rendu_Zone1": ((22.0, -24.0, 36.0), (-1.0, 22.0, -1.0), 30.0),
    "CAM_Rendu_Zone2": ((30.0, 40.0, 28.0), (-2.0, 76.0, 2.0), 28.0),
    "CAM_Rendu_Zone3": ((24.0, 92.0, 30.0), (3.0, 119.0, 5.0), 28.0),
    "CAM_Rendu_Zone4": ((38.0, 135.0, 34.0), (-4.0, 176.0, 6.0), 28.0),
    "CAM_Rendu_Zone5": ((24.0, 205.0, 30.0), (0.0, 236.0, 16.0), 30.0),
}


def smooth_path(points, iterations=2):
    """Lissage de Chaikin (garde les extrémités) pour un rail de caméra sans à-coups."""
    pts = [tuple(p) for p in points]
    for _ in range(iterations):
        out = [pts[0]]
        for a, b in zip(pts, pts[1:]):
            out.append(tuple(0.75 * a[i] + 0.25 * b[i] for i in range(3)))
            out.append(tuple(0.25 * a[i] + 0.75 * b[i] for i in range(3)))
        out.append(pts[-1])
        pts = out
    return pts


def build_rail(coll):
    ox, oy, oz = Y.CAM_OFFSET
    pts = smooth_path([(x + ox, y + oy, z + oz) for x, y, z in Y.MAIN_PATH])
    curve = bpy.data.curves.new("PATH_Camera", "CURVE")
    curve.dimensions = "3D"
    curve.use_path = True
    curve.path_duration = FRAMES[1]
    spline = curve.splines.new("POLY")
    spline.points.add(len(pts) - 1)
    for sp, p in zip(spline.points, pts):
        sp.co = (*p, 1.0)
    rail = L.new_object("PATH_Camera", curve, coll, (0.0, 0.0, 0.0),
                        props={"role": "rail de la caméra de jeu (suivi du groupe le long du parcours)",
                               "decalage_camera": Y.CAM_OFFSET})
    rail.hide_render = True
    points = L.empty("PATH_Camera_Points", coll, pts[0], size=1.0,
                     props={"role": "points du rail caméra (exportés pour un dolly Unity)", "points": len(Y.MAIN_PATH)})
    for i, (x, y, z) in enumerate(Y.MAIN_PATH):
        L.empty(f"PATH_Camera_P{i:02d}", coll, (x + ox, y + oy, z + oz), display="SPHERE", size=0.3, parent=points)
    return rail


def build_gameplay_camera(coll, rail):
    ox, oy, oz = Y.CAM_OFFSET
    pitch = math.degrees(math.atan2(oz, -oy))
    cam = L.camera("CAM_Gameplay", coll, (0.0, 0.0, 0.0), (0.0, 1.0, 0.0), lens=Y.CAM_LENS,
                   props={"role": "caméra de jeu plongeante qui suit le groupe", "plongee_deg": round(pitch, 1),
                          "focale_mm": Y.CAM_LENS, "decalage_suivi": Y.CAM_OFFSET, "format": "16:9, 1920x1080"})
    cam.rotation_euler = (math.radians(90.0 - pitch), 0.0, 0.0)
    con = cam.constraints.new("FOLLOW_PATH")
    con.target = rail
    con.use_fixed_location = True
    con.use_curve_follow = False
    prefs = bpy.context.preferences.edit
    previous = prefs.keyframe_new_interpolation_type
    prefs.keyframe_new_interpolation_type = "LINEAR"
    try:
        for frame, value in ((FRAMES[0], 0.0), (FRAMES[1], 1.0)):
            con.offset_factor = value
            con.keyframe_insert("offset_factor", frame=frame)
    finally:
        prefs.keyframe_new_interpolation_type = previous
    return cam, pitch


def clear_camera_corridor():
    """Retire la végétation qui masquerait un personnage depuis la caméra de groupe (voir qa/camera_clear.py)."""
    qa = os.path.join(os.path.dirname(HERE), "qa")
    if qa not in sys.path:
        sys.path.insert(0, qa)
    import camera_clear
    importlib.reload(camera_clear)
    wp = os.path.join(os.path.dirname(os.path.dirname(HERE)), "exports", "niveau_02", "niveau_02_points_de_passage.json")
    pts = camera_clear.gameplay_points(Y.MAIN_PATH, wp)
    return camera_clear.clear(L.level_root(), pts, Y.CAM_OFFSET)


def main():
    L.reset_tag(TAG)
    coll = L.tagged("CAMERA", TAG)
    rail = build_rail(coll)
    cam, pitch = build_gameplay_camera(coll, rail)
    for name, (eye, target, lens) in SHOTS.items():
        L.camera(name, coll, eye, target, lens=lens, props={"role": "cadrage de présentation / rendu"})
    top = L.camera("CAM_Rendu_VueDessus", coll, (0.0, 118.0, 260.0), (0.0, 118.0, 0.0), ortho_scale=300.0,
                   props={"role": "vue de dessus orthographique (plan du niveau)"})
    top.rotation_euler = (0.0, 0.0, math.radians(90.0))
    sc = bpy.context.scene
    sc.camera = cam
    cleared = clear_camera_corridor()
    sc["camera_vegetation_retiree"] = ", ".join(cleared)
    sc.frame_start, sc.frame_end = FRAMES
    sc.frame_set(FRAMES[0])
    L.save()
    return {"cameras": sorted(o.name for o in coll.objects if o.type == "CAMERA"), "plongee_deg": round(pitch, 1)}


RESULT = main()

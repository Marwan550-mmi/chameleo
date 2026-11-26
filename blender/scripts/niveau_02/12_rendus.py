"""Étape 12 — rendus EEVEE 1920×1080 dans blender/renders/niveau_02/.

Pour la lisibilité, les éléments révélables sont allumés, la source est montrée dans son état final
(colorée) sur la vue générale et la zone finale, et les 4 capsules sont posées dans chaque zone.
Tout est remis dans l'état de jeu après les rendus (rien n'est sauvegardé dans cet état).
Lancement : RENDUS = liste des numéros à produire (le MCP limite la durée d'un appel).
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2layout  # noqa: E402
import l2lib  # noqa: E402
import l2materiaux  # noqa: E402

for _mod in (l2lib, l2materiaux, l2layout):
    importlib.reload(_mod)
L, MT, Y = l2lib, l2materiaux, l2layout
bpy = L.bpy

CHARS = ("PLAYER_01", "PLAYER_02", "BOT_01", "BOT_02")        # orange, bleu, vert, violet
REVEAL = ("M_Nenuphar_Sur", "M_RocherAppui_Revele", "M_Trajet_Gardien", "M_Alerte_Gardien")
SHOTS = {  # numéro : (fichier, caméra, positions des capsules (x, y, z) ou None, source colorée)
    1: ("01_vue_generale.png", "CAM_Presentation", None, True),
    2: ("02_vue_dessus.png", "CAM_Rendu_VueDessus", None, True),
    3: ("03_zone1.png", "CAM_Rendu_Zone1", [(-9.5, 16.0, 0.0), (0.3, 9.7, 0.0), (2.8, 9.9, 0.0), (1.5, 13.5, Y.Z1_WATER + 0.06)], False),
    4: ("04_zone2.png", "CAM_Rendu_Zone2", [(-4.2, 68.5, 3.75), (-8.6, 67.2, 4.0), (1.6, 68.5, 5.2), (-8.6, 69.8, 4.0)], False),
    5: ("05_zone3.png", "CAM_Rendu_Zone3", [(6.2, 113.3, 6.36), (6.0, 118.8, 6.36), (3.2, 121.5, 6.36), (5.6, 124.3, 6.36)], False),
    6: ("06_zone4.png", "CAM_Rendu_Zone4", [(0.0, 157.0, 10.5), (0.0, 164.0, 8.87), (0.8, 171.0, 8.87), (-0.4, 178.0, 8.87)], False),
    7: ("07_zone_finale.png", "CAM_Rendu_Zone5", [(0.0, 231.4, 16.44), (-4.6, 236.0, 16.44), (0.0, 240.6, 16.44), (4.6, 236.0, 16.44)], True),
}


def set_state(revealed, colored, positions):
    for name in REVEAL:
        MT.set_revealed(L.M(name), revealed)
    src_mat = L.M("M_Source_Coloree" if colored else "M_Source_Eteinte")
    for name in ("INT_Z5_Source", "INT_Z5_Source_Bouillon"):
        ob = bpy.data.objects.get(name)
        if ob is not None:
            ob.data.materials[0] = src_mat
    for name, pos in zip(CHARS, positions):
        bpy.data.objects[name].location = pos


def spawn_positions():
    return [bpy.data.objects[f"SPAWN_{i:02d}"].location.copy() for i in range(1, 5)]


def main(numbers):
    sc = bpy.context.scene
    home = spawn_positions()
    previous_cam, frame = sc.camera, sc.frame_current
    done = []
    try:
        sc.frame_set(1)
        for n in numbers:
            filename, cam, positions, colored = SHOTS[n]
            set_state(True, colored, positions or home)
            path = L.render_still(os.path.join(L.RENDER_DIR, filename), bpy.data.objects[cam], (1920, 1080), 64)
            done.append(os.path.basename(path))
    finally:
        set_state(False, False, home)
        sc.camera = previous_cam
        sc.frame_set(frame)
    return {"rendus": done}


RESULT = main(globals().get("RENDUS", sorted(SHOTS)))

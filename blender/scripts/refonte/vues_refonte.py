"""Vues de contrôle Blender de la refonte (décembre 2026), pour les quatre maps : caméra de jeu (même décalage que dans Unity)
posée sur trois points du parcours, plus une vue d'ensemble. Mêmes vues pour l'original et la copie refondue.

Usage : Blender -b NIVEAU.blend --python blender/scripts/refonte/vues_refonte.py -- N DOSSIER
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)
argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
N = int(argv[0]) if argv else 1
OUT = argv[1] if len(argv) > 1 else os.path.join(SCRIPTS, "..", "renders", f"niveau_{N:02d}", "refonte")
sys.path.insert(0, os.path.join(SCRIPTS, f"niveau_{N:02d}"))
base = importlib.import_module("l2layout" if N == 2 else f"l{N}base")
L = importlib.import_module("l2lib") if N == 2 else base.L
bpy = L.bpy
from mathutils import Vector  # noqa: E402

OVERVIEW = {
    1: ((57.0, -95.0, 70.0), (57.0, 0.0, -4.0), 24.0),
    2: ((60.0, -70.0, 120.0), (0.0, 110.0, 0.0), 24.0),
    3: ((0.0, 40.0, 120.0), (0.0, 110.0, 0.0), 22.0),
    4: ((70.0, -40.0, 110.0), (0.0, 95.0, 35.0), 24.0),
}


def main():
    os.makedirs(OUT, exist_ok=True)
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    for ob in sc.objects:                                 # personnages provisoires masqués (absents du jeu)
        if ob.name.startswith(("PLAYER_", "BOT_")):
            ob.hide_render = True
    path = base.MAIN_PATH
    off = Vector(base.CAM_OFFSET)
    done = []
    for k, i in enumerate((len(path) // 6, len(path) // 2, (len(path) * 5) // 6)):
        target = Vector(path[i]) + Vector((0, 0, 0.6))
        file = os.path.join(OUT, f"n{N}_vue_{k + 1}.png")
        L.preview(file, tuple(target + off * 1.3), tuple(target), lens=28.0, res=(1280, 720), samples=24)
        done.append(file)
    eye, target, lens = OVERVIEW[N]
    file = os.path.join(OUT, f"n{N}_ensemble.png")
    L.preview(file, eye, target, lens=lens, res=(1280, 720), samples=24)
    done.append(file)
    print("VUES_REFONTE", len(done), OUT)


main()

"""Vues de contrôle « comme en jeu » d'un niveau : caméra de groupe (même décalage que dans Unity) posée sur des points
du parcours, plus une vue d'ensemble. Sert aux comparaisons avant / après des reprises artistiques.

Usage : Blender -b NIVEAU.blend --python blender/scripts/qa/vues_jeu.py -- NIVEAU DOSSIER [PREFIXE]
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SCRIPTS = os.path.dirname(HERE)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
NIVEAU = int(argv[0]) if argv else 1
OUT = argv[1] if len(argv) > 1 else os.path.join(SCRIPTS, "..", "renders", f"niveau_{NIVEAU:02d}", "controle")
PREFIX = argv[2] if len(argv) > 2 else "vue"

sys.path.insert(0, os.path.join(SCRIPTS, f"niveau_{NIVEAU:02d}"))
base = importlib.import_module(f"l{NIVEAU}base")
L = base.L
bpy = base.bpy
from mathutils import Vector  # noqa: E402

# Points du parcours choisis pour les vues (index dans MAIN_PATH) et vue d'ensemble (œil, cible, focale).
VIEWS = {
    1: [1, 4, 7, 9, 12, 14, 16],
    3: [1, 4, 7, 9, 13, 15, 18, 20],
}
OVERVIEW = {
    1: ((57.0, -95.0, 70.0), (57.0, 0.0, -4.0), 24.0),
    3: ((0.0, 40.0, 120.0), (0.0, 110.0, 0.0), 22.0),
}


def setup():
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_EEVEE"
    for ob in sc.objects:                       # personnages provisoires masqués (ils ne sont pas dans le jeu)
        if ob.name.startswith(("PLAYER_", "BOT_")):
            ob.hide_render = True


def main():
    os.makedirs(OUT, exist_ok=True)
    setup()
    off = Vector(base.CAM_OFFSET)
    done = []
    for k, i in enumerate(VIEWS.get(NIVEAU, [])):
        target = Vector(base.MAIN_PATH[i]) + Vector((0, 0, 0.6))
        eye = target + off
        path = os.path.join(OUT, f"{PREFIX}_{k + 1:02d}.png")
        L.preview(path, tuple(eye), tuple(target), lens=26.0, res=(1280, 720), samples=24)
        done.append(path)
    eye, target, lens = OVERVIEW[NIVEAU]
    path = os.path.join(OUT, f"{PREFIX}_ensemble.png")
    L.preview(path, eye, target, lens=lens, res=(1280, 720), samples=24)
    done.append(path)
    print("VUES_JEU", len(done), OUT)


main()

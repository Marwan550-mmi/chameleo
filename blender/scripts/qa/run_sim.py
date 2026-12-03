"""Lance la simulation spatiale d'un niveau (NIVEAU = 2 ou 4) et renvoie le rapport (RESULT).

Écrit l'animation préparatoire (collection QA_SIMULATION, hors export) et les points de passage des bots
(blender/exports/niveau_0X/niveau_0X_points_de_passage.json). Ne modifie pas la map.
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import simlib  # noqa: E402

importlib.reload(simlib)


def run(level_number):
    mod = importlib.import_module(f"scenario_n{level_number}")
    importlib.reload(mod)
    sim = simlib.Sim(mod.LEVEL, mod.RULES)
    for room in mod.ROOMS:
        try:
            sim.run_room(room)
        except KeyError as exc:
            sim.errors.append(f"{room['id']} : {exc}")
    for name, text in getattr(mod, "COOP", {}).items():
        ob = simlib.bpy.data.objects.get(name)
        if ob is not None:
            ob["coop"] = text
    camera = sim.camera_check(simlib.occluder_tree(), getattr(mod, "CAM_OFFSETS", None))
    sim.build_scene(mod.CAPSULES)
    out = globals().get("SORTIE_POINTS") or os.path.join(os.path.dirname(HERE), "..", "exports", mod.LEVEL,
                                                     f"{mod.LEVEL}_points_de_passage.json")
    simlib.save_waypoints(sim, os.path.normpath(out))
    return {"salles": sim.report, "echecs": sim.errors[:12] + [e for e in sim.errors[12:] if not e.startswith("Z1")][:12], "avertissements": sim.warnings[:15],
            "nb_avertissements": len(sim.warnings), "camera": camera[:25], "nb_camera": len(camera), "images": sim.frame,
            "recul_camera": {"max": max(sim.zoom_log or [1]), "moyen": round(sum(sim.zoom_log or [1]) / max(1, len(sim.zoom_log)), 2)}}


RESULT = run(globals().get("NIVEAU", 2))

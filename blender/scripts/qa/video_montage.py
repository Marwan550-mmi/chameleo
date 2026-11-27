"""Monte la vidéo d'un niveau à partir des images PNG de video_simulation.py (séquenceur de Blender, sans ffmpeg externe).

Usage :
    Blender -b --factory-startup --python video_montage.py -- NIVEAU DOSSIER_IMAGES JOURNAL_RENDU SORTIE.mp4

Ajoute le titre du niveau, le nom de la salle en cours (titres du scénario), la légende des couleurs des
personnages et la mention « simulation Blender, personnages provisoires, accélérée ».
"""
import ast
import re
import os
import sys

import bpy

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

FPS = 24
TITLE_SECONDS = 3
LEVEL_NAMES = {1: "La grande forêt", 2: "Les chutes d'émeraude", 3: "Les grottes de cristal", 4: "La Canopée"}
LEGEND = (("Caléo", (1.0, 0.55, 0.2, 1)), ("Caléa", (0.35, 0.6, 1.0, 1)), ("Caléon", (0.35, 0.95, 0.45, 1)),
          ("Caléane", (0.75, 0.55, 1.0, 1)))
BOX = (0.0, 0.0, 0.0, 0.55)
FONT = "/System/Library/Fonts/Supplemental/Arial Bold.ttf"


def args():
    argv = sys.argv[sys.argv.index("--") + 1:]
    return int(argv[0]), argv[1], argv[2], argv[3]


def read_prep(log_path):
    with open(log_path, encoding="utf-8", errors="replace") as f:
        line = next(l for l in f if l.startswith("VIDEO_PREP"))
    return ast.literal_eval(line[len("VIDEO_PREP"):].strip())


def room_titles(level):
    """Titres des salles lus dans le scénario (le module lui-même exige le fichier du niveau ouvert)."""
    with open(os.path.join(HERE, f"scenario_n{level}.py"), encoding="utf-8") as f:
        return dict(re.findall(r'"id": "(Z\d)", "titre": "([^"]+)"', f.read()))


def room_starts(markers):
    starts = {}
    for frame, name in markers:
        starts.setdefault(name[:2], max(1, frame))
    return sorted((f, room) for room, f in starts.items())


def text(se, name, body, start, length, x, y, size, color=(1, 1, 1, 1), channel=2, anchor_x="LEFT", box=True):
    st = se.strips.new_effect(name=name, type="TEXT", channel=channel, frame_start=start, length=length)
    st.text, st.font_size, st.color = body, size, color
    if os.path.exists(FONT):
        st.font = bpy.data.fonts.load(FONT, check_existing=True)
    st.location = (x, y)
    st.anchor_x, st.anchor_y = anchor_x, "CENTER"
    st.use_shadow = True
    st.use_box, st.box_color, st.box_margin = box, BOX, 0.012
    return st


def build(level, frames_dir, prep, out):
    sc = bpy.context.scene
    sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = 1920, 1080, 100
    sc.render.fps = FPS
    sc.view_settings.view_transform = "Standard"
    se = sc.sequence_editor_create()
    if frames_dir.endswith(".mp4"):   # rendu direct en vidéo
        clip = se.strips.new_movie(name="images", filepath=frames_dir, channel=1, frame_start=1)
        total = clip.frame_final_duration
    else:
        files = sorted(f for f in os.listdir(frames_dir) if f.endswith((".png", ".jpg")))
        total = len(files)
        img = se.strips.new_image(name="images", filepath=os.path.join(frames_dir, files[0]), channel=1, frame_start=1)
        for f in files[1:]:
            img.elements.append(f)
    sc.frame_start, sc.frame_end = 1, total
    old, new, sim_total = prep["remap"]
    speed = f"{old / new:.1f}".replace(".", ",")
    title = f"Chaméléo — Niveau {level} : {LEVEL_NAMES[level]}"
    text(se, "titre", title, 1, FPS * TITLE_SECONDS, 0.5, 0.875, 72, anchor_x="CENTER", channel=5)
    text(se, "sous_titre", "Simulation coopérative de la map complète — 4 personnages provisoires", 1, FPS * TITLE_SECONDS,
         0.5, 0.755, 38, anchor_x="CENTER", channel=6)
    titles = room_titles(level)
    starts = room_starts(prep["marqueurs"])
    title_end = FPS * TITLE_SECONDS + 1
    for i, (f, room) in enumerate(starts):
        end = starts[i + 1][0] if i + 1 < len(starts) else total + 1
        f = max(f, title_end)   # le nom de la salle apparaît après le titre du niveau
        if end <= f:
            continue
        body = f"Salle {room[1]} · {titles.get(room, room)}"
        text(se, f"salle_{room}", body, f, max(1, end - f), 0.025, 0.93, 44, channel=3)
    for i, (name, color) in enumerate(LEGEND):
        text(se, f"legende_{name}", name, 1, total, 0.025 + i * 0.095, 0.05, 32, color=color, channel=7 + i)
    text(se, "mention", f"Simulation Blender · accélérée ×{speed}", 1, total, 0.975, 0.05, 28,
         anchor_x="RIGHT", channel=4)
    r = sc.render
    r.image_settings.media_type = "VIDEO"
    r.image_settings.file_format = "FFMPEG"
    ff = r.ffmpeg
    ff.format, ff.codec, ff.constant_rate_factor, ff.ffmpeg_preset, ff.audio_codec = "MPEG4", "H264", "HIGH", "GOOD", "NONE"
    r.filepath = out
    r.use_file_extension = False
    return {"images": total, "salles": starts, "vitesse": speed}


if __name__ == "__main__":
    lvl, fdir, log, dst = args()
    print("MONTAGE", build(lvl, fdir, read_prep(log), dst), flush=True)
    bpy.ops.render.render(animation=True)
    print("MONTAGE_FIN", flush=True)

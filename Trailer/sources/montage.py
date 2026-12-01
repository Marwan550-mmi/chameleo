"""Montage de la bande-annonce Chaméléo dans le VSE de Blender (projet modifiable : Trailer/Chameleo_BandeAnnonce.blend).
Usage : Blender -b --factory-startup --python montage.py -- [sans-texte]"""
import csv, os, sys
import bpy

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RUSH = os.path.join(ROOT, "rushes")
SRC = os.path.join(ROOT, "sources")
NO_TEXT = "sans-texte" in sys.argv
FPS = 30
FONT = "/System/Library/Fonts/Supplemental/Arial Rounded Bold.ttf"
ORANGE, BLEU, VERT, VIOLET, BLANC = (1, .55, .15, 1), (.3, .6, 1, 1), (.35, .88, .4, 1), (.75, .5, 1, 1), (1, 1, 1, 1)

scene = bpy.context.scene
scene.render.resolution_x, scene.render.resolution_y, scene.render.resolution_percentage = 1920, 1080, 100
scene.render.fps = FPS
se = scene.sequence_editor_create()
strips = se.strips if hasattr(se, "strips") else se.sequences
font = bpy.data.fonts.load(FONT) if os.path.exists(FONT) else None
F = lambda s: int(round(s * FPS))

def clip(shot, start, dur, src_in=0.0, ch=1):
    folder = os.path.join(RUSH, shot)
    files = sorted(f for f in os.listdir(folder) if f.endswith(".jpg"))
    a, n = F(src_in), F(dur)
    files = files[a:a + n]
    s = strips.new_image(name=shot, filepath=os.path.join(folder, files[0]), channel=ch, frame_start=F(start) + 1, fit_method="FIT")
    for f in files[1:]: s.elements.append(f)
    return s

def text(msg, start, dur, size=64, color=BLANC, y=0.12, x=0.5, ch=9, fade=0.35):
    t = strips.new_effect(name="Texte", type="TEXT", channel=ch, frame_start=F(start) + 1, length=F(dur))
    t.text = msg; t.font_size = size; t.color = color; t.use_shadow = True
    if font: t.font = font
    t.location = (x, y)
    for attr in ("align_x", "align_y", "anchor_x", "anchor_y", "alignment_x"):
        if hasattr(t, attr): setattr(t, attr, "CENTER")
    t.blend_type = "ALPHA_OVER"
    fade_strip(t, start, dur, fade)
    return t

def color(rgb, start, dur, ch, alpha=1.0):
    c = strips.new_effect(name="Couleur", type="COLOR", channel=ch, frame_start=F(start) + 1, length=F(dur))
    c.color = rgb; c.blend_type = "ALPHA_OVER"; c.blend_alpha = alpha
    return c

def fade_strip(s, start, dur, fade):
    if fade <= 0: return
    a, b = F(start) + 1, F(start + dur) + 1
    s.blend_alpha = 0.0; s.keyframe_insert("blend_alpha", frame=a)
    s.blend_alpha = 1.0; s.keyframe_insert("blend_alpha", frame=a + F(fade)); s.keyframe_insert("blend_alpha", frame=b - F(fade))
    s.blend_alpha = 0.0; s.keyframe_insert("blend_alpha", frame=b - 1)

def black_fade(start, dur, from_a, to_a, ch=12):
    c = color((0, 0, 0), start, dur, ch)
    c.blend_alpha = from_a; c.keyframe_insert("blend_alpha", frame=F(start) + 1)
    c.blend_alpha = to_a; c.keyframe_insert("blend_alpha", frame=F(start + dur))

# ------------------------------------------------------------------ montage (secondes)
EDL = [
    ("m3_vue", 0.0, 3.4, 0.5), ("m2_vue", 3.4, 3.6, 0.6),
    ("s01_caleo_force", 9.0, 2.6, 0.5), ("s02_calea_anticipe", 11.6, 2.6, 0.5), ("s03_caleon_bouclier", 14.2, 2.6, 0.5),
    ("s04_caleane_revele", 16.8, 2.6, 0.5), ("s05_famille", 19.4, 3.0, 0.7),
    ("m1_vue", 22.4, 3.0, 0.2), ("m1_exploration", 25.4, 2.6, 0.5),
    ("m2_vue", 28.0, 2.5, 2.0), ("m2_nenuphar_sauvetage", 30.5, 3.0, 1.5), ("m2_rondins_caleo", 33.5, 2.0, 0.5),
    ("m2_langues", 35.5, 2.3, 0.5), ("m2_serpent_repere", 37.8, 2.4, 0.3), ("m2_serpent_camouflage", 40.2, 2.6, 0.6),
    ("m2_tyrolienne", 42.8, 2.0, 0.7), ("m2_poissons", 44.8, 1.6, 1.0),
    ("m3_pont_cristal", 46.4, 2.4, 0.5), ("m3_cristal_brise", 48.8, 1.8, 0.5), ("m3_balancier", 50.6, 1.9, 0.7),
    ("m3_chose_du_noir", 52.5, 2.6, 0.7), ("m3_pont_de_pierre", 55.1, 1.9, 1.0),
    ("m4_vue", 57.0, 2.8, 0.2), ("m4_exploration", 59.8, 2.2, 0.5),
    ("m2_arc_en_ciel", 72.0, 5.6, 1.0), ("m3_fusion", 77.6, 5.4, 0.5),
]
for shot, start, dur, src_in in EDL:
    clip(shot, start, dur, src_in, ch=1)

black_fade(0.0, 1.2, 1.0, 0.0)
color((0.01, 0.01, 0.02), 7.0, 2.0, 2)                     # carte du logo
black_fade(6.6, 0.4, 0.0, 1.0, ch=11)
black_fade(77.6, 5.4, 0.55, 0.55, ch=3)                      # final assombri sous le logo
black_fade(82.0, 1.0, 0.0, 1.0)

# ------------------------------------------------------------------ télévision et manettes (62 → 72 s)
TV0, TVD = 62.0, 10.0
color((0.03, 0.08, 0.07), TV0, TVD, 4)
bez = color((0.0, 0.0, 0.0), TV0, TVD, 5)
bez.transform.scale_x = bez.transform.scale_y = 0.62; bez.transform.offset_y = 170
for shot, t0, d in (("tv_langues", TV0, 8.0), ("tv_serpents", TV0 + 8.0, 2.0)):
    g = clip(shot, t0, d, 0.0, ch=6)
    g.transform.scale_x = g.transform.scale_y = 0.585; g.transform.offset_y = 170; g.blend_type = "ALPHA_OVER"
who = [("caleo", "Caleo", ORANGE), ("calea", "Calea", BLEU), ("caleon", "Caleon", VERT), ("caleane", "Caleane", VIOLET)]
MAN = os.path.join(SRC, "manettes")
events = {}
with open(os.path.join(RUSH, "tv_langues", "etats.csv"), encoding="utf-8") as f:
    rows = list(csv.DictReader(f, delimiter=";"))
for key, cid, _ in who:
    prev = None; ev = []
    for r in (r for r in rows if r["personnage"] == cid):
        i = int(r["image"]); tongue, ground = r["langue"] == "1", r["au_sol"] == "1"
        moving = abs(float(r["vx"])) + abs(float(r["vz"])) > 0.6
        if prev:
            if tongue and not prev[0]: ev.append((i, "bTongue", 9))
            if prev[1] and not ground and not tongue: ev.append((i, "bJump", 8))
        if moving and i % 18 == 0: ev.append((i, "stick", 14))
        prev = (tongue, ground)
    events[key] = ev
for k, (key, cid, col) in enumerate(who):
    x = (-1.5 + k) * 455
    frame = color((0.0, 0.0, 0.0), TV0, TVD, 7)
    frame.transform.scale_x, frame.transform.scale_y = 0.225, 0.215; frame.transform.offset_x, frame.transform.offset_y = x, -330
    base = strips.new_image(name="Manette_" + key, filepath=os.path.join(MAN, f"{key}_rien.png"), channel=8, frame_start=F(TV0) + 1, fit_method="FIT")
    base.frame_final_duration = F(TVD)
    base.transform.scale_x = base.transform.scale_y = 0.21; base.transform.offset_x, base.transform.offset_y = x, -330; base.blend_type = "ALPHA_OVER"
    last = -99
    for i, state, d in events[key]:
        if i < last + 6 or i + d > F(8.0): continue
        p = strips.new_image(name="Appui", filepath=os.path.join(MAN, f"{key}_{state}.png"), channel=10, frame_start=F(TV0) + 1 + i, fit_method="FIT")
        p.frame_final_duration = d
        p.transform.scale_x = p.transform.scale_y = 0.21; p.transform.offset_x, p.transform.offset_y = x, -330; p.blend_type = "ALPHA_OVER"
        last = i
    if not NO_TEXT:
        text(cid.replace("Caleane", "Caléane").replace("Caleon", "Caléon").replace("Calea", "Caléa").replace("Caleo", "Caléo"), TV0 + 0.3, TVD - 0.3, 34, col, 0.31, 0.5 + x / 1920, ch=11, fade=0.3)

# ------------------------------------------------------------------ titres (désactivés pour la version sans texte)
if not NO_TEXT:
    text("Quatre caméléons…", 1.0, 2.4, 70)
    text("…quatre mondes à explorer.", 3.6, 3.0, 70)
    text("CHAMÉLÉO", 7.0, 2.0, 170, BLANC, 0.52, fade=0.25)
    text("Un jeu coopératif", 7.1, 1.9, 46, (1, .8, .3, 1), 0.36, fade=0.25)
    for start, name, power, col in ((9.0, "CALÉO", "La Force", ORANGE), (11.6, "CALÉA", "Anticiper le danger", BLEU),
                                    (14.2, "CALÉON", "Le Bouclier", VERT), (16.8, "CALÉANE", "Révéler les indices", VIOLET)):
        text(name, start + 0.15, 2.35, 110, col, 0.2, 0.27)
        text(power, start + 0.35, 2.15, 48, BLANC, 0.1, 0.27, ch=10)
    text("Quatre pouvoirs. Une seule équipe.", 19.7, 2.6, 64, BLANC, 0.12)
    for start, name, col in ((22.5, "MAP 1 : LA GRANDE FORÊT", VERT), (28.1, "MAP 2 : LES CHUTES D'ÉMERAUDE", (.4, .95, .7, 1)),
                             (46.5, "MAP 3 : LES GROTTES DE CRISTAL", BLEU), (57.1, "MAP 4 : LA CANOPÉE", ORANGE)):
        text(name, start, 2.4, 72, col, 0.88)
    text("Attention au serpent…", 37.9, 2.2, 60, (1, .45, .4, 1), 0.12)
    text("…camouflez-vous !", 40.3, 2.4, 60, VERT, 0.12)
    text("Coopérez : chacun son pouvoir", 50.7, 2.4, 56, BLANC, 0.12)
    text("Sur la télé, tous ensemble", TV0 + 0.2, 4.6, 58, BLANC, 0.955, fade=0.3)
    text("Votre smartphone devient la manette", TV0 + 4.9, 5.0, 58, (1, .85, .4, 1), 0.955, fade=0.3)
    text("CHAMÉLÉO", 78.0, 4.6, 170, BLANC, 0.56)
    text("Jouez ensemble, chacun avec son smartphone.", 78.6, 4.0, 54, (1, .85, .4, 1), 0.36)
    text("1 à 4 joueurs, télévision + smartphones", 79.2, 3.4, 36, (.8, .9, 1, 1), 0.26)

# ------------------------------------------------------------------ son et export
snd = strips.new_sound(name="Musique", filepath=os.path.join(SRC, "bande_son.wav"), channel=13, frame_start=1)
scene.frame_start, scene.frame_end = 1, F(83.0)
r = scene.render
if hasattr(r.image_settings, "media_type"): r.image_settings.media_type = "VIDEO"
r.image_settings.file_format = "FFMPEG"
r.ffmpeg.format = "MPEG4"; r.ffmpeg.codec = "H264"; r.ffmpeg.constant_rate_factor = "HIGH"; r.ffmpeg.ffmpeg_preset = "GOOD"
r.ffmpeg.audio_codec = "AAC"; r.ffmpeg.audio_bitrate = 192; r.ffmpeg.audio_channels = "STEREO"
name = "Chameleo_BandeAnnonce_sans_texte" if NO_TEXT else "Chameleo_BandeAnnonce"
r.filepath = os.path.join(ROOT, name + ".mp4")
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ROOT, name + ".blend"))
print("MONTAGE_PRET", name)
if "rendu" in sys.argv:
    bpy.ops.render.render(animation=True)
    print("RENDU_OK", r.filepath)

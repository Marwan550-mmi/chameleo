"""Plan du niveau 2 « Les chutes d'émeraude ».

Unités : mètres. Z vers le haut. La progression va vers +Y en montant :
Z1 0 m → Z2 4 m → Z3 7 m → Z4 10,5 m → Z5 16 m (sommet des chutes).
Tout le reste (îles, positions clés, parcours) est défini ici pour que
les scripts d'étape restent cohérents entre eux.
"""
import math

import l2lib as L

# ------------------------------------------------------------ gabarits de jeu
CHAR_HEIGHT = 1.0          # capsule provisoire
CHAR_RADIUS = 0.35
PATH_MIN_WIDTH = 3.0       # 4 personnages côte à côte
STEP_HEIGHT = 0.35         # marche franchie sans sauter
JUMP_GAP_COMFORT = 1.5     # écart franchi facilement d'un saut
JUMP_GAP_MAX = 2.0         # écart maximal franchissable d'un saut
JUMP_HEIGHT_MAX = 1.0      # dénivelé maximal d'un saut
TONGUE_RANGE = 9.0         # portée de la langue (accroche, balancier)
CHAIN_LINK_MAX = 6.0       # écart maximal entre deux maillons de la chaîne fraternelle

Z_VALLEY = -14.0           # eau de la vallée (fond du vide)
Z_DEEP = -20.0             # base des piliers rocheux

# -------------------------------------------------------------------- zone 1
Z1_GROUND = 0.0
Z1_BED = -0.85            # gué : ~0,4 m d'eau, on en ressort d'un saut (≤ 1 m)
Z1_WATER = -0.45
Z1_STREAMS = (("Violet", 11.0, 16.0), ("Bleu", 24.0, 30.0), ("Vert", 38.0, 43.0))
Z1_CHANNEL_X = (-15.0, 18.8)
Z1_WEST_TOP = 5.5

# -------------------------------------------------------------------- zone 2
Z2_GROUND = 4.0
Z2_CHASM_X = (-6.0, 4.5)
Z2_CROSS_Y = 68.5
Z2_FALLS_LIP = 16.6
Z2_FALLS_X = (-5.5, 4.0)
Z2_FALLS_Y = 80.6

# -------------------------------------------------------------------- zone 3
Z3_GROUND = 7.0
Z3_WATER = 6.3
Z3_CENTER = (4.0, 118.0)
Z3_BASIN = (14.5, 11.5)
Z3_RING = (22.0, 19.0)
Z3_GAP = 1.8               # demi-largeur de l'exutoire est

# -------------------------------------------------------------------- zone 4
Z4_GROUND = 10.5
Z4_WATER = 8.3
Z4_BED = 5.0
Z4_RIVER_Y = (158.5, 183.5)
Z4_RIVER_X = (-63.0, 50.5)
Z4_WEST_TOP = 26.0

# -------------------------------------------------------------------- zone 5
Z5_GROUND = 16.0
Z5_CENTER = (0.0, 236.0)
Z5_RUNNEL = ((1.6, 234.4), (10.6, 225.4))
Z5_RUNNEL_HALF = 1.7

# ------------------------------------------------------------ liaisons (x, y, z)
RAMP_WIDTH = 4.6
RAMP_12 = [(-6.0, 50.0, 0.0), (-10.5, 56.5, 2.2), (-13.2, 60.6, 4.0), (-16.5, 65.5, 4.0)]
RAMP_23 = [(14.0, 77.0, 4.0), (17.5, 87.0, 5.5), (13.0, 103.0, 7.0)]
RAMP_34 = [(2.0, 133.0, 7.0), (-2.5, 140.0, 9.2), (-1.5, 146.2, 10.5), (0.0, 152.0, 10.5)]
RAMP_45 = [(4.0, 197.0, 10.5), (14.0, 206.0, 12.6), (10.5, 215.0, 14.8), (5.0, 222.0, 16.0), (2.0, 226.0, 16.0)]
BELVEDERE_PATH = [(14.0, 206.0, 12.6), (21.5, 207.3, 12.6)]
BELVEDERE = (24.5, 207.8, 12.6)

# Parcours principal (guide de caméra, vérifications de largeur)
MAIN_PATH = [
    (0.0, -3.0, 0.0), (0.0, 8.0, 0.0), (0.0, 13.5, 0.0), (0.0, 20.0, 0.0), (0.0, 27.0, 0.0),
    (0.0, 34.0, 0.0), (0.0, 40.5, 0.0), (-2.0, 48.0, 0.0), (-8.2, 53.2, 1.1), (-10.5, 56.5, 2.2),
    (-13.2, 60.6, 4.0), (-16.5, 65.5, 4.0), (-12.0, 69.0, 4.0), (-4.4, 68.5, 4.0), (6.0, 68.5, 4.0), (14.0, 74.0, 4.0),
    (17.5, 87.0, 5.5), (13.0, 103.0, 7.0), (4.5, 105.5, 7.0), (4.0, 112.0, 6.4), (4.0, 118.0, 6.4),
    (4.0, 124.0, 6.4), (3.0, 132.0, 7.0), (-2.5, 140.0, 9.2), (-1.5, 146.2, 10.5), (0.0, 152.0, 10.5), (0.0, 158.0, 10.5),
    (0.0, 171.0, 8.9), (0.0, 184.0, 10.5), (4.0, 195.0, 10.5), (14.0, 206.0, 12.6), (10.5, 215.0, 14.8),
    (5.0, 222.0, 16.0), (2.0, 226.0, 16.0), (0.0, 232.0, 16.0),
]

# Caméra de jeu : décalage par rapport au groupe (plongée ≈ 55°, focale 35 mm)
CAM_OFFSET = (0.0, -12.0, 17.0)
CAM_LENS = 35.0

# Points d'apparition : départ (zone 1) et checkpoints de début de zone
SPAWNS = {
    "SPAWN": [(-3.0, -3.0), (-1.0, -3.0), (1.0, -3.0), (3.0, -3.0)],
    "SPAWN_Z1": [(-3.0, -3.0), (-1.0, -3.0), (1.0, -3.0), (3.0, -3.0)],
    "SPAWN_Z2": [(-21.0, 70.0), (-19.0, 70.0), (-17.0, 70.0), (-15.0, 70.0)],
    "SPAWN_Z3": [(0.4, 106.0), (1.6, 106.0), (4.0, 106.0), (7.0, 106.0)],
    "SPAWN_Z4": [(-3.0, 151.0), (-1.0, 151.0), (1.0, 151.0), (3.0, 151.0)],
    "SPAWN_Z5": [(-2.6, 226.2), (-0.9, 226.2), (0.9, 226.2), (2.6, 226.2)],
}
SPAWN_Z = {"SPAWN": Z1_GROUND, "SPAWN_Z1": Z1_GROUND, "SPAWN_Z2": Z2_GROUND, "SPAWN_Z3": Z3_GROUND,
           "SPAWN_Z4": Z4_GROUND, "SPAWN_Z5": Z5_GROUND}


# ------------------------------------------------------------------ outils

def smooth01(x):
    x = max(0.0, min(1.0, x))
    return x * x * (3.0 - 2.0 * x)


def trough(z_base, depth, seg_a, seg_b, half, soft=1.0):
    """Dessus plat creusé d'une rigole (lit d'un canal qui mène à une cascade)."""
    def zf(x, y):
        d, _t = L.dist_to_segment(x, y, seg_a, seg_b)
        return z_base - depth * smooth01((half + soft - d) / soft)
    return zf


def c_ring(cx, cy, rxo, ryo, rxi, ryi, gap, n=56):
    """Anneau elliptique ouvert à l'est (berges du bassin avec exutoire)."""
    t_out = math.asin(min(0.95, gap / ryo))
    t_in = math.asin(min(0.95, gap / ryi))
    outer = [(cx + rxo * math.cos(t), cy + ryo * math.sin(t))
             for t in (t_out + (math.tau - 2 * t_out) * k / n for k in range(n + 1))]
    inner = [(cx + rxi * math.cos(t), cy + ryi * math.sin(t))
             for t in (math.tau - t_in - (math.tau - 2 * t_in) * k / n for k in range(n + 1))]
    return L.ccw(outer + inner)


def _band(points):
    return L.band([p[:2] for p in points], RAMP_WIDTH)


def islands():
    """Îles et falaises du niveau : un dict par objet de TERRAIN."""
    out = []

    def add(name, outline, ztop, zbot, **kw):
        out.append(dict(name=name, outline=outline, ztop=ztop, zbot=zbot, **kw))

    # Zone 1 — socle du lit des courants, falaise des sources, berges entre les courants
    add("Z1_Socle_Riviere", L.rrect(-16.5, -8.0, 18.6, 54.0, r=2.0, amp=0.3, seed=11), Z1_BED, Z_DEEP,
        mats="lit", lip=0.25, lip_out=0.1)
    add("Z1_Falaise_Sources", L.rrect(-27.0, -10.0, -14.5, 50.0, r=3.0, amp=0.4, seed=12), Z1_WEST_TOP, Z_DEEP)
    add("Z1_Berge_Depart", L.rrect(-15.5, -11.0, 18.0, 11.0, r=3.0, amp=0.3, seed=13), Z1_GROUND, Z_DEEP, lip=0.3)
    add("Z1_Berge_A", L.rrect(-15.5, 16.0, 18.0, 24.0, r=2.5, amp=0.3, seed=14), Z1_GROUND, Z_DEEP, lip=0.3)
    add("Z1_Berge_B", L.rrect(-15.5, 30.0, 18.0, 38.0, r=2.5, amp=0.3, seed=15), Z1_GROUND, Z_DEEP, lip=0.3)
    add("Z1_Berge_C", L.rrect(-15.5, 43.0, 18.0, 56.0, r=3.0, amp=0.3, seed=16), Z1_GROUND, Z_DEEP, lip=0.3)
    add("Z1_Passage_Vers_Z2", _band(RAMP_12), L.path_z(RAMP_12), -9.0, point=True)

    # Zone 2 — deux corniches séparées par le vide, massif de la grande chute
    add("Z2_Corniche_Ouest", L.rrect(-27.0, 61.0, -6.0, 79.0, r=3.0, amp=0.4, seed=21), Z2_GROUND, Z_DEEP,
        dress_skip=[(-8.0, 58.0, 6.5, 83.0)])
    add("Z2_Corniche_Est", L.rrect(4.5, 59.0, 23.0, 81.0, r=3.0, amp=0.4, seed=22), Z2_GROUND, Z_DEEP,
        dress_skip=[(-8.0, 58.0, 6.5, 83.0)])
    add("Z2_Massif_Chute", L.blob(-1.0, 89.0, 15.0, 7.5, amp=0.05, seed=23),
        trough(17.0, 0.9, (-0.75, 96.0), (-0.75, 78.0), 4.75), Z_DEEP, lip=0.5)
    add("Z2_Passage_Vers_Z3", _band(RAMP_23), L.path_z(RAMP_23), -6.0, point=True)

    # Zone 3 — berges en anneau autour du bassin, lit de l'exutoire
    add("Z3_Berges_Bassin", c_ring(*Z3_CENTER, *Z3_RING, *Z3_BASIN, Z3_GAP), Z3_GROUND, Z_DEEP, taper=0.03)
    add("Z3_Lit_Exutoire", L.rrect(17.0, Z3_CENTER[1] - Z3_GAP - 0.4, 27.5, Z3_CENTER[1] + Z3_GAP + 0.4,
                                   r=0.8, amp=0.1, seed=31), 5.4, Z_DEEP, mats="lit", dress=False)
    add("Z3_Passage_Vers_Z4", _band(RAMP_34), L.path_z(RAMP_34), -2.0, point=True)

    # Zone 4 — lit de la grande rivière, rives sud et nord, falaise amont
    add("Z4_Lit_Riviere", L.rrect(-66.0, 154.0, 50.5, 188.0, r=4.0, amp=0.5, seed=41), Z4_BED, Z_DEEP, mats="lit")
    add("Z4_Rive_Sud", L.rrect(-32.0, 146.5, 32.0, 159.5, r=3.0, amp=0.45, seed=42), Z4_GROUND, Z_DEEP)
    add("Z4_Rive_Nord", L.rrect(-32.0, 182.5, 36.0, 200.5, r=3.0, amp=0.45, seed=43), Z4_GROUND, Z_DEEP)
    add("Z4_Falaise_Amont", L.rrect(-84.0, 148.0, -63.0, 196.0, r=5.0, amp=0.5, seed=44),
        trough(Z4_WEST_TOP, 0.9, (-88.0, 171.0), (-60.0, 171.0), 10.5), Z_DEEP, lip=0.5)
    add("Z4_Passage_Vers_Z5", _band(RAMP_45), L.path_z(RAMP_45), 2.0, point=True)
    add("Z4_Chemin_Belvedere", L.band([p[:2] for p in BELVEDERE_PATH], 3.6), BELVEDERE_PATH[0][2], 5.0, point=True)
    add("Z4_Belvedere", L.blob(BELVEDERE[0], BELVEDERE[1], 3.8, 3.4, amp=0.08, seed=45), BELVEDERE[2], 3.0, point=True)

    # Zone 5 — sommet des chutes (pilier), rigole de la source vers la grande cascade
    add("Z5_Sommet_Chutes", L.blob(Z5_CENTER[0], Z5_CENTER[1], 13.5, 12.5, amp=0.05, seed=51),
        trough(Z5_GROUND, 0.45, Z5_RUNNEL[0], Z5_RUNNEL[1], Z5_RUNNEL_HALF, soft=0.6), Z_DEEP, taper=0.28)
    return out

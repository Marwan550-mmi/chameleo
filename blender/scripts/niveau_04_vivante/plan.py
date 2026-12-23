"""Plan de la map 4 « La canopée vivante » : positions partagées par le décor, les interactifs et le jeu (Unity : (x, z, y)).

On remonte un ruisseau tari jusqu'à sa source : sous-bois des racines → jardin de lune → défilé des épines → intérieur de
l'Arbre-Mère → couronne, où dort Venon.
"""
import math

SPAWN = {
    1: [(-2.4, -8.5), (-0.8, -9.3), (0.8, -9.3), (2.4, -8.5)],
    2: [(-1.8, 29.6), (-0.4, 28.8), (1.2, 28.8), (2.6, 29.6)],
    3: [(-1.8, 56.6), (-0.5, 55.8), (0.8, 55.8), (2.0, 56.6)],
    4: [(-1.8, 107.6), (-0.6, 106.8), (0.6, 106.8), (1.8, 107.6)],
    5: [(-1.8, 128.4), (-0.6, 127.6), (0.6, 127.6), (1.8, 128.4)],
}
Z_A, Z_B, Z_C, Z_D, Z_CROWN = 0.0, 0.55, 9.0, 14.0, 44.0

# palier 1
POOL = (0.0, 20.4, 11.0, 6.6)                      # x, y, rayons ; eau pleine à Z_POOL, tarie à Z_DRY
Z_POOL, Z_DRY = -0.22, -2.15
STREAM_A = [(6.6, 14.6), (6.0, 9.0), (7.6, 2.0), (6.4, -6.0), (8.4, -15.5)]
PADS = [(-1.9, 15.5), (-3.1, 18.7), (-0.6, 21.1), (0.7, 24.3)]        # du bord sud (y 14) au bord nord (y 25,6)
PAD_R = 1.95
BEACH = 3.6                                        # x de la plage : on ressort à pied du bassin tari
DAM = (-9.7, 14.6)
RESERVOIR = (-13.2, 15.8)
GATE = (6.6, 14.2)
FLOWERS_1 = [(3.0, 10.4), (10.2, 10.0)]
# palier 2
MUSH = {"G": [(-5.6, 40.6, 1.55), (-3.6, 42.6, 4.1), (-5.2, 43.6, 6.9)], "D": [(5.0, 40.6, 1.55), (3.2, 42.6, 4.1), (5.0, 43.6, 6.9)]}
MOON = (0.0, 48.0)
MOON_LEAF = (4.2, 49.2)
STREAM_B = [(9.2, 43.6), (8.6, 38.5), (10.2, 34.0), (13.6, 30.5)]
STREAM_C = [(6.2, 61.6), (7.4, 55.0), (9.4, 49.5), (9.2, 44.6)]
# palier 3
BOUGH = [(0, 59.5, 8.95), (0.6, 64, 9.2), (3.0, 71, 10.0), (0.6, 78, 11.0), (-2.4, 84, 11.9), (-0.4, 91, 12.8), (1.6, 97, 13.5), (0.4, 103.5, 13.95), (0, 106, 14.0)]
BOUGH_W = 2.7
SHELTERS = [70.5, 81.0, 92.0]                      # y des coquilles abris
LOG_Y = 87.0
TRAPS = [(1.9, 74.6), (0.0, 77.4), (-2.6, 80.0 - 2.0)]
THORNS = [(15.0, 74.0, 9.0), (13.5, 85.0, 11.0), (14.5, 96.0, 12.5)]
HEART = (-1.0, 98.6)
THORN_GATE = 101.6
# palier 4
TREE = (0.0, 126.0, 10.5)                          # centre et rayon intérieur du tronc creux
LOTUS = (0.0, 120.6, 4.8)
# couronne
ARENA = (0.0, 148.0, 17.5)
SOURCE = (0.0, 160.5)


def bough_at(y):
    """Point de la grande branche à l'ordonnée y (interpolation linéaire fine)."""
    from geo import curve
    pts = curve(BOUGH, 8)
    for a, b in zip(pts, pts[1:]):
        if a.y <= y <= b.y:
            t = (y - a.y) / max(b.y - a.y, 1e-6)
            return a.lerp(b, t)
    return pts[0] if y < pts[0].y else pts[-1]


def crown_flower(i):
    """Six grandes fleurs autour de l'arène (éclosent à chaque coup porté)."""
    a = math.radians((200, 160, 125, 55, 20, -20)[i])
    return ARENA[0] + math.cos(a) * 15.2, ARENA[1] + math.sin(a) * 15.2

"""Textures raccordables de la refonte graphique (décembre 2026) : roche, roche de grotte, sol herbeux, terre, écorce, bois,
feuillage, mousse, nuage et cristal.

Calculées dans Blender (numpy) à partir de bruits fractals périodiques (filtrage spectral d'un bruit blanc : raccord parfait sur
les quatre bords) et de cellules de Voronoï sur tore. Chaque matière donne :
  - T_<Matiere>_A.png : couleur claire et nuancée (1024², RVB), multipliée dans Unity par la couleur de base du matériau ;
  - T_<Matiere>_N.png : carte de normales tangentes (convention OpenGL, Y vers le haut), tirée du relief.
Les UV des décors sont en mètres (projection boîte, voir rflib.box_uv) ; le pavage est réglé côté Unity (SurfaceDetail).

Lancement : Blender -b --python textures.py   (sortie : Unity Art/Refonte/Textures, lue aussi par les matériaux Blender)
"""
import os
import struct
import sys
import zlib

import numpy as np

N = 1024
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "..", "unity", "Chameleo", "Assets", "Chameleo", "Art", "Refonte", "Textures"))

FX = np.fft.fftfreq(N)[None, :] * N
FY = np.fft.fftfreq(N)[:, None] * N
YY, XX = np.mgrid[0:N, 0:N].astype(np.float32)


# ------------------------------------------------------------------ écriture PNG (sans dépendance)

def png(path, arr):
    """Écrit un PNG 8 bits (niveaux de gris, RVB) avec le filtre « haut » ligne à ligne."""
    arr = np.ascontiguousarray(arr, dtype=np.uint8)
    h, w = arr.shape[:2]
    ch = 1 if arr.ndim == 2 else arr.shape[2]
    rows = arr.reshape(h, w * ch).astype(np.int16)
    up = np.vstack([rows[:1], (rows[1:] - rows[:-1]) % 256]).astype(np.uint8)
    raw = b"".join(bytes([0 if y == 0 else 2]) + up[y].tobytes() for y in range(h))

    def chunk(kind, data):
        return struct.pack(">I", len(data)) + kind + data + struct.pack(">I", zlib.crc32(kind + data) & 0xFFFFFFFF)
    head = struct.pack(">IIBBBBB", w, h, 8, {1: 0, 3: 2, 4: 6}[ch], 0, 0, 0)
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", head) + chunk(b"IDAT", zlib.compress(raw, 9)) + chunk(b"IEND", b""))


# ------------------------------------------------------------------ bruits périodiques

def norm(h):
    h = h - h.min()
    return h / max(float(h.max()), 1e-9)


def fractal(seed, beta=1.0, ax=1.0, ay=1.0, low=1.0):
    """Bruit fractal raccordable : spectre en 1/f^beta. ax > 1 lisse selon x (traînées horizontales), ay > 1 selon y."""
    w = np.random.default_rng(seed).standard_normal((N, N))
    f = np.sqrt((FX * ax) ** 2 + (FY * ay) ** 2)
    f[0, 0] = 1.0
    amp = f ** -beta
    amp[f < low] = 0.0
    return norm(np.real(np.fft.ifft2(np.fft.fft2(w) * amp)))


def voronoi(seed, count):
    """Cellules de Voronoï sur tore : distances au plus proche (f1) et au second (f2), index de cellule."""
    pts = np.random.default_rng(seed).random((count, 2)) * N
    f1 = np.full((N, N), 1e9, np.float32)
    f2 = f1.copy()
    idx = np.zeros((N, N), np.int32)
    for i, (px, py) in enumerate(pts):
        dx = np.abs(XX - px)
        dx = np.minimum(dx, N - dx)
        dy = np.abs(YY - py)
        dy = np.minimum(dy, N - dy)
        d = np.sqrt(dx * dx + dy * dy)
        closer = d < f1
        f2 = np.where(closer, f1, np.minimum(f2, d))
        idx = np.where(closer, i, idx)
        f1 = np.where(closer, d, f1)
    return f1, f2, idx


def smooth(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def normal_map(h, strength):
    """Normales tangentes depuis le relief (différences centrées, bords raccordés). Ligne 0 = haut de l'image = v max."""
    du = (np.roll(h, -1, axis=1) - np.roll(h, 1, axis=1)) * 0.5 * strength * (N / 256.0)
    dv = (np.roll(h, 1, axis=0) - np.roll(h, -1, axis=0)) * 0.5 * strength * (N / 256.0)
    n = np.dstack([-du, -dv, np.ones_like(h)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    return np.clip((n * 0.5 + 0.5) * 255.0 + 0.5, 0, 255).astype(np.uint8)


def tint(value, warm, cool, mix):
    """Albédo RVB : valeur de gris nuancée entre deux teintes (mix 0..1)."""
    warm, cool = np.array(warm, np.float32), np.array(cool, np.float32)
    col = cool[None, None, :] * (1.0 - mix[..., None]) + warm[None, None, :] * mix[..., None]
    return np.clip(value[..., None] * col * 255.0 + 0.5, 0, 255).astype(np.uint8)


# ------------------------------------------------------------------ matières

def roche():
    f1, f2, idx = voronoi(11, 38)
    cell = np.random.default_rng(12).random(38)[idx]
    crack = 1.0 - smooth(1.5, 7.0, f2 - f1)
    big, fine, grain = fractal(13, 1.25), fractal(14, 0.75), fractal(15, 0.35)
    h = 0.5 * big + 0.22 * fine + 0.18 * cell + 0.1 * grain - 0.45 * crack
    value = 0.68 + 0.30 * norm(0.55 * big + 0.2 * cell + 0.25 * fine) - 0.11 * crack * (0.4 + 0.6 * fine)
    return tint(value, (1.0, 0.97, 0.92), (0.93, 0.96, 1.0), fractal(16, 1.5)), norm(h), 3.2


def roche_grotte():
    strata = fractal(21, 1.3, ax=14.0, ay=1.0)
    f1, f2, _ = voronoi(22, 26)
    crack = 1.0 - smooth(1.5, 6.0, f2 - f1)
    rough, grain = fractal(23, 1.0), fractal(24, 0.4)
    h = 0.45 * strata + 0.35 * rough + 0.12 * grain - 0.35 * crack
    value = 0.62 + 0.34 * norm(0.55 * strata + 0.3 * rough + 0.15 * grain) - 0.2 * crack
    return tint(value, (1.0, 0.95, 1.0), (0.9, 0.96, 1.0), fractal(25, 1.4)), norm(h), 3.0


def herbe():
    f1, f2, idx = voronoi(31, 700)
    clump = 1.0 - smooth(0.0, 9.0, f1)
    patches, grain, blades = fractal(32, 1.5), fractal(33, 0.45), fractal(34, 0.6, ax=1.0, ay=3.0)
    h = 0.35 * clump + 0.3 * blades + 0.2 * grain + 0.15 * patches
    value = 0.76 + 0.24 * norm(0.5 * patches + 0.35 * blades + 0.15 * grain) - 0.05 * clump
    dry = smooth(0.55, 0.85, fractal(35, 1.7))           # plaques plus sèches, légèrement dorées
    return tint(value, (1.0, 0.97, 0.78), (0.94, 1.0, 0.92), dry), norm(h), 1.6


def terre():
    f1, f2, idx = voronoi(41, 260)
    cell = np.random.default_rng(42).random(260)
    size = (0.35 + 0.5 * cell)[idx] * (N / np.sqrt(260)) * 0.45
    pebble = np.sqrt(np.clip(1.0 - (f1 / size) ** 2, 0.0, 1.0)) * (cell[idx] > 0.35)
    soil, grain = fractal(43, 1.2), fractal(44, 0.4)
    h = 0.55 * pebble + 0.3 * soil + 0.15 * grain
    value = 0.70 + 0.24 * norm(0.6 * soil + 0.4 * grain) + 0.05 * pebble * (cell[idx] - 0.5)
    return tint(value, (1.0, 0.96, 0.9), (0.95, 0.95, 0.97), 0.5 * pebble + 0.5 * soil), norm(h), 2.6


def ecorce():
    grooves = fractal(51, 1.1, ax=1.0, ay=9.0)
    ridge = 1.0 - np.abs(2.0 * grooves - 1.0)
    plates = fractal(52, 1.3, ax=1.0, ay=3.0)
    grain = fractal(53, 0.5)
    h = 0.6 * ridge + 0.28 * plates + 0.12 * grain
    value = 0.58 + 0.42 * norm(0.65 * ridge + 0.2 * plates + 0.15 * grain)
    return tint(value, (1.0, 0.96, 0.9), (0.96, 0.97, 1.0), fractal(54, 1.6)), norm(h), 4.0


def bois():
    grain = fractal(61, 1.15, ax=12.0, ay=1.0)
    rings = 0.5 + 0.5 * np.sin(grain * 38.0)
    fine = fractal(62, 0.5, ax=4.0, ay=1.0)
    h = 0.5 * rings + 0.35 * grain + 0.15 * fine
    value = 0.70 + 0.30 * norm(0.45 * rings + 0.4 * grain + 0.15 * fine)
    return tint(value, (1.0, 0.95, 0.88), (0.97, 0.97, 0.97), grain), norm(h), 1.4


def feuillage():
    """Feuilles bombées serrées et masses plus claires ou plus sombres, sans liseré : du végétal, pas un pavage."""
    f1, f2, idx = voronoi(71, 900)
    cell = np.random.default_rng(72).random(900)[idx]
    dome = np.clip(1.0 - f1 / np.maximum(f2, 1.0), 0.0, 1.0) ** 0.7
    clumps, fine = fractal(73, 1.5), fractal(74, 0.8)
    h = 0.55 * dome + 0.3 * clumps + 0.15 * fine
    value = 0.76 + 0.12 * clumps + 0.07 * dome + 0.05 * cell
    return tint(value, (1.0, 1.0, 0.9), (0.94, 1.0, 0.97), 0.35 + 0.3 * clumps), norm(h), 1.6


def mousse():
    soft, grain, tufts = fractal(81, 1.4), fractal(82, 0.55), fractal(83, 0.9)
    h = 0.4 * tufts + 0.35 * grain + 0.25 * soft
    value = 0.72 + 0.28 * norm(0.5 * soft + 0.3 * tufts + 0.2 * grain)
    return tint(value, (1.0, 1.0, 0.82), (0.9, 1.0, 0.95), fractal(84, 1.6)), norm(h), 1.8


def nuage():
    soft, mid = fractal(91, 1.9), fractal(92, 1.2)
    h = 0.7 * soft + 0.3 * mid
    value = 0.86 + 0.14 * norm(h)
    return tint(value, (1.0, 0.98, 0.95), (0.93, 0.96, 1.0), soft), norm(h), 0.8


def cristal():
    f1, f2, idx = voronoi(101, 34)
    r = np.random.default_rng(102)
    gx, gy, off = r.normal(0, 1, 34), r.normal(0, 1, 34), r.random(34)
    h = (gx[idx] * XX + gy[idx] * YY) / N * 0.6 + off[idx]
    h = np.mod(h, 1.0)                                    # facettes planes, chacune inclinée à sa façon
    edge = 1.0 - smooth(0.5, 3.0, f2 - f1)
    value = 0.80 + 0.18 * off[idx] + 0.2 * edge
    return tint(value, (1.0, 1.0, 1.0), (0.94, 0.97, 1.0), off[idx]), norm(h), 1.2


def eau():
    """Eau : réseau de caustiques lumineux sur un fond nuancé (couleur, sans transparence propre) et rides douces en relief."""
    f1, f2, _ = voronoi(113, 70)
    caustic = 1.0 - smooth(0.0, 4.5, f2 - f1)
    swell, ripple = fractal(111, 1.7), fractal(112, 1.15)
    h = 0.65 * swell + 0.35 * ripple
    value = np.clip(0.74 + 0.08 * swell + 0.22 * caustic, 0.0, 1.0)
    return tint(value, (1.0, 1.0, 1.0), (0.95, 1.0, 1.0), caustic), norm(h), 1.6

MATIERES = {
    "Roche": roche, "Roche_Grotte": roche_grotte, "Herbe": herbe, "Terre": terre, "Ecorce": ecorce, "Bois": bois,
    "Feuillage": feuillage, "Mousse": mousse, "Nuage": nuage, "Cristal": cristal, "Eau": eau,
}


def main(names):
    os.makedirs(OUT, exist_ok=True)
    made = []
    for name in names:
        albedo, height, strength = MATIERES[name]()
        png(os.path.join(OUT, f"T_{name}_A.png"), albedo)
        png(os.path.join(OUT, f"T_{name}_N.png"), normal_map(height, strength))
        made.append(name)
        print(f"TEXTURE {name}", flush=True)
    return made


if __name__ == "__main__":
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    print("TEXTURES_OK", main(argv or list(MATIERES)))

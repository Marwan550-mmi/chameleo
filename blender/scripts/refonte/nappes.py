"""Nappes d'eau des chutes (maps 2 et 3) : une surface bombée et plissée, suivie de filets blancs. Aucune scène n'est touchée ici."""
import math
import random

from mathutils import Vector, noise


def smooth_path(pts, per=5):
    """Polyligne adoucie (Catmull-Rom)."""
    p = [Vector(v) for v in pts]
    p = [p[0] * 2 - p[1]] + p + [p[-1] * 2 - p[-2]]
    out = []
    for i in range(1, len(p) - 2):
        a, b, c, d = p[i - 1], p[i], p[i + 1], p[i + 2]
        for k in range(per):
            t = k / per
            out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out + [p[-2]]


def ripple(s, seed):
    return noise.noise(Vector((s * 1.7, seed, 0.0))) * 0.7 + noise.noise(Vector((s * 4.1, seed + 9.0, 0.0))) * 0.3


def sheet(mb, pts, side, half0, half1, seed, mat=0, veil=1, volume=0.5, strands=14):
    """Nappe d'eau : bombée au centre, plis verticaux, bords irréguliers ; puis des filets blancs par-dessus, effilés aux deux bouts."""
    path, side, nx = smooth_path(pts), Vector(side).normalized(), 18
    n = len(path)
    length = [0.0]
    for a, b in zip(path, path[1:]):
        length.append(length[-1] + (b - a).length)

    def normal(i):
        t = (path[min(i + 1, n - 1)] - path[max(i - 1, 0)]).normalized()
        return side.cross(t).normalized()
    up = normal(0)
    flip = -1.0 if up.z < 0 else 1.0

    def point(i, s, lift=0.0):
        k = length[i] / length[-1]
        half = half0 + (half1 - half0) * k
        edge = 1.0 + 0.06 * noise.noise(Vector((i * 0.35, seed + (5.0 if s > 0 else 0.0), 0.0)))
        depth = volume * min(1.0, k * 4.0) * (0.75 * (1 - s * s) + 0.9 * ripple(s * half, seed) + 0.12 * noise.noise(Vector((s * 3, i * 0.4, seed))))
        return path[i] + side * (s * half * edge) + normal(i) * flip * (depth + lift)
    def outward(ids, i):
        """Sens des faces : vers l'extérieur de la chute (sinon l'eau s'éclaire à l'envers)."""
        a, b, c = (Vector(mb.verts[k]) for k in ids[:3])
        return (b - a).cross(c - a).dot(normal(i) * flip) >= 0
    rows = [[mb.vert(point(i, -1 + 2 * j / nx)) for j in range(nx + 1)] for i in range(n)]
    for i in range(n - 1):
        for j in range(nx):
            uv = [((-1 + 2 * jj / nx) * half0 / 3.0, -length[ii] / 6.0) for ii, jj in ((i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j))]
            f = (rows[i][j], rows[i][j + 1], rows[i + 1][j + 1], rows[i + 1][j])
            mb.face(*((f, mat, uv) if outward(f, i) else (f[::-1], mat, uv[::-1])))
    rng = random.Random(int(seed * 10) + 3)
    for k in range(strands):
        s = -0.93 + 1.86 * (k + rng.uniform(0.2, 0.8)) / strands
        i0 = rng.randint(0, max(1, n // 4))
        i1 = n - 1 if rng.random() < 0.6 else rng.randint(n // 2, n - 2)
        w = rng.uniform(0.03, 0.1)
        prev = None
        for i in range(i0, i1 + 1):
            t = (i - i0) / max(1, i1 - i0)
            ww = w * math.sin(math.pi * min(max(t, 0.06), 0.9)) / max(half0, 0.5) * 1.6
            cur = (mb.vert(point(i, s - ww, 0.07)), mb.vert(point(i, s + ww, 0.07)))
            if prev:
                uv = [(0, -length[i - 1] / 6), (0.2, -length[i - 1] / 6), (0.2, -length[i] / 6), (0, -length[i] / 6)]
                f = (prev[0], prev[1], cur[1], cur[0])
                mb.face(*((f, veil, uv) if outward(f, i) else (f[::-1], veil, uv[::-1])))
            prev = cur

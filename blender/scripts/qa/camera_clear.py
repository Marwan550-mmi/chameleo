"""Dégagement du couloir de la caméra de groupe : retire la végétation qui masquerait un personnage.

Rayons lancés depuis les zones de jeu (tracé principal ± 3 m, positions du scénario coopératif) vers la caméra
de groupe (décalage fixe, recul jusqu'à ×1,9). Une végétation (arbre, pin, roseaux, buisson) dont la boîte
englobante coupe un rayon est retirée. Les roches et structures ne sont jamais retirées : elles sont signalées.
"""
import json
import math
import os

import bpy
from mathutils import Vector

VEGETATION = ("Arbre", "Pin", "Roseaux", "Buisson", "Vegetation")


def gameplay_points(main_path, waypoints_json=None, lateral=(-3.0, 0.0, 3.0), step=1.5):
    pts = []
    for a, b in zip(main_path, main_path[1:]):
        a, b = Vector(a), Vector(b)
        d = b - a
        n = max(1, int(d.length / step))
        side = Vector((-d.y, d.x, 0.0)).normalized() if d.xy.length > 1e-6 else Vector((1, 0, 0))
        for i in range(n):
            p = a.lerp(b, i / n)
            pts += [p + side * s + Vector((0, 0, 0.5)) for s in lateral]
    if waypoints_json and os.path.exists(waypoints_json):
        with open(waypoints_json) as f:
            data = json.load(f)
        pts += [Vector(w["position"]) + Vector((0, 0, 0.5)) for room in data["salles"].values() for w in room]
    return pts


def _hits_box(o, d, lo, hi, length):
    t0, t1 = 0.0, length
    for i in range(3):
        if abs(d[i]) < 1e-9:
            if not lo[i] <= o[i] <= hi[i]:
                return False
            continue
        a, b = (lo[i] - o[i]) / d[i], (hi[i] - o[i]) / d[i]
        t0, t1 = max(t0, min(a, b)), min(t1, max(a, b))
        if t0 > t1:
            return False
    return True


def clear(root, points, offset=(0.0, -12.0, 17.0), zoom=1.9, shrink=0.8, offset_for=None):
    """offset_for(point) → décalage de caméra propre à la zone (sinon `offset` partout)."""
    rays = []
    for p in points:
        off = Vector(offset_for(p) if offset_for else offset)
        rays.append((p, off.normalized(), off.length * zoom))
    removed = []
    for ob in list(root.all_objects):
        if ob.type != "MESH" or not any(k in ob.name for k in VEGETATION) or ob.get("camera_fade"):
            continue
        bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        lo = Vector([min(v[i] for v in bb) for i in range(3)])
        hi = Vector([max(v[i] for v in bb) for i in range(3)])
        c = (lo + hi) / 2
        lo, hi = c + (lo - c) * shrink, c + (hi - c) * shrink    # silhouette plus fine que la boîte
        if any(_hits_box(p, d, lo, hi, length) for p, d, length in rays if (p.xy - c.xy).length < length):
            removed.append(ob.name)
            bpy.data.objects.remove(ob, do_unlink=True)
    return removed

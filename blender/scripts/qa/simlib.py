"""Banc d'essai du gameplay de Chaméléo dans Blender (aucun moteur de jeu).

Vérifie géométriquement, sur les maillages de collision COL_* (ceux que Unity utilisera), les actions des
quatre capsules provisoires : marche (marches, pentes, murs, vide), saut (écart, dénivelé, trajectoire,
réception), langue, balancier, catapulte, chaîne fraternelle, maintien d'un mécanisme, dangers, abris,
bouclier, révélation, et le cadrage de la caméra de groupe (16:9). Produit une animation préparatoire des
capsules (collection QA_SIMULATION, hors de LEVEL_0X donc hors export FBX), un rapport et les points de
passage des bots (JSON). Ce n'est pas un moteur physique : c'est une validation de configuration spatiale.
"""
import bisect
import heapq
import json
import math

import bpy
import numpy as np
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

# Gabarit (identique aux notes des niveaux)
RADIUS, HEIGHT = 0.35, 1.0
STEP, GAP_MAX, RISE_MAX, DROP_SAFE = 0.35, 2.0, 1.0, 3.0
SLOPE_COS = math.cos(math.radians(40))
TONGUE, CHAIN = 9.0, 6.0
# Paramètres de gameplay PROPOSÉS (à valider par l'équipe, voir CHAMELEO_FINAL_AUDIT.md)
REVEAL_RADIUS, SHIELD_RADIUS, INTERACT, ANTICIPATE_RADIUS = 8.0, 2.5, 1.6, 16.0
SWING_REACH = 2.5
WALK_SPEED, FPS = 4.0, 24
CAM_LENS, CAM_OFFSET, CAM_ZOOM_MAX = 35.0, Vector((0.0, -12.0, 17.0)), 2.2
SAFE_FRAME = 0.07
CHARS = (("Caleo", "Orange"), ("Calea", "Bleu"), ("Caleon", "Vert"), ("Caleane", "Violet"))
COLOR_RGBA = {"Orange": (1.0, 0.42, 0.08, 1), "Bleu": (0.1, 0.35, 1.0, 1), "Vert": (0.15, 0.85, 0.3, 1),
              "Violet": (0.6, 0.2, 1.0, 1)}
DANGERS = ("Vide", "Courant", "Impact", "Vague")
UP, DOWN = Vector((0, 0, 1)), Vector((0, 0, -1))


def mesh_arrays(ob, matrix):
    me = ob.data
    me.calc_loop_triangles()
    co = np.empty(len(me.vertices) * 3, "f")
    me.vertices.foreach_get("co", co)
    m = np.array(matrix)
    co = co.reshape(-1, 3) @ m[:3, :3].T + m[:3, 3]
    tri = np.empty(len(me.loop_triangles) * 3, "i")
    me.loop_triangles.foreach_get("vertices", tri)
    return co, tri.reshape(-1, 3)


class Tree:
    """BVH d'un ensemble d'objets, avec retour du nom de l'objet touché."""

    def __init__(self, items):
        verts, tris, self.starts, self.names, n = [], [], [], [], 0
        for name, ob, matrix in items:
            co, tri = mesh_arrays(ob, matrix)
            if not len(tri):
                continue
            self.starts.append(sum(len(t) for t in tris))
            self.names.append(name)
            verts.append(co)
            tris.append(tri + n)
            n += len(co)
        self.bvh = BVHTree.FromPolygons(np.vstack(verts).tolist(), np.vstack(tris).tolist()) if tris else None

    def name(self, i):
        return self.names[bisect.bisect_right(self.starts, i) - 1]

    def ray(self, o, d, dist):
        if not self.bvh:
            return None
        loc, nor, i, dd = self.bvh.ray_cast(o, d, dist)
        return None if loc is None else (loc, nor, self.name(i), dd)

    def nearest(self, p, dist):
        if not self.bvh:
            return None
        loc, nor, i, dd = self.bvh.find_nearest(p, dist)
        return None if loc is None else (loc, nor, self.name(i), dd)


def best(*hits):
    hits = [h for h in hits if h]
    return min(hits, key=lambda h: h[3]) if hits else None


class World:
    """Collisions statiques (COL_*) + collisions mobiles (COL_INT_*) dont la pose peut changer."""

    def __init__(self):
        cols = [o for o in bpy.data.objects if o.name.startswith("COL_") and o.type == "MESH"]
        self.static = Tree([(o.name[4:], o, o.matrix_world) for o in cols if not o.name.startswith("COL_INT_")])
        self.dyn_obs = {o.name[4:]: o for o in cols if o.name.startswith("COL_INT_")}
        self.poses, self.off = {}, set()
        self.rebuild()
        self.triggers = {}
        for o in bpy.data.objects:
            if o.name.startswith("TRIGGER_") and o.type == "MESH":
                bb = [o.matrix_world @ Vector(c) for c in o.bound_box]
                self.triggers[o.name] = (Vector([min(v[i] for v in bb) for i in range(3)]),
                                         Vector([max(v[i] for v in bb) for i in range(3)]))

    def rebuild(self):
        self.dyn = Tree([(n, o, self.poses.get(n, Matrix()) @ o.matrix_world)
                         for n, o in self.dyn_obs.items() if n not in self.off])

    def ray(self, o, d, dist):
        return best(self.static.ray(o, d, dist), self.dyn.ray(o, d, dist))

    def nearest(self, p, dist):
        return best(self.static.nearest(p, dist), self.dyn.nearest(p, dist))

    def floor(self, x, y, z_from, depth=80.0):
        """Sol sous l'empreinte de la capsule (centre + 4 points à 0,18 m) : les fentes entre planches ne font pas tomber."""
        hits = [self.ray(Vector((x + dx, y + dy, z_from)), DOWN, depth)
                for dx, dy in ((0, 0), (0.18, 0), (-0.18, 0), (0, 0.18), (0, -0.18))]
        hits = [h for h in hits if h]
        if not hits:
            return None
        top = min(hits, key=lambda h: h[3])
        return (Vector((x, y, top[0].z)), top[1], top[2], top[3])

    def blocked(self, feet, floor_z=None):
        """Nom de l'obstacle qui chevauche la capsule posée en `feet` (le sol et les marches sont ignorés)."""
        fz = feet.z if floor_z is None else floor_z
        for hz in (0.42, 0.66):
            h = self.nearest(feet + Vector((0, 0, hz)), RADIUS - 0.05)
            if h and h[0].z > fz + STEP + 0.02:
                return h[2]
        return None

    def inside(self, name, p):
        lo, hi = self.triggers[name]
        return all(lo[i] <= p[i] <= hi[i] for i in range(3))


class Char:
    def __init__(self, name, color, pos):
        self.name, self.color, self.base_color = name, color, color
        self.pos = Vector(pos)
        self.keys = [(1, self.pos.copy())]
        self.hanging = False


class Sim:
    def __init__(self, level, rules=None):
        self.level, self.rules = level, rules or {}
        self.w = World()
        self.chars, self.state, self.frame = {}, set(), 1
        self.report, self.markers, self.trails, self.camera_log, self.waypoints = [], [], [], [], {}
        self.room, self.errors, self.warnings, self.holders, self.route = "", [], [], {}, {}

    # ------------------------------------------------------------------ utilitaires
    def obj(self, name):
        ob = bpy.data.objects.get(name)
        if ob is None:
            raise KeyError(f"objet introuvable : {name}")
        return ob

    def resolve(self, spec):
        if isinstance(spec, str):
            ob = self.obj(spec)
            if spec.startswith("TRIGGER_"):
                return sum((ob.matrix_world @ Vector(c) for c in ob.bound_box), Vector((0, 0, 0))) / 8
            return ob.matrix_world.translation.copy()
        if isinstance(spec[0], str):
            base = self.obj(spec[0]).matrix_world.translation
            return base + Vector((tuple(spec[1:]) + (0.0, 0.0, 0.0))[:3])
        p = Vector(tuple(spec) + (0.0,) * (3 - len(spec)))
        if len(spec) == 2:
            p.z = 1e3
        return p

    def ground_at(self, p, z_hint):
        return self.w.floor(p.x, p.y, (z_hint if p.z > 999 else p.z) + STEP + 0.05)

    def fail(self, ch, where, msg):
        self.errors.append(f"{self.room} · {self.beat} · {ch.name if ch else '-'} : {msg} en ({where.x:.1f}, {where.y:.1f}, {where.z:.1f})")
        self.markers.append((where.copy(), msg))
        return None

    def warn(self, ch, where, msg):
        self.warnings.append(f"{self.room} · {self.beat} · {ch.name} : {msg} en ({where.x:.1f}, {where.y:.1f}, {where.z:.1f})")

    def danger(self, ch, p):
        for name in self.w.triggers:
            if (any(k in name for k in DANGERS) or name in self.rules) and self.w.inside(name, p + Vector((0, 0, 0.3))):
                rule = self.rules.get(name)
                if rule is None or not rule(ch, self.state, p):
                    return name
        return None

    def landed(self, ch, surface):
        rule = self.rules.get(surface)
        if rule is not None and not rule(ch, self.state, ch.pos):
            self.fail(ch, ch.pos, f"pose sur {surface} sans la condition requise")
            return False
        ob = bpy.data.objects.get(surface)
        if ob is None:
            return True
        need = ob.get("couleur") if ob.get("solide") is not None else None
        if need is not None and (ob.get("solide") != 1 or ch.color != need):
            self.fail(ch, ch.pos, f"pose sur {surface} (solide={ob.get('solide')}, couleur {need}) avec la couleur {ch.color}")
            return False
        return True

    # ------------------------------------------------------------------ actions
    def walk(self, ch, targets, allow_drop=True):
        path = [ch.pos.copy()]
        for spec in targets:
            t = self.resolve(spec)
            a = ch.pos.copy()
            d = Vector((t.x - a.x, t.y - a.y, 0.0))
            n = max(1, int(d.length / 0.2))
            z, surface, hist, since_drop = a.z, None, [a.z] * 5, 9
            for i in range(1, n + 1):
                p = a + d * (i / n)
                h = self.w.floor(p.x, p.y, z + STEP + 0.05)
                if h is None or z - h[0].z > (DROP_SAFE if allow_drop else STEP):
                    return self.fail(ch, Vector((p.x, p.y, z)), "vide : la capsule tomberait")
                if h[0].z - z > STEP + 0.03:
                    return self.fail(ch, h[0], f"marche de {h[0].z - z:.2f} m (> {STEP})")
                if abs(h[1].z) < SLOPE_COS and h[0].z - hist[0] > 0.55:
                    return self.fail(ch, h[0], f"pente trop forte ({math.degrees(math.acos(min(1, abs(h[1].z)))):.0f}°)")
                feet = Vector((p.x, p.y, h[0].z))
                since_drop = 0 if h[0].z < z - STEP else since_drop + 1
                wall = self.w.blocked(feet) if since_drop > 3 else None
                if wall:
                    return self.fail(ch, feet, f"bloquée par {wall}")
                dz = self.danger(ch, feet)
                if dz:
                    return self.fail(ch, feet, f"entre dans {dz}")
                if h[2] != surface and h[2] in self.rules and not self.rules[h[2]](ch, self.state, feet):
                    return self.fail(ch, feet, f"marche sur {h[2]} sans la condition requise")
                z, surface = h[0].z, h[2]
                hist = hist[1:] + [z]
                if i % 5 == 0 or i == n:
                    path.append(feet)
            ch.pos = Vector((t.x, t.y, z))
            if not self.landed(ch, surface):
                return None
        return path

    def cell(self, ch, x, y, z):
        """Sol praticable en (x, y) depuis l'altitude z (marche ≤ STEP en montée, ≤ 0,6 m en descente), ou None."""
        h = self.w.floor(x, y, z + STEP + 0.05, STEP + 0.7)
        if h is None or h[0].z < z - 0.6 or h[0].z > z + STEP - 0.03:
            return None
        self.steep = abs(h[1].z) < SLOPE_COS
        if (self.steep and h[0].z - z > 0.25) or self.w.blocked(h[0]) or self.danger(ch, h[0]):
            return None
        rule = self.rules.get(h[2])
        if rule is not None and not rule(ch, self.state, h[0]):
            return None
        return h[0].z

    def segment_ok(self, ch, a, b):
        d = Vector((b.x - a.x, b.y - a.y, 0.0))
        n, z = max(1, int(d.length / 0.2)), a.z
        for i in range(1, n + 1):
            p = a + d * (i / n)
            z2 = self.cell(ch, p.x, p.y, z)
            if z2 is None or (self.steep and z2 - z > 0.05):
                return None
            z = z2
        return z

    def goto(self, ch, spec, limit=40000):
        """Cherche un chemin praticable (A*, grille de 0,5 m), le simplifie et le parcourt."""
        t, a, S = self.resolve(spec), ch.pos.copy(), 0.5
        free_z = t.z > 999
        start, goal = (round(a.x / S), round(a.y / S)), (round(t.x / S), round(t.y / S))
        zs, came, cost = {start: a.z}, {start: None}, {start: 0.0}
        heap, found, n = [(0.0, start)], None, 0
        while heap and n < limit:
            _f, cur = heapq.heappop(heap)
            n += 1
            if abs(cur[0] - goal[0]) <= 1 and abs(cur[1] - goal[1]) <= 1 and (free_z or abs(zs[cur] - t.z) < 0.6):
                found = cur
                break
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (1, -1), (-1, 1), (-1, -1)):
                nxt = (cur[0] + dx, cur[1] + dy)
                step = S * (1.4142 if dx and dy else 1.0)
                if nxt in cost and cost[nxt] <= cost[cur] + step:
                    continue
                z = self.cell(ch, nxt[0] * S, nxt[1] * S, zs[cur])
                if z is None or (cur == start and self.segment_ok(ch, a, Vector((nxt[0] * S, nxt[1] * S, z))) is None):
                    continue
                step *= 8.0 if self.steep else 1.0
                if (nxt in cost and cost[nxt] <= cost[cur] + step) or \
                        self.cell(ch, (cur[0] + nxt[0]) * S / 2, (cur[1] + nxt[1]) * S / 2, zs[cur]) is None:
                    continue
                cost[nxt], zs[nxt], came[nxt] = cost[cur] + step, z, cur
                heapq.heappush(heap, (cost[nxt] + S * math.hypot(goal[0] - nxt[0], goal[1] - nxt[1]), nxt))
        if found is None:
            return self.fail(ch, t, f"aucun chemin praticable depuis ({a.x:.1f}, {a.y:.1f}) ({n} cases explorées)")
        cells = []
        while found is not None:
            cells.append(Vector((found[0] * S, found[1] * S, zs[found])))
            found = came[found]
        end_z = cells[0].z if free_z else t.z
        raw = [a] + cells[::-1][1:] + [Vector((t.x, t.y, end_z))]
        pts, i = [a], 0
        while i < len(raw) - 1:
            j = len(raw) - 1
            while j > i + 1 and self.segment_ok(ch, raw[i], raw[j]) is None:
                j -= 1
            pts.append(raw[j])
            i = j
        path = self.walk(ch, [(p.x, p.y) for p in pts[1:]])
        if path is not None:
            self.route.setdefault(ch.name, []).append([[round(v, 2) for v in p] for p in pts])
        return path

    def arc(self, a, b, apex):
        pts = []
        for i in range(17):
            t = i / 16
            p = a.lerp(b, t)
            p.z = (1 - t) ** 2 * a.z + 2 * (1 - t) * t * (2 * apex - (a.z + b.z) / 2) + t * t * b.z
            pts.append(p)
        return pts

    def clear_arc(self, ch, pts, skip=0.7):
        a, b = pts[0], pts[-1]
        for p in pts[1:-1]:
            if (p - a).length < skip or (p - b).length < skip:
                continue
            h = self.w.nearest(p + Vector((0, 0, 0.55)), RADIUS - 0.07)
            if h:
                return self.fail(ch, p, f"trajectoire bloquée par {h[2]}")
        return True

    def jump(self, ch, spec):
        a, t = ch.pos.copy(), self.resolve(spec)
        h = self.w.floor(t.x, t.y, (a.z if t.z > 999 else t.z) + RISE_MAX + 0.6)
        if h is None:
            return self.fail(ch, t, "pas de sol à la réception")
        b = h[0].copy()
        if b.z - a.z > RISE_MAX + 0.01:
            return self.fail(ch, b, f"dénivelé de {b.z - a.z:.2f} m (> {RISE_MAX})")
        if a.z - b.z > DROP_SAFE:
            return self.fail(ch, b, f"chute de {a.z - b.z:.1f} m (> {DROP_SAFE})")
        d = Vector((b.x - a.x, b.y - a.y, 0.0))
        n, run, gap = max(2, int(d.length / 0.1)), 0.0, 0.0
        for i in range(n + 1):
            p = a + d * (i / n)
            zr = a.z + (b.z - a.z) * i / n
            run = 0.0 if self.w.floor(p.x, p.y, zr + 0.4, 1.0) else run + d.length / n
            gap = max(gap, run)
        if gap > GAP_MAX + 0.05:
            return self.fail(ch, b, f"écart de {gap:.2f} m sans appui (> {GAP_MAX})")
        pts = self.arc(a, b, max(a.z, b.z) + 0.9)
        if not self.clear_arc(ch, pts):
            return None
        if self.w.blocked(b):
            return self.fail(ch, b, f"réception bloquée par {self.w.blocked(b)}")
        flat = sum(1 for dx, dy in ((0.45, 0), (-0.45, 0), (0, 0.45), (0, -0.45))
                   if (lambda f: f and abs(f[0].z - b.z) < 0.25)(self.w.floor(b.x + dx, b.y + dy, b.z + 0.5, 1.0)))
        if flat < 3:
            self.warn(ch, b, "zone de réception étroite")
        dz = self.danger(ch, b)
        if dz:
            return self.fail(ch, b, f"réception dans {dz}")
        ch.pos = b
        if not self.landed(ch, h[2]):
            return None
        return pts

    def leap(self, ch, spec, partner):
        """Saut lié : un frère posé sur un sol stable tient le sauteur par la langue ; l'écart sans appui peut
        atteindre CHAIN et le lien ne dépasse jamais CHAIN (au départ comme à l'arrivée)."""
        p = self.chars[partner]
        a, t = ch.pos.copy(), self.resolve(spec)
        if (p.pos - a).length > CHAIN or p.hanging:
            return self.fail(ch, a, f"{partner} trop loin pour tenir le saut lié ({(p.pos - a).length:.1f} m)")
        h = self.w.floor(t.x, t.y, (a.z if t.z > 999 else t.z) + RISE_MAX + 0.6)
        if h is None:
            return self.fail(ch, t, "pas de sol à la réception du saut lié")
        b = h[0].copy()
        if (p.pos - b).length > CHAIN + 0.01:
            return self.fail(ch, b, f"lien avec {partner} de {(p.pos - b).length:.1f} m à l'arrivée (> {CHAIN})")
        if b.z - a.z > RISE_MAX + 0.01:
            return self.fail(ch, b, f"dénivelé de {b.z - a.z:.2f} m (> {RISE_MAX})")
        pts = self.arc(a, b, max(a.z, b.z) + 1.2)
        if not self.clear_arc(ch, pts) or not self.sight(ch, p.pos + Vector((0, 0, 0.6)), b + Vector((0, 0, 0.6)), "lien"):
            return None
        if self.w.blocked(b):
            return self.fail(ch, b, f"réception bloquée par {self.w.blocked(b)}")
        dz = self.danger(ch, b)
        if dz:
            return self.fail(ch, b, f"réception dans {dz}")
        ch.pos = b
        self.landed(ch, h[2])
        return pts

    def anticipate(self, ch, names):
        for n in names:
            d = (self.resolve(n) - ch.pos).length
            if d > ANTICIPATE_RADIUS:
                return self.fail(ch, ch.pos, f"anticipation hors de portée de {n} ({d:.1f} m > {ANTICIPATE_RADIUS})")
        self.state.update(f"anticipe:{n}" for n in names)
        return [ch.pos.copy()]

    def sight(self, ch, a, b, what):
        d = b - a
        h = self.w.ray(a, d.normalized(), d.length - 0.4)
        if h:
            return self.fail(ch, h[0], f"{what} bloquée par {h[2]}")
        return True

    def tongue(self, ch, spec, what="langue"):
        p, head = self.resolve(spec), ch.pos + Vector((0, 0, 0.8))
        if (p - head).length > TONGUE + 0.01:
            return self.fail(ch, p, f"{what} : {(p - head).length:.1f} m (> {TONGUE})")
        return self.sight(ch, head, p, what)

    def swing(self, ch, hook, landing):
        if not self.tongue(ch, hook):
            return None
        hk = self.resolve(hook)
        start = ch.pos + Vector((0, 0, 0.5))
        t = self.resolve(landing)
        u = Vector((t.x - hk.x, t.y - hk.y, 0.0)).normalized()
        rel = start - hk
        rope = rel.length
        th0 = math.atan2(-Vector((rel.x, rel.y, 0)).dot(u) if False else Vector((rel.x, rel.y, 0)).dot(u), -rel.z)
        th0 = -abs(th0)
        pts, best_p = [start], None
        for i in range(1, 25):
            th = th0 + (2 * abs(th0)) * i / 24
            p = hk + u * (rope * math.sin(th)) + Vector((0, 0, -rope * math.cos(th)))
            pts.append(p)
            if i > 3 and self.w.nearest(p, RADIUS - 0.07):
                return self.fail(ch, p, f"balancier bloqué par {self.w.nearest(p, RADIUS - 0.07)[2]}")
            if th >= 0 and (best_p is None or (p - t).xy.length < (best_p - t).xy.length):
                best_p = p
        h = self.w.floor(t.x, t.y, max(t.z if t.z < 999 else -1e3, best_p.z) + 0.5)
        if h is None:
            return self.fail(ch, t, "pas de sol après le balancier")
        feet = best_p - Vector((0, 0, 0.5))
        reach = (h[0] - feet).xy.length
        if reach > SWING_REACH or h[0].z > feet.z + 0.5:
            return self.fail(ch, h[0], f"lâcher trop loin de la réception ({reach:.1f} m, Δz {h[0].z - feet.z:+.1f} m)")
        pts += self.arc(feet + Vector((0, 0, 0.5)), h[0] + Vector((0, 0, 0.5)), max(feet.z, h[0].z) + 1.0)
        ch.pos = h[0].copy()
        return [p - Vector((0, 0, 0.5)) for p in pts]

    def launch(self, ch, by, catapult, arrival, apex=6.0):
        launcher = self.chars[by]
        if (launcher.pos - self.resolve(catapult)).xy.length > INTERACT + 1.0:
            return self.fail(launcher, launcher.pos, f"trop loin de {catapult} pour la manœuvrer")
        need = self.obj(arrival).get("necessite") if isinstance(arrival, str) else None
        if need and need not in self.state:
            return self.fail(ch, ch.pos, f"lancer sans la condition requise ({need})")
        a, t = ch.pos.copy(), self.resolve(arrival)
        h = self.w.floor(t.x, t.y, t.z + 2.0)
        if h is None:
            return self.fail(ch, t, "pas de sol à l'arrivée de la catapulte")
        pts = self.arc(a, h[0], max(a.z, h[0].z) + apex)
        if not self.clear_arc(ch, pts, skip=1.2):
            return None
        ch.pos = h[0].copy()
        ch.hanging = False
        return pts

    def hold(self, ch, obj, pose=None, via="contact", point=None):
        p = self.resolve(point or obj)
        if via == "tongue":
            if not self.tongue(ch, point or obj, "langue (maintien)"):
                return None
        elif via == "chain":
            if "chaine" not in self.state:
                return self.fail(ch, ch.pos, f"{obj} actionné par la chaîne alors qu'aucune chaîne n'est formée")
        elif (ch.pos - p).xy.length > INTERACT or abs(ch.pos.z - p.z) > 1.5:
            return self.fail(ch, ch.pos, f"trop loin de {point or obj} ({(ch.pos - p).xy.length:.1f} m)")
        if pose is not None:
            ob = self.obj(obj)
            target = self.obj(pose).matrix_world if isinstance(pose, str) else pose
            self.w.poses[obj] = target @ ob.matrix_world.inverted()
            self.w.rebuild()
        self.state.add(f"tenu:{obj}")
        self.holders.setdefault(obj, set()).add(ch.name)
        return [ch.pos.copy()]

    def release(self, ch, obj):
        self.holders.get(obj, set()).discard(ch.name)
        if not self.holders.get(obj):
            self.w.poses.pop(obj, None)
            self.w.rebuild()
            self.state.discard(f"tenu:{obj}")
        return [ch.pos.copy()]

    def reveal(self, ch, names):
        for n in names:
            d = (self.resolve(n) - ch.pos).length
            if d > REVEAL_RADIUS:
                return self.fail(ch, ch.pos, f"révélation hors de portée de {n} ({d:.1f} m > {REVEAL_RADIUS})")
        self.state.update(f"revele:{n}" for n in names)
        return [ch.pos.copy()]

    def hide(self, ch, refuge):
        ob = bpy.data.objects.get("COL_" + refuge) or self.obj(refuge)
        bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        c = sum(bb, Vector()) / 8
        half = min(max(v.x for v in bb) - min(v.x for v in bb), max(v.y for v in bb) - min(v.y for v in bb)) / 2
        top = max(v.z for v in bb)
        if (ch.pos - c).xy.length > max(0.6, half * 0.55) or top < ch.pos.z + HEIGHT + 0.3:
            return self.fail(ch, ch.pos, f"pas à couvert sous {refuge} ({(ch.pos - c).xy.length:.1f} m du centre)")
        need = self.obj(refuge).get("couleur")
        if need and ch.color != need:
            return self.fail(ch, ch.pos, f"dans {refuge} avec la couleur {ch.color} au lieu de {need} : visible")
        self.state.add(f"abri:{ch.name}")
        self.state.add(f"camoufle:{ch.name}")
        return [ch.pos.copy()]

    def shield(self, ch, names):
        for n in names:
            d = (self.chars[n].pos - ch.pos).length
            if d > SHIELD_RADIUS:
                return self.fail(ch, self.chars[n].pos, f"{n} hors du bouclier ({d:.1f} m > {SHIELD_RADIUS})")
        self.state.update(f"protege:{n}" for n in names)
        return [ch.pos.copy()]

    def chain(self, ch, links):
        """links : suite de points/objets/personnages ; chaque maillon ≤ CHAIN et dégagé."""
        pts = [self.chars[n].pos + Vector((0, 0, 0.6)) if n in self.chars else self.resolve(n) for n in links]
        for a, b, na, nb in zip(pts, pts[1:], links, links[1:]):
            if (b - a).length > CHAIN + 0.01:
                return self.fail(ch, b, f"maillon {na} → {nb} de {(b - a).length:.1f} m (> {CHAIN})")
            if not self.sight(ch, a, b, f"maillon {na} → {nb}"):
                return None
        self.state.add("chaine")
        return [ch.pos.copy()]

    def glide(self, ch, targets):
        """Déplacement le long d'un support non physique (chaîne fraternelle) : seul le dégagement est vérifié."""
        path = [ch.pos.copy()]
        for spec in targets:
            t = self.resolve(spec)
            if t.z > 999:
                h = self.w.floor(t.x, t.y, ch.pos.z + 3.0)
                t = h[0] if h else Vector((t.x, t.y, ch.pos.z))
            a = ch.pos.copy()
            for i in range(1, 11):
                p = a.lerp(t, i / 10)
                if 0 < i < 10 and self.w.nearest(p + Vector((0, 0, 0.55)), RADIUS - 0.1):
                    return self.fail(ch, p, f"passage bloqué par {self.w.nearest(p + Vector((0, 0, 0.55)), RADIUS - 0.1)[2]}")
                path.append(p)
            ch.pos = t.copy()
        ch.hanging = False
        return path

    def blend(self, ch, zone):
        """Camouflage dans une zone de décor : dans son emprise, immobile, à sa teinte."""
        ob = self.obj(zone)
        bb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
        lo, hi = Vector([min(v[i] for v in bb) for i in range(3)]), Vector([max(v[i] for v in bb) for i in range(3)])
        if not (lo.x <= ch.pos.x <= hi.x and lo.y <= ch.pos.y <= hi.y):
            return self.fail(ch, ch.pos, f"hors de {zone}")
        if ob.get("couleur") and ch.color != ob["couleur"]:
            return self.fail(ch, ch.pos, f"dans {zone} avec la couleur {ch.color} au lieu de {ob['couleur']} : visible")
        self.state.add(f"camoufle:{ch.name}")
        return [ch.pos.copy()]

    def smash(self, ch, obj):
        """Briser un obstacle (Force) : contact avec sa collision, puis l'obstacle disparaît."""
        col = bpy.data.objects.get("COL_" + obj)
        if col is None:
            return self.fail(ch, ch.pos, f"{obj} n'a pas de collision")
        own = Tree([(obj, col, self.w.poses.get(obj, Matrix()) @ col.matrix_world)])
        if own.nearest(ch.pos + Vector((0, 0, 0.5)), INTERACT + RADIUS) is None:
            return self.fail(ch, ch.pos, f"pas au contact de {obj}")
        self.w.off.add(obj)
        self.w.rebuild()
        self.state.add(f"brise:{obj}")
        return [ch.pos.copy()]

    def climb(self, ch, spec, partner):
        """Hissage à la langue : un frère posé en haut, près du bord, tient ; paroi ≤ CHAIN."""
        p, t = self.chars[partner], self.resolve(spec)
        h = self.w.floor(t.x, t.y, (ch.pos.z + CHAIN if t.z > 999 else t.z) + 0.5, CHAIN + 1.5)
        if h is None:
            return self.fail(ch, t, "pas de sol en haut de la paroi")
        b = h[0].copy()
        if (b - ch.pos).xy.length > 2.2:
            return self.fail(ch, ch.pos, f"trop loin de la paroi ({(b - ch.pos).xy.length:.1f} m)")
        if b.z - ch.pos.z > CHAIN:
            return self.fail(ch, b, f"paroi de {b.z - ch.pos.z:.1f} m (> {CHAIN})")
        if (p.pos - b).xy.length > 2.5 or abs(p.pos.z - b.z) > 0.4:
            return self.fail(ch, b, f"{partner} n'est pas en haut, près du bord, pour hisser")
        if self.w.blocked(b):
            return self.fail(ch, b, f"arrivée bloquée par {self.w.blocked(b)}")
        path = [ch.pos.copy(), Vector((ch.pos.x, ch.pos.y, b.z + 0.4)), b.copy()]
        ch.pos = b
        return path

    def hang(self, ch, spec):
        """Maillon suspendu de la chaîne fraternelle (aucun sol) : seul le dégagement est vérifié."""
        t = self.resolve(spec)
        if self.w.nearest(t + Vector((0, 0, 0.5)), RADIUS - 0.05):
            return self.fail(ch, t, f"maillon dans {self.w.nearest(t + Vector((0, 0, 0.5)), RADIUS - 0.05)[2]}")
        path = [ch.pos.copy(), t.copy()]
        ch.pos, ch.hanging = t.copy(), True
        return path

    def color(self, ch, c):
        ch.color = c
        return [ch.pos.copy()]

    def state_on(self, ch, *keys):
        self.state.update(keys)
        return [ch.pos.copy()]

    def state_off(self, ch, *keys):
        self.state.difference_update(keys)
        return [ch.pos.copy()]

    # ------------------------------------------------------------------ déroulement
    def spawn(self, prefix):
        out = []
        for i, (name, color) in enumerate(CHARS):
            sp = self.obj(f"{prefix}_{i + 1:02d}").matrix_world.translation
            h = self.w.floor(sp.x, sp.y, sp.z + 1.0, 3.0)
            if h is None or abs(h[0].z - sp.z) > 0.15:
                self.fail(None, sp, f"{prefix}_{i + 1:02d} n'est pas posé sur une collision")
            p = h[0] if h else sp
            if name not in self.chars:
                self.chars[name] = Char(name, color, p)
            out.append(p)
            dz = self.danger(self.chars[name], p)
            if dz:
                self.fail(None, p, f"{prefix}_{i + 1:02d} dans {dz}")
            if h and self.w.blocked(h[0]):
                self.fail(None, p, f"{prefix}_{i + 1:02d} chevauche {self.w.blocked(h[0])}")
        for i, a in enumerate(out):
            for b in out[i + 1:]:
                if (a - b).xy.length < 2 * RADIUS:
                    self.fail(None, a, f"{prefix} : deux points d'apparition se chevauchent")
        return out

    def run_room(self, room):
        self.room = room["id"]
        self.beat = "départ"
        self.state, self.holders = set(), {}          # les mécanismes et protections ne passent pas d'une salle à l'autre
        self.w.poses.clear()
        self.w.rebuild()
        if room.get("teleport", True):
            for (name, _c), p in zip(CHARS, self.spawn(room["spawn"])):
                ch = self.chars[name]
                ch.pos, ch.color = p.copy(), ch.base_color
                ch.keys.append((self.frame, p.copy()))
        self.markers_scene = getattr(self, "markers_scene", [])
        e0 = len(self.errors)
        for label, actions in room["beats"]:
            self.beat = label
            start, longest = self.frame, 6
            self.markers_scene.append((start, f"{self.room} · {label}"))
            for name, acts in actions.items():
                ch = self.chars[name]
                t0 = start
                for act in (acts if isinstance(acts, list) else [acts]):
                    path = getattr(self, act[0])(ch, *act[1:])
                    if path is None:
                        self.recover(ch, act)
                        path = [ch.pos.copy()]
                    elif path is True:
                        path = [ch.pos.copy()]
                    if len(path) > 1:
                        length = sum((b - a).length for a, b in zip(path, path[1:]))
                        frames = max(6, int(length / WALK_SPEED * FPS))
                        for i, p in enumerate(path[1:], 1):
                            ch.keys.append((t0 + int(frames * i / (len(path) - 1)), p.copy()))
                        self.trails.append((name, [p.copy() for p in path]))
                        t0 += frames
                    else:
                        t0 += 4
                    self.waypoints.setdefault(self.room, []).append(
                        {"temps": label, "perso": name, "action": act[0],
                         "cible": act[1] if len(act) > 1 and isinstance(act[1], str) else None,
                         "position": [round(v, 2) for v in ch.pos]})
                longest = max(longest, t0 - start)
            self.frame = start + longest + 8
            for ch in self.chars.values():
                ch.keys.append((self.frame - 4, ch.pos.copy()))
            self.check_group()
        status = "OK" if len(self.errors) == e0 else f"{len(self.errors) - e0} échec(s)"
        self.report.append((self.room, room["titre"], status))

    def recover(self, ch, act):
        """Après un échec, pose la capsule à l'endroit visé pour poursuivre la simulation."""
        spec = {"walk": 1, "glide": 1, "goto": 1, "jump": 1, "leap": 1, "swing": 2, "launch": 3}.get(act[0])
        if spec is None:
            return
        spec = act[spec]
        if isinstance(spec, list):
            spec = spec[-1]
        t = self.resolve(spec)
        h = self.w.floor(t.x, t.y, (ch.pos.z if t.z > 999 else t.z) + 3.0)
        ch.pos = h[0].copy() if h else Vector((t.x, t.y, ch.pos.z))

    def check_group(self):
        chars = list(self.chars.values())
        for i, a in enumerate(chars):
            for b in chars[i + 1:]:
                if (a.pos - b.pos).length < 2 * RADIUS - 0.05:
                    self.fail(a, a.pos, f"chevauche {b.name}")
        self.camera_log.append((self.room, self.beat, [c.pos.copy() for c in chars]))

    # ------------------------------------------------------------------ caméra de groupe
    def camera_check(self, occluders, offsets=None):
        """Caméra de groupe proposée : centroïde + décalage fixe (plongée ≈ 55°), recul selon l'écartement."""
        sc = bpy.context.scene
        data = bpy.data.cameras.get("QA_CAM_Groupe") or bpy.data.cameras.new("QA_CAM_Groupe")
        data.lens, data.sensor_fit = CAM_LENS, "HORIZONTAL"
        cam = bpy.data.objects.get("QA_CAM_Groupe") or bpy.data.objects.new("QA_CAM_Groupe", data)
        res = (sc.render.resolution_x, sc.render.resolution_y)
        sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
        rot = (-CAM_OFFSET).to_track_quat("-Z", "Y").to_euler()
        issues, self.zoom_log = [], []
        for room, beat, pos in self.camera_log:
            lo = Vector([min(p[i] for p in pos) for i in range(3)])
            hi = Vector([max(p[i] for p in pos) for i in range(3)])
            c = (lo + hi) / 2
            k, ok = 1.0, False
            off = Vector((offsets or {}).get(room, CAM_OFFSET))
            rot = (-off).to_track_quat("-Z", "Y").to_euler()
            while k <= CAM_ZOOM_MAX + 1e-6:
                cam.matrix_world = Matrix.Translation(c + off * k) @ rot.to_matrix().to_4x4()
                qs = [world_to_camera_view(sc, cam, p + Vector((0, 0, 0.5))) for p in pos]
                if all(SAFE_FRAME <= q.x <= 1 - SAFE_FRAME and SAFE_FRAME <= q.y <= 1 - SAFE_FRAME for q in qs):
                    ok = True
                    break
                k += 0.1
            self.zoom_log.append(round(k, 1))
            if not ok:
                issues.append(f"{room} · {beat} : groupe hors cadre même au recul maximal (×{CAM_ZOOM_MAX})")
                continue
            eye = cam.matrix_world.translation
            side = Vector((1.0, 0.0, 0.0))
            for (name, _c), p in zip(CHARS, pos):
                hits = []
                for off in (Vector((0, 0, 0.8)), side * 0.3 + Vector((0, 0, 0.45)), side * -0.3 + Vector((0, 0, 0.45))):
                    d = p + off - eye
                    h = occluders.ray(eye, d.normalized(), d.length - 0.5)
                    if h:
                        hits.append(h[2])
                if len(hits) >= 2:
                    issues.append(f"{room} · {beat} · {name} masqué par {hits[0]}")
        sc.render.resolution_x, sc.render.resolution_y = res
        return issues

    # ------------------------------------------------------------------ restitution dans la scène
    def build_scene(self, capsule_from):
        root = bpy.data.collections.get("QA_SIMULATION")
        if root is None:
            root = bpy.data.collections.new("QA_SIMULATION")
            bpy.context.scene.collection.children.link(root)
        for ob in list(root.all_objects):
            bpy.data.objects.remove(ob, do_unlink=True)
        root.hide_render = True
        sc = bpy.context.scene
        for m in [m for m in sc.timeline_markers if m.name.startswith(("Z1", "Z2", "Z3", "Z4", "Z5"))]:
            sc.timeline_markers.remove(m)
        for f, label in self.markers_scene:
            sc.timeline_markers.new(label[:60], frame=f)
        for (name, color), src in zip(CHARS, capsule_from):
            ob = bpy.data.objects.new(f"SIM_{name}", self.obj(src).data)
            root.objects.link(ob)
            ob.color = COLOR_RGBA[color]
            base = self.obj(src).matrix_world.translation
            for f, p in self.chars[name].keys:
                ob.location = p - Vector((base.x, base.y, base.z))
                ob.keyframe_insert("location", frame=f)
        for i, (name, pts) in enumerate(self.trails):
            cu = bpy.data.curves.new(f"SIM_Trajet_{i:03d}", "CURVE")
            cu.dimensions, cu.bevel_depth = "3D", 0.04
            sp = cu.splines.new("POLY")
            sp.points.add(len(pts) - 1)
            for q, p in zip(sp.points, pts):
                q.co = (p.x, p.y, p.z + 0.08, 1)
            ob = bpy.data.objects.new(f"SIM_Trajet_{i:03d}_{name}", cu)
            ob.color = COLOR_RGBA[dict(CHARS)[name]]
            root.objects.link(ob)
        for i, (p, msg) in enumerate(self.markers):
            ob = bpy.data.objects.new(f"SIM_ECHEC_{i + 1:02d}", None)
            ob.empty_display_type, ob.empty_display_size, ob.location = "SPHERE", 0.8, p
            ob["message"] = msg
            root.objects.link(ob)
        sc.frame_start, sc.frame_end = 1, self.frame


def occluder_tree(skip_cats=("TEMPORARY_CHARACTERS", "CLOUDS", "WIND_ELEMENTS", "CAMERA", "COLLISIONS"), fade_props=("camera_fade",)):
    """Géométrie rendue qui peut masquer un personnage (hors nuages, vent, effets transparents, objets « camera_fade »)."""
    root = next(c for c in bpy.data.collections if c.name.startswith("LEVEL_0"))
    skip = set()
    for c in root.children_recursive:
        if any(c.name.endswith(s) or c.name == s for s in skip_cats):
            skip.update(c.all_objects)
    items = []
    for ob in root.all_objects:
        if ob.type != "MESH" or ob in skip or ob.hide_render or any(ob.get(p) for p in fade_props):
            continue
        if any(s.material and s.material.blend_method == "BLEND" for s in ob.material_slots):
            continue
        items.append((ob.name, ob, ob.matrix_world))
    return Tree(items)


def save_waypoints(sim, path):
    with open(path, "w") as f:
        json.dump({"niveau": sim.level, "gabarit": {"rayon": RADIUS, "hauteur": HEIGHT, "marche": STEP, "saut_ecart": GAP_MAX,
                                                     "saut_denivele": RISE_MAX, "langue": TONGUE, "chaine": CHAIN},
                   "parametres_proposes": {"revelation": REVEAL_RADIUS, "bouclier": SHIELD_RADIUS, "interaction": INTERACT},
                   "salles": sim.waypoints}, f, ensure_ascii=False, indent=1)

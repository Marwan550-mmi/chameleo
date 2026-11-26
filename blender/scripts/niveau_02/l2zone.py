"""Outils partagés par les scripts de zone : eau, cascades (écume + brume), rochers,
végétation dispersée, lumières, éléments interactifs, volumes et placeholders."""
import math
import random

import bpy
from mathutils import Vector

import l2assets as A
import l2props as P
import l2layout as Y
import l2lib as L


def outline_of(name):
    for d in Y.islands():
        if d["name"] == name:
            return L.ccw(L.resample(d["outline"], 1.2))
    raise KeyError(name)


class Zone:
    """Contexte d'un script de zone : sous-collections <tag>_*, sol, nommage, hasard reproductible."""

    def __init__(self, tag):
        self.tag = tag
        L.reset_tag(tag)
        self.ground = L.Ground([L.category("TERRAIN")])
        self.rng = random.Random(sum(ord(c) * 31 for c in tag))
        self.counters = {}

    # ------------------------------------------------------------ utilitaires
    def coll(self, cat):
        return L.tagged(cat, self.tag)

    def name(self, base):
        n = self.counters.get(base, 0) + 1
        self.counters[base] = n
        return f"{self.tag}_{base}_{n:02d}"

    def gz(self, x, y, default=0.0):
        return self.ground.z(x, y, default)

    # ---------------------------------------------------------------- eau
    def ribbon(self, name, pts, width, mat, cat="WATER", props=None, **kw):
        mb = P.water_ribbon_builder(pts, width, seed=len(name), **kw)
        p = {"collider": "trigger", "role": "eau"}
        p.update(props or {})
        return L.mesh_object(name, mb, [L.M(mat)], self.coll(cat), pts[0], props=p)

    def water_poly(self, name, outline, z, mat, cat="WATER", props=None, **kw):
        mb = P.water_poly_builder(outline, z, seed=len(name), **kw)
        p = {"collider": "trigger", "role": "eau"}
        p.update(props or {})
        cx, cy = L.centroid(outline)
        return L.mesh_object(name, mb, [L.M(mat)], self.coll(cat), (cx, cy, z), props=p)

    def waterfall(self, name, a, b, out, z_bottom, mat="M_Cascade", foam_z=None, foam=True, mist=True, **kw):
        """Cascade en volume + écume au pied + brume ; renvoie l'objet cascade."""
        seed = sum(ord(c) for c in name)
        mb = P.waterfall_builder(a, b, out, z_bottom, seed=seed, **kw)
        lip = Vector(((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, (a[2] + b[2]) / 2))
        fall = L.mesh_object(name, mb, [L.M(mat)], self.coll("WATERFALLS"), tuple(lip),
                             props={"collider": "none", "role": "cascade (flux animé par #frame)"})
        o = Vector((out[0], out[1], 0.0)).normalized()
        across = Vector((b[0] - a[0], b[1] - a[1], 0.0))
        width = across.length * (1.0 + kw.get("spread", 0.2))
        across.normalize()
        fz = z_bottom if foam_z is None else foam_z
        base = Vector((lip.x, lip.y, fz)) + o * kw.get("curl", 1.4)
        if foam:
            mbf = P.foam_line_builder(tuple(base - across * width * 0.55), tuple(base + across * width * 0.55),
                                      1.8, int(width * 2.2) + 6, seed + 1, fz, size=(0.35, 0.95))
            L.mesh_object(f"{name}_Ecume", mbf, [L.M("M_Ecume")], self.coll("WATERFALLS"), tuple(base),
                          props={"collider": "none"})
            mbr = P.ring_builder((base.x, base.y, fz + 0.04), width * 0.25, width * 0.75 + 1.0, segs=20)
            L.mesh_object(f"{name}_Ecume_Surface", mbr, [L.M("M_Ecume_Surface")], self.coll("WATERFALLS"),
                          tuple(base), props={"collider": "none"})
        if mist:
            mbm = P.mist_builder((base.x, base.y, fz + 0.4), max(1.0, width * 0.4), max(3, int(width / 2)), seed + 2,
                                 size=(max(0.8, width * 0.18), max(1.5, width * 0.35)))
            L.mesh_object(f"{name}_Brume", mbm, [L.M("M_Brume")], self.coll("WATERFALLS"), tuple(base),
                          props={"collider": "none"})
        return fall

    # ------------------------------------------------------------ rochers
    def rock(self, name, shape, size, x, y, z=None, cat="ROCKS", sink=0.0, rot=None, props=None, moss=True):
        me = A.rock_mesh(shape, size, moss)
        zz = self.gz(x, y) if z is None else z
        p = {"collider": "convex"}
        p.update(props or {})
        return A.instance(name, me, self.coll(cat), (x, y, zz - sink),
                          self.rng.uniform(0, math.tau) if rot is None else rot,
                          tilt=(self.rng.uniform(-0.06, 0.06), self.rng.uniform(-0.06, 0.06)), props=p)

    def column(self, name, x, y, top, length, r_idx=1, cat="CLIFFS", props=None):
        me, h = A.column_for(length, r_idx, self.rng.randint(0, 1))
        p = {"collider": "convex"}
        p.update(props or {})
        return A.instance(name, me, self.coll(cat), (x, y, top - h), self.rng.uniform(0, math.tau), props=p)

    # ---------------------------------------------------------- végétation
    def _ok_ground(self, x, y, zmin, zmax):
        hit = self.ground.hit(x, y)
        if hit is None:
            return None
        loc, nrm = hit
        if nrm.z < 0.82 or not zmin <= loc.z <= zmax:
            return None
        return loc.z

    def scatter(self, poly, *, avoid=(), trees=0, pines=0, bushes=0, ferns=0, grass=0, flowers=0,
                glow=(), reeds=0, zrange=(-1e9, 1e9), seed=0, edge_band=None, tree_dist=5.0):
        """Végétation : arbres/buissons/fougères en instances liées, herbes et fleurs fusionnées."""
        rng = random.Random(seed)
        coll = self.coll("VEGETATION")
        zmin, zmax = zrange
        made = 0

        def pts(count, min_dist, margin=0.8, use_avoid=True, band=None):
            raw = L.scatter(poly, count * (3 if band else 1), min_dist, rng.randint(0, 99999), margin=margin,
                            avoid=avoid if use_avoid else ())
            if band:
                raw = [p for p in raw if band[0] <= L.dist_to_poly(p[0], p[1], poly) <= band[1]]
            return raw[:count]
        for kind, count, dist, factory in (
                ("Arbre", trees, tree_dist, lambda: A.tree_mesh(rng.randint(0, 3))),
                ("Pin", pines, tree_dist, lambda: A.pine_mesh(rng.randint(0, 2))),
                ("Buisson", bushes, 2.2, lambda: A.bush_mesh(rng.randint(0, 2)))):
            for x, y in pts(count, dist, margin=1.2):
                z = self._ok_ground(x, y, zmin, zmax)
                if z is None:
                    continue
                A.instance(self.name(kind), factory(), coll, (x, y, z - 0.05), rng.uniform(0, math.tau),
                           props={"collider": "capsule" if kind != "Buisson" else "none"})
                made += 1
        for x, y in pts(ferns, 1.1, margin=0.5, use_avoid=edge_band is None, band=edge_band):
            z = self._ok_ground(x, y, zmin, zmax)
            if z is not None:
                A.instance(self.name("Fougere"), A.fern_mesh(rng.randint(0, 2)), coll, (x, y, z - 0.03),
                           rng.uniform(0, math.tau), props={"collider": "none"})
                made += 1
        for x, y in pts(reeds, 1.0, margin=0.2, use_avoid=False, band=edge_band or (0.0, 1.2)):
            z = self._ok_ground(x, y, zmin, zmax)
            if z is not None:
                A.instance(self.name("Roseaux"), A.reeds_mesh(rng.randint(0, 1)), coll, (x, y, z - 0.05),
                           rng.uniform(0, math.tau), props={"collider": "none"})
                made += 1
        for mat_name in glow:
            for x, y in pts(3, 1.5, margin=0.6):
                z = self._ok_ground(x, y, zmin, zmax)
                if z is not None:
                    A.instance(self.name("Plante_Lumineuse"), A.glow_plant_mesh(mat_name, rng.randint(0, 1)), coll,
                               (x, y, z - 0.03), rng.uniform(0, math.tau), props={"collider": "none"})
                    made += 1
        if grass:
            self._merged("Herbes", A.grass_builder(seed + 5), [L.M("M_Herbe_Touffe")],
                         pts(grass, 0.6, margin=0.3, use_avoid=False), zmin, zmax, rng, (0.7, 1.4))
        if flowers:
            mb = L.MeshBuilder()
            for v in range(3):
                mb.add(A.flower_builder(1100 + v), mat_map={0: 0, 1: 1 + v, 2: 4})
            self._merged("Fleurs", mb, [L.M("M_Tige"), L.M("M_Fleur_Blanche"), L.M("M_Fleur_Rose"),
                                        L.M("M_Fleur_Jaune"), L.M("M_Fleur_Coeur")],
                         pts(flowers, 0.7, margin=0.4, use_avoid=False), zmin, zmax, rng, (0.8, 1.3))
        return made

    def _merged(self, base, mb, mats, points, zmin, zmax, rng, scale):
        placements = []
        for x, y in points:
            z = self._ok_ground(x, y, zmin, zmax)
            if z is not None:
                placements.append((Vector((x, y, z - 0.02)), rng.uniform(0, math.tau), rng.uniform(*scale)))
        if not placements:
            return None
        merged = P.merge_instances(mb, placements)
        c = placements[0][0]
        return L.mesh_object(self.name(base), merged, mats, self.coll("VEGETATION"), tuple(c), props={"collider": "none"})

    # ------------------------------------------------------------ lumières
    def point_light(self, name, loc, color, energy, radius=0.4):
        data = bpy.data.lights.new(name, "POINT")
        data.energy = energy
        data.color = L.srgb(color)
        data.shadow_soft_size = radius
        return L.new_object(name, data, self.coll("LIGHTING"), loc)

    def area_light(self, name, loc, color, energy, size, rot=(0.0, 0.0, 0.0)):
        data = bpy.data.lights.new(name, "AREA")
        data.energy = energy
        data.color = L.srgb(color)
        data.size = size
        return L.new_object(name, data, self.coll("LIGHTING"), loc, rot)

    # ------------------------------------------------- gameplay / marqueurs
    def placeholder(self, name, loc, role, cat="INTERACTIVE_ELEMENTS", **props):
        p = {"role": role, "a_completer": 1}
        p.update(props)
        return L.empty(name, self.coll(cat), loc, display="SPHERE", size=0.6, props=p)

    def trigger(self, name, center, size, role, cat="OBSTACLES", **props):
        p = {"role": role}
        p.update(props)
        return L.trigger_box(name, self.coll(cat), center, size, props=p)

    def path(self, name, points, role, cyclic=False, cat="OBSTACLES"):
        """Trajet : empty parent + empties P00.. (exportés en FBX) + courbe de visualisation."""
        parent = L.empty(name, self.coll(cat), points[0], display="PLAIN_AXES", size=0.8,
                         props={"role": role, "cyclique": int(cyclic), "points": len(points)})
        for i, p in enumerate(points):
            L.empty(f"{name}_P{i:02d}", self.coll(cat), p, display="SPHERE", size=0.25, parent=parent)
        curve = bpy.data.curves.new(f"{name}_Courbe", "CURVE")
        curve.dimensions = "3D"
        spline = curve.splines.new("POLY")
        spline.points.add(len(points) - 1)
        for sp, p in zip(spline.points, points):
            sp.co = (p[0] - points[0][0], p[1] - points[0][1], p[2] - points[0][2], 1.0)
        spline.use_cyclic_u = cyclic
        ob = L.new_object(f"{name}_Courbe", curve, self.coll(cat), points[0])
        L.set_parent(ob, parent)
        ob.hide_render = True
        return parent

    def stone_path(self, name, points, spacing=0.95, width=1.9, cat="TERRAIN"):
        """Chemin de dalles posées au sol, qui guide le joueur (fusionné en un seul objet)."""
        rng = random.Random(sum(ord(c) for c in name))
        mb = L.MeshBuilder()
        for a, b in zip(points, points[1:]):
            a, b = Vector((a[0], a[1], 0.0)), Vector((b[0], b[1], 0.0))
            d = (b - a).normalized()
            side = Vector((-d.y, d.x, 0.0))
            steps = max(1, int((b - a).length / spacing))
            for i in range(steps):
                p = a.lerp(b, i / steps)
                for lane in (-0.5, 0.5):
                    if rng.random() > 0.85:
                        continue
                    q = p + side * (lane * width * 0.55 + rng.uniform(-0.15, 0.15)) + d * rng.uniform(-0.2, 0.2)
                    zz = self._ok_ground(q.x, q.y, -1e9, 1e9)
                    if zz is None:
                        continue
                    r = rng.uniform(0.3, 0.46)
                    a0 = rng.uniform(0, math.tau)
                    top = [mb.vert((q.x + r * math.cos(a0 + k * math.tau / 6), q.y + r * math.sin(a0 + k * math.tau / 6), zz + 0.05)) for k in range(6)]
                    bot = [mb.vert((q.x + r * 1.08 * math.cos(a0 + k * math.tau / 6), q.y + r * 1.08 * math.sin(a0 + k * math.tau / 6), zz - 0.12)) for k in range(6)]
                    c = mb.vert((q.x, q.y, zz + 0.06))
                    for k in range(6):
                        k1 = (k + 1) % 6
                        mb.face((top[k], top[k1], c))
                        mb.face((bot[k], bot[k1], top[k1], top[k]))
        if not mb.faces:
            return None
        return L.mesh_object(name, mb, [L.M("M_Dalle")], self.coll(cat), (points[0][0], points[0][1], self.gz(*points[0][:2])),
                             props={"collider": "none", "role": "chemin de dalles (lisibilité du parcours)"})

    def rope_fence(self, name, points, height=1.1, cat="WOODEN_STRUCTURES"):
        """Poteaux reliés par deux cordes qui pendent (garde-corps au bord du vide)."""
        mb = L.MeshBuilder()
        tops = []
        for x, y in points:
            zz = self.gz(x, y)
            post, _m = P.post_builder(height=height, coil=False)
            mb.add(post.translate((x, y, zz)))
            tops.append(Vector((x, y, zz)))
        for a, b in zip(tops, tops[1:]):
            for h, sag in ((height - 0.15, 0.25), (height * 0.5, 0.15)):
                pts = [a.lerp(b, t) + Vector((0, 0, h - sag * 4 * t * (1 - t))) for t in (i / 6 for i in range(7))]
                A.tube(mb, pts, 0.03, 4, 1, cap_end=False)
        return L.mesh_object(name, mb, [L.M("M_Bois_Sombre"), L.M("M_Corde")], self.coll(cat), tuple(tops[0]),
                             props={"collider": "mesh", "role": "garde-corps de corde"})

    def post(self, name, x, y, z=None, height=1.6, cat="WOODEN_STRUCTURES", rot=0.0, **kw):
        mb, mats = P.post_builder(height=height, **kw)
        zz = self.gz(x, y) if z is None else z
        return L.mesh_object(name, mb.translate((x, y, zz)), mats, self.coll(cat), (x, y, zz), (0.0, 0.0, rot),
                             props={"collider": "capsule"})

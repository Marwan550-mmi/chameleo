"""Étape 09 — collisions simplifiées COL_* (masquées au rendu, exportées dans niveau_02_collisions.fbx).

- sols marchables : copie simplifiée (faces coplanaires fusionnées) de chaque île ;
- éléments interactifs, plateformes, rochers-appuis : enveloppe convexe individuelle ;
- rochers, colonnes, menhirs… : enveloppes convexes fusionnées par zone ;
- arbres et poteaux : cylindres fusionnés par zone ; structures (ponts, pontons, ruines) : copie simplifiée.
Relançable : supprime puis recrée la sous-collection COL_COLLISIONS.
"""
import importlib
import math
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2lib  # noqa: E402

importlib.reload(l2lib)
L = l2lib
bpy = L.bpy
import bmesh  # noqa: E402

TAG = "COL"
SKIP_COLLS = {"TEMPORARY_CHARACTERS", "CAMERA", "LIGHTING", "COLLISIONS", "PLAYER_SPAWNS"}


def zone_of(ob):
    return ob.get("zone") or (ob.name.split("_")[1] if ob.name.startswith("INT_") else ob.name[:2])


def add_bmesh(mb, bm):
    bm.verts.index_update()
    base = len(mb.verts)
    for v in bm.verts:
        mb.vert(v.co)
    for f in bm.faces:
        mb.face([base + v.index for v in f.verts])


def hull_into(mb, ob):
    bm = bmesh.new()
    mw = ob.matrix_world
    for v in ob.data.vertices:
        bm.verts.new(mw @ v.co)
    if len(bm.verts) >= 4:
        res = bmesh.ops.convex_hull(bm, input=bm.verts)
        leftovers = [g for g in dict.fromkeys(res["geom_interior"] + res["geom_unused"]) if isinstance(g, bmesh.types.BMVert)]
        bmesh.ops.delete(bm, geom=leftovers, context="VERTS")
        add_bmesh(mb, bm)
    bm.free()


def simplified_into(mb, ob, angle=5.0):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.transform(ob.matrix_world)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(angle), verts=bm.verts[:], edges=bm.edges[:])
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    add_bmesh(mb, bm)
    bm.free()


def cylinder_into(mb, base, radius, height, sides=8):
    ring_b = [mb.vert((base.x + radius * math.cos(math.tau * k / sides), base.y + radius * math.sin(math.tau * k / sides), base.z)) for k in range(sides)]
    ring_t = [mb.vert((base.x + radius * math.cos(math.tau * k / sides), base.y + radius * math.sin(math.tau * k / sides), base.z + height)) for k in range(sides)]
    for k in range(sides):
        k1 = (k + 1) % sides
        mb.face((ring_b[k], ring_b[k1], ring_t[k1], ring_t[k]))
    mb.face(ring_t)
    mb.face(ring_b[::-1])


def finish(name, mb, coll, kind):
    if not mb.faces:
        return None
    ob = L.mesh_object(name, mb, [], coll, (0.0, 0.0, 0.0), props={"collider": kind})
    ob.display_type = "WIRE"
    ob.hide_render = True
    return ob


def level_objects():
    out = []
    for cat in L.CATEGORIES:
        if cat in SKIP_COLLS:
            continue
        out.extend(o for o in L.category(cat).all_objects if o.type == "MESH")
    return out


def main():
    L.reset_tag(TAG)
    coll = L.tagged("COLLISIONS", TAG)
    bpy.context.view_layer.update()
    merged = {}
    made = 0
    for ob in level_objects():
        kind = ob.get("collider", "none")
        zone = zone_of(ob)
        if zone == "Z0" or kind in ("none", "trigger"):
            continue
        if ob.get("walkable") == 1 and ob.name[:2] in ("Z1", "Z2", "Z3", "Z4", "Z5"):
            mb = L.MeshBuilder()
            simplified_into(mb, ob)
            made += bool(finish(f"COL_{ob.name}", mb, coll, "mesh"))
        elif ob.name.startswith("INT_") or ob.name.startswith(f"{zone}_Plateforme"):
            mb = L.MeshBuilder()
            hull_into(mb, ob)
            made += bool(finish(f"COL_{ob.name}", mb, coll, "convex"))
        elif kind == "convex":
            hull_into(merged.setdefault((zone, "Rochers_Colonnes"), L.MeshBuilder()), ob)
        elif kind == "capsule":
            tall = any(k in ob.name for k in ("Arbre", "Pin"))
            cylinder_into(merged.setdefault((zone, "Troncs_Poteaux"), L.MeshBuilder()), ob.matrix_world.translation,
                          0.35 if tall else 0.18, 3.5 if tall else max(1.2, ob.dimensions.z))
        elif kind == "mesh":
            simplified_into(merged.setdefault((zone, "Structures"), L.MeshBuilder()), ob)
    for (zone, label), mb in sorted(merged.items()):
        made += bool(finish(f"COL_{zone}_{label}", mb, coll, "mesh"))
    L.save()
    return {"objets_COL": made, "triangles": sum(len(o.data.polygons) for o in coll.objects)}


RESULT = main()

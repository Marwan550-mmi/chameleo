"""Étape 10 — vérifications : noms, échelles, spawns, textures manquantes, taille du .blend,
largeur des chemins, objets qui flottent, modificateurs restants, nombre de triangles.

Ne modifie rien : renvoie un rapport (dict) affiché par le MCP.
"""
import importlib
import os
import re
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2layout  # noqa: E402
import l2lib  # noqa: E402

for _mod in (l2lib, l2layout):
    importlib.reload(_mod)
L, Y = l2lib, l2layout
bpy = L.bpy
Vector = L.Vector

DEFAULT_NAMES = re.compile(r"^(Cube|Plane|Sphere|Cylinder|Cone|Torus|Empty|Camera|Light|Curve|Text|Icosphere)(\.\d+)?$")
SUFFIX = re.compile(r"\.\d{3}$")
FLOAT_EXEMPT = ("Autel_Cristal", "Herbes", "Fleurs", "Lianes", "Algues", "Nenuphar", "Lotus", "Lucioles", "Roseaux_Eau", "Pont",
                "Ponton", "Suspendu", "Rocher_Berge", "Rocher_Bord", "Rocher_Isole", "Roche_Source", "Banc", "Garde_Corps")


def check_names(obs):
    return sorted(o.name for o in obs if DEFAULT_NAMES.match(o.name) or SUFFIX.search(o.name))


def check_scales(obs):
    return sorted(o.name for o in obs if any(abs(s - 1.0) > 1e-4 for s in o.scale))


def check_spawns():
    expected = [f"SPAWN_{i:02d}" for i in range(1, 5)] + [f"SPAWN_Z{z}_{i:02d}" for z in range(1, 6) for i in range(1, 5)]
    return [n for n in expected if bpy.data.objects.get(n) is None]


def check_missing_files():
    return [img.filepath for img in bpy.data.images
            if img.source == "FILE" and img.filepath and not os.path.exists(bpy.path.abspath(img.filepath))]


def check_path_width(ground):
    """Largeur marchable perpendiculaire au parcours principal (hors traversées d'eau ou de vide)."""
    narrow = []
    for a, b in zip(Y.MAIN_PATH, Y.MAIN_PATH[1:]):
        A, B = Vector(a), Vector(b)
        d = Vector((B.x - A.x, B.y - A.y, 0.0))
        if d.length < 1e-3:
            continue
        side = Vector((-d.y, d.x, 0.0)).normalized()
        for t in (0.25, 0.5, 0.75):
            p = A.lerp(B, t)
            centre = ground.z(p.x, p.y)
            if centre is None or abs(centre - p.z) > 0.8:
                continue

            def side_ok(q, c=centre):
                zz = ground.z(q.x, q.y)
                return zz is not None and abs(zz - c) < 0.6
            if not all(side_ok(p + side * s * Y.PATH_MIN_WIDTH / 2) for s in (-1, 1)):
                narrow.append((round(p.x, 1), round(p.y, 1)))
    return narrow


def check_steps(ground, max_step=0.45):
    """Dénivelés brusques le long du parcours principal (hors traversées d'eau ou de vide)."""
    steps = []
    for a, b in zip(Y.MAIN_PATH, Y.MAIN_PATH[1:]):
        A, B = Vector(a), Vector(b)
        n = max(2, int((B - A).length / 0.5))
        prev = None
        for i in range(n + 1):
            p = A.lerp(B, i / n)
            g = ground.z(p.x, p.y)
            if g is None or abs(g - p.z) > 1.2:
                prev = None
                continue
            if prev is not None and abs(g - prev) > max_step:
                steps.append((round(p.x, 1), round(p.y, 1), round(g - prev, 2)))
            prev = g
    return steps


def check_floating(ground):
    floating = []
    for coll_name in ("VEGETATION", "ROCKS", "WOODEN_STRUCTURES"):
        for ob in L.category(coll_name).all_objects:
            if ob.type != "MESH" or ob.parent is not None or ob.name.startswith("Z0_"):
                continue
            if any(k in ob.name for k in FLOAT_EXEMPT):
                continue
            x, y, z = ob.matrix_world.translation
            g = ground.z(x, y)
            if g is not None and z - g > 0.35:
                floating.append((ob.name, round(z - g, 2)))
    return floating


def main():
    bpy.context.view_layer.update()
    obs = list(L.level_root().all_objects)
    ground = L.Ground([L.category("TERRAIN")])
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in obs
               if o.type == "MESH" and not o.name.startswith("COL_") and not o.hide_render)
    path = bpy.data.filepath
    return {
        "objets_niveau": len(obs),
        "noms_par_defaut_ou_suffixes": check_names(obs),
        "echelles_non_appliquees": check_scales(obs),
        "spawns_manquants": check_spawns(),
        "textures_manquantes": check_missing_files(),
        "chemins_trop_etroits": check_path_width(ground),
        "marches_infranchissables": [s for s in check_steps(ground) if abs(s[2]) > Y.JUMP_HEIGHT_MAX],
        "sauts_volontaires_sur_le_parcours": len([s for s in check_steps(ground) if abs(s[2]) <= Y.JUMP_HEIGHT_MAX]),
        "objets_flottants": check_floating(ground),
        "modificateurs_restants": sorted(o.name for o in obs if o.type == "MESH" and len(o.modifiers)),
        "triangles_rendus": tris,
        "taille_blend_Mo": round(os.path.getsize(path) / 1e6, 2) if path and os.path.exists(path) else None,
    }


RESULT = main()

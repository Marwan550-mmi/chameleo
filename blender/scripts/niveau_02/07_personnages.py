"""Étape 07 — personnages provisoires (capsules) et points d'apparition.

TEMPORARY_CHARACTERS : PLAYER_01, PLAYER_02, BOT_01, BOT_02 (capsules ~1 m, rayon 0,35 m, regard vers +Y).
PLAYER_SPAWNS : SPAWN_01..04 au départ de la zone 1 et checkpoints SPAWN_Z<n>_01..04 au début de chaque zone.
Relançable : supprime puis recrée les sous-collections CHR_*.
"""
import importlib
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)
import l2assets  # noqa: E402
import l2layout  # noqa: E402
import l2lib  # noqa: E402
import l2props  # noqa: E402

for _mod in (l2lib, l2layout, l2assets, l2props):
    importlib.reload(_mod)
L, Y, P = l2lib, l2layout, l2props

TAG = "CHR"
CHARACTERS = (  # objet, couleur, personnage (fiche), pouvoir
    ("PLAYER_01", "Orange", "Caléo", "Force"),
    ("PLAYER_02", "Bleu", "Caléa", "Anticiper le danger"),
    ("BOT_01", "Vert", "Caléon", "Bouclier"),
    ("BOT_02", "Violet", "Caléane", "Révéler les solutions"),
)


def build_spawns(ground):
    coll = L.tagged("PLAYER_SPAWNS", TAG)
    made = []
    for group, points in Y.SPAWNS.items():
        zone = "Z1" if group == "SPAWN" else group.split("_")[1]
        for i, (x, y) in enumerate(points):
            name = f"{group}_{i + 1:02d}"
            z = ground.z(x, y, Y.SPAWN_Z[group])
            role = "point d'apparition au départ du niveau" if group == "SPAWN" else f"checkpoint de début de zone {zone[1]}"
            L.empty(name, coll, (x, y, z), display="ARROWS", size=0.8,
                    props={"role": role, "zone": zone, "emplacement": i + 1, "regard": "+Y Blender = sens du parcours"})
            made.append(name)
    return made


def build_characters(ground):
    coll = L.tagged("TEMPORARY_CHARACTERS", TAG)
    for (name, color, who, power), (x, y) in zip(CHARACTERS, Y.SPAWNS["SPAWN"]):
        z = ground.z(x, y, Y.Z1_GROUND)
        mb = P.capsule_builder(radius=Y.CHAR_RADIUS, height=Y.CHAR_HEIGHT)
        L.mesh_object(name, mb.translate((x, y, z)), [L.M(f"M_Perso_{color}"), L.M("M_Blanc")], coll, (x, y, z),
                      props={"role": "personnage provisoire (capsule) à remplacer par le modèle définitif",
                             "personnage": who, "couleur": color, "pouvoir": power, "collider": "capsule",
                             "hauteur_m": Y.CHAR_HEIGHT, "rayon_m": Y.CHAR_RADIUS})


def main():
    L.reset_tag(TAG)
    ground = L.Ground([L.category("TERRAIN")])
    spawns = build_spawns(ground)
    build_characters(ground)
    L.save()
    return {"spawns": len(spawns), "personnages": [c[0] for c in CHARACTERS]}


RESULT = main()

"""Scénario coopératif du niveau 4 — La canopée (simulation spatiale dans Blender). Voir scenario_n2.py."""
import bpy
from mathutils import Vector

LEVEL = "niveau_04"
CAPSULES = ("PLAYER_01", "PLAYER_02", "BOT_01", "BOT_02")   # Caléo, Caléa, Caléon, Caléane
FOLIAGE_TINT = "Vert"
FLEX = "INT_Z1_BrancheFlexible"
BRIDGE = "INT_Z4_PontDeCorde"
NAMES = ("Caleo", "Calea", "Caleon", "Caleane")
CAM_OFFSETS = {"Z1": (12.0, -6.0, 16.0), "Z2": (14.0, -3.0, 14.0), "Z3": (6.0, -11.0, 17.0),
               "Z4": (13.0, -4.0, 15.0), "Z5": (0.0, -12.0, 17.0)}   # = l4base.CAM_ROOMS


def solid_leaves():
    rows = {}
    for ob in bpy.data.objects:
        if ob.name.startswith("INT_Z1_Feuille_") and ob.get("solide") == 1:
            rows[int(ob.name.split("_")[3])] = ob.name
    return [rows[k] for k in sorted(rows)]


LEAVES = solid_leaves()
RULES = {
    FLEX: lambda ch, st, p: f"tenu:{FLEX}" in st,
    BRIDGE: lambda ch, st, p: "tenu:INT_Z4_Treuil" in st or "tenu:INT_Z4_AncrageStable" in st,
    "TRIGGER_Z2_Rafale": lambda ch, st, p: "anticipe:TRIGGER_Z2_Rafale" in st or f"protege:{ch.name}" in st,
    "TRIGGER_Z4_Rafale": lambda ch, st, p: "anticipe:TRIGGER_Z4_Rafale" in st or f"protege:{ch.name}" in st,
    "TRIGGER_Z3_Impact": lambda ch, st, p: "plongeon" not in st or f"abri:{ch.name}" in st or f"protege:{ch.name}" in st,
}
for _leaf in LEAVES:
    RULES[_leaf] = (lambda name: lambda ch, st, p: f"revele:{name}" in st)(_leaf)


def G(p):
    return ("goto", p)


def W(*pts):
    return ("walk", list(pts))


def J(p):
    return ("jump", p)


def under(refuge):
    """Place sous le feuillage-abri : centre de la feuille, écarté de la tige."""
    col = bpy.data.objects.get("COL_" + refuge) or bpy.data.objects[refuge]
    bb = [col.matrix_world @ Vector(c) for c in col.bound_box]
    c = sum(bb, Vector()) / 8
    stem = bpy.data.objects[refuge].location
    d = Vector((c.x - stem.x, c.y - stem.y, 0.0))
    spot = c if d.length > 0.8 else stem + (d.normalized() if d.length > 1e-3 else Vector((1, 0, 0))) * 0.8
    return (round(spot.x, 2), round(spot.y, 2))


OFFS = {"Caleane": (-0.6, 0.55), "Caleo": (0.6, 0.55), "Calea": (-0.6, -0.55), "Caleon": (0.6, -0.55)}

# ---------------------------------------------------------------------------------------------- salle 1
SPOTS = {"Caleane": (-0.55, 0.2), "Caleon": (0.55, 0.2), "Calea": (-0.55, -0.6), "Caleo": (0.55, -0.6)}  # (latéral, avancée)


def _leaf_xy(name):
    return bpy.data.objects[name].location.xy.copy()


def hop(a_xy, b_name, n):
    """Saut d'une feuille (ou du bord de T1) vers la suivante : on part du bord avant, on atterrit au bord arrière."""
    b = _leaf_xy(b_name)
    d = (b - a_xy).normalized()
    perp = Vector((-d.y, d.x))
    lat, fwd = SPOTS[n]
    take = a_xy + d * (0.9 + fwd * 0.5) + perp * lat * 0.8
    land = b - d * (0.5 - fwd) + perp * lat * 0.8
    return W((take.x, take.y)), J((land.x, land.y))


_z1 = [("arrivée au bord nord de T1, face aux feuilles",
        {"Caleane": G((-3.0, 9.6)), "Caleon": G((-1.8, 9.6)), "Calea": G((-3.0, 8.6)), "Caleo": G((-1.8, 8.6))})]
prev = Vector((-2.4, 9.0))
for i, leaf in enumerate(LEAVES):
    color = bpy.data.objects[leaf]["couleur"]
    _z1.append((f"Caléane révèle la feuille solide de la rangée {i + 1}", {"Caleane": ("reveal", [leaf])}))
    _z1.append((f"les quatre sautent sur la rangée {i + 1} en prenant la couleur {color} pendant le saut",
                {n: (lambda w, j: [w, ("color", color), j])(*hop(prev, leaf, n)) for n in ("Caleane", "Caleon", "Calea", "Caleo")}))
    prev = _leaf_xy(leaf)
_z1 += [
    ("Caléo abaisse la branche à la langue et la tient (Force)",
     {"Caleo": ("hold", FLEX, "INT_Z1_BrancheFlexible_Pliee", "tongue", "INT_Z1_BrancheFlexible_Bout")}),
    ("Caléane, Caléa et Caléon montent sur T2 par la branche",
     {"Caleane": G((-5.4, 39.4)), "Calea": G((-2.0, 39.0)), "Caleon": G((-3.6, 39.2))}),
    ("relais : Caléon retient la branche à la langue, Caléo monte",
     {"Caleon": ("hold", FLEX, None, "tongue", (-3.6, 34.2, 33.1)), "Caleo": [("release", FLEX), G((-0.8, 40.4))]}),
    ("récompense sur T2", {"Caleon": [("release", FLEX), G((0.6, 44.0))], "Caleane": G((-0.2, 41.8)),
                           "Calea": G((1.4, 42.6)), "Caleo": G((0.8, 40.6))}),
]
Z1 = {"id": "Z1", "titre": "Les feuilles-couleurs", "spawn": "SPAWN_Z1", "beats": _z1}

# ---------------------------------------------------------------------------------------------- salle 2
_z2 = [("Caléo prend position au pied de la catapulte",
        {"Caleo": [G((-1.5, 52.6)), ("hold", "INT_Z2_BrancheCatapulte", None, "contact")],
         "Caleon": G((-3.0, 51.2)), "Calea": G((-4.4, 52.6)), "Caleane": G((-0.6, 50.0))})]
for n, spot in (("Caleon", (3.4, 71.4)), ("Calea", (0.0, 71.6)), ("Caleane", (-1.2, 73.6))):
    _z2.append((f"Caléo propulse {n} vers T3",
                {n: [G((-1.5, 54.8)), ("launch", "Caleo", "INT_Z2_BrancheCatapulte", "INT_Z2_Catapulte_Arrivee", 4.0), G(spot)]}))
_z2 += [
    ("Caléa annonce l'accalmie ; Caléo se balance à l'accroche jusqu'à la branche basse de T3",
     {"Calea": ("anticipate", ["TRIGGER_Z2_Rafale"]),
      "Caleo": [("release", "INT_Z2_BrancheCatapulte"), G((0.3, 53.4)), ("swing", "INT_Z2_Accroche_01", (1.0, 61.6)), G((2.4, 69.8))]}),
]
Z2 = {"id": "Z2", "titre": "Saut de cime en cime", "spawn": "SPAWN_Z2", "beats": _z2}

# ---------------------------------------------------------------------------------------------- salle 3
REFUGES = {"Caleo": "INT_Z3_Refuge_01", "Calea": "INT_Z3_Refuge_02", "Caleane": "INT_Z3_Refuge_03", "Caleon": "INT_Z3_Refuge_04"}
Z3 = {"id": "Z3", "titre": "Le rôdeur des nuages", "spawn": "SPAWN_Z3", "beats": [
    ("Caléa repère le rapace qui va plonger", {"Calea": [G((7.5, 70.8)), ("anticipate", ["TRIGGER_Z3_Impact"])]}),
    ("les quatre prennent la teinte du feuillage et se cachent sous les abris",
     {n: [("color", FOLIAGE_TINT), G(under(r)), ("hide", r)] for n, r in REFUGES.items()}),
    ("le rapace plonge : tous sont à couvert", {"Calea": ("state_on", "plongeon")}),
    ("nouveau plongeon : Caléon couvre Caléo qui traverse la zone d'impact",
     {"Caleon": [G((12.8, 80.4)), ("shield", ["Caleon"])], "Caleo": [G((11.8, 79.0)), ("state_off", "abri:Caleo")]}),
    ("Caléon protège Caléo pendant le plongeon", {"Caleon": ("shield", ["Caleo"])}),
    ("fin du plongeon : en route vers le pont suspendu", {"Calea": ("state_off", "plongeon")}),
    ("traversée du pont suspendu vers T4",
     {"Caleo": G((-6.0, 104.2)), "Calea": G((-4.4, 104.0)), "Caleon": G((-2.8, 104.2)), "Caleane": G((-1.2, 104.6))}),
]}

# ---------------------------------------------------------------------------------------------- salle 4
Z4 = {"id": "Z4", "titre": "Le pont dans le vent", "spawn": "SPAWN_Z4", "beats": [
    ("Caléo tend le pont de corde au treuil",
     {"Caleo": [G((-1.6, 118.8)), ("hold", "INT_Z4_Treuil", None, "contact")],
      "Caleon": G((0.6, 118.4)), "Calea": G((1.8, 117.6)), "Caleane": G((-0.4, 117.4))}),
    ("Caléon déploie son bouclier contre les rafales", {"Caleon": ("shield", ["Caleon", "Calea", "Caleane"])}),
    ("les trois traversent ensemble sous le bouclier",
     {"Caleon": G((5.2, 141.6)), "Calea": G((3.8, 142.4)), "Caleane": G((7.4, 142.6))}),
    ("Caléane révèle l'ancrage stable", {"Caleane": ("reveal", ["INT_Z4_AncrageStable", "INT_Z4_Ancrage_01", "INT_Z4_Ancrage_02"])}),
    ("relais : Caléon fixe le pont à l'ancrage stable (langue), Caléo lâche le treuil",
     {"Caleon": ("hold", "INT_Z4_AncrageStable", None, "tongue"), "Caleo": ("release", "INT_Z4_Treuil")}),
    ("Caléa annonce l'accalmie, Caléo traverse",
     {"Calea": ("anticipate", ["TRIGGER_Z4_Rafale"]), "Caleo": G((6.2, 144.0))}),
    ("en route vers la souche monumentale",
     {"Caleon": [("release", "INT_Z4_AncrageStable"), G((1.0, 178.4))], "Caleo": G((-3.0, 179.0)),
      "Calea": G((-1.0, 178.4)), "Caleane": G((3.0, 179.0))}),
]}

# ---------------------------------------------------------------------------------------------- salle 5
Z5 = {"id": "Z5", "titre": "Les couleurs se répandent sur toute la forêt", "spawn": "SPAWN_Z5", "beats": [
    ("chacun rejoint son socle autour de la source",
     {"Caleo": [G((0.0, 183.4)), ("hold", "INT_Z5_Socle_Orange", None, "contact")],
      "Calea": [G((-6.6, 190.0)), ("hold", "INT_Z5_Socle_Bleu", None, "contact")],
      "Caleon": [G((0.0, 196.6)), ("hold", "INT_Z5_Socle_Vert", None, "contact")],
      "Caleane": [G((6.6, 190.0)), ("hold", "INT_Z5_Socle_Violet", None, "contact")]}),
]}

ROOMS = [Z1, Z2, Z3, Z4, Z5]

COOP = {
    FLEX: "Caléo l'abaisse à la langue (Force) depuis la 5e rangée et la tient ; Caléon la retient à la langue depuis T2 pour que Caléo monte",
    "INT_Z2_BrancheCatapulte": "Caléo propulse ses trois frères vers T3, puis traverse seul par l'accroche au signal de Caléa",
    "INT_Z2_Accroche_01": "balancier vers la branche basse de T3 ; Caléa annonce l'accalmie entre deux rafales",
    "INT_Z3_Rapace": "Caléa repère le plongeon ; les quatre se cachent sous les abris à la teinte du feuillage ; Caléon couvre celui qui est à découvert",
    BRIDGE: "Caléo le tend au treuil ; Caléon protège les traversants des rafales ; Caléane révèle l'ancrage stable ; "
            "Caléon y fixe le pont à la langue pour que Caléo traverse, au signal de Caléa",
    "INT_Z5_Source": "les quatre se placent chacun près de leur socle autour de la source",
}

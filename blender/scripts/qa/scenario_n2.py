"""Scénario coopératif du niveau 2 — Les chutes d'émeraude (simulation spatiale dans Blender).

Chaque salle : temps forts (« beats ») ; dans un temps, chaque personnage enchaîne ses actions.
Actions : walk, jump, leap (saut lié), glide (passage par la langue), tongue, hold/release, reveal,
anticipate, shield, color. Les règles conditionnent dangers et surfaces (couleur, maintien, révélation).
"""
from mathutils import Vector

LEVEL = "niveau_02"
CAPSULES = ("PLAYER_01", "PLAYER_02", "BOT_01", "BOT_02")   # Caléo, Caléa, Caléon, Caléane
WATER_TINT = "Vert"                                         # teinte de l'eau émeraude (camouflage en salle 3)
NEN_SUR = Vector((1.5, 13.5))
PLATFORM = "INT_Z2_PlateformeGlissante"
LOG = "INT_Z1_RondinPoussable"
ROCKS = [f"INT_Z4_RocherAppui_{i:02d}" for i in range(1, 5)]
PADS = [f"INT_Z3_Nenuphar_{i:02d}" for i in range(1, 8)]

RULES = {
    "TRIGGER_Z1_Courant_Violet": lambda ch, st, p: ch.color == "Violet" or (p.xy - NEN_SUR).length < 1.3,
    "TRIGGER_Z1_Courant_Bleu": lambda ch, st, p: False,          # courant fort : seul le rondin permet de passer
    "TRIGGER_Z1_Courant_Vert": lambda ch, st, p: ch.color == "Vert",
    "TRIGGER_Z3_Vague": lambda ch, st, p: p.z > 6.8 or ch.color == WATER_TINT or f"protege:{ch.name}" in st,
    "TRIGGER_Z4_Courant": lambda ch, st, p: False,
    "INT_Z1_NenupharSur": lambda ch, st, p: "revele:INT_Z1_NenupharSur" in st,
    "INT_Z1_Nenuphar_01": lambda ch, st, p: False,
    "INT_Z1_Nenuphar_02": lambda ch, st, p: False,
    "INT_Z1_Nenuphar_03": lambda ch, st, p: False,
    PLATFORM: lambda ch, st, p: f"tenu:{PLATFORM}" in st,
    LOG: lambda ch, st, p: f"tenu:{LOG}" in st,
}
for _r in ROCKS:
    RULES[_r] = (lambda name: lambda ch, st, p: f"revele:{name}" in st)(_r)


def W(*pts):
    return ("walk", list(pts))


def J(p):
    return ("jump", p)


def LEAP(p, partner):
    return ("leap", p, partner)


def rock(i, side):
    return (ROCKS[i - 1], 0.45 * side, 0.0)


def G(p):
    return ("goto", p)


def spread(names_xy):
    return {n: G(p) for n, p in names_xy.items()}


# ---------------------------------------------------------------------------------------------- salle 1
Z1 = {"id": "Z1", "titre": "Le courant coloré", "spawn": "SPAWN_Z1", "beats": [
    ("arrivée au courant violet", spread({"Caleane": (3.4, 10.3), "Calea": (1.0, 10.1), "Caleon": (4.6, 10.2), "Caleo": (1.0, 8.9)})),
    ("Caléane révèle le nénuphar sûr", {"Caleane": ("reveal", ["INT_Z1_NenupharSur"])}),
    ("traversée : nénuphar sûr (Caléa, Caléo) et gué violet (Caléane, Caléon)",
     {"Calea": [J(("INT_Z1_NenupharSur", -0.45, 0.0)), J((1.0, 17.4))],
      "Caleo": [G((1.0, 10.1)), J(("INT_Z1_NenupharSur", 0.45, 0.0)), J((2.2, 18.4))],
      "Caleane": [("color", "Violet"), W((3.4, 15.4)), J((3.4, 17.6))],
      "Caleon": [("color", "Violet"), W((4.6, 15.4)), J((4.6, 17.8))]}),
    ("Caléo pousse le rondin en travers du courant bleu",
     {"Caleo": [G((-9.5, 16.0)), ("hold", LOG, "INT_Z1_RondinPoussable_Arrivee", "contact", (LOG, 0.0, -4.0)), W((-9.5, 22.9))],
      "Calea": G((-7.6, 22.4)), "Caleane": G((-11.4, 22.4)), "Caleon": G((-7.6, 20.6))}),
    ("les trois traversent sur le rondin retenu par Caléo",
     {"Calea": [W((-9.5, 24.0), (-9.5, 29.6)), J((-8.0, 31.6))],
      "Caleane": [W((-9.5, 24.0), (-9.5, 29.6)), J((-11.0, 31.6))],
      "Caleon": [W((-9.5, 24.0), (-9.5, 29.6)), J((-9.5, 32.0))]}),
    ("relais : Caléon retient le rondin à la langue, Caléo traverse",
     {"Caleon": ("hold", LOG, None, "tongue", (-9.5, 30.0, 0.0)),
      "Caleo": [("release", LOG), W((-9.5, 24.0), (-9.5, 29.6)), J((-10.2, 33.4))]}),
    ("courant vert : tous prennent la teinte et passent le gué",
     {"Caleon": [("release", LOG), ("color", "Vert"), G((1.0, 37.2)), W((1.0, 42.4)), J((1.0, 44.8))],
      "Calea": [("color", "Vert"), G((0.0, 37.2)), W((0.0, 42.4)), J((0.0, 44.8))],
      "Caleane": [("color", "Vert"), G((2.0, 37.2)), W((2.0, 42.4)), J((2.0, 44.8))],
      "Caleo": [("color", "Vert"), G((-4.4, 37.2)), W((-4.4, 42.4)), J((-4.4, 44.8))]}),
    ("récompense puis montée vers la salle 2",
     {"Caleo": [G((0.5, 49.0)), G((-21.0, 69.4))], "Calea": [G((2.0, 49.5)), G((-19.0, 69.4))],
      "Caleon": [G((3.5, 49.0)), G((-17.0, 69.4))], "Caleane": [G((2.0, 51.2)), G((-15.0, 69.4))]}),
]}

# ---------------------------------------------------------------------------------------------- salle 2
_glide = [("tongue", "INT_Z2_Piton_01_Accroche")]
Z2 = {"id": "Z2", "titre": "Pont de langues sur la chute", "spawn": "SPAWN_Z2", "beats": [
    ("Caléo stabilise la plateforme glissante",
     {"Caleo": [G((-7.9, 68.5)), ("hold", PLATFORM, None, "contact", (PLATFORM, -1.2, 0.0))],
      "Caleon": G((-10.0, 67.2)), "Calea": G((-11.5, 69.4)), "Caleane": G((-10.0, 70.0))}),
    ("Caléon s'accroche au piton et passe", {"Caleon": [W((-6.0, 67.4), (-3.2, 67.4))] + _glide + [("glide", [(6.4, 66.9)])]}),
    ("Caléa passe à son tour", {"Calea": [W((-6.0, 68.4), (-3.2, 68.4))] + _glide + [("glide", [(7.8, 66.2)])]}),
    ("Caléane passe à son tour", {"Caleane": [W((-6.0, 69.4), (-3.2, 69.4))] + _glide + [("glide", [(6.6, 70.0)])]}),
    ("relais : Caléon retient la plateforme à la langue, Caléo passe",
     {"Caleon": [G((5.4, 67.3)), ("hold", PLATFORM, None, "tongue", (-2.8, 67.6, 4.1))],
      "Caleo": [("release", PLATFORM), W((-6.0, 68.6), (-3.2, 68.6))] + _glide + [("glide", [(7.8, 69.6)])]}),
    ("en route vers le bassin",
     {"Caleon": [("release", PLATFORM), G((4.0, 106.0))], "Caleo": G((0.4, 106.0)), "Calea": G((1.6, 106.0)), "Caleane": G((7.0, 106.0))}),
]}

# ---------------------------------------------------------------------------------------------- salle 3
def _pad(i, side):
    return (PADS[i], 0.45 * side, 0.0)


_z3 = [
    ("Caléa observe la patrouille du gardien depuis le ponton",
     {"Calea": [G((4.0, 107.6)), ("anticipate", ["PATH_Z3_Gardien", "INT_Z3_TrajetGardien"])],
      "Caleane": G((2.8, 106.6)), "Caleon": G((5.2, 106.6)), "Caleo": G((4.0, 105.4))}),
    ("les quatre prennent la teinte de l'eau (camouflage)", {n: ("color", WATER_TINT) for n in ("Caleo", "Calea", "Caleon", "Caleane")}),
]
for k in range(len(PADS) + 2):
    beat = {}
    if k < len(PADS):
        beat.update({"Caleon": J(_pad(k, -1)), "Caleo": J(_pad(k, 1))})
    elif k == len(PADS):
        beat.update({"Caleon": J((2.8, 130.8)), "Caleo": J((4.4, 130.8))})
    if 1 <= k <= len(PADS):
        beat.update({"Caleane": J(_pad(k - 1, -1)), "Calea": J(_pad(k - 1, 1))})
    elif k == len(PADS) + 1:
        beat.update({"Caleane": J((2.6, 132.2)), "Calea": J((4.6, 132.2))})
    _z3.append((f"progression par paires, immobiles entre deux passages du gardien ({k + 1})", beat))
    if k == 2:
        _z3.append(("Caléo bouge trop tôt : la vague le vise, Caléon le protège", {"Caleon": ("shield", ["Caleo"])}))
_z3.append(("montée vers la grande traversée",
            spread({"Caleo": (-3.0, 151.6), "Calea": (-1.0, 151.6), "Caleon": (1.0, 151.6), "Caleane": (3.0, 151.6)})))
Z3 = {"id": "Z3", "titre": "Le gardien invisible du bassin", "spawn": "SPAWN_Z3", "beats": _z3}

# ---------------------------------------------------------------------------------------------- salle 4
BANK_N = {"Caleane": (1.2, 184.0), "Caleon": (-1.2, 184.0), "Calea": (-2.4, 184.6), "Caleo": (2.4, 184.6)}
TAKEOFF = (0.9, 158.3)
_z4 = [
    ("arrivée sur la rive sud ; Caléo ancre la chaîne fraternelle",
     {"Caleo": [G((-1.0, 157.9)), ("hold", "INT_Z4_Chaine_Ancrage_Sud", None, "contact")],
      "Caleane": G(TAKEOFF), "Caleon": G((-0.6, 156.2)), "Calea": G((2.4, 156.8))}),
    ("Caléane révèle le 1er rocher et s'y élance, tenue par Caléo",
     {"Caleane": [("reveal", [ROCKS[0]]), LEAP(rock(1, 1), "Caleo"), ("reveal", [ROCKS[1]])]}),
    ("Caléon rejoint le 1er rocher (tenu par Caléo)", {"Caleon": [G(TAKEOFF), LEAP(rock(1, -1), "Caleo")]}),
    ("Caléane passe au 2e rocher (tenue par Caléon) et révèle le 3e",
     {"Caleane": [LEAP(rock(2, 1), "Caleon"), ("reveal", [ROCKS[2]])]}),
    ("Caléon suit (tenu par Caléane)", {"Caleon": LEAP(rock(2, -1), "Caleane")}),
    ("Caléane passe au 3e rocher et révèle le 4e", {"Caleane": [LEAP(rock(3, 1), "Caleon"), ("reveal", [ROCKS[3]])]}),
    ("Caléa rejoint le 1er rocher (tenue par Caléo)", {"Calea": [G(TAKEOFF), LEAP(rock(1, -1), "Caleo")]}),
    ("Caléon passe au 3e rocher", {"Caleon": LEAP(rock(3, -1), "Caleane")}),
    ("Caléane passe au 4e rocher", {"Caleane": LEAP(rock(4, 1), "Caleon")}),
    ("Caléo lâche l'ancre et rejoint Caléa sur le 1er rocher",
     {"Caleo": [("release", "INT_Z4_Chaine_Ancrage_Sud"), G(TAKEOFF), LEAP(rock(1, 1), "Calea")]}),
    ("Caléa passe au 2e rocher (tenue par Caléo)", {"Calea": LEAP(rock(2, -1), "Caleo")}),
    ("Caléo suit au 2e rocher", {"Caleo": LEAP(rock(2, 1), "Calea")}),
    ("Caléon passe au 4e rocher", {"Caleon": LEAP(rock(4, -1), "Caleane")}),
    ("Caléane atteint la rive nord (tenue par Caléon)", {"Caleane": LEAP(BANK_N["Caleane"], "Caleon")}),
    ("Caléa passe au 3e rocher", {"Calea": LEAP(rock(3, -1), "Caleo")}),
    ("Caléo passe au 3e rocher", {"Caleo": LEAP(rock(3, 1), "Calea")}),
    ("Caléon atteint la rive nord", {"Caleon": LEAP(BANK_N["Caleon"], "Caleane")}),
    ("Caléa passe au 4e rocher", {"Calea": LEAP(rock(4, -1), "Caleo")}),
    ("Caléo passe au 4e rocher", {"Caleo": LEAP(rock(4, 1), "Calea")}),
    ("Caléa atteint la rive nord (tenue par Caléon)", {"Calea": LEAP(BANK_N["Calea"], "Caleon")}),
    ("Caléo atteint la rive nord (tenu par Caléane)", {"Caleo": LEAP(BANK_N["Caleo"], "Caleane")}),
    ("montée vers la source", spread({"Caleo": (-2.6, 226.2), "Calea": (-0.9, 226.2), "Caleon": (0.9, 226.2), "Caleane": (2.6, 226.2)})),
]
Z4 = {"id": "Z4", "titre": "La grande traversée", "spawn": "SPAWN_Z4", "beats": _z4}

# ---------------------------------------------------------------------------------------------- salle 5
Z5 = {"id": "Z5", "titre": "La source des couleurs", "spawn": "SPAWN_Z5", "beats": [
    ("chacun rejoint son socle autour de la source",
     {"Caleo": [G((0.0, 229.8)), J("INT_Z5_Socle_Orange")], "Calea": [G((-6.2, 236.0)), J("INT_Z5_Socle_Bleu")],
      "Caleane": [G((6.2, 236.0)), J("INT_Z5_Socle_Violet")], "Caleon": [G((7.2, 237.0)), G((0.0, 242.2)), J("INT_Z5_Socle_Vert")]}),
]}

ROOMS = [Z1, Z2, Z3, Z4, Z5]

# Rôles coopératifs inscrits sur les objets (propriété « coop », exportée dans le FBX)
COOP = {
    "INT_Z1_NenupharSur": "Caléane révèle le nénuphar sûr (≤ 8 m) ; les autres le franchissent en deux sauts de 1,4 m",
    "TRIGGER_Z1_Courant_Violet": "gué : traversée en prenant la teinte violette (Bouton Couleur), sortie d'un saut de 0,85 m",
    "TRIGGER_Z1_Courant_Vert": "gué : traversée en prenant la teinte verte, sortie d'un saut de 0,85 m",
    LOG: "Caléo (Force) pousse le rondin et le retient pendant que les 3 autres passent ; Caléon le retient ensuite "
         "à la langue depuis la rive nord pour que Caléo passe",
    PLATFORM: "Caléo la stabilise à la charnière ; les 3 autres passent par le piton ; Caléon la retient à la langue "
              "depuis la corniche est pour que Caléo passe",
    "INT_Z2_Piton_01": "accroche de langue à 8,4 m du bout de la plateforme : chacun s'y tire pour franchir le vide",
    "INT_Z3_PoissonOmbre": "Caléa anticipe la patrouille (≤ 16 m) et donne le rythme ; teinte de l'eau = Vert ; "
                           "Caléon protège d'une vague le frère qui a bougé trop tôt (≤ 2,5 m)",
    "INT_Z4_Chaine": "Caléo ancre la chaîne ; Caléane révèle les rochers un par un et ouvre la marche ; chaque saut "
                     "(≤ 6 m) est tenu par un frère posé sur un rocher ou une rive",
    "INT_Z5_Source": "les quatre se placent chacun sur leur socle autour de la source",
}

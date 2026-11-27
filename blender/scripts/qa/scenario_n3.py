"""Scénario coopératif du niveau 3 — Les grottes de cristal (simulation spatiale dans Blender). Voir scenario_n2.py."""
LEVEL = "niveau_03"
CAPSULES = ("PLAYER_01", "PLAYER_02", "BOT_01", "BOT_02")   # Caléo, Caléa, Caléon, Caléane
BRIDGE = "INT_Z1_PontCristal"
ALL = ["Caleo", "Calea", "Caleon", "Caleane"]

RULES = {
    BRIDGE: lambda ch, st, p: ("tenu:INT_Z1_Cristal_Violet" in st or "tenu:INT_Z1_CristalRelais" in st) and ch.color == "Violet",
    "TRIGGER_Z3_Chasse": lambda ch, st, p: "chasse" not in st or f"camoufle:{ch.name}" in st or f"protege:{ch.name}" in st,
    "TRIGGER_Z3_Attaque": lambda ch, st, p: "attaque" not in st or f"protege:{ch.name}" in st,
}


def G(p):
    return ("goto", p)


def J(p):
    return ("jump", p)


Z1 = {"id": "Z1", "titre": "Cristaux de couleur", "spawn": "SPAWN_Z1", "beats": [
    ("arrivée devant les quatre cristaux", {"Caleane": G((1.5, 10.2)), "Caleo": G((2.6, 10.8)), "Calea": G((-1.5, 9.8)), "Caleon": G((-0.2, 9.2))}),
    ("Caléane révèle le cristal à activer", {"Caleane": ("reveal", ["INT_Z1_Cristal_Violet"])}),
    ("Caléo tient le cristal violet : le pont se matérialise", {"Caleo": ("hold", "INT_Z1_Cristal_Violet", None, "contact")}),
    ("les trois prennent la teinte violette et traversent",
     {"Caleane": [("color", "Violet"), G((-1.2, 24.2))], "Calea": [("color", "Violet"), G((1.0, 25.0))],
      "Caleon": [("color", "Violet"), G((5.0, 23.3))]}),
    ("relais : Caléon tient le cristal relais, Caléo passe en violet",
     {"Caleon": ("hold", "INT_Z1_CristalRelais", None, "contact"),
      "Caleo": [("release", "INT_Z1_Cristal_Violet"), ("color", "Violet"), G((0.0, 26.0))]}),
    ("Caléo brise le cristal qui bloque le couloir",
     {"Caleon": [("release", "INT_Z1_CristalRelais"), G((2.2, 36.0))], "Caleo": [G((0.0, 39.4)), ("smash", "INT_Z1_CristalBloquant")],
      "Calea": G((-2.2, 36.0)), "Caleane": G((0.0, 34.6))}),
    ("récompense puis couloir vers le gouffre", {n: G((x, 50.5)) for n, x in zip(ALL, (-3.0, -1.0, 1.0, 3.0))}),
]}

Z2 = {"id": "Z2", "titre": "Gouffre & stalactite", "spawn": "SPAWN_Z2", "beats": [
    ("Caléon s'accroche à la stalactite et se balance au-dessus du vide",
     {"Caleon": [G((0.0, 55.3)), ("swing", "INT_Z2_Stalactite_Accroche", (0.0, 68.4)), G((-2.6, 70.6))],
      "Caleo": G((-2.4, 53.0)), "Calea": G((2.4, 53.0)), "Caleane": G((0.0, 52.0))}),
    ("Caléa et Caléane suivent par la même stalactite",
     {"Calea": [G((0.0, 55.3)), ("swing", "INT_Z2_Stalactite_Accroche", (0.8, 68.4)), G((2.6, 70.6))],
      "Caleane": [G((0.0, 55.3)), ("swing", "INT_Z2_Stalactite_Accroche", (-0.8, 68.4)), G((-4.2, 69.0))]}),
    ("Caléo passe à son tour", {"Caleo": [G((0.0, 55.3)), ("swing", "INT_Z2_Stalactite_Accroche", (0.0, 68.4)), G((1.2, 69.4))]}),
]}
for n, spot in (("Caleon", (1.2, 74.6)), ("Calea", (2.6, 77.0)), ("Caleane", (-2.4, 77.0))):
    Z2["beats"].append((f"Caléo lance {n} vers la corniche haute",
                        {n: [G((-0.2, 68.3)), ("launch", "Caleo", "INT_Z2_PointDeLancer", "INT_Z2_Lancer_Arrivee", 2.5), G(spot)]}))
Z2["beats"] += [
    ("Caléon hisse Caléo à la langue", {"Caleon": G((1.0, 73.2)), "Caleo": [G((0.0, 71.6)), ("climb", (0.0, 73.0), "Caleon")]}),
    ("traversée du sentier obscur, en file, guidés par les cristaux", {n: G((x, 111.5)) for n, x in zip(ALL, (-3.0, -1.0, 1.0, 3.0))}),
]

NICHE_SPOTS = {"Caleo": ("Orange", (-9.3, 115.0)), "Caleane": ("Bleu", (9.3, 121.5)), "Caleon": ("Vert", (-9.3, 128.0)),
               "Calea": ("Violet", (9.3, 134.5))}
Z3 = {"id": "Z3", "titre": "La chose qui vit dans le noir", "spawn": "SPAWN_Z3", "beats": [
    ("Caléa repère le prédateur : bulle « ! » et lueur", {"Calea": ("anticipate", ["PATH_Z3_Predateur", "INT_Z3_Alerte"])}),
    ("chacun gagne une niche et prend la teinte de ses cristaux",
     {n: [G(spot), ("color", color), ("hide", f"INT_Z3_Niche_{color}")] for n, (color, spot) in NICHE_SPOTS.items()}),
    ("le prédateur fait sa ronde : tous fondus dans la paroi", {"Calea": ("state_on", "chasse")}),
    ("fin de la ronde : tous rejoignent la sortie",
     {"Calea": [("state_off", "chasse", "camoufle:Caleo", "camoufle:Calea", "camoufle:Caleon", "camoufle:Caleane"), G((1.3, 146.0))],
      "Caleo": G((-1.3, 146.0)), "Caleon": G((0.0, 146.6)), "Caleane": G((0.0, 147.9))}),
    ("attaque surprise : la bulle de lumière de Caléon protège les quatre",
     {"Caleon": ("shield", ALL), "Caleo": ("state_on", "attaque")}),
    ("en route vers l'abîme", {n: G((x, 145.0)) for n, x in zip(ALL, (-3.0, -1.0, 1.0, 3.0))}),
]}

Z4 = {"id": "Z4", "titre": "Le pont vivant", "spawn": "SPAWN_Z4", "beats": [
    ("Caléo s'arc-boute au roc d'ancrage", {"Caleo": [G((-0.6, 149.2)), ("hold", "INT_Z4_Ancrage", None, "contact")],
                                             "Calea": G((0.8, 148.4)), "Caleon": G((2.2, 147.6)), "Caleane": G((-2.2, 147.4))}),
    ("la chaîne fraternelle se tend au-dessus de l'abîme",
     {"Calea": ("hang", (0.4, 154.0, 4.6)), "Caleon": ("hang", (1.3, 158.7, 4.6)), "Caleane": ("hang", (2.2, 164.3, 4.6)),
      "Caleo": ("chain", ALL)}),
    ("Caléane révèle le levier-cristal et le saisit",
     {"Caleane": [("reveal", ["INT_Z4_LevierCristal"]), ("hold", "INT_Z4_LevierCristal", None, "contact")]}),
    ("Caléo tire la chaîne : le pont de pierre remonte de l'abîme",
     {"Caleo": ("hold", "INT_Z4_PontPierre", "INT_Z4_PontPierre_Leve", "chain")}),
    ("la chaîne se replie sur la corniche nord ; Caléo traverse le pont",
     {"Caleane": [("release", "INT_Z4_LevierCristal"), ("glide", [(0.9, 165.6)]), G((3.6, 168.4))], "Caleon": ("glide", [(0.6, 167.6)]),
      "Calea": ("glide", [(-1.4, 167.0)]), "Caleo": [("release", "INT_Z4_Ancrage"), G((-0.4, 169.6))]}),
    ("en route vers la grotte de la fusion", {n: G((x, 172.0)) for n, x in zip(ALL, (-3.0, -1.0, 1.0, 3.0))}),
]}

Z5 = {"id": "Z5", "titre": "Fusion de lumière", "spawn": "SPAWN_Z5", "beats": [
    ("chacun rejoint son socle autour du cœur de lumière",
     {"Caleo": [G((0.0, 183.6)), J("INT_Z5_Socle_Orange")], "Calea": [G((-7.2, 191.0)), J("INT_Z5_Socle_Bleu")],
      "Caleane": [G((7.2, 191.0)), J("INT_Z5_Socle_Violet")], "Caleon": [G((-4.6, 196.4)), G((0.0, 198.2)), J("INT_Z5_Socle_Vert")]}),
    ("fusion : tous les cristaux de la grotte se rallument", {"Caleo": ("state_on", "fusion")}),
]}

ROOMS = [Z1, Z2, Z3, Z4, Z5]

COOP = {
    BRIDGE: "Caléane révèle le bon cristal ; Caléo le tient ; les trois autres passent en violet ; Caléon tient le cristal relais pour que Caléo passe",
    "INT_Z1_CristalBloquant": "Caléo le brise (Force) pour ouvrir le couloir",
    "INT_Z2_Stalactite_Accroche": "Caléon se balance le premier ; les autres suivent au même ancrage",
    "INT_Z2_PointDeLancer": "Caléo lance ses trois frères sur la corniche haute ; Caléon le hisse ensuite à la langue",
    "INT_Z3_Predateur": "Caléa le repère (bulle « ! ») ; chacun se fond dans une niche à sa teinte ; à la sortie, la bulle de Caléon protège les quatre",
    "INT_Z4_LevierCristal": "Caléo ancre et tire ; Caléa et Caléon forment les maillons ; Caléane révèle et saisit le levier",
    "INT_Z5_Coeur": "les quatre se placent sur leur socle : la grotte se rallume",
}

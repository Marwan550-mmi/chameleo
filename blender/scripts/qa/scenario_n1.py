"""Scénario coopératif du niveau 1 — La grande forêt (simulation spatiale dans Blender). Voir scenario_n2.py.
Axe de progression : +X (disposition de la greybox de l'équipe)."""
LEVEL = "niveau_01"
CAPSULES = ("PLAYER_01", "PLAYER_02", "BOT_01", "BOT_02")   # Caléo, Caléa, Caléon, Caléane
ALL = ["Caleo", "Calea", "Caleon", "Caleane"]
OR, BL = "INT_Z1_Plateforme_Orange", "INT_Z1_Plateforme_Bleu"

RULES = {
    BL: lambda ch, st, p: ch.color == "Bleu" and f"revele:{BL}" in st,
    OR: lambda ch, st, p: ch.color == "Orange" and f"revele:{OR}" in st and (ch.name == "Caleo" or f"tenu:{OR}" in st),
    "INT_Z1_Plateforme_Vert": lambda ch, st, p: False,
    "INT_Z1_Plateforme_Violet": lambda ch, st, p: False,
    "TRIGGER_Z3_Repere": lambda ch, st, p: "chasse" not in st or f"camoufle:{ch.name}" in st or f"protege:{ch.name}" in st,
}
CAM_OFFSETS = {k: (0.0, -13.0, 15.0) for k in ("Z1", "Z2", "Z3", "Z4", "Z5")}


def G(p):
    return ("goto", p)


def J(p):
    return ("jump", p)


SPOT = {"Caleane": (-0.55, 0.5), "Caleon": (0.55, 0.5), "Calea": (-0.55, -0.5), "Caleo": (0.55, -0.5)}

Z1 = {"id": "Z1", "titre": "Apprendre — la couleur", "spawn": "SPAWN_Z1", "beats": [
    ("arrivée au bord du ruisseau", {"Caleane": G((-3.0, 1.8)), "Caleo": G((-3.4, 3.4)), "Calea": G((-4.4, 0.6)), "Caleon": G((-4.4, 2.6))}),
    ("Caléane révèle la bonne plateforme : la bleue brille", {"Caleane": ("reveal", [BL])}),
    ("les quatre prennent le bleu et sautent sur la plateforme bleue",
     {n: [("color", "Bleu"), J((BL, dx, dy))] for n, (dx, dy) in SPOT.items()}),
    ("Caléane révèle la plateforme suivante : l'orange", {"Caleane": ("reveal", [OR])}),
    ("Caléo passe le premier en orange et stabilise la plateforme orange",
     {"Caleo": [("color", "Orange"), J((OR, 0.55, -0.5)), ("hold", OR, None, "contact")]}),
    ("les trois le rejoignent en orange", {n: [("color", "Orange"), J((OR, dx, dy))] for n, (dx, dy) in SPOT.items() if n != "Caleo"}),
    ("tous gagnent l'autre rive ; Caléo passe le dernier",
     {"Caleane": J((9.8, 2.6)), "Caleon": J((9.8, 1.2)), "Calea": J((10.6, 3.6)), "Caleo": [("release", OR), J((10.8, 0.6))]}),
    ("en route vers la salle 2", {n: G((23.0, y)) for n, y in zip(ALL, (-3.0, -1.0, 1.0, 3.0))}),
]}

Z2 = {"id": "Z2", "titre": "Combiner — langue & lancer", "spawn": "SPAWN_Z2", "beats": [
    ("Caléon s'accroche à la branche : point d'ancrage", {"Caleon": [G((28.6, 2.2)), ("hold", "INT_Z2_Branche", None, "tongue", "INT_Z2_Branche")],
                                                          "Calea": G((26.0, 3.0)), "Caleo": G((27.6, -1.4)), "Caleane": G((26.4, 0.4))}),
    ("Caléo soulève Caléane et la lance par-dessus le trou",
     {"Caleane": [G((28.2, 0.4)), ("launch", "Caleo", "INT_Z2_PointDeLancer", "INT_Z2_Lancer_Arrivee", 6.5)]}),
    ("Caléane actionne le levier : le pont-levis s'abaisse",
     {"Caleane": [G((39.2, 2.2)), ("hold", "INT_Z2_Pont", "INT_Z2_Pont_Abaisse", "contact", "INT_Z2_Levier")]}),
    ("le pont est formé : le groupe passe ensemble",
     {"Caleon": [("release", "INT_Z2_Branche"), G((37.0, -1.0))], "Caleo": G((37.0, 1.0)), "Calea": G((38.4, -2.4))}),
    ("en route vers la clairière", {n: G((44.5, y)) for n, y in zip(ALL, (-3.0, -1.0, 1.0, 3.0))}),
]}

ZONES = {"Caleo": ("Bleu", (47.0, -3.6)), "Calea": ("Orange", (47.0, 3.6)), "Caleane": ("Vert", (55.0, 3.6)), "Caleon": ("Violet", (55.0, -3.6))}
Z3 = {"id": "Z3", "titre": "Danger — ennemi invisible", "spawn": "SPAWN_Z3", "beats": [
    ("Caléa repère l'esprit invisible : bulle « ! »", {"Calea": ("anticipate", ["PATH_Z3_Ronde", "INT_Z3_Alerte"])}),
    ("chacun gagne une zone du sous-bois et prend sa teinte",
     {n: [G(spot), ("color", c), ("blend", f"INT_Z3_Zone_{c}")] for n, (c, spot) in ZONES.items()}),
    ("ronde de l'esprit : tous camouflés, immobiles", {"Calea": ("state_on", "chasse")}),
    ("Caléa est repérée en bougeant ; Caléon accourt sous son bouclier",
     {"Calea": ("state_off", "camoufle:Calea"), "Caleon": [("shield", ["Caleon"]), G((48.0, 2.2))]}),
    ("Caléon la protège le temps qu'elle se recache", {"Caleon": ("shield", ["Caleon", "Calea"]), "Calea": ("blend", "INT_Z3_Zone_Orange")}),
    ("Caléon regagne sa zone sous son bouclier", {"Caleon": [G((55.0, -3.6)), ("blend", "INT_Z3_Zone_Violet")]}),
    ("fin de la ronde : passerelle vers le ravin",
     {"Calea": [("state_off", "chasse"), G((68.0, -0.6))], "Caleo": G((68.0, -1.8)), "Caleon": G((68.0, 0.6)), "Caleane": G((68.0, 1.8))}),
]}

Z4 = {"id": "Z4", "titre": "Coopérer — chaîne fraternelle", "spawn": "SPAWN_Z4", "beats": [
    ("Caléane révèle le bon levier de l'autre côté du ravin", {"Caleane": [G((75.6, 0.4)), ("reveal", ["INT_Z4_Levier_01"])]}),
    ("chaîne fraternelle : Caléon ancre Caléa, qui tient Caléo", {"Caleon": G((74.2, 1.8)), "Calea": G((75.6, 2.0)), "Caleo": G((75.4, 3.1))}),
    ("Caléo s'élance au-dessus du ravin, tenu par la chaîne", {"Caleo": ("leap", (81.5, 2.9), "Calea")}),
    ("Caléo actionne le bon levier : le pont-levis s'abaisse",
     {"Caleo": [G((83.2, 3.6)), ("hold", "INT_Z4_Pont", "INT_Z4_Pont_Abaisse", "contact", "INT_Z4_Levier_01")]}),
    ("le groupe traverse", {"Caleon": G((84.6, -1.4)), "Calea": G((85.6, 0.0)), "Caleane": G((84.6, 3.6))}),
    ("en route vers la clairière finale", {n: G((98.0, y)) for n, y in zip(ALL, (-1.8, -0.6, 0.6, 1.8))}),
]}

Z5 = {"id": "Z5", "titre": "Salle finale — Fusion", "spawn": "SPAWN_Z5", "beats": [
    ("chacun rejoint son socle autour du cœur de la forêt",
     {"Caleo": [G((112.0, 0.0)), J("INT_Z5_Socle_Orange")], "Calea": [G((116.6, 6.0)), J("INT_Z5_Socle_Bleu")],
      "Caleon": [G((116.6, -6.0)), J("INT_Z5_Socle_Vert")], "Caleane": [G((124.0, 1.4)), J("INT_Z5_Socle_Violet")]}),
    ("fusion : les couleurs de la forêt se rallument", {"Caleo": ("state_on", "fusion")}),
]}

ROOMS = [Z1, Z2, Z3, Z4, Z5]

COOP = {
    BL: "Caléane la révèle ; les quatre passent en bleu",
    OR: "Caléane la révèle ; Caléo y passe le premier en orange et la stabilise ; les autres le rejoignent",
    "INT_Z2_Branche": "Caléon s'y accroche (ancrage) pendant que Caléo lance Caléane par-dessus le trou",
    "INT_Z2_Levier": "Caléane, lancée de l'autre côté, l'actionne : le pont-levis se forme pour le groupe",
    "INT_Z3_Esprit": "Caléa le repère (bulle « ! ») ; chacun se fond dans une zone à sa teinte ; Caléon protège celle qui est repérée",
    "INT_Z4_Levier_01": "Caléane le révèle ; Caléon ancre la chaîne, Caléa tient Caléo qui franchit le ravin et l'actionne",
    "INT_Z5_Coeur": "les quatre se placent sur leur socle : les couleurs de la forêt se rallument",
}

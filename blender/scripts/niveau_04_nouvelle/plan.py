"""Plan de « L'archipel des vents » : positions partagées par le décor, les interactifs et Unity (Unity : (x, z, y))."""

# îles : centre (x, y), rayons, hauteur du sol, profondeur du rocher
ISLES = {
    "Z1": (0.0, 0.0, 12.0, 11.0, 0.0, 13.0),       # l'île du Moulin
    "Z1b": (0.0, 27.0, 6.2, 5.2, 0.0, 8.0),        # le palier
    "Z3": (0.0, 65.0, 11.5, 10.0, 0.0, 12.0),      # l'île de la Poulie
    "Z4": (0.0, 92.0, 14.0, 11.8, 7.0, 15.0),      # le pré des Moutons
    "Z5": (0.0, 125.0, 14.0, 12.5, 7.0, 15.0),     # le plateau des Phares
    "Z6": (0.0, 215.0, 18.0, 17.0, 16.0, 17.0),    # l'œil de l'orage
}
SPAWN = {
    1: [(-2.4, -7.6, 0), (-0.8, -8.4, 0), (0.8, -8.4, 0), (2.4, -7.6, 0)],
    2: [(-1.8, 26.6, 0), (-0.6, 25.6, 0), (0.8, 25.6, 0), (2.0, 26.6, 0)],
    3: [(-1.8, 59.2, 0), (-0.6, 58.2, 0), (0.8, 58.2, 0), (2.0, 59.2, 0)],
    4: [(-1.8, 84.6, 7), (-0.6, 83.6, 7), (0.8, 83.6, 7), (2.0, 84.6, 7)],
    5: [(-1.8, 116.6, 7), (-0.6, 115.6, 7), (0.8, 115.6, 7), (2.0, 116.6, 7)],
    6: [(-1.8, 139.6, 7), (-0.6, 138.6, 7), (0.8, 138.6, 7), (2.0, 139.6, 7)],
    7: [(-1.8, 202.6, 16), (-0.6, 201.6, 16), (0.8, 201.6, 16), (2.0, 202.6, 16)],
}
# 1 : moulin, pierre qui le bloque, trois départs de vent
MILL = (-6.4, 4.6)
MILL_HUB = (-6.4, 2.35, 5.6)
STONE = (-4.1, 1.9)
LAUNCH = [(-0.6, 8.0), (3.4, 7.6), (7.0, 5.6)]
# 2 : disque qui penche, pont de toile
DISC = (0.0, 40.6, 6.8)
CLOTH = (47.3, 56.0)
# 3 : poulie, plateau (gauche) et panier (droite)
LIFT, BASKET, WHEEL_Z = (-3.7, 77.6), (3.7, 77.6), 13.2
PLANKS = [(5.2, 70.6), (7.6, 67.4), (8.0, 63.2)]   # planches à bascule
# 4 : arche du bord et marches de nuage
GATE = (0.0, 102.2)
STEPS = [(0.0, 104.4 + 1.9 * i) for i in range(5)]
SHEEP = [(-6.5, 90.5), (-2.5, 95.0), (4.5, 89.0), (8.2, 94.6), (-9.0, 96.4)]
# 5 : cercle de la foudre et phares
RING = (0.0, 123.0, 5.6)
LIGHTS = [(-10.6, 123.6), (-5.6, 133.0), (9.8, 129.0)]    # le ponton reste visible au milieu
DOCK = (136.6, 143.0)
# finale
EYE = (0.0, 215.0, 16.0)
SAILS = [(-10.5, 216.0), (-4.6, 224.5), (4.6, 224.5), (10.5, 216.0)]
SEA = -26.0

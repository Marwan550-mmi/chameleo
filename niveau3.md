# Contexte
On développe **Chameleo**, un jeu coopératif d'aventure/plateforme sur Unity (C#). Quatre frères et sœurs caméléons, **2 à 4 joueurs**. Le jeu tourne sur une TV, chaque joueur utilise son téléphone comme manette (connexion téléphone hors périmètre pour l'instant).

Vue : **3D avec caméra plongeante, style Biped**. Monde 3D, déplacements libres sur X/Z + saut, caméra qui suit le groupe et dézoome pour garder tous les joueurs à l'écran. Une **ombre bien visible sous chaque caméléon** pour lire la hauteur des sauts.

Tu as accès à Unity via MCP. Utilise-le pour créer les scènes, les GameObjects et les scripts, et pour lire la console.

# Personnages
| Perso | Couleur | Pouvoir |
|---|---|---|
| Caléo | Orange | Force : briser certains cristaux, tirer un levier seul |
| Caléa | Bleu | Anticiper le danger : bulle « ! » au-dessus d'elle quand un danger est proche |
| Caléon | Vert | Bouclier : absorbe un coup pour lui ou un frère proche, long temps de recharge |
| Caléane | Violet | Révéler : fait briller un indice (pas la solution complète) |

# Contrôles (identiques au futur téléphone)
Joystick (déplacement), Saut, Langue, Camouflage, Pouvoir. Pas de bouton pour lancer.
- **Langue** : s'accrocher à un point d'ancrage (se tirer vers lui ou se balancer), attraper un autre caméléon pour le tirer, tirer un levier.
- **Camouflage** : le perso prend la couleur du cristal ou de la paroi qu'il touche, tant que le bouton est maintenu.

Simulation clavier avec le nouvel Input System :
| Action | J1 | J2 |
|---|---|---|
| Déplacement | ZQSD | Flèches |
| Saut | Espace | Pavé num 0 |
| Langue | E | Pavé num 1 |
| Camouflage | A | Pavé num 2 |
| Pouvoir | R | Pavé num 3 |

J3 et J4 sur manette si branchées. Mets les entrées derrière une interface `IPlayerInput` (`Move`, `JumpPressed`, `TonguePressed`, `CamouflageHeld`, `PowerPressed`) pour brancher les téléphones plus tard sans toucher au gameplay.

**Debug obligatoire** : au lancement, un écran permet de choisir quels persos sont présents (2, 3 ou 4) et qui les contrôle. Une touche (Tab) permet à J1 de passer d'un perso à l'autre pour tester tous les pouvoirs seul.

# Règle de conception du niveau
Les actions communes (déplacement, saut, langue, camouflage) **suffisent toujours** pour finir chaque salle à 2 joueurs, avec n'importe quels persos. Un pouvoir donne un raccourci ou évite une pénalité : sans ce perso, la salle est plus longue, jamais bloquée.

# Jauge d'affection
Jauge commune au groupe. Elle monte **uniquement pendant les actions d'entraide** : tenir un pont pour un frère, tirer ou rattraper un frère avec la langue, protéger avec le bouclier, chaîne fraternelle, tirer un levier à deux. Elle ne monte pas quand on finit une salle.

# Niveau 3 : Les grottes de cristal
Ambiance : grotte sombre, cristaux lumineux. La couleur matérialise les ponts, la lumière révèle les dangers. Pour l'instant : primitives Unity, couleurs unies, lumières simples. Aucun asset externe.

## Salle 1 · Cristaux de couleur
- **Base** : cristaux de plusieurs couleurs autour d'un gouffre. Un pont de cristal à peine visible n'apparaît que si un joueur a pris sa couleur (Camouflage près du bon cristal) **et** se tient sur un socle. Il tient le pont pendant que l'autre traverse. Un 2e socle de l'autre côté permet de faire passer le premier. Une mauvaise couleur ne fait rien.
- **Caléane** : son pouvoir fait briller le contour du pont dans la bonne couleur quelques secondes.
- **Caléo** : Force brise un cristal qui bloque un raccourci. Sans lui, détour par des plateformes sur le côté.
- **Affection** : tenir le pont pour un frère.

## Salle 2 · Gouffre & stalactite
- **Base** : se balancer au-dessus du vide en s'accrochant à une stalactite avec la langue. Pour monter sur une corniche haute, le premier arrivé attrape l'autre avec la langue et le tire. Puis traversée dans le noir, guidée par la lueur des cristaux, avec des plateformes qui s'effondrent et des stalactites qui tombent (leur ombre au sol les annonce).
- **Caléa** : bulle « ! » près des plateformes fragiles. Sans elle, elles tombent et on repart du dernier checkpoint.
- **Caléon** : le bouclier protège le groupe des stalactites. Sans lui, on esquive.
- **Affection** : tirer un frère sur la corniche, rattraper un frère qui tombe.

## Salle 3 · La chose qui vit dans le noir
- **Base** : un prédateur invisible patrouille. Au premier contact, le joueur est repoussé et le prédateur apparaît une seconde. Un joueur camouflé contre une paroi de cristal n'est pas détecté. On repère le prédateur grâce à une légère déformation de l'air et à un son.
- **Caléa** : la bulle « ! » n'apparaît **qu'après le premier coup reçu** dans la salle, puis prévient quand le prédateur approche.
- **Caléon** : le bouclier absorbe un seul coup, pour lui ou un frère proche, avec un long temps de recharge.
- **Affection** : se camoufler côte à côte pendant le passage du prédateur, protéger un frère.

## Salle 4 · Le pont vivant
- **Base** :
  1. **Chaîne fraternelle** : le joueur A s'accroche à un cristal suspendu avec sa langue. Le joueur B saute, s'agrippe à A avec sa langue, se balance et atteint l'autre bord. À 3 ou 4, la chaîne est plus longue et plus facile.
  2. **Levier** : 3 leviers-cristaux sur un pilier au milieu du gouffre, à portée de langue des deux côtés, un seul bon. Il faut deux joueurs qui le tirent en même temps avec la langue, un de chaque côté. Le pont de pierre se lève pour tous. Un mauvais levier fait trembler les plateformes un instant.
- **Caléane** : le bon levier s'illumine.
- **Caléo** : Force lui permet de tirer le levier seul.
- **Affection** : chaîne fraternelle, levier tiré à deux.

## Salle finale · Fusion
- Si la jauge n'est pas pleine en arrivant, une petite zone propose quelques actions d'entraide pour la remplir. La fin n'est jamais bloquée.
- Jauge pleine → les caméléons fusionnent en une entité arc-en-ciel. Les 4 actions (Déplacement, Saut, Langue, Couleur) sont réparties entre les joueurs présents : 1 chacun à 4, un joueur en a 2 à 3, 2 chacun à 2.
- L'entité doit rallumer les cristaux de la salle : sauter vers des plateformes, toucher des cristaux en hauteur avec la langue, prendre leur couleur. Tous les cristaux rallumés = fin du niveau.

# Contraintes techniques
- Travaille uniquement dans `Assets/Chameleo_Niveau3/`. Ne modifie rien d'autre.
- Code C# propre, sans commentaires, noms en anglais, un script par responsabilité.
- Après chaque étape, vérifie la console Unity et corrige les erreurs avant de continuer.

# Ordre de travail
Avant de coder, inspecte le projet (version Unity, render pipeline, Input System) et propose-moi un plan. **Attends ma validation**, puis avance étape par étape et attends mon OK entre chaque étape :
1. Base : caméléon contrôlable (déplacement, saut, ombre), caméra plongeante qui cadre le groupe, écran debug de sélection des persos.
2. Langue + chaîne fraternelle dans une scène de test isolée (c'est la mécanique la plus risquée).
3. Camouflage, pouvoirs des 4 persos, jauge d'affection.
4. Salles 1 à 4, dans l'ordre.
5. Salle finale et fusion.

À la fin de chaque étape, donne un résumé court de ce qui marche et de ce qui reste approximatif.
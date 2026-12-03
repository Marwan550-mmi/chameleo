# Niveau 3 — Les grottes de cristal : notes de production

Fichier : `blender/levels/niveau_03.blend` (scène `Chameleo_Niveau03`, Blender 5.3, EEVEE). Le fichier existant était la scène par défaut de Blender (cube, caméra, lumière) : le niveau a été construit entièrement. Référence : fiche Figma « Niveau 3 — Les grottes de cristal (détaillé) » (« Lumière · Prudence » : l'obscurité et les cristaux lumineux ; la couleur matérialise les ponts, la lumière révèle les dangers) et ses 5 illustrations.

Générateur : `blender/scripts/niveau_03/` (`00_setup.py`, `01_grotte.py`, `02_salles.py`, `03_finitions.py`, base `l3base.py`), qui réutilise les bibliothèques du niveau 2. Chaque script est relançable. Rendus : `03_finitions.py` avec `RENDUS = [1..8]`.

## Direction artistique
Grotte sombre (monde bleu nuit presque noir), colonnes basaltiques facettées en parois, falaises plongeant à −40 m sur un fond d'abîme lumineux (eau bleue, brume), arches rocheuses et stalactites, cascades souterraines, piliers de fond garnis de cristaux. La lumière vient des cristaux (orange, bleu, vert, violet), des cristaux-guides cyan, des lanternes chaudes et d'appoints doux par salle (lisibilité du jeu). Bloom renforcé.

## Dimensions
| Salle | Sol (m) | Où |
|---|---|---|
| Départ + Z1 — Cristaux de couleur | 0 | corniche de départ (y −12 → 13,8) ; gouffre de 7 m ; corniche nord (y 21 → 56) avec le couloir (6 m de large) |
| Z2 — Gouffre & stalactite | 0 → −0,6 → 3,2 | gouffre de 11 m (y 56 → 67) ; corniche basse (−0,6) au pied d'une paroi de 3,8 m ; corniche haute (3,2) ; sentier obscur de 2,6 m de large (3,2 → 4) |
| Z3 — La chose qui vit dans le noir | 4 | caverne de 22 × 42 m (y 108 → 150), 4 niches de cristaux dans les parois |
| Z4 — Le pont vivant | 4 | abîme de 14 m sans appui (y 150 → 164) ; corniche nord |
| Z5 — Fusion de lumière | 4 | plateau circulaire Ø 22 m, centre (0, 191) |

Gabarits (comme les niveaux 2 et 4) : marche 0,35 m, saut ≤ 2 m / ≤ 1 m, langue 9 m, chaîne 6 m par maillon, capsules de 1 m (rayon 0,35 m).
- **Z1** : le gouffre (7 m) ne se franchit que par le pont de cristal (3 m de large).
- **Z2** : anneau de la stalactite à 8,3 m du bord (langue 9 m) ; balancier symétrique jusqu'à la corniche basse ; lancer de Caléo jusqu'à la corniche haute (+3,8 m) ; hissage à la langue (paroi 3,8 m ≤ 6 m).
- **Z4** : chaîne de 3 maillons de 4,7 à 5,7 m (≤ 6 m) de Caléo (ancre) à Caléane (levier) ; le pont de pierre remonte de 12 m.

## Éléments interactifs et placeholders
| Objet | Rôle |
|---|---|
| `INT_Z1_Cristal_<couleur>` | 4 cristaux sur piédestaux ; `bon = 1` pour le violet (matériau `M_Cristal_Sur_Violet`, nœud « Revele ») |
| `INT_Z1_PontCristal`, `INT_Z1_CristalRelais` | pont de cristal violet (n'existe que si un cristal violet est tenu, ne porte que les violets) ; cristal relais côté nord |
| `INT_Z1_CristalBloquant` | amas qui bloque le couloir : Caléo le brise |
| `INT_Z2_Stalactite` + `_Accroche` | stalactite (s'estompe devant la caméra) et anneau d'accroche de la langue |
| `INT_Z2_PointDeLancer`, `INT_Z2_Lancer_Arrivee` | lancer de Caléo vers la corniche haute |
| `Z2_Cristaux_Guides` | cristaux-guides qui tracent le sentier obscur |
| `INT_Z3_Niche_<couleur>` | niches de cristaux (`couleur`) : on s'y fond à la bonne teinte ; `camera_fade` |
| `INT_Z3_Predateur`, `PATH_Z3_Predateur`, `INT_Z3_TrajetPredateur`, `INT_Z3_Alerte` | prédateur, ronde, trajet et « ! » révélés par Caléa |
| `TRIGGER_Z3_Chasse`, `TRIGGER_Z3_Attaque`, `PLACEHOLDER_Z3_BulleBouclier` | zone de chasse, attaque surprise de la sortie, aperçu de la bulle de Caléon (2,5 m) |
| `INT_Z4_Ancrage`, `INT_Z4_LevierCristal`, `INT_Z4_PontPierre` + `_Leve`, `PATH_Z4_Chaine` | roc d'ancrage, levier-cristal révélable, pont de pierre (pose levée), tracé de la chaîne |
| `INT_Z5_Coeur`, `INT_Z5_Socle_<couleur>`, `Z5_Entite_ArcEnCiel` | cœur de lumière (éteint → arc-en-ciel), socles, entité arc-en-ciel |
| `TRIGGER_Z<n>_Vide`, `SPAWN_01…04`, `SPAWN_Z1…Z5_01…04` | chutes et checkpoints |
| `PLACEHOLDER_Z1…Z5_Recompense`, `PLACEHOLDER_Z5_<couleur>`, `PLACEHOLDER_Z5_Fusion` | à compléter (récompenses, actions J1–J4 de la finale, fusion) |

**Récompense finale « tous les cristaux de la grotte se rallument »** : les grands cristaux de la finale et des socles utilisent `M_Cristal_Eteint_<couleur>` (nœud « Revele » 0 → 1) ; le cœur passe de `M_Source_Eteinte` à `M_Source_Coloree`. Le fichier est livré éteint ; les rendus montrent l'état rallumé.

## Simulation coopérative (`blender/scripts/qa/`, voir `niveau_02_NOTES.md`)
`runpy.run_path("blender/scripts/qa/run_sim.py", init_globals={"NIVEAU": 3}, run_name="__main__")` : **5 salles sur 5, 0 échec, 0 personnage masqué**, recul caméra ×1,8 au maximum. Animation des capsules dans `QA_SIMULATION`, points de passage dans `blender/exports/niveau_03/niveau_03_points_de_passage.json`.

| Salle | Déroulé coopératif simulé |
|---|---|
| Z1 | Caléane **révèle** le cristal à activer parmi quatre ; Caléo le **tient** : le pont se matérialise ; Caléane, Caléa et Caléon passent en **violet** ; Caléon **relaie** en tenant le cristal relais ; Caléo passe ; Caléo **brise** le cristal qui bloque le couloir. |
| Z2 | Caléon se **balance** le premier à la stalactite, les autres suivent ; Caléo **lance** ses trois frères sur la corniche haute ; Caléon le **hisse** à la langue ; traversée en file du sentier obscur, guidés par les cristaux. |
| Z3 | Caléa **repère** le prédateur (bulle « ! ») ; chacun gagne une niche et prend la **teinte** de ses cristaux (Caléane bleu, Caléa violet) ; ronde : tous fondus dans la paroi ; à la sortie, **attaque surprise** : la bulle de lumière de Caléon **protège** les quatre. |
| Z4 | Caléo s'**arc-boute** au roc ; Caléa, Caléon et Caléane forment la **chaîne** au-dessus de l'abîme ; Caléane **révèle** et saisit le levier-cristal ; Caléo **tire** : le pont de pierre remonte ; la chaîne se replie, Caléo traverse. |
| Z5 | Chacun rejoint son socle ; fusion (placeholder). |

Corrections faites grâce à la simulation : amas de cristaux décoratifs regroupés dans un seul objet (une enveloppe convexe commune bouchait des corniches entières et le gouffre) → un objet par amas ; arrivée du balancier qui raclait le bord (corniche basse abaissée de 0,6 m) ; lancer qui accrochait l'arête de la corniche haute (point de lancer reculé) ; arches et stalactite devant la caméra (remontées de 4 m, `camera_fade`) ; cristal relais qui masquait son porteur (déplacé) ; graines aléatoires non reproductibles (`hash()` remplacé).

## Règles validées (27 novembre 2026)
- Le pont de cristal n'existe que tant qu'un cristal de sa couleur est tenu, et ne porte que les personnages de sa couleur.
- Un personnage dans une niche, immobile et à la teinte de ses cristaux, est invisible pour le prédateur.
- La bulle de Caléon (2,5 m) protège tous ceux qui sont dedans ; la chaîne fraternelle peut tenir à l'horizontale au-dessus du vide quand Caléo l'ancre (illustration de la fiche).

## Écarts et points à compléter
- Finale : actions J1–J4 (« Déplacement, Saut, Langue, Couleur ») et « Fusion » recopiées dans les placeholders, sans mécanique inventée.
- Salle 2 : la fiche dit « Caléon s'accroche » ; dans la simulation, chacun utilise ensuite la même stalactite (Bouton Langue commun).
- Import Unity : comme pour les niveaux 2 et 4 (FBX `blender/exports/niveau_03/`, Forward −Z / Up Y, `MeshCollider` sur les `COL_*`).

## Reprise artistique de décembre 2026 (nouvelle map 3 de la campagne Unity)

Ce niveau remplace dans la campagne l'ancienne map 3 Unity (décor GLB `Cameleo_Export/glb map 3`), qui reste dans le projet.
Fichier de travail : `blender/levels/niveau_03_reprise.blend`, copie de `Documents/Chaméléo/niveau_03.blend` (originaux intacts ; étapes dans
`levels/etapes/`). Script relançable : `blender/scripts/niveau_03/04_reprise.py` (sous-collections `REP_*`).

| Avant | Après |
|---|---|
| Sols violet uniforme | roche nuancée par facette (claire / sombre) |
| Grottes vides au sol | éclats de cristal aux quatre couleurs le long des parois, champignons lumineux, cailloux, flaques sombres qui reflètent les cristaux |
| — | veines de cristal lumineuses partant des parois ; veines cyan le long du sentier obscur (on voit où marcher sans éclairer la salle) |
| — | 20 stalagmites de lisière avec collision convexe (hors du parcours) |

Contrôles : simulation coopérative relancée : **5 salles sur 5, 0 échec, 0 personnage masqué** (recul caméra ≤ ×1,8) ; vérification de
`03_finitions.py` (passages étroits signalés : pont de cristal et sentier obscur, voulus). Exports : `blender/exports/niveau_03_reprise/`.

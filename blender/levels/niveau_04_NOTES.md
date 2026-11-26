# Niveau 4 — La canopée : notes de production

Fichier : `blender/levels/niveau_04.blend` (scène `Chameleo_Niveau04`, Blender 5.3, EEVEE). Référence : fiche Figma « Niveau 4 — La canopée (détaillé) » (textes + 5 illustrations). L'image du brief n'a pas été jointe ; la fiche Figma a servi de référence.

Générateur : `blender/scripts/niveau_04/` (`00_setup.py`, `01_foret.py`, `02_salles.py`, `03_finitions.py`), qui réutilise les bibliothèques du niveau 2. Chaque script est relançable. Rendus : `03_finitions.py` avec `RENDUS = [1..8]`.

## Dimensions
| Salle | Plancher (m) | Où |
|---|---|---|
| Départ + Z1 — Les feuilles-couleurs | 30 → 33 | arbre T1 (0, 0) → 5 rangées de 3 feuilles → branche flexible → arbre T2 (−6, 46) |
| Z2 — Saut de cime en cime | 33 → 36 | 10 m de vide entre T2 et T3 (4, 78) ; catapulte, accroche, branche basse de T3 |
| Z3 — Le rôdeur des nuages | 36 | plancher de T3 (anneau 5,75 → 12 m), 4 feuillages-abris, zone d'impact |
| Z4 — Le pont dans le vent | 38 → 40 | pont de corde de 20 m entre T4 (−4, 112) et T5 (6, 150) |
| Z5 — Finale | 48 | souche monumentale (0, 190), plateau Ø 27 m, au point culminant |

Gabarits (comme le niveau 2) : marche 0,35 m, saut ≤ 2 m d'écart et ≤ 1 m de dénivelé, langue 9 m, capsules de 1 m (rayon 0,35 m).
- **Z1** : feuilles ovales 2,8 × 3,5 m, en grille de 3 colonnes (pas de 3 m) × 5 rangées (pas de 3,8 m) ; feuille voisine (devant ou en diagonale) ≤ 1,7 m, rangée suivante + 1 impossible. T1 → 1re rangée 1,15 m. **5e rangée → T2 : 5,8 m**, franchissables seulement par la branche flexible abaissée (8,4 m, dessus au niveau de la feuille).
- **Z2** : balancier depuis le bord nord de T2 (corde 7,7 m) jusqu'à la pointe de la branche basse de T3 (y 61,6) ; la branche remonte en 4 segments (≤ 25°) jusqu'au plancher de T3. La catapulte propulse de T2 au plancher de T3 (+3 m, 16 m).
- **Z4** : pont de corde (2,6 m de large, flèche 1 m) du bord nord-est de T4 au bord sud de T5, à côté de l'ancrage stable.

## Éléments interactifs et placeholders
| Objet | Rôle |
|---|---|
| `INT_Z1_Feuille_<rangée>_<couleur>` | feuilles-plateformes ; `solide = 1` pour la bonne feuille de chaque rangée (matériau `M_Feuille_Sure_*`, nœud « Revele ») ; ne portent qu'un personnage de leur couleur |
| `INT_Z1_BrancheFlexible` + `_Pliee` + `_Bout` | branche relevée (−35°) ; pose abaissée (+0,5°) dans `_Pliee` ; `_Bout` = point d'accroche de la langue de Caléo |
| `INT_Z2_BrancheCatapulte` + `_Arrivee` | catapulte de Caléo et point d'arrivée sur T3 |
| `INT_Z2_Accroche_01`, `Z2_Branche_Basse_T3` | accroche du balancier et rampe de réception |
| `TRIGGER_Z2_Rafale`, `TRIGGER_Z4_Rafale` | rafales (propriété `sens`) ; dangereuses sauf accalmie annoncée par Caléa ou bouclier de Caléon |
| `INT_Z3_Refuge_01…04` | feuillages-abris (collision : tige seulement ; `camera_fade`) |
| `INT_Z3_Rapace`, `PATH_Z3_Plongeon`, `INT_Z3_TrajetRapace`, `INT_Z3_Alerte`, `TRIGGER_Z3_Impact` | rapace, plongeon vers la zone d'impact (sur le plancher, entre les abris), trajet et « ! » révélés par Caléa |
| `INT_Z4_Treuil`, `INT_Z4_PontDeCorde`, `INT_Z4_AncrageStable`, `INT_Z4_Ancrage_01/02`, `PATH_Z4_Pont` | Caléo tend le pont ; Caléane révèle l'ancrage stable ; Caléon y fixe le pont |
| `INT_Z5_Source`, `INT_Z5_Socle_<couleur>`, `Z5_Entite_ArcEnCiel` | source (éteinte → colorée), 4 socles, entité arc-en-ciel |
| `TRIGGER_Z<n>_Vide`, `SPAWN_01…04`, `SPAWN_Z1…Z5_01…04` | chutes et checkpoints |
| `PLACEHOLDER_Z1…Z5_Recompense`, `PLACEHOLDER_Z5_<couleur>`, `PLACEHOLDER_Z5_Fusion` | à compléter (récompenses, actions de la finale) |

Chaque objet interactif porte une propriété `coop` (qui fait quoi), exportée dans le FBX.

**État final « les couleurs se répandent »** : tous les matériaux de feuillage ont un nœud **« Couleurs »** (0 = forêt désaturée, 1 = colorée). Le fichier est livré à 1 ; mettre à 0 pour l'état initial.

## Caméra de jeu
Caméra de groupe par salle (`l4base.CAM_ZONES`) : vue de côté (depuis l'est) sur les feuilles, le vide de la salle 2 et le pont, vue plongeante classique sur T3 et la finale — vu du sud, le tronc de T1 masquait tout le bord nord. `CAM_Gameplay` suit `PATH_Camera` et vise `CAM_Cible`, qui suit le groupe. Les houppiers et les abris portent `camera_fade = 1` : ils s'estompent dans Unity quand ils passent entre la caméra et un joueur (les rendus 02 et 03 les montrent estompés). La petite végétation du couloir caméra est retirée à la génération.

## Simulation coopérative (`blender/scripts/qa/`, voir `niveau_02_NOTES.md`)
`runpy.run_path("blender/scripts/qa/run_sim.py", init_globals={"NIVEAU": 4}, run_name="__main__")` : **5 salles sur 5, 0 échec, 0 personnage masqué**, recul caméra ×1,5 au maximum. Animation des capsules dans la collection `QA_SIMULATION`, points de passage dans `blender/exports/niveau_04/niveau_04_points_de_passage.json`.

| Salle | Déroulé coopératif simulé |
|---|---|
| Z1 | Caléane ouvre la marche et **révèle** la feuille solide de chaque rangée (≤ 8 m) ; les quatre sautent en **changeant de couleur pendant le saut** (une feuille ne porte que sa couleur). Sur la 5e rangée, Caléo **abaisse** la branche flexible à la langue (Force) et la **tient** ; les trois autres montent sur T2 ; Caléon **relaie** à la langue pour que Caléo monte. |
| Z2 | Caléo, au pied de la catapulte, **propulse** ses trois frères sur T3 ; puis, au signal de Caléa (**accalmie** entre deux rafales), il se balance seul à l'accroche jusqu'à la branche basse de T3. |
| Z3 | Caléa **repère** le plongeon ; les quatre prennent la teinte du feuillage et se **cachent** sous les abris ; au plongeon suivant, Caléon **couvre** Caléo resté à découvert dans la zone d'impact. |
| Z4 | Caléo **tend** le pont au treuil ; Caléon **protège** Caléa et Caléane des rafales pendant la traversée ; Caléane **révèle** l'ancrage stable ; Caléon y **fixe** le pont à la langue ; Caléo lâche le treuil et traverse au signal de Caléa. |
| Z5 | Chacun rejoint son socle autour de la source. |

Corrections faites grâce à la simulation : 7 objets construits à l'origine au lieu de leur place (abris de la salle 3 à (39 ; 7 ; 0), branche flexible, catapulte, treuil, bannières, socles, rayons de soleil) ; spawns posés sur de hautes branches ou dans le vide (fentes entre planches) ; poses de la branche flexible inversées ; grille de feuilles impraticable en diagonale ; accroche hors de portée de la langue ; vide de 18 m sans appui en salle 4 (remplacé par le pont de corde) ; zone d'impact dans le tronc de T3 ; abris à collision pleine (impossible de se cacher dessous) ; matériaux d'état conservés (fake user).

## Écarts brief / fiche
- Le bleu s'appelle **Caléa** (fiche), pas « Caléo bleu ».
- Salle 4 : la fiche parle d'une chaîne (« le pont dans le vent ») ; sans appui au-dessus de 18 m de vide, une chaîne de langues était impossible. La salle utilise un **pont de corde** que Caléo tend au treuil et que Caléon fixe à l'ancrage stable : mêmes éléments (treuil, ancrages, vent), mais jouable.
- Finale : actions J1–J4 de la fiche recopiées dans les placeholders, sans mécanique inventée.

## Import Unity
Comme pour le niveau 2 (voir `niveau_02_NOTES.md`) : FBX `blender/exports/niveau_04/` (décor, interactif, collisions), Forward −Z / Up Y, Apply Transform. Le parcours avance vers −Z dans Unity. Ajouter un `MeshCollider` aux objets `COL_*`. Les feuillages « désaturé → coloré » demandent un paramètre de shader côté Unity.

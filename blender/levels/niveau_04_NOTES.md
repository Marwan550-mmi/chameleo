# Niveau 4 — La canopée : notes de production

Fichier : `blender/levels/niveau_04.blend` (scène `Chameleo_Niveau04`, Blender 5.3, EEVEE). Référence : fiche Figma « Niveau 4 — La canopée (détaillé) » (textes + 5 illustrations). L'image du brief n'a pas été jointe ; la fiche Figma a servi de référence.

Générateur : `blender/scripts/niveau_04/` (`00_setup.py`, `01_foret.py`, `02_salles.py`, `03_finitions.py`), qui réutilise les bibliothèques du niveau 2. Chaque script est relançable. Rendus : `03_finitions.py` avec `RENDUS = [1..8]`.

## Dimensions
| Salle | Plancher (m) | Où |
|---|---|---|
| Départ + Z1 — Les feuilles-couleurs | 30 → 33 | arbre T1 (0, 0) → 5 rangées de feuilles → arbre T2 (−6, 40) |
| Z2 — Saut de cime en cime | 33 → 36 | vide de 16 m entre T2 et T3 (4, 78) |
| Z3 — Le rôdeur des nuages | 36 | plancher de T3 (Ø 24 m), 4 abris-feuilles |
| Z4 — Le pont dans le vent | 38 → 40 | gouffre de 18 m entre T4 (−4, 112) et T5 (6, 150) |
| Z5 — Finale | 48 | souche monumentale (0, 190), plateau Ø 27 m, au point culminant |

Mer de nuages vers 6–18 m, troncs jusqu'à −45 m. Parcours ≈ 200 m. Planchers ≥ 4,7 m de large, branche-passerelle 4,6 m. Capsules de 1 m (rayon 0,35 m).
Gabarits : saut 2 m max, langue 9 m, maillon de chaîne 6 m. Feuilles-plateformes 3,4 × 2,9 m, espacées de 1,2 m (saut facile), 3 par rangée.

## Éléments interactifs et placeholders
| Objet | Rôle |
|---|---|
| `INT_Z1_Feuille_<rangée>_<couleur>` | feuilles-plateformes ; `solide = 1` pour la bonne feuille de chaque rangée (matériau `M_Feuille_Sure_*`, nœud « Revele ») |
| `INT_Z1_BrancheFlexible` + `_Pliee` | branche que Caléo plie (pivot à la base, rotation cible dans `_Pliee`) |
| `INT_Z2_Accroche_01/02` | branches hautes pour la langue de Caléon |
| `INT_Z2_BrancheCatapulte` + `_Arrivee` | catapulte de Caléo et point d'arrivée |
| `TRIGGER_Z2_Rafale`, `TRIGGER_Z4_Rafale` | rafales (propriété `sens`), visibles par les traînées et feuilles de `WIND_ELEMENTS` |
| `INT_Z3_Refuge_01…04` | feuillages-abris (camouflage, Bouton Couleur) |
| `INT_Z3_Rapace`, `PATH_Z3_Plongeon`, `INT_Z3_TrajetRapace`, `INT_Z3_Alerte`, `TRIGGER_Z3_Impact` | rapace, plongeon, trajet et « ! » révélés par Caléa, zone d'impact parée par Caléon |
| `INT_Z4_Treuil`, `INT_Z4_AncrageStable`, `INT_Z4_Ancrage_01/02`, `PATH_Z4_Chaine` | Caléo tire la chaîne ; l'ancrage stable s'illumine (Caléane) |
| `INT_Z5_Source`, `INT_Z5_Socle_<couleur>`, `Z5_Entite_ArcEnCiel` | source (éteinte → colorée), 4 socles, entité arc-en-ciel |
| `TRIGGER_Z<n>_Vide`, `SPAWN_01…04`, `SPAWN_Z1…Z5_01…04` | chutes et checkpoints |
| `PLACEHOLDER_Z1…Z5_Recompense`, `PLACEHOLDER_Z5_<couleur>`, `PLACEHOLDER_Z5_Fusion` | à compléter (récompenses, actions de la finale) |

**État final « les couleurs se répandent »** : tous les matériaux de feuillage ont un nœud **« Couleurs »** (0 = forêt désaturée, 1 = colorée). Le fichier est livré à 1 ; mettre à 0 pour l'état initial.

## Écarts brief / fiche
- Le bleu s'appelle **Caléa** (fiche), pas « Caléo bleu ».
- Salle 4 : la « chaîne humaine » de la fiche est une **chaîne fraternelle de langues** : pas de pont, un treuil, des ancrages et le tracé de la chaîne.
- Finale : actions J1–J4 de la fiche recopiées dans les placeholders, sans mécanique inventée.

## Import Unity
Comme pour le niveau 2 (voir `niveau_02_NOTES.md`) : FBX `blender/exports/niveau_04/` (décor, interactif, collisions), Forward −Z / Up Y, Apply Transform. Le parcours avance vers −Z dans Unity. Ajouter un `MeshCollider` aux objets `COL_*`. Les feuillages « désaturé → coloré » demandent un paramètre de shader côté Unity.

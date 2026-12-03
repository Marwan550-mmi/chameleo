# Niveau 1 — La grande forêt : notes de production

Fichier : `blender/levels/niveau_01.blend` (scène `Chameleo_Niveau01`, Blender 5.3, EEVEE). Références : la **greybox « jalon 1 »** de l'équipe (98 objets, salles en ligne le long de +X, disposition validée) et la fiche Figma « Niveau 1 — La grande forêt (détaillé) » (« Découverte · Coopération » : 4 salles d'apprentissage + une salle finale, chaque action rattachée à un frère et à son vrai pouvoir).

**La greybox est conservée intacte** dans la collection `GREYBOX_REFERENCE` (masquée, hors rendu, hors export) : mêmes objets, mêmes noms, mêmes propriétés. Le niveau détaillé (`LEVEL_01`) reprend sa disposition (salles aux mêmes abscisses, sol à 0 m, caméras de côté) ; la fiche fait foi pour les mécaniques.

Générateur : `blender/scripts/niveau_01/` (`00_setup.py`, `01_foret.py`, `02_salles.py`, `03_finitions.py`, base `l1base.py`), qui réutilise les bibliothèques du niveau 2. Chaque script est relançable. Rendus : `03_finitions.py` avec `RENDUS = [1..8]`.

## Ce qui change par rapport à la greybox
| Greybox | Niveau détaillé | Pourquoi |
|---|---|---|
| Trous de 4 à 5 m entre plusieurs salles et leurs couloirs (x 9 → 14, 61 → 66, 88 → 92) | rives prolongées et passerelle en bois | le parcours n'était pas continu |
| 4 plateformes colorées à 2,5 et 3,5 m de haut (saut max 1 m) | 2 paires de plateformes hexagonales au-dessus du ruisseau (bonnes : bleue puis orange) | la fiche : « bleu, puis orange » ; plateformes inaccessibles |
| Pont du trou de la salle 2 relié à un levier | conservé : pont-levis abaissé par le levier, après le lancer | conforme à la fiche (« le pont est formé ») |
| Ravin de 6 m | ravin de 5 m | la chaîne fraternelle doit tenir à ≤ 6 m entre le frère qui tient et l'arrivée |
| Caméras et lumières en double (`.001`, `.002`) | laissées telles quelles dans la référence | greybox conservée intacte ; le niveau détaillé n'a aucun suffixe |

## Dimensions
| Salle | Où (x) | Repères |
|---|---|---|
| Départ + Z1 — Apprendre : la couleur | −11 → 14 | rive de départ ; ruisseau de 10 m ; plateformes hexagonales (rayon 1,6 m) : bleue (0,8 ; 1,8) puis orange (5 ; 1,8), leurres vert et violet ; sauts de 1,2 à 1,6 m |
| Z2 — Combiner : langue & lancer | 22 → 42 | trou de 4 m (x 30 → 34) ; branche au-dessus (accroche à 5,2 m) ; levier et pont-levis |
| Z3 — Danger : ennemi invisible | 43 → 61 | clairière 18 × 16 m ; 4 zones de camouflage 4 × 4 m (orange, bleu, vert, violet) ; ronde de l'esprit |
| Z4 — Coopérer : chaîne fraternelle | 66 → 100 | ravin de 5 m (x 76 → 81) ; 3 leviers (un bon) ; pont-levis |
| Z5 — Finale : Fusion | 100 → 126 | pont de planches de 12 m ; clairière et cercle de menhirs ; 4 socles à 4,6 m du cœur |

## Éléments interactifs et placeholders
| Objet | Rôle |
|---|---|
| `INT_Z1_Plateforme_<couleur>` | plateformes hexagonales ; `bonne = 1` pour la bleue et l'orange (matériau `M_Hex_*`, nœud « Revele ») ; ne portent que leur couleur ; l'orange doit être stabilisée par Caléo |
| `INT_Z2_Branche`, `INT_Z2_PointDeLancer`, `INT_Z2_Lancer_Arrivee` (`necessite`), `INT_Z2_Levier`, `INT_Z2_Pont` + `_Abaisse` | ancrage de Caléon, lancer de Caléo (seulement si l'ancrage est tenu), levier, pont-levis |
| `INT_Z3_Zone_<couleur>`, `INT_Z3_Esprit`, `PATH_Z3_Ronde`, `INT_Z3_TrajetEsprit`, `INT_Z3_Alerte`, `TRIGGER_Z3_Repere` | zones de camouflage, ennemi invisible, ronde, trajet et « ! » révélés par Caléa, zone de repérage |
| `INT_Z4_Levier_01…03`, `INT_Z4_Pont` + `_Abaisse` | leviers (`bon = 1` pour le 01, révélable), pont-levis |
| `INT_Z5_Coeur`, `INT_Z5_Socle_<couleur>`, `Z5_Entite_ArcEnCiel` | cœur (éteint → arc-en-ciel), socles, entité arc-en-ciel |
| `TRIGGER_Z<n>_…`, `SPAWN_01…04`, `SPAWN_Z1…Z5_01…04` | chutes et checkpoints |
| `PLACEHOLDER_Z1…Z5_Recompense`, `PLACEHOLDER_Z5_<couleur>`, `PLACEHOLDER_Z5_Fusion`, `PLACEHOLDER_Z3_BulleBouclier` | à compléter |

**« Les couleurs de la forêt se rallument »** : tous les matériaux de feuillage ont un nœud « Couleurs » (0 = forêt éteinte, 1 = colorée), comme au niveau 4. Fichier livré à 1.

## Simulation coopérative (`blender/scripts/qa/`, voir `niveau_02_NOTES.md`)
`runpy.run_path("blender/scripts/qa/run_sim.py", init_globals={"NIVEAU": 1}, run_name="__main__")` : **5 salles sur 5, 0 échec, 0 personnage masqué** (caméra de côté, décalage (0, −13, +15), sans recul supplémentaire). Points de passage : `blender/exports/niveau_01/niveau_01_points_de_passage.json`.

| Salle | Déroulé coopératif simulé |
|---|---|
| Z1 | Caléane **révèle** la bonne plateforme : les quatre passent en **bleu** ; elle révèle l'orange : Caléo y passe le premier et la **stabilise** (« ouvre la voie ») ; les autres le rejoignent en orange ; tous gagnent l'autre rive. |
| Z2 | Caléon s'**accroche** à la branche (ancrage) ; Caléo **lance** Caléane par-dessus le trou ; elle actionne le **levier** : le pont-levis se forme, le groupe passe ensemble. |
| Z3 | Caléa **repère** l'esprit (bulle « ! ») ; chacun se fond dans une zone à sa **teinte** ; Caléa, repérée en bougeant, est **protégée** par le bouclier de Caléon le temps de se recacher. |
| Z4 | Caléane **révèle** le bon levier de l'autre côté ; **chaîne fraternelle** : Caléon ancre Caléa, qui tient Caléo pendant son saut au-dessus du ravin ; Caléo **actionne** le levier : le pont-levis s'abaisse, le groupe traverse. |
| Z5 | Chacun rejoint son socle ; fusion (placeholder). |

Corrections faites grâce à la simulation : pont-levis relevé qui coupait le lancer (lancer plus haut) et le saut de la chaîne (couloir de la chaîne décalé), ravin ramené à 5 m, poteaux d'ancrage écartés, ponts-levis relevés estompables (`camera_fade`).

## Points à compléter
- Finale : actions J1–J4 et « Fusion » recopiées dans les placeholders, sans mécanique inventée.
- Règles validées le 27 novembre 2026 : plateforme qui ne porte que sa couleur, stabilisation de l'orange par Caléo, lancer seulement avec l'ancrage de Caléon, rayons (révélation 8 m, anticipation 16 m, bouclier 2,5 m).
- Import Unity : comme pour les niveaux 2 à 4 (FBX `blender/exports/niveau_01/`, Forward −Z / Up Y, `MeshCollider` sur les `COL_*`).

## Reprise artistique de décembre 2026 (map 1 de la campagne Unity)

Fichier de travail : `blender/levels/niveau_01_reprise.blend`, copie de `Documents/Chaméléo/niveau_01.blend` (l'original et `niveau_01.blend`
ne sont pas modifiés ; étapes dans `levels/etapes/` : `_00_depart`, `_01_blender_fini`). Script relançable : `blender/scripts/niveau_01/04_reprise.py`
(sous-collections `REP_*`, outils communs `blender/scripts/reprise/rlib.py`).

| Avant | Après |
|---|---|
| Sol d'un vert uniforme | herbe nuancée par facette (claire / sombre, ≈ 260 facettes chacune), même style low-poly que les maps 2 et 4 |
| Rien n'indique le chemin | sentier de terre aux bords irréguliers et effilés, pierres plates ; absent de la clairière de l'esprit (le trajet révélé reste lisible) |
| Rives nues | lisières de mousse et de touffes, fleurs (les quatre couleurs des frères dans la salle des couleurs), champignons, feuilles mortes |
| — | souches et troncs couchés avec collision convexe (hors du parcours) |
| — | rais de lumière légers au-dessus des clairières |

Contrôles : simulation coopérative `qa/run_sim.py` relancée sur la reprise : **5 salles sur 5, 0 échec, 0 personnage masqué** ; vérification
de `03_finitions.py` (24 points d'apparition, aucun suffixe ni échelle, passage étroit signalé uniquement sur le pont de planches, voulu).
Exports : `blender/exports/niveau_01_reprise/` (décor, interactifs, collisions, points de passage, lumières en JSON), via
`03_finitions.py` lancé avec `EXPORT_DIR` et `EXPORT_PREFIX` (les exports d'origine `exports/niveau_01/` sont intacts).
Vues de contrôle avant / après au cadrage du jeu : `blender/scripts/qa/vues_jeu.py`.

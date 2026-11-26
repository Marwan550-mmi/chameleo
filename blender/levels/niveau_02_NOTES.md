# Niveau 2 — Les chutes d'émeraude : notes de production

Fichier Blender : `blender/levels/niveau_02.blend` (scène `Chameleo_Niveau02`, Blender 5.3, EEVEE).
Référence principale : fiche Figma « Niveau 2 — Les chutes d'émeraude (détaillé) » (textes et 5 illustrations des salles).

## Contenu du dépôt pour ce niveau

| Dossier | Contenu |
|---|---|
| `blender/levels/niveau_02.blend` | la map complète (1 777 objets, ~280 000 triangles rendus, 5,4 Mo) |
| `blender/exports/niveau_02/` | `niveau_02_environment.fbx` (décor), `niveau_02_interactive.fbx` (gameplay), `niveau_02_collisions.fbx` |
| `blender/textures/niveau_02/` | 7 textures PNG 512×512 raccordables (flux de cascade, ondes, écume, brume, grains) |
| `blender/renders/niveau_02/` | 7 rendus EEVEE 1920×1080 |
| `blender/scripts/niveau_02/` | générateur bpy (scripts `00` à `12` + bibliothèques `l2*.py`) |

Les `.fbx` et `.png` du niveau 2 sont versionnés directement (pas en Git LFS : le quota LFS du dépôt est dépassé).
Un `.gitattributes` local à chacun de ces dossiers l'indique, sans toucher au `.gitattributes` racine.

## Dimensions de la map

Échelle : 1 unité = 1 m. La progression va vers +Y (Blender) en montant jusqu'au sommet des chutes.

| Zone | Sol (m) | Emprise (x, y en m) | Repères |
|---|---|---|---|
| Départ + Z1 — Le courant coloré | 0 | x −15…18, y −11…56 | 3 courants de 5 à 6 m de large (violet, bleu, vert), eau à −0,45 m |
| Z2 — Pont de langues sur la chute | 4 | x −27…23, y 59…81 | vide de 10,5 m entre les corniches, chute de 31 m (16,6 → −14) |
| Z3 — Le gardien invisible du bassin | 7 | x −18…26, y 99…137 | bassin 29 × 23 m, eau à 6,3 m, fond à 2,7–4,6 m |
| Z4 — La grande traversée | 10,5 | x −32…36, y 146…200 | rivière de 25 m de large, eau à 8,3 m, cascade amont de 17 m |
| Z5 — Finale : la Source des couleurs | 16 | sommet Ø ≈ 26 m, centre (0, 236) | cercle Ø 14 m, grande cascade de 30 m vers la vallée |

- Longueur du parcours : ≈ 260 m, dénivelé total 16 m. Vallée (fond du vide) à −14 m, piliers jusqu'à −20 m.
- Liaisons jouables : rampes de 4,6 m de large (pente ≤ 18°), belvédère entre Z4 et Z5.
- Chemins principaux : au moins 3 m de large partout (vérifié par `10_verification.py`, aucune marche > 0,45 m sur le parcours).
- Personnages provisoires : capsules de 1 m de haut, rayon 0,35 m, regard vers +Y.

## Distances de saut retenues

| Gabarit | Valeur |
|---|---|
| Marche franchie sans sauter | 0,35 m |
| Écart franchi facilement d'un saut | 1,5 m |
| Écart maximal d'un saut | 2,0 m |
| Dénivelé maximal d'un saut | 1,0 m |
| Portée de la langue (accroche, balancier) | 9 m |
| Écart maximal entre deux maillons de la chaîne fraternelle | 6 m |

Application dans le niveau :

- **Z1** : berge → nénuphar 1,35 m (saut facile). Les courants (5 à 6 m) ne se sautent pas : il faut le Bouton Couleur. Leur lit est un **gué** à −0,85 m (≈ 0,4 m d'eau) : on y descend en marchant et on en ressort d'un saut de 0,85 m. Les haltes au milieu des courants sont à 2,4 m des berges (plus loin qu'un saut). Le rondin mesure 6,8 m ; une fois poussé, il flotte (dessus à +0,16 m) et on y monte en marchant.
- **Z2** : 10,5 m de vide entre les corniches ; il reste 7,1 m entre le bout de la plateforme glissante et la corniche est. Le piton est à 8,3 m du bout de la plateforme (dans la portée de la langue).
- **Z3** : ponton → 1er nénuphar 0,8 m, entre nénuphars 0,8 à 1,3 m, dernier nénuphar → berge 1,3 m.
- **Z4** : **4 rochers-appuis** espacés de 5 m (y = 163,5 · 168,5 · 173,5 · 178,5) : rive → 1er rocher 3,7 m, entre rochers ≈ 2,4 m, dernier rocher → rive 3,7 m. C'est plus qu'un saut (2 m) et moins qu'un maillon de chaîne (6 m) : la traversée n'est possible qu'avec la chaîne fraternelle. Dessus des rochers 0,87 m sous la rive (remontée d'un saut).
- **Z5** : socles à 4,6 m du centre de la source.

## Éléments interactifs, volumes et placeholders

Chaque objet porte des propriétés personnalisées (`role`, `personnage`, `collider`, etc.), exportées dans le FBX.

| Objet | Zone | Rôle |
|---|---|---|
| `INT_Z1_NenupharSur` | Z1 | nénuphar sûr : brille quand Caléane (violet) révèle la solution (matériau `M_Nenuphar_Sur`) |
| `INT_Z1_Nenuphar_01…03` | Z1 | nénuphars non sûrs (comportement à définir) |
| `INT_Z1_RondinPoussable` + `_Arrivee` | Z1 | rondin poussé par Caléo (Force) de 6,8 m vers +Y ; à l'arrivée il coupe le courant bleu (pivot sur son axe) |
| `TRIGGER_Z1_Courant_Violet/Bleu/Vert` | Z1 | courants qui emportent un personnage sauf s'il prend leur teinte (Bouton Couleur) ; le bleu est « fort » |
| `INT_Z2_PlateformeGlissante` | Z2 | plateforme au-dessus du vide que Caléo (Force) stabilise ; pivot sur la charnière côté falaise |
| `INT_Z2_Piton_01` + `_Accroche` | Z2 | piton de l'autre côté de la chute : Caléon s'y accroche (Bouton Langue), puis les 4 se balancent un par un |
| `TRIGGER_Z2_Vide` | Z2 | chute dans le vide : retour au checkpoint `SPAWN_Z2` |
| `INT_Z3_PoissonOmbre` + `PATH_Z3_Gardien` | Z3 | gardien invisible et sa patrouille ; indices : remous, sillage, ombre au fond (enfants du poisson) |
| `INT_Z3_TrajetGardien`, `INT_Z3_Alerte` | Z3 | trajet et « ! » révélés par Caléa (bleu, anticiper le danger) |
| `INT_Z3_Nenuphar_01…07` | Z3 | les 4, immobiles dessus et à la teinte de l'eau (Bouton Couleur), sont invisibles |
| `TRIGGER_Z3_Vague` | Z3 | un frère bouge trop tôt : une vague ; Caléon (Bouclier) l'encaisse |
| `INT_Z4_Chaine` + `_Ancrage_Sud/Nord` + `PATH_Z4_Chaine` | Z4 | chaîne fraternelle (Bouton Langue) d'une rive à l'autre ; Caléo (Force) tire la chaîne |
| `INT_Z4_RocherAppui_01…03` | Z4 | rochers-appuis (collection `HIDDEN_ELEMENTS`) qui s'illuminent quand Caléane révèle les solutions |
| `TRIGGER_Z4_Courant` | Z4 | courant rapide : emporte vers la chute aval, retour à `SPAWN_Z4` |
| `INT_Z5_Source` + `_Bouillon` | Z5 | la source : `M_Source_Eteinte` au départ, `M_Source_Coloree` en récompense |
| `INT_Z5_Socle_Orange/Bleu/Vert/Violet` | Z5 | emplacements des 4 personnages autour de la source |
| `PATH_Z5_RemonteeCourant` | Z5 | guide préparatoire pour la « Fusion » de la fiche (l'entité remonte le courant) |
| `PLACEHOLDER_Z1…Z5_Recompense` | toutes | récompense « +affection » de fin de salle ; en Z5 : la source retrouve ses couleurs |
| `PLACEHOLDER_Z2_Bouclier` | Z2 | bouclier du vert cité par le brief, absent de la fiche pour cette salle |
| `PLACEHOLDER_Z5_Orange/Bleu/Vert/Violet` | Z5 | action de chacun pendant la finale, à définir (la note de la fiche est stockée dans `fiche_figma`) |
| `PLACEHOLDER_Z5_Fusion` | Z5 | « Les 4 · Fusion : une entité arc-en-ciel remonte le courant » — mécanique à définir |
| `SPAWN_01…04`, `SPAWN_Z1…Z5_01…04` | toutes | départ du niveau et checkpoints de début de chaque zone |

Émissions activables : `M_Nenuphar_Sur`, `M_RocherAppui_Revele`, `M_Trajet_Gardien` et `M_Alerte_Gardien` ont un nœud **« Revele »** (0 = éteint, 1 = révélé). Le fichier est sauvegardé dans l'état de début de partie (tout éteint, source éteinte). Les rendus montrent l'état révélé.

## Écarts entre le brief et la fiche (la fiche fait foi)

1. **Z1** : le brief fait pousser un *rocher* par le *vert* ; la fiche fait pousser un **rondin** par **Caléo (orange, Force)**. L'objet s'appelle donc `INT_Z1_RondinPoussable` (et non `INT_Z1_RocherPoussable`).
2. **Noms** : le brief écrit « Caléo, bleu » pour l'anticipation ; la fiche nomme les quatre **Caléo (orange, Force), Caléa (bleu, Anticiper le danger), Caléon (vert, Bouclier) et Caléane (violet, Révéler les solutions)**. Ce sont ces noms qui sont utilisés.
3. **Z2** : le brief cite le bouclier du vert ; la fiche donne à Caléon la **langue** (accroche au piton). Le bouclier est donc un placeholder.
4. **Z4** : la « chaîne » de la fiche est une **chaîne fraternelle de langues** entre les personnages, pas une chaîne physique. Il n'y a ni chaîne métallique ni bac : seulement les ancrages, les rochers-appuis et le tracé.
5. **Z5** : le brief juge la fiche illisible pour la finale. Dans le Figma, on lit « Les 4 · Fusion : une entité arc-en-ciel remonte le courant » et « J1 Caléo · Déplacement, J2 Caléa · Saut, J3 Caléon · Langue, J4 Caléane · Couleur ». Aucune mécanique n'a été inventée : ces textes sont recopiés dans les placeholders et un tracé préparatoire `PATH_Z5_RemonteeCourant` est fourni.
6. **Image de la fiche** : elle n'a pas été jointe au message. La page Figma « Niveau 2 (détaillé) » a servi de référence (mêmes textes et mêmes illustrations).
7. **Instances** : la végétation et les rochers sont des **instances liées** (même mesh partagé, échelle 1) plutôt que des « collection instances », que l'export FBX vers Unity gère mal.

## Import dans Unity

1. Copier `blender/exports/niveau_02/` et `blender/textures/niveau_02/` dans le projet, par exemple sous `Assets/Niveaux/Niveau02/`.
2. Réglages d'import des 3 FBX : *Scale Factor* 1, *Convert Units* coché, *Bake Axis Conversion* décoché (déjà appliqué à l'export), *Import Cameras* décoché, *Import Lights* au choix (décor seulement). Pour `niveau_02_environment.fbx`, laisser *Generate Colliders* décoché.
3. Orientation : export en Forward −Z / Up Y avec « Apply Transform ». L'axe +Y de Blender (le sens du parcours) devient **−Z dans Unity**. Pour avancer vers +Z, faire pivoter le parent du niveau de 180° autour de Y.
4. **Collisions** : placer `niveau_02_collisions.fbx` à l'identique, ajouter un `MeshCollider` à chaque enfant `COL_*` et désactiver leur `MeshRenderer`. Les objets `COL_INT_*` suivent les éléments interactifs du même nom.
5. **Interactif** : `niveau_02_interactive.fbx` contient les `INT_`, `TRIGGER_`, `PATH_`, `SPAWN_` et `PLACEHOLDER_`. Les volumes `TRIGGER_*` deviennent des `BoxCollider` en *Is Trigger*. Les propriétés personnalisées (`role`, `personnage`, `collider`…) se lisent avec un `AssetPostprocessor.OnPostprocessGameObjectWithUserProperties`. Le rail caméra est exporté en empties `PATH_Camera_P00…` (utilisables comme dolly Cinemachine).
6. **Matériaux** : chaque matériau `M_*` garde sa couleur de base dans le FBX. L'eau et les cascades ont besoin d'un shader transparent dont l'UV défile dans le temps (vitesse dans `00_setup.py`, textures `T_Cascade_Flux` et `T_Eau_Ondes`). Fougères et herbes : matériau double face.
7. **États de jeu** : pour révéler un élément, activer l'émission (`_EmissionColor`) de son matériau. Pour la récompense finale, remplacer le matériau de `INT_Z5_Source` et `INT_Z5_Source_Bouillon` par `M_Source_Coloree`.

Remarque : à l'export, Blender affiche un avertissement « Cannot register a valid material index » pour chaque objet qui partage un mesh avec un autre (instances liées). Il est sans conséquence ici : toutes les instances ont exactement le même ordre de matériaux. `11_export_fbx.py` compte ces avertissements au lieu de les afficher.

## Caméras et lumière

- `CAM_Gameplay` : plongée de 54,8°, focale 35 mm, décalage (0, −12, +17) m par rapport au groupe. Elle est animée sur `PATH_Camera` pendant 30 s (720 images) pour prévisualiser le suivi.
- `CAM_Presentation` (vue d'ensemble) et `CAM_Rendu_*` (cadrages des rendus).
- `SUN_Principal` (ombres douces), ciel procédural en dégradé, appoints : gouffre (Z2), bassin (Z3), lanternes (Z3, Z4, montée vers Z5), sources colorées (Z1), lumières magiques et halo doré (Z5). Bloom via le compositeur.

## Régénérer ou modifier

Dans Blender, avec `niveau_02.blend` ouvert, exécuter dans l'ordre (par exemple `runpy.run_path(...)` depuis la console Python) : `00_setup.py`, `01_terrain.py`, `02_zone1.py` à `06_zone5.py`, `07_personnages.py`, `08_cameras.py`, `09_collisions.py`, puis `10_verification.py`, `11_export_fbx.py` et `12_rendus.py`.
Chaque script supprime et recrée ses propres sous-collections (`TER_*`, `Z1_*`…`Z5_*`, `CHR_*`, `CAM_*`, `COL_*`), on peut donc le relancer sans créer de doublons. Le plan (altitudes, contours, positions clés) est centralisé dans `l2layout.py`.

Attention : relancer un script écrase les retouches faites à la main dans sa sous-collection.

## À compléter

- Les placeholders listés plus haut (récompenses, bouclier Z2, actions de la finale, fusion).
- Le comportement des nénuphars non sûrs de Z1.
- Les modèles définitifs des personnages (remplacer les capsules de `TEMPORARY_CHARACTERS`).
- Côté Unity : shaders d'eau et de cascade animés, gameplay, connexion des smartphones (hors périmètre de ce fichier).

## Simulation coopérative dans Blender (`blender/scripts/qa/`)

Banc d'essai sans moteur de jeu : `simlib.py` vérifie sur les maillages `COL_*` (ceux qu'utilisera Unity) chaque action des quatre capsules — marche (marche ≤ 0,35 m, pente, murs, vide), saut (écart ≤ 2 m, dénivelé ≤ 1 m, trajectoire, réception), saut lié de la chaîne fraternelle (≤ 6 m, le frère qui tient reste à ≤ 6 m), langue (≤ 9 m, ligne de vue), maintien d'un mécanisme (contact ≤ 1,6 m ou langue), révélation, anticipation, bouclier, dangers et surfaces conditionnelles — avec un pathfinding A* (grille 0,5 m) pour les déplacements libres. `scenario_n2.py` décrit le déroulé coopératif complet, salle par salle ; `run_sim.py` le joue :

```python
runpy.run_path("blender/scripts/qa/run_sim.py", init_globals={"NIVEAU": 2}, run_name="__main__")
```

Résultat actuel : **5 salles sur 5 réussies, 0 échec, 0 personnage masqué** (recul caméra nécessaire ×1,9 au maximum). Sorties :
- collection `QA_SIMULATION` (hors `LEVEL_02`, donc hors export) : les 4 capsules animées sur tout le niveau (≈ 3 700 images, marqueurs de temps par étape), leurs trajets et d'éventuels marqueurs `SIM_ECHEC_*` ;
- `blender/exports/niveau_02/niveau_02_points_de_passage.json` : positions et actions de chaque personnage par étape (base des futurs bots) ;
- propriété `coop` sur les objets interactifs (qui tient, qui révèle, qui relaie).

| Salle | Déroulé coopératif simulé |
|---|---|
| Z1 | Caléane révèle le nénuphar sûr ; Caléa et Caléo passent par lui, Caléane et Caléon passent le gué en violet. Caléo pousse le rondin et le **retient** pendant que les trois autres traversent ; Caléon le **retient à la langue** depuis la rive nord pour que Caléo passe. Tous passent le gué vert en vert. |
| Z2 | Caléo **stabilise** la plateforme glissante à la charnière ; Caléon, Caléa puis Caléane se tirent au piton à la langue ; Caléon **relaie** la plateforme à la langue pour que Caléo passe en dernier. |
| Z3 | Caléa **anticipe** la patrouille depuis le ponton ; les quatre prennent la teinte de l'eau (Vert) et avancent par paires de nénuphar en nénuphar ; quand Caléo bouge trop tôt, Caléon le **protège** de la vague. |
| Z4 | Caléo **ancre** la chaîne ; Caléane révèle les rochers un par un et ouvre la marche ; la chaîne avance « en chenille » (21 sauts liés, chacun tenu par un frère posé) jusqu'à la rive nord. |
| Z5 | Chacun rejoint son socle autour de la source. |

Paramètres **proposés** (à valider par l'équipe) : rayon de révélation 8 m, d'anticipation 16 m, de bouclier 2,5 m, d'interaction 1,6 m ; teinte de l'eau du bassin = Vert ; caméra de groupe : décalage (0, −12, +17), recul de ×1 à ×2,2 pour garder les 4 dans une marge de 7 % de l'écran 16:9.

Corrections faites grâce à la simulation : gués praticables (lit −1,5 → −0,85 m), rondin flottant, 4 rochers-appuis au lieu de 3 (la chaîne ne pouvait pas s'enchaîner avec 7 m entre rochers), spawns des salles 3 et 5 qui chevauchaient poteaux et colonnes, dégagement du couloir caméra (`08_cameras.py` retire la végétation qui masquerait un personnage, liste dans la propriété de scène `camera_vegetation_retiree`), matériaux d'état conservés (fake user) — `M_Source_Coloree` était purgé à la sauvegarde.

**Non testable avant Unity** : vraies commandes, synchronisation multijoueur, connexion des téléphones, comportement réel des bots (seuls leurs points de passage et leurs rôles sont préparés).

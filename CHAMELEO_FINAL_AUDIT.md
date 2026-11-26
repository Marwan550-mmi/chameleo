# Chaméléo — audit final des niveaux (Blender)

Date : 27 novembre 2026. Périmètre : **niveau 2 « Les chutes d'émeraude »** et **niveau 4 « La canopée »**, travaillés exclusivement dans Blender 5.3 (le projet n'a pas encore d'intégration Unity). Les niveaux 3 et 1 sont traités ensuite (sections dédiées en fin de document).

Trois niveaux de preuve, jamais mélangés dans ce document :

| Niveau de preuve | Ce que cela couvre | Comment |
|---|---|---|
| **VALIDÉ DANS BLENDER** | géométrie, placements, distances, collisions, visibilité, éclairage, organisation | scripts de vérification, sondages par rayons sur les maillages `COL_*`, rendus |
| **SIMULÉ DANS BLENDER** | déplacements des 4 capsules, scénarios coopératifs, cadrage de la caméra de groupe | banc d'essai `blender/scripts/qa/` (voir plus bas) |
| **NON TESTABLE AVANT UNITY** | commandes réelles, synchronisation multijoueur, connexion des téléphones, intelligence des bots en jeu, effets de fondu, shaders animés | à faire dans Unity |

---

## 1. Outil créé : banc d'essai coopératif (`blender/scripts/qa/`)

| Fichier | Rôle |
|---|---|
| `simlib.py` | simulateur géométrique : marche (marche ≤ 0,35 m, pente, murs, vide), saut (écart ≤ 2 m, dénivelé ≤ 1 m, trajectoire, réception), saut lié de la chaîne fraternelle (≤ 6 m, lien ≤ 6 m), langue (≤ 9 m, ligne de vue), balancier, catapulte, maintien d'un mécanisme (contact ou langue, relais entre porteurs), révélation, anticipation, bouclier, abris, dangers et surfaces conditionnelles (couleur, maintien, révélation), pathfinding A* (grille 0,5 m), caméra de groupe 16:9 avec recul adaptatif et test d'occultation à 3 rayons |
| `scenario_n2.py`, `scenario_n4.py` | déroulé coopératif complet de chaque niveau, salle par salle, et rôles `coop` inscrits sur les objets |
| `run_sim.py` | joue un scénario, écrit l'animation des capsules (collection `QA_SIMULATION`, hors export) et les points de passage des bots (`exports/niveau_0X/niveau_0X_points_de_passage.json`) |
| `camera_clear.py` | retire à la génération la végétation qui masquerait un personnage depuis la caméra de groupe |

Ce n'est pas un moteur physique : c'est une validation de configuration spatiale. Les capsules sont posées sur les collisions que Unity utilisera ; le sol est sondé sous l'empreinte de la capsule (5 points) pour ne pas tomber dans les fentes entre planches.

---

## 2. Niveau 2 — Les chutes d'émeraude

### Problèmes détectés (et corrigés)
| # | Problème | Gravité | Correction |
|---|---|---|---|
| 1 | Les 3 courants de la salle 1 sont des tranchées de 1,5 m à bords verticaux : un personnage qui prend la couleur du courant ne peut plus en ressortir (saut max 1 m) | bloquant | lit des courants remonté à −0,85 m (gué, ~0,4 m d'eau) : sortie d'un saut de 0,85 m |
| 2 | Le rondin poussé restait 1,1 m au-dessus de la berge (inaccessible) | bloquant | le rondin flotte à l'arrivée (dessus à +0,16 m, on y monte en marchant) |
| 3 | Rochers-appuis de la salle 4 espacés de 7 m : la chaîne fraternelle (maillon 6 m) ne pouvait pas s'enchaîner | bloquant | 4 rochers espacés de 5 m (écarts 2,4 à 3,7 m : plus qu'un saut, moins qu'un maillon) ; remontée vers la rive 0,87 m |
| 4 | `SPAWN_Z5_01` dans une colonne de roche ; spawns de la salle 3 collés à des poteaux puis masqués par le massif de la chute | élevée | checkpoints déplacés (vérifiés : posés, libres, visibles) |
| 5 | 23 végétaux masquaient des personnages depuis la caméra de groupe | moyenne | dégagement automatique du couloir caméra à la génération |
| 6 | `M_Source_Coloree` (récompense finale) purgé à la sauvegarde car inutilisé jusqu'à la récompense | moyenne | tous les matériaux `M_*` conservés (fake user) |
| 7 | Le contrôle des marches confondait les sauts voulus (gués) et les marches bloquantes | faible | vérification séparant « marches infranchissables » et « sauts volontaires » |

### Coopération (SIMULÉ DANS BLENDER — 5 salles sur 5, 0 échec)
| Salle | Qui fait quoi, où |
|---|---|
| Z1 Le courant coloré | Caléane révèle le nénuphar sûr depuis la berge ; Caléa et Caléo passent par lui, Caléane et Caléon passent le gué en violet. Caléo pousse le rondin et **le retient** (il dériverait) pendant que les trois autres traversent ; Caléon **le retient à la langue** depuis la rive nord pour que Caléo passe. Gué vert en vert. |
| Z2 Pont de langues | Caléo **stabilise** la plateforme glissante à la charnière ; Caléon, Caléa, Caléane se tirent au piton à la langue (8,4 m) ; Caléon **relaie** la plateforme à la langue depuis la corniche est ; Caléo passe en dernier. |
| Z3 Le gardien invisible | Caléa **anticipe** la patrouille depuis le ponton et donne le rythme ; les quatre prennent la teinte de l'eau et avancent par paires ; quand un frère bouge trop tôt, Caléon le **protège** de la vague. |
| Z4 La grande traversée | Caléo **ancre** la chaîne ; Caléane **révèle** les rochers un par un et ouvre la marche ; la chaîne avance en chenille (21 sauts liés, chacun tenu par un frère posé). |
| Z5 La source des couleurs | Chacun rejoint son socle (actions de la finale : placeholders, fiche à préciser). |

### Caméra (SIMULÉ) : 0 personnage masqué, groupe toujours cadré avec une marge de 7 % ; recul nécessaire ×1,9 au maximum (×1,09 en moyenne) avec le décalage (0, −12, +17).

---

## 3. Niveau 4 — La canopée

### Problèmes détectés (et corrigés)
| # | Problème | Gravité | Correction |
|---|---|---|---|
| 1 | 7 objets construits à l'origine au lieu de leur place : les **4 abris de la salle 3 étaient à (39 ; 7 ; 0)** sous les nuages, branche flexible, catapulte, treuil, bannières, socles, rayons de soleil | bloquant | construction corrigée (repère local), vérifiée par la simulation et les rendus |
| 2 | Spawns posés dans le vide (fentes entre planches) ou sur une haute branche (sondage depuis 400 m) | bloquant | sol cherché juste au-dessus du plancher attendu, sous l'empreinte de la capsule |
| 3 | Salle 1 : rangées presque jointives et dernière rangée touchant T2 → la branche de Caléo ne servait à rien ; ses deux poses étaient inversées ; en diagonale, les feuilles ovales étaient à plus de 3 m | élevée | grille 3 × 5 (pas 3 m / 3,8 m), voisine ≤ 1,7 m ; T2 reculé : 5,8 m de vide que seule la branche (8,4 m) franchit ; poses corrigées ; bords de feuilles aplatis |
| 4 | Salle 2 : accroche à 10,9 m (langue 9 m) ; un balancier ne peut pas gagner les 3 m qui séparent T2 de T3 | bloquant | catapulte vers T3 pour trois frères ; accroche à 7,7 m ; branche basse de réception qui remonte en pente ≤ 25° jusqu'au plancher |
| 5 | Salle 3 : abris à collision « enveloppe convexe » (impossible de se cacher dessous) ; zone d'impact aux deux tiers dans le tronc | élevée | collision limitée à la tige ; zone d'impact sur le plancher entre les abris ; trajet du plongeon recalé |
| 6 | Salle 4 : « chaîne » sans appui au-dessus de 18 m de vide (maillons de 7 à 9 m) | bloquant | pont de corde tendu au treuil, fixé ensuite à l'ancrage stable (voir écart avec la fiche dans les notes) |
| 7 | Caméra plein sud : le tronc de T1 masquait tout le bord nord (43 occultations) | élevée | caméra par salle (vue de côté sur les feuilles, le vide de la salle 2 et le pont) ; houppiers et abris `camera_fade` |
| 8 | Mêmes matériaux d'état menacés de purge qu'au niveau 2 | moyenne | fake user |

### Coopération (SIMULÉ DANS BLENDER — 5 salles sur 5, 0 échec)
| Salle | Qui fait quoi, où |
|---|---|
| Z1 Les feuilles-couleurs | Caléane ouvre la marche et révèle la feuille solide de chaque rangée ; les quatre sautent en **changeant de couleur pendant le saut** (règle découverte par la simulation : une feuille ne porte que sa couleur, on ne peut pas changer de couleur posé dessus). Caléo **abaisse** la branche flexible à la langue et la **tient** ; les trois montent sur T2 ; Caléon **relaie**. |
| Z2 Saut de cime en cime | Caléo **catapulte** ses trois frères sur T3, puis traverse seul au balancier quand Caléa annonce l'**accalmie**. |
| Z3 Le rôdeur des nuages | Caléa repère le plongeon ; les quatre se **cachent** sous les abris à la teinte du feuillage ; au plongeon suivant, Caléon **couvre** Caléo à découvert. |
| Z4 Le pont dans le vent | Caléo **tend** le pont au treuil ; Caléon **protège** Caléa et Caléane des rafales ; Caléane **révèle** l'ancrage stable ; Caléon y **fixe** le pont ; Caléo traverse au signal de Caléa. |
| Z5 Finale | Chacun rejoint son socle (placeholders). |

### Caméra (SIMULÉ) : 0 personnage masqué, recul ×1,5 au maximum (×1,09 en moyenne).

---

## 4. Tests réellement effectués

| Test | Niveau 2 | Niveau 4 | Catégorie |
|---|---|---|---|
| Scénario coopératif complet (4 capsules, toutes salles, transitions comprises) | 5/5 salles, 0 échec | 5/5 salles, 0 échec | SIMULÉ |
| Cadrage caméra de groupe à chaque étape (≈ 60 étapes par niveau) | 0 masqué, recul ≤ ×1,9 | 0 masqué, recul ≤ ×1,5 | SIMULÉ |
| Spawns et checkpoints (24 par niveau) : posés sur une collision, libres, hors danger | OK | OK | VALIDÉ |
| Noms, échelles, textures manquantes, triangles, taille | OK (275 698 triangles) | OK (123 983 triangles) | VALIDÉ |
| Largeur des chemins (≥ 3 m), marches infranchissables sur le parcours | OK / 0 | planchers ≥ 4,7 m | VALIDÉ |
| Exports FBX (décor, interactif, collisions) | régénérés | régénérés | VALIDÉ |
| Rendus de présentation 1080p | 7 | 8 | VALIDÉ |

Aucun test n'a été fait dans un moteur de jeu.

## 5. État des quatre personnages
Capsules provisoires (1 m, rayon 0,35 m) aux couleurs de chacun : **Caléo** (orange, Force), **Caléa** (bleu, anticiper le danger), **Caléon** (vert, bouclier), **Caléane** (violet, révéler les solutions). Les modèles définitifs ne sont pas intégrés. Chaque capacité a une utilité réelle dans au moins deux salles par niveau ; aucun personnage n'est spectateur d'un niveau entier.

## 6. État des bots
- **SIMULÉ** : chaque rôle peut être tenu par un bot (les rôles sont liés au personnage, pas au joueur) ; les points de passage, positions d'attente, actions et cibles de chaque personnage, étape par étape, sont exportés en JSON.
- **Configurations 1, 2, 3 ou 4 humains** : le déroulé spatial est identique (chaque personnage a un rôle) ; ce qui change est qui l'exécute. Chaque maintien a un **relais** (rondin, plateforme, branche, pont) : personne ne reste bloqué de l'autre côté, qu'il soit humain ou bot.
- **NON TESTABLE AVANT UNITY** : le comportement réel (suivre, attendre une condition, éviter un danger, rejoindre), la réaction à un humain qui ne joue pas son rôle.

## 7. Mécaniques coopératives
Langage commun aux deux niveaux : **révéler** (Caléane), **anticiper** (Caléa), **protéger** (Caléon), **tenir / pousser / propulser** (Caléo), **relayer à la langue** (tous), **chaîne fraternelle** (tous), **couleur** (tous). Paramètres **proposés** à valider : révélation 8 m, anticipation 16 m, bouclier 2,5 m, interaction 1,6 m.

## 8. Caméras
Caméra de groupe plongeante (≈ 50 à 55°), focale 35 mm, 16:9, recul adaptatif de ×1 à ×2,2 pour garder les 4 dans une marge de 7 %. Niveau 4 : décalage par salle. Rails `PATH_Camera` et caméra `CAM_Gameplay` dans les deux fichiers.

## 9. Éclairage
Niveau 2 : soleil principal à ombres douces, ciel bleuté, contre-jour, appoints (gouffre, bassin, lanternes, sources, halo de la finale), bloom. Niveau 4 : coucher de soleil (soleil rasant orangé, ciel en dégradé, rayons à travers les feuillages), lanternes, lumières des socles et de la source, bloom. Validé par les rendus ; les réglages ne sont pas transposés automatiquement dans Unity.

## 10. Problèmes restants
- Finales (Z5) des deux niveaux : actions individuelles et « Fusion » en placeholders (fiche Figma insuffisante).
- Niveau 2 : nénuphars non sûrs (salle 1) sans comportement défini ; végétation et colonnes répétitives de près.
- Niveau 4 : nuages en tuiles un peu régulières ; troncs simples ; vue générale dominée par les houppiers.
- Les règles proposées (rayons, couleur pendant le saut, relais à la langue) doivent être validées par l'équipe.

## 11. Fonctionnalités non testées
Commandes réelles et sensations de saut, physique réelle (inertie, glissades), synchronisation multijoueur, connexion des téléphones, IA des bots en jeu, fondu des feuillages devant la caméra, shaders d'eau, de cascade et d'émission révélée dans Unity, performances.

## 12. Prochaines améliorations recommandées
1. Importer les FBX dans Unity, poser les `MeshCollider` des `COL_*`, rejouer le JSON des points de passage avec un personnage contrôlé.
2. Implémenter la caméra de groupe telle que simulée (recul adaptatif, décalage par salle, fondu des `camera_fade`).
3. Valider en équipe les paramètres proposés et la règle « changer de couleur pendant le saut ».
4. Écrire les finales (actions des 4, Fusion) puis les simuler.

## 13. Notes (honnêtes, sur 10)
| | Visuel | Gameplay | Coopération | Caméras | Qualité technique |
|---|---|---|---|---|---|
| Niveau 2 | 7,5 | 7 | 7,5 | 7 | 7,5 |
| Niveau 4 | 7 | 7 | 8 | 6,5 | 7 |

Les notes « gameplay » et « caméras » sont plafonnées tant que rien n'a été testé dans un moteur de jeu.

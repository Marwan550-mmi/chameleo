# Poids du jeu — relevé du 24/12/2026

Mesuré sur le build du commit `ce6f98b` (sans combat ni serpent en map 4). **Aucune piste ci-dessous n'est appliquée.**
Mo = 1 048 576 octets. Sauf indication, les tailles sont **après compression** : ce que le joueur télécharge.

## En bref

- Fichier de données : **93,66 → 93,12 Mo** après le retrait du combat (−0,54 Mo).
- **La map 4 est la plus lourde des quatre à télécharger** : 18,0 Mo rien que pour elle. Sans elle, le fichier descend à **76,35 Mo (−16,8 Mo)**, mesuré par un vrai build.
- Ce n'est pas la plus lente : 210 images/s en moyenne sur ce PC, contre 151 (map 1), 139 (map 2) et 157 (map 3). Relevé map par map, joué par des bots, sur le build précédent (`6bf71da`, encore avec le combat).
- Elle n'explique pas tout : les quatre caméléons pèsent plus qu'elle (22 Mo).
- Première visite complète : données 93,1 + moteur 12,7 + vidéo d'histoire 24,3 = environ 130 Mo.

## Par map

| Contenu | Après compression | |
|---|---:|---|
| Quatre caméléons | 22,0 Mo | formes, couleurs, reliefs, animations |
| **Map 4, propre** | **18,0 Mo** | dont 15 Mo de formes du décor (668 000 sommets) |
| Map 2, propre | 14,9 Mo | 452 000 sommets de décor, 149 000 de collisions |
| Partagé entre plusieurs maps | 12,7 Mo | textures communes : 1+2+4 4,7 ; toutes 3,3 ; 1+2+3 3,2 ; 2+3 1,4 |
| Map 3, propre | 8,8 Mo | 265 000 sommets |
| Interface et ressources | 7,0 Mo | accueil 2,5, polices 1,0, HUD 0,7, vignettes 0,7 |
| Map 1, propre | 5,1 Mo | 190 000 sommets |
| Moteur Unity et programmes graphiques | 4,4 Mo | |
| Salle témoin, propre | 0,2 Mo | |

Méthode : chaque élément du fichier du jeu est compressé séparément, puis ramené au total réel (facteur 0,97). Le rapport de Unity était vide (contenu repris du cache). L'écart avec le vrai build sans la map 4 (18,0 contre 16,8) donne la précision : environ 1 Mo.

## Les quinze plus gros éléments

| Élément | Où | Avant | Après |
|---|---|---:|---:|
| `caleon_Normal` (relief, 2048) | caméléon | 5,33 | 3,30 |
| `caleo_Normal` | caméléon | 5,33 | 3,29 |
| `REF_Parois_Racines` (forme, 124 000 sommets) | map 2 | 6,46 | 3,14 |
| `calea_Normal` | caméléon | 5,33 | 3,09 |
| `caleane_Normal` | caméléon | 5,33 | 3,02 |
| Programme graphique (shader, sans nom dans le build) | commun | 2,67 | 1,78 |
| `caleo_BaseColor` (couleur, 2048) | caméléon | 2,67 | 1,45 |
| `caleon_BaseColor` | caméléon | 2,67 | 1,45 |
| `caleane_BaseColor` | caméléon | 2,67 | 1,28 |
| `T_Ecorce_N` (relief, 1024) | maps 1 à 4 | 1,33 | 1,20 |
| `T_Roche_N` | maps 1, 2, 4 | 1,33 | 1,20 |
| `T_Roche_Grotte_N` | map 3 | 1,33 | 1,20 |
| `T_Mousse_N` | maps 1, 2, 3 | 1,33 | 1,20 |
| `T_Terre_N` | maps 1 à 4 | 1,33 | 1,19 |
| `T_Herbe_N` | maps 1, 2, 4 | 1,33 | 1,19 |

La map 4 n'a aucun gros élément : son poids vient de 536 formes moyennes.

## Pistes, à choisir

| Piste | Gain | Risque visible |
|---|---:|---|
| Compresser les formes des quatre décors (réglage Unity « Medium ») | **−16,2 Mo**, mesuré par un vrai build | Faible à moyen : sommets légèrement déplacés, petites fentes possibles entre deux morceaux. Aucune image comparée |
| Reliefs des décors, 1024 → 512 (11 textures) | ≈ −8,7 Mo | Faible : style à facettes, vu de loin |
| Reliefs des caméléons, 2048 → 1024 | ≈ −8,8 Mo | Faible en jeu ; à regarder à l'accueil et dans le choix du personnage |
| Couleurs des caméléons, 2048 → 1024 | ≈ −3,6 Mo | Moyen : visible en gros plan |
| Couleurs des décors, 1024 → 512 | ≈ −2,8 Mo | Moyen : sols plus flous |
| Sortir la map 4 du jeu | −16,8 Mo, mesuré | La campagne perd sa fin |
| Vidéo d'histoire plus compressée (24,3 Mo, fichier à part) | non mesuré | Selon la qualité choisie |
| Polices | ≈ 0 | Deux fichiers de 8 Mo dans le projet, mais 0,44 et 0,41 Mo dans le jeu : inutile d'y toucher |
| Salle témoin | ≈ −0,2 Mo | Aucun pour le joueur |
| Restes des anciennes maps | 0 | Il n'y en a pas dans le build |

Les gains de textures sont calculés sur les données réelles du build, sans leur plus grande taille. Les gains ne s'additionnent pas exactement.

**Conseil** : compresser les formes et réduire les deux groupes de reliefs. Environ −34 Mo, soit un fichier vers 60 Mo, en gardant les quatre maps ; à valider en images avant/après.

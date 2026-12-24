# Chameleo AR : Game Design Document

## Promesse

Deux personnes posent une feuille au milieu du salon, la scannent, et s'affrontent aussitôt à coups de langue de caméléon. Le canapé et le mur du couloir
protègent vraiment. On gagne en lisant l'autre (bouclier, grappin, camouflage), jamais en courant.

## Trois décisions qui structurent tout

1. **Le joueur est son caméléon.** Les autres voient le caméléon posé au sol à la place du téléphone adverse, à une taille qui couvre la personne. On se cache donc
   réellement, et viser revient à orienter son téléphone.
2. **On ne peut ni ralentir ni attirer un être humain.** Toute la « vitesse » du brief est donc transposée sur ce que le jeu contrôle : recharges, vitesse des langues,
   droit d'agir. « Attirer » devient *entraver*.
3. **Courir ne rapporte rien.** Au-delà de 2,2 m/s, hors de la zone, ou à moins d'un mètre d'un joueur, les attaques sont coupées. La sécurité est une règle du jeu,
   pas seulement un avertissement.

## Boucle de combat

Chercher → deviner (scan) → tirer → l'autre répond (bouclier, abri, camouflage) → contrer (grappin) → se remettre à l'abri le temps des recharges.

100 points de vie, langue à 20 : cinq coups simples. Une manche de duel vise 30 à 60 s.

## Actions communes

| Action | Commande | Effet | Recharge |
|---|---|---|---|
| Langue | gros bouton, appui court | 6 m, 14 m/s, 20 dégâts ; recharges de la cible à mi-vitesse pendant 1,2 s | 1 s |
| Langue-grappin | même bouton, maintenu 0,6 s | 10 m/s, 12 dégâts ; arrache le bouclier, entrave 1,6 s (ni bouclier, ni pouvoir, ni camouflage) | 2,4 s |
| Bouclier | bouton à gauche de la langue | bloque 2 langues, 1,6 s ; attaquer le fait tomber. Levé moins de 0,3 s avant l'impact : **contre parfait** | 5 s |
| Scan | pouce gauche | 8 m ; position **approximative et figée** (± 0,4 m) des adversaires, même derrière un mur, 2,2 s | 14 s |
| Camouflage | pouce gauche | presque transparent et invisible au scan, 2,5 s ; tirer révèle, et ce tir-là est une **attaque surprise** (+ 12) | 12 s |

La portée de 6 m et le camouflage viennent de l'aventure. La vitesse de la langue passe de 28 à 14 m/s : à 28 m/s, elle arrive en 0,1 s à 3 m, avant tout réflexe.
Le camouflage remplace l'esquive : une esquive physique, téléphone devant les yeux, est ce qu'il ne faut pas encourager.

## Pouvoirs des quatre caméléons

| Caméléon | Pouvoir AR | Règle | Origine |
|---|---|---|---|
| Caléo | Dôme protecteur | 2,2 m autour de lui, le suit, 3 coups, 4 s, recharge 18 s ; un tir parti de l'intérieur passe | brief ; dans l'aventure ce pouvoir est celui de **Caléon** |
| Caléa | Onde de lenteur | zone de 1,6 m posée au sol jusqu'à 5 m, 5 s ; langues et recharges adverses à 45 % | brief ; dans l'aventure elle a la *Vigilance* |
| Caléon | Mur végétal | 1,4 × 1,5 m, jusqu'à 4 m, 3 coups, 9 s ; laisse passer les langues de son équipe | brief ; dans l'aventure il a le *Bouclier* |
| Caléane | Prisme | 10 m, 4 s ; montre **à toute l'équipe** les adversaires en direct, même camouflés ; ils prennent 6 à 8 points de plus | adaptation directe du *Prisme* de l'aventure |

**À trancher par l'équipe.** Le brief attribue bouclier, ralentissement et plantes à Caléo, Caléa et Caléon. Le jeu existant donne *Force*, *Vigilance* et *Bouclier*,
et ne contient ni plante ni ralentissement. Le prototype suit le brief. Inverser Caléo et Caléon pour coller à l'aventure revient à échanger deux lignes dans
`ar-server/rules.mjs`, plus les textes et icônes de `ARAssets.cs`.

## Qui contre quoi

| ↓ contre → | Langue | Grappin | Bouclier | Dôme | Mur végétal | Camouflage |
|---|---|---|---|---|---|---|
| Bouclier | bloque | **arraché** | | | | |
| Dôme | bloque (1) | bloque (2) | | | | |
| Mur végétal | bloque (1) | bloque, détruit | | | | |
| Grappin | | | **arrache** | − 2 coups | détruit | |
| Onde | freine | freine | recharge ralentie | recharge ralentie | recharge ralentie | recharge ralentie |
| Prisme | | | | | voit derrière | **perce** |
| Scan | | | | | voit derrière | aveugle |

Le grappin se voit venir : l'adversaire garde le temps de lâcher une langue simple. C'est le pierre-feuille-ciseaux central : langue < bouclier < grappin < langue.

**À plusieurs.** Mur de Caléon + tir de Caléo à travers ; Prisme de Caléane qui guide le grappin d'un équipier ; onde de Caléa sur l'abri où l'adversaire recharge ; dôme pour
relever la pression sur un équipier entravé.

## Ce qui évite l'échange de tirs immobile

Chaque ajout répond à un défaut précis du combat de départ : le plus rentable était de rester face à face et de tirer à chaque recharge.

| Mécanique | Règle | Pourquoi |
|---|---|---|
| Contre parfait | bouclier levé moins de 0,3 s avant l'impact : il ne s'use pas, ma langue est prête, celle de l'attaquant attend 2,2 s | tirer dès que possible devient risqué ; le bouclier demande de lire l'autre, pas de se couvrir d'avance |
| Attaque surprise | langue tirée en étant camouflé : + 12 dégâts, une fois | le camouflage devient une ouverture, pas seulement une fuite |
| Luciole | toutes les 14 s environ, 12 s, à un endroit également éloigné des deux camps et à l'écart des obstacles ; l'attraper avec la langue rend 15 PV, la moitié de la recharge du pouvoir et 1 point dans les modes à score | un but qui se déplace, donc une raison de changer d'angle, et un choix : elle ou l'adversaire |
| Combo Prisme + langue | cible montrée par un équipier : + 8 ; par mon propre Prisme : + 6 | Caléane sert aussi seule, et davantage à deux |
| Combo onde + mur végétal | un mur pris dans une onde alliée devient des ronces : la langue qui le touche entrave son propriétaire 1,1 s | piège végétal qui demande deux joueurs |

Écarté : la **zone à occuper**. Elle rassemblerait des joueurs qui regardent leur téléphone au même endroit ; la luciole donne le même but à distance.
Écarté aussi : les bonus de tir dans le dos, qui pousseraient à courir autour de l'autre.

## Modes

| Mode | Équipes | Fin de manche | Victoire |
|---|---|---|---|
| Duel | 1 contre 1 | élimination, ou 1 min 30 (plus de vie restante) | 2 manches |
| Équipes | jusqu'à 4 contre 4 | 15 éliminations ou 4 min | meilleur score |
| Chacun pour soi | 2 à 8 | 10 éliminations ou 4 min | meilleur score |
| Dernier survivant | 2 à 8 | un seul debout, ou 2 min 30 | 2 manches |
| Créatif | au choix | tout est réglable : vie, durée, manches, score, recharges, réapparition, pouvoirs autorisés | |

Réapparition : 3 s, sur place, puis 1,5 s d'invulnérabilité. Pas de point de réapparition à rejoindre : on n'oblige personne à se déplacer.
Un nouveau mode est une ligne de la table `MODES`.

## Parcours du joueur

Accueil (prénom, créer ou rejoindre) → autorisation de la caméra → repère (jauge circulaire, consigne unique) → l'hôte relève la pièce et pose l'arène → salon → compte à rebours →
combat → résultat → retour au salon. L'écran affiché découle de l'état : une coupure ou un recalage ramène toujours au bon endroit.

## Retours au joueur

- Tir : la langue part à l'appui, sans attendre le réseau ; le serveur décide de l'arrivée.
- Coup donné : « −20 » sous la visée, éclat rose. Bloqué : « Bloqué », éclat vert.
- Coup reçu : bords rouges, flèche vers le tireur, vibration.
- Visée sur une cible à portée : viseur rouge et élargi.
- Révélation : silhouette rouge fixe (Prisme, sûr) ou jaune clignotante (scan, incertain).
- Sons : ceux de l'aventure, synthétisés.

## Équilibrage à vérifier en jeu réel

Les valeurs viennent d'un raisonnement et de parties entre robots, pas encore de joueurs. Sur 720 duels de robots, part de victoires avant puis après le
24/12 : Caléo 73 → 62 %, Caléa 47 → 49 %, Caléon 43 → 42 %, Caléane 37 → 47 % ; manche de 19 → 22 s. Les robots posent dômes et murs au hasard et ne savent pas
s'abriter : ces chiffres montrent une tendance, ils ne prouvent pas l'équilibre entre humains (Caléon, surtout, y est sous-estimé). À observer en premier : durée d'une manche, part des langues bloquées
(viser 25 à 40 %), fréquence du grappin, écart de victoires entre caméléons (viser 45 à 55 %).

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
| Bouclier | bouton à gauche de la langue | bloque 2 langues, 1,6 s ; attaquer le fait tomber | 5 s |
| Scan | pouce gauche | 8 m ; position **approximative et figée** (± 0,4 m) des adversaires, même derrière un mur, 2,2 s | 14 s |
| Camouflage | pouce gauche | presque transparent et invisible au scan, 2,5 s ; tirer révèle | 12 s |

La portée de 6 m et le camouflage viennent de l'aventure. La vitesse de la langue passe de 28 à 14 m/s : à 28 m/s, elle arrive en 0,1 s à 3 m, avant tout réflexe.
Le camouflage remplace l'esquive : une esquive physique, téléphone devant les yeux, est ce qu'il ne faut pas encourager.

## Pouvoirs des quatre caméléons

| Caméléon | Pouvoir AR | Règle | Origine |
|---|---|---|---|
| Caléo | Dôme protecteur | 2,2 m autour de lui, le suit, 4 coups, 6 s, recharge 14 s ; un tir parti de l'intérieur passe | brief ; dans l'aventure ce pouvoir est celui de **Caléon** |
| Caléa | Onde de lenteur | zone de 1,6 m posée au sol jusqu'à 5 m, 5 s ; langues et recharges adverses à 45 % | brief ; dans l'aventure elle a la *Vigilance* |
| Caléon | Mur végétal | 1,4 × 1,5 m, jusqu'à 4 m, 3 coups, 9 s ; laisse passer les langues de son équipe | brief ; dans l'aventure il a le *Bouclier* |
| Caléane | Prisme | 10 m, 4 s ; montre **à toute l'équipe** les adversaires en direct, même camouflés | adaptation directe du *Prisme* de l'aventure |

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

Les valeurs viennent d'un raisonnement et de parties entre robots, pas encore de joueurs. À observer en premier : durée d'une manche, part des langues bloquées
(viser 25 à 40 %), fréquence du grappin, écart de victoires entre caméléons (viser 45 à 55 %).

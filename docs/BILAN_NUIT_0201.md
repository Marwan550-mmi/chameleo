# Bilan de la nuit du 1er au 2 janvier 2027

Écrit à 9 h 05, confirmé à 10 h. **Aucun essai depuis 2 h 31** : le PC a 5 Go de marge mémoire, il en faut 7. MSI Center en réserve 4,7 à lui seul. Tout est poussé sur `montee`, rien sur `main`, aucune version jouable construite cette nuit.

## Maps 1 à 3
Série jouée de 23 h à 2 h 30, en petits groupes. Beaucoup d'essais couvrent plusieurs maps à la fois.

| Map | Testé et réussi | Échec | Pas joué |
|---|---|---|---|
| 1, Grande forêt | chutes à chaque palier, visibilité, serpents, gardien, pouvoirs, trous, langue, indices | panneau « Camoufle-toi » : dégagé 60 % du palier, il en faut plus de 60 | chutes avec le contrôle plus sévère |
| 2, Chutes d'émeraude | finale 3 fois de suite après un premier échec de son groupe d'essais, coopération, visibilité, indices | palier 7 : l'essai signale deux retours au-dessus du vide. La map se termine quand même. Jeu ou essai en cause : pas encore prouvé | chutes avec le contrôle plus sévère |
| 3, Grotte | coopération des 4 bots, chutes à chaque palier, joueur absent, clavier simulé | aucun | halte du palier 5 (préparée, pas dans la scène) ; partie entière au clavier avec l'image de cette nuit |

Communs aux trois, pas rejoués cette nuit : parties simulées, stabilité, histoire, manettes, marches, bulles et noms. Leur dernier passage, le 1er janvier, était réussi.

## Nouvelle map 4, « L'archipel des vents » (hors campagne)

**Testé et réussi, avant 2 h 31**
- les sept étapes finies par quatre bots, et la partie entière en 240 s sans chute (étapes 1 et 2 : une seule réussite par les bots seuls depuis leur correction, les répétitions restent à faire) ;
- un joueur simulé avec trois bots, avec chacun des quatre caméléons, un joueur distrait, un joueur qui s'en va : les sept étapes se terminent. Des blocages trouvés en début de nuit aux étapes 1, 3 et 4 ont été corrigés, puis rejoués avec succès ;
- une chute provoquée à chacune des étapes 1 à 5 : l'étape se termine ;
- fluidité dans Unity : 8,3 à 8,4 ms par image, donc plus de 60 images par seconde.

**Échec restant connu** : aucun, pour la version jouée avant 2 h 31.

**Pas joué**
- tout ce qui a été ajouté après 2 h 31 : orage allégé, lanternes, gros plan d'arrivée, histoires des îles, rubans ;
- fête de fin d'étape, roue qui s'efface, plafond du vol : écrits avant l'arrêt, pas encore dans la scène ;
- chutes au ponton, en vol et dans la finale ;
- une vraie partie au clavier ; le jeu dans un navigateur ; le poids final. (Correction du 2 janvier : la limite de 12 Mo concerne les fichiers de l'archipel, environ 5,5 Mo, pas le jeu entier.)

Le risque de chaque élément et l'essai qui le prouvera : liste « Prêt mais pas joué » de `MAP4_NOUVELLE.md`.

## Temps pour finir, une fois la mémoire revenue
Estimation du temps de machine, d'après les durées déjà mesurées, si aucun essai n'échoue.

| Travail | Durée |
|---|---|
| Maps 1 à 3 : chutes, puis le reste de la série | environ 1 h 05 |
| Archipel : construction de la scène et essais | environ 1 h |
| Map 3 : pose de la halte et essais | environ 50 min |
| Version jouable unique (11 min le 1er janvier) et vérification dans le navigateur | environ 30 min |
| **Total** | **environ 3 h 30**, plus les corrections s'il en faut |

La reprise automatique s’est arrêtée à 10 h sans avoir pu jouer un essai : il faudra la relancer une fois la mémoire revenue.

## Décisions de Radouan
Aucune n'a été prise à sa place.
1. **Panneau « Camoufle-toi » (map 1)** : appliquer ou non la petite correction. Il se replierait seulement quand un caméléon est vraiment derrière, et reviendrait plus vite.
2. **Place de l'archipel dans le jeu** : il reste hors campagne tant que Radouan n'a pas choisi.
3. **Version jouable** : son accord écrit est nécessaire, pour une seule construction. Conseil : après les essais.
4. **Rais de lumière de la map 1** : les garder, les adoucir ou les enlever.

À faire aussi : fermer puis rouvrir MSI Center, ou redémarrer le PC.

## Reprise du 2 janvier, à partir de 10 h 06

- **Chutes, maps 1, 2 et 3 : réussies** (chacun tombe à chaque palier, la map se termine, personne ne retombe aussitôt). Au palier 7 de la map 2, le jeu reposait bien Caléa sur un rocher du fleuve ; c’est le test qui ne connaissait pas ces rochers. Test corrigé pour eux seuls, rejoué avec succès.
- **Série des maps 1 à 3 : terminée** (11 h 29). Dernier passage : stabilité 5 sur 5, parties complètes simulées 6 sur 6 (deux par map), refonte 15, montée et coopération 13, histoire, interface et manettes 20, compréhension et prénoms 24, marches et personnalités 11, indices 3, fusion et lisibilité 17. Tout est réussi.
- **Panneau « Camoufle-toi »** : corrigé, mais encore sous 60 % dans une partie courte (53 %, puis 79 et 75 %). C’est le seul point ouvert des tests des maps 1 à 3.
- **Rayons de la map 1** : trois versions en photo (`docs/captures_nuit_0201/map1_rayons_comparaison.jpg`). **Choix de Radouan : « Adoucis »**, appliqué à la map 1 seulement, moitié moins fort ; scène enregistrée identique à la photo, 8 essais sur 8.
- **Archipel reconstruit avec toutes ses finitions, puis rejoué : tout réussi.** Partie entière en 261 s sans chute ; étapes 1 et 2 répétées ; chutes aux étapes 1, 2, 3, 6 et 7 (les étapes 4 et 5 datent d'avant les finitions) ; joueur simulé avec trois bots aux étapes 3 et 6 ; 8,3 à 8,4 ms par image dans Unity.
- **Archipel en map 5** (choix de Radouan), la Canopée reste la map 4 : 22 essais sur 22 pour elle, aucun de ses fichiers modifié. Cinq mondes lisibles en 1920×1080, 1280×720, 1024×768 et format téléphone ; enchaînement map 3, map 4, map 5, accueil vérifié. Aucun monde n'est verrouillé et la jauge des maps 1 à 4 est inchangée.
- **Halte de la map 3 : posée, 31 essais réussis.**
- **Archipel aux vraies touches** (clavier virtuel branché au jeu, trois bots) : partie entière finie avec Caléo en 350 s, Caléa en 302 s, Caléon en 353 s, aucune chute. Caléane pas jouée ainsi. Chutes aux étapes 4 et 5 rejouées : réussies.
- **Choix des mondes** : les cartes comptaient la finale comme un palier, pas le jeu ni l'écran de victoire. Elles annoncent maintenant 7, 7, 6, 4 et 6 paliers ; aucun fichier de la Canopée n'est modifié. Vignettes des maps 1, 2 et 3 refaites avec le décor actuel, dans le jeu et sur la page du téléphone.
- **Sortie pendant la finale** : une erreur vue une seule fois, dans une prise de vues. Non reproduite par un retour normal à l'accueil ; une protection a été ajoutée par prudence.

### Version jouable du 2 janvier (accord direct de Radouan, une seule, locale)
Construite depuis `5046365` en moins de 7 minutes, vérifiée dans Chrome sur le PC de Radouan (RTX 4060, 1920×1080).
- **Archipel joué en entier par quatre bots** : 258 s, aucune chute, aucune erreur, 60 images par seconde une fois chargé (au plus bas 52,6 pendant la fusion).
- **Maps 1 à 4** : environ 75 s chacune (première partie seulement, 4 à 7 paliers vus), aucune erreur, 60 images par seconde. Arrêt de 1 à 2 s au chargement de chaque map ; deux petits arrêts de 0,1 s au palier 2 de la Canopée.
- **Téléphones simulés** : quatre connectés, coupure, retour et rechargement de la télé réussis. Archipel choisi au menu puis joué avec un téléphone : marche et pouvoir réussis.
- **Poids réel : 143 Mo** (données 104, programme 13, vidéo 24), contre 135 le 1er janvier. Le « 24 Mo » noté alors était le chiffre affiché par Unity, pas le poids du jeu.
- **Détail** : avec l'adresse `?map=archipel`, revenir à l'écran des mondes montre la map 1 choisie. Le parcours normal n'est pas touché.
- **Pas vérifié** : vrais téléphones, vrais joueurs, ordinateur modeste, son à l'oreille.

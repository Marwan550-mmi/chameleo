# Chaméléo — Audit UX du niveau 1 (LOT 1 : diagnostic, 18/12/2026)

Base : `origin/main` eaf9f73 (build WebGL du 18/12, lucioche + « HUD allégé » de Radouane), branche locale `niveau1-ux`.

## Méthode, et ce qui a vraiment été vu

- Lecture des scripts : `Palier2Branche`, `Drawbridge`, `Palier4Leviers`, `Palier5Gardien`, `GuardianMechanism`, `RuneDial`,
  `StoneGiant`, `GameText`, `CaleaTutor`, `HUD`, `TrailSignsBuilder`, et le journal `docs/AMELIORATIONS_CONTINUES.md`.
- Build WebGL servi en local, ouvert dans Chrome en mode démo (`?demo&map=1&palier=3`, puis `palier=7`), avec captures.
- **Limites** : le mode démo joue avec quatre bots. Les bots règlent la branche en moins de 6 s : le pont-levis du palier 3
  n'a pas été vu à l'écran, seulement lu dans le code. Les indications réservées aux joueurs humains (`HintFor`, tutoriels)
  ne s'affichent pas en démo : elles ont été lues dans le code. Aucun test avec un humain ni sur téléphone.

## Le parcours du niveau 1

| Palier | Épreuve | Ce que le jeu attend |
|---|---|---|
| 1 | Les pierres de couleur | Caléa sent les pierres piégées, Caléane révèle celles qui tiennent |
| 2 | La porte de ronces | Caléane trouve la roue → Caléa montre les pièges → Caléo tourne la roue |
| **3** | **La branche (pont-levis)** | Langue sur la branche, se balancer, sauter de l'autre côté, tirer le levier **à la langue** ; 2 au plus passent avant le pont |
| 4 | L'esprit de la forêt | Se cacher dans le buisson de sa couleur, ou se camoufler, quand la lucioche plonge |
| 5 | Le gué invisible | Caléane fait surgir le gué, Caléa repère les pierres fragiles |
| 6 | Les trois leviers (2ᵉ pont-levis) | Caléane révèle le symbole du pont, Caléo passe à la langue puis tire le bon levier **avec sa Force** |
| **7** | **Le réveil du gardien (golem)** | Caléa trouve le mécanisme → Caléane révèle la combinaison → les 4 recopient sur les dalles → Caléo pousse le bloc → le géant se réveille → le dôme de Caléon arrête 2 rochers |
| 8 | Le cœur de la forêt | Chacun sur le socle de sa couleur |

## 1. HUD : trop de voix qui parlent en même temps

Au même moment, la télé peut afficher **jusqu'à 9 canaux de texte ou de pictogrammes** :

1. bandeau du palier au centre (« PALIER 3 SUR 7 / La branche ») ;
2. ligne « Map 1 — La grande forêt · Palier 3/7 · La branche », sous la progression (même info que 1) ;
3. bulle d'objectif au centre (« Tous les quatre : montez sur les dalles… ») ;
4. frise « POUVOIRS À UTILISER, DANS L'ORDRE » en haut au centre ;
5. panneau Caléane / Caléa en bas à gauche (tutoriels + indication du palier + rappels) ;
6. panneau de bois dans le décor (« Active le mécanisme ») ;
7. repères au sol numérotés (pastilles pouvoir 1 › 2 › 3) ;
8. étiquettes au-dessus des objets (« Langue : E », alertes « ! », « Il plonge dans 6 s ») ;
9. bulles des caméléons (répliques) et jauges au-dessus d'eux.

Constats :

- **La même consigne est dite trois fois** : l'objectif (3), la frise (4) et les repères au sol (7) répètent l'ordre des
  pouvoirs ; l'indication du palier (5) le redit encore, par joueur.
- **L'objectif est une phrase longue qui contient la solution** (« Caléane révèle les signes : Caléo tire le levier qui porte le
  signe du pont ! ») : le joueur n'observe plus rien, il lit.
- **Le nom du palier est affiché deux fois** (1 et 2).
- **Décalage vu à l'écran** : la frise annonce déjà l'épreuve suivante (« Caléane › Caléo ») alors que le libellé indique encore
  « Palier 5/7 · Le gué invisible ».
- **Message hors de propos** : en reprenant au palier 7, le panneau du bas affiche « Bienvenue dans la grande forêt ! » par-dessus
  l'énigme (au moins en mode démo).
- **Le panneau de sentier du palier 3 dit « Active le mécanisme » avec un engrenage**, alors que le geste attendu est
  « utilise ta langue » (`TrailSignsBuilder` range `Palier2Branche` avec les mécanismes).

## 2. Pont-levis du palier 3 (la branche)

Ce qui marche : le pont est un vrai mur tant qu'il est levé, le levier est rapproché et balisé, la chute du tablier a un son
et un éclat (`Drawbridge.Animate`), deux caméléons au plus passent.

Ce qui bloque un joueur qui découvre le jeu :

| Question du joueur | Réponse actuelle | Problème |
|---|---|---|
| Que dois-je faire ? | Panneau « Active le mécanisme » + objectif en texte | Le panneau ment sur le geste. Rien dans le décor ne relie le pont levé, la branche et le levier. |
| Qu'est-ce qui est interactif ? | Anneau doré sur la branche, levier doré au loin | Le levier est de l'autre côté : on ne comprend pas qu'il commande le pont tant qu'on ne l'a pas vu bouger. |
| Quel personnage ? | Tous | Rien ne le dit à l'écran ; ailleurs, chaque épreuve a « son » caméléon. |
| Comment tirer le levier ? | **À la langue** | Au palier 6, un levier semblable se tire **à la Force**. Le code couleur doré = langue / orange = Force n'est enseigné nulle part. |
| Pourquoi la branche s'éteint ? | « Deux sont déjà passés : attends… » | La règle des deux passages est invisible : la 3ᵉ personne croit à un bug. |
| Ai-je réussi ? | Son, éclat, bulle « Le pont-levis est baissé » | Pas de lien visible levier → pont (corde, chaîne, lueur qui court). La caméra ne montre pas la descente. |

## 3. Golem du palier 7 (le réveil du gardien)

Mécanique réelle (code) : `Hidden` → Vigilance de Caléa près des dalles ou du bloc → `Found` (mousse soufflée, dalles
éveillées) → Révélation de Caléane → `Revealed` (4 cartes de combinaison au-dessus du géant) → chacun tourne sa dalle d'un
cran en montant dessus → `Unlocked` → Force de Caléo sur le bloc → le géant se réveille, lance des rochers → 2 rochers arrêtés
par le dôme de Caléon → il s'apaise et s'écarte. Un rocher non arrêté repousse, sans renvoyer au point de contrôle.

Cinq problèmes majeurs :

1. **Le même pictogramme veut dire trois choses.** Les icônes des pouvoirs (œil, étincelle, poing, bouclier) servent à la fois
   à la frise « pouvoirs à utiliser », aux repères au sol, **et** aux symboles de la combinaison et des dalles. Un joueur lit
   la combinaison « œil, poing, étincelle, bouclier » comme « utilisez ces pouvoirs dans cet ordre ».
2. **Deux rangées de ronds colorés se superposent** : les repères au sol (1 ✓, 2 ✓, poing, bouclier) sont posés sur la même
   bande que les quatre dalles. On ne distingue pas ce qui est un repère de ce qu'il faut piétiner (capture palier 7).
3. **Le pouvoir de Caléa est utilisé à contre-sens.** Partout ailleurs, Caléa *sent les dangers* et Caléane *révèle ce qui est
   caché* (texte de présentation des pouvoirs). Ici, c'est Caléa qui doit trouver un mécanisme caché. Le joueur qui a appris
   les pouvoirs aux paliers 1, 2 et 5 se trompe de personnage, et rien dans le décor ne signale le mécanisme sous la mousse.
4. **On réveille le géant volontairement, sans le savoir.** Pousser le bloc ouvre-t-il le passage ou déclenche-t-il l'attaque ?
   Le joueur pense résoudre l'énigme et se fait bombarder ; la règle « deux rochers sur le dôme » n'est montrée par aucun
   compteur ni aucune réaction lisible.
5. **Cinq étapes et cinq consignes longues** (« Les dalles sont justes : Caléo, pousse le bloc dans l'encoche ! Caléon,
   prépare ton dôme ! ») : l'énigme devient une lecture d'instructions, pas une observation.

Aussi : avec 1 à 3 joueurs humains, les bots tournent leur propre dalle puis aident celle d'un humain (bien), mais un humain
qui monte sur la dalle d'un autre la fait tourner sans savoir que c'est « celle de quelqu'un » : les dalles n'ont pas de
couleur de propriétaire.

## 4. Plan de correction priorisé (à valider)

Ordre = impact sur la compréhension ÷ risque de casser.

**P1 — HUD (LOT 2), risque faible, scripts UI seulement**
- Une seule consigne à la fois : l'objectif devient un titre court (≤ 6 mots, sans solution : « Traversez le ravin »,
  « Réveillez le gardien ? ») ; les détails ne viennent qu'en indice après blocage (déjà prévu par `CaleaTutor` à 45 s / 90 s).
- Supprimer la ligne « Map 1 — … » en double du bandeau.
- Frise des pouvoirs : ne plus la montrer d'office, seulement à l'appel d'indice ; garder l'ordre au sol.
- Pas de « Bienvenue » ailleurs qu'au palier 1.
- Panneau du palier 3 : « Utilise ta langue » (pictogramme main).

**P2 — Golem (LOT 4), risque moyen, `GuardianMechanism`, `RuneDial`, `Palier5Gardien`, `GameText`, builder**
- Symboles de combinaison qui ne sont **pas** des pouvoirs : 4 runes de pierre (lune, soleil, feuille, goutte) gravées sur le
  géant et sur les dalles.
- Retirer les repères au sol de ce palier (ou les déplacer hors de la bande des dalles).
- Remettre les pouvoirs dans leur sens : **Caléane révèle** le mécanisme et la combinaison ; **Caléa sent le danger** : sa
  Vigilance, utilisée avant de pousser le bloc, montre les cercles où tomberont les rochers (rôle utile, pas obligatoire, ou
  obligatoire si tu veux garder les quatre pouvoirs).
- Mise en scène du réveil : avant la poussée, le géant ronfle et une fissure du bloc pulse vers ses yeux ; au réveil,
  ralenti de 1 s sur son poing levé, puis un compteur visuel sur lui (2 cristaux qui s'éteignent à chaque rocher arrêté).
- Chaque dalle bordée de la couleur de son propriétaire ; mauvaise dalle = petit « clac » et symbole qui tremble.

**P3 — Pont-levis du palier 3 (LOT 3), risque moyen, `Palier2Branche`, `Drawbridge`, `LeverBeacon`, builder**
- Chaîne visible du levier à la charnière du pont, qui s'illumine quand on approche du levier et « court » jusqu'au pont quand
  on le tire ; courte focalisation caméra (≈ 1 s) sur le pont qui tombe, sans bloquer les commandes.
- Levier de la langue visuellement distinct de celui de la Force : anneau d'accroche sur la poignée (le même que la branche).
- Branche fermée : au lieu d'une phrase, l'anneau se ferme avec un cadenas et deux silhouettes cochées « 2/2 ».

**P4 — Tests (LOT 5)**
- Relancer les tests PlayMode existants (`M1_Palier3_*`, `M1_Pont_deux_au_plus…`, `ReveilGardienTests`,
  `M1_Palier7_reveil_du_gardien…`, `GuidageMap1Tests`, `InterfaceTests`) + un test par changement.
- Build WebGL et parcours **joué au clavier** (pas en démo) des paliers 3 et 7, avec captures, pour les profils demandés.
- Les tests sur vrais téléphones restent à faire par l'équipe.

## Points à trancher

- « Le pont-levis » : le palier 3 (la branche) ou le palier 6 (les trois leviers, retravaillé aujourd'hui) ? Cet audit vise
  le palier 3 ; le palier 6 a les mêmes défauts de HUD mais vient d'être refait.
- Golem : accepter de changer les symboles (runes au lieu des pouvoirs) et d'inverser Caléa / Caléane ?
- Coordination : Radouane pousse sur `main` aujourd'hui ; ce travail se fera sur la branche `niveau1-ux` puis en PR.

## 5. Réalisé le 18/12/2026 (branche `niveau1-ux`)

Décision de Marwan pour le golem : un jeu de mémoire avec les signes des pouvoirs, trois manches rapides et simples, et une
mini-cinématique à l'arrivée devant les pierres.

| Lot | Changement | Fichiers |
|---|---|---|
| Golem | Jeu de mémoire : la caméra glisse vers le géant, il remue, les 4 pierres (une par pouvoir, à sa couleur) sortent de la mousse. Il montre une suite (signe au-dessus des pierres + pierre qui brille + une note par signe), puis cache les signes (« ? »). 3 manches : 2, 3, 4 signes. Bon pas : case dorée ; manche gagnée : une gemme s'allume. Erreur : grondement, case rouge, même manche rejouée. Personne ne bouge 12 s : il remontre. Fin : coulée de lumière, le géant se réveille apaisé, s'écarte et salue (plus de rochers, de bloc ni de dôme). Avec un joueur humain, les bots restent en retrait ; sans humain, chaque bot marche sur sa pierre. Plus de frise ni de repère au sol sur ce palier. L'ancienne énigme reste accessible (`GuardianMechanism.memoryGame` décoché). | `GuardianMemory.cs` (nouveau), `GuardianMechanism.cs`, `RuneDial.cs`, `Palier5Gardien.cs`, `Audio.cs` (`PlayNote`) |
| Pont-levis (palier 3) | Panneau « Utilise ta langue » ; corde dorée du levier au haut du pont, parcourue par une lueur (plus vive quand quelqu'un est près du levier) ; quand on tire : la lumière file au pont, la caméra montre la descente (1,6 s, commandes libres). Accroche fermée (deux déjà passés) : cadenas gris au lieu de « Langue : E ». | `Palier2Branche.cs`, `AnchorMarkers.cs`, `TrailSignsBuilder.cs` |
| HUD | « Bienvenue » seulement au début de la map ; consignes des paliers 1, 5, 6 et 7 raccourcies, sans la solution. | `GameText.cs`, `CaleaTutor.cs` |

Tests réellement exécutés (Unity 6000.3.23f1, PlayMode, batchmode) :

- `M1_Palier7_reveil_du_gardien_a_quatre_joueurs` (4 joueurs simulés : pas pendant la démonstration ignoré, erreur puis manche
  rejouée, rester sur une pierre = un seul pas, 3 manches, géant apaisé sans aucun rocher, passage libre) : **réussi** (2 fois).
- `M1_Palier7_reveil_du_gardien_memoire_par_les_bots` (4 bots, 0 erreur, 3 manches) : **réussi**.
- `M1_Palier7_les_bots_ne_jouent_pas_a_la_place_du_joueur` : **échoué** au premier passage (des bots marchaient sur les
  pierres en rejoignant leur place, sans que ça compte), corrigé (ils restent en retrait), **réussi** ensuite.
- Pont et interface : `M1_Palier3_*`, `M1_Pont_deux_au_plus…` (1 à 4 joueurs), `M1_Leviers_*`, `GuidageMap1Tests`,
  `InterfaceTests`, objectifs des maps 1 à 4 : **réussis**. 3 échecs déjà connus avant ce travail : `Ancienne_map3…`,
  `Menus_accueil_mondes_equipe_et_retour` et `Selection_des_personnages…` (`CanvasGroup` manquant sur `Place_Caléo`).
- Chrome (build WebGL du 18/12, `v=202612181443`, mode démo) : palier 7 joué de bout en bout par les bots (consigne courte,
  cases au-dessus des pierres, gemmes, géant qui s'écarte) ; palier 3 : panneau « Utilise ta langue », corde levier → pont.

Pas testé : un humain au clavier sur toute la séquence dans Chrome, et aucun vrai téléphone.
Restes : la bulle de consigne recouvre les cases pendant la toute première démonstration ; cases peut-être un peu petites
sur une télé lointaine.

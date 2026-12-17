# Chaméléo — Cahier des charges des HUD (télévision)

Document destiné aux personnes qui dessinent les interfaces (Figma ou autre). Il décrit **ce que chaque élément doit montrer, où, quand et dans quels états**. Les maquettes produites seront intégrées dans Unity (uGUI) par l'équipe de développement.

Mis à jour le 16 décembre 2026, après les tests joueurs.

---

## 0. Règles communes (à respecter dans toutes les maquettes)

### Écran de référence
- Le format de référence est **1920 × 1080**.
- **Marge de sécurité télévision : 64 px** sur les quatre bords. Aucun texte ni élément important ne doit en sortir.
- Le jeu se joue **à 2–3 m de l'écran**. On teste la lisibilité en regardant la maquette réduite à 25 % sur un écran d'ordinateur.

### Textes
| Rôle | Taille minimale (px à 1080p) | Usage |
|---|---|---|
| Titre | 56 | annonce de palier, titres d'écran |
| Corps | 30 | messages, consignes |
| Étiquette | 26 | noms, boutons secondaires |
| Légende | 22 | informations brèves (touche, état), jamais une phrase entière |

- Le contraste doit être **≥ 4,5:1** (texte sur fond). Pas de texte posé directement sur le décor : il est toujours sur une carte ou une pastille.
- **Une phrase = une idée**, 12 mots maximum pour une consigne.

### Code couleur (une couleur = une signification, partout)
| Couleur | Signification | Ne jamais l'utiliser pour |
|---|---|---|
| **Orange #FF8520** | Caléo, le Protecteur (Force) | un danger, un état |
| **Bleu #388CFF** | Caléa, la Vigilante (Sixième sens) | une information générique |
| **Vert #4DD959** | Caléon, le Gardien (Bouclier) | « réussite », « sûr » |
| **Violet #A861FA** | Caléane, la Rêveuse (Prisme) | une décoration |
| **Doré #FFC83D** | interactif, à utiliser, piste (accroches, indices, bouton principal) | — |
| **Rouge #FF6159** | danger, échec, énergie épuisée | — |
| **Orange alerte #FF9F2E** | attention (énergie faible, danger proche) | un personnage |
| **Crème #FFF7E6 / encre #1D2E2B** | surfaces et textes neutres | — |

- **Jamais une information par la couleur seule.** Chaque état a aussi une icône ou une forme : danger = triangle « ! », accroche = anneau + main, camouflage = œil barré, épuisé = cadenas. Cela compte pour les daltoniens.
- Dans le décor, le **vert franc** des feuilles qui tiennent et le **jaune-brun** des feuilles fanées font partie du décor, pas de l'interface.

### Prénoms
- Les quatre prénoms se ressemblent. **Un prénom apparaît toujours en gras, dans la couleur de son caméléon**, et si possible accompagné de son portrait ou de l'icône de son pouvoir.
- Icônes des pouvoirs : Caléo = poing, Caléa = œil, Caléon = bouclier, Caléane = étincelle.

### Mouvement
- Apparition en 0,24 s (fondu + léger glissement), disparition en 0,14 s.
- Un clignotement ne dépasse jamais 3 fois par seconde. Le réglage « animations réduites » remplace tout rebond par un simple fondu.

### Téléphones
- **Le téléphone reste uniquement une manette.** Aucune consigne, aucun objectif ni aucune aide ne s'affiche sur le téléphone pendant une partie : tout se passe sur la télévision.

---

## 1. HUD indispensables (priorité 1)

### 1.1 Vignettes des caméléons — en bas au centre
- **Utilité** : savoir qui joue qui, avec quelle manette, et si le pouvoir est prêt.
- **Informations** : portrait, prénom (couleur du caméléon), type de manette (clavier, manette, téléphone, bot), anneau de recharge du pouvoir, état (tombé, camouflé, porté…).
- **Comportement** : toujours visible pendant le jeu ; masqué pendant les cinématiques.
- **États** : pouvoir prêt (anneau plein et brillant + petit rebond) / en recharge (anneau qui se remplit, 55 % d'opacité) / actif (anneau qui pulse) / joueur absent (portrait grisé + « bot »).
- **Contraintes TV** : portrait ≥ 96 px, prénom ≥ 26 px, quatre vignettes centrées sans toucher la bulle de la voix guide.

### 1.2 Jauges au-dessus des caméléons — *nouveau*
- **Utilité** : voir l'énergie du camouflage et la recharge du pouvoir **sans quitter le personnage des yeux** (les tests ont montré que la jauge en bas passait inaperçue).
- **Emplacement** : 18 px au-dessus de la tête du caméléon ; elle suit le personnage et reste dans la marge de sécurité.
- **Informations** : à gauche, une pastille « œil barré » et la barre d'énergie du camouflage ; à droite, l'anneau de recharge du pouvoir avec l'icône du pouvoir.
- **Comportement** : invisible au repos (énergie pleine, pouvoir prêt). La jauge apparaît quand on se camoufle, quand l'énergie remonte ou quand le pouvoir recharge. L'anneau affiche « prêt » 1,3 s, puis tout s'efface.
- **États du camouflage** : actif (barre crème + pastille qui respire) / recharge (barre crème pâle) / faible < 25 % (barre orange-rouge qui clignote) / épuisé (barre rouge + cadenas). Pas de vert : le vert est la couleur de Caléon.
- **États du pouvoir** : actif (anneau qui pulse) / recharge (anneau qui se remplit) / prêt (anneau plein, petit « pop »).
- **Contraintes TV** : barre de 104 × 14 px, anneau de 46 px. Elle ne doit pas masquer la bulle de dialogue, qui est au-dessus.

### 1.3 « C'est à toi » — signal au-dessus du caméléon appelé — *nouveau*
- **Utilité** : quand une consigne s'adresse à un caméléon, on voit **immédiatement lequel**.
- **Informations** : pastille ronde de 58 px à sa couleur avec l'icône de son pouvoir, et une flèche vers le bas.
- **Comportement** : apparaît en même temps que la consigne et rebondit doucement pendant sa durée (3,8 à 7,5 s).

### 1.4 Voix qui guide — en bas à gauche
- **Utilité** : premières explications, pistes, dangers.
- **Qui parle** : Caléa (bleue) pour un **danger**, Caléane (violette) pour une **piste**. Leur portrait et leur prénom sont toujours affichés.
- **Informations** : portrait 104 px, étiquette du prénom, bulle crème avec une phrase courte, pastille **« pour : [icône] Prénom »** à la couleur du caméléon qui doit agir.
- **États** : piste (liseré violet) / danger (liseré orange alerte + triangle + texte en gras) / adressée à un caméléon (pastille « pour ») / adressée à tous (pas de pastille).
- **Comportement** : une phrase à la fois, 3,4 à 7,5 s selon la longueur, jamais plus de 2 fois la même. Elle s'efface pendant les mini-trailers.

### 1.5 Message central — au milieu, en haut du tiers central (y ≈ 190 px depuis le haut)
- **Utilité** : un événement important (éclat trouvé, sauvetage, palier réussi).
- **Comportement** : **un seul message à la fois**, file d'attente sans doublon. Il attend la fin de l'annonce de palier.
- **États** : information (étincelle dorée) / réussite (coche) / alerte (triangle).

### 1.6 Annonce de palier — centre
- **Utilité** : nom et consigne du palier au moment où il commence.
- **Informations** : numéro, titre (56 px), consigne en une phrase.
- **Comportement** : 3 s, puis disparaît. Rien d'autre au centre pendant ce temps.

### 1.7 Progression — en haut au centre
- **Informations** : un point par palier (fait / en cours / à venir) et le compteur d'éclats de couleur (« 1/3 »).
- **Contraintes TV** : points de 20 px minimum, l'actuel plus grand.

### 1.8 Jauge d'attachement — en haut à droite
- **Utilité** : le lien entre les quatre caméléons. Elle grandit quand ils s'entraident ; à 100 %, la fusion devient possible.
- **États** : en progression (dégradé des quatre couleurs) / « Fusion prête » (pulsation lente + libellé). Elle n'est **jamais** remplie artificiellement.

### 1.9 Repères des accroches de langue — dans le décor — *nouveau*
- **Utilité** : savoir où l'on peut s'agripper, même derrière un pic ou parmi les cristaux de la grotte.
- **États** : visible de loin (anneau doré 46 px qui respire, 70 % d'opacité) / à portée de langue (anneau 78 px qui bat + main qui agrippe) / joueur humain à portée (étiquette « Langue : E », « Langue : X » ou « Bouton Langue »).
- **À dessiner** : une icône d'accroche propre au jeu (aujourd'hui, une main qui agrippe).

### 1.10 Dangers repérés par Caléa — dans le décor
- **Utilité** : l'effet visible du pouvoir de Caléa.
- **Informations** : pastille ronde orange alerte avec « ! » au-dessus du danger, contour **bleu de Caléa** sur le piège (couleur de la Vigilance : le joueur sait quel pouvoir l'a montré) ; un seul message central « Caléa a repéré : … ».
- **Comportement** : seulement quand Caléa utilise son pouvoir, pendant 7 s.

### 1.11 Indices de Caléane — dans le décor
- **Utilité** : l'effet visible du pouvoir de Caléane.
- **Informations** : lueur dorée sur l'objet + courte légende (« Celle-ci tient bon »).

### 1.12 Carte d'épreuve — bas centre, au-dessus des vignettes
- **Utilité** : présenter une épreuve une seule fois par partie (mini-trailer).
- **Informations** : portrait de Caléane, phrase très courte, portrait du caméléon utile et bouton de son pouvoir dessiné selon sa manette.

### 1.13 Bulles des bots — au-dessus du caméléon
- **Utilité** : comprendre ce que fait un coéquipier joué par l'ordinateur.
- **Messages types** : « Je te laisse chercher… attends-moi près du mécanisme si tu as besoin de moi ! » (il laisse le joueur découvrir), « Je m'en occupe ! » (il agit), « Par ici : on t'attend ! ».
- **Comportement** : 2 à 4 s, une seule bulle par caméléon, prénom coloré.

### 1.14 Livre de conte et présentation des personnages — plein écran — *nouveau*
- **Utilité** : raconter l'histoire et présenter les quatre caméléons au premier lancement de la campagne.
- **Informations** : livre ouvert ; à gauche l'illustration, à droite le texte (corps ≥ 34 px) ; pages des personnages avec portrait, prénom, titre, pouvoir et icône.
- **Comportement** : « Suivant » (saut / Entrée / A), « Passer l'histoire » (Échap / B / bouton visible). Il ne se rejoue pas ensuite, sauf depuis l'accueil (« L'histoire »).
- **À dessiner** : couverture du livre, cadre des pages, ornements, transitions.

---

### 1.15 Frise des relais de pouvoirs — en haut au centre — *nouveau (map 1)*
- **Utilité** : montrer quels pouvoirs une épreuve coopérative demande et dans quel ordre (ex. Caléane révèle, puis Caléo stabilise).
- **Informations** : un titre « Pouvoirs à utiliser, dans l'ordre » ; une pastille ronde par pouvoir, à la couleur du caméléon **et** avec le pictogramme de son pouvoir (poing, œil, bouclier, étincelle), reliées par des chevrons, sur une carte crème ; sous chaque pastille, le prénom (à sa couleur) et le nom du pouvoir (Force, Vigilance, Protection, Révélation). Retour de la professeure (17/12) : sans ces mots, on ne comprenait pas à quoi servait la frise.
- **Mise en page** : une colonne de 116 px par pouvoir, pastille centrée dans sa colonne, chevron exactement entre deux pastilles, coche (26 px) sur le bord bas droit de sa pastille, toujours dans la carte ; carte centrée, largeur selon le contenu (défauts de la capture du 17/12 : pastilles décalées d'une demi-largeur, chevron sur la première pastille, coches hors de la carte). Sur la map 1, la carte et les coches prennent les formes du kit Forêt (voir 1.16).
- **États** : faite = coche encre sur la pastille ; en cours = pleine opacité, bat lentement (immobile si « mouvements réduits ») ; à venir = estompée.
- **Comportement** : visible pendant l'épreuve, reste 2 s après la dernière étape (la réussite se voit), cachée pendant les mini-trailers et la finale ; s'estompe si un caméléon passe derrière ; jamais sur le téléphone.
- **Emplacement** : place fixe en haut au centre, dans la marge de sécurité (64 px). Essayée au-dessus du mécanisme : dans Chrome, elle tombait au milieu de l'équipe et sous le message central.
- **Épreuves (map 1)** : pierres de couleur (Caléane → Caléo), porte de ronces (Caléane → Caléon → Caléo), gué invisible (Caléane → Caléa), leviers (Caléane → Caléo), gardien (Caléa → Caléon → Caléane → Caléo).

### 1.16 Kit HUD Forêt — map 1 — *intégré le 17/12*
- **Source** : `docs/hud/kit_foret/hud-foret.svg` et `jauge-attachement.svg` (maquettes fournies). Les pièces sont **découpées telles quelles** dans les SVG par `docs/hud/kit_foret/decoupe.mjs` (rendu de Chrome, deux fois la taille de la maquette, fond transparent), jamais redessinées : `Resources/Chameleo/HUD/Foret/*.png` + `kit_manifeste.json` (place de chaque pièce dans la maquette, bords de découpe en 9 tranches). Import réglé par `KitHudImport` (sprites sans compression, mipmaps).
- **Placement** : `HudKit.Place` pose une pièce à la position exacte qu'elle a dans la maquette (1 unité SVG = 1 point du canevas 1920 × 1080) ; les pilules s'allongent sans déformer leurs bouts.
- **Éléments branchés (map 1 seulement)** : jauge d'attachement (emblème, nœud qui tourne, gorge, dégradé fixe orange → jaune → vert → bleu → violet découvert par la valeur dans une découpe arrondie, repères 25/50/75 %, étoile vide puis pleine à 100 %, étiquette « ATTACHEMENT ») ; progression (pilule, points faits jaunes / en cours blanc cerclé / à venir beiges, drapeau de la finale, losange des éclats et compte) ; bandeau de palier (planche de bois feuillue, étiquette « Palier n sur 7 », titre crème) ; alertes (pilule crème, pastille d'icône vert foncé, couleur de l'alerte, anneau crème) ; badges des joueurs (anneau de couleur = jauge de pouvoir, disque crème, portrait sur fond beige, point vert foncé = manette, plaque crème du prénom) ; encart de Caléa (encart à feuilles, avatar cerclé de vert foncé) ; frise des pouvoirs (carte du kit).
- **Non branchés** : le panneau de bois de la maquette (aucun HUD actuel ne lui correspond) ; le kit Cristal (`hud-cristal.svg`, map 3) n'est pas activé : la map 3 garde le HUD d'origine.

## 2. Écrans et menus (priorité 1)
| Écran | Emplacement | Points à soigner |
|---|---|---|
| Accueil | plein écran | « Jouer » doré en avant ; « L'histoire », « Paramètres », « Quitter » en secondaires ; contraste ≥ 4,5:1 ; état choisi très visible (contour 4 px + léger agrandissement) |
| Choix du monde | plein écran | une vignette par monde, titre, monde verrouillé ou non |
| Équipe | plein écran | un socle par caméléon avec sa couleur, le joueur qui l'a pris, « prêt » ; QR code pour rejoindre avec un téléphone |
| Pause | centre | Reprendre, Recommencer le palier, Paramètres, Accueil ; **rappel des quatre pouvoirs** (portrait + icône + une ligne) |
| Victoire | plein écran | temps, éclats, entraide ; QR code d'avis |

---

## 3. Améliorations facultatives (priorité 2–3)
| Élément | Utilité | Priorité |
|---|---|---|
| Flèche au bord de l'écran vers un caméléon hors champ | retrouver un retardataire | 2 |
| Sous-titres de la voix off (taille réglable) | accessibilité | 2 |
| Réglage de la taille des textes (100 / 125 %) | grandes télés lointaines, malvoyants | 2 |
| Mode daltonien (motifs sur les quatre couleurs) | accessibilité | 3 |
| Fiche pouvoir rappelée en maintenant un bouton | se rafraîchir la mémoire | 3 |

---

## 4. Livrables attendus des graphistes
1. Une page Figma par élément ci-dessus, avec **tous ses états** côte à côte.
2. Les composants à 1920 × 1080 avec la grille de marge (64 px).
3. Les icônes en SVG monochrome (la couleur est appliquée dans le jeu).
4. Une planche « vue à 3 m » : la maquette réduite à 25 %, pour valider la lisibilité.

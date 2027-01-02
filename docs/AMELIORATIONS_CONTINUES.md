# Chaméléo — suivi des améliorations continues (Map 1, WebGL)

Périmètre : version WebGL. Jusqu'au 11/12, map 1 uniquement ; la mission du 16/12 (immersion, compréhension) touche toutes les maps. `Chameleo.app` n'est pas modifiée.
Chaque ligne de test ci-dessous correspond à une exécution réelle ; les tests « bots » sont des tests PlayMode de l'éditeur
Unity, les tests « WebGL » sont faits dans Chrome sur le build déployé (`WebGL/site`, servi en local), sans téléphone réel.

## En cours

| Mission | Problème | Vérification prévue |
|---|---|---|
| Map 1 : ruisseaux colorés — rendu vu dans Unity et Chrome ; orange réglé le 22/12 (il paraissait doré) ; reste à faire valider couleurs et vitesse par l'équipe (fait le 11/12 : quatre ruisseaux bleu, orange, vert, violet sur `niveau_01_vivante.blend`, copie de la refonte ; tracés relevés sur la carte réelle du sol, hors chemin, arbres et mécanismes ; source avec cristaux, cascade en escalier sur les colonnes jusqu'à la rivière ; shader `Chameleo/Ruisseau` ; placés par `Niveau01Builder.Ruisseaux.cs`, sans collision ; test `Map1_ruisseaux_colores_sources_et_cascades`) | demande du 10/12 (mission intensive) | captures Logs/Ruisseaux, Chrome |

## Prochaines priorités

1. **Gué invisible (palier 5)** : corrigé le 22/12 (voir « Map 1 : gué invisible et luciole »). À surveiller sur de vraies parties.
2. **Plusieurs parties à la suite** dans le navigateur : mémoire, retour au menu, rejouer la map 1.
3. **Console WebGL** : trois shaders cachés d'URP signalés « not supported » au démarrage (CoreCopy, StencilDitherMaskSeed,
   HDRDebugView) — analysé le 22/12, sans correction : voir « Vérifications après la map 2 ».
4. **Hébergement** : servir les `.unityweb` avec `Content-Encoding: gzip` (à vérifier sur l'hébergeur réel).
5. **Autres maps (non autorisé pour l'instant)** : 53 autres matériaux du projet (maps 2 à 4, salle témoin, anciens matériaux) ont le même défaut
   d'émission que la map 1 (couleur de lueur sans mot-clé `_EMISSION`) ; la même passe que `Niveau01Builder.KeepGlowing`
   les corrigerait à leur prochaine reconstruction.

## Problèmes connus hors périmètre

- `Ancienne_map3_objectifs_uniques_et_reussites` échoue (Caléo retenu au bord au palier « Le pont de cristal ») ; échec déjà
  présent avant le 10/12 à 13 h, dans l'ancienne scène de la map 3 (fichiers interdits au commit).
- Manettes : aucune adresse `wss://` réelle n'existe ; `config.js` reste vide tant que le relais n'est pas déployé.
- `Anticipation_de_Calea_signale_les_dangers_a_8_metres_pendant_5_secondes` échoue depuis le changement du pouvoir de Caléa du
  11/12 (un danger à 9 m est maintenant signalé) : le test attend encore l'ancienne portée de 8 m. Vérifié le 17/12 sur le code
  GitHub. À trancher : portée voulue, puis test à mettre à jour.
- Collision restante (audits du 17/12) : 0,1 s dans la passerelle de branches de la map 4 pendant un saut normal (le
  CharacterController lui-même). Le départ coincé contre le socle bleu de la map 1 est corrigé le 22/12.
- Aucun test sur un vrai téléphone n'a été fait. La chaîne complète a été vérifiée dans Chrome avec un relais local
  (`relay/README.md`, « Tester avec de vrais téléphones ») ; limite vue : pendant une coupure silencieuse, la page manette garde
  l'écran de jeu tant que le navigateur n'a pas fermé la connexion (la télé, elle, rend la main à un bot).
- `M_Coeur_Lumiere_Colore`, `M_Salle_Coeur_Colore`, `M_Source_Coloree_Unity` (autres maps) : Unity leur a retiré le mot-clé
  `_EMISSION` dans la copie de travail pendant les tests ; non commités (la version GitHub garde la lueur).
- Tests d'autres maps instables, échecs présents sans les changements de la map 1 (vérifié par exécution de référence) :
  `Map2_objectifs_uniques_et_reussites` (bloque au palier 3 ou 7 selon les parties) ; `M3_Palier1_bots_tiennent_le_cristal…`
  (ancienne map 3, hors campagne : 1 réussite sur 3 sans la correction des bots, 0 sur 3 avec — même blocage au « pont de
  cristal » que `Ancienne_map3…`).

## Mission game design du 16/12 : immersion, compréhension, accessibilité (toutes les maps)

Tests « éditeur » = tests PlayMode Unity (mode batch, bots et entrées simulées). Rien de ce tableau n'a encore été vu dans Chrome
ni sur un vrai téléphone, sauf mention contraire.

| Date | Changement | Vérification réelle |
|---|---|---|
| 16/12 | Jauges au-dessus de chaque caméléon : camouflage (neutre, orange qui clignote quand il faiblit, rouge et cadenas quand il est épuisé), anneau de recharge du pouvoir à la couleur du caméléon ; prénoms colorés ; une consigne montre à qui elle s'adresse | éditeur : `Le_camouflage_et_la_recharge_du_pouvoir_s_affichent_au_dessus_du_cameleon`, `Une_consigne_montre_a_qui_elle_s_adresse`, `Les_prenoms_sont_colores_un_par_un_sans_confondre_Caleo_et_Caleon` : 3/3 |
| 16/12 | Accroches de la langue lisibles sur toutes les maps (anneau doré de loin, main qui agrippe à portée, commande affichée pour un humain) ; un pic ou un pilier qui cache une accroche proche s'estompe, sans supprimer de décor | éditeur : `Une_accroche_se_signale_de_loin_puis_s_allume_a_portee_de_langue` 1/1 ; contrôle Chrome map 3 palier 3 à faire |
| 16/12 | Code couleur au-dessus du vide (map 4) : feuilles vert franc = tiennent, jaune-brun fanées qui frémissent = cèdent ; fissures des dalles plus lisibles | éditeur : `Map4_les_feuilles_qui_tiennent_sont_vertes_et_les_fanees_cedent` 1/1 |
| 16/12 | Bots en solo : ils laissent le joueur humain chercher (25 s seul, 35 s à plusieurs, 7 s pour la Force de Caléo que personne d'autre n'a), l'accompagnent pendant ce temps et disent quand ils prennent le relais ; jamais retenus pour un danger, un bouclier ou un sauvetage | éditeur : `Bots_laissent_le_joueur_decouvrir_puis_aident` 1/1 (map 2, Caléo intervient après 7 s et pas avant) ; tests de non-régression bots (guide, attente map 1, palier 6, cadrage, maps 2 et 4) verts |
| 16/12 | `docs/HUD_CAHIER_DES_CHARGES.md` : emplacement, rôle, états et contraintes TV de chaque HUD, pour l'équipe Figma | document |
| 16/12 | Livre de conte d'introduction (`StoryBook`) : couverture de cuir qui s'ouvre, pages qui tournent, illustrations animées, une page et un exemple animé du pouvoir pour chacun des quatre, berceuse de boîte à musique calculée par le jeu ; avant la première map de la campagne seulement, une seule fois, passable en deux appuis. Texte et direction de la voix off : `docs/HISTOIRE_LIVRE_DE_CONTE.md` | éditeur : `StoryBookTests` 3/3 ; chaque page filmée (`Logs/Livre`) et regardée : corrections de mise en page faites après la première série de captures. **Aucune voix off générée** (pas de clé ElevenLabs) : emplacements `Resources/Chameleo/Histoire/voix_<page>` prêts |
| 17/12 | Grotte (map 3, palier des stalactites) : la forêt de stalactites du plafond et la grande stalactite du gouffre cachaient toute l'équipe ~10 s (mur bleu sombre, seuls les repères d'accroche visibles). Cause : la forêt, plate par sa boîte, était prise pour un sol et n'était jamais estompée ; la grande stalactite n'avait pas de collision d'estompage ; les corps des stalactites d'accroche, rangés hors du décor, n'étaient pas recensés. Les trois s'estompent désormais quand ils cachent un caméléon (la pointe lumineuse de l'accroche reste visible), sans supprimer de décor | éditeur : `Map3_palier3_aucune_paroi_ne_cache_l_equipe` 0/96 vues cachées (captures `Logs/Grotte`) ; audits 4 bots maps 1, 2, 3, 4 terminés (map 3 : 7/7 paliers, 0 chute) ; Chrome (WebGL locale, démo) : équipe et accroches visibles pendant la traversée |
| 17/12 | Interface : titres de monde sur deux lignes qui recouvraient la description ; pastille « pour qui » posée sur le prénom ; badge du camouflage, anneau du pouvoir et appel « c'est à toi » décentrés (positions = bord, pas centre) ; bouton « Passer » armé dont le texte recouvrait l'icône, fenêtre de confirmation portée à 4 s ; carré blanc vide de « Manettes indisponibles » remplacé par un clavier | éditeur : tests compréhension, livre 3/3, QR 1/1 ; Chrome (clavier, sans téléphone) : écran des mondes, carte, livre passé en deux appuis, anneau du pouvoir au-dessus de Caléo. Jauge du camouflage vue seulement en test éditeur |
| 17/12 | Cinématique de fusion (map 4) : préchauffage complété — la lumière de la fusion (variantes « lumière additionnelle » des shaders) est allumée une image au chargement, et la finale attend que les sons de la fusion soient calculés (10 s au plus) pour ne jamais les calculer pendant la cinématique | Chrome, `?demo&map=4&palier=5`, profil neuf (cache des shaders vide), sans bridage d'arrière-plan : de « Success » à « Done » aucune image de plus de 25 ms, minimum 50 i/s ; mêmes mesures sur la build du matin et sur la version en ligne : aucune image de plus de 25 ms non plus (les à-coups de 67 et 72 ms relevés avant ne se reproduisent pas dans ces conditions) ; chargement inchangé (accueil 2,1 s, map 4 0,2 à 0,3 s) ; 4/4 tests fusion |
| 17/12 | Manettes téléphone : aucun bouton ni joystick ne reste enfoncé après une coupure. La télé relâche tout quand un téléphone se déconnecte ou se reconnecte ; la page manette relâche tout quand elle passe en arrière-plan, quand l'écran se verrouille, quand la connexion tombe et sur « Changer ». « Changer » répond aussi au deuxième doigt (pouce gauche sur le joystick) et passe à 44 px de haut en paysage | test PlayMode `Aucun_bouton_ne_reste_enfonce_apres_une_coupure` ; relais `npm test` 3/3 ; Chrome, émulation tactile d'iPhone, télé + téléphone sur un relais local, build du 17/12 : 15/15 (l'ancienne page : 4 échecs, « Changer » au deuxième doigt et 38 px de haut en paysage) ; détail dans `docs/TEST_MANETTES_TELEPHONE.md`. **Aucun vrai téléphone testé** |
| 17/12 | Collisions (« les caméléons traversent des objets »). Cause commune : les déplacements imposés (langue, bousculade, sauvetage, tyrolienne, rassemblement final, marche de la fusion) se font sans le CharacterController et passaient en ligne droite à travers le décor. `BodyPath` teste le corps du caméléon le long du trajet. Traction : suspendu à l'écart du poteau, passage au-dessus du rebord. Bousculade : jamais vers un point qu'on n'atteint qu'en traversant. Sauvetage à la langue : arc plus haut au-dessus d'une rambarde. Tyrolienne : on lâche la ligne contre le poteau d'arrivée. Rassemblement final : chemin du NavMesh vérifié, petit bond là où il frôle un socle. Fusion (map 4) : détour autour des menhirs et petit bond sur la marche du socle du cristal (0,5 m, plus haute qu'un pas) | audits 4 bots, temps passé par un caméléon dans un objet solide, premier audit → audit final : map 1 0,4 → 0,0 s ; map 2 0,6 → 0,0 s ; map 3 0,7 → 0,0 s ; map 4 1,4 → 0,1 s (un saut sur la passerelle de branches, en jeu normal) ; les 4 maps terminées par les bots (map 2 : 189 s, 8/8, 6 chutes) ; tests langue (hissage ×2, dont un échec confirmé sur l'ancien code), bousculade ×4, sauvetages, finale, fusion ×4 ; trajets vers les socles (maps 1 et 2, 492 départs) : 24 traversaient un objet, 1 reste (départ coincé contre le socle bleu de la map 1) |
| 17/12 | Série PlayMode complète après ces changements | 186 réussis, 5 échecs : `Map2_objectifs_uniques_et_reussites` (instable, connu) ; `Seule_la_Force_de_Caleo_brise_la_gangue`, `Map1_bulle_ne_recouvre_pas_le_titre_du_palier`, `M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter` réussissent lancés seuls (échecs liés à l'ordre de la série) ; `Anticipation_de_Calea_signale_les_dangers_a_8_metres_pendant_5_secondes` échoue aussi sur le code GitHub sans ces changements |
| 17/12 | Contrôle dans Chrome des corrections précédentes (build du 17/12, profil neuf) | titres de monde sur deux lignes lisibles ; icône clavier (accueil et carte « Clavier ZQSD ») ; livre de conte passé en deux appuis sur Échap ; pastilles des interventions (qui parle, pour qui) hors du texte ; appel du pouvoir et jauge de camouflage centrés au-dessus de Caléo ; jauge de camouflage (C maintenu : pleine, puis 60 % à 3,7 s ; relâché : Caléo réapparaît, jauge grise qui se recharge) ; grotte palier 3 : équipe visible, crochet doré lisible |

## Mission du 17/12 : optimisation complète de la map 1 (WebGL)

Ordre suivi : comparaison Blender/Unity → code couleur → épreuves → sauts au-dessus de l'eau → caméra et décor qui masque →
collisions → Chrome. Tests « éditeur » = tests PlayMode Unity (bots et entrées simulées) ; « Chrome » = build WebGL locale.

| Date | Changement | Vérification réelle |
|---|---|---|
| 17/12 | Comparaison Blender (référence) / Unity, objet par objet (`niveau_01_vivante.blend`) : aucun décor, cascade, ruisseau, relief ni lumière manquant. Écart réel : l'angle de caméra. Le Blender compose la map pour une caméra **de côté** (le parcours défile de gauche à droite) ; Unity la filmait dans l'axe du parcours, où les ponts, arches et cascades se superposaient à l'équipe. Caméra de groupe reprise du Blender (décalage (0, −13, +15) côté Blender) ; panneaux de piste et arc-en-ciel final tournés vers cette caméra | vues des 8 paliers sous les deux angles (`MapInspector.VuesAngleCamera`) ; audit 4 bots : map terminée 8/8, 0 chute |
| 17/12 | Code couleur des pouvoirs appliqué à chaque épreuve (orange = Force de Caléo, bleu = Vigilance de Caléa, vert = Bouclier de Caléon, violet = Révélation de Caléane) : pierres de couleur violette (révélée) puis orange (à stabiliser), pièges en pierre nue fissurée ; roue cachée violette qui passe à l'orange quand Caléo la tourne ; barrière du gardien orange ; yeux du gardien rouges (ennemi) ; leviers à **signes** (étoile, cœur, éclair) au lieu de couleurs, pour les daltoniens | éditeur : série map 1 (32 tests), 31 réussis puis 37/37 après correction du test des leviers (statut du bot renommé « attend les signes ») |
| 17/12 | Frise des relais de pouvoirs (`PowerRelay`) : en haut au centre de la télé, une pastille par pouvoir de l'épreuve en cours, dans l'ordre (couleur **et** pictogramme du caméléon), coche quand l'étape est faite, battement lent sur l'étape en cours, 2 s de plus après la réussite ; s'estompe si elle passe devant un caméléon ; jamais sur le téléphone. Cinq épreuves : pierres de couleur, porte de ronces, gué, leviers, gardien. Première version ancrée au-dessus du mécanisme : dans Chrome (palier 2), elle tombait au milieu de l'équipe et sous le message central, d'où la place fixe | éditeur : `M1_Frise_des_pouvoirs_suit_le_relais` ; Chrome : voir plus bas |
| 17/12 | Sauts au-dessus de l'eau simplifiés sans supprimer l'épreuve : gué invisible avec une seule pierre fragile par rangée (deux pierres sûres par rangée au lieu d'un chemin unique en zigzag), pierres visibles 20 s au lieu de 16, 1,1 s pour quitter une pierre qui se fissure (au lieu de 0,75 s) ; pierres de couleur : un piège tremble de plus en plus pendant 0,7 s avant de s'enfoncer (au lieu de 0,45 s), la pierre orange laisse 1,2 s à un autre que Caléo | éditeur : `M1_Palier1…` et `M1_Palier5_gue_invisible` réussis, 0 chute (gué traversé en 11 s de jeu par les bots) |
| 17/12 | Boutons sans ombre (« Passer l'histoire », « Paramètres », « Quitter », « Retour ») : au survol ou au focus, le contour passait devant le fond et cachait texte et icône sous une pastille jaune. Contour toujours derrière le fond | vu dans Chrome sur la build du 17/12 (souris sur « Passer l'histoire ») ; éditeur : `Le_contour_de_focus_reste_derriere_le_fond_des_boutons` |
| 17/12 | Décor qui masque, avec la nouvelle caméra (audit 4 bots) : poteaux d'ancrage 14,9 s (21 s avant), buisson 8,5 s, pont de planches 0,6 s, tous estompés progressivement, jamais supprimés | éditeur : `Audit_map1_quatre_bots` |
| 17/12 | Collisions du décor (audit `MapInspector.AuditDecor`) : 22 décors en relief traversables sur une zone de marche (53 à l'audit du 3/12), dont 11 buissons laissés traversables exprès ; les rochers, troncs et lanternes restants sont près d'un point d'apparition, d'une sortie ou d'un mécanisme (jamais bloqués) | audit éditeur ; audit 4 bots : 0 chute |
| 17/12 | **Contrôle dans Chrome** (build WebGL v=202612170849, mode démo à quatre bots, paliers 1 à 8) : caméra de côté, équipe visible à chaque palier ; pierres violette et orange, pièges fissurés entourés du bleu de Caléa ; frise en haut au centre qui coche Caléane puis Caléon à la porte de ronces, cachée pendant les présentations ; gué traversé, pierres fragiles fissurées ; signe en étoile du pont et nouvelle phrase des leviers ; frise du gardien à quatre étapes ; finale « Toute la famille est réunie ! » ; « Passer l'histoire » lisible au survol | Chrome, sans téléphone réel |

## Mission du 17/12 (soir) : retours de la professeure sur la map 1, pont du palier 3, kit HUD Forêt

Retours reçus par mail (« remarques map1 de Loizon ») : frise incomprise et mal affichée ; pauses des présentations d'épreuve ;
mauvaises cases du gué qu'on traverse en courant ; pièges du palier 1 trop évidents ; esprit plongeant peu visible et facile à éviter.
Tests « éditeur » = tests PlayMode Unity (bots et entrées simulées) ; « Chrome » = build WebGL locale ; aucun téléphone réel.

| Date | Changement | Vérification réelle |
|---|---|---|
| 17/12 | Plus aucune présentation d'épreuve sur la map 1 (trois au catalogue, trois posées par le constructeur) : plus de pause ni de caméra retenue. À la place, ce qu'il faut actionner porte la couleur du caméléon dont le pouvoir sert, avec un repère au sol et un léger battement de lueur sur l'objet lui-même (pierre orange, roue, barrière, leviers lourds) ; la rune du gardien passe du violet (Caléane la révèle) à l'orange (Caléo la brise) ; le gardien et les ronces virent au **vert** pendant leur charge (Caléon doit lever son bouclier). Les maps 2 à 4 gardent leurs présentations | éditeur : `M1_Couleurs_dans_le_decor_sans_presentation` (aucune présentation, personne figé pendant 6 s) ; épreuves jouées par les bots : porte de ronces, gardien |
| 17/12 | Gué : une pierre fragile cède **au premier contact**, même en pleine course (collision ôtée dans la même image, plus de temps de fissure). Les bots montent sur une pierre tout droit depuis la rive (une diagonale frôlait une pierre fragile) et redescendent sur la rive si leur pierre n'a plus d'issue | éditeur : `M1_Gue_une_pierre_fragile_fait_tomber_meme_en_courant` à l'arrêt, en marchant et en courant (pierre effondrée, chute, jamais l'autre bord) ; `M1_Palier5_gue_invisible` réussi en 11 s de jeu, 0 chute ; `M1_Attente…` réussi |
| 17/12 | Palier 1 : les deux pierres pièges sont colorées comme les bonnes (une orange, une violette) et cèdent dès qu'on s'y pose ; seules de fines fissures, le prisme de Caléane (qui n'allume que les bonnes) et les repères bleus de Caléa les trahissent | éditeur : `M1_Couleurs…` (deux pièges colorés, sans délai) ; `M1_Palier1…` réussi par les bots |
| 17/12 | Esprit plongeant (palier 4) : plus gros, suit l'équipe au-dessus d'elle, vise un caméléon (il le suit pendant l'alerte puis se verrouille 0,45 s avant le piqué), cercle d'impact clignotant au sol, traînée et lueur **vertes** (bouclier de Caléon), une attaque toutes les 7,5 s ; sous le dôme de Caléon, on n'est pas touché (règle des coups déjà en place, pas de test séparé) | éditeur : `M1_Palier4_esprit_et_buissons` réussi par les bots |
| 17/12 | Pont-levis du palier 3 : un mur invisible à la mesure du pont dressé (ôté dès qu'il s'abaisse) ; Caléon se balance à la branche **à côté** du pont (accroche lue sur le maillage de la branche, 1,16 m de marge) | éditeur : `M1_Palier3_personne_ne_traverse_le_pont_dresse` (0 passage, 0 chute) |
| 17/12 | Frise des pouvoirs : titre « Pouvoirs à utiliser, dans l'ordre », prénom et pouvoir sous chaque pastille ; pastilles centrées dans leur colonne, chevrons entre deux pastilles, coches dans la carte (défauts de la capture) | éditeur : `M1_Frise_des_pouvoirs_suit_le_relais` (textes, pastilles et coches dans la carte, chevrons centrés sans chevauchement) |
| 17/12 | Kit HUD Forêt branché sur la map 1 : pièces découpées telles quelles dans les SVG fournis (voir `HUD_CAHIER_DES_CHARGES.md` § 1.16) ; jauge d'attachement, progression, bandeau de palier, alertes, badges des joueurs, encart de Caléa, carte de la frise. Kit Cristal non activé (map 3 inchangée) | éditeur : 24/26 tests d'interface, de fusion et de la map 1 réussis ; les deux échecs (`Map2_objectifs…`, `Ancienne_map3…`) échouaient déjà le 17/12 à 6 h 29 |

| 17/12 | Corrections après le contrôle dans Chrome : (1) le bandeau du titre de palier recouvrait le bas de la frise → la frise s'efface pendant les 3 s du titre puis revient ; (2) le portrait de Caléa/Caléane, décalé d'un demi-diamètre, passait à moitié sous l'encart → recentré (map 1 seulement ; les autres maps gardent ce décalage, non modifiées) ; (3) l'esprit plongeant restait blanc : la traînée utilisait un matériau qui ignore la couleur des sommets et la lueur verte s'ajoutait à un corps blanc → corps teinté vert foncé, traînée verte ; il n'est plus estompé comme un décor quand il passe devant l'équipe ; (4) la consigne centrale cachait l'esprit qui plane au-dessus de l'équipe → elle s'estompe tant qu'il est derrière | éditeur : `M1_Frise_des_pouvoirs_suit_le_relais` (titre affiché, jamais en même temps que la frise), `Map1_encart_du_guide_ne_cache_pas_le_portrait`, `M1_Palier4_esprit_et_buissons` ; Chrome : voir le contrôle ci-dessous |

| 17/12 | **Contrôle dans Chrome** (build WebGL v=202612171422, mode démo à quatre bots, paliers 1 à 7 et finale, 2560 × 1490, 1280 × 720 et 1024 × 768) : aucune présentation d'épreuve, personne n'est figé ; pierres orange et violettes, pièges colorés et fissurés ; titre du palier puis frise « Pouvoirs à utiliser, dans l'ordre » avec prénoms et pouvoirs, coches dans la carte ; pont dressé contourné, Caléon se balance à côté puis le pont s'abaisse ; esprit vert au-dessus de l'équipe, cercle d'impact vert, consigne estompée quand il passe derrière, dôme de Caléon ; gué traversé par les bots, pierres fragiles fissurées ; gardien : frise à quatre étapes cochée ; « Monde réussi », 8 paliers sur 8, 0 sauvetage. HUD du kit Forêt net et sans chevauchement aux trois tailles | Chrome, bots ; la chute en pleine course sur une pierre fragile n'a été testée que dans l'éditeur (entrées simulées), pas à la main dans Chrome ; aucun téléphone réel |

Problème connu, non corrigé : `M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter` échoue par intermittence (un saut de
dégagement de Caléo, sans chute ; le pont s'abaisse) ; déjà en échec le 17/12 à 9 h 39 et 10 h 44, avant ces changements.

## Mission du 18/12 : pont, leviers, buissons de l'esprit, repères au sol et mur de ronces (map 1)

Tests « éditeur » = tests PlayMode Unity (entrées simulées et bots) ; « Chrome » = build WebGL locale ; aucun téléphone réel.

| Date | Changement | Vérification réelle |
|---|---|---|
| 18/12 | Pont de la branche (palier 3) : **deux caméléons au plus** de l'autre côté avant que le pont-levis s'abaisse. Dès que deux sont passés ou en route, l'accroche de la branche se ferme pour les autres (elle s'éteint presque) ; personne n'est lâché en plein balancement ; le levier ne répond qu'à ceux de l'autre rive. Corrigé au passage : un caméléon posé juste au bord de l'autre rive n'était compté ni passé ni en route, un troisième pouvait traverser | éditeur : `M1_Pont_deux_au_plus_de_l_autre_cote_avant_l_abaissement` avec 1, 2, 3 et 4 joueurs (entrées simulées, bots pour les autres) : jamais plus de 2 de l'autre côté avant l'abaissement, refus seulement une fois 2 passés, aucune chute, tout le monde finit par passer ; `M1_Palier3_*` passent. Chrome (v=202612180854) : pont abaissé, l'équipe traverse ensemble |
| 18/12 | Leviers : halo à leur couleur (doré : langue, tout le monde ; orange : Force de Caléo), colonne de lumière, étincelles, cercle au sol d'où on l'actionne ; tout bat de loin et s'intensifie à portée, s'éteint une fois tiré. Levier du premier pont rapproché : 1,4 m après la charnière, côté caméra (il était 6 m plus loin, de l'autre côté) | éditeur : `M1_Leviers_balises_et_levier_du_premier_pont_rapproche` (4 leviers balisés, allumés dès l'arrivée, levier du premier pont 1,1 m après le pont et à l'écran, éteint une fois tiré) ; `M1_Palier6_Caleo_traverse_et_tire_le_bon_levier` passe. Chrome : levier doré, colonne et cercle au sol juste après le pont |
| 18/12 | Clairière de l'esprit : un vrai buisson de la forêt dans chacun des quatre massifs colorés (orange Caléo, bleu Caléa, vert Caléon, violet Caléane) cache **son** caméléon, sans camouflage ; trois buissons verts cachent quiconque s'y camoufle. Caché, l'esprit ne le vise plus et son piqué l'épargne ; ressorti, il redevient une proie. Buissons fluorescents, pictogramme, frémissement et feuilles à l'entrée | éditeur : `M1_Esprit_buissons_de_couleur_cachent_leur_cameleon` : chacun caché dans son buisson, pas dans celui d'un autre, dans un vert seulement camouflé ; tous cachés, 2 piqués sans viser ni toucher personne ; Caléo ressorti est visé puis touché, les autres épargnés (3 passages de suite après correction du test). Chrome : Caléa cachée dans le buisson bleu pendant l'alerte ; lueur adoucie après le contrôle (elle virait au blanc) |
| 18/12 | Repères au sol à l'arrivée des épreuves qui demandent des pouvoirs (paliers 1, 2, 4, 5, 6, 7) : une pastille lumineuse par pouvoir, couleur et pictogramme du caméléon, numérotées et reliées par des chevrons dans l'ordre ; la pastille en cours bat, les faites se cochent. Étapes lues dans l'épreuve elle-même (aucune fausse indication) ; aucun repère à la branche ni à la finale | éditeur : `M1_Reperes_au_sol_couleurs_des_pouvoirs_attendus` (6 repères, étapes identiques à celles de l'épreuve, aucun ailleurs, allumés et à l'écran dès l'arrivée). Chrome : corrigé après contrôle — les pastilles s'empilaient de haut en bas, pictogrammes couchés, orange viré au doré ; désormais lues de gauche à droite (1 › 2 › 3), orange franc |
| 18/12 | Porte de ronces (palier 2) : le mur ne tire plus de boules d'épines. Le dôme de Caléon n'y servant plus, l'épreuve demande Caléane (trouver la roue) → Caléa (montrer les pièges autour de la roue) → Caléo (tourner la roue) ; frise, repère au sol, consignes et bots suivent | éditeur : `M1_Palier2_porte_de_ronces_mecanisme_cache` (plus aucune ronce tireuse, Caléo jamais chassé de la roue, Révélation, Vigilance et Force utilisées) et `M1_Frise_des_pouvoirs_suit_le_relais`. Chrome : frise « Caléane ✓ › Caléa ✓ › Caléo », porte ouverte, aucune boule |
| 18/12 | Série complète (map 1 entière dont partie par quatre bots, interface, couleurs, cadrage, maps 3 et 4) | 67/69 ; échecs : le test des buissons (coup reçu par un caméléon encore en réapparition : test corrigé, 3/3 ensuite) et `M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter` (échec constant depuis le 17/12 à 9 h 39, avant cette mission) |

Problèmes connus, non corrigés : `M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter` (un saut de dégagement de Caléo
au bord du ravin, sans chute) ; trois messages « ERROR: Shader » dans la console Chrome, identiques dans la build du 17/12.

## Terminé

| Date | Mission | Résultat des tests (réels) |
|---|---|---|
| 10-11/12 | Cinématique de victoire de la map 1 : les quatre se rassemblent au pied du cristal central, s'élèvent avec quatre rubans et fusionnent au-dessus du cristal, qui s'illumine de toutes les couleurs (zoom caméra) ; le caméléon arc-en-ciel (copie de `chameleon_animkit.fbx` préparée dans Blender) naît devant le cristal ; la jauge ATTACHEMENT se remplit en entier à l'écran (front lumineux, gerbe d'étincelles) sans changer la valeur de jeu | `M1_Fusion_complete_jauge_intacte_et_fin_propre` (5 phases dans l'ordre, jauge jamais modifiée ni cachée, fusion simultanée, jauge pleine à l'écran, carte suivante sans état résiduel), `M1_Fusion_equipe_dispersee_chacun_rejoint_sa_place` ; captures 16:9, 4:3, 21:9 regardées image par image ; suite complète : 145/152 — 3 échecs de `Map1_par_quatre_bots_personne_ne_quitte_le_cadre` dus à la cinématique (les quatre montent au-dessus du cristal) : les images de cinématique sont exclues de la limite de jeu et le cadrage pendant la réussite et le rassemblement est vérifié dans `FusionTests` (relancés : 3/3, 0 image hors cadre en jeu) ; `M1_Musique_de_victoire_prete_bien_avant_la_finale` a échoué une fois dans la suite complète (musique de 0 s), réussi seul et après la cinématique — à surveiller ; 3 échecs connus hors map 1 (ancienne map 3 ×2, nénuphar map 2 instable) |
| 10/12 | Palier 6 (trois leviers) débloqué : l'équipe suit Caléo depuis le bord du ravin | 3/3 tests « chaque levier peut être le bon » ; partie complète bots 4/4 répétitions sans sortie d'image |
| 10/12 | Ponts-levis traversés un par un sur l'axe du tablier | partie complète bots, aucune chute au palier 3 sur 4 répétitions |
| 10/12 | Esprit de la forêt limité à sa clairière | palier 4 + partie complète, 4/4 |
| 10/12 | Icône de la jauge : symbole du lien (quatre queues enroulées) | test jauge toujours visible ; captures Chrome 16:9, 4:3, 21:9 |
| 10/12 | Palier 3 (la branche) débloqué en 16:9 : l'équipe attend au bord du trou, levier atteint à 3,3 m (portée 6 m) ; journal `?journal` enrichi (palier, ordre du bot, retenue au bord) | Chrome 16:9 : partie complète du palier 1 à la finale (`CHAMELEO_DEMO_FIN`, 1 chute normale au grappin), avant : bloqué > 2 min ; tests M1_Palier3, cadrage map 1, scène : 3/3 |
| 10/12 | WebGL : INVALID_ENUM supprimés à la source, favicon intégrée, sauvegardes en synchronisation automatique | console Chrome : 0 erreur, seul l'avertissement attendu du relais |
| 10/12 | Série complète map 1 + interface + cadrage | 29/30 (seul échec : ancienne map 3, hors périmètre) |
| 10/12 | Tests PlayMode de la map 1 au format du navigateur : `TestKit.TvScreen` impose 1280×720 (16:9) au chargement de la map 1, la partie complète par bots tourne en 16:9, 21:9 (1680×720) et 4:3 (1024×768), résolution d'origine (640×480) rendue après chaque test | `ECRAN_TEST 1280x720 / 1680x720 / 1024x768` lus dans les journaux (le mode batch applique bien la résolution) ; a révélé 2 échecs au palier 6 en 16:9, invisibles en 640×480. Première version : la résolution rendue n'était pas la bonne et 6 tests d'autres maps échouaient ensuite (repassés seuls) ; corrigé, `ECRAN_TEST rendu 640x480`, tests caméra suivants verts |
| 10/12 | Palier 6 en 16:9 : le cadre s'élargit (+6 m de rayon coopératif) tant que Caléo est seul de l'autre côté du ravin, jusqu'à la fin du palier | « chaque levier peut être le bon » 3/3 en 16:9 et 3/3 en 21:9 (avant : levier 03 non atteint, Caléo retenu à 0,5 m) |
| 10/12 | Bots : plus de « saut de dégagement » au premier pas après une attente (minuteur de blocage remis à zéro à l'arrivée ; pas pendant la retenue au bord de l'image, qui privait les bots du pas de côté qui les dégage) — Caléo se jetait dans le ravin du palier 6 (1 partie complète sur 3 environ) | nouveau test `M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter` : échoue sans la correction (saut, 1 chute), passe avec (pont baissé en 3 s, 0 chute) ; cause trouvée grâce au nouveau journal des chutes (trajectoire + raison du dernier saut, `BotBrain.LastJump`) |
| 10/12 | Repères lumineux de la map 1 : 8 matériaux brillaient dans l'éditeur mais pas dans la build (anneaux dorés de la langue, glyphes de la porte et de la roue, rune du gué, veines de lumière, bourgeons de ronce, yeux du gardien, cœur coloré) — couleur d'émission sans mot-clé `_EMISSION`, retiré par URP à cause du drapeau « émission noire » | reconstruction : `NIVEAU01_EMISSION` × 8 ; test `M1_Reperes_lumineux_ont_leur_emission` : 0 matériau éteint ; pas de comparaison visuelle avant/après faite dans Chrome |
| 10/12 | Finale : musique de victoire calculée par tranches pendant la partie (≈ 530 000 échantillons calculés d'un bloc au moment de la victoire figeaient l'image : 12 i/s dans Chrome) ; journal `CHAMELEO_ACCROC` des images de plus de 50 ms en mode démo | test `M1_Musique_de_victoire_prete_bien_avant_la_finale` ; `M1_Finale_coeur_de_la_foret` ; Chrome : minimum 47,6 i/s dans la finale, aucun à-coup en jeu |
| 10/12 | Bots : un bot qui attend (sans rien tenir) se rapproche d'un coéquipier retenu au bord de l'image, par un chemin sûr du navmesh (sol ferme tous les 0,5 m, aucun danger à 3 m) ; attente souple réservée aux attentes libres de la map 1 (pont-levis, gué, leviers) | test `M1_Attente_les_bots_rejoignent_une_joueuse_retenue_au_bord` : sans la correction Caléane reste retenue 11,4 s sur 14 ; avec : 2,3 s, les bots avancent de 3,5 m, 0 chute, l'équipe traverse ; parties complètes 16:9 / 21:9 / 4:3 : 0 sortie d'image, 0 chute |
| 10/12 | Interface : la bulle d'un personnage ne recouvre plus le titre du palier (poussée sous le titre, puis retour) ; la carte d'épreuve devient transparente quand elle cache un caméléon | tests `Map1_bulle_ne_recouvre_pas_le_titre_du_palier`, `Map1_carte_d_epreuve_ne_cache_pas_l_equipe` |
| 10/12 | Manettes : chaîne télé → relais → manette vérifiée dans Chrome (relais local, deux onglets ; **pas un vrai téléphone**) : salon, choix du caméléon, départ, joystick, saut, vibrations (`navigator.vibrate` appelé), coupure réseau de 8 s puis reconnexion automatique au même caméléon ; procédure de test sur vrais téléphones ajoutée à `relay/README.md` | relais : 3/3 tests ; Chrome : 208 messages d'entrée reçus par la télé, 46 « haut », 1 saut ; la télé voit la fermeture puis la reconnexion |
| 10/12 | Suite PlayMode complète après ces changements (build `v=202612102103`) | 146/147 ; seul échec : `M3_Palier1` (ancienne map 3, connu) ; `Map2_objectifs` et `Palier4_bots_se_camouflent` passent cette fois (instables) |
| 10/12 | Suite PlayMode complète (hors diagnostics, audits, ancienne map 3) après ces changements | 140/144 ; les 4 échecs existent sans ces changements (exécutions de référence) : `Ancienne_map3`, `Map2_objectifs` (instable), `Palier4_bots_se_camouflent` map 2 (1/3 avec, 0/3 sans), `M3_Palier1` ancienne map 3 |

## Performances observées (Chrome, build local)

| Date | Écran | Moyenne | Minimum sur 5 s |
|---|---|---|---|
| 10/12 | 1280×689, qualité Mobile, paliers 1 à 3 | 60 i/s | 41,7 à 55,6 i/s |
| 10/12 | 1280×689, qualité Mobile, map 1 complète (paliers 1 à 8) | 60 i/s | 40 à 52,6 i/s ; 12 i/s une fois à l'arrivée dans la finale (chargement) |
| 10/12 (build b313843) | 1280×689, qualité Mobile, paliers 6 à 8 (tests Unity en cours en parallèle) | 60 i/s | 47,6 à 52,6 i/s, finale comprise (avant : 12 i/s) ; aucun `CHAMELEO_ACCROC` en jeu, seulement aux chargements de scène (361 ms map 1) |

## 18/12/2026 — Map 1, palier 7 : « Le réveil du gardien » (refonte)

- Petite salle devant le pont. Un géant de pierre endormi (bas-poly, fissures et cœur de magma lumineux, yeux, cristaux, mousse, ronflements) ferme le passage. Ses pièces sont créées au lancement, sans fichier de maillage (`StoneGiant`, `LowPolyMeshes`).
- Déroulé, pouvoir par pouvoir (`GuardianMechanism`, `Palier5Gardien`) :
  - La Vigilance de Caléa trouve le mécanisme caché : dalles, rainure, encoche et bloc.
  - La Révélation de Caléane affiche la combinaison au-dessus du géant.
  - **Mini-jeu à quatre** (`RuneDial`) : chacun monte sur une dalle pour tourner son symbole jusqu'à recopier la combinaison.
  - La Force de Caléo pousse le bloc dans l'encoche, ce qui réveille le géant : yeux, fissures, redressement, poussière, secousse. Les commandes ne sont jamais bloquées.
  - Le dôme de Caléon arrête 2 rochers : le géant s'apaise, s'écarte et s'incline.
- Un rocher non arrêté repousse sans renvoyer au point de contrôle. La Force sur le bloc scellé le fait seulement trembler, avec un conseil.
- Tests : la map 1 se reconstruit sans erreur. Le test à quatre joueurs simulés (`ReveilGardienTests`) **réussit** : combinaison recopiée en 6 tours de dalles, 3 rochers arrêtés par le dôme, 1 refus du bloc scellé. Il écrit 8 captures dans `unity/Chameleo/Logs/Palier7/`, non commitées. Le test des bots (`M1_Palier7_reveil_du_gardien_chaque_pouvoir_compte`) n'a pas encore été lancé. Pas encore de build WebGL ni de vérification dans Chrome. Aucun test sur téléphone.

## 18/12/2026 — Dernières corrections WebGL

- **Larve volante (esprit de la forêt, map 1)** : elle était violette et transparente à 26 %. Elle passe en **blanc opaque** avec une vraie texture générée (`Art/Niveau01_Foret/Genere/T_Larve_Esprit_A.png` : blanc nacré, anneaux de segments, grain fin) et un léger éclat. C'est `Niveau01Builder.LarvaSkin` qui règle `M_Esprit`, utilisé uniquement par la map 1. Le corps reste blanc pendant l'alerte (`DivingPredator.keepBodyColors`, réglé seulement sur la map 1) : la menace se lit à la lueur, à la traînée et au cercle verts. Le plongeon et l'attaque ne changent pas.
- **Grosse bulle à droite** : c'était la carte QR « Rejoindre » du HUD de jeu. Elle s'affichait 22 s au début de chaque map, et 30 s après une déconnexion, quand les téléphones sont actifs. Elle est retirée du HUD de jeu. Les cartes QR de l'accueil et du menu pause restent.
- **« Passer l'histoire » sur le téléphone** :
  - Pendant l'intro, le message `lobby` porte `story: true` et la page manette (`Resources/Chameleo/controller.html`, recopiée dans `manette/index.html` au build) affiche un grand bouton « Passer l'histoire », au-dessus du salon comme de la manette.
  - L'appui envoie `{t:"skip"}` et la TV termine l'intro (`IntroVideo.RequestSkip`). Un double appui ne lance qu'une transition : le bouton est désactivé après le premier envoi, et la TV ignore les appuis suivants. Si le message se perd sur le réseau, le bouton se rouvre au bout de 4 s.
  - Le bouton disparaît à la fin de l'histoire.
  - Correctif au passage : un « Passer » demandé avant que la vidéo soit prête est désormais compté comme un passage (`IntroVideo.Skipped`).
- Tests automatisés (PlayMode), tous réussis :
  - `ManettesTelephoneTests` (5 tests), dont `Le_telephone_passe_l_histoire_une_seule_fois` (client WebSocket local, double appui) et `Aucune_carte_QR_en_jeu` (téléphones actifs, 25 s de map 1).
  - `M1_Esprit_buissons_de_couleur_cachent_leur_cameleon` et `M1_Palier4_esprit_et_buissons`.
- Diagnostic conservé : `DiagnosticBulleDroiteTests` relève les grands éléments affichés à droite de la TV pendant la map 1.
- **Test WebGL dans Chrome** (build du 18/12, `localhost:8094`, relais local `ws://localhost:8099` passé dans l'URL : `config.js` n'a pas changé), téléphone émulé dans un deuxième onglet :
  - le bouton est absent hors de l'histoire et apparaît pendant l'intro ;
  - un double appui ne fait qu'un seul envoi ;
  - le bouton disparaît, l'intro se termine et le téléphone passe à la manette ;
  - la partie démarre sans carte QR ;
  - la larve est blanche et opaque pendant son vol et pendant l'alerte.
- Correction trouvée pendant ce test : le bouton chevauchait « Prêt » ; la barre du bas du salon est désormais masquée pendant l'histoire.
- Aucun test sur un vrai téléphone.

## 18/12/2026 — Map 1 : la lucioche remplace la larve, HUD allégé

- **Esprit de la forêt** (la créature qui plonge sur les buissons, palier 4) :
  - Il prend le modèle de la lucioche (`Resources/Chameleo/Lucioche/lucioche_animkit.fbx`, identique au fichier de Téléchargements), posé par `Level01/LuciocheModel` sous le corps que déplace `DivingPredator`.
  - Le plongeon, l'alerte, le cercle d'impact, les buissons et les touches ne changent pas.
  - L'ancien maillage Blender (`INT_Z3_Esprit`) reste dans la scène, masqué, et ne revient que si le modèle manque.
  - Les vraies animations du modèle suivent le comportement : `fly` en ronde, `lock_on` pendant l'alerte, `dive` pendant le piqué (jouée à la durée du piqué), `bite` quand il touche un caméléon. S'y ajoutent un léger flottement et une inclinaison dans les virages.
  - Taille ajustée : environ 2 m d'envergure à l'écran (le premier essai faisait 4 m).
- **Couleurs simples des lucioches** (demande du 18/12) :
  - Le modèle s'affichait blanc, car la texture intégrée au FBX n'était pas reprise à l'import.
  - `Characters/LuciochePaint` découpe le maillage selon les os et pose des aplats tirés de la palette du modèle : corps et tête prune, abdomen ambré qui luit, ailes crème, pattes et antennes sombres. Les matériaux sont opaques.
  - Ces couleurs valent pour l'esprit et pour les lucioches du gué et des dalles (`Lucioche.cs`, map 1 et salle témoin).
  - Le FBX est importé avec Read/Write (`isReadable: 1`), nécessaire pour lire le maillage dans WebGL.
- **Grand panneau de gauche supprimé** : c'était la carte d'étapes `StepChecklist` de l'épreuve des trois leviers.
  - Le guidage passe dans le décor : repère au sol déjà en place (pastilles numérotées violet puis orange), leviers balisés, symbole révélé.
  - En cas de blocage (20 s sans progrès), une flèche à la couleur du caméléon attendu rebondit au-dessus de lui (`Level01/ActorArrow`), avec une courte bulle d'appel, une onde au sol et une vibration de sa manette. Tout s'efface quand l'action est faite.
  - `StepChecklist.cs` reste dans le projet, sans utilisation.
- **Nom de la map et du palier** : une ligne discrète sous la pilule de progression (« Map 1 — La grande forêt · Palier 6/7 · Les trois leviers »), seulement sur la map 1.
- **Frise « Pouvoirs à utiliser, dans l'ordre »** : elle n'est plus permanente. Elle se montre 6 s au début de l'épreuve et à chaque pouvoir réussi, puis s'efface ; l'ordre reste au sol.
- Tests automatisés (PlayMode) :
  - `GuidageMap1Tests` (2 tests) réussis : esprit opaque en couleurs simples, animations `fly`, `lock_on` et `dive` vues, il plonge toujours ; leviers sans panneau, flèche sur Caléane quand l'équipe est bloquée, frise qui s'efface, nom de la map et du palier affiché.
  - Réussis aussi : `M1_Palier4_esprit_et_buissons`, `M1_Esprit_buissons_de_couleur_cachent_leur_cameleon` (échec isolé de timing au deuxième passage, réussi seul), `M1_Frise_des_pouvoirs_suit_le_relais`, `M1_Leviers_balises_et_levier_du_premier_pont_rapproche`, `M1_Palier5_gue_invisible`, `M1_Palier6_Caleo_traverse_et_tire_le_bon_levier` et `M1_Palier6_chaque_levier_peut_etre_le_bon` (×3), ainsi que 14 tests sur 16 d'`InterfaceTests`.
  - Échecs qui existaient déjà avant ce travail :
    - `M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter` (échouait déjà le 17/12 et le 18/12 au matin) ;
    - `Menus_accueil_mondes_equipe_et_retour` et `Selection_des_personnages_synchronisee_avec_les_cartes` : il manque un `CanvasGroup` sur `Place_Caléo`, dans la refonte de l'accueil (826949a), code non touché ici.
- Test WebGL dans Chrome (build du 18/12, `localhost:8094`, mode démo avec bots) : l'esprit-lucioche est coloré, opaque et bien visible pendant son piqué ; la lucioche du gué est colorée ; le nom de la map et du palier s'affiche sous la progression ; plus de panneau d'étapes. La flèche des leviers n'a été vue que dans les tests PlayMode (en démo, les bots ne restent pas bloqués). Aucun test sur un vrai téléphone.

## 21/12/2026 — Menu : sélection des caméléons

- Correction d'un bug dans `TeamPage.Enter` (`MenuDesignPages.cs`) : `GetComponent<CanvasGroup>() ?? AddComponent…` ne marche pas sur un composant Unity, car dans l'éditeur `GetComponent` rend un faux null. Le `CanvasGroup` n'était jamais ajouté et l'écran de sélection levait une `MissingComponentException` sur `Place_Caléo`. Il est maintenant ajouté avec `TryGetComponent`. Dans un build WebGL, `GetComponent` rend un vrai null : le build n'était pas touché.
- `InterfaceTests` mis à jour pour la refonte de l'accueil du 18/12 (rendus 2D, places `Place_…` avec badge J1 et statut) : `Menus_accueil_mondes_equipe_et_retour` et `Selection_des_personnages_synchronisee_avec_les_cartes` sont **réussis**. Le reste d'`InterfaceTests` est réussi (13 tests), sauf `Ancienne_map3…`, échec déjà connu.

## 22/12/2026 — Map 1 : restes corrigés

- **Palier 6, les trois leviers** : Caléo ne saute plus au bord du ravin après une longue attente.
  - Cause trouvée avec une trace image par image. Caléo est de l'autre côté du ravin, pont levé, et la joueuse sur la rive d'en face. La règle « laisse chercher » (`BotPacing`) l'envoyait vers elle, donc vers le bord. Le palier le renvoyait vers l'avant dès qu'il repassait la ligne du ravin. Il oscillait au bord, se croyait bloqué et faisait un saut de dégagement.
  - Le NavMesh trouvait un chemin complet malgré le pont levé. Le bot ne rejoint plus un joueur que si le sol existe tout le long du chemin, sans marche plus haute qu'un pas. Sinon, il l'attend sur place, tourné vers lui.
  - `BotBrain` : jamais de saut de dégagement pour un bot qui accompagne seulement (« laisse chercher ») ou qui est retenu par le bord de l'image ; il contourne. Le minuteur de blocage repart de zéro quand un bot quitte une attente pour un nouveau but.
- **Palier 3, pont de branches** : quand les deux passages sont faits, les anneaux de la branche affichent « 2/2 passés » au lieu de disparaître sans explication. Un anneau (copie de celui de la branche) est posé sur la poignée du levier tant qu'il n'est pas tiré.
- **Palier 7, le réveil du gardien** : les cases de la combinaison sont 25 % plus grandes, à la même hauteur. Si la consigne cacherait les cases, elle descend sous l'équipe ; si elle les cache encore, elle s'estompe.
- **Frise des pouvoirs** (palier 6) : elle ne s'affiche plus avant que le titre de son palier soit à l'écran.
- **Finale** : un caméléon collé contre le socle bleu fait un petit pas pour s'en écarter, puis le contourne. Avant, faute de trajet libre, son corps traversait le socle en ligne droite.
- **Ruisseau orange** : dans Chrome, il paraissait doré. Il passe à un orange plus rouge (`#FF6418`) et devient plus opaque (0,9 au lieu de 0,7 ; cascade 0,92), car transparent sur l'herbe verte, il se mélangeait en jaune. Seuls l'orange et sa cascade changent (`M1_Ruisseau_Orange`, `M1_Cascade_Orange`, `Niveau01Builder.Ruisseaux.cs`).
- Le gué invisible (hésitation et chute) restait ouvert à ce moment-là ; corrigé plus tard le même jour, section suivante.
- Tests automatisés (PlayMode, éditeur Unity) :
  - Nouveaux tests réussis :
    - `M1_Pont_branche_fermee_2_sur_2_et_anneau_sur_la_poignee` ;
    - `M1_Palier7_la_consigne_ne_cache_pas_les_cases` (aucune case cachée pendant la démonstration) ;
    - `M1_Frise_jamais_avant_le_titre_de_son_palier` ;
    - `M1_Finale_depart_colle_au_socle_bleu_sans_traverser`. Il contient un bloc d'essai et 15 départs collés au socle : aucun trajet ne fait passer le corps dans un objet. Échoue avec le code de GitHub.
  - `M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter` joue maintenant 4 essais par série : 0 saut. Avant la correction, 4 sauts sur 4, avec une trace de l'oscillation.
  - Série large (map 1, interface, compréhension, audits à quatre bots des maps 1 à 4) : 77 réussis, 4 échecs. Elle a tourné avec un garde-fou de plus sur les pas de côté des bots. Ce garde-fou a fait échouer `Map4_objectifs_uniques_et_reussites` et `Carte_d_epreuve_ne_cache_pas_l_equipe` ; il a été retiré. Ensuite, ces deux tests, `Map2_objectifs…`, `Map3_objectifs…` et `M1_Palier6_apres_une_longue_attente…` sont réussis (5 sur 5).
  - Échecs qui existaient déjà : `M1_Attente_les_bots_rejoignent_une_joueuse_retenue_au_bord` (chute au gué, aussi avec le code de GitHub) et le diagnostic d'hésitation au gué. `M1_Esprit_buissons_de_couleur_cachent_leur_cameleon` a échoué une fois, puis réussi seul (déjà vu instable le 18/12).
- Test WebGL dans Chrome : build du 22/12 (`v=202612220914`), déployé dans `WebGL/site`, servi en local (`localhost:8094`), mode démo avec bots uniquement :
  - Palier 7 : la consigne « Retenez les signes du gardien… » s'affiche sous l'équipe et ne cache plus les cases (avant : posée dessus).
  - Palier 3 : le ruisseau orange se lit orange ambré, avec encore des reflets dorés (avant : jaune doré).
  - L'anneau sur la poignée du levier ne se distingue pas à cette échelle : vérifié seulement par le test PlayMode (position sur la poignée).
- Non fait : une partie au clavier dans Chrome (le mode démo ne laisse jouer que les bots) et tout test sur un vrai téléphone.

## 22/12/2026 — Map 1 : gué invisible et luciole

- **Gué invisible (palier 5)**, chutes et hésitations corrigées (`GueInvisible.cs`) :
  - Une pierre réservée le reste 0,6 s pour le bot qui y va : deux bots ne se la reprennent plus à chaque image.
  - Un bot trop près de l'eau recule d'abord tout droit, puis se place face à sa pierre. Avant, il longeait le bord et passait sur la pierre fragile voisine.
- **Une seule luciole sur la map 1**, celle des buissons (palier 4). Celle du gué est retirée (`LuciocheSpawner.cs`). Elle touchait et repoussait les caméléons en pleine traversée, ce qui explique probablement une partie des chutes.
- Tests automatisés (PlayMode, éditeur Unity, quatre bots) :
  - `M1_Palier5_gue_les_bots_ne_zigzaguent_pas` fait maintenant partie de la série normale : 8 essais, 0 hésitation, 0 chute, réussi deux fois de suite.
  - `M1_Attente_les_bots_rejoignent_une_joueuse_retenue_au_bord`, qui échouait souvent, est réussi deux fois de suite.
  - `GuidageMap1Tests` vérifie qu'aucune luciole ne reste au gué ; audit complet de la map 1 à quatre bots réussi.
  - `M1_Esprit_buissons_de_couleur…` échouait par intermittence pendant sa mise en place : un piqué lancé contre un caméléon encore à découvert pouvait l'atteindre pendant que le test plaçait les autres. Le test replace alors l'équipe avant de commencer ses vérifications, qui n'ont pas changé.
- Test WebGL dans Chrome : build `v=202612221036`, déployé dans `WebGL/site`, servi en local, mode démo avec bots : au palier 5, pierres révélées, pièges signalés, traversée en cours sans chute vue et sans luciole ; au palier 4, l'esprit-luciole des buissons plonge toujours.
- Non fait : partie au clavier dans Chrome et test sur un vrai téléphone.

## 22/12/2026 — Map 2 : refonte coopérative des chutes d'émeraude

- **Épreuves** : chaque palier demande plusieurs caméléons.
  - Palier 1 : Caléane révèle un pont englouti, deux caméléons sur les fleurs le font remonter.
  - Palier 2 : Caléo pousse les rondins, puis l'équipe passe la cascade sous le dôme de Caléon.
  - Palier 3 : traversée à la langue ; le bord du ravin est protégé.
  - Palier 4 : Caléa démasque le serpent caché, Caléo l'assomme, tout le monde passe camouflé.
  - Palier 5 : Caléane révèle l'anneau voilé par les embruns, Caléon tend la tyrolienne.
  - Palier 6 : réunis sur le lotus, les quatre donnent leur pouvoir dans l'ordre Caléo, Caléa, Caléon, Caléane.
  - Palier 7 : Caléa repère les poissons, Caléon protège. La finale ne change pas.
- **Décor** (`blender/levels/niveau_02_vivante.blend`, script `blender/scripts/refonte/n2_vivante.py`) : lotus, pontons, carpes, arche, rondins, branche ; cascades colorées, brumes opaques retirées ; HUD et signes de pouvoir au sol comme sur la map 1.
- **Palier 6 bloqué dans Chrome** : trois causes trouvées avec une trace image par image, à cadence imposée.
  - Sur une image longue (10 images/s ou un à-coup), le délai de grâce du saut (0,1 s) expirait alors que le caméléon était au sol : le saut était refusé et il courait dans l'eau. Au sol, le saut est maintenant toujours accepté (`CharacterMotor`). Un joueur humain était concerné aussi, sur toutes les maps.
  - Trois bots pouvaient sauter ensemble vers le même petit nénuphar : la place était dite libre alors qu'un autre arrivait.
  - Si un caméléon était déjà passé quand le groupe tombait, le lotus l'attendait pour toujours. Il ne compte plus ceux qui sont sur l'autre rive.
- **Palier 3** : un creux entre la rampe et le ravin, fermé par la corniche invisible, piégeait un bot. La corniche suit maintenant le bord de la rampe.
- Tests automatisés (PlayMode, éditeur Unity, bots) :
  - 41 réussis sur 41 (maps 1 et 2) après la correction du saut ; puis 6 sur 6 après celle de la corniche.
  - Nouveaux : `Palier6_lotus_reussi_a_faible_cadence` (8, 10, 14, 25, 60 images/s et cadence irrégulière ; à 10 images/s il échouait avant), `Palier6_lotus_repart_apres_une_chute_si_Caleo_est_deja_passe`, `Palier2_puis_3_personne_ne_reste_coince_au_bord_du_ravin` (échouait 3 fois sur 3 avant), `CooperationMap2Tests` (4 tests).
  - Audit à quatre bots : 180 s, 8 étapes sur 8, aucune chute.
- Test WebGL dans Chrome (bots, mode démo, servi en local) :
  - Palier 6 réussi 3 fois sur 3 (build `v=202612221505`).
  - Partie complète sur le build final `v=202612221515` : 212 s, 8 étapes sur 8, aucune chute.
- **Fluidité** (Chrome, Mac M3, 1280 × 720) : 60 images/s en moyenne sur les paliers des maps 1 et 2 qui ont été mesurés. Les 13 images/s relevées plus tôt n'ont pas été retrouvées après le redémarrage du Mac et la libération du disque : aucun réglage graphique n'a été changé.
- Reste ouvert :
  - Quelques à-coups isolés pendant la partie : jusqu'à 1,8 s au palier 3, 0,7 s au palier 2, 0,5 s à la finale.
  - Palier 4 plus long dans Chrome (70 s) que dans l'éditeur (38 s).
  - Pieds qui glissent environ 10 % du temps de marche pour Caléon et Caléane.
  - Si un joueur prend Caléane et ne fait rien, le palier 1 n'avance pas.
  - Les matériaux d'eau, d'écume et de cascade de la map 2, d'abord laissés hors commit (liste des fichiers interdits), ont été publiés ensuite avec l'accord du responsable (`99232d3`).
- Non fait : partie au clavier dans Chrome et test sur un vrai téléphone.

## 22/12/2026 — Vérifications après la map 2

- **Map 1, palier 6, Caléo : non reproduit, à surveiller.** `M1_Palier6_apres_une_longue_attente_Caleo_repart_sans_sauter` (4 essais par passage) :
  - réussi une fois dans la série des maps 1 et 2 ;
  - lancé pour 10 passages, arrêté au deuxième par un échec : aucun saut de dégagement de Caléo, mais une chute dans l'équipe au quatrième essai. On ne sait pas encore qui est tombé. Le jeu tournait en même temps dans Chrome et ralentissait le test.
  - Seconde série interrompue avant tout résultat (mémoire du Mac saturée).
  - **Soir du 22/12, Mac au calme : 10 passages réussis sur 10** (40 essais, aucune chute, aucun saut de dégagement).
  - Nouveau test `M1_Palier6_longue_attente_a_faible_cadence` (6, 8, 10, 15 images/s et cadence irrégulière) : 5 sur 5, 20 essais sans chute. À cadence fixe les essais d'une même série se ressemblent beaucoup : la preuve est moins forte que le nombre ne le laisse croire.
  - La chute vue une fois n'a pas été reproduite, sa cause reste inconnue : aucun code du jeu modifié. Si elle revient, le test écrit maintenant qui tombe, pourquoi, et ses 26 dernières images.
- **Map 1, palier 3, levier** : vu dans Chrome (build `v=202612221515`, bots) ; le cercle doré, le halo et le rayon se voient bien. Rien à corriger.
- **Trois shaders « not supported »** : internes à Unity (URP), 21 Ko en tout. Ils contiennent des passes écrites pour un niveau graphique (4.5) que WebGL 2 n'a pas : copie multi-échantillons, débogage HDR, fondu par stencil (mode non choisi dans les réglages du projet). Aucun effet visible trouvé. Les retirer demanderait de modifier le paquet URP ; le message n'est pas masqué.
- **Parties à la suite dans Chrome** (bots, build `v=202612221515`, deux séries dans la même page) :
  - maps 1 puis 2 : 0 chute, environ 60 images/s, mémoire de la page de 367 à 398 Mo ;
  - maps 1, 2 puis 3 : toutes terminées, 421 Mo à la fin ; map 1 sans chute mais un à-coup de 1,9 s au palier 3 (des recherches sur le disque tournaient en même temps), map 2 avec 2 chutes, map 3 sans chute ;
  - pause, retour à l'accueil, choix du caméléon, nouvelle partie et « Recommencer le monde » : progression remise à zéro. Le compteur d'éclats, lui, est conservé exprès.
- **Map 2, palier 4 : Caléo n'atteignait jamais le serpent caché dans le navigateur.** L'équipe attend à l'abri, Caléo part 12 m plus loin et le bord de l'image l'arrêtait 3 m trop tôt : camouflage vidé, repéré, renvoyé. Les bots finissaient par passer sans l'assommer, en 55 à 71 s.
  - Correction (`Palier4Serpents.CoopSpreadBonus`) : le cadre s'élargit tant que le gardien repéré n'est pas assommé, pour les joueurs aussi.
  - Pourquoi les tests ne le voyaient pas : la map 2 était testée en 640 × 480. Les paliers et audits des maps 2 et 3 (nouvelle map 3) passent en 16:9.
  - Tests (éditeur, bots) : nouveau `Palier4_Caleo_atteint_le_gardien_en_16_9`, 0 sur 3 avant, 3 sur 3 après, 27 s sans chute. Ensuite 43 sur 43 (map 2, paliers de la map 3, audits) ; audits complets : map 2 en 177 s, map 3 en 128 s, aucune chute.
  - Chrome (bots, build `v=202612221815`) : palier 4 en 39 s au lieu de 65 à 74 s ; map 2 complète en 189 s, 8 étapes sur 8, aucune chute, environ 60 images/s, aucun à-coup de plus de 0,25 s pendant le jeu.
  - Reste : une chute isolée à la langue au palier 3 de la map 2 dans un des tests, rattrapée au point de contrôle.

## 22/12/2026 — Map 3 : préparation (lecture seule, aucune correction faite)

Scène de la campagne : `Niveau03_GrottesLumiere`, construite par `Niveau03LumiereBuilder.cs`. L'ancienne map 3 (`Niveau03_GrottesCristal`) n'est pas concernée. Relevé fait dans le code et les matériaux, sans lancer le jeu : les lignes « à confirmer » doivent être vues en jeu avant toute correction. Début du travail seulement quand la map 1 est stable (palier 6 : 10 passages sur 10).

| Ordre | Écart avec les maps 1 et 2 | Constat | Fichiers |
|---|---|---|---|
| 1 | État de départ | À mesurer d'abord : tests `M3L_*`, `Audit_map3_quatre_bots`, puis une partie dans Chrome (chutes, attentes, images/s) | `NouvellesMapsTests.cs`, `AuditGameplayTests.cs` |
| 2 | Pauses | Établi : cinq présentations d'épreuve (paliers 1, 2, 4, 5, 6) bloquent les commandes ; retirées de la map 1 à la demande de la professeure. La map 2 en garde quatre au catalogue | `TrialTeaserCatalog.cs` |
| 3 | Repères au sol | Établi : aucun signe de pouvoir au sol (`PowerFloorSign`), présent sur les maps 1 et 2. Utile surtout au cristal bloquant, au sentier et au levier | `Niveau03LumiereBuilder.cs`, modèle : `Niveau02Builder.Cooperation.cs` |
| 4 | Coopération | Établi : le palier 3 se franchit chacun pour soi à la langue ; au palier 5, le bouclier de Caléon prévu par la fiche n'est pas demandé ; au palier 6, les bots tirent le levier sans attendre que Caléane le révèle | `CrossingCourse.cs`, `ShelterCrossing`, `Palier6PontPierre.cs` |
| 5 | Chutes | À confirmer : pas de bord protégé au palier 3 ni sur le sentier (2,6 m de large), alors que la map 2 a une corniche invisible | `Niveau03LumiereBuilder.cs` |
| 6 | Joueur inactif | À confirmer : la serrure de couleurs (palier 2) attend les quatre caméléons ; un joueur qui ne fait rien peut bloquer l'équipe. Même question au cristal violet | `ColorLock.cs`, `Palier1PontCristal.cs` |
| 7 | HUD | Établi : kit illustré actif sur les maps 1 et 2 seulement ; la map 3 garde l'ancien HUD (kit Cristal non activé) | `HudKit.cs` |
| 8 | Lueurs | Établi : `M_Cristal_Sur_Violet` a une couleur de lueur mais pas le mot-clé `_EMISSION`. Les quatre `M_Cristal_Eteint_*` sont dans le même cas, mais ils doivent paraître éteints avant la finale : ne pas les rallumer par une passe globale | `Niveau03LumiereBuilder.cs` |
| 9 | Caméra | À confirmer : décalage plus haut (16 m) et grandes stalactites devant l'équipe ; l'estompage existe déjà et a un test (`Map3_palier3_aucune_paroi_ne_cache_l_equipe`) | `Niveau03LumiereBuilder.cs`, `ComprehensionTests.cs` |

- Déjà acquis, car commun à toutes les maps : le saut toujours accepté au sol, même sur une image longue.
- À ne pas toucher sans accord : `M_Pont_Cristal`, `M_Predateur`, matériaux d'eau et de cascade de la map 3 (liste des fichiers interdits). Le constructeur les modifie : ils resteront hors commit après une reconstruction.

## 22/12/2026 — Map 3 : lisibilité et coopération (première étape)

- **Image** : lumière d'ambiance et soleil plus forts, halo réduit ; cristaux et veines ramenés sous le blanc dans le navigateur (`KeepCrystalColours`). Les cristaux éteints de la finale ne changent pas.
- **Pouvoirs** : repères au sol et frise aux paliers 1 (Caléane), 2 (Caléo), 4 (Caléa) et 6 (Caléane puis Caléo).
- **Commandes** : les cinq présentations qui les bloquaient sont retirées, comme sur la map 1.
- **Palier 6** : le levier est caché ; Caléane le révèle, Caléo le tire. Sans action de Caléane, il apparaît après 45 s.
- **Défaut trouvé dans Chrome, corrigé** : la créature du palier 5 chassait encore au palier 6 et frappait l'équipe devant le levier (4 chutes dans chacune de trois parties). Elle ne chasse plus que pendant son palier (`activeDuring`). Test sur six moments d'arrivée : 1 échec avant, 0 après.
- **Parois rouges** : une reconstruction a produit une carte de reflets saturée (pic 3364, normal 6,8). Un nouveau calcul ne reprend plus les reflets du précédent, jusqu'à quatre essais puis une erreur. L'origine de la saturation n'est pas connue et ce rattrapage n'a pas encore servi.
- **Diagnostic** : `?journal` écrit aussi chaque chute avec sa cause (`CHAMELEO_CHUTE`).
- Tests (éditeur, bots) : 26 sur 26. Chrome (bots, build `v=202612221851`, une partie) : 7 étapes sur 7 en 85 s, aucune chute, environ 60 images/s après le chargement, aucun à-coup de plus de 0,25 s.
- Non commités (liste interdite) : sept matériaux de cristaux et deux profils `PP_Niveau03_Lumiere*`. Le build contient les nouvelles couleurs ; le projet Unity ne les a qu'après une reconstruction de la scène.
- Reste : coopération des paliers 3 et 5, bords du palier 3 et du sentier, `M_Cristal_Sur_Violet`, HUD, caméra. Map 4 : son rapace n'a pas non plus de limite de palier, à tester.
- **Joueur absent, paliers 1 et 2 : pas de défaut.** Si un autre joueur est actif, un bot relaie l'absent après 60 s et l'épreuve se termine (`Joueur_absent_relaye_l_epreuve_se_termine`, 8 cas sur 8, éditeur). Un joueur seul qui s'arrête est attendu par les bots : règle existante, conservée. Ce relais est commun à toutes les maps ; la remarque sur Caléane au palier 1 de la map 2 est donc à revérifier avec un second joueur actif.

## 22/12/2026 — Map 1, palier 1 : pierres neutres et pièges fissurés

- Demande : des pierres qui ne rappellent aucun caméléon (leurs couleurs faisaient croire à un ordre) et des fissures sur les pièges seulement. Remplace le choix précédent des pièges colorés comme les bonnes pierres.
- Quatre pierres de la même roche beige (`M1_Pierre_Ruisseau`), larges fissures rouge sombre sur les deux pièges (`M1_Fissure_Piege`), lueur crème à la révélation. Palier renommé « Les pierres du ruisseau » ; consignes et indices réécrits.
- Défaut corrigé : un piège sans délai calculait 0 / 0 pour son tremblement (rotation invalide sur une image).
- Tests (éditeur) : 10 sur 10, dont le nouveau `M1_Palier1_les_pieges_cassent_au_contact_les_autres_tiennent`. Chrome (bots, build `v=202612221925`, une partie) : map 1 en 103 s, 8 étapes sur 8, aucune chute, aucun à-coup de plus de 0,25 s.
- Position inchangée : dans le sens de la marche, la première bonne pierre est à gauche et la première à droite est un piège. À confirmer par l'utilisateur, comme la règle de la seconde pierre qui vacille jusqu'à Caléo.
- À surveiller : `SinkingPlatform.ClosestPoint` interroge une collision que Unity n'accepte pas (message répété dans le journal) ; la portée de la Force de Caléo sur la pierre qui vacille est à vérifier.

## 22/12/2026 — Map 2 : points restés ouverts

- **Palier 1, Caléane inactive** : si la joueuse ne touche à rien depuis 20 s et que l'épreuve dure depuis plus de 45 s, le pont se montre seul. Active, son pouvoir reste nécessaire (`Palier1_Caleane_inactive_ne_bloque_pas_l_equipe`, les deux cas).
- **Pieds qui glissent** : camouflés, les caméléons avancent à 2,4 m/s, mais le clip accroupi était plafonné à 1,4 m/s pour Caléon et Caléane. Plafond relevé pour ce clip (`MaxSneakRate`). Audit de la map 2 : 11 % du mouvement avant, 0 % après.
- **À-coups** : aucun de plus de 0,25 s dans trois parties complètes dans Chrome. Ceux relevés plus tôt (jusqu'à 1,8 s) ne se sont pas reproduits ; leur cause n'est pas connue et rien n'a été changé pour eux.
- **Texte** : la carte de la map 1, dans le choix du monde, ne parle plus de pierres de couleur.
- Tests (éditeur) : 26 sur 26, map 2 complète en 178 s sans chute.
- Chrome (bots, build `v=202612221943`), même page : partie en 188 s, retour au menu, nouvelle partie en environ 180 s ; 8 étapes sur 8 et aucune chute à chaque fois, palier 4 en 35 à 40 s, environ 60 images/s après le chargement.
- Non fait : partie au clavier et test sur un vrai téléphone.

## 22/12/2026 — Map 1, palier 1 : ordre libre

Décision de l'utilisateur : Caléo n'a plus à passer le premier sur la deuxième bonne pierre. La disposition des quatre pierres reste la même (la première à droite est un piège).

- Les deux pierres intactes tiennent pour les quatre caméléons, sans vaciller. Caléane (révèle) et Caléa (repère les pièges) sont des aides.
- Les bots passent un par un sur chaque pierre ; un joueur immobile sur une pierre ne les bloque pas.
- Objectif, indices, repère au sol et frise ne demandent plus Caléo.
- Tests adaptés à la nouvelle règle, aucun désactivé : `M1_Palier1_pierres_de_couleur_Caleo_stabilise_l_orange` devient `M1_Palier1_les_quatre_bots_traversent_sans_ordre` ; `M1_Palier1_les_pieges_cassent_au_contact_les_autres_tiennent` vérifie aussi la deuxième pierre, sans Caléo. Nouveaux : `M1_Palier1_chacun_peut_passer_le_premier` (quatre cas) et `M1_Palier1_un_seul_bot_par_pierre`.
- Reflets : le premier calcul de la carte était saturé (pic 1866) ; le nouvel essai automatique l'a corrigé (pic 11,1). Première fois que cette reprise sert vraiment.
- Tests (éditeur) : 15 sur 15 ; chacun passe le premier en 5 à 6 s ; les quatre bots en 14,6 s, jamais deux sur la même pierre ; map complète en 109 s sans chute.
- Chrome (bots, build `v=202612222024`) : 101 s, 8 étapes sur 8, aucune chute, aucun à-coup de plus de 0,25 s.

## 22/12/2026 — Écran dégagé : plus de bulles en haut, un seul indice sur le côté (quatre maps)

Demande de l'utilisateur : trop de bulles de texte ; l'ordre des pouvoirs est déjà au sol ; l'indice « i » seulement sur le côté, un par palier, si l'équipe ne comprend vraiment pas.

- **Panneau des pouvoirs** (`PowerRelay`) : plus jamais affiché. La logique `IPowerRelay` reste, elle sert aux repères au sol.
- **Repères au sol** (`PowerSigns`) : seul rappel de l'ordre. Ceux des scènes sont gardés ; il en est posé un au lancement là où il manque (map 4, paliers 1 à 4), sur un sol qui porte toutes les pastilles.
- **Indice** (`CaleaTutor`) : à droite sous la jauge, après **45 s** sans progrès (avancer de 2 m, franchir une étape, consigne qui change). Un seul par palier, 8 s au plus, retiré dès que l'équipe avance. Après 75 s, les pistes du décor brillent, sans texte.
- **Retirés** : consigne au milieu de l'écran, accueil, explication des commandes, conseils de Caléa et Caléane, conseils des leviers, phrases des bots qui donnent la solution.
- **Gardés, à confirmer** : titre du palier (1,9 s), sauvetage, éclat trouvé, mauvais levier, danger repéré par Caléa, chute de l'équipe, connexion d'une manette (tous à droite) ; alerte du courant ; répliques courtes au-dessus des personnages ; cartes de présentation d'épreuve.
- **Langue** (`TonguePrompt`) : « Utiliser la langue » et le logo du bouton du téléphone, seulement quand elle est indispensable et qu'un joueur est à portée. Au clavier et à la manette, la touche est écrite en plus. Un anneau au-dessus de l'image garde son repère au bord de l'écran.
- **Tests** : nouveaux `IndicesTests`. Adaptés, aucun désactivé : les deux tests de la frise deviennent `M1_Ordre_des_pouvoirs_au_sol_suit_le_relais_sans_panneau` ; `Guide_Calea_…`, `M1_Palier7_la_consigne_…` et `Map1_encart_du_guide_…` suivent la nouvelle règle.

## 22/12/2026 — Map 3 : coopération des paliers 3 et 5, pont de cristal

- **Palier 3** : le dernier anneau attend la révélation de Caléane (il se montre seul si elle est inactive). **Palier 5** : le dôme de Caléon protège de la chose du noir.
- **Palier 1, blocage corrigé** : le porteur du cristal relais pouvait être arrêté par le bord de l'image, et le dernier restait seul de l'autre côté. L'équipe attend maintenant près de la sortie du pont et la caméra recule un peu plus (`Joueur_absent_relaye_…`, 8 cas sur 8).
- Tests (éditeur) : grande série de 82, 80 réussis. Un échec venait de l'ancienne règle du guide (test adapté, réussi ensuite). L'autre est sur la map 4 : bots coincés sur la rampe finale ; il passe une fois sur deux, défaut antérieur, laissé à la refonte complète de la map 4.
- Chrome (bots, build `v=202612222126`), à la suite dans la même page : map 1 en 101 s, map 2 puis map 3 terminées, aucune chute, environ 60 images/s, aucun à-coup de plus de 0,25 s. La fenêtre a été fermée au début de la map 4, rejouée à part : paliers 1 à 4 réussis, puis bots bloqués sur la rampe finale (partie non terminée en 200 s), laissé à la refonte de la map 4 comme décidé par l’utilisateur.
- Chrome, joueur immobile au clavier : l'indice « Posez-vous à deux sur les fleurs violettes. » apparaît à droite après le blocage, disparaît seul et ne revient pas. Captures avant et après prises sur les quatre maps.
- Non fait : téléphone réel, partie complète au clavier.

## Retrait de l'ancienne map 3 (22/12/2026)

Demande de l'utilisateur : ne garder que la nouvelle map 3 (`Niveau03_GrottesLumiere`). Aucun menu ni enchaînement du jeu ne menait à l'ancienne ; elle restait visible dans l'éditeur et pesait dans le projet.

- Copie complète faite et vérifiée fichier par fichier avant le retrait : `~/Documents/Chameleo_Jeu/Ancienne_map3_2026-12-22`.
- Retirés (70 fichiers, 16 Mo, plus leurs `.meta`) : la scène, `niveau_03_cristal.fbx`, 22 matériaux `M3_*`, le dossier `Art/Niveau03/Materials`, les fichiers générés de la grotte (NavMesh, post-traitement, arc-en-ciel, anneau, stalactite), l'image du monde, l'outil `Niveau03Probe`.
- Gardés, car utilisés ailleurs : `Cristal_Prisme.asset`, `CrossingCourse`, les mécaniques `Level03/*` et les pièces partagées de `Niveau03Builder` (lueur, lumière, cristal, accroche).
- Tests retirés, car ils ne portaient que sur cette map : `Map3BotsTests`, `Audit_ancienne_map3_quatre_bots`, `Diag_map3_palier4_vers_5`, `Ancienne_map3_objectifs_uniques_et_reussites`. Le test de la campagne vérifie maintenant que l'ancienne scène et son image sont introuvables.
- `nextScene` de la map 2 pointe vers `Niveau03_GrottesLumiere` (sans effet en jeu : le catalogue décidait déjà).
- Bande-annonce : la vidéo et les rushes déjà tournés ne changent pas. Sept plans `m3_*` décrivent encore l'ancienne scène ; un nouveau tournage les saute et le note. Pour les refaire, reprendre la scène dans la copie ou les recadrer dans la nouvelle map.
- Contrôle : aucun fichier du projet ne référence un identifiant retiré.

## HUD des maps 3 et 4, alignement et ligne sous les paliers (22/12/2026)

Demandes de l'utilisateur : un habillage propre à la map 3 (cristal) et à la map 4 (canopée), « aligner les HUD », « relever en hauteur l'annonce de palier et l'avancement », « supprime le texte en dessous des paliers sur toutes les maps ».

- Une seule logique de HUD, trois habillages choisis par la map (`HudKit`) : forêt (maps 1 et 2, inchangé), cristal (map 3), canopée (map 4). Pièces découpées telles quelles dans les maquettes fournies (`docs/hud/kit_foret/*.svg`, `pieces-cristal.json`, `pieces-canopee.json`). Habillés : bandeau de palier, progression, jauge, alerte et indice, encart du guide, badges, fond des jauges au-dessus des caméléons.
- Jauge d'attachement par segments entiers sur les maps 3 (12 cristaux) et 4 (14 planches) : `SegmentFill`. Le dernier segment et l'étoile ne s'allument qu'à 100 %. Les couleurs de la fusion suivent la forme des segments.
- Alignement identique sur les quatre maps : progression (marge gauche), annonce (centrée) et jauge (marge droite) ont leur milieu sur la même ligne, en haut ; badges centrés en bas ; messages à droite, sous la jauge.
- Ligne « Map · Palier · titre » sous la progression supprimée du code sur toutes les maps, finale comprise. Cela règle le doublon avec l'annonce. **À dire à Marwan** : cette ligne et la frise des pouvoirs ont été retirées à la demande de l'utilisateur.
- Non habillés, car absents pendant une partie : carte « Rejoindre » (retirée du jeu le 18/12) et bandeau de sous-titre. Les cartes de présentation d'épreuve gardent leur carte crème.
- Musique de victoire : vue une fois vide (0 s) dans une longue série de tests, cause non prouvée. Elle est maintenant recalculée si elle a été vidée.
- Tests dans l'éditeur : `HudMapsTests` (nouveau : habillage, alignement, marges, aucun chevauchement, aucun texte sous la progression, segments à 0, 35, 70 et 100 %), `InterfaceTests`, `FusionTests`, `GuidageMap1Tests` réussis. Test adapté : `M1_Leviers_sans_panneau_fleche_au_dessus_de_qui_doit_agir` lisait la ligne supprimée ; il vérifie maintenant son absence.

- Chrome (bots, build final) : maps 1, 2 et 3 enchaînées et terminées, aucune chute, environ 60 images/s, aucun à-coup de plus de 0,25 s. Annonce, progression et jauge vues alignées sur les quatre maps en 1280×720. Non refait : fin de la map 4 (blocage connu de la rampe finale, laissé à sa refonte), 1920×1080, états de la jauge à 35, 70 et 100 % dans Chrome (vérifiés dans l’éditeur), téléphone réel.

## Refonte complète de la map 3 — Les grottes de lumière (23/12/2026)

> Les épreuves décrites ici ont été simplifiées le même jour : voir « Map 3 rendue simple » plus bas, qui fait foi.

Sauvegarde avant travaux : `Sauvegarde_map3_avant_refonte_2026-12-23`, hors du projet. Décor de travail : `blender/levels/niveau_03_aventure.blend`, produit par `blender/scripts/refonte/n3_aventure.py` à partir de `niveau_03_refonte.blend` (gardé intact). Scène : `Niveau03LumiereBuilder`.

| Palier | Épreuve | Qui agit |
|---|---|---|
| 1 Le pont des deux rives | Trois roches identiques, une seule cache la dalle : le prisme la désigne, la Force la brise. Le pont ne tient que si quelqu'un reste sur une dalle, d'une rive puis de l'autre | Caléane → Caléo, puis relais à plusieurs |
| 2 Les orgues de cristal | Suite de couleurs à rejouer, puis un accord joué à quatre en même temps ; Caléo brise le cristal | les quatre |
| 3 Les piliers jumeaux | Un pilier sur deux est creux (tiré au sort) : la Vigilance le sent ; le dernier anneau n'apparaît qu'avec le prisme | Caléa → Caléane, langue pour tous |
| 4 Le sentier obscur | Le chemin s'éclaire sous la Vigilance, des aiguilles tombent de la voûte : passer sous le dôme | Caléa → Caléon |
| 5 Le nid de la Lucioche | Trois manches : prisme pour trouver le bon cocon, Vigilance pour voir l'ombre du piqué, dôme pour sonner la Lucioche, Force pour ouvrir le cocon. On lui rend sa lumière, elle devient alliée | les quatre |
| 6 Le pont vivant | Prisme sur le levier, Force pour lever le pont, Vigilance puis dôme face aux jets de braise | les quatre |
| Finale Fusion de lumière | Chacun sur le socle de sa couleur : quatre rais réveillent le cœur, la couleur rallume les cristaux de la grotte | les quatre |

- **Bots** : un bot n'agit pas à la place d'un joueur humain présent. Il aide et attend ; il ne prend le relais qu'après 60 s sans progrès (`CavePace`), pour ne jamais bloquer une partie.
- **Couleurs** : orange, bleu, vert et violet servent aux pouvoirs et à leurs mécanismes. Les dangers imminents sont rouges, l'ombre d'un danger vue par Caléa est bleue. Pastilles numérotées au sol à l'entrée de chaque épreuve (`IPowerRelay`), sans donner la solution (bonne roche, bon pilier, bon cocon).
- **Lucioche** : vrai modèle animé et vraie texture, opaque, à la place de la larve translucide. Elle dort, tourne, vise, pique, mord, est sonnée, se relève, puis accompagne l'équipe.
- **Décor** : une teinte par galerie (givre, rose, lagon, nuit, miel, braise, lune), gradins de basalte, géodes, chemin dallé, quatre cascades, fleuve de braise.
- **Liseré rouge sur toutes les roches** : le premier calcul des reflets, sans ciel, était aberrant et éclairait les suivants. `SettleReflections` recalcule jusqu'à ce qu'il n'en reste rien.
- **Tests dans l'éditeur** (bots et entrées simulées) : 100 tests des maps 1 à 3 et de l'interface réussis sur 101, puis `M1_Pont_deux_au_plus…(2)` (map 1), en échec dans la longue série, réussi 8 fois sur 8 relancé seul (instable, non causé de façon prouvée par la map 3). Nouveaux tests : gangues, piliers jumeaux, Lucioche avec et sans dôme, dangers des paliers 4 et 6 avec et sans dôme. Joueur absent : relais des bots à 60 s vérifié sur les paliers 1 et 2 pour chacun des quatre, et sur les paliers 3 et 6 pour Caléane.
- **Chrome, build final** (bots, 1280×720) : map 3 du palier 1 à la finale en 125 s, aucune chute, 60 images/s (53 en moyenne au palier 1, chargement compris), aucun à-coup de plus de 0,25 s une fois en jeu, 169 à 261 Mo.
- L'onglet de test s'est fermé deux fois pendant la map 4 ; non reproduit ensuite (170 s et 235 s sur le même parcours, onglet surveillé). Cause non trouvée, aucun plantage signalé par Chrome.
- **Non fait** : partie complète au clavier, partie avec de vrais téléphones, difficulté jugée par de vrais joueurs.
- Réglages `PP_Niveau03_Lumiere*`, `M_Flaque`, `M_Cristal_{Orange,Bleu,Vert,Violet}` : publiés ensuite, avec la simplification.

## Map 3 rendue simple (23/12/2026)

Règle : une seule idée par épreuve, deux étapes au plus, compréhensible en regardant. Le décor ne change pas.

| Palier | Ce que le joueur fait | Retiré |
|---|---|---|
| 1 Le pont des deux rives | Rester sur une dalle pour que le pont existe, d'une rive puis de l'autre | Les trois roches à trier, le prisme et la Force |
| 2 Les orgues de cristal | Tenir les quatre dalles ensemble, puis Caléo brise le cristal | La suite de couleurs à retenir, la place réservée à chacun |
| 3 Les deux piliers | Passer à la langue ; Caléane révèle le dernier anneau | Le pilier creux tiré au sort |
| 4 Le sentier obscur | Caléa éclaire le chemin, on le suit ; il reste allumé | Les aiguilles, le chemin qui se rendort |
| 5 Le nid de la Lucioche | Sortir du cercle rouge ; après trois piqués esquivés elle se calme | Cocons, étourdissement, ordre des quatre pouvoirs |
| 6 Le pont vivant | Caléo lève le pont ; passer quand le trou est éteint | Le levier caché, les colonnes de braise |
| Finale Fusion de lumière | Chacun sur le socle de sa couleur | Rien, déjà simple |

- **Lucioche** : cercle rouge visible dès la visée et sans pouvoir, il suit sa cible 1 s, se fige 2,1 s avant le choc. Touché : repoussé, jamais renvoyé au départ. Au sixième piqué elle se calme même si l'équipe s'est toujours fait toucher. Le cercle ne descend jamais sous les portraits.
- **Trous volcaniques** (`CaveHazard`, `RockBurst`) : vibration, grondement et poussière 1,7 s ; 34 cailloux 3D sans collision ; puis trou noir et fumée, 8 s éteint. L'un après l'autre. La zone touchée est le cercle où les cailloux retombent, et seulement pendant qu'ils volent. Touché : repoussé dans l'axe du pont. Aucune lumière ajoutée.
- **Pouvoirs** : Caléo (2 et 6), Caléane (3), Caléa (4) nécessaires ; dôme de Caléon utile aux paliers 5 et 6, jamais obligatoire. Repères de couleur au sol aux paliers 2, 3, 4 et 6 seulement.
- **Tests dans l'éditeur** (bots et entrées simulées) : chaque palier, l'ordre du trou, le cercle figé, équipe qui esquive ou jamais, dôme ou non, joueur absent aux paliers 1 et 2, interface : tous réussis en version finale.
- **Chrome, build final** (4 bots, 1280×720) : palier 1 à finale en 98 s, aucune chute, 60 images/s (49 en moyenne au palier 1, chargement compris), aucun à-coup de plus de 0,25 s. Mémoire irrégulière d'une partie à l'autre : 215 à 355 Mo sur l'une, 850 Mo au départ puis 495 Mo au palier 6 sur une autre. Elle redescend en jeu, la cause de l'écart n'est pas cherchée.
- **Pas joué par une personne** : difficulté de l'esquive, temps de passage du pont, clavier, vrais téléphones.
- **Publiés ensuite, avec accord** (exception à la liste des fichiers interdits) : `M_Eau_Abysse`, `M_Cascade`, `M_Pont_Cristal`, `M_Predateur`, `M_Arc_En_Ciel_Grotte_Lumiere`, `M3L_Pont_Fantome`.

## Map 2 : les huit retouches demandées (23/12/2026)

| Point | Ce qui change dans le jeu |
|---|---|
| 1 Pont englouti | Deux grandes fleurs crème reliées au pont par des racines. Une fleur occupée : elle s'allume, le pont monte à moitié, l'autre appelle. Les deux : il monte entièrement. N'importe quels personnages |
| 2 Bûches | Écorce en relief, bouts sciés clairs, mousse arrondie, traces de terre dans le sens de la poussée ; l'anneau orange montre où se placer |
| 3 Pont de la cascade | Pierre et poteau retirés avec leur collision ; passage contrôlé à chaque construction (`NIVEAU02_PASSAGE`) ; porte en cascade gardée |
| 4 Grande cascade du lac | Rivière en haut, vasque de rochers, nappe avec du volume, écume dans le lac ; la branche devient une grande racine posée sur les deux rives |
| 5 Serpents | Plus grands, peau claire, regard au sol lisible ; arbres et buissons déplacés, décor estompé devant l'équipe ou un serpent ; caméra propre au palier, plus haute, sans à-coup |
| 6 Lotus | Saut bloqué sur le lotus (la fleur ondule), bords invisibles, une place s'allume par arrivé, arrivée et sortie à pied, plus de chronomètre ni de chute de groupe |
| 7 Poissons | Nage continue sous l'eau, arc complet, rotation selon la trajectoire, bulles comme seul avertissement ; halos, pastilles et messages retirés |
| 8 Dernière zone | Le ruisseau de la Source avait ses faces tournées vers le bas, donc invisible : il coule maintenant jusqu'à la chute. La petite chute du palier 5 et les deux chutes latérales sortent d'une bouche de rocher |

- **Trouvé en plus** : repères au sol dégagés des plantes, un tronc invisible sur le ponton de sortie du lotus, éclats d'écume cassés dans le fleuve, brume qui cachait l'équipe (ponton du palier 5, Source), présentations d'épreuve retirées de la map 2, titre de victoire qui passait sous la carte d'avis (commun aux maps), carte de reflets parfois saturée sans alerte (limite abaissée de 1000 à 20).
- **Tests dans l'éditeur** (bots et entrées simulées) : lotus (ni saut ni chute pendant 12 s d'appuis dans tous les sens à trois, puis reprise), lotus de 8 à 60 i/s et après une chute, serpent caché en 16:9, poissons, pont, rideau, repères visibles et équipe visible sur les maps 2 et 3.
- **Chrome, build final** (4 bots, 1280×720) : map 2 complète en 161 s, aucune chute, 60 images/s (44 en moyenne au palier 1, chargement compris), aucun à-coup de plus de 0,25 s. Mémoire irrégulière : 679 Mo au départ, puis 206 à 309 Mo ; cause non cherchée.
- **Non fait** : partie par de vraies personnes, clavier, vrais téléphones. Les bots ne prouvent pas que des débutants comprennent le lotus.

## Map 3 : audit et finition (23/12/2026)

Aucune épreuve modifiée : seulement le rendu et une alerte en double. Formes : `blender/scripts/refonte/n3_finition.py` ; matières : `Niveau03LumiereBuilder.Finition.cs`.

| Défaut trouvé dans Chrome | Correction |
|---|---|
| Flaques : aplats bleu clair | Contour organique, bord mouillé, eau sombre, reflet en croissant ; une flaque mordait sur une dalle du palier 2, déplacée |
| Sols : la couleur changeait en dents de scie entre deux galeries | Fondu en six bandes sur 4,8 m à chaque frontière, deux tons du sol rapprochés |
| Voie claire : encoches au bord à chaque virage | Un seul trait continu, bouts arrondis aux gouffres |
| Fleuve de braise : orange uni, arrêté au cordeau | Croûte et veines qui coulent lentement, berges de basalte, moins lumineux que l'équipe |
| Huit cascades : colonnes de tirets bleus | Nappes bombées à filets blancs, même outil que la map 2 (`nappes.py`) |
| Finale : anneaux de lumière coupés, à demi enterrés | Deux anneaux entiers, posés sur le plateau |
| Finale : le cœur restait blanc à la fusion | Chaque côté s'allume à la couleur du socle qu'il regarde |
| Pont de cristal : rectangle clair et uni | Plaques de glace de deux teintes, quelques veines |
| Trous volcaniques : message et pastilles de Caléa en plus du cercle rouge | Le cercle rouge suffit (`ISelfAnnounced`) |

- **Tests dans l'éditeur** (bots et entrées simulées) : 23 sur 23, dont les 21 de la map 3 (le test de la finale vérifie aussi les quatre couleurs du cœur) et les repères au sol jamais cachés ; équipe visible sur tout le parcours, avant la dernière retouche de la voie.
- **Chrome, build final** (4 bots, 1280×720) : palier 1 à finale en 97 s, aucune chute, 60 images/s (49 en moyenne au palier 1, chargement compris), aucun à-coup de plus de 0,25 s.
- **Mémoire** : les écarts notés plus haut (maps 2 et 3) étaient la mémoire vive que macOS laisse à l'onglet. La mémoire réservée par le jeu reste à 238 Mo et celle de la page entre 168 et 170 Mo, relevées toutes les 10 s sur les maps 2 et 3 enchaînées : pas de fuite visible sur cette durée (5 minutes).
- **Non fait** : partie par de vraies personnes, clavier, vrais téléphones.

## Map 4 : la canopée, refaite de zéro (23/12/2026)

L'ancienne map reste dans `Art/Niveau04` et dans l'archive de scènes. Formes : `blender/scripts/niveau_04_vivante` ; construction : `CanopeeVivanteBuilder` ; règles du jeu : `Scripts/Runtime/Canopee`.

| Palier | Idée | Qui sert |
|---|---|---|
| 1 Le ruisseau tari | Rendre l'eau au bassin, puis traverser sur les nénuphars qu'elle soulève | Caléo ouvre la retenue, deux joueurs sur les corolles, Caléane révèle le chemin |
| 2 Le jardin de lune | Monter la falaise en sautant sur la bonne suite de champignons | Caléane révèle, Caléa repère le poison, Caléo éveille la fleur de lune |
| 3 Le défilé des épines | Avancer d'abri en abri sur la grande branche | Caléa repère les dionées, Caléon protège, Caléo pousse le tronc et frappe le cœur que Caléane révèle |
| 4 L'ascension | Le lotus monte dans l'arbre creux, une épreuve par étage | Les quatre pouvoirs, un par étage, et la langue |
| Finale | Fusion en caméléon arc-en-ciel, **puis** combat contre Venon : morsure, venin, brume, cœur | Les quatre pouvoirs réunis dans la même créature ; Venon n'est pas tué, il redevient le gardien de la Source |

- **Style** : une première version (dégradés peints, mousse partout) ne ressemblait pas aux autres maps. Tout l'habillage a été refait (`facettes.py`) : matières copiées de la map 1, facettes franches, chemins à bord net, eau et cascades dans l'esprit de la map 2, lumière et étalonnage des maps 1 et 2. Parcours et épreuves inchangés.
- **Commun aux maps** : la caméra peut suivre la hauteur du groupe, seulement pour un palier qui le demande (`cameraFramesHeights`) ; le décor de la canopée sait s'estomper devant l'équipe.
- **Tests dans l'éditeur** (bots et entrées simulées) : map 4, 7 sur 7 (quatre paliers, ordre fusion puis combat, menu, chargement) ; fusion, interface, compréhension et refonte, 45 sur 45. Au palier 2, un caméléon sort de l'image 1,9 s au total (seuil du test : 2,5 s).
- **Chrome, build final** (4 bots, 1280×720) : palier 1 à la fin en 198 s, aucune chute, 60 images/s (52 en moyenne au palier 1, minimum 28 sur 5 s, chargement compris), aucun à-coup de plus de 0,25 s.
- **Non fait** : partie par de vraies personnes, clavier, vrais téléphones. Les bots ne prouvent ni la difficulté ni la compréhension.

## Map 4 : combat final repris, paliers 2 et 3 réparés (24/12/2026)

| Défaut constaté | Correction |
|---|---|
| Combat : un ou deux joueurs servaient, les autres regardaient | Les quatre pouvoirs sont attendus dans chacun des trois actes et au geste final ; un sceau à la couleur du joueur se pose là où son pouvoir agit |
| Héros hors de l'image, tête de Venon coupée | La caméra garde toujours le héros et la tête de Venon ; le héros fait face à Venon |
| Les trois actes se ressemblaient | Venon se resserre et monte à chaque acte ; acte 2 : une marée de venin noie le bord du terrain ; acte 3 : brume allégée, charges annoncées par un couloir au sol |
| Venin du même vert que l'herbe | Eau noire à liseré acide, pour la marée et les flaques |
| Éclats qui blanchissaient l'écran, sceaux sous la jauge | Éclat plafonné, sceaux tenus à l'écart de la jauge |
| Fin : le héros cachait Venon ou montrait son dos | Plan de trois quarts, les deux visages côte à côte |
| Palier 2 : Caléane hors de l'image jusqu'à 2,3 s | Recul de caméra un peu plus grand, seulement quand la falaise sépare l'équipe |
| Palier 2 : un bot pouvait sauter sans fin au pied du champignon (1 cm hors de portée) | Portée de 2,15 à 2,6 m |
| Palier 3 : Caléon coincé derrière la deuxième coquille, puis replacé loin de l'équipe | Corniche sans issue fermée ; après une chute, reprise près d'un coéquipier |
| Palier 4 : une racine passait devant l'équipe pendant tout le premier étage | Deux des six racines tournées vers l'arrière ; le nœud barre toujours le puits |

- **Tests dans l'éditeur, version finale** (bots et entrées simulées) : map 4, 21 sur 21, dont six passages du palier 2 et six du palier 3, sans chute et 0 s hors de l'image. Cadrage, caméra et fusion communs : 18 sur 18 (16:9, 21:9, 4:3), avant les dernières retouches du venin et de la fin.
- **Durée du combat** : 82 s avec quatre bots ; 156 s, 7 blessures et 1 reprise d'acte avec quatre joueurs simulés lents ; 466 s sans aucun appui, jamais bloqué.
- **Chrome** : une version intermédiaire du combat a été filmée (1280×720, environ 215 images/s, aucune chute). **La version finale n'a pas été vue dans Chrome** : le build a été interrompu, le PC manquait de mémoire. Elle a été contrôlée sur des photos prises par la caméra du jeu dans l'éditeur, donc sans les textes ni les sceaux.
- **Le jeu publié dans `WebGL/` n'est pas à jour** : il date d'avant ces changements.
- **Fluidité de la map 4 entière dans Chrome** (version intermédiaire, RTX 4060) : 207 s, aucune chute, 120 à 230 images/s en moyenne ; le creux du palier 1 n'apparaît que pendant le chargement, deux à-coups de 100 et 130 ms au palier 2. Un PC moins puissant n'a pas été mesuré.
- **Non fait** : partie par de vraies personnes, vrais téléphones.

## Map 4 : ce qu'un débutant ne comprenait pas (24/12/2026)

| Défaut constaté | Correction |
|---|---|
| Palier 4 : les branches qui tombent s'annonçaient par des cercles presque invisibles sur le lotus vert | La place exacte de la chute se dessine en rouge et se remplit jusqu'à l'impact : plusieurs secondes avant avec Caléa, 1,2 s sans elle |
| Palier 1 : rien ne montrait où l'eau était retenue | L'eau suinte entre les rochers fendus et la caméra y jette un œil quand l'équipe approche (au plus tard après 7 s) |
| Palier 2 : Caléane passait encore sous les portraits ou hors de l'image, un essai sur six | Recul supplémentaire de 0,4 à 0,6 ; la grande fleur, but du palier, est maintenant entière à l'image |
| Palier 3 : la rivière s'arrêtait net au-dessus du vide | Rivière élargie, son bord n'apparaît plus |
| Palier 4 : le dessus du lotus était un aplat vert | Nervures et quartiers nuancés |

- **Tests dans l'éditeur** (bots et entrées simulées) : paliers, finale et objectifs de la map 4 réussis, sans chute ; après le dernier réglage de caméra, palier 2 rejoué 12 fois, 0 s sous les portraits et 0 s hors de l'image.
- **Maps 1 à 3 après les changements communs** : map 1, 38 sur 38 ; map 2, 31 sur 31 ; map 3, 34 sur 34.
- **Tests communs** : le test du pouvoir de Caléa attendait encore 8 m et 5 s ; il suit maintenant la règle du jeu (10 m, 7 s). Il échouait déjà avant ces travaux.
- **Deux tests de la map 2 corrigés** (regard des serpents, repère de couleur) : ils prenaient au hasard un objet de la liste. Le regard des deux serpents visibles se lit toujours au sol (retouche demandée) ; seul le serpent caché dépend de Caléa. Le jeu n'était pas en cause.
- **À juger sur une vraie télé** : au palier 2, les personnages sont petits quand la falaise sépare l'équipe. C'est le prix pour garder tout le monde à l'image.
- **Pas vu dans Chrome** : photos prises par la caméra du jeu dans l'éditeur, sans les textes ni les portraits.

## Combat final : trop d'attente, pas trop d'action (24/12/2026)

Mesure avec quatre joueurs simulés lents (1,3 s de réaction, ils n'utilisent que leur pouvoir) :

| | Avant | Après |
|---|---|---|
| Durée du combat | 122 à 156 s | 83 à 86 s (quatre parties) |
| Acte du venin | 65 s | 29 à 30 s |
| Plus longue attente sans pouvoir à donner | 13,8 s | 4,9 s |
| Blessures | 3 à 7 | 0 |

- **Cause** : entre deux grandes boules, crachats, balayage de queue et recharge s'enchaînaient sans rien demander à personne.
- **Correction** : ces attaques deviennent des occasions, signalées par un sceau et sans punition. Caléo éclate les petites boules, Caléane purifie les flaques, Caléon pare la queue. La grande boule est annoncée plus tôt et les gestes de Venon se suivent sans pause.
- **Premier essai rejeté** : le dôme ouvert contre la queue retardait l'appel suivant de Caléon ; le combat passait à 181 s avec 9 blessures. Le dôme retombe maintenant quand la grande boule part.
- **Contrôles** : quatre bots, 74 s, sans blessure ; sans aucun appui, 433 s, jamais bloqué.
- **À juger par de vraies personnes** : le combat est peut-être devenu trop facile. De vrais débutants réagissent moins régulièrement que ces joueurs simulés.
- **Tests communs** : guidage, couleurs, lisibilité, réveil du gardien, 17 sur 17 ; gardien, personnalité, salle témoin, découverte, livre, avis, 24 sur 24.
- **Build** : un essai allégé (deux tâches parallèles) a été arrêté au bout de 64 s, à la compilation du code : il restait 0,9 Go au PC, Unity en utilisait 4,5.

## Map 2 : revue complète comme un débutant (24/12/2026)

Map 2 filmée en entier dans Chrome (4 bots, 1280×720, une image toutes les 3 s) avec le build **intermédiaire** de cette nuit : 176 s, aucune chute, 105 à 155 images/s sur une RTX 4060. Les corrections ci-dessous n'y sont pas encore : elles ont été contrôlées dans l'éditeur.

| Défaut constaté | Correction |
|---|---|
| Paliers 3 et 4 : l'herbe monte de 40 à 50 cm d'un coup à la jonction de deux terrains, sans que cela se voie. Un bot y restait planté 9 à 13 s, l'image reculait avec lui ; un joueur bute au même endroit | Trois rampes invisibles : montée vers les lianes, deux bords du passage vers les serpents. Plus long arrêt loin du but : 1,6 s |
| La pastille d'un caméléon hors de l'image recouvrait les portraits de l'équipe | Elle reste au-dessus des portraits ; elle suit aussi les vrais bords de l'écran en 21:9 et en 4:3 |
| Devant le serpent caché, l'image retenait encore Caléo jusqu'à 0,5 s | L'image recule un peu plus pendant ce coup seulement : 0,1 à 0,2 s |

- **Essai rejeté** : faire enjamber 45 cm au lieu de 35 à tous les personnages réglait aussi le problème, mais ouvrait le pont-levis dressé et le socle bleu de la map 1 (deux tests en échec). La hauteur reste à 35 cm.
- **Lotus et serpents** : les huit retouches demandées sont toujours là, aucune n'a été défaite.
- **Tests dans l'éditeur** (bots et entrées simulées) : map 2, 39 sur 39. Nouveaux contrôles : bots plantés, pastille sur les portraits, petites marches sur les quatre maps.
- **Il reste** des petites marches à l'écart du chemin (64 points sur 115 599 sur la map 2) : on les saute, elles ne bloquent personne.
- **Non fait** : partie par de vraies personnes, vrais téléphones.

## Combat final : la menace remonte (24/12/2026)

Le réglage précédent (83 s, 0 blessure) était trop facile pour un boss final. Les quatre joueurs simulés ont aussi été rendus plus maladroits : pouvoir donné 0,9 à 2,1 s après l'appel, danger vu 0,6 s après son annonce, saut de la queue avec ±0,35 s d'erreur, l'un d'eux tire par moments du mauvais côté. Avant, sans joystick, le jeu esquivait à leur place : le « 0 blessure » venait en partie de là.

| Acte | Ce qui change |
|---|---|
| 1, apprendre | Rien : une morsure, puis une feinte et une morsure |
| 2, surprendre | Une à deux petites boules de plus, visées là où l'équipe court. La queue traverse enfin toute l'arène (elle s'arrêtait à la moitié). Au deuxième coup, elle revient en sens inverse, et Venon mord avant de cracher la grande boule |
| 3, tendu | Venon plonge dans la brume et ressort sur un côté pour mordre : une fois, puis deux de suite. Le dernier coup demande d'arrêter deux charges |

- **Toujours annoncé** : cercle, zone ou couloir rouge au sol avant chaque attaque. L'appel de Caléon arrive plus tôt pour la grande boule et la charge.
- **Un groupe en difficulté est aidé** : après une ouverture manquée ou une reprise, les attaques en plus disparaissent et la grande boule ralentit.
- **Réglage rejeté** : sans cette aide, des groupes simulés montaient à 220 et 247 s, avec 20 blessures et 3 reprises.

| Joueurs simulés, réglage final | Résultat |
|---|---|
| Lents, 5 parties (une sixième arrêtée avant le combat, mémoire du PC trop juste) | 103 à 133 s, 3 à 6 blessures, 0 reprise |
| Aucun appui | 397 s, 15 blessures, 2 reprises, jamais bloqué |

- **Plus longue attente sans rien à faire** : 4,7 s.
- **Tests dans l'éditeur** : finale, scène et paliers 1 et 4 de la map 4, 4 sur 4 ; fusion, 8 sur 8. Paliers 2 et 3 non rejoués, ils n'ont pas changé.
- **Pas vu dans Chrome** : photos prises par la caméra du jeu dans l'éditeur.
- **À juger par de vraies personnes** : ces joueurs simulés ne prouvent ni que le combat est amusant, ni qu'il est bien dosé.

## Téléphones simulés : coupures et salon couché (24/12/2026)

Une télé et quatre téléphones simulés dans Chrome (contextes séparés, écrans tactiles de 360×640 à 430×932), avec le relais du dépôt lancé sur ce PC. Le jeu est le build **intermédiaire** de cette nuit, pas la version finale ; la page manette est celle du dépôt. `config.js` reste vide.

| Défaut constaté | Correction |
|---|---|
| Wi-Fi perdu sans fermeture nette : le téléphone n'affichait rien, alors qu'un bot jouait déjà à sa place | Le téléphone demande un signe de vie chaque seconde et le **relais** répond. Sans réponse pendant 4 s, il affiche « Connexion perdue » et se reconnecte seul. Un jeu qui charge une map ne passe pas pour une coupure |
| « Connexion perdue » laissait place à « Connexion au jeu… » au bout d'une demi-seconde | Le message reste jusqu'au retour |
| Téléphone couché, « Changer » ne montrait que deux caméléons sur quatre | Les quatre tiennent sur une ligne, avec la map et le bouton « Je suis prêt » |
| « Les places libres sont jouées par des bots » à quatre joueurs ; consigne sur le Wi-Fi après avoir scanné le QR code | Affichées seulement quand elles servent |

- **Vérifié dans Chrome** : un à quatre joueurs, prénoms, choix, « Prêt », histoire passée depuis le téléphone, manette couchée, joystick, saut et pouvoir. Coupure affichée en 4,2 et 4,3 s ; manette revenue avec le même caméléon 2,8 et 2,9 s après le retour du réseau. Page du téléphone rechargée : même caméléon. La télé annonce le départ et le retour.
- **Tests** : relais, 4 sur 4 ; téléphones dans l'éditeur, 5 sur 5.
- **Limite** : si la télé recharge sa page, les téléphones restent dans la partie mais chacun doit choisir de nouveau son caméléon.
- **À faire avant d'ouvrir le jeu au public** : le relais doit être celui de cette version. Avec un ancien relais, le téléphone marche comme avant, sans la détection.
- **Non fait** : vrais téléphones (Safari sur iPhone surtout), vrai Wi-Fi.

## Formats d'écran et QR code (24/12/2026)

Accueil, choix des personnages et une vue de chaque map photographiés dans Chrome en 1280×720, 1920×1080, 2560×1440, 2560×1080 (21:9) et 1024×768 (4:3), avec le build **intermédiaire** de cette nuit.

| Défaut constaté | Correction |
|---|---|
| QR code trop petit pour être scanné depuis un canapé : 6 à 7 cm de côté environ sur une télé de 55 pouces à l'accueil, moins au choix | Agrandi à l'accueil (132 → 240) et au choix (92 → 164, textes dessous) |
| En 21:9 et en 4:3, le décor de l'accueil et du choix s'arrêtait net entre deux bandes sombres, avec une lueur orange qui débordait | Le décor couvre tout l'écran. Rien ne change en 16:9 |

- **En jeu** : palier, jauge, portraits et titres sont entiers et ne se chevauchent pas dans les vues prises, sur les quatre maps.
- **Tests dans l'éditeur** : nouveau contrôle des deux écrans en trois formats (décor jusqu'aux bords, taille du code, aucun texte recouvert), 3 sur 3. Il a trouvé un chevauchement avec le texte de Caléo, corrigé.
- **Test intermittent** : « la carte d'épreuve ne cache pas l'équipe » (salle témoin, pas une map du jeu) a échoué une fois dans une série, puis réussi trois fois sur trois seul. Cause non cherchée.
- **Pas vu dans Chrome** : le QR code agrandi. Dans l'éditeur, sa place est vide, faute de relais.
- **À juger sur la vraie télé** : scanner le code depuis le canapé. La taille s'écarte de la maquette.

## Map 3 : revue complète comme un débutant (24/12/2026)

Map 3 filmée en entier dans Chrome (4 bots, 1280×720, une image toutes les 3 s) avec le build **intermédiaire** de cette nuit : 97 s, aucune chute, aucune erreur, 130 à 150 images/s en moyenne sur une RTX 4060. Les épreuves sont inchangées : simples, comme demandé.

| Défaut constaté | Correction |
|---|---|
| Palier 5 (la Lucioche) : un grand sol brun terne, presque vide | Mousse émeraude, fondue avec les galeries voisines. Trois teintes comparées sur la même vue (miel, mousse, prune) |
| Écran de victoire : le nom du monde se perdait devant les cristaux, un caméléon ou la Lucioche | Ombre douce derrière le titre, sur toutes les maps |
| « Palier 6 sur 6 » pendant la partie, puis « 7 sur 7 » au bilan | Le bilan compte comme la partie : la finale n'est pas un palier |

- **Tests dans l'éditeur** : coopération et mécaniques de la map 3, 26 sur 26 ; habillage des maps, 2 sur 2 ; nouveau contrôle de l'écran de victoire (maps 1 et 3), 2 sur 2.
- **Reste imparfait** : au palier 3, le bas des deux plateformes de départ passe sous les portraits. Les anneaux et les caméléons restent visibles.
- **Pas vu dans Chrome** : ces trois corrections, vues seulement sur des photos prises dans l'éditeur.
- **Non fait** : partie par de vraies personnes. 97 s est le temps de bots qui savent quoi faire.

## Lueurs des matériaux (24/12/2026)

- **Constat** : 79 matériaux du projet ont une couleur de lueur qui ne s'allume pas (mot-clé `_EMISSION` absent). Aucun ne l'a jamais eue dans l'historique du dépôt.
- **Essai** : chaque palier des maps 2 et 3 photographié avec et sans ces lueurs, sur la même image arrêtée. Rallumées, elles abîment le jeu : la chute de la map 2 devient un aplat blanc, ses serpents pâlissent, les cristaux rouges de la map 3 virent au rose et les cyan au blanc. **Elles restent donc éteintes**. Le point 5 de « Autres maps » (étendre `KeepGlowing` à toutes les maps) est à abandonner.
- **Vrai risque corrigé** : cinq matériaux brillent aujourd'hui mais portaient le drapeau « émission noire », qui a déjà fait perdre leur lueur à ceux de la map 1 dans le build : cœurs colorés des finales (maps 2 et 3, salle témoin), glyphes de la salle témoin, cœur du cocon de la Lucioche. Drapeau corrigé dans les fichiers et dans les constructeurs.
- **À savoir** : reconstruire la scène de la map 3 redemande la lueur des cristaux. Comparer les couleurs après une reconstruction.
- **Tests** : `Coeur_de_la_finale_garde_sa_lueur` (maps 2 et 3) et `M1_Reperes_lumineux_ont_leur_emission`, 3 sur 3. Pas encore vu dans Chrome.

## Map 1 : revue complète dans Chrome (24/12/2026)

Map 1 filmée en entier dans Chrome (4 bots, 1280×720) avec le build **intermédiaire** de cette nuit : 102 s, aucune chute, aucune erreur.

| Défaut constaté | Correction |
|---|---|
| Finale : le grand cristal restait gris alors que « les couleurs de la forêt se rallument ». Seul son socle de pierre changeait, en vert pâle | Le cristal prend sa couleur, le socle reste de pierre |
| Palier 4 : la bulle de Caléa disait encore « Il plonge dans 3 s » pendant le plongeon | Vrai décompte : 3, 2, 1, « Il plonge ! » |

- **Tests dans l'éditeur** : finale, victoire et décompte réussis ; pont-levis 1 à 4 joueurs réussi, y compris la note « 2/2 passés ».
- **« 2/2 passés » pas vu dans Chrome** : les bots n'essaient jamais de passer à trois, donc la note ne s'affiche pas dans leur partie.
- **Test intermittent** : `M1_Esprit_buissons_de_couleur_cachent_leur_cameleon` a échoué une fois en série, puis réussi 3 fois sur 3 seul. Piste non prouvée : l'esprit bouscule le caméléon que le test laisse à découvert.
- **Pas vu dans Chrome** : les deux corrections ci-dessus.

## Build final : essai sans fenêtre graphique (24/12/2026)

Essai unique arrêté faute de mémoire au bout de quelques minutes, avant la fin de la compilation. `WebGL/` n'est donc **pas à jour** : le jeu publié n'a aucune des corrections de cette nuit.

## Map 2 : la Source retrouve vraiment ses couleurs (24/12/2026)

- **Défaut vu dans Chrome** : à la finale, la « Source des couleurs » était un disque blanc, et quatre rayons jaunes posés devant voilaient les caméléons.
- **Correction** : une nappe aux quatre couleurs de la famille grandit depuis le centre et tourne en spirale. Les rayons s'effacent pendant la fête.
- **Tests dans l'éditeur** : toutes les finales des maps 1 à 4, 9 sur 9. Photos comparées avant et après.
- **Arc-en-ciel** : il dépassait hors de l'image pendant que l'écran disait « L'arc-en-ciel est de retour ! ». Il est plus petit et plus proche de la Source, et la caméra se couche. Ses deux pieds se voient, son sommet reste caché derrière le titre.
- **Pas vu dans Chrome.**

## Les quatre maps à la suite dans Chrome (24/12/2026)

Build **intermédiaire** de cette nuit, 1280×720, 4 bots, un seul onglet par partie. Ce n'est pas la version finale.

| Partie | Résultat | Mémoire du jeu |
|---|---|---|
| 1 : maps 1, 2, 3, puis map 4 jusqu'au milieu du combat (arrêt voulu à 9 min 30) | 0 chute, 0 erreur | 199 Mo, puis 239 Mo dès la map 2, stable |
| 2 : maps 2, 3, 4 et retour à l'accueil | 0 chute, 0 erreur | 239 Mo, stable |

- **Fluidité** : 100 à 230 images/s en moyenne (RTX 4060). Un arrêt de 0,2 à 1,1 s au chargement de chaque map ; en jeu, quelques à-coups isolés d'environ 0,1 s.
- **Pas fait** : la même campagne sur un ordinateur plus modeste, et les quatre maps en une seule partie complète.

## Dernière image du jeu (24/12/2026)

- **Défaut vu dans Chrome** : à la fin de la map 4, le bilan cachait les quatre caméléons.
- **Correction** : la caméra descend et se rapproche. La famille tient entre le bilan et le titre, Venon se penche derrière elle. Un test contrôle que personne n'est caché.
- **Pas vu dans Chrome.**

## Tests intermittents stabilisés (24/12/2026)

- `M1_Esprit_lucioche_opaque_qui_plonge` et `M1_Calea_decompte_vraiment_le_plongeon` échouaient selon le moment : les bots finissaient le palier avant le plongeon attendu, et l'esprit cessait de chasser. Les bots restent maintenant immobiles.
- `Carte_d_epreuve_ne_cache_pas_l_equipe` (salle témoin, aucune des quatre maps) regardait la carte une seule fois, 0,6 s après le déplacement. Elle a maintenant 1,5 s pour se dégager.
- Rejoués 5 fois de suite : tout réussi. `M1_Esprit_buissons_de_couleur_cachent_leur_cameleon` reste intermittent, non corrigé.

## Map 1 : l'équipe voilée devant le Gardien, et le test des buissons (24/12/2026)

| Défaut constaté | Correction |
|---|---|
| Palier du Gardien : un rai de lumière tombait entre la caméra et l'équipe ; il pâlissait les caméléons et la combinaison à lire | Ce rai tombe maintenant derrière le chemin, au-dessus du ravin ; les cinq autres n'ont pas bougé |
| Test des buissons de couleur : échec de temps en temps | Le test promène exprès chaque caméléon à découvert ; si l'esprit plongeait à cet instant, le caméléon était ramené au point de contrôle, à 7,5 m du buisson. Les essais commencent maintenant loin d'un plongeon |

- **Un joueur peut-il subir le défaut des buissons ?** Non. Séquence rejouée à 15 moments du cycle : les 4 échecs sont tous des caméléons renvoyés au point de contrôle, donc loin du buisson. Un caméléon qui se camoufle dans un buisson vert 0,15 s avant le plongeon est épargné.
- **Tests** : lisibilité de la map 1, 9 sur 9, dont un contrôle qui interdit un rai devant le chemin.
- **À faire avec les fichiers de Marwan** : l'écume au pied des cascades (`M_Ecume`) est un aplat crème presque sans relief aux paliers 5 et 6. Matière réservée, non modifiée.

## Map 4 : caméléons plus grands au jardin de lune (24/12/2026)

| | Avant | Après |
|---|---|---|
| Plus petit caméléon quand la falaise sépare l'équipe (télé de 1080 lignes) | 27 px en moyenne, 25 au pire | 39 px en moyenne, 35 au pire |
| Temps hors de l'image, ou sous les portraits | 0 s (6 passages) | 0 s (12 passages) |

- La feuille de lune passe de 4,8 m à 1,8 m du bord de la falaise, les arrivées de 2,8 à 2 m : les deux groupes sont plus proches à l'écran.
- La caméra regarde la falaise plus de face (41° au lieu de 54°) : les caméléons ne sont plus écrasés par la vue de dessus. Elle ne recule pas davantage.
- La mesure et une photo du pire moment sont maintenant faites à chaque test du palier.
- **À juger sur une vraie télé** : 39 px restent petits. Aller plus loin demande une falaise moins haute, donc un nouveau modèle.

## Map 4 : chute de 30 m à l'arrivée du lotus (24/12/2026)

- **Défaut trouvé par le contrôle général, une fois sur onze passages** : quand une branche touchait l'équipe juste avant l'arrivée, le lotus enfoncé se déclarait arrivé quand même. On débarquait sous le rebord et on tombait au fond de l'arbre. Un joueur pouvait le subir.
- **Correction** : le lotus se redresse avant qu'on débarque ; si quelqu'un tombe malgré tout, il revient sur le lotus.
- **Preuve** : un nouveau test provoque l'incident. Il échouait avant la correction (Caléa à 14 m de haut au lieu de 44) et passe après. Ascension rejouée quatre fois : 0 chute, 0 s hors de l'image.

## Téléphones : chacun retrouve son caméléon quand la télé recharge sa page (24/12/2026)

- Le relais rendait déjà le même salon pendant 60 s, mais la partie rechargée avait oublié qui jouait quoi : chacun devait rechoisir. La télé note maintenant les places avec le code du salon.
- Un autre salon, un téléphone inconnu ou un joueur parti exprès repassent par le choix. Rien ne change dans la page de la manette ni dans le relais.
- **Tests** : salon des téléphones, 6 sur 6, dont une télé rechargée avec trois téléphones simulés. **Pas vérifié** avec le vrai relais, dans Chrome, ni avec de vrais téléphones.

## Contrôle général des tests (24/12/2026, de 6 h 40 à 8 h 55)

Dans l'éditeur, avec des bots et des entrées simulées. Ces tests ne prouvent ni que le jeu amuse, ni que de vrais joueurs le comprennent.

| Série | Réussis | Sans verdict | Remarque |
|---|---|---|---|
| Map 1 : Guidage 3, Couleurs 4, Lisibilité 9, Réveil du Gardien 3, Gardien 3 | 22 | 0 | Buissons : test corrigé |
| Map 1 : bots (`NouvellesMapsTests.M1_`) | 37 | 1 | `M1_Attente…` demande un affichage ; réussi à 1 h 17 |
| Map 2 : base 5, pouvoirs 5, mécaniques 5, coopération 4 | 19 | 0 | Recharge de Caléa : tolérance du test trop serrée (0,1 s), portée à 0,5 s |
| Map 2 : bots | 29 | 1 | `Camoufles_en_marche…` demande un affichage ; réussi à 3 h 51 |
| Map 3 : mécaniques 5, coopération 21 | 26 | 0 | |
| Map 3 : bots (`M3L_`) | 7 | 1 | `M3L_Finale…` demande un affichage ; réussi à 6 h 04 |
| Map 4 : palier 1 (1), palier 2 (6), palier 3 (7), palier 4 (5), combat 2, finale 1, chargement 1 | 23 | 0 | Un vrai défaut trouvé au palier 4, corrigé |
| Téléphones 6, relais 4 | 10 | 0 | |
| Écrans : interface 22, HUD 2, compréhension 7, cadrage 7, indices 7, visibilité 4, livre 4, QR 1, bulle 1 | 55 | 0 | |
| Commun : refonte 15, fusion 8, audit 5, stabilité 5, coopération 10, salle témoin 10, polissage 8, marches 4, découverte 3, personnalité 3 | 71 | 0 | Refonte se figeait : nettoyage des tests corrigé dans 13 fichiers |

- **Total : 299 réussis, 0 échec dû au jeu restant, 3 sans verdict.** Faute de mémoire, les séries de bots des maps 1, 2 et 3 ont tourné sans carte graphique ; trois tests ont besoin d'un affichage.
- **Limite** : les séries communes et d'écrans, sauf Cadrage, ont été jouées avant les dernières corrections (rai de la map 1, falaise et lotus de la map 4, places des téléphones). Guidage n'a pas pu être rejoué après.
- **Non joués** : les tests qui ne font que des photos ou des relevés, et deux tests isolés de `NouvellesMapsTests` (`Coeur_`, `Guide_`).

## Bande-annonce : plans à refaire (24/12/2026)

Neuf plans montrent les anciennes maps ; rien n'a été modifié.

- **Ancienne map 3** : `m3_vue`, `m3_pont_cristal`, `m3_cristal_brise`, `m3_balancier`, `m3_chose_du_noir`, `m3_pont_de_pierre`, `m3_fusion`. Dans le montage : 46 à 57 s, une partie de l'intro (0 à 9 s) et du final (72 à 83 s).
- **Ancienne map 4** : `m4_vue`, `m4_exploration`. Dans le montage : 57 à 62 s.
- La scène de tournage `Niveau03_GrottesCristal` n'existe plus : ces plans de la map 3 ne peuvent pas être retournés sans réécrire la liste.

## 24/12/2026 — L'histoire : à chaque ouverture du jeu, page par page

Remplace les règles du 16 et du 18/12 (une seule fois, map 1 seulement, saut par cinquièmes de la durée, pouvoir du téléphone = passer).

- **Quand** : au premier départ en partie après chaque ouverture ou rechargement de la page, sur n'importe laquelle des quatre maps. Jamais en passant à la map suivante, en recommençant ou en revenant à l'accueil. La règle est en mémoire (`IntroVideo.ShouldPlay`), rien n'est écrit sur le disque. Le lancement à distance (`SuiviDistant`) passe maintenant par le même départ que « Jouer ». Sans histoire, exprès : démo des bots (`?demo`), tournage, salle témoin.
- **Déjà vue sur ce navigateur** (`chameleo.intro.vue`) : « Passer l'histoire » ou « Voir l'histoire » avant le livre ; sans réponse en 10 s, l'histoire commence.
- **Page suivante** : débuts relevés image par image, la page posée à plat et la voix pas encore reprise (elle reprend environ 0,6 s après) : 0 ; 11,4 ; 39,6 ; 65,0 ; 92,2 ; 130,2 ; 160,8 ; 191,2 ; 225,2 s. À relever de nouveau si la vidéo change (`IntroVideo.Starts`). La vidéo n'a pas été touchée. À la dernière page, le bouton devient « Jouer ». Les appuis sont ignorés pendant que la page change et 0,6 s après.
- **Téléphone** : un écran à part pendant l'histoire, avec « Page suivante » (grand, en bas) et « Passer l'histoire » (en haut). Chaque appui porte la page affichée : deux joueurs qui appuient ensemble ne sautent pas deux pages. Les boutons de la manette (pouvoir, saut) ne font plus rien pendant l'histoire.
- **Son refusé par le navigateur** : si personne n'a touché au PC (tous les joueurs sur téléphone), Chrome refuse une vidéo avec du son et l'image restait figée. L'histoire se lit alors sans son après 2,5 s, un message l'explique, et le son revient au premier appui sur le PC. Image figée 12 s : le jeu continue.
- Tests : `HistoireTests` 10/10 et `ManettesTelephoneTests` 6/6 dans l'éditeur, avec la vraie vidéo ; images des huit pages regardées (`Logs/Histoire`). Pas encore vu dans Chrome ni sur de vrais téléphones.

## 24/12/2026 — Le prénom des joueurs sous leur portrait, en jeu

- Sous la plaque du caméléon, une petite pastille sombre porte le prénom du joueur (`PlayerTag`), dans le style du salon, sur les quatre maps et les trois habillages. Personne : « Bot », comme au salon. Pendant une coupure, le prénom reste, en orange : sa place lui est gardée.
- Il suit l'arrivée en cours de partie, le changement de prénom ou de caméléon, la coupure, le retour et la télé rechargée.
- Texte brut : les chevrons tapés deviennent des parenthèses dès l'arrivée du prénom (`PhoneLobby.CleanName`), donc une balise ne change rien, ni ici ni dans les messages.
- Un prénom long rapetisse pour tenir : 16 lettres ordinaires en taille 17,6 au lieu de 21 ; seize « W », le pire cas, tiennent mais sont très petits (8,6). En 4:3, toute l'interface est plus petite, prénoms compris.
- Portraits un peu plus écartés (184 au lieu de 150) et bloc plus haut de 32 : `HUD.TeamArea` suit tout seul, donc la caméra garde les caméléons au-dessus.
- Tests : `PrenomsTests` 13/13 (quatre maps × 16:9, 21:9, 4:3) ; `HudMapsTests` 2/2 ; `CadrageTests` 7/7 (une partie sans affichage) ; pastilles, cartes d'épreuve, bulle, pause, accueil et palier 2 de la map 4 réussis. Photos regardées (`Logs/Prenoms`). Pas encore vu dans Chrome.

## 24/12/2026 — Build WebGL et contrôle dans Chrome de l'histoire et des prénoms

- **Build** : il échouait faute de mémoire (16 Go, dont 4,5 Go encore réservables). La cause était surtout `il2cpp`, qui montait à plus de 3,6 Go en utilisant tous les cœurs. Il passe à 1,7 Go avec `DOTNET_PROCESSOR_COUNT=2`. Les compilateurs C++ et `wasm-opt` (3,0 Go) tournent sans l'éditeur ouvert (`bee_backend` sur le même plan), puis Unity est relancé et assemble. Aucun réglage du jeu ni de Windows n'a changé.
- **Jouer à la maison** : `node relay/partie-locale.mjs` sert le jeu, démarre le relais et affiche l'adresse à ouvrir. Il sait envoyer une vidéo par morceaux, ce qu'un serveur trop simple (`python -m http.server`) ne fait pas et dont « Page suivante » a besoin.
- **Chrome, deux téléphones simulés, personne ne touche au PC** : premier départ par la map 2, l'histoire se lit sans son puis le son revient à la première touche ; « Passer l'histoire » au téléphone ; rechargement, choix, puis les huit pages au téléphone (chacune à moins de 0,15 s de son début, en 0,3 s environ), trois appuis presque ensemble = une page, « Jouer » lance la map 1.
- **Chrome, clavier et souris** : Espace, flèche, clics sur les deux boutons (map 3) ; choix au clavier (map 4) ; sans réponse, l'histoire part seule (map 1).
- **Trouvé et corrigé pendant ces contrôles** : après un rechargement de la télé, les téléphones gardaient l'écran de la manette et il fallait trouver « Changer » pour se déclarer prêt ; ils reviennent maintenant seuls au salon. Les boutons de l'histoire mordaient sur la page ; ils sont dans les coins. Le message sur le son était illisible sur le papier ; il est sur fond sombre.
- **Pas vérifié** : la manette USB ou Bluetooth pendant l'histoire, de vrais téléphones, et le son à l'oreille (Chrome de test muet).
- **Les quatre maps avec bots dans ce build** (Chrome, RTX 4060, 1280×720) : chacune va jusqu'à sa victoire, aucune exception, aucun onglet planté. 116 à 207 images/s en moyenne par tranche de 5 s sur les maps 1 à 4, jusqu'à 240 pendant le combat final ; un à-coup de 2 s au chargement et quelques-uns de 0,1 s aux grands effets. Combat final vu en entier : sceaux, textes, purification, écran de victoire. Les bots ne disent rien du plaisir de jeu.
- `HistoireTests` 10/10 et `ManettesTelephoneTests` 6/6 sur le code de ce build.
- **Campagne enchaînée** (Chrome, bots, une seule page, `WebGL/site`) : maps 1, 2, 3, 4 puis retour à l'accueil en 10 min 45 s, aucune erreur, mémoire du jeu stable à 239 Mo de la map 2 à la fin.
- **Quatre téléphones simulés en pleine partie** : coupure annoncée et bot à la place, retour en 2,8 s, page du téléphone rechargée, télé rechargée ; chacun retrouve son caméléon.
- **Reste à voir** : le « 2/2 » du pont-levis n'a pas été cherché dans ces films.

## 24/12/2026 — Map 2, palier 4 : deux serpents en bas, une vraie alerte, et des portraits qui s'effacent

Demandé après une partie : les serpents tuaient trop vite, l'image tombait quand un joueur repartait du début, et les portraits le cachaient. Remplace le serpent caché et l'ordre « Caléa puis Caléo » de ce palier.

- **Serpent caché supprimé**, avec ce qui n'existait que pour lui : relais Caléa puis Caléo, repère au sol, attente des bots, recul de caméra. Les fonctions de `SnakeSentinel` restent (salle témoin). La sortie s'ouvre quand l'équipe est en haut.
- **Deux serpents, en bas seulement** : un à l'entrée du couloir, un au tournant, avec un recoin sûr entre les deux (la jauge de camouflage s'y recharge). Ni regard ni poursuite vers le départ, le recoin, le haut (à partir du goulot) ou la sortie. Ils sont plus petits (1,7 m de haut au lieu de 2,2) ; leur regard couvre à tour de rôle 86 % du sol du bas.
- **Le regard dessiné est la zone dangereuse** : mêmes rayons pour le dessin et la détection, arrêtés par les rochers (4 800 points comparés, aucun écart de plus de 5 cm). Cela vaut aussi pour la salle témoin.
- **Alerte** : dès qu'il remarque quelqu'un, il se fige, « ? », sifflement, son regard passe de l'orange au rouge. Il faut environ 1 s dans son regard, puis 0,2 s dressé, avant le bond (0,35 s puis 0,45 s avant). Se camoufler ou sortir du regard sauve. Le bond est rapide (9 m/s). Un joueur renvoyé est ignoré 4,5 s.
- **Caméra** : elle s'élargit doucement vers le joueur renvoyé au lieu d'attendre puis de reculer d'un coup.
- **Portraits** : un portrait et son nom passent à 25 % quand un caméléon est derrière, et reviennent ensuite, sans clignoter. Les fonds empilés s'effacent presque tout à fait. L'icône d'alerte et la jauge de camouflage basse restent pleines.

Même scène avant et après (trois en haut, un renvoyé en bas : il attend 4,6 s puis remonte), même formule de taille :

| | 16:9 avant | 16:9 après | 21:9 avant | 21:9 après | 4:3 avant | 4:3 après |
|---|---|---|---|---|---|---|
| Vitesse de dézoom la plus forte (par s) | 0,98 | 0,33 | 0,98 | 0,32 | 0,99 | 0,33 |
| Recul le plus grand | 1,68 | 1,64 | 1,68 | 1,64 | 1,70 | 1,66 |
| Hors de l'image pendant l'attente (s) | 3,5 | 1,6 | 3,5 | 1,6 | 3,5 | 2,5 |
| Hors de l'image pendant la remontée (s) | 6,5 | 0 | 6,5 | 0 | 6,4 | 0 |
| Taille la plus petite (1,4 m, % de la hauteur) | 7,0 | 7,2 | 7,0 | 7,2 | 6,9 | 7,1 |
| Déplacement le plus rapide de l'image (m/s) | 3,3 | 4,5 | 3,3 | 4,5 | 4,8 | 4,5 |

La taille change peu : le gain est qu'on le voit, et que l'image recule trois fois moins vite. En 16:9 et 21:9 l'image glisse un peu plus vite qu'avant, parce qu'elle va le chercher tout de suite.

- **Joués par des programmes** : bots 3/3 en 13 s, aucun renvoi ; joueurs simulés lents (réaction 0,7 s, marche à 60 %) 21 s, aucun renvoi, 5 alertes ; prudents 16 s ; coureurs sans camouflage : 10 renvois et palier pas fini en 60 s.
- **Tests** : `SerpentsTests` 26/26 en plusieurs séries (12 pour les portraits : quatre maps × trois formats) ; map 2 mécaniques 5, coopération 4, tous les paliers et la finale ; stabilité 5, refonte 15, coopération 10, salle témoin 10, HUD 2, cadrage 7, prénoms 13 : aucun échec. Le cadrage, la stabilité, la refonte et la salle témoin ont été joués avant le dernier réglage des fonds de portraits (affichage seulement).
- **Pas prouvé** : que ce soit amusant ou bien dosé pour de vrais joueurs. Les joueurs simulés lents passent sans renvoi : si c'est trop facile, réduire `detectTime` dans `PalierSnakes()` puis relancer le menu « Chaméléo/Serpents de la map 2 ».
- **Build WebGL contrôlé dans Chrome** (24/12, bots, RTX 4060, 1280×720), puis copié dans `WebGL/site` : les quatre maps vont jusqu'à la victoire (102, 142, 114 et 207 s), aucune chute, aucune exception. Palier 4 regardé en images : deux serpents en bas, regards lisibles, camouflage, sortie ouverte. Quatre téléphones simulés : coupure, retour en 2,8 s, pages rechargées, salon repris. Le cas « un joueur renvoyé » et les portraits transparents ont été vus dans l'éditeur, pas dans Chrome.

## 24/12/2026 — Map 4 : plus de combat final ni de serpent, une fin paisible

Demandé après une partie. La suite de la map 4 revient à Marwan. Le combat complet reste dans l'historique Git (`6bf71da`).

- **Retiré du jeu** : le combat, le serpent (`venon.fbx`, trois matières, trois exemplaires dans la scène), sa caméra, ses sceaux, sa musique, ses textes et consignes, l'orage, la brume, la teinte de venin de l'eau, et l'annonce à la fin de la fusion (ombre, yeux). Seule la map 4 joue la fusion.
- **Gardé** : `MarqueSol`, réduit à la marque des branches qui tombent au palier 4 ; les sources Blender. Les deux textures `T_Ecailles` ne servent plus à rien et n'entrent plus dans le build ; laissées dans le projet.
- **Nouvelle fin**, environ 11 s après la fusion : le caméléon arc-en-ciel nous fait face, les six fleurs de la Couronne s'ouvrent l'une après l'autre, l'eau prend les couleurs, l'aube vient ; la fusion se défait, les quatre sont côte à côte, l'arc-en-ciel se lève ; écran de victoire, puis accueil. Paliers 1 à 4 inchangés. La scène n'a pas été reconstruite.
- **Tests** : finale 1, fusion 3, paliers de la map 4 19, menu 1, finales des autres maps 5, stabilité 5, audit 5, HUD 2, interface 22, cadrage 7, téléphones 6, prénoms 13 : aucun échec (les trois cas de la map 2 ont dû être joués un par un, la garde mémoire coupait la série). Les deux tests du combat et ses photos sont partis avec lui. Fin regardée en images (`Logs/Fin`). Aucun script manquant dans les six scènes.
- **À décider** : la dernière page du livre dit encore que « quelque chose dort et rêve d'un monde sans couleurs », ce qui n'a plus de suite. Rien n'a été réécrit.
- **Défaut ancien, non touché** : dans la salle témoin (hors campagne), le cône du serpent a perdu sa matière dès la création de la salle.
- **Nouveau build, contrôlé dans Chrome** : campagne 1 → 4 par des bots, 0 chute, aucune exception, retour à l'accueil. Map 4 avec quatre téléphones simulés : choix de la map, déplacement, relais par les bots pendant une coupure, retour des quatre pendant la fusion, fin, victoire, salon retrouvé avec les mêmes caméléons.
- **Poids** : 93,66 → 93,12 Mo. Relevé complet et pistes, aucune appliquée : `docs/POIDS_DU_JEU.md`.
- **Pas vérifié** : vrais téléphones, vrais joueurs, son à l'oreille. Les paliers de la map 4 ont été franchis par les bots, pas par les téléphones.
- **Version jouable** (`WebGL/site`) remplacée par ce build (`bbefa03`), recontrôlée dans Chrome depuis ce dossier.

## 24/12/2026 — Partie à la maison : le QR code ne menait pas les téléphones au jeu

- **Constat** : sur un iPhone, « Connexion perdue » en boucle après avoir scanné. Le QR code ne porte pas l'adresse du relais, et `config.js` est vide. Mes essais précédents ajoutaient cette adresse à la main : ils ne pouvaient pas voir le défaut.
- **Correction** dans `relay/partie-locale.mjs` : il répond lui-même à `/config.js` avec l'adresse du relais. Le fichier du site reste vide, le jeu n'est pas reconstruit. Par `localhost`, pas de relais : le QR code ne mènerait nulle part.
- **Contrôlé** : deux tests ajoutés (6 sur 6, et ils échouent sans la correction) ; dans Chrome avec le vrai jeu, un téléphone simulé ouvre la seule adresse du QR et va jusqu'à la manette en partie.
- **Pas vérifié** : un vrai téléphone.

## 24/12/2026 — Map 2 : le trou en haut de la montée, et un secours pour tous

Signalé en jouant : « au niveau de la montée de la montagne, il y a un trou juste avant la première bordure […] je suis tombé dans le trou et là, je suis bloqué ».

- **Endroit** : en haut du passage qui monte vers la berge des serpents, côté montagne (x ≈ 8 à 13, z ≈ 89 à 99).
- **Cause** : entre le chemin et la montagne, les colonnes de roche laissaient de vraies fentes, dans l'image comme dans le sol. La transparence n'enlève aucun sol ; elle rend la fente difficile à voir, juste quand on longe la paroi.
- **Pourquoi personne ne revenait** : un joueur n'était ramené que sous 40 m de vide. La fente l'arrêtait vers -8 m. Seuls les bots étaient replacés, après 12 s sans chemin.
- **Sol corrigé** (`Niveau02Builder.SummitEdge`, menu « Chaméléo/Haut de la montée de la map 2 ») : une colonne d'herbe du décor bouche la fente du chemin ; un bord invisible longe les autres. La scène n'a que des ajouts, elle n'a pas été reconstruite.
- **Secours** (`StuckRescue`) : 1,5 m plus bas que le chemin, sans route à pied pour repartir, pendant 4 s ; ou coincé en l'air entre deux parois pendant 2 s : retour au dernier endroit sûr. Ne compte pas : l'eau, les appuis d'épreuve, un autre étage du parcours.
- **Recherche des autres trous** (`TrousTests`) : un joueur simulé quitte le chemin par tous ses bords, en marchant et en sautant, et doit pouvoir revenir. Map 2 : 12 creux avant, 0 après, sur environ 8 100 bords. Maps 1 et 3 : 0 (1 715 et 2 881 bords).
- **Tests ajoutés** : la montée longée à pied sur toute sa hauteur, paroi opaque puis transparente (échoue sur l'ancienne scène, passe sur la nouvelle) ; retour depuis quatre fonds de fente, en 4,6 à 5,2 s ; personne n'est déplacé s'il est plus bas mais sur le parcours.
- **Non-régression** : les quatre maps jouées en entier par des bots, 0 chute, et le secours ne s'est jamais déclenché à tort ; paliers des maps 1 à 4, coopération, serpents 27, cadrage, refonte, pouvoirs. Un seul échec, **déjà là avant** : `Serpents_un_joueur_meurt…`, un joueur retenu 4,4 s au bord de l'image pour 4 s au plus (4,39 s avec l'ancien jeu). Test laissé tel quel.
- **Pas vérifié** : de vrais joueurs à cet endroit.

## 24/12/2026 — Map 1 : pont-levis et golem, lisibilité

- **Pont-levis (palier 3)**, vérifié dans Unity : anneau doré sur la branche et sur la poignée, cadenas et « 2/2 passés » quand deux sont déjà de l'autre côté, pont abaissé ensuite. La note était grise sur fond sombre : elle passe en crème, le cadenas reste gris. Captures : `unity/Chameleo/Logs/PontGolem/pont_*.jpg`. Pas vérifié dans Chrome.
- **Golem (palier 7)** : la consigne n'est plus écrite à l'arrivée (décision de décembre), seulement en indice à droite après 45 s sans progrès. **Défaut trouvé** : cet indice cachait la pierre verte et une partie de l'orange, celles où il dit de marcher ; la protection ne connaissait que les cases du haut. Il descend maintenant sous les pierres, son texte passe de 23 à 30 (taille « corps » du cahier des charges), et les caméléons ne bavardent plus pendant l'énigme (leur bulle cachait une pierre).
- **Test** `M1_Palier7_l_indice_ne_cache_ni_les_pierres_ni_les_cases` : échoue sans la protection (deux pierres cachées), passe avec. Palier 7 : 5 sur 5 ; indices 7, interface 22, personnalité 3. Capture : `unity/Chameleo/Logs/PontGolem/golem_1920_texte1.jpg`. Pas vérifié dans Chrome, ni sur une vraie télé.

## 24/12/2026 — Trois shaders d'Unity refusés par le navigateur, remplacés

- **Suite de l'analyse du 22/12** : ces shaders ne sont cités que dans `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset`, un fichier du projet. Pas besoin de modifier le paquet URP.
- **CoreCopy** : copie dans `Shaders/Web/CoreCopyWeb.shader`, identique, avec une deuxième version sans la copie multi-échantillons, que WebGL 2 n'a pas. **HDRDebugView et StencilDitherMaskSeed** : jamais utilisés par le jeu, remplacés par `PasseInutilisee.shader`. À revoir si le paquet URP change de version.
- **Rendu comparé dans Unity** sur les quatre maps, même image figée, shaders d'origine puis remplacés : map 1, 0 pixel différent ; maps 2, 3 et 4, 0,1 à 1,1 % de pixels, autant qu'entre deux images prises avec les mêmes shaders. Captures : `unity/Chameleo/Logs/Shaders/*_avant.png` et `*_apres.png`.
- **Pas vérifié dans Chrome** : que l'avertissement a disparu, ni le rendu dans le navigateur.

## 24/12/2026 — Manettes simulées de 1 à 4 téléphones

- **Essai** : vrai jeu dans Chrome, relais local, téléphones simulés de 320×568, 390×844, 360×640 et 430×932, en portrait et en paysage, à 1, 2, 3 puis 4.
- **Connexion** : tous les téléphones coupés en même temps préviennent le joueur en 5 s au plus, puis retrouvent le même caméléon en 0,5 à 7,5 s. Même résultat après une page rechargée, 12 s sans réseau, et la télé rechargée (retour au salon, caméléon gardé).
- **Deux défauts corrigés** : téléphone couché, le champ du prénom était sous le bas de l'écran ; le bouton « Changer » ne faisait que 33 px de haut sous le doigt sur un petit téléphone. Contrôle automatique : en défaut avant, rien à signaler après.
- **Pas vérifié** : de vrais téléphones (clavier ouvert, encoche, Safari).

## 24/12/2026 — Un robot lent ne retient plus un joueur au bord de l'image

- **Cause** (code commun, `GroupCamera`) : un robot immobile derrière un joueur retenu sortait de l'image au bout de 2 s, mais pas un robot qui avance lentement. Aux serpents, le joueur de tête était ramené à la vitesse d'un robot camouflé (2,4 m/s au lieu de 4).
- **Correction** : après 2 s de retenue, le robot lent le plus en retard sort de l'image (une flèche le signale) et rejoint le groupe ensuite. Un joueur humain n'en est jamais sorti pour cette raison.
- **Preuve** : `Serpents_un_joueur_meurt…`, test inchangé : 4,4 à 4,5 s de retenue avant (échec), 2,3 s après (limite 4 s). Stabilité 5, cadrage 7, visibilité 4, coopération 10, polissage 8 : tous réussis.
- **Pas encore fait** : maps 1 à 4 rejouées en entier avec cette caméra ; contrôle dans Chrome.

## 25/12/2026, 1 h 15 — Pont de cristal (map 3, palier 1) : deux blocages corrigés

- **Joueur seul** : s'il tenait la première dalle, comme demandé, un bot venait la tenir avec lui et les autres l'attendaient : l'équipe n'avançait plus. Test `Joueur_seul_tient_la_dalle_les_trois_bots_passent_puis_lui` : 0 bot passé avant, les 3 en 17 s après, puis le joueur, 0 chute.
- **Dalle relais hors d'atteinte** : le bord de l'image arrêtait celui qui devait la tenir. Dix essais avec l'ancienne caméra et dix avec la nouvelle : 0 réussite dans les deux cas, donc la caméra `684d569` n'est pas en cause. Recul de caméra de cette épreuve augmenté (`BothBanksBonus` 4 → 8) : 20 réussites sur 20.
- Le joueur simulé seul marche maintenant sur les quatre pierres du golem (limite du test, pas du jeu) : map 1 à un joueur terminée, 0 chute.

## 25/12/2026, 2 h 05 — Arche de la map 2, panneaux en bois, titre de la map 3

Chaque test échouait avant la correction et passe après ; photos 1920×1080 avant et après regardées (`unity/Chameleo/Logs/Critique`, hors du dépôt).

- **Arche de racine (map 2)** : elle cachait toute l'équipe après la cascade. Opaque aux 5 endroits testés avant, transparente aux 5 après.
- **Panneaux en bois (maps 1 à 3)** : texte de 12 à 20 px avant, 30 à 33 px après. Celui de la langue (map 2, palier 3) sortait de l'image dès les premiers pas : dégagé 7 % du temps avant, 90 % après quand l'équipe commence au palier, 48 % quand elle arrive du palier d'avant (la mesure la plus juste), à côté de l'endroit où l'on attend de traverser. La map 4 garde ses panneaux d'origine (`Map4_garde_ses_panneaux_et_ses_titres`).
- **Titre « Les deux piliers » (map 3, palier 3)** : affiché à gauche sous la progression, il ne couvre plus les anneaux ; toujours 2,1 s à l'écran.
- **Contrôle général** : 60 tests réussis (parties complètes des maps 1 à 3 à 1 et 4 joueurs simulés, visibilité, interface, coopération, indices).
- **Pas vérifié** : dans Chrome, sur une vraie télé, avec de vrais joueurs.
- **Trouvé, à corriger** : map 2, palier 3, l'indice de droite cache un anneau pendant 1,5 s.

## 25/12/2026 — Map 1 : les deux panneaux au bon endroit

Vu sur des photos d'une partie complète : agrandi, « Utilise ta langue » se lisait derrière la porte de ronces du palier d'avant, où la langue ne sert pas, et « Camoufle-toi » cachait Caléa.

- « Utilise ta langue » est maintenant au bord du ravin : lisible 90 % du palier (13 % avant), plus jamais au palier d'avant (100 % avant).
- « Camoufle-toi » est plus loin et plus près du bord : dégagé 76 à 81 % (42 % avant), devant aucun caméléon sur trois parties (6 % avant).
- Test : `Panneau_utile_pendant_son_palier`.

## 25/12/2026 — Map 1, golem : signes lisibles de loin

Vu sur photo 1920×1080 : « ? » gris foncé sur une case sombre, signes pâles sur des pierres grises.

- Pierres à la couleur du pouvoir avec un signe crème, « ? » presque blancs. Contraste : 1,2 à 1,8 avant, 3,9 à 10,5 après.
- Test : `M1_Palier7_signes_bien_contrastes`.

## 25/12/2026 — Map 2, palier 3 : l'indice ne cache plus l'accroche

« Lance ta langue vers l'accroche » se posait sur l'accroche (1,5 s d'affilée), puis, déplacé, sur deux caméléons (2,4 s).

- L'indice descend à la première place libre ; si un caméléon passe derrière, il s'éclaircit. Seulement sur ce palier : le réglage commun ne change pas.
- Test : `IndiceDegageTests`, parties entières des maps 1 à 3.

## 25/12/2026 — Map 3 : la jauge d'attachement se remplit

Vu sur les photos d'une partie entière : jauge vide du début à la fin. Les points étaient comptés, mais les segments n'avaient pas de composant d'affichage (`CanvasRenderer`).

- Corrigé pour la map 3. Test : `Map3_l_attachement_gagne_se_voit_dans_la_jauge` ; photo : 4 segments sur 12 à 30 %.
- **Map 4 (Marwan)** : même code, donc très probablement le même défaut ; non corrigé. Il suffit de retirer la condition `HudKit.Hexagonal` dans `HudForet.SegmentedFill`.

## 25/12/2026 — Map 2 : la montée ne retient plus personne

- **Fente du bas (14,4 ; 87,9)** : rejoué dans Unity. En longeant le chemin par les touffes d'herbe, on tombait entre la montagne et le chemin ; en marchant, on n'en ressortait pas. La recherche de trous ne l'avait pas vue, car un joueur qui saute dans la bonne direction en sort.
- **Ancien trou du haut** : la colonne posée le 24/12 était jusqu'à 50 cm sous le chemin. On y entrait, puis on butait contre la marche en (11,5 ; 98,3). Un grand rocher dépassait aussi du bord invisible en (13,4 ; 93,5) et arrêtait un joueur.
- **Corrigé** (`SummitEdge`) : deux colonnes d'herbe et deux rampes lisses dans la fente du bas, colonne du haut mise à la pente du chemin, bord invisible qui contourne le rocher.
- **Vers la berge (10,6 ; 99,4)** : vu dans Chrome avec le build du matin, un téléphone simulé y est resté 72 s contre une marche de 60 cm. Comblée par une pente et une colonne d'herbe.
- **Test** `MonteeTests` : quatre joueurs passent six fois à chaque endroit, au stick, sans sauter ; un arrêt de 2 s ou un retour automatique est un échec. Ancienne scène : 0 sur 24 en bas, 0 sur 24 en haut. Nouvelle : 24 sur 24 en bas, en haut, et du haut vers la berge. Recherche de trous : 8 103 bords, 0 creux.
- **Pas vérifié** : dans Chrome (il faut un nouveau build), ni avec de vrais joueurs.

## 25/12/2026 — Manette tenue debout

- **Cinq écrans signalés** : quatre étaient l'écran voulu « Tourne ton téléphone », un était l'histoire affichée par-dessus le salon. Ce ne sont pas des défauts.
- **Vrais défauts trouvés en regardant dessous** : après « Jouer quand même », Camouflage et Langue empiétaient sur le stick (il passe au-dessus des boutons) ; un prénom long était coupé dans le salon (il passe à la ligne) ; « Changer » était un peu petit sous le doigt.
- **Contrôle** : 4 téléphones simulés, de 320 à 430 px de large, debout et couchés, coupure, rechargement, veille : 0 écran à regarder. Pas vérifié sur un vrai téléphone.

## 25/12/2026 — Dernier shader refusé par le navigateur

- `HDRDebugView` restait cité par un ancien champ, inutilisé par URP, de `Mobile_Renderer.asset` et `PC_Renderer.asset`. Il pointe maintenant sur `PasseInutilisee.shader`, comme les réglages globaux. Plus aucun réglage de rendu ne dépend de l'original (vérifié dans l'éditeur).
- **Pas vérifié** : la disparition du message dans Chrome, qui demande un nouveau build.

## 25/12/2026 — Map 1, palier 4 : « Camoufle-toi » ne cache plus celui qui s'abrite

Trouvé par la série complète (393 tests, 392 réussis) : le panneau était devant le buisson vert où l'on se cache. Sur 24 parties de bots mesurées, il cachait un caméléon dans 6, jusqu'à 17 % du temps.

- **Version retenue le 31/12** (elle remplace le déplacement côté falaise essayé d'abord) : planté au milieu des buissons, il se replie sur son poteau dès qu'un caméléon passe derrière lui à l'écran et se redéplie aussitôt après.
- Texte de 31 px. Trois parties de bots : dégagé 65 à 68 % du palier, replié 18 à 21 %, devant aucun caméléon.
- `Panneau_utile_pendant_son_palier` compte maintenant un panneau replié comme non lisible (plus sévère qu'avant) ; seuil de 60 % inchangé.

## 25/12/2026 — Pont-levis de la map 1 (palier 3) : contrôle

- **Chrome, 1920 × 1080, version compilée le matin (3e2d6de)**, captures regardées :
  - anneau d'accroche visible sur la branche et sur la poignée du levier ;
  - quatre téléphones simulés, Caléon et Caléa passent à la langue, le pont reste levé : l'accroche de la branche devient un cadenas gris avec la note « 2/2 passés », lisible à côté des deux joueurs qui attendent.
- **Unity** : `M1_Pont_branche_fermee_2_sur_2_et_anneau_sur_la_poignee` réussi : anneau au bout de la poignée, « 2/2 passés » sous le cadenas, anneau retiré une fois le levier tiré ; image regardée. `M1_Pont_deux_au_plus_de_l_autre_cote_avant_l_abaissement` réussi à 1, 2, 3 et 4 joueurs.
- **Pas vérifié** : grand écran réel, vrais téléphones.

## 31/12/2026 — Finitions des maps 1 à 3

| Où | Défaut constaté | Correction |
|---|---|---|
| Map 1, palier 6 | Le prisme ne montrait que le symbole du pont : ceux des leviers, hors de portée, restaient cachés. Les bots connaissaient la réponse, le défaut ne se voyait pas dans leurs parties | Le prisme révèle les quatre symboles à la fois, posés à plat sur des médaillons au sol. Troisième levier rapproché de 1,5 m, herbes retirées sous les médaillons, la caméra montre l'ensemble. L'éclair devient une goutte : couché, il ressemblait à une flèche |
| Map 1, palier 4 | « Camoufle-toi » cachait un caméléon ou se lisait trop peu | Voir la section du 25/12, mise à jour |
| Map 2, palier 7 | Ombre en pointillés sur l'eau du gué | Elle venait d'un pont suspendu du fond, hors de l'image : il ne projette plus d'ombre |
| Map 2, paliers 2, 5, 6 et 7 | 70 rochers creux, sans dessus : leur forme a deux matières (roche et mousse), le constructeur n'en posait qu'une | Les deux matières sont posées |
| Map 2, ponts | Planches bombées jusqu'à 14 cm au-dessus du sol réel : elles avalaient les pattes et les anneaux de couleur | Planches au ras du sol réel |
| Map 2, palier 5 | Plaque de Caléon qui s'enfonçait sous les planches, symbole coupé en morceaux ; champignons sur la pastille violette | Plaque et symbole restent au-dessus des planches, champignons décalés |
| Map 2, paliers 2 et 5 | Quatre fougères et un rocher traversaient les planches | Fougères replantées à côté, pied de rocher baissé de 12 cm |
| Map 3, palier 4 | Un bot revenu d'une chute visait le repère suivant en ligne droite, coupait le virage du sentier et retombait, jusqu'à trois fois | Il repart du tronçon où il se trouve |
| Maps 1 à 3 | Image figée environ 0,1 s quand un effet apparaît pour la première fois (map 3 : 120 à 139 ms à l'arrivée au palier 5, 3 mesures) | `ShaderWarmup` : chaque effet est dessiné une fois au chargement |
| Écrans de plus de 60 Hz | Le jeu calculait autant d'images que l'écran en demandait : processeur à 100 %, 17 à 31 % d'images irrégulières | Page du jeu limitée à 60 images/s environ, à cadence régulière. `?ips=libre` retire la limite |

- **Mesuré dans Chrome** (map 2, écran 239 Hz, bots) : 60 images/s, fil principal 48 à 56 %, 1 à 2 % d’images irrégulières. Processeur simulé deux fois plus lent : 47 à 50 images/s sur la map 2, donc un PC modeste reste sous 60.
- **Films de bots dans Chrome** (version compilée du 25/12) : map 2 en 144 s et map 3 en 98 s, aucune chute. Les vignettes cachaient des défauts, vus ensuite sur les images en grand et corrigés ci-dessus.
- **Tous les paliers des maps 1 à 3 photographiés** avec la caméra du jeu dans Unity, toutes les 3 s environ (43, 39 et 33 images). Images de la map 2 prises pendant les corrections ; paliers 2 et 5 repris après.
- **Imprévus joués par des bots, maps 1 à 3** (`ReprisesTests`) : chacun tombe une fois à chaque palier et revient, un joueur absent est relayé (12 parties), clavier et manette USB simulés font marcher, sauter, se camoufler et utiliser le pouvoir.
- **Tests ajoutés** : `M1_symboles_des_leviers_au_sol_tous_visibles`, `Map2_pas_d_ombre_en_pointilles_sur_le_gue`, `Effets_prepares_au_chargement`, `Aucun_modele_creux`, `Anneau_jamais_sous_le_sol_visible`, `Map2_rien_ne_traverse_les_pontons`, `ReprisesTests`.
- **Test du golem** : il échouait après `CouleursMap1Tests`, qui laissait la map 1 chargée. Corrigé dans le test ; le jeu n'était pas en cause.
- **Vu dans Chrome** (version compilée sur ce PC à partir de `dba9d41`, écran 1920 × 1080, RTX 4060, bots) : map 1 en 101 s, map 2 en 140 s, map 3 en 97 s ; 0 chute, 0 erreur dans la console. 60 images/s après le chargement ; pendant les 10 premières secondes, une image longue d'environ 1 s. Saccade de la map 3 au palier 5 : 46 ms au pire sur toute la partie, contre 120 à 139 ms avant.
- **Non fait** : vrais joueurs, vrais téléphones, grand écran.
- **Tests** : 443 réussis, 0 échec, sur les quatre maps, joués en petits lots faute de mémoire. Sans vrais joueurs.
- **À valider** : le groupe de rochers `REF_Pied_Cascades_2` (pieds de cascades, map 2) est baissé de 12 cm. L'eau et les cascades elles-mêmes ne changent pas.

## 31/12/2026 — Eau de la map 3, et défauts vus en jouant les maps 2 et 3 au clavier

| Où | Défaut constaté | Correction |
|---|---|---|
| Map 3, 8 cascades | Planches turquoise unies, barres blanches dures, bords coupés net | Matière `CascadeGrotte` : filets d'eau doux qui accélèrent, écume au bord, côtés irréguliers, pied qui se perd dans la brume |
| Map 3, 4 grandes cascades (dont celles de la fin) | L'eau sortait au milieu d'un pilier intact, coupée en zigzag par la roche | Pilier descendu de 1,9 m : l'eau passe par-dessus. Décor seul, aucun sol touché |
| Map 3, 21 flaques | Bleu uni et croissant blanc, comme des autocollants | Matière `FlaqueGrotte` : rive fondue, reflets qui bougent |
| Map 2, rivière | Une image figée d'un tiers de seconde en plein saut faisait traverser l'eau : personnage debout au fond, invisible (4 cas sur 12) | Un pas de déplacement ne dépasse plus 0,15 s |
| Map 2, palier 5 | Rien ne disait de sauter pour prendre la tyrolienne | Mention « Sauter ici (Espace) » à l'endroit où le saut accroche |
| Écran d'équipe | La touche du pouvoir et celle du camouflage n'étaient écrites nulle part | Toutes les touches s'affichent dès qu'un joueur prend le clavier |
| Map 3, palier 4 | Une copie de matière par bordure allumée du sentier | Une seule matière partagée |

- **Refaire l'eau sans reconstruire la map** : menu « Chaméléo/3 c. Map 3 : retoucher l'eau (sans reconstruire) ».
- **Tests ajoutés** : `EauEtReperesTests`.
- **Vu dans Unity seulement** : pas encore dans le navigateur, il faut un nouveau build.

## 31/12/2026 — Couleurs des mécanismes de la map 3, cascades de la fin de la map 2

**Règle de la map 3** : à la couleur d'un caméléon = à lui seul ; doré = à tout le monde.

| Où | Défaut constaté | Correction |
|---|---|---|
| Map 3, palier 2 | Quatre dalles pâles identiques, prises par n'importe qui, devant des orgues de couleur : Caléa (bleue) allumait l'orgue verte | Une dalle par caméléon, à sa couleur, devant l'orgue de la même couleur. Les bots vont chacun à la leur ; sur une autre, rien ne répond et le jeu dit à qui elle est |
| Map 3, palier 1 | Dalles du pont gris pâle | Dorées : tout le monde peut les tenir |
| Map 3, palier 6 | Levier de Caléo bleu nuit | Orange |
| Map 3, finale | Quatre socles gris, quatre cristaux de la même teinte sombre | Dalle et cristal à la couleur de chacun, qui s'éclairent quand il monte dessus |
| Map 3, finale | Place de Caléane 38 cm trop basse, dans la pierre : son rai partait de travers | Même hauteur que les autres |
| Map 3, fête | Cristaux trop lumineux : l'orange virait au jaune, le violet au rose | Lueur baissée, vraies couleurs |
| Map 2, finale | Ruisseau de la Source en deux morceaux mal raccordés, planches blanches rigides, départ coupé net sur le pavage | Un seul ruban d'eau, du bassin au lac |
| Map 2, fleuve et îlots du fond | Motif à pointillés, écume en cailloux blancs | Même eau que la Source, écume au pied dans la matière |

- **Refaire sans reconstruire** : menus « Chaméléo/3 b. Map 2 : retoucher les cascades de la fin » et « 3 d. Map 3 : retoucher les couleurs ».
- **Tests ajoutés** : `Map3_chaque_dalle_socle_et_levier_a_la_couleur_de_son_cameleon`, `Map2_les_cascades_de_la_fin_ont_leur_vraie_matiere_d_eau`. `Orgues_quatre_dalles_puis_Caleo` suit la nouvelle règle.

## 25/12/2026 — Les 53 matériaux à la lueur éteinte : liste nommée

Liste d'origine : commit b313843 (10/12). Une lueur est « éteinte » quand le matériau a une couleur d'émission mais pas le mot-clé `_EMISSION`. Scènes relevées par référence directe ou par prefab.

**Rien n'a été modifié.** Bilan : 21 supprimés depuis, 32 non réparés, 0 réparé. Les 32 : 7 sur la map 3 (dont 4 cristaux éteints exprès), 15 dans la salle témoin, 10 dans aucune scène ; aucun sur les maps 1, 2 et 4.

Essai du 24/12 : rallumer ce type de lueurs abîme les couleurs. Décision de l'utilisateur le 25/12 : on les laisse comme elles sont.

| Matériau | État | Scène aujourd'hui | Scène au 10/12 |
|---|---|---|---|
| `M3L_Abri_Cristal` | non réparé | aucune scène | map 3 |
| `M3L_Cristal_Pilier` | non réparé | aucune scène | map 3 |
| `M3L_Marque_Abri` | non réparé | aucune scène | map 3 |
| `M3L_Plaque_Bleu` | non réparé | aucune scène | map 3 |
| `M3L_Plaque_Orange` | non réparé | aucune scène | map 3 |
| `M3L_Plaque_Relais` | non réparé | aucune scène | map 3 |
| `M3L_Plaque_Vert` | non réparé | aucune scène | map 3 |
| `M3L_Plaque_Violet` | non réparé | aucune scène | map 3 |
| `M3L_Pont_Fantome` | non réparé | map 3 | map 3 |
| `M3_Anneau_Cristal` | non réparé | map 3 | ancienne map 3 (supprimée), map 3 |
| `M3_Coeur_Eteint` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Creature_Yeux` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Cristal_Bleu` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Cristal_Bloquant` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Cristal_Cyan` | non réparé | map 3 | ancienne map 3 (supprimée), map 3 |
| `M3_Cristal_Orange` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Cristal_Relais` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Cristal_Vert` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Cristal_Violet` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Levier_Cristal` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Niche` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Plaque_Bleu` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Plaque_Orange` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Plaque_Relais` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Plaque_Vert` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Plaque_Violet` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Pont_Cristal` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Pont_Fantome` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Socle_Bleu` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Socle_Orange` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Socle_Vert` | supprimé | — | ancienne map 3 (supprimée) |
| `M3_Socle_Violet` | supprimé | — | ancienne map 3 (supprimée) |
| `M_Salle_Anneau` | non réparé | salle témoin | salle témoin |
| `M_Salle_Cage` | non réparé | salle témoin | salle témoin |
| `M_Salle_Coeur` | non réparé | salle témoin | salle témoin |
| `M_Salle_Plaque_0` | non réparé | salle témoin | salle témoin |
| `M_Salle_Plaque_1` | non réparé | salle témoin | salle témoin |
| `M_Salle_Plaque_2` | non réparé | salle témoin | salle témoin |
| `M_Salle_Plaque_3` | non réparé | salle témoin | salle témoin |
| `M_Salle_Socle_Bleu` | non réparé | salle témoin | salle témoin |
| `M_Salle_Socle_Orange` | non réparé | salle témoin | salle témoin |
| `M_Salle_Socle_Vert` | non réparé | salle témoin | salle témoin |
| `M_Salle_Socle_Violet` | non réparé | salle témoin | salle témoin |
| `M_Salle_Symbole_0` | non réparé | salle témoin | salle témoin |
| `M_Salle_Symbole_1` | non réparé | salle témoin | salle témoin |
| `M_Salle_Symbole_2` | non réparé | salle témoin | salle témoin |
| `M_Salle_Symbole_3` | non réparé | salle témoin | salle témoin |
| `M_Serpent_Oeil` | non réparé | aucune scène | aucune scène |
| `M_Cristal_Eteint_Bleu` | non réparé, éteint exprès | map 3 | map 3 |
| `M_Cristal_Eteint_Orange` | non réparé, éteint exprès | map 3 | map 3 |
| `M_Cristal_Eteint_Vert` | non réparé, éteint exprès | map 3 | map 3 |
| `M_Cristal_Eteint_Violet` | non réparé, éteint exprès | map 3 | map 3 |
| `M_Cristal_Sur_Violet` | non réparé | aucune scène | map 3 |

## 31/12/2026 — Portée de Caléa à 9 m, consigne du gardien

- **Portée du pouvoir de Caléa : 9 m, durée 6 s** (choix de Radouan). Avant, la fiche `Data/Calea.asset`, celle que le jeu charge, disait 8 m et 6 s ; les valeurs officielles du code disaient 10 m et 7 s, mais ne servaient qu'aux tests. Les deux disent maintenant la même chose et un test le vérifie, à 8,9 m et 9,1 m.
- **Maps 1 à 3** : à la lecture du code, aucune épreuve ne peut être contournée. Le pouvoir montre, il n'ouvre rien : Caléane doit faire apparaître le gué, la roue de la porte de ronces doit être poussée, le sentier obscur doit être parcouru.
- **Pour Marwan, map 4 (non modifiée)** : la portée est commune à toutes les maps, elle y passe donc aussi de 8 à 9 m. À revoir de ton côté : `Palier2Lune` (chaînes vénéneuses), `Palier3Epines` et `Dionee` (dionées endormies), `Palier4Ascension` (branches mortes), `Chardon`, `WindGust`.
- **Gardien, map 1, palier 7** : la consigne ne disait pas que l'ordre compte. Elle dit maintenant « Retenez les signes, puis marchez sur les pierres dans le même ordre ! ». Le test regarde qu'elle tient dans sa carte et ne cache ni les cases ni les pierres, en 1920×1080 et 2560×1440.
- **Console** : trois lignes du menu demandaient des points de suspension absents de la police ; elles sont coupées net.
- **Bots, map 2, palier 3** : un bot posé un peu court sur l'autre rive reprenait la traversée depuis le début, sans fin (jusqu'à 260 s). Il marche maintenant vers la sortie : 28 s.
- **Tests, nuit du 31/12 au 01/01** : tous les groupes des maps 1 à 3 réussis. Un test instable, sans lien avec ces changements : `SerpentsTests.Joueurs_simules("fonceur")` compte entre 1 et 10 renvois selon les parties et en exige plus d'un.
- **Map 3, lumière au sol (01/01/2027)** : Unity n'éclaire un objet qu'avec quatre lumières et le sol n'en est qu'un : lanternes et cristaux ne s'y voyaient pas. `LumierePoseeBuilder` pose leur lumière sur le sol ; `SemisBuilder` ajoute petits cristaux, galets et champignons, sans collision ; chaque salle a sa teinte de paroi. **Après une reconstruction de la map 3, lancer `LumierePoseeBuilder.Habiller`** (`HabillageMap3Tests` le rappelle).
- **Map 3, passages entre salles** : le sol et le chemin changent de couleur en dégradé continu (`FonduSolBuilder`), plus par bandes.
- **Map 3, palier 4** : le pouvoir de Caléa éclaire maintenant le sol du sentier.
- **Map 2, prairies (01/01/2027)** : nuances de vert (shader « Nuances Pre »), touffes et bosquets de fleurs, sans collision. **Après une reconstruction de la map 2, lancer `SemisBuilder.SowMeadow`.** Essayé aussi sur la map 1, sans gain visible : non gardé.

## Bilan de la nuit du 01/01/2027
1. Map 3 : sol éclairé, parois et mousses à la couleur de chaque salle, sentier qui s'illumine, arène finale nettoyée, fond de grotte continu.
2. Notes de la map 3 (jugées sur photos, avant puis après) : paliers 1 à 6 : 5, 7, 5, 4, 4, 5 puis 8 partout ; finale : 6 puis 8.
3. Map 2 : prairies nuancées, touffes et bosquets de fleurs.
4. Image plus belle dans le navigateur (bords lissés, ombres douces), qui s'allège seule si le jeu ralentit.
5. Fondu d'arrivée doux même si le chargement fige l'image.
6. Moins de mémoire jetée par nos scripts ; dans Unity, 8 ms par image sur les maps 2 et 3, aucune image lente.
7. Parties entières jouées par des bots sur les maps 1, 2 et 3 : finies, sans blocage. Tests des maps touchées réussis.
8. Reste à voir dans un build : images par seconde dans Chrome, ombrage de contact, poids du jeu.
9. Map 3 jouée au clavier du départ à la finale, dans Chrome, avec le jeu du 31/12 (commandes seulement) : réussie en 5 min 19, chutes comprises, aucune erreur. Map 1 jouée en entier de la même façon : réussie en 6 min 45, aucune erreur. Voir les tableaux plus bas. Map 2 : jouée jusqu'à la montée finale dans la journée (tableau plus bas).
10. Eaux des maps 1 et 2 : appliquées dans la journée, avec l'accord de Radouan.

### Map 3 au clavier, palier par palier (01/01, 4 h)
| Palier | Chute volontaire | Consigne | À noter |
|---|---|---|---|
| 1 | retour au bord, 2 s | comprise | un bot tient la dalle tout seul |
| 2 | sans vide | comprise | |
| 3 | retour au bord, 2 s | « Utiliser la langue (E) » écrit sur l'anneau | dernier anneau : langue dans le vide, joueur et bot coincés ; corrigé |
| 4 | retour au départ du sentier, 2 s | sentier sombre, puis très clair une fois éclairé | deux bots sont tombés aussi |
| 5 | pas de vide ; jamais touché par la Lucioche | cercle rouge très clair | |
| 6 | retour au bord, 2 s | pont levé du premier coup | la Lucioche passe devant le levier et peut le cacher un instant |
| Finale | sans vide | se lance seule, chacun sur son socle | |

### Map 1 au clavier, palier par palier (01/01, 4 h 15)
| Palier | Essai volontaire | Consigne | À noter |
|---|---|---|---|
| 1 | chute entre deux pierres : retour au bord | pierres sûres et ronces bien distinctes | |
| 2 | | ordre 1, 2, 3 compris | |
| 3 | chute, puis langue lâchée trop tôt | « Utilise ta langue », levier éclairé | pont-levis vu dans Chrome : il descend d'un coup d'œil, liaison levier et pont claire |
| 4 | | « Camoufle-toi » compris | |
| 5 | trois chutes | pierres toutes pareilles une fois la vue de Caléa passée | fait le 01/01, accord de Radouan : une fissure discrète reste sur les pierres que Caléa a montrées |
| 6 | mauvais levier exprès | « Pas celui-là : cherche le symbole goutte » | très clair |
| 7 | mauvaise pierre exprès | suite remontrée après 12 s sans bouger | marcher sur une pierre pendant la démonstration ne fait rien, sans explication |

### Map 2 au clavier, palier par palier (01/01, build local du jour)
| Palier | Essai volontaire | Consigne | À noter |
|---|---|---|---|
| 1 | | comprise | |
| 2 | chute dans la rivière | troncs et dôme clairs | repêché par Caléon en 3 s |
| 3 | trois chutes : retour au bord en 2 à 3 s | « Utilise ta langue » sur l'anneau | « langue » pendant le retour du balancement lâchait tout ; corrigé |
| 4 | repéré exprès : retour au départ très clair | « Camoufle-toi » | passé du premier coup ensuite |
| 5 | | « Sauter ici (Espace) » | du premier coup |
| 6 | longer la rampe au lieu de la prendre | pouvoirs 1 à 4, anneau à sa couleur | enfermé au pied de la rampe ; corrigé |
| 7 | deux chutes | poissons et rochers clairs | repêché une fois par un ami ; traversé ensuite d'une traite |
| Montée finale | longer la rampe | | enfermé plus d'une minute, sans issue ; corrigé. Finale jouée par les bots, pas encore au clavier |

### Map 2, étang du palier 1 (01/01, 4 h 30)
Vu au clavier : tombé dans l'étang, le courant emporte le joueur derrière les rochers ; 30 s sans se voir ni pouvoir être attrapé. Corrigé : plaqué au bout du courant, il revient sur la berge après 3 s. Tant qu'il dérive (environ 8 s), ses amis peuvent toujours le sauver à la langue.

Même défaut au palier 2 (22 s dans l'eau, puis les bots se coinçaient à tour de rôle derrière les rochers, 70 s en tout). Corrigé : les bots n'y courent plus, chacun revient seul. Mesuré sur la vraie map : toute l'équipe au sec en 8 à 12 s.
Code commun aux quatre maps touché cette nuit, à savoir avant une fusion : estompage du décor (`OcclusionFader`, `M_Estompage`), langue (`TongueAbility`), rivières (`WaterVolume`), secours des bots (`BotBrain`).

## Journée du 01/01/2027
- **Épreuve du gardien, map 1** (demande de Radouan) : la consigne s'affiche dès l'arrivée et reste 35 s en tout, même si l'équipe avance ; un autre message la coupe un instant, puis elle revient. Le gardien attend 2 s de plus avant ses signes. Réglages : `PuzzleZone.ArrivalHint`, `CaleaTutor.ArrivalLife`.
- **Cascades de la map 1** : l'eau sort d'une ouverture creusée dans la roche, même largeur du haut en bas, écume au pied (`Niveau01Builder.RetouchFalls`, à relancer après une reconstruction).
- **Eau turquoise** : rivière de la map 1, vallée de la map 2 (`EauTurquoise`).
- **Map 3, arrivées** : une lumière douce là où l'équipe se pose dans le noir, surtout au bout du pont vivant (`LumierePoseeBuilder.Welcome`).
- **Bulles** : une phrase d'ambiance n'efface plus un avertissement et ne se pose plus devant un panneau.
- **Notes sévères de la map 3**, après corrections : palier 1 : 8 ; 2 : 8 ; 3 : 7,5 (parois encore sombres) ; 4 : 7,5 (ravin autour du sentier très sombre, voulu pour l'énigme) ; 5 : 8 ; 6 : 7,5 (ombre d'une colonne sur l'arrivée, éclaircie) ; finale : 7,5 (colonnes sombres au premier plan). Les « 8 partout » de la nuit étaient trop généreux.
- **Joueur enfermé au pied d'une rampe** (map 2, palier 6 et montée finale) : les bots l'attendaient en haut et le bord de l'image l'empêchait de reculer. Après 3 s de poussée, les bots partis devant sortent du cadrage un par un et il repasse (`GroupCamera.BotAhead`, `CameraReleaseAheadDelay`). Un bord invisible ferme les deux creux de roche (`Niveau02Builder.RampFeet`).
- **Langue entre deux anneaux** : la demande est gardée 1,6 s et la langue part dès que l'anneau suivant est à portée. Joystick en arrière : il lâche, comme avant.
- **Recherche de creux sans sortie** : environ 2 800 points de bord essayés sur les maps 1 à 3, aucun piège (on en sort en marchant ou en sautant).
- **Build local du 01/01** (`build_1jan_ffbd851`) : 60 images par seconde sur les maps 1 à 3, aucune erreur, 24 Mo. Il ne contient pas les deux corrections ci-dessus.
- **Tests** : tous les groupes des maps 1 à 3, de l'interface et du code commun réussis. Instable et laissé tel quel : `Panneau_utile_pendant_son_palier`, map 1, palier 4 (panneau dégagé de 55 à 87 % du temps, seuil 60 %). Cause : le panneau se replie, exprès, quand un caméléon s'abrite dans le buisson juste derrière lui (16 à 26 % du palier) ; le buisson choisi dépend du moment où l'ombre passe. Le reste (11 à 16 %) : l'équipe est déjà plus loin. Le rendre stable demande de déplacer le panneau, donc de retoucher la map 1 : non fait.

## Nuit du 01 au 02/01/2027 : mise en scène
Planches avant et après : `docs/captures_nuit_0201`.
- **Map 3** (`MiseEnSceneBuilder`, menu « 3 g ») : lumière posée sur les parois, grands cristaux, rais de lumière. Le sentier obscur reste sombre : c'est l'énigme.
- **Map 3, deuxième passe**, après une relecture sévère : cristaux réduits et poussés vers les bords, sortis d'un socle de roche et accrochés à la falaise au palier 4 ; mur du fond en relief, bord clair et lanterne chaude au palier 3 ; mousse qui retombe des colonnes ; les deux cristaux éteints devant le grand cristal de la finale sont abaissés (ils s'éveillent toujours).
- **Map 2** (`SoleilPresBuilder`, menu « 6 b ») : taches de soleil dans les prés, bosquets de fleurs plus denses, Source dégagée : ses quatre colonnes laiteuses cachaient l'équipe, elles sont éteintes (pas supprimées) et un seul rai doux les remplace. Jamais de tache dorée près des serpents : elle se confondait avec leur cône de vue.
- **Lanternes de la map 3** : lueur chaude au sol, ajoutée et non multipliée (sur un sol turquoise, une lumière chaude multipliée vire au vert) ; portiques du palier 5 éclairés à la couleur de leurs cristaux.
- **Notes sévères de la map 3** après cette passe : palier 1 : 8 ; 2 : 8 ; 3 : 8 ; 4 : 8 ; 5 : 7,5, puis 8,5 avec le nid ; 6 : 8 ; finale : 8,5.
- **Nid de la Lucioche** (palier 5) : aucun nid n'était visible, le cocon d'origine étant désactivé. Il y a maintenant un nid de feuilles et de brindilles avec trois perles de miel, sur le côté droit, et des fougères au pied des parois ; rien n'a de collision, rien à moins de 4 m de l'axe du passage (test).
- **Lanternes resserrées** : 3,1 m au lieu de 4, et de 26 à 62 % de la force selon que la lune éclaire déjà le sol. La finale garde la force d'origine.
- **Bande claire du bord** : gardée au palier 3 seulement ; aux paliers 5 et 6 le bord du sol est découpé et la bande sortait en morceaux.
- **Fluidité dans Unity** : 120 images par seconde sur les six paliers, avant comme après ; c'est le plafond de l'écran, la mesure ne montre donc pas la marge restante. Lots d'affichage : 8 à 14 % de plus ; triangles : 4 à 15 % de plus.
- **Estompage** : ce qui est posé sur une paroi (`Lumiere_Paroi…`) s'éteint avec elle.
- **Fluidité dans Unity**, avant et après : 8,4 ms par image sur la map 2 comme sur la map 3 (première passe).

### Map 2 : cas à jouer au clavier
Liste écrite en relisant le code des sept paliers et de la finale (01/01, 20 h 30). « Test » : déjà vérifié par un test automatique ; « à jouer » : à voir à l'écran.

| Palier | Cas | Attendu | État |
|---|---|---|---|
| 1 | marcher sur un nénuphar noirci | il cède, courant, sauvé à la langue ou rendu à la berge | test |
| 1 | tenir une fleur puis la quitter avant la seconde | le pont redescend, la fleur appelle encore | vu en partie : la fleur libre appelle bien ; un bot tenait l'autre, le pont n'est donc pas redescendu |
| 1 | deux caméléons sur la même fleur | une seule compte ; un bot prend l'autre | joué : une seule compte, les bots laissent 40 s au joueur puis finissent |
| 1 | prendre Caléane à un bot pendant qu'elle cherche | le joueur a le pouvoir ; sans rien faire 20 s, le pont se montre seul après 45 s | à jouer |
| 2 | se tenir devant le rondin que Caléo pousse | personne n'est coincé ni écrasé | joué : Caléo pousse l'autre rondin, l'équipe attend le joueur |
| 2 | quitter le dôme au milieu de la cascade | repoussé du côté du départ, pas dans l'eau | à jouer |
| 2 | Caléon passe seul et laisse l'équipe derrière | il rouvre son dôme de l'autre côté | joué avec Caléon bot : il garde la cascade ouverte pour le retardataire |
| 3 | tomber, puis lâcher la langue trop tôt | retour au bord en 2 à 3 s | joué |
| 3 | deux joueurs visent le même anneau | les deux passent ou le second attend, sans rester suspendu | à jouer |
| 3 | revenir en arrière une fois sur l'autre rive | les bots déjà passés n'y retournent pas | joué : un joueur reposé sur l'autre rive gardait son tour et faisait attendre les bots ; corrigé, le tour est rendu dès qu'il se pose |
| 4 | camouflage vide devant un serpent | repéré, renvoyé au départ ; le recoin du milieu reste sûr | joué : « Repéré ! », retour au départ, on repart |
| 4 | changer de caméléon pendant le camouflage | l'ancien ne reste pas figé ni repéré à tort | à jouer |
| 5 | Caléon traverse avant un autre joueur | **défaut trouvé à la lecture** : l'autre restait bloqué sans issue. Corrigé : il lâche la ligne et reste sur sa plaque | test |
| 5 | changer de caméléon pendant que Caléon tient la ligne | le bot qui reprend Caléon garde la ligne tendue | à jouer |
| 5 | sauter à côté de la ligne | bassin, puis retour au ponton | joué : rattrapé à la langue par Caléa, puis traversée réussie |
| 6 | sauter ou pousser vers le bord du lotus | la fleur frémit, personne ne tombe | test |
| 6 | donner son pouvoir trop tôt ou dans le mauvais ordre | rien n'est perdu, la bonne couleur est encore demandée | joué : « Rien à pousser ici », rien n'est perdu |
| 6 | longer la rampe au lieu de la prendre | les bots laissent revenir après 3 s | corrigé, à rejouer dans un jeu à jour |
| 7 | deux caméléons sur le même rocher, puis un troisième | les bots attendent à deux ; un joueur peut se serrer | à jouer |
| 7 | rester sur un rocher pendant le saut du poisson | rocher occupé : pas de saut | test |
| 7 | tomber entre le dernier rocher et la rive | repêché ou remis au dernier endroit sûr | joué, **défaut trouvé** : on repartait de la rive sud et on refaisait les huit sauts seul. Corrigé : on reprend sur le rocher d'avant, avec un test |
| Finale | arriver pendant qu'un ami réapparaît | la fête l'attend | à jouer |
| Finale | changer de caméléon ou ouvrir la pause au moment où la fête part | pas de commande bloquée, l'écran de victoire arrive | joué pour la pause : la fête reprend, la victoire arrive ; changer de caméléon reste à jouer |

### Relecture du code de la nuit (depuis `8701824`)
- Aucune vraie lumière ajoutée, aucun objet créé à chaque image, aucune collision dans les décors posés.
- Corrigé : l'habit d'une colonne pouvait s'estomper seul, sans sa colonne ; la mousse qui retombe ne recevait pas les ombres ; la lanterne du palier 3 était trop près du passage (on la traverse, elle n'a pas de collision).
- Mesuré : environ 240 petits objets de plus sur la map 3 (un par colonne habillée), 10 % de lots et 5 à 10 % de triangles en plus ; toujours 8,4 ms par image dans Unity. À confirmer dans un build.

### Note pour Marwan : code commun changé depuis `main` (3e2d6de)
Aucun fichier de la map 4 n'est modifié ; ses 24 tests passent.

| Fichier | Ce qui change | Effet sur la map 4 |
|---|---|---|
| `OcclusionFader`, `M_Estompage` | décor estompé sans voile pâle, moins de mémoire | même rendu d'estompage que les autres maps |
| `TongueAbility`, `TonguePrompt` | la langue attrape l'anneau annoncé, et l'anneau suivant même en revenant en arrière | à essayer sur tes lianes |
| `GroupCamera`, `GameplayTuning` | un joueur retenu 3 s par des bots partis devant est libéré | oui, même règle |
| `WaterVolume` | retour à la berge au bout du courant | aucun : pas de rivière à courant |
| `BotBrain` | les bots ne courent plus dans un courant | aucun constaté |
| `DialogueDirector`, `WorldBubble`, `TrailSign` | bulles qui respectent avertissements et panneaux | oui, même règle |
| `CaleaTutor`, `PuzzleZone.ArrivalHint` | consigne d'arrivée, vide par défaut | aucun tant que tu ne l'utilises pas |
| `Data/Calea.asset` | portée 9 m, durée 6 s | oui, voir la note du 31/12 |
| `QualiteImage`, `ShaderWarmup` | image qui s'allège si le jeu ralentit, effets préparés | à vérifier dans un build |

## 02/01/2027, 3 h — Deux points à vérifier sur les maps 1 et 2 (lecture du code, aucun essai lancé : le PC manque de mémoire)

### Map 1, palier 4 : panneau « Camoufle-toi » dégagé 60 % du palier, plus de 60 % exigé
- Ce n'est pas nouveau : 56 % et 60 % avaient déjà été mesurés le 01/01.
- Cause : le panneau reste caché environ 6 s à chaque partie. Il se replie quand un caméléon passe derrière lui (16 à 26 % du palier), puis il sort de l'image quand l'équipe avance (11 à 16 %). Quand l'équipe passe plus vite, ces 6 s pèsent davantage.
- Relevés depuis le 31/12 : les 3 parties courtes (72 mesures) donnent 56 à 60 %, les 9 parties plus longues (79 à 84 mesures) 65 à 71 %. Pourquoi certaines parties vont plus vite : pas encore expliqué.
- **Proposition appliquée le 02/01** (accord de Radouan transmis par My Focus) : dans `TrailSign`, ne replier le panneau que si le caméléon est vraiment derrière (marge de 28 à 14 px) et le redéplier plus vite (0,25 à 0,1 s). Le seuil du test ne bouge pas.
- **Mesures, 02/01** : avant 68 % (1 clignotement) ; après 53, 79 et 75 % (aucun clignotement, aucun caméléon caché). Les parties longues gagnent, la partie courte (6,5 s) reste sous 60 % : le test peut donc encore échouer. Seul ce panneau se replie ; ceux des autres maps ne changent pas.
- Photos : `docs/captures_nuit_0201/map1_panneau_avant.jpg` et `map1_panneau_apres.jpg`.

### Map 2, palier 7 : « revient au-dessus du vide »
- Dans le jeu, le retour se fait sur le rocher d'avant (`Palier7Poissons.TryResume`, à 5 cm au-dessus du rocher) ou à la rive. L'ancien test jugeait 0,6 s plus tard : le caméléon pouvait déjà être en plein saut vers le rocher suivant.
- Ma première correction du test avait un trou : un vrai retour au-dessus du vide, suivi d'une nouvelle chute, pouvait passer inaperçu.
- Le test contrôle maintenant le sol sous le point de retour, à l'instant exact où le caméléon est reposé, sans tolérance. Il note aussi ceux qui retombent aussitôt.
- **Ce qui prouvera que l'erreur venait du test** : aucun « est reposé au-dessus du vide » sur les trois maps. S'il y en a un seul, l'erreur est dans le jeu.
- Compilé, pas encore joué.

### Map 3, palier 5 : la halte du porteur de lanternes (posée dans la scène le 2 janvier)
- Posée et vérifiée : 31 essais réussis (coopération, visibilité, joueur absent). Photo en jeu : `captures_nuit_0201/map3_halte_en_jeu.jpg`.
- Les grands cristaux du bord des salles 3, 4, 6 et 7 retrouvent l'éclat plus doux prévu depuis le commit 72853aa, perdu à l'enregistrement.

- À gauche, entre les deux niches : portique de bois, trois lanternes suspendues, caisse de cristaux dorés, banc de pierre, trois touffes de feuilles. 1 474 triangles.
- Entre 6 et 10 m à gauche du sentier, 2,6 m de haut, sans collision : personne ne peut s'y coincer. Aucune matière existante n'est modifiée ; les lanternes reçoivent la même lueur au sol que les autres.
- Modelée dans `blender/scripts/niveau_03_halte`, posée par `MiseEnSceneBuilder`. Vues Blender : `captures_nuit_0201/map3_halte_blender_*.jpg` (couleurs et lumières du jeu différentes).
- Compilé. À faire au retour de la mémoire : relancer la mise en scène, photographier, rejouer les essais de la map 3.

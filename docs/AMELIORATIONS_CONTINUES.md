# Chaméléo — suivi des améliorations continues (Map 1, WebGL)

Périmètre : version WebGL. Jusqu'au 11/12, map 1 uniquement ; la mission du 16/12 (immersion, compréhension) touche toutes les maps. `Chameleo.app` n'est pas modifiée.
Chaque ligne de test ci-dessous correspond à une exécution réelle ; les tests « bots » sont des tests PlayMode de l'éditeur
Unity, les tests « WebGL » sont faits dans Chrome sur le build déployé (`WebGL/site`, servi en local), sans téléphone réel.

## En cours

| Mission | Problème | Vérification prévue |
|---|---|---|
| Map 1 : ruisseaux colorés — reste à regarder le rendu dans Unity et Chrome, puis régler couleurs et vitesse si besoin (fait le 11/12 : quatre ruisseaux bleu, orange, vert, violet sur `niveau_01_vivante.blend`, copie de la refonte ; tracés relevés sur la carte réelle du sol, hors chemin, arbres et mécanismes ; source avec cristaux, cascade en escalier sur les colonnes jusqu'à la rivière ; shader `Chameleo/Ruisseau` ; placés par `Niveau01Builder.Ruisseaux.cs`, sans collision ; test `Map1_ruisseaux_colores_sources_et_cascades`) | demande du 10/12 (mission intensive) | captures Logs/Ruisseaux, Chrome |
| Cinématique : préchauffage des shaders (lueur, halo, peau) au chargement pour supprimer les à-coups de 80 et 175 ms vus dans Chrome — reste à mesurer dans Chrome après la prochaine build WebGL | mesure Chrome du 11/12 | Chrome, journal CHAMELEO_ACCROC |

## Prochaines priorités

1. **Gué invisible (palier 5)** : un bot (Caléon) hésite entre « attend son tour » et « pierre sûre » à chaque décision et
   peut poser le pied dans le vide (vu une fois en 16:9). Piste : garder la pierre réservée tant qu'elle reste praticable.
   Test prêt : `M1_Palier5_gue_les_bots_ne_zigzaguent_pas` (4 essais, mesure des changements d'avis en moins de 0,5 s).
2. **Plusieurs parties à la suite** dans le navigateur : mémoire, retour au menu, rejouer la map 1.
3. **Console WebGL** : trois shaders cachés d'URP signalés « not supported » au démarrage (CoreCopy, StencilDitherMaskSeed,
   HDRDebugView) — vérifier s'ils peuvent être retirés du build sans effet visuel.
4. **Hébergement** : servir les `.unityweb` avec `Content-Encoding: gzip` (à vérifier sur l'hébergeur réel).
5. **Autres maps (non autorisé pour l'instant)** : 53 autres matériaux du projet (maps 2 à 4, salle témoin, anciens matériaux) ont le même défaut
   d'émission que la map 1 (couleur de lueur sans mot-clé `_EMISSION`) ; la même passe que `Niveau01Builder.KeepGlowing`
   les corrigerait à leur prochaine reconstruction.

## Problèmes connus hors périmètre

- `Ancienne_map3_objectifs_uniques_et_reussites` échoue (Caléo retenu au bord au palier « Le pont de cristal ») ; échec déjà
  présent avant le 10/12 à 13 h, dans l'ancienne scène de la map 3 (fichiers interdits au commit).
- Manettes : aucune adresse `wss://` réelle n'existe ; `config.js` reste vide tant que le relais n'est pas déployé.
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

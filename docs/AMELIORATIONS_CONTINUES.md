# Chaméléo — suivi des améliorations continues (Map 1, WebGL)

Périmètre : version WebGL, Map 1 uniquement. `Chameleo.app` et les maps 2 à 4 ne sont pas modifiées.
Chaque ligne de test ci-dessous correspond à une exécution réelle ; les tests « bots » sont des tests PlayMode de l'éditeur
Unity, les tests « WebGL » sont faits dans Chrome sur le build déployé (`WebGL/site`, servi en local), sans téléphone réel.

## En cours

| Mission | Problème | Vérification prévue |
|---|---|---|
| Regroupement autour d'un coéquipier retenu au bord de l'image | voir priorité 1 | à définir |

## Prochaines priorités

1. **Regroupement quand un coéquipier est retenu au bord de l'image** (coopération, tous paliers). Un joueur humain passé de
   l'autre côté peut lui aussi être retenu si les bots attendent trop loin. Piste : un bot qui attend se rapproche (sur le
   navmesh, sans franchir de vide) d'un coéquipier retenu au bord. Risque : chutes près des trous → tests de chute.
2. **Tests éditeur fidèles au cadrage WebGL** : cause trouvée — les tests PlayMode tournent en 640×480 (4:3), le navigateur
   en 16:9 ; les portraits de l'équipe relèvent davantage le bas de l'image en 16:9. Faire tourner la partie complète des
   tests au format 16:9 (résolution de rendu imposée dans l'éditeur), pour que ces blocages soient vus sans navigateur.
3. **Plusieurs parties à la suite** dans le navigateur : mémoire, retour au menu, rejouer la map 1.
4. **Console WebGL** : trois shaders cachés d'URP signalés « not supported » au démarrage (CoreCopy, StencilDitherMaskSeed,
   HDRDebugView) — vérifier s'ils peuvent être retirés du build sans effet visuel.
5. **Hébergement** : servir les `.unityweb` avec `Content-Encoding: gzip` (le `.htaccess` du site le prévoit ; à vérifier sur
   l'hébergeur réel quand il sera choisi).

## Problèmes connus hors périmètre

- `Ancienne_map3_objectifs_uniques_et_reussites` échoue (Caléo retenu au bord au palier « Le pont de cristal ») ; échec déjà
  présent avant le 10/12 à 13 h, dans l'ancienne scène de la map 3 (fichiers interdits au commit).
- Manettes : aucune adresse `wss://` réelle n'existe ; `config.js` reste vide tant que le relais n'est pas déployé.
- Aucun test sur un vrai téléphone n'a été fait.

## Terminé

| Date | Mission | Résultat des tests (réels) |
|---|---|---|
| 10/12 | Palier 6 (trois leviers) débloqué : l'équipe suit Caléo depuis le bord du ravin | 3/3 tests « chaque levier peut être le bon » ; partie complète bots 4/4 répétitions sans sortie d'image |
| 10/12 | Ponts-levis traversés un par un sur l'axe du tablier | partie complète bots, aucune chute au palier 3 sur 4 répétitions |
| 10/12 | Esprit de la forêt limité à sa clairière | palier 4 + partie complète, 4/4 |
| 10/12 | Icône de la jauge : symbole du lien (quatre queues enroulées) | test jauge toujours visible ; captures Chrome 16:9, 4:3, 21:9 |
| 10/12 | Palier 3 (la branche) débloqué en 16:9 : l'équipe attend au bord du trou, levier atteint à 3,3 m (portée 6 m) ; journal `?journal` enrichi (palier, ordre du bot, retenue au bord) | Chrome 16:9 : partie complète du palier 1 à la finale (`CHAMELEO_DEMO_FIN`, 1 chute normale au grappin), avant : bloqué > 2 min ; tests M1_Palier3, cadrage map 1, scène : 3/3 |
| 10/12 | WebGL : INVALID_ENUM supprimés à la source, favicon intégrée, sauvegardes en synchronisation automatique | console Chrome : 0 erreur, seul l'avertissement attendu du relais |
| 10/12 | Série complète map 1 + interface + cadrage | 29/30 (seul échec : ancienne map 3, hors périmètre) |

## Performances observées (Chrome, build local)

| Date | Écran | Moyenne | Minimum sur 5 s |
|---|---|---|---|
| 10/12 | 1280×689, qualité Mobile, paliers 1 à 3 | 60 i/s | 41,7 à 55,6 i/s |
| 10/12 | 1280×689, qualité Mobile, map 1 complète (paliers 1 à 8) | 60 i/s | 40 à 52,6 i/s ; 12 i/s une fois à l'arrivée dans la finale (chargement) |

# Chameleo AR : conception technique

## 1. Audit du projet existant (22 décembre 2026)

| Élément | Constat | Conséquence |
|---|---|---|
| Projet | Unity 6000.3, URP 17.3, Input System, ~41 000 lignes, 7 scènes de jeu | même version et même rendu pour le mode AR |
| Forme du jeu | une télévision affiche tout, les téléphones ne sont que des manettes web | aucun code de jeu multijoueur entre appareils à réutiliser |
| `TongueAbility`, `PowerAbility` et dérivés | liés à `ChameleonCharacter`, `CharacterMotor`, au NavMesh et aux énigmes | on reprend les règles et valeurs, pas les classes |
| Modèles et animations | 4 FBX, animations « legacy » (Idle, Walk, Tongue, Magic, LeafShield, Hurt, Dance…) | réutilisés tels quels |
| Polices, icônes, sons synthétisés, palette | indépendants du décor | réutilisés tels quels |
| Relais WebSocket Node | sans dépendance, testé, 8 téléphones | même couche WebSocket, copiée dans le nouveau serveur |
| Pouvoirs | Caléo Force, Caléa Vigilance, Caléon Bouclier, Caléane Prisme | en désaccord avec le brief, voir le GDD |
| Machine de développement | modules Android et WebGL ; ni Xcode ni module iOS | Android d'abord, code compatible iOS |
| Git LFS | quota noté comme épuisé dans `.gitattributes` | le repère est exclu de LFS ; les modèles copiés ont le même contenu, donc aucun stockage en plus |

### Pourquoi un second projet Unity

Le mode AR impose une plateforme mobile, un autre moteur de rendu URP (image de la caméra), des chargeurs XR et un OpenGL ES 3 forcé. Dans `unity/Chameleo`, chacun de ces
réglages est global et toucherait le build WebGL de l'aventure. `unity/ChameleoAR` partage le dépôt et les modèles, et **ne peut pas** casser l'aventure.
Prix à payer : une correction de modèle doit être recopiée.

## 2. Réseau : comparaison

Contraintes : 8 joueurs, serveur arbitre, Android et iOS, même pièce donc souvent même Wi-Fi, étudiants donc coût nul, testable sans téléphone.

| Solution | Arbitre | Pour | Contre |
|---|---|---|---|
| Netcode for GameObjects + Relay | un téléphone hôte, ou un Unity serveur | intégré à Unity | l'hôte peut tricher, sa batterie et sa caméra portent la partie ; serveur dédié = build Unity à héberger |
| Photon Fusion 2 | hôte ou serveur dédié | très bon sur les jeux rapides, compensation de latence | compte et tarif au nombre de joueurs connectés, dépendance à un service |
| Mirror / FishNet | serveur dédié | libres, éprouvés | même problème : un exécutable Unity à héberger pour arbitrer |
| **Serveur Node sur mesure (retenu)** | **toujours le serveur** | aucun compte, se lance sur le PC de la salle, règles testables en 0,2 s, continuité avec `relay/` | à maintenir nous-mêmes ; WebSocket (TCP) souffre des pertes de paquets |

Le choix tient parce que la simulation est petite : des capsules, des rectangles et des langues, sans moteur physique. **Limite assumée :** sur un Wi-Fi saturé ou en 4G, un paquet perdu bloque
les suivants. Si l'essai à 8 montre des à-coups, remplacer le transport (WebRTC ou UDP) touche `ws.mjs` et `MultiplayerManager.cs`, pas les règles.

Références consultées : [guide Unity du choix de netcode](https://unity.com/blog/games/how-to-choose-the-right-netcode-for-your-game), [Photon Fusion](https://www.photonengine.com/Fusion).

## 3. Repère spatial commun

Deux téléphones ont chacun leur origine et leur cap. Sans référence commune, aucune position échangée n'a de sens.

| Solution | Pour | Contre |
|---|---|---|
| **Image imprimée (retenue)** | Android et iOS, hors ligne, 1 à 2 s, erreur mesurable | il faut une feuille |
| QR code | idem | suivi de QR inégal selon la plateforme dans AR Foundation ; moins de points d'accroche qu'une illustration |
| [Cloud Anchors](https://developers.google.com/ar/develop/unity-arf/features) | sans feuille, Android et iOS | paquet et projet Google Cloud, données visuelles envoyées à Google, scan plus long |
| Ancres partagées / ARWorldMap | natif | dépend de la plateforme : pas de mélange Android / iPhone |

Méthode (`SpatialAnchorManager`) : 24 mesures de l'image à moins de 1,6 m ; moyenne acceptée seulement si l'écart-type est sous 2 cm et 2° ; l'axe vertical vient de la gravité, l'image ne donne que
la position et le cap ; le tout est accroché à une ancre ARCore / ARKit. Revoir l'image de près corrige la dérive en douceur.

Budget d'erreur : 2° de cap décalent une cible de 17 cm à 5 m. La capsule touchable fait donc 38 cm de rayon (plus 9 cm de langue).
Le repère obtient 100/100 à l'outil `arcoreimg` de Google (75 recommandés).

## 4. Architecture

```
Téléphone (Unity)                                      Ordinateur ou hébergeur (Node)
ARManager            caméra, plans, profondeur          server.mjs   salons, places, reconnexion
SpatialAnchorManager repère commun                      sim.mjs      règles, collisions, scores (aucun réseau)
PlayerARController   ma pose, 20 Hz        ── pose ──►  rules.mjs    toutes les valeurs
AbilityManager       demandes, recharges   ── act  ──►
MultiplayerManager   liaison               ◄─ état ──   15 Hz, différent pour chaque joueur
LobbyManager, MatchManager, ScoreManager
ARCombatManager      avatars, silhouettes, effets
ProjectileManager    langues affichées
UIManager, CombatHud écrans et HUD
```

| Règle | Où |
|---|---|
| Dégâts, recharges, éliminations, score, durée des pouvoirs | serveur seulement |
| Affichage anticipé (ma langue, ma recharge) | téléphone, corrigé par le serveur |
| Image de la caméra, carte de profondeur, nuage de points | ne quittent jamais le téléphone |

### Un tir, de l'appui à l'impact

1. Le téléphone envoie sa pose exacte, puis `act tongue`, et affiche sa langue tout de suite.
2. Le serveur vérifie : partie en cours, vivant, recharge, sécurité. Sinon il répond `no` avec la raison.
3. Il fait avancer la pointe par pas de 6 cm, 30 fois par seconde, contre murs, dômes, plantes, boucliers et joueurs.
4. Il diffuse `hit` ou `stop` avec le point d'arrêt ; chaque téléphone place la pointe à cet endroit.

La langue met 0,15 à 0,4 s pour arriver et la cible bouge lentement : pas besoin de remonter le temps. À réévaluer si la latence dépasse 120 ms.

### Murs réels

L'hôte relève les plans détectés et les envoie sous forme de rectangles (centre, normale, dimensions). Ils servent trois fois : arrêter les langues sur le serveur, **ne pas envoyer** la position
d'un adversaire caché (un client modifié ne peut donc pas voir à travers les murs relevés), et masquer les objets 3D sur les téléphones sans carte de profondeur.

### Immersion

Modèle à la hauteur du téléphone adverse, pieds sur le sol relevé, ombre portée sur un sol invisible, tache de contact, occlusion par la carte de profondeur quand elle existe, intensité et teinte
de la lumière estimées par l'AR.

### Coupures et suivi perdu

- Suivi perdu ou coupure en duel : pause pour tous, chrono figé, reprise 2 s après le retour.
- À plus de deux : le joueur perdu est intouchable et ne peut rien faire ; les autres continuent. Après 30 s, il est éliminé dans les modes sans réapparition.
- Coupure réseau : place, score et vie gardés 45 s, reconnexion automatique.

## 5. Protocole (version 1, JSON)

| Sens | Message |
|---|---|
| → | `pose {p, f, trk}` · `act {a}` (tongue, grab, shield, scan, camo, power) · `ping {c, rtt}` |
| → salon | `aligned` · `ready` · `char` · `team` · hôte : `mode` `arena` `bot` `start` `lobby` |
| ← | `hello` (place, jeton, règles) · `lobby` · `s` (état) · `no` (refus) · `pong` · `refus` |

Mesuré à 8 joueurs en combat : environ 35 Ko/s reçus par téléphone. Un format binaire le diviserait à peu près par cinq ; inutile à ce stade.

## 6. Sécurité du serveur

Tout ce qui arrive est borné ou rejeté : positions non finies ou à plus de 30 m, noms, modes, réglages créatifs, taille et cadence des messages, essais de codes. Limite réelle : le téléphone déclare sa propre
position. Un client modifié peut viser parfaitement ou mentir de quelques dizaines de centimètres ; aucune solution AR grand public n'évite cela.

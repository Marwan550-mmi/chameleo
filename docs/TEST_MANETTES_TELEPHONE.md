# Chaméléo — Procédure de test des manettes téléphone

À dérouler sur de **vrais téléphones** : un iPhone (Safari) et un Android (Chrome). La télévision est un navigateur qui ouvre le
jeu. Cette procédure n'a **pas encore été exécutée sur un vrai téléphone**. Ce qui a déjà été vérifié autrement est listé en
dernière partie.

## Pré-requis

- Le relais des téléphones est en ligne et son adresse `wss://…` est écrite dans `config.js` sur le serveur (voir
  `relay/README.md`). Tant que `config.js` est vide, le QR code de la télévision ne mène nulle part : c'est voulu.
- Pour un essai sans relais public : `cd relay && PORT=8099 node server.mjs` sur un ordinateur du même Wi-Fi. La télé ouvre
  alors `…/chameleo/?relais=ws://IP_DE_L_ORDINATEUR:8099` (l'iPhone refuse `ws://` depuis une page `https://` : faire cet
  essai depuis une page servie en `http://` sur le réseau local).
- Téléphones chargés, luminosité haute, son et vibreur actifs, rotation de l'écran **déverrouillée**.

Pour chaque ligne, noter **OK** ou **KO**, avec le modèle du téléphone, la version du système et une capture si KO.

## 1. Connexion

| # | Geste | Résultat attendu |
|---|---|---|
| 1.1 | Scanner le QR code de la télé avec l'appareil photo | La page « Comment tu t'appelles ? » s'ouvre en moins de 5 s |
| 1.2 | Taper un prénom, « C'est parti ! » | Liste des 4 caméléons ; la télé montre « 1 joueur » |
| 1.3 | Toucher un caméléon libre | La carte de la télé passe au prénom du joueur ; le téléphone vibre (Android) |
| 1.4 | Toucher un caméléon déjà pris par un autre téléphone | Refus, rien ne change sur la télé |
| 1.5 | « Je suis prêt ! » | Bouton vert « Prêt ! » ; la télé lance le décompte quand tous les joueurs sont prêts |
| 1.6 | Début de partie | Le téléphone passe seul à l'écran manette (joystick + 4 boutons) |

## 2. Pendant la partie : le téléphone reste une manette

| # | Vérification | Résultat attendu |
|---|---|---|
| 2.1 | Regarder l'écran pendant toute une map | Seulement : portrait + nom, « Changer », joystick, Saut, Langue, pouvoir, Camouflage. **Aucun** objectif, dialogue, conseil, notification ni texte de jeu |
| 2.2 | Pouvoir en recharge | Le bouton se grise et se remplit ; un appui donne un petit refus + vibration courte, sans texte |
| 2.3 | Le jeu appelle le pouvoir de ce caméléon | Le bouton pouvoir pulse et vibre en battement de cœur (seul signal, sans texte) |

## 3. Joystick

| # | Geste | Résultat attendu |
|---|---|---|
| 3.1 | Poser le pouce n'importe où à gauche | Le joystick apparaît sous le pouce |
| 3.2 | Glisser lentement dans les 8 directions | Le caméléon suit la direction à l'écran (haut = vers le fond de l'image) |
| 3.3 | Petit déplacement du pouce (≈ 1 cm) | Le caméléon marche lentement, sans à-coups |
| 3.4 | Pouce au bord du cercle | Vitesse maximale, sans dépasser |
| 3.5 | Lever le pouce | Le caméléon s'arrête immédiatement |
| 3.6 | Glisser le pouce hors de l'écran ou sur un bouton | Le joystick revient au centre (le caméléon s'arrête) |

## 4. Boutons

| # | Geste | Résultat attendu |
|---|---|---|
| 4.1 | Appui bref sur Saut | Un seul saut, sans délai perceptible (< 0,2 s) |
| 4.2 | Saut maintenu | Un seul saut (pas de rebonds répétés) |
| 4.3 | Camouflage maintenu 3 s puis relâché | Camouflé pendant l'appui, visible dès le relâchement |
| 4.4 | Joystick + Saut en même temps | Saut en courant |
| 4.5 | Joystick + Camouflage maintenu | Avance camouflé |
| 4.6 | Deux boutons ensemble (Langue + Saut) | Les deux actions partent |
| 4.7 | Tapoter Saut 10 fois vite | Aucun bouton ne reste enfoncé ensuite |

## 5. Coupures et reconnexion (boutons bloqués)

| # | Geste | Résultat attendu |
|---|---|---|
| 5.1 | Maintenir Camouflage, verrouiller l'écran 5 s, déverrouiller | La télé indique qu'un bot joue ; au retour, le caméléon n'est **pas** resté camouflé |
| 5.2 | Avancer au joystick, passer à une autre application 10 s, revenir | Reconnexion seule ; le caméléon ne repart **pas** tout seul |
| 5.3 | Couper le Wi-Fi 5 s en tenant Saut, le rallumer | « Connexion perdue » puis reconnexion seule ; aucun saut ni pouvoir ne part tout seul ; le premier saut suivant fonctionne |
| 5.4 | Recharger la page de la télé (F5) | Les téléphones restent connectés et retrouvent leur caméléon en moins de 10 s |
| 5.5 | Fermer l'onglet du téléphone | Après 6 s au plus, un bot reprend le caméléon |
| 5.6 | Rescanner le QR code avec le même téléphone | Le joueur retrouve son caméléon (même prénom) |
| 5.7 | « Changer » en tenant le joystick | Retour au choix des caméléons ; le caméléon s'arrête sur la télé |

## 6. Ergonomie, écrans, orientation

| # | Vérification | Résultat attendu |
|---|---|---|
| 6.1 | Téléphone en paysage | Joystick à gauche, boutons à droite, rien sous l'encoche ni sous la barre d'accueil |
| 6.2 | Téléphone en portrait | Disposition lisible, boutons atteignables au pouce |
| 6.3 | Petit écran (iPhone SE / 4,7″) et grand écran (6,7″) | Aucun bouton coupé ni superposé |
| 6.4 | Jouer 5 min | Pas de zoom, de sélection de texte, de loupe ni de menu contextuel ; l'écran ne s'éteint pas |
| 6.5 | Pouce droit au repos | Saut (le plus gros bouton) sous le pouce sans regarder |

## 7. Synchronisation téléphone / télévision

| # | Vérification | Résultat attendu |
|---|---|---|
| 7.1 | 4 téléphones en même temps | Chaque téléphone pilote son propre caméléon, sans mélange |
| 7.2 | Retard ressenti entre l'appui et l'action à l'écran | Imperceptible en Wi-Fi (noter si un retard est visible) |
| 7.3 | Couleur et portrait du téléphone | Identiques au caméléon tenu sur la télé |
| 7.4 | Fin de map / retour au salon | Les téléphones repassent seuls au choix des caméléons |

## Déjà vérifié sans vrai téléphone (17/12)

- **Tests automatiques (PlayMode)** : un téléphone simulé se connecte au jeu, choisit un caméléon, envoie joystick et boutons ; quatre
  boutons appuyés en même temps, boutons maintenus puis relâchés ; coupure brutale en plein appui : boutons relâchés, joystick au
  centre, bot qui prend le relais ; reconnexion sans saut ni pouvoir parasite, premier saut suivant bien reçu ; deux téléphones ne
  peuvent pas prendre le même caméléon.
- **Relais** : `npm test` (3 tests) dans `relay/`.
- **Chrome, émulation tactile d'iPhone, télé + téléphone sur le relais local (17/12)** :
  - connexion : prénom, choix de Caléo, « Prêt », décompte de la télé, passage seul à l'écran manette ;
  - l'écran manette ne montre que les commandes (portrait + nom, « Changer », joystick, 4 boutons) ;
  - joystick + Saut + Camouflage en même temps : les trois arrivent ensemble à la télé ;
  - bouton maintenu : l'état reste stable, sans rafale de messages ;
  - onglet passé en arrière-plan en tenant joystick et boutons : tout est relâché ; au retour, doigts toujours posés,
    rien ne repart ;
  - connexion coupée en tenant Saut : reconnexion seule, rien ne reste enfoncé, le premier saut suivant fonctionne ;
  - portrait 390 × 844 : aucun bouton coupé ni superposé.
- **Corrigé après ces essais** : « Changer » ne répondait pas à un deuxième doigt (pouce gauche déjà sur le joystick : le
  navigateur ne crée pas de « click » pour lui) et ne faisait que 38 px de haut en paysage (844 × 390, 667 × 375, 932 × 430).
  Il répond maintenant à n'importe quel doigt, relâche tout avant de revenir au choix des caméléons, et fait 44 px de haut.
  Vérifié dans Chrome sur la build du 17/12 : 15/15 (l'ancienne page échoue sur ces 4 points). Limite de l'outil : Chrome ne sait
  pas lever un seul doigt, les deux doigts se lèvent donc ensemble dans cet essai ; le cas « pouce gauche toujours posé » est à
  vérifier sur un vrai téléphone (ligne 5.7).
- **Non vérifié** : vrais iPhone et Android, Safari iOS (l'émulation de Chrome n'est pas Safari), vibrations, verrouillage de
  l'écran, changement d'application, Wi-Fi réel, latence, encoche et barre d'accueil, quatre téléphones en même temps, relais
  public (aucun relais n'est en ligne et `config.js` reste vide).

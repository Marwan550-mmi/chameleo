# Relais des téléphones de Chaméléo

La version navigateur (WebGL) du jeu ne peut pas héberger de serveur. La télévision et les téléphones-manettes passent donc par
ce relais WebSocket public. Le format des messages des manettes ne change pas : le relais les transmet tels quels.

- Aucune dépendance : Node.js 22 ou plus suffit (`server.mjs` implémente lui-même le WebSocket, RFC 6455).
- Un salon par télévision. Le code court (4 caractères) s'affiche sous le QR code. La clé d'accès secrète est contenue dans le
  QR code : un téléphone ne peut pas entrer dans une autre partie en devinant un code.
- Jusqu'à 8 téléphones par salon (4 caméléons, avec de la marge pour les reconnexions).
- Une télévision qui recharge sa page reprend son salon pendant 60 s : ses téléphones restent connectés et se représentent seuls.

## Jouer à la maison, sans rien mettre en ligne

Avec Node.js 22 ou plus, sur l'ordinateur relié à la télévision :

```bash
node relay/partie-locale.mjs
```

La commande sert le jeu (`WebGL/site`), démarre le relais et affiche l'adresse à ouvrir dans Chrome sur cet ordinateur, du type
`http://192.168.1.20:8094/?relais=ws://192.168.1.20:8099`. Les téléphones, sur le **même Wi-Fi**, scannent ensuite le QR code du
jeu. Il faut ouvrir l'adresse affichée et pas `localhost` : le QR code la reprend, et `localhost` ne mène nulle part depuis un
téléphone. Au premier lancement, Windows demande si Node.js peut communiquer sur le réseau : accepter pour les réseaux privés.
Le fichier `config.js` reste vide : la commande donne elle-même l'adresse du relais aux téléphones. Ctrl+C arrête tout.

## Lancer et tester

```bash
cd relay
npm start            # ou : PORT=8080 node server.mjs
npm test             # 3 tests : salon, messages, refus, reprise du salon
```

`GET /` répond `Relais Chaméléo : ok (n salons)` : c'est l'adresse à donner au contrôle de santé de l'hébergeur.

Variables d'environnement :

| Variable | Rôle |
|---|---|
| `PORT` | port d'écoute (fourni par l'hébergeur) |
| `ALLOWED_ORIGINS` | facultatif : origines autorisées, séparées par des virgules (ex. `https://mmi24d16.mmi-troyes.fr`) |
| `TLS_CERT`, `TLS_KEY` | facultatif, pour un serveur à soi : certificats PEM, le relais sert alors directement en `wss://` |
| `MAX_ROOMS` | facultatif : nombre maximal de salons (500 par défaut) |

## Brancher le jeu sur le relais

Une fois le relais en ligne (adresse `wss://…`), modifie une seule ligne de `config.js`, à côté du jeu (`WebGL/site/config.js`,
puis `/chameleo/config.js` sur le serveur) :

```js
window.CHAMELEO_RELAY = "wss://ton-relais.onrender.com";
```

Inutile de recompiler. Pour essayer un autre relais sans toucher au fichier : `…/chameleo/?relais=wss://autre-relais`.

## Protocole

| Sens | Message |
|---|---|
| télé → relais (connexion) | `wss://relais/?role=host` (ou `&room=CODE&key=CLE` pour reprendre son salon) |
| relais → télé | `{"t":"room","code":"K7QF","acces":"…","key":"…"}` |
| téléphone → relais (connexion) | `wss://relais/?role=phone&room=K7QF&acces=…` |
| relais → télé | `{"t":"open","id":3}` à chaque téléphone, `{"t":"close","id":3}` à son départ |
| relais → télé | `{"t":"msg","id":3,"data":"<message du téléphone, tel quel>"}` |
| télé → relais | `{"t":"send","id":3,"data":"…"}`, `{"t":"broadcast","data":"…"}`, `{"t":"close","id":3}` |
| relais → téléphones | `{"t":"relay","state":"host-back"}` quand la télé a repris son salon après un rechargement |
| refus | code 4004 « salon introuvable » (mauvais code ou clé), 4005 « salon complet », 4001 « la partie est terminée » |

## Hébergeurs gratuits possibles (rien n'est déployé)

Le serveur de l'école (Apache + PHP, dépôt FTP) ne peut pas faire tourner un processus permanent : le relais doit être hébergé
ailleurs. Vérifie les conditions au moment de l'inscription, elles changent souvent.

1. **Render** (render.com, offre « Free » pour les services web) : WebSocket et `wss://` fournis. Le fichier `render.yaml` à la racine
   du dépôt décrit le service, à créer en « Blueprint » depuis le dépôt GitHub. Le service s'endort après une quinzaine de
   minutes sans visite : la première connexion du jour prend alors 30 à 60 s.
2. **Koyeb** (koyeb.com, une petite instance gratuite) : WebSocket pris en charge, déploiement depuis GitHub (dossier `relay`,
   commande `node server.mjs`, port fourni par `PORT`).
3. **Fly.io** (fly.io) : très adapté aux WebSocket et sans mise en veille, mais l'offre gratuite a été réduite ces dernières
   années : une carte bancaire est demandée.

## Tester avec de vrais téléphones (dès que le relais est en ligne)

Aucun test sur un vrai téléphone n'a encore été fait : il faut d'abord une adresse `wss://` réelle (voir ci-dessus). Ensuite :

1. Vérifier le relais : `https://<relais>/` doit répondre `Relais Chaméléo : ok (0 salons)`.
2. Ouvrir la télé **sans toucher à `config.js`** : `https://<site>/chameleo/?relais=wss://<relais>`. Le QR code et le code de la
   partie s'affichent à l'étape « Choisis ton caméléon ». Un site en `https://` exige un relais en `wss://` (`ws://` est bloqué).
3. Scanner le QR code avec un iPhone (Safari) et un Android (Chrome), puis vérifier :
   - prénom, choix du caméléon, « Je suis prêt ! », départ de la partie : le téléphone passe seul en manette ;
   - joystick dans les huit directions, saut, langue, pouvoir (l'anneau de recharge se remplit), camouflage maintenu ;
   - retours : vibrations sur Android ; sur iPhone (pas d'API de vibration), un liseré de couleur pulse au bord de l'écran ;
   - pendant la partie, aucun texte de jeu sur le téléphone (objectif, indice, alerte) : seulement les libellés des boutons ;
   - couper le Wi-Fi du téléphone 10 s puis le rallumer : un bot joue à sa place, puis le téléphone reprend le même caméléon ;
   - verrouiller l'écran du téléphone 10 s, puis le déverrouiller : même reprise ;
   - recharger la page de la télé : les téléphones se représentent seuls (salon gardé 60 s).
4. Si tout est bon, écrire l'adresse dans `config.js` sur le serveur (`window.CHAMELEO_RELAY = "wss://<relais>";`).

Essai sans hébergeur, sur cet ordinateur seulement (ce n'est pas un test de téléphone) : `PORT=8097 node relay/server.mjs`, puis
la télé sur `http://localhost:8094/?relais=ws://localhost:8097` et la manette dans un autre onglet avec l'adresse
`http://localhost:8094/manette/?salon=CODE&acces=CLE&relais=ws://localhost:8097` (code et clé : message `room` reçu par la télé).

Limite connue : pendant une coupure silencieuse (Wi-Fi perdu sans fermeture propre), la page manette garde l'écran de jeu tant
que le navigateur n'a pas fermé la connexion ; côté télé, le relais ferme bien la connexion et un bot prend la main. Au retour
du réseau, la manette se reconnecte seule et reprend son caméléon (vérifié dans Chrome, coupure simulée de 8 s).

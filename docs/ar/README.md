# Chameleo AR : essayer le prototype

Mode de combat en réalité augmentée, indépendant de l'aventure. Rien dans `unity/Chameleo`, `relay` ou `WebGL` n'est modifié.

| Document | Contenu |
|---|---|
| [GDD.md](GDD.md) | règles, pouvoirs, contre-jeux, modes, parcours du joueur |
| [CONCEPTION_TECHNIQUE.md](CONCEPTION_TECHNIQUE.md) | audit, choix réseau et spatial, architecture Unity, protocole |
| [WIREFRAMES.html](WIREFRAMES.html) | écrans mobiles annotés |
| [PLAN_ET_RISQUES.md](PLAN_ET_RISQUES.md) | état réel, essai à faire sur téléphones, suite jusqu'au 4 contre 4, limites |

## Ce qu'il faut

- Deux téléphones Android compatibles ARCore (Android 10 ou plus) et un ordinateur, sur le même Wi-Fi.
- Une pièce privée, éclairée, d'au moins 3 × 3 m dégagés.

## Lancer une partie

1. Sur l'ordinateur : `cd ar-server && npm start`. L'adresse des téléphones et celle du repère s'affichent.
2. Ouvrir `http://<ordinateur>:8090/repere`, imprimer en A4 à 100 % (ou régler la taille à l'écran avec une carte bancaire). Le repère mesure 20 cm.
   Le poser à plat au milieu de la zone. Il ne doit plus bouger.
3. Installer `unity/ChameleoAR/Builds/ChameleoAR.apk` sur les deux téléphones.
4. Téléphone 1 : prénom, « Créer une partie », scanner le repère à moins de 1,5 m, balayer le sol et les murs, « Poser l'arène ici ».
5. Téléphone 2 : prénom, code à 4 caractères, « Rejoindre », scanner le même repère.
6. Choisir son caméléon, « Je suis prêt », puis l'hôte lance.

Seul, avec un téléphone : « + Robot » dans le salon.

## Refaire le projet, tester

```bash
cd ar-server && npm test
```

Dans Unity 6000.3 : menu « Chameleo AR » (1. Configurer, 2. Construire l'APK), tests PlayMode dans `Assets/ChameleoAR/Tests`
(ils lancent le vrai serveur ; définir la variable `NODE` si `node` n'est pas dans le PATH de Unity).
Dans l'éditeur, une pièce factice remplace la caméra : ZQSD (touches WASD d'un clavier QWERTY), clic droit pour regarder.

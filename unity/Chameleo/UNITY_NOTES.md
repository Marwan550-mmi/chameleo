# Chaméléo — projet Unity (map 2 « Les chutes d'émeraude », map 3 « Les grottes de cristal »)

Unity **6.3 LTS (6000.3.27f1)**, URP. Projet : `unity/Chameleo`. Date : 27 novembre 2026.

## Jouer

- **Application Mac** : `Chameleo.app` (« Chaméléo > 6. Construire le jeu (Mac) », dossier `Builds/Mac` ou `CHAMELEO_BUILD_DIR`). Cmd + Q pour quitter.
- **Dans Unity** : ouvrir `Assets/Chameleo/Scenes/Accueil.unity`, Play. Les scènes `Niveau02_ChutesEmeraude` et `Niveau03_GrottesCristal` peuvent aussi être lancées seules (clavier = Caléo, trois bots). La fin de la map 2 enchaîne sur la map 3 ; la fin de la map 3 revient à l'accueil.
- **Téléphones** : même Wi-Fi que l'ordinateur, scanner le QR code (accueil ou coin du HUD), choisir son caméléon, « Jouer ». Les places libres sont jouées par des bots ; un téléphone déconnecté est remplacé tout de suite par un bot et retrouve son caméléon en se reconnectant (jeton gardé par le téléphone).
- **Clavier (tests)** : accueil — Espace rejoindre (ZQSD), J rejoindre (flèches), ← → changer de caméléon, Entrée jouer. En jeu — ZQSD déplacement, Espace saut, E langue, F pouvoir, Maj gauche (maintenir) camouflage ; second joueur : flèches, J saut, K langue, L pouvoir, M camouflage.
- **Mode démo** : `Chameleo.app/Contents/MacOS/Chaméléo -chameleo-demo` — les quatre bots jouent seuls. Options : `-chameleo-palier N`, `-chameleo-captures DOSSIER`, `-chameleo-quitter S`.

## Reconstruire

Tout est généré par code : menu **Chaméléo > Tout reconstruire**, ou :

```bash
unity run unity/Chameleo --editor-version 6000.3.27f1 -- -executeMethod Chameleo.EditorTools.ChameleoSetup.BuildAll
unity test unity/Chameleo --editor-version 6000.3.27f1 --mode PlayMode --output Logs/tests_playmode.xml
```

`BuildAll` : réglages du projet, personnages, scène de la map 2 (décor Blender + paliers + NavMesh des bots + captures `Logs/captures/n2_*`), scène de la map 3 (décor GLB de l'équipe, captures `n3_*`), accueil. `ChameleoSetup.BuildMap3` (« Chaméléo > Reconstruire la map 3 ») ne refait que la map 3 et l'accueil. « Chaméléo > Outils > Cartes des hauteurs » relève le relief réel des salles.

## Architecture (`Assets/Chameleo/Scripts`)

| Dossier | Contenu |
|---|---|
| `Runtime/Core` | `CharacterStats`, `CharacterDefinition`, `CharacterRoster` (ScriptableObjects), valeurs officielles, événements, jauge d'affection |
| `Runtime/Characters` | `ChameleonCharacter` (classe commune), `CharacterMotor` (marche, saut), `CharacterVisual` (modèle, animations, placeholder) |
| `Runtime/Abilities` | langue et camouflage communs ; `PowerAbility` + `ForcePower`, `AnticipationPower`, `ShieldPower`, `RevealPower` |
| `Runtime/Interactions` | plaque, rondin, cristal, levier, porte, accroche, eau et courants, vide, indices, dangers |
| `Runtime/Level`, `Level02`, `Level03`, `Level04` | `LevelDirector`, `PuzzleZone`, `ShelterCrossing` ; paliers de la map 2, de la map 3 et (préparés) de la map 4 |
| `Runtime/Bots` | `BotBrain` : mêmes commandes qu'un humain, réflexes (sauvetage, pouvoirs), ordres du palier, NavMesh |
| `Runtime/Network`, `Session` | serveur HTTP + WebSocket intégré au jeu, quatre places, mode démo |
| `Runtime/UI`, `Audio`, `FX`, `CameraRig` | interface, QR code, sons synthétisés, particules, caméra de groupe |
| `Editor` | construction du projet et des scènes, build Mac |
| `Tests/PlayMode` | 27 tests exécutés dans Unity |

## Personnages

- **Modèles actuels : l'export animé de l'équipe** (`Desktop/Cameleo_Export`, copié dans `SourceArt/Characters/Export_Equipe`) : les quatre caméléons, Caléa comprise, avec 40 animations identiques. Convertis en FBX par Blender (`SourceArt/convert_glb_to_fbx.py`), car le paquet glTFast exige une session Unity Hub active (expirée sur ce poste). Le placeholder de Caléa n'est plus utilisé.
- Clips gardés et renommés pour le jeu : Idle, Walk, Run, Jump (Jump_Loop), Tongue (Attack_Light), Camouflage (Crouch_Idle), Hide (Crouch_Walk), Lift (Pickup), Magic (Interact), LeafShield (Guard), Happy (Emote_Clap), Dance, Crouch (Crawl), Dash (Dodge), Hurt (Hit_Front), Wave (Emote_Wave).
- Les premiers GLB du Bureau (Caléo, Caléon, Caléane, `SourceArt/Characters/*.glb`) sont conservés ; on revient à eux en relançant la conversion sur ces fichiers.
- Remplacer un modèle : `Blender -b --python SourceArt/convert_glb_to_fbx.py -- MODELE.glb Assets/Chameleo/Art/Characters NOM` (caleo, calea, caleon, caleane), puis « Chaméléo > 2. Configurer les personnages ». Aucun code à modifier.

## Valeurs

Marche 4 m/s, saut 1,5 m × 3 m (gravité dérivée 21,3 m/s², impulsion 8 m/s), langue 6 m. Force 1 m / 3 s ; Anticipation 8 m / 5 s / 10 s ; Bouclier 2 m / 1 coup / 4 s / 15 s ; Révéler 10 m / 3 s / 12 s.

## Décisions prises (à valider)

1. Le camouflage ralentit à 60 % de la vitesse.
2. Recharges comptées depuis l'activation ; un pouvoir sans cible ne coûte qu'une courte recharge.
3. Le bouclier absorbe un coup au total pour Caléon et le protégé.
4. Un caméléon emporté n'est jamais éliminé : sans sauvetage, retour au point de contrôle après 30 s (12 s dans le fleuve, 3 s en eau calme).
5. Pas de collision entre caméléons.
6. Nénuphar circulaire : petits nénuphars à un seul caméléon ; les quatre réunis sur le cercle en 15 s font remonter le dernier nénuphar ; toute chute fait recommencer le groupe.
7. Poissons : un saut toutes les 2,8 s par rocher, annoncé par des bulles ; reprise 1 s après le départ du dernier caméléon.
8. Révéler : trois niveaux d'indice (0, 35, 70 s bloqués ou 1 et 3 chutes).
9. Les anciennes mécaniques Blender de la map 2 sont masquées dans Unity, le décor est conservé.

## Map 2

| Salle Blender | Palier | Mise en place |
|---|---|---|
| 1 courants colorés | 1 nénuphars et pont | 4 nénuphars-pièges, pont à x = 9, courant vers l'est, ancien pont brisé fermé par des rochers |
| 1 | 2 rondins | mur à z = 21, deux rondins dans la brèche (Caléo seul), pont sur le courant bleu |
| 2 gouffre | 3 langues | deux accroches dorées à 4,6 m au-dessus des corniches |
| 3 bassin | 4 serpents | trois serpents sur la berge ouest, dont un caché |
| 3 | 5 tyrolienne | plaque (Caléon seul) et anneau à 4,7 m, hauts-fonds traités comme de l'eau |
| 4 grande rivière | 6 nénuphar circulaire | étang dans un cercle de pierres (x = 19) |
| 4 | 7 poissons | 8 rochers montants (écart 2,9 m) |
| 5 Source | final | arc-en-ciel, écran de fin, transition vers la map 3 |

## Map 3 — Les grottes de cristal

Décor : `Cameleo_Export/glb map 3/Niveau3_chameleo.glb` (choisi par l'équipe à la place de `blender/levels/niveau_03.blend`), copié dans `SourceArt/Niveau03` et converti en FBX par `SourceArt/export_environment_fbx.py`. 841 objets, 5 salles (S1 à S4 et SF) le long de +Z ; collisions `MeshCollider` sur les sols, plateformes, parois, piliers, rochers et murs de cristal (400 objets), aucune sur les petits décors. Les énigmes reprennent la fiche « Lumière · Prudence » (`blender/levels/niveau_03_NOTES.md`), adaptées à ce décor :

| Salle GLB | Palier | Mise en place |
|---|---|---|
| S1 | 1 pont de cristal | gouffre de 10 m (z 14 → 24) ; quatre cristaux sur plaques, seul le violet fait apparaître le pont tant qu'il est tenu (Caléane le révèle) ; cristal relais de l'autre côté pour le dernier |
| S1 → S2 | 2 cristal bloquant | amas de cristal dans le couloir (z 49) : seul Caléo le brise |
| S2 | 3 gouffre de la cascade | gouffre de 9,7 m (deux stalactites d'accroche), puis corniche haute de 4 m : traction à la langue sur un anneau |
| S2 | 4 pont effondré | deux gouffres de 14 et 12,8 m : trois stalactites d'accroche chacun |
| S3 | 5 la chose qui vit dans le noir | créature plongeante (ombre au sol, « ! » de Caléa) ; huit niches de cristal : camouflé dans une niche, on est invisible ; le bouclier de Caléon absorbe le coup |
| S4 | 6 pont de pierre | levier-cristal (révélé par Caléane, tiré par Caléo) : le pont remonte de 12 m ; second gouffre par traction : anneau vers le pilier, puis anneau vers la rive sud |
| SF | final fusion de lumière | cœur de cristal et quatre socles de couleur ; arc-en-ciel de la grotte, retour à l'accueil |

Décisions (à valider) : la « chaîne vivante » de la fiche (salle 4) et le lancer de Caléo (salle 2) sont remplacés par des tractions à la langue, plus lisibles avec ce décor ; le pont de cristal porte tous les caméléons (la fiche le réserve aux violets) ; la traction monte d'abord sous l'anneau puis passe le rebord (hissage), pour toutes les maps.

## Validation

**27 tests PlayMode sur 27 réussis** (dernier passage complet, 27 novembre 2026), exécutés dans Unity (`Logs/tests_playmode.xml`) : base commune (mesures de vitesse, de saut et de portée), quatre pouvoirs, chaque mécanique de la map 2, les sept paliers et la finale joués par quatre bots dans la vraie scène, connexion WebSocket (deux téléphones simulés, refus d'un même personnage, déconnexion, reconnexion). Le serveur de l'application construite a aussi été vérifié avec un client WebSocket Node.js sur le Mac.

**Non testé** : vrais téléphones (iPhone, Android) sur un réseau Wi-Fi, ressenti tactile, parties complètes avec quatre humains, performances sur une autre machine que ce Mac (Apple M3).

## Reste à faire

- Modèle définitif de Caléa ; animations de Caléon.
- Accessoires de gameplay (pont, rondins, serpents, poissons, pontons) en primitives stylisées, à remplacer par des modèles.
- Map 4 (La Canopée) : composants préparés dans `Runtime/Level04` et partagés (`DivingPredator`, `WinchBridge`, `ShelterCrossing`) (branche pliable par Caléo, catapulte, rafales, rapace, treuil du pont, paliers et ordres des bots), d'après les repères relevés par « Chaméléo > Outils > Repères de la map 4 ». Scène non construite : prochaine étape après la map 3.

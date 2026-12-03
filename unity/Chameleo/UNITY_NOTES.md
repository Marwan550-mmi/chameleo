# Chaméléo — projet Unity (maps 1, 2, 3 et 4)

Unity **6.3 LTS (6000.3.27f1)**, URP. Projet : `unity/Chameleo`. Date : 27 novembre 2026.

## Jouer

- **Application Mac** : `~/Desktop/Chameleo_Jeu/Chameleo.app` (versions précédentes gardées dans `Chameleo_Jeu/Sauvegarde_version_*`). Fabriquée par (« Chaméléo > 6. Construire le jeu (Mac) », dossier `Builds/Mac` ou `CHAMELEO_BUILD_DIR`). Cmd + Q pour quitter.
- **Dans Unity** : ouvrir `Assets/Chameleo/Scenes/Accueil.unity`, Play. Les scènes `Niveau02_ChutesEmeraude` et `Niveau03_GrottesCristal` peuvent aussi être lancées seules (clavier = Caléo, trois bots). La fin de la map 2 enchaîne sur la map 3 ; la fin de la map 3 revient à l'accueil.
- **Choix de la map** (accueil) : ↑ ↓ ou touches 2 / 3 / 4 sur la télévision, ◀ ▶ dans le salon d'un téléphone. La map 2 enchaîne sur la 3, la 3 sur la 4, la 4 revient à l'accueil.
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

## État au 1er décembre 2026 (mission de finalisation)

Statuts : VALIDÉ = testé et fonctionnel ; À AMÉLIORER = fonctionne mais perfectible ; NON VALIDÉ = échec constaté ; NON TESTÉ = pas vérifié.

| Élément | Statut | Preuve |
|---|---|---|
| Map 2 jouée depuis le début par 4 bots | VALIDÉ | `AuditGameplayTests` : 8/8 paliers en 153 à 167 s de jeu, plusieurs passages |
| Map 3 jouée depuis le début | VALIDÉ | 7/7 en 97 à 100 s, cinq passages identiques |
| Map 4 jouée depuis le début | VALIDÉ | 5/5 en 121 à 128 s ; paliers 1 à 4 et finale testés séparément |
| Menu des maps 2, 3, 4 | VALIDÉ | test `Menu_propose_les_trois_maps_dans_l_ordre` + capture de l'application |
| Manettes (protocole) | VALIDÉ | `Tools/test_manette.mjs` contre l'application : 7/7 (page, salon, choix, ◀ ▶, lancement, état) |
| Pieds qui glissent | VALIDÉ | 0 à 1 % du temps de mouvement (86 à 100 % avant) |
| Bots qui attendent un humain | VALIDÉ | distance max 10 à 12 m (22 m avant), « Par ici ! » |
| Caméra de la map 4 | À AMÉLIORER | arbres géants estompés précisément ; groupe parfois hors cadre pendant la catapulte |
| Graphismes | À AMÉLIORER | MSAA ×4, ombres 4096, étalonnage par map, particules d'ambiance ; pas de nouvelles textures |
| Vrais téléphones, parties à plusieurs humains | NON TESTÉ | aucun appareil ni joueur disponible pendant la mission |

Corrections principales : animations calées sur la vitesse réelle (foulées mesurées dans les modèles), inertie (24 m/s² d'accélération, 30 de freinage), élan, réception, attente vivante ; bots : cohésion avec les humains, espacement, sauts autonomes ≤ 2,9 m, approche précise, progression mesurée vers le but avec retour au point de contrôle après 12 s sans chemin ; sauvetage déposé sur un point relié au NavMesh ; map 2 : sortie du pont du palier 2 ; map 3 : raccords des sols (rampe) ; map 4 : sauts entre feuilles ≤ 2,3 m, passerelle de la branche, accalmies de 9,5 s, points d'objectif recalés sur le NavMesh, abris, places de la finale atteignables ; couche « Estompage » (arbres géants) exclue des collisions et des rayons de jeu ; salon des téléphones renvoyé à chaque changement de map.

## Interface (refonte de décembre 2026)

Architecture (`Runtime/UI`) : `GameText` (tous les textes joueurs : objectifs courts des paliers, réussites variées, encouragements, états lisibles, répliques), `ObjectiveTracker` (un seul objectif actif, identité « scène/palier », jamais réaffiché, fête unique et seulement pour le palier réellement en cours, silence pour les paliers sautés), `NotificationCenter` (catégories info / réussite / alerte / échec / réplique, anti-doublon par clé), `UITheme` (palette bleu nuit + or, cartes à ombre et liseré, icônes dessinées en code), `UIPop` et `UIBurst` (animations), `HUD`, `VictoryScreen`, `PauseMenu` (Échap ou P), `WorldBubble` (une bulle par objet, style par catégorie), `TitleScreen` + `MenuCharacter` (sélection : caméléons 3D animés, projecteur, joie à la sélection, cartes nom / rôle / pouvoir / caractéristiques / joueur). `GameSession.Assign` refuse un caméléon déjà tenu par un autre joueur actif. Manette du téléphone (`controller.html`) redessinée.

Tests (`InterfaceTests`) : les trois maps jouées en entier sans objectif en double ni objectif périmé, une fête par palier, une victoire ; reprise de palier sans objectif éclair ni fête ; messages et bulles sans doublon ; sélection synchronisée et sans double attribution. Protocole de la manette : `Tools/test_manette.mjs` (7/7 sur l'application du Bureau).

## Refonte professionnelle de l'interface (décembre 2026)

### Direction artistique et système de design (`Runtime/UI/UITheme.cs`)
« Jungle du soir » : fonds vert profond (`Jungle`, `JungleDeep`), surfaces crème (`Cream`) avec encre sombre (`Ink`),
soleil (`Sun`) pour l'action principale et la progression, couleurs des quatre caméléons comme accents (orange Caléo,
bleu Caléa, vert Caléon, violet Caléane). États : `Success`, `Alert`, `Danger`, `Info`. Typographie par rôles (`TextRole` :
Hero 150, Display 72, Title 48, Heading 36, Body 28, Label 24, Caption 20), espacements, rayons, ombre douce, durées
d'animation (Fast 0,14 s, Base 0,24 s, Slow 0,42 s), marge de sécurité télévision 64 px. Tous les écrans passent par
`UIFactory` (UIKit.cs), `UIButton`, `UISprites` (formes dessinées en code), `UIMotion` (animations), `UIIcon` (icônes).

### Bibliothèques étudiées
| Bibliothèque | Décision | Raison |
|---|---|---|
| TextMeshPro (inclus dans com.unity.ugui 2.0, Unity 6) | **Installée** (ressources essentielles importées, `Assets/TextMesh Pro`) | Texte net à toutes les tailles sur télévision, ombres et contours, kerning |
| UGUI | Conservée | Toute l'interface est construite en code ; les bulles suivent la 3D |
| UI Toolkit | Non retenue | Réécriture complète sans gain mesurable ; pas de bulles liées à la 3D |
| DOTween / PrimeTween | Non installées | Besoin couvert par `UIMotion` (≈ 200 lignes, interruptible, temps réel, mode réduit) sans registre de paquets supplémentaire |
| Feel (More Mountains) | Non installée | Payante, inutile ici |
| Cinemachine | Non installée | Les mouvements de caméra du menu et de la victoire sont simples (parallaxe, rapprochement) |
| Post-traitement URP (profondeur de champ) | Utilisé (déjà présent) | Flou du décor derrière la pause et le choix du monde (`UIBlur`) |
| Sons d'interface | Synthétisés (`Audio.cs`, `Sfx.Ui*`) | Originaux, aucune licence ; volumes réglables (`UISettings`) |

### Ressources graphiques (provenance et licences, dossier `Assets/Chameleo/Fonts`)
- **Fredoka** (titres, boutons) et **Nunito** (textes) : Google Fonts, dépôt officiel `github.com/google/fonts`, licence SIL Open Font
  License 1.1 (`LICENCE_Fredoka_OFL.txt`, `LICENCE_Nunito_OFL.txt`). Instances statiques et sous-ensemble latin générés par
  `Tools/polices.py` (fontTools).
- **Icônes Phosphor (Fill)** : `@phosphor-icons/web` 2.1.2 (jsDelivr), licence MIT (`LICENCE_Phosphor_MIT.txt`). Sous-ensemble des
  87 icônes du jeu (`Tools/icones.txt` → `ChameleoIcones.ttf`, codes dans `UIIcon.cs`). Les mêmes icônes servent au téléphone.
- **Portraits** des caméléons : rendus des modèles 3D du jeu (`UIAssetsBuilder.RenderPortraits`).
- **Vignettes des mondes** : images réelles des maps tirées des rushes du tournage (`Resources/Chameleo/Mondes`).

### Écrans
- Accueil → Choix du monde → Équipe (choix des caméléons et salon) → partie (`TitleScreen`, `MenuScreens.cs`).
- HUD en 4 zones (objectif unique, progression, équipe, notifications) ; pause (reprendre, recommencer, paramètres, accueil) ;
  victoire mise en scène ; paramètres (volumes, animations réduites, aussi par `-chameleo-animations-reduites`).
- Répliques des caméléons : `DialogueDirector` (rares, personnalité, anti-répétition, délais).
- Téléphone : `Resources/Chameleo/controller.html` (portrait d'abord, mêmes couleurs/polices/icônes que la télévision, « prêt »,
  vibrations). Après modification des polices, portraits ou vignettes : `python3 Tools/integrer_manette.py`.

### Régénérer les ressources
```
unity run . -- -executeMethod Chameleo.EditorTools.UIAssetsBuilder.BuildAll   # polices TMP, portraits
python3 Tools/integrer_manette.py                                           # page du téléphone
```
Captures de contrôle : `-chameleo-visite DOSSIER` (menus), `-chameleo-pause-a S` (pause), `CHAMELEO_PERF` dans le journal.

### Validation de la refonte (1er décembre 2026)
| Vérification | Où | Résultat |
|---|---|---|
| 55 tests (interface, maps 2-3-4 jouées en entier, pouvoirs, mécaniques, manettes) | Unity, PlayMode | **55 / 55** |
| Maps 2, 3 et 4 terminées par les bots, une réussite par palier, victoire | Application du Bureau | 162 s, 110 s, 156 s ; 0 erreur |
| Protocole des téléphones (conflit, reconnexion, « prêt » et départ automatique) | Application, 2 téléphones simulés | 11 / 11 |
| Page du téléphone à 360×740, 390×844, 430×932, 844×390, 667×375 | Chrome, serveur simulé | Vérifiée visuellement |
| Performance (images/s moyennes, canevas, animations d'interface) | Application | 171 à 310 images/s, 3-4 canevas, ≤ 18 animations |
| Vrais téléphones, vrais joueurs | — | Non testé |

## Intégration des maps 1 et 3 (décembre 2026)

### Fichiers choisis
- **Map 1 « La grande forêt »** : `Documents/Chaméléo/niveau_01.blend` (greybox de l'équipe détaillée).
- **Map 3 « Les grottes de cristal »** : `Documents/Chaméléo/niveau_03.blend`. Le dossier ne contient que quatre maps (`niveau_01` à
  `niveau_04`) ; les maps 2 et 4 sont déjà en jeu et l'ancienne map 3 Unity venait d'un autre fichier (`Cameleo_Export/glb map 3`).
  `niveau_03.blend` est donc la seule map déjà réalisée qui pouvait la remplacer ; elle suit la fiche « Lumière · Prudence » prévue pour la
  map 3. L'ancienne map 3 (`Niveau03_GrottesCristal`, `Niveau03Builder`) reste dans le projet et ses tests, hors de la campagne.
- Copies de travail : `blender/levels/niveau_01_reprise.blend`, `niveau_03_reprise.blend` (étapes dans `blender/levels/etapes/`).

### Chaîne
Blender (reprise `04_reprise.py`, finitions et export `03_finitions.py` avec `EXPORT_DIR`/`EXPORT_PREFIX`, simulation `qa/run_sim.py`)
→ `blender/exports/niveau_0X_reprise/` → `Assets/Chameleo/Art/Niveau01_Foret`, `Art/Niveau03_Lumiere` → `Niveau01Builder`,
`Niveau03LumiereBuilder` (menu « Chaméléo > Reconstruire les maps 1 et 3 (reprises) », ou `ChameleoSetup.BuildNewMaps`).

| Map | Scène | Paliers |
|---|---|---|
| 1 — La grande forêt | `Niveau01_GrandeForet` | pierres de couleur (Caléo stabilise l'orange) · branche, levier et pont-levis · esprit de la forêt et buissons de camouflage · trois leviers (Caléo se hisse à la langue, Caléane révèle le bon) · cœur de la forêt |
| 3 — Les grottes de cristal | `Niveau03_GrottesLumiere` | pont de cristal · cristal bloquant · stalactites et corniche · sentier obscur · la chose du noir · pont vivant · fusion de lumière |

Campagne : `MapCatalog` (1 → 2 → 3 → 4 → accueil), `LevelDirector.NextScene`. Application : `ChameleoSetup.CampaignScenes`.

### Seule Caléa guide
`CaleaGuide` (une seule voix, file, délais, pas de répétition, notions comprises), `CaleaTutor` (accueil, premières explications au
moment où le palier en a besoin, indication du palier, rappel après deux chutes, redite seulement si l'on reste bloqué),
`CaleaGuidePanel` (zone 5 du HUD : portrait et prénom de Caléa en bleu ; alerte = liseré orange et triangle, distincte du « ! » de son
pouvoir). L'objectif du palier porte son portrait. Redirigés vers Caléa : indices de palier (`HintFor`, téléphone compris), « trop lourd »,
plaques réservées, cristal éteint, levier sans effet, plongeons, rafales, tyrolienne, courant, « par ici » des bots, légendes révélées.
Les autres caméléons gardent leurs répliques de personnalité, sans consigne.

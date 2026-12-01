# Bande-annonce Chaméléo

- `Chameleo_BandeAnnonce.mp4` : version finale, 1920 × 1080, 30 i/s, 83 s, H.264 + AAC.
- `Chameleo_BandeAnnonce_sans_texte.mp4` : même montage sans aucun titre (pour adaptations).
- `Chameleo_BandeAnnonce.blend` / `_sans_texte.blend` : projets de montage modifiables (Blender, éditeur vidéo VSE). Les titres sont des bandes de texte (canaux 9 à 11), la musique est sur le canal 13.

## Storyboard (minutage réel du montage)

| Temps | Séquence | Plans (tous filmés dans le vrai jeu Unity) |
|---|---|---|
| 0 – 9 s | Intro | grottes de cristal puis chutes d'émeraude vues du ciel, « Quatre caméléons… quatre mondes à explorer », carte du titre |
| 9 – 22 s | Personnages | Caléo brise un cristal (Force), Caléa signale un serpent et une dalle fragile (« ! »), bulle de Caléon, Caléane fait briller l'indice ; les quatre réunis |
| 22 – 28 s | Map 1 — La grande forêt | vue aérienne, exploration à quatre |
| 28 – 46 s | Map 2 — Les chutes d'émeraude | vue aérienne, nénuphar noir + sauvetage à la langue, rondins de Caléo, balancement aux langues, **le serpent repère Caléa** puis **traversée camouflée**, tyrolienne de Caléon, poissons et rochers |
| 46 – 57 s | Map 3 — Les grottes de cristal | pont de cristal tenu, cristal brisé par Caléo, balancement au-dessus du gouffre, la chose qui vit dans le noir, pont de pierre remonté |
| 57 – 62 s | Map 4 — La canopée | vue aérienne, exploration à quatre |
| 62 – 72 s | Télévision + smartphones | vue réelle du jeu (interface comprise) sur la télé, et la vraie manette web de chaque caméléon ; les appuis (langue, saut, joystick) suivent les actions réelles des personnages à l'écran (`rushes/tv_langues/etats.csv`) |
| 72 – 83 s | Final | arc-en-ciel de la map 2, fusion de lumière de la map 3, titre et « Jouez ensemble, chacun avec son smartphone. » |

## Sources et refaire la vidéo

1. Tournage : `unity/Chameleo` → « Chaméléo > Tournage > Construire les scènes de tournage » puis « … l'application de tournage », puis
   `Builds/Tournage/Chameleo_Tournage.app/Contents/MacOS/Chaméléo -chameleo-tournage Trailer/rushes [-chameleo-plans nom1,nom2]`.
   Les plans sont décrits dans `Assets/Chameleo/Scripts/Runtime/Trailer/TrailerShots.cs` (caméra, moment de départ, action).
2. Musique originale (composée par code, libre de droits) : `Blender -b --python sources/musique.py` → `sources/bande_son.wav`.
3. Manettes : `sources/manettes/manette_maquette.html` (la vraie page `controller.html` alimentée par de faux messages) capturée par Chrome sans interface.
4. Montage et rendu : `Blender -b --python sources/montage.py -- rendu` (ajouter `sans-texte` pour la version sans titres).

## Limites (à connaître)

- Maps 1 et 4 : leurs décors réels (exports Blender) sont montés dans Unity uniquement pour le tournage ; leur gameplay n'est pas encore programmé dans Unity, la bande-annonce ne les montre donc qu'en exploration.
- Séquence télé : composition graphique (télévision et quatre manettes réelles côte à côte) ; il n'y a pas de prise de vue réelle de joueurs.
- Logo : aucun logo officiel n'existait, le titre est composé en Arial Rounded.
- La vidéo de référence (Fable – Gameplay Teaser) n'a pas pu être visionnée (navigateur non connecté) : le rythme s'inspire des codes de ce type de teaser, sans copie.

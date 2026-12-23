# Chameleo AR : état, plan, limites

## État réel

| Élément | Preuve |
|---|---|
| Règles, 4 pouvoirs, 5 modes, sécurité, pause | 19 tests automatiques, dont des parties complètes à 8 |
| Réseau : 2 et 8 clients, coupure et retour | 2 tests avec de vraies connexions |
| Client Unity contre le vrai serveur : écrans, langue, dégâts, pouvoirs, pause, Prisme à travers un mur | 3 tests joués dans une pièce factice, captures relues |
| Application Android | APK construit (57 Mo), signature valide, base du repère présente ; **jamais installé** |
| **Caméra, ARCore, repère, occlusion, latence Wi-Fi, prise en main, chauffe** | **jamais essayés sur un téléphone** |
| iPhone | code prévu, jamais compilé |

## Premier essai à deux téléphones (30 min)

À faire dans l'ordre ; noter le chiffre, pas l'impression.

| # | Vérifier | Attendu | Si ce n'est pas le cas |
|---|---|---|---|
| 1 | « Serveur trouvé » s'affiche seul | < 5 s | certains Wi-Fi (école, partage de connexion) isolent les appareils : essayer un autre réseau, puis l'adresse à la main |
| 2 | Alignement sur le repère | < 5 s | vérifier la taille imprimée (20 cm), la lumière, les reflets |
| 3 | A se tient à 3 m de B : écart entre le caméléon et la personne | < 20 cm | recommencer le scan plus près |
| 4 | Même mesure après 5 min de jeu | < 35 cm | « Recaler le repère » ; envisager un second repère |
| 5 | Toucher à 3 m, 10 tirs centrés | ≥ 8 touches | élargir `bodyRadius` |
| 6 | Se cacher derrière un vrai mur | invisible et intouchable | un mur blanc uni est mal détecté : y coller une affiche |
| 7 | Latence affichée | < 60 ms | réseau 5 GHz |
| 8 | 10 min de jeu | ≥ 30 images/s, téléphone tenable | baisser l'anticrénelage, puis la résolution |

## Plan

| Étape | Contenu | Terminé quand |
|---|---|---|
| A. 1 contre 1 réel | essai ci-dessus, corrections | deux personnes finissent un duel sans aide |
| B. Duel plaisant | équilibrage sur 20 parties, sons et vibrations, tutoriel de 30 s | manches de 30 à 60 s, aucun pouvoir au-dessus de 55 % de victoires |
| C. 2 contre 2 | 4 téléphones, indicateur d'équipier, tests de drift croisé | 5 parties sans pause subie |
| D. 4 contre 4 | espace ≥ 6 × 6 m, second repère, transport UDP ou WebRTC si nécessaire | 8 téléphones à 15 états/s |
| E. iPhone | un Mac avec Xcode, module iOS, un compte Apple | un iPhone et un Android dans la même partie |
| F. Hors du même Wi-Fi | serveur hébergé en `wss://` | partie en 4G sous 100 ms |
| G. Finition | animations de visée, traces de langue, records, choix de la langue du jeu | |

Le 2 contre 2 et le 4 contre 4 sont déjà codés et testés avec des robots : ce qui reste est physique (place, dérive, réseau), pas logiciel.

## Impossible ou risqué

| Demande | Verdict | Ce qui est fait à la place |
|---|---|---|
| Ralentir ou attirer un adversaire | **impossible** : c'est une personne réelle | on ralentit ses recharges et ses langues, on l'entrave |
| Même repère sans rien scanner | **impossible** entre Android et iPhone | image commune |
| Détecter les zones dangereuses (escalier, vitre, objet bas) | **risqué** : les vitres et objets fins ne sont pas vus | obstacles relevés comptés, zone limitée, attaques coupées en courant. Ne remplace pas un adulte attentif |
| Occlusion parfaite | **risqué** : bords flous, absente sur certains Android | carte de profondeur et murs relevés |
| Murs unis, sols brillants, pénombre | **risqué** : suivi et plans médiocres | conseils à l'écran, pause |
| 8 joueurs dans un salon | **risqué** physiquement avant de l'être techniquement | 1 m minimum entre joueurs ; prévoir 6 × 6 m |
| Meubles déplacés, personnes comme abris | non géré : l'arène est relevée une fois | bouton « Arène » pour refaire le relevé dans le salon |
| Empêcher toute triche | **impossible** : le téléphone déclare sa position | le serveur décide de tout le reste |
| Séance longue | chauffe et batterie | manches courtes |

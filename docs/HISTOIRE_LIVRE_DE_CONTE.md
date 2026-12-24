# Chaméléo — Livre de conte d'introduction (texte, narration, voix off)

Le livre s'ouvre **une seule fois**, avant la première map de la campagne (clé PlayerPrefs `chameleo.histoire.vue`). Il peut être passé en deux appuis (Pouvoir / Échap / B). Il ne se rejoue pas aux maps suivantes.

> Depuis le 24/12/2026, ce livre est remplacé par la vidéo `intro.mp4` (`IntroVideo`), avec d'autres règles : voir « L'histoire : à chaque ouverture du jeu, page par page » dans `AMELIORATIONS_CONTINUES.md`.

Code : `unity/Chameleo/Assets/Chameleo/Scripts/Runtime/UI/StoryBook.cs` (écran), `UI/StoryText.cs` (texte), `Audio/StoryMusic.cs` (berceuse de boîte à musique générée par le code).

## État de la voix off

**Aucune voix n'a été enregistrée ni générée.** Aucune clé ElevenLabs n'était disponible sur la machine de développement le 16/12/2026. Le livre fonctionne donc sans voix : le texte s'écrit à l'écran (sous-titres) et chaque page reste le temps de la lire.

Dès qu'un fichier de voix est déposé à l'emplacement prévu, il est lu automatiquement. Il règle alors la durée de la page et la vitesse d'écriture du texte. La musique baisse pendant que la voix parle.

### Emplacements des fichiers

Dossier : `unity/Chameleo/Assets/Chameleo/Resources/Chameleo/Histoire/`

| Page | Fichier attendu | Illustration à l'écran |
|---|---|---|
| 0 | `voix_01_couverture` | couverture de cuir, titre doré, quatre gemmes |
| 1 | `voix_02_source` | la grande forêt, lent travelling |
| 2 | `voix_03_nuit` | la Source brille puis s'éteint, quatre éclats de couleur s'envolent |
| 3 | `voix_04_quatre` | les quatre portraits apparaissent un à un |
| 4 | `voix_05_caleo` | portrait de Caléo ; un poing brise un cristal |
| 5 | `voix_06_calea` | portrait de Caléa ; une onde révèle un danger caché derrière un buisson |
| 6 | `voix_07_caleon` | portrait de Caléon ; un dôme renvoie un tir |
| 7 | `voix_08_caleane` | portrait de Caléane ; un rayon fait apparaître des empreintes cachées |
| 8 | `voix_09_ensemble` | les quatre portraits tournent ensemble, l'anneau du lien se remplit |
| 9 | `voix_10_route` | la canopée, quatre lueurs se mettent en route |

Format conseillé : **OGG Vorbis ou MP3, mono, 44,1 kHz**, sans silence au début, 0,3 s de silence à la fin. Dans Unity : *Load Type* = Compressed In Memory, *Preload Audio Data* coché.

## Direction de la narration

- **Voix** : une seule conteuse ou un seul conteur, chaleureux, posé, complice avec les enfants. Ni grave ni dramatique. On raconte une histoire au coin du feu.
- **Rythme** : lent, environ 130 mots par minute. Respecter les pauses notées `[pause courte]` (0,4 s) et `[pause]` (0,8 s).
- **Prénoms** : bien détacher **Caléo / Caléa / Caléon / Caléane**. Ils se ressemblent, c'est la fin du prénom qui compte : Ca-lé-**o**, Ca-lé-**a**, Ca-lé-**on**, Ca-lé-**ane**.
- **Pas d'effets** dans la voix (pas d'écho, pas de musique) : la musique est jouée par le jeu.

### Réglages ElevenLabs suggérés

Ces réglages sont à valider à l'écoute.
- Modèle : Multilingual v2 (français).
- *Stability* 0,55, *Similarity* 0,75, *Style* 0,2, *Speaker boost* activé.
- Générer **une page par fichier** : c'est plus simple à retoucher.

## Texte et intentions, page par page

Le texte affiché à l'écran est identique au texte lu, mot pour mot (`StoryText.cs`).

**0 — Couverture** (`voix_01_couverture`)
> Chaméléo… [pause] Le livre des quatre couleurs.

*Intention : murmure d'ouverture, comme on ouvre un vieux livre.*

**1 — La Source** (`voix_02_source`)
> Il était une fois une forêt où tout brillait : [pause courte] les feuilles, les cascades, les cristaux. [pause] Toutes ces couleurs venaient d'une seule lumière : [pause courte] la Source.

*Intention : émerveillement, sourire dans la voix. Appuyer « la Source ».*

**2 — La nuit** (`voix_03_nuit`)
> Une nuit, [pause courte] la Source s'est éteinte. [pause] Ses couleurs se sont brisées en éclats et se sont cachées très loin : [pause courte] dans la forêt, les chutes, les grottes et la canopée.

*Intention : la voix baisse d'un ton, sans faire peur. L'énumération finale annonce les quatre mondes du jeu : la détacher.*

**3 — Les quatre** (`voix_04_quatre`)
> Il ne restait que quatre petites lueurs, gardées par quatre jeunes caméléons. [pause] Chacun porte une couleur. [pause courte] Aucun ne peut rallumer la Source tout seul.

*Intention : espoir. « tout seul » est la clé de l'histoire : ralentir.*

**4 — Caléo** (`voix_05_caleo`)
> Caléo, le Protecteur. [pause] Sa Force brise les cristaux et pousse ce qui bloque le chemin. [pause courte] Mais il fonce sans voir les pièges…

*Intention : énergie, un brin de malice sur « il fonce ».*

**5 — Caléa** (`voix_06_calea`)
> Caléa, la Vigilante. [pause] Elle sent les dangers cachés et les montre à toute l'équipe. [pause courte] Mais elle ne peut rien soulever.

*Intention : voix attentive, presque chuchotée sur « dangers cachés ».*

**6 — Caléon** (`voix_07_caleon`)
> Caléon, le Gardien. [pause] Son dôme de lumière protège toute l'équipe… [pause courte] à condition de rester près de lui.

*Intention : douceur, tendresse. « rester près de lui » est une consigne de jeu : la dire clairement.*

**7 — Caléane** (`voix_08_caleane`)
> Caléane, la Rêveuse. [pause] Elle fait briller ce qui est caché : [pause courte] un indice, un passage, la bonne couleur. [pause courte] Mais elle a besoin des autres pour l'atteindre.

*Intention : rêveuse, légère, un peu mystérieuse.*

**8 — Ensemble** (`voix_09_ensemble`)
> Chaque épreuve demande un pouvoir différent. [pause courte] Quand l'un est bloqué, un autre a la solution. [pause] Et plus ils s'entraident, plus leur lien grandit.

*Intention : c'est la règle du jeu. Ton chaleureux et assuré.*

**9 — En route** (`voix_10_route`)
> Si leur lien devient assez fort, peut-être rallumeront-ils la Source… [pause] Mais quelque part, dans l'ombre, quelque chose dort [pause courte] et rêve d'un monde sans couleurs. [pause] En route !

*Intention : mystère sur « quelque chose dort ». C'est Venon, qui s'éveille après la fusion à la fin de la map 4 : ne pas le nommer. Puis « En route ! » franc et joyeux.*

## Pourquoi cette histoire

- **Un enjeu commun**, et non quatre biographies : rallumer la Source, que personne ne peut rallumer seul.
- **La complémentarité** est dite par les « mais » : Caléo fonce sans voir les pièges, et Caléa les voit. Caléa ne peut rien soulever, et Caléo peut. Le dôme de Caléon oblige à rester groupés. Caléane trouve ce qui est caché, et les autres l'atteignent.
- **Le lien** (la jauge d'attachement du HUD) est annoncé page 8. La **fusion** des quatre en caméléon arc-en-ciel et **Venon** restent des surprises de la fin.

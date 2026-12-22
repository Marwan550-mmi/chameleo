using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Moments où un caméléon peut prendre la parole (répliques rares, choisies selon sa personnalité).</summary>
    public enum DialogueMoment { Discovery, Danger, Help, Success, Failure, Encourage, Thanks, ComeHere }

    /// <summary>
    /// Bibliothèque centrale des textes affichés aux joueurs. Règle : une phrase courte, lisible de loin ; l'image et l'animation
    /// font comprendre le reste. Objectifs des paliers, réussites, encouragements, états, pouvoirs, mondes et répliques :
    /// modifier un texte se fait ici, jamais dans le code de gameplay.
    /// </summary>
    public static class GameText
    {
        public readonly struct Step
        {
            public readonly string title, instruction, cheer;
            public Step(string title, string instruction, string cheer) { this.title = title; this.instruction = instruction; this.cheer = cheer; }
        }

        // ------------------------------------------------------------------ paliers : nom, objectif (une phrase), réussite propre au palier
        static readonly Dictionary<string, Step[]> steps = new Dictionary<string, Step[]>
        {
            ["Niveau01_GrandeForet"] = new[]
            {
                new Step("Les pierres du ruisseau", "Traversez le ruisseau sur les pierres intactes !", "Le ruisseau est franchi !"),
                new Step("La porte de ronces", "Trouvez le mécanisme caché qui ouvre la porte de ronces !", "La porte de ronces s'est ouverte !"),
                new Step("La branche", "Balancez-vous à la branche, puis tirez le levier !", "Le pont-levis est baissé !"),
                new Step("L'esprit de la forêt", "Camouflez-vous dans les buissons quand l'esprit plonge !", "L'esprit ne vous a pas vus !"),
                new Step("Le gué invisible", "Faites surgir le gué, puis évitez les pierres fragiles !", "Le gué est franchi !"),
                new Step("Les trois leviers", "Un seul levier baisse le pont : trouvez le bon !", "Le ravin est franchi !"),
                new Step("Le réveil du gardien", "Retenez les signes du gardien, puis marchez sur les pierres !", "Le gardien s'est apaisé !"),
                new Step("Le cœur de la forêt", "Chacun sur le socle de sa couleur !", ""),
            },
            ["Niveau02_ChutesEmeraude"] = new[]
            {
                new Step("Le pont englouti", "Trouvez le pont qui dort sous l'eau !", "Le pont est remonté !"),
                new Step("La cascade du pont", "Caléo, pousse les rondins !", "La cascade n'a mouillé personne !"),
                new Step("La rivière des langues", "Balancez-vous jusqu'à l'autre rive !", "Quelle voltige !"),
                new Step("Les serpents", "Passez camouflés et trouvez le serpent caché !", "Les serpents n'ont rien vu !"),
                new Step("La tyrolienne", "Trouvez l'anneau, puis glissez sur la langue de Caléon !", "Tout le monde a traversé !"),
                new Step("Le lotus des quatre pouvoirs", "Réunissez-vous sur le lotus, puis suivez ses couleurs !", "Quatre pouvoirs, une seule équipe !"),
                new Step("Le fleuve aux poissons", "De rocher en rocher, serrés sous le dôme !", "Les poissons n'ont rien pu faire !"),
                new Step("La Source des couleurs", "Rejoignez la Source tous les quatre !", ""),
            },
            ["Niveau03_GrottesCristal"] = new[]
            {
                new Step("Le pont de cristal", "Tenez le cristal, le pont apparaît !", "Le pont de cristal a tenu bon !"),
                new Step("Le cristal bloquant", "Caléo, brise le cristal !", "Le passage est libre !"),
                new Step("Le gouffre de la cascade", "Balancez-vous au-dessus du gouffre !", "Vous avez franchi le gouffre !"),
                new Step("Le pont effondré", "Passez de stalactite en stalactite !", "Plus aucun gouffre ne vous arrête !"),
                new Step("La chose du noir", "Cachez-vous quand l'ombre surgit !", "La chose du noir vous a perdus de vue !"),
                new Step("Le pont de pierre", "Trouvez le levier de cristal !", "Le pont de pierre est remonté !"),
                new Step("Fusion de lumière", "Chacun sur le socle de sa couleur !", ""),
            },
            ["Niveau03_GrottesLumiere"] = new[]
            {
                new Step("Le pont de cristal", "Tenez le cristal violet : le pont apparaît !", "Le pont de cristal a tenu bon !"),
                new Step("Le cristal bloquant", "Caléo, brise le cristal !", "Le passage est libre !"),
                new Step("Les stalactites", "Hissez-vous à la langue : Caléane révèle le dernier anneau !", "Le gouffre est franchi !"),
                new Step("Le sentier obscur", "Suivez les cristaux-guides, sans tomber !", "Le sentier est derrière vous !"),
                new Step("La chose du noir", "Cachez-vous dans les niches ou sous le dôme de Caléon !", "La chose du noir vous a perdus de vue !"),
                new Step("Le pont vivant", "Trouvez le levier de cristal : Caléo le tire !", "Le pont de pierre est remonté !"),
                new Step("Fusion de lumière", "Chacun sur le socle de sa couleur !", ""),
            },
            ["Niveau04_Canopee"] = new[]
            {
                new Step(Map4LeavesTitle, "Sautez de feuille verte en feuille verte : les fanées cèdent !", "Les feuilles ont tenu bon !"),
                new Step("De cime en cime", "Grimpez sur la catapulte !", "Quel envol !"),
                new Step("Le rôdeur des nuages", "Courez d'abri en abri !", "Le rapace est reparti bredouille !"),
                new Step("Le pont dans le vent", "Traversez pendant l'accalmie !", "Vous avez dompté le vent !"),
                new Step("Les couleurs de la canopée", "Réunissez-vous sur la souche !", ""),
            },
        };

        // ------------------------------------------------------------------ mondes
        public readonly struct World
        {
            public readonly string name, description, icon;
            public World(string name, string description, string icon) { this.name = name; this.description = description; this.icon = icon; }
        }

        static readonly Dictionary<string, World> worlds = new Dictionary<string, World>
        {
            ["Niveau01_GrandeForet"] = new World("La grande forêt", "Pierres piégées, branches et un esprit invisible.", UIIcon.TreeEvergreen),
            ["Niveau02_ChutesEmeraude"] = new World("Les chutes d'émeraude", "Rivières colorées, nénuphars et serpents.", UIIcon.Waves),
            ["Niveau03_GrottesCristal"] = new World("Les grottes de cristal", "Cristaux, gouffres et une ombre qui rôde.", UIIcon.Diamond),
            ["Niveau03_GrottesLumiere"] = new World("Les grottes de cristal", "Dans le noir, les cristaux montrent le chemin.", UIIcon.Diamond),
            ["Niveau04_Canopee"] = new World("La canopée", "De cime en cime, au-dessus des nuages.", UIIcon.Tree),
            ["Salle_Temoin"] = new World("La clairière du gardien", "Un pont fragile, un serpent, une porte scellée.", UIIcon.Tree),
        };

        static readonly Dictionary<string, string> victoryLines = new Dictionary<string, string>
        {
            ["Niveau01_GrandeForet"] = "Les couleurs de la forêt se rallument !",
            ["Niveau02_ChutesEmeraude"] = "L'arc-en-ciel est de retour !",
            ["Niveau03_GrottesCristal"] = "Le cœur de cristal brille à nouveau !",
            ["Niveau03_GrottesLumiere"] = "Tous les cristaux de la grotte se rallument !",
            ["Niveau04_Canopee"] = "La canopée s'illumine de toutes ses couleurs !",
            ["Salle_Temoin"] = "Le cœur de la clairière brille à nouveau !",
        };

        public static World WorldOf(string scene) => worlds.TryGetValue(scene, out var w) ? w : new World(scene, "", UIIcon.MapTrifold);
        public static string MapName(string scene) => WorldOf(scene).name;
        public static string VictoryLine(string scene) => victoryLines.TryGetValue(scene, out var l) ? l : "Vous avez réussi ensemble !";
        public static int StepCount(string scene) => steps.TryGetValue(scene, out var list) ? list.Length : 0;

        /// <summary>Texte du palier n (1 = premier) ; à défaut, le titre et l'objectif enregistrés dans la scène.</summary>
        public static Step For(string scene, int index, string fallbackTitle, string fallbackObjective)
        {
            if (steps.TryGetValue(scene, out var list) && index >= 1 && index <= list.Length) return list[index - 1];
            return new Step(fallbackTitle, fallbackObjective, "");
        }

        // ------------------------------------------------------------------ pouvoirs et caractéristiques (sélection des personnages)
        static readonly Dictionary<CharacterId, string> powerShort = new Dictionary<CharacterId, string>
        {
            [CharacterId.Caleo] = "Pousse, soulève et brise ce qui bloque.",
            [CharacterId.Calea] = "Sent les dangers cachés et les montre à toute l'équipe.",
            [CharacterId.Caleon] = "Protège toute l'équipe sous un dôme de lumière.",
            [CharacterId.Caleane] = "Révèle les couleurs et les indices cachés.",
        };

        static readonly Dictionary<CharacterId, string> powerIcon = new Dictionary<CharacterId, string>
        {
            [CharacterId.Caleo] = UIIcon.HandFist,
            [CharacterId.Calea] = UIIcon.Eye,
            [CharacterId.Caleon] = UIIcon.Shield,
            [CharacterId.Caleane] = UIIcon.Sparkle,
        };

        public static string PowerShort(CharacterId id) => powerShort.TryGetValue(id, out var s) ? s : "";
        public const string Map4LeavesTitle = "Les feuilles du vide";
        public static string PowerIcon(CharacterId id) => powerIcon.TryGetValue(id, out var s) ? s : UIIcon.Lightning;

        // ------------------------------------------------------------------ prénoms reconnaissables (tests joueurs : Caléo, Caléa, Caléon
        // et Caléane se confondent) : chaque prénom est écrit en gras, dans la couleur de son caméléon, partout où il apparaît
        static readonly System.Text.RegularExpressions.Regex NamePattern =
            new System.Text.RegularExpressions.Regex(@"\b(Caléane|Caléon|Caléo|Caléa)\b");
        public static readonly string[] Names = { "Caléo", "Caléa", "Caléon", "Caléane" };
        static readonly Color[] NameColors = { new Color(1f, 0.52f, 0.12f), new Color(0.22f, 0.55f, 1f), new Color(0.3f, 0.85f, 0.35f), new Color(0.66f, 0.38f, 0.98f) };

        public static CharacterId? IdOf(string name)
        {
            for (int i = 0; i < Names.Length; i++) if (Names[i] == name) return (CharacterId)i;
            return null;
        }

        /// <summary>Couleur d'un caméléon lisible sur ce fond : assombrie sur une bulle claire, éclaircie sur un fond sombre.</summary>
        public static Color NameColor(CharacterId id, bool onLight)
        {
            var c = NameColors[(int)id];
            Color.RGBToHSV(c, out float h, out float s, out float v);
            return onLight ? Color.HSVToRGB(h, Mathf.Min(1f, s * 1.1f), v * 0.68f) : Color.HSVToRGB(h, s * 0.75f, 1f);
        }

        /// <summary>Met chaque prénom du texte en gras et à sa couleur (texte riche TextMeshPro).</summary>
        public static string TintNames(string text, bool onLight)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf("Calé", System.StringComparison.Ordinal) < 0) return text;
            return NamePattern.Replace(text, m =>
            {
                var id = IdOf(m.Value);
                return id.HasValue ? $"<b><color=#{ColorUtility.ToHtmlStringRGB(NameColor(id.Value, onLight))}>{m.Value}</color></b>" : m.Value;
            });
        }

        /// <summary>Le caméléon interpellé en tête de phrase (« Caléo, pousse… ») ; null si la phrase s'adresse à tous.</summary>
        public static CharacterId? Addressee(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var m = NamePattern.Match(text);
            if (!m.Success || m.Index != 0 || text.Length <= m.Length + 1) return null;
            char next = text[m.Length];
            return next == ',' || next == ' ' && text[m.Length + 1] == ':' ? IdOf(m.Value) : null;
        }
        public static readonly string[] TraitNames = { "Puissance", "Protection", "Vigilance", "Intuition", "Entraide" };
        public static readonly string[] TraitIcons = { UIIcon.HandFist, UIIcon.Shield, UIIcon.Eye, UIIcon.Sparkle, UIIcon.HandHeart };

        // ------------------------------------------------------------------ Caléa, la guide : premières explications, conseils, alertes
        // (seule Caléa guide les joueurs ; ces phrases passent toutes par CaleaGuide.Say, qui ajoute le prénom du frère concerné)
        public const string Welcome = "Bienvenue dans la grande forêt ! Je suis Caléane : si vous bloquez, je vous mets sur la piste.";
        public const string LookAtGlow = "Regardez bien ce qui brille… c'est une piste.";
        public const string FarFromGroup = "Tu es loin du groupe : reviens vers les autres !";
        public const string FallTip = "prends ton élan et saute juste au bord.";
        public const string TooHeavy = "c'est trop lourd pour nous : il faut la Force de Caléo !";
        public const string DiveWarning = "Attention, l'ombre plonge : vite, à l'abri !";
        public const string WrongCrystal = "ce cristal reste éteint… ce n'est pas le bon.";
        public const string WrongLever = "ce levier ne fait rien… ce n'est pas le bon.";
        // épreuve des trois leviers (map 1, palier 4) : consigne en étapes, appels après un temps sans progrès, retours immédiats
        public const string LeversTitle = "Les trois leviers : le bon, c'est celui du pont";
        public const string LeverStep1 = "Caléane : utilise ton Prisme près du pont pour voir le bon symbole.";
        public const string LeverStep2 = "Caléo : lance ta langue sur l'anneau du poteau d'en face pour passer le ravin.";
        public const string LeverStep3 = "Caléo : tire avec ta Force le levier qui porte ce symbole.";
        public const string LeverCall1 = "Caléane, c'est à toi : approche-toi du pont et utilise ton Prisme.";
        public const string LeverCall2 = "Caléo, c'est à toi : lance ta langue sur l'anneau du poteau.";
        public const string LeverCall3Unseen = "Caléo, c'est à toi : tire un levier avec ta Force… Caléane peut t'aider à choisir.";
        public static string LeverCall3(string symbol) => $"Caléo, c'est à toi : tire le levier qui porte le symbole {symbol}.";
        public const string OnlyCaleoLever = "Seul Caléo peut tirer ce levier : il a la Force.";
        public const string OnlyCaleoLeverPhone = "Seul Caléo tire ce levier";
        public const string LeverWaitSign = "Attends le symbole : Caléane doit d'abord le révéler avec son Prisme.";
        public const string LeverWaitSignPhone = "Attends Caléane et son Prisme";
        public static string WrongLeverSeen(string symbol) => $"Pas celui-là : cherche le symbole {symbol}, révélé par Caléane.";
        public const string WrongLeverUnseen = "Pas celui-là : Caléane doit d'abord révéler le bon symbole avec son Prisme.";
        public static string WrongLeverPhone(string symbol) => string.IsNullOrEmpty(symbol) ? "Pas ce levier" : $"Pas ce levier : cherche {symbol}";
        /// <summary>Nom parlé d'un symbole de levier (le pictogramme seul ne se lit pas dans une phrase).</summary>
        public static string SymbolName(string glyph) => glyph == UIIcon.Star ? "étoile" : glyph == UIIcon.Heart ? "cœur" : glyph == UIIcon.Lightning ? "éclair" : "";
        public const string BlockSealed = "le bloc est scellé… Caléane, révèle d'abord les symboles !";
        public const string BlockNeedsDials = "le bloc reste scellé : recopiez d'abord les symboles du gardien sur les quatre dalles.";
        // étapes franchies à l'intérieur d'un palier (la bulle d'objectif se met à jour)
        public const string StepBridgeDown = "Le pont-levis est baissé : traversez tous ensemble !";
        public const string StepMechanismFound = "Un mécanisme caché ! Caléane, révèle ses symboles !";
        public const string StepCopySymbols = "Tous les quatre : montez sur les dalles pour recopier les symboles du gardien, dans l'ordre !";
        public const string StepPushBlock = "Les dalles sont justes : Caléo, pousse le bloc dans l'encoche ! Caléon, prépare ton dôme !";
        public const string StepGuardianAwake = "Le gardien se réveille ! Caléon, protège l'équipe avec ton dôme !";
        public const string StepGuardianCalm = "Le gardien s'écarte : traversez le pont !";
        public const string StepWheelFound = "Une roue cachée commande la porte : Caléa, montre les pièges qui l'entourent !";
        public const string StepTrapsShown = "Pièges repérés : Caléo, tourne la roue avec ta Force !";
        public const string StepGateOpen = "La porte de ronces est ouverte : passez !";
        public const string StepFordShown = "Le gué est apparu : attention aux pierres fragiles !";
        public const string StepFordScouted = "Pierres fragiles repérées : traversez sur les autres, un par un !";
        public const string WheelDropped = "Caléo a lâché la roue : elle est revenue en arrière… reste dessus jusqu'à l'ouverture !";
        public static string WaitingFor(string name) => $"{name}, par ici : on t'attend !";
        public static string OnlyFor(string name) => $"seul {name} peut activer cette plaque.";
        public static string TutoMove(ChameleonCharacter c) => $"bouge avec {CaleaGuide.ControlName(c, CaleaGuide.Control.Move)}.";
        public static string TutoJump(ChameleonCharacter c) => $"saute avec {CaleaGuide.ControlName(c, CaleaGuide.Control.Jump)} : prends ton élan juste au bord.";
        public static string TutoTongue(ChameleonCharacter c) => $"lance ta langue avec {CaleaGuide.ControlName(c, CaleaGuide.Control.Tongue)} vers ce qui brille.";
        public static string TutoCamouflage(ChameleonCharacter c) => $"maintiens {CaleaGuide.ControlName(c, CaleaGuide.Control.Camouflage)} pour te camoufler : immobile, personne ne te voit.";

        public static string TutoPower(ChameleonCharacter c)
        {
            string key = CaleaGuide.ControlName(c, CaleaGuide.Control.Power);
            switch (c.Id)
            {
                case CharacterId.Caleo: return $"ta Force ({key}) brise, pousse et tire ce qui est trop lourd pour nous.";
                case CharacterId.Calea: return $"utilise ton pouvoir ({key}) : il montre les dangers avant qu'ils frappent.";
                case CharacterId.Caleon: return $"ton Bouclier ({key}) protège ceux qui sont tout près de toi.";
                default: return $"ton pouvoir Révéler ({key}) fait briller la bonne solution.";
            }
        }

        // ------------------------------------------------------------------ réussites et encouragements (sans répétition immédiate)
        static readonly string[] cheers =
        {
            "Bien joué !", "Bravo, l'équipe !", "Beau travail !", "Ensemble, c'est gagné !", "Superbe !", "Parfait !", "En route !",
        };
        static readonly string[] retries =
        {
            "On recommence ensemble !", "Pas grave, on réessaie !", "Presque ! Encore un essai.", "Respirez… et retentez !",
        };
        static int lastCheer = -1, lastRetry = -1;
        public static string Cheer() => Pick(cheers, ref lastCheer);
        public static string Retry() => Pick(retries, ref lastRetry);

        static string Pick(string[] list, ref int last)
        {
            int i = Random.Range(0, list.Length);
            if (i == last) i = (i + 1) % list.Length;
            last = i;
            return list[i];
        }

        // ------------------------------------------------------------------ états lisibles (icône + mot court, jamais d'état technique)
        public static string StateLabel(ChameleonCharacter c)
        {
            if (c.IsRespawning) return "Revient";
            if (c.State == CharacterState.InWater) return "Dans l'eau !";
            if (c.IsShielded) return "Protégé";
            if (c.IsCamouflaged) return "Camouflé";
            switch (c.State)
            {
                case CharacterState.Swinging: return "Se balance";
                case CharacterState.Ziplining: return "Tyrolienne";
                case CharacterState.BeingPulled: return "Tiré";
                case CharacterState.Rooted: return "Tient bon";
                case CharacterState.Scripted: return "S'envole !";
            }
            return "";
        }

        /// <summary>Icône d'état, affichée seulement quand elle aide (dans l'eau, camouflé, protégé, de retour).</summary>
        public static string StateIcon(ChameleonCharacter c)
        {
            if (c.IsRespawning) return UIIcon.ArrowsClockwise;
            if (c.State == CharacterState.InWater) return UIIcon.Drop;
            if (c.IsStranded) return UIIcon.Lifebuoy;                  // isolé sur un appui précaire : besoin d'aide
            if (c.IsShielded) return UIIcon.Shield;
            if (c.IsCamouflaged) return UIIcon.EyeSlash;
            return null;
        }

        public static string Controller(ChameleonCharacter c) => c.IsHuman ? c.HumanInput.Label : "Bot";

        public static string DeviceIcon(ControllerKind kind)
        {
            switch (kind)
            {
                case ControllerKind.Phone: return UIIcon.DeviceMobile;
                case ControllerKind.Keyboard: return UIIcon.Keyboard;
                case ControllerKind.Gamepad: return UIIcon.GameController;
                case ControllerKind.Scripted: return UIIcon.User;
                default: return UIIcon.Robot;
            }
        }

        // ------------------------------------------------------------------ alertes
        public static string RescueTip(string name) => $"Lancez la langue à {name} pour le tirer du courant !";
        public const string CollectiveFall = "Un de vous est tombé : on recommence ensemble.";
        public const string Spotted = "Repéré !";
        public const string Help = "À l'aide !";
        public const string ComeHere = "Par ici !";
        public static string Fell(string name) => $"{name} est tombé !";
        /// <summary>Ce que Caléa a repéré, pour toute l'équipe : « Caléa a repéré : serpent caché ×2, dalle fragile ! » (3 sortes au plus).</summary>
        public static string CaleaSpotted(string who, System.Collections.Generic.IReadOnlyList<string> labels)
        {
            var counts = new System.Collections.Generic.List<(string label, int n)>();
            foreach (var raw in labels)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                string l = char.ToLowerInvariant(raw[0]) + raw.Substring(1);
                int i = counts.FindIndex(c => c.label == l);
                if (i >= 0) counts[i] = (l, counts[i].n + 1); else counts.Add((l, 1));
            }
            if (counts.Count == 0) return $"{who} sent un danger tout près !";
            var parts = new System.Collections.Generic.List<string>();
            for (int i = 0; i < counts.Count && i < 3; i++) parts.Add(counts[i].n > 1 ? $"{counts[i].label} ×{counts[i].n}" : counts[i].label);
            return $"{who} a repéré : {string.Join(", ", parts)}{(counts.Count > 3 ? "…" : "")} !";
        }

        public static string Rescued(string saved, string by) => by != null ? $"{by} a sauvé {saved} !" : $"{saved} est sauvé !";

        // ------------------------------------------------------------------ répliques : chaque caméléon parle avec sa personnalité
        // Caléo : courageux, protecteur, direct. Caléa : vigilante, attentive, réfléchie.
        // Caléon : bienveillant, rassurant. Caléane : rêveuse, intuitive, sensible.
        static readonly Dictionary<CharacterId, Dictionary<DialogueMoment, string[]>> lines = new Dictionary<CharacterId, Dictionary<DialogueMoment, string[]>>
        {
            [CharacterId.Caleo] = new Dictionary<DialogueMoment, string[]>
            {
                [DialogueMoment.Discovery] = new[] { "On fonce !", "Rien ne me fait peur !", "Pas de quoi avoir peur !" },
                [DialogueMoment.Danger] = new[] { "Je m'en occupe !", "Grrr… même pas peur !" },
                [DialogueMoment.Help] = new[] { "Accroche-toi, j'arrive !", "Je te tiens !" },
                [DialogueMoment.Success] = new[] { "Ça, c'est fait !", "Rien ne nous arrête !" },
                [DialogueMoment.Failure] = new[] { "Oups… on y retourne !", "Pas grave, on recommence !" },
                [DialogueMoment.Encourage] = new[] { "Allez, on lâche rien !", "Encore un effort !" },
                [DialogueMoment.Thanks] = new[] { "Merci, {0} !", "Bien vu, {0} !" },
            },
            [CharacterId.Calea] = new Dictionary<DialogueMoment, string[]>
            {
                [DialogueMoment.Discovery] = new[] { "Regardez bien avant de sauter…", "Il y a sûrement un piège ici.", "Je surveille les alentours." },
                [DialogueMoment.Danger] = new[] { "Ça bouge, là-bas !", "Je l'ai vu venir !" },
                [DialogueMoment.Help] = new[] { "Par ici, le passage est sûr.", "Doucement, je te guide." },
                [DialogueMoment.Success] = new[] { "Exactement comme prévu.", "Bien observé, l'équipe !" },
                [DialogueMoment.Failure] = new[] { "Hmm… essayons autrement.", "On réfléchit et on recommence." },
                [DialogueMoment.Encourage] = new[] { "Prenez votre temps.", "On y est presque." },
                [DialogueMoment.Thanks] = new[] { "Merci, {0}, je n'avais rien vu !", "Merci, {0} !" },
                [DialogueMoment.ComeHere] = new[] { "Suivez-moi, j'ai vu un chemin.", "Par ici !" },
            },
            [CharacterId.Caleon] = new Dictionary<DialogueMoment, string[]>
            {
                [DialogueMoment.Discovery] = new[] { "Quel endroit paisible…", "Tout va bien se passer." },
                [DialogueMoment.Danger] = new[] { "Je vous protège !", "Pas de panique, je suis là." },
                [DialogueMoment.Help] = new[] { "Je suis là, ne t'inquiète pas.", "On t'attend, prends ton temps." },
                [DialogueMoment.Success] = new[] { "Bravo, tout le monde !", "Je suis fier de nous." },
                [DialogueMoment.Failure] = new[] { "Ce n'est rien, on réessaie.", "Personne n'est blessé, on repart !" },
                [DialogueMoment.Encourage] = new[] { "Courage, on avance bien.", "Vous êtes formidables !" },
                [DialogueMoment.Thanks] = new[] { "Merci du fond du cœur, {0}.", "Merci, {0} !" },
            },
            [CharacterId.Caleane] = new Dictionary<DialogueMoment, string[]>
            {
                [DialogueMoment.Discovery] = new[] { "Oh… c'est magnifique ici.", "Je sens de la magie ici…" },
                [DialogueMoment.Danger] = new[] { "J'ai un drôle de pressentiment…", "Brr… je n'aime pas ça…" },
                [DialogueMoment.Help] = new[] { "Je suis avec toi !", "Tiens bon, on arrive !" },
                [DialogueMoment.Success] = new[] { "Ça brille de partout !", "Comme dans mon rêve !" },
                [DialogueMoment.Failure] = new[] { "Oh non… on y retourne ?", "Juste un petit faux pas." },
                [DialogueMoment.Encourage] = new[] { "Je crois en nous !", "On y est presque, je le sens." },
                [DialogueMoment.Thanks] = new[] { "Merci, {0}, tu es un amour !", "Merci, {0} !" },
            },
        };

        static readonly Queue<string> recentLines = new Queue<string>();

        /// <summary>Réplique d'un caméléon pour un moment donné, en évitant les six dernières phrases prononcées.</summary>
        public static string Line(CharacterId id, DialogueMoment moment, string other = null)
        {
            if (!lines.TryGetValue(id, out var byMoment) || !byMoment.TryGetValue(moment, out var list) || list.Length == 0) return null;
            int start = Random.Range(0, list.Length);
            for (int n = 0; n < list.Length; n++)
            {
                string l = list[(start + n) % list.Length];
                if (recentLines.Contains(l) && n < list.Length - 1) continue;
                recentLines.Enqueue(l);
                while (recentLines.Count > 6) recentLines.Dequeue();
                return string.Format(l, other ?? "");
            }
            return null;
        }

        /// <summary>Ancienne réplique générique (conservée pour compatibilité) : réplique de découverte.</summary>
        public static string Line(CharacterId id) => Line(id, DialogueMoment.Discovery) ?? ComeHere;
    }
}

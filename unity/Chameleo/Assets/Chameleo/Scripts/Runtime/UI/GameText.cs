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
            ["Niveau02_ChutesEmeraude"] = new[]
            {
                new Step("Le courant coloré", "Passez par le pont, pas par les nénuphars !", "Le courant est derrière vous !"),
                new Step("Les rondins de bois", "Caléo, pousse les rondins !", "Le chemin est ouvert !"),
                new Step("La rivière des langues", "Balancez-vous jusqu'à l'autre rive !", "Quelle voltige !"),
                new Step("Les serpents", "Camouflez-vous devant les serpents !", "Les serpents n'ont rien vu !"),
                new Step("La tyrolienne", "Glissez sur la langue de Caléon !", "Tout le monde a traversé !"),
                new Step("Le nénuphar circulaire", "Sautez tous ensemble !", "Synchronisés à la perfection !"),
                new Step("Le fleuve aux poissons", "Occupez les rochers !", "Les poissons n'ont rien pu faire !"),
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
            ["Niveau04_Canopee"] = new[]
            {
                new Step("Les feuilles-couleurs", "Sautez sur les feuilles solides !", "Les feuilles ont tenu bon !"),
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
            ["Niveau02_ChutesEmeraude"] = new World("Les chutes d'émeraude", "Rivières colorées, nénuphars et serpents.", UIIcon.Waves),
            ["Niveau03_GrottesCristal"] = new World("Les grottes de cristal", "Cristaux, gouffres et une ombre qui rôde.", UIIcon.Diamond),
            ["Niveau04_Canopee"] = new World("La canopée", "De cime en cime, au-dessus des nuages.", UIIcon.Tree),
        };

        static readonly Dictionary<string, string> victoryLines = new Dictionary<string, string>
        {
            ["Niveau02_ChutesEmeraude"] = "L'arc-en-ciel est de retour !",
            ["Niveau03_GrottesCristal"] = "Le cœur de cristal brille à nouveau !",
            ["Niveau04_Canopee"] = "La canopée s'illumine de toutes ses couleurs !",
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
            [CharacterId.Calea] = "Voit les dangers avant tout le monde.",
            [CharacterId.Caleon] = "Protège le groupe d'une bulle de lumière.",
            [CharacterId.Caleane] = "Fait briller les indices cachés.",
        };

        static readonly Dictionary<CharacterId, string> powerIcon = new Dictionary<CharacterId, string>
        {
            [CharacterId.Caleo] = UIIcon.HandFist,
            [CharacterId.Calea] = UIIcon.Eye,
            [CharacterId.Caleon] = UIIcon.Shield,
            [CharacterId.Caleane] = UIIcon.Sparkle,
        };

        public static string PowerShort(CharacterId id) => powerShort.TryGetValue(id, out var s) ? s : "";
        public static string PowerIcon(CharacterId id) => powerIcon.TryGetValue(id, out var s) ? s : UIIcon.Lightning;
        public static readonly string[] TraitNames = { "Puissance", "Protection", "Vigilance", "Intuition", "Entraide" };
        public static readonly string[] TraitIcons = { UIIcon.HandFist, UIIcon.Shield, UIIcon.Eye, UIIcon.Sparkle, UIIcon.HandHeart };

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
        public static string InCurrent(string name) => $"{name} est emporté ! Lancez-lui la langue.";
        public const string CollectiveFall = "Un de vous est tombé : on recommence ensemble.";
        public const string Spotted = "Repéré !";
        public const string Help = "À l'aide !";
        public const string ComeHere = "Par ici !";
        public static string Fell(string name) => $"{name} est tombé !";
        public static string Rescued(string saved, string by) => by != null ? $"{by} a sauvé {saved} !" : $"{saved} est sauvé !";

        // ------------------------------------------------------------------ répliques : chaque caméléon parle avec sa personnalité
        // Caléo : courageux, protecteur, direct. Caléa : vigilante, attentive, réfléchie.
        // Caléon : bienveillant, rassurant. Caléane : rêveuse, intuitive, sensible.
        static readonly Dictionary<CharacterId, Dictionary<DialogueMoment, string[]>> lines = new Dictionary<CharacterId, Dictionary<DialogueMoment, string[]>>
        {
            [CharacterId.Caleo] = new Dictionary<DialogueMoment, string[]>
            {
                [DialogueMoment.Discovery] = new[] { "On fonce, je passe devant !", "Restez derrière moi.", "Pas de quoi avoir peur !" },
                [DialogueMoment.Danger] = new[] { "Attention, tout le monde !", "Je m'en occupe !" },
                [DialogueMoment.Help] = new[] { "Accroche-toi, j'arrive !", "Je te tiens !" },
                [DialogueMoment.Success] = new[] { "Ça, c'est fait !", "Rien ne nous arrête !" },
                [DialogueMoment.Failure] = new[] { "Oups… on y retourne !", "Pas grave, on recommence !" },
                [DialogueMoment.Encourage] = new[] { "Allez, on lâche rien !", "Encore un effort !" },
                [DialogueMoment.Thanks] = new[] { "Merci, {0} !", "Bien vu, {0} !" },
                [DialogueMoment.ComeHere] = new[] { "Par ici, c'est solide !", "Suivez-moi !" },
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
                [DialogueMoment.Discovery] = new[] { "Restons ensemble, d'accord ?", "Tout va bien se passer." },
                [DialogueMoment.Danger] = new[] { "Mettez-vous à l'abri !", "Je vous protège !" },
                [DialogueMoment.Help] = new[] { "Je suis là, ne t'inquiète pas.", "On t'attend, prends ton temps." },
                [DialogueMoment.Success] = new[] { "Bravo, tout le monde !", "Je suis fier de nous." },
                [DialogueMoment.Failure] = new[] { "Ce n'est rien, on réessaie.", "Personne n'est blessé, on repart !" },
                [DialogueMoment.Encourage] = new[] { "Courage, on avance bien.", "Vous êtes formidables !" },
                [DialogueMoment.Thanks] = new[] { "Merci du fond du cœur, {0}.", "Merci, {0} !" },
                [DialogueMoment.ComeHere] = new[] { "Venez près de moi.", "Par ici, tout le monde !" },
            },
            [CharacterId.Caleane] = new Dictionary<DialogueMoment, string[]>
            {
                [DialogueMoment.Discovery] = new[] { "Oh… c'est magnifique ici.", "Je sens quelque chose par là…" },
                [DialogueMoment.Danger] = new[] { "J'ai un drôle de pressentiment…", "Quelque chose approche…" },
                [DialogueMoment.Help] = new[] { "Viens, c'est par là, je le sens.", "Fais-moi confiance !" },
                [DialogueMoment.Success] = new[] { "Ça brille de partout !", "Comme dans mon rêve !" },
                [DialogueMoment.Failure] = new[] { "Oh non… on y retourne ?", "Juste un petit faux pas." },
                [DialogueMoment.Encourage] = new[] { "Je crois en nous !", "On y est presque, je le sens." },
                [DialogueMoment.Thanks] = new[] { "Merci, {0}, tu es un amour !", "Merci, {0} !" },
                [DialogueMoment.ComeHere] = new[] { "Venez voir par ici !", "C'est par là !" },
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

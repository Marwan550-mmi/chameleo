using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Bibliothèque centrale des textes affichés aux joueurs : titres et objectifs des paliers (une consigne courte, lisible de loin),
    /// réussites variées, encouragements après un échec, alertes, états des caméléons et répliques. Modifier un texte se fait ici,
    /// pas dans les scripts de gameplay.
    /// </summary>
    public static class GameText
    {
        public readonly struct Step
        {
            public readonly string title, instruction, cheer;
            public Step(string title, string instruction, string cheer) { this.title = title; this.instruction = instruction; this.cheer = cheer; }
        }

        // ------------------------------------------------------------------ paliers (scène → liste dans l'ordre des paliers)

        static readonly Dictionary<string, Step[]> steps = new Dictionary<string, Step[]>
        {
            ["Niveau02_ChutesEmeraude"] = new[]
            {
                new Step("Le courant coloré", "Traversez par le pont : les nénuphars sont des pièges.", "Le courant est derrière vous !"),
                new Step("Les rondins de bois", "Caléo pousse les rondins pour ouvrir le passage.", "Le chemin est ouvert !"),
                new Step("La rivière des langues", "Balancez-vous d'accroche en accroche pour traverser.", "Quelle voltige !"),
                new Step("Les serpents", "Restez camouflés pour passer devant les serpents.", "Les serpents n'ont rien vu !"),
                new Step("La tyrolienne", "Caléon tient la plaque : glissez sur sa langue.", "Tout le monde a traversé !"),
                new Step("Le nénuphar circulaire", "Sautez ensemble : si l'un tombe, tout le groupe recommence.", "Synchronisés à la perfection !"),
                new Step("Le fleuve aux poissons", "Occupez les rochers : les poissons ne sautent plus au-dessus.", "Les poissons n'ont rien pu faire !"),
                new Step("La Source des couleurs", "Réunissez-vous tous les quatre autour de la Source.", ""),
            },
            ["Niveau03_GrottesCristal"] = new[]
            {
                new Step("Le pont de cristal", "Un seul cristal fait apparaître le pont : tenez-le pendant que les autres passent.", "Le pont de cristal a tenu bon !"),
                new Step("Le cristal bloquant", "Caléo brise l'amas de cristal qui ferme le couloir.", "Le passage est libre !"),
                new Step("Le gouffre de la cascade", "Balancez-vous au-dessus du gouffre, puis hissez-vous à la langue.", "Vous avez franchi le gouffre !"),
                new Step("Le pont effondré", "Franchissez les deux gouffres de stalactite en stalactite.", "Plus aucun gouffre ne vous arrête !"),
                new Step("La chose du noir", "Avancez de niche en niche ; camouflez-vous quand l'ombre apparaît.", "La chose du noir vous a perdus de vue !"),
                new Step("Le pont de pierre", "Trouvez le levier-cristal : Caléo remonte le pont.", "Le pont de pierre est remonté !"),
                new Step("Fusion de lumière", "Chacun rejoint le socle de sa couleur autour du cœur.", ""),
            },
            ["Niveau04_Canopee"] = new[]
            {
                new Step("Les feuilles-couleurs", "Sautez sur les feuilles solides, puis Caléo abaisse la branche.", "Les feuilles ont tenu bon !"),
                new Step("De cime en cime", "Montez sur la catapulte : Caléo vous propulse, puis traverse entre deux rafales.", "Quel envol !"),
                new Step("Le rôdeur des nuages", "Courez d'abri en abri ; camouflez-vous quand l'ombre du rapace apparaît.", "Le rapace est reparti bredouille !"),
                new Step("Le pont dans le vent", "Caléo tend le pont, puis traversez pendant l'accalmie.", "Vous avez dompté le vent !"),
                new Step("Les couleurs de la canopée", "Réunissez-vous sur la souche, chacun près de sa couleur.", ""),
            },
        };

        static readonly Dictionary<string, string> mapNames = new Dictionary<string, string>
        {
            ["Niveau02_ChutesEmeraude"] = "Les chutes d'émeraude",
            ["Niveau03_GrottesCristal"] = "Les grottes de cristal",
            ["Niveau04_Canopee"] = "La canopée",
        };

        static readonly Dictionary<string, string> victoryLines = new Dictionary<string, string>
        {
            ["Niveau02_ChutesEmeraude"] = "La Source a retrouvé ses couleurs : l'arc-en-ciel est de retour !",
            ["Niveau03_GrottesCristal"] = "Le cœur de cristal brille à nouveau dans toute la grotte !",
            ["Niveau04_Canopee"] = "La canopée s'illumine de toutes ses couleurs !",
        };

        public static string MapName(string scene) => mapNames.TryGetValue(scene, out var n) ? n : scene;
        public static string VictoryLine(string scene) => victoryLines.TryGetValue(scene, out var l) ? l : "Vous avez réussi ensemble !";

        /// <summary>Texte du palier n (1 = premier) ; à défaut, le titre et l'objectif enregistrés dans la scène.</summary>
        public static Step For(string scene, int index, string fallbackTitle, string fallbackObjective)
        {
            if (steps.TryGetValue(scene, out var list) && index >= 1 && index <= list.Length) return list[index - 1];
            return new Step(fallbackTitle, fallbackObjective, "");
        }

        // ------------------------------------------------------------------ réussites et encouragements (sans répétition immédiate)

        static readonly string[] cheers =
        {
            "Bien joué, équipe !", "Vous avez réussi ensemble !", "Beau travail !", "Unis, vous êtes plus forts !",
            "Bravo, la famille !", "Superbe coopération !", "En route pour la suite !",
        };
        static readonly string[] retries =
        {
            "On se relève et on recommence !", "Pas grave, on réessaie ensemble !", "Presque ! Encore un essai.", "Respirez… et retentez !",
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

        // ------------------------------------------------------------------ états lisibles des caméléons (jamais d'état technique à l'écran)

        public static string StateLabel(ChameleonCharacter c)
        {
            if (c.IsRespawning) return "Revient au point de contrôle";
            if (c.State == CharacterState.InWater) return "Dans l'eau !";
            if (c.IsShielded) return "Protégé";
            if (c.IsCamouflaged) return "Camouflé";
            switch (c.State)
            {
                case CharacterState.Swinging: return "Se balance";
                case CharacterState.Ziplining: return "Tyrolienne";
                case CharacterState.BeingPulled: return "Tiré par la langue";
                case CharacterState.Rooted: return "Tient bon";
                case CharacterState.Scripted: return "S'envole !";
            }
            return "";
        }

        public static string Controller(ChameleonCharacter c) => c.IsHuman ? c.HumanInput.Label : "Bot";

        // ------------------------------------------------------------------ alertes et répliques

        public static string InCurrent(string name) => $"{name} est emporté par le courant ! Lancez-lui la langue.";
        public const string CollectiveFall = "Un de vous est tombé : le groupe recommence ensemble.";
        public const string Spotted = "Repéré !";
        public const string Help = "À l'aide !";
        public const string ComeHere = "Par ici !";

        static readonly Dictionary<CharacterId, string[]> lines = new Dictionary<CharacterId, string[]>
        {
            [CharacterId.Caleo] = new[] { "Je passe devant !", "Laissez-moi faire !", "Suivez-moi !" },
            [CharacterId.Calea] = new[] { "Attention, ça cache quelque chose…", "Je surveille, avancez !", "Prudence…" },
            [CharacterId.Caleon] = new[] { "Je vous protège !", "Restez près de moi !", "Tout le monde va bien ?" },
            [CharacterId.Caleane] = new[] { "Je sens quelque chose ici…", "Regardez, là !", "Faites-moi confiance…" },
        };

        public static string Line(CharacterId id) { var l = lines[id]; return l[Random.Range(0, l.Length)]; }
    }
}

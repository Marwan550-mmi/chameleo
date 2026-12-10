using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// L'objectif principal du groupe, et un seul à la fois. Identité unique « scène/palier » : un objectif déjà affiché ou terminé
    /// n'est jamais recréé ; la réussite n'est célébrée que pour l'objectif réellement actif (les paliers sautés en reprenant à un
    /// point de contrôle sont marqués terminés sans fête). Le HUD n'affiche que ce que décide ce système.
    /// </summary>
    public static class ObjectiveTracker
    {
        public enum State { None, Active, Completed }

        public static string ActiveId { get; private set; }
        public static State Current { get; private set; }
        public static GameText.Step Text { get; private set; }
        public static int Index { get; private set; }
        public static int Total { get; private set; }
        public static bool IsFinale { get; private set; }

        /// <summary>Vrai pendant qu'on valide d'office des paliers (reprise à un point de contrôle) : ni affichage ni fête.</summary>
        public static bool Muted;
        public static event Action Changed;                 // nouvel objectif (le HUD l'anime une fois)
        public static event Action<string> Celebrated;      // palier réellement réussi par le groupe (message de réussite)
        public static event Action Refined;                 // l'objectif actif se précise (étape franchie dans le palier)
        public static readonly Dictionary<string, int> RefineCount = new Dictionary<string, int>();

        static readonly HashSet<string> shown = new HashSet<string>(), completed = new HashSet<string>();
        public static readonly Dictionary<string, int> ShowCount = new Dictionary<string, int>();
        public static readonly Dictionary<string, int> CelebrationCount = new Dictionary<string, int>();

        static string Id(string scene, int index) => scene + "/" + index;

        /// <summary>Le groupe entre dans un palier : l'objectif apparaît (une seule fois par partie).</summary>
        public static void Begin(string scene, int index, int total, bool finale, GameText.Step text)
        {
            string id = Id(scene, index);
            if (Muted) return;
            if (id == ActiveId && Current == State.Active) return;               // déjà affiché : aucune nouvelle bulle
            if (completed.Contains(id)) return;                                  // déjà réussi : ne réapparaît pas
            ActiveId = id;
            Index = index;
            Total = total;
            IsFinale = finale;
            Text = text;
            Current = State.Active;
            if (shown.Add(id)) ShowCount[id] = ShowCount.TryGetValue(id, out int n) ? n + 1 : 1;
            Changed?.Invoke();
        }

        /// <summary>
        /// Étape franchie à l'intérieur du palier actif : la consigne affichée change (même bulle, sans nouvelle annonce).
        /// Ignoré si le palier n'est pas l'objectif actif, s'il est terminé ou si la consigne est déjà celle-là.
        /// </summary>
        public static void Refine(string scene, int index, string instruction)
        {
            string id = Id(scene, index);
            if (Muted || id != ActiveId || Current != State.Active || string.IsNullOrEmpty(instruction) || Text.instruction == instruction) return;
            Text = new GameText.Step(Text.title, instruction, Text.cheer);
            RefineCount[id] = RefineCount.TryGetValue(id, out int n) ? n + 1 : 1;
            Refined?.Invoke();
        }

        /// <summary>Palier terminé : on ne fête que l'objectif actif, et une seule fois.</summary>
        public static void Complete(string scene, int index)
        {
            string id = Id(scene, index);
            if (!completed.Add(id)) return;
            if (Muted || id != ActiveId) return;                                          // palier sauté (reprise) : pas de fête
            Current = State.Completed;
            CelebrationCount[id] = CelebrationCount.TryGetValue(id, out int n) ? n + 1 : 1;
            Celebrated?.Invoke(Text.cheer);
        }

        /// <summary>Nouvelle map : tout repart de zéro (les paliers d'une autre partie ne bloquent rien).</summary>
        public static void Reset()
        {
            shown.Clear();
            completed.Clear();
            ShowCount.Clear();
            CelebrationCount.Clear();
            RefineCount.Clear();
            ActiveId = null;
            Current = State.None;
        }
    }
}

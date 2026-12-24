using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Événements de jeu partagés entre les systèmes (HUD, audio, bots, jauge d'affection).</summary>
    public static class GameEvents
    {
        public static event Action<ChameleonCharacter> CharacterFell;
        public static event Action<ChameleonCharacter> CharacterRespawned;
        public static event Action<ChameleonCharacter, ChameleonCharacter> CharacterRescued;   // sauvé, sauveteur
        public static event Action<ChameleonCharacter, PowerType> PowerUsed;
        public static event Action<ChameleonCharacter, ChameleonCharacter> ShieldAbsorbed;     // protégé, gardien
        public static event Action<ChameleonCharacter> CharacterDetected;                       // repéré par un ennemi
        public static event Action<int, string> PalierStarted;
        public static event Action<int, string> PalierCompleted;
        public static event Action<string, Color> Notification;
        public static event Action<float> AffectionChanged;
        public static event Action LevelCompleted;
        // polissage de décembre 2026 : retours de jeu (télévision et téléphones)
        public static event Action<ChameleonCharacter> CamouflageLow, CamouflageExhausted, NeedsHelp;
        public static event Action<ChameleonCharacter, ChameleonCharacter> AllyPushed;          // poussé, Caléo
        public static event Action<ChameleonCharacter, PowerType, int> PowerHit;               // qui, pouvoir, nombre de cibles touchées

        public static void RaiseFell(ChameleonCharacter c) => CharacterFell?.Invoke(c);
        public static void RaiseRespawned(ChameleonCharacter c) => CharacterRespawned?.Invoke(c);
        public static void RaiseRescued(ChameleonCharacter saved, ChameleonCharacter rescuer) => CharacterRescued?.Invoke(saved, rescuer);
        public static void RaisePowerUsed(ChameleonCharacter c, PowerType p) => PowerUsed?.Invoke(c, p);
        public static void RaiseShieldAbsorbed(ChameleonCharacter target, ChameleonCharacter guardian) => ShieldAbsorbed?.Invoke(target, guardian);
        public static void RaiseDetected(ChameleonCharacter c) => CharacterDetected?.Invoke(c);
        public static void RaisePalierStarted(int index, string title) => PalierStarted?.Invoke(index, title);
        public static void RaisePalierCompleted(int index, string title) => PalierCompleted?.Invoke(index, title);
        public static void Notify(string text, Color color)
        {
            Notification?.Invoke(text, color);
            NotificationCenter.Post(NoticeKind.Info, text, color);
        }
        public static void RaiseAffection(float value) => AffectionChanged?.Invoke(value);
        public static void RaiseLevelCompleted() => LevelCompleted?.Invoke();
        public static void RaiseCamouflageLow(ChameleonCharacter c) => CamouflageLow?.Invoke(c);
        public static void RaiseCamouflageExhausted(ChameleonCharacter c) => CamouflageExhausted?.Invoke(c);
        public static void RaiseNeedsHelp(ChameleonCharacter c) => NeedsHelp?.Invoke(c);
        public static void RaiseAllyPushed(ChameleonCharacter ally, ChameleonCharacter by) => AllyPushed?.Invoke(ally, by);
        public static void RaisePowerHit(ChameleonCharacter by, PowerType p, int targets) => PowerHit?.Invoke(by, p, targets);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ResetAll()
        {
            CharacterFell = null; CharacterRespawned = null; CharacterRescued = null; PowerUsed = null;
            ShieldAbsorbed = null; CharacterDetected = null; PalierStarted = null; PalierCompleted = null;
            Notification = null; AffectionChanged = null; LevelCompleted = null;
            AffectionGauge.Reset();
        }
    }

    /// <summary>
    /// Jauge d'attachement (0 à 100), gagnée sur toute la campagne par les gestes d'entraide, pondérés par le profil. Chaque map lui
    /// ouvre un palier de plus ; elle ne peut pas dépasser <see cref="BeforeReunion"/> en jeu. Les derniers points ne viennent que des
    /// quatre frères réunis à la toute fin du niveau 4 (<see cref="Unite"/>) : 100 % = fusion, jamais avant.
    /// Dernière map : la jauge suit aussi la progression réelle (<see cref="Follow"/>). Elle monte à chaque étape réussie, et n'atteint
    /// <see cref="BeforeReunion"/> que lorsque toutes les épreuves sont finies, quelle que soit l'entraide.
    /// </summary>
    public static class AffectionGauge
    {
        public const float Max = 100f, BeforeReunion = 96f;
        public static float Value { get; private set; }
        /// <summary>Valeur que l'entraide peut atteindre au plus dans la map en cours.</summary>
        public static float Cap { get; private set; } = BeforeReunion;
        public static bool IsFull => Value >= Max;

        const float Ahead = 6f;                              // l'entraide peut devancer un peu la progression, jamais la remplacer
        static int level = -1;
        static float atStart;
        static int united;

        /// <summary>
        /// Début d'une map (rang dans la campagne, -1 hors campagne). Map suivante : la jauge continue ; même map recommencée : elle
        /// revient à sa valeur d'arrivée ; tout autre départ est une nouvelle partie, à zéro. Renvoie vrai pour une nouvelle partie.
        /// </summary>
        public static bool BeginLevel(int index, int count)
        {
            bool again = index >= 0 && index == level, next = index > 0 && index == level + 1;
            Value = again ? atStart : next ? Mathf.Min(Value, BeforeReunion) : 0f;
            level = index;
            united = 0;
            atStart = Value;
            Cap = index < 0 ? BeforeReunion : BeforeReunion * (index + 1) / Mathf.Max(1, count);
            return !again && !next;
        }

        public static void Add(float amount, ChameleonCharacter by)
        {
            if (IsFull) return;
            float weight = by != null && by.Definition != null ? by.Definition.profile.entraide / 3f : 1f;
            Value = Mathf.Clamp(Value + amount * weight, 0f, Cap);
            GameEvents.RaiseAffection(Value);
        }

        /// <summary>Dernière map : part des épreuves réussies (0 à 1). La jauge monte jusque-là ; elle ne redescend jamais.</summary>
        public static void Follow(float progress)
        {
            if (IsFull || united > 0) return;
            float reached = Mathf.Lerp(Mathf.Min(atStart, BeforeReunion), BeforeReunion, Mathf.Clamp01(progress));
            Cap = Mathf.Max(Value, progress < 1f ? Mathf.Min(BeforeReunion - 2f, reached + Ahead) : BeforeReunion);
            if (Value > reached - 0.05f) return;
            Value = reached;
            GameEvents.RaiseAffection(Value);
        }

        /// <summary>
        /// Toutes les épreuves finies et les quatre réunis : chacun apporte sa part des derniers points (0 à 4 parts). Si l'un s'éloigne,
        /// la sienne repart. Quatre parts = 100 %.
        /// </summary>
        public static void Unite(int parts)
        {
            parts = Mathf.Clamp(parts, 0, 4);
            if (parts == united || Value < BeforeReunion - 0.01f) return;
            united = parts;
            Value = Mathf.Lerp(BeforeReunion, Max, parts / 4f);
            GameEvents.RaiseAffection(Value);
        }

        /// <summary>Filet : le lien est complet (appelé par la cinématique de fusion, qui ne démarre déjà qu'à 100 %).</summary>
        public static void CompleteByReunion()
        {
            if (IsFull) return;
            Value = Max;
            GameEvents.RaiseAffection(Value);
        }

        public static void Reset()
        {
            Value = atStart = 0f;
            level = -1;
            united = 0;
            Cap = BeforeReunion;
        }
    }

    /// <summary>Registre statique d'objets de jeu (dangers, indices, cibles de langue…), sans recherche coûteuse dans la scène.</summary>
    public static class Registry<T> where T : class
    {
        static readonly List<T> items = new List<T>();
        public static IReadOnlyList<T> All => items;
        public static void Add(T item) { if (item != null && !items.Contains(item)) items.Add(item); }
        public static void Remove(T item) => items.Remove(item);
        public static void Clear() => items.Clear();
    }

    /// <summary>Couches physiques du projet (créées par « Chaméléo > Configurer le projet »).</summary>
    public static class Layers
    {
        public const string CharacterName = "Character";
        public const string GroundName = "Ground";
        public const string GameplayName = "Gameplay";
        public const string WaterName = "Water";
        public const string OccluderName = "Estompage";

        public static int Character => Resolve(CharacterName);
        public static int Ground => Resolve(GroundName);
        public static int Gameplay => Resolve(GameplayName);
        /// <summary>Grands décors (arbres géants) testés précisément par la caméra de groupe ; ni sol, ni obstacle pour les caméléons.</summary>
        public static int Occluder => LayerMask.NameToLayer(OccluderName);   // -1 si la couche n'existe pas : rien n'est désactivé
        public static int Water => Resolve(WaterName);

        /// <summary>Tout ce sur quoi on peut marcher ou se cogner (sans personnages, eau ni déclencheurs).</summary>
        public static int SolidMask
        {
            get
            {
                int mask = ~0;
                int c = LayerMask.NameToLayer(CharacterName), w = LayerMask.NameToLayer(WaterName);
                if (c >= 0) mask &= ~(1 << c);
                if (w >= 0) mask &= ~(1 << w);
                mask &= ~(1 << 2); // Ignore Raycast
                int o = LayerMask.NameToLayer(OccluderName);
                if (o >= 0) mask &= ~(1 << o);   // collisions d'estompage de la caméra : ni sol ni obstacle
                return mask;
            }
        }

        static int Resolve(string name)
        {
            int layer = LayerMask.NameToLayer(name);
            return layer >= 0 ? layer : 0;
        }
    }
}

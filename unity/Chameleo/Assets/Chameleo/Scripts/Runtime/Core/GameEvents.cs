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

    /// <summary>Jauge d'affection coopérative (0 à 100). Les gestes d'entraide la remplissent, pondérés par le profil.</summary>
    public static class AffectionGauge
    {
        public const float Max = 100f;
        public static float Value { get; private set; }

        public static void Add(float amount, ChameleonCharacter by)
        {
            float weight = by != null && by.Definition != null ? by.Definition.profile.entraide / 3f : 1f;
            Value = Mathf.Clamp(Value + amount * weight, 0f, Max);
            GameEvents.RaiseAffection(Value);
        }

        public static void Reset() => Value = 0f;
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

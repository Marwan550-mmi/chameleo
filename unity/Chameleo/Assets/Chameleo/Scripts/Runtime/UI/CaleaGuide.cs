using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Nature d'une intervention de Caléa (règle les délais et l'apparence, jamais le personnage qui parle).</summary>
    public enum GuideKind { Tutorial, Objective, Hint, Tip, Reminder, Warning }

    /// <summary>
    /// Les deux voix qui guident l'équipe (rôles fixés en décembre 2026, identiques sur les quatre maps) :
    /// CALÉA, la Vigilante (bleue), avertit des DANGERS (<see cref="GuideKind.Warning"/>) : ennemis, pièges, plateformes fragiles, menaces ;
    /// CALÉANE, la Rêveuse (violette), aide à trouver les SOLUTIONS : premières explications, objectif, pistes, indices de plus en plus
    /// précis quand l'équipe bloque, sans jamais résoudre à sa place. Les deux rôles ne se mélangent jamais.
    /// Tout passe par <see cref="Say"/> ; aucun autre personnage ne donne d'indication.
    /// Règles : une intervention à la fois (au moins <see cref="Gap"/> s entre deux, sauf alerte), jamais la même phrase deux fois de
    /// suite, au plus <see cref="MaxRepeats"/> fois la même indication, et plus du tout une fois la notion comprise
    /// (<see cref="MarkUnderstood"/>). À ne pas confondre avec son pouvoir (Anticiper : bulles « ! » au-dessus des dangers).
    /// </summary>
    public static class CaleaGuide
    {
        public struct Line
        {
            public string key, text;
            public GuideKind kind;
            public CharacterId? to;
            public CharacterId speaker;
            public float time;
        }

        /// <summary>Qui parle : Caléa pour un danger, Caléane pour tout ce qui aide à progresser.</summary>
        public static CharacterId SpeakerFor(GuideKind kind) => kind == GuideKind.Warning ? CharacterId.Calea : CharacterId.Caleane;

        public const float Gap = 4f, WarningGap = 1.2f, DefaultCooldown = 30f, SameTextWindow = 25f, Stale = 12f;
        public const int MaxRepeats = 2, QueueSize = 3;

        static readonly Dictionary<string, float> lastByKey = new Dictionary<string, float>();
        static readonly Dictionary<string, int> countByKey = new Dictionary<string, int>();
        static readonly HashSet<string> understood = new HashSet<string>();
        static readonly List<Line> pending = new List<Line>();
        public static readonly List<Line> History = new List<Line>();
        static float lastTime = -100f;
        static string lastText;

        public static event Action<Line> Spoken;
        public static bool Enabled = true;
        public static int Count => History.Count;
        public static float LastTime => lastTime;

        static readonly string[] Names = { "Caléo", "Caléa", "Caléon", "Caléane" };
        static readonly string[] KeepCapital = { "Caléo", "Caléa", "Caléon", "Caléane", "Révéler", "Force", "Bouclier", "Anticiper" };

        /// <summary>Caléa prend la parole. <paramref name="to"/> : le frère à qui elle s'adresse (null = tout le monde).
        /// <paramref name="concept"/> : notion qui, une fois comprise, rend la phrase inutile. Renvoie faux si la phrase est écartée.</summary>
        public static bool Say(string key, string text, GuideKind kind = GuideKind.Tip, ChameleonCharacter to = null,
                               float cooldown = DefaultCooldown, string concept = null)
        {
            if (!Enabled || string.IsNullOrEmpty(text) || string.IsNullOrEmpty(key)) return false;
            // en jeu (HUD présent), aucun conseil d'office : l'équipe n'a qu'un indice par palier, si elle est bloquée (CaleaTutor)
            if (HUD.Current && kind != GuideKind.Warning) return false;
            if (concept != null && understood.Contains(concept)) return false;
            float now = Time.unscaledTime;
            if (lastByKey.TryGetValue(key, out float t) && now - t < cooldown) return false;
            countByKey.TryGetValue(key, out int n);
            if (n >= MaxRepeats && kind != GuideKind.Warning) return false;
            text = Address(to, text, SpeakerFor(kind));
            if (text == lastText && now - lastTime < SameTextWindow) return false;
            foreach (var p in pending) if (p.text == text) return false;
            lastByKey[key] = now;
            countByKey[key] = n + 1;
            var line = new Line { key = key, text = text, kind = kind, to = to ? to.Id : (CharacterId?)null, speaker = SpeakerFor(kind), time = now };
            float gap = kind == GuideKind.Warning ? WarningGap : Gap;
            if (pending.Count == 0 && now - lastTime >= gap) { Emit(line); return true; }
            if (kind == GuideKind.Warning) pending.Insert(0, line);
            else pending.Add(line);
            while (pending.Count > QueueSize) pending.RemoveAt(pending.Count - 1);
            return true;
        }

        /// <summary>Fait parler la phrase suivante de la file quand le délai est passé (appelé par le panneau du HUD).</summary>
        public static void Tick()
        {
            if (pending.Count == 0) return;
            float now = Time.unscaledTime;
            var next = pending[0];
            if (now - lastTime < (next.kind == GuideKind.Warning ? WarningGap : Gap)) return;
            pending.RemoveAt(0);
            if (now - next.time > Stale && next.kind != GuideKind.Objective) return;     // la situation a changé : phrase périmée
            next.time = now;
            Emit(next);
        }

        static void Emit(Line line)
        {
            lastTime = line.time;
            lastText = line.text;
            History.Add(line);
            if (History.Count > 400) History.RemoveAt(0);
            Spoken?.Invoke(line);
        }

        public static void MarkUnderstood(string concept) { if (!string.IsNullOrEmpty(concept)) understood.Add(concept); }
        public static bool IsUnderstood(string concept) => understood.Contains(concept);

        /// <summary>Nouvelle map : délais et file remis à zéro ; les notions comprises sont gardées pour toute la session.</summary>
        public static void ResetLevel()
        {
            lastByKey.Clear();
            countByKey.Clear();
            pending.Clear();
            lastText = null;
            lastTime = -100f;
        }

        public static void ResetAll()
        {
            ResetLevel();
            understood.Clear();
            History.Clear();
        }

        /// <summary>La voix s'adresse à un frère par son prénom (« Caléo, … ») ; à elle-même, elle parle directement (sans se nommer).</summary>
        public static string Address(ChameleonCharacter to, string text, CharacterId speaker = CharacterId.Caleane)
        {
            text = text.Trim();
            string self = speaker == CharacterId.Calea ? "Caléa" : "Caléane";
            foreach (var name in Names)
            {
                if (!text.StartsWith(name + " : ")) continue;
                text = text.Substring(name.Length + 3);
                return name == self ? Capital(text) : name + ", " + Lower(text);
            }
            if (!to || to.Id == speaker) return Capital(text);
            foreach (var name in Names) if (text.StartsWith(name)) return text;
            return to.DisplayName + ", " + Lower(text);
        }

        static string Capital(string s) => string.IsNullOrEmpty(s) ? s : char.ToUpper(s[0]) + s.Substring(1);

        static string Lower(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            foreach (var k in KeepCapital) if (s.StartsWith(k)) return s;
            return char.ToLower(s[0]) + s.Substring(1);
        }

        // ------------------------------------------------------------------ noms des commandes (selon la manette du joueur)

        public enum Control { Move, Jump, Tongue, Camouflage, Power }

        /// <summary>Touche du pouvoir à dessiner sur un bouton (« F », « Y ») ; null sur un téléphone (son bouton est une icône) ou pour un bot.</summary>
        public static string PowerKey(ChameleonCharacter c) =>
            c && (c.ActiveKind == ControllerKind.Keyboard || c.ActiveKind == ControllerKind.Gamepad) ? ControlName(c, Control.Power) : null;

        public static string ControlName(ChameleonCharacter c, Control control)
        {
            var kind = c ? c.ActiveKind : ControllerKind.Phone;
            string label = c && c.HumanInput != null ? c.HumanInput.Label : "";
            bool arrows = label.Contains("flèches");
            switch (kind)
            {
                case ControllerKind.Keyboard:
                    switch (control)
                    {
                        case Control.Move: return arrows ? "les flèches" : "Z Q S D";
                        case Control.Jump: return arrows ? "J" : "Espace";
                        case Control.Tongue: return arrows ? "K" : "E";
                        case Control.Power: return arrows ? "L" : "F";
                        default: return arrows ? "M (maintenu)" : "Maj gauche (maintenu)";
                    }
                case ControllerKind.Gamepad:
                    switch (control)
                    {
                        case Control.Move: return "le stick gauche";
                        case Control.Jump: return "A";
                        case Control.Tongue: return "X";
                        case Control.Power: return "Y";
                        default: return "LB (maintenu)";
                    }
                default:
                    switch (control)
                    {
                        case Control.Move: return "le stick";
                        case Control.Jump: return "le bouton Saut";
                        case Control.Tongue: return "le bouton Langue";
                        case Control.Power: return "le bouton Pouvoir";
                        default: return "le bouton Camouflage (maintenu)";
                    }
            }
        }
    }
}

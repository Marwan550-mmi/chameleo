using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    public enum NoticeKind { Info, Success, Alert, Failure, Dialogue, Joined, Left, Advice }

    // Advice : conseil, jamais écrit sur la télé (téléphone et tests seulement)
    /// <summary>
    /// Point d'entrée unique des messages affichés en jeu. Anti-doublon : un même message (ou une même clé) n'est pas reposté
    /// avant la fin de son délai. Le HUD est le seul abonné qui affiche ; les tests lisent les compteurs.
    /// </summary>
    public static class NotificationCenter
    {
        public readonly struct Notice
        {
            public readonly NoticeKind kind;
            public readonly string text, key;
            public readonly Color color;
            public Notice(NoticeKind kind, string text, Color color, string key) { this.kind = kind; this.text = text; this.color = color; this.key = key; }
        }

        public static event Action<Notice> Posted;
        static readonly Dictionary<string, float> recent = new Dictionary<string, float>();
        public static int PostedCount { get; private set; }
        public static int SuppressedCount { get; private set; }
        public static string LastText { get; private set; }

        /// <summary>Publie un message ; renvoie faux s'il a été ignoré comme doublon.</summary>
        public static bool Post(NoticeKind kind, string text, Color? color = null, string key = null, float cooldown = 4f)
        {
            if (string.IsNullOrEmpty(text)) return false;
            key = key ?? kind + ":" + text;
            float now = Time.unscaledTime;
            if (recent.TryGetValue(key, out float until) && now < until) { SuppressedCount++; return false; }
            recent[key] = now + cooldown;
            PostedCount++;
            LastText = text;
            Posted?.Invoke(new Notice(kind, text, color ?? Default(kind), key));
            return true;
        }

        static Color Default(NoticeKind kind) => kind == NoticeKind.Success ? UITheme.Success : kind == NoticeKind.Alert ? UITheme.Alert
                                               : kind == NoticeKind.Failure ? UITheme.Danger : UITheme.Info;

        /// <summary>Nouvelle partie : les délais anti-doublon repartent de zéro.</summary>
        public static void Reset() { recent.Clear(); PostedCount = SuppressedCount = 0; LastText = null; }
    }
}

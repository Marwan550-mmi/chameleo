using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Message ponctuel envoyé à un téléphone : vibration (1 légère, 2 moyenne, 3 forte), texte court, nature (couleur, icône).</summary>
    [Serializable]
    public class FeedbackMessage
    {
        public string t = "fx";
        public int v;
        public string m, k;
    }

    /// <summary>
    /// Retours sur les manettes des joueurs (décembre 2026) : un message court et une vibration différenciée, seulement pour le joueur
    /// concerné. Anti-répétition : au plus un retour toutes les <see cref="GameplayTuning.PhoneFeedbackGap"/> s par téléphone, et le même
    /// message pas avant <see cref="GameplayTuning.PhoneSameMessage"/> s. Le serveur des téléphones (PhoneLobby) relaie à la bonne connexion.
    /// </summary>
    public static class PhoneFeedback
    {
        public enum Strength { None = 0, Light = 1, Medium = 2, Strong = 3 }
        public const string Ok = "ok", Info = "info", Alert = "alerte", Danger = "danger", Help = "aide", Call = "appel";

        static readonly Dictionary<CharacterId, float> lastSent = new Dictionary<CharacterId, float>();
        static readonly Dictionary<string, float> lastText = new Dictionary<string, float>();
        public static event Action<CharacterId, FeedbackMessage> Sent;
        /// <summary>Derniers messages (contrôle dans les tests).</summary>
        public static readonly List<(CharacterId who, FeedbackMessage msg)> History = new List<(CharacterId, FeedbackMessage)>();

        /// <summary>Envoie un retour au téléphone du joueur qui tient ce caméléon (ignoré pour un bot ou un clavier).</summary>
        public static bool Send(ChameleonCharacter c, Strength strength, string text, string kind = Info, bool urgent = false)
        {
            if (!c || !c.IsHuman || c.ActiveKind != ControllerKind.Phone && c.ActiveKind != ControllerKind.Scripted) return false;
            float now = Time.unscaledTime;
            if (!urgent && lastSent.TryGetValue(c.Id, out float t) && now - t < GameplayTuning.PhoneFeedbackGap) return false;
            string key = c.Id + ":" + text;
            if (lastText.TryGetValue(key, out float tt) && now - tt < GameplayTuning.PhoneSameMessage) return false;
            lastSent[c.Id] = now;
            lastText[key] = now;
            var msg = new FeedbackMessage { v = (int)strength, m = text ?? "", k = kind };
            History.Add((c.Id, msg));
            if (History.Count > 200) History.RemoveAt(0);
            Sent?.Invoke(c.Id, msg);
            return true;
        }

        public static void Reset() { lastSent.Clear(); lastText.Clear(); History.Clear(); }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    public enum BubbleKind { Hint, Dialogue, Alert, Success, Failure }

    /// <summary>
    /// Bulle au-dessus d'un objet ou d'un caméléon. Chaque catégorie a son style dans une même famille (coins arrondis, liseré,
    /// pointe vers le personnage) : réplique d'un caméléon (couleur claire du personnage, texte sombre), indication (sombre, liseré
    /// or), alerte « ! » (pastille orange qui pulse), réussite (verte), échec (rouge doux). Une seule bulle par objet : une nouvelle
    /// remplace l'ancienne, jamais de pile.
    /// </summary>
    public class WorldBubble : MonoBehaviour
    {
        static readonly Dictionary<Transform, WorldBubble> active = new Dictionary<Transform, WorldBubble>();
        public static int ShownCount { get; private set; }
        public static string LastText { get; private set; }

        Transform anchor;
        float until, born, height;
        Text text;
        Image back, tail;
        Outline outline;

        public string Message => text ? text.text : "";
        public bool IsAlert { get; private set; }
        public BubbleKind Kind { get; private set; }

        /// <summary>Indication (style or) — compatibilité des appels existants.</summary>
        public static WorldBubble Show(Transform anchor, string message, Color color, float duration, float height = 1.9f)
            => Open(anchor, message, color, duration, height, BubbleKind.Hint);

        public static WorldBubble Show(Transform anchor, string message, BubbleKind kind, Color color, float duration, float height = 1.9f)
            => Open(anchor, message, color, duration, height, kind);

        /// <summary>Réplique d'un caméléon, dans sa couleur.</summary>
        public static WorldBubble Say(ChameleonCharacter c, string message, float duration = 1.8f)
            => c ? Open(c.transform, message, c.Definition.color, duration, 1.9f, BubbleKind.Dialogue) : null;

        public static WorldBubble ShowAlert(Transform anchor, float duration, float height = 1.6f)
            => Open(anchor, "!", UITheme.Alert, duration, height, BubbleKind.Alert);

        static WorldBubble Open(Transform anchor, string message, Color color, float duration, float height, BubbleKind kind)
        {
            if (!anchor) return null;
            if (active.TryGetValue(anchor, out var b) && b && b.Message == message && b.Kind == kind && Time.time < b.until)
            {
                b.until = Mathf.Max(b.until, Time.time + duration);       // même message : on prolonge, sans nouvelle apparition
                return b;
            }
            ShownCount++;
            LastText = message;
            if (!b) b = Create(anchor, height);
            b.Set(message, color, duration, kind);
            return b;
        }

        public static bool HasAlert(Transform anchor) => anchor && active.TryGetValue(anchor, out var b) && b && b.IsAlert && Time.time < b.until;

        static WorldBubble Create(Transform anchor, float height)
        {
            var go = new GameObject("Bulle_" + anchor.name, typeof(RectTransform), typeof(Canvas));
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 50;
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(420f, 130f);
            rt.localScale = Vector3.one * 0.012f;
            var b = go.AddComponent<WorldBubble>();
            b.anchor = anchor;
            b.height = height;
            b.tail = UIFactory.Panel(go.transform, "Pointe", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -46f), new Vector2(28f, 28f), Color.white, false);
            b.tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            b.back = UIFactory.Panel(go.transform, "Fond", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400f, 96f), Color.white);
            b.outline = b.back.gameObject.AddComponent<Outline>();
            b.outline.effectDistance = new Vector2(3f, -3f);
            b.text = UIFactory.Label(go.transform, "Texte", "", 42, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(390f, 96f), FontStyle.Bold);
            active[anchor] = b;
            return b;
        }

        void Set(string message, Color color, float duration, BubbleKind kind)
        {
            Kind = kind;
            IsAlert = kind == BubbleKind.Alert && message == "!";   // pastille « ! » ; une alerte écrite reste une bulle orange
            text.text = message;
            Color fill, ink, edge;
            switch (kind)
            {
                case BubbleKind.Dialogue: fill = Color.Lerp(color, Color.white, 0.72f); ink = Color.Lerp(color, Color.black, 0.7f); edge = color; break;
                case BubbleKind.Alert: fill = UITheme.Alert; ink = new Color(0.12f, 0.07f, 0.02f); edge = new Color(1f, 1f, 1f, 0.9f); break;
                case BubbleKind.Success: fill = new Color(0.12f, 0.3f, 0.16f, 0.95f); ink = new Color(0.8f, 1f, 0.82f); edge = UITheme.Success; break;
                case BubbleKind.Failure: fill = new Color(0.32f, 0.12f, 0.12f, 0.95f); ink = new Color(1f, 0.86f, 0.84f); edge = UITheme.Danger; break;
                default: fill = new Color(0.07f, 0.1f, 0.16f, 0.92f); ink = Color.white; edge = Color.Lerp(color, UITheme.Gold, 0.5f); break;
            }
            text.color = ink;
            text.fontSize = IsAlert ? 84 : 40;
            back.sprite = IsAlert ? UIFactory.Circle : UIFactory.Rounded;
            back.color = fill;
            tail.color = IsAlert ? new Color(0f, 0f, 0f, 0f) : fill;
            outline.effectColor = edge;
            float width = IsAlert ? 110f : Mathf.Clamp(message.Length * 21f + 60f, 170f, 900f);
            back.rectTransform.sizeDelta = new Vector2(width, IsAlert ? 110f : 92f);
            text.rectTransform.sizeDelta = new Vector2(width - 20f, 96f);
            until = Time.time + duration;
            born = Time.time;
        }

        void LateUpdate()
        {
            if (!anchor || Time.time > until)
            {
                if (anchor) active.Remove(anchor);
                Destroy(gameObject);
                return;
            }
            transform.position = anchor.position + Vector3.up * (height + (IsAlert ? Mathf.Sin(Time.time * 6f) * 0.08f : 0f));
            var cam = Camera.main;
            if (cam) transform.rotation = cam.transform.rotation;
            float age = Time.time - born;
            float pop = Mathf.Clamp01(age / 0.18f);
            float bounce = 1f + Mathf.Sin(pop * Mathf.PI) * 0.12f;
            float fade = Mathf.Clamp01((until - Time.time) / 0.3f);
            float zoom = cam ? Mathf.Clamp(Vector3.Distance(cam.transform.position, transform.position) / 22f, 0.8f, 2.4f) : 1f;
            float pulse = IsAlert ? 1f + Mathf.Sin(Time.time * 8f) * 0.06f : 1f;
            transform.localScale = Vector3.one * 0.012f * zoom * Mathf.Lerp(0.5f, 1f, pop) * bounce * pulse * Mathf.Lerp(0.85f, 1f, fade);
        }
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Bulle de texte au-dessus d'un objet du monde (« ! », « Trop lourd », indices).</summary>
    public class WorldBubble : MonoBehaviour
    {
        static readonly Dictionary<Transform, WorldBubble> active = new Dictionary<Transform, WorldBubble>();
        public static int ShownCount { get; private set; }
        public static string LastText { get; private set; }

        Transform anchor;
        float until, born, height;
        Text text;
        Image back;

        public string Message => text ? text.text : "";
        public bool IsAlert { get; private set; }

        public static WorldBubble Show(Transform anchor, string message, Color color, float duration, float height = 1.9f)
            => Open(anchor, message, color, duration, height, false);

        public static WorldBubble ShowAlert(Transform anchor, float duration, float height = 1.6f)
            => Open(anchor, "!", new Color(1f, 0.82f, 0.15f), duration, height, true);

        static WorldBubble Open(Transform anchor, string message, Color color, float duration, float height, bool alert)
        {
            if (!anchor) return null;
            ShownCount++;
            LastText = message;
            if (!active.TryGetValue(anchor, out var b) || !b) b = Create(anchor, height);
            b.Set(message, color, duration, alert);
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
            rt.sizeDelta = new Vector2(420f, 110f);
            rt.localScale = Vector3.one * 0.012f;
            var b = go.AddComponent<WorldBubble>();
            b.anchor = anchor;
            b.height = height;
            b.back = UIFactory.Panel(go.transform, "Fond", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(400f, 96f), new Color(0.08f, 0.1f, 0.16f, 0.85f));
            b.text = UIFactory.Label(go.transform, "Texte", "", 42, Color.white, TextAnchor.MiddleCenter,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(390f, 96f), FontStyle.Bold);
            active[anchor] = b;
            return b;
        }

        void Set(string message, Color color, float duration, bool alert)
        {
            IsAlert = alert;
            text.text = message;
            text.color = alert ? new Color(0.1f, 0.08f, 0.02f) : Color.white;
            text.fontSize = alert ? 84 : 40;
            back.sprite = alert ? UIFactory.Circle : UIFactory.Rounded;
            back.color = alert ? color : new Color(color.r * 0.35f, color.g * 0.35f, color.b * 0.35f, 0.88f);
            float width = alert ? 110f : Mathf.Clamp(message.Length * 21f + 50f, 160f, 900f);
            back.rectTransform.sizeDelta = new Vector2(width, alert ? 110f : 90f);
            text.rectTransform.sizeDelta = new Vector2(width - 16f, 96f);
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
            float pop = Mathf.Clamp01((Time.time - born) / 0.15f);
            float fade = Mathf.Clamp01((until - Time.time) / 0.3f);
            float zoom = cam ? Mathf.Clamp(Vector3.Distance(cam.transform.position, transform.position) / 22f, 0.8f, 2.4f) : 1f;
            transform.localScale = Vector3.one * 0.012f * zoom * Mathf.Lerp(0.6f, 1f, pop) * Mathf.Lerp(0.8f, 1f, fade);
        }
    }
}

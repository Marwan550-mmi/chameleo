using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Identité graphique commune : fond bleu nuit translucide, accent or, couleurs des caméléons en touches, coins arrondis,
    /// contour clair et ombre portée douce. Tailles pensées pour une télévision en 1920 × 1080 (marges de sécurité de 48 px).
    /// </summary>
    public static class UITheme
    {
        public static readonly Color Night = new Color(0.06f, 0.09f, 0.15f, 0.88f);
        public static readonly Color NightSoft = new Color(0.06f, 0.09f, 0.15f, 0.62f);
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.14f);
        public static readonly Color Gold = new Color(1f, 0.82f, 0.36f);
        public static readonly Color Text = new Color(0.96f, 0.98f, 1f);
        public static readonly Color TextSoft = new Color(0.78f, 0.86f, 0.95f);
        public static readonly Color Success = new Color(0.45f, 0.95f, 0.55f);
        public static readonly Color Alert = new Color(1f, 0.62f, 0.25f);
        public static readonly Color Danger = new Color(1f, 0.42f, 0.38f);
        public static readonly Color Info = new Color(0.45f, 0.75f, 1f);
        public const float SafeMargin = 48f;

        /// <summary>Panneau arrondi avec ombre portée et liseré clair.</summary>
        public static Image Card(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size, Color? color = null, float shadow = 6f)
        {
            var root = UIFactory.Rect(parent, name, anchor, anchor, pivot, position, size);
            var drop = UIFactory.Panel(root, "Ombre", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -shadow), Vector2.zero, new Color(0f, 0f, 0f, 0.35f));
            var body = UIFactory.Panel(root, "Fond", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, color ?? Night);
            var outline = body.gameObject.AddComponent<Outline>();
            outline.effectColor = Line;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
            drop.raycastTarget = body.raycastTarget = false;
            return body;
        }

        public static Image Icon(Transform parent, string name, Sprite sprite, Color color, Vector2 anchor, Vector2 position, float size)
        {
            var rt = UIFactory.Rect(parent, name, anchor, anchor, new Vector2(0.5f, 0.5f), position, new Vector2(size, size));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = true;
            return img;
        }

        // ------------------------------------------------------------------ icônes dessinées en code (aucune image à importer)

        static readonly Dictionary<string, Sprite> icons = new Dictionary<string, Sprite>();
        public static Sprite IconCheck => Get("check", (x, y) => Mathf.Max(Seg(x, y, 0.2f, 0.52f, 0.42f, 0.3f, 0.09f), Seg(x, y, 0.42f, 0.3f, 0.82f, 0.74f, 0.09f)));
        public static Sprite IconAlert => Get("alert", (x, y) => Mathf.Max(0f, Tri(x, y) - Mathf.Max(Seg(x, y, 0.5f, 0.42f, 0.5f, 0.66f, 0.06f), Disc(x, y, 0.5f, 0.28f, 0.065f))));
        public static Sprite IconStar => Get("star", Star);
        public static Sprite IconHeart => Get("heart", (x, y) => Mathf.Max(Mathf.Max(Disc(x, y, 0.34f, 0.62f, 0.2f), Disc(x, y, 0.66f, 0.62f, 0.2f)), Tri(1f - x, 1f - y * 1.05f + 0.1f, 0.5f)));
        public static Sprite IconInfo => Get("info", (x, y) => Mathf.Max(0f, Disc(x, y, 0.5f, 0.5f, 0.46f) - Mathf.Max(Seg(x, y, 0.5f, 0.24f, 0.5f, 0.52f, 0.07f), Disc(x, y, 0.5f, 0.7f, 0.075f))));
        public static Sprite IconRing => Get("ring", (x, y) => Mathf.Max(0f, Disc(x, y, 0.5f, 0.5f, 0.48f) - Disc(x, y, 0.5f, 0.5f, 0.36f)));
        public static Sprite IconDot => Get("dot", (x, y) => Disc(x, y, 0.5f, 0.5f, 0.46f));
        public static Sprite IconDrop => Get("drop", (x, y) => Mathf.Max(Disc(x, y, 0.5f, 0.38f, 0.28f), Tri(x, 1.18f - y, 0.62f) * (y > 0.4f ? 1f : 0f)));

        static Sprite Get(string key, System.Func<float, float, float> shape)
        {
            if (icons.TryGetValue(key, out var s) && s) return s;
            const int n = 96;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "T_Icone_" + key };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float a = 0f;
                    for (int sy = 0; sy < 2; sy++)                       // suréchantillonnage : bords nets
                        for (int sx = 0; sx < 2; sx++)
                            a += Mathf.Clamp01(shape((x + 0.25f + sx * 0.5f) / n, (y + 0.25f + sy * 0.5f) / n));
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, a / 4f));
                }
            tex.Apply();
            return icons[key] = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        static float Disc(float x, float y, float cx, float cy, float r) => Mathf.Clamp01((r - Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy))) * 96f);

        static float Seg(float x, float y, float ax, float ay, float bx, float by, float w)
        {
            Vector2 p = new Vector2(x, y), a = new Vector2(ax, ay), b = new Vector2(bx, by);
            float t = Mathf.Clamp01(Vector2.Dot(p - a, b - a) / (b - a).sqrMagnitude);
            return Mathf.Clamp01((w - Vector2.Distance(p, a + t * (b - a))) * 96f);
        }

        static float Tri(float x, float y, float top = 0.92f)
        {
            float half = 0.46f * (top - y) / Mathf.Max(0.01f, top - 0.1f);
            if (y < 0.1f || y > top) return 0f;
            return Mathf.Clamp01((half - Mathf.Abs(x - 0.5f)) * 96f);
        }

        static float Star(float x, float y)
        {
            float dx = x - 0.5f, dy = y - 0.5f;
            float a = Mathf.Atan2(dy, dx), r = Mathf.Sqrt(dx * dx + dy * dy);
            float k = Mathf.Cos(5f * a + Mathf.PI / 2f) * 0.5f + 0.5f;
            float edge = Mathf.Lerp(0.2f, 0.46f, Mathf.Pow(k, 2.5f));
            return Mathf.Clamp01((edge - r) * 96f);
        }
    }

    /// <summary>Animations d'interface réutilisables : apparition (fondu + léger rebond), disparition, glissement.</summary>
    public class UIPop : MonoBehaviour
    {
        CanvasGroup group;
        RectTransform rt;
        Vector2 home;
        float t, duration = 0.35f, from = 0.7f;
        bool hiding;
        public bool Visible => !hiding;

        public static UIPop On(GameObject go)
        {
            var p = go.GetComponent<UIPop>();
            if (!p) p = go.AddComponent<UIPop>();
            p.group = go.GetComponent<CanvasGroup>();
            if (!p.group) p.group = go.AddComponent<CanvasGroup>();
            p.rt = (RectTransform)go.transform;
            p.home = p.rt.anchoredPosition;
            return p;
        }

        public void Show(float scaleFrom = 0.7f, float time = 0.35f) { hiding = false; t = 0f; from = scaleFrom; duration = time; enabled = true; }
        public void Hide(float time = 0.3f) { if (hiding) return; hiding = true; t = 0f; duration = time; enabled = true; }

        void Update()
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / duration);
            if (!hiding)
            {
                float back = 1f + 2.2f * Mathf.Pow(k - 1f, 3f) + 1.2f * Mathf.Pow(k - 1f, 2f);   // léger dépassement puis retour
                rt.localScale = Vector3.one * Mathf.LerpUnclamped(from, 1f, back);
                group.alpha = Mathf.Clamp01(k * 2f);
            }
            else
            {
                rt.localScale = Vector3.one * Mathf.Lerp(1f, 0.92f, k);
                group.alpha = 1f - k;
            }
            if (k >= 1f) enabled = false;
        }
    }
}

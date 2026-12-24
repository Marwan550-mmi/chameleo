using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Chameleo.AR
{
    /// <summary>Petites briques d'interface aux couleurs et aux polices de Chaméléo (mêmes teintes que UITheme dans l'aventure).</summary>
    public static class Ui
    {
        public static readonly Color Jungle = Hex("0C2A29"), Deep = Hex("061918"), Soft = Hex("1B4A44"), Cream = Hex("FFF7E6"), Shade = Hex("EBDDC2"), Ink = Hex("1D2E2B"),
            InkSoft = Hex("5E706B"), PaperSoft = Hex("BFD4CB"), Sun = Hex("FFC83D"), Success = Hex("43C977"), Alert = Hex("FF9F2E"), Danger = Hex("FF6159");
        static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        public static Color A(Color c, float a) { c.a = a; return c; }

        static TMP_FontAsset display, body, icons;
        public static TMP_FontAsset Display => display ? display : display = Resources.Load<TMP_FontAsset>("Chameleo/Polices/Fredoka SDF");
        public static TMP_FontAsset Body => body ? body : body = Resources.Load<TMP_FontAsset>("Chameleo/Polices/Nunito SDF");
        public static TMP_FontAsset Icons => icons ? icons : icons = Resources.Load<TMP_FontAsset>("Chameleo/Polices/Icones SDF");

        static Sprite round, disc, ringSprite, vignette;
        public static Sprite Round => round ? round : round = Make(96, (x, y) => Edge(28f - RoundDist(x, y, 96, 28f)), 30);
        public static Sprite Disc => disc ? disc : disc = Make(256, (x, y) => Edge(126f - Mathf.Sqrt((x - 128) * (x - 128) + (y - 128) * (y - 128))), 0);
        public static Sprite RingSprite => ringSprite ? ringSprite : ringSprite = Make(256, (x, y) => { float d = Mathf.Sqrt((x - 128) * (x - 128) + (y - 128) * (y - 128)); return Mathf.Min(Edge(126f - d), Edge(d - 110f)); }, 0);
        public static Sprite Vignette => vignette ? vignette : vignette = Make(128, (x, y) => Mathf.Pow(Mathf.Clamp01(Mathf.Max(Mathf.Abs(x - 64f), Mathf.Abs(y - 64f)) / 64f), 5f), 0);
        static float Edge(float d) => Mathf.Clamp01(d + 0.5f);
        static float RoundDist(float x, float y, float s, float r)
        {
            float dx = Mathf.Max(r - x, x - (s - r), 0f), dy = Mathf.Max(r - y, y - (s - r), 0f);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }
        static Sprite Make(int n, Func<float, float, float> alpha, int border)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++) px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * alpha(x + 0.5f, y + 0.5f)));
            t.SetPixels32(px);
            t.Apply(false, true);
            return Sprite.Create(t, new Rect(0, 0, n, n), Vector2.one * 0.5f, 100, 0, SpriteMeshType.FullRect, Vector4.one * border);
        }

        /// <summary>Rectangle ancré : anchor = coin ou bord de référence (0..1), pos et size en unités 1920 × 1080.</summary>
        public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot ?? anchor;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        public static RectTransform Fill(Transform parent, string name)
        {
            var r = Box(parent, name, Vector2.zero, Vector2.zero, Vector2.zero);
            r.anchorMax = Vector2.one;
            return r;
        }

        public static Image Paint(RectTransform r, Color c, Sprite s = null, bool hit = false)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = s;
            i.color = c;
            i.raycastTarget = hit;
            if (s && s.border.x > 0f) i.type = Image.Type.Sliced;
            return i;
        }

        public static TextMeshProUGUI Text(Transform parent, string text, float size, Color c, Vector2 anchor, Vector2 pos, Vector2 box, TextAlignmentOptions align = TextAlignmentOptions.Center, bool title = false, bool icon = false)
        {
            var t = Box(parent, "Texte", anchor, pos, box).gameObject.AddComponent<TextMeshProUGUI>();
            t.font = icon ? Icons : title ? Display : Body;
            t.text = text;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            return t;
        }

        /// <summary>Ombre portée de l'aventure : texte lisible sur n'importe quelle image de caméra.</summary>
        public static void Shadow(TextMeshProUGUI t, bool title = true)
        {
            var m = Resources.Load<Material>(title ? "Chameleo/Polices/Fredoka SDF Ombre" : "Chameleo/Polices/Nunito SDF Ombre");
            if (m) t.fontSharedMaterial = m;
        }

        /// <summary>Contour sombre : pour les textes posés directement sur l'image, sans fond (points de dégâts).</summary>
        public static void Outline(TextMeshProUGUI t)
        {
            var m = Resources.Load<Material>("Chameleo/Polices/Fredoka SDF Contour");
            if (m) t.fontSharedMaterial = m;
        }

        public static Btn Button(Transform parent, string label, Vector2 anchor, Vector2 pos, Vector2 size, Action click, bool primary = false, float font = 32f)
        {
            var r = Box(parent, label, anchor, pos, size);
            var b = r.gameObject.AddComponent<Btn>();
            b.Back = Paint(r, primary ? Sun : Cream, Round, true);
            b.Label = Text(r, label, font, Ink, Vector2.one * 0.5f, Vector2.zero, size - new Vector2(24f, 0f), TextAlignmentOptions.Center, true);
            b.Click = click;
            return b;
        }

        public static TMP_InputField Input(Transform parent, string hint, Vector2 anchor, Vector2 pos, Vector2 size, int limit)
        {
            var r = Box(parent, hint, anchor, pos, size);
            Paint(r, Cream, Round, true);
            var f = r.gameObject.AddComponent<TMP_InputField>();
            var view = Fill(r, "Vue");
            view.offsetMin = new Vector2(24f, 4f);
            view.offsetMax = new Vector2(-24f, -4f);
            view.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI T(string s, Color c)
            {
                var t = Text(view, s, 34f, c, Vector2.zero, Vector2.zero, Vector2.zero, TextAlignmentOptions.MidlineLeft);
                t.rectTransform.anchorMax = Vector2.one;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                return t;
            }
            f.textViewport = view;
            f.placeholder = T(hint, InkSoft);
            f.textComponent = T("", Ink);
            f.characterLimit = limit;
            f.customCaretColor = true;
            f.caretColor = Ink;
            return f;
        }
    }

    /// <summary>Bouton tactile : retour immédiat à l'appui, action au relâchement ; appui prolongé suivi pour la langue-grappin.</summary>
    public class Btn : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public Action Click;
        public Action<float> Released;                 // durée de l'appui (s)
        public Image Back;
        public TextMeshProUGUI Label;
        public float HeldSince { get; private set; } = -1f;
        public float Held => HeldSince < 0f ? 0f : Time.unscaledTime - HeldSince;
        bool on = true;
        CanvasGroup group;

        public bool Enabled
        {
            get => on;
            set { on = value; if (!group) group = gameObject.AddComponent<CanvasGroup>(); group.alpha = value ? 1f : 0.45f; }
        }

        public void OnPointerDown(PointerEventData e) { if (on) HeldSince = Time.unscaledTime; }
        public void OnPointerExit(PointerEventData e) { if (Released == null) HeldSince = -1f; }
        public void OnPointerUp(PointerEventData e)
        {
            if (HeldSince < 0f) return;
            float h = Held;
            HeldSince = -1f;
            if (Released != null) { Released(h); return; }
            AudioManager.PlayUI(Sfx.UiSelect, 0.6f);
            Click?.Invoke();
        }
        void OnDisable() => HeldSince = -1f;
        void Update() => transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * (HeldSince >= 0f ? 0.93f : 1f), 1f - Mathf.Exp(-25f * Time.unscaledDeltaTime));
    }
}

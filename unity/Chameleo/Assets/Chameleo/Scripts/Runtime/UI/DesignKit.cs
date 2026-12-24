using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Outils des écrans « accueil » et « choix du caméléon » (refonte du 18/12) : on reprend la maquette au pixel près.
    /// Tout se place dans une scène de 1920 × 1080 avec les coordonnées de la maquette (x, y depuis le coin haut gauche),
    /// avec les vrais rendus des caméléons et des décors fournis par l'équipe (Resources/Chameleo/Accueil).
    /// </summary>
    public static class DesignKit
    {
        public static readonly Color Deep = Hex("061918"), Cream = Hex("FFF7E6"), Ink = Hex("1D2E2B"), Soft = Hex("BFD4CB"),
            Muted = Hex("5E706B"), Sun = Hex("FFC83D"), SunDark = Hex("E2950E"), Alert = Hex("FF9F2E"), Pollen = Hex("FFE9A8");

        /// <summary>Couleur et couleur claire de chaque caméléon (Caléo, Caléa, Caléon, Caléane), comme dans la maquette.</summary>
        public static readonly Color[] Main = { Hex("FF851F"), Hex("388CFF"), Hex("4CD959"), Hex("A861FA") };
        public static readonly Color[] Light = { Hex("FFA357"), Hex("6AA9FF"), Hex("83FF8E"), Hex("C18AFF") };
        static readonly string[] Files = { "Caleo", "Calea", "Caleon", "Caleane" };
        public static readonly string[] Shapes = { "●", "▲", "■", "◆" };

        public static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out var c); return c; }
        public static Color A(Color c, float a) { c.a = a; return c; }
        public static Color Gray(float v) => new Color(v, v, v, 1f);

        public static Sprite Art(string file) => UIFactory.ArtSprite("Chameleo/Accueil/" + file);
        public static Sprite Pose(int i) => Art("Pose_" + Files[i]);
        public static Sprite Idle(int i) => Art("Idle_" + Files[i]);

        /// <summary>Scène 1920 × 1080 centrée (marges du 16:10 ou du 21:9 de part et d'autre).</summary>
        public static RectTransform Scene(Transform parent)
        {
            var rt = new GameObject("Scene_1920x1080", typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(1920f, 1080f);
            return rt;
        }

        /// <summary>La même, pour un décor : agrandie jusqu'aux bords de l'écran s'il n'est pas en 16:9.</summary>
        public static RectTransform Backdrop(Transform parent)
        {
            var rt = Scene(parent);
            rt.gameObject.AddComponent<CoverScreen>();
            return rt;
        }

        /// <summary>Rectangle aux coordonnées de la maquette (coin haut gauche).</summary>
        public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
        {
            var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            Place(rt, x, y, w, h);
            return rt;
        }

        public static void Place(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
        }

        public static RectTransform Fill(Transform parent, string name, float inset = 0f) => UIFactory.Stretch(parent, name, inset);

        public static Image Img(Transform parent, string name, Sprite sprite, Color color, float x, float y, float w, float h, bool sliced = false)
        {
            var img = Box(parent, name, x, y, w, h).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sliced) img.type = Image.Type.Sliced;
            return img;
        }

        public static Image FillImg(Transform parent, string name, Sprite sprite, Color color, float inset = 0f)
        {
            var img = Fill(parent, name, inset).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Rectangle arrondi plein (rayon en px de la maquette).</summary>
        public static Image Round(Transform parent, string name, Color color, float radius, float x, float y, float w, float h)
            => Img(parent, name, UISprites.Rounded(radius), color, x, y, w, h, true);

        /// <summary>Contour d'un rectangle arrondi (bordures des emplacements, touches du clavier, places libres).</summary>
        public static Sprite Outline(float radius, float width)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(radius), 2, 96);
            float wd = Mathf.Max(1f, width);
            int size = r * 2 + 4;
            return UISprites.Get($"contour{r}_{wd}", () => UISprites.Make(size, size, (x, y) =>
            {
                float d = RoundedDistance(x, y, size, r);
                return Mathf.Clamp01(0.5f - d) * Mathf.Clamp01(d + wd + 0.5f);
            }, r + 2));
        }

        static float RoundedDistance(float x, float y, int size, float r)
        {
            float h = size * 0.5f - 2f;
            float qx = Mathf.Abs(x - size * 0.5f) - (h - r), qy = Mathf.Abs(y - size * 0.5f) - (h - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        /// <summary>
        /// Dégradé linéaire (comme linear-gradient en CSS) : arrêts (position 0–1, couleur) de gauche à droite, ou de haut en bas.
        /// </summary>
        public static Sprite Linear(string key, bool horizontal, params (float at, Color c)[] stops)
        {
            return UISprites.Get("lineaire_" + key, () =>
            {
                const int N = 256;
                var tex = new Texture2D(horizontal ? N : 1, horizontal ? 1 : N, TextureFormat.RGBA32, false)
                    { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "UI_Degrade_" + key };
                var px = new Color[N];
                for (int i = 0; i < N; i++)
                {
                    float t = i / (N - 1f);
                    Color c = stops[0].c;
                    for (int s = 0; s < stops.Length - 1; s++)
                        if (t >= stops[s].at && t <= stops[s + 1].at)
                        {
                            float k = Mathf.InverseLerp(stops[s].at, stops[s + 1].at, t);
                            c = Color.Lerp(stops[s].c, stops[s + 1].c, k);
                            break;
                        }
                    if (t > stops[stops.Length - 1].at) c = stops[stops.Length - 1].c;
                    px[horizontal ? i : N - 1 - i] = c;    // textures : y = 0 en bas
                }
                tex.SetPixels(px);
                tex.Apply(false, true);
                return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            });
        }

        /// <summary>Halo radial (radial-gradient « closest-side ») : couleur au centre, transparent au bord.</summary>
        public static Sprite Radial => UISprites.Get("radial_lineaire", () => UISprites.Make(128, 128, (x, y) =>
            Mathf.Clamp01(1f - Mathf.Sqrt((x - 64f) * (x - 64f) + (y - 64f) * (y - 64f)) / 64f), 0));

        public static TMP_Text Text(Transform parent, string name, string text, bool display, float size, Color color, float x, float y, float w, float h,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool bold = true)
        {
            var rt = Box(parent, name, x, y, w, h);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = display ? UITheme.DisplayFont : UITheme.BodyFont;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = bold && !display ? FontStyles.Bold : FontStyles.Normal;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            t.text = text;
            return t;
        }

        public static TMP_Text Icon(Transform parent, string glyph, float size, Color color, float cx, float cy)
        {
            var t = UIFactory.Icon(parent, "Icone", glyph, size, color, new Vector2(0f, 1f), Vector2.zero);
            var rt = t.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(cx, -cy);
            return t;
        }

        public static float Width(TMP_Text t) => t.GetPreferredValues(t.text, 4000f, 0f).x;

        /// <summary>Pastille de texte (padding horizontal) dont la largeur suit le texte ; renvoie la largeur posée.</summary>
        public static float Pill(Transform parent, string name, string text, float x, float y, float h, float padX, float size, Color bg, Color fg,
            bool outline = false, float radius = -1f)
        {
            if (radius < 0f) radius = h * 0.5f;
            var box = Box(parent, name, x, y, 10f, h);
            var img = box.gameObject.AddComponent<Image>();
            img.sprite = outline ? Outline(radius, 2f) : UISprites.Rounded(radius);
            img.type = Image.Type.Sliced;
            img.color = bg;
            img.raycastTarget = false;
            var t = Text(box, "Texte", text, false, size, fg, padX, 0f, 10f, h, TextAlignmentOptions.Left);
            t.rectTransform.anchorMin = new Vector2(0f, 0f);
            t.rectTransform.anchorMax = new Vector2(0f, 1f);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            t.rectTransform.anchoredPosition = new Vector2(padX, 0f);
            float w = Width(t);
            t.rectTransform.sizeDelta = new Vector2(w + 2f, 0f);
            box.sizeDelta = new Vector2(w + padX * 2f, h);
            return w + padX * 2f;
        }

        /// <summary>Logo du jeu (même traitement que la maquette : une syllabe par caméléon, épais contour crème, ombre portée).</summary>
        public static TMP_Text Logo(Transform parent, float x, float y, float size)
        {
            var roster = CharacterRoster.Load();
            string H(int i) => "#" + ColorUtility.ToHtmlStringRGB(Main[i]);
            var t = Text(parent, "Logo", $"<color={H(0)}>Cha</color><color={H(1)}>mé</color><color={H(2)}>lé</color><color={H(3)}>o</color>",
                true, size, Color.white, x, y, 1000f, size * 1.1f, TextAlignmentOptions.TopLeft, false);
            t.characterSpacing = -1.2f;
            t.extraPadding = true;
            var preset = UITheme.Material(TextRole.Hero, TextFx.Outline);
            if (preset)
            {
                var m = new Material(preset) { name = "Logo_Contour_Creme" };
                m.EnableKeyword("OUTLINE_ON");
                m.EnableKeyword("UNDERLAY_ON");
                m.SetColor("_OutlineColor", Cream);
                m.SetFloat("_OutlineWidth", 0.32f);
                m.SetFloat("_FaceDilate", 0.3f);
                m.SetColor("_UnderlayColor", A(Deep, 0.6f));
                m.SetFloat("_UnderlayOffsetX", 0f);
                m.SetFloat("_UnderlayOffsetY", -1f);
                m.SetFloat("_UnderlayDilate", 0.62f);
                m.SetFloat("_UnderlaySoftness", 0f);
                t.fontSharedMaterial = m;
            }
            return t;
        }

        /// <summary>Courbe « cubic-bezier(.2, .8, .2, 1) » de la maquette (sortie très douce), approchée.</summary>
        public static float Out(float k) { k = Mathf.Clamp01(k); return 1f - Mathf.Pow(1f - k, 3.2f); }

        /// <summary>Saut d'entrée d'un caméléon (keyframes « hop ») : de +90 px et transparent, au-dessus de -14 px à 60 %, puis posé.</summary>
        public static float HopOffset(float k, out float alpha)
        {
            k = Mathf.Clamp01(k);
            if (k < 0.6f) { float a = Out(k / 0.6f); alpha = a; return Mathf.Lerp(-90f, 14f, a); }
            alpha = 1f;
            return Mathf.Lerp(14f, 0f, Out((k - 0.6f) / 0.4f));
        }

        /// <summary>Lissage exponentiel indépendant de la cadence (transitions de 0,55 s de la maquette).</summary>
        public static float Smooth(float speed = 7f) => 1f - Mathf.Exp(-Time.unscaledDeltaTime * speed);
    }

    /// <summary>Pollen lumineux qui flotte (keyframes « pollen » de la maquette).</summary>
    public sealed class DesignPollen
    {
        readonly List<(RectTransform rt, CanvasGroup g, Vector2 home, float d, float delay)> flies = new List<(RectTransform, CanvasGroup, Vector2, float, float)>();

        public DesignPollen(Transform parent, int[,] seed)
        {
            for (int i = 0; i < seed.GetLength(0); i++)
            {
                float s = 4 + (i % 3) * 2;
                var box = DesignKit.Box(parent, "Pollen_" + i, seed[i, 0], seed[i, 1], s, s);
                DesignKit.FillImg(box, "Halo", DesignKit.Radial, DesignKit.A(DesignKit.Pollen, 0.55f), -s * 1.6f);
                DesignKit.FillImg(box, "Grain", UISprites.Circle, DesignKit.Pollen);
                flies.Add((box, box.gameObject.AddComponent<CanvasGroup>(), box.anchoredPosition, 5 + (i % 4), (i * 0.37f) % 3f));
            }
        }

        public void Tick(float t)
        {
            foreach (var f in flies)
            {
                float k = UIMotion.Reduced ? 0f : 0.5f - 0.5f * Mathf.Cos(Mathf.Max(0f, t - f.delay) / f.d * Mathf.PI * 2f);
                f.rt.anchoredPosition = f.home + new Vector2(16f * k, 34f * k);
                f.g.alpha = Mathf.Lerp(1f, 0.25f, k);
            }
        }
    }
}

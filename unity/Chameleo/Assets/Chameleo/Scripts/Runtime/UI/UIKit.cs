using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Fabrique des composants de l'interface (UGUI construit en code, TextMeshPro pour tous les textes).
    /// Tous les écrans passent par elle : mêmes surfaces, mêmes typographies, mêmes icônes, mêmes ombres.
    /// </summary>
    public static class UIFactory
    {
        public static Sprite Rounded => UISprites.Rounded(UITheme.RadiusM);
        public static Sprite Circle => UISprites.Circle;

        // ------------------------------------------------------------------ structure

        public static Canvas ScreenCanvas(string name, int order, Transform parent = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            if (parent) go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = order;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;    // 16:9 garanti visible, marges conservées en 16:10 ou 21:9
            return canvas;
        }

        /// <summary>Sous-canevas : isole les éléments qui changent souvent (jauges, compteurs) pour limiter les reconstructions.</summary>
        public static Canvas SubCanvas(Transform parent, string name)
        {
            var rt = Stretch(parent, name);
            var c = rt.gameObject.AddComponent<Canvas>();
            rt.gameObject.AddComponent<GraphicRaycaster>();
            c.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1 | AdditionalCanvasShaderChannels.Normal | AdditionalCanvasShaderChannels.Tangent;
            return c;
        }

        public static RectTransform Rect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        /// <summary>Élément ancré en un point (coin, bord ou centre) : ancre = pivot.</summary>
        public static RectTransform Node(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size) =>
            Rect(parent, name, anchor, anchor, anchor, position, size);

        public static RectTransform Stretch(Transform parent, string name, float inset = 0f)
        {
            var rt = Rect(parent, name, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            return rt;
        }

        public static CanvasGroup Group(Component c)
        {
            var g = c.GetComponent<CanvasGroup>();
            if (!g) g = c.gameObject.AddComponent<CanvasGroup>();
            g.interactable = false;
            g.blocksRaycasts = false;
            return g;
        }

        // ------------------------------------------------------------------ surfaces

        public static Image Panel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 position, Vector2 size, Color color, bool roundedCorners = true)
        {
            var rt = Rect(parent, name, anchorMin, anchorMax, pivot, position, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.color = color;
            if (roundedCorners) { img.sprite = Rounded; img.type = Image.Type.Sliced; }
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// Surface arrondie avec ombre douce : le conteneur <paramref name="name"/> porte la position (à animer),
        /// l'image renvoyée est le fond (y placer le contenu).
        /// </summary>
        public static Image Surface(Transform parent, string name, Vector2 anchor, Vector2 position, Vector2 size, Color color, float radius = UITheme.RadiusM, bool shadow = true)
        {
            var box = Node(parent, name, anchor, position, size);
            if (shadow)
            {
                var sh = Stretch(box, "Ombre", -UITheme.ShadowBlur);
                sh.anchoredPosition = UITheme.ShadowOffset;
                var si = sh.gameObject.AddComponent<Image>();
                si.sprite = UISprites.SoftShadow(radius, UITheme.ShadowBlur);
                si.type = Image.Type.Sliced;
                si.color = UITheme.Shadow;
                si.raycastTarget = false;
            }
            var body = Stretch(box, "Fond").gameObject.AddComponent<Image>();
            body.sprite = UISprites.Rounded(radius);
            body.type = Image.Type.Sliced;
            body.color = color;
            body.raycastTarget = false;
            return body;
        }

        /// <summary>Contour arrondi (sélection, focus) dessiné derrière une surface, légèrement plus grand.</summary>
        public static Image Ring(Transform surfaceBox, float radius, float width, Color color)
        {
            var rt = Stretch(surfaceBox, "Contour", -width);
            // juste derrière le fond, avec ou sans ombre : un bouton sans ombre (« Ghost ») gardait le contour plein par-dessus
            // son fond, et le focus le recouvrait d'une pastille jaune sans texte ni icône
            var body = surfaceBox.Find("Fond");
            rt.SetSiblingIndex(body ? body.GetSiblingIndex() : Mathf.Min(1, surfaceBox.childCount - 1));
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UISprites.Rounded(radius + width);
            img.type = Image.Type.Sliced;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image Disc(Transform parent, string name, float size, Color color, Vector2 anchor, Vector2 position)
        {
            var img = Node(parent, name, anchor, position, new Vector2(size, size)).gameObject.AddComponent<Image>();
            img.sprite = UISprites.Circle;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Jauge circulaire (recharge d'un pouvoir) : anneau rempli dans le sens horaire depuis le haut.</summary>
        public static Image RadialGauge(Transform parent, string name, float size, float thickness, Color color, Vector2 anchor, Vector2 position)
        {
            var img = Node(parent, name, anchor, position, new Vector2(size, size)).gameObject.AddComponent<Image>();
            img.sprite = UISprites.Ring(thickness);
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Radial360;
            img.fillOrigin = (int)Image.Origin360.Top;
            img.fillClockwise = true;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        public static Image Picture(Transform parent, string name, Sprite sprite, Vector2 anchor, Vector2 position, Vector2 size, bool preserveAspect = false)
        {
            var img = Node(parent, name, anchor, position, size).gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = preserveAspect;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Voile dégradé au bord haut ou bas de l'écran (lisibilité du texte posé sur la 3D).</summary>
        public static Image EdgeShade(Transform parent, string name, bool top, float height, Color color)
        {
            var img = Picture(parent, name, UISprites.Gradient, new Vector2(0.5f, top ? 1f : 0f), Vector2.zero, new Vector2(4000f, height));
            img.color = color;
            if (top)
            {
                var r = img.rectTransform;
                r.pivot = new Vector2(0.5f, 0.5f);
                r.anchoredPosition = new Vector2(0f, -height * 0.5f);
                r.localScale = new Vector3(1f, -1f, 1f);       // retourné autour de son centre : reste dans l'écran
            }
            return img;
        }

        // ------------------------------------------------------------------ textes et icônes

        public static TMP_Text Text(Transform parent, string name, string text, TextRole role, Color color, TextAlignmentOptions align,
            Vector2 anchor, Vector2 position, Vector2 size, TextFx fx = TextFx.None)
        {
            var rt = Node(parent, name, anchor, position, size);
            return Style(rt.gameObject.AddComponent<TextMeshProUGUI>(), text, role, color, align, fx);
        }

        /// <summary>Texte qui remplit son parent (avec marges intérieures gauche, bas, droite, haut).</summary>
        public static TMP_Text TextFill(Transform parent, string name, string text, TextRole role, Color color, TextAlignmentOptions align, Vector4 padding = default, TextFx fx = TextFx.None)
        {
            var rt = Stretch(parent, name);
            rt.offsetMin = new Vector2(padding.x, padding.y);
            rt.offsetMax = new Vector2(-padding.z, -padding.w);
            return Style(rt.gameObject.AddComponent<TextMeshProUGUI>(), text, role, color, align, fx);
        }

        public static TMP_Text Style(TMP_Text t, string text, TextRole role, Color color, TextAlignmentOptions align, TextFx fx = TextFx.None)
        {
            t.font = UITheme.IsDisplay(role) ? UITheme.DisplayFont : UITheme.BodyFont;
            var preset = UITheme.Material(role, fx);
            if (preset) t.fontSharedMaterial = preset;
            t.fontSize = UITheme.Size(role);
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            t.richText = true;
            t.extraPadding = fx != TextFx.None;
            if (role == TextRole.Kicker) { t.fontStyle = FontStyles.UpperCase; t.characterSpacing = 9f; }
            if (role <= TextRole.Display) t.lineSpacing = -12f;
            t.text = text;
            return t;
        }

        /// <summary>Icône vectorielle (glyphe de <see cref="UIIcon"/>), nette à toutes les tailles et teintée librement.</summary>
        public static TMP_Text Icon(Transform parent, string name, string glyph, float size, Color color, Vector2 anchor, Vector2 position)
        {
            var rt = Node(parent, name, anchor, position, new Vector2(size * 1.2f, size * 1.2f));
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = UITheme.IconFont;
            t.fontSize = size;
            t.color = color;
            t.alignment = TextAlignmentOptions.Center;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.raycastTarget = false;
            t.text = glyph;
            return t;
        }

        /// <summary>Pastille ronde colorée contenant une icône claire (états, catégories de messages).</summary>
        public static Image IconBadge(Transform parent, string name, string glyph, float size, Color background, Color iconColor, Vector2 anchor, Vector2 position)
        {
            var disc = Disc(parent, name, size, background, anchor, position);
            Icon(disc.transform, "Icone", glyph, size * 0.56f, iconColor, new Vector2(0.5f, 0.5f), Vector2.zero);
            return disc;
        }

        // ------------------------------------------------------------------ portraits et vignettes

        static readonly Dictionary<string, Sprite> images = new Dictionary<string, Sprite>();

        public static Sprite PortraitSprite(CharacterId id) => CharacterTint.Portrait(id) ? CharacterTint.Portrait(id) : Load("Chameleo/Portraits/" + id.ToString().ToLowerInvariant());
        public static Sprite WorldSprite(string scene) => Load("Chameleo/Mondes/" + scene);
        public static Sprite ArtSprite(string path) => Load(path);

        static Sprite Load(string path)
        {
            if (images.TryGetValue(path, out var s) && s) return s;
            s = Resources.Load<Sprite>(path);
            if (!s)
            {
                var tex = Resources.Load<Texture2D>(path);
                if (tex) s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            }
            return images[path] = s;
        }

        /// <summary>Portrait rond d'un caméléon, cerclé de sa couleur. Renvoie le cercle extérieur (à animer).</summary>
        public static Image Portrait(Transform parent, string name, CharacterDefinition def, float size, Vector2 anchor, Vector2 position, float ring = 6f)
        {
            var outer = Disc(parent, name, size, def ? def.color : UITheme.Cream, anchor, position);
            var mask = Disc(outer.transform, "Masque", size - ring * 2f, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero);
            mask.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var sprite = def ? PortraitSprite(def.id) : null;
            if (sprite)
            {
                var pic = Stretch(mask.transform, "Image").gameObject.AddComponent<Image>();
                pic.sprite = sprite;
                pic.raycastTarget = false;
            }
            else
            {
                mask.color = def ? UITheme.Deep(def.color, 0.45f) : UITheme.JungleSoft;
                TextFill(mask.transform, "Initiale", def ? def.displayName.Substring(0, 1) : "?", TextRole.Title, UITheme.Paper, TextAlignmentOptions.Center);
            }
            return outer;
        }

        // ------------------------------------------------------------------ interaction

        /// <summary>Système d'événements (souris) compatible avec l'Input System ; la navigation clavier est gérée par les écrans.</summary>
        public static void EnsureEventSystem()
        {
            if (EventSystem.current) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            go.GetComponent<EventSystem>().sendNavigationEvents = false;
            go.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        public static string ColorTag(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);
    }
}

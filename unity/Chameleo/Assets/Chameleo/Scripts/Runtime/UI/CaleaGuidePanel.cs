using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Zone 5 du HUD, en bas à gauche : la voix qui guide. Caléa (portrait et étiquette bleus) pour un danger, avec liseré orange et
    /// triangle ; Caléane (portrait et étiquette violets) pour les pistes et explications. Le « ! » du pouvoir d'Anticipation reste,
    /// lui, au-dessus des dangers dans le décor.
    /// </summary>
    public class CaleaGuidePanel : MonoBehaviour
    {
        // largeur max : la bulle s'arrête avant les portraits des caméléons, centrés en bas (premier portrait à x ≈ 692 sur 1920)
        const float M = UITheme.SafeMargin, BubbleLeft = 118f, MaxWidth = 480f, MinWidth = 260f,
                    KitMinWidth = 412f;                                    // coins dessinés des encarts cristal et canopée (204 de chaque côté)
        const float KitMinHeight = 100f;                                  // encart du kit : ses coins (rayon 44) et ses feuilles restent entiers
        public static CaleaGuidePanel Instance { get; private set; }
        public string Shown { get; private set; } = "";
        public CharacterId Speaker { get; private set; } = CharacterId.Caleane;

        RectTransform box, bubbleBox;
        CanvasGroup group;
        Image bubble, accent, portrait, portraitCalea, portraitCaleane, tagBack;
        TMP_Text text, warnIcon, tag, targetName, targetIcon;
        Image targetBack, targetDisc;
        RectTransform targetBox;
        /// <summary>Le caméléon qui doit agir (pastille « pour » au-dessus de la bulle) ; null si la phrase s'adresse à tous.</summary>
        public CharacterId? Target { get; private set; }
        Color violet = new Color(0.7f, 0.42f, 1f);
        float hideAt = float.MaxValue;
        bool visible, dressed;                                              // encart de l'habillage de la map (HudKit)
        Color blue = UITheme.Info;
        static readonly Vector2 Home = new Vector2(M, M + 6f);

        public static CaleaGuidePanel Create(RectTransform root)
        {
            var go = new GameObject("Guide_Calea_Controleur");
            go.transform.SetParent(root, false);
            var p = go.AddComponent<CaleaGuidePanel>();
            p.Build(root);
            return p;
        }

        void Build(RectTransform root)
        {
            Instance = this;
            var roster = CharacterRoster.Load();
            var def = roster ? roster.characters[(int)CharacterId.Calea] : null;
            var defViolet = roster ? roster.characters[(int)CharacterId.Caleane] : null;
            if (def) blue = def.color;
            if (defViolet) violet = defViolet.color;
            box = UIFactory.Node(root, "Guide_Calea", new Vector2(0f, 0f), Home, new Vector2(BubbleLeft + MaxWidth, 150f));
            box.pivot = new Vector2(0f, 0f);
            group = UIFactory.Group(box);
            group.alpha = 0f;
            var glow = UIFactory.Picture(box, "Lueur", UISprites.Glow, new Vector2(0f, 0f), new Vector2(-34f, -34f), new Vector2(172f, 172f));
            glow.color = UITheme.WithAlpha(blue, 0.35f);
            dressed = HudKit.Dressed;
            // portrait centré sur (52, 52) comme la lueur et l'étiquette (ancre = pivot = coin bas gauche : la position est celle du coin ;
            // vu dans Chrome le 17/12 : décalé d'un demi-portrait, il passait sous l'encart). HUD d'origine : inchangé.
            bool drawn = dressed && HudKit.DrawnBadges;
            float face = drawn ? (HudKit.Hexagonal ? 82f : 92f) : 104f;
            var portraitAt = dressed ? Vector2.one * (52f - face * 0.5f) : new Vector2(52f, 52f);
            if (drawn)                                                     // cadre dessiné du kit (hexagone de cristal, rondin cousu)
            {
                var frame = HudKit.Pose(box, "avatar", new Vector2(0f, 0f), new Vector2(52f, 52f), null, 104f / 110f);
                frame.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            else if (dressed)                                              // forêt : cercle vert foncé (128), anneau de couleur (110 → 96)
                UIFactory.Disc(box, "Avatar_Contour", 104f * 128f / 110f, HudKit.Shade, new Vector2(0f, 0f), portraitAt - Vector2.one * 104f * 9f / 110f);
            float ring = drawn ? 5f : dressed ? 104f * 7f / 110f : 6f;
            portraitCalea = UIFactory.Portrait(box, "Portrait_Calea", def, face, new Vector2(0f, 0f), portraitAt, ring);
            portraitCaleane = UIFactory.Portrait(box, "Portrait_Caleane", defViolet, face, new Vector2(0f, 0f), portraitAt, ring);
            if (dressed)
            {
                portraitCalea.color = HudKit.Of(CharacterId.Calea);
                portraitCaleane.color = HudKit.Of(CharacterId.Caleane);
            }
            portrait = portraitCaleane;
            tagBack = UIFactory.Panel(box, "Nom", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(52f, 112f), new Vector2(110f, 30f), violet);
            tagBack.sprite = UISprites.Rounded(15f);
            tag = UIFactory.TextFill(tagBack.transform, "Texte", "Caléane", TextRole.Caption, UITheme.Paper, TextAlignmentOptions.Center);
            tag.font = UITheme.DisplayFont;
            tag.fontSize = 21f;

            if (dressed)                                                    // encart d'information du kit
            {
                bubbleBox = UIFactory.Node(box, "Bulle", new Vector2(0f, 0f), new Vector2(BubbleLeft, 8f), new Vector2(MaxWidth, KitMinHeight));
                HudKit.Fill(bubbleBox, "encart", HudKit.Outset("encart", new Rect(60f, 490f, 1100f, 150f)));
                bubble = UIFactory.Stretch(bubbleBox, "Fond").gameObject.AddComponent<Image>();
                bubble.color = Color.clear;
                bubble.raycastTarget = false;
            }
            else
            {
                bubble = UIFactory.Surface(box, "Bulle", new Vector2(0f, 0f), new Vector2(BubbleLeft, 8f), new Vector2(MaxWidth, 90f), UITheme.Cream, 26f);
                bubbleBox = (RectTransform)bubble.transform.parent;
                bubbleBox.pivot = new Vector2(0f, 0f);
                bubbleBox.anchoredPosition = new Vector2(BubbleLeft, 8f);
                var tail = UIFactory.Panel(bubbleBox, "Pointe", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(2f, 40f), new Vector2(22f, 22f), UITheme.Cream, false);
                tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
                tail.transform.SetSiblingIndex(1);
            }
            accent = UIFactory.Panel(bubble.transform, "Lisere", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(dressed ? 16f : 10f, 0f), new Vector2(6f, -26f), blue);   // encart : à l'intérieur du double contour
            accent.sprite = UISprites.Rounded(3f);
            warnIcon = UIFactory.Icon(bubble.transform, "Alerte", UIIcon.Warning, 28f, UITheme.Alert, new Vector2(0f, 0.5f), new Vector2(38f, 0f));
            warnIcon.gameObject.SetActive(false);
            text = UIFactory.TextFill(bubble.transform, "Texte", "", TextRole.Label, UITheme.Ink, TextAlignmentOptions.Left, new Vector4(28f, 12f, 26f, 12f));
            text.fontSize = 27f;
            if (dressed) text.color = HudKit.Ink;
            text.textWrappingMode = TextWrappingModes.Normal;
            // « pour qui » : pastille au-dessus de la bulle, à la couleur du caméléon qui doit agir, avec l'icône de son pouvoir
            targetBack = UIFactory.Panel(bubbleBox, "Pour", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f), new Vector2(-18f, -6f), new Vector2(190f, 44f), blue);
            targetBack.sprite = UISprites.Rounded(22f);
            targetBox = targetBack.rectTransform;
            targetDisc = UIFactory.Disc(targetBox, "Pastille", 36f, UITheme.Paper, new Vector2(0f, 0.5f), new Vector2(5f, 0f));   // pivot = ancre : position du bord gauche
            targetIcon = UIFactory.Icon(targetDisc.transform, "Icone", UIIcon.HandFist, 21f, blue, new Vector2(0.5f, 0.5f), Vector2.zero);
            targetName = UIFactory.TextFill(targetBox, "Nom", "", TextRole.Caption, UITheme.Paper, TextAlignmentOptions.Left, new Vector4(48f, 0f, 14f, 0f));
            targetName.font = UITheme.DisplayFont;
            targetName.fontSize = 23f;
            targetBox.gameObject.SetActive(false);
            box.gameObject.SetActive(false);
            CaleaGuide.Spoken += OnSpoken;
        }

        void OnDestroy()
        {
            CaleaGuide.Spoken -= OnSpoken;
            if (Instance == this) Instance = null;
        }

        void OnSpoken(CaleaGuide.Line line)
        {
            if (!box) return;
            bool warning = line.kind == GuideKind.Warning;
            bool calea = line.speaker == CharacterId.Calea;
            Shown = line.text;
            Speaker = line.speaker;
            portraitCalea.gameObject.SetActive(calea);
            portraitCaleane.gameObject.SetActive(!calea);
            portrait = calea ? portraitCalea : portraitCaleane;
            tag.text = calea ? "Caléa" : "Caléane";
            tagBack.color = calea ? blue : violet;
            warnIcon.gameObject.SetActive(warning);
            accent.color = warning ? UITheme.Alert : calea ? blue : violet;
            float left = warning ? 66f : 28f;
            text.margin = new Vector4(left, 12f, 26f, 12f);
            text.fontStyle = warning ? FontStyles.Bold : FontStyles.Normal;
            string shown = GameText.TintNames(line.text, HudKit.LightCards);             // prénoms en gras, à la couleur de leur caméléon
            text.text = shown;
            float pref = text.GetPreferredValues(shown, 4000f, 0f).x;
            float w = Mathf.Clamp(pref + left + 32f, dressed && HudKit.DrawnBadges ? KitMinWidth : MinWidth, MaxWidth);
            float h = Mathf.Max(dressed ? KitMinHeight : 84f, text.GetPreferredValues(shown, w - left - 26f, 0f).y + 30f);
            bubbleBox.sizeDelta = new Vector2(w, h);
            ShowTarget(line.to ?? GameText.Addressee(line.text), line.speaker, warning ? 3.4f : Mathf.Clamp(2.4f + line.text.Length * 0.05f, 3.8f, 7.5f));
            box.gameObject.SetActive(true);
            if (!visible)
            {
                visible = true;
                UIMotion.Enter(group, new Vector2(-30f, -10f), Home, UITheme.Slow);
                UIMotion.Pop(portrait.transform, 0.7f, 0.4f);
            }
            else UIMotion.Punch(bubbleBox, 0.04f, 0.25f);
            AudioManager.PlayUI(warning ? Sfx.Alert : Sfx.UiToast, warning ? 0.55f : 0.45f);
            hideAt = Time.unscaledTime + (warning ? 3.4f : Mathf.Clamp(2.4f + line.text.Length * 0.05f, 3.8f, 7.5f));
        }

        void Update()
        {
            bool filmed = TrailerCamera.Active;                              // mini-trailer : la réplique attend la fin, une seule Caléane à l'écran
            box.localScale = filmed ? Vector3.zero : Vector3.one;
            if (filmed) { hideAt += Time.unscaledDeltaTime; return; }
            CaleaGuide.Tick();
            if (!visible || Time.unscaledTime < hideAt) return;
            visible = false;
            Shown = "";
            UIMotion.Exit(group, new Vector2(-24f, 0f), Home, UITheme.Base, () => { if (!visible && box) box.gameObject.SetActive(false); });
        }

        /// <summary>
        /// Le caméléon qui doit agir : pastille « nom + icône du pouvoir » à sa couleur au-dessus de la bulle, et signal qui rebondit
        /// au-dessus de lui dans le décor (on voit à la fois à qui la phrase s'adresse et où il est).
        /// </summary>
        void ShowTarget(CharacterId? who, CharacterId speaker, float duration)
        {
            Target = who.HasValue && who.Value != speaker ? who : null;
            targetBox.gameObject.SetActive(Target.HasValue);
            if (!Target.HasValue) return;
            var id = Target.Value;
            var c = ChameleonCharacter.Find(id);
            targetBack.color = GameText.NameColor(id, true);
            targetIcon.text = GameText.PowerIcon(id);
            targetIcon.color = GameText.NameColor(id, true);
            targetName.text = GameText.Names[(int)id];
            targetBox.sizeDelta = new Vector2(48f + targetName.GetPreferredValues(targetName.text).x + 18f, 44f);
            UIMotion.Pop(targetBox, 0.6f, 0.3f);
            if (c && CharacterGauges.Instance) CharacterGauges.Instance.Call(c, duration);
        }

        /// <summary>Fin de map : la bulle se retire.</summary>
        public void Hide() => hideAt = 0f;
    }
}

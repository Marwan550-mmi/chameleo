using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Zone 5 du HUD : les interventions de Caléa, en bas à gauche. Toujours le même visage (portrait de Caléa cerclé de bleu,
    /// prénom sur une étiquette bleue) et une bulle crème courte ; une alerte se distingue par un liseré orange et un triangle —
    /// jamais par le « ! » du pouvoir d'Anticipation, qui reste au-dessus des dangers dans le décor.
    /// </summary>
    public class CaleaGuidePanel : MonoBehaviour
    {
        const float M = UITheme.SafeMargin, BubbleLeft = 118f, MaxWidth = 620f, MinWidth = 260f;
        public static CaleaGuidePanel Instance { get; private set; }
        public string Shown { get; private set; } = "";

        RectTransform box, bubbleBox;
        CanvasGroup group;
        Image bubble, accent, portrait;
        TMP_Text text, warnIcon;
        float hideAt = float.MaxValue;
        bool visible;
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
            if (def) blue = def.color;
            box = UIFactory.Node(root, "Guide_Calea", new Vector2(0f, 0f), Home, new Vector2(BubbleLeft + MaxWidth, 150f));
            box.pivot = new Vector2(0f, 0f);
            group = UIFactory.Group(box);
            group.alpha = 0f;
            var glow = UIFactory.Picture(box, "Lueur", UISprites.Glow, new Vector2(0f, 0f), new Vector2(-34f, -34f), new Vector2(172f, 172f));
            glow.color = UITheme.WithAlpha(blue, 0.35f);
            portrait = UIFactory.Portrait(box, "Portrait_Calea", def, 104f, new Vector2(0f, 0f), new Vector2(52f, 52f), 6f);
            var tagBack = UIFactory.Panel(box, "Nom", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(52f, 112f), new Vector2(98f, 30f), blue);
            tagBack.sprite = UISprites.Rounded(15f);
            var tag = UIFactory.TextFill(tagBack.transform, "Texte", "Caléa", TextRole.Caption, UITheme.Paper, TextAlignmentOptions.Center);
            tag.font = UITheme.DisplayFont;
            tag.fontSize = 21f;

            bubble = UIFactory.Surface(box, "Bulle", new Vector2(0f, 0f), new Vector2(BubbleLeft, 8f), new Vector2(MaxWidth, 90f), UITheme.Cream, 26f);
            bubbleBox = (RectTransform)bubble.transform.parent;
            bubbleBox.pivot = new Vector2(0f, 0f);
            bubbleBox.anchoredPosition = new Vector2(BubbleLeft, 8f);
            var tail = UIFactory.Panel(bubbleBox, "Pointe", new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(2f, 40f), new Vector2(22f, 22f), UITheme.Cream, false);
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail.transform.SetSiblingIndex(1);
            accent = UIFactory.Panel(bubble.transform, "Lisere", new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(10f, 0f), new Vector2(6f, -26f), blue);
            accent.sprite = UISprites.Rounded(3f);
            warnIcon = UIFactory.Icon(bubble.transform, "Alerte", UIIcon.Warning, 28f, UITheme.Alert, new Vector2(0f, 0.5f), new Vector2(38f, 0f));
            warnIcon.gameObject.SetActive(false);
            text = UIFactory.TextFill(bubble.transform, "Texte", "", TextRole.Label, UITheme.Ink, TextAlignmentOptions.Left, new Vector4(28f, 12f, 26f, 12f));
            text.fontSize = 27f;
            text.textWrappingMode = TextWrappingModes.Normal;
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
            Shown = line.text;
            warnIcon.gameObject.SetActive(warning);
            accent.color = warning ? UITheme.Alert : blue;
            float left = warning ? 66f : 28f;
            text.margin = new Vector4(left, 12f, 26f, 12f);
            text.fontStyle = warning ? FontStyles.Bold : FontStyles.Normal;
            text.text = line.text;
            float pref = text.GetPreferredValues(line.text, 4000f, 0f).x;
            float w = Mathf.Clamp(pref + left + 32f, MinWidth, MaxWidth);
            float h = Mathf.Max(84f, text.GetPreferredValues(line.text, w - left - 26f, 0f).y + 30f);
            bubbleBox.sizeDelta = new Vector2(w, h);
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
            CaleaGuide.Tick();
            if (!visible || Time.unscaledTime < hideAt) return;
            visible = false;
            Shown = "";
            UIMotion.Exit(group, new Vector2(-24f, 0f), Home, UITheme.Base, () => { if (!visible && box) box.gameObject.SetActive(false); });
        }

        /// <summary>Fin de map : la bulle se retire.</summary>
        public void Hide() => hideAt = 0f;
    }
}

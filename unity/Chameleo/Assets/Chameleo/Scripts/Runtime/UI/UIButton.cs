using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Bouton de l'interface : pilule arrondie, icône, texte et touche associée. États : repos, focus (clavier ou souris),
    /// appui, désactivé. Chaque interaction donne un retour immédiat (échelle, couleur, son).
    /// </summary>
    public class UIButton : MonoBehaviour, IPointerEnterHandler, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        public enum Kind { Primary, Secondary, Ghost }
        static readonly Color Disabled = new Color(0.42f, 0.45f, 0.44f, 0.92f);

        public event Action Clicked;
        public event Action Hovered;

        public bool Focused { get; private set; }
        public bool Interactable { get; private set; } = true;
        public TMP_Text Label { get; private set; }
        public TMP_Text IconText { get; private set; }

        Kind kind;
        Image body, ring;
        CanvasGroup group;
        Vector2 size;
        float iconSize;

        public static UIButton Create(Transform parent, string name, string label, string icon, Kind kind, Vector2 anchor, Vector2 position, Vector2 size)
        {
            float radius = Mathf.Min(size.y * 0.5f, 48f);
            var body = UIFactory.Surface(parent, name, anchor, position, size, Color.white, radius, kind != Kind.Ghost);
            var box = body.transform.parent;
            var b = box.gameObject.AddComponent<UIButton>();
            b.kind = kind;
            b.body = body;
            b.body.raycastTarget = true;
            b.group = UIFactory.Group(box);
            b.group.blocksRaycasts = true;
            b.ring = UIFactory.Ring(box, radius, 6f, UITheme.WithAlpha(UITheme.Paper, 0f));
            b.size = size;
            b.iconSize = size.y * 0.42f;
            if (!string.IsNullOrEmpty(icon))
                b.IconText = UIFactory.Icon(body.transform, "Icone", icon, b.iconSize, Color.white, new Vector2(0.5f, 0.5f), Vector2.zero);
            if (!string.IsNullOrEmpty(label))
            {
                var role = size.y >= 84f ? TextRole.Heading : TextRole.Label;
                b.Label = UIFactory.Text(body.transform, "Texte", label, role, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size.x, size.y));
                b.Label.textWrappingMode = TextWrappingModes.NoWrap;
                b.Label.font = UITheme.DisplayFont;
            }
            b.Layout();
            b.Paint(false);
            return b;
        }

        bool relayout;
        void OnEnable() => relayout = true;

        void LateUpdate()
        {
            if (!relayout) return;
            relayout = false;
            Layout();
        }

        public void SetFocused(bool on, bool withSound = false)
        {
            if (Focused == on) return;
            Focused = on;
            if (on && withSound) AudioManager.PlayUI(Sfx.UiMove);
            UIMotion.Scale(transform, on ? 1.06f : 1f, UITheme.Base, on ? Ease.OutBack : Ease.OutCubic);
            UIMotion.Tint(ring, UITheme.WithAlpha(kind == Kind.Primary ? UITheme.Paper : UITheme.Sun, on ? 1f : 0f), UITheme.Fast);
            Paint(true);
            if (on) Hovered?.Invoke();
        }

        public void SetInteractable(bool on)
        {
            Interactable = on;
            group.alpha = on ? 1f : 0.7f;                                    // désactivé : gris neutre (Paint), encore lisible
            Paint(false);
        }

        public void SetLabel(string text)
        {
            if (!Label) return;
            Label.text = text;
            Layout();
        }

        /// <summary>Icône et texte centrés ensemble dans le bouton (centrage optique, jamais collés).</summary>
        void Layout()
        {
            float gap = Label && IconText ? iconSize * 0.45f : 0f;
            float textW = 0f;
            if (Label)
            {
                float room = size.x - 48f - (IconText ? iconSize + gap : 0f);
                Label.enableAutoSizing = false;
                Label.fontSize = UITheme.Size(size.y >= 84f ? TextRole.Heading : TextRole.Label);
                textW = Label.GetPreferredValues(Label.text, 4000f, 0f).x;
                if (textW > room) { Label.fontSize *= room / textW; textW = room; }
            }
            float total = (IconText ? iconSize : 0f) + gap + textW;
            float x = -total * 0.5f;
            if (IconText) { IconText.rectTransform.anchoredPosition = new Vector2(x + iconSize * 0.5f, 0f); x += iconSize + gap; }
            if (Label)
            {
                Label.rectTransform.sizeDelta = new Vector2(textW + 6f, size.y);
                Label.rectTransform.anchoredPosition = new Vector2(x + textW * 0.5f, 2f);
            }
        }

        /// <summary>Déclenche le bouton (Entrée, clic, bouton d'une manette).</summary>
        public void Press()
        {
            if (!Interactable) { AudioManager.PlayUI(Sfx.UiBack, 0.6f); UIMotion.Punch(transform, -0.04f); return; }
            AudioManager.PlayUI(kind == Kind.Primary ? Sfx.UiConfirm : Sfx.UiSelect);
            UIMotion.Run(transform, "scale", 0.22f, Ease.Linear, k => transform.localScale = Vector3.one * ((Focused ? 1.06f : 1f) - 0.07f * Mathf.Sin(k * Mathf.PI)));
            Clicked?.Invoke();
        }

        void Paint(bool animate)
        {
            // télévision : chaque bouton se détache nettement du décor et du texte ; le bouton choisi (ou survolé) change franchement
            // de couleur (et grossit) ; désactivé : gris neutre, texte atténué
            Color bg, fg;
            if (!Interactable) { bg = Disabled; fg = UITheme.WithAlpha(UITheme.Paper, 0.75f); }
            else switch (kind)
            {
                case Kind.Primary: bg = Focused ? Color.Lerp(UITheme.Sun, Color.white, 0.18f) : UITheme.Sun; fg = UITheme.Ink; break;
                case Kind.Secondary: bg = Focused ? Color.Lerp(UITheme.Sun, Color.white, 0.55f) : UITheme.Cream; fg = UITheme.Ink; break;
                default: bg = Focused ? UITheme.Cream : UITheme.WithAlpha(UITheme.Ink, 0.94f); fg = Focused ? UITheme.Ink : UITheme.Paper; break;
            }
            if (animate) UIMotion.Tint(body, bg, UITheme.Fast); else body.color = bg;
            if (Label) Label.color = fg;
            if (IconText) IconText.color = kind == Kind.Ghost && !Focused && Interactable ? UITheme.Sun : fg;
        }

        public void OnPointerEnter(PointerEventData e) { if (Interactable) SetFocused(true, true); }
        public void OnPointerDown(PointerEventData e) { if (Interactable) UIMotion.Scale(transform, 0.96f, UITheme.Fast); }
        public void OnPointerUp(PointerEventData e) { UIMotion.Scale(transform, Focused ? 1.06f : 1f, UITheme.Fast); }
        public void OnPointerClick(PointerEventData e) => Press();
    }
}

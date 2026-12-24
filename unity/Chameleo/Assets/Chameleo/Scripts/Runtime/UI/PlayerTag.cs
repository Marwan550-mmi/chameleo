using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Prénom du joueur sous le nom de son caméléon, en jeu. Mêmes règles et même style que le salon (carte sombre, texte crème) :
    /// le prénom, « Bot » si personne ne tient le caméléon, le prénom en orange pendant une coupure (sa place lui est gardée).
    /// Texte brut : une balise tapée par un joueur s'affiche telle quelle. Un prénom long rapetisse pour tenir dans son cadre.
    /// </summary>
    public sealed class PlayerTag
    {
        /// <summary>Hauteur ajoutée sous la plaque du caméléon ; comprise dans <see cref="HUD.TeamArea"/>, que la caméra évite.</summary>
        public const float Row = 32f;
        const float Height = 29f, Gap = 6f, Padding = 7f, Font = 21f, MinWidth = 64f;

        readonly RectTransform box;
        readonly TMP_Text label;
        readonly float maxWidth;
        string shown;
        int shownMood = -1;

        public PlayerTag(RectTransform chip, float spacing)
        {
            maxWidth = spacing - Gap;
            var back = UIFactory.Panel(chip, "Prenom_Fond", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero,
                                       new Vector2(MinWidth, Height), UITheme.WithAlpha(UITheme.JungleDeep, 0.82f));
            back.sprite = UISprites.Rounded(Height * 0.5f);
            back.raycastTarget = false;
            box = back.rectTransform;
            label = UIFactory.TextFill(box, "Prenom", "", TextRole.Caption, UITheme.Paper, TextAlignmentOptions.Center);
            label.fontStyle = FontStyles.Bold;
            label.richText = false;
            label.parseCtrlCharacters = false;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = false;
            Show(null);
        }

        public void Show(PlayerSlot slot)
        {
            bool human = slot != null && slot.IsHuman, away = slot != null && slot.IsReserved && !slot.IsHuman;
            string text = human || away ? (string.IsNullOrWhiteSpace(slot.owner) ? "Joueur" : slot.owner) : "Bot";
            int mood = human ? 0 : away ? 1 : 2;
            if (text == shown && mood == shownMood) return;
            shown = text;
            shownMood = mood;
            label.color = human ? UITheme.Paper : away ? UITheme.Alert : UITheme.PaperSoft;
            label.fontSize = Font;
            label.text = text;
            float width = label.GetPreferredValues(text, 4000f, 0f).x, room = maxWidth - 2f * Padding;
            if (width > room) { label.fontSize = Font * room / width * 0.985f; width = room; }
            box.sizeDelta = new Vector2(Mathf.Max(MinWidth, width + 2f * Padding), Height);
        }
    }
}

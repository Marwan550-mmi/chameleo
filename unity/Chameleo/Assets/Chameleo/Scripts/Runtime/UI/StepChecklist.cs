using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Consigne en étapes numérotées pour une épreuve qu'un débutant ne devinerait pas (leviers de la map 1, décembre 2026 : « incompréhensible
    /// pour ceux qui ne connaissent pas le jeu »). Carte crème à gauche de la télé : un titre, une ligne par étape (pastille numérotée à la
    /// couleur du caméléon qui agit, prénom coloré, pictogramme), l'étape en cours mise en avant, les étapes faites cochées. Après un moment
    /// sans progrès, l'épreuve peut y ajouter une phrase d'appel et une flèche au-dessus du caméléon qui doit agir. Ne bloque rien : aucune
    /// interaction, elle s'estompe devant l'équipe et pendant l'annonce d'un palier. Pilotée par l'épreuve (<see cref="Show"/> à chaque image,
    /// <see cref="Release"/> à la fin) ; texte en 28 pt sur un canevas 1080p, lisible à 3 m.
    /// </summary>
    public class StepChecklist : MonoBehaviour
    {
        public struct Row
        {
            public string text, glyph;
            public Color glyphColor;
            public CharacterId who;
            public bool done;
        }

        const float Width = 660f, Pad = 18f, HeaderH = 52f, RowH = 118f, Disc = 52f, GlyphSize = 44f, CalloutH = 92f;
        const float ShowSpeed = 4f, Future = 0.5f, Veiled = 0.3f, Linger = 2.5f;

        public static StepChecklist Instance { get; private set; }

        class RowView
        {
            public RectTransform root;
            public Image back, disc;
            public TMP_Text number, text, glyph;
            public CanvasGroup check, group;
        }

        Canvas canvas;
        RectTransform layer, card;
        CanvasGroup cardGroup;
        Image cardBack;
        TMP_Text title, callout, arrow;
        RectTransform arrowRect;
        readonly List<RowView> views = new List<RowView>();
        readonly Vector3[] corners = new Vector3[4];
        Object owner;
        float lastShown = -99f;
        Row[] rows = new Row[0];
        int current;
        string titleText, calloutText;
        CharacterId? pointAt;
        bool forest;

        /// <summary>État affiché (tests) : visible, nombre de lignes, lignes cochées, numéro de l'étape en cours (-1 : toutes faites).</summary>
        public bool Showing(out int count, out int done, out int currentStep)
        {
            count = rows.Length;
            done = 0;
            foreach (var r in rows) if (r.done) done++;
            currentStep = current;
            return owner && cardGroup && cardGroup.alpha > Veiled * 0.8f;
        }

        public string Callout => calloutText;
        public bool ArrowShown => arrow && arrow.gameObject.activeSelf;

        public static StepChecklist Ensure()
        {
            if (Instance) return Instance;
            var cv = UIFactory.ScreenCanvas("Consigne_Etapes", 7);
            cv.GetComponent<GraphicRaycaster>().enabled = false;
            Instance = cv.gameObject.AddComponent<StepChecklist>();
            Instance.canvas = cv;
            Instance.layer = (RectTransform)cv.transform;
            Instance.Build();
            return Instance;
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        static Color Ink => HudKit.Dressed ? HudKit.Ink : UITheme.Ink;

        void Build()
        {
            forest = HudKit.Dressed;
            card = UIFactory.Node(layer, "Carte", new Vector2(0f, 0.5f), new Vector2(UITheme.SafeMargin, 0f), new Vector2(Width, 200f));
            cardBack = card.gameObject.AddComponent<Image>();
            cardBack.sprite = UISprites.Rounded(28f);
            cardBack.type = Image.Type.Sliced;
            cardBack.color = UITheme.WithAlpha(UITheme.Paper, 0.94f);
            cardBack.raycastTarget = false;
            cardGroup = UIFactory.Group(card);
            cardGroup.alpha = 0f;
            title = UIFactory.Text(card, "Titre", "", TextRole.Kicker, Ink, TextAlignmentOptions.Left,
                                   new Vector2(0f, 1f), new Vector2(Pad + 4f, -Pad), new Vector2(Width - Pad * 2f, HeaderH - 14f));
            title.fontSize = 24f;
            title.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            title.characterSpacing = 3f;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            callout = UIFactory.Text(card, "Appel", "", TextRole.Body, Ink, TextAlignmentOptions.Left,
                                     new Vector2(0f, 0f), new Vector2(Pad + 6f, Pad), new Vector2(Width - Pad * 2f - 12f, CalloutH - 14f));
            callout.fontSize = 28f;
            callout.fontStyle = FontStyles.Bold;
            arrow = UIFactory.Icon(layer, "Fleche", UIIcon.CaretDown, 84f, Ink, new Vector2(0f, 0f), Vector2.zero);
            arrowRect = arrow.rectTransform;
            arrowRect.pivot = new Vector2(0.5f, 0f);
            arrow.gameObject.SetActive(false);
        }

        RowView MakeRow(int i)
        {
            var v = new RowView();
            v.root = UIFactory.Node(card, "Etape_" + (i + 1), new Vector2(0f, 1f), new Vector2(Pad, -(HeaderH + i * RowH)), new Vector2(Width - Pad * 2f, RowH - 8f));
            v.group = UIFactory.Group(v.root);
            v.back = v.root.gameObject.AddComponent<Image>();
            v.back.sprite = UISprites.Rounded(20f);
            v.back.type = Image.Type.Sliced;
            v.back.raycastTarget = false;
            v.disc = UIFactory.Disc(v.root, "Pastille", Disc, Color.gray, new Vector2(0f, 0.5f), new Vector2(10f, 0f));
            v.number = UIFactory.Text(v.disc.transform, "Numero", (i + 1).ToString(), TextRole.Heading, UITheme.Paper, TextAlignmentOptions.Center,
                                      new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(Disc, Disc));
            v.number.fontSize = 32f;
            v.number.fontStyle = FontStyles.Bold;
            var badge = UIFactory.Disc(v.disc.transform, "Coche", Disc, Ink, new Vector2(0.5f, 0.5f), Vector2.zero);
            UIFactory.Icon(badge.transform, "Signe", UIIcon.CheckFat, Disc * 0.6f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            v.check = UIFactory.Group(badge);
            v.check.alpha = 0f;
            float textLeft = 10f + Disc + 14f, glyphRoom = GlyphSize + 22f;
            v.text = UIFactory.Text(v.root, "Texte", "", TextRole.Body, Ink, TextAlignmentOptions.Left,
                                    new Vector2(0f, 0.5f), new Vector2(textLeft, 0f), new Vector2(Width - Pad * 2f - textLeft - glyphRoom, RowH - 16f));
            v.text.fontSize = 28f;
            v.text.overflowMode = TextOverflowModes.Truncate;
            v.glyph = UIFactory.Icon(v.root, "Pictogramme", UIIcon.Star, GlyphSize, Ink, new Vector2(1f, 0.5f), new Vector2(-GlyphSize * 0.75f, 0f));
            return v;
        }

        /// <summary>L'épreuve décrit la consigne (à rappeler à chaque image : cela suffit à la garder affichée).</summary>
        public void Show(Object by, string header, Row[] steps, string call = null, CharacterId? point = null)
        {
            if (!by) return;
            bool changed = owner != by || header != titleText || call != calloutText || steps.Length != rows.Length;
            owner = by;
            lastShown = Time.unscaledTime;
            rows = steps;
            titleText = header;
            calloutText = call;
            pointAt = point;
            current = -1;
            for (int i = 0; i < rows.Length; i++) if (!rows[i].done) { current = i; break; }
            if (changed) Layout();
            Refresh();
        }

        /// <summary>L'épreuve a fini : la carte reste un court instant (la réussite se voit), puis s'efface.</summary>
        public void Release(Object by)
        {
            if (owner == by) owner = null;
        }

        void Layout()
        {
            while (views.Count < rows.Length) views.Add(MakeRow(views.Count));
            title.text = titleText;
            bool hasCall = !string.IsNullOrEmpty(calloutText);
            callout.gameObject.SetActive(hasCall);
            if (hasCall) callout.text = GameText.TintNames(calloutText, true);
            card.sizeDelta = new Vector2(Width, HeaderH + rows.Length * RowH + (hasCall ? CalloutH : 0f) + Pad);
            for (int i = 0; i < views.Count; i++) views[i].root.gameObject.SetActive(i < rows.Length);
        }

        void Refresh()
        {
            for (int i = 0; i < rows.Length; i++)
            {
                var v = views[i];
                var who = ChameleonCharacter.Find(rows[i].who);
                Color color = who && who.Definition ? who.Definition.color : GameText.NameColor(rows[i].who, false);
                v.disc.color = rows[i].done ? Ink : UITheme.Deep(color, 0.15f);
                v.text.text = GameText.TintNames(rows[i].text, true);
                v.glyph.text = rows[i].glyph;
                v.glyph.color = rows[i].glyphColor;
            }
        }

        bool HidesTeam(Camera cam)
        {
            card.GetWorldCorners(corners);
            var area = Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                var p = cam.WorldToScreenPoint(c.Center);
                if (p.z > 0f && area.Contains(new Vector2(p.x, p.y))) return true;
            }
            return false;
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            var cam = Camera.main;
            bool allDone = rows.Length > 0 && current < 0;
            // tant que l'épreuve rappelle la consigne, elle reste ; une fois finie, un court instant de réussite
            bool wanted = rows.Length > 0 && cam && !TrailerCamera.Active && (owner ? now - lastShown < 0.5f : now - lastShown < Linger)
                          && HUD.AnnounceArea.width <= 0f;
            float target = !wanted ? 0f : HidesTeam(cam) ? Veiled : 1f;
            cardGroup.alpha = Mathf.MoveTowards(cardGroup.alpha, target, dt * ShowSpeed);
            bool arrowWanted = wanted && pointAt.HasValue && !allDone;
            var pointed = arrowWanted ? ChameleonCharacter.Find(pointAt.Value) : null;
            Vector3 screen = pointed && !pointed.IsRespawning ? cam.WorldToScreenPoint(pointed.Center + Vector3.up * 1.4f) : Vector3.back;
            arrowWanted &= screen.z > 0f;
            arrow.gameObject.SetActive(arrowWanted);
            if (arrowWanted)
            {
                float k = Mathf.Max(0.01f, canvas.scaleFactor);
                float bob = UIMotion.Reduced ? 0f : Mathf.Abs(Mathf.Sin(now * 4f)) * 14f;
                float x = Mathf.Clamp(screen.x, 70f, Screen.width - 70f), y = Mathf.Clamp(screen.y, 90f, Screen.height - 120f);
                arrowRect.anchoredPosition = new Vector2(x, y + bob) / k;
                arrow.color = pointed.Definition ? pointed.Definition.color : Ink;
            }
            if (!cardGroup || cardGroup.alpha <= 0.001f) return;
            float beat = UIMotion.Reduced ? 0f : Mathf.Sin(now * 3f);
            for (int i = 0; i < rows.Length && i < views.Count; i++)
            {
                var v = views[i];
                bool done = rows[i].done, isCurrent = i == current;
                v.group.alpha = Mathf.MoveTowards(v.group.alpha, done || isCurrent ? 1f : Future, dt * ShowSpeed);
                v.check.alpha = Mathf.MoveTowards(v.check.alpha, done ? 1f : 0f, dt * ShowSpeed * 1.5f);
                v.number.alpha = done ? 0f : 1f;
                v.text.fontStyle = isCurrent ? FontStyles.Bold : FontStyles.Normal;
                var back = Color.clear;
                if (isCurrent)
                {
                    var who = ChameleonCharacter.Find(rows[i].who);
                    var c = who && who.Definition ? who.Definition.color : Ink;
                    back = UITheme.WithAlpha(c, 0.2f + 0.06f * beat);      // surlignage de l'étape en cours
                }
                v.back.color = back;
                v.disc.rectTransform.localScale = Vector3.one * (isCurrent ? 1f + 0.08f * beat : 1f);
            }
        }
    }
}

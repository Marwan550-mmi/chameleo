using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>Page du menu principal : entrée et sortie animées (glissement dans le sens de la navigation), mise à jour à chaque image.</summary>
    public abstract class MenuPage
    {
        protected readonly TitleScreen menu;
        public readonly RectTransform Root;
        protected readonly CanvasGroup group;

        protected MenuPage(TitleScreen menu, Transform parent, string name)
        {
            this.menu = menu;
            Root = UIFactory.Stretch(parent, name);
            group = UIFactory.Group(Root);
            group.blocksRaycasts = true;
        }

        public virtual void Enter(bool forward)
        {
            Root.gameObject.SetActive(true);
            Root.SetAsFirstSibling();
            UIMotion.Enter(group, new Vector2(forward ? 80f : -80f, 0f), Vector2.zero, UITheme.Slow);
        }

        public virtual void Exit(bool forward)
        {
            var r = Root;
            UIMotion.Exit(group, new Vector2(forward ? -60f : 60f, 0f), Vector2.zero, UITheme.Fast, () => r.gameObject.SetActive(false));
        }

        public abstract void Tick();

        protected static TMP_Text Hint(Transform parent, string text, Vector2 anchor, Vector2 position, TextAlignmentOptions align)
            => UIFactory.Text(parent, "Aide", text, TextRole.Label, UITheme.Paper, align, anchor, position, new Vector2(900f, 36f), TextFx.Shadow);   // aide lisible à 3 m

        /// <summary>En-tête commun : étape (petit texte) et titre de la page.</summary>
        protected void Header(string kicker, string title)
        {
            var k = UIFactory.Text(Root, "Etape", kicker, TextRole.Label, UITheme.Sun, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(UITheme.SafeMargin, -UITheme.SafeMargin), new Vector2(800f, 34f), TextFx.Shadow);
            k.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            k.characterSpacing = 10f;
            var t = UIFactory.Text(Root, "Titre", title, TextRole.Display, UITheme.Paper, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(UITheme.SafeMargin - 4f, -UITheme.SafeMargin - 30f), new Vector2(1000f, 96f), TextFx.Shadow);
            t.fontSize = 66f;
        }
    }

    // ====================================================================== choix du monde

    /// <summary>Choix du monde : trois grandes cartes avec une vraie image de chaque map, son nom, une phrase et son emblème.</summary>
    public sealed class WorldsPage : MenuPage
    {
        sealed class Card { public RectTransform box; public CanvasGroup group; public Image ring; }

        readonly List<Card> cards = new List<Card>();
        readonly Image scrim;
        readonly UIButton choose, back;
        int shown = -1;

        public WorldsPage(TitleScreen menu, Transform parent) : base(menu, parent, "Page_Mondes")
        {
            scrim = UIFactory.Panel(Root, "Voile", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.WithAlpha(UITheme.JungleDeep, 0.55f), false);
            Header("Étape 1 sur 2", "Choisis un monde");
            back = UIButton.Create(Root, "Retour", "Retour", UIIcon.CaretLeft, UIButton.Kind.Ghost, new Vector2(1f, 1f), new Vector2(-UITheme.SafeMargin, -UITheme.SafeMargin), new Vector2(200f, 64f));
            back.Clicked += menu.Back;
            for (int i = 0; i < MapCatalog.Maps.Length; i++) cards.Add(BuildCard(i));
            choose = UIButton.Create(Root, "Choisir", "Choisir ce monde", UIIcon.ArrowRight, UIButton.Kind.Primary, new Vector2(0.5f, 0f), new Vector2(0f, UITheme.SafeMargin + 10f), new Vector2(480f, 92f));
            choose.Clicked += () => menu.Go(TitleScreen.Page.Team);
            Hint(Root, "← → choisir · Entrée valider · Échap retour", new Vector2(0f, 0f), new Vector2(UITheme.SafeMargin, UITheme.SafeMargin), TextAlignmentOptions.BottomLeft);
        }

        // Cinq mondes côte à côte : cartes de 324 × 560 espacées de 344 (largeur utile 1 700 sur 1 920, marges de sécurité respectées).
        const float CardW = 324f, CardH = 560f, CardStep = 344f, PicH = 196f;

        Card BuildCard(int i)
        {
            var m = MapCatalog.Maps[i];
            var world = GameText.WorldOf(m.scene);
            var body = UIFactory.Surface(Root, "Monde_" + i, new Vector2(0.5f, 0.5f), new Vector2((i - (MapCatalog.Maps.Length - 1) * 0.5f) * CardStep, -18f), new Vector2(CardW, CardH), UITheme.Cream, UITheme.RadiusL);
            var box = (RectTransform)body.transform.parent;
            box.pivot = new Vector2(0.5f, 0.5f);
            var card = new Card { box = box, group = UIFactory.Group(box) };
            card.group.blocksRaycasts = true;
            card.ring = UIFactory.Ring(box, UITheme.RadiusL, 8f, UITheme.WithAlpha(UITheme.Sun, 0f));

            var frame = UIFactory.Panel(body.transform, "Vignette", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(-24f, PicH), Color.white);
            frame.sprite = UISprites.Rounded(UITheme.RadiusM);
            frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var picture = UIFactory.Picture(frame.transform, "Image", UIFactory.WorldSprite(m.scene), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(PicH * 16f / 9f, PicH));
            picture.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            float below = -12f - PicH;
            UIFactory.IconBadge(body.transform, "Embleme", world.icon, 68f, m.color, UITheme.Ink, new Vector2(0f, 1f), new Vector2(22f, below + 42f));

            string number = m.title.Split('—')[0].Trim();
            var kicker = UIFactory.Text(body.transform, "Numero", number, TextRole.Label, UITheme.InkSoft, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(102f, below - 8f), new Vector2(CardW - 120f, 30f));
            kicker.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            kicker.characterSpacing = 8f;
            var title = UIFactory.Text(body.transform, "Nom", world.name, TextRole.Title, UITheme.Ink, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(26f, below - 50f), new Vector2(CardW - 44f, 58f));
            title.fontSize = 34f;
            // un nom sur deux lignes (« Les chutes d'émeraude ») pousse la description au lieu de la recouvrir
            float titleH = Mathf.Max(58f, title.GetPreferredValues(world.name, CardW - 44f, 0f).y);
            title.rectTransform.sizeDelta = new Vector2(CardW - 44f, titleH);
            UIFactory.Text(body.transform, "Description", world.description, TextRole.Body, UITheme.InkSoft, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(26f, below - 52f - titleH), new Vector2(CardW - 50f, 96f)).fontSize = 24f;
            int steps = GameText.StepCount(m.scene) - 1;                          // comme en jeu et à la victoire : la finale n'est pas comptée
            UIFactory.Icon(body.transform, "Drapeau", UIIcon.FlagCheckered, 26f, UITheme.InkSoft, new Vector2(0f, 0f), new Vector2(26f, 24f));
            UIFactory.Text(body.transform, "Paliers", $"{steps} paliers", TextRole.Label, UITheme.InkSoft, TextAlignmentOptions.Left, new Vector2(0f, 0f), new Vector2(62f, 24f), new Vector2(260f, 34f));

            var hot = UIHotspot.On(box);
            int index = i;
            hot.Hovered += () => { if (MapCatalog.Selected != index) { MapCatalog.Select(index); AudioManager.PlayUI(Sfx.UiMove); } };
            hot.Clicked += () => { MapCatalog.Select(index); choose.Press(); };
            return card;
        }

        public override void Enter(bool forward)
        {
            base.Enter(forward);
            UIBlur.Set(1f);
            shown = -1;
            choose.SetFocused(true);
            for (int i = 0; i < cards.Count; i++)
            {
                cards[i].box.localScale = Vector3.one * 0.9f;
                UIMotion.Pop(cards[i].box, 0.9f, 0.4f, 0.05f + i * 0.07f);
            }
        }

        public override void Exit(bool forward)
        {
            base.Exit(forward);
            UIBlur.Set(0f, UITheme.Base);
        }

        public override void Tick()
        {
            if (MenuInput.Left) { MapCatalog.Step(-1); AudioManager.PlayUI(Sfx.UiMove); }
            if (MenuInput.Right) { MapCatalog.Step(1); AudioManager.PlayUI(Sfx.UiMove); }
            if (MenuInput.Back) { menu.Back(); return; }
            if (MenuInput.Confirm) { choose.Press(); return; }
            if (shown == MapCatalog.Selected) return;
            shown = MapCatalog.Selected;
            for (int i = 0; i < cards.Count; i++)
            {
                bool on = i == shown;
                UIMotion.Scale(cards[i].box, on ? 1.05f : 0.95f, UITheme.Base, on ? Ease.OutBack : Ease.OutCubic);
                UIMotion.Fade(cards[i].group, on ? 1f : 0.7f, UITheme.Base);
                UIMotion.Tint(cards[i].ring, UITheme.WithAlpha(UITheme.Sun, on ? 1f : 0f), UITheme.Fast);
            }
        }
    }

}

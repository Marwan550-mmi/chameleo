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

    // ====================================================================== accueil

    /// <summary>
    /// Accueil (refonte du 18/12, maquette « 01 · Écran d'accueil ») : logo et menu vertical à gauche sur un voile sombre,
    /// les quatre caméléons groupés à droite (Caléo en héros au premier plan), QR « Joue avec ton téléphone » en haut à droite.
    /// </summary>
    public sealed class HomePage : MenuPage
    {
        // x (0–1), pieds (0 = bas), taille apparente, recul : Caléo devant, Caléa derrière à gauche, Caléon devant à droite, Caléane derrière à droite
        static readonly TitleScreen.Pose[] Poses =
        {
            new TitleScreen.Pose(0.604f, 0.07f, 2.3f),
            new TitleScreen.Pose(0.468f, 0.15f, 1.9f, 1.4f),
            new TitleScreen.Pose(0.765f, 0.05f, 2.1f, 0.3f),
            new TitleScreen.Pose(0.868f, 0.15f, 1.85f, 1.4f),
        };

        readonly UIButton play, settings, quit;
        readonly UIButton[] items;
        readonly Image[] bars;
        readonly RectTransform logo;
        int focus;

        public HomePage(TitleScreen menu, Transform parent) : base(menu, parent, "Page_Accueil")
        {
            // voile sombre à gauche (le menu reste lisible sur la 3D) : dégradé tourné d'un quart de tour, opaque au bord gauche
            var side = UIFactory.Picture(Root, "Voile_Gauche", UISprites.Gradient, new Vector2(0f, 0.5f), Vector2.zero, new Vector2(1600f, 1150f));
            side.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            side.rectTransform.anchoredPosition = new Vector2(575f, 0f);
            side.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -90f);
            side.color = UITheme.WithAlpha(UITheme.JungleDeep, 0.94f);
            var warm = UIFactory.Picture(Root, "Lumiere_Chaude", UISprites.Glow, new Vector2(0.78f, 0.7f), Vector2.zero, new Vector2(1400f, 900f));
            warm.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            warm.color = UITheme.WithAlpha(UITheme.Sun, 0.16f);

            var roster = CharacterRoster.Load();
            string Hex(int i) => roster.characters[i].Hex;
            var title = UIFactory.Text(Root, "Logo", $"<color={Hex(0)}>Cha</color><color={Hex(1)}>mé</color><color={Hex(2)}>lé</color><color={Hex(3)}>o</color>",
                TextRole.Hero, Color.white, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(118f, -96f), new Vector2(900f, 200f), TextFx.Outline);
            title.fontSize = 168f;
            logo = title.rectTransform;
            UIFactory.Text(Root, "Accroche", "Quatre caméléons, une seule équipe.", TextRole.Heading, UITheme.Paper, TextAlignmentOptions.TopLeft,
                new Vector2(0f, 1f), new Vector2(132f, -318f), new Vector2(900f, 50f), TextFx.Shadow).fontSize = 34f;

            play = UIButton.Create(Root, "Jouer", "Jouer", UIIcon.Play, UIButton.Kind.Primary, new Vector2(0f, 1f), new Vector2(124f, -470f), new Vector2(520f, 124f));
            if (play.Label) play.Label.fontSize = 60f;
            settings = MenuItem("Parametres", "Paramètres", UIIcon.GearSix, -622f);
            quit = MenuItem("Quitter", "Quitter", UIIcon.Power, -706f);
            items = new[] { play, settings, quit };
            bars = new Image[3];
            for (int i = 1; i < 3; i++)
            {
                bars[i] = UIFactory.Panel(items[i].transform, "Repere", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(6f, 0f), new Vector2(8f, 34f), UITheme.Sun);
                bars[i].sprite = UISprites.Rounded(4f);
                bars[i].color = UITheme.WithAlpha(UITheme.Sun, 0f);
            }
            // ?map=salle : la salle témoin n'est pas un monde de la campagne, « Jouer » mène directement au choix du caméléon
            play.Clicked += () => menu.Go(MapCatalog.SalleSelected ? TitleScreen.Page.Team : TitleScreen.Page.Worlds);
            settings.Clicked += menu.OpenSettings;
            quit.Clicked += menu.Quit;
            for (int i = 0; i < 3; i++) { int k = i; items[i].Hovered += () => SetFocus(k, false); }

            JoinQrPanel.Create(Root, new Vector2(1f, 1f), new Vector2(-UITheme.SafeMargin, -UITheme.SafeMargin), 132f, "Joue avec ton téléphone");
            FeedbackQrPanel.Create(Root, new Vector2(0f, 0f), new Vector2(124f, UITheme.SafeMargin + 52f), 110f);   // avis des joueurs (≠ manettes)
            Hint(Root, "↑ ↓  choisir  ·  Entrée  valider  ·  ou depuis ton téléphone", new Vector2(0f, 0f), new Vector2(124f, UITheme.SafeMargin), TextAlignmentOptions.BottomLeft).color = UITheme.PaperSoft;
        }

        UIButton MenuItem(string name, string label, string icon, float y)
        {
            var b = UIButton.Create(Root, name, label, icon, UIButton.Kind.Ghost, new Vector2(0f, 1f), new Vector2(124f, y), new Vector2(380f, 76f));
            if (b.Label) b.Label.fontSize = 34f;
            return b;
        }

        public override void Enter(bool forward)
        {
            base.Enter(forward);
            menu.ArrangePodiums(Poses);
            UIMotion.Pop(logo, 0.9f, 0.6f, 0.05f);
            for (int i = 0; i < items.Length; i++)
            {
                var g = items[i].GetComponent<CanvasGroup>();
                if (g) { g.alpha = 0f; UIMotion.Fade(g, 1f, UITheme.Slow, Ease.OutCubic, 0.15f + i * 0.08f); }
            }
            SetFocus(focus, false);
        }

        void SetFocus(int i, bool sound = true)
        {
            focus = i;
            for (int k = 0; k < items.Length; k++)
            {
                items[k].SetFocused(k == i, sound && k == i);
                if (bars[k]) UIMotion.Tint(bars[k], UITheme.WithAlpha(UITheme.Sun, k == i ? 1f : 0f), UITheme.Fast);
            }
        }

        public override void Tick()
        {
            if (MenuInput.Down && focus < items.Length - 1) SetFocus(focus + 1);
            else if (MenuInput.Up && focus > 0) SetFocus(focus - 1);
            if (MenuInput.Confirm) items[focus].Press();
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

        // Quatre mondes côte à côte : cartes de 404 × 560 espacées de 428 (largeur utile 1 688 sur 1 920, marges de sécurité respectées).
        const float CardW = 404f, CardH = 560f, CardStep = 428f, PicH = 226f;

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
            var picture = UIFactory.Picture(frame.transform, "Image", UIFactory.WorldSprite(m.scene), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(CardW - 4f, PicH));
            picture.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            float below = -12f - PicH;
            UIFactory.IconBadge(body.transform, "Embleme", world.icon, 68f, m.color, UITheme.Ink, new Vector2(0f, 1f), new Vector2(22f, below + 42f));

            string number = m.title.Split('—')[0].Trim();
            var kicker = UIFactory.Text(body.transform, "Numero", number, TextRole.Label, UITheme.InkSoft, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(102f, below - 8f), new Vector2(280f, 30f));
            kicker.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            kicker.characterSpacing = 8f;
            var title = UIFactory.Text(body.transform, "Nom", world.name, TextRole.Title, UITheme.Ink, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(26f, below - 50f), new Vector2(CardW - 44f, 58f));
            title.fontSize = 38f;
            // un nom sur deux lignes (« Les chutes d'émeraude ») pousse la description au lieu de la recouvrir
            float titleH = Mathf.Max(58f, title.GetPreferredValues(world.name, CardW - 44f, 0f).y);
            title.rectTransform.sizeDelta = new Vector2(CardW - 44f, titleH);
            UIFactory.Text(body.transform, "Description", world.description, TextRole.Body, UITheme.InkSoft, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(26f, below - 52f - titleH), new Vector2(CardW - 50f, 96f)).fontSize = 24f;
            int steps = GameText.StepCount(m.scene);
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

    // ====================================================================== équipe et salon

    /// <summary>
    /// Choix du caméléon (refonte du 18/12, maquette « 02 · Choisis ton caméléon ») : carrousel des quatre modèles 3D — celui qu'on
    /// regarde en grand au centre gauche sur une dalle lumineuse, les autres en retrait —, sa fiche à droite (données réelles :
    /// personnalité, pouvoir, recharge, caractéristiques, rôle), et en bas la barre de l'équipe (qui joue quel caméléon : téléphone,
    /// clavier, bot, reconnexion, prêt), le QR pour rejoindre et le lancement.
    /// </summary>
    public sealed class TeamPage : MenuPage
    {
        sealed class Slot
        {
            public RectTransform box;
            public Image bg, ring;
            public TMP_Text name, status, sub, badge;
            public Image badgeBg;
            public string shown;
        }

        // places du carrousel selon l'écart avec le caméléon regardé (0 = au centre)
        static readonly TitleScreen.Pose[] Carousel =
        {
            new TitleScreen.Pose(0.354f, 0.235f, 2.15f),
            new TitleScreen.Pose(0.585f, 0.31f, 1.25f, 1.6f, true),
            new TitleScreen.Pose(0.232f, 0.43f, 0.85f, 3.2f, true),
            new TitleScreen.Pose(0.142f, 0.29f, 1.25f, 1.6f, true),
        };
        const float FicheX = 1290f, FicheW = 566f;

        readonly Slot[] slots = new Slot[4];
        readonly MenuCharacter[] podiums;
        readonly UIButton launch, back, prev, next;
        readonly TMP_Text worldName, summary, cursor;
        readonly Image worldPic, floor;
        readonly RectTransform countdownBox;
        readonly TMP_Text countdownText;
        // fiche
        readonly RectTransform fiche;
        readonly CanvasGroup ficheGroup;
        readonly Image kickBar, powerBadge;
        readonly TMP_Text kick, bigName, perso, powerKick, powerName, powerDesc, roleText;
        readonly Image powerCard;
        readonly TMP_Text[] statLabels = new TMP_Text[5];
        readonly Image[,] pips = new Image[5, 5];
        int worldShown = -1, focus, focusShown = -1, lastKeyboard = -1;

        public TeamPage(TitleScreen menu, Transform parent, MenuCharacter[] podiums, Camera cam) : base(menu, parent, "Page_Equipe")
        {
            this.podiums = podiums;
            var scrim = UIFactory.Panel(Root, "Voile", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.WithAlpha(UITheme.JungleDeep, 0.35f), false);
            scrim.raycastTarget = false;
            UIFactory.EdgeShade(Root, "Voile_Haut", true, 300f, UITheme.WithAlpha(UITheme.JungleDeep, 0.75f));
            UIFactory.EdgeShade(Root, "Voile_Bas", false, 340f, UITheme.WithAlpha(UITheme.JungleDeep, 0.9f));
            var right = UIFactory.Picture(Root, "Voile_Droite", UISprites.Gradient, new Vector2(1f, 0.5f), Vector2.zero, new Vector2(1600f, 1000f));
            right.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            right.rectTransform.anchoredPosition = new Vector2(-500f, 0f);
            right.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            right.color = UITheme.WithAlpha(UITheme.JungleDeep, 0.9f);

            // dalle lumineuse sous le caméléon regardé
            floor = UIFactory.Picture(Root, "Dalle", UISprites.Glow, new Vector2(Carousel[0].x, Carousel[0].feet), Vector2.zero, new Vector2(620f, 150f));
            floor.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            // en-tête : Retour, étape, titre, monde
            back = UIButton.Create(Root, "Retour", "Retour", UIIcon.CaretLeft, UIButton.Kind.Ghost, new Vector2(0f, 1f), new Vector2(UITheme.SafeMargin, -UITheme.SafeMargin), new Vector2(190f, 60f));
            back.Clicked += menu.Back;
            var k = UIFactory.Text(Root, "Etape", "Étape 2 sur 2", TextRole.Label, UITheme.Sun, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(290f, -54f), new Vector2(600f, 30f), TextFx.Shadow);
            k.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            k.characterSpacing = 10f;
            var t = UIFactory.Text(Root, "Titre", "Choisis ton caméléon", TextRole.Display, UITheme.Paper, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(286f, -84f), new Vector2(760f, 80f), TextFx.Shadow);
            t.fontSize = 66f;
            var chip = UIFactory.Surface(Root, "Monde", new Vector2(0f, 1f), new Vector2(1010f, -92f), new Vector2(470f, 64f), UITheme.WithAlpha(UITheme.Jungle, 0.9f), 32f, false);
            var picBox = UIFactory.Panel(chip.transform, "Vignette", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, 0f), new Vector2(72f, 48f), Color.white);
            picBox.sprite = UISprites.Rounded(24f);
            picBox.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            worldPic = UIFactory.Picture(picBox.transform, "Image", null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(86f, 48f));
            worldPic.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            worldName = UIFactory.TextFill(chip.transform, "Nom", "", TextRole.Label, UITheme.Paper, TextAlignmentOptions.Left, new Vector4(94f, 0f, 60f, 0f));
            worldName.fontSize = 22f;
            worldName.textWrappingMode = TextWrappingModes.NoWrap;
            worldName.overflowMode = TextOverflowModes.Ellipsis;
            UIFactory.Text(chip.transform, "Changer", "↑ ↓", TextRole.Caption, UITheme.PaperSoft, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(60f, 30f));
            var chipHot = UIHotspot.On(chip.transform.parent);
            chipHot.Clicked += () => { MapCatalog.Step(1); AudioManager.PlayUI(Sfx.UiMove); };

            // flèches du carrousel
            prev = UIButton.Create(Root, "Precedent", "", UIIcon.CaretLeft, UIButton.Kind.Ghost, new Vector2(0f, 0f), new Vector2(60f, 470f), new Vector2(76f, 76f));
            next = UIButton.Create(Root, "Suivant", "", UIIcon.CaretRight, UIButton.Kind.Ghost, new Vector2(0f, 0f), new Vector2(1180f, 470f), new Vector2(76f, 76f));
            prev.Clicked += () => Step(-1);
            next.Clicked += () => Step(1);

            // fiche du caméléon regardé
            fiche = UIFactory.Node(Root, "Fiche", new Vector2(0f, 1f), new Vector2(FicheX, -170f), new Vector2(FicheW, 720f));
            ficheGroup = UIFactory.Group(fiche);
            kickBar = UIFactory.Panel(fiche, "Repere", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -12f), new Vector2(48f, 6f), Color.white);
            kickBar.sprite = UISprites.Rounded(3f);
            kick = FicheText("Numero", "", TextRole.Label, UITheme.PaperSoft, 21f);
            kick.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            kick.characterSpacing = 4f;
            bigName = FicheText("Nom", "", TextRole.Hero, Color.white, 100f);
            bigName.lineSpacing = -20f;
            perso = FicheText("Personnalite", "", TextRole.Body, UITheme.Paper, 26f);
            var card = UIFactory.Surface(fiche, "Pouvoir", new Vector2(0f, 1f), Vector2.zero, new Vector2(FicheW, 160f), UITheme.Cream, UITheme.RadiusM);
            powerCard = card;
            powerBadge = UIFactory.IconBadge(card.transform, "Embleme", UIIcon.Lightning, 56f, Color.white, UITheme.Paper, new Vector2(0f, 1f), new Vector2(20f, -18f));
            powerKick = UIFactory.Text(card.transform, "Recharge", "", TextRole.Caption, UITheme.InkSoft, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(92f, -16f), new Vector2(440f, 24f));
            powerKick.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            powerKick.characterSpacing = 6f;
            powerKick.fontSize = 15f;
            powerName = UIFactory.Text(card.transform, "Nom", "", TextRole.Title, UITheme.Ink, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(92f, -38f), new Vector2(440f, 40f));
            powerName.fontSize = 32f;
            powerDesc = UIFactory.Text(card.transform, "Effet", "", TextRole.Body, UITheme.Ink, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(20f, -90f), new Vector2(FicheW - 40f, 60f));
            powerDesc.fontSize = 21f;
            for (int r = 0; r < 5; r++)
            {
                statLabels[r] = UIFactory.Text(fiche, "Trait_" + r, GameText.TraitNames[r], TextRole.Label, UITheme.PaperSoft, TextAlignmentOptions.Left, new Vector2(0f, 1f), Vector2.zero, new Vector2(140f, 28f));
                statLabels[r].fontSize = 19f;
                for (int n = 0; n < 5; n++)
                {
                    var pip = UIFactory.Panel(statLabels[r].transform, "Point_" + n, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(140f + n * 50f, 0f), new Vector2(44f, 12f), Color.white);
                    pip.sprite = UISprites.Rounded(6f);
                    pips[r, n] = pip;
                }
            }
            roleText = FicheText("Role", "", TextRole.Body, UITheme.PaperSoft, 19f);

            // barre de l'équipe
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++) slots[i] = BuildSlot(roster.characters[i], i);
            JoinQrPanel.Create(Root, new Vector2(0f, 0f), new Vector2(1158f, 96f), 92f, "Rejoins la partie");
            launch = UIButton.Create(Root, "Lancer", "Lancer la partie", null, UIButton.Kind.Primary, new Vector2(1f, 0f), new Vector2(-UITheme.SafeMargin, 96f), new Vector2(268f, 120f));
            if (launch.Label) { launch.Label.fontSize = 34f; launch.Label.lineSpacing = -10f; }
            launch.Clicked += menu.Launch;
            summary = UIFactory.Text(Root, "Resume", "", TextRole.Label, UITheme.Paper, TextAlignmentOptions.BottomLeft, new Vector2(0f, 0f), new Vector2(UITheme.SafeMargin, 40f), new Vector2(1500f, 34f));
            summary.fontSize = 20f;

            cursor = UIFactory.Icon(Root, "Curseur_Clavier", UIIcon.CaretDown, 46f, UITheme.Sun, new Vector2(0.5f, 0.5f), Vector2.zero);
            cursor.gameObject.SetActive(false);

            var cd = UIFactory.Surface(Root, "Compte_a_rebours", new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(620f, 120f), UITheme.Sun, 60f);
            countdownBox = (RectTransform)cd.transform.parent;
            countdownBox.pivot = new Vector2(0.5f, 0.5f);
            countdownText = UIFactory.TextFill(cd.transform, "Texte", "", TextRole.Title, UITheme.Ink, TextAlignmentOptions.Center);
            countdownBox.gameObject.SetActive(false);
        }

        TMP_Text FicheText(string name, string text, TextRole role, Color color, float size)
        {
            var tx = UIFactory.Text(fiche, name, text, role, color, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), Vector2.zero, new Vector2(FicheW, 40f));
            tx.fontSize = size;
            return tx;
        }

        Slot BuildSlot(CharacterDefinition def, int i)
        {
            var s = new Slot();
            const float W = 262f, H = 108f;
            s.box = UIFactory.Node(Root, "Place_" + def.displayName, new Vector2(0f, 0f), new Vector2(UITheme.SafeMargin + i * (W + 12f), 96f), new Vector2(W, H));
            s.ring = UIFactory.Panel(s.box, "Contour", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 6f), def.color);
            s.ring.sprite = UISprites.Rounded(UITheme.RadiusM + 3f);
            s.bg = UIFactory.Panel(s.box, "Fond", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.WithAlpha(UITheme.JungleDeep, 0.7f));
            s.bg.sprite = UISprites.Rounded(UITheme.RadiusM);
            s.bg.raycastTarget = true;
            UIFactory.Portrait(s.box, "Portrait", def, 62f, new Vector2(0f, 0.5f), new Vector2(12f, 0f), 3f);
            s.name = UIFactory.Text(s.box, "Nom", def.displayName, TextRole.Title, Color.Lerp(def.color, Color.white, 0.3f), TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(86f, -10f), new Vector2(120f, 30f));
            s.name.fontSize = 22f;
            s.badgeBg = UIFactory.Panel(s.box, "Badge", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(190f, -14f), new Vector2(60f, 22f), UITheme.Cream);
            s.badgeBg.sprite = UISprites.Rounded(11f);
            s.badge = UIFactory.TextFill(s.badgeBg.transform, "Texte", "", TextRole.Caption, UITheme.Ink, TextAlignmentOptions.Center);
            s.badge.fontSize = 14f;
            s.badge.fontStyle = FontStyles.Bold;
            s.status = UIFactory.Text(s.box, "Statut", "", TextRole.Label, UITheme.Paper, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(86f, -42f), new Vector2(170f, 28f));
            s.status.fontSize = 19f;
            s.status.fontStyle = FontStyles.Bold;
            s.status.textWrappingMode = TextWrappingModes.NoWrap;
            s.status.overflowMode = TextOverflowModes.Ellipsis;
            s.sub = UIFactory.Text(s.box, "Detail", "", TextRole.Caption, UITheme.PaperSoft, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(86f, -72f), new Vector2(170f, 24f));
            s.sub.fontSize = 15f;
            s.sub.textWrappingMode = TextWrappingModes.NoWrap;
            s.sub.overflowMode = TextOverflowModes.Ellipsis;
            var hot = UIHotspot.On(s.box);
            int index = i;
            hot.Clicked += () => { SetFocus(index); menu.AssignKeyboardTo(index); };
            return s;
        }

        void Step(int d) { SetFocus((focus + d + 4) % 4); AudioManager.PlayUI(Sfx.UiMove); }

        void SetFocus(int i)
        {
            focus = i;
            if (focusShown == focus) return;
            focusShown = focus;
            var poses = new TitleScreen.Pose[4];
            for (int c = 0; c < 4; c++) poses[c] = Carousel[(c - focus + 4) % 4];
            menu.ArrangePodiums(poses);
            RefreshFiche();
        }

        void RefreshFiche()
        {
            var def = CharacterRoster.Load().characters[focus];
            var light = Color.Lerp(def.color, Color.white, 0.3f);
            kickBar.color = def.color;
            kick.text = $"0{focus + 1} / 04  ·  {def.title}";
            bigName.text = def.displayName;
            bigName.color = light;
            perso.text = def.personality;
            powerBadge.color = def.color;
            powerBadge.GetComponentInChildren<TMP_Text>().text = GameText.PowerIcon(def.id);
            powerKick.text = $"Pouvoir  ·  recharge {def.power.cooldown:0} s";
            powerName.text = def.power.name;
            powerDesc.text = string.IsNullOrEmpty(def.power.description) ? GameText.PowerShort(def.id) : def.power.description;
            int[] v = { def.profile.puissance, def.profile.protection, def.profile.vigilance, def.profile.intuition, def.profile.entraide };
            for (int r = 0; r < 5; r++)
                for (int n = 0; n < 5; n++) pips[r, n].color = n < v[r] ? light : UITheme.WithAlpha(UITheme.Paper, 0.16f);
            roleText.text = string.IsNullOrEmpty(def.role) ? "" : "Rôle : " + def.role;
            floor.color = UITheme.WithAlpha(def.color, 0.55f);

            // mise en page verticale : chaque bloc se pose sous le précédent selon la hauteur réelle de son texte
            float y = 0f;
            kickBar.rectTransform.anchoredPosition = new Vector2(0f, -12f);
            Place(kick, 62f, ref y, 30f); y += 6f;
            Place(bigName, 0f, ref y, 0f); y += 4f;
            Place(perso, 0f, ref y, 0f); y += 18f;
            float descH = powerDesc.GetPreferredValues(powerDesc.text, FicheW - 40f, 0f).y;
            powerDesc.rectTransform.sizeDelta = new Vector2(FicheW - 40f, descH);
            float cardH = 90f + descH + 18f;
            var cardBox = (RectTransform)powerCard.transform.parent;
            cardBox.anchoredPosition = new Vector2(0f, -y);
            cardBox.sizeDelta = new Vector2(FicheW, cardH);
            y += cardH + 20f;
            for (int r = 0; r < 5; r++)
            {
                statLabels[r].rectTransform.anchoredPosition = new Vector2(0f, -y);
                y += 32f;
            }
            y += 8f;
            Place(roleText, 0f, ref y, 0f);
            UIMotion.Fade(ficheGroup, 1f, UITheme.Base);
            if (!UIMotion.Reduced)
            {
                fiche.anchoredPosition = new Vector2(FicheX + 30f, -170f);
                UIMotion.Move(fiche, new Vector2(FicheX, -170f), UITheme.Slow);
            }
        }

        static void Place(TMP_Text t, float x, ref float y, float minH)
        {
            float w = FicheW - x;
            float h = Mathf.Max(minH, t.GetPreferredValues(t.text, w, 0f).y);
            t.rectTransform.sizeDelta = new Vector2(w, h);
            t.rectTransform.anchoredPosition = new Vector2(x, -y);
            y += h;
        }

        public override void Enter(bool forward)
        {
            base.Enter(forward);
            worldShown = -1;
            focusShown = -1;
            var session = GameSession.Instance;
            int first = menu.KeyboardChoice;
            if (first < 0 && session) for (int i = 0; i < 4; i++) if (session.Slots[i].IsHuman) { first = i; break; }
            SetFocus(Mathf.Max(0, first));
            launch.SetFocused(true);
            for (int i = 0; i < 4; i++)
            {
                slots[i].shown = null;
                var g = slots[i].box.GetComponent<CanvasGroup>() ?? UIFactory.Group(slots[i].box);
                g.alpha = 0f;
                UIMotion.Fade(g, 1f, UITheme.Slow, Ease.OutCubic, 0.08f + i * 0.06f);
            }
        }

        public override void Tick()
        {
            var session = GameSession.Instance;
            if (!session) return;
            if (MenuInput.Back) { menu.Back(); return; }
            if (MenuInput.Up) { MapCatalog.Step(-1); AudioManager.PlayUI(Sfx.UiMove); }
            if (MenuInput.Down) { MapCatalog.Step(1); AudioManager.PlayUI(Sfx.UiMove); }
            // ← → : sans joueur au clavier, on fait tourner le carrousel ; avec, il change de caméléon (TitleScreen) et le carrousel suit
            if (menu.KeyboardChoice < 0) { if (MenuInput.Left) Step(-1); else if (MenuInput.Right) Step(1); }
            else if (menu.KeyboardChoice != lastKeyboard) SetFocus(menu.KeyboardChoice);
            lastKeyboard = menu.KeyboardChoice;
            if (MenuInput.Confirm) { launch.Press(); return; }
            RefreshWorld();
            RefreshSlots(session);
            RefreshCursor();
            RefreshCountdown();
        }

        void RefreshWorld()
        {
            if (worldShown == MapCatalog.Selected) return;
            worldShown = MapCatalog.Selected;
            var m = MapCatalog.Current;
            worldName.text = GameText.MapName(m.scene);
            worldPic.sprite = UIFactory.WorldSprite(m.scene);
            UIMotion.Pop(worldPic.transform, 0.8f);
        }

        void RefreshSlots(GameSession session)
        {
            int humans = 0, bots = 0, ready = 0;
            var waiting = new List<string>();
            var phones = session.Phones;
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++)
            {
                var s = session.Slots[i];
                var p = slots[i];
                var def = roster.characters[i];
                bool human = s.IsHuman, away = s.IsReserved && !s.IsHuman;
                bool isPhone = s.source is PhoneInputSource;
                bool isReady = human && (!isPhone || phones && phones.IsReady((CharacterId)i));
                if (human) humans++; else bots++;
                if (isReady) ready++;
                else if (human) waiting.Add(s.owner);
                string state = human ? $"h|{humans}|{s.owner}|{s.kind}|{isReady}" : away ? $"a|{s.owner}" : "b";
                if (podiums[i]) podiums[i].SetSelected(human);
                if (state == p.shown) continue;
                bool first = p.shown == null;
                if (!first && human && !p.shown.StartsWith("h")) SetFocus(i);   // un joueur vient de prendre ce caméléon : on le montre
                p.shown = state;

                string device = s.kind == ControllerKind.Phone ? "Téléphone" : s.kind == ControllerKind.Keyboard ? "Clavier" : "Manette";
                p.status.text = human ? (isReady ? "Prêt !" : "Se prépare") : away ? "Reconnexion…" : "Bot";
                p.status.color = human ? (isReady ? Color.Lerp(def.color, Color.white, 0.3f) : UITheme.Paper) : away ? UITheme.Alert : UITheme.PaperSoft;
                p.sub.text = human ? $"{s.owner} · {device}" : away ? $"{s.owner} · téléphone perdu" : "Place libre";
                p.badgeBg.gameObject.SetActive(human || away);
                p.badge.text = human ? "J" + humans : away ? "!" : "";
                p.badgeBg.color = away ? UITheme.Alert : UITheme.Cream;
                p.ring.color = human ? (isReady ? def.color : UITheme.WithAlpha(UITheme.Paper, 0.45f)) : away ? UITheme.Alert : UITheme.WithAlpha(UITheme.Paper, 0.25f);
                p.bg.color = human && isReady ? Color.Lerp(UITheme.JungleDeep, def.color, 0.25f) : UITheme.WithAlpha(UITheme.JungleDeep, 0.94f);
                if (!first && human) UIMotion.Punch(p.box, 0.06f);
            }
            summary.text = $"<b>{humans}</b> {(humans > 1 ? "joueurs" : "joueur")}  ·  <b>{bots}</b> {(bots > 1 ? "bots" : "bot")}  ·  <b>{ready}</b> {(ready > 1 ? "prêts" : "prêt")}"
                + "<color=#BFD4CB>  ·  Espace : jouer au clavier  ·  Échap : retour</color>";
            string sub = humans == 0 ? "Rejoins avec un téléphone" : waiting.Count == 0 ? "Tout le monde est prêt !" : "En attente : " + string.Join(", ", waiting);
            string label = $"Lancer la partie\n<size=50%>{sub}</size>";
            if (launch.Label && launch.Label.text != label) launch.SetLabel(label);
        }

        void RefreshCursor()
        {
            int k = menu.KeyboardChoice;
            bool on = k >= 0 && podiums[k];
            cursor.gameObject.SetActive(on);
            if (!on || !menu.Cam) return;
            var vp = menu.Cam.WorldToViewportPoint(podiums[k].transform.position + Vector3.up * 2.4f * podiums[k].transform.localScale.y);
            var rt = cursor.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(vp.x, vp.y);
            rt.anchoredPosition = new Vector2(0f, UIMotion.Reduced ? 0f : Mathf.Sin(Time.unscaledTime * 4f) * 8f);
        }

        void RefreshCountdown()
        {
            float left = menu.CountdownLeft;
            bool on = left > 0f;
            if (on != countdownBox.gameObject.activeSelf)
            {
                countdownBox.gameObject.SetActive(on);
                if (on) UIMotion.Pop(countdownBox, 0.6f, 0.4f);
            }
            if (on) countdownText.text = $"Tout le monde est prêt !  {Mathf.CeilToInt(left)}";
        }
    }
}

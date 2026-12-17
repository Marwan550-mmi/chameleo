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

    /// <summary>Accueil : logo aux couleurs des quatre caméléons, les personnages vivants au centre, « Jouer » mis en avant.</summary>
    public sealed class HomePage : MenuPage
    {
        readonly UIButton play, settings, quit;
        readonly RectTransform logo;
        int focus;

        public HomePage(TitleScreen menu, Transform parent) : base(menu, parent, "Page_Accueil")
        {
            var roster = CharacterRoster.Load();
            string Hex(int i) => roster.characters[i].Hex;
            var title = UIFactory.Text(Root, "Logo", $"<color={Hex(0)}>Cha</color><color={Hex(1)}>mé</color><color={Hex(2)}>lé</color><color={Hex(3)}>o</color>",
                TextRole.Hero, Color.white, TextAlignmentOptions.Center, new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(1300f, 190f), TextFx.Outline);
            title.fontSize = 168f;
            logo = title.rectTransform;
            UIFactory.Text(Root, "Accroche", "Quatre caméléons, une seule équipe.", TextRole.Heading, UITheme.Paper, TextAlignmentOptions.Center,
                new Vector2(0.5f, 1f), new Vector2(0f, -244f), new Vector2(1300f, 50f), TextFx.Shadow).fontSize = 34f;

            play = UIButton.Create(Root, "Jouer", "Jouer", UIIcon.Play, UIButton.Kind.Primary, new Vector2(0.5f, 0f), new Vector2(0f, 156f), new Vector2(440f, 104f));
            settings = UIButton.Create(Root, "Parametres", "Paramètres", UIIcon.GearSix, UIButton.Kind.Ghost, new Vector2(0.5f, 0f), new Vector2(-116f, 62f), new Vector2(216f, 66f));
            quit = UIButton.Create(Root, "Quitter", "Quitter", UIIcon.Power, UIButton.Kind.Ghost, new Vector2(0.5f, 0f), new Vector2(116f, 62f), new Vector2(216f, 66f));
            ((RectTransform)settings.transform).pivot = new Vector2(1f, 0f);
            ((RectTransform)settings.transform).anchoredPosition = new Vector2(-8f, 62f);
            ((RectTransform)quit.transform).pivot = new Vector2(0f, 0f);
            ((RectTransform)quit.transform).anchoredPosition = new Vector2(8f, 62f);
            // ?map=salle : la salle témoin n'est pas un monde de la campagne, « Jouer » mène directement au choix du caméléon
            play.Clicked += () => menu.Go(MapCatalog.SalleSelected ? TitleScreen.Page.Team : TitleScreen.Page.Worlds);
            settings.Clicked += menu.OpenSettings;
            quit.Clicked += menu.Quit;
            play.Hovered += () => SetFocus(0, false);
            settings.Hovered += () => SetFocus(1, false);
            quit.Hovered += () => SetFocus(2, false);

            JoinQrPanel.Create(Root, new Vector2(1f, 0f), new Vector2(-UITheme.SafeMargin, UITheme.SafeMargin), 150f, "Joue avec ton téléphone");
            Hint(Root, "Flèches : choisir · Entrée : valider", new Vector2(0f, 0f), new Vector2(UITheme.SafeMargin, UITheme.SafeMargin), TextAlignmentOptions.BottomLeft);
            FeedbackQrPanel.Create(Root, new Vector2(0f, 0f), new Vector2(UITheme.SafeMargin, UITheme.SafeMargin + 46f), 170f);   // avis des joueurs (≠ manettes)
        }

        public override void Enter(bool forward)
        {
            base.Enter(forward);
            UIMotion.Pop(logo, 0.85f, 0.6f, 0.05f);
            SetFocus(focus, false);
        }

        void SetFocus(int i, bool sound = true)
        {
            focus = i;
            play.SetFocused(i == 0, sound && i == 0);
            settings.SetFocused(i == 1, sound && i == 1);
            quit.SetFocused(i == 2, sound && i == 2);
        }

        public override void Tick()
        {
            if (!UIMotion.Reduced) logo.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.unscaledTime * 0.9f) * 1.2f);
            if (MenuInput.Down && focus == 0) SetFocus(1);
            else if (MenuInput.Up && focus > 0) SetFocus(0);
            else if (MenuInput.Left && focus == 2) SetFocus(1);
            else if (MenuInput.Right && focus == 1) SetFocus(2);
            if (MenuInput.Confirm) (focus == 0 ? play : focus == 1 ? settings : quit).Press();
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
    /// Équipe (choix des caméléons et salon) : les modèles 3D au centre, une plaque sous chacun — nom, rôle, pouvoir expliqué,
    /// cinq caractéristiques en pictogrammes, et qui le joue (téléphone, clavier, bot, reconnexion) et s'il est prêt.
    /// QR pour rejoindre, résumé du salon et lancement.
    /// </summary>
    public sealed class TeamPage : MenuPage
    {
        sealed class Plate
        {
            public RectTransform box;
            public CanvasGroup group;
            public Image ring, footer, device, status;
            public TMP_Text owner, deviceIcon, statusText;
            public string shown;
        }

        readonly Plate[] plates = new Plate[4];
        readonly MenuCharacter[] podiums;
        readonly UIButton launch;
        readonly TMP_Text worldName, summary, cursor;
        readonly Image worldBadge;
        readonly RectTransform countdownBox;
        readonly TMP_Text countdownText;
        int worldShown = -1;

        public TeamPage(TitleScreen menu, Transform parent, MenuCharacter[] podiums, Camera cam) : base(menu, parent, "Page_Equipe")
        {
            this.podiums = podiums;
            UIFactory.EdgeShade(Root, "Voile_Haut", true, 380f, UITheme.WithAlpha(UITheme.JungleDeep, 0.7f));
            UIFactory.EdgeShade(Root, "Voile_Bas", false, 520f, UITheme.WithAlpha(UITheme.JungleDeep, 0.75f));
            Header("Étape 2 sur 2", "Choisis ton caméléon");

            var chip = UIFactory.Surface(Root, "Monde", new Vector2(0f, 1f), new Vector2(UITheme.SafeMargin, -UITheme.SafeMargin - 140f), new Vector2(520f, 60f), UITheme.WithAlpha(UITheme.Jungle, 0.9f), 30f, false);
            worldBadge = UIFactory.IconBadge(chip.transform, "Embleme", UIIcon.Waves, 44f, UITheme.Sun, UITheme.Ink, new Vector2(0f, 0.5f), new Vector2(8f, 0f));
            worldName = UIFactory.TextFill(chip.transform, "Nom", "", TextRole.Label, UITheme.Paper, TextAlignmentOptions.Left, new Vector4(64f, 0f, 90f, 0f));
            worldName.font = UITheme.DisplayFont;
            UIFactory.Text(chip.transform, "Changer", "↑ ↓", TextRole.Caption, UITheme.PaperSoft, TextAlignmentOptions.Right, new Vector2(1f, 0.5f), new Vector2(-18f, 0f), new Vector2(80f, 30f));
            var chipHot = UIHotspot.On(chip.transform.parent);
            chipHot.Clicked += () => { MapCatalog.Step(1); AudioManager.PlayUI(Sfx.UiMove); };

            JoinQrPanel.Create(Root, new Vector2(1f, 1f), new Vector2(-UITheme.SafeMargin, -UITheme.SafeMargin), 190f, "Rejoins la partie");

            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++)
            {
                float x = podiums[i] && cam ? cam.WorldToViewportPoint(podiums[i].transform.position).x : 0.125f + i * 0.25f;
                plates[i] = BuildPlate(roster.characters[i], i, x);
            }

            cursor = UIFactory.Icon(Root, "Curseur_Clavier", UIIcon.CaretDown, 46f, UITheme.Sun, new Vector2(0.5f, 0.5f), Vector2.zero);
            cursor.gameObject.SetActive(false);

            var bar = UIFactory.Surface(Root, "Salon", new Vector2(0f, 0f), new Vector2(UITheme.SafeMargin, UITheme.SafeMargin + 4f), new Vector2(520f, 64f), UITheme.WithAlpha(UITheme.Jungle, 0.9f), 32f, false);
            UIFactory.Icon(bar.transform, "Icone", UIIcon.UsersThree, 32f, UITheme.Sun, new Vector2(0f, 0.5f), new Vector2(18f, 0f));
            summary = UIFactory.TextFill(bar.transform, "Resume", "", TextRole.Label, UITheme.Paper, TextAlignmentOptions.Left, new Vector4(68f, 0f, 16f, 0f));

            launch = UIButton.Create(Root, "Lancer", "Lancer la partie", UIIcon.Play, UIButton.Kind.Primary, new Vector2(0.5f, 0f), new Vector2(0f, UITheme.SafeMargin - 4f), new Vector2(460f, 84f));
            launch.Clicked += menu.Launch;
            Hint(Root, "Espace : jouer au clavier · ← → changer · Échap retour", new Vector2(1f, 0f), new Vector2(-UITheme.SafeMargin, UITheme.SafeMargin + 20f), TextAlignmentOptions.BottomRight);

            var cd = UIFactory.Surface(Root, "Compte_a_rebours", new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), new Vector2(620f, 120f), UITheme.Sun, 60f);
            countdownBox = (RectTransform)cd.transform.parent;
            countdownBox.pivot = new Vector2(0.5f, 0.5f);
            countdownText = UIFactory.TextFill(cd.transform, "Texte", "", TextRole.Title, UITheme.Ink, TextAlignmentOptions.Center);
            countdownBox.gameObject.SetActive(false);
        }

        Plate BuildPlate(CharacterDefinition def, int i, float viewportX)
        {
            var p = new Plate();
            var body = UIFactory.Surface(Root, "Carte_" + def.displayName, new Vector2(viewportX, 0f), new Vector2(0f, 156f), new Vector2(384f, 286f), UITheme.Cream, UITheme.RadiusL);
            p.box = (RectTransform)body.transform.parent;
            p.box.pivot = new Vector2(0.5f, 0f);
            p.group = UIFactory.Group(p.box);
            p.group.blocksRaycasts = true;
            p.ring = UIFactory.Ring(p.box, UITheme.RadiusL, 7f, UITheme.WithAlpha(def.color, 0f));
            var deep = UITheme.Deep(def.color, 0.25f);

            var role = UIFactory.Text(body.transform, "Role", def.title, TextRole.Caption, deep, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(26f, -16f), new Vector2(330f, 26f));
            role.fontStyle = FontStyles.UpperCase | FontStyles.Bold;
            role.characterSpacing = 6f;
            UIFactory.Text(body.transform, "Nom", def.displayName, TextRole.Title, deep, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(24f, -38f), new Vector2(330f, 56f)).fontSize = 46f;

            UIFactory.IconBadge(body.transform, "Pouvoir", GameText.PowerIcon(def.id), 52f, def.color, UITheme.Paper, new Vector2(0f, 1f), new Vector2(24f, -100f));
            UIFactory.Text(body.transform, "Pouvoir_Nom", def.power.name, TextRole.Label, UITheme.Ink, TextAlignmentOptions.Left, new Vector2(0f, 1f), new Vector2(88f, -98f), new Vector2(280f, 30f)).font = UITheme.DisplayFont;
            UIFactory.Text(body.transform, "Pouvoir_Effet", GameText.PowerShort(def.id), TextRole.Caption, UITheme.InkSoft, TextAlignmentOptions.TopLeft, new Vector2(0f, 1f), new Vector2(88f, -126f), new Vector2(280f, 50f));

            // les deux points forts du caméléon, nommés : on comprend en un coup d'œil ce qui le distingue
            int[] values = { def.profile.puissance, def.profile.protection, def.profile.vigilance, def.profile.intuition, def.profile.entraide };
            var order = new List<int> { 0, 1, 2, 3, 4 };
            order.Sort((a, b) => values[b] != values[a] ? values[b].CompareTo(values[a]) : a.CompareTo(b));
            float cx = 24f;
            for (int n = 0; n < 2; n++)
            {
                int k = order[n];
                string name = GameText.TraitNames[k];
                var chipText = UIFactory.Text(body.transform, "Atout_" + n, name, TextRole.Caption, UITheme.Ink, TextAlignmentOptions.Left, new Vector2(0f, 1f), Vector2.zero, new Vector2(200f, 30f));
                chipText.fontStyle = FontStyles.Bold;
                float w = chipText.GetPreferredValues(name).x + 50f;
                var chipBg = UIFactory.Panel(body.transform, "Atout_Fond_" + n, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(cx, -186f), new Vector2(w, 34f), UITheme.Tint(def.color, 0.22f));
                chipBg.sprite = UISprites.Rounded(17f);
                chipBg.transform.SetSiblingIndex(chipText.transform.GetSiblingIndex());
                UIFactory.Icon(chipBg.transform, "Icone", GameText.TraitIcons[k], 18f, deep, new Vector2(0f, 0.5f), new Vector2(8f, 0f));
                chipText.rectTransform.SetParent(chipBg.transform, false);
                chipText.rectTransform.anchorMin = chipText.rectTransform.anchorMax = chipText.rectTransform.pivot = new Vector2(0f, 0.5f);
                chipText.rectTransform.anchoredPosition = new Vector2(36f, 0f);
                cx += w + 8f;
            }

            p.footer = UIFactory.Panel(body.transform, "Joueur_Bandeau", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(-16f, 54f), UITheme.CreamShade);
            p.footer.sprite = UISprites.Rounded(UITheme.RadiusM);
            p.device = UIFactory.Disc(p.footer.transform, "Manette", 40f, UITheme.Jungle, new Vector2(0f, 0.5f), new Vector2(8f, 0f));
            p.deviceIcon = UIFactory.Icon(p.device.transform, "Icone", UIIcon.Robot, 22f, UITheme.Paper, new Vector2(0.5f, 0.5f), Vector2.zero);
            p.owner = UIFactory.Text(p.footer.transform, "Joueur", "", TextRole.Label, UITheme.Ink, TextAlignmentOptions.Left, new Vector2(0f, 0.5f), new Vector2(58f, 0f), new Vector2(180f, 40f));
            p.owner.font = UITheme.DisplayFont;
            p.owner.textWrappingMode = TextWrappingModes.NoWrap;
            p.owner.overflowMode = TextOverflowModes.Ellipsis;
            p.status = UIFactory.Panel(p.footer.transform, "Statut", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, 0f), new Vector2(124f, 38f), UITheme.Jungle);
            p.status.sprite = UISprites.Rounded(19f);
            p.statusText = UIFactory.TextFill(p.status.transform, "Texte", "", TextRole.Caption, UITheme.Paper, TextAlignmentOptions.Center);
            p.statusText.fontStyle = FontStyles.Bold;

            var hot = UIHotspot.On(p.box);
            int index = i;
            hot.Clicked += () => menu.AssignKeyboardTo(index);
            return p;
        }

        public override void Enter(bool forward)
        {
            base.Enter(forward);
            worldShown = -1;
            launch.SetFocused(true);
            for (int i = 0; i < 4; i++)
            {
                plates[i].shown = null;
                var g = plates[i].group;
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
            if (MenuInput.Confirm) { launch.Press(); return; }
            RefreshWorld();
            RefreshPlates(session);
            RefreshCursor();
            RefreshCountdown();
        }

        void RefreshWorld()
        {
            if (worldShown == MapCatalog.Selected) return;
            worldShown = MapCatalog.Selected;
            var m = MapCatalog.Current;
            worldName.text = GameText.MapName(m.scene);
            worldBadge.color = m.color;
            worldBadge.GetComponentInChildren<TMP_Text>().text = GameText.WorldOf(m.scene).icon;
            UIMotion.Pop(worldBadge.transform, 0.6f);
        }

        void RefreshPlates(GameSession session)
        {
            int humans = 0, bots = 0, ready = 0;
            var phones = session.Phones;
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++)
            {
                var s = session.Slots[i];
                var p = plates[i];
                var def = roster.characters[i];
                bool human = s.IsHuman, away = s.IsReserved && !s.IsHuman;
                bool isPhone = s.source is PhoneInputSource;
                bool isReady = human && (!isPhone || phones && phones.IsReady((CharacterId)i));
                if (human) humans++; else bots++;
                if (isReady) ready++;
                string state = human ? $"h|{s.owner}|{s.kind}|{isReady}" : away ? $"a|{s.owner}" : "b";
                if (podiums[i]) { podiums[i].SetSelected(human); podiums[i].SetDimmed(away); }
                if (state == p.shown) continue;
                bool first = p.shown == null;
                p.shown = state;

                p.owner.text = human || away ? s.owner : "Bot";
                p.owner.color = human ? UITheme.Ink : UITheme.InkSoft;
                p.deviceIcon.text = away ? UIIcon.WifiSlash : GameText.DeviceIcon(human ? s.kind : ControllerKind.Bot);
                p.device.color = human ? UITheme.Deep(def.color, 0.2f) : away ? UITheme.Alert : UITheme.InkSoft;
                p.footer.color = human ? UITheme.Tint(def.color, 0.32f) : UITheme.CreamShade;
                p.statusText.text = human ? (isReady ? "Prêt !" : "Se prépare") : away ? "Reconnexion" : "Libre";
                p.status.color = human ? (isReady ? UITheme.Success : UITheme.Jungle) : away ? UITheme.Alert : UITheme.WithAlpha(UITheme.Ink, 0.45f);
                UIMotion.Tint(p.ring, UITheme.WithAlpha(def.color, human ? 1f : 0f), UITheme.Base);
                UIMotion.Move(p.box, new Vector2(0f, human ? 166f : 156f), UITheme.Base, Ease.OutBack);
                if (!first && human) { UIMotion.Punch(p.box, 0.05f); UIMotion.Pop(p.device.transform, 0.5f); }
                if (!first && isReady) UIMotion.Pop(p.status.transform, 0.6f);
            }
            summary.text = $"<b>{humans}</b> {(humans > 1 ? "joueurs" : "joueur")}  ·  <b>{bots}</b> {(bots > 1 ? "bots" : "bot")}  ·  <b>{ready}</b> {(ready > 1 ? "prêts" : "prêt")}";
        }

        void RefreshCursor()
        {
            int k = menu.KeyboardChoice;
            bool on = k >= 0 && podiums[k];
            cursor.gameObject.SetActive(on);
            if (!on || !menu.Cam) return;
            var vp = menu.Cam.WorldToViewportPoint(podiums[k].transform.position + Vector3.up * 2.15f);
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

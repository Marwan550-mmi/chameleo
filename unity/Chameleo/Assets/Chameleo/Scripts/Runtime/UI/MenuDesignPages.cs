using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Chameleo
{
    // ====================================================================== accueil

    /// <summary>
    /// Accueil — maquette « Main » de la refonte du 18/12, reprise au pixel près : décor des chutes d'émeraude (rendu de l'équipe)
    /// étalonné « jungle du soir », logo à contour crème, menu vertical (Jouer, Paramètres, Crédits, Quitter), les quatre caméléons
    /// dans leurs poses (Caléo en héros), carte « Joue avec ton téléphone » avec les joueurs connectés, aide au clavier en bas.
    /// </summary>
    public sealed class HomePage : MenuPage
    {
        sealed class Chameleon
        {
            public RectTransform box, art;
            public CanvasGroup group;
            public float y, breathe, delay, hop;
        }

        sealed class Row
        {
            public RectTransform box, content;
            public Image bg, bar;
            public float shift;
            public System.Action action;
        }

        static readonly int[,] Flies =
        {
            { 700, 320 }, { 780, 700 }, { 900, 200 }, { 980, 520 }, { 1100, 280 }, { 1200, 180 }, { 1280, 620 }, { 1380, 330 }, { 1460, 240 },
            { 1560, 560 }, { 1660, 300 }, { 1760, 460 }, { 1840, 220 }, { 1020, 880 }, { 1300, 900 }, { 1700, 840 }, { 620, 560 }, { 1540, 140 },
        };

        readonly RectTransform scene, decor, logo, tagline, playBox, playRing;
        readonly CanvasGroup playGroup, helpGroup, qrGroup;
        readonly Image playGlow;
        readonly List<Chameleon> chameleons = new List<Chameleon>();
        readonly Row[] rows = new Row[4];
        readonly DesignPollen pollen;
        const string Credits =
            "<b>Chaméléo</b> — un jeu coopératif pour quatre caméléons.\n\n"
            + "Imaginé, modélisé et programmé par l'équipe Chaméléo (BUT MMI).\n"
            + "Personnages, décors et niveaux : rendus Blender de l'équipe.\n"
            + "Moteur : Unity · Manettes : vos téléphones.";
        readonly RectTransform credits;
        readonly CanvasGroup creditsGroup;
        int focus;
        float t0;
        bool creditsOpen;

        public HomePage(TitleScreen menu, Transform parent) : base(menu, parent, "Page_Accueil")
        {
            var fond = DesignKit.FillImg(Root, "Fond", null, DesignKit.Deep);
            fond.raycastTarget = true;   // la page couvre la 3D (les clics ne passent pas au travers)
            var deep = DesignKit.Deep;
            // décor réel : les chutes d'émeraude, légère dérive de caméra
            var back = DesignKit.Backdrop(Root);
            decor = DesignKit.Box(back, "Decor", 0f, 0f, 1920f, 1080f);
            decor.pivot = new Vector2(0.5f, 0.5f);
            decor.anchoredPosition = new Vector2(960f, -540f);
            DesignKit.FillImg(decor, "Image", DesignKit.Art("Decor_Etang"), Color.white);
            // étalonnage « jungle du soir », lumière chaude, puis voile de lisibilité du menu
            DesignKit.FillImg(Root, "Etalonnage", DesignKit.Linear("accueil_v", false,
                (0f, DesignKit.A(deep, 0.55f)), (0.4f, new Color(12 / 255f, 42 / 255f, 41 / 255f, 0.15f)), (1f, DesignKit.A(deep, 0.75f))), Color.white);
            var mid = DesignKit.Backdrop(Root);
            DesignKit.Img(mid, "Lumiere_Chaude", DesignKit.Radial, DesignKit.A(DesignKit.Sun, 0.2f), 1498f - 806f, 324f - 529f, 1612f, 1058f);
            DesignKit.FillImg(Root, "Voile_Menu", DesignKit.Linear("accueil_h", true,
                (0f, DesignKit.A(deep, 0.94f)), (0.26f, DesignKit.A(deep, 0.8f)), (0.46f, DesignKit.A(deep, 0.2f)), (0.58f, DesignKit.A(deep, 0f))), Color.white);
            scene = DesignKit.Scene(Root);

            pollen = new DesignPollen(scene, Flies);

            // les quatre caméléons (ordre d'affichage de la maquette : Caléa, Caléane, Caléo, Caléon)
            AddChameleon(1, 740f, 380f, 300f, 540f, 30f, 14f, 40f, 0.5f, 0.10f, 0.20f, 0.28f, 0.92f, 3.8f, 0.55f, 0.8f);
            AddChameleon(3, 1530f, 410f, 340f, 510f, 50f, 14f, 40f, 0.5f, 0.10f, 0.15f, 0.30f, 0.92f, 4.4f, 0.70f, 0.8f);
            AddChameleon(0, 960f, 370f, 400f, 640f, 40f, 18f, 50f, 0.55f, 0.05f, 0.25f, 0.32f, 1f, 3.2f, 0.40f, 0.9f);
            AddChameleon(2, 1308f, 448f, 320f, 580f, 40f, 16f, 46f, 0.55f, 0.08f, 0.20f, 0.28f, 1f, 3.5f, 0.52f, 0.9f);

            // logo et accroche
            logo = DesignKit.Logo(scene, 124f, 104f, 168f).rectTransform;
            tagline = DesignKit.Text(scene, "Accroche", "Quatre caméléons, une seule équipe.", false, 34f, DesignKit.Cream, 132f, 294f, 820f, 48f).rectTransform;

            // menu principal : Jouer (bouton soleil) puis trois lignes transparentes
            playBox = DesignKit.Box(scene, "Jouer", 124f, 470f, 520f, 124f);
            playGroup = playBox.gameObject.AddComponent<CanvasGroup>();
            playGlow = DesignKit.FillImg(playBox, "Halo", UISprites.SoftShadow(62f, 40f), DesignKit.A(DesignKit.Sun, 0.35f), -40f);
            playGlow.type = Image.Type.Sliced;
            playGlow.rectTransform.anchoredPosition = new Vector2(0f, -18f);
            playRing = DesignKit.Fill(playBox, "Contour_Focus", -10f);
            var ringImg = playRing.gameObject.AddComponent<Image>();
            ringImg.sprite = DesignKit.Outline(72f, 4f);
            ringImg.type = Image.Type.Sliced;
            ringImg.color = DesignKit.Cream;
            ringImg.raycastTarget = false;
            var lip = DesignKit.FillImg(playBox, "Relief", UISprites.Rounded(62f), DesignKit.SunDark);
            lip.type = Image.Type.Sliced;
            lip.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            var face = DesignKit.FillImg(playBox, "Fond", UISprites.Rounded(62f), DesignKit.Sun);
            face.type = Image.Type.Sliced;
            face.raycastTarget = true;
            DesignKit.Icon(playBox, UIIcon.Play, 50f, DesignKit.Ink, 44f + 25f, 62f);
            DesignKit.Text(playBox, "Texte", "Jouer", true, 62f, DesignKit.Ink, 44f + 50f + 22f, 0f, 360f, 124f, TextAlignmentOptions.Left, false);
            var playHot = UIHotspot.On(playBox);
            playHot.Hovered += () => SetFocus(0, true);
            playHot.Clicked += Play;

            rows[1] = AddRow("Parametres", "Paramètres", UIIcon.GearSix, 632f, DesignKit.Cream, () => menu.OpenSettings());
            rows[2] = AddRow("Credits", "Crédits", UIIcon.Heart, 720f, DesignKit.Cream, OpenCredits);
            rows[3] = AddRow("Quitter", "Quitter", UIIcon.Power, 808f, DesignKit.Soft, () => menu.Quit());

            // rejoindre avec son téléphone (QR du jeu et joueurs déjà connectés)
            var qr = JoinQrPanel.CreateCard(scene, 0f, 64f, 240f, 340f, 30f, 20f, "Joue avec ton téléphone", true, 14f, 20f, 26f, 22f);
            var qrBox = (RectTransform)qr.transform;
            qrBox.anchoredPosition = new Vector2(1920f - 64f - qrBox.sizeDelta.x, -64f);
            qrGroup = qr.Group;

            // aide au clavier
            var help = DesignKit.Box(scene, "Aide", 124f, 1080f - 64f - 40f, 900f, 40f);
            helpGroup = help.gameObject.AddComponent<CanvasGroup>();
            float x = 0f;
            x += Key(help, "↑ ↓", x) + 16f;
            x += Word(help, "Choisir", x) + 16f + 12f;
            x += Key(help, "Entrée", x) + 16f;
            x += Word(help, "Valider", x) + 16f + 12f;
            Word(help, "· ou depuis ton téléphone", x);

            // crédits (fenêtre par-dessus l'accueil)
            credits = DesignKit.Fill(Root, "Credits");
            creditsGroup = credits.gameObject.AddComponent<CanvasGroup>();
            var dim = DesignKit.FillImg(credits, "Voile", null, DesignKit.A(DesignKit.Deep, 0.82f));
            dim.raycastTarget = true;
            var cs = DesignKit.Scene(credits);
            DesignKit.Round(cs, "Carte", DesignKit.Cream, 32f, 560f, 250f, 800f, 580f);
            DesignKit.Text(cs, "Titre", "Crédits", true, 64f, DesignKit.Ink, 620f, 290f, 680f, 80f);
            var body = DesignKit.Text(cs, "Texte", Credits, false, 26f, DesignKit.Ink, 620f, 390f, 680f, 340f);
            body.textWrappingMode = TextWrappingModes.Normal;
            body.lineSpacing = 8f;
            DesignKit.Text(cs, "Fermer", "Entrée ou Échap : fermer", false, 20f, DesignKit.Muted, 620f, 770f, 680f, 30f);
            UIHotspot.On(credits).Clicked += CloseCredits;
            credits.gameObject.SetActive(false);
        }

        void AddChameleon(int id, float x, float y, float w, float h, float shadowInset, float shadowDrop, float shadowH, float shadowA,
            float glowTop, float glowSide, float glowA, float bright, float breathe, float delay, float hop)
        {
            var c = new Chameleon { breathe = breathe, delay = delay, hop = hop, y = -y };
            c.box = DesignKit.Box(scene, "Cameleon_" + GameText.Names[id], x, y, w, h);
            c.group = c.box.gameObject.AddComponent<CanvasGroup>();
            DesignKit.Img(c.box, "Ombre", DesignKit.Radial, DesignKit.A(Color.black, shadowA), shadowInset, h - shadowH + shadowDrop, w - shadowInset * 2f, shadowH);
            DesignKit.Img(c.box, "Halo", DesignKit.Radial, DesignKit.A(DesignKit.Main[id], glowA), -w * glowSide, h * glowTop, w * (1f + glowSide * 2f), h * (1f - glowTop));
            var sprite = DesignKit.Pose(id);
            float aspect = sprite ? sprite.rect.width / sprite.rect.height : 0.6f;
            var art = DesignKit.Img(c.box, "Rendu", sprite, DesignKit.Gray(bright), 0f, 0f, h * aspect, h);
            c.art = art.rectTransform;
            c.art.anchorMin = c.art.anchorMax = c.art.pivot = new Vector2(0.5f, 0f);
            c.art.anchoredPosition = Vector2.zero;
            chameleons.Add(c);
        }

        Row AddRow(string name, string label, string icon, float y, Color color, System.Action action)
        {
            var r = new Row { action = action };
            r.box = DesignKit.Box(scene, name, 124f, y, 520f, 76f);
            r.content = DesignKit.Fill(r.box, "Contenu");
            r.bg = DesignKit.FillImg(r.content, "Fond", UISprites.Rounded(38f), DesignKit.A(DesignKit.Cream, 0f));
            r.bg.type = Image.Type.Sliced;
            r.bar = DesignKit.Round(r.content, "Repere", DesignKit.A(DesignKit.Sun, 0f), 4f, 6f, 21f, 8f, 34f);
            DesignKit.Icon(r.content, icon, 32f, color, 34f + 16f, 38f);
            DesignKit.Text(r.content, "Texte", label, false, 34f, color, 34f + 32f + 20f, 0f, 400f, 76f, TextAlignmentOptions.Left);
            var hot = UIHotspot.On(r.box);
            int index = System.Array.IndexOf(new[] { "", "Parametres", "Credits", "Quitter" }, name);
            hot.Hovered += () => SetFocus(index, true);
            hot.Clicked += () => Activate(index);
            return r;
        }

        float Key(Transform parent, string text, float x)
            => DesignKit.Pill(parent, "Touche", text, x, 0f, 40f, 12f, 22f, DesignKit.Soft, DesignKit.Soft, true, 8f);

        float Word(Transform parent, string text, float x)
        {
            var t = DesignKit.Text(parent, "Mot", text, false, 22f, DesignKit.Soft, x, 0f, 400f, 40f, TextAlignmentOptions.Left);
            float w = DesignKit.Width(t);
            t.rectTransform.sizeDelta = new Vector2(w + 2f, 40f);
            return w;
        }

        void Play() { AudioManager.PlayUI(Sfx.UiConfirm); menu.Go(MapCatalog.SalleSelected ? TitleScreen.Page.Team : TitleScreen.Page.Worlds); }

        void Activate(int i)
        {
            if (i == 0) { Play(); return; }
            AudioManager.PlayUI(Sfx.UiSelect);
            rows[i].action?.Invoke();
        }

        void OpenCredits()
        {
            creditsOpen = true;
            credits.gameObject.SetActive(true);
            credits.SetAsLastSibling();
            creditsGroup.alpha = 0f;
            UIMotion.Fade(creditsGroup, 1f, UITheme.Base);
        }

        void CloseCredits()
        {
            if (!creditsOpen) return;
            creditsOpen = false;
            AudioManager.PlayUI(Sfx.UiBack);
            UIMotion.Fade(creditsGroup, 0f, UITheme.Fast);
            credits.gameObject.SetActive(false);
        }

        public override void Enter(bool forward)
        {
            base.Enter(forward);
            t0 = Time.unscaledTime;
            focus = 0;
            SetFocus(0, false);
            if (credits.gameObject.activeSelf) { creditsOpen = false; credits.gameObject.SetActive(false); }
            Animate(0f);
        }

        void SetFocus(int i, bool sound)
        {
            if (i < 0) return;
            if (sound && i != focus) AudioManager.PlayUI(Sfx.UiMove);
            focus = i;
        }

        public override void Tick()
        {
            Animate(Time.unscaledTime - t0);
            if (creditsOpen)
            {
                if (MenuInput.Back || MenuInput.Confirm) CloseCredits();
                return;
            }
            if (MenuInput.Down && focus < 3) SetFocus(focus + 1, true);
            else if (MenuInput.Up && focus > 0) SetFocus(focus - 1, true);
            if (MenuInput.Confirm) Activate(focus);
        }

        /// <summary>Entrées de la maquette (caméra, logo, caméléons qui sautent, menu qui glisse) puis animations en boucle.</summary>
        void Animate(float t)
        {
            bool still = UIMotion.Reduced;
            float k = DesignKit.Smooth(14f);

            // caméra : léger recul d'entrée puis dérive lente
            float camIn = still ? 1f : DesignKit.Out(t / 1.2f);
            float drift = still ? 0f : 0.5f - 0.5f * Mathf.Cos(Mathf.Max(0f, t - 1.2f) / 28f * Mathf.PI);
            decor.localScale = Vector3.one * (Mathf.Lerp(1.14f, 1f, camIn) * (1.04f + 0.06f * drift));
            decor.anchoredPosition = new Vector2(960f - 28.8f * drift - 19f * (1f - camIn), -540f + 8.6f * drift - 11f * (1f - camIn));

            pollen.Tick(t);

            // logo : descend en grossissant légèrement
            float lk = still ? 1f : DesignKit.Out((t - 0.3f) / 0.8f);
            logo.anchoredPosition = new Vector2(124f, -104f + 30f * (1f - lk));
            logo.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, lk);
            SetAlpha(logo, lk);
            SetAlpha(tagline, lk);

            foreach (var c in chameleons)
            {
                float hk = still ? 1f : (t - c.delay) / c.hop;
                float a = 1f;
                float dy = still ? 0f : DesignKit.HopOffset(hk, out a);
                c.group.alpha = still ? 1f : hk <= 0f ? 0f : a;
                c.box.anchoredPosition = new Vector2(c.box.anchoredPosition.x, c.y + dy);
                float b = still ? 0f : 0.5f - 0.5f * Mathf.Cos(t / c.breathe * Mathf.PI * 2f);
                c.art.anchoredPosition = new Vector2(0f, 6f * b);
                c.art.localScale = new Vector3(1f, 1f + 0.012f * b, 1f);
            }

            // menu : glisse depuis la gauche, l'un après l'autre
            float pk = still ? 1f : DesignKit.Out((t - 0.75f) / 0.5f);
            playGroup.alpha = pk;
            bool playFocus = focus == 0;
            float pulse = still ? 0f : 0.5f - 0.5f * Mathf.Cos(Mathf.Max(0f, t - 1.4f) / 2.6f * Mathf.PI * 2f);
            playGlow.color = DesignKit.A(DesignKit.Sun, 0.22f + 0.14f * pulse);
            float ps = Mathf.Lerp(playBox.localScale.x, playFocus ? 1.04f : 1f, k);
            playBox.localScale = Vector3.one * ps;
            playBox.anchoredPosition = new Vector2(124f - 50f * (1f - pk), -470f);
            playRing.gameObject.SetActive(playFocus);
            for (int i = 1; i < 4; i++)
            {
                var r = rows[i];
                float rk = still ? 1f : DesignKit.Out((t - 0.85f - (i - 1) * 0.1f) / 0.45f);
                bool on = focus == i;
                r.shift = Mathf.Lerp(r.shift, on ? 10f : 0f, k);
                r.box.anchoredPosition = new Vector2(124f - 50f * (1f - rk), r.box.anchoredPosition.y);
                r.content.anchoredPosition = new Vector2(r.shift, 0f);
                r.bg.color = DesignKit.A(DesignKit.Cream, Mathf.Lerp(r.bg.color.a, on ? 0.14f : 0f, k));
                r.bar.color = DesignKit.A(DesignKit.Sun, Mathf.Lerp(r.bar.color.a, on ? 1f : 0f, k));
                SetAlpha(r.box, rk);
            }
            float fk = still ? 1f : Mathf.Clamp01((t - 1.1f) / 0.5f);
            qrGroup.alpha = fk;
            helpGroup.alpha = fk;
        }

        static void SetAlpha(RectTransform rt, float a)
        {
            var g = rt.GetComponent<CanvasGroup>();
            if (!g) g = rt.gameObject.AddComponent<CanvasGroup>();
            g.alpha = a;
        }
    }

    // ====================================================================== choix du caméléon

    /// <summary>
    /// Choix du caméléon — maquette « Select » de la refonte du 18/12, reprise au pixel près : décor flouté de la salle des quatre dalles,
    /// carrousel des rendus des caméléons (pose « choisi » au centre sur une dalle hexagonale à sa couleur, poses d'attente en retrait),
    /// fiche à droite (données réelles du jeu), barre de l'équipe en bas (téléphone, clavier, bot, reconnexion, prêt), QR et lancement.
    /// </summary>
    public sealed class TeamPage : MenuPage
    {
        sealed class Chameleon
        {
            public RectTransform box, tagBox;
            public Image idle, pose;
            public CanvasGroup tagGroup;
            public TMP_Text tag;
            public Image tagBg;
            public Vector4 now;      // x, y, largeur, hauteur affichés (glissent vers la place voulue)
            public float bright = 1f;
        }

        sealed class Slot
        {
            public RectTransform box;
            public Image bg, border, badgeBg;
            public TMP_Text name, status, sub, badge;
            public string shown;
        }

        // places du carrousel selon l'écart avec le caméléon regardé (0 = au centre) : x, y, largeur, hauteur, luminosité, ordre
        static readonly float[,] Pos =
        {
            { 400f, 300f, 560f, 520f, 1f, 4f },
            { 980f, 430f, 300f, 320f, 0.62f, 2f },
            { 330f, 380f, 220f, 230f, 0.45f, 1f },
            { 120f, 450f, 300f, 320f, 0.62f, 2f },
        };
        const float FicheX = 1320f, FicheW = 480f, FicheY = 64f;

        readonly RectTransform scene, layer;
        readonly Chameleon[] chameleons = new Chameleon[4];
        readonly Slot[] slots = new Slot[4];
        readonly Image tint, hexFill, hexInner, hexRing;
        readonly RectTransform ringBox;
        readonly List<(RectTransform rt, Image img, float x, float y, float d, float delay)> sparks = new List<(RectTransform, Image, float, float, float, float)>();
        readonly TMP_Text worldName, summary;
        readonly Image worldPic;
        readonly RectTransform chip;
        // fiche
        readonly RectTransform fiche;
        readonly CanvasGroup ficheGroup;
        readonly Image kickBar, powerDisc;
        readonly TMP_Text kick, bigName, perso, powerKick, powerName, powerDesc, roleText, powerIcon;
        readonly RectTransform powerCard;
        readonly Image powerCardBg;
        readonly RectTransform[] statRows = new RectTransform[5];
        readonly Image[,] pips = new Image[5, 5];
        // lancement
        readonly RectTransform launchBox;
        readonly Image launchFace, launchLip, launchBorder;
        readonly TMP_Text launchTitle, launchSub;
        int worldShown = -1, focus, focusShown = -1, lastKeyboard = -1;
        float t0;
        string waitText = "";
        bool canPlay;

        public TeamPage(TitleScreen menu, Transform parent, MenuCharacter[] podiums, Camera cam) : base(menu, parent, "Page_Equipe")
        {
            var fond = DesignKit.FillImg(Root, "Fond", null, DesignKit.Deep);
            fond.raycastTarget = true;
            var backdrop = DesignKit.Backdrop(Root);
            DesignKit.Img(backdrop, "Decor", DesignKit.Art("Decor_Dalles"), Color.white, -38f, -22f, 1996f, 1124f);   // flouté, zoom 1,04
            DesignKit.FillImg(Root, "Voile", null, DesignKit.A(DesignKit.Deep, 0.55f));
            var mid = DesignKit.Scene(Root);
            tint = DesignKit.Img(mid, "Lumiere_Couleur", DesignKit.Radial, Color.clear, 680f - 557f, 681.6f - 405.6f, 1114f, 811f);
            var deep = DesignKit.Deep;
            DesignKit.FillImg(Root, "Voile_Droite", DesignKit.Linear("equipe_d", true,
                (0f, DesignKit.A(deep, 0f)), (0.56f, DesignKit.A(deep, 0f)), (0.72f, DesignKit.A(deep, 0.7f)), (1f, DesignKit.A(deep, 0.95f))), Color.white);
            DesignKit.FillImg(Root, "Voile_Bas", DesignKit.Linear("equipe_b", false,
                (0f, DesignKit.A(deep, 0f)), (0.72f, DesignKit.A(deep, 0f)), (1f, DesignKit.A(deep, 0.95f))), Color.white);
            DesignKit.FillImg(Root, "Voile_Haut", DesignKit.Linear("equipe_h", false,
                (0f, DesignKit.A(deep, 0.8f)), (0.22f, DesignKit.A(deep, 0f)), (1f, DesignKit.A(deep, 0f))), Color.white);
            scene = DesignKit.Scene(Root);

            // dalle hexagonale sous le caméléon regardé, et son onde
            hexFill = DesignKit.Img(scene, "Dalle", DesignKit.Art("Dalle_Hex"), Color.white, 460f, 754f, 440f, 120f);
            hexInner = DesignKit.Img(scene, "Dalle_Interieur", DesignKit.Art("Dalle_Hex_Interieur"), DesignKit.A(DesignKit.Cream, 0.6f), 460f, 754f, 440f, 120f);
            ringBox = DesignKit.Box(scene, "Onde", 460f + 220f, 754f + 60f, 440f, 120f);
            ringBox.pivot = new Vector2(0.5f, 0.5f);
            hexRing = DesignKit.FillImg(ringBox, "Image", DesignKit.Art("Dalle_Anneau"), Color.white);

            // en-tête : Retour, étape, titre, monde
            var back = DesignKit.Box(scene, "Retour", 120f, 56f, 150f, 52f);
            var backBg = DesignKit.FillImg(back, "Fond", UISprites.Rounded(26f), DesignKit.A(DesignKit.Cream, 0.12f));
            backBg.type = Image.Type.Sliced;
            DesignKit.Icon(back, UIIcon.CaretLeft, 24f, DesignKit.Cream, 16f + 12f, 26f);
            var backText = DesignKit.Text(back, "Texte", "Retour", false, 22f, DesignKit.Cream, 50f, 0f, 120f, 52f, TextAlignmentOptions.Left);
            back.sizeDelta = new Vector2(50f + DesignKit.Width(backText) + 22f, 52f);
            var backHot = UIHotspot.On(back);
            backHot.Clicked += () => menu.Back();
            backHot.Hovered += () => backBg.color = DesignKit.A(DesignKit.Cream, 0.22f);

            var k = DesignKit.Text(scene, "Etape", "ÉTAPE 2 SUR 2", false, 20f, DesignKit.Sun, 120f, 128f, 500f, 27f);
            k.characterSpacing = 6f;
            var title = DesignKit.Text(scene, "Titre", "Choisis ton caméléon", true, 68f, DesignKit.Cream, 118f, 159f, 900f, 72f, TextAlignmentOptions.TopLeft, false);
            float chipX = 120f + DesignKit.Width(title) + 24f;
            chip = DesignKit.Box(scene, "Monde", chipX, 162f, 420f, 60f);
            var chipBg = DesignKit.FillImg(chip, "Fond", UISprites.Rounded(30f), DesignKit.A(DesignKit.Cream, 0.12f));
            chipBg.type = Image.Type.Sliced;
            var picBox = DesignKit.Round(chip, "Vignette", Color.white, 24f, 6f, 6f, 72f, 48f);
            picBox.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            worldPic = DesignKit.FillImg(picBox.transform, "Image", null, Color.white);
            worldPic.preserveAspect = false;
            worldName = DesignKit.Text(chip, "Nom", "", false, 20f, DesignKit.Cream, 90f, 0f, 400f, 60f, TextAlignmentOptions.Left);
            var chipHot = UIHotspot.On(chip);
            chipHot.Clicked += () => { MapCatalog.Step(1); AudioManager.PlayUI(Sfx.UiMove); };

            // les quatre caméléons
            layer = DesignKit.Box(scene, "Cameleons", 0f, 0f, 1920f, 1080f);
            for (int i = 0; i < 4; i++) chameleons[i] = BuildChameleon(i);

            // particules à la couleur du caméléon regardé
            for (int s = 0; s < 12; s++)
            {
                float r = 4 + (s % 3) * 2;
                float x = 470 + ((s * 97) % 420), y = 560 + ((s * 53) % 200);
                var box = DesignKit.Box(scene, "Etincelle_" + s, x, y, r, r);
                var halo = DesignKit.FillImg(box, "Halo", DesignKit.Radial, Color.white, -r * 1.8f);
                var dot = DesignKit.FillImg(box, "Grain", UISprites.Circle, Color.white);
                dot.transform.SetParent(halo.transform, true);
                sparks.Add((box, halo, x, y, 2.2f + (s % 4) * 0.5f, (s * 0.35f) % 2.4f));
            }

            Arrow("Precedent", UIIcon.CaretLeft, 372f, -1);
            Arrow("Suivant", UIIcon.CaretRight, 916f, 1);

            // fiche du caméléon regardé
            fiche = DesignKit.Box(scene, "Fiche", FicheX, FicheY, FicheW, 900f);
            ficheGroup = fiche.gameObject.AddComponent<CanvasGroup>();
            kickBar = DesignKit.Round(fiche, "Repere", Color.white, 3f, 0f, 0f, 48f, 6f);
            kick = DesignKit.Text(fiche, "Numero", "", false, 21f, DesignKit.Soft, 62f, 0f, FicheW - 62f, 29f);
            kick.characterSpacing = 2f;
            bigName = DesignKit.Text(fiche, "Nom", "", true, 104f, Color.white, -4f, 0f, FicheW + 40f, 100f, TextAlignmentOptions.TopLeft, false);
            perso = DesignKit.Text(fiche, "Personnalite", "", false, 26f, DesignKit.Cream, 0f, 0f, FicheW, 70f);
            perso.textWrappingMode = TextWrappingModes.Normal;
            perso.lineSpacing = 2f;
            powerCard = DesignKit.Box(fiche, "Pouvoir", 0f, 0f, FicheW, 200f);
            powerCardBg = DesignKit.FillImg(powerCard, "Fond", UISprites.Rounded(22f), DesignKit.Cream);
            powerCardBg.type = Image.Type.Sliced;
            powerDisc = DesignKit.Img(powerCard, "Embleme", UISprites.Circle, Color.white, 22f, 20f, 52f, 52f);
            powerIcon = DesignKit.Icon(powerCard, UIIcon.Lightning, 28f, DesignKit.Cream, 22f + 26f, 20f + 26f);
            powerKick = DesignKit.Text(powerCard, "Recharge", "", false, 15f, DesignKit.Muted, 88f, 22f, 380f, 20f);
            powerKick.characterSpacing = 6f;
            powerName = DesignKit.Text(powerCard, "Nom", "", true, 32f, DesignKit.Ink, 88f, 40f, 380f, 36f, TextAlignmentOptions.TopLeft, false);
            powerDesc = DesignKit.Text(powerCard, "Effet", "", false, 21f, DesignKit.Ink, 22f, 84f, FicheW - 44f, 60f);
            powerDesc.textWrappingMode = TextWrappingModes.Normal;
            powerDesc.lineSpacing = 4f;
            for (int r = 0; r < 5; r++)
            {
                statRows[r] = DesignKit.Box(fiche, "Trait_" + r, 0f, 0f, FicheW, 26f);
                DesignKit.Text(statRows[r], "Nom", GameText.TraitNames[r], false, 19f, DesignKit.Soft, 0f, 0f, 120f, 26f, TextAlignmentOptions.Left);
                for (int n = 0; n < 5; n++) pips[r, n] = DesignKit.Round(statRows[r], "Point_" + n, Color.white, 6f, 134f + n * 50f, 7f, 44f, 12f);
            }
            roleText = DesignKit.Text(fiche, "Role", "", false, 19f, DesignKit.Soft, 0f, 0f, FicheW, 60f);
            roleText.textWrappingMode = TextWrappingModes.Normal;
            roleText.lineSpacing = 4f;

            // barre de l'équipe
            var roster = CharacterRoster.Load();
            for (int i = 0; i < 4; i++) slots[i] = BuildSlot(roster.characters[i], i);
            JoinQrPanel.CreateCard(scene, 120f + 4f * 270f, 760f, 164f, 212f, 22f, 17f, "Rejoins la partie", false, 36f, 0f, 36f, 22f);

            launchBox = DesignKit.Box(scene, "Lancer", 120f + 4f * 270f + 236f + 16f, 880f, 1680f - (4f * 270f + 236f + 16f), 116f);
            launchLip = DesignKit.FillImg(launchBox, "Relief", UISprites.Rounded(58f), DesignKit.SunDark);
            launchLip.type = Image.Type.Sliced;
            launchLip.rectTransform.anchoredPosition = new Vector2(0f, -7f);
            launchFace = DesignKit.FillImg(launchBox, "Fond", UISprites.Rounded(58f), DesignKit.Sun);
            launchFace.type = Image.Type.Sliced;
            launchBorder = DesignKit.FillImg(launchBox, "Bord", DesignKit.Outline(58f, 3f), DesignKit.A(DesignKit.Cream, 0.25f));
            launchBorder.type = Image.Type.Sliced;
            launchTitle = DesignKit.Text(launchBox, "Titre", "Lancer la partie", true, 38f, DesignKit.Ink, 0f, 22f, launchBox.sizeDelta.x, 46f, TextAlignmentOptions.Center, false);
            launchSub = DesignKit.Text(launchBox, "Detail", "", false, 17f, DesignKit.Ink, 0f, 70f, launchBox.sizeDelta.x, 24f, TextAlignmentOptions.Center);
            launchSub.overflowMode = TextOverflowModes.Truncate;
            UIHotspot.On(launchBox).Clicked += Launch;

            summary = DesignKit.Text(scene, "Resume", "", false, 20f, DesignKit.Cream, 120f, 1014f, 1680f, 30f);
        }

        Chameleon BuildChameleon(int i)
        {
            var c = new Chameleon();
            c.box = DesignKit.Box(layer, "Cameleon_" + GameText.Names[i], 0f, 0f, 10f, 10f);
            c.idle = Art(c.box, "Attente", DesignKit.Idle(i));
            c.pose = Art(c.box, "Choisi", DesignKit.Pose(i));
            c.tagBox = DesignKit.Box(c.box, "Etiquette", 0f, -46f, 10f, 31f);
            c.tagBox.anchorMin = c.tagBox.anchorMax = c.tagBox.pivot = new Vector2(0.5f, 1f);
            c.tagBox.anchoredPosition = new Vector2(0f, 46f);
            c.tagGroup = c.tagBox.gameObject.AddComponent<CanvasGroup>();
            c.tagBg = DesignKit.FillImg(c.tagBox, "Fond", UISprites.Rounded(15f), DesignKit.Cream);
            c.tagBg.type = Image.Type.Sliced;
            c.tag = DesignKit.Text(c.tagBox, "Texte", "", false, 19f, DesignKit.Ink, 0f, 0f, 10f, 31f, TextAlignmentOptions.Center);
            c.tag.rectTransform.anchorMin = Vector2.zero;
            c.tag.rectTransform.anchorMax = Vector2.one;
            c.tag.rectTransform.sizeDelta = Vector2.zero;
            c.tag.rectTransform.anchoredPosition = Vector2.zero;
            var hot = UIHotspot.On(c.box);
            int index = i;
            hot.Clicked += () => { if (focus != index) { SetFocus(index); AudioManager.PlayUI(Sfx.UiMove); } };
            int rel = i;   // place de départ (Caléo regardé)
            c.now = new Vector4(Pos[rel, 0], Pos[rel, 1], Pos[rel, 2], Pos[rel, 3]);
            return c;
        }

        static Image Art(RectTransform box, string name, Sprite sprite)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            var rt = img.rectTransform;
            rt.SetParent(box, false);
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0f);
            img.sprite = sprite;
            img.raycastTarget = false;
            return img;
        }

        void Arrow(string name, string icon, float x, int step)
        {
            var box = DesignKit.Box(scene, name, x, 772f, 72f, 72f);
            var bg = DesignKit.FillImg(box, "Fond", UISprites.Circle, DesignKit.A(DesignKit.Cream, 0.12f));
            DesignKit.Icon(box, icon, 34f, DesignKit.Cream, 36f, 36f);
            var hot = UIHotspot.On(box);
            hot.Clicked += () => Step(step);
            hot.Hovered += () => { bg.color = DesignKit.A(DesignKit.Cream, 0.22f); UIMotion.Punch(box, 0.08f); };
        }

        Slot BuildSlot(CharacterDefinition def, int i)
        {
            var s = new Slot();
            const float W = 254f, H = 116f;
            s.box = DesignKit.Box(scene, "Place_" + def.displayName, 120f + i * (W + 16f), 880f, W, H);
            s.bg = DesignKit.FillImg(s.box, "Fond", UISprites.Rounded(22f), DesignKit.A(DesignKit.Deep, 0.7f));
            s.bg.type = Image.Type.Sliced;
            s.border = DesignKit.FillImg(s.box, "Bord", DesignKit.Outline(22f, 3f), Color.white);
            s.border.type = Image.Type.Sliced;
            // portrait rond : le rendu du caméléon sur sa couleur
            var disc = DesignKit.Img(s.box, "Portrait", UISprites.Circle, DesignKit.A(DesignKit.Main[i], 0.35f), 14f, 29f, 58f, 58f);
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            var pose = DesignKit.Pose(i);
            float aspect = pose ? pose.rect.height / pose.rect.width : 1.7f;
            var face = DesignKit.Img(disc.transform, "Rendu", pose, Color.white, 29f - 43.5f, 2f, 87f, 87f * aspect);
            face.rectTransform.anchoredPosition = new Vector2(29f - 43.5f, -2f);
            const float tx = 14f + 58f + 12f;
            s.name = DesignKit.Text(s.box, "Nom", def.displayName, true, 22f, DesignKit.Light[i], tx, 19f, 140f, 28f, TextAlignmentOptions.Left, false);
            s.badgeBg = DesignKit.Round(s.box, "Badge", DesignKit.Cream, 10f, tx, 23f, 60f, 22f);
            s.badge = DesignKit.Text(s.badgeBg.transform, "Texte", "", false, 15f, DesignKit.Ink, 0f, 0f, 60f, 22f, TextAlignmentOptions.Center);
            s.badge.rectTransform.anchorMin = Vector2.zero;
            s.badge.rectTransform.anchorMax = Vector2.one;
            s.badge.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            s.badge.rectTransform.anchoredPosition = Vector2.zero;
            s.badge.rectTransform.sizeDelta = Vector2.zero;
            s.status = DesignKit.Text(s.box, "Statut", "", false, 19f, DesignKit.Cream, tx, 48f, W - tx - 8f, 26f, TextAlignmentOptions.Left);
            s.status.overflowMode = TextOverflowModes.Truncate;
            s.sub = DesignKit.Text(s.box, "Detail", "", false, 15f, DesignKit.Soft, tx, 75f, W - tx - 8f, 22f, TextAlignmentOptions.Left);
            s.sub.overflowMode = TextOverflowModes.Truncate;
            var hot = UIHotspot.On(s.box);
            int index = i;
            hot.Clicked += () => { SetFocus(index); menu.AssignKeyboardTo(index); };
            hot.Hovered += () => UIMotion.Punch(s.box, 0.03f);
            return s;
        }

        void Step(int d) { SetFocus((focus + d + 4) % 4); AudioManager.PlayUI(Sfx.UiMove); }

        void SetFocus(int i)
        {
            focus = i;
            if (focusShown == focus) return;
            focusShown = focus;
            // ordre d'affichage : le caméléon regardé devant, celui du fond derrière
            var order = new List<int> { 0, 1, 2, 3 };
            order.Sort((a, b) => Pos[(a - focus + 4) % 4, 5].CompareTo(Pos[(b - focus + 4) % 4, 5]));
            foreach (int c in order) chameleons[c].box.SetAsLastSibling();
            RefreshFiche();
        }

        void RefreshFiche()
        {
            var def = CharacterRoster.Load().characters[focus];
            var main = DesignKit.Main[focus];
            var light = DesignKit.Light[focus];
            kickBar.color = main;
            kick.text = $"0{focus + 1} / 04 · {def.title.ToUpperInvariant()}";
            bigName.text = def.displayName;
            bigName.color = light;
            perso.text = def.personality;
            powerDisc.color = main;
            powerIcon.text = GameText.PowerIcon(def.id);
            powerKick.text = $"POUVOIR · RECHARGE {def.power.cooldown:0} S";
            powerName.text = def.power.name;
            powerDesc.text = string.IsNullOrEmpty(def.power.description) ? GameText.PowerShort(def.id) : def.power.description;
            int[] v = { def.profile.puissance, def.profile.protection, def.profile.vigilance, def.profile.intuition, def.profile.entraide };
            for (int r = 0; r < 5; r++)
                for (int n = 0; n < 5; n++) pips[r, n].color = n < v[r] ? light : DesignKit.A(DesignKit.Cream, 0.16f);
            roleText.text = string.IsNullOrEmpty(def.role) ? "" : "Rôle : " + def.role;
            hexFill.color = main;
            hexRing.color = main;
            tint.color = DesignKit.A(main, 0.38f);
            foreach (var s in sparks) s.img.color = light;

            // mise en page verticale (flex-direction: column, gap: 16) selon la hauteur réelle des textes
            float y = 0f;
            kickBar.rectTransform.anchoredPosition = new Vector2(0f, -11.5f);
            kick.rectTransform.anchoredPosition = new Vector2(62f, 0f);
            y += 29f + 16f;
            bigName.rectTransform.anchoredPosition = new Vector2(-4f, -y + 6f);
            y += 99f + 16f;
            y = Flow(perso, y, FicheW) + 16f;
            float descH = powerDesc.GetPreferredValues(powerDesc.text, FicheW - 44f, 0f).y;
            powerDesc.rectTransform.sizeDelta = new Vector2(FicheW - 44f, descH);
            float cardH = 84f + descH + 20f;
            powerCard.anchoredPosition = new Vector2(0f, -y);
            powerCard.sizeDelta = new Vector2(FicheW, cardH);
            y += cardH + 16f;
            for (int r = 0; r < 5; r++) { statRows[r].anchoredPosition = new Vector2(0f, -y); y += 26f + 9f; }
            y += 16f - 9f;
            Flow(roleText, y, FicheW);

            ficheGroup.alpha = 0f;
            UIMotion.Fade(ficheGroup, 1f, UITheme.Base);
            if (!UIMotion.Reduced)
            {
                fiche.anchoredPosition = new Vector2(FicheX + 50f, -FicheY);
                UIMotion.Move(fiche, new Vector2(FicheX, -FicheY), UITheme.Slow);
            }
        }

        static float Flow(TMP_Text t, float y, float w)
        {
            float h = t.GetPreferredValues(t.text, w, 0f).y;
            t.rectTransform.sizeDelta = new Vector2(w, h);
            t.rectTransform.anchoredPosition = new Vector2(t.rectTransform.anchoredPosition.x, -y);
            return y + h;
        }

        public override void Enter(bool forward)
        {
            base.Enter(forward);
            t0 = Time.unscaledTime;
            worldShown = -1;
            focusShown = -1;
            var session = GameSession.Instance;
            int first = menu.KeyboardChoice;
            if (first < 0 && session) for (int i = 0; i < 4; i++) if (session.Slots[i].IsHuman) { first = i; break; }
            SetFocus(Mathf.Max(0, first));
            for (int c = 0; c < 4; c++)
            {
                int rel = (c - focus + 4) % 4;
                chameleons[c].now = new Vector4(Pos[rel, 0], Pos[rel, 1], Pos[rel, 2], Pos[rel, 3]);
                chameleons[c].bright = Pos[rel, 4];
            }
            for (int i = 0; i < 4; i++)
            {
                slots[i].shown = null;
                // pas de « ?? » sur un composant Unity : dans l'éditeur, GetComponent rend un faux null que « ?? » ne voit pas
                // (MissingComponentException sur Place_Caléo, tests du menu en échec)
                if (!slots[i].box.TryGetComponent(out CanvasGroup g)) g = slots[i].box.gameObject.AddComponent<CanvasGroup>();
                g.alpha = 0f;
                UIMotion.Fade(g, 1f, UITheme.Slow, Ease.OutCubic, 0.08f + i * 0.06f);
            }
        }

        void Launch() { AudioManager.PlayUI(Sfx.UiConfirm); menu.Launch(); }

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
            if (MenuInput.Confirm) { Launch(); return; }
            RefreshWorld();
            RefreshSlots(session);
            RefreshLaunch();
            Animate(Time.unscaledTime - t0);
        }

        void Animate(float t)
        {
            bool still = UIMotion.Reduced;
            float k = still ? 1f : DesignKit.Smooth(6.5f);
            for (int c = 0; c < 4; c++)
            {
                var ch = chameleons[c];
                int rel = (c - focus + 4) % 4;
                var target = new Vector4(Pos[rel, 0], Pos[rel, 1], Pos[rel, 2], Pos[rel, 3]);
                ch.now = Vector4.Lerp(ch.now, target, k);
                ch.bright = Mathf.Lerp(ch.bright, Pos[rel, 4], k);
                DesignKit.Place(ch.box, ch.now.x, ch.now.y, ch.now.z, ch.now.w);
                bool hero = rel == 0;
                float fade = still ? 1f : DesignKit.Smooth(9f);
                ch.pose.color = new Color(ch.bright, ch.bright, ch.bright, Mathf.Lerp(ch.pose.color.a, hero ? 1f : 0f, fade));
                ch.idle.color = new Color(ch.bright, ch.bright, ch.bright, Mathf.Lerp(ch.idle.color.a, hero ? 0f : 1f, fade));
                Fit(ch.pose, ch.now.w);
                Fit(ch.idle, ch.now.w);
                float b = hero && !still ? 0.5f - 0.5f * Mathf.Cos(t / (3.2f + c * 0.3f) * Mathf.PI * 2f) : 0f;
                ch.pose.rectTransform.anchoredPosition = new Vector2(0f, 6f * b);
                ch.tagGroup.alpha = hero ? 1f : 0.85f;
            }

            // onde de la dalle (keyframes « ring ») et étincelles qui montent
            float rk = still ? 0f : Mathf.Repeat(t, 2.4f) / 2.4f;
            ringBox.localScale = Vector3.one * Mathf.Lerp(0.85f, 1.25f, rk);
            hexRing.color = DesignKit.A(hexRing.color, still ? 0.5f : Mathf.Lerp(0.8f, 0f, rk));
            foreach (var s in sparks)
            {
                float p = still ? 0.3f : Mathf.Repeat(t - s.delay, s.d) / s.d;
                s.rt.anchoredPosition = new Vector2(s.x, -s.y + 240f * p);
                float a = p < 0.2f ? p / 0.2f : 1f - (p - 0.2f) / 0.8f;
                s.img.color = DesignKit.A(s.img.color, still ? 0f : a);
                var dot = s.img.transform.GetChild(0).GetComponent<Image>();
                dot.color = DesignKit.A(dot.color, still ? 0f : a);
            }
        }

        static void Fit(Image img, float h)
        {
            var sp = img.sprite;
            float aspect = sp ? sp.rect.width / sp.rect.height : 0.6f;
            img.rectTransform.sizeDelta = new Vector2(h * aspect, 0f);
        }

        void RefreshWorld()
        {
            if (worldShown == MapCatalog.Selected) return;
            worldShown = MapCatalog.Selected;
            var m = MapCatalog.Current;
            int n = MapCatalog.Selected + 1;
            string name = GameText.MapName(m.scene);
            worldName.text = MapCatalog.SalleSelected ? name : $"Map {n} — {name}";
            float w = DesignKit.Width(worldName);
            worldName.rectTransform.sizeDelta = new Vector2(w + 2f, 60f);
            chip.sizeDelta = new Vector2(90f + w + 18f, 60f);
            worldPic.sprite = UIFactory.WorldSprite(m.scene);
            UIMotion.Pop(worldPic.transform, 0.8f);
        }

        void RefreshSlots(GameSession session)
        {
            int humans = 0, bots = 0, ready = 0;
            string keys = null;
            var waiting = new List<string>();
            var phones = session.Phones;
            for (int i = 0; i < 4; i++)
            {
                var s = session.Slots[i];
                var p = slots[i];
                bool human = s.IsHuman, away = s.IsReserved && !s.IsHuman;
                bool isPhone = s.source is PhoneInputSource;
                if (human && s.kind == ControllerKind.Keyboard && keys == null) keys = KeyboardHelp(s.source != null && s.source.Label.Contains("flèches"));
                bool isReady = human && (!isPhone || phones && phones.IsReady((CharacterId)i));
                if (human) humans++; else bots++;
                if (isReady) ready++;
                else if (human) waiting.Add("J" + humans);
                string state = human ? $"h|{humans}|{s.owner}|{s.kind}|{isReady}" : away ? $"a|{s.owner}" : "b";
                if (state == p.shown) continue;
                bool first = p.shown == null;
                if (!first && human && !p.shown.StartsWith("h")) SetFocus(i);   // un joueur vient de prendre ce caméléon : on le montre
                p.shown = state;

                string device = s.kind == ControllerKind.Phone ? "Téléphone" : s.kind == ControllerKind.Keyboard ? "Clavier" : "Manette";
                string badge = human ? $"{DesignKit.Shapes[Mathf.Clamp(humans - 1, 0, 3)]} J{humans}" : away ? "!" : "";
                p.badgeBg.gameObject.SetActive(human || away);
                p.badge.text = badge;
                float nameW = DesignKit.Width(p.name);
                p.badgeBg.rectTransform.anchoredPosition = new Vector2(84f + nameW + 8f, -22f);
                p.badgeBg.rectTransform.sizeDelta = new Vector2(DesignKit.Width(p.badge) + 16f, 22f);
                p.badgeBg.color = away ? DesignKit.Alert : DesignKit.Cream;
                if (human && isReady)
                {
                    p.status.text = "Prêt !"; p.status.color = DesignKit.Light[i]; p.sub.text = device;
                    p.border.sprite = DesignKit.Outline(22f, 3f); p.border.color = DesignKit.Main[i];
                    p.bg.color = DesignKit.A(DesignKit.Main[i], 0.22f);
                }
                else if (human)
                {
                    p.status.text = "Se prépare"; p.status.color = DesignKit.Cream; p.sub.text = device;
                    p.border.sprite = DesignKit.Outline(22f, 2f); p.border.color = DesignKit.A(DesignKit.Cream, 0.45f);
                    p.bg.color = DesignKit.A(DesignKit.Deep, 0.7f);
                }
                else if (away)
                {
                    p.status.text = "Reconnexion…"; p.status.color = DesignKit.Alert; p.sub.text = "Téléphone perdu";
                    p.border.sprite = DesignKit.Outline(22f, 3f); p.border.color = DesignKit.Alert;
                    p.bg.color = DesignKit.A(DesignKit.Deep, 0.7f);
                }
                else
                {
                    p.status.text = "Bot"; p.status.color = DesignKit.Soft; p.sub.text = "Place libre";
                    p.border.sprite = DesignKit.Outline(22f, 2f); p.border.color = DesignKit.A(DesignKit.Cream, 0.35f);
                    p.bg.color = DesignKit.A(DesignKit.Deep, 0.55f);
                }
                // étiquette au-dessus du caméléon
                var c = chameleons[i];
                c.tag.text = human ? $"{badge}{(isReady ? " · Prêt" : "")}" : away ? $"{s.owner} · reconnexion" : "Bot";
                c.tagBox.sizeDelta = new Vector2(DesignKit.Width(c.tag) + 28f, 31f);
                if (!first && human) UIMotion.Punch(p.box, 0.06f);
            }
            canPlay = humans > 0 && waiting.Count == 0;
            waitText = humans == 0 ? "Rejoins avec un téléphone" : "En attente : " + string.Join(", ", waiting);
            summary.text = $"{humans} {(humans > 1 ? "joueurs" : "joueur")} · {bots} {(bots > 1 ? "bots" : "bot")} · {ready} {(ready > 1 ? "prêts" : "prêt")}"
                + "<color=#BFD4CB>  ·  " + (keys ?? "Espace : jouer au clavier") + "  ·  Échap : retour</color>";
        }

        /// <summary>Toutes les touches, dès qu'un joueur prend le clavier : nulle part ailleurs le pouvoir et le camouflage ne donnaient la leur.</summary>
        public static string KeyboardHelp(bool arrows) => arrows
            ? "Flèches : bouger  ·  J : sauter  ·  K : langue  ·  L : pouvoir  ·  M : se camoufler"
            : "ZQSD : bouger  ·  Espace : sauter  ·  E : langue  ·  F : pouvoir  ·  Maj : se camoufler";

        void RefreshLaunch()
        {
            float left = menu.CountdownLeft;
            launchFace.enabled = launchLip.enabled = canPlay;
            launchBorder.enabled = !canPlay;
            launchTitle.color = canPlay ? DesignKit.Ink : DesignKit.Soft;
            launchTitle.fontSize = canPlay ? 38f : 34f;
            launchSub.color = canPlay ? DesignKit.Ink : DesignKit.Soft;
            launchSub.text = canPlay ? "Tout le monde est prêt !" + (left > 0f ? $" {Mathf.CeilToInt(left)}" : "") : waitText;
            if (!canPlay) launchBox.localScale = Vector3.one;
            else if (!UIMotion.Reduced) launchBox.localScale = Vector3.one * (1f + 0.015f * (0.5f - 0.5f * Mathf.Cos(Time.unscaledTime * 2.4f)));
        }
    }
}

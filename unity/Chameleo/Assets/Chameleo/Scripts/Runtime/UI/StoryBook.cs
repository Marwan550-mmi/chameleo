using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Chameleo
{
    /// <summary>
    /// Livre de conte d'introduction, au premier lancement de la campagne (map 1) : un vieux livre s'ouvre, ses pages illustrées
    /// s'animent et se tournent, une berceuse de boîte à musique l'accompagne. L'histoire (<see cref="StoryText"/>) pose l'enjeu
    /// commun et présente les quatre caméléons : portrait, couleur, pouvoir et petit exemple animé de ce pouvoir.
    /// - Voix off : si Resources/Chameleo/Histoire/voix_&lt;id&gt; existe, elle est lue et règle la durée de la page ;
    ///   sinon le texte s'écrit et la page reste le temps de le lire.
    /// - Commandes : Saut / Espace / A pour la page suivante (un premier appui affiche tout le texte) ; Pouvoir / Échap / B pour
    ///   passer, en deux appuis (on ne passe pas l'histoire par erreur). Les boutons sont aussi cliquables. Les téléphones
    ///   servent de manettes ; rien ne s'affiche sur eux.
    /// - Vu une fois (PlayerPrefs) : il ne se rejoue ni aux maps suivantes ni aux parties suivantes.
    /// </summary>
    public class StoryBook : MonoBehaviour
    {
        public const string SeenKey = "chameleo.histoire.vue";
        const int Order = 900;                                       // au-dessus des menus, sous le fondu au noir
        const float BookWidth = 1560f, BookHeight = 760f, BookY = 80f, ClosedShift = -390f, ArtInset = 44f;
        const float FadeSeconds = 0.6f, CoverSeconds = 3.6f, OpenSeconds = 1.3f, TurnSeconds = 0.8f;
        const float TypeSpeed = 34f, ReadSpeed = 13f, ReadPadding = 3f, VoicePadding = 1.6f, SkipWindow = 4f;
        const float MusicLevel = 0.5f, MusicDucked = 0.22f, MusicFade = 0.6f;

        static readonly Color PageColor = new Color(0.98f, 0.94f, 0.85f);
        static readonly Color PageEdge = new Color(0.86f, 0.79f, 0.66f);
        static readonly Color Leather = new Color(0.37f, 0.2f, 0.12f);
        static readonly Color LeatherDark = new Color(0.2f, 0.11f, 0.06f);
        static readonly Color Gold = new Color(1f, 0.8f, 0.36f);
        static readonly Color InkBrown = new Color(0.27f, 0.18f, 0.12f);
        static readonly Color Crystal = new Color(0.45f, 0.75f, 1f);

        public static StoryBook Current { get; private set; }
        /// <summary>En mode batch (tests), le livre ne s'ouvre au lancement que si un test le demande.</summary>
        public static bool PlayInBatchMode;
        public static bool Seen => PlayerPrefs.GetInt(SeenKey, 0) == 1;

        /// <summary>Le livre s'ouvre avant la première map de la campagne, une seule fois.</summary>
        public static bool ShouldPlay(string scene) =>
            !Seen && MapCatalog.IndexOf(scene) == 0 && (!Application.isBatchMode || PlayInBatchMode);

        public bool Finished { get; private set; }
        public bool Skipped { get; private set; }
        public bool Opened { get; private set; }
        public int PageIndex { get; private set; } = -1;
        /// <summary>Caméléon présenté sur la page ouverte (tests).</summary>
        public CharacterId? Hero { get; private set; }
        public bool SkipArmed => Time.unscaledTime < skipArmedUntil;
        public bool TextComplete => typed >= charCount;

        CanvasGroup group, spreadGroup, coverGroup, coverFace, artGroup, textGroup;
        RectTransform book, spread, leftPage, rightPage, art, header, cover, leaf;
        Image coverBody, leafShade;
        TMP_Text story, pageNumber;
        UIButton nextButton, skipButton;
        AudioSource music, voice, fx;
        CharacterRoster roster;
        Action<float> animate;
        float pageStart, artStart, duration, typed, typeSpeed, skipArmedUntil = -1f;
        int charCount;
        bool nextAsked, skipAsked, closing;

        /// <summary>Ouvre le livre (dans la scène active) ; il se détruit avec elle.</summary>
        public static StoryBook Open()
        {
            if (Current) return Current;
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.ScreenCanvas("Livre_Conte", Order);
            var b = canvas.gameObject.AddComponent<StoryBook>();
            Current = b;
            b.Build((RectTransform)canvas.transform);
            b.StartCoroutine(b.Run());
            return b;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        public void RequestNext() => nextAsked = true;

        /// <summary>Premier appui : « appuie encore » ; second appui dans la foulée : on passe l'histoire.</summary>
        public void RequestSkip()
        {
            if (SkipArmed) { skipAsked = true; return; }
            skipArmedUntil = Time.unscaledTime + SkipWindow;
            AudioManager.PlayUI(Sfx.UiMove);
        }

        // ------------------------------------------------------------------ construction

        void Build(RectTransform root)
        {
            roster = CharacterRoster.Load();
            group = UIFactory.Group(root);
            group.alpha = 0f;
            group.blocksRaycasts = group.interactable = true;

            var back = UIFactory.Panel(root, "Fond", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.JungleDeep, false);
            back.raycastTarget = true;                               // rien ne se clique dans le menu en dessous
            var forest = UIFactory.WorldSprite("Niveau01_GrandeForet");
            if (forest)
            {
                var pic = UIFactory.Stretch(root, "Foret").gameObject.AddComponent<Image>();
                pic.sprite = forest;
                pic.color = new Color(0.2f, 0.24f, 0.25f);
                pic.raycastTarget = false;
            }
            UIFactory.EdgeShade(root, "Voile_Haut", true, 260f, new Color(0f, 0f, 0f, 0.55f));
            UIFactory.EdgeShade(root, "Voile_Bas", false, 320f, new Color(0f, 0f, 0f, 0.7f));

            book = UIFactory.Node(root, "Livre", new Vector2(0.5f, 0.5f), new Vector2(ClosedShift, BookY), new Vector2(BookWidth, BookHeight));
            BuildSpread();
            BuildCover();
            BuildControls(root);

            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.playOnAwake = false;
            music.volume = 0f;
            voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            fx = gameObject.AddComponent<AudioSource>();
            fx.playOnAwake = false;
        }

        void BuildSpread()
        {
            spread = UIFactory.Stretch(book, "Double_Page");
            spreadGroup = UIFactory.Group(spread);
            spreadGroup.alpha = 0f;
            Vector2 mid = new Vector2(0.5f, 0.5f);
            UIFactory.Panel(spread, "Ombre", Vector2.zero, Vector2.one, mid, new Vector2(0f, -22f), new Vector2(70f, 50f), new Color(0f, 0f, 0f, 0.45f));
            UIFactory.Panel(spread, "Plat_Arriere", Vector2.zero, Vector2.one, mid, Vector2.zero, new Vector2(40f, 34f), LeatherDark);
            UIFactory.Panel(spread, "Tranche", Vector2.zero, Vector2.one, mid, new Vector2(0f, -5f), new Vector2(16f, 10f), PageEdge);
            leftPage = PagePanel("Page_Gauche", 0f);
            rightPage = PagePanel("Page_Droite", 1f);
            UIFactory.Panel(spread, "Pli_Ombre", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), mid, Vector2.zero, new Vector2(90f, 0f), new Color(0.45f, 0.3f, 0.18f, 0.13f), false);
            UIFactory.Panel(spread, "Pli", new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), mid, Vector2.zero, new Vector2(4f, 0f), new Color(0.4f, 0.26f, 0.16f, 0.4f), false);

            // planche d'illustration : un cadre brun, l'image recadrée dedans
            float frame = (ArtInset - 6f) * 2f;
            UIFactory.Panel(leftPage, "Cadre", Vector2.zero, Vector2.one, mid, Vector2.zero, new Vector2(-frame, -frame), new Color(0.42f, 0.29f, 0.18f));
            art = UIFactory.Stretch(leftPage, "Illustration", ArtInset);
            art.gameObject.AddComponent<RectMask2D>();
            artGroup = UIFactory.Group(art);

            var textBox = UIFactory.Stretch(rightPage, "Recit");
            textGroup = UIFactory.Group(textBox);
            header = UIFactory.Node(textBox, "Entete", new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(620f, 210f));
            story = UIFactory.TextFill(textBox, "Texte", "", TextRole.Body, InkBrown, TextAlignmentOptions.MidlineLeft, new Vector4(84f, 100f, 84f, 96f));
            story.fontSize = 38f;
            story.lineSpacing = 14f;
            story.textWrappingMode = TextWrappingModes.Normal;
            pageNumber = UIFactory.Text(rightPage, "Numero", "", TextRole.Caption, UITheme.WithAlpha(InkBrown, 0.6f), TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0f, 46f), new Vector2(240f, 30f));

            var leafBody = UIFactory.Panel(spread, "Feuille", new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, PageColor);
            leaf = leafBody.rectTransform;
            leafShade = UIFactory.Panel(leaf, "Ombre", Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero, new Color(0.3f, 0.2f, 0.1f, 0f));
            leaf.gameObject.SetActive(false);
        }

        RectTransform PagePanel(string name, float side) =>
            UIFactory.Panel(spread, name, new Vector2(side * 0.5f, 0f), new Vector2(0.5f + side * 0.5f, 1f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, PageColor).rectTransform;

        void BuildCover()
        {
            Vector2 mid = new Vector2(0.5f, 0.5f);
            cover = UIFactory.Rect(book, "Couverture", new Vector2(0.5f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(18f, 24f));
            coverGroup = UIFactory.Group(cover);
            UIFactory.Panel(cover, "Ombre", Vector2.zero, Vector2.one, mid, new Vector2(10f, -20f), new Vector2(40f, 40f), new Color(0f, 0f, 0f, 0.45f));
            coverBody = UIFactory.Panel(cover, "Cuir", Vector2.zero, Vector2.one, mid, Vector2.zero, Vector2.zero, Leather);
            var face = UIFactory.Stretch(cover, "Face");
            coverFace = UIFactory.Group(face);
            var frame = UIFactory.Panel(face, "Cadre", Vector2.zero, Vector2.one, mid, Vector2.zero, new Vector2(-70f, -70f), UITheme.WithAlpha(Gold, 0.9f));
            UIFactory.Panel(frame.transform, "Interieur", Vector2.zero, Vector2.one, mid, Vector2.zero, new Vector2(-10f, -10f), Leather);
            UIFactory.Icon(face, "Orne_Haut", UIIcon.Sparkle, 44f, Gold, new Vector2(0.5f, 1f), new Vector2(0f, -110f));
            var title = UIFactory.Text(face, "Titre", StoryText.Title, TextRole.Display, Gold, TextAlignmentOptions.Center, mid, new Vector2(0f, 120f), new Vector2(640f, 120f), TextFx.Shadow);
            title.fontSize = 100f;
            var sub = UIFactory.Text(face, "Sous_Titre", StoryText.Subtitle, TextRole.Heading, UITheme.Cream, TextAlignmentOptions.Center, mid, new Vector2(0f, 26f), new Vector2(640f, 60f));
            sub.fontSize = 38f;
            for (int i = 0; i < 4; i++)
            {
                var def = roster.Get((CharacterId)i);
                var gem = UIFactory.Disc(face, "Gemme_" + i, 52f, def ? def.color : Gold, mid, new Vector2(-117f + 78f * i, -96f));
                UIFactory.Disc(gem.transform, "Reflet", 16f, new Color(1f, 1f, 1f, 0.55f), mid, new Vector2(-9f, 9f));
            }
            UIFactory.Icon(face, "Orne_Bas", UIIcon.Leaf, 40f, Gold, new Vector2(0.5f, 0f), new Vector2(0f, 110f));
        }

        void BuildControls(RectTransform root)
        {
            nextButton = UIButton.Create(root, "Suivant", StoryText.Next, UIIcon.CaretRight, UIButton.Kind.Primary, new Vector2(0.5f, 0f), new Vector2(200f, 124f), new Vector2(360f, 72f));
            nextButton.Clicked += RequestNext;
            skipButton = UIButton.Create(root, "Passer", StoryText.Skip, UIIcon.X, UIButton.Kind.Ghost, new Vector2(0.5f, 0f), new Vector2(-220f, 124f), new Vector2(400f, 72f));
            skipButton.Clicked += RequestSkip;
            UIFactory.Text(root, "Aide", StoryText.Controls, TextRole.Label, UITheme.PaperSoft, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0f, 78f), new Vector2(1400f, 32f));
        }

        // ------------------------------------------------------------------ déroulé

        IEnumerator Run()
        {
            StartCoroutine(StoryMusic.Prepare());
            PageIndex = 0;
            yield return Fade(group, 1f, FadeSeconds);
            float coverEnd = Time.unscaledTime + PlayVoice(StoryText.Pages[0], CoverSeconds, out _);
            pageStart = artStart = Time.unscaledTime;
            animate = FloatCover;
            while (!skipAsked && Time.unscaledTime < coverEnd && !Take(ref nextAsked)) yield return null;
            if (!skipAsked) yield return OpenCover();
            for (int i = 1; i < StoryText.Pages.Length && !skipAsked; i++)
            {
                yield return TurnTo(i);
                while (!skipAsked)
                {
                    if (Take(ref nextAsked))
                    {
                        if (!TextComplete) typed = charCount;
                        else break;
                    }
                    if (TextComplete && Time.unscaledTime - pageStart >= duration) break;
                    yield return null;
                }
            }
            Skipped = skipAsked;
            PlayerPrefs.SetInt(SeenKey, 1);
            PlayerPrefs.Save();
            voice.Stop();
            closing = true;
            Finished = true;
        }

        static bool Take(ref bool flag)
        {
            bool was = flag;
            flag = false;
            return was;
        }

        IEnumerator OpenCover()
        {
            PlayFlip();
            Vector2 closed = book.anchoredPosition, open = new Vector2(0f, closed.y);
            for (float t = 0f; t < OpenSeconds; t += Time.unscaledDeltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, t / OpenSeconds);
                float sx = Mathf.Cos(k * Mathf.PI);                 // la couverture pivote sur le dos du livre : 1 → -1
                book.anchoredPosition = Vector2.Lerp(closed, open, k);
                cover.localScale = new Vector3(sx, 1f + 0.04f * Mathf.Sin(k * Mathf.PI), 1f);
                coverFace.alpha = sx > 0f ? 1f : 0f;
                coverBody.color = sx > 0f ? Leather : PageEdge;
                spreadGroup.alpha = Mathf.Clamp01(k * 3f);
                yield return null;
            }
            book.anchoredPosition = open;
            spreadGroup.alpha = 1f;
            animate = null;
            yield return Fade(coverGroup, 0f, 0.25f);
            cover.gameObject.SetActive(false);
            Opened = true;
        }

        /// <summary>Le texte s'efface, la feuille tourne sur le pli ; la nouvelle illustration est posée quand la feuille la couvre.</summary>
        IEnumerator TurnTo(int index)
        {
            var page = StoryText.Pages[index];
            PageIndex = index;
            voice.Stop();
            yield return Fade(textGroup, 0f, 0.18f);
            if (UIMotion.Reduced)
            {
                yield return Fade(artGroup, 0f, 0.2f);
                BuildArt(page);
                yield return Fade(artGroup, 1f, 0.3f);
            }
            else
            {
                PlayFlip();
                leaf.gameObject.SetActive(true);
                leaf.SetAsLastSibling();
                bool placed = false;
                for (float t = 0f; t < TurnSeconds; t += Time.unscaledDeltaTime)
                {
                    float k = Mathf.SmoothStep(0f, 1f, t / TurnSeconds);
                    float sx = Mathf.Cos(k * Mathf.PI);
                    leaf.localScale = new Vector3(sx, 1f + 0.03f * Mathf.Sin(k * Mathf.PI), 1f);
                    leafShade.color = new Color(0.3f, 0.2f, 0.1f, 0.25f * Mathf.Sin(k * Mathf.PI));
                    if (!placed && sx < 0f) { placed = true; BuildArt(page); }
                    yield return null;
                }
                if (!placed) BuildArt(page);
                leaf.gameObject.SetActive(false);
            }
            ShowText(page, index);
            yield return Fade(textGroup, 1f, 0.25f);
        }

        void ShowText(StoryText.Page page, int index)
        {
            Clear(header);
            bool hero = page.art == StoryText.Art.Hero;
            Hero = hero ? page.hero : (CharacterId?)null;
            if (hero) BuildHeader(page.hero);
            string body = GameText.TintNames(page.text, true);
            if (!hero && body.Length > 1 && char.IsLetter(body[0]))
                body = "<size=170%><color=#B5651D>" + body[0] + "</color></size>" + body.Substring(1);    // lettrine
            story.rectTransform.offsetMax = new Vector2(-84f, hero ? -300f : -96f);
            story.alignment = hero ? TextAlignmentOptions.TopLeft : TextAlignmentOptions.MidlineLeft;
            story.text = body;
            story.ForceMeshUpdate();
            charCount = story.textInfo.characterCount;
            typed = 0f;
            story.maxVisibleCharacters = 0;
            pageNumber.text = index + " / " + (StoryText.Pages.Length - 1);
            nextButton.SetLabel(index == StoryText.Pages.Length - 1 ? StoryText.Start : StoryText.Next);
            pageStart = Time.unscaledTime;
            duration = PlayVoice(page, ReadPadding + page.text.Length / ReadSpeed, out float voiceLength);
            typeSpeed = voiceLength > 0f ? Mathf.Max(TypeSpeed * 0.5f, charCount / (voiceLength * 0.92f)) : TypeSpeed;
        }

        /// <summary>Lit la voix off de la page si elle existe ; renvoie la durée de la page.</summary>
        float PlayVoice(StoryText.Page page, float fallback, out float voiceLength)
        {
            voiceLength = 0f;
            var clip = Resources.Load<AudioClip>("Chameleo/Histoire/voix_" + page.id);
            if (!clip || AudioManager.Muted) return fallback;
            voice.clip = clip;
            voice.volume = AudioManager.SfxVolume;
            voice.Play();
            voiceLength = clip.length;
            return clip.length + VoicePadding;
        }

        void PlayFlip()
        {
            if (AudioManager.Muted) return;
            fx.PlayOneShot(StoryMusic.PageTurn(), AudioManager.SfxVolume);
        }


        // ------------------------------------------------------------------ boucle

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (!Finished) ReadInput();
            if (charCount > 0 && typed < charCount) typed = Mathf.Min(charCount, typed + dt * typeSpeed);
            if (story) story.maxVisibleCharacters = Mathf.CeilToInt(typed);
            animate?.Invoke(Time.unscaledTime - artStart);
            string skipLabel = SkipArmed ? StoryText.SkipConfirm : StoryText.Skip;
            if (skipButton && skipButton.Label.text != skipLabel) skipButton.SetLabel(skipLabel);      // recentre icône et texte
            UpdateMusic(dt);
        }

        void UpdateMusic(float dt)
        {
            if (AudioManager.Muted) { music.volume = 0f; return; }
            if (!music.isPlaying && StoryMusic.Clip && !closing)
            {
                music.clip = StoryMusic.Clip;
                music.Play();
            }
            float target = closing ? 0f : (voice.isPlaying ? MusicDucked : MusicLevel) * AudioManager.MusicVolume / 0.55f;
            music.volume = Mathf.MoveTowards(music.volume, target, dt / MusicFade);
        }

        void ReadInput()
        {
            bool next = false, skip = false;
            var k = Keyboard.current;
            if (k != null)
            {
                next |= k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame;
                skip |= k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
            }
            foreach (var g in Gamepad.all)
            {
                next |= g.buttonSouth.wasPressedThisFrame || g.dpad.right.wasPressedThisFrame;
                skip |= g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame;
            }
            var session = GameSession.Instance;
            if (session)
                foreach (var s in session.Slots)
                {
                    if (!(s.source is PhoneInputSource) || !s.IsHuman) continue;
                    var f = s.source.Read();
                    next |= f.jumpPressed;
                    skip |= f.powerPressed;
                }
            if (next) RequestNext();
            if (skip) RequestSkip();
        }

        void FloatCover(float t)
        {
            if (UIMotion.Reduced) return;
            cover.localRotation = Quaternion.Euler(0f, 0f, 0.6f * Mathf.Sin(t * 1.3f));
            book.anchoredPosition = new Vector2(ClosedShift, BookY + 6f * Mathf.Sin(t * 1.1f));
        }

        static IEnumerator Fade(CanvasGroup g, float to, float seconds)
        {
            float from = g.alpha;
            for (float t = 0f; t < seconds; t += Time.unscaledDeltaTime)
            {
                g.alpha = Mathf.Lerp(from, to, t / seconds);
                yield return null;
            }
            g.alpha = to;
        }

        static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) Destroy(t.GetChild(i).gameObject);
        }

        // ------------------------------------------------------------------ illustrations (page de gauche)

        void BuildArt(StoryText.Page page)
        {
            Clear(art);
            animate = null;
            artStart = Time.unscaledTime;
            UIFactory.Panel(art, "Papier", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.95f, 0.89f, 0.78f), false);
            switch (page.art)
            {
                case StoryText.Art.World: animate = WorldArt(page.scene); break;
                case StoryText.Art.Night: animate = NightArt(page.scene); break;
                case StoryText.Art.Team: animate = TeamArt(); break;
                case StoryText.Art.Hero: animate = HeroArt(page.hero); break;
                case StoryText.Art.Bond: animate = BondArt(); break;
                case StoryText.Art.Road: animate = RoadArt(page.scene); break;
            }
        }

        Vector2 ArtSize => art.rect.size;

        /// <summary>Image d'un monde recadrée pour remplir la planche (sans déformation).</summary>
        Image Picture(string scene, Color tint)
        {
            var sprite = UIFactory.WorldSprite(scene);
            var img = UIFactory.Picture(art, "Image", sprite, new Vector2(0.5f, 0.5f), Vector2.zero, ArtSize);
            img.color = sprite ? tint : UITheme.JungleSoft;
            if (sprite)
            {
                float aspect = sprite.rect.width / sprite.rect.height;
                Vector2 area = ArtSize;
                float h = Mathf.Max(area.y, area.x / aspect);
                img.rectTransform.sizeDelta = new Vector2(h * aspect, h);
            }
            return img;
        }

        /// <summary>L'image avance et glisse lentement (effet Ken Burns).</summary>
        static void KenBurns(Image img, float t)
        {
            if (UIMotion.Reduced) return;
            float k = Mathf.Clamp01(t / 16f);
            img.rectTransform.localScale = Vector3.one * (1f + 0.12f * k);
            img.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(40f, -40f, k), Mathf.Lerp(-10f, 10f, k));
        }

        Action<float> WorldArt(string scene)
        {
            var img = Picture(scene, Color.white);
            return t => KenBurns(img, t);
        }

        /// <summary>La Source brille puis s'éteint ; le monde s'assombrit et quatre éclats de couleur s'envolent.</summary>
        Action<float> NightArt(string scene)
        {
            var img = Picture(scene, Color.white);
            var mid = new Vector2(0.5f, 0.5f);
            var halo = UIFactory.Picture(art, "Halo_Source", UISprites.Glow, mid, new Vector2(0f, 40f), new Vector2(380f, 380f));
            halo.raycastTarget = false;
            var source = UIFactory.Icon(art, "Source", UIIcon.Diamond, 120f, UITheme.Sun, mid, new Vector2(0f, 40f));
            var shards = new TMP_Text[4];
            var targets = new[] { new Vector2(-230f, 190f), new Vector2(230f, 200f), new Vector2(-210f, -170f), new Vector2(220f, -180f) };
            for (int i = 0; i < 4; i++)
            {
                var def = roster.Get((CharacterId)i);
                shards[i] = UIFactory.Icon(art, "Eclat_" + i, UIIcon.Diamond, 52f, def ? def.color : Gold, mid, new Vector2(0f, 40f));
                shards[i].alpha = 0f;
            }
            Color night = new Color(0.4f, 0.45f, 0.68f), ash = new Color(0.62f, 0.64f, 0.72f);
            return t =>
            {
                KenBurns(img, t);
                float dim = Mathf.Clamp01((t - 1.2f) / 1.4f);                 // la Source s'éteint
                img.color = Color.Lerp(Color.white, night, dim);
                float glow = 1f + 0.08f * Mathf.Sin(t * 5f) * (1f - dim);
                source.color = Color.Lerp(Color.Lerp(UITheme.Sun, Color.white, 0.35f), ash, dim);
                halo.color = UITheme.WithAlpha(UITheme.Sun, Mathf.Lerp(0.85f, 0f, dim));
                source.rectTransform.localScale = Vector3.one * glow;
                halo.rectTransform.localScale = Vector3.one * (glow + 0.1f * Mathf.Sin(t * 2f));
                float burst = Mathf.Clamp01((t - 2.2f) / 1.2f);                 // ses couleurs se brisent et s'en vont
                float e = 1f - Mathf.Pow(1f - burst, 3f);
                for (int i = 0; i < 4; i++)
                {
                    var r = shards[i].rectTransform;
                    r.anchoredPosition = Vector2.Lerp(new Vector2(0f, 40f), targets[i], e) + new Vector2(0f, 8f * Mathf.Sin(t * 2f + i));
                    r.localRotation = Quaternion.Euler(0f, 0f, e * (i % 2 == 0 ? 220f : -200f));
                    shards[i].alpha = burst <= 0f ? 0f : 0.65f + 0.35f * Mathf.Sin(t * 3f + i * 1.7f);
                }
            };
        }

        /// <summary>Les quatre caméléons apparaissent un à un, chacun avec sa lueur.</summary>
        Action<float> TeamArt()
        {
            var mid = new Vector2(0.5f, 0.5f);
            var spots = new[] { new Vector2(-150f, 150f), new Vector2(150f, 150f), new Vector2(-150f, -150f), new Vector2(150f, -150f) };
            var items = new RectTransform[4];
            var glows = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var def = roster.Get((CharacterId)i);
                var node = UIFactory.Node(art, "Cameleon_" + i, mid, spots[i], new Vector2(260f, 280f));
                glows[i] = UIFactory.Disc(node, "Lueur", 250f, UITheme.WithAlpha(def ? def.color : Gold, 0.25f), mid, new Vector2(0f, 20f));
                UIFactory.Portrait(node, "Portrait", def, 200f, mid, new Vector2(0f, 20f), 8f);
                var name = UIFactory.Text(node, "Nom", def ? def.displayName : "", TextRole.Heading, GameText.NameColor((CharacterId)i, true),
                    TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, -4f), new Vector2(260f, 44f));
                name.fontSize = 34f;
                node.localScale = Vector3.zero;
                items[i] = node;
            }
            return t =>
            {
                for (int i = 0; i < 4; i++)
                {
                    float k = Mathf.Clamp01((t - 0.3f - i * 0.45f) / 0.4f);
                    float scale = k <= 0f ? 0f : UIMotion.Reduced ? 1f : 1f + 0.15f * Mathf.Sin(k * Mathf.PI);
                    items[i].localScale = Vector3.one * scale;
                    items[i].anchoredPosition = spots[i] + new Vector2(0f, UIMotion.Reduced ? 0f : 5f * Mathf.Sin(t * 1.6f + i));
                    glows[i].rectTransform.localScale = Vector3.one * (1f + 0.06f * Mathf.Sin(t * 2.2f + i));
                }
            };
        }

        /// <summary>Portrait du caméléon, et en dessous un petit exemple animé de son pouvoir.</summary>
        Action<float> HeroArt(CharacterId id)
        {
            var def = roster.Get(id);
            var mid = new Vector2(0.5f, 0.5f);
            Color color = def ? def.color : Gold;
            var halo = UIFactory.Disc(art, "Halo", 440f, UITheme.WithAlpha(color, 0.22f), mid, new Vector2(0f, 110f));
            var portrait = UIFactory.Portrait(art, "Portrait", def, 320f, mid, new Vector2(0f, 110f), 10f);
            var card = UIFactory.Panel(art, "Exemple", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 26f), new Vector2(560f, 200f),
                UITheme.WithAlpha(Color.white, 0.6f));
            card.gameObject.AddComponent<RectMask2D>();
            string power = def ? def.power.name : "";
            var caption = UIFactory.Text(card.transform, "Legende", power + " : " + StoryText.PowerCaption(id), TextRole.Label, GameText.NameColor(id, true),
                TextAlignmentOptions.Center, new Vector2(0.5f, 0f), new Vector2(0f, 14f), new Vector2(540f, 38f));
            caption.fontSize = 28f;
            caption.font = UITheme.DisplayFont;
            var stage = UIFactory.Node(card.transform, "Scene", mid, new Vector2(0f, 22f), new Vector2(500f, 130f));
            var demo = PowerDemo(id, stage, color);
            UIMotion.Pop(portrait.transform, 0.8f, 0.45f);
            return t =>
            {
                if (!UIMotion.Reduced)
                {
                    halo.rectTransform.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(t * 2f));
                    portrait.rectTransform.anchoredPosition = new Vector2(0f, 110f + 6f * Mathf.Sin(t * 1.6f));
                }
                demo(t);
            };
        }

        /// <summary>Exemple visuel du pouvoir, en boucle : Force qui brise un cristal, onde qui révèle un danger caché,
        /// dôme qui renvoie un tir, lumière qui fait apparaître un indice.</summary>
        Action<float> PowerDemo(CharacterId id, RectTransform stage, Color color)
        {
            var mid = new Vector2(0.5f, 0.5f);
            Color deep = GameText.NameColor(id, true);
            switch (id)
            {
                case CharacterId.Caleo:
                {
                    var crystal = UIFactory.Icon(stage, "Cristal", UIIcon.Diamond, 86f, Crystal, mid, new Vector2(110f, 0f));
                    var halfA = UIFactory.Icon(stage, "Eclat_A", UIIcon.Diamond, 50f, Crystal, mid, new Vector2(110f, 0f));
                    var halfB = UIFactory.Icon(stage, "Eclat_B", UIIcon.Diamond, 50f, Crystal, mid, new Vector2(110f, 0f));
                    var fist = UIFactory.Icon(stage, "Poing", UIIcon.HandFist, 78f, deep, mid, new Vector2(-160f, 0f));
                    return t =>
                    {
                        float p = t % 2.4f;
                        float x = p < 0.25f ? Mathf.Lerp(-160f, -185f, p / 0.25f)                          // élan
                                : p < 0.6f ? Mathf.Lerp(-185f, 40f, Mathf.Pow((p - 0.25f) / 0.35f, 2f))      // coup
                                : Mathf.Lerp(40f, -160f, Mathf.Clamp01((p - 0.8f) / 0.6f));
                        fist.rectTransform.anchoredPosition = new Vector2(x, 0f);
                        bool broken = p >= 0.6f && p < 1.9f;
                        crystal.alpha = broken ? 0f : p >= 1.9f ? Mathf.Clamp01((p - 1.9f) / 0.4f) : 1f;
                        float b = broken ? Mathf.Clamp01((p - 0.6f) / 0.9f) : 0f;
                        halfA.alpha = halfB.alpha = broken ? 1f - b : 0f;
                        halfA.rectTransform.anchoredPosition = new Vector2(110f + 70f * b, 40f * b);
                        halfB.rectTransform.anchoredPosition = new Vector2(110f + 60f * b, -36f * b);
                        halfA.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -60f * b);
                        halfB.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 70f * b);
                    };
                }
                case CharacterId.Calea:
                {
                    var eye = UIFactory.Icon(stage, "Oeil", UIIcon.Eye, 80f, deep, mid, new Vector2(-170f, 0f));
                    var wave = UIFactory.RadialGauge(stage, "Onde", 80f, 0.08f, color, mid, new Vector2(-170f, 0f));
                    wave.fillAmount = 1f;
                    UIFactory.Icon(stage, "Buisson", UIIcon.Plant, 84f, new Color(0.3f, 0.5f, 0.3f), mid, new Vector2(140f, -4f));
                    var danger = UIFactory.Icon(stage, "Danger", UIIcon.Warning, 64f, UITheme.Danger, mid, new Vector2(140f, 42f));
                    return t =>
                    {
                        float p = t % 2.6f;
                        float k = Mathf.Clamp01(p / 1.4f);
                        wave.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(90f, 520f, k);
                        wave.color = UITheme.WithAlpha(color, 0.8f * (1f - k));
                        float seen = Mathf.Clamp01((p - 1.05f) / 0.25f) * (1f - Mathf.Clamp01((p - 2.25f) / 0.3f));
                        danger.alpha = seen;
                        danger.rectTransform.localScale = Vector3.one * (1f + (p < 1.6f ? 0.25f * seen * Mathf.Abs(Mathf.Sin(p * 9f)) : 0f));
                        eye.rectTransform.localScale = Vector3.one * (1f + (p < 0.5f ? 0.12f * Mathf.Max(0f, Mathf.Sin(p * 6f)) : 0f));
                    };
                }
                case CharacterId.Caleon:
                {
                    var dome = UIFactory.Disc(stage, "Dome", 180f, UITheme.WithAlpha(color, 0.2f), mid, new Vector2(-60f, 0f));
                    var rim = UIFactory.RadialGauge(stage, "Bord", 180f, 0.05f, color, mid, new Vector2(-60f, 0f));
                    rim.fillAmount = 1f;
                    UIFactory.Icon(stage, "Bouclier", UIIcon.Shield, 70f, deep, mid, new Vector2(-60f, 0f));
                    var shot = UIFactory.Disc(stage, "Tir", 22f, UITheme.Danger, mid, new Vector2(230f, 0f));
                    return t =>
                    {
                        float p = t % 2f;
                        const float hit = 0.7f, edge = -60f + 92f;
                        Vector2 pos = p < hit ? new Vector2(Mathf.Lerp(230f, edge, p / hit), 0f)
                                              : new Vector2(edge + 170f * (p - hit), 110f * (p - hit));       // renvoyé par le dôme
                        shot.rectTransform.anchoredPosition = pos;
                        shot.color = UITheme.WithAlpha(UITheme.Danger, p < hit ? 1f : Mathf.Clamp01(1f - (p - hit) / 0.6f));
                        float flash = p >= hit ? Mathf.Clamp01(1f - (p - hit) / 0.35f) : 0f;
                        dome.color = UITheme.WithAlpha(color, 0.2f + 0.35f * flash);
                        float s = 1f + 0.04f * Mathf.Sin(t * 2.4f) + 0.08f * flash;
                        dome.rectTransform.localScale = rim.rectTransform.localScale = Vector3.one * s;
                    };
                }
                default:
                {
                    var spark = UIFactory.Icon(stage, "Etincelle", UIIcon.Sparkle, 70f, deep, mid, new Vector2(-170f, 0f));
                    var beam = UIFactory.Panel(stage, "Rayon", mid, mid, new Vector2(0f, 0.5f), new Vector2(-130f, 0f), new Vector2(0f, 10f), UITheme.WithAlpha(Gold, 0.7f));
                    var glow = UIFactory.Disc(stage, "Lueur", 120f, UITheme.WithAlpha(Gold, 0f), mid, new Vector2(140f, 0f));
                    var hint = UIFactory.Icon(stage, "Indice", UIIcon.Footprints, 72f, UITheme.SunDeep, mid, new Vector2(140f, 0f));
                    return t =>
                    {
                        float p = t % 2.8f;
                        spark.rectTransform.localScale = Vector3.one * (1f + (p < 0.7f ? 0.25f * Mathf.Max(0f, Mathf.Sin(p * 5f)) : 0f));
                        spark.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Min(p, 0.7f) * 60f);
                        float grow = Mathf.Clamp01((p - 0.4f) / 0.5f) * (1f - Mathf.Clamp01((p - 1.3f) / 0.4f));
                        beam.rectTransform.sizeDelta = new Vector2(230f * Mathf.Clamp01((p - 0.4f) / 0.5f), 10f);
                        beam.color = UITheme.WithAlpha(Gold, 0.7f * grow);
                        float shown = Mathf.Clamp01((p - 0.9f) / 0.4f) * (1f - Mathf.Clamp01((p - 2.3f) / 0.4f));
                        hint.alpha = shown;
                        glow.color = UITheme.WithAlpha(Gold, 0.35f * shown);
                        glow.rectTransform.localScale = Vector3.one * (1f + 0.1f * Mathf.Sin(t * 4f));
                    };
                }
            }
        }

        /// <summary>Le lien : quatre portraits qui tournent ensemble et se rapprochent, l'anneau doré qui se remplit.</summary>
        Action<float> BondArt()
        {
            var mid = new Vector2(0.5f, 0.5f);
            var center = new Vector2(0f, 40f);
            UIFactory.RadialGauge(art, "Lien_Fond", 300f, 0.1f, UITheme.WithAlpha(InkBrown, 0.12f), mid, center).fillAmount = 1f;
            var ring = UIFactory.RadialGauge(art, "Lien", 300f, 0.1f, UITheme.SunDeep, mid, center);
            ring.fillAmount = 0f;
            var heart = UIFactory.Icon(art, "Coeur", UIIcon.Heart, 96f, UITheme.SunDeep, mid, center);
            var faces = new RectTransform[4];
            for (int i = 0; i < 4; i++)
                faces[i] = UIFactory.Portrait(art, "Portrait_" + i, roster.Get((CharacterId)i), 120f, mid, center, 6f).rectTransform;
            var caption = UIFactory.Text(art, "Legende", StoryText.BondCaption, TextRole.Label, InkBrown, TextAlignmentOptions.Center,
                new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(600f, 40f));
            caption.fontSize = 30f;
            caption.font = UITheme.DisplayFont;
            return t =>
            {
                float fill = Mathf.Clamp01(t / 4.5f);
                ring.fillAmount = fill;
                float radius = Mathf.Lerp(250f, 205f, fill);
                float spin = UIMotion.Reduced ? 0f : t * 0.35f;
                for (int i = 0; i < 4; i++)
                {
                    float a = spin + i * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                    faces[i].anchoredPosition = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                }
                float beat = fill >= 1f ? 0.14f : 0.05f;
                heart.rectTransform.localScale = Vector3.one * (1f + beat * Mathf.Max(0f, Mathf.Sin(t * 4.5f)));
                heart.color = Color.Lerp(UITheme.WithAlpha(UITheme.SunDeep, 0.5f), UITheme.Danger, fill);
            };
        }

        /// <summary>La canopée, et les quatre lueurs qui se mettent en route.</summary>
        Action<float> RoadArt(string scene)
        {
            var img = Picture(scene, new Color(0.92f, 0.9f, 0.85f));
            var bottom = new Vector2(0.5f, 0f);
            var lights = new RectTransform[4];
            for (int i = 0; i < 4; i++)
            {
                var def = roster.Get((CharacterId)i);
                Color c = def ? def.color : Gold;
                var halo = UIFactory.Disc(art, "Lueur_" + i, 70f, UITheme.WithAlpha(c, 0.35f), bottom, Vector2.zero);
                UIFactory.Disc(halo.transform, "Coeur", 30f, c, new Vector2(0.5f, 0.5f), Vector2.zero);
                lights[i] = halo.rectTransform;
            }
            return t =>
            {
                KenBurns(img, t);
                for (int i = 0; i < 4; i++)
                {
                    float x = -150f + i * 90f + (UIMotion.Reduced ? 0f : Mathf.Min(t * 9f, 120f));
                    float hop = UIMotion.Reduced ? 0f : Mathf.Abs(Mathf.Sin(t * 3f + i * 0.8f)) * 14f;
                    lights[i].anchoredPosition = new Vector2(x, 90f + hop);
                }
            };
        }

        // ------------------------------------------------------------------ en-tête du personnage (page de droite)

        void BuildHeader(CharacterId id)
        {
            var def = roster.Get(id);
            if (!def) return;
            Color deep = GameText.NameColor(id, true);
            var top = new Vector2(0f, 1f);
            var name = UIFactory.Text(header, "Nom", def.displayName, TextRole.Display, deep, TextAlignmentOptions.Left, top, Vector2.zero, new Vector2(620f, 86f));
            name.fontSize = 78f;
            var title = UIFactory.Text(header, "Titre", def.title, TextRole.Heading, UITheme.WithAlpha(InkBrown, 0.8f), TextAlignmentOptions.Left, top, new Vector2(0f, -88f), new Vector2(620f, 46f));
            title.fontSize = 36f;
            var pill = UIFactory.Panel(header, "Pouvoir", top, top, top, new Vector2(0f, -146f), new Vector2(340f, 58f), deep);
            UIFactory.Icon(pill.transform, "Icone", GameText.PowerIcon(id), 32f, UITheme.Paper, new Vector2(0f, 0.5f), new Vector2(34f, 0f));
            var label = UIFactory.Text(pill.transform, "Nom_Pouvoir", def.power.name, TextRole.Label, UITheme.Paper, TextAlignmentOptions.Left,
                new Vector2(0f, 0.5f), new Vector2(72f, 0f), new Vector2(400f, 50f));
            label.rectTransform.pivot = new Vector2(0f, 0.5f);
            label.fontSize = 28f;
            label.font = UITheme.DisplayFont;
            pill.rectTransform.sizeDelta = new Vector2(label.GetPreferredValues(def.power.name).x + 102f, 58f);
        }
    }
}

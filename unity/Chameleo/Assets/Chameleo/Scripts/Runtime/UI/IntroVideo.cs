using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Chameleo
{
    /// <summary>
    /// L'histoire d'introduction, un livre filmé (<c>StreamingAssets/intro.mp4</c>, H.264/AAC, lu par le navigateur en WebGL).
    /// Elle s'ouvre au premier départ en partie après chaque ouverture (ou rechargement) du jeu, quelle que soit la map ; jamais une
    /// deuxième fois avant un rechargement (<see cref="ShouldPlay"/>).
    /// - Déjà vue sur ce navigateur : un choix vient avant le livre (« Passer l'histoire » / « Voir l'histoire ») ; sans réponse, elle commence.
    /// - « Page suivante » (Entrée / Espace / flèche droite / A / téléphone) : au vrai début de la page suivante ; à la dernière, « Jouer ».
    /// - « Passer l'histoire » (Échap / retour arrière / B / Start / téléphone) : fin immédiate, bouton visible pendant toute la lecture.
    /// - Si la vidéo ne se lit pas (fichier absent, erreur du navigateur, délai dépassé, image figée), <see cref="Finished"/> passe à
    ///   vrai : le jeu continue sans l'histoire.
    /// - Son refusé par le navigateur (personne n'a encore touché au PC) : l'histoire se lit sans son, qui revient au premier appui.
    /// </summary>
    public class IntroVideo : MonoBehaviour
    {
        public const string SeenKey = "chameleo.intro.vue";
        public const string FileName = "intro.mp4";
        const int Order = 900;                                       // au-dessus des menus, sous le fondu au noir
        const float PrepareTimeout = 25f, FadeSeconds = 0.5f, EndMargin = 0.4f, SeekTimeout = 6f, StallTimeout = 12f, BlockedAfter = 2.5f;
        /// <summary>Après une page tournée, les appuis sont ignorés un instant : un double appui ne saute jamais deux pages.</summary>
        const float Settle = 0.6f;
        const float ChoiceSeconds = 10f;

        /// <summary>
        /// Début de chaque page, en secondes, relevé image par image dans la vidéo (24/12/2026) : la nouvelle page est posée à plat et la
        /// voix n'a pas encore repris (elle reprend environ 0,6 s après). La couverture, puis les huit chapitres : Chromatopia,
        /// Bourg-Feuillu, La Ferme aux Lucioches, Les quatre enfants, Le réveil, La ferme en danger, La légende, Le départ.
        /// À relever de nouveau si la vidéo change.
        /// </summary>
        static readonly double[] Starts = { 0.0, 11.4, 39.6, 65.0, 92.2, 130.2, 160.8, 191.2, 225.2 };
        public static IReadOnlyList<double> PageStarts => Starts;

        public static IntroVideo Current { get; private set; }
        /// <summary>L'histoire (ou le choix qui la précède) est à l'écran : les téléphones affichent ses deux boutons (<see cref="PhoneLobby"/>).</summary>
        public static bool IsPlaying => Current && !Current.Finished;
        /// <summary>En mode batch (tests), l'intro ne se joue que si un test le demande.</summary>
        public static bool PlayInBatchMode;
        /// <summary>Tests : autre fichier que <see cref="FileName"/>.</summary>
        public static string FileOverride;
        /// <summary>Déjà vue ou passée une fois sur ce navigateur : on propose de la passer avant d'ouvrir le livre.</summary>
        public static bool Seen => PlayerPrefs.GetInt(SeenKey, 0) == 1;
        /// <summary>Déjà lancée depuis l'ouverture du jeu ; en mémoire seulement, donc remis à zéro quand la page est rechargée.</summary>
        static bool openedOnce;
        /// <summary>Quelqu'un a appuyé sur une touche ou cliqué sur ce PC : le navigateur autorise alors le son.</summary>
        static bool touched;
        static IDisposable touchWatch;

        /// <summary>Premier départ en partie depuis l'ouverture du jeu, sur n'importe quelle map de la campagne.</summary>
        public static bool ShouldPlay(string scene) =>
            !openedOnce && MapCatalog.IndexOf(scene) >= 0 && (!Application.isBatchMode || PlayInBatchMode);

        /// <summary>Comme si la page venait d'être rechargée (tests).</summary>
        public static void ForgetOpening() => openedOnce = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void WatchTouch()
        {
            openedOnce = touched = false;
            touchWatch?.Dispose();
            touchWatch = InputSystem.onAnyButtonPress.Call(c =>
            {
                if (!(c.device is Keyboard || c.device is Mouse || c.device is Touchscreen)) return;
                touched = true;                                      // une manette ne compte pas pour le navigateur
                touchWatch?.Dispose();
                touchWatch = null;
            });
        }

        public bool Finished { get; private set; }
        public bool Skipped { get; private set; }
        /// <summary>La vidéo n'a pas pu être lue (erreur de préparation).</summary>
        public bool Failed { get; private set; }

        /// <summary>« Passer l'histoire » ou « Voir l'histoire » : la question est à l'écran, le livre n'est pas encore ouvert.</summary>
        public bool Choosing { get; private set; }
        /// <summary>Page du livre à l'écran (0 : la couverture).</summary>
        public int Page { get; private set; }
        public bool OnLastPage => !Choosing && Page == Starts.Length - 1;
        /// <summary>Page annoncée aux téléphones : -1 pendant le choix.</summary>
        public int PhonePage => Choosing ? -1 : Page;
        /// <summary>Un appui sur « Page suivante » compte (faux pendant que la page change, et un court instant après).</summary>
        public bool AcceptsNext => !Finished && !jumping && (Choosing || playing) && Time.unscaledTime >= settledAt;
        public double VideoTime => player && prepared ? player.time : 0.0;
        public RenderTexture Picture => target;
        public string NextLabel => Choosing ? "Voir l'histoire" : OnLastPage ? "Jouer" : "Page suivante";
        public string SkipLabel => "Passer l'histoire";

        VideoPlayer player;
        RenderTexture target;
        CanvasGroup group, choiceGroup;
        RawImage screen;
        UIButton nextButton, skipButton, seeButton, passButton;
        TMP_Text choiceTimer;
        GameObject soundHint;
        bool nextAsked, skipAsked, prepared, playing, jumping, seekDone, reachedEnd, muted;
        float settledAt;
        string error;

        public static IntroVideo Open()
        {
            if (Current) return Current;
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.ScreenCanvas("Intro_Video", Order);
            var v = canvas.gameObject.AddComponent<IntroVideo>();
            Current = v;
            openedOnce = true;
            v.Build((RectTransform)canvas.transform);
            v.StartCoroutine(v.Run());
            return v;
        }

        /// <summary>Page suivante (ou « Voir l'histoire » pendant le choix). Ignoré pendant que la page change.</summary>
        public void RequestNext() { if (AcceptsNext) nextAsked = true; }
        /// <summary>Même demande, venue d'un écran qui montrait <paramref name="fromPage"/> : ignorée si la page a déjà tourné.</summary>
        public void RequestNext(int fromPage) { if (fromPage == PhonePage) RequestNext(); }
        /// <summary>« Passer l'histoire » : tout le livre.</summary>
        public void RequestSkip() => skipAsked = true;

        void OnDestroy()
        {
            if (Current == this) Current = null;
            Release();
        }

        void Release()
        {
            if (player) { player.Stop(); player.errorReceived -= OnError; player.loopPointReached -= OnEnded; player.seekCompleted -= OnSeeked; }
            if (target) { target.Release(); Destroy(target); target = null; }
        }

        void OnError(VideoPlayer vp, string message) { error = message; }
        void OnEnded(VideoPlayer vp) { reachedEnd = true; }
        void OnSeeked(VideoPlayer vp) { seekDone = true; }

        // ------------------------------------------------------------------ construction

        void Build(RectTransform root)
        {
            group = UIFactory.Group(root);
            group.alpha = 0f;
            group.blocksRaycasts = group.interactable = true;

            var back = UIFactory.Panel(root, "Fond", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, Color.black, false);
            back.raycastTarget = true;                               // rien ne se clique dans le menu en dessous

            var rt = UIFactory.Stretch(root, "Video");
            screen = rt.gameObject.AddComponent<RawImage>();
            screen.color = Color.black;
            screen.raycastTarget = false;
            var fit = rt.gameObject.AddComponent<AspectRatioFitter>();   // 16:9, bandes noires si l'écran est autre
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 16f / 9f;

            target = new RenderTexture(1280, 720, 0, RenderTextureFormat.ARGB32) { name = "IntroVideo" };
            target.Create();

            player = gameObject.AddComponent<VideoPlayer>();
            player.playOnAwake = false;
            player.isLooping = false;
            player.source = VideoSource.Url;
            player.url = Path.Combine(Application.streamingAssetsPath, FileOverride ?? FileName);
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = target;
            player.aspectRatio = VideoAspectRatio.Stretch;
            player.skipOnDrop = true;
            player.waitForFirstFrame = true;
            player.errorReceived += OnError;
            player.seekCompleted += OnSeeked;
            // Son direct (en WebGL, le navigateur le gère ; l'AudioSource n'est pas permise sur cette plateforme).
            player.audioOutputMode = VideoAudioOutputMode.Direct;
            for (ushort i = 0; i < player.audioTrackCount; i++) player.SetDirectAudioVolume(i, AudioManager.Muted ? 0f : 1f);

            nextButton = UIButton.Create(root, "Suivant", NextLabel, UIIcon.CaretRight, UIButton.Kind.Primary, new Vector2(1f, 0f), new Vector2(-40f, 36f), new Vector2(380f, 76f));
            nextButton.Clicked += RequestNext;
            skipButton = UIButton.Create(root, "Passer", SkipLabel, UIIcon.X, UIButton.Kind.Ghost, new Vector2(1f, 1f), new Vector2(-40f, -32f), new Vector2(380f, 72f));
            skipButton.Clicked += RequestSkip;
            var hint = UIFactory.Panel(root, "Son", Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(40f, 40f), new Vector2(620f, 64f), UITheme.WithAlpha(UITheme.JungleDeep, 0.92f));
            hint.sprite = UISprites.Rounded(32f);
            UIFactory.TextFill(hint.transform, "Texte", "Son coupé : appuie sur une touche du PC", TextRole.Label, UITheme.Paper, TextAlignmentOptions.Center);
            soundHint = hint.gameObject;
            soundHint.SetActive(false);
            if (Seen) BuildChoice(root);
        }

        /// <summary>La question posée avant le livre quand l'histoire a déjà été vue sur ce navigateur.</summary>
        void BuildChoice(RectTransform root)
        {
            var panel = UIFactory.Panel(root, "Choix", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.JungleDeep, false);
            panel.raycastTarget = true;
            choiceGroup = UIFactory.Group(panel);
            choiceGroup.blocksRaycasts = choiceGroup.interactable = true;
            var middle = new Vector2(0.5f, 0.5f);
            UIFactory.Text(panel.transform, "Titre", "L'histoire de Chaméléo", TextRole.Display, UITheme.Paper, TextAlignmentOptions.Center, middle, new Vector2(0f, 190f), new Vector2(1500f, 130f));
            UIFactory.Text(panel.transform, "Question", "Elle a déjà été vue ici. On la regarde encore ?", TextRole.Heading, UITheme.PaperSoft, TextAlignmentOptions.Center, middle, new Vector2(0f, 80f), new Vector2(1500f, 70f));
            passButton = UIButton.Create(panel.transform, "Passer_Choix", SkipLabel, UIIcon.X, UIButton.Kind.Secondary, middle, new Vector2(-270f, -60f), new Vector2(490f, 104f));
            passButton.Clicked += RequestSkip;
            seeButton = UIButton.Create(panel.transform, "Voir", "Voir l'histoire", UIIcon.CaretRight, UIButton.Kind.Primary, middle, new Vector2(270f, -60f), new Vector2(490f, 104f));
            seeButton.Clicked += RequestNext;
            passButton.Hovered += () => FocusChoice(false);
            seeButton.Hovered += () => FocusChoice(true);
            choiceTimer = UIFactory.Text(panel.transform, "Attente", "", TextRole.Label, UITheme.PaperSoft, TextAlignmentOptions.Center, middle, new Vector2(0f, -180f), new Vector2(1200f, 50f));
            Choosing = true;
        }

        void FocusChoice(bool see)
        {
            seeButton.SetFocused(see);
            passButton.SetFocused(!see);
        }

        // ------------------------------------------------------------------ déroulé

        IEnumerator Run()
        {
            player.Prepare();                                        // la vidéo se charge pendant le choix : pas d'attente ensuite
            if (Choosing)
            {
                yield return Choose();
                if (skipAsked) { Skipped = true; End(true); yield break; }
            }
            float giveUp = Time.unscaledTime + PrepareTimeout;
            while (!player.isPrepared && error == null && !skipAsked && Time.unscaledTime < giveUp) yield return null;
            if (skipAsked) { Skipped = true; End(true); yield break; }   // passée avant d'être prête : c'est bien un passage
            if (!player.isPrepared || error != null)
            {
                Fail(error ?? "délai de préparation dépassé");
                End(false);
                yield break;
            }

            prepared = true;
            Mute(false);
            screen.texture = target;
            screen.color = Color.white;
            player.loopPointReached += OnEnded;
            player.Play();
            playing = true;
            settledAt = Time.unscaledTime + Settle;
            AudioManager.PlayUI(Sfx.UiConfirm);
            StartCoroutine(Fade(1f));

            double lastTime = 0.0;
            float still = 0f;                                        // secondes sans que l'image avance
            bool moved = false;
            while (!skipAsked)
            {
                if (error != null) { Fail(error); break; }
                if (nextAsked)
                {
                    nextAsked = false;
                    if (OnLastPage) break;                           // « Jouer »
                    yield return TurnTo(Page + 1);
                    lastTime = 0.0;
                    still = 0f;
                    continue;
                }
                if (reachedEnd) break;
                double now = player.time;
                if (Math.Abs(now - lastTime) > 0.001) { moved |= now > 0.05; still = 0f; }
                else still += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
                lastTime = now;
                if (player.length > 0.0 && now >= player.length - EndMargin && still > 0.3f) break;   // filet : le temps ne bouge plus tout au bout
                if (!moved && !muted && !touched && still > BlockedAfter)
                {
                    // personne n'a touché au PC (tous les joueurs sont sur téléphone) : le navigateur refuse la vidéo avec du son
                    Mute(true);
                    player.Pause();
                    player.Play();
                    still = 0f;
                }
                if (still > StallTimeout) { Fail("image figée"); break; }
                if (muted && moved && PressedOnPc()) Mute(false);
                if (soundHint.activeSelf != (muted && moved)) soundHint.SetActive(muted && moved);
                if (Page + 1 < Starts.Length && now >= Starts[Page + 1]) ShowPage(Page + 1);   // la page tourne d'elle-même
                yield return null;
            }
            Skipped = skipAsked;
            End(!Failed);
        }

        IEnumerator Choose()
        {
            StartCoroutine(Fade(1f));
            settledAt = Time.unscaledTime + Settle;                  // la touche qui a lancé la partie ne répond pas à la question
            FocusChoice(true);
            float end = Time.unscaledTime + ChoiceSeconds;
            while (!skipAsked && !nextAsked && Time.unscaledTime < end)
            {
                choiceTimer.text = $"L'histoire commence dans {Mathf.CeilToInt(end - Time.unscaledTime)} s";
                yield return null;
            }
            nextAsked = false;
            Choosing = false;
            if (skipAsked) yield break;
            choiceGroup.blocksRaycasts = choiceGroup.interactable = false;
            choiceTimer.text = "";
            StartCoroutine(HideChoice());
        }

        IEnumerator HideChoice()
        {
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                choiceGroup.alpha = 1f - t / FadeSeconds;
                yield return null;
            }
            choiceGroup.gameObject.SetActive(false);
        }

        /// <summary>
        /// Ouvre une page : la lecture s'arrête (image et son), se place au début de la page, puis repart. Tant que la vidéo n'y est pas,
        /// l'image reste fixe : on ne revoit rien de la page d'avant.
        /// </summary>
        IEnumerator TurnTo(int page)
        {
            jumping = true;
            ShowPage(page);
            player.Pause();
            seekDone = false;
            player.time = Starts[page];
            float limit = Time.unscaledTime + SeekTimeout;
            while (!seekDone && !skipAsked && error == null && Time.unscaledTime < limit) yield return null;
            player.Play();
            while (player.time < Starts[page] - 0.05 && !skipAsked && error == null && Time.unscaledTime < limit) yield return null;
            jumping = false;
            nextAsked = false;
            settledAt = Time.unscaledTime + Settle;
        }

        void ShowPage(int page)
        {
            Page = page;
            settledAt = Time.unscaledTime + Settle;
            nextButton.SetLabel(NextLabel);
        }

        void Mute(bool on)
        {
            muted = on;
            int tracks = Mathf.Max(1, player.audioTrackCount);
            for (ushort i = 0; i < tracks; i++)
            {
                player.SetDirectAudioMute(i, on);
                player.SetDirectAudioVolume(i, AudioManager.Muted ? 0f : 1f);
            }
        }

        static bool PressedOnPc() =>
            Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame || Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        void Fail(string why)
        {
            Failed = true;
            Debug.LogWarning("[IntroVideo] Vidéo non lue : " + why);
        }

        void End(bool markSeen)
        {
            if (markSeen)
            {
                PlayerPrefs.SetInt(SeenKey, 1);
                PlayerPrefs.Save();
            }
            if (player) player.Stop();
            playing = Choosing = false;
            Finished = true;
            if (group) StartCoroutine(FadeOutAndHide());
        }

        IEnumerator FadeOutAndHide()
        {
            yield return Fade(0f);
            Destroy(gameObject);
        }

        IEnumerator Fade(float to)
        {
            float from = group.alpha;
            if (Mathf.Approximately(from, to)) yield break;
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
                if (to > 0f && Finished) yield break;                // le fondu de sortie a pris la main
                group.alpha = Mathf.Lerp(from, to, t / FadeSeconds);
                yield return null;
            }
            group.alpha = to;
        }

        // ------------------------------------------------------------------ commandes

        void Update()
        {
            if (!Finished) ReadInput();
        }

        void ReadInput()
        {
            bool next = false, skip = false, left = false, right = false;
            var k = Keyboard.current;
            if (k != null)
            {
                next |= k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame;
                skip |= k.escapeKey.wasPressedThisFrame || k.backspaceKey.wasPressedThisFrame;
                left |= k.leftArrowKey.wasPressedThisFrame;
                right |= k.rightArrowKey.wasPressedThisFrame;
            }
            foreach (var g in Gamepad.all)
            {
                next |= g.buttonSouth.wasPressedThisFrame;
                skip |= g.buttonEast.wasPressedThisFrame || g.startButton.wasPressedThisFrame;
                left |= g.dpad.left.wasPressedThisFrame || g.leftStick.left.wasPressedThisFrame;
                right |= g.dpad.right.wasPressedThisFrame || g.leftStick.right.wasPressedThisFrame;
            }
            if (Choosing)
            {
                if (left || right) { FocusChoice(right); AudioManager.PlayUI(Sfx.UiMove); }
                if (next && AcceptsNext && passButton.Focused) { next = false; skip = true; }
            }
            else next |= right;
            // téléphones : seulement leurs deux boutons (PhoneLobby, messages « next » et « skip »). Les boutons de la manette ne font
            // rien ici : un appui involontaire sur le pouvoir passait tout le livre.
            if (skip) RequestSkip();
            else if (next) RequestNext();
        }
    }
}

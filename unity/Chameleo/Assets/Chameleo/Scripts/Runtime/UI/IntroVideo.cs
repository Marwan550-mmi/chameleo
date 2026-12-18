using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.Video;

namespace Chameleo
{
    /// <summary>
    /// Vidéo d'introduction (remplace le livre de conte) : lecteur plein écran, au premier lancement de la campagne.
    /// Le fichier est <c>StreamingAssets/intro.mp4</c> (H.264/AAC, lu par le navigateur en WebGL). L'image est rendue dans une
    /// RenderTexture affichée par une RawImage sur un canvas superposé ; le son sort directement.
    /// - « Suivant » (Entrée / Espace / flèche droite / A / saut du téléphone) : saute au chapitre suivant ; au dernier, termine.
    /// - « Passer » (Échap / retour arrière / B / Start / pouvoir du téléphone) : fin immédiate.
    /// - Si la vidéo ne se prépare pas (fichier absent, erreur navigateur, délai dépassé), <see cref="Finished"/> passe à vrai
    ///   aussitôt : le jeu continue sans l'intro.
    /// Même interface que <see cref="StoryBook"/> : <see cref="ShouldPlay"/>, <see cref="Open"/>, <see cref="Finished"/>.
    /// </summary>
    public class IntroVideo : MonoBehaviour
    {
        public const string SeenKey = "chameleo.intro.vue";
        public const string FileName = "intro.mp4";
        const int Order = 900;                                       // au-dessus des menus, sous le fondu au noir
        const float PrepareTimeout = 25f, FadeSeconds = 0.5f, EndMargin = 0.4f, StartMargin = 1.5f, FallbackJump = 10f;
        /// <summary>Repères de chapitres, en fraction de la durée (début, puis un cinquième à chaque fois).</summary>
        static readonly float[] ChapterFractions = { 0f, 0.2f, 0.4f, 0.6f, 0.8f };

        public static IntroVideo Current { get; private set; }
        /// <summary>L'intro est à l'écran : les téléphones affichent « Passer l'histoire » (<see cref="PhoneLobby"/>).</summary>
        public static bool IsPlaying => Current && !Current.Finished;
        /// <summary>En mode batch (tests), l'intro ne se joue que si un test le demande.</summary>
        public static bool PlayInBatchMode;
        public static bool Seen => PlayerPrefs.GetInt(SeenKey, 0) == 1;

        /// <summary>L'intro se joue avant la première map de la campagne, une seule fois.</summary>
        public static bool ShouldPlay(string scene) =>
            !Seen && MapCatalog.IndexOf(scene) == 0 && (!Application.isBatchMode || PlayInBatchMode);

        public bool Finished { get; private set; }
        public bool Skipped { get; private set; }
        /// <summary>La vidéo n'a pas pu être lue (erreur de préparation).</summary>
        public bool Failed { get; private set; }

        VideoPlayer player;
        RenderTexture target;
        CanvasGroup group;
        RawImage screen;
        UIButton nextButton, skipButton;
        bool nextAsked, skipAsked, prepared, reachedEnd;
        string error;

        public static IntroVideo Open()
        {
            if (Current) return Current;
            UIFactory.EnsureEventSystem();
            var canvas = UIFactory.ScreenCanvas("Intro_Video", Order);
            var v = canvas.gameObject.AddComponent<IntroVideo>();
            Current = v;
            v.Build((RectTransform)canvas.transform);
            v.StartCoroutine(v.Run());
            return v;
        }

        public void RequestNext() => nextAsked = true;
        public void RequestSkip() => skipAsked = true;

        void OnDestroy()
        {
            if (Current == this) Current = null;
            Release();
        }

        void Release()
        {
            if (player) { player.Stop(); player.errorReceived -= OnError; player.loopPointReached -= OnEnded; }
            if (target) { target.Release(); Destroy(target); target = null; }
        }

        void OnError(VideoPlayer vp, string message) { error = message; }
        void OnEnded(VideoPlayer vp) { reachedEnd = true; }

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
            player.url = Path.Combine(Application.streamingAssetsPath, FileName);
            player.renderMode = VideoRenderMode.RenderTexture;
            player.targetTexture = target;
            player.aspectRatio = VideoAspectRatio.Stretch;
            player.skipOnDrop = true;
            player.waitForFirstFrame = true;
            player.errorReceived += OnError;
            // Son direct (en WebGL, le navigateur le gère ; l'AudioSource n'est pas permise sur cette plateforme).
            player.audioOutputMode = VideoAudioOutputMode.Direct;
            for (ushort i = 0; i < player.audioTrackCount; i++) player.SetDirectAudioVolume(i, AudioManager.Muted ? 0f : 1f);

            nextButton = UIButton.Create(root, "Suivant", "Suivant", UIIcon.CaretRight, UIButton.Kind.Primary, new Vector2(1f, 0f), new Vector2(-220f, 70f), new Vector2(340f, 72f));
            nextButton.Clicked += RequestNext;
            skipButton = UIButton.Create(root, "Passer", "Passer", UIIcon.X, UIButton.Kind.Ghost, new Vector2(1f, 1f), new Vector2(-190f, -70f), new Vector2(300f, 72f));
            skipButton.Clicked += RequestSkip;
        }

        // ------------------------------------------------------------------ déroulé

        IEnumerator Run()
        {
            player.Prepare();
            float giveUp = Time.unscaledTime + PrepareTimeout;
            while (!player.isPrepared && error == null && !skipAsked && Time.unscaledTime < giveUp) yield return null;
            if (skipAsked) { Skipped = true; End(true); yield break; }   // passée avant d'être prête : c'est bien un passage
            if (!player.isPrepared)
            {
                Failed = true;
                Debug.LogWarning("[IntroVideo] Vidéo non lue : " + (error ?? "délai de préparation dépassé"));
                End(false);
                yield break;
            }

            prepared = true;
            for (ushort i = 0; i < player.audioTrackCount; i++) player.SetDirectAudioVolume(i, AudioManager.Muted ? 0f : 1f);
            screen.texture = target;
            screen.color = Color.white;
            player.Play();
            AudioManager.PlayUI(Sfx.UiConfirm);
            yield return Fade(1f);

            float lastTime = -1f;
            player.loopPointReached += OnEnded;
            while (!skipAsked)
            {
                if (error != null) { Failed = true; Debug.LogWarning("[IntroVideo] " + error); break; }
                if (nextAsked)
                {
                    nextAsked = false;
                    if (!JumpToNextChapter()) break;
                }
                if (reachedEnd) break;
                double len = player.length;
                if (len > 0.0 && player.time >= len - EndMargin && Mathf.Approximately(lastTime, (float)player.time)) break;   // filet : le temps ne bouge plus tout au bout
                lastTime = (float)player.time;
                yield return null;
            }
            Skipped = skipAsked;
            End(!Failed);
        }

        /// <summary>Saute au chapitre suivant ; renvoie faux s'il n'y en a plus (la vidéo se termine).</summary>
        bool JumpToNextChapter()
        {
            double len = player.length;
            double now = player.time;
            if (len <= 0.0)                                          // durée inconnue (certains navigateurs) : bonds de 10 s
            {
                player.time = now + FallbackJump;
                return true;
            }
            foreach (float f in ChapterFractions)
            {
                double t = f * len;
                if (t > now + StartMargin)
                {
                    player.time = t;
                    return true;
                }
            }
            return false;
        }

        void End(bool markSeen)
        {
            if (markSeen)
            {
                PlayerPrefs.SetInt(SeenKey, 1);
                PlayerPrefs.Save();
            }
            if (player) player.Stop();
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
            for (float t = 0f; t < FadeSeconds; t += Time.unscaledDeltaTime)
            {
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
    }
}

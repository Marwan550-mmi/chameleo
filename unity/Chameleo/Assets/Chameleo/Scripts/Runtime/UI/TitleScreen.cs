using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Contrôleur du menu principal : Accueil → choix du monde → équipe (choix des caméléons et salon) → partie.
    /// Gère la navigation entre les pages, les joueurs au clavier, la synchronisation avec les téléphones
    /// (attribution, choix de la map, « prêt »), le compte à rebours quand tout le monde est prêt et le lancement.
    /// </summary>
    public class TitleScreen : MonoBehaviour
    {
        public enum Page { Home, Worlds, Team }
        const float CountdownSeconds = 3f;

        public string firstLevel = "Niveau01_GrandeForet";
        public Page Current { get; private set; } = Page.Home;
        public int KeyboardChoice => keyboardChoice;
        public Camera Cam { get; private set; }
        public float CountdownLeft => countdownEnd > 0f ? Mathf.Max(0f, countdownEnd - Time.unscaledTime) : 0f;

        readonly MenuCharacter[] podiums = new MenuCharacter[4];

        /// <summary>
        /// Place d'un caméléon à l'écran, en coordonnées de la maquette (refonte du 18/12) : centre horizontal (0–1), hauteur des pieds
        /// (0 = bas de l'écran), taille apparente (1 = taille d'origine) et recul (m, pour que ceux de derrière passent derrière).
        /// </summary>
        public struct Pose
        {
            public float x, feet, scale, back;
            public bool dim;
            public Pose(float x, float feet, float scale, float back = 0f, bool dim = false) { this.x = x; this.feet = feet; this.scale = scale; this.back = back; this.dim = dim; }
        }

        readonly Vector3[] podiumTarget = new Vector3[4];
        readonly float[] podiumDepth = new float[4];
        bool podiumsPlaced;
        HomePage home;
        WorldsPage worlds;
        TeamPage team;
        SettingsPanel settings;
        int keyboardChoice = -1, keyboardScheme = -1, lastHumans;
        bool starting;
        float countdownEnd = -1f;
        Vector3 camHome;
        UnityEngine.UI.Image backdropA, backdropB;
        int backdropShown = -1;

        void Start()
        {
            var session = GameSession.Ensure();
            if (session.Phones) session.Phones.StartRequested += Launch;
            UIFactory.EnsureEventSystem();
            Cam = Camera.main;
            if (Cam) camHome = Cam.transform.position;
            FindPodiums();
            // refonte du 18/12 : l'accueil et le choix du caméléon montrent les rendus de l'équipe (2D), plus les modèles 3D
            var vitrine = GameObject.Find("Vitrine_Personnages");
            if (vitrine) vitrine.SetActive(false);
            for (int i = 0; i < 4; i++)
                if (podiums[i])
                {
                    podiumTarget[i] = podiums[i].transform.position;
                    podiumDepth[i] = Cam ? Cam.WorldToViewportPoint(podiums[i].transform.position).z : 5.6f;
                    podiums[i].SetPlinth(false);
                }
            AddAmbience();
            BuildBackdrop();

            var canvas = UIFactory.ScreenCanvas("Accueil", 5, transform);
            home = new HomePage(this, canvas.transform);
            worlds = new WorldsPage(this, canvas.transform);
            team = new TeamPage(this, canvas.transform, podiums, Cam);
            settings = new SettingsPanel(canvas.transform);
            foreach (MenuPage p in new MenuPage[] { home, worlds, team }) p.Root.gameObject.SetActive(false);   // construites actives : tailles de texte justes
            settings.Closed += () => { if (Current == Page.Home) UIBlur.Set(0f, UITheme.Base); };
            lastHumans = session.HumanCount;
            Show(lastHumans > 0 ? Page.Team : Page.Home, true);
            if (ScreenFader.Instance) StartCoroutine(ScreenFader.Instance.Fade(0f, 0.6f));
        }

        void OnDestroy()
        {
            var session = GameSession.Instance;
            if (session && session.Phones) session.Phones.StartRequested -= Launch;
        }

        void FindPodiums()
        {
            var roster = CharacterRoster.Load();
            var stage = GameObject.Find("Vitrine_Personnages");
            for (int i = 0; i < 4; i++)
            {
                var slot = stage ? stage.transform.Find("Socle_" + roster.characters[i].displayName) : null;
                if (!slot) continue;
                foreach (var spin in slot.GetComponents<Spin>()) spin.enabled = false;
                podiums[i] = slot.GetComponent<MenuCharacter>();
                if (!podiums[i]) podiums[i] = slot.gameObject.AddComponent<MenuCharacter>();
            }
        }

        /// <summary>
        /// Décor derrière les caméléons : la vraie image du monde choisi, assombrie et entourée d'un vignettage,
        /// qui change en fondu quand on choisit un autre monde (télévision ou téléphone).
        /// </summary>
        void BuildBackdrop()
        {
            if (!Cam) return;
            var canvas = UIFactory.ScreenCanvas("Decor_Accueil", -10, transform);
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = Cam;
            canvas.planeDistance = 40f;
            canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>().enabled = false;
            var root = canvas.transform;
            UIFactory.Panel(root, "Fond", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.JungleDeep, false);
            backdropA = Layer(root, "Decor_A");
            backdropB = Layer(root, "Decor_B");
            var shade = UIFactory.Panel(root, "Voile", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, UITheme.WithAlpha(UITheme.JungleDeep, 0.58f), false);
            shade.raycastTarget = false;
            var glow = UIFactory.Picture(root, "Lumiere", UISprites.Glow, new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(2600f, 1300f));
            glow.color = UITheme.WithAlpha(UITheme.JungleSoft, 0.55f);
            UIFactory.EdgeShade(root, "Vignette_Haut", true, 420f, UITheme.WithAlpha(UITheme.JungleDeep, 0.85f));
            UIFactory.EdgeShade(root, "Vignette_Bas", false, 380f, UITheme.WithAlpha(UITheme.JungleDeep, 0.9f));
        }

        static UnityEngine.UI.Image Layer(Transform root, string name)
        {
            var img = UIFactory.Picture(root, name, null, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(2140f, 1204f));
            img.color = new Color(1f, 1f, 1f, 0f);
            return img;
        }

        void RefreshBackdrop()
        {
            if (!backdropA || backdropShown == MapCatalog.Selected) return;
            backdropShown = MapCatalog.Selected;
            (backdropA, backdropB) = (backdropB, backdropA);
            backdropA.sprite = UIFactory.WorldSprite(MapCatalog.Current.scene);
            backdropA.transform.SetAsLastSibling();
            backdropA.transform.SetSiblingIndex(2);
            backdropA.color = new Color(1f, 1f, 1f, 0f);
            UIMotion.Tint(backdropA, new Color(1f, 1f, 1f, 0.5f), UITheme.Slow * 1.6f);
            UIMotion.Tint(backdropB, new Color(1f, 1f, 1f, 0f), UITheme.Slow * 1.6f);
            if (!UIMotion.Reduced)
            {
                var r = backdropA.rectTransform;
                r.localScale = Vector3.one * 1.06f;
                UIMotion.Scale(r, 1f, 2.4f, Ease.OutCubic);
            }
        }

        /// <summary>Un décor qui vit : pollen lumineux qui flotte devant les caméléons.</summary>
        void AddAmbience()
        {
            if (UIMotion.Reduced || FindFirstObjectByType<AmbientParticles>()) return;
            var go = new GameObject("Pollen_Accueil");
            var amb = go.AddComponent<AmbientParticles>();
            amb.preset = AmbientParticles.Preset.Pollen;
        }

        // ------------------------------------------------------------------ mise en scène des caméléons

        /// <summary>Déplace les quatre caméléons vers leurs places de la page (glissement doux, voir <see cref="MovePodiums"/>).</summary>
        public void ArrangePodiums(Pose[] poses, bool instant = false)
        {
            if (!Cam) return;
            var keep = Cam.transform.position;
            Cam.transform.position = camHome;                  // places calculées sans la légère dérive de la caméra
            for (int i = 0; i < 4; i++)
            {
                if (!podiums[i]) continue;
                var p = poses[i];
                float depth = podiumDepth[i] + p.back;
                podiumTarget[i] = Cam.ViewportToWorldPoint(new Vector3(p.x, p.feet, depth));
                podiums[i].layoutScale = p.scale * depth / podiumDepth[i];   // compense le recul : la taille apparente reste celle voulue
                podiums[i].SetDimmed(p.dim);
                if (instant || !podiumsPlaced) podiums[i].transform.position = podiumTarget[i];
            }
            Cam.transform.position = keep;
            podiumsPlaced = true;
        }

        void MovePodiums()
        {
            float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime * (UIMotion.Reduced ? 30f : 7f));
            for (int i = 0; i < 4; i++)
                if (podiums[i]) podiums[i].transform.position = Vector3.Lerp(podiums[i].transform.position, podiumTarget[i], k);
        }

        // ------------------------------------------------------------------ navigation

        public void Go(Page page) => Show(page, false);

        public void Back()
        {
            if (Current == Page.Team) Show(Page.Worlds, false);
            else if (Current == Page.Worlds) Show(Page.Home, false);
        }

        void Show(Page page, bool instant)
        {
            bool forward = page > Current;
            if (!instant) PageOf(Current).Exit(forward);
            Current = page;
            PageOf(page).Enter(forward || instant);
            if (!instant) AudioManager.PlayUI(forward ? Sfx.UiSelect : Sfx.UiBack);
            countdownEnd = -1f;
        }

        MenuPage PageOf(Page p) => p == Page.Home ? home : p == Page.Worlds ? (MenuPage)worlds : team;

        public void OpenSettings()
        {
            UIBlur.Set(1f);
            settings.Open();
        }

        public void Quit()
        {
            AudioManager.PlayUI(Sfx.UiBack);
            Application.Quit();
        }

        // ------------------------------------------------------------------ boucle

        void Update()
        {
            var session = GameSession.Instance;
            if (!session || starting) return;
            DriftCamera();
            MovePodiums();
            RefreshBackdrop();

            // un joueur qui rejoint depuis l'accueil arrive directement sur l'équipe
            int humans = session.HumanCount;
            if (humans > lastHumans && Current == Page.Home && !settings.IsOpen) Show(Page.Team, false);
            lastHumans = humans;

            if (settings.IsOpen) { settings.Tick(); return; }
            var k = Keyboard.current;
            if (k != null)
            {
                if (k.spaceKey.wasPressedThisFrame) JoinKeyboard(session, 0);
                if (k.jKey.wasPressedThisFrame) JoinKeyboard(session, 1);
                if (Current == Page.Team && keyboardChoice >= 0 && (k.leftArrowKey.wasPressedThisFrame || k.rightArrowKey.wasPressedThisFrame))
                    MoveKeyboard(session, k.rightArrowKey.wasPressedThisFrame ? 1 : -1);
                if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) MapCatalog.Select(0);
                if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) MapCatalog.Select(1);
                if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) MapCatalog.Select(2);
                if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) MapCatalog.Select(3);
                if (k.digit5Key.wasPressedThisFrame || k.numpad5Key.wasPressedThisFrame) MapCatalog.Select(4);
            }
            PageOf(Current).Tick();
            UpdateCountdown(session);
        }

        /// <summary>Très léger mouvement de caméra (parallaxe) pour que l'écran respire ; supprimé si les animations sont réduites.</summary>
        void DriftCamera()
        {
            if (!Cam || UIMotion.Reduced) return;
            float t = Time.unscaledTime;
            Cam.transform.position = camHome + new Vector3(Mathf.Sin(t * 0.21f) * 0.12f, Mathf.Sin(t * 0.17f) * 0.05f, 0f);
        }

        /// <summary>Tous les joueurs sur téléphone se sont déclarés prêts : compte à rebours, puis départ.</summary>
        void UpdateCountdown(GameSession session)
        {
            bool allReady = Current == Page.Team && session.Phones;
            int phones = 0;
            if (allReady)
                for (int i = 0; i < 4; i++)
                {
                    var s = session.Slots[i];
                    if (!(s.source is PhoneInputSource)) continue;
                    if (!s.IsHuman) { allReady = false; break; }
                    phones++;
                    if (!session.Phones.IsReady((CharacterId)i)) { allReady = false; break; }
                }
            allReady &= phones > 0;
            if (!allReady) { countdownEnd = -1f; return; }
            if (countdownEnd < 0f) { countdownEnd = Time.unscaledTime + CountdownSeconds; AudioManager.PlayUI(Sfx.UiConfirm); }
            else if (Time.unscaledTime >= countdownEnd) Launch();
        }

        // ------------------------------------------------------------------ joueurs au clavier

        void JoinKeyboard(GameSession session, int scheme)
        {
            if (keyboardScheme == scheme) return;
            for (int i = 0; i < 4; i++)
                if (!session.Slots[i].IsReserved)
                {
                    keyboardChoice = i;
                    keyboardScheme = scheme;
                    session.Assign((CharacterId)i, new KeyboardInputSource(scheme), scheme == 0 ? "Clavier ZQSD" : "Clavier flèches");
                    if (Current != Page.Team) Show(Page.Team, false);
                    return;
                }
            AudioManager.PlayUI(Sfx.UiBack);
        }

        void MoveKeyboard(GameSession session, int step)
        {
            for (int n = 1; n <= 4; n++)
            {
                int next = (keyboardChoice + step * n + 8) % 4;
                if (session.Slots[next].IsReserved) continue;
                Reassign(session, next);
                return;
            }
        }

        /// <summary>Clic sur une plaque : le joueur au clavier prend ce caméléon s'il est libre.</summary>
        public void AssignKeyboardTo(int index)
        {
            var session = GameSession.Instance;
            if (!session) return;
            if (keyboardChoice < 0) { JoinKeyboard(session, 0); if (keyboardChoice < 0) return; }
            if (index == keyboardChoice) return;
            if (session.Slots[index].IsReserved) { AudioManager.PlayUI(Sfx.UiBack); return; }
            Reassign(session, index);
        }

        void Reassign(GameSession session, int next)
        {
            var src = session.Slots[keyboardChoice].source;
            session.Unassign((CharacterId)keyboardChoice);
            session.Assign((CharacterId)next, src, keyboardScheme == 0 ? "Clavier ZQSD" : "Clavier flèches");
            keyboardChoice = next;
            AudioManager.PlayUI(Sfx.UiMove);
        }

        // ------------------------------------------------------------------ lancement

        string ordered;                                         // map demandée par le tableau de bord (SuiviDistant)

        public void Launch() => Launch(null);

        /// <summary>Lance <paramref name="scene"/> (null : la map choisie à l'écran). Pendant l'histoire, un nouvel ordre change seulement la map qui suivra.</summary>
        public void Launch(string scene)
        {
            if (scene != null) ordered = scene;
            if (starting) return;
            starting = true;
            UIBlur.Set(0f, UITheme.Fast);
            ScreenFader.Instance.StartCoroutine(LoadLevel());   // le fondu survit au changement de scène
        }

        IEnumerator LoadLevel()
        {
            AudioManager.PlayUI(Sfx.UiConfirm);
            yield return ScreenFader.Instance.Fade(1f, 0.7f);
            if (IntroVideo.ShouldPlay(ordered ?? MapCatalog.Current.scene))   // premier départ depuis l'ouverture du jeu, sur n'importe quelle map
            {
                var book = IntroVideo.Open();
                yield return ScreenFader.Instance.Fade(0f, 0.5f);
                while (book && !book.Finished) yield return null;
                if (!this) yield break;                        // retour à l'accueil demandé à distance pendant l'histoire : la scène a changé
                yield return ScreenFader.Instance.Fade(1f, 0.8f);
            }
            string scene = ordered ?? MapCatalog.Current.scene;
            SceneManager.LoadScene(Application.CanStreamedLevelBeLoaded(scene) ? scene : firstLevel);
            yield return null;
            yield return ScreenFader.Instance.Fade(0f, 0.8f);
        }
    }
}

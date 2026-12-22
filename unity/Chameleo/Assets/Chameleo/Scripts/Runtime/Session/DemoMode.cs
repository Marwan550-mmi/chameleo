using System.Linq;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Mode démo (présentation sur la télévision, vérification) : lancé avec « -chameleo-demo », la partie démarre seule
    /// avec quatre bots. Options : « -chameleo-map 2|3|4 » (map jouée, 2 par défaut), « -chameleo-palier N » (reprise au palier N), « -chameleo-captures DOSSIER »
    /// (une capture d'écran toutes les 4 s), « -chameleo-quitter S » (ferme le jeu après S secondes),
    /// « -chameleo-visite DOSSIER » (parcourt les écrans du menu et les capture), « -chameleo-pause-a S » (capture la pause après S secondes de jeu).
    /// </summary>
    public class DemoMode : MonoBehaviour
    {
        string level = MapCatalog.Maps[0].scene;
        string captures;
        string human;                // -chameleo-humain caleo|calea|caleon|caleane : un joueur simulé (immobile) pour voir Caléa le guider
        int palier;
        float quitAfter;
        int shot;
        bool autostart;
        string tour;
        float pauseAt;
        bool quitAtEnd;              // -chameleo-perf : ferme le jeu peu après la victoire (mesures de performance enchaînées)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = System.Environment.GetCommandLineArgs();
#if UNITY_WEBGL && !UNITY_EDITOR
            args = WebArgs(Application.absoluteURL);              // navigateur : ?demo, &palier=N, &map=N
            if (Application.absoluteURL.Contains("journal"))      // ?journal : positions des caméléons dans la console (diagnostic)
            {
                var j = new GameObject("Journal_Positions");
                DontDestroyOnLoad(j);
                j.AddComponent<PositionJournal>();
            }
#endif
            bool demo = System.Array.IndexOf(args, "-chameleo-demo") >= 0;
            bool salle = string.Equals(Arg(args, "-chameleo-map"), MapCatalog.SalleKey, System.StringComparison.OrdinalIgnoreCase);
            if (salle) MapCatalog.SelectSalle();                  // aussi en partie normale : « Jouer » ouvre alors la salle témoin
            bool perf = System.Array.IndexOf(args, "-chameleo-perf") >= 0;
#if !UNITY_WEBGL
            if (demo || perf) PerfJournal.Install(demo || System.Array.IndexOf(args, "-chameleo-fps") >= 0);   // journal de performance (Player.log)
#endif
            if (!demo && Arg(args, "-chameleo-captures") == null && Arg(args, "-chameleo-quitter") == null && Arg(args, "-chameleo-visite") == null) return;
            var go = new GameObject("ModeDemo");
            DontDestroyOnLoad(go);
            var d = go.AddComponent<DemoMode>();
            d.autostart = demo;
            d.quitAtEnd = perf;
            d.captures = Arg(args, "-chameleo-captures");
            d.tour = Arg(args, "-chameleo-visite");
            d.human = Arg(args, "-chameleo-humain");
            float.TryParse(Arg(args, "-chameleo-pause-a") ?? "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d.pauseAt);
            if (salle) d.level = MapCatalog.Salle.scene;
            else if (int.TryParse(Arg(args, "-chameleo-map"), out int map) && map >= 1 && map - 1 < MapCatalog.Maps.Length) { MapCatalog.Select(map - 1); d.level = MapCatalog.Current.scene; }
            int.TryParse(Arg(args, "-chameleo-palier") ?? "1", out d.palier);
            float.TryParse(Arg(args, "-chameleo-quitter") ?? "0", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out d.quitAfter);
            if (demo) LevelDirector.DefaultHumanWhenAlone = false;
        }

#if UNITY_WEBGL && !UNITY_EDITOR
        /// <summary>Paramètres de l'adresse de la page (?demo&amp;palier=N&amp;map=N), traduits en arguments de la version Mac.</summary>
        static string[] WebArgs(string url)
        {
            var list = new System.Collections.Generic.List<string>();
            int q = url.IndexOf('?');
            if (q < 0) return list.ToArray();
            string query = url.Substring(q + 1).Split('#')[0];
            foreach (var part in query.Split('&'))
            {
                var kv = part.Split('=');
                string key = System.Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
                string value = kv.Length > 1 ? System.Uri.UnescapeDataString(kv[1]) : "";
                if (key == "demo") list.Add("-chameleo-demo");
                else if ((key == "palier" || key == "map") && value.Length > 0) { list.Add("-chameleo-" + key); list.Add(value); }
            }
            return list.ToArray();
        }

        // compteur d'images par seconde (version navigateur, mode démo) : moyenne lissée et minimum des 5 dernières secondes
        float fpsSmooth, fpsMin = 999f, fpsWindow, nextSpikeLog;
        const float SpikeTime = 0.05f;
        int fpsFrames;
        GUIStyle fpsStyle;

        void FpsTick()
        {
            if (!autostart) return;
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            float fps = 1f / dt;
            fpsSmooth = fpsSmooth <= 0f ? fps : Mathf.Lerp(fpsSmooth, fps, 0.05f);
            fpsWindow += dt;
            fpsFrames++;
            fpsMin = Mathf.Min(fpsMin, fps);
            // à-coup (image de plus de 50 ms) : relevé avec le palier, pour retrouver ce qui l'a provoqué
            if (dt > SpikeTime && Time.unscaledTime > nextSpikeLog)
            {
                var z = LevelDirector.Current ? LevelDirector.Current.CurrentZone : null;
                Debug.Log($"CHAMELEO_ACCROC {dt * 1000f:0} ms, {SceneManager.GetActiveScene().name} palier {(z ? z.index : 0)} « {(z ? z.title : "")} », " +
                          $"{Time.timeSinceLevelLoad:0.0} s après le chargement");
                nextSpikeLog = Time.unscaledTime + 0.5f;
            }
            if (fpsWindow < 5f) return;
            // mesure relevable dans la console du navigateur : vraie moyenne sur la fenêtre (images / durée), pas la valeur lissée
            var d = LevelDirector.Current;
            Debug.Log($"CHAMELEO_FPS {SceneManager.GetActiveScene().name} palier {(d ? d.CurrentIndex + 1 : 0)} : moyenne {fpsFrames / fpsWindow:0.0} i/s, " +
                      $"min {fpsMin:0.0} i/s, {Screen.width}x{Screen.height}, qualité {QualitySettings.names[QualitySettings.GetQualityLevel()]}");
            fpsWindow = 0f;
            fpsFrames = 0;
            fpsMin = 999f;
        }

        void OnGUI()
        {
            if (!autostart) return;
            if (fpsStyle == null) fpsStyle = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(18, Screen.height / 36), alignment = TextAnchor.MiddleLeft };
            GUI.Box(new Rect(12f, 12f, Screen.height / 3.2f, Screen.height / 22f), $" {fpsSmooth:0} i/s  (min 5 s : {fpsMin:0})", fpsStyle);
        }
#endif

        static string Arg(string[] args, string key)
        {
            int i = System.Array.IndexOf(args, key);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        IEnumerator Start()
        {
            if (!string.IsNullOrEmpty(captures)) { Directory.CreateDirectory(captures); StartCoroutine(Shots()); }
            if (quitAfter > 0f) StartCoroutine(QuitLater());
            if (!string.IsNullOrEmpty(tour)) { Directory.CreateDirectory(tour); StartCoroutine(Tour()); }
            if (!autostart) yield break;
            yield return new WaitForSeconds(2f);
            if (SceneManager.GetActiveScene().name != level) SceneManager.LoadScene(level);
            yield return null;
            yield return new WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4);
            if (palier > 1) LevelDirector.Current.JumpToZone(Mathf.Clamp(palier - 1, 0, LevelDirector.Current.zones.Length - 1), true);
            if (!string.IsNullOrEmpty(human))
                foreach (var c in ChameleonCharacter.All)
                    if (c.Id.ToString().ToLowerInvariant() == human.ToLowerInvariant()) c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            float started = Time.time;
            OcclusionFader.ResetStats();
            GameEvents.LevelCompleted += () =>
            {
                Debug.Log($"CHAMELEO_DEMO_FIN {SceneManager.GetActiveScene().name} en {Time.time - started:0} s, " +
                          $"chutes {LevelDirector.Current.Falls}, interventions de Caléa {CaleaGuide.Count}");
                foreach (var kv in OcclusionFader.HiddenSeconds.OrderByDescending(kv => kv.Value).Take(8))
                    Debug.Log($"CHAMELEO_OCCULT {SceneManager.GetActiveScene().name} {kv.Key} {kv.Value:0.0} s");
            };
            if (quitAtEnd) GameEvents.LevelCompleted += () => StartCoroutine(QuitSoon(6f));
            CaleaGuide.Spoken += l => Debug.Log($"CHAMELEO_CALEA [{l.kind}] {l.speaker} : {l.text}");
            PhoneFeedback.Sent += (who, m) => Debug.Log($"CHAMELEO_TEL {who} vibration {m.v} [{m.k}] {m.m}");
            if (ScreenFader.Instance) StartCoroutine(ScreenFader.Instance.Fade(0f, 0.3f));
            if (pauseAt > 0f && !string.IsNullOrEmpty(captures)) StartCoroutine(CapturePause());
            if (!string.IsNullOrEmpty(captures))
            {
                ObjectiveTracker.Celebrated += _ => StartCoroutine(CaptureAfter(0.7f, $"reussite_{++celebrations}.png"));
                GameEvents.LevelCompleted += () => StartCoroutine(CaptureAfter(4.5f, "victoire.png"));
            }
        }

        /// <summary>Visite des écrans du menu pour les captures de contrôle (accueil, mondes, équipe, paramètres).</summary>
        IEnumerator Tour()
        {
            yield return new WaitForSecondsRealtime(3f);
            var menu = FindFirstObjectByType<TitleScreen>();
            if (!menu) yield break;
            yield return Shot("1_accueil");
            menu.Go(TitleScreen.Page.Worlds);
            yield return new WaitForSecondsRealtime(1.6f);
            yield return Shot("2_mondes");
            MapCatalog.Select(2);
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot("3_mondes_grottes");
            MapCatalog.Select(0);
            menu.Go(TitleScreen.Page.Team);
            yield return new WaitForSecondsRealtime(1.8f);
            yield return Shot("4_equipe");
            yield return new WaitForSecondsRealtime(6f);
            yield return Shot("5_equipe_joueurs");
            menu.OpenSettings();
            yield return new WaitForSecondsRealtime(1.2f);
            yield return Shot("6_parametres");
        }

        int celebrations;

        /// <summary>Capture d'un moment précis (validation d'un palier, victoire), en temps réel.</summary>
        IEnumerator CaptureAfter(float delay, string name)
        {
            yield return new WaitForSecondsRealtime(delay);
            ScreenCapture.CaptureScreenshot(Path.Combine(captures, name));
        }

        IEnumerator CapturePause()
        {
            yield return new WaitForSeconds(pauseAt);
            var pause = FindFirstObjectByType<PauseMenu>();
            if (!pause) yield break;
            pause.Open();
            yield return new WaitForSecondsRealtime(1.4f);
            ScreenCapture.CaptureScreenshot(Path.Combine(captures, "pause.png"));
            yield return new WaitForSecondsRealtime(0.6f);
            pause.Resume();
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(tour, name + ".png"));
            yield return new WaitForSecondsRealtime(0.3f);
        }

        IEnumerator Shots()
        {
            while (true)
            {
                yield return new WaitForSeconds(4f);
                ScreenCapture.CaptureScreenshot(Path.Combine(captures, $"demo_{shot++:000}.png"));
            }
        }

        readonly System.Collections.Generic.List<float> frames = new System.Collections.Generic.List<float>();
        int maxCanvases, maxTweens;

        void Update()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            FpsTick();
#endif
            if (!LevelDirector.Current) return;            // mesure pendant le jeu seulement
            frames.Add(Time.unscaledDeltaTime);
            if (frames.Count % 60 == 0)
            {
                maxCanvases = Mathf.Max(maxCanvases, FindObjectsByType<Canvas>(FindObjectsSortMode.None).Length);
                maxTweens = Mathf.Max(maxTweens, UIMotion.ActiveCount);
            }
        }

        /// <summary>Bilan de performance dans le journal (images par seconde, temps d'image, canevas, animations d'interface).</summary>
        void LogPerformance()
        {
            if (frames.Count < 30) return;
            var sorted = new System.Collections.Generic.List<float>(frames);
            sorted.Sort();
            float sum = 0f;
            foreach (var f in frames) sum += f;
            float avg = sum / frames.Count, p95 = sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.95f))];
            Debug.Log($"CHAMELEO_PERF {SceneManager.GetActiveScene().name} : {1f / avg:0.0} images/s en moyenne, temps d'image moyen {avg * 1000f:0.0} ms, " +
                      $"95e centile {p95 * 1000f:0.0} ms, canevas max {maxCanvases}, animations d'interface max {maxTweens}, " +
                      $"mémoire {UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / (1024 * 1024)} Mo");
        }

        IEnumerator QuitSoon(float seconds)
        {
            yield return new WaitForSecondsRealtime(seconds);
            Debug.Log("CHAMELEO_DEMO_QUITTE après la victoire");
            Application.Quit();
        }

        IEnumerator QuitLater()
        {
            yield return new WaitForSecondsRealtime(quitAfter);
            LogPerformance();
            Application.Quit();
        }
    }

#if UNITY_WEBGL && !UNITY_EDITOR
    /// <summary>Diagnostic de la version navigateur (?journal) : toutes les 2 s, palier, position, pilote (téléphone ou bot), ordre
    /// en cours du bot et retenue par le bord de l'image, pour chaque caméléon.</summary>
    public class PositionJournal : MonoBehaviour
    {
        float next;

        void OnEnable() => GameEvents.CharacterFell += OnFell;
        void OnDisable() => GameEvents.CharacterFell -= OnFell;

        /// <summary>Chaque chute avec sa cause : une remise en place de 0,2 s passe entre deux relevés de position.</summary>
        static void OnFell(ChameleonCharacter c)
        {
            var d = LevelDirector.Current;
            Debug.Log($"CHAMELEO_CHUTE {c.Id} « {c.LastFallReason} » en {c.Feet}, palier {(d ? d.CurrentIndex + 1 : 0)}, {Time.timeSinceLevelLoad:0.0} s après le chargement" +
                      (!c.IsHuman && c.Bot ? $" « {c.Bot.Status} »" : ""));
        }

        void Update()
        {
            if (Time.unscaledTime < next || ChameleonCharacter.All.Count == 0) return;
            next = Time.unscaledTime + 2f;
            var parts = ChameleonCharacter.All.Where(c => c).Select(c => $"{c.Id} {(c.IsHuman ? "tel" : "bot")} ({c.Feet.x:0.0};{c.Feet.z:0.0}) {c.State}" +
                                                                        (!c.IsHuman && c.Bot ? $" « {c.Bot.Status} »" : "") + (CameraFrameLimit.IsHeld(c) ? " retenu au bord" : ""));
            var d = LevelDirector.Current;
            Debug.Log($"CHAMELEO_POS {SceneManager.GetActiveScene().name} palier {(d ? d.CurrentIndex + 1 : 0)} | " + string.Join(" | ", parts));
        }
    }
#endif
}

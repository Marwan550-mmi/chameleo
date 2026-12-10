using System.Collections.Generic;
using System.Linq;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Journal de performance de l'application (mode démo, ou « -chameleo-perf ») : toutes les 5 s, vraie moyenne d'images par
    /// seconde, 1 % le plus lent, pire image, temps CPU (logique, rendu), GPU et attente de l'affichage, lots de rendu, allocations ;
    /// puis un bilan par scène et par palier à la fermeture. Lignes « CHAMELEO_PERF » dans le journal du joueur : sert à trouver
    /// les vraies sources de ralentissement (processeur, carte graphique, ramasse-miettes) avant d'optimiser.
    /// </summary>
    public class PerfJournal : MonoBehaviour
    {
        const float Window = 5f, WarmUp = 3f;

        class Tally
        {
            public readonly List<float> ms = new List<float>(4096);
            public float seconds;
        }

        readonly List<float> frames = new List<float>(512);
        readonly FrameTiming[] timing = new FrameTiming[1];
        readonly Dictionary<string, Tally> tallies = new Dictionary<string, Tally>();
        double cpuMain, cpuRender, gpu, present;
        int timed, collections;
        long allocated;
        float window, sinceLoad, smooth;
        ProfilerRecorder batches, setPass, triangles, shadowCasters, gcInFrame;
        GUIStyle style;
        bool overlay;

        public static PerfJournal Instance { get; private set; }

        public static void Install(bool showOverlay)
        {
            if (Instance) return;
            var go = new GameObject("Journal_Performance");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<PerfJournal>();
            Instance.overlay = showOverlay;
        }

        void OnEnable()
        {
            batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            shadowCasters = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
            gcInFrame = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "GC Allocated In Frame");
            SceneManager.sceneLoaded += OnLoaded;
        }

        void OnDisable()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            batches.Dispose();
            setPass.Dispose();
            triangles.Dispose();
            shadowCasters.Dispose();
            gcInFrame.Dispose();
        }

        void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            sinceLoad = 0f;
            ResetWindow();
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (dt <= 0f) return;
            sinceLoad += dt;
            FrameTimingManager.CaptureFrameTimings();
            if (FrameTimingManager.GetLatestTimings(1, timing) > 0)
            {
                cpuMain += timing[0].cpuMainThreadFrameTime;
                cpuRender += timing[0].cpuRenderThreadFrameTime;
                gpu += timing[0].gpuFrameTime;
                present += timing[0].cpuMainThreadPresentWaitTime;
                timed++;
            }
            smooth = smooth <= 0f ? 1f / dt : Mathf.Lerp(smooth, 1f / dt, 0.05f);
            if (sinceLoad < WarmUp) return;                                     // chargement de scène : hors mesure
            frames.Add(dt * 1000f);
            if (gcInFrame.Valid) allocated += gcInFrame.LastValue;
            window += dt;
            if (window >= Window) Flush();
        }

        static string Where()
        {
            var d = LevelDirector.Current;
            string scene = SceneManager.GetActiveScene().name;
            return d && d.CurrentZone ? $"{scene} palier {d.CurrentIndex + 1}" : scene;
        }

        static float Percentile(List<float> sorted, float p) => sorted.Count == 0 ? 0f : sorted[Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1)];

        void Flush()
        {
            var sorted = frames.OrderBy(x => x).ToList();
            float p99 = Percentile(sorted, 0.99f);
            int gcNow = System.GC.CollectionCount(0);
            string key = Where();
            string Recorder(ProfilerRecorder r, float scale = 1f) => r.Valid ? (r.LastValue * scale).ToString("0") : "n/d";
            Debug.Log($"CHAMELEO_PERF {key} : {frames.Count / window:0.0} i/s, 1 % bas {1000f / Mathf.Max(p99, 0.01f):0.0} i/s, pire {sorted.LastOrDefault():0.0} ms, " +
                      $"CPU {Avg(cpuMain):0.0} ms (rendu {Avg(cpuRender):0.0}), GPU {Avg(gpu):0.0} ms, attente affichage {Avg(present):0.0} ms, " +
                      $"lots {Recorder(batches)}, SetPass {Recorder(setPass)}, triangles {Recorder(triangles, 0.001f)} k, ombres {Recorder(shadowCasters)}, " +
                      $"allocations {allocated / 1024f / window:0} Ko/s, collectes {gcNow - collections}, {Screen.width}x{Screen.height} " +
                      $"qualité {QualitySettings.names[QualitySettings.GetQualityLevel()]} vsync {QualitySettings.vSyncCount}");
            if (!tallies.TryGetValue(key, out var t)) tallies[key] = t = new Tally();
            t.ms.AddRange(frames);
            t.seconds += window;
            ResetWindow();
        }

        double Avg(double sum) => timed > 0 ? sum / timed : 0.0;

        void ResetWindow()
        {
            frames.Clear();
            window = 0f;
            cpuMain = cpuRender = gpu = present = 0.0;
            timed = 0;
            allocated = 0;
            collections = System.GC.CollectionCount(0);
        }

        /// <summary>Bilan par scène et palier : moyenne, 1 % bas, pire image, part des images sous 55 i/s.</summary>
        public void Summary()
        {
            var all = new List<float>();
            float seconds = 0f;
            foreach (var kv in tallies.OrderBy(kv => kv.Key))
            {
                Debug.Log("CHAMELEO_PERF_BILAN " + Line(kv.Key, kv.Value.ms, kv.Value.seconds));
                all.AddRange(kv.Value.ms);
                seconds += kv.Value.seconds;
            }
            if (all.Count > 0) Debug.Log("CHAMELEO_PERF_BILAN " + Line("TOTAL", all, seconds));
        }

        static string Line(string key, List<float> ms, float seconds)
        {
            var sorted = ms.OrderBy(x => x).ToList();
            float slow = sorted.Count(x => x > 1000f / 55f) / (float)Mathf.Max(1, sorted.Count);
            return $"{key} : {sorted.Count / Mathf.Max(seconds, 0.01f):0.0} i/s, 1 % bas {1000f / Mathf.Max(Percentile(sorted, 0.99f), 0.01f):0.0} i/s, " +
                   $"0,1 % bas {1000f / Mathf.Max(Percentile(sorted, 0.999f), 0.01f):0.0} i/s, pire {sorted.LastOrDefault():0.0} ms, " +
                   $"images sous 55 i/s {slow * 100f:0.0} %, durée {seconds:0} s";
        }

        void OnApplicationQuit()
        {
            if (window > 1f) Flush();
            Summary();
        }

        void OnGUI()
        {
            if (!overlay) return;
            if (style == null) style = new GUIStyle(GUI.skin.box) { fontSize = Mathf.Max(16, Screen.height / 48), alignment = TextAnchor.MiddleLeft };
            GUI.Box(new Rect(12f, Screen.height - Screen.height / 26f - 12f, Screen.height / 4.5f, Screen.height / 26f), $" {smooth:0} i/s", style);
        }
    }
}

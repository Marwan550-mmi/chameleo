using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Audit du gameplay réel : une map jouée du début, sans saut de palier, avec quatre bots ou avec un humain immobile.
    /// Mesures écrites dans Logs/audit_*.txt : paliers atteints, chutes, blocages, attentes, regroupements, glisse des pieds,
    /// temps en l'air, distance au joueur humain. Ce sont des mesures, pas des seuils : le test échoue seulement si rien n'a tourné.
    /// </summary>
    public class AuditGameplayTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            TestKit.RestoreScreen();
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        class Stats
        {
            public float stuck, wait, clump, slide, air, maxHumanDistance, moving;
            public int stuckEpisodes, longAir;
            public float stuckRun, airRun;
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        /// <summary>
        /// Objet solide dans lequel le corps du caméléon est entré (capsule un peu réduite, au-dessus de la hauteur de marche : le sol,
        /// les marches et le simple contact contre un mur ne comptent pas). Null si le caméléon est libre.
        /// </summary>
        static Collider Intrusion(ChameleonCharacter c)
        {
            var cc = c.Motor.Controller;
            if (!cc || !cc.enabled || c.Visual.CinematicScale < 0.3f) return null;   // fondu dans la lumière (fusion) : invisible
            float r = cc.radius * 0.8f;
            Vector3 feet = c.transform.position;
            Vector3 low = feet + Vector3.up * (cc.stepOffset + 0.05f + r), high = feet + Vector3.up * Mathf.Max(cc.height - r, cc.stepOffset + 0.05f + r);
            foreach (var col in Physics.OverlapCapsule(low, high, r, Layers.SolidMask, QueryTriggerInteraction.Ignore))
                if (!col.transform.IsChildOf(c.transform)) return col;
            return null;
        }

        static string Path(Transform t) => t.parent ? $"{t.parent.name}/{t.name}" : t.name;

        static IEnumerator Run(string scene, string label, float gameSeconds, bool idleHuman)
        {
            yield return TestKit.TvScreen();                             // format du navigateur
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            Assert.IsNotNull(dir, "scène chargée");
            dir.autoTransition = false;
            ChameleonCharacter human = null;
            if (idleHuman)
            {
                human = ChameleonCharacter.Find(CharacterId.Caleane);
                human.SetHumanInput(new ProgrammableInputSource(ControllerKind.Scripted));   // un joueur qui ne bouge pas
            }
            var stats = ChameleonCharacter.All.ToDictionary(c => c, c => new Stats());
            OcclusionFader.ResetStats();
            var zoneTimes = new List<string>();
            var fallsByZone = new Dictionary<int, int>();
            var fallSpots = new List<string>();
            System.Action<ChameleonCharacter> countFall = c =>
            {
                fallsByZone.TryGetValue(dir.CurrentIndex, out int n);
                fallsByZone[dir.CurrentIndex] = n + 1;
                if (fallSpots.Count < 8) fallSpots.Add($"{c.DisplayName} palier {dir.CurrentIndex + 1} en {c.Feet:F0} « {c.Bot?.Status} »");
            };
            GameEvents.CharacterFell += countFall;
            var inside = new Dictionary<string, float>();                   // caméléon dans un objet solide : objet + état → secondes
            var insideSpots = new List<string>();
            int lastZone = dir.CurrentIndex;
            Time.timeScale = 3f;
            float t0 = Time.time;
            while (Time.time - t0 < gameSeconds && !dir.LevelFinished)
            {
                yield return null;
                float dt = Time.deltaTime;
                if (dir.CurrentIndex != lastZone) { zoneTimes.Add($"palier {lastZone + 1} réussi à {Time.time - t0:0} s"); lastZone = dir.CurrentIndex; }
                foreach (var c in ChameleonCharacter.All)
                {
                    if (c.IsRespawning) continue;
                    var s = stats[c];
                    var hit = Intrusion(c);
                    if (hit)
                    {
                        string step = FusionCinematic.Current != FusionCinematic.Step.None ? $"/fusion {FusionCinematic.Current}" : "";
                        string key = $"{Path(hit.transform)} [{c.State}{step}]";
                        inside.TryGetValue(key, out float sec);
                        inside[key] = sec + dt;
                        if (insideSpots.Count < 12 && sec == 0f)
                            insideSpots.Add($"{c.DisplayName} palier {dir.CurrentIndex + 1} en {c.Feet:F1} dans {Path(hit.transform)} ({c.State}, « {c.Bot?.Status} »)");
                    }
                    float speed = c.Motor.HorizontalVelocity.magnitude;
                    bool normal = c.State == CharacterState.Normal;
                    if (speed > 0.3f) s.moving += dt;
                    if (human && c != human) s.maxHumanDistance = Mathf.Max(s.maxHumanDistance, Flat(c.Feet - human.Feet));
                    if (!c.IsHuman)
                    {
                        var o = c.Bot.CurrentOrder;
                        bool wantsMove = normal && c.Motor.IsGrounded && o.action == BotAction.MoveTo && Flat(o.point - c.Feet) > o.tolerance + 0.4f;
                        if (wantsMove && speed < 0.3f) { s.stuck += dt; s.stuckRun += dt; } else { if (s.stuckRun > 2f) s.stuckEpisodes++; s.stuckRun = 0f; }
                        if (o.action == BotAction.Stay || o.action == BotAction.Idle) s.wait += dt;
                    }
                    if (normal && !c.Motor.IsGrounded) { s.air += dt; s.airRun += dt; } else { if (s.airRun > 2.5f) s.longAir++; s.airRun = 0f; }
                    foreach (var o in ChameleonCharacter.All)
                        if (o != c && !o.IsRespawning && Flat(o.Feet - c.Feet) < 0.45f && normal && o.State == CharacterState.Normal) { s.clump += dt; break; }
                    string clip = c.Visual.CurrentClip;
                    var def = c.Definition;
                    float natural = clip == "Walk" ? def.walkClipSpeed : clip == "Run" ? def.runClipSpeed : clip == "Hide" ? def.sneakClipSpeed : 0f;
                    if (c.Motor.IsGrounded && normal)
                    {
                        if (natural > 0f && speed > 0.3f)
                        {
                            float ratio = speed / Mathf.Max(0.01f, natural * c.Visual.CurrentClipSpeed);
                            if (ratio > 1.5f || ratio < 0.6f) s.slide += dt;
                        }
                        else if ((clip == "Idle" || clip == "Camouflage") && speed > 0.6f) s.slide += dt;
                    }
                }
            }
            float total = Time.time - t0;
            Time.timeScale = 1f;
            var sb = new StringBuilder();
            sb.AppendLine($"AUDIT {label} — {scene} — {total:0} s de jeu, paliers atteints {dir.CurrentIndex + 1}/{dir.zones.Length}{(dir.LevelFinished ? " (map terminée)" : "")}, chutes {dir.Falls}, sauvetages {dir.Rescues}");
            foreach (var z in zoneTimes) sb.AppendLine("  " + z);
            foreach (var kv in stats)
            {
                var c = kv.Key; var s = kv.Value;
                sb.AppendLine($"  {c.DisplayName,-8} {(c.IsHuman ? "humain" : "bot   ")} bloqué {s.stuck,5:0.0} s ({s.stuckEpisodes} fois > 2 s) · attente {s.wait,5:0} s · en mouvement {s.moving,5:0} s · " +
                              $"collé à un autre {s.clump,4:0} s · pieds qui glissent {s.slide,5:0.0} s ({100f * s.slide / Mathf.Max(1f, s.moving):0} % du mouvement) · en l'air {s.air,4:0.0} s ({s.longAir} fois > 2,5 s)" +
                              (human && c != human ? $" · distance max à l'humain {s.maxHumanDistance:0} m" : "") +
                              $" · fin : {c.State} {(c.IsCamouflaged ? "camouflé " : "")}« {c.Bot?.Status} »");
            }
            GameEvents.CharacterFell -= countFall;
            if (fallsByZone.Count > 0)
                sb.AppendLine("  chutes par palier : " + string.Join(", ", fallsByZone.OrderBy(kv => kv.Key).Select(kv => $"palier {kv.Key + 1} : {kv.Value}")));
            foreach (var f in fallSpots) sb.AppendLine("  chute : " + f);
            sb.AppendLine($"  caméléon dans un objet solide : {inside.Values.Sum():0.0} s au total");
            foreach (var kv in inside.OrderByDescending(kv => kv.Value).Take(12)) sb.AppendLine($"    {kv.Key} — {kv.Value:0.0} s");
            foreach (var spot in insideSpots) sb.AppendLine("    première fois : " + spot);
            foreach (var kv in OcclusionFader.HiddenSeconds.OrderByDescending(kv => kv.Value).Take(8))
                sb.AppendLine($"  décor qui cache l'action : {kv.Key} — {kv.Value:0.0} s (estompé)");
            string report = sb.ToString();
            Debug.Log(report);
            System.IO.File.AppendAllText("Logs/audit_gameplay.txt", report + "\n");
            Assert.That(total, Is.GreaterThan(5f), "la partie a tourné");
        }

        [UnityTest, Timeout(1800000)] public IEnumerator Audit_map2_quatre_bots() { yield return Run("Niveau02_ChutesEmeraude", "4 bots", 900f, false); }
        [UnityTest, Timeout(1800000)] public IEnumerator Audit_map3_quatre_bots() { yield return Run("Niveau03_GrottesLumiere", "4 bots", 900f, false); }
        [UnityTest, Timeout(1800000)] public IEnumerator Audit_map1_quatre_bots() { yield return Run("Niveau01_GrandeForet", "4 bots", 900f, false); }
        [UnityTest, Timeout(1800000)] public IEnumerator Audit_ancienne_map3_quatre_bots() { yield return Run("Niveau03_GrottesCristal", "4 bots", 900f, false); }
        [UnityTest, Timeout(1800000)] public IEnumerator Audit_map4_quatre_bots() { yield return Run("Niveau04_Canopee", "4 bots", 900f, false); }
        [UnityTest, Timeout(600000)] public IEnumerator Audit_map2_humain_immobile() { yield return Run("Niveau02_ChutesEmeraude", "humain immobile (Caléane) + 3 bots", 120f, true); }
    }
}

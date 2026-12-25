using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// L'indice écrit ne doit cacher ni un caméléon ni un élément à utiliser (anneau, levier, dalle, fleur). Trouvé d'abord au gardien
    /// (24/12/2026) ; ici, il est affiché sans arrêt pendant toute la map, à son vrai texte, et l'on compte ce qui reste caché.
    /// </summary>
    public class IndiceDegageTests
    {
        const float HiddenMax = 1.5f, OpaqueFrom = 0.6f;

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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator L_indice_ne_cache_ni_cameleon_ni_element_a_utiliser(
            [Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere")] string scene)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && HUD.Current, 30f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var plates = Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Select(p => (p.name, p.transform))
                .Concat(Object.FindObjectsByType<PressureFlower>(FindObjectsSortMode.None).Select(p => (p.name, p.transform))).ToList();
            var runs = new Dictionary<string, float>();
            var worst = new Dictionary<string, float>();
            float shown = 0f, start = Time.time;
            while (!dir.LevelFinished && Time.time - start < 300f)
            {
                yield return null;
                var zone = dir.CurrentZone;
                if (!zone || !HUD.Current) continue;
                if (!HUD.Current.HintShown)
                {
                    string text = ChameleonCharacter.All.Select(c => zone.HintFor(c)).FirstOrDefault(h => !string.IsNullOrEmpty(h)) ?? zone.objective;
                    HUD.Current.ShowHint(text);
                    continue;
                }
                var area = HUD.ToastArea;
                if (area.width <= 0f || HUD.Current.HintOpacity < OpaqueFrom) { runs.Clear(); continue; }
                shown += Time.deltaTime;
                var cam = Camera.main;
                var now = new HashSet<string>();
                void Check(string name, Vector3 at)
                {
                    var p = cam.WorldToViewportPoint(at);
                    if (p.z > 0f && area.Contains(new Vector2(p.x, p.y))) now.Add($"palier {dir.CurrentIndex + 1} {name}");
                }
                foreach (var c in ChameleonCharacter.All) if (!c.IsRespawning) Check(c.Id.ToString(), c.Center);
                foreach (var t in Registry<ITongueTarget>.All)
                    if (!(t is ChameleonCharacter) && ChameleonCharacter.All.Any(c => t.CanBeTargetedBy(c) && Vector3.Distance(c.Feet, t.AttachPoint) < 12f)) Check("cible " + t.TargetTransform.name, t.AttachPoint);
                foreach (var (name, t) in plates)
                    if (t && t.gameObject.activeInHierarchy && t.IsChildOf(zone.transform)) Check(name, t.position);
                foreach (var gone in runs.Keys.Where(k => !now.Contains(k)).ToList()) runs.Remove(gone);
                foreach (var k in now)
                {
                    runs.TryGetValue(k, out float r);
                    runs[k] = r += Time.deltaTime;
                    worst.TryGetValue(k, out float w);
                    worst[k] = Mathf.Max(w, r);
                }
            }
            string list = string.Join(" ; ", worst.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value:0.0} s"));
            Debug.Log($"INDICE_DEGAGE {scene} : fini {dir.LevelFinished}, indice affiché {shown:0} s ; caché d'affilée : {(list == "" ? "rien" : list)}");
            Assert.Greater(shown, 20f, "l'indice a bien été affiché");
            Assert.IsEmpty(worst.Where(kv => kv.Value > HiddenMax).Select(kv => $"{kv.Key} caché {kv.Value:0.0} s"), "rien ne reste caché derrière l'indice");
        }
    }
}

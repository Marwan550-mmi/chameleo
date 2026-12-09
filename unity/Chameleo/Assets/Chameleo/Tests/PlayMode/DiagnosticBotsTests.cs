using System.Collections;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Journal détaillé des bots en partie réelle (depuis le début de la map) : Logs/diagnostic_bots.txt.</summary>
    public class DiagnosticBotsTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        static IEnumerator Trace(string scene, string label, int zone, float seconds)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            if (zone > 0) dir.JumpToZone(zone, true);
            Time.timeScale = 3f;
            var sb = new StringBuilder($"=== {label}\n");
            float t0 = Time.time, next = 0f;
            while (Time.time - t0 < seconds && !dir.LevelFinished)
            {
                yield return null;
                if (Time.time - t0 < next) continue;
                next += 2f;
                sb.Append($"t={Time.time - t0:0} palier {dir.CurrentIndex + 1}\n");
                foreach (var c in ChameleonCharacter.All)
                {
                    var o = c.Bot.CurrentOrder;
                    sb.Append($"   {c.DisplayName,-8} {c.State,-10} pos {c.Feet.x,6:0.0} {c.Feet.y,5:0.0} {c.Feet.z,6:0.0} v {c.Motor.HorizontalVelocity.magnitude:0.0} " +
                              $"sol {(c.Motor.IsGrounded ? 1 : 0)} ordre {o.action} → ({o.point.x:0.0} {o.point.y:0.0} {o.point.z:0.0}) « {c.Bot.Status} » {c.Bot.NavDebug}\n");
                }
            }
            Time.timeScale = 1f;
            System.IO.File.AppendAllText("Logs/diagnostic_bots.txt", sb.ToString());
            Assert.Pass();
        }

        [UnityTest, Timeout(900000)] public IEnumerator Diag_map2_debut() { yield return Trace("Niveau02_ChutesEmeraude", "map 2 depuis le début", 0, 160f); }
        [UnityTest, Timeout(900000)] public IEnumerator Diag_map2_palier6_vers_7() { yield return Trace("Niveau02_ChutesEmeraude", "map 2 depuis le palier 6", 5, 150f); }
        [UnityTest, Timeout(900000)] public IEnumerator Diag_map4_palier3() { yield return Trace("Niveau04_Canopee", "map 4 palier 3", 2, 120f); }
        [UnityTest, Timeout(900000)] public IEnumerator Diag_map4_palier4_vers_finale() { yield return Trace("Niveau04_Canopee", "map 4 depuis le palier 4", 3, 160f); }
        [UnityTest, Timeout(900000)] public IEnumerator Diag_salle_pont() { yield return Trace("Salle_Temoin", "salle témoin, pont fragile", 0, 70f); }
        [UnityTest, Timeout(900000)] public IEnumerator Diag_salle_clairiere() { yield return Trace("Salle_Temoin", "salle témoin, clairière", 1, 90f); }
        [UnityTest, Timeout(900000)] public IEnumerator Diag_map3_palier4_vers_5() { yield return Trace("Niveau03_GrottesCristal", "map 3 depuis le palier 4", 3, 140f); }
    }
}

using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Équipe séparée, puis chute et réapparition : sur chaque map, la caméra recule sans à-coup et revient à son cadrage.</summary>
    public class CameraSeparationTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        static float Distance() => Vector3.Distance(Camera.main.transform.position, ChameleonCharacter.All.Aggregate(Vector3.zero, (a, c) => a + c.Center) / 4f);

        static int Outside() => ChameleonCharacter.All.Count(c =>
        {
            var v = Camera.main.WorldToViewportPoint(c.Center);
            return v.z <= 0f || v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f;
        });

        [UnityTest, Timeout(120000)]
        public IEnumerator Camera_revient_apres_separation_et_reapparition(
            [Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere", "Niveau04_Canopee")] string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && GroupCamera.Main, 30f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            foreach (var c in ChameleonCharacter.All) c.Bot.Enabled = false;                 // personne ne bouge : seule la caméra est mesurée
            dir.JumpToZone(1, true);                                                         // un palier où l'on arrive de loin
            yield return TestKit.Wait(3f);
            float home = Distance();
            Assert.AreEqual(0, Outside(), "équipe cadrée au départ");
            var lost = ChameleonCharacter.Find(CharacterId.Calea);
            // écart moyen (9 m) : il reste dans le groupe, la caméra doit reculer pour le garder, puis revenir
            Vector3 place = lost.Feet, aside = place - Vector3.forward * 9f;
            int out9 = 0;
            for (float t = 0f; t < 3.5f; t += Time.deltaTime)
            {
                lost.Teleport(aside, Quaternion.identity);
                yield return null;
                if (t > 3f) out9 = Mathf.Max(out9, Outside());
            }
            float zoomApart = GroupCamera.Main.Zoom;
            bool dropped = GroupCamera.Main.Stragglers.Contains(lost);
            lost.Teleport(place, Quaternion.identity);
            yield return TestKit.Wait(5f);
            float zoomBack = GroupCamera.Main.Zoom;
            Debug.Log($"CAMERA {scene} écart moyen : recul {zoomApart:0.00} puis {zoomBack:0.00}, hors image {out9}, laissé {dropped}");
            Assert.IsTrue(dropped || out9 == 0, "à 9 m : dans l'image, ou signalé par la flèche");
            Assert.Less(Mathf.Abs(Distance() - home), home * 0.08f, "cadrage retrouvé");
            Vector3 back = dir.zones[0].checkpoint ? dir.zones[0].checkpoint.points[0].position : lost.Feet - Vector3.forward * 14f;
            lost.Teleport(back + Vector3.up * 0.1f, Quaternion.identity);
            var cam = Camera.main.transform;
            Vector3 previous = cam.position;
            float jump = 0f;
            for (float t = 0f; t < 4f; t += Time.deltaTime)
            {
                yield return null;
                jump = Mathf.Max(jump, (cam.position - previous).magnitude / Mathf.Max(Time.deltaTime, 0.005f));
                previous = cam.position;
            }
            float apart = Distance();
            lost.FallAndRespawn("test caméra", 0.4f);
            yield return TestKit.WaitUntil(() => !lost.IsRespawning, 5f);
            lost.Teleport(dir.zones[1].checkpoint.GetPose((int)lost.Id).position, Quaternion.identity);
            float settled = -1f;
            for (float t = 0f; t < 8f && settled < 0f; t += Time.deltaTime)
            {
                yield return null;
                if (Outside() == 0 && Mathf.Abs(Distance() - home) < home * 0.08f) settled = t;
            }
            Debug.Log($"CAMERA {scene} : distance {home:0.0} m, séparés {apart:0.0} m, revenue en {settled:0.0} s (finale {Distance():0.0} m), vitesse max {jump:0} m/s, hors image {Outside()}");
            Assert.GreaterOrEqual(settled, 0f, "la caméra retrouve son cadrage après la réapparition");
            Assert.Less(settled, 4.5f, "sans traîner");
        }
    }
}

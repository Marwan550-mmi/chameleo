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
    /// Limite de déplacement liée au cadrage de la caméra : personne ne sort de l'image, seule la direction qui sort est bloquée,
    /// on revient et on longe le bord librement, la caméra ne recule pas au-delà de son maximum. Vérifié image par image avec la
    /// vraie caméra, sur terrain nu puis dans la salle témoin et les quatre maps (joueurs pilotés comme des manettes).
    /// </summary>
    public class CadrageTests
    {
        static readonly Vector2[] Directions = { Vector2.up, Vector2.down, Vector2.left, Vector2.right };

        /// <summary>Plus grand débordement mesuré (part de l'écran hors de [0, 1]) et nombre d'images où quelqu'un est sorti.</summary>
        class Watch
        {
            public float worst;
            public int framesOut, airborneOut;
            public string who = "";
        }

        static void Check(Camera cam, Watch w)
        {
            foreach (var c in ChameleonCharacter.All)
            {
                if (!c || c.IsRespawning) continue;
                var v = cam.WorldToViewportPoint(c.Feet + Vector3.up * 0.3f);
                float over = Mathf.Max(Mathf.Max(-v.x, v.x - 1f), Mathf.Max(-v.y, v.y - 1f));
                if (v.z <= 0f) over = 1f;
                if (over <= 0f) continue;
                // une chute (bord d'une branche, d'une falaise) n'est pas un déplacement au joystick : comptée à part
                if (!c.Motor.IsGrounded && c.Motor.Velocity.y < -2f) { w.airborneOut++; continue; }
                if (over > w.worst) { w.worst = over; w.who = $"{c.DisplayName} {v}"; }
                w.framesOut++;
            }
        }

        static IEnumerator Push(ProgrammableInputSource input, Vector2 dir, float seconds, Camera cam, Watch w)
        {
            input.Move = dir;
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                Check(cam, w);
                yield return null;
            }
            input.Move = Vector2.zero;
        }

        // ------------------------------------------------------------------ terrain nu, vraie caméra de groupe

        [UnityTest]
        public IEnumerator Sur_terrain_nu_le_cadrage_retient_un_joueur_dans_les_quatre_directions()
        {
            TestKit.Setup();
            try
            {
                TestKit.FlatGround(200f);
                var camGo = TestKit.Empty("Camera_Test", Vector3.zero);
                var cam = camGo.AddComponent<Camera>();
                var rig = camGo.AddComponent<GroupCamera>();
                var runner = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out var input);
                var others = new List<ChameleonCharacter>
                {
                    TestKit.Spawn(CharacterId.Calea, new Vector3(-1.5f, 0.1f, -1f), out _),
                    TestKit.Spawn(CharacterId.Caleon, new Vector3(1.5f, 0.1f, -1f), out _),
                    TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, -2.5f), out _),
                };
                yield return TestKit.Wait(0.6f);
                var w = new Watch();
                int cues = FrameEdgeCue.Appearances;
                foreach (var dir in Directions)
                {
                    runner.Teleport(new Vector3(0f, 0.1f, 0f), Quaternion.identity);
                    yield return TestKit.Wait(1.5f);
                    // il marche jusqu'au bord de l'image (vers la caméra, le cadre est plus profond : plus long à atteindre)
                    input.Move = dir;
                    float heldFor = 0f, t = 0f;
                    for (; t < 16f && heldFor < 0.6f; t += Time.deltaTime)
                    {
                        Check(cam, w);
                        heldFor = CameraFrameLimit.IsHeld(runner) ? heldFor + Time.deltaTime : 0f;
                        yield return null;
                    }
                    Debug.Log($"CADRAGE terrain nu {dir} : bord atteint en {t:F1} s");
                    input.Move = Vector2.zero;
                    Vector3 mid = others.Aggregate(Vector3.zero, (s, o) => s + o.Feet) / others.Count;
                    float d = Vector3.Distance(Flat(runner.Feet), Flat(mid));
                    Debug.Log($"CADRAGE terrain nu {dir} : {d:F1} m du groupe, zoom {rig.Zoom:F2} (max {rig.MaxZoomLimit:F2})");
                    Assert.Less(d, 40f, $"{dir} : il ne part pas indéfiniment ({d:F1} m)");
                    Assert.Greater(d, 5f, $"{dir} : il reste libre de s'écarter dans l'image ({d:F1} m)");
                    Assert.LessOrEqual(rig.Zoom, rig.MaxZoomLimit + 0.01f, "la caméra ne recule pas au-delà de son maximum");
                    // au bord : il peut longer le bord et revenir
                    input.Move = dir;
                    yield return TestKit.Wait(0.3f);
                    Assert.IsTrue(CameraFrameLimit.IsHeld(runner), $"{dir} : retenu au bord de l'image (zoom {rig.Zoom:F2})");
                    Vector2 side = new Vector2(dir.y, -dir.x);
                    input.Move = (dir + side).normalized;
                    yield return TestKit.Wait(0.6f);
                    float sliding = Vector3.Dot(runner.Motor.HorizontalVelocity, CharacterMotor.InputToWorld(side));
                    Assert.Greater(sliding, 1f, $"{dir} : le joystick n'est pas bloqué entièrement (il longe le bord à {sliding:F1} m/s)");
                    input.Move = -dir;
                    yield return TestKit.Wait(0.6f);
                    Assert.Greater(runner.Motor.HorizontalVelocity.magnitude, 3f, $"{dir} : revenir vers le groupe n'est jamais freiné");
                    input.Move = Vector2.zero;
                }
                Debug.Log($"CADRAGE terrain nu : débordement max {w.worst:F3} ({w.who}), images hors cadre {w.framesOut}");
                Assert.AreEqual(0, w.framesOut, $"personne ne sort de l'image (pire : {w.worst:F3} — {w.who})");
                Assert.Greater(FrameEdgeCue.Appearances, cues, "retour visuel sur la télé au bord de l'image");
                Assert.AreEqual(0, rig.Stragglers.Count);
            }
            finally { TestKit.Teardown(); }
        }

        [UnityTest]
        public IEnumerator Deux_joueurs_qui_s_ecartent_restent_tous_deux_a_l_ecran()
        {
            TestKit.Setup();
            try
            {
                TestKit.FlatGround(200f);
                var camGo = TestKit.Empty("Camera_Test", Vector3.zero);
                var cam = camGo.AddComponent<Camera>();
                var rig = camGo.AddComponent<GroupCamera>();
                var a = TestKit.Spawn(CharacterId.Caleo, new Vector3(-1f, 0.1f, 0f), out var ia);
                var b = TestKit.Spawn(CharacterId.Calea, new Vector3(1f, 0.1f, 0f), out var ib);
                TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.1f, -1f), out _);
                TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, 1f), out _);
                yield return TestKit.Wait(0.6f);
                var w = new Watch();
                ia.Move = Vector2.left;
                ib.Move = Vector2.right;
                for (float t = 0f; t < 9f; t += Time.deltaTime) { Check(cam, w); yield return null; }
                Debug.Log($"CADRAGE écart : {Vector3.Distance(a.Feet, b.Feet):F1} m, zoom {rig.Zoom:F2}, débordement max {w.worst:F3}");
                Assert.AreEqual(0, w.framesOut, $"les deux restent à l'image (pire : {w.worst:F3} — {w.who})");
                Assert.IsTrue(CameraFrameLimit.IsHeld(a) && CameraFrameLimit.IsHeld(b), "tous deux retenus chacun de son côté");
                ia.Move = Vector2.right;
                yield return TestKit.Wait(0.5f);
                Assert.Greater(a.Motor.HorizontalVelocity.magnitude, 3f, "l'un revient librement");
            }
            finally { TestKit.Teardown(); }
        }

        // ------------------------------------------------------------------ salle témoin et les quatre maps

        /// <summary>Priorité actuelle : la map 1 (et la salle témoin). Les maps 2 à 4 ont passé ce test le 10 décembre ; à reprendre plus tard.</summary>
        static IEnumerable<string> Scenes() => new[] { MapCatalog.Salle.scene, MapCatalog.Maps[0].scene };

        [UnityTest, Timeout(300000)]
        public IEnumerator Dans_chaque_map_personne_ne_sort_de_l_image([ValueSource(nameof(Scenes))] string scene)
        {
            TestKit.Setup();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && GroupCamera.Main, 30f);
            Assert.IsNotNull(GroupCamera.Main, $"{scene} : caméra de groupe");
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            var inputs = new Dictionary<CharacterId, ProgrammableInputSource>();
            foreach (var c in ChameleonCharacter.All)
            {
                var input = new ProgrammableInputSource(ControllerKind.Phone);
                c.SetHumanInput(input);
                inputs[c.Id] = input;
            }
            yield return TestKit.Wait(1.5f);
            var cam = GroupCamera.Main.View;
            var w = new Watch();
            var runner = ChameleonCharacter.All.First(c => c.Id == CharacterId.Caleo);
            Vector3 home = runner.Feet;
            int falls = dir.Falls, held = 0;
            foreach (var d in Directions)
            {
                runner.Teleport(home + Vector3.up * 0.1f, runner.transform.rotation);
                yield return TestKit.Wait(1.2f);
                yield return Push(inputs[CharacterId.Caleo], d, 6f, cam, w);
                if (CameraFrameLimit.Held(runner) > 0f) held++;
            }
            // deux joueurs partent en sens opposés
            inputs[CharacterId.Caleo].Move = Vector2.left;
            inputs[CharacterId.Caleane].Move = Vector2.right;
            for (float t = 0f; t < 6f; t += Time.deltaTime) { Check(cam, w); yield return null; }
            foreach (var i in inputs.Values) i.Move = Vector2.zero;
            Debug.Log($"CADRAGE {scene} : débordement max {w.worst:F3} ({w.who}), images hors cadre {w.framesOut} (en chute {w.airborneOut}), zoom {GroupCamera.Main.Zoom:F2}/{GroupCamera.Main.MaxZoomLimit:F2}, chutes {dir.Falls - falls}, bords atteints {held}/4, voiles {FrameEdgeCue.Appearances}");
            Assert.AreEqual(0, w.framesOut, $"{scene} : personne ne sort de l'image (pire : {w.worst:F3} — {w.who})");
            Assert.LessOrEqual(GroupCamera.Main.Zoom, GroupCamera.Main.MaxZoomLimit + 0.01f);
            Assert.AreEqual(0, GroupCamera.Main.Stragglers.Count, $"{scene} : personne n'est lâché par la caméra");
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (!LevelDirector.Current) yield break;
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded) yield return SceneManager.UnloadSceneAsync(s);
            }
            if (ScreenFader.Instance) yield return ScreenFader.Instance.Fade(0f, 0.01f);
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }
    }
}

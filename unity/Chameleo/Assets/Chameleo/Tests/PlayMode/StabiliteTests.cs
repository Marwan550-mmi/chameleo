using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Ce que les joueurs ont signalé : aux serpents des Chutes d'émeraude, l'un atteint le pont, un autre meurt et réapparaît, et le
    /// premier ne pouvait plus avancer. Aussi : zoom qui respire, joueur absent qui bloque la sortie du palier.
    /// </summary>
    public class StabiliteTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            TestKit.Teardown();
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

        static IEnumerator LoadSnakes()
        {
            TestKit.Setup();
            yield return TestKit.TvScreen();
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 30f);
            LevelDirector.Current.autoTransition = false;
            LevelDirector.Current.JumpToZone(3, true);
            // le sujet est la progression du groupe, pas la discrétion : les serpents regardent ailleurs
            foreach (var s in Object.FindObjectsByType<Level02.SnakeSentinel>(FindObjectsSortMode.None)) s.enabled = false;
            yield return TestKit.Wait(1f);
        }

        static ProgrammableInputSource Play(CharacterId id, out ChameleonCharacter c)
        {
            c = ChameleonCharacter.Find(id);
            var input = new ProgrammableInputSource(ControllerKind.Scripted);
            c.SetHumanInput(input);
            return input;
        }

        static Vector2 Toward(ChameleonCharacter c, Vector3 point)
        {
            Vector3 d = point - c.Feet;
            d.y = 0f;
            d.Normalize();
            return new Vector2(Vector3.Dot(d, CharacterMotor.InputToWorld(Vector2.right)), Vector3.Dot(d, CharacterMotor.InputToWorld(Vector2.up)));
        }

        /// <summary>Suit les repères du palier puis la sortie, comme un joueur ; renvoie la plus longue retenue au bord de l'image.</summary>
        static IEnumerator Walk(ChameleonCharacter c, ProgrammableInputSource input, Level02.Palier4Serpents zone, int from, float timeout, float[] held)
        {
            var points = zone.path.Skip(from).Select(p => p.position).Append(zone.exitPoint.position).ToArray();
            int next = 0;
            float run = 0f, start = Time.time;
            while (!zone.IsPastExit(c) && Time.time - start < timeout)
            {
                if (TestKit.Horizontal(points[next] - c.Feet) < 0.8f && next < points.Length - 1) next++;
                input.Move = Toward(c, points[next]);
                run = CameraFrameLimit.IsHeld(c) ? run + Time.deltaTime : 0f;
                held[0] = Mathf.Max(held[0], run);
                yield return null;
            }
            input.Move = Vector2.zero;
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Serpents_un_joueur_meurt_le_premier_continue_et_l_autre_garde_sa_progression()
        {
            yield return LoadSnakes();
            var zone = (Level02.Palier4Serpents)LevelDirector.Current.CurrentZone;
            var lead = Play(CharacterId.Caleo, out var caleo);
            var late = Play(CharacterId.Calea, out var calea);
            var held = new float[1];
            // Caléa avance jusqu'au milieu, Caléo part devant
            int half = zone.path.Length / 2;
            for (float t = 0f; t < 25f && TestKit.Horizontal(zone.path[half].position - calea.Feet) > 1f; t += Time.deltaTime)
            {
                int near = Enumerable.Range(0, half + 1).OrderBy(i => TestKit.Horizontal(zone.path[i].position - calea.Feet)).First();
                late.Move = Toward(calea, zone.path[Mathf.Min(half, near + 1)].position);
                lead.Move = Toward(caleo, zone.path[Mathf.Min(half, near + 1)].position);
                yield return null;
            }
            late.Move = lead.Move = Vector2.zero;
            yield return TestKit.Wait(0.5f);
            Vector3 where = calea.Feet, checkpoint = zone.checkpoint.GetPose((int)calea.Id).position;
            Debug.Log($"STABILITE Caléa tombe en {where} (point de contrôle {checkpoint}, traces {calea.Trail.Count})");
            calea.FallAndRespawn("essai", 0.5f);
            yield return Walk(caleo, lead, zone, half, 40f, held);
            Debug.Log($"STABILITE Caléo en {caleo.Feet}, retenu au plus {held[0]:0.0} s ; Caléa reprend en {calea.Feet}");
            Assert.IsTrue(zone.IsPastExit(caleo), $"Caléo passe la sortie pendant que Caléa réapparaît (arrêté en {caleo.Feet}, retenu {held[0]:0.0} s)");
            Assert.Less(held[0], 4f, "jamais retenu longtemps au bord de l'image");
            Assert.Less(TestKit.Horizontal(calea.Feet - where), TestKit.Horizontal(checkpoint - where), "Caléa reprend plus près de sa chute que du point de contrôle");
            yield return Walk(calea, late, zone, half, 60f, new float[1]);
            Assert.IsTrue(zone.IsPastExit(calea), $"elle rejoint le groupe ({calea.Feet})");
        }

        [UnityTest, Timeout(180000)]
        public IEnumerator Serpents_un_joueur_immobile_au_depart_ne_retient_personne()
        {
            yield return LoadSnakes();
            var zone = (Level02.Palier4Serpents)LevelDirector.Current.CurrentZone;
            var lead = Play(CharacterId.Caleo, out var caleo);
            Play(CharacterId.Calea, out var calea);
            var held = new float[1];
            yield return Walk(caleo, lead, zone, 0, 60f, held);
            Debug.Log($"STABILITE immobile : Caléo en {caleo.Feet}, retenu au plus {held[0]:0.0} s, Caléa en {calea.Feet}");
            Assert.IsTrue(zone.IsPastExit(caleo), $"Caléo avance (arrêté en {caleo.Feet}, retenu {held[0]:0.0} s)");
            // puis Caléa ne touche toujours à rien : un bot la relaie, le palier se termine, et elle reprend la main au premier geste
            Time.timeScale = 3f;
            yield return TestKit.WaitUntil(() => zone.IsComplete, 150f);
            Time.timeScale = 1f;
            Assert.IsTrue(zone.IsComplete, $"le palier se termine malgré le joueur absent (Caléa {calea.Feet}, relayée {calea.IsAutoPiloted})");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Joueur_relaye_reprend_la_main_au_premier_geste()
        {
            yield return LoadSnakes();
            var zone = LevelDirector.Current.CurrentZone;
            Play(CharacterId.Caleo, out var caleo);
            var input = Play(CharacterId.Calea, out var calea);
            yield return null;
            caleo.Teleport(zone.exitPoint.position, Quaternion.identity);
            Time.timeScale = 4f;
            yield return TestKit.Wait(GameplayTuning.AutoPilotDelay - 5f);
            Assert.IsFalse(calea.IsAutoPiloted, "pas relayée trop tôt");
            yield return TestKit.WaitUntil(() => calea.IsAutoPiloted || zone.IsComplete, 12f);
            Time.timeScale = 1f;
            Debug.Log($"STABILITE relais {calea.IsAutoPiloted} palier fini {zone.IsComplete} inactive {calea.IdleTime:0.0} s en {calea.Feet} sortie {zone.IsPastExit(calea)} ; Caléo sorti {zone.IsPastExit(caleo)} humain {caleo.IsHuman}");
            Assert.IsTrue(calea.IsAutoPiloted, "relayée par un bot : l'autre joueur l'attend à la sortie");
            input.Move = Vector2.up;
            yield return null;
            yield return null;
            Assert.IsFalse(calea.IsAutoPiloted, "elle reprend la main aussitôt");
            Assert.IsTrue(calea.IsHuman);
        }

        /// <summary>Le joueur dont le pouvoir est indispensable est parti : personne ne peut sortir, mais l'autre joue encore. Un bot le relaie.</summary>
        [UnityTest, Timeout(90000)]
        public IEnumerator Joueur_parti_au_pouvoir_indispensable_est_relaye_sans_attendre_la_sortie()
        {
            yield return LoadSnakes();
            var lead = Play(CharacterId.Calea, out var calea);
            Play(CharacterId.Caleo, out var caleo);
            Time.timeScale = 4f;
            for (float t = 0f; t < GameplayTuning.AutoPilotAbsentDelay + 8f && !caleo.IsAutoPiloted; t += Time.deltaTime)
            {
                lead.Move = Mathf.Repeat(t, 6f) < 0.3f ? Vector2.right * 0.4f : Mathf.Repeat(t, 6f) < 0.6f ? Vector2.left * 0.4f : Vector2.zero;
                yield return null;
                if (t < GameplayTuning.AutoPilotAbsentDelay - 5f) Assert.IsFalse(caleo.IsAutoPiloted, "pas relayé trop tôt");
            }
            Time.timeScale = 1f;
            Assert.IsTrue(caleo.IsAutoPiloted, "relayé");
            Assert.IsFalse(calea.IsAutoPiloted, "celle qui joue garde la main");
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Camera_immobile_quand_le_groupe_bouge_sur_place_ou_que_quelqu_un_tombe()
        {
            TestKit.Setup();
            yield return TestKit.TvScreen();
            TestKit.FlatGround(200f);
            var go = TestKit.Empty("Camera_Test", Vector3.zero);
            go.AddComponent<Camera>();
            var rig = go.AddComponent<GroupCamera>();
            TestKit.Spawn(CharacterId.Caleo, new Vector3(-8f, 0.1f, 0f), out var a);       // dans le rayon où personne ne revient tout seul vers le groupe
            var fallen = TestKit.Spawn(CharacterId.Calea, new Vector3(8f, 0.1f, 0f), out _);
            TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.1f, -1f), out _);
            TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, 1f), out _);
            yield return TestKit.Wait(6f);
            int turns = 0;
            float lo = rig.Zoom, hi = rig.Zoom, last = rig.Zoom, sign = 0f;
            for (float t = 0f; t < 10f; t += Time.deltaTime)
            {
                a.Move = new Vector2(Mathf.Sin(t * 4f) > 0f ? 0.5f : -0.5f, 0f);       // pas de côté continuels
                if (t > 4f && t < 4.1f && !fallen.IsRespawning) fallen.FallAndRespawn("essai", 1.2f);
                float d = rig.Zoom - last;
                last = rig.Zoom;
                if (Mathf.Abs(d) > 1e-4f) { if (sign != 0f && Mathf.Sign(d) != sign) turns++; sign = Mathf.Sign(d); }
                lo = Mathf.Min(lo, rig.Zoom);
                hi = Mathf.Max(hi, rig.Zoom);
                yield return null;
            }
            Debug.Log($"STABILITE zoom entre {lo:0.000} et {hi:0.000}, {turns} changements de sens");
            Assert.Less(hi - lo, 0.12f, "le recul ne respire pas");
            Assert.LessOrEqual(turns, 1, "pas d'aller-retour du zoom");
        }
    }
}

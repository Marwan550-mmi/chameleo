#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>« Utiliser la langue » à l'écran : la langue attrape vraiment l'anneau, même collé au pied de la paroi ou le dos tourné (maps 1 à 3).</summary>
    public class LangueTests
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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator L_invite_tient_toujours_parole([Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere")] string scene)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            LevelDirector.Current.autoTransition = false;
            yield return TestKit.Wait(0.5f);
            var c = ChameleonCharacter.Find(CharacterId.Caleo);
            c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Gamepad));
            var bad = new List<string>();
            foreach (var a in TongueAnchor.All.Where(x => x && x.kind == TongueTargetKind.Grapple && x.landingPoint).OrderBy(x => x.transform.position.z))
            {
                bool was = a.active;
                a.active = true;
                Vector3 way = a.landingPoint.position - a.AttachPoint, land = a.landingPoint.position;
                int reach = 0, blind = 0;
                var spots = new List<Vector3>();
                var lastSpot = Vector3.one * 999f;
                for (float x = -6f; x <= 6f; x += 0.5f)
                    for (float z = -6f; z <= 6f; z += 0.5f)
                    {
                        var above = a.AttachPoint + new Vector3(x, 0f, z);
                        if (!NavMesh.SamplePosition(above + Vector3.down * 2f, out var ground, 5f, NavMesh.AllAreas)) continue;
                        var p = ground.position;
                        if (new Vector2(p.x - above.x, p.z - above.z).sqrMagnitude > 0.01f || p.y > land.y - 0.5f) continue;    // au pied, pas sur le rebord
                        Vector3 to = a.AttachPoint - p;
                        to.y = 0f;
                        if (Vector3.Distance(p + Vector3.up * 0.72f + to.normalized * 0.3f, a.AttachPoint) > c.Stats.tongueRange) continue;
                        reach++;
                        c.Teleport(p + Vector3.up * 0.02f, Quaternion.LookRotation(to));
                        Physics.SyncTransforms();
                        if (c.Tongue.InRange(a) && !c.Tongue.HasLineOfSight(a)) blind++;
                        if (to.magnitude < 1.6f || (p - lastSpot).sqrMagnitude > 9f) spots.Add(lastSpot = p);
                    }
                string where = string.Join(" ", spots.Take(6).Select(p => $"({p.x:0.0};{p.y:0.0};{p.z:0.0})"));
                Debug.Log($"LANGUE {scene} {a.name} {a.AttachPoint} arrivée {land} : {reach} places à portée, {blind} sans vue {where}");
                int missed = 0;
                // le trajet réel depuis chaque place, face à l'accroche
                foreach (var p in spots.Count > 0 ? spots.Where((_, i) => i % Mathf.Max(1, spots.Count / 6) == 0) : Enumerable.Empty<Vector3>())
                {
                    c.Teleport(p + Vector3.up * 0.02f, Quaternion.LookRotation(new Vector3(a.AttachPoint.x - p.x, 0f, a.AttachPoint.z - p.z)));
                    yield return TestKit.Wait(0.5f);
                    var found = c.Tongue.FindTarget(Vector2.zero);
                    bool went = ReferenceEquals(found, a) && c.Tongue.FireAt(a);
                    if (went) yield return TestKit.WaitUntil(() => !c.Tongue.IsBusy && c.State == CharacterState.Normal, 4f);
                    if (!went || Vector3.Distance(c.Feet, land) > 1.2f) { missed++; Debug.Log($"LANGUE_RATE {a.name} depuis {p} : visé {(found as Component ? ((Component)found).name : "rien")}, fini en {c.Feet}"); }
                }
                if (blind > 0 || missed > 0) bad.Add($"{a.name} {a.AttachPoint} : {blind} sans vue, {missed} ratés");
                a.active = was;
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>Le cas vécu au clavier, map 2 palier 2 : tombé loin dans la rivière, toute l'équipe est de nouveau sur pied sans longue attente.</summary>
        [UnityTest, Timeout(180000)]
        public IEnumerator Map2_tombe_dans_la_riviere_l_equipe_se_retrouve_vite([Values(0f, 8f)] float x)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(1, true);
            yield return TestKit.Wait(1f);
            var c = ChameleonCharacter.Find(CharacterId.Caleo);
            c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Keyboard));
            c.Teleport(new Vector3(x, -0.7f, 26f), Quaternion.identity);
            yield return TestKit.WaitUntil(() => c.State == CharacterState.InWater, 2f);
            Assert.AreEqual(CharacterState.InWater, c.State, "il est dans la rivière");
            float start = Time.time, dry = Time.time;
            yield return TestKit.WaitUntil(() =>
            {
                if (ChameleonCharacter.All.Any(k => k.State == CharacterState.InWater || k.IsRespawning)) dry = Time.time;
                return Time.time - dry > 5f;                        // plus personne à l'eau depuis 5 s
            }, 60f);
            Debug.Log($"LANGUE_RIVIERE depuis x = {x} : toute l'équipe au sec en {dry - start:0.0} s ; " + string.Join(", ", ChameleonCharacter.All.Select(k => $"{k.Id} {k.Feet:0.0}")));
            Assert.Less(dry - start, 25f, "toute l'équipe au sec sans longue attente");
        }

        /// <summary>Le cas vécu au clavier : Caléo au pied de la corniche, de dos puis de face, les autres déjà en haut.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Map3_au_pied_de_la_corniche([Values(-1f, 1f)] float facing)
        {
            yield return TestKit.TvScreen();
            SceneManager.LoadScene("Niveau03_GrottesLumiere");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var dir = LevelDirector.Current;
            dir.autoTransition = false;
            dir.JumpToZone(2, true);
            var zone = (Chameleo.Level03.Palier3Stalactites)dir.zones[2];
            yield return TestKit.Wait(1f);
            var c = ChameleonCharacter.Find(CharacterId.Caleo);
            var input = new ProgrammableInputSource(ControllerKind.Keyboard);
            c.SetHumanInput(input);
            zone.ring.active = true;
            c.Teleport(new Vector3(0.5f, zone.waitPoint.position.y + 0.05f, 71.4f), Quaternion.LookRotation(Vector3.forward * facing));
            yield return TestKit.Wait(0.5f);
            Assert.IsTrue(TonguePrompt.NeededToPass(c, zone.ring.AttachPoint), "l'écran dit « Utiliser la langue »");
            Assert.AreSame(zone.ring, c.Tongue.FindTarget(Vector2.zero), "la langue vise l'anneau annoncé");
            input.Tongue = true;
            yield return TestKit.Wait(0.2f);
            input.Tongue = false;
            yield return TestKit.WaitUntil(() => c.Feet.y > 2.9f && c.State == CharacterState.Normal, 4f);
            Assert.Greater(c.Feet.y, 2.9f, "il est monté sur la corniche");
        }
    }
}
#endif

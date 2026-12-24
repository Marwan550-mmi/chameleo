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
    /// <summary>
    /// Creux où un joueur tombe sans pouvoir ressortir (24/12, map 2). Les bots suivent leur chemin : leur réussite ne prouve rien. Un marcheur
    /// aux dimensions et à la physique des personnages quitte donc le chemin par tous ses bords, en marchant et en sautant. Là où il
    /// retombe, il doit pouvoir revenir sur le chemin, être dans l'eau (elle ramène) ou tomber dans le vide (retour au point de contrôle).
    /// </summary>
    public class TrousTests
    {
        const float Grid = 0.5f, Dt = 1f / 60f;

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
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Aucun_creux_ne_retient_un_joueur(
            [Values("Niveau01_GrandeForet", "Niveau02_ChutesEmeraude", "Niveau03_GrottesLumiere")] string scene)
        {
            SceneManager.LoadScene(scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            yield return TestKit.Wait(0.5f);
            var walker = new Walker(ChameleonCharacter.All[0].Stats);
            foreach (var c in ChameleonCharacter.All.ToArray()) c.gameObject.SetActive(false);
            foreach (var z in Object.FindObjectsByType<PuzzleZone>(FindObjectsSortMode.None))
            {
                if (z.checkpoint) foreach (var p in z.checkpoint.points) if (p) walker.AddHome(p.position);
                if (z.exitPoint) walker.AddHome(z.exitPoint.position);
            }
            yield return null;

            var traps = new Dictionary<Vector3Int, string>();
            var tried = new HashSet<Vector3Int>();
            int left = 0;
            float slice = Time.realtimeSinceStartup;
            var mesh = NavMesh.CalculateTriangulation();
            var seen = new HashSet<Vector3Int>();
            for (int t = 0; t + 2 < mesh.indices.Length; t += 3)
            {
                Vector3 a = mesh.vertices[mesh.indices[t]], b = mesh.vertices[mesh.indices[t + 1]], c = mesh.vertices[mesh.indices[t + 2]];
                int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max((a - b).magnitude, (b - c).magnitude, (c - a).magnitude) / Grid));
                for (int i = 0; i <= n; i++)
                    for (int j = 0; i + j <= n; j++)
                    {
                        Vector3 p = a + (b - a) * ((float)i / n) + (c - a) * ((float)j / n);
                        if (!seen.Add(Vector3Int.RoundToInt(p / Grid)) || !NavMesh.FindClosestEdge(p, out var edge, NavMesh.AllAreas) || edge.distance > 0.6f || !walker.Home(p) || !Walker.Fits(p)) continue;
                        Vector3 outward = -edge.normal;
                        outward.y = 0f;
                        if (outward.sqrMagnitude < 0.01f) continue;
                        left++;
                        for (int k = -1; k <= 1; k++)
                            foreach (bool jump in new[] { false, true })
                            {
                                Vector3 dir = Quaternion.Euler(0f, 40f * k, 0f) * outward.normalized;
                                if (walker.Leave(p, dir, jump, out var at) != Walker.End.Lost || !tried.Add(Vector3Int.RoundToInt(at * 2f))) continue;
                                if (walker.CanReturn(at)) continue;
                                traps[Vector3Int.RoundToInt(at)] = $"{at:F1} depuis {p:F1}{(jump ? " en sautant" : "")}, sol « {walker.GroundName(at)} »";
                            }
                        if (Time.realtimeSinceStartup - slice > 0.3f) { yield return null; slice = Time.realtimeSinceStartup; }
                    }
            }
            foreach (var s in traps.Values) Debug.Log($"TROU {scene} {s}");
            Debug.Log($"TROU {scene} : {left} bords quittés, {tried.Count} endroits hors du chemin, {traps.Count} creux sans sortie");
            Assert.Greater(left, 200, "les bords du chemin ont bien été essayés");
            Assert.IsEmpty(traps.Values, $"{traps.Count} creux retiennent un joueur : " + string.Join(" ; ", traps.Values.Take(12)));
        }

        static IEnumerator Map2(int zone)
        {
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            LevelDirector.Current.autoTransition = false;
            LevelDirector.Current.JumpToZone(zone, true);
            yield return TestKit.Wait(0.5f);
        }

        /// <summary>Le trou signalé : en haut de la montée, le long de la montagne, paroi opaque ou transparente.</summary>
        [UnityTest]
        public IEnumerator Haut_de_la_montee_on_longe_la_montagne_sans_tomber([Values(false, true)] bool transparent)
        {
            yield return Map2(4);
            var all = ChameleonCharacter.All.ToArray();
            foreach (var c in all) c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            var fader = Object.FindFirstObjectByType<OcclusionFader>();
            fader.enabled = transparent;
            var walker = all[0];
            var pad = (ProgrammableInputSource)walker.HumanInput;
            int faded = 0;
            for (float z = 92f; z <= 100f; z += 1f)
                foreach (float angle in new[] { -90f, -135f })
                {
                    Vector3 start = new Vector3(z < 99f ? 14f : 12.5f, 7.1f, z);
                    for (int i = 0; i < all.Length; i++) all[i].Teleport(start + new Vector3(i == 0 ? 0f : 0.9f, 0f, i * 0.8f), Quaternion.identity);
                    if (GroupCamera.Main) GroupCamera.Main.Snap();
                    yield return TestKit.Wait(0.3f);
                    float until = Time.time + 1.6f;
                    while (Time.time < until)
                    {
                        pad.Move = CharacterMotor.WorldToInput(Quaternion.Euler(0f, angle, 0f) * Vector3.forward);
                        faded = Mathf.Max(faded, fader.FadedCount);
                        Assert.Greater(walker.Feet.y, 5f, $"tombé depuis {start:F1}, vers {angle}° : {walker.Feet:F1}");
                        Assert.IsFalse(walker.IsRespawning, $"ramené depuis {start:F1} : {walker.LastFallReason}");
                        yield return null;
                    }
                    pad.Move = Vector2.zero;
                }
            Assert.AreEqual(transparent, faded > 0, "la paroi est bien devenue transparente, ou non, pendant l'essai");
        }

        /// <summary>Joueur au fond d'une fente (elles existent encore derrière le bord invisible) : il revient seul au dernier endroit sûr.</summary>
        [UnityTest]
        public IEnumerator Au_fond_d_un_creux_un_joueur_revient_au_dernier_endroit_sur([Values(0, 1, 2, 3)] int essai)
        {
            yield return Map2(4);
            var c = ChameleonCharacter.All[0];
            var pad = new ProgrammableInputSource(ControllerKind.Phone);
            c.SetHumanInput(pad);
            c.Teleport(new Vector3(3f, 7.1f, 101f), Quaternion.identity);
            yield return TestKit.Wait(1.5f);
            Vector3 safe = c.Feet;
            c.MoveExternal(new[] { new Vector3(-1.9f, 0.5f, 98.5f), new Vector3(-1.6f, -7.9f, 98.5f), new Vector3(3.9f, -4.8f, 98.6f), new Vector3(5.1f, -3.1f, 98.2f) }[essai], false);
            float start = Time.time;
            while (Time.time - start < 12f && !(c.State == CharacterState.Normal && !c.IsRespawning && c.Feet.y > 5f))
            {
                pad.Move = new Vector2(Mathf.Sin(Time.time * 3f), Mathf.Cos(Time.time * 2f));       // il cherche à sortir
                pad.Jump = Time.frameCount % 20 < 3;
                yield return null;
            }
            Debug.Log($"SECOURS essai {essai} : {Time.time - start:0.0} s, {c.LastFallReason}, revenu en {c.Feet:F1}");
            Assert.Greater(c.Feet.y, 5f, $"toujours au fond : {c.Feet:F1}, au sol {c.Motor.IsGrounded}");
            Assert.Less(Vector3.Distance(c.Feet, safe), 12f, "près de l'endroit où il était, pas au début du monde");
        }

        /// <summary>Plus bas, mais sur le parcours : le secours ne dérange pas un joueur qui a le droit d'être là.</summary>
        [UnityTest]
        public IEnumerator Plus_bas_sur_le_parcours_personne_n_est_deplace()
        {
            yield return Map2(4);
            var c = ChameleonCharacter.All[0];
            c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            yield return TestKit.Wait(1.5f);
            c.MoveExternal(LevelDirector.Current.zones[1].checkpoint.points[0].position + Vector3.up * 0.1f, false);
            yield return TestKit.Wait(1f);
            Vector3 there = c.Feet;
            yield return TestKit.Wait(6f);
            Assert.AreNotEqual("creux", c.LastFallReason);
            Assert.Less(Vector3.Distance(c.Feet, there), 1f, "il est resté où il était");
        }

        /// <summary>Même corps et même physique que CharacterMotor, sans caméra ni coéquipiers.</summary>
        class Walker
        {
            public enum End { Home, Saved, Lost }

            readonly CharacterController cc;
            readonly CharacterStats stats;
            readonly List<Vector3> homes = new List<Vector3>();
            readonly Dictionary<Vector3Int, bool> known = new Dictionary<Vector3Int, bool>();
            readonly NavMeshPath path = new NavMeshPath();
            Vector3 velocity;
            bool grounded;

            public Walker(CharacterStats s)
            {
                stats = s;
                cc = new GameObject("Marcheur") { layer = Layers.Character }.AddComponent<CharacterController>();
                cc.height = 1f; cc.radius = 0.32f; cc.center = new Vector3(0f, 0.5f, 0f);          // mêmes dimensions que ChameleonCharacter.Setup
                cc.stepOffset = ChameleonCharacter.StepHeight; cc.slopeLimit = 45f; cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;
            }

            public void AddHome(Vector3 p) { if (NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas)) homes.Add(hit.position); }

            /// <summary>Sur le chemin : relié à pied à un point de contrôle ou à une sortie de palier.</summary>
            public bool Home(Vector3 p)
            {
                var key = Vector3Int.RoundToInt(p * 3f);
                if (known.TryGetValue(key, out bool home)) return home;
                if (NavMesh.SamplePosition(p, out var hit, 0.5f, NavMesh.AllAreas) && Mathf.Abs(hit.position.y - p.y) < 0.35f)
                    foreach (var h in homes)
                        if (NavMesh.CalculatePath(hit.position, h, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) { home = true; break; }
                return known[key] = home;
            }

            /// <summary>Un joueur peut se tenir là : pas dans un rocher ni dans le cristal d'un éclat.</summary>
            public static bool Fits(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * 0.5f, p + Vector3.up * 0.75f, 0.2f, Layers.SolidMask, QueryTriggerInteraction.Ignore);

            void Put(Vector3 p)
            {
                cc.enabled = false;
                cc.transform.position = p + Vector3.up * 0.03f;
                cc.enabled = true;
                velocity = Vector3.zero;
                grounded = true;
            }

            void Step(Vector3 dir, bool jump)
            {
                Vector3 hv = Vector3.MoveTowards(new Vector3(velocity.x, 0f, velocity.z), dir * stats.walkSpeed, (grounded ? stats.groundAcceleration : stats.airAcceleration) * Dt);
                float vy = velocity.y, vy1, dy;
                bool jumped = jump && grounded;
                if (jumped) vy = stats.JumpVelocity;
                if (grounded && !jumped && vy <= 0f) { vy1 = 0f; dy = -(hv.magnitude * Dt + 0.02f); }
                else { vy1 = vy - stats.Gravity * Dt; dy = (vy + vy1) * 0.5f * Dt; }
                velocity = new Vector3(hv.x, vy1, hv.z);
                if ((cc.Move(hv * Dt + Vector3.up * dy) & CollisionFlags.Above) != 0 && velocity.y > 0f) velocity.y = 0f;
                bool under = Physics.SphereCast(cc.transform.position + Vector3.up * 0.37f, 0.288f, Vector3.down, out _, 0.19f, Layers.SolidMask, QueryTriggerInteraction.Ignore);
                grounded = (cc.isGrounded || under) && velocity.y <= 0.5f;
            }

            /// <summary>Quitte le chemin droit devant. Perdu : arrêté hors du chemin, ni dans l'eau, ni dans le vide, ni sur un appui d'épreuve.</summary>
            public End Leave(Vector3 from, Vector3 dir, bool jump, out Vector3 at)
            {
                Put(from);
                for (int i = 0; i < 90; i++) Step(dir, jump && i == 0);
                return Settle(out at);
            }

            End Settle(out Vector3 at)
            {
                Vector3 before = cc.transform.position;
                for (int i = 0; i < 360; i++)
                {
                    at = cc.transform.position;
                    if (at.y < ChameleonCharacter.KillHeight) return End.Saved;
                    foreach (var w in Registry<WaterVolume>.All) if (w && w.Contains(at)) return End.Saved;
                    if (i % 30 == 29) { if ((at - before).sqrMagnitude < 0.0025f) break; before = at; }
                    Step(Vector3.zero, false);
                }
                at = cc.transform.position;
                if (Physics.SphereCast(at + Vector3.up * 0.4f, 0.25f, Vector3.down, out var hit, 0.6f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                    && (hit.collider.GetComponentInParent<UnsafeGround>() || hit.collider.GetComponentInParent<PlatformCarrier>())) return End.Saved;
                return Home(at) ? End.Home : End.Lost;
            }

            /// <summary>Un joueur qui insiste : il marche et saute dans toutes les directions, et recommence de chaque endroit atteint.</summary>
            public bool CanReturn(Vector3 start)
            {
                var queue = new Queue<Vector3>();
                var been = new HashSet<Vector3Int> { Vector3Int.RoundToInt(start * 1.5f) };
                queue.Enqueue(start);
                while (queue.Count > 0 && been.Count < 60)
                {
                    Vector3 p = queue.Dequeue();
                    for (int k = 0; k < 12; k++)
                        foreach (bool jump in new[] { true, false })
                        {
                            Vector3 dir = Quaternion.Euler(0f, 30f * k, 0f) * Vector3.forward;
                            Put(p);
                            for (int i = 0; i < 100; i++)
                            {
                                Step(dir, jump);
                                if (grounded && i % 6 == 5 && Home(cc.transform.position)) return true;
                            }
                            if (Settle(out var at) != End.Lost) return true;
                            if (been.Add(Vector3Int.RoundToInt(at * 1.5f))) queue.Enqueue(at);
                        }
                }
                return false;
            }

            public string GroundName(Vector3 at) => Physics.SphereCast(at + Vector3.up * 0.5f, 0.25f, Vector3.down, out var hit, 1f, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                ? hit.collider.name : "aucun";
        }
    }
}

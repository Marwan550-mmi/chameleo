using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Map 2, palier 4 : les deux endroits de la montée où un joueur restait bloqué (fente du bas en 14,4 ; 87,9, ancien trou du haut).
    /// Quatre joueurs y passent six fois, au stick et sans sauter. Un retour au point sûr compte comme un échec, pas comme une aide.
    /// </summary>
    public class MonteeTests
    {
        const int Waves = 6;
        const float Near = 0.6f, Limit = 9f, Still = 2f;

        [SetUp] public void SetUp() => TestKit.Setup();

        [UnityTest, Timeout(300000)]
        public IEnumerator On_passe_sans_jamais_rester_bloque([Values("bas", "haut", "haut vers la berge")] string place)
        {
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            LevelDirector.Current.autoTransition = false;
            LevelDirector.Current.JumpToZone(4, true);
            yield return TestKit.Wait(0.5f);
            var all = ChameleonCharacter.All.ToArray();
            foreach (var c in all) c.SetHumanInput(new ProgrammableInputSource(ControllerKind.Phone));
            var route = place == "bas"
                ? new[] { new Vector2(13.6f, 85f), new Vector2(14.4f, 87.9f), new Vector2(15.4f, 91.5f) }
                : place == "haut" ? new[] { new Vector2(11.2f, 96.6f), new Vector2(11.5f, 98.3f), new Vector2(13.2f, 99f) }
                : new[] { new Vector2(11.2f, 96.6f), new Vector2(10.6f, 99.4f), new Vector2(9f, 102f) };      // un téléphone y est resté 72 s dans Chrome

            int passed = 0;
            var stuck = new System.Collections.Generic.List<string>();
            for (int wave = 0; wave < Waves; wave++)
            {
                var step = new int[4];
                var done = new bool[4];
                var last = new Vector3[4];
                var moved = Enumerable.Repeat(Time.time + 0.5f, 4).ToArray();
                for (int i = 0; i < 4; i++)
                {
                    Vector3 from = place == "bas" ? new Vector3(12.5f + 0.2f * wave, 4.5f, 82.6f - 0.9f * i) : new Vector3(14.2f + 0.2f * wave, 6.1f, 94f - 0.9f * i);
                    Assert.IsTrue(NavMesh.SamplePosition(from, out var hit, 2f, NavMesh.AllAreas), $"départ {from}");
                    all[i].Teleport(hit.position + Vector3.up * 0.05f, Quaternion.identity);
                }
                if (GroupCamera.Main) GroupCamera.Main.Snap();
                yield return TestKit.Wait(0.3f);
                float start = Time.time;
                while (Time.time - start < Limit && done.Contains(false))
                {
                    for (int i = 0; i < 4; i++)
                    {
                        var c = all[i];
                        if (c.IsRespawning) { stuck.Add($"passage {wave}/{i} ramené : {c.LastFallReason}"); done[i] = true; }
                        Vector3 to = done[i] ? Vector3.zero : new Vector3(route[step[i]].x - c.Feet.x, 0f, route[step[i]].y - c.Feet.z);
                        if (!done[i] && to.magnitude < Near && ++step[i] == route.Length) { done[i] = true; passed++; }
                        if ((c.Feet - last[i]).magnitude > 0.3f) { last[i] = c.Feet; moved[i] = Time.time; }
                        if (!done[i] && Time.time - moved[i] > Still) { done[i] = true; stuck.Add($"passage {wave}/{i} bloqué en {c.Feet:F1}, étape {step[i]}, contre {Touching(c)}"); }
                        // arrivé : il s'écarte vers la suite du chemin et laisse la place
                        if (done[i]) to = place == "bas" ? new Vector3(16f + 0.5f * (i % 2) - c.Feet.x, 0f, 94f + i - c.Feet.z) : new Vector3(8f - 2f * i - c.Feet.x, 0f, 102.5f - c.Feet.z);
                        ((ProgrammableInputSource)c.HumanInput).Move = to.magnitude < 0.4f ? Vector2.zero : CharacterMotor.WorldToInput(to.normalized);
                    }
                    yield return null;
                }
                for (int i = 0; i < 4; i++) if (!done[i]) stuck.Add($"passage {wave}/{i} trop lent, en {all[i].Feet:F1}, étape {step[i]}");
            }
            Debug.Log($"MONTEE {place} : {passed} passages réussis sur {Waves * 4} ; {string.Join(" ; ", stuck)}");
            Assert.IsEmpty(stuck);
            Assert.AreEqual(Waves * 4, passed);
        }

        static string Touching(ChameleonCharacter c) => string.Join(", ", Physics.OverlapCapsule(c.Feet + Vector3.up * 0.45f, c.Feet + Vector3.up * 0.7f, 0.4f, ~0, QueryTriggerInteraction.Ignore)
            .Where(k => k.GetComponentInParent<ChameleonCharacter>() != c).Select(k => k.name));
    }
}

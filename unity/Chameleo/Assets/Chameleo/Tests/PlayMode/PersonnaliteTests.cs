using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Personnalité des caméléons (refonte de décembre 2026) : le visuel s'exprime au repos, jamais le corps ni le déplacement.</summary>
    public class PersonnaliteTests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        [UnityTest]
        public IEnumerator Au_repos_un_cameleon_se_tourne_vers_un_ami_sans_bouger_son_corps()
        {
            Random.InitState(11);
            TestKit.FlatGround();
            var a = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out _);
            TestKit.Spawn(CharacterId.Calea, new Vector3(4f, 0.1f, 0f), out _);
            yield return TestKit.Wait(0.5f);
            var p = a.GetComponent<Personality>();
            Assert.IsNotNull(p, "chaque caméléon a sa personnalité");
            Assert.AreEqual(Personality.Temper.Bold, p.temper, "Caléo est fougueux");
            Vector3 pos = a.transform.position;
            Quaternion rot = a.transform.rotation;
            yield return TestKit.WaitUntil(() => Mathf.Abs(p.Yaw) > 20f, 10f);
            Assert.Greater(Mathf.Abs(p.Yaw), 20f, "le regard se tourne au repos");
            Assert.Less(Vector3.Distance(Flat(pos), Flat(a.transform.position)), 0.05f, "le corps ne se déplace pas");
            Assert.Less(Quaternion.Angle(rot, a.transform.rotation), 0.5f, "seul le visuel tourne, pas le corps");
        }

        [UnityTest]
        public IEnumerator En_marche_la_personnalite_revient_au_neutre()
        {
            Random.InitState(5);
            TestKit.FlatGround();
            var a = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.1f, 0f), out var input);
            TestKit.Spawn(CharacterId.Caleon, new Vector3(-3f, 0.1f, 1f), out _);
            var p = a.GetComponent<Personality>();
            yield return TestKit.WaitUntil(() => Mathf.Abs(p.Yaw) > 15f || Mathf.Abs(p.Roll) > 5f, 12f);
            input.Move = new Vector2(0f, 1f);
            yield return TestKit.Wait(0.8f);
            Assert.Greater(a.Motor.HorizontalVelocity.magnitude, 0.5f, "le caméléon avance normalement");
            Assert.Less(Mathf.Abs(p.Yaw), 6f, "le regard revient droit devant en marchant");
            Assert.Less(Mathf.Abs(p.Roll), 3f, "la tête se redresse");
            Assert.Less(Mathf.Abs(p.Hop), 0.02f, "pas de sautillement en marchant");
        }

        [UnityTest]
        public IEnumerator Un_palier_franchi_declenche_une_fete_collective()
        {
            TestKit.FlatGround();
            var a = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0f), out _);
            var b = TestKit.Spawn(CharacterId.Caleane, new Vector3(2f, 0.1f, 0f), out _);
            yield return TestKit.Wait(0.4f);
            var pa = a.GetComponent<Personality>();
            var pb = b.GetComponent<Personality>();
            GameEvents.RaisePalierCompleted(1, "Test");
            float hopA = 0f, hopB = 0f;
            for (float t = 0f; t < 2.2f; t += Time.deltaTime)
            {
                hopA = Mathf.Max(hopA, pa.Hop);
                hopB = Mathf.Max(hopB, pb.Hop);
                yield return null;
            }
            Assert.Greater(hopA, 0.1f, "Caléo saute de joie");
            Assert.Greater(hopB, 0.1f, "Caléane aussi, un peu après");
        }
    }
}

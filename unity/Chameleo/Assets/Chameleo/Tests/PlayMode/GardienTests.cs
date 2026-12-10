using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Gardien de pierre : tirs annoncés, dôme de Caléon qui bloque, trajectoires montrées par la Vigilance de Caléa.</summary>
    public class GardienTests
    {
        [SetUp] public void SetUp() { TestKit.Setup(); GuardianShot.ResetCounters(); }
        [TearDown] public void TearDown() => TestKit.Teardown();

        static StoneGuardian Guardian(Vector3 position, bool sendToCheckpoint = false)
        {
            var go = TestKit.Empty("Gardien_Test", position);
            var muzzle = new GameObject("Bouche").transform;
            muzzle.SetParent(go.transform, false);
            muzzle.localPosition = Vector3.up * 2.5f;
            var g = go.AddComponent<StoneGuardian>();
            g.muzzle = muzzle;
            g.watchCenter = Vector3.zero;
            g.watchSize = new Vector3(14f, 6f, 10f);
            g.sendToCheckpoint = sendToCheckpoint;
            return g;
        }

        [UnityTest]
        public IEnumerator Le_gardien_annonce_puis_tire_et_touche_un_cameleon_sans_protection()
        {
            TestKit.FlatGround();
            var g = Guardian(new Vector3(0f, 0f, 11f));
            TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, 0f), out _);
            yield return TestKit.Wait(0.3f);
            Assert.AreNotEqual(StoneGuardian.Phase.Sleeping, g.State, "un caméléon dans la zone réveille le gardien");
            yield return TestKit.WaitUntil(() => g.State == StoneGuardian.Phase.Charging, 4f);
            Assert.AreEqual(StoneGuardian.Phase.Charging, g.State, "la salve est d'abord chargée (annonce)");
            Assert.AreEqual(0, GuardianShot.Launched, "rien n'est tiré pendant la charge");
            Assert.IsTrue(g.GetComponentsInChildren<Transform>(true).Any(t => t.name == "Impact_Prevu" && t.gameObject.activeSelf), "repères d'impact visibles pendant la charge");
            yield return TestKit.WaitUntil(() => GuardianShot.OnCharacter > 0, 5f);
            Assert.That(GuardianShot.Launched, Is.GreaterThanOrEqualTo(2), "salve de deux graines");
            Assert.That(GuardianShot.OnCharacter, Is.GreaterThan(0), "sans dôme, la graine touche Caléo");
        }

        [UnityTest]
        public IEnumerator Le_dome_de_Caleon_bloque_les_graines_et_protege_toute_l_equipe()
        {
            TestKit.FlatGround();
            Guardian(new Vector3(0f, 0f, 11f));
            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.05f, 0f), out var input);
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(1.2f, 0.05f, 0f), out _);
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(-1.2f, 0.05f, 0.5f), out _);
            yield return TestKit.Wait(0.3f);
            yield return TestKit.Press(b => input.Power = b);
            Assert.IsTrue(caleon.IsShielded && caleo.IsShielded && calea.IsShielded);
            yield return TestKit.WaitUntil(() => GuardianShot.OnShield >= 2, 5f);
            Assert.That(GuardianShot.OnShield, Is.GreaterThanOrEqualTo(2), "les deux graines s'écrasent sur le dôme");
            Assert.AreEqual(0, GuardianShot.OnCharacter, "personne n'est touché sous le dôme");
            var pool = ((ShieldPower)caleon.Power).Pool;
            Assert.IsNotNull(pool, "le dôme tient encore après une salve");
            Assert.That(pool.Integrity, Is.EqualTo(0.5f).Within(0.01f), "deux coups sur quatre encaissés : le dôme se fissure");
            Assert.IsNotNull(Object.FindAnyObjectByType<TeamShieldDome>(), "dôme visible");
        }

        [UnityTest]
        public IEnumerator La_vigilance_de_Calea_montre_les_trajectoires_avant_la_charge()
        {
            TestKit.FlatGround();
            var g = Guardian(new Vector3(0f, 0f, 6f));
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.05f, 0f), out var input);
            yield return TestKit.Wait(0.2f);
            Assert.AreEqual(StoneGuardian.Phase.Waiting, g.State);
            bool ArcShown() => g.GetComponentsInChildren<LineRenderer>(true).Any(l => l.name == "Trajectoire_Prevue" && l.enabled);
            Assert.IsFalse(ArcShown(), "sans Vigilance, pas de trajectoire pendant l'attente");
            yield return TestKit.Press(b => input.Power = b);
            Assert.IsTrue(g.IsAnticipated, "Caléa repère le gardien");
            yield return null;
            if (g.State == StoneGuardian.Phase.Waiting) Assert.IsTrue(ArcShown(), "trajectoires bleues visibles dès l'attente");
            yield return TestKit.WaitUntil(() => g.State == StoneGuardian.Phase.Charging, 4f);
            Assert.IsTrue(ArcShown(), "trajectoires visibles pendant la charge");
            Assert.IsTrue(g.Threatens(calea.Feet, 2f), "le gardien menace la position de Caléa (lu par les bots)");
        }
    }
}

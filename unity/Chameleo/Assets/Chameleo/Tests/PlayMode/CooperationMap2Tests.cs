using System.Collections;
using System.Linq;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Mécanismes coopératifs de la map 2 (refonte de décembre 2026) : pont englouti, rideau de cascade, anneau voilé, lotus.</summary>
    public class CooperationMap2Tests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        [UnityTest]
        public IEnumerator Pont_englouti_revele_par_Caleane_puis_remonte_par_deux_cameleons()
        {
            TestKit.FlatGround();
            var deck = TestKit.Ground(new Vector3(0f, 0.1f, 12f), new Vector3(3f, 0.2f, 6f));
            var go = TestKit.Empty("Pont_Englouti", new Vector3(0f, 0f, 6f));
            go.SetActive(false);
            var sunken = go.AddComponent<SunkenBridge>();
            sunken.bridge = deck.transform;
            sunken.flowers = new[] { -3f, 3f }.Select(x => TestKit.Empty("Fleur" + x, new Vector3(x, 0.02f, 0f)).AddComponent<PressureFlower>()).ToArray();
            go.SetActive(true);
            var caleane = TestKit.Spawn(CharacterId.Caleane, new Vector3(0f, 0.05f, 0f), out var input);
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, -4f), out _);
            yield return TestKit.Wait(0.4f);
            var solid = deck.GetComponent<Collider>();
            Assert.IsFalse(solid.enabled, "sous l'eau, le pont ne porte personne");
            Assert.IsFalse(sunken.flowers[0].gameObject.activeSelf, "les fleurs dorment");

            yield return TestKit.Press(b => input.Power = b);
            Assert.IsTrue(sunken.Found, "le prisme de Caléane montre le pont");
            Assert.IsTrue(sunken.flowers.All(f => f.gameObject.activeSelf), "les deux fleurs éclosent");

            caleane.Teleport(new Vector3(-3f, 0.05f, 0f), Quaternion.identity);
            yield return TestKit.Wait(0.6f);
            Assert.AreEqual(1, sunken.Held);
            Assert.IsFalse(sunken.Raised || solid.enabled, "un seul caméléon ne suffit pas");
            caleo.Teleport(new Vector3(3f, 0.05f, 0f), Quaternion.identity);
            yield return TestKit.WaitUntil(() => sunken.Raised, 4f);
            Assert.IsTrue(sunken.Raised && solid.enabled, "à deux, le pont remonte");
            caleo.Teleport(new Vector3(0f, 0.05f, -4f), Quaternion.identity);
            yield return TestKit.Wait(0.5f);
            Assert.IsTrue(solid.enabled, "il reste en place une fois les fleurs quittées");
        }

        [UnityTest]
        public IEnumerator Rideau_de_cascade_repousse_sans_dome_et_s_ouvre_sous_celui_de_Caleon()
        {
            TestKit.FlatGround();
            var curtain = TestKit.Empty("Rideau", new Vector3(0f, 1.75f, 0f)).AddComponent<SprayCurtain>();
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.05f, -3f), out var walk);
            yield return TestKit.Wait(0.3f);
            walk.Move = Vector2.up;
            yield return TestKit.Wait(3f);
            Assert.IsFalse(curtain.HasPassed(caleo), $"sans dôme, l'eau repousse ({caleo.Feet})");
            Assert.That(curtain.Pushes, Is.GreaterThan(0));
            walk.Move = Vector2.zero;

            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(0.8f, 0.05f, -1.9f), out var guard);
            yield return TestKit.Wait(0.3f);
            yield return TestKit.Press(b => guard.Power = b);
            Assert.IsTrue(curtain.IsOpen, "le dôme écarte la cascade");
            walk.Move = Vector2.up;
            yield return TestKit.WaitUntil(() => curtain.HasPassed(caleo), 3f);
            Assert.IsTrue(curtain.HasPassed(caleo), $"sous le dôme, on passe ({caleo.Feet})");
            Assert.IsTrue(curtain.EverOpened);
        }

        [UnityTest]
        public IEnumerator Anneau_voile_inaccessible_a_la_langue_avant_la_revelation()
        {
            TestKit.FlatGround();
            var plate = TestKit.Empty("Plaque", Vector3.zero).AddComponent<PressurePlate>();
            plate.requireSpecific = true;
            plate.requiredCharacter = CharacterId.Caleon;
            var go = TestKit.Empty("Tyrolienne", Vector3.zero);
            var station = go.AddComponent<ZiplineStation>();
            station.plate = plate;
            station.ring = TestKit.Empty("Anneau", new Vector3(0f, 1.4f, 5f)).transform;
            station.arrival = TestKit.Empty("Arrivee", new Vector3(0f, 0.05f, 7f)).transform;
            var veilGo = TestKit.Empty("Voile", station.ring.position);
            veilGo.SetActive(false);
            var veil = veilGo.AddComponent<VeiledRing>();
            veil.station = station;
            veilGo.SetActive(true);
            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.05f, 0f), out _);
            TestKit.Spawn(CharacterId.Caleane, new Vector3(1.5f, 0.05f, 0f), out var input);
            yield return TestKit.Wait(0.4f);
            Assert.IsTrue(plate.IsPressed, "Caléon tient la plaque");
            Assert.IsFalse(station.RingActive, "l'anneau est caché");
            Assert.IsFalse(station.CanBeTargetedBy(caleon), "sa langue ne le trouve pas");
            yield return TestKit.Press(b => input.Power = b);
            Assert.IsFalse(veil.Veiled, "le prisme dissipe les embruns");
            Assert.IsTrue(station.RingActive && station.CanBeTargetedBy(caleon), "Caléon peut lancer sa langue");
        }

        /// <summary>Caléon seul peut tendre la ligne : s'il traversait avant un autre joueur, l'équipe restait coupée en deux.</summary>
        [UnityTest]
        public IEnumerator Caleon_ne_traverse_pas_tant_qu_un_joueur_attend_sur_la_rive()
        {
            TestKit.FlatGround();
            var go = TestKit.Empty("Palier5", Vector3.zero);
            var zone = go.AddComponent<Palier5Tyrolienne>();
            zone.exitLine = TestKit.Empty("Sortie", new Vector3(0f, 0f, 4f)).transform;
            var plate = TestKit.Empty("Plaque", Vector3.zero).AddComponent<PressurePlate>();
            plate.requireSpecific = true;
            plate.requiredCharacter = CharacterId.Caleon;
            var station = go.AddComponent<ZiplineStation>();
            zone.station = station;
            station.plate = plate;
            station.ring = TestKit.Empty("Anneau", new Vector3(0f, 1.4f, 5f)).transform;
            station.arrival = TestKit.Empty("Arrivee", new Vector3(0f, 0.05f, 7f)).transform;
            var caleon = TestKit.Spawn(CharacterId.Caleon, new Vector3(0f, 0.05f, 0f), out var input);
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(-3f, 0.05f, -2f), out _);
            yield return TestKit.Wait(0.4f);
            Assert.IsTrue(caleon.Tongue.FireAt(station), "langue vers l'anneau");
            yield return TestKit.WaitUntil(() => station.LineReady, 2f);
            yield return TestKit.Press(b => input.Tongue = b);
            yield return TestKit.Wait(1.5f);
            Assert.Less(caleon.Feet.z, 1f, "Caléa attend encore : il lâche la ligne et reste sur sa plaque");
            Assert.IsNull(station.Holder, "la ligne est relâchée");
            Assert.IsTrue(caleon.Tongue.FireAt(station), "il peut la retendre");
            yield return TestKit.WaitUntil(() => station.LineReady, 2f);
            calea.Teleport(new Vector3(0f, 0.05f, 6.5f), Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            yield return TestKit.Press(b => input.Tongue = b);
            yield return TestKit.WaitUntil(() => caleon.Feet.z > 4.5f && caleon.State == CharacterState.Normal, 4f);
            Assert.Greater(caleon.Feet.z, 4.5f, "tout le monde est passé : il traverse");
        }

        [UnityTest]
        public IEnumerator Lotus_attend_les_quatre_pouvoirs_dans_l_ordre()
        {
            TestKit.FlatGround();
            var zone = TestKit.Empty("Palier6", Vector3.zero).AddComponent<Palier6NenupharCirculaire>();
            zone.pond = TestKit.Empty("Eau", new Vector3(0f, -20f, 0f)).AddComponent<WaterVolume>();
            zone.padA = Leaf("A", new Vector3(-5f, 0.1f, 0f), 1f);
            zone.center = Leaf("Lotus", new Vector3(0f, 0.1f, 0f), 2.5f);
            zone.padB = Leaf("B", new Vector3(5f, 0.1f, 0f), 1f);
            zone.nearStand = TestKit.Empty("Depart", new Vector3(-8f, 0f, 0f)).transform;
            zone.farStand = TestKit.Empty("Arrivee", new Vector3(8f, 0f, 0f)).transform;
            zone.centerRadius = 2.4f;
            zone.heart = TestKit.Empty("Coeur", zone.center.position).AddComponent<LotusHeart>();
            zone.powerSteps = new[] { CharacterId.Caleo, CharacterId.Calea, CharacterId.Caleon, CharacterId.Caleane };
            var inputs = new ProgrammableInputSource[4];
            for (int i = 0; i < 4; i++)
                TestKit.Spawn(zone.powerSteps[i], Quaternion.Euler(0f, 90f * i, 0f) * Vector3.forward * 1.2f + Vector3.up * 0.4f, out inputs[i]);
            yield return TestKit.Wait(0.5f);
            zone.Begin();
            yield return TestKit.WaitUntil(() => zone.heart.Wanted != null, 2f);
            Assert.AreEqual(CharacterId.Caleo, zone.heart.Wanted, "le lotus appelle Caléo d'abord");
            yield return TestKit.Press(b => inputs[2].Power = b);
            Assert.AreEqual(0, zone.RelayDone, "Caléon trop tôt : rien");
            foreach (int i in new[] { 0, 1 })
            {
                yield return TestKit.Press(b => inputs[i].Power = b);
                Assert.AreEqual(i + 1, zone.RelayDone, $"pouvoir {i + 1} donné");
            }
            Assert.IsFalse(zone.ExitOpen, "deux pouvoirs ne suffisent pas");
            yield return TestKit.Wait(14.5f);                                       // recharge du dôme lancé trop tôt
            foreach (int i in new[] { 2, 3 })
            {
                yield return TestKit.Press(b => inputs[i].Power = b);
                Assert.AreEqual(i + 1, zone.RelayDone, $"pouvoir {i + 1} donné");
            }
            yield return TestKit.WaitUntil(() => zone.ExitOpen, 2f);
            Assert.IsTrue(zone.ExitOpen, "le nénuphar de sortie remonte");
        }

        static Transform Leaf(string name, Vector3 position, float radius)
        {
            var p = TestKit.Empty("Nenuphar_" + name, position);
            p.layer = Layers.Gameplay;
            p.AddComponent<BoxCollider>().size = new Vector3(radius * 1.8f, 0.14f, radius * 1.8f);
            return p.transform;
        }
    }
}

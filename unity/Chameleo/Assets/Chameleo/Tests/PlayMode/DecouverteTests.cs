using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Éclats de couleur (décembre 2026) : libre, dans une gangue que seule la Force de Caléo brise, sous un bouton de fleur
    /// qui ne s'ouvre qu'à deux sur les fleurs-plaques ; et retenus d'une partie à l'autre.</summary>
    public class DecouverteTests
    {
        [SetUp]
        public void SetUp()
        {
            TestKit.Setup();
            PlayerPrefs.DeleteKey("chameleo.eclats." + SceneManager.GetActiveScene().name);
        }

        [TearDown]
        public void TearDown()
        {
            PlayerPrefs.DeleteKey("chameleo.eclats." + SceneManager.GetActiveScene().name);
            TestKit.Teardown();
        }

        static ColorShard Shard(Vector3 at, ColorShard.Seal seal, int slot, params Vector3[] flowers)
        {
            var go = TestKit.Empty("Eclat_Test_" + slot, at);
            var shard = go.AddComponent<ColorShard>();
            shard.seal = seal;
            shard.slot = slot;
            if (flowers.Length > 0)
            {
                shard.flowers = new PressureFlower[flowers.Length];
                for (int i = 0; i < flowers.Length; i++)
                {
                    var f = TestKit.Empty("Fleur_Test_" + i, flowers[i]);
                    f.transform.SetParent(go.transform, true);
                    shard.flowers[i] = f.AddComponent<PressureFlower>();
                }
            }
            return shard;
        }

        [UnityTest]
        public IEnumerator Un_eclat_libre_se_ramasse_et_reste_compte()
        {
            TestKit.FlatGround();
            var shard = Shard(new Vector3(0f, 0f, 4f), ColorShard.Seal.None, 0);
            var c = TestKit.Spawn(CharacterId.Calea, new Vector3(0f, 0.1f, 0f), out _);
            int reported = -1;
            ColorShard.Collected += (s, n) => { if (s == shard) reported = n; };
            yield return TestKit.Wait(0.3f);
            Assert.AreEqual(0, ColorShard.FoundHere);
            c.Teleport(new Vector3(0f, 0.1f, 4f), Quaternion.identity);
            yield return TestKit.WaitUntil(() => shard.IsTaken, 2f);
            Assert.IsTrue(shard.IsTaken, "ramassé en passant dessus");
            Assert.AreEqual(1, reported, "annoncé : 1 éclat trouvé");
            Assert.AreEqual(1, ColorShard.FoundHere, "retenu d'une partie à l'autre");
        }

        [UnityTest]
        public IEnumerator Seule_la_Force_de_Caleo_brise_la_gangue()
        {
            TestKit.FlatGround();
            var shard = Shard(new Vector3(0f, 0f, 2f), ColorShard.Seal.Stone, 1);
            var calea = TestKit.Spawn(CharacterId.Calea, new Vector3(-2f, 0.1f, 2f), out _);
            yield return TestKit.Wait(0.3f);
            Assert.IsTrue(shard.IsSealed, "pris dans sa gangue");
            calea.Teleport(new Vector3(0f, 0.1f, 1.4f), Quaternion.identity);
            yield return TestKit.Wait(0.5f);
            Assert.IsFalse(shard.IsTaken, "on ne l'attrape pas à travers la roche");
            Assert.IsFalse(shard.stone.ApplyForce(calea, Vector3.forward), "Caléa ne brise pas la gangue");
            var caleo = TestKit.Spawn(CharacterId.Caleo, new Vector3(0f, 0.1f, 0.6f), out _);
            yield return TestKit.Wait(0.3f);
            caleo.FaceTowards(shard.transform.position);
            Assert.IsTrue(caleo.Power.TryActivate(), "la Force de Caléo agit sur la gangue");
            yield return TestKit.Wait(0.3f);
            Assert.IsFalse(shard.IsSealed, "gangue brisée");
            calea.Teleport(new Vector3(0f, 0.1f, 2f), Quaternion.identity);
            yield return TestKit.WaitUntil(() => shard.IsTaken, 2f);
            Assert.IsTrue(shard.IsTaken, "l'éclat se ramasse une fois libéré");
        }

        [UnityTest]
        public IEnumerator Les_fleurs_jumelles_s_ouvrent_seulement_a_deux()
        {
            TestKit.FlatGround();
            var shard = Shard(new Vector3(0f, 0f, 6f), ColorShard.Seal.TwinFlowers, 2, new Vector3(-2f, 0f, 6f), new Vector3(2f, 0f, 6f));
            var a = TestKit.Spawn(CharacterId.Caleon, new Vector3(-2f, 0.1f, 0f), out _);
            var b = TestKit.Spawn(CharacterId.Caleane, new Vector3(2f, 0.1f, 0f), out _);
            yield return TestKit.Wait(0.3f);
            a.Teleport(new Vector3(-2f, 0.1f, 6f), Quaternion.identity);
            yield return TestKit.Wait(0.6f);
            Assert.IsTrue(shard.flowers[0].IsPressed, "première fleur tenue");
            Assert.IsFalse(shard.IsRevealed, "seul : le bouton reste fermé");
            b.Teleport(new Vector3(2f, 0.1f, 6f), Quaternion.identity);
            yield return TestKit.WaitUntil(() => shard.IsRevealed, 2f);
            Assert.IsTrue(shard.IsRevealed, "à deux : le bouton s'ouvre");
            a.Teleport(new Vector3(0f, 0.1f, 6f), Quaternion.identity);
            yield return TestKit.WaitUntil(() => shard.IsTaken, 2f);
            Assert.IsTrue(shard.IsTaken, "l'éclat se ramasse");
        }
    }
}

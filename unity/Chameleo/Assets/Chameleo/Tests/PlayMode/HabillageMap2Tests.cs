using System.Collections;
using System.Linq;
using Chameleo.Level02;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>Habillage de la map 2 : soleil des prés et Source dégagée. Une reconstruction de la map l'efface ; ce test le dit (relancer SoleilPresBuilder.Poser).</summary>
    public class HabillageMap2Tests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            TestKit.Teardown();                                                   // et la map quitte la mémoire : ses berges gêneraient les tests suivants
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        [UnityTest, Timeout(60000)]
        public IEnumerator Soleil_sans_collision_loin_des_serpents_et_source_degagee()
        {
            SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var root = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Soleil_Des_Pres");
            Assert.IsNotNull(root, "Soleil_Des_Pres absent : relancer SoleilPresBuilder.Poser");
            Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), "le soleil ne doit rien bloquer");

            var snakes = Object.FindObjectsByType<SnakeSentinel>(FindObjectsSortMode.None);
            Assert.IsNotEmpty(snakes);
            var pools = root.GetComponentsInChildren<MeshRenderer>().Where(r => r.sharedMaterial.name == "M_Soleil_Pre").ToArray();
            Assert.IsNotEmpty(pools, "taches de soleil");
            foreach (var p in pools)
            {
                var mesh = p.GetComponent<MeshFilter>().sharedMesh;
                foreach (var s in snakes)
                    Assert.IsFalse(mesh.vertices.Any(v => (p.transform.TransformPoint(v) - s.transform.position).magnitude < s.viewDistance), $"tache dorée dans le champ de {s.name} : on la prendrait pour son cône de vue");
            }

            var columns = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.sharedMaterials.Any(m => m && m.name == "M_Rayon_Lumiere") && r.bounds.center.z > 225f).ToArray();
            Assert.IsEmpty(columns.Where(r => r.enabled).Select(r => r.name), "les colonnes de la Source cachaient l'équipe");
            Assert.IsTrue(root.GetComponentsInChildren<MeshRenderer>().Any(r => r.sharedMaterial.name == "M_Rai_Source"), "le rai doux de la Source");
        }

        /// <summary>Tombé au dernier rocher du fleuve : on reprend sur un rocher proche, pas à la rive sud, seul et loin des autres.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Tombe_au_dernier_rocher_on_reprend_sur_les_rochers()
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("Niveau02_ChutesEmeraude");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var level = LevelDirector.Current;
            level.autoTransition = false;
            var zone = Object.FindFirstObjectByType<Palier7Poissons>();
            level.JumpToZone(System.Array.IndexOf(level.zones, zone), true);
            yield return TestKit.Wait(0.3f);
            var caleo = ChameleonCharacter.Find(CharacterId.Caleo);
            caleo.SetHumanInput(new ProgrammableInputSource());
            caleo.Teleport(zone.rocks[7].Top + Vector3.up * 0.05f, Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            caleo.FallAndRespawn("eau", 0.2f);
            yield return TestKit.Wait(0.5f);
            Assert.Greater(caleo.Feet.z, zone.rocks[3].Top.z, "repris trop loin en arrière");
            Assert.Less(caleo.Feet.z, zone.rocks[7].Top.z, "une chute ne fait pas avancer");

            caleo.Teleport(zone.southTakeoff.position - Vector3.forward * 2f, Quaternion.identity);
            yield return TestKit.Wait(0.3f);
            caleo.FallAndRespawn("eau", 0.2f);
            yield return TestKit.Wait(0.5f);
            Assert.Less(caleo.Feet.z, zone.southTakeoff.position.z + 0.5f, "tombé depuis la rive : on reprend à la rive");
        }
    }
}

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
        [TearDown] public void TearDown() => TestKit.Teardown();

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
    }
}

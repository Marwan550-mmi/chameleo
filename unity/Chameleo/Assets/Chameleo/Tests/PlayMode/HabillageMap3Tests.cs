using System.Collections;
using System.Linq;
using Chameleo.Level03;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Habillage de la map 3 : lumière et détail posés au sol. Une reconstruction de la map l'efface ; ce test le dit (relancer
    /// LumierePoseeBuilder.Habiller). Rien de cet habillage ne doit gêner la marche, et le sentier reste éteint tant que Caléa ne l'éveille pas.
    /// </summary>
    public class HabillageMap3Tests
    {
        [SetUp] public void SetUp() => TestKit.Setup();
        [TearDown] public void TearDown() => TestKit.Teardown();

        [UnityTest, Timeout(60000)]
        public IEnumerator Sol_habille_sans_collision_et_sentier_eteint_puis_eclaire()
        {
            SceneManager.LoadScene("Niveau03_GrottesLumiere");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var roots = SceneManager.GetActiveScene().GetRootGameObjects();
            foreach (var name in new[] { "Lumiere_Posee", "Semis_Detail" })
            {
                var root = roots.FirstOrDefault(g => g.name == name);
                Assert.IsNotNull(root, name + " absent : relancer LumierePoseeBuilder.Habiller");
                Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), name + " ne doit rien bloquer");
                foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Assert.IsNotNull(r.GetComponent<MeshFilter>().sharedMesh, r.name + " sans géométrie");
                    Assert.IsTrue(r.sharedMaterials.All(m => m), r.name + " sans matière");
                }
            }
            var path = Object.FindFirstObjectByType<SentierObscur>();
            Assert.IsNotEmpty(path.pathGlow);
            Assert.IsTrue(path.pathGlow.All(r => r && !r.enabled), "le sentier doit dormir au départ");
            LevelDirector.Current.autoTransition = false;
            LevelDirector.Current.JumpToZone(System.Array.IndexOf(LevelDirector.Current.zones, path), true);
            yield return TestKit.Wait(0.3f);
            path.Awaken(0f, ChameleonCharacter.All[0]);
            yield return TestKit.Wait(1f);
            Assert.IsTrue(path.pathGlow.All(r => r.enabled), "le pouvoir de Caléa éclaire le sentier");
        }
    }
}

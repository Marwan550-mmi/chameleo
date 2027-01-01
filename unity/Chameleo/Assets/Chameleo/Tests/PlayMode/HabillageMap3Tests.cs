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

        /// <summary>Grands cristaux, rais et lumière des parois (MiseEnSceneBuilder) : hors du passage, et le sentier du palier 4 reste dans l'ombre.</summary>
        [UnityTest, Timeout(60000)]
        public IEnumerator Mise_en_scene_hors_du_passage_et_sentier_dans_l_ombre()
        {
            SceneManager.LoadScene("Niveau03_GrottesLumiere");
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 20f);
            var root = SceneManager.GetActiveScene().GetRootGameObjects().FirstOrDefault(g => g.name == "Mise_En_Scene");
            Assert.IsNotNull(root, "Mise_En_Scene absente : relancer MiseEnSceneBuilder.Poser");
            Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), "la mise en scène ne doit rien bloquer");
            foreach (var crystal in root.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("Formation") || f.name.StartsWith("Socle")))
                foreach (var v in crystal.sharedMesh.vertices)
                    Assert.IsFalse(UnityEngine.AI.NavMesh.SamplePosition(v, out var hit, 0.6f, UnityEngine.AI.NavMesh.AllAreas), $"{crystal.name} déborde sur le passage en {v}");
            var nest = root.GetComponentsInChildren<MeshFilter>().Where(f => f.name.StartsWith("Nid_") || f.name.StartsWith("Fougeres")).ToArray();
            Assert.AreEqual(4, nest.Length, "nid (feuilles, brindilles, perles) et fougères du palier 5");
            foreach (var part in nest) Assert.Greater(part.sharedMesh.vertices.Min(v => Mathf.Abs(v.x)), 4f, part.name + " trop près du passage");
            var lit = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.name.StartsWith(OcclusionFader.WallLight)).ToArray();
            Assert.Greater(lit.Length, 100, "parois éclairées");
            Assert.IsFalse(lit.Any(r => r.transform.parent.name.Contains("Sentier")), "le sentier obscur ne doit pas être éclairé");
        }
    }
}

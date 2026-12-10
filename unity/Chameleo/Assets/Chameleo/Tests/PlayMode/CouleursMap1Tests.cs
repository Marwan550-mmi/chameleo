using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Chameleo.Tests
{
    /// <summary>
    /// Couleurs de la map 1 pendant une vraie partie (bots) : une carte de reflets saturée avait teinté toute la forêt en orangé
    /// (moyenne de l'image rouge 223 / vert 160). La forêt doit rester dominée par le vert.
    /// </summary>
    public class CouleursMap1Tests
    {
        const int Width = 640, Height = 360;

        [UnityTest, Timeout(300000)]
        public IEnumerator Map1_les_couleurs_restent_naturelles_en_jeu()
        {
            TestKit.Setup();
            SceneManager.LoadScene(MapCatalog.Maps[0].scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && GroupCamera.Main, 30f);
            foreach (float wait in new[] { 2f, 6f })
            {
                yield return TestKit.Wait(wait);
                var mean = MeanColor(GroupCamera.Main.View);
                Debug.Log($"COULEURS_MAP1 moyenne rouge {mean.x:0} vert {mean.y:0} bleu {mean.z:0}");
                Assert.Greater(mean.y, mean.x, $"la forêt reste verte (rouge {mean.x:0}, vert {mean.y:0}) : pas de teinte orangée");
                Assert.Less(mean.x, 190f, "pas de dominante rouge saturée");
            }
        }

        /// <summary>Couleur moyenne (0–255) de l'image de la caméra.</summary>
        static Vector3 MeanColor(Camera cam)
        {
            var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = previous;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            RenderTexture.active = active;
            var pixels = tex.GetPixels32();
            long r = 0, g = 0, b = 0;
            foreach (var p in pixels) { r += p.r; g += p.g; b += p.b; }
            Object.Destroy(tex);
            rt.Release();
            return new Vector3(r, g, b) / pixels.Length;
        }
    }
}

using System.Collections;
using System.IO;
using System.Linq;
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

        /// <summary>La map est déchargée en partant : ses caméléons et son décor faussaient le test suivant (la vigilance devant le gardien).</summary>
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (GameSession.Instance) Object.Destroy(GameSession.Instance.gameObject);
            var empty = SceneManager.CreateScene("Vide_" + Time.frameCount);
            SceneManager.SetActiveScene(empty);
            for (int i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var s = SceneManager.GetSceneAt(i);
                if (s != empty && s.isLoaded && !s.name.StartsWith("InitTestScene")) yield return SceneManager.UnloadSceneAsync(s);
            }
        }

        /// <summary>Pas de serpent dans la map 1 (ils commencent aux Chutes d'émeraude), même après une réapparition ou un rechargement.</summary>
        [UnityTest, Timeout(120000)]
        public IEnumerator Map1_aucun_serpent_meme_apres_rechargement()
        {
            TestKit.Setup();
            for (int pass = 0; pass < 2; pass++)
            {
                SceneManager.LoadScene(MapCatalog.Maps[0].scene);
                yield return null;
                yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 30f);
                ChameleonCharacter.All[0].FallAndRespawn("essai", 0.2f);
                yield return TestKit.Wait(2f);
                Assert.IsEmpty(Object.FindObjectsByType<Level02.SnakeSentinel>(FindObjectsInactive.Include, FindObjectsSortMode.None), "aucun serpent dans la map 1");
                Assert.AreEqual(3, ColorShard.All.Count(), "les éclats restent à trouver");
            }
        }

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

        /// <summary>
        /// Petits ruisseaux colorés (un par couleur de la famille) : présents, sans collision, eau lumineuse prise en charge, posée sur le
        /// plateau, cascade jusqu'à la rivière. Captures en vue de jeu et vue de la cascade (Logs/Ruisseaux) pour les regarder.
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Map1_ruisseaux_colores_sources_et_cascades()
        {
            TestKit.Setup();
            SceneManager.LoadScene(MapCatalog.Maps[0].scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4 && GroupCamera.Main, 30f);
            yield return TestKit.Wait(1f);
            var root = GameObject.Find("Ruisseaux_Colores");
            Assert.IsNotNull(root, "les ruisseaux colorés sont dans la scène");
            Assert.IsEmpty(root.GetComponentsInChildren<Collider>(true), "décor seul : aucune collision");
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            var cam = GroupCamera.Main.View;
            foreach (var color in new[] { "Bleu", "Orange", "Vert", "Violet" })
            {
                var water = renderers.FirstOrDefault(r => r.name == "RUI_Eau_" + color);
                var fall = renderers.FirstOrDefault(r => r.name == "RUI_Cascade_" + color);
                Assert.IsNotNull(water, $"ruisseau {color}");
                Assert.IsNotNull(fall, $"cascade {color}");
                var shader = water.sharedMaterial.shader;
                Assert.AreEqual("Chameleo/Ruisseau", shader.name, $"eau lumineuse du ruisseau {color}");
                Assert.IsTrue(shader.isSupported, "shader de l'eau pris en charge");
                Assert.Less(Mathf.Abs(water.bounds.center.y), 0.6f, $"le ruisseau {color} repose sur le plateau");
                Assert.Less(fall.bounds.min.y, -5f, $"la cascade {color} descend jusqu'à la rivière");
                Debug.Log($"RUISSEAU {color} eau={water.bounds.center} taille={water.bounds.size} cascade_bas={fall.bounds.min.y:0.0}");
                Vector3 c = water.bounds.center;
                yield return Shot(cam, c + new Vector3(0f, 10.5f, -8.6f), c, $"jeu_{color}");
                Vector3 fc = fall.bounds.center, away = fc - c;
                away.y = 0f;
                away.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, away);
                yield return Shot(cam, fc + away * 7f + side * 4f + Vector3.up * 1.5f, fc, $"cascade_{color}");
            }
        }

        /// <summary>
        /// Diagnostic des collisions : décors d'apparence solide (rochers, troncs, colonnes, souches, socles…) posés sur une zone
        /// praticable (NavMesh à moins d'un mètre) sans collision qui les occupe — un caméléon peut y entrer. Écrit
        /// Logs/Collisions_map1.txt (nom, parent, centre, taille).
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Diag_Map1_decors_solides_sans_collision()
        {
            TestKit.Setup();
            SceneManager.LoadScene(MapCatalog.Maps[0].scene);
            yield return null;
            yield return TestKit.WaitUntil(() => LevelDirector.Current && ChameleonCharacter.All.Count == 4, 30f);
            string[] solid = { "roch", "rock", "pierre", "stone", "colonne", "column", "tronc", "trunk", "souche", "stump", "arbre", "tree",
                               "socle", "mur", "wall", "rondin", "log", "boulder", "caillou", "menhir", "pilier", "pillar", "statue", "caisse", "crate" };
            var lines = new System.Collections.Generic.List<string>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                string n = r.name.ToLowerInvariant();
                if (!solid.Any(k => n.Contains(k)) || n.Contains("feuill") || n.Contains("leaf") || n.Contains("canopy") || n.Contains("cime")) continue;
                var b = r.bounds;
                if (b.size.y < 0.45f || b.size.x > 8f || b.size.z > 8f) continue;
                var core = new Bounds(b.center, new Vector3(b.size.x * 0.5f, b.size.y * 0.6f, b.size.z * 0.5f));
                if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(b.center.x, b.min.y, b.center.z), out _, 1.0f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                bool blocked = Physics.OverlapBox(core.center, core.extents, Quaternion.identity, Layers.SolidMask, QueryTriggerInteraction.Ignore)
                    .Any(c => c && !c.GetComponentInParent<ChameleonCharacter>());
                if (blocked) continue;
                lines.Add($"{r.name}\t{(r.transform.parent ? r.transform.parent.name : "")}\t{b.center:F1}\t{b.size:F1}");
            }
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Collisions_map1.txt"));
            File.WriteAllLines(path, lines);
            Debug.Log($"COLLISIONS_MAP1 {lines.Count} décors solides sans collision sur une zone praticable → {path}");
        }

        /// <summary>Rendu de la caméra de jeu depuis un autre point de vue, enregistré dans Logs/Ruisseaux.</summary>
        static IEnumerator Shot(Camera cam, Vector3 from, Vector3 at, string name)
        {
            const int w = 960, h = 540;
            yield return null;                      // rendu à la demande dans une texture : pas d'attente de fin d'image (bloquée en mode batch)
            var t = cam.transform;
            Vector3 pos = t.position;
            Quaternion rot = t.rotation;
            t.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            var previous = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = previous;
            t.SetPositionAndRotation(pos, rot);
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            RenderTexture.active = active;
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Logs/Ruisseaux"));
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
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

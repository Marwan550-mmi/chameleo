using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Maps 1 à 3 : chaque combinaison shader + mots-clés de la scène (objets encore cachés et décor estompé compris) est dessinée une fois au
    /// chargement, sur un carré plus petit qu'un pixel. Sinon le navigateur la compile à sa première apparition et l'image se fige 0,1 s
    /// (mesuré dans Chrome le 31/12/2026 : map 3, entrée du nid de la Lucioche).
    /// </summary>
    public class ShaderWarmup : MonoBehaviour
    {
        const int Frames = 3;
        const string Lit = "Universal Render Pipeline/Lit";
        const float Size = 0.0002f;
        static readonly string[] Levels = { "Niveau01", "Niveau02", "Niveau03" };

        /// <summary>Combinaisons préparées au dernier chargement (tests).</summary>
        public static readonly HashSet<string> Ready = new HashSet<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
        }

        static void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!Levels.Any(scene.name.StartsWith)) return;
            var go = new GameObject("Preparation_Shaders");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.AddComponent<ShaderWarmup>();
        }

        public static string Key(Material m) => m.shader.name + "|" + string.Join(" ", m.shaderKeywords.OrderBy(k => k, System.StringComparer.Ordinal));

        IEnumerator Start()
        {
            var cam = Camera.main;
            if (!cam) { Destroy(gameObject); yield break; }
            Ready.Clear();
            var all = new List<Material>();
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true)) all.AddRange(r.sharedMaterials);
            all.Add(Resources.Load<Material>("Chameleo/M_Estompage"));
            // états pris en cours de partie : cristaux et dalles qui s'allument, caméléons camouflés
            var copies = new List<Material>();
            var seen = new HashSet<string>();
            foreach (var m in all.ToArray())
            {
                if (!m || !m.shader || m.shader.name != Lit || !seen.Add(Key(m))) continue;
                if (!m.IsKeywordEnabled("_EMISSION")) { var lit = new Material(m); lit.EnableKeyword("_EMISSION"); copies.Add(lit); }
            }
            foreach (var ch in ChameleonCharacter.All)
                foreach (var r in ch.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    foreach (var m in r.sharedMaterials)
                        if (m && seen.Add("camouflage " + Key(m))) copies.Add(MaterialLibrary.MakeTransparentCopy(m));
            all.AddRange(copies);

            var quad = new Mesh { name = "Carre_Preparation" };
            quad.vertices = new[] { new Vector3(-1f, -1f), new Vector3(-1f, 1f), new Vector3(1f, 1f), new Vector3(1f, -1f) };
            quad.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            quad.RecalculateNormals();
            quad.RecalculateTangents();
            transform.SetParent(cam.transform, false);
            transform.localPosition = Vector3.forward * (cam.nearClipPlane + 0.5f);
            foreach (var m in all)
            {
                if (!m || !m.shader || !Ready.Add(Key(m))) continue;
                var go = new GameObject("Carre");
                go.transform.SetParent(transform, false);
                go.transform.localScale = Vector3.one * Size;
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                go.AddComponent<MeshRenderer>().sharedMaterial = m;
            }
            for (int i = 0; i < Frames; i++) yield return null;
            Destroy(quad);
            foreach (var m in copies) Destroy(m);
            Destroy(gameObject);
        }
    }
}

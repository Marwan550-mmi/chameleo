using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Chameleo.EditorTools
{
    /// <summary>Relevé des repères de la map 4 (positions Unity après rotation de 180°) : SPAWN, INT, TRIGGER, PATH.</summary>
    public static class Niveau04Probe
    {
        [MenuItem("Chaméléo/Outils/Repères de la map 4")]
        public static void Run()
        {
            var sb = new StringBuilder();
            foreach (var name in new[] { "niveau_04_interactive", "niveau_04_collisions" })
            {
                var go = (GameObject)Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Chameleo/Art/Niveau04/{name}.fbx"));
                go.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                sb.AppendLine("== " + name);
                foreach (var t in go.GetComponentsInChildren<Transform>(true).OrderBy(t => t.name))
                {
                    if (t == go.transform) continue;
                    var r = t.GetComponent<Renderer>();
                    string b = r ? $" bounds c={r.bounds.center:F1} s={r.bounds.size:F1}" : "";
                    var mats = r ? string.Join(",", r.sharedMaterials.Where(m => m).Select(m => m.name)) : "";
                    sb.AppendLine($"{t.name} p={t.position:F1}{b} {mats}");
                }
                Object.DestroyImmediate(go);
            }
            File.WriteAllText("Logs/reperes_niveau04.txt", sb.ToString());
            Debug.Log("NIVEAU04_PROBE_DONE");
        }
    }
}

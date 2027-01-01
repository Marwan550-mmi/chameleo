using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Map 3 : le sol passe d'une salle à l'autre en dégradé continu, chemin compris (avant : six bandes, et un trait net sur le chemin).
    /// Une copie du sol multiplie la couleur de chaque bande (shader « Fondu Sol »). Relancer remplace le résultat précédent.
    /// </summary>
    public static class FonduSolBuilder
    {
        const string RootName = "Fondu_Sol", Art = "Assets/Chameleo/Art/Niveau03_Lumiere", Band = "M_Sol_Grotte_Fondu_Z";
        const float WayReach = 4f;

        public static void Poser()
        {
            var scene = EditorSceneManager.OpenScene(Niveau03LumiereBuilder.ScenePath, OpenSceneMode.Single);
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (old) Object.DestroyImmediate(old);
            var faces = new Dictionary<Material, List<Vector3[]>>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled))
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh) continue;
                Vector3[] v = null;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var mat = r.sharedMaterials.Length > 0 ? r.sharedMaterials[Mathf.Min(sub, r.sharedMaterials.Length - 1)] : null;
                    if (!mat || mesh.GetTopology(sub) != MeshTopology.Triangles || !(mat.name.StartsWith(Band) || mat.name.StartsWith("M_Sol_Grotte_Voie_Z"))) continue;
                    v ??= mesh.vertices.Select(r.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
                    if (!faces.TryGetValue(mat, out var list)) faces[mat] = list = new List<Vector3[]>();
                    var t = mesh.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        var f = new[] { v[t[i]], v[t[i + 1]], v[t[i + 2]] };
                        var n = Vector3.Cross(f[1] - f[0], f[2] - f[0]);
                        if (n.y > 0.5f * n.magnitude) list.Add(f);
                    }
                }
            }
            var points = new List<Vector3>();
            var colors = new List<Color>();
            var log = new List<string>();

            // salles : bandes 1 à 6 entre la teinte de la salle et celle de la suivante
            foreach (var group in faces.Where(f => f.Key.name.StartsWith(Band) && f.Value.Count > 0).GroupBy(f => f.Key.name[Band.Length]))
            {
                int zone = group.Key - '0';
                Material from = Load($"M_Sol_Grotte_Z{zone}"), to = Load($"M_Sol_Grotte_Z{zone + 1}");
                if (!from || !to) continue;
                var bands = group.OrderBy(b => b.Key.name).Select(b => (color: b.Key.GetColor("_BaseColor"), list: b.Value, lo: b.Value.Min(f => f.Min(p => p.z)), hi: b.Value.Max(f => f.Max(p => p.z)))).ToArray();
                for (int i = 0; i < bands.Length; i++)
                {
                    var b = bands[i];
                    Color start = i == 0 ? from.GetColor("_BaseColor") : Mean(bands[i - 1].color, b.color), end = i == bands.Length - 1 ? to.GetColor("_BaseColor") : Mean(b.color, bands[i + 1].color);
                    foreach (var f in b.list) Add(f, p => Ratio(Mix(start, end, Mathf.InverseLerp(b.lo, b.hi, p.z)), b.color));
                }
                log.Add($"Z{zone} {bands.Length} bandes de {bands[0].lo:0.0} à {bands[bands.Length - 1].hi:0.0}");
            }

            // chemin : de part et d'autre de la limite, chacun fait la moitié du trajet
            var ways = faces.Where(f => f.Key.name.StartsWith("M_Sol_Grotte_Voie_Z") && f.Value.Count > 0)
                .Select(f => (color: f.Key.GetColor("_BaseColor"), f.Value, lo: f.Value.Min(t => t.Min(p => p.z)), hi: f.Value.Max(t => t.Max(p => p.z)), f.Key.name)).OrderBy(w => w.lo).ToArray();
            for (int i = 0; i + 1 < ways.Length; i++)
            {
                var a = ways[i];
                var b = ways[i + 1];
                if (Mathf.Abs(a.hi - b.lo) > 0.6f) continue;                       // un vide les sépare : rien à raccorder
                float line = (a.hi + b.lo) * 0.5f;
                Color middle = Mean(a.color, b.color);
                foreach (var f in a.Value) foreach (var c in Above(f, line - WayReach)) Add(c, p => Ratio(Mix(a.color, middle, Mathf.InverseLerp(line - WayReach, line, p.z)), a.color));
                foreach (var f in b.Value) foreach (var c in Below(f, line + WayReach)) Add(c, p => Ratio(Mix(middle, b.color, Mathf.InverseLerp(line, line + WayReach, p.z)), b.color));
                log.Add($"chemin {a.name.Substring(19)}-{b.name.Substring(19)} à {line:0.0}");
            }

            string matPath = Art + "/Materials/M_Fondu_Sol.mat", meshPath = Art + "/Genere/Fondu_Sol.asset";
            var overlay = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!overlay) AssetDatabase.CreateAsset(overlay = new Material(Shader.Find("Chameleo/Fondu Sol")), matPath);
            var merged = new Mesh { name = RootName, indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            merged.SetVertices(points);
            merged.SetColors(colors);                                              // à virgule : un dégradé sur 256 pas ferait de fines marches
            merged.SetTriangles(Enumerable.Range(0, points.Count).ToArray(), 0);
            merged.RecalculateBounds();
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(merged, meshPath);
            var go = new GameObject(RootName, typeof(MeshFilter), typeof(MeshRenderer));
            go.GetComponent<MeshFilter>().sharedMesh = merged;
            var draw = go.GetComponent<MeshRenderer>();
            draw.sharedMaterial = overlay;
            draw.shadowCastingMode = ShadowCastingMode.Off;
            draw.receiveShadows = false;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"NIVEAU03L_FONDU {points.Count / 3} triangles ; {string.Join(", ", log)}");

            void Add(Vector3[] f, System.Func<Vector3, Color> shade)
            {
                foreach (var p in f) { points.Add(p); colors.Add(shade(p)); }
            }
        }

        static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Art}/Materials/{name}.mat");

        // mélange et rapport en lumière réelle : c'est là que le rendu multiplie
        static Color Mix(Color a, Color b, float k) => Color.Lerp(a.linear, b.linear, k).gamma;
        static Color Mean(Color a, Color b) => Mix(a, b, 0.5f);
        static Color Ratio(Color want, Color have)
        {
            Color w = want.linear, h = have.linear;
            return new Color(w.r / h.r * 0.5f, w.g / h.g * 0.5f, w.b / h.b * 0.5f, 1f);
        }

        static IEnumerable<Vector3[]> Above(Vector3[] f, float z) => Cut(f, z, 1f);
        static IEnumerable<Vector3[]> Below(Vector3[] f, float z) => Cut(f, z, -1f);

        /// <summary>Partie du triangle d'un côté de z (sens +1 : au-delà).</summary>
        static IEnumerable<Vector3[]> Cut(Vector3[] f, float z, float way)
        {
            var kept = new List<Vector3>();
            for (int i = 0; i < 3; i++)
            {
                Vector3 a = f[i], b = f[(i + 1) % 3];
                bool ina = (a.z - z) * way >= 0f, inb = (b.z - z) * way >= 0f;
                if (ina) kept.Add(a);
                if (ina != inb) kept.Add(Vector3.Lerp(a, b, (z - a.z) / (b.z - a.z)));
            }
            for (int i = 1; i + 1 < kept.Count; i++) yield return new[] { kept[0], kept[i], kept[i + 1] };
        }
    }
}

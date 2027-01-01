using System.Collections.Generic;
using System.Linq;
using Chameleo.Level02;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Map 2, le soleil dans les prés (nuit du 01 au 02/01/2027) : taches de soleil sur l'herbe et rais très doux, tous dans l'axe du soleil
    /// de la scène ; à la Source, un seul rai fondu remplace les colonnes translucides qui effaçaient l'équipe. Aucune collision, aucune eau
    /// touchée. Relancer remplace le résultat précédent.
    /// </summary>
    public static class SoleilPresBuilder
    {
        const string RootName = "Soleil_Des_Pres", Art = "Assets/Chameleo/Art/Niveau02", MeshPath = Art + "/Genere/Soleil_Des_Pres.asset";
        const float Chunk = 30f;
        static readonly Color Warm = new Color(1f, 0.8f, 0.42f);

        /// <summary>Jamais près des serpents (palier 4) : une tache dorée s'y confondait avec leur cône de vue. Clairières : centre, rayon, force de la tache, force du rai (0 : pas de rai).</summary>
        static readonly (Vector3 at, float radius, float pool, float shaft)[] Glades =
        {
            (new Vector3(-6f, 0f, 2f), 4.2f, 1f, 0.11f), (new Vector3(6.5f, 0f, -3.5f), 3.4f, 0.9f, 0f), (new Vector3(3f, 0f, 7.5f), 2.6f, 0.7f, 0f),
            (new Vector3(-1f, 0f, 20.5f), 3.2f, 0.9f, 0.1f), (new Vector3(-5f, 0f, 36f), 4f, 1f, 0.1f), (new Vector3(5f, 0f, 37.5f), 2.6f, 0.7f, 0f),
            (new Vector3(-5f, 0f, 51f), 4f, 0.9f, 0.1f),
            (new Vector3(-19f, 4f, 72f), 4.2f, 1f, 0f), (new Vector3(-23f, 4f, 78f), 3f, 0.6f, 0.13f), (new Vector3(-12f, 4f, 66.5f), 2.8f, 0.8f, 0f), (new Vector3(13f, 4f, 72f), 3.8f, 1f, 0.1f),
            (new Vector3(15f, 7f, 101f), 3.4f, 0.8f, 0f), (new Vector3(-14f, 7f, 122.5f), 3f, 0.9f, 0f),
            (new Vector3(3f, 7f, 131f), 3.4f, 0.9f, 0.1f), (new Vector3(5f, 10.5f, 150f), 4f, 1f, 0.1f), (new Vector3(-6f, 10.5f, 151f), 3.6f, 0.9f, 0f),
            (new Vector3(30f, 10.5f, 158f), 2.8f, 0.9f, 0f), (new Vector3(13f, 10.5f, 194f), 4.4f, 1f, 0.11f), (new Vector3(2f, 10.5f, 193f), 3.2f, 0.8f, 0f),
            (new Vector3(-9f, 16f, 229f), 3.4f, 1f, 0f), (new Vector3(9f, 16f, 241f), 3.4f, 0.9f, 0f), (new Vector3(-7f, 16f, 245f), 3f, 0.9f, 0f),
        };

        [MenuItem("Chaméléo/6 b. Map 2 : soleil dans les prés et rai de la Source")]
        public static void Poser()
        {
            var scene = EditorSceneManager.OpenScene(Niveau02Builder.ScenePath, OpenSceneMode.Single);
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (old) Object.DestroyImmediate(old);
            AssetDatabase.DeleteAsset(MeshPath);
            AssetDatabase.CreateAsset(new Mesh { name = RootName }, MeshPath);
            var root = new GameObject(RootName).transform;
            var sun = RenderSettings.sun ? RenderSettings.sun.transform.forward : new Vector3(-0.38f, -0.74f, 0.55f);
            Pools(root, sun);
            int shafts = 0;
            foreach (var g in Glades.Where(g => g.shaft > 0f))
            {
                shafts++;
                MiseEnSceneBuilder.Beam("Rai_Pre_" + shafts, g.at - sun * 17f, g.at - sun * 0.4f, g.radius * 0.3f, g.radius * 0.55f, Warm * g.shaft, root, MeshPath, Ray("M_Rai_Pre", 1f));
            }
            Source(root, sun);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        static Material Ray(string name, float force)
        {
            string path = $"{Art}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/Rai Grotte")), path);
            m.SetFloat("_Force", force);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>La Source : les colonnes d'origine restent dans la scène, éteintes ; un rai fondu descend sur le bassin (SourceDesCouleurs l'efface).</summary>
        static void Source(Transform root, Vector3 sun)
        {
            var finale = Object.FindFirstObjectByType<RainbowFinale>();
            var b = finale.sourceRenderers.Where(r => r).Select(r => r.bounds).First();
            var at = new Vector3(b.center.x, b.max.y, b.center.z);
            int off = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var d = r.bounds.center - at;
                d.y = 0f;
                if (!r.sharedMaterial || r.sharedMaterial.name != "M_Rayon_Lumiere" || d.magnitude > finale.gatherRadius * 2f) continue;
                r.enabled = false;
                off++;
            }
            MiseEnSceneBuilder.Beam("Rai_Source", at + new Vector3(3f, 24f, 2f), at, 1.3f, 2.8f, Warm * 0.6f, root, MeshPath, Ray("M_Rai_Source", 1f));
            Sleeping(root, at, Mathf.Min(b.extents.x, b.extents.z) * 0.995f);
            Debug.Log($"SOLEIL source en {at:0.0} : {off} colonnes éteintes");
        }

        /// <summary>Eau endormie du bassin : argentée, avec ses reflets lents. La nappe des quatre couleurs passe par-dessus pendant la fête.</summary>
        static void Sleeping(Transform root, Vector3 at, float radius)
        {
            string path = Art + "/Materials/M_Source_Endormie.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Chameleo/FlaqueGrotte")), path);
            mat.SetColor("_Shallow", new Color(0.66f, 0.76f, 0.76f));
            mat.SetColor("_Deep", new Color(0.3f, 0.48f, 0.54f));
            mat.SetColor("_Light", new Color(1f, 0.97f, 0.88f));
            mat.SetFloat("_Alpha", 0.95f);
            mat.SetFloat("_Lines", 0.7f);
            EditorUtility.SetDirty(mat);
            const int Sides = 12, Rings = 4;
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int ring = 0; ring <= Rings; ring++)
                for (int i = 0; i <= Sides; i++)
                {
                    float k = (float)ring / Rings, a = i * Mathf.PI * 2f / Sides;
                    v.Add(at + new Vector3(Mathf.Cos(a) * radius * k, 0.02f, Mathf.Sin(a) * radius * k));
                    uv.Add(new Vector2(1f - k, (float)i / Sides));
                    if (ring == Rings || i == Sides) continue;
                    int p = ring * (Sides + 1) + i, q = p + Sides + 1;
                    t.AddRange(new[] { p, p + 1, q, q, p + 1, q + 1 });
                }
            var mesh = new Mesh { name = "Source_Endormie" };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            MiseEnSceneBuilder.Show("Source_Endormie", root, mesh, mat);
            if (mesh.normals[0].y < 0f) Debug.LogError("SOLEIL bassin à l'envers");
        }

        static void Pools(Transform root, Vector3 sun)
        {
            string path = Art + "/Materials/M_Soleil_Pre.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Chameleo/Lumiere Posee")), path);
            mat.SetFloat("_Force", 0.85f);
            mat.SetFloat("_Souffle", 0.05f);
            var rng = new System.Random(202);
            float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());
            // une clairière : quelques taches inégales, étirées dans l'axe du soleil comme à travers un feuillage
            var spots = new List<(Vector3 at, float radius, float power)>();
            foreach (var g in Glades)
            {
                spots.Add((g.at, g.radius, g.pool * 0.55f));
                for (int i = 0; i < 6; i++)
                {
                    float a = R(0f, 6.28f), d = R(0.3f, 1f) * g.radius;
                    spots.Add((g.at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), g.radius * R(0.22f, 0.5f), g.pool * R(0.45f, 0.9f)));
                }
            }
            var axis = new Vector3(sun.x, 0f, sun.z).normalized;
            var across = new Vector3(-axis.z, 0f, axis.x);
            var bag = new Dictionary<(int, int), (List<Vector3> v, List<Color> c, List<Vector4> p)>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled))
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                var mats = r.sharedMaterials;
                if (!mesh || !mats.Any(m => m && m.name.StartsWith("M_Herbe") && m.name != "M_Herbe_Touffe")) continue;
                var box = r.bounds;
                var near = spots.Where(s => (box.ClosestPoint(s.at) - s.at).magnitude < s.radius * 1.5f).ToArray();
                if (near.Length == 0) continue;
                var w = mesh.vertices.Select(r.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var m = mats[Mathf.Min(sub, mats.Length - 1)];
                    if (!m || !m.name.StartsWith("M_Herbe") || m.name == "M_Herbe_Touffe") continue;
                    var t = mesh.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = w[t[i]], b = w[t[i + 1]], c = w[t[i + 2]], n = Vector3.Cross(b - a, c - a);
                        if (n.y < 0.5f * n.magnitude) continue;
                        var tri = new Bounds(a, Vector3.zero); tri.Encapsulate(b); tri.Encapsulate(c);
                        foreach (var s in near)
                        {
                            if (Mathf.Abs(tri.ClosestPoint(s.at).y - s.at.y) > 2f || (tri.ClosestPoint(s.at) - s.at).magnitude > s.radius * 1.4f) continue;
                            var key = (Mathf.FloorToInt(s.at.x / Chunk), Mathf.FloorToInt(s.at.z / Chunk));
                            if (!bag.TryGetValue(key, out var part)) bag[key] = part = (new List<Vector3>(), new List<Color>(), new List<Vector4>());
                            foreach (var p in new[] { a, b, c })
                            {
                                var d = (p - s.at) / s.radius;
                                part.v.Add(p);
                                part.c.Add(Warm * s.power);
                                part.p.Add(new Vector4(Vector3.Dot(d, axis) * 0.72f, d.y * 0.5f, Vector3.Dot(d, across) * 1.15f, s.at.x));
                            }
                        }
                    }
                }
            }
            int triangles = 0;
            foreach (var k in bag)
            {
                var mesh = new Mesh { name = $"Soleil_{k.Key.Item1}_{k.Key.Item2}", indexFormat = k.Value.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(k.Value.v);
                mesh.SetColors(k.Value.c);
                mesh.SetUVs(0, k.Value.p);
                mesh.SetTriangles(Enumerable.Range(0, k.Value.v.Count).ToArray(), 0);
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, MeshPath);
                MiseEnSceneBuilder.Show(mesh.name, root, mesh, mat);
                triangles += k.Value.v.Count / 3;
            }
            Debug.Log($"SOLEIL {spots.Count} taches, {triangles} triangles, {bag.Count} morceaux, soleil {sun:0.00}");
        }
    }
}

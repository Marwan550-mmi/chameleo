using System.Collections.Generic;
using System.Linq;
using Chameleo.Level01;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Détail au sol des maps 2 et 3 (demande de Radouan, 31/12/2026 : l'image au plus beau). Les prairies étaient nues et les salles de la
    /// grotte vides : touffes et fleurs en bosquets, éclats de cristal, galets et petits champignons. Tout est posé sur le sol visible, jamais
    /// sur un chemin, l'eau, un pont ou un mécanisme ; aucune collision, aucune ombre portée, une seule géométrie par carré de 24 m.
    /// Relancer remplace le semis précédent.
    /// </summary>
    public static class SemisBuilder
    {
        const string RootName = "Semis_Detail";
        const float Chunk = 24f, Cell = 0.4f, Clear = 0.45f, MechanismGap = 1.5f, Headroom = 2.5f, EdgeReach = 1.8f;

        static System.Random rng;
        static float R() => (float)rng.NextDouble();
        static float R(float a, float b) => Mathf.Lerp(a, b, R());

        [MenuItem("Chaméléo/6. Semer le détail au sol des maps 2 et 3")]
        public static void SowAll()
        {
            SowMeadow();
            SowCave();
        }

        /// <summary>Map 2 seulement : essayé sur la map 1 le 01/01/2027, sans gain visible (son herbe a déjà trois verts et ses fleurs).</summary>
        public static void SowMeadow()
        {
            Sow(Niveau02Builder.ScenePath, "Assets/Chameleo/Art/Niveau02", false, 1f);
            Shade("Assets/Chameleo/Art/Niveau02", 0.85f);
        }

        [MenuItem("Chaméléo/3 f. Map 3 : semer le détail au sol")]
        public static void SowCave() => Sow(Niveau03LumiereBuilder.ScenePath, "Assets/Chameleo/Art/Niveau03_Lumiere", true, 1f);

        /// <summary>Nuances de vert sur l'herbe de la scène ouverte (shader « Nuances Pre ») : copie de ses faces plates, par carrés de 24 m.</summary>
        static void Shade(string art, float force)
        {
            const string name = "Nuances_Pre";
            var scene = EditorSceneManager.GetActiveScene();
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
            if (old) Object.DestroyImmediate(old);
            var ground = new List<(Vector3 a, Vector3 b, Vector3 c, string mat)>();
            Survey(false, ground, true);
            string matPath = art + "/Materials/M_Nuances_Pre.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Chameleo/Nuances Pre")), matPath);
            mat.SetFloat("_Force", force);
            var root = new GameObject(name).transform;
            int triangles = 0;
            foreach (var g in ground.GroupBy(t => (Mathf.FloorToInt((t.a.x + t.b.x + t.c.x) / 3f / Chunk), Mathf.FloorToInt((t.a.z + t.b.z + t.c.z) / 3f / Chunk))))
            {
                var index = new Dictionary<Vector3, int>();
                var tris = new List<int>();
                foreach (var t in g)
                    foreach (var p in new[] { t.a, t.b, t.c })
                    {
                        if (!index.TryGetValue(p, out int i)) index[p] = i = index.Count;
                        tris.Add(i);
                    }
                string id = $"Nuances_{g.Key.Item1}_{g.Key.Item2}", path = $"{art}/Genere/{id}.asset";
                var mesh = new Mesh { name = id, indexFormat = index.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(index.OrderBy(k => k.Value).Select(k => k.Key).ToList());
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                triangles += tris.Count / 3;
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                var go = new GameObject(id, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"NIVEAU03L_NUANCES {scene.name} : {triangles} triangles, {root.childCount} morceaux");
        }

        static void Sow(string scenePath, string art, bool cave, float density)
        {
            rng = new System.Random(3112);
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (old) Object.DestroyImmediate(old);
            Physics.SyncTransforms();
            var ground = new List<(Vector3 a, Vector3 b, Vector3 c, string mat)>();
            var solid = Survey(cave, ground);
            var spots = Mechanisms();
            float area = ground.Sum(t => Vector3.Cross(t.b - t.a, t.c - t.a).magnitude * 0.5f);
            var bag = new Dictionary<(int, int, string), Builder>();
            int kept = 0;
            foreach (var t in ground)
            {
                float want = Vector3.Cross(t.b - t.a, t.c - t.a).magnitude * 0.5f * 4f * density;
                int n = Mathf.FloorToInt(want) + (R() < want % 1f ? 1 : 0);
                for (int i = 0; i < n; i++)
                {
                    float u = R(), v = R();
                    if (u + v > 1f) { u = 1f - u; v = 1f - v; }
                    var p = t.a + (t.b - t.a) * u + (t.c - t.a) * v;
                    if (Blocked(solid, p, Clear) || spots.Any(s => Mathf.Abs(s.y - p.y) < 3f && Flat(s - p) < MechanismGap)) continue;
                    if (cave ? Cave(bag, solid, p, t.mat) : Meadow(bag, p, Walls(solid, p))) kept++;
                }
            }
            var root = new GameObject(RootName).transform;
            int triangles = 0;
            foreach (var g in bag.GroupBy(k => (k.Key.Item1, k.Key.Item2)))
            {
                var name = $"Semis_{g.Key.Item1}_{g.Key.Item2}";
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root);
                var parts = g.OrderBy(k => k.Key.Item3).ToArray();
                var mesh = Merge(parts.Select(k => k.Value).ToArray(), name);
                triangles += (int)mesh.triangles.Length / 3;
                string path = $"{art}/Genere/{name}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterials = parts.Select(k => AssetDatabase.LoadAssetAtPath<Material>($"{art}/Materials/{k.Key.Item3}.mat")).ToArray();
                r.shadowCastingMode = ShadowCastingMode.Off;
                if (r.sharedMaterials.Any(m => !m)) Debug.LogError($"SEMIS matière absente : {string.Join(", ", parts.Select(k => k.Key.Item3))}");
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"NIVEAU03L_SEMIS {scene.name} : sol {area:0} m², {kept} éléments, {triangles} triangles, {root.childCount} morceaux");
        }

        // ------------------------------------------------------------------ prairies (map 2)

        /// <param name="edge">Au pied d'un rocher, d'un tronc ou d'une paroi : herbe haute et fleurs serrées, le décor sort du pré au lieu d'y être posé.</param>
        static bool Meadow(Dictionary<(int, int, string), Builder> bag, Vector3 p, bool edge)
        {
            float clump = Mathf.PerlinNoise(p.x * 0.21f + 40f, p.z * 0.21f + 90f);
            float bloom = Mathf.PerlinNoise(p.x * 0.13f + 300f, p.z * 0.13f + 10f);
            if (bloom > 0.48f && R() < (bloom - 0.45f) * (edge ? 9f : 7f))
            {
                string[] tones = { "M_Fleur_Blanche", "M_Fleur_Jaune", "M_Fleur_Rose" };
                var tone = tones[Mathf.Clamp((int)(Mathf.PerlinNoise(p.x * 0.06f + 7f, p.z * 0.06f + 500f) * 3.6f - 0.3f), 0, 2)];   // un bosquet, une couleur
                FlowerAt(bag, p, tone);
                return true;
            }
            if (edge ? R() > 0.55f : clump < 0.5f || R() > (clump - 0.42f) * 2.2f) return false;
            var b = In(bag, p, "M_Herbe_Touffe");
            int blades = rng.Next(7, 12);
            float size = R(0.9f, 1.55f) * (edge ? 1.45f : 1f);
            for (int i = 0; i < blades; i++)
            {
                float a = R() * Mathf.PI * 2f, d = R(0f, 0.13f) * size, yaw = R() * Mathf.PI;
                var foot = p + new Vector3(Mathf.Cos(a) * d, -0.02f, Mathf.Sin(a) * d);
                var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * R(0.025f, 0.045f) * size;
                var tip = foot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * R(0.05f, 0.17f) * size + Vector3.up * R(0.2f, 0.4f) * size;
                b.Triangle(foot - side, foot + side, tip, Vector3.up);
            }
            return true;
        }

        static void FlowerAt(Dictionary<(int, int, string), Builder> bag, Vector3 p, string tone)
        {
            float h = R(0.18f, 0.34f), size = R(0.12f, 0.2f), turn = R() * Mathf.PI;
            var head = p + new Vector3(R(-0.05f, 0.05f), h, R(-0.05f, 0.05f));
            In(bag, p, "M_Herbe_Touffe").Triangle(p - Vector3.right * 0.015f, p + Vector3.right * 0.015f, head, Vector3.up);
            var petals = In(bag, p, tone);
            for (int i = 0; i < 5; i++)
            {
                float a = turn + i * Mathf.PI * 0.4f;
                Vector3 to = new Vector3(Mathf.Cos(a), 0.12f, Mathf.Sin(a)) * size, side = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * size * 0.42f;
                petals.Triangle(head, head + to * 0.75f + side, head + to * 1.15f, Vector3.up);
                petals.Triangle(head, head + to * 1.15f, head + to * 0.75f - side, Vector3.up);
            }
            var core = In(bag, p, "M_Fleur_Coeur");
            var up = Vector3.up * 0.02f;
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f, c = a + Mathf.PI * 0.5f;
                core.Triangle(head + up, head + up * 0.6f + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * size * 0.3f, head + up * 0.6f + new Vector3(Mathf.Cos(c), 0f, Mathf.Sin(c)) * size * 0.3f, Vector3.up);
            }
        }

        // ------------------------------------------------------------------ grotte (map 3)

        static bool Cave(Dictionary<(int, int, string), Builder> bag, Dictionary<(int, int), List<float>> solid, Vector3 p, string mat)
        {
            int z = mat.IndexOf("_Z");
            string zone = z >= 0 ? mat.Substring(z + 1, 2) : "Z1";
            float clump = Mathf.PerlinNoise(p.x * 0.24f + 15f, p.z * 0.24f + 60f);
            bool edge = Walls(solid, p);
            if (edge && clump > 0.42f && R() < (zone == "Z7" ? 0.06f : 0.3f))          // arène finale : on y court, peu de détail
            {
                int shards = rng.Next(3, 6);
                var b = In(bag, p, "M_Cristal_" + zone);
                for (int i = 0; i < shards; i++) Shard(b, p + new Vector3(R(-0.22f, 0.22f), -0.04f, R(-0.22f, 0.22f)), R(0.2f, 0.55f), R(0.04f, 0.085f));
                return true;
            }
            if (edge && clump < 0.4f && R() < 0.22f)
            {
                for (int i = rng.Next(2, 5); i > 0; i--) Mushroom(bag, p + new Vector3(R(-0.25f, 0.25f), 0f, R(-0.25f, 0.25f)));
                return true;
            }
            if (clump > 0.52f && R() < (edge ? 0.35f : 0.16f))
            {
                Pebble(In(bag, p, "M_Roche_" + zone), p, R(0.05f, edge ? 0.16f : 0.1f));
                return true;
            }
            return false;
        }

        static void Shard(Builder b, Vector3 foot, float h, float w)
        {
            var axis = Quaternion.Euler(R(-28f, 28f), R() * 360f, R(-28f, 28f));
            Vector3 At(int i, float r, float y) => foot + axis * new Vector3(Mathf.Cos(i * Mathf.PI * 0.4f) * r, y, Mathf.Sin(i * Mathf.PI * 0.4f) * r);
            var tip = foot + axis * Vector3.up * h;
            for (int i = 0; i < 5; i++)
            {
                Vector3 a = At(i, w * 0.8f, 0f), c = At(i + 1, w * 0.8f, 0f), d = At(i, w, h * 0.7f), e = At(i + 1, w, h * 0.7f);
                b.Facet(a, d, e);
                b.Facet(a, e, c);
                b.Facet(d, tip, e);
            }
        }

        static void Pebble(Builder b, Vector3 p, float s)
        {
            var turn = Quaternion.Euler(0f, R() * 360f, 0f);
            Vector3 At(int i, float r, float y) => p + turn * new Vector3(Mathf.Cos(i * Mathf.PI / 3f) * r * 1.25f, y, Mathf.Sin(i * Mathf.PI / 3f) * r);
            var top = p + Vector3.up * s * 0.75f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 a = At(i, s, -0.01f), c = At(i + 1, s, -0.01f), d = At(i, s * 0.7f, s * 0.6f), e = At(i + 1, s * 0.7f, s * 0.6f);
                b.Facet(a, d, e);
                b.Facet(a, e, c);
                b.Facet(d, top, e);
            }
        }

        static void Mushroom(Dictionary<(int, int, string), Builder> bag, Vector3 p)
        {
            float h = R(0.08f, 0.2f), w = R(0.04f, 0.09f);
            var foot = In(bag, p, "M_Champignon_Pied_Grotte");
            var cap = In(bag, p, "M_Lumineux_Champignon");
            Vector3 At(int i, float r, float y) => p + new Vector3(Mathf.Cos(i * Mathf.PI / 3f) * r, y, Mathf.Sin(i * Mathf.PI / 3f) * r);
            for (int i = 0; i < 6; i++)
            {
                if (i % 2 == 0) foot.Facet(At(i, w * 0.25f, 0f), At(i + 1, w * 0.2f, h), At(i + 2, w * 0.25f, 0f));
                cap.Facet(At(i, w, h * 0.85f), p + Vector3.up * (h + w * 0.7f), At(i + 1, w, h * 0.85f));
            }
        }

        // ------------------------------------------------------------------ relevé du terrain

        /// <summary>Sol à semer (triangles à plat) et hauteurs de tout le reste, par petits carrés.</summary>
        static Dictionary<(int, int), List<float>> Survey(bool cave, List<(Vector3, Vector3, Vector3, string)> ground, bool slopes = false)
        {
            var solid = new Dictionary<(int, int), List<float>>();
            var flat = new Dictionary<string, float>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : r is MeshRenderer ? r.GetComponent<MeshFilter>()?.sharedMesh : null;
                if (!mesh || !r.enabled || r.name.StartsWith("TRIGGER_")) continue;
                var m = r.transform.localToWorldMatrix;
                var v = mesh.vertices.Select(m.MultiplyPoint3x4).ToArray();
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    if (mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var mats = r.sharedMaterials;
                    string mat = mats.Length > 0 && mats[Mathf.Min(sub, mats.Length - 1)] ? mats[Mathf.Min(sub, mats.Length - 1)].name : "";
                    if (mat.Contains("Brume") || mat.Contains("Rayon") || mat.Contains("Feuillage") || mat.Contains("Pin") || mat.Contains("Mousse") || mat == "M_Lumiere_Posee" || mat == "M_Fondu_Sol" || mat == "M_Nuances_Pre" || mat == "M_Soleil_Pre" || mat.StartsWith("M_Rai_")) continue;
                    bool grass = cave ? mat.StartsWith("M_Sol_Grotte") && !mat.Contains("Voie") && !mat.Contains("Sombre")
                                      : mat == "M_Herbe" || mat == "M_Herbe_Claire" || mat == "M_Herbe_Sombre";
                    var t = mesh.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3)
                    {
                        Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                        var n = Vector3.Cross(b - a, c - a);
                        if (grass && r.gameObject.activeInHierarchy && r.enabled && n.y > (slopes ? 0.6f : 0.93f) * n.magnitude && n.magnitude > 1e-5f && (!slopes || Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 12f)) { ground.Add((a, b, c, mat)); continue; }
                        if (grass && n.y > 0.5f * n.magnitude) continue;                 // sol en pente : ni semé, ni obstacle
                        Mark(solid, a, b, c);
                        if (n.y > 0.7f * n.magnitude) { string who = mat == "Lit" ? "Lit:" + r.transform.root.name + "/" + r.name : mat; flat.TryGetValue(who, out float f); flat[who] = f + n.magnitude * 0.5f; }
                    }
                }
            }
            Debug.Log("NIVEAU03L_OBSTACLES " + string.Join(", ", flat.OrderByDescending(k => k.Value).Take(25).Select(k => $"{k.Key} {k.Value:0}")));
            return solid;
        }

        static void Mark(Dictionary<(int, int), List<float>> solid, Vector3 a, Vector3 b, Vector3 c)
        {
            int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((b - a).magnitude, (c - a).magnitude, (c - b).magnitude) / Cell), 1, 120);
            for (int i = 0; i <= n; i++)
                for (int j = 0; j <= n - i; j++)
                {
                    var p = a + (b - a) * ((float)i / n) + (c - a) * ((float)j / n);
                    var key = Key(p);
                    if (!solid.TryGetValue(key, out var list)) solid[key] = list = new List<float>(4);
                    if (!list.Any(h => Mathf.Abs(h - p.y) < 0.1f)) list.Add(p.y);
                }
        }

        static (int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell));

        static bool Any(Dictionary<(int, int), List<float>> solid, Vector3 p, float reach, float from, float to)
        {
            var (x, z) = Key(p);
            int n = Mathf.CeilToInt(reach / Cell);
            for (int i = -n; i <= n; i++)
                for (int j = -n; j <= n; j++)
                    if (solid.TryGetValue((x + i, z + j), out var list))
                        foreach (float h in list) if (h > p.y + from && h < p.y + to) return true;
            return false;
        }

        static bool Blocked(Dictionary<(int, int), List<float>> solid, Vector3 p, float reach) => Any(solid, p, reach, -0.04f, Headroom);

        /// <summary>Au pied d'une paroi ou d'un rocher : là, les éclats peuvent être plus hauts sans gêner la marche.</summary>
        static bool Walls(Dictionary<(int, int), List<float>> solid, Vector3 p) => Any(solid, p, EdgeReach, 0.6f, 4f);

        static List<Vector3> Mechanisms()
        {
            var spots = new List<Vector3>();
            foreach (var b in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!b || b.GetType().Namespace == null || !b.GetType().Namespace.StartsWith("Chameleo")) continue;
                if (b is PowerFloorSign sign)
                    for (int i = 0; i < sign.steps.Length; i++) spots.Add(sign.transform.position + Vector3.right * ((i - (sign.steps.Length - 1) * 0.5f) * PowerFloorSign.Gap));
                spots.Add(b.transform.position);
            }
            return spots.Distinct().ToList();
        }

        static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        // ------------------------------------------------------------------ géométrie

        class Builder
        {
            public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();

            public void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) (b, c) = (c, b);        // face visible du côté de la normale
                v.Add(a); v.Add(b); v.Add(c);
                for (int i = 0; i < 3; i++) n.Add(normal);
                uv.Add(new Vector2(0f, 0f)); uv.Add(new Vector2(0.2f, 0f)); uv.Add(new Vector2(0.1f, 0.4f));
            }

            /// <summary>Facette franche, comme le reste du décor.</summary>
            public void Facet(Vector3 a, Vector3 b, Vector3 c) => Triangle(a, b, c, Vector3.Cross(b - a, c - a).normalized);
        }

        static Builder In(Dictionary<(int, int, string), Builder> bag, Vector3 p, string mat)
        {
            var key = (Mathf.FloorToInt(p.x / Chunk), Mathf.FloorToInt(p.z / Chunk), mat);
            if (!bag.TryGetValue(key, out var b)) bag[key] = b = new Builder();
            return b;
        }

        static Mesh Merge(Builder[] parts, string name)
        {
            var mesh = new Mesh { name = name, indexFormat = parts.Sum(p => p.v.Count) > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(parts.SelectMany(p => p.v).ToList());
            mesh.SetNormals(parts.SelectMany(p => p.n).ToList());
            mesh.SetUVs(0, parts.SelectMany(p => p.uv).ToList());
            mesh.subMeshCount = parts.Length;
            int first = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                mesh.SetTriangles(Enumerable.Range(first, parts[i].v.Count).ToArray(), i);
                first += parts[i].v.Count;
            }
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

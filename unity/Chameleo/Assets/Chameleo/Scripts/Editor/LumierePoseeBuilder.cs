using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Chameleo.Level03;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Map 3 : la lumière des lanternes, des cristaux et des champignons se pose enfin sur le sol (01/01/2027). Quatre lumières au plus
    /// éclairent un objet, et le sol n'en est qu'un : ses soixante lumières ne s'y voyaient pas. Voir le shader « Lumiere Posee ».
    /// Relancer remplace le résultat précédent ; aucune matière existante n'est changée.
    /// </summary>
    public static class LumierePoseeBuilder
    {
        const string RootName = "Lumiere_Posee", Art = "Assets/Chameleo/Art/Niveau03_Lumiere", MatPath = Art + "/Materials/M_Lumiere_Posee.mat";
        const float Chunk = 24f, Group = 3f, PaleGain = 0.35f, WayGain = 0.6f, MaxPower = 3f;

        struct Source { public Vector3 at; public Color color; public float radius, power; }

        /// <summary>Belle image, détail au sol, puis lumière (dans cet ordre : les petits cristaux semés éclairent aussi).</summary>
        public static void Habiller()
        {
            QualiteNavigateur.Regler();
            Niveau03LumiereBuilder.Walls();
            SemisBuilder.SowCave();
            FonduSolBuilder.Poser();
            Poser();
        }

        [MenuItem("Chaméléo/3 e. Map 3 : poser la lumière sur le sol")]
        public static void Poser()
        {
            var scene = EditorSceneManager.OpenScene(Niveau03LumiereBuilder.ScenePath, OpenSceneMode.Single);
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (old) Object.DestroyImmediate(old);
            var floor = new List<(Vector3 a, Vector3 b, Vector3 c, float gain)>();
            var sources = Calm(Sources(floor));
            Blend(floor);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Chameleo/Lumiere Posee")), MatPath);
            mat.SetFloat("_Force", MaxPower);
            var root = new GameObject(RootName).transform;
            int vertices = Lay(sources, floor, root, "Lumiere", mat);
            LightPath(floor, root, mat);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log($"NIVEAU03L_LUMIERE {sources.Count} sources, {floor.Count} triangles de sol, {vertices} sommets, {root.childCount} morceaux");
        }

        /// <summary>Copie le sol autour de chaque source, une géométrie par carré de 24 m. Renvoie le nombre de sommets.</summary>
        static int Lay(List<Source> sources, List<(Vector3 a, Vector3 b, Vector3 c, float gain)> floor, Transform root, string prefix, Material mat)
        {
            var chunks = new Dictionary<(int, int), (List<Vector3> v, List<Color32> c, List<Vector4> uv, List<int> t)>();
            foreach (var s in sources)
            {
                var key = (Mathf.FloorToInt(s.at.x / Chunk), Mathf.FloorToInt(s.at.z / Chunk));
                if (!chunks.TryGetValue(key, out var k)) chunks[key] = k = (new List<Vector3>(), new List<Color32>(), new List<Vector4>(), new List<int>());
                float phase = Mathf.Repeat(s.at.x * 1.7f + s.at.z * 0.9f, 6.28f);
                var shared = new Dictionary<(Vector3, float), int>();                  // un sommet commun à plusieurs triangles n'est écrit qu'une fois
                foreach (var t in floor)
                {
                    if (!Touches(t, s)) continue;
                    foreach (var p in new[] { t.a, t.b, t.c })
                    {
                        if (!shared.TryGetValue((p, t.gain), out int index))
                        {
                            var d = (p - s.at) / s.radius;
                            shared[(p, t.gain)] = index = k.v.Count;
                            k.v.Add(p);
                            k.c.Add((Color)(s.color * (s.power * t.gain / MaxPower)));
                            k.uv.Add(new Vector4(d.x, d.y, d.z, phase));
                        }
                        k.t.Add(index);
                    }
                }
            }
            int vertices = 0;
            foreach (var kv in chunks.Where(k => k.Value.v.Count > 0))
            {
                string name = $"{prefix}_{kv.Key.Item1}_{kv.Key.Item2}";
                var mesh = new Mesh { name = name, indexFormat = kv.Value.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(kv.Value.v);
                mesh.SetColors(kv.Value.c);
                mesh.SetUVs(0, kv.Value.uv);
                mesh.SetTriangles(kv.Value.t, 0);
                mesh.RecalculateBounds();
                vertices += kv.Value.v.Count;
                string path = $"{Art}/Genere/{name}.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(root);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            return vertices;
        }

        /// <summary>Palier 4 : la lumière que Caléa éveille coule aussi sur le sentier. Éteinte au départ, SentierObscur la fait monter.</summary>
        static void LightPath(List<(Vector3 a, Vector3 b, Vector3 c, float gain)> floor, Transform root, Material mat)
        {
            var path = Object.FindFirstObjectByType<SentierObscur>();
            if (!path || path.route.Length < 2) return;
            var along = new List<Source>();
            for (int i = 0; i + 1 < path.route.Length; i++)
            {
                Vector3 a = path.route[i].position, b = path.route[i + 1].position;
                int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / 2.4f));
                for (int k = 0; k < n; k++)
                    along.Add(new Source { at = Vector3.Lerp(a, b, (k + 0.5f) / n) + Vector3.up * 0.3f, color = new Color(0.45f, 0.78f, 1f), radius = 3.4f, power = 2.6f });
            }
            var glow = new GameObject("Lumiere_Sentier").transform;
            glow.SetParent(root);
            Lay(along, floor.Where(f => f.gain != WayGain).ToList(), glow, "Sentier", mat);     // le chemin pavé, déjà clair, brûlerait
            path.pathGlow = glow.GetComponentsInChildren<Renderer>();
            foreach (var r in path.pathGlow) r.enabled = false;
            EditorUtility.SetDirty(path);
        }

        /// <summary>Plusieurs sources serrées ne s'additionnent pas jusqu'au blanc : chacune baisse selon ses voisines.</summary>
        static List<Source> Calm(List<Source> all) => all.Select(s =>
        {
            float crowd = all.Sum(o => Mathf.Clamp01(1f - (o.at - s.at).magnitude / s.radius) * o.power) / s.power;   // elle-même compte pour 1
            return new Source { at = s.at, color = s.color, radius = s.radius, power = s.power / Mathf.Max(1f, 0.35f + 0.65f * crowd) };
        }).ToList();

        /// <summary>
        /// Le sol est une mosaïque de morceaux clairs et sombres : un morceau clair qui touche le sol reçoit la même lumière que lui, sinon son
        /// contour se découpe. Le dessus des dalles surélevées, clair aussi mais isolé, garde une lumière faible : il brûlerait.
        /// </summary>
        static void Blend(List<(Vector3 a, Vector3 b, Vector3 c, float gain)> all)
        {
            const float cell = 0.5f, near = 0.3f;
            (int, int, int) Key(Vector3 p) => (Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.y / cell), Mathf.FloorToInt(p.z / cell));
            var known = new Dictionary<(int, int, int), List<Vector3>>();
            void Learn((Vector3 a, Vector3 b, Vector3 c, float gain) t)
            {
                int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Max((t.b - t.a).magnitude, (t.c - t.b).magnitude, (t.a - t.c).magnitude) / near), 1, 80);
                for (int i = 0; i < n; i++)
                    foreach (var p in new[] { Vector3.Lerp(t.a, t.b, (float)i / n), Vector3.Lerp(t.b, t.c, (float)i / n), Vector3.Lerp(t.c, t.a, (float)i / n) })
                    {
                        if (!known.TryGetValue(Key(p), out var list)) known[Key(p)] = list = new List<Vector3>();
                        list.Add(p);
                    }
            }
            bool Meets(Vector3 p)
            {
                var (x, y, z) = Key(p);
                for (int i = -1; i <= 1; i++) for (int j = -1; j <= 1; j++) for (int k = -1; k <= 1; k++)
                    if (known.TryGetValue((x + i, y + j, z + k), out var list))
                        foreach (var q in list) if (Mathf.Abs(q.y - p.y) < 0.06f && (q - p).sqrMagnitude < near * near) return true;
                return false;
            }
            foreach (var t in all) if (t.gain == 1f) Learn(t);
            for (bool again = true; again;)
            {
                again = false;
                for (int i = 0; i < all.Count; i++)
                {
                    var t = all[i];
                    if (t.gain != PaleGain || !(Meets(t.a) || Meets(t.b) || Meets(t.c))) continue;
                    all[i] = t = (t.a, t.b, t.c, 1f);
                    Learn(t);
                    again = true;
                }
            }
        }

        static bool Touches((Vector3 a, Vector3 b, Vector3 c, float gain) t, Source s)
        {
            Vector3 lo = Vector3.Min(t.a, Vector3.Min(t.b, t.c)), hi = Vector3.Max(t.a, Vector3.Max(t.b, t.c));
            var near = new Vector3(Mathf.Clamp(s.at.x, lo.x, hi.x), Mathf.Clamp(s.at.y, lo.y, hi.y), Mathf.Clamp(s.at.z, lo.z, hi.z));
            return (near - s.at).sqrMagnitude < s.radius * s.radius;
        }

        /// <summary>Lanternes et lumières ponctuelles basses, puis tout ce qui brille dans le décor (cristaux, champignons), par petits groupes.</summary>
        static List<Source> Sources(List<(Vector3, Vector3, Vector3, float)> floor)
        {
            var list = new List<Source>();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Point && (l.name.Contains("Lanterne") || l.name.Contains("Socle")))
                    list.Add(new Source { at = l.transform.position + Vector3.down * 0.8f, color = l.color, radius = 6f, power = l.name.Contains("Lanterne") ? 2.4f : 1.2f });
            var glow = new Dictionary<(int, int, int, string), (Vector3 sum, Vector3 low, int n, Color color)>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!mesh || r.GetComponentInParent<PuzzleZone>()) continue;             // les mécanismes gardent leur propre lueur
                var m = r.transform.localToWorldMatrix;
                Vector3[] v = null;
                for (int sub = 0; sub < mesh.subMeshCount; sub++)
                {
                    var mats = r.sharedMaterials;
                    var mat = mats.Length > 0 ? mats[Mathf.Min(sub, mats.Length - 1)] : null;
                    if (!mat || mesh.GetTopology(sub) != MeshTopology.Triangles) continue;
                    bool ground = mat.name.StartsWith("M_Sol_Grotte") || mat.name.StartsWith("M_Dalle_Voie");
                    bool shines = mat.name.StartsWith("M_Cristal_Z") || mat.name == "M_Lumineux_Champignon" || mat.name.StartsWith("M_Lumi_");
                    // sol seulement : la caméra estompe les parois qui cachent l'équipe, leur lumière resterait seule en l'air, comme un fantôme
                    if (!ground && !shines) continue;
                    v ??= mesh.vertices.Select(m.MultiplyPoint3x4).ToArray();
                    var t = mesh.GetTriangles(sub);
                    if (ground)
                        for (int i = 0; i < t.Length; i += 3)
                        {
                            Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]], n = Vector3.Cross(b - a, c - a);
                            if (n.y > 0.4f * n.magnitude) floor.Add((a, b, c, mat.name.Contains("Clair") ? PaleGain : mat.name.Contains("Voie") ? WayGain : 1f));
                        }
                    if (!shines) continue;
                    var tint = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
                    foreach (int i in t.Distinct())
                    {
                        var key = (Mathf.FloorToInt(v[i].x / Group), Mathf.FloorToInt(v[i].y / 6f), Mathf.FloorToInt(v[i].z / Group), mat.name);
                        glow.TryGetValue(key, out var g);
                        glow[key] = (g.sum + v[i], g.n == 0 || v[i].y < g.low.y ? v[i] : g.low, g.n + 1, tint);
                    }
                }
            }
            foreach (var kv in glow)
            {
                Vector3 at = kv.Value.sum / kv.Value.n;
                at.y = Mathf.Min(at.y, kv.Value.low.y + 0.9f);
                Color.RGBToHSV(kv.Value.color, out float h, out float s, out float _);
                float size = Mathf.Clamp01(kv.Value.n / 120f);
                list.Add(new Source { at = at, color = Color.HSVToRGB(h, Mathf.Clamp01(s * 1.6f + 0.15f), 1f), radius = Mathf.Lerp(2.6f, 4.6f, size), power = Mathf.Lerp(0.7f, 1.5f, size) });
            }
            return list;
        }
    }
}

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
            Arrange();
            SemisBuilder.SowCave();
            FonduSolBuilder.Poser();
            Poser();
        }

        /// <summary>
        /// Arène finale : des dalles plates enterrées sous le plateau le perçaient par éclats pâles ; cachées, les collisions ne changent pas.
        /// Abîme : les nappes de brume et d'eau s'arrêtaient net derrière l'arène (ligne droite dans le fond) ; leur bord part hors de vue.
        /// </summary>
        static void Arrange()
        {
            var scene = EditorSceneManager.OpenScene(Niveau03LumiereBuilder.ScenePath, OpenSceneMode.Single);
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                {
                if (r.name == "Z5_Dallage") { r.enabled = false; EditorUtility.SetDirty(r); }
                if (!(r.name.StartsWith("ENV_Brume_0") || r.name == "ENV_Eau_Abysse") || r.bounds.size.x > 300f) continue;      // déjà agrandie
                var at = r.bounds.center;
                var size = r.bounds.size;
                r.transform.localScale *= 4f;
                if (r.bounds.size.y > size.y + 0.5f) Debug.LogWarning($"NIVEAU03L_ABIME {r.name} : nappe non plate ({r.bounds.size.y:0.0} m)");
                r.transform.position += at - r.bounds.center;
                EditorUtility.SetDirty(r.transform);
            }
            Mosses();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static readonly string[] MossTints = { "#2F4C66", "#513660", "#246064", "#33407A", "#2F6440", "#6A3330", "#434880" };

        /// <summary>Le dessus des rochers était du même bleu partout, même dans la lave : chaque rocher prend la mousse de sa salle (celle de sa roche).</summary>
        static void Mosses()
        {
            var moss = AssetDatabase.LoadAssetAtPath<Material>($"{Art}/Materials/M_Mousse.mat");
            var tinted = new Material[MossTints.Length];
            for (int i = 0; i < tinted.Length; i++)
            {
                string path = $"{Art}/Materials/M_Mousse_Z{i + 1}.mat";
                tinted[i] = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!tinted[i]) AssetDatabase.CreateAsset(tinted[i] = new Material(moss), path);
                ColorUtility.TryParseHtmlString(MossTints[i], out var c);
                tinted[i].SetColor("_BaseColor", c);
                EditorUtility.SetDirty(tinted[i]);
            }
            int done = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var all = r.sharedMaterials;
                int at = System.Array.FindIndex(all, m => m && m.name.StartsWith("M_Mousse"));
                var rock = all.FirstOrDefault(m => m && m.name.StartsWith("M_Roche_Z"));
                if (at < 0 || !rock || !int.TryParse(rock.name.Substring("M_Roche_Z".Length), out int zone) || zone < 1 || zone > tinted.Length) continue;
                all[at] = tinted[zone - 1];
                r.sharedMaterials = all;
                EditorUtility.SetDirty(r);
                done++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"NIVEAU03L_MOUSSE {done} rochers");
        }

        [MenuItem("Chaméléo/3 e. Map 3 : poser la lumière sur le sol")]
        public static void Poser()
        {
            var scene = EditorSceneManager.OpenScene(Niveau03LumiereBuilder.ScenePath, OpenSceneMode.Single);
            var old = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (old) Object.DestroyImmediate(old);
            var floor = new List<(Vector3 a, Vector3 b, Vector3 c, float gain)>();
            var sources = Calm(Sources(floor));
            Welcome(sources);
            int buried = Unbury(floor);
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
            Debug.Log($"NIVEAU03L_LUMIERE {sources.Count} sources, {floor.Count} triangles de sol ({buried} recouverts, ignorés), {vertices} sommets, {root.childCount} morceaux");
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

        /// <summary>
        /// Départ et sortie de chaque palier : l'équipe ne se pose jamais dans le noir (au bout du pont vivant, l'ombre d'une colonne couvrait
        /// toute l'arrivée). Là où il fait sombre, une nappe douce, à la couleur pâlie du cristal le plus proche.
        /// </summary>
        static void Welcome(List<Source> all)
        {
            const float wide = 8f, enough = 0.9f;
            foreach (var z in Object.FindObjectsByType<PuzzleZone>(FindObjectsSortMode.None).OrderBy(z => z.index))
                foreach (var spot in new[] { z.checkpoint && z.checkpoint.points.Length > 0 ? z.checkpoint.points[0] : null, z.exitPoint })
                {
                    if (!spot || all.Count == 0) continue;
                    var at = new Vector3(0f, spot.position.y + 0.5f, spot.position.z - (spot == z.exitPoint ? 3.5f : 0f));
                    float lit = all.Sum(s => { float k = Mathf.Clamp01(1f - (s.at - at).sqrMagnitude / (s.radius * s.radius)); return k * k * s.power; });
                    if (lit >= enough) continue;
                    Color.RGBToHSV(all.OrderBy(s => (s.at - at).sqrMagnitude).First().color, out float h, out float sat, out _);
                    all.Add(new Source { at = at, color = Color.HSVToRGB(h, sat * 0.5f, 1f), radius = wide, power = 2.6f - lit });
                    Debug.Log($"NIVEAU03L_ACCUEIL palier {z.index} {spot.name} {at} : {lit:0.00} avant");
                }
        }

        /// <summary>Plusieurs sources serrées ne s'additionnent pas jusqu'au blanc : chacune baisse selon ses voisines.</summary>
        static List<Source> Calm(List<Source> all) => all.Select(s =>
        {
            float crowd = all.Sum(o => Mathf.Clamp01(1f - (o.at - s.at).magnitude / s.radius) * o.power) / s.power;   // elle-même compte pour 1
            return new Source { at = s.at, color = s.color, radius = s.radius, power = s.power / Mathf.Max(1f, 0.35f + 0.65f * crowd) };
        }).ToList();

        /// <summary>
        /// Le sol est une mosaïque de morceaux clairs et sombres : un morceau clair (force négative en entrée) qui touche le sol gagne autant de
        /// lumière que lui, sinon son contour se découpe. Le dessus des dalles surélevées, clair aussi mais isolé, garde une lumière faible : il brûlerait.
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
                    if (t.gain >= 0f || !(Meets(t.a) || Meets(t.b) || Meets(t.c))) continue;
                    all[i] = t = (t.a, t.b, t.c, -t.gain);
                    Learn(t);
                    again = true;
                }
            }
            for (int i = 0; i < all.Count; i++) if (all[i].gain < 0f) all[i] = (all[i].a, all[i].b, all[i].c, PaleGain);
        }

        /// <summary>
        /// Enlève le sol recouvert par un autre (sous le chemin, ou anciennes dalles enterrées dans l'arène) : dessinée juste devant le sol,
        /// sa lumière ressortait au travers. Renvoie le nombre de triangles enlevés.
        /// </summary>
        static int Unbury(List<(Vector3 a, Vector3 b, Vector3 c, float gain)> all)
        {
            const float cell = 1f;
            var grid = new Dictionary<(int, int), List<(Vector3 a, Vector3 b, Vector3 c)>>();
            foreach (var t in all)
                for (int x = Mathf.FloorToInt(Mathf.Min(t.a.x, t.b.x, t.c.x) / cell); x <= Mathf.FloorToInt(Mathf.Max(t.a.x, t.b.x, t.c.x) / cell); x++)
                    for (int z = Mathf.FloorToInt(Mathf.Min(t.a.z, t.b.z, t.c.z) / cell); z <= Mathf.FloorToInt(Mathf.Max(t.a.z, t.b.z, t.c.z) / cell); z++)
                    {
                        if (!grid.TryGetValue((x, z), out var list)) grid[(x, z)] = list = new List<(Vector3, Vector3, Vector3)>();
                        list.Add((t.a, t.b, t.c));
                    }
            bool Covered(Vector3 p)
            {
                if (!grid.TryGetValue((Mathf.FloorToInt(p.x / cell), Mathf.FloorToInt(p.z / cell)), out var list)) return false;
                foreach (var (a, b, c) in list)
                {
                    float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-6f) continue;
                    float u = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d, v = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d;
                    if (u < 0f || v < 0f || u + v > 1f) continue;
                    float h = a.y * u + b.y * v + c.y * (1f - u - v) - p.y;
                    if (h > 0.004f && h < 0.6f) return true;
                }
                return false;
            }
            return all.RemoveAll(t =>
            {
                var m = (t.a + t.b + t.c) / 3f;
                return Covered(m) && Covered(Vector3.Lerp(t.a, m, 0.1f)) && Covered(Vector3.Lerp(t.b, m, 0.1f)) && Covered(Vector3.Lerp(t.c, m, 0.1f));
            });
        }

        /// <summary>Un sol clair renvoie plus de lumière : part à lui donner pour qu'il gagne autant que le sol sombre de la même salle.</summary>
        static float Share(Material pale)
        {
            var dark = AssetDatabase.LoadAssetAtPath<Material>($"{Art}/Materials/{pale.name.Replace("_Clair", "")}.mat");
            return dark ? Mathf.Clamp(dark.GetColor("_BaseColor").linear.grayscale / pale.GetColor("_BaseColor").linear.grayscale, 0.2f, 0.99f) : 0.6f;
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
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled))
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
                            if (n.y > 0.4f * n.magnitude) floor.Add((a, b, c, mat.name.Contains("Clair") ? -Share(mat) : mat.name.Contains("Voie") ? WayGain : 1f));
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

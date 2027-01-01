using System.Collections.Generic;
using System.Linq;
using Chameleo.Level03;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Map 3, mise en scène (nuit du 01 au 02/01/2027) : un point fort par salle (grande formation de cristal ou rai de lumière, toujours hors
    /// du passage et sans collision) et la lumière des cristaux, des cascades et de la lave posée sur les parois, jusque-là presque noires.
    /// Palier 4 : rien n'éclaire le sentier, son énigme reste entière. Relancer remplace le résultat précédent.
    /// </summary>
    public static class MiseEnSceneBuilder
    {
        const string RootName = "Mise_En_Scene", Art = "Assets/Chameleo/Art/Niveau03_Lumiere", MeshPath = Art + "/Genere/Mise_En_Scene.asset";
        /// <summary>Le sentier obscur du palier 4 : jamais éclairé, seule Caléa le révèle.</summary>
        const string HiddenPath = "Z2_Sentier_Obscur";
        const float Edge = 2f, MaxPower = 1f, Faint = 0.02f;

        struct Lamp { public Vector3 at; public Color color; public float radius, power; }

        /// <summary>Formation : pied, direction, hauteur du plus grand cristal, salle (couleur), nombre de cristaux.</summary>
        static readonly (Vector3 foot, Vector3 up, float height, int zone, int count)[] Formations =
        {
            // palier 3 : le gouffre turquoise
            (new Vector3(0f, -15f, 62.5f), new Vector3(0f, 1f, -0.1f), 9.5f, 3, 9),
            (new Vector3(-7.4f, -9f, 65.4f), new Vector3(-0.1f, 1f, -0.25f), 8.6f, 3, 7),
            (new Vector3(7.6f, -10f, 66f), new Vector3(0.1f, 1f, -0.25f), 9.2f, 3, 7),
            // palier 4 : au pied de la falaise d'en face, de part et d'autre du sentier
            (new Vector3(-8.5f, -11f, 106.4f), new Vector3(-0.05f, 1f, -0.5f), 12.5f, 4, 9),
            (new Vector3(6.5f, -12f, 105.6f), new Vector3(0.12f, 1f, -0.45f), 12f, 4, 8),
            // palier 6 : contre la falaise, au-dessus de la lave
            (new Vector3(-10.5f, -8f, 160.5f), new Vector3(-0.12f, 1f, -0.12f), 15f, 6, 9),
            (new Vector3(11f, -8f, 160.8f), new Vector3(0.14f, 1f, -0.12f), 13f, 6, 8),
            (new Vector3(-24f, -8.5f, 158f), new Vector3(0.1f, 1f, 0f), 12f, 6, 7),
            (new Vector3(23f, -8.5f, 156f), new Vector3(-0.1f, 1f, 0f), 10f, 6, 7),
            // finale : le grand cristal derrière l'arène
            (new Vector3(0f, -12f, 211f), new Vector3(0f, 1f, 0.03f), 27f, 7, 11),
            (new Vector3(-12f, -14f, 208f), new Vector3(-0.18f, 1f, 0f), 21f, 7, 7),
            (new Vector3(13f, -14f, 209f), new Vector3(0.2f, 1f, 0f), 19f, 7, 7),
            (new Vector3(-11f, -5f, 182.5f), new Vector3(-0.12f, 1f, -0.1f), 13f, 7, 7),
            (new Vector3(11f, -5f, 182.5f), new Vector3(0.12f, 1f, -0.1f), 12f, 7, 7),
        };

        /// <summary>Rai : haut, bas, rayon en haut, rayon en bas, couleur, force.</summary>
        static readonly (Vector3 top, Vector3 foot, float a, float b, Color color, float power)[] Shafts =
        {
            (new Vector3(-13f, 20f, 72f), new Vector3(-7.5f, -8f, 65.5f), 1f, 2.6f, new Color(0.35f, 0.95f, 0.9f), 0.45f),
            (new Vector3(-3f, 24f, 117f), new Vector3(0f, 3.9f, 114f), 1.4f, 3.6f, new Color(0.55f, 1f, 0.6f), 0.22f),
            (new Vector3(-4f, 34f, 195f), new Vector3(0f, 3.9f, 191f), 2f, 5.5f, new Color(0.8f, 0.82f, 1f), 0.35f),
            (new Vector3(4f, 26f, 188f), new Vector3(0f, 3.9f, 181f), 1.1f, 2.8f, new Color(0.72f, 0.7f, 1f), 0.45f),
        };

        static readonly (Color tip, Color heart, Color foot)[] Tints =
        {
            (Hex("#9FD4FF"), Hex("#3F8FE0"), Hex("#0A1A3C")), (Hex("#FF9FD6"), Hex("#C04F9E"), Hex("#2A0E30")), (Hex("#7DF0E2"), Hex("#16A7A6"), Hex("#041E2E")),
            (Hex("#8FA2FF"), Hex("#4A5CE0"), Hex("#080C34")), (Hex("#A6F08E"), Hex("#4FB865"), Hex("#0A2417")), (Hex("#FF9470"), Hex("#E0432F"), Hex("#2C0A10")),
            (Hex("#BBA8FF"), Hex("#7768F0"), Hex("#12103A")),
        };

        static Color Hex(string h) => ColorUtility.TryParseHtmlString(h, out var c) ? c : Color.white;

        static System.Random rng;
        static float R(float a, float b) => Mathf.Lerp(a, b, (float)rng.NextDouble());

        [MenuItem("Chaméléo/3 g. Map 3 : mise en scène (parois, grands cristaux, rais)")]
        public static void Poser()
        {
            rng = new System.Random(201);
            var scene = EditorSceneManager.OpenScene(Niveau03LumiereBuilder.ScenePath, OpenSceneMode.Single);
            foreach (var old in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(r => r.name == OcclusionFader.WallLight).ToArray())
                Object.DestroyImmediate(old.gameObject);
            var gone = scene.GetRootGameObjects().FirstOrDefault(g => g.name == RootName);
            if (gone) Object.DestroyImmediate(gone);
            AssetDatabase.DeleteAsset(MeshPath);
            var box = new Mesh { name = "Mise_En_Scene" };
            AssetDatabase.CreateAsset(box, MeshPath);
            var root = new GameObject(RootName).transform;
            var lamps = new List<Lamp>();
            foreach (var f in Formations) Grow(f.foot, f.up.normalized, f.height, f.zone, f.count, root, lamps);
            foreach (var s in Shafts) Beam($"Rai_{root.childCount}", s.top, s.foot, s.a, s.b, s.color * s.power, root, MeshPath, RayMaterial());
            Around(lamps);
            Walls(lamps);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ formations

        static void Grow(Vector3 foot, Vector3 up, float height, int zone, int count, Transform root, List<Lamp> lamps)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            void Facet(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
            {
                var normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, outward) < 0f) { (b, c) = (c, b); (ub, uc) = (uc, ub); normal = -normal; }
                v.Add(a); v.Add(b); v.Add(c); uv.Add(ua); uv.Add(ub); uv.Add(uc);
                for (int i = 0; i < 3; i++) n.Add(normal);
            }
            var tilt = Quaternion.FromToRotation(Vector3.up, up);
            float start = R(0f, 6.28f);
            for (int k = 0; k < count; k++)
            {
                float share = k == 0 ? 1f : R(0.32f, 0.82f) * (1f - 0.25f * k / count), h = height * share;
                float w = Mathf.Lerp(0.09f, 0.14f, 1f - share) * h * R(0.9f, 1.2f), turn = start + k * 2.4f, lean = k == 0 ? 0f : R(10f, 32f);
                var from = k == 0 ? Vector3.zero : new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * height * R(0.07f, 0.15f);
                var turned = tilt * Quaternion.AngleAxis(lean, new Vector3(Mathf.Sin(turn), 0f, -Mathf.Cos(turn))) * Quaternion.Euler(0f, R(0f, 60f), 0f);
                const int Sides = 6;
                var ring = Enumerable.Range(0, Sides).Select(i => R(0.82f, 1.12f)).ToArray();
                Vector3 At(int i, float y, float r) => foot + tilt * from + turned * new Vector3(Mathf.Cos(i * Mathf.PI / 3f) * w * r * ring[i % Sides], y, Mathf.Sin(i * Mathf.PI / 3f) * w * r * ring[i % Sides]);
                var apex = foot + tilt * from + turned * new Vector3(R(-0.3f, 0.3f) * w, h, R(-0.3f, 0.3f) * w);
                var axis = foot + tilt * from + turned * Vector3.up * h * 0.4f;
                float shoulder = R(0.7f, 0.8f);
                for (int i = 0; i < Sides; i++)
                {
                    Vector3 a = At(i, -0.06f * h, 0.8f), b = At(i + 1, -0.06f * h, 0.8f), c = At(i, h * shoulder, 1f), d = At(i + 1, h * shoulder, 1f);
                    Vector3 mid = (a + b + c + d) * 0.25f, outward = mid - axis;
                    Facet(a, c, d, new Vector2(0f, 0f), new Vector2(0f, shoulder), new Vector2(1f, shoulder), outward);
                    Facet(a, d, b, new Vector2(0f, 0f), new Vector2(1f, shoulder), new Vector2(1f, 0f), outward);
                    Facet(c, apex, d, new Vector2(0f, shoulder), new Vector2(0.5f, 1f), new Vector2(1f, shoulder), outward + turned * Vector3.up * w);
                }
            }
            string name = $"Formation_Z{zone}_{root.childCount}";
            var mesh = Save(name, v, n, uv, null);
            var go = Show(name, root, mesh, CrystalMaterial(zone));
            go.layer = 0;
            var b0 = mesh.bounds;
            if (b0.max.y > -1.5f && NavMesh.SamplePosition(foot + up * height * 0.6f, out var near, 1.2f, NavMesh.AllAreas)) Debug.LogWarning($"SCENE3 {name} touche le passage en {near.position}");
            var tint = Tints[zone - 1].heart;
            Color.RGBToHSV(tint, out float hue, out float sat, out _);
            var glow = Color.HSVToRGB(hue, sat * 0.85f, 1f);
            lamps.Add(new Lamp { at = foot + up * height * 0.75f, color = glow, radius = Mathf.Clamp(height * 1.15f, 8f, 17f), power = 1f });
            lamps.Add(new Lamp { at = foot + up * height * 0.35f, color = glow, radius = Mathf.Clamp(height * 0.9f, 7f, 14f), power = 0.6f });
            Debug.Log($"SCENE3 {name} : {v.Count / 3} facettes, de {b0.min:0.0} à {b0.max:0.0}");
        }

        static Material CrystalMaterial(int zone)
        {
            string path = $"{Art}/Materials/M_Cristal_Geant_Z{zone}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/Cristal Geant")), path);
            m.SetColor("_BaseColor", Tints[zone - 1].tip);
            m.SetColor("_Coeur", Tints[zone - 1].heart);
            m.SetColor("_Pied", Tints[zone - 1].foot);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ rais

        /// <summary>Rai de lumière fondu, du haut vers le pied (aussi utilisé par SoleilPresBuilder).</summary>
        internal static void Beam(string name, Vector3 top, Vector3 foot, float a, float b, Color color, Transform root, string meshPath, Material material)
        {
            const int Sides = 20;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color>(); var t = new List<int>();
            var along = Quaternion.FromToRotation(Vector3.down, foot - top);
            for (int i = 0; i <= Sides; i++)
            {
                var side = along * new Vector3(Mathf.Cos(i * Mathf.PI * 2f / Sides), 0f, Mathf.Sin(i * Mathf.PI * 2f / Sides));
                v.Add(top + side * a); v.Add(foot + side * b);
                n.Add(side); n.Add(side);
                uv.Add(new Vector2((float)i / Sides, 0f)); uv.Add(new Vector2((float)i / Sides, 1f));
                c.Add(color); c.Add(color);
                if (i == Sides) break;
                int k = i * 2;
                t.AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
            }
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0);
            mesh.SetUVs(1, Enumerable.Repeat((foot - top).normalized, v.Count).ToList());
            var p = mesh.vertices; var q = mesh.triangles;                              // faces vers l'extérieur
            if (Vector3.Dot(Vector3.Cross(p[q[1]] - p[q[0]], p[q[2]] - p[q[0]]), n[0]) < 0f) mesh.triangles = q.Reverse().ToArray();
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, meshPath);
            Show(name, root, mesh, material);
        }

        static Material RayMaterial()
        {
            string path = Art + "/Materials/M_Rai_Grotte.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/Rai Grotte")), path);
            m.SetFloat("_Force", 0.5f);
            return m;
        }

        // ------------------------------------------------------------------ parois

        /// <summary>Lumières du décor existant : cascades, fleuve de lave, grands amas de cristaux, pourtour de l'arène.</summary>
        static void Around(List<Lamp> lamps)
        {
            var lava = new Color(1f, 0.36f, 0.09f);
            for (float x = -33f; x <= 33f; x += 5.5f)
                foreach (float z in new[] { 150.5f, 157f, 163.5f })
                    lamps.Add(new Lamp { at = new Vector3(x, -7f, z), color = lava, radius = 15f, power = 1f });
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled))
            {
                var b = r.bounds;
                string n = r.name;
                if ((n.StartsWith("ENV_Cascade_0") || n.StartsWith("AVN_Cascade_0")) && r.sharedMaterials.Any(m => m && m.name == "M_Chute_Grotte"))
                    for (float y = b.max.y - 1f; y > -14f; y -= 5f)
                        lamps.Add(new Lamp { at = new Vector3(b.center.x, y, b.center.z), color = new Color(0.3f, 0.66f, 1f), radius = 7.5f, power = 0.45f });
                var crystal = r.sharedMaterials.FirstOrDefault(m => m && m.name.StartsWith("M_Cristal_Z"));
                if (!crystal || r.GetComponentInParent<PuzzleZone>() || b.size.y < 2f || b.size.x > 6f || b.size.z > 6f) continue;
                int zone = Mathf.Clamp(crystal.name[crystal.name.Length - 1] - '0', 1, 7);
                Color.RGBToHSV(Tints[zone - 1].heart, out float h, out float s, out _);
                lamps.Add(new Lamp { at = b.center + Vector3.up * b.extents.y * 0.5f, color = Color.HSVToRGB(h, s * 0.8f, 1f), radius = 6f, power = 0.55f });
            }
            foreach (float z in new[] { 168f, 174f, 180f })                              // clair de lune sur les colonnes, avant l'arène
                foreach (float x in new[] { -6f, 6f })
                    lamps.Add(new Lamp { at = new Vector3(x, 12f, z), color = new Color(0.6f, 0.58f, 1f), radius = 9.5f, power = 0.75f });
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 0.2f;
                lamps.Add(new Lamp { at = new Vector3(Mathf.Cos(a) * 8f, 6.5f, 191f + Mathf.Sin(a) * 8f), color = new Color(0.66f, 0.68f, 1f), radius = 8.5f, power = 0.4f });
            }
        }

        static void Walls(List<Lamp> lamps)
        {
            string path = Art + "/Materials/M_Lumiere_Paroi.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat) AssetDatabase.CreateAsset(mat = new Material(Shader.Find("Chameleo/Lumiere Paroi")), path);
            int walls = 0, triangles = 0;
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None).Where(r => r.enabled && !r.GetComponentInParent<PuzzleZone>()).ToArray())
            {
                var source = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (!source || r.transform.root.name == RootName || r.name == HiddenPath || r.name.StartsWith("COL_") || r.name.StartsWith("Semis")) continue;
                var mats = r.sharedMaterials;
                var box = r.bounds;
                var near = lamps.Where(l => (box.ClosestPoint(l.at) - l.at).sqrMagnitude < l.radius * l.radius).ToArray();
                if (near.Length == 0 || !mats.Any(m => m && (m.name.StartsWith("M_Roche_Z") || m.name.StartsWith("M_Mousse")))) continue;
                var v = new List<Vector3>(); var c = new List<Color32>();
                var world = source.vertices.Select(r.transform.localToWorldMatrix.MultiplyPoint3x4).ToArray();
                for (int sub = 0; sub < source.subMeshCount; sub++)
                {
                    var m = mats[Mathf.Min(sub, mats.Length - 1)];
                    if (!m || !(m.name.StartsWith("M_Roche_Z") || m.name.StartsWith("M_Mousse")) || source.GetTopology(sub) != MeshTopology.Triangles) continue;
                    var t = source.GetTriangles(sub);
                    for (int i = 0; i < t.Length; i += 3) Split(world[t[i]], world[t[i + 1]], world[t[i + 2]], near, v, c, 0);
                }
                if (v.Count == 0) continue;
                var mesh = new Mesh { name = $"Paroi_{walls}", indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                var back = r.transform.worldToLocalMatrix;
                var index = new Dictionary<(Vector3, Color32), int>();
                var tv = new List<Vector3>(); var tc = new List<Color32>(); var ti = new List<int>();
                for (int i = 0; i < v.Count; i++)
                {
                    if (!index.TryGetValue((v[i], c[i]), out int at)) { index[(v[i], c[i])] = at = tv.Count; tv.Add(back.MultiplyPoint3x4(v[i])); tc.Add(c[i]); }
                    ti.Add(at);
                }
                mesh.SetVertices(tv); mesh.SetColors(tc); mesh.SetTriangles(ti, 0);
                mesh.RecalculateBounds();
                AssetDatabase.AddObjectToAsset(mesh, MeshPath);
                Show(OcclusionFader.WallLight, r.transform, mesh, mat);
                walls++;
                triangles += v.Count / 3;
            }
            Debug.Log($"SCENE3 parois : {walls} éclairées par {lamps.Count} lumières, {triangles} triangles");
        }

        /// <summary>Découpe la facette jusqu'à 2 m de côté là où une lumière l'atteint : une seule couche à dessiner, quel que soit le nombre de lumières.</summary>
        static void Split(Vector3 a, Vector3 b, Vector3 c, Lamp[] lamps, List<Vector3> v, List<Color32> colors, int depth)
        {
            Vector3 lo = Vector3.Min(a, Vector3.Min(b, c)), hi = Vector3.Max(a, Vector3.Max(b, c)), n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-8f) return;
            n.Normalize();
            var zone = new Bounds((lo + hi) * 0.5f, hi - lo);
            bool reached = false;
            foreach (var l in lamps) if ((zone.ClosestPoint(l.at) - l.at).sqrMagnitude < l.radius * l.radius && Vector3.Dot(l.at - a, n) > -2f) { reached = true; break; }
            if (!reached) return;
            float ab = (b - a).sqrMagnitude, bc = (c - b).sqrMagnitude, ca = (a - c).sqrMagnitude, most = Mathf.Max(ab, Mathf.Max(bc, ca));
            if (most > Edge * Edge && depth < 14)
            {
                if (most == ab) { var m = (a + b) * 0.5f; Split(a, m, c, lamps, v, colors, depth + 1); Split(m, b, c, lamps, v, colors, depth + 1); }
                else if (most == bc) { var m = (b + c) * 0.5f; Split(a, b, m, lamps, v, colors, depth + 1); Split(a, m, c, lamps, v, colors, depth + 1); }
                else { var m = (c + a) * 0.5f; Split(a, b, m, lamps, v, colors, depth + 1); Split(m, b, c, lamps, v, colors, depth + 1); }
                return;
            }
            Color ca1 = Lit(a, n, lamps), cb1 = Lit(b, n, lamps), cc1 = Lit(c, n, lamps);
            if (Mathf.Max(ca1.maxColorComponent, Mathf.Max(cb1.maxColorComponent, cc1.maxColorComponent)) < Faint) return;
            v.Add(a); v.Add(b); v.Add(c);
            colors.Add(ca1); colors.Add(cb1); colors.Add(cc1);
        }

        static Color Lit(Vector3 p, Vector3 n, Lamp[] lamps)
        {
            Color sum = Color.black;
            foreach (var l in lamps)
            {
                var to = l.at - p;
                float k = 1f - to.sqrMagnitude / (l.radius * l.radius);
                if (k <= 0f) continue;
                float face = Mathf.Clamp01((Vector3.Dot(to.normalized, n) + 0.25f) / 1.25f);
                sum += l.color * (k * k * face * l.power);
            }
            float top = sum.maxColorComponent;
            if (top > MaxPower) sum *= MaxPower / top;
            sum.a = 1f;
            return sum;
        }

        static Mesh Save(string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<Color32> c)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv);
            if (c != null) mesh.SetColors(c);
            mesh.SetTriangles(Enumerable.Range(0, v.Count).ToArray(), 0);
            mesh.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(mesh, MeshPath);
            return mesh;
        }

        internal static GameObject Show(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }
    }
}

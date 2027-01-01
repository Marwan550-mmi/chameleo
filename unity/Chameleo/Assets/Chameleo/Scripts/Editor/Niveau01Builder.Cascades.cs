using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Les trois grandes cascades de la map 1 (1er janvier 2027). Avant : une planche droite qui perçait le milieu de la paroi, dépassait en trait bleu
    /// sur l'herbe du plateau et tombait dans une boule blanche. Maintenant (choix de Radouan) : une ouverture taillée dans la roche, d'où l'eau
    /// sort et se déverse, de la même largeur jusqu'à la rivière, où elle mousse. Décor seul : aucun sol, aucune collision.
    /// </summary>
    public static partial class Niveau01Builder
    {
        /// <summary>Pose les nouvelles cascades dans la scène déjà construite, sans la reconstruire.</summary>
        [MenuItem("Chaméléo/3 g. Map 1 : retoucher les cascades (sans reconstruire)")]
        public static void RetouchFalls()
        {
            Niveau02Builder.genDir = GenDir;
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            PlaceFalls(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList());
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("NIVEAU01_CASCADES_DONE");
        }

        static void PlaceFalls(List<Transform> all)
        {
            float river = all.First(t => t.name == "FOR_Riviere").GetComponent<Renderer>().bounds.max.y;
            foreach (var id in new[] { "01", "02", "03" })
            {
                var fall = all.First(t => t.name == "FOR_Cascade_" + id);
                var cliff = all.First(t => t.name == "FOR_Falaise_Cascade_" + id).GetComponent<MeshFilter>();
                var mist = all.FirstOrDefault(t => t.name == $"FOR_Cascade_{id}_Brume");
                var whole = OriginalCliff(cliff.name);                            // toujours depuis la falaise intacte de Blender
                cliff.sharedMesh = whole;
                var box = cliff.GetComponent<Renderer>().bounds;
                float z = box.center.z, sill = box.max.y - 3.9f;
                var probe = new GameObject("Mesure").AddComponent<MeshCollider>();
                probe.transform.SetPositionAndRotation(cliff.transform.position, cliff.transform.rotation);
                probe.transform.localScale = cliff.transform.lossyScale;
                probe.sharedMesh = whole;
                Physics.SyncTransforms();
                float Front(float y, float side) => probe.Raycast(new Ray(new Vector3(box.max.x + 5f, y, side), Vector3.left), out var h, 60f) ? h.point.x : box.center.x;
                float Face(float y)
                {
                    float x = float.MinValue;
                    for (float s = -1f; s <= 1f; s += 0.25f) x = Mathf.Max(x, Front(y, z + s * FallHalf));
                    return x;
                }
                float lip = Face(sill + 0.1f);
                var carved = Carve(cliff, z, sill, Front, id);
                Object.DestroyImmediate(probe.gameObject);
                carved();

                // l'eau : du fond de la grotte à la rivière, même largeur partout
                float inside = lip - GrottoDepth + 0.4f, run = lip + 0.3f - inside;
                var path = new List<Vector3>();
                for (int i = 0; i <= 2; i++) path.Add(new Vector3(Mathf.Lerp(inside, lip - 0.5f, i / 2f), sill + 0.3f, z));
                path.Add(new Vector3(lip + 0.3f, sill + 0.2f, z));
                float outer = lip + 0.75f;
                for (int i = 0; i <= 4; i++) path.Add(new Vector3(outer + 0.2f * i, Mathf.Lerp(sill - 0.7f, river, i / 4f), z));
                Debug.Log($"NIVEAU01_CASCADE {id} : falaise {box.min:0.0} à {box.max:0.0}, seuil {sill:0.00}, bord {lip:0.00}, rivière {river:0.00} ; tracé " + string.Join(" ", path.Select(p => p.ToString("0.0"))));
                Niveau02Builder.Fall(fall, "M1_Chute_" + id, path.ToArray(), Vector3.forward, _ => FallHalf, 0.45f, TurquoiseFall(id, run, river));
                if (mist) Foam(mist, new Vector3(outer + 1.4f, river + 0.05f, z));      // une boule blanche devient une écume qui s'étale sur la rivière
            }
            var scroll = all.FirstOrDefault(t => t && t.name == "Defilement_M_Cascade");      // la nouvelle matière coule toute seule
            if (scroll) Object.DestroyImmediate(scroll.gameObject);
        }

        const float GrottoDepth = 3.4f;

        static Mesh OriginalCliff(string name) => AssetDatabase.LoadAllAssetsAtPath(AssetDatabase.GUIDToAssetPath("5bd0c98002ba4448c978effd49ab4114"))
            .OfType<GameObject>().Select(g => g.GetComponent<MeshFilter>()).First(m => m && m.name == name).sharedMesh;

        /// <summary>Contour de l'ouverture, vu de face (en travers, hauteur au-dessus du seuil), convexe.</summary>
        static readonly Vector2[] Mouth =
        {
            new Vector2(-2.3f, -0.15f), new Vector2(2.3f, -0.15f), new Vector2(2.42f, 0.75f), new Vector2(2.1f, 1.75f), new Vector2(1.35f, 2.5f),
            new Vector2(0.1f, 2.8f), new Vector2(-1.2f, 2.6f), new Vector2(-2.05f, 1.85f), new Vector2(-2.42f, 0.8f),
        };

        struct Corner { public Vector3 p, n; public Vector2 uv; }

        static Corner Mix(Corner a, Corner b, float t) => new Corner { p = Vector3.Lerp(a.p, b.p, t), n = Vector3.Lerp(a.n, b.n, t), uv = Vector2.Lerp(a.uv, b.uv, t) };

        /// <summary>
        /// Perce la paroi : la face avant est découpée selon le contour, une galerie s'enfonce dans la roche (de plus en plus sombre) et des pierres
        /// irrégulières, moussues sur le dessus, bordent l'ouverture.
        /// </summary>
        static System.Action Carve(MeshFilter cliff, float z, float sill, System.Func<float, float, float> front, string id)
        {
            var from = cliff.sharedMesh;
            var t = cliff.transform;
            var r = cliff.GetComponent<MeshRenderer>();
            var slots = r.sharedMaterials.Take(from.subMeshCount).ToList();
            int rock = Mathf.Max(0, slots.FindIndex(m => m && m.name.Contains("Roche"))), moss = slots.FindIndex(m => m && (m.name.Contains("Mousse") || m.name.Contains("Herbe")));
            if (moss < 0) moss = rock;
            var random = new System.Random(int.Parse(id) * 71);
            float Rand(float a, float b) => Mathf.Lerp(a, b, (float)random.NextDouble());
            bool mirror = id == "02";
            var outline = Mouth.Select(m => new Vector2(mirror ? -m.x : m.x, m.y)).ToList();
            if (mirror) outline.Reverse();
            Vector3[] v = from.vertices, n = from.normals;
            var uv = from.uv;
            var parts = new List<List<Corner>>();
            float uvArea = 0f, area = 0f, middle = r.bounds.center.x;
            for (int sub = 0; sub < from.subMeshCount; sub++)
            {
                var part = new List<Corner>();
                parts.Add(part);
                var tris = from.GetTriangles(sub);
                for (int i = 0; i < tris.Length; i += 3)
                {
                    var c = new Corner[3];
                    for (int k = 0; k < 3; k++) c[k] = new Corner { p = t.TransformPoint(v[tris[i + k]]), n = t.TransformDirection(n[tris[i + k]]), uv = uv.Length > 0 ? uv[tris[i + k]] : Vector2.zero };
                    var cross = Vector3.Cross(c[1].p - c[0].p, c[2].p - c[0].p);
                    if (sub == rock) { area += cross.magnitude; uvArea += Mathf.Abs((c[1].uv.x - c[0].uv.x) * (c[2].uv.y - c[0].uv.y) - (c[2].uv.x - c[0].uv.x) * (c[1].uv.y - c[0].uv.y)); }
                    if (cross.normalized.x < 0.15f || c.Max(q => q.p.x) < middle) { part.AddRange(c); continue; }
                    var rest = c.ToList();
                    for (int e = 0; e < outline.Count && rest.Count > 2; e++)
                    {
                        Vector2 a = outline[e], d = outline[(e + 1) % outline.Count] - a;
                        float Inside(Corner q) => d.x * (q.p.y - sill - a.y) - d.y * (q.p.z - z - a.x);        // positif : du côté de l'ouverture
                        List<Corner> outside = new List<Corner>(), inside = new List<Corner>();
                        for (int k = 0; k < rest.Count; k++)
                        {
                            Corner p = rest[k], q = rest[(k + 1) % rest.Count];
                            float sp = Inside(p), sq = Inside(q);
                            (sp >= 0f ? inside : outside).Add(p);
                            if (sp >= 0f == sq >= 0f) continue;
                            var cut = Mix(p, q, sp / (sp - sq));
                            inside.Add(cut); outside.Add(cut);
                        }
                        for (int k = 2; k < outside.Count; k++) part.AddRange(new[] { outside[0], outside[k - 1], outside[k] });
                        rest = inside;
                    }
                }
            }
            float scale = area > 0f ? Mathf.Sqrt(uvArea / area) : 1f;
            void Face(List<Corner> part, Vector3 a, Vector3 b, Vector3 c, Vector3 toward)
            {
                var normal = Vector3.Cross(b - a, c - a).normalized;
                if (Vector3.Dot(normal, toward) < 0f) { (b, c) = (c, b); normal = -normal; }
                Vector3 ab = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
                Vector2 Uv(Vector3 p) => scale * (ab.x >= ab.y && ab.x >= ab.z ? new Vector2(p.z, p.y) : ab.y >= ab.z ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y));
                foreach (var p in new[] { a, b, c }) part.Add(new Corner { p = p, n = normal, uv = Uv(p) });
            }
            // la galerie
            var walls = new List<Corner>(); var bottom = new List<Corner>();
            var heart = new Vector2(0f, 1.2f);
            Vector3 At(Vector2 q, float depth, float squeeze)
            {
                var k = heart + (q - heart) * squeeze;
                return new Vector3(front(sill + q.y, z + q.x) - depth, sill + k.y, z + k.x);
            }
            float[] depths = { 0f, 1.3f, GrottoDepth }, squeezes = { 1f, 0.97f, 0.84f };
            for (int ring = 0; ring + 1 < depths.Length; ring++)
                for (int e = 0; e < outline.Count; e++)
                {
                    Vector2 p = outline[e], q = outline[(e + 1) % outline.Count];
                    Vector3 a = At(p, depths[ring], squeezes[ring]), b = At(q, depths[ring], squeezes[ring]), c = At(q, depths[ring + 1], squeezes[ring + 1]), d = At(p, depths[ring + 1], squeezes[ring + 1]);
                    var axis = new Vector3((a.x + c.x) * 0.5f, sill + heart.y, z) - (a + b + c + d) * 0.25f;
                    Face(walls, a, b, c, axis); Face(walls, a, c, d, axis);
                }
            for (int e = 0; e < outline.Count; e++)
                Face(bottom, At(outline[e], GrottoDepth, 0.85f), At(outline[(e + 1) % outline.Count], GrottoDepth, 0.85f), new Vector3(front(sill + heart.y, z) - GrottoDepth, sill + heart.y, z), Vector3.right);
            // les pierres du pourtour
            void Stone(Vector3 at, Vector3 size)
            {
                float g = (1f + Mathf.Sqrt(5f)) / 2f;
                var ico = new[] { new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g), new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1) };
                var turn = Quaternion.Euler(Rand(0f, 360f), Rand(0f, 360f), Rand(0f, 360f));
                var w = ico.Select(q => at + Vector3.Scale(turn * q.normalized * Rand(0.9f, 1.08f), size)).ToArray();
                int[] f = { 0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8, 3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1 };
                for (int i = 0; i < f.Length; i += 3)
                {
                    Vector3 a = w[f[i]], b = w[f[i + 1]], c = w[f[i + 2]], away = (a + b + c) / 3f - at;
                    Face(parts[Vector3.Cross(b - a, c - a).normalized.y * Mathf.Sign(Vector3.Dot(Vector3.Cross(b - a, c - a), away)) > 0.62f ? moss : rock], a, b, c, away);
                }
            }
            for (int e = 0; e < outline.Count; e++)
            {
                Vector2 p = outline[e], q = outline[(e + 1) % outline.Count];
                if (p.y < 0f && q.y < 0f) continue;                                // le seuil reste libre : l'eau y passe
                int count = 1;
                for (int k = 0; k < count; k++)
                {
                    var m = Vector2.Lerp(p, q, (k + 0.5f) / count);
                    var o = m + (m - heart).normalized * Rand(0.3f, 0.45f);
                    float big = Rand(0.82f, 1.02f);
                    Stone(new Vector3(front(sill + o.y, z + o.x) + Rand(-0.3f, -0.12f), sill + o.y, z + o.x), new Vector3(big * 0.8f, big * Rand(0.78f, 0.95f), big));
                }
            }
            foreach (float side in new[] { -1f, 1f })                            // deux grosses pierres calent le seuil de part et d'autre de la chute
                Stone(new Vector3(front(sill - 0.35f, z + side * 2.65f) - 0.05f, sill - 0.35f, z + side * Rand(2.75f, 2.9f)), new Vector3(0.8f, 0.85f, 0.95f));
            parts.Add(walls); parts.Add(bottom);
            var mesh = new Mesh { name = cliff.name };
            var all = parts.SelectMany(p => p).ToList();
            if (all.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(all.Select(c => t.InverseTransformPoint(c.p)).ToList());
            mesh.SetNormals(all.Select(c => t.InverseTransformDirection(c.n).normalized).ToList());
            mesh.SetUVs(0, all.Select(c => c.uv).ToList());
            mesh.subMeshCount = parts.Count;
            int first = 0;
            for (int p = 0; p < parts.Count; p++) { mesh.SetTriangles(Enumerable.Range(first, parts[p].Count).ToArray(), p); first += parts[p].Count; }
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            Debug.Log($"NIVEAU01_GROTTE {id} : {string.Join(", ", slots.Select(m => m ? m.name : "?"))} ; roche {rock}, mousse {moss}, échelle {scale:0.000}, {all.Count / 3} triangles (avant {from.triangles.Length / 3})");
            return () =>
            {
                cliff.sharedMesh = Niveau02Builder.SaveMesh(mesh, "M1_" + cliff.name);
                r.sharedMaterials = slots.Concat(new[] { Shade(slots[rock], "M_Roche_Galerie", 0.5f), Shade(slots[rock], "M_Roche_Galerie_Fond", 0.12f) }).ToArray();
            };
        }

        /// <summary>La même roche, dans l'ombre de la galerie.</summary>
        static Material Shade(Material rock, string name, float light)
        {
            string path = $"{ArtDir}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(rock) { name = name }, path);
            var c = rock.GetColor("_BaseColor") * light;
            m.SetColor("_BaseColor", new Color(c.r * 0.85f, c.g, c.b * 1.05f, 1f));
            m.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        const float FallHalf = 2.2f;

        /// <summary>Écume du pied : disque posé sur la rivière, centré sous la chute ; UV en mètres (en travers, vers l'avant).</summary>
        static void Foam(Transform piece, Vector3 at)
        {
            const int Seg = 32;
            var size = new Vector2(3.9f, 2.9f);
            piece.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var k = piece.parent ? piece.parent.lossyScale : Vector3.one;
            piece.localScale = new Vector3(1f / k.x, 1f / k.y, 1f / k.z);
            var v = new List<Vector3> { at }; var uv = new List<Vector2> { Vector2.zero }; var tris = new List<int>();
            for (int i = 0; i < Seg; i++)
            {
                float a = i * Mathf.PI * 2f / Seg;
                var q = new Vector2(Mathf.Cos(a) * size.x, Mathf.Sin(a) * size.y);
                v.Add(at + new Vector3(q.y, 0f, q.x)); uv.Add(q);
                tris.AddRange(new[] { 0, 1 + i, 1 + (i + 1) % Seg });
            }
            var mesh = new Mesh();
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = $"{ArtDir}/Materials/M_Ecume_Pied.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/EcumePied")) { name = "M_Ecume_Pied" }, path);
            m.SetVector("_Size", size);
            m.SetFloat("_Wide", FallHalf);
            m.renderQueue = 2994;
            EditorUtility.SetDirty(m);
            Niveau02Builder.Dress(piece, Niveau02Builder.SaveMesh(mesh, "M1_" + piece.name), m);
            piece.gameObject.SetActive(true);
        }

        static Material TurquoiseFall(string id, float lip, float river)
        {
            string path = $"{ArtDir}/Materials/M_Chute_Foret_{id}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) AssetDatabase.CreateAsset(m = new Material(Shader.Find("Chameleo/CascadeGrotte")) { name = "M_Chute_Foret_" + id }, path);
            m.SetTexture("_Flux", AssetDatabase.LoadAssetAtPath<Texture2D>(ChameleoSetup.Root + "/Art/Niveau02/Textures/T_Nappe_Flux.png"));
            m.SetColor("_Deep", new Color(0.08f, 0.52f, 0.6f));
            m.SetColor("_Body", new Color(0.36f, 0.85f, 0.88f));
            m.SetColor("_Foam", new Color(0.93f, 1f, 1f));
            m.SetFloat("_Alpha", 0.95f);
            m.SetFloat("_Speed", 0.5f);
            m.SetFloat("_FootTop", -100f);
            m.SetFloat("_FootEnd", -120f);
            m.SetFloat("_Repeat", 0.8f);
            m.SetFloat("_Edge", 1.6f);
            m.SetFloat("_LipAt", lip);
            m.SetFloat("_Splash", river);
            m.renderQueue = 2995;                                               // après la rivière et son écume, avant les panneaux (la combinaison du Gardien se lit devant)
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}

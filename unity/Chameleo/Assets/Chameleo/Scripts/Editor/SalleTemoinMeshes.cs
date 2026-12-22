using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using static Chameleo.EditorTools.Niveau02Builder;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Maillages fabriqués de la salle témoin : blocs aux UV en mètres (les textures de la refonte gardent leur échelle sur un sol de
    /// 50 m comme sur une dalle), touffes de hautes herbes, fissures, symboles gravés (feuille, goutte, soleil, lune), arbres simples.
    /// </summary>
    internal static class SalleTemoinMeshes
    {
        static readonly Dictionary<string, Mesh> blocks = new Dictionary<string, Mesh>();

        internal static void Reset() => blocks.Clear();

        /// <summary>Triangle orienté vers <paramref name="n"/> (Unity : faces avant dans le sens horaire).</summary>
        static void Tri(List<int> t, List<Vector3> v, int a, int b, int c, Vector3 n)
        {
            if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), n) >= 0f) t.AddRange(new[] { a, b, c });
            else t.AddRange(new[] { a, c, b });
        }

        static Mesh Finish(Mesh m, List<Vector3> v, List<int> t, List<Vector2> uv = null, bool normals = true)
        {
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            if (uv != null) m.SetUVs(0, uv);
            if (normals) m.RecalculateNormals();
            m.RecalculateBounds();
            if (uv != null) m.RecalculateTangents();
            return m;
        }

        // ------------------------------------------------------------------ blocs

        internal static Mesh Block(Vector3 s)
        {
            string key = string.Format(CultureInfo.InvariantCulture, "{0:0.##}x{1:0.##}x{2:0.##}", s.x, s.y, s.z);
            if (blocks.TryGetValue(key, out var cached) && cached) return cached;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            var normals = new List<Vector3>();
            void Face(Vector3 n, Vector3 u, Vector3 w, float du, float dw)
            {
                Vector3 c = Vector3.Scale(n, s) * 0.5f, hu = u * du * 0.5f, hw = w * dw * 0.5f;
                int b = v.Count;
                v.AddRange(new[] { c - hu - hw, c + hu - hw, c + hu + hw, c - hu + hw });
                uv.AddRange(new[] { Vector2.zero, new Vector2(du, 0f), new Vector2(du, dw), new Vector2(0f, dw) });
                normals.AddRange(new[] { n, n, n, n });
                Tri(t, v, b, b + 1, b + 2, n);
                Tri(t, v, b, b + 2, b + 3, n);
            }
            Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y);
            Face(Vector3.left, Vector3.forward, Vector3.up, s.z, s.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
            Face(Vector3.down, Vector3.right, Vector3.forward, s.x, s.z);
            Face(Vector3.forward, Vector3.right, Vector3.up, s.x, s.y);
            Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y);
            var m = new Mesh { name = "Bloc_" + key };
            Finish(m, v, t, uv, false);
            m.SetNormals(normals);
            m.RecalculateTangents();
            return blocks[key] = SaveMesh(m, "Bloc_" + key.Replace('.', 'p'));
        }

        /// <summary>Bloc texturé à l'échelle du monde, avec sa boîte de collision.</summary>
        internal static GameObject WorldBox(string name, Transform parent, Vector3 center, Vector3 size, Material mat, int layer, bool collider = true, Quaternion? rot = null)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(center, rot ?? Quaternion.identity);
            go.layer = layer;
            go.GetComponent<MeshFilter>().sharedMesh = Block(size);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<BoxCollider>().size = size;
            return go;
        }

        internal static GameObject Show(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = scale;
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        // ------------------------------------------------------------------ végétation

        /// <summary>Touffe de hautes herbes : brins effilés et penchés, une seule géométrie (un seul appel de rendu).</summary>
        internal static Mesh GrassTuft(int seed, float radius, int blades = 46)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i < blades; i++)
            {
                float a = R() * Mathf.PI * 2f, d = Mathf.Sqrt(R()) * radius;
                var root = new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                float yaw = R() * Mathf.PI, h = Mathf.Lerp(0.85f, 1.45f, R()), w = Mathf.Lerp(0.09f, 0.15f, R());
                var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var lean = (root.normalized * 0.6f + new Vector3(R() - 0.5f, 0f, R() - 0.5f)) * Mathf.Lerp(0.15f, 0.4f, R());
                int b = v.Count;
                v.Add(root - side * w);
                v.Add(root + side * w);
                v.Add(root + lean * 0.35f + Vector3.up * h * 0.55f - side * w * 0.6f);
                v.Add(root + lean * 0.35f + Vector3.up * h * 0.55f + side * w * 0.6f);
                v.Add(root + lean + Vector3.up * h);
                var n = Vector3.Cross(side, Vector3.up);
                Tri(t, v, b, b + 1, b + 3, n);
                Tri(t, v, b, b + 3, b + 2, n);
                Tri(t, v, b + 2, b + 3, b + 4, n);
            }
            return SaveMesh(Finish(new Mesh { name = "Touffe_" + seed }, v, t), "Touffe_Herbes_" + seed);
        }

        /// <summary>Arbre simple : tronc légèrement penché et houppier de plusieurs boules.</summary>
        internal static void Tree(string name, Transform parent, Vector3 foot, float height, Material bark, Material leaves, System.Random rng)
        {
            float R() => (float)rng.NextDouble();
            var root = new GameObject(name).transform;
            root.SetParent(parent);
            root.position = foot;
            float trunk = Mathf.Lerp(0.35f, 0.55f, R());
            var tilt = Quaternion.Euler(R() * 6f - 3f, R() * 360f, R() * 6f - 3f);
            Prim(PrimitiveType.Cylinder, "Tronc", root, foot + tilt * Vector3.up * height * 0.3f, new Vector3(trunk, height * 0.3f, trunk), bark, ground, false, tilt);
            Vector3 crown = foot + tilt * Vector3.up * height * 0.62f;
            int lobes = 3 + rng.Next(3);
            for (int i = 0; i < lobes; i++)
            {
                var off = new Vector3(R() - 0.5f, R() * 0.6f, R() - 0.5f) * height * 0.32f;
                float s = height * Mathf.Lerp(0.3f, 0.44f, R());
                Prim(PrimitiveType.Sphere, "Feuillage_" + i, root, crown + off, new Vector3(s, s * 0.8f, s), leaves, ground, false);
            }
        }

        // ------------------------------------------------------------------ fissures et symboles

        /// <summary>Fissures d'une dalle : lignes brisées qui rayonnent d'un point, posées à plat (face vers le haut).</summary>
        internal static Mesh Cracks(int seed, float half, float widest = 0.06f, float reach = 1f, string prefix = "Fissures_")
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var v = new List<Vector3>();
            var t = new List<int>();
            var origin = new Vector3((R() - 0.5f) * half * 0.6f, 0f, (R() - 0.5f) * half * 0.6f);
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f + R() * 0.6f;
                Vector3 p = origin, dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float width = widest;
                for (int s = 0; s < 4; s++)
                {
                    dir = Quaternion.Euler(0f, (R() - 0.5f) * 60f, 0f) * dir;
                    Vector3 q = p + dir * (Mathf.Lerp(0.15f, 0.28f, R()) * reach);
                    q.x = Mathf.Clamp(q.x, -half, half);
                    q.z = Mathf.Clamp(q.z, -half, half);
                    Vector3 side = Vector3.Cross(Vector3.up, (q - p).normalized) * width * 0.5f;
                    int b = v.Count;
                    v.AddRange(new[] { p - side, p + side, q + side * 0.6f, q - side * 0.6f });
                    Tri(t, v, b, b + 1, b + 2, Vector3.up);
                    Tri(t, v, b, b + 2, b + 3, Vector3.up);
                    p = q;
                    width *= 0.7f;
                }
            }
            return SaveMesh(Finish(new Mesh { name = prefix + seed }, v, t), prefix + seed);
        }

        /// <summary>Symbole plat (plan XY, face vers -Z), environ un mètre : 0 feuille, 1 goutte, 2 soleil, 3 lune.</summary>
        internal static Mesh Symbol(int s)
        {
            if (s == 3) return Crescent();
            var outline = new List<Vector2>();
            const int N = 24;
            switch (s)
            {
                case 0:   // feuille : deux arcs pointus, inclinée
                    for (int i = 0; i <= N; i++) outline.Add(Rot(new Vector2(-0.5f + i / (float)N, 0.27f * Mathf.Sin(Mathf.PI * i / N)), 35f));
                    for (int i = N - 1; i > 0; i--) outline.Add(Rot(new Vector2(-0.5f + i / (float)N, -0.27f * Mathf.Sin(Mathf.PI * i / N)), 35f));
                    break;
                case 1:   // goutte : pointe en haut, ventre rond
                    outline.Add(new Vector2(0f, 0.5f));
                    for (int i = 0; i <= N; i++)
                    {
                        float a = Mathf.Deg2Rad * Mathf.Lerp(30f, -210f, i / (float)N);
                        outline.Add(new Vector2(Mathf.Cos(a) * 0.32f, -0.15f + Mathf.Sin(a) * 0.32f));
                    }
                    break;
                default:  // soleil : étoile à seize pointes
                    for (int i = 0; i < 16; i++)
                    {
                        float a = i * Mathf.PI / 8f;
                        outline.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (i % 2 == 0 ? 0.5f : 0.3f));
                    }
                    break;
            }
            Vector2 centre = Vector2.zero;
            foreach (var p in outline) centre += p;
            centre /= outline.Count;
            var v = new List<Vector3> { centre };
            var t = new List<int>();
            foreach (var p in outline) v.Add(p);
            for (int i = 0; i < outline.Count; i++) Tri(t, v, 0, 1 + i, 1 + (i + 1) % outline.Count, Vector3.back);
            return SaveMesh(Finish(new Mesh { name = "Symbole_" + s }, v, t), "Symbole_" + s);
        }

        /// <summary>Lune : croissant entre l'arc extérieur et un arc intérieur décalé, de pointe à pointe.</summary>
        static Mesh Crescent()
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            const int N = 24;
            var inner = new Vector2(0.25f, 0f);
            float innerR = Vector2.Distance(inner, new Vector2(0.225f, 0.39f));
            float a0 = Mathf.Atan2(0.39f, 0.225f - inner.x);
            for (int i = 0; i <= N; i++)
            {
                float k = i / (float)N;
                float outer = Mathf.Lerp(60f, 300f, k) * Mathf.Deg2Rad;
                float inn = Mathf.Lerp(a0, Mathf.PI * 2f - a0, k);
                v.Add(new Vector2(Mathf.Cos(outer), Mathf.Sin(outer)) * 0.45f);
                v.Add(inner + new Vector2(Mathf.Cos(inn), Mathf.Sin(inn)) * innerR);
                if (i == 0) continue;
                int b = v.Count - 4;
                Tri(t, v, b, b + 2, b + 3, Vector3.back);
                Tri(t, v, b, b + 3, b + 1, Vector3.back);
            }
            return SaveMesh(Finish(new Mesh { name = "Symbole_3" }, v, t), "Symbole_3");
        }

        static Vector2 Rot(Vector2 p, float deg)
        {
            float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector2(p.x * c - p.y * s, p.x * s + p.y * c);
        }
    }
}

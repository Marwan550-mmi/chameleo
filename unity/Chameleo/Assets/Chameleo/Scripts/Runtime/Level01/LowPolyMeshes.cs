using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level01
{
    /// <summary>
    /// Maillages facettés créés au lancement, dans le style bas-poly de la grande forêt : rochers bosselés (icosaèdre subdivisé et
    /// cabossé, faces plates) et cristaux à six pans. Ils habillent le gardien de pierre et le bloc de Caléo (palier 7) sans aucun
    /// fichier de maillage à importer. Même graine, même forme : le rendu est identique d'une partie à l'autre.
    /// </summary>
    public static class LowPolyMeshes
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        /// <summary>Rocher de 1 m de diamètre environ, centré sur l'origine ; <paramref name="bumps"/> : relief des facettes (0 : sphère).</summary>
        public static Mesh Rock(int seed, float bumps = 0.18f)
        {
            string key = $"roc{seed}_{bumps}";
            if (cache.TryGetValue(key, out var cached) && cached) return cached;
            var verts = new List<Vector3>();
            var faces = new List<int>();
            Icosahedron(verts, faces);
            Subdivide(verts, faces);
            var random = new System.Random(seed);
            for (int i = 0; i < verts.Count; i++)
            {
                float k = 1f + bumps * ((float)random.NextDouble() * 2f - 1f);
                verts[i] = verts[i].normalized * 0.5f * k;
            }
            return cache[key] = Flat("Rocher_" + seed, verts, faces);
        }

        /// <summary>Cristal à six pans, base à l'origine, pointe en +Y ; 1 m de haut, 0,36 m de large.</summary>
        public static Mesh Crystal()
        {
            const string key = "cristal";
            if (cache.TryGetValue(key, out var cached) && cached) return cached;
            const int sides = 6;
            const float r = 0.18f, body = 0.72f;
            var verts = new List<Vector3>();
            var faces = new List<int>();
            Vector3 Ring(int i, float y) { float a = i * Mathf.PI * 2f / sides; return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            void Tri(Vector3 a, Vector3 b, Vector3 c) { faces.Add(verts.Count); verts.Add(a); faces.Add(verts.Count); verts.Add(b); faces.Add(verts.Count); verts.Add(c); }
            var top = new Vector3(0f, 1f, 0f);
            for (int i = 0; i < sides; i++)
            {
                Vector3 a0 = Ring(i, 0f), a1 = Ring(i + 1, 0f), b0 = Ring(i, body), b1 = Ring(i + 1, body);
                Tri(a0, b0, b1); Tri(a0, b1, a1);
                Tri(b0, top, b1);
                Tri(a1, Vector3.zero, a0);
            }
            var m = new Mesh { name = "Cristal_Gardien" };
            m.SetVertices(verts);
            m.SetTriangles(faces, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return cache[key] = m;
        }

        /// <summary>Chaque triangle a ses propres sommets : normales plates, facettes nettes comme le reste du décor.</summary>
        static Mesh Flat(string name, List<Vector3> verts, List<int> faces)
        {
            var v = new List<Vector3>(faces.Count);
            var t = new List<int>(faces.Count);
            for (int i = 0; i < faces.Count; i += 3)
            {
                Vector3 a = verts[faces[i]], b = verts[faces[i + 1]], c = verts[faces[i + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), a + b + c) < 0f) (b, c) = (c, b);   // face tournée vers l'extérieur
                v.Add(a); v.Add(b); v.Add(c);
                t.Add(i); t.Add(i + 1); t.Add(i + 2);
            }
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        static void Icosahedron(List<Vector3> v, List<int> f)
        {
            float p = (1f + Mathf.Sqrt(5f)) * 0.5f;
            v.AddRange(new[]
            {
                new Vector3(-1, p, 0), new Vector3(1, p, 0), new Vector3(-1, -p, 0), new Vector3(1, -p, 0),
                new Vector3(0, -1, p), new Vector3(0, 1, p), new Vector3(0, -1, -p), new Vector3(0, 1, -p),
                new Vector3(p, 0, -1), new Vector3(p, 0, 1), new Vector3(-p, 0, -1), new Vector3(-p, 0, 1),
            });
            f.AddRange(new[]
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            });
        }

        /// <summary>Une subdivision : chaque triangle en quatre (les milieux d'arêtes sont partagés, le relief reste continu).</summary>
        static void Subdivide(List<Vector3> v, List<int> f)
        {
            var mid = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (mid.TryGetValue(key, out int i)) return i;
                v.Add((v[a] + v[b]) * 0.5f);
                return mid[key] = v.Count - 1;
            }
            var result = new List<int>(f.Count * 4);
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                result.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            f.Clear();
            f.AddRange(result);
        }
    }
}

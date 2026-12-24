using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Canopee
{
    /// <summary>Nervures peintes sur le grand lotus du palier 4 : son dessus était un aplat vert, sans rien de la finesse des autres feuilles.</summary>
    public static class NervuresLotus
    {
        const int Ribs = 11;
        const float Notch = 1.7f, NotchHalf = 0.3f, Lift = 0.075f, Heart = 0.06f, Tip = 0.9f, Width = 0.15f;       // l'échancrure de la feuille : même angle que le modèle
        static readonly Color Vein = new Color(0.86f, 1f, 0.62f, 0.5f), Shade = new Color(0.02f, 0.3f, 0.2f, 0.2f);

        public static void Draw(Transform lotus, float radius)
        {
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            float step = (2f * Mathf.PI - 2f * NotchHalf) / Ribs;
            for (int i = 0; i < Ribs; i++)
            {
                float from = Notch + NotchHalf + i * step, mid = from + step * 0.5f;
                if (i % 2 == 0) Facet(verts, cols, tris, from, from + step, radius * Tip);                       // un quartier sur deux, un peu plus sombre
                Rib(verts, cols, tris, At(mid, radius * Heart), At(mid, radius * Tip), Width);
                foreach (float side in new[] { -1f, 1f })
                    Rib(verts, cols, tris, At(mid, radius * 0.5f), At(mid + side * step * 0.36f, radius * 0.84f), Width * 0.55f);
            }
            var go = new GameObject("Nervures", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(lotus, false);
            var mesh = new Mesh { name = "Nervures_Lotus" };
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var body = go.GetComponent<MeshRenderer>();
            body.sharedMaterial = new Material(MaterialLibrary.VertexColor(false)) { name = "M_Nervures_Lotus", renderQueue = (int)RenderQueue.Transparent - 20 };   // sous les marques de danger
            body.shadowCastingMode = ShadowCastingMode.Off;
            body.receiveShadows = false;
        }

        static Vector3 At(float angle, float r) => new Vector3(Mathf.Cos(angle) * r, Lift, Mathf.Sin(angle) * r);

        static void Facet(List<Vector3> verts, List<Color> cols, List<int> tris, float a, float b, float r)
        {
            Add(verts, cols, tris, Shade, At(a, 0f), At((a + b) * 0.5f, r), At(a, r));
            Add(verts, cols, tris, Shade, At(a, 0f), At(b, r), At((a + b) * 0.5f, r));
        }

        /// <summary>Un trait qui s'affine jusqu'à la pointe.</summary>
        static void Rib(List<Vector3> verts, List<Color> cols, List<int> tris, Vector3 from, Vector3 to, float width)
        {
            Vector3 side = Vector3.Cross(Vector3.up, (to - from).normalized) * (width * 0.5f);
            Add(verts, cols, tris, Vein, from - side + Vector3.up * 0.005f, to + Vector3.up * 0.005f, from + side + Vector3.up * 0.005f);
        }

        static void Add(List<Vector3> verts, List<Color> cols, List<int> tris, Color c, params Vector3[] points)
        {
            foreach (var p in points) { tris.Add(verts.Count); verts.Add(p); cols.Add(c); }
        }
    }
}

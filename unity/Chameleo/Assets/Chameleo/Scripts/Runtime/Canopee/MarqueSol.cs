using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Couloir rouge posé au sol là où une branche va tomber (palier 4) : il se remplit, plein, elle tombe. Réutilisé d'une chute à l'autre.
    /// </summary>
    public class MarqueSol : MonoBehaviour
    {
        const float Lift = 0.14f, FadeRate = 5f;
        static readonly Color Red = new Color(1f, 0.1f, 0.04f);
        static readonly int TintId = Shader.PropertyToID("_BaseColor");

        Mesh mesh;
        MeshRenderer body;
        Material owned;
        MaterialPropertyBlock block;
        float shown, wanted, fill = -1f;

        public static MarqueSol Create(Transform parent)
        {
            var go = new GameObject("Marque_Danger", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var m = go.AddComponent<MarqueSol>();
            m.mesh = new Mesh { name = go.name };
            go.GetComponent<MeshFilter>().sharedMesh = m.mesh;
            m.body = go.GetComponent<MeshRenderer>();
            m.body.shadowCastingMode = ShadowCastingMode.Off;
            m.body.receiveShadows = false;
            m.owned = new Material(MaterialLibrary.VertexColor(false)) { name = "M_Marque_Danger" };
            m.body.sharedMaterial = m.owned;
            m.block = new MaterialPropertyBlock();
            m.body.enabled = false;
            return m;
        }

        void OnDestroy()
        {
            Destroy(mesh);
            if (owned) Destroy(owned);
        }

        public void Hide() => wanted = 0f;

        /// <summary>Couloir d'une chute : départ, direction, demi-largeur, longueur ; il se remplit jusqu'au départ (0 → 1).</summary>
        public void Lane(Vector3 origin, Vector3 dir, float half, float length, float k)
        {
            transform.SetPositionAndRotation(origin + Vector3.up * Lift, Quaternion.LookRotation(dir));
            transform.localScale = Vector3.one;
            wanted = 1f;
            if (Mathf.Abs(k - fill) < 0.02f) return;
            fill = k;
            Clear();
            const float Edge = 0.28f;
            float full = Mathf.Max(0.05f, length * k);
            Quad(-half, half, 0f, full, A(0.55f));
            Quad(-half, half, full, length, A(0.18f));
            Quad(-half - Edge, -half, 0f, length, A(0.95f));
            Quad(half, half + Edge, 0f, length, A(0.95f));
            Quad(-half - Edge, half + Edge, length, length + Edge, A(0.95f));
            Upload();
        }

        static void Quad(float x0, float x1, float z0, float z1, Color c)
        {
            int i = verts.Count;
            Point(new Vector3(x0, 0f, z0), c); Point(new Vector3(x0, 0f, z1), c); Point(new Vector3(x1, 0f, z1), c); Point(new Vector3(x1, 0f, z0), c);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        void Update()
        {
            shown = Mathf.MoveTowards(shown, wanted, Time.deltaTime * FadeRate);
            body.enabled = shown > 0.01f;
            if (!body.enabled) return;
            block.SetColor(TintId, new Color(1f, 1f, 1f, shown * (0.8f + 0.2f * Cue.Breath(9f))));
            body.SetPropertyBlock(block);
        }

        // ------------------------------------------------------------------ maillages

        static readonly List<Vector3> verts = new List<Vector3>();
        static readonly List<Vector2> uvs = new List<Vector2>();
        static readonly List<Color> cols = new List<Color>();
        static readonly List<int> tris = new List<int>();

        static void Point(Vector3 p, Color c)
        {
            verts.Add(p);
            uvs.Add(new Vector2(p.x, p.z));
            cols.Add(c);
        }

        static void Clear()
        {
            verts.Clear();
            uvs.Clear();
            cols.Clear();
            tris.Clear();
        }

        void Upload()
        {
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
        }

        static Color A(float alpha) => new Color(Red.r, Red.g, Red.b, alpha);
    }
}

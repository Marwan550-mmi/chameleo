using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level03
{
    /// <summary>
    /// Veine de lumière incrustée dans la voie : elle dort devant l'équipe et s'allume, palier après palier, jusqu'au cœur de la grotte.
    /// Blanc doré, la couleur de « tout le monde » : jamais celle d'un pouvoir. Un seul maillage par palier.
    /// </summary>
    public class LightVein : MonoBehaviour
    {
        const float Step = 2.1f, Long = 0.34f, Wide = 0.11f, Lift = 0.065f, Dormant = 0.16f, FadeIn = 0.7f;
        static readonly Color Everyone = new Color(1f, 0.9f, 0.62f);
        [System.Serializable] public class Reach { public PuzzleZone zone; public Vector3[] points = new Vector3[0]; }
        public Reach[] reaches = new Reach[0];
        class Lit { public PuzzleZone zone; public Material m; public float k = -1f; }
        readonly List<Lit> lines = new List<Lit>();

        void Start()
        {
            foreach (var reach in reaches)
            {
                var mesh = Diamonds(reach.points);
                if (!mesh) continue;
                var go = new GameObject("Veine_" + reach.zone.index, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = mesh;
                var m = new Material(MaterialLibrary.Unlit(Everyone));
                MaterialLibrary.MakeTransparent(m, false);
                var r = go.GetComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                lines.Add(new Lit { zone = reach.zone, m = m });
            }
        }

        static Mesh Diamonds(Vector3[] pts)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i + 1 < pts.Length; i++)
            {
                Vector3 d = pts[i + 1] - pts[i];
                float length = d.magnitude;
                d.y = 0f;
                d.Normalize();
                Vector3 side = Vector3.Cross(Vector3.up, d);
                for (float s = Step * 0.5f; s < length; s += Step)
                {
                    Vector3 p = Vector3.Lerp(pts[i], pts[i + 1], s / length);
                    if (!Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 2.4f, Layers.SolidMask, QueryTriggerInteraction.Ignore) || hit.normal.y < 0.9f) continue;
                    p = hit.point + Vector3.up * Lift;
                    int n = v.Count;
                    v.Add(p - d * Long); v.Add(p - side * Wide); v.Add(p + d * Long); v.Add(p + side * Wide);
                    t.AddRange(new[] { n, n + 1, n + 2, n, n + 2, n + 3 });
                }
            }
            if (v.Count == 0) return null;
            var m = new Mesh { name = "Veine_De_Lumiere" };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        void Update()
        {
            foreach (var l in lines)
            {
                float want = l.zone.IsComplete ? 1f : 0f;
                float k = l.k < 0f ? want : Mathf.MoveTowards(l.k, want, Time.deltaTime * FadeIn);
                if (Mathf.Approximately(k, l.k)) continue;
                l.k = k;
                l.m.SetColor("_BaseColor", new Color(Everyone.r, Everyone.g, Everyone.b, Mathf.Lerp(Dormant, 0.85f, k)));
            }
        }

        void OnDestroy() { foreach (var l in lines) if (l.m) Destroy(l.m); }
    }
}

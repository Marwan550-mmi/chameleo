using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Signes posés au sol pendant le combat : cible d'une attaque (un anneau qui se remplit : plein, elle tombe), secteur balayé par
    /// la queue, flaque de venin. Réutilisés d'une attaque à l'autre.
    /// </summary>
    public class MarqueSol : MonoBehaviour
    {
        const int Segments = 48;
        const float Lift = 0.14f, FadeRate = 5f, FloodDepth = 0.5f;
        static readonly Color Red = new Color(1f, 0.1f, 0.04f);
        static readonly int TintId = Shader.PropertyToID("_BaseColor");

        Mesh mesh;
        MeshRenderer body;
        Material owned;
        MaterialPropertyBlock block;
        float shown, wanted, fill = -1f;
        public bool IsPool { get; private set; }
        public float Radius { get; private set; }
        public bool Free => wanted <= 0f && shown <= 0.01f;

        /// <summary>Avec un matériau de venin : une flaque ; sinon : une marque rouge.</summary>
        public static MarqueSol Create(Transform parent, Material venom)
        {
            var go = new GameObject(venom ? "Flaque_Venin" : "Marque_Danger", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            var m = go.AddComponent<MarqueSol>();
            m.IsPool = venom;
            m.mesh = new Mesh { name = go.name };
            go.GetComponent<MeshFilter>().sharedMesh = m.mesh;
            m.body = go.GetComponent<MeshRenderer>();
            m.body.shadowCastingMode = ShadowCastingMode.Off;
            m.body.receiveShadows = false;
            m.owned = venom ? null : new Material(MaterialLibrary.VertexColor(false)) { name = "M_Marque_Danger" };
            m.body.sharedMaterial = venom ? venom : m.owned;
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

        /// <summary>Disparaît sans se rétracter (marée déjà retirée).</summary>
        public void Vanish() => wanted = shown = 0f;

        /// <summary>Cible ronde ; <paramref name="k"/> de 0 à 1 : le disque intérieur se remplit jusqu'à l'impact.</summary>
        public void Circle(Vector3 at, float radius, float k)
        {
            transform.SetPositionAndRotation(at + Vector3.up * Lift, Quaternion.identity);
            transform.localScale = Vector3.one * radius;
            Radius = radius;
            wanted = 1f;
            if (Mathf.Abs(k - fill) < 0.01f) return;
            fill = k;
            BuildDisc(k);
        }

        /// <summary>Flaque de venin : elle s'étale, puis se retire avec <see cref="Hide"/>.</summary>
        public void Pool(Vector3 at, float radius)
        {
            transform.SetPositionAndRotation(at + Vector3.up * Lift * 0.7f, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            Radius = radius;
            wanted = 1f;
            shown = 0.02f;
            BuildPool(radius);
        }

        /// <summary>Le venin noie le bord du terrain, de <paramref name="inner"/> à <paramref name="outer"/> : il ne reste que le milieu.</summary>
        public void Flood(Vector3 at, float inner, float outer)
        {
            transform.SetPositionAndRotation(at + Vector3.up * Lift * 0.7f, Quaternion.identity);
            transform.localScale = Vector3.one;
            Radius = outer;
            float deep = FloodDepth * Mathf.Clamp01((outer - inner) / 4f);
            shown = wanted = 1f;
            Clear();
            foreach (var (r, foam, alpha) in new[] { (inner, 1f, 0f), (inner + 0.12f, 1f, 1f), (inner + 0.6f, 0.9f, 1f), (inner + 1.3f, 0f, 1f), (outer - 0.4f, 0f, 1f), (outer, 1f, 0f) }) Arc(r, 0f, 360f, new Color(foam, 0f, 0f, alpha));
            for (int i = 0; i < verts.Count; i++)
            {
                float a = Mathf.Atan2(verts[i].z, verts[i].x);
                verts[i] *= 1f + 0.025f * Mathf.Sin(a * 5f) + 0.015f * Mathf.Sin(a * 11f + 1f);
                if (i > 2 * Segments + 1) verts[i] += Vector3.up * deep;                       // une nappe épaisse : l'herbe et les fleurs du bord y sont noyées
            }
            Upload();
        }

        /// <summary>Secteur balayé : origine, direction du milieu, demi-angle, longueur.</summary>
        public void Sector(Vector3 origin, Vector3 middle, float half, float length)
        {
            transform.SetPositionAndRotation(origin + Vector3.up * Lift, Quaternion.LookRotation(middle));
            transform.localScale = Vector3.one;
            Radius = length;
            wanted = 1f;
            fill = -1f;
            BuildSector(half, length);
        }

        /// <summary>Couloir d'une charge : départ, direction, demi-largeur, longueur ; il se remplit jusqu'au départ (0 → 1).</summary>
        public void Lane(Vector3 origin, Vector3 dir, float half, float length, float k)
        {
            transform.SetPositionAndRotation(origin + Vector3.up * Lift, Quaternion.LookRotation(dir));
            transform.localScale = Vector3.one;
            Radius = half;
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
            shown = Mathf.MoveTowards(shown, wanted, Time.deltaTime * (IsPool ? 1.6f : FadeRate));
            body.enabled = shown > 0.01f;
            if (!body.enabled) return;
            if (IsPool) { transform.localScale = Vector3.one * Cue.Pop(shown); return; }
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

        /// <summary>Arc de points, relié au précédent (sauf le premier).</summary>
        static void Arc(float r, float from, float to, Color c)
        {
            int start = verts.Count;
            for (int i = 0; i <= Segments; i++)
            {
                float a = Mathf.Lerp(from, to, i / (float)Segments) * Mathf.Deg2Rad;
                Point(new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r), c);
            }
            int before = start - Segments - 1;
            if (before < 0) return;
            for (int i = 0; i < Segments; i++)
            {
                tris.Add(before + i); tris.Add(start + i); tris.Add(before + i + 1);
                tris.Add(before + i + 1); tris.Add(start + i); tris.Add(start + i + 1);
            }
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

        void BuildDisc(float k)
        {
            Clear();
            float inner = Mathf.Clamp(k, 0.02f, 0.86f);
            foreach (var (r, alpha) in new[] { (0.01f, 0.5f), (inner, 0.62f), (inner + 0.01f, 0.16f), (0.88f, 0.2f), (0.9f, 0.95f), (0.98f, 0.95f), (1.04f, 0f) }) Arc(r, 0f, 360f, A(alpha));
            Upload();
        }

        void BuildSector(float half, float length)
        {
            Clear();
            foreach (var (r, alpha) in new[] { (1.5f, 0.12f), (length * 0.94f, 0.4f), (length * 0.95f, 0.9f), (length, 0.9f), (length * 1.03f, 0f) }) Arc(r, -half, half, A(alpha));
            Upload();
        }

        /// <summary>Contour irrégulier ; le rouge du sommet est l'écume de rive du shader d'eau.</summary>
        void BuildPool(float radius)
        {
            Clear();
            foreach (var (share, foam, alpha) in new[] { (0.02f, 0f, 1f), (0.72f, 0f, 1f), (0.84f, 0.9f, 1f), (0.97f, 1f, 1f), (1f, 1f, 0f) }) Arc(radius * share, 0f, 360f, new Color(foam, 0f, 0f, alpha));
            for (int i = 0; i < verts.Count; i++)
            {
                float a = Mathf.Atan2(verts[i].z, verts[i].x);
                verts[i] *= 1f + 0.1f * Mathf.Sin(a * 3f) + 0.06f * Mathf.Sin(a * 7f + 1f);
            }
            Upload();
        }
    }
}

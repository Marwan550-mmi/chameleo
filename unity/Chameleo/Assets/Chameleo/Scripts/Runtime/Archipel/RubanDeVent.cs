using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Archipel
{
    /// <summary>Ruban de vent doré : on voit d'où il part et où il mène. Il se déroule quand Caléane l'éveille.</summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class RubanDeVent : MonoBehaviour
    {
        static readonly int ShownId = Shader.PropertyToID("_Deroule"), ColorId = Shader.PropertyToID("_Color");
        public float width = 0.85f, unroll = 1.6f;
        public Color color = new Color(1f, 0.86f, 0.5f, 1f);
        public bool Shown { get; set; }
        public Vector3[] Path { get; private set; }
        MeshRenderer view;
        MaterialPropertyBlock block;
        Mesh mesh;
        float shown;

        void Awake()
        {
            view = GetComponent<MeshRenderer>();
            view.shadowCastingMode = ShadowCastingMode.Off;
            view.receiveShadows = false;
            view.enabled = false;
            block = new MaterialPropertyBlock();
        }

        public void Trace(Vector3[] path)
        {
            Path = path;
            int n = path.Length;
            var v = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var tris = new int[(n - 1) * 6];
            float run = 0f, total = 0f;
            for (int i = 1; i < n; i++) total += Vector3.Distance(path[i - 1], path[i]);
            for (int i = 0; i < n; i++)
            {
                if (i > 0) run += Vector3.Distance(path[i - 1], path[i]);
                Vector3 t = (path[Mathf.Min(i + 1, n - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 side = Vector3.Cross(t, Vector3.forward * 0.55f + Vector3.up * 0.85f);      // à plat, tourné vers la caméra
                side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;
                float w = width * (0.35f + 0.65f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(0.12f + 0.8f * i / (n - 1f))));
                Vector3 p = transform.InverseTransformPoint(path[i] + Vector3.up * 0.35f);
                v[i * 2] = p - side * w;
                v[i * 2 + 1] = p + side * w;
                uv[i * 2] = new Vector2(run / total, 0f);
                uv[i * 2 + 1] = new Vector2(run / total, 1f);
                if (i == n - 1) continue;
                int a = i * 2, b = i * 6;
                tris[b] = a; tris[b + 1] = a + 2; tris[b + 2] = a + 1; tris[b + 3] = a + 1; tris[b + 4] = a + 2; tris[b + 5] = a + 3;
            }
            if (!mesh) mesh = new Mesh { name = "Ruban" };
            mesh.Clear();
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        void OnDestroy() { if (mesh) Destroy(mesh); }

        void Update()
        {
            shown = Mathf.MoveTowards(shown, Shown ? 1f : 0f, Time.deltaTime / unroll);
            bool on = shown > 0.001f;
            if (view.enabled != on) view.enabled = on;
            if (!on) return;
            block.SetFloat(ShownId, shown);
            block.SetColor(ColorId, color);
            view.SetPropertyBlock(block);
        }
    }
}

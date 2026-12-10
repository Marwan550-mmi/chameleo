using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Retour discret sur la télé quand un caméléon atteint le bord du cadrage : un arc lumineux à sa couleur, au sol, devant lui,
    /// tourné vers la direction bloquée. Il apparaît en douceur, pulse légèrement et s'efface dès que le joueur ne pousse plus.
    /// </summary>
    public class FrameEdgeCue : MonoBehaviour
    {
        const float Inner = 0.62f, Outer = 0.9f, ArcDeg = 120f, MaxAlpha = 0.7f, FadeIn = 6f, FadeOut = 3f, Linger = 0.15f;
        const int Segments = 24;

        ChameleonCharacter owner;
        Transform arc;
        Mesh mesh;
        Color[] colors;
        float alpha, strength, lastShown = -10f;
        Vector3 outward = Vector3.forward;

        /// <summary>Nombre d'apparitions (tests, journal).</summary>
        public static int Appearances { get; private set; }
        public bool Visible => alpha > 0.02f;

        public static void Show(ChameleonCharacter c, Vector3 direction, float amount)
        {
            if (!c) return;
            if (!c.TryGetComponent(out FrameEdgeCue cue)) cue = c.gameObject.AddComponent<FrameEdgeCue>();
            if (!cue.Visible && Time.time - cue.lastShown > 0.5f) Appearances++;
            direction.y = 0f;
            if (direction.sqrMagnitude > 1e-4f) cue.outward = Vector3.Slerp(cue.outward, direction.normalized, 0.5f);
            cue.strength = Mathf.Clamp01(amount);
            cue.lastShown = Time.time;
        }

        void Awake()
        {
            owner = GetComponent<ChameleonCharacter>();
            var go = new GameObject("Bord_Du_Cadre");
            arc = go.transform;
            mesh = BuildArc();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = MaterialLibrary.VertexColor(true);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            go.SetActive(false);
        }

        void OnDestroy()
        {
            if (arc) Destroy(arc.gameObject);
            if (mesh) Destroy(mesh);
        }

        Mesh BuildArc()
        {
            var m = new Mesh { name = "Arc_Bord_Cadre" };
            var v = new Vector3[(Segments + 1) * 2];
            colors = new Color[v.Length];
            var t = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                float a = (i / (float)Segments - 0.5f) * ArcDeg * Mathf.Deg2Rad;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v[i * 2] = d * Inner;
                v[i * 2 + 1] = d * Outer;
                if (i == Segments) break;
                int k = i * 6, n = i + 1;
                t[k] = i * 2; t[k + 1] = i * 2 + 1; t[k + 2] = n * 2;
                t[k + 3] = n * 2; t[k + 4] = i * 2 + 1; t[k + 5] = n * 2 + 1;
            }
            m.vertices = v;
            m.triangles = t;
            m.colors = colors;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }

        void LateUpdate()
        {
            if (!owner) return;
            bool on = Time.time - lastShown < Linger && !owner.IsRespawning;
            alpha = Mathf.MoveTowards(alpha, on ? MaxAlpha * Mathf.Lerp(0.6f, 1f, strength) : 0f, Time.deltaTime * (on ? FadeIn : FadeOut));
            bool show = alpha > 0.02f;
            if (arc.gameObject.activeSelf != show) arc.gameObject.SetActive(show);
            if (!show) return;
            arc.position = owner.Feet + Vector3.up * 0.06f;
            arc.rotation = Quaternion.LookRotation(outward, Vector3.up);
            float pulse = UISettings.ReducedMotion ? 1f : 0.85f + 0.15f * Mathf.Sin(Time.time * 9f);
            Color c = owner.Definition ? owner.Definition.color : Color.white;
            for (int i = 0; i <= Segments; i++)
            {
                float edge = 1f - Mathf.Abs(i / (float)Segments - 0.5f) * 2f;          // fondu vers les extrémités de l'arc
                float a = alpha * pulse * Mathf.SmoothStep(0f, 1f, edge);
                colors[i * 2] = new Color(c.r, c.g, c.b, a * 0.5f);
                colors[i * 2 + 1] = new Color(Mathf.Lerp(c.r, 1f, 0.35f), Mathf.Lerp(c.g, 1f, 0.35f), Mathf.Lerp(c.b, 1f, 0.35f), a);
            }
            mesh.colors = colors;
        }
    }
}

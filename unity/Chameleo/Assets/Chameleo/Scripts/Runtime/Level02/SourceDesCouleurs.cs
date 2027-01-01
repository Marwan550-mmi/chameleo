using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Level02
{
    /// <summary>
    /// Finale de la map 2 : la Source rend les quatre couleurs de la famille. Une nappe colorée grandit depuis le centre et tourne en
    /// spirale vers le socle de chaque caméléon. Avant, la Source n'était qu'un disque blanc sous les rayons (vu dans Chrome le 24/12).
    /// </summary>
    public class SourceDesCouleurs : MonoBehaviour
    {
        const int Segments = 48, Rings = 7;
        const float Twist = 0.9f, Spin = 5f, Lift = 0.05f, Depth = 0.72f, RaysLeft = 0.12f;
        RainbowFinale finale;
        Material paint;
        Mesh mesh;
        static readonly int Force = Shader.PropertyToID("_Force");
        Material beam;                                                       // rai fondu posé par SoleilPresBuilder
        float beamForce;
        readonly List<(Material m, Color tint, Color glow)> rays = new List<(Material, Color, Color)>();

        public static SourceDesCouleurs Pour(RainbowFinale finale)
        {
            Bounds b = default;
            bool any = false;
            foreach (var r in finale.sourceRenderers)
            {
                if (!r) continue;
                if (any) b.Encapsulate(r.bounds); else b = r.bounds;
                any = true;
            }
            if (!any || b.size.y > Mathf.Min(b.extents.x, b.extents.z)) return null;   // un bassin plat, jamais un cristal dressé
            var go = new GameObject("Nappe_Des_Couleurs", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(finale.transform, true);
            go.transform.position = new Vector3(b.center.x, b.max.y + Lift, b.center.z);
            go.transform.localScale = Vector3.zero;
            var s = go.AddComponent<SourceDesCouleurs>();
            s.finale = finale;
            s.Build(Mathf.Min(b.extents.x, b.extents.z));
            s.TakeRays();
            return s;
        }

        void Build(float radius)
        {
            var towards = new List<(float angle, Color colour)>();
            for (int i = 0; i < finale.socles.Length; i++)
            {
                if (!finale.socles[i]) continue;
                Vector3 d = finale.socles[i].position - transform.position;
                towards.Add((Mathf.Repeat(Mathf.Atan2(d.z, d.x), Mathf.PI * 2f), Level01.PowerColors.Of((CharacterId)i)));
            }
            towards.Sort((x, y) => x.angle.CompareTo(y.angle));
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            // un triangle, une couleur : les facettes nettes du reste du jeu
            void Facet(Vector2 p, Vector2 q, Vector2 r)
            {
                Vector2 mid = (p + q + r) / 3f;
                float ring = mid.magnitude / radius;
                Color col = Between(towards, Mathf.Atan2(mid.y, mid.x) + (1f - ring) * Twist);
                Color.RGBToHSV(col, out float h, out float sat, out float val);
                col = Color.HSVToRGB(h, Mathf.Max(sat, 0.85f), val * Depth);       // l'exposition de la fête éclaircit tout : couleurs franches
                col = Color.Lerp(Color.white, col, Mathf.Clamp01(0.3f + ring * 2.5f));
                foreach (var e in new[] { p, q, r }) { t.Add(v.Count); v.Add(new Vector3(e.x, 0f, e.y)); c.Add(col); uv.Add(Vector2.one * 0.5f); }
            }
            Vector2 At(int ring, int seg)
            {
                float a = (seg + ring * 0.5f) / Segments * Mathf.PI * 2f;
                return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (radius * ring / Rings);
            }
            for (int ring = 0; ring < Rings; ring++)
                for (int seg = 0; seg < Segments; seg++)
                {
                    Vector2 a = At(ring, seg), b = At(ring, seg + 1), d = At(ring + 1, seg), e = At(ring + 1, seg + 1);
                    if (ring > 0) Facet(a, b, d);
                    Facet(b, e, d);
                }
            mesh = new Mesh { name = "Nappe_Des_Couleurs" };
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateNormals();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            paint = MaterialLibrary.VertexColor(false);
            var renderer = GetComponent<MeshRenderer>();
            renderer.sharedMaterial = paint;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>Les rayons dorés posés devant la Source blanchissaient ses couleurs : ils s'effacent à mesure qu'elle se colore.</summary>
        void TakeRays()
        {
            Material mine = null;
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var m = r.sharedMaterial;
                if (m && m.name == "M_Rai_Source" && !beam)
                {
                    beamForce = m.GetFloat(Force);
                    r.sharedMaterial = beam = new Material(m);
                    continue;
                }
                if (!m || m.name != "M_Rayon_Lumiere") continue;
                Vector3 d = r.bounds.center - transform.position;
                d.y = 0f;
                if (d.magnitude > finale.gatherRadius * 2f) continue;
                if (!mine)
                {
                    mine = new Material(m) { name = "Rayon_Finale" };
                    rays.Add((mine, m.GetColor("_BaseColor"), m.GetColor("_EmissionColor")));
                }
                r.sharedMaterial = mine;
            }
        }

        /// <summary>Couleur entre les deux socles voisins de cet angle : franche devant un socle, mêlée entre deux.</summary>
        static Color Between(List<(float angle, Color colour)> towards, float angle)
        {
            if (towards.Count == 0) return Color.white;
            angle = Mathf.Repeat(angle, Mathf.PI * 2f);
            for (int i = 0; i < towards.Count; i++)
            {
                var from = towards[i];
                var to = towards[(i + 1) % towards.Count];
                float span = Mathf.Repeat(to.angle - from.angle, Mathf.PI * 2f), at = Mathf.Repeat(angle - from.angle, Mathf.PI * 2f);
                if (towards.Count == 1 || at <= span) return Color.Lerp(from.colour, to.colour, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 0.7f, span > 0f ? at / span : 0f)));
            }
            return towards[0].colour;
        }

        void Update()
        {
            if (!finale) return;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(finale.RainbowProgress * 2f));
            transform.localScale = new Vector3(k, 1f, k);
            float light = Mathf.Lerp(1f, RaysLeft, k);
            if (beam) beam.SetFloat(Force, beamForce * light);
            foreach (var ray in rays)
            {
                ray.m.SetColor("_BaseColor", new Color(ray.tint.r, ray.tint.g, ray.tint.b, ray.tint.a * light));
                ray.m.SetColor("_EmissionColor", ray.glow * light);
            }
            transform.Rotate(0f, Spin * Time.deltaTime, 0f);
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (beam) Destroy(beam);
            foreach (var ray in rays) if (ray.m) Destroy(ray.m);
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo.Archipel
{
    /// <summary>
    /// Petites formes tracées par le jeu : cercle d'impact de la foudre, éclair, et le signe de chaque caméléon (triangle, goutte, carré,
    /// étoile), pour que personne n'ait besoin de distinguer les couleurs.
    /// </summary>
    public static class FormesCiel
    {
        static readonly int TintId = Shader.PropertyToID("_BaseColor");
        static MaterialPropertyBlock block;

        public static MeshRenderer Make(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        public static void Tint(Renderer r, Color c)
        {
            block ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(TintId, c);
            r.SetPropertyBlock(block);
        }

        /// <summary>Anneau plat (rayon intérieur 0 : disque), posé à plat ou dressé face à la caméra.</summary>
        public static Mesh Ring(float inner, float outer, bool upright = false, int sides = 40)
        {
            var v = new List<Vector3>();
            var t = new List<int>();
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                Vector3 d = upright ? new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) : new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v.Add(d * inner);
                v.Add(d * outer);
                if (i == sides) break;
                int k = i * 2;
                t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3, k, k + 2, k + 1, k + 2, k + 3, k + 1 });
            }
            return White(v, t, "Anneau_Plat");
        }

        /// <summary>Signe d'un caméléon, dressé face à la caméra, d'un rayon de 1 m.</summary>
        public static Mesh Sign(CharacterId id)
        {
            var p = new List<Vector2>();
            switch (id)
            {
                case CharacterId.Caleo: for (int i = 0; i < 3; i++) p.Add(Polar(90f + 120f * i, 1.1f)); break;                     // triangle : la force
                case CharacterId.Calea: for (int i = 0; i < 20; i++) { float a = 18f * i; p.Add(Polar(a, 0.85f)); } break;        // rond : l'œil
                case CharacterId.Caleon: for (int i = 0; i < 4; i++) p.Add(Polar(45f + 90f * i, 1.1f)); break;                    // carré : le bouclier
                default: for (int i = 0; i < 10; i++) p.Add(Polar(90f + 36f * i, i % 2 == 0 ? 1.15f : 0.5f)); break;              // étoile : la révélation
            }
            var v = new List<Vector3> { Vector3.zero };
            var t = new List<int>();
            for (int i = 0; i < p.Count; i++)
            {
                v.Add(p[i]);
                int a = i + 1, b = (i + 1) % p.Count + 1;
                t.AddRange(new[] { 0, a, b, 0, b, a });
            }
            return White(v, t, "Signe_" + id);
        }

        static Vector2 Polar(float degrees, float r) => new Vector2(Mathf.Cos(degrees * Mathf.Deg2Rad), Mathf.Sin(degrees * Mathf.Deg2Rad)) * r;

        static Mesh White(List<Vector3> v, List<int> t, string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetTriangles(t, 0);
            var c = new Color[v.Count];
            for (int i = 0; i < c.Length; i++) c[i] = Color.white;
            m.colors = c;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    /// <summary>Cercle rouge au sol là où la foudre va frapper : il se remplit ; plein, elle tombe.</summary>
    public class CercleFoudre : MonoBehaviour
    {
        MeshRenderer edge, fill;
        Material owned;
        float shown;
        public bool Visible { get; set; }
        public float Filled { get; set; }

        public static CercleFoudre Create(Transform parent, float radius)
        {
            var c = new GameObject("Cercle_Foudre").AddComponent<CercleFoudre>();
            c.transform.SetParent(parent, false);
            c.owned = new Material(MaterialLibrary.VertexColor(false)) { name = "M_Cercle_Foudre" };
            c.edge = FormesCiel.Make("Bord", c.transform, FormesCiel.Ring(radius * 0.86f, radius), c.owned);
            c.fill = FormesCiel.Make("Plein", c.transform, FormesCiel.Ring(0f, radius), c.owned);
            return c;
        }

        void Update()
        {
            shown = Mathf.MoveTowards(shown, Visible ? 1f : 0f, Time.deltaTime * 6f);
            edge.enabled = fill.enabled = shown > 0.01f;
            if (!edge.enabled) return;
            float beat = 0.75f + 0.25f * Mathf.Sin(Time.time * (8f + 14f * Filled));
            FormesCiel.Tint(edge, new Color(1f, 0.16f, 0.1f, shown * beat));
            FormesCiel.Tint(fill, new Color(1f, 0.2f, 0.12f, shown * 0.5f));
            fill.transform.localScale = new Vector3(Mathf.Max(0.02f, Filled), 1f, Mathf.Max(0.02f, Filled));
        }

        void OnDestroy()
        {
            if (owned) Destroy(owned);
            foreach (var f in GetComponentsInChildren<MeshFilter>(true)) Destroy(f.sharedMesh);
        }
    }

    /// <summary>Éclair : une ligne brisée qui claque et s'éteint.</summary>
    public class Eclair : MonoBehaviour
    {
        LineRenderer core, halo;
        Material owned;
        float life;
        Vector3 from, to;
        const float Life = 0.55f;

        public static Eclair Create(Transform parent)
        {
            var e = new GameObject("Eclair").AddComponent<Eclair>();
            e.transform.SetParent(parent, false);
            e.owned = new Material(MaterialLibrary.Particle(true)) { name = "M_Eclair" };
            e.halo = e.Line("Halo", 1.1f);
            e.core = e.Line("Coeur", 0.3f);
            return e;
        }

        LineRenderer Line(string name, float width)
        {
            var l = new GameObject(name).AddComponent<LineRenderer>();
            l.transform.SetParent(transform, false);
            l.sharedMaterial = owned;
            l.useWorldSpace = true;
            l.positionCount = 12;
            l.widthMultiplier = width;
            l.shadowCastingMode = ShadowCastingMode.Off;
            l.enabled = false;
            return l;
        }

        public void Strike(Vector3 a, Vector3 b)
        {
            from = a;
            to = b;
            life = Life;
            Bend();
            core.enabled = halo.enabled = true;
        }

        void Bend()
        {
            float len = Vector3.Distance(from, to);
            for (int i = 0; i < 12; i++)
            {
                float k = i / 11f;
                Vector3 p = Vector3.Lerp(from, to, k) + Random.insideUnitSphere * (len * 0.07f * Mathf.Sin(Mathf.PI * k));
                core.SetPosition(i, p);
                halo.SetPosition(i, p);
            }
        }

        void Update()
        {
            if (life <= 0f) return;
            life -= Time.deltaTime;
            if (Random.value < 0.35f) Bend();
            float k = Mathf.Clamp01(life / Life);
            core.startColor = core.endColor = new Color(1f, 1f, 1f, k);
            halo.startColor = halo.endColor = new Color(0.66f, 0.5f, 1f, k * 0.45f);
            if (life <= 0f) core.enabled = halo.enabled = false;
        }

        void OnDestroy() { if (owned) Destroy(owned); }
    }
}

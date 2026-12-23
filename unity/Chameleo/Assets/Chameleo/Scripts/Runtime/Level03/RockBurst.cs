using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Level03
{
    /// <summary>
    /// Gerbe de vrais cailloux 3D : ils sortent du trou, montent, tournent, retombent à l'intérieur du cercle et disparaissent en touchant le
    /// sol. Jamais de collision : ils ne barrent pas le chemin.
    /// </summary>
    public class RockBurst : MonoBehaviour
    {
        const int Count = 34, Shapes = 3;
        const float Gravity = 15f, SlowUp = 6.6f, FastUp = 8.4f, FadeTime = 0.22f;
        /// <summary>Du départ d'un caillou à sa disparition, pour le plus lent (avec une image ou deux de marge).</summary>
        public const float LongestLife = 2f * FastUp / Gravity + FadeTime + 0.08f;

        class Rock { public Transform t; public Vector3 velocity, axis; public float spin, size, launchAt, landedAt; public bool flying; }
        readonly List<Rock> rocks = new List<Rock>();
        Material stone, ember;
        static readonly Mesh[] shapes = new Mesh[Shapes];

        /// <summary>Cailloux visibles en ce moment.</summary>
        public int Visible { get; private set; }

        void Awake()
        {
            stone = MaterialLibrary.Lit(new Color(0.66f, 0.58f, 0.54f), 0.1f);
            ember = new Material(MaterialLibrary.Lit(new Color(0.62f, 0.2f, 0.1f), 0.2f)) { name = "Caillou_Chaud" };
            ember.EnableKeyword("_EMISSION");
            ember.SetColor("_EmissionColor", new Color(0.55f, 0.13f, 0.03f));
            for (int i = 0; i < Count; i++)
            {
                var go = new GameObject("Caillou_" + i, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(transform, false);
                go.GetComponent<MeshFilter>().sharedMesh = Shape(i % Shapes);
                go.GetComponent<MeshRenderer>().sharedMaterial = i % 3 == 0 ? ember : stone;
                go.SetActive(false);
                rocks.Add(new Rock { t = go.transform, launchAt = -1f });
            }
        }

        void OnDestroy() { if (ember) Destroy(ember); }

        /// <summary>Lance tous les cailloux en l'espace de <paramref name="spread"/> secondes ; ils retombent à moins de <paramref name="radius"/> m du trou.</summary>
        public void Erupt(float spread, float radius)
        {
            for (int i = 0; i < rocks.Count; i++)
            {
                var r = rocks[i];
                float up = Random.Range(SlowUp, FastUp), flight = 2f * up / Gravity, angle = Random.value * Mathf.PI * 2f, reach = radius * Random.Range(0.45f, 0.98f);
                r.velocity = new Vector3(Mathf.Cos(angle) * reach / flight, up, Mathf.Sin(angle) * reach / flight);
                r.axis = Random.onUnitSphere;
                r.spin = Random.Range(180f, 520f);
                r.size = Random.Range(0.12f, 0.26f);
                r.launchAt = Time.time + spread * i / rocks.Count;
                r.landedAt = -1f;
                r.flying = false;
            }
        }

        public void Clear()
        {
            foreach (var r in rocks) { r.launchAt = -1f; r.flying = false; r.t.gameObject.SetActive(false); }
            Visible = 0;
        }

        void Update()
        {
            Visible = 0;
            foreach (var r in rocks)
            {
                if (r.launchAt < 0f || Time.time < r.launchAt) continue;
                if (!r.flying) { r.flying = true; r.t.localPosition = Vector3.zero; r.t.gameObject.SetActive(true); }
                float t = Time.time - r.launchAt, y = r.velocity.y * t - 0.5f * Gravity * t * t;
                if (r.landedAt < 0f && t > 0.1f && y <= 0f) r.landedAt = Time.time;
                float gone = r.landedAt < 0f ? 0f : (Time.time - r.landedAt) / FadeTime;
                if (gone >= 1f) { r.launchAt = -1f; r.t.gameObject.SetActive(false); continue; }
                Visible++;
                if (r.landedAt < 0f)
                {
                    r.t.localPosition = new Vector3(r.velocity.x * t, y, r.velocity.z * t);
                    r.t.localRotation = Quaternion.AngleAxis(r.spin * t, r.axis);
                }
                r.t.localScale = Vector3.one * r.size * (1f - gone);
            }
        }

        /// <summary>Caillou à facettes : un icosaèdre cabossé (rayon ≈ 1).</summary>
        static Mesh Shape(int seed)
        {
            if (shapes[seed]) return shapes[seed];
            float g = (1f + Mathf.Sqrt(5f)) / 2f;
            var p = new[]
            {
                new Vector3(-1, g, 0), new Vector3(1, g, 0), new Vector3(-1, -g, 0), new Vector3(1, -g, 0), new Vector3(0, -1, g), new Vector3(0, 1, g),
                new Vector3(0, -1, -g), new Vector3(0, 1, -g), new Vector3(g, 0, -1), new Vector3(g, 0, 1), new Vector3(-g, 0, -1), new Vector3(-g, 0, 1),
            };
            int[] f = { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8, 3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
            var rng = new System.Random(71 + seed);
            for (int i = 0; i < p.Length; i++) p[i] = Vector3.Scale(p[i].normalized * (0.75f + 0.45f * (float)rng.NextDouble()), new Vector3(1.1f, 0.8f, 1f));
            var v = new Vector3[f.Length];
            var t = new int[f.Length];
            for (int i = 0; i < f.Length; i++) { v[i] = p[f[i]]; t[i] = i; }              // sommets séparés : facettes nettes
            var m = new Mesh { name = "Caillou_" + seed, vertices = v, triangles = t };
            m.RecalculateNormals();
            m.RecalculateBounds();
            return shapes[seed] = m;
        }
    }
}

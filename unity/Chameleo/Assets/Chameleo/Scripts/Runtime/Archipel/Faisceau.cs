using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>Phare rallumé : un pinceau d'or qui balaie l'orage, toujours vers le fond (jamais devant la caméra), et une vraie lumière chaude sur l'île.</summary>
    public class Faisceau : MonoBehaviour
    {
        const float Length = 26f, Wide = 3.4f, Turn = 34f;
        Material owned;
        Mesh mesh;
        Light glow;
        float k, phase;
        public bool Lit { get; set; }
        static readonly int FiresId = Shader.PropertyToID("_ArchipelFeux");
        static readonly Vector4[] fires = new Vector4[3];
        int rank;

        public static Faisceau Create(Transform lamp, float phase, int rank)
        {
            var f = new GameObject("Faisceau").AddComponent<Faisceau>();
            f.transform.SetParent(lamp.parent, false);
            f.transform.position = lamp.position + Vector3.up * 0.55f;
            f.phase = phase;
            f.rank = rank;
            f.owned = new Material(MaterialLibrary.VertexColor(true)) { name = "M_Faisceau" };
            f.mesh = Cone();
            FormesCiel.Make("Pinceau", f.transform, f.mesh, f.owned).transform.localRotation = Quaternion.Euler(-2f, 0f, 0f);
            f.glow = new GameObject("Chaleur").AddComponent<Light>();
            f.glow.transform.SetParent(f.transform, false);
            f.glow.type = LightType.Point;
            f.glow.range = 15f;
            f.glow.color = new Color(1f, 0.72f, 0.34f);
            f.glow.intensity = 0f;
            f.transform.localScale = Vector3.zero;
            return f;
        }

        /// <summary>Cône creux le long de +Z : vif à la lampe, éteint au bout.</summary>
        static Mesh Cone()
        {
            const int Sides = 14;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            foreach (float shell in new[] { 1f, 0.55f })
            {
                int s = v.Count;
                for (int i = 0; i <= Sides; i++)
                {
                    float a = i * Mathf.PI * 2f / Sides;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a) * 0.6f, 0f) * shell;
                    v.Add(d * 0.3f);
                    c.Add(new Color(1f, 0.84f, 0.5f, 0.34f));
                    v.Add(d * (Wide * 0.35f) + Vector3.forward * (Length * 0.35f));
                    c.Add(new Color(1f, 0.76f, 0.42f, 0.13f));
                    v.Add(d * Wide + Vector3.forward * Length);
                    c.Add(new Color(1f, 0.66f, 0.4f, 0f));
                    if (i == Sides) break;
                    int k = s + i * 3;
                    for (int j = 0; j < 2; j++) t.AddRange(new[] { k + j, k + j + 1, k + j + 3, k + j + 3, k + j + 1, k + j + 4 });
                }
            }
            var m = new Mesh { name = "Faisceau" };
            m.SetVertices(v);
            m.SetColors(c);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        void Update()
        {
            k = Mathf.MoveTowards(k, Lit ? 1f : 0f, Time.deltaTime * 1.4f);
            transform.localScale = new Vector3(k, k, Mathf.Max(0.001f, k));
            transform.rotation = Quaternion.Euler(0f, 78f * Mathf.Sin((Time.time * Turn + phase) * Mathf.Deg2Rad), 0f);
            glow.enabled = k > 0.01f;
            Warm(k * (1f + 0.06f * Mathf.Sin(Time.time * 7f + phase)));
            glow.intensity = k * (3.2f + 0.3f * Mathf.Sin(Time.time * 5f));
        }

        /// <summary>Le décor autour du phare se réchauffe.</summary>
        void Warm(float force)
        {
            Vector3 p = transform.position;
            fires[rank] = new Vector4(p.x, p.y, p.z, force);
            Shader.SetGlobalVectorArray(FiresId, fires);
        }

        void OnDestroy()
        {
            Warm(0f);
            if (owned) Destroy(owned);
            if (mesh) Destroy(mesh);
        }
    }
}

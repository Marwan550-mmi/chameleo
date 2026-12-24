using System.Collections.Generic;
using UnityEngine;

namespace Chameleo.AR
{
    /// <summary>Effets visuels communs : matériaux teintés, éclats, ondes, anneaux. Tout est généré : aucun asset externe.</summary>
    public static class ArFx
    {
        static Mesh sphere, quad;
        public static Mesh Sphere => sphere ? sphere : sphere = Primitive(PrimitiveType.Sphere);
        public static Mesh Quad => quad ? quad : quad = Primitive(PrimitiveType.Quad);

        static Mesh Primitive(PrimitiveType t)
        {
            var g = GameObject.CreatePrimitive(t);
            var m = g.GetComponent<MeshFilter>().sharedMesh;
            g.SetActive(false);
            Object.Destroy(g);
            // le shader multiplie par la couleur de sommet : on la fixe à blanc
            var copy = Object.Instantiate(m);
            // en octets (colors32) : les particules lisent ce canal ainsi, des flottants y deviennent un violet sombre
            var c = new Color32[copy.vertexCount];
            for (int i = 0; i < c.Length; i++) c[i] = new Color32(255, 255, 255, 255);
            copy.colors32 = c;
            return copy;
        }

        public static Material Glow(Color color, float rim = 0f, bool through = false)
        {
            var m = new Material(ARAssets.Get.glow);
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Rim", rim);
            m.SetFloat("_ZTest", through ? 8f : 4f);
            return m;
        }

        public static GameObject Shape(string name, Mesh mesh, Material mat, Transform parent, bool shadows = false)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = g.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return g;
        }

        /// <summary>Anneau au sol (rayon 1, à mettre à l'échelle).</summary>
        public static Mesh Ring(float inner)
        {
            const int n = 72;
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var nn = new List<Vector3>();
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                v.Add(d * inner); v.Add(d);
                c.Add(new Color(1, 1, 1, inner > 0f ? 1f : 0.35f)); c.Add(Color.white);
                nn.Add(Vector3.up); nn.Add(Vector3.up);
                if (i < n) { int k = i * 2; t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 }); }
            }
            var m = new Mesh { name = "Anneau" };
            m.SetVertices(v); m.SetColors(c); m.SetNormals(nn); m.SetTriangles(t, 0);
            return m;
        }

        public static void Burst(Vector3 world, Color color, int count = 18, float speed = 2.2f, float size = 0.05f)
        {
            var g = new GameObject("Éclat");
            g.transform.position = world;
            var ps = g.AddComponent<ParticleSystem>();
            ps.Stop();
            var main = ps.main;
            main.startColor = new ParticleSystem.MinMaxGradient(color, Color.Lerp(color, Color.white, 0.6f));
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.4f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.5f, size * 1.4f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
            main.gravityModifier = 0.6f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            main.loop = false;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.05f;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));
            var r = g.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = Sphere;
            r.enableGPUInstancing = false;                                   // le shader n'est pas instancié : sans ça, les couleurs sont fausses
            r.sharedMaterial = White;
            ps.Play();
        }
        static Material white;
        static Material White => white ? white : white = Glow(Color.white);

        /// <summary>Onde qui grandit puis s'efface (scan, pouvoirs).</summary>
        public static void Wave(Transform parent, Vector3 local, float radius, Color color, float time = 0.7f)
        {
            var g = Shape("Onde", Ring(0.88f), Glow(color), parent);
            g.transform.localPosition = local;
            g.AddComponent<WaveFx>().Init(radius, time);
        }

        class WaveFx : MonoBehaviour
        {
            float radius, time, age;
            Material mat;
            Color c;
            public void Init(float r, float t) { radius = r; time = t; mat = GetComponent<Renderer>().sharedMaterial; c = mat.GetColor("_BaseColor"); transform.localScale = Vector3.one * 0.05f; }
            void Update()
            {
                age += Time.deltaTime;
                float k = Mathf.Clamp01(age / time);
                transform.localScale = Vector3.one * Mathf.Lerp(0.05f, radius, 1f - (1f - k) * (1f - k));
                mat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, c.a * (1f - k)));
                if (k >= 1f) Destroy(gameObject);
            }
            void OnDestroy() { Destroy(mat); Destroy(GetComponent<MeshFilter>().sharedMesh); }
        }
    }
}

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>Matériaux URP créés à l'exécution (mis en cache) et activation de l'émission.</summary>
    public static class MaterialLibrary
    {
        static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();
        static readonly Dictionary<Renderer, Material> instanced = new Dictionary<Renderer, Material>();
        static Texture2D softDot;

        static Shader Find(string name) => Shader.Find(name) ?? Shader.Find("Universal Render Pipeline/Lit");

        public static Material Lit(Color c, float smoothness = 0.35f, float metallic = 0f)
        {
            string key = $"lit{c}{smoothness}{metallic}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Find("Universal Render Pipeline/Lit")) { name = "M_Runtime_Lit" };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return cache[key] = m;
        }

        public static Material Unlit(Color c)
        {
            string key = $"unlit{c}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Find("Universal Render Pipeline/Unlit")) { name = "M_Runtime_Unlit" };
            m.SetColor("_BaseColor", c);
            if (c.a < 0.999f) MakeTransparent(m, false);
            return cache[key] = m;
        }

        /// <summary>Matériau transparent qui prend les couleurs des sommets (arc-en-ciel, cônes de vision).</summary>
        public static Material VertexColor(bool additive)
        {
            string key = $"vcol{additive}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_Runtime_VertexColor" };
            m.SetColor("_BaseColor", Color.white);
            MakeTransparent(m, additive);
            if (m.HasProperty("_Cull")) m.SetFloat("_Cull", 0f);
            return cache[key] = m;
        }

        public static Material Particle(bool additive)
        {
            string key = $"part{additive}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_Runtime_Particle" };
            m.SetTexture("_BaseMap", SoftDot);
            m.SetColor("_BaseColor", Color.white);
            MakeTransparent(m, additive);
            return cache[key] = m;
        }

        public static Material Transparent(Color c, float smoothness = 0.8f)
        {
            string key = $"trans{c}{smoothness}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Material(Lit(c, smoothness)) { name = "M_Runtime_Transparent" };
            MakeTransparent(m, false);
            return cache[key] = m;
        }

        public static Material MakeTransparentCopy(Material src)
        {
            if (!src) return Transparent(Color.white);
            var m = new Material(src) { name = src.name + "_Camouflage" };
            MakeTransparent(m, false);
            return m;
        }

        public static void MakeTransparent(Material m, bool additive)
        {
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            m.SetInt("_DstBlend", (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty("_SrcBlendAlpha")) m.SetInt("_SrcBlendAlpha", (int)BlendMode.One);
            if (m.HasProperty("_DstBlendAlpha")) m.SetInt("_DstBlendAlpha", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static Material Instance(Renderer r)
        {
            if (instanced.TryGetValue(r, out var m) && m) return m;
            m = r.material;
            instanced[r] = m;
            return m;
        }

        /// <summary>Allume l'émission d'un objet (matériau instancié une seule fois par objet).</summary>
        public static void SetEmission(Renderer r, Color c)
        {
            if (!r) return;
            var m = Instance(r);
            if (!m.IsKeywordEnabled("_EMISSION"))
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            m.SetColor("_EmissionColor", c);
        }

        public static void SetColor(Renderer r, Color c)
        {
            if (!r) return;
            Instance(r).SetColor("_BaseColor", c);
        }

        public static Texture2D SoftDot
        {
            get
            {
                if (softDot) return softDot;
                const int n = 64;
                softDot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "T_Runtime_SoftDot" };
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                        float a = Mathf.Clamp01(1f - d);
                        softDot.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
                    }
                softDot.Apply();
                return softDot;
            }
        }
    }

    public enum FxKind { Splash, Sparkle, Dust, ShieldPop, Confetti, Leaves, Mist, Bubbles }

    /// <summary>Effets de particules et objets visuels procéduraux (anneaux, bulles, ondes).</summary>
    public static class FxFactory
    {
        public static void Burst(FxKind kind, Vector3 position, Color color, float scale = 1f)
        {
            var ps = Create(kind, null, color, scale, false);
            ps.transform.position = position;
            ps.Play();
            var main = ps.main;
            Object.Destroy(ps.gameObject, main.duration + main.startLifetime.constantMax + 0.5f);
        }

        public static ParticleSystem CreateLoop(FxKind kind, Transform parent, Color color, float scale = 1f)
        {
            var ps = Create(kind, parent, color, scale, true);
            ps.transform.localPosition = Vector3.zero;
            return ps;
        }

        static ParticleSystem Create(FxKind kind, Transform parent, Color color, float scale, bool loop)
        {
            var go = new GameObject("FX_" + kind);
            if (parent) go.transform.SetParent(parent, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = loop;
            main.duration = loop ? 1f : 0.3f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 300;
            main.playOnAwake = false;
            var emission = ps.emission;
            var shape = ps.shape;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            bool additive = false;
            int count = 20;
            float sizeMin = 0.1f, sizeMax = 0.2f;
            switch (kind)
            {
                case FxKind.Splash:
                    main.startLifetime = 0.8f; main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 5f); sizeMin = 0.12f; sizeMax = 0.3f;
                    main.gravityModifier = 1.2f; shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 25f; shape.radius = 0.4f;
                    go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f); count = 30; break;
                case FxKind.Sparkle:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.8f);
                    sizeMin = 0.08f; sizeMax = 0.22f; main.gravityModifier = -0.1f;
                    shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.6f; additive = true; count = 26; break;
                case FxKind.Dust:
                    main.startLifetime = 1f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 2f); sizeMin = 0.3f; sizeMax = 0.7f;
                    main.gravityModifier = -0.05f; shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.5f; count = 18; break;
                case FxKind.ShieldPop:
                    main.startLifetime = 0.6f; main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4f); sizeMin = 0.1f; sizeMax = 0.25f;
                    shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.8f; additive = true; count = 40; break;
                case FxKind.Confetti:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 3f); main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
                    sizeMin = 0.12f; sizeMax = 0.28f; main.gravityModifier = 0.5f;
                    shape.shapeType = ParticleSystemShapeType.Cone; shape.angle = 35f; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    count = 120; break;
                case FxKind.Leaves:
                    main.startLifetime = 0.9f; main.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.5f); sizeMin = 0.08f; sizeMax = 0.18f;
                    shape.shapeType = ParticleSystemShapeType.Sphere; shape.radius = 0.5f; count = 14; break;
                case FxKind.Mist:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 4f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.2f, 0.8f);
                    sizeMin = 1.5f; sizeMax = 3.5f; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(4f, 1f, 4f);
                    count = 10; break;
                case FxKind.Bubbles:
                    main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f); main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1f);
                    sizeMin = 0.06f; sizeMax = 0.15f; main.gravityModifier = -0.2f;
                    shape.shapeType = ParticleSystemShapeType.Circle; shape.radius = 0.6f; go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
                    count = 12; break;
            }
            main.startSize = new ParticleSystem.MinMaxCurve(sizeMin * scale, sizeMax * scale);
            if (kind == FxKind.Confetti)
                main.startColor = new ParticleSystem.MinMaxGradient(RainbowGradient()) { mode = ParticleSystemGradientMode.RandomColor };
            else main.startColor = color;
            if (loop) emission.rateOverTime = count;
            else
            {
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Max(1, Mathf.RoundToInt(count * Mathf.Sqrt(scale)))) });
            }
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = MaterialLibrary.Particle(additive);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return ps;
        }

        public static Gradient RainbowGradient()
        {
            var g = new Gradient();
            g.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, 0.3f, 0.3f), 0f), new GradientColorKey(new Color(1f, 0.6f, 0.2f), 0.2f),
                new GradientColorKey(new Color(1f, 0.95f, 0.3f), 0.4f), new GradientColorKey(new Color(0.35f, 0.9f, 0.4f), 0.6f),
                new GradientColorKey(new Color(0.3f, 0.6f, 1f), 0.8f), new GradientColorKey(new Color(0.7f, 0.4f, 1f), 1f)
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return g;
        }

        /// <summary>Anneau de couleur sous les pieds : lisibilité des quatre personnages sur la télévision.</summary>
        public static GameObject CreateGroundRing(Transform parent, Color color)
        {
            var go = new GameObject("Anneau_Joueur");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * 0.04f;
            go.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.36f, 0.5f, 40);
            var r = go.AddComponent<MeshRenderer>();
            var c = color;
            c.a = 0.85f;
            r.sharedMaterial = MaterialLibrary.Unlit(c);
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        public static GameObject CreateShieldBubble(Transform parent, Color color, float radius)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = "Bulle_Bouclier";
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.up * 0.55f;
            go.transform.localScale = Vector3.one * radius * 2f;
            var c = color;
            c.a = 0.28f;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = MaterialLibrary.Transparent(c, 0.95f);
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<Spin>().speed = 40f;
            return go;
        }

        /// <summary>Un passage vient de s'ouvrir : onde, étincelles et note claire à l'endroit même (remplace les messages qui le racontaient).</summary>
        public static void Opened(Vector3 at, Color color)
        {
            Pulse(at + Vector3.up * 0.15f, 3.2f, color);
            Burst(FxKind.Sparkle, at + Vector3.up * 0.6f, color, 1.6f);
            AudioManager.Play(Sfx.Ring, at, 0.8f);
        }

        /// <summary>Onde au sol qui s'étend jusqu'au rayon du pouvoir.</summary>
        public static void Pulse(Vector3 position, float radius, Color color)
        {
            var go = new GameObject("FX_Onde");
            go.transform.position = position + Vector3.up * 0.06f;
            go.AddComponent<MeshFilter>().sharedMesh = ProceduralMeshes.Ring(0.92f, 1f, 64);
            var r = go.AddComponent<MeshRenderer>();
            r.material = new Material(MaterialLibrary.Unlit(new Color(color.r, color.g, color.b, 0.7f)));
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<RingPulse>().Init(radius, 0.7f, color);
        }
    }

    /// <summary>Maillages procéduraux simples.</summary>
    public static class ProceduralMeshes
    {
        static readonly Dictionary<string, Mesh> cache = new Dictionary<string, Mesh>();

        public static Mesh Ring(float inner, float outer, int segments)
        {
            string key = $"ring{inner}{outer}{segments}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Mesh { name = "Anneau" };
            var v = new Vector3[segments * 2];
            var t = new int[segments * 6];
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                v[i * 2] = d * inner;
                v[i * 2 + 1] = d * outer;
                int n = (i + 1) % segments;
                t[i * 6] = i * 2; t[i * 6 + 1] = n * 2; t[i * 6 + 2] = i * 2 + 1;
                t[i * 6 + 3] = i * 2 + 1; t[i * 6 + 4] = n * 2; t[i * 6 + 5] = n * 2 + 1;
            }
            m.vertices = v;
            m.triangles = t;
            m.RecalculateNormals();
            m.RecalculateBounds();
            return cache[key] = m;
        }

        public static Mesh Disc(float radius, int segments)
        {
            string key = $"disc{radius}{segments}";
            if (cache.TryGetValue(key, out var m) && m) return m;
            m = new Mesh { name = "Disque" };
            var v = new Vector3[segments + 1];
            var uv = new Vector2[segments + 1];
            var t = new int[segments * 3];
            uv[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                v[i + 1] = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                uv[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f);
                t[i * 3] = 0; t[i * 3 + 1] = (i + 1) % segments + 1; t[i * 3 + 2] = i + 1;
            }
            m.vertices = v;
            m.uv = uv;
            m.triangles = t;
            m.RecalculateNormals();
            return cache[key] = m;
        }

        /// <summary>Éventail plat (cône de vision posé au sol) avec transparence vers le bord.</summary>
        public static Mesh Fan(float radius, float angleDeg, int segments, Color color)
        {
            var m = new Mesh { name = "Cone_Vision" };
            var v = new Vector3[segments + 2];
            var c = new Color[segments + 2];
            var t = new int[segments * 3];
            v[0] = Vector3.zero;
            c[0] = color;
            for (int i = 0; i <= segments; i++)
            {
                float a = Mathf.Deg2Rad * (-angleDeg * 0.5f + angleDeg * i / segments);
                v[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * radius;
                c[i + 1] = new Color(color.r, color.g, color.b, color.a * 0.25f);
                if (i < segments) { t[i * 3] = 0; t[i * 3 + 1] = i + 1; t[i * 3 + 2] = i + 2; }
            }
            m.vertices = v;
            m.colors = c;
            m.triangles = t;
            m.RecalculateNormals();
            return m;
        }

        /// <summary>Arc-en-ciel : demi-anneau vertical à sept bandes (couleurs par sommet).</summary>
        public static Mesh Rainbow(float radius, float width, int segments)
        {
            Color[] bands =
            {
                new Color(1f, 0.25f, 0.25f), new Color(1f, 0.55f, 0.15f), new Color(1f, 0.92f, 0.25f), new Color(0.35f, 0.9f, 0.35f),
                new Color(0.25f, 0.65f, 1f), new Color(0.35f, 0.3f, 0.95f), new Color(0.75f, 0.35f, 1f)
            };
            var m = new Mesh { name = "Arc_En_Ciel" };
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            float bandW = width / bands.Length;
            for (int b = 0; b < bands.Length; b++)
            {
                float r0 = radius - b * bandW, r1 = r0 - bandW;
                int start = v.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float k = i / (float)segments;
                    float a = Mathf.PI * k;
                    var d = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                    v.Add(d * r0); v.Add(d * r1);
                    c.Add(bands[b]); c.Add(bands[b]);
                    uv.Add(new Vector2(k, 0f)); uv.Add(new Vector2(k, 1f));
                    if (i < segments)
                    {
                        int q = start + i * 2;
                        t.AddRange(new[] { q, q + 2, q + 1, q + 1, q + 2, q + 3 });
                    }
                }
            }
            m.SetVertices(v);
            m.SetColors(c);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}

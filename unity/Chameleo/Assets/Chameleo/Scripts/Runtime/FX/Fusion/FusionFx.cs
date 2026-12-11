using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Chameleo
{
    /// <summary>
    /// Objets visuels de la cinématique de fusion, créés à la demande sous un même parent (détruits avec la scène) : traînées et
    /// rubans de lumière, sphères lumineuses (shader « Lueur »), halos et ondes (shader « Halo »), étincelles, lumière ponctuelle.
    /// Tout est additif, sans texture de profondeur ni post-traitement supplémentaire (WebGL, qualité Mobile).
    /// </summary>
    public class FusionFx : MonoBehaviour
    {
        static readonly int ColorId = Shader.PropertyToID("_Color"), FillId = Shader.PropertyToID("_Fill"), RimId = Shader.PropertyToID("_Rim"),
                            CoreId = Shader.PropertyToID("_Core"), SpectrumId = Shader.PropertyToID("_Spectrum"), FadeId = Shader.PropertyToID("_Fade"),
                            TintId = Shader.PropertyToID("_Tint"), RadiusId = Shader.PropertyToID("_Radius"), WidthId = Shader.PropertyToID("_Width"),
                            RingId = Shader.PropertyToID("_Ring"), RaysId = Shader.PropertyToID("_Rays"), IntensityId = Shader.PropertyToID("_Intensity"),
                            SpinId = Shader.PropertyToID("_Spin"), CullId = Shader.PropertyToID("_Cull"),
                            AroundId = Shader.PropertyToID("_Around"), AroundCenterId = Shader.PropertyToID("_AroundCenter"), DeepId = Shader.PropertyToID("_Deep"),
                            DstBlendId = Shader.PropertyToID("_DstBlend"), CoverId = Shader.PropertyToID("_Cover");

        /// <summary>Part de la couleur d'origine remplacée par la lueur (enveloppes du cristal).</summary>
        public static void SetCover(Renderer r, float cover)
        {
            if (r) r.sharedMaterial.SetFloat(CoverId, cover);
        }

        Material glowTemplate, haloTemplate, ribbon, sparks;
        readonly List<Material> owned = new List<Material>();
        static Texture2D ribbonTexture;

        // Dégradé de Chaméléo (identique au shader ArcEnCielCommun.hlsl) : orange, or, vert, turquoise, bleu, violet, magenta.
        static readonly Color[] Keys =
        {
            new Color(1f, 0.42f, 0.08f), new Color(1f, 0.74f, 0.12f), new Color(0.3f, 0.8f, 0.22f), new Color(0.08f, 0.72f, 0.66f),
            new Color(0.16f, 0.45f, 1f), new Color(0.55f, 0.3f, 1f), new Color(0.88f, 0.26f, 0.78f)
        };

        public static Color Spectrum(float h)
        {
            float x = Mathf.Repeat(h, 1f) * Keys.Length;
            int i = Mathf.FloorToInt(x) % Keys.Length;
            float f = x - Mathf.Floor(x);
            return Color.Lerp(Keys[i], Keys[(i + 1) % Keys.Length], f * f * (3f - 2f * f));
        }

        public void Init(Material glow, Material halo)
        {
            glowTemplate = glow;
            haloTemplate = halo;
            ribbon = Own(new Material(MaterialLibrary.Particle(true)) { name = "M_Fusion_Ruban" });
            ribbon.SetTexture("_BaseMap", RibbonTexture());
            sparks = MaterialLibrary.Particle(true);
        }

        Material Own(Material m)
        {
            owned.Add(m);
            return m;
        }

        void OnDestroy()
        {
            foreach (var m in owned) if (m) Destroy(m);
        }

        /// <summary>Texture de ruban : douce sur la largeur, constante sur la longueur.</summary>
        static Texture2D RibbonTexture()
        {
            if (ribbonTexture) return ribbonTexture;
            const int h = 32;
            ribbonTexture = new Texture2D(4, h, TextureFormat.RGBA32, false) { name = "Ruban_Fusion", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < h; y++)
            {
                float v = (y + 0.5f) / h * 2f - 1f;
                float a = Mathf.Exp(-v * v * 5f);
                for (int x = 0; x < 4; x++) ribbonTexture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
            ribbonTexture.Apply(false, true);
            return ribbonTexture;
        }

        // ------------------------------------------------------------------ traînées et rubans

        /// <summary>Traînée de lumière accrochée à un objet (caméléon qui marche, ruban qui tournoie).</summary>
        public TrailRenderer Trail(Transform parent, Vector3 local, Color color, float width, float time)
        {
            var go = new GameObject("Trainee_" + parent.name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = local;
            var tr = go.AddComponent<TrailRenderer>();
            tr.sharedMaterial = ribbon;
            tr.time = time;
            tr.minVertexDistance = 0.04f;
            tr.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            tr.widthMultiplier = width;
            tr.colorGradient = TrailGradient(color);
            tr.shadowCastingMode = ShadowCastingMode.Off;
            tr.receiveShadows = false;
            tr.numCapVertices = 4;
            tr.textureMode = LineTextureMode.Stretch;
            tr.alignment = LineAlignment.View;
            return tr;
        }

        static Gradient TrailGradient(Color c)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.Lerp(c, Color.white, 0.55f), 0f), new GradientColorKey(c, 0.25f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.75f, 0.4f), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        // ------------------------------------------------------------------ sphères et colonne de lumière (shader Lueur)

        public Renderer Glow(string name, PrimitiveType shape, Color color, float fill, float rim, float core)
        {
            var go = GameObject.CreatePrimitive(shape);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Own(new Material(glowTemplate) { name = "M_" + name });
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            SetGlow(r, color, fill, rim, core);
            return r;
        }

        /// <summary>Grande ombre au sol, aux bords doux (Venon) : disque sombre transparent.</summary>
        public Renderer Shadow(string name)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(transform, false);
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            var m = Own(new Material(MaterialLibrary.Unlit(Color.clear)) { name = "M_" + name });
            MaterialLibrary.MakeTransparent(m, false);
            m.SetTexture("_BaseMap", ShadowTexture());
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return r;
        }

        static Texture2D shadowTexture;

        static Texture2D ShadowTexture()
        {
            if (shadowTexture) return shadowTexture;
            const int n = 64;
            shadowTexture = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "Ombre_Douce", wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = new Vector2((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f).magnitude;
                    shadowTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(0.35f, 0.98f, d))));
                }
            shadowTexture.Apply(false, true);
            return shadowTexture;
        }

        /// <summary>Passe de lumière posée sur un caméléon (couleur, remplissage, contour).</summary>
        public Material Overlay(Color color)
        {
            var m = Own(new Material(glowTemplate) { name = "M_Fusion_Coque" });
            SetGlow(m, color, 0f, 0f, 0f);
            return m;
        }

        public static void SetGlow(Renderer r, Color color, float fill, float rim, float core)
        {
            if (r) SetGlow(r.sharedMaterial, color, fill, rim, core);
        }

        public static void SetGlow(Material m, Color color, float fill, float rim, float core)
        {
            if (!m) return;
            m.SetColor(ColorId, color);
            m.SetFloat(FillId, fill);
            m.SetFloat(RimId, rim);
            m.SetFloat(CoreId, core);
        }

        public static void SetSpectrum(Renderer r, float amount, float fade = 0f)
        {
            if (!r) return;
            r.sharedMaterial.SetFloat(SpectrumId, amount);
            r.sharedMaterial.SetFloat(FadeId, fade);
        }

        // ------------------------------------------------------------------ halos et ondes (shader Halo)

        public Renderer Halo(string name, float ring, float core, float rays)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(transform, false);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = Own(new Material(haloTemplate) { name = "M_" + name });
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            SetHaloShape(r, ring, core, rays, 0.15f);
            SetHalo(r, 0f, 0.32f, 0.06f);
            return r;
        }

        public static void SetHalo(Renderer r, float intensity, float radius, float width)
        {
            if (!r) return;
            var m = r.sharedMaterial;
            m.SetFloat(IntensityId, intensity);
            m.SetFloat(RadiusId, radius);
            m.SetFloat(WidthId, width);
        }

        public static void SetHaloShape(Renderer r, float ring, float core, float rays, float spin)
        {
            if (!r) return;
            var m = r.sharedMaterial;
            m.SetFloat(RingId, ring);
            m.SetFloat(CoreId, core);
            m.SetFloat(RaysId, rays);
            m.SetFloat(SpinId, spin);
        }

        public static void SetTint(Renderer r, Color tint)
        {
            if (r) r.sharedMaterial.SetColor(TintId, tint);
        }

        /// <summary>Tourne un quad face à la caméra.</summary>
        public static void Billboard(Transform t, Camera cam)
        {
            if (t && cam) t.rotation = Quaternion.LookRotation(t.position - cam.transform.position, cam.transform.up);
        }

        /// <summary>Faces dessinées : Front cache les faces avant (une colonne qui entoure un personnage reste derrière lui).</summary>
        public static void SetCull(Renderer r, CullMode mode)
        {
            if (r) r.sharedMaterial.SetFloat(CullId, (float)mode);
        }

        /// <summary>
        /// Enveloppe lumineuse posée sur des objets du décor (le cristal du cœur) : copie de leur maillage, à peine agrandie, avec
        /// le shader Lueur. Indépendante de leurs matériaux, qui peuvent changer pendant la célébration.
        /// </summary>
        public List<Renderer> Shells(IEnumerable<Renderer> sources, float grow = 1.02f)
        {
            var list = new List<Renderer>();
            if (sources == null) return list;
            foreach (var src in sources)
            {
                if (!src || !src.TryGetComponent<MeshFilter>(out var mf) || !mf.sharedMesh) continue;
                var go = new GameObject("Enveloppe_" + src.name);
                go.transform.SetParent(transform, false);
                Vector3 pivot = src.bounds.center;
                go.transform.SetPositionAndRotation(pivot + (src.transform.position - pivot) * grow, src.transform.rotation);
                go.transform.localScale = src.transform.lossyScale * grow;
                go.AddComponent<MeshFilter>().sharedMesh = mf.sharedMesh;
                var r = go.AddComponent<MeshRenderer>();
                var m = Own(new Material(glowTemplate) { name = "M_Enveloppe_" + src.name });
                var slots = new Material[Mathf.Max(1, mf.sharedMesh.subMeshCount)];     // toutes les parties (socle et cristal)
                for (int k = 0; k < slots.Length; k++) slots[k] = m;
                r.sharedMaterials = slots;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                SetGlow(r, Color.white, 0f, 0f, 0f);
                SetSpectrum(r, 1f);
                r.sharedMaterial.SetFloat(AroundId, 1f);                        // une teinte par facette, tout autour du cristal
                r.sharedMaterial.SetVector(AroundCenterId, pivot);
                r.sharedMaterial.SetFloat(DeepId, 1f);
                r.sharedMaterial.SetFloat(DstBlendId, (float)BlendMode.OneMinusSrcAlpha);   // couleurs franches : la teinte pâle du cristal s'efface
                list.Add(r);
            }
            return list;
        }

        // ------------------------------------------------------------------ étincelles et lumière

        /// <summary>Étincelles des quatre couleurs qui s'échappent du point de fusion (émission pilotée par la séquence).</summary>
        public ParticleSystem Sparks(string name, Color[] colors)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.gravityModifier = -0.12f;
            main.maxParticles = 400;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var g = new Gradient { mode = GradientMode.Fixed };
            var keys = new GradientColorKey[colors.Length];
            for (int i = 0; i < colors.Length; i++) keys[i] = new GradientColorKey(colors[i], (i + 1f) / colors.Length);
            g.SetKeys(keys, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(g) { mode = ParticleSystemGradientMode.RandomColor };
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.25f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0f, 1f) });
            col.color = fade;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.2f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = sparks;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        public Light PointLight(string name, Color color, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            return l;
        }
    }
}

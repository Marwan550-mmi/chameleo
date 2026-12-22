using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Chameleo.EditorTools
{
    /// <summary>
    /// Refonte graphique (décembre 2026), commune aux quatre maps :
    ///  - matières : textures raccordables de Art/Refonte/Textures (calculées dans Blender, blender/scripts/refonte/textures.py)
    ///    posées par familles (roche, herbe, écorce, mousse…) ; les UV du décor sont en mètres (projection boîte faite dans
    ///    Blender), le pavage se règle donc en mètres par motif. Même table que blender/scripts/refonte/rflib.py ;
    ///  - eau : rides en relief (carte de normales de détail) qui défilent avec les ondes, surface lisse qui reflète ;
    ///  - reflets : une sonde de réflexion par map, calculée au chargement de la scène ;
    ///  - atmosphère : brouillard de profondeur exponentiel, étalonnage par map (virage partiel des ombres et des lumières,
    ///    lift / gamma / gain), halo lumineux plus doux.
    /// </summary>
    internal static class GraphicsBuilder
    {
        const string TexDir = ChameleoSetup.Root + "/Art/Refonte/Textures";
        const int TextureSize = 1024, Aniso = 8;

        static readonly string[] Untextured =
        {
            "M_Eau", "M_Cascade", "M_Ecume", "M_Brume", "M_Rayon", "M_Vent", "M_Etincelles", "M_Remous", "M_ArcEnCiel", "M_Lumi",
            "M_Rune", "M_Lanterne", "M_Fleur", "M_Esprit", "M_Yeux", "M_Trajet", "M_Alerte", "M_Source", "M_Metal", "M_Corde",
            "M_Banniere", "M_Soleil", "M_Poisson", "M_Predateur", "M_Rapace", "M_Flaque", "M_Pont_Cristal", "M_Champignon",
            "M_Bouclier", "M_Levier", "M_Ancrage", "M_RocherAppui", "M_Cernes",
        };

        static readonly (string[] prefixes, string tex, float tile, float bump)[] Families =
        {
            (new[] { "M_Stalactite", "M_Stalagmite", "M_Roche_Grotte", "M_Paroi" }, "Roche_Grotte", 3f, 1f),
            (new[] { "M_Sol_Grotte" }, "Terre", 3f, 0.9f),
            (new[] { "M_Roche", "M_Menhir", "M_Pierre", "M_Caillou", "M_Montagne", "M_Hex_", "M_Dalle", "M_Rocher", "M_Fond_Bassin",
                     "M_Lit_Riviere", "M_Falaise", "M_Fond_Ombre" }, "Roche", 3f, 1f),
            (new[] { "M_Herbe" }, "Herbe", 4f, 0.8f),
            (new[] { "M_Terre", "M_Chemin", "M_Sentier" }, "Terre", 2.5f, 1f),
            (new[] { "M_Mousse" }, "Mousse", 2f, 0.8f),
            (new[] { "M_Tronc", "M_Ecorce", "M_Racine", "M_Liane" }, "Ecorce", 1.6f, 1f),
            (new[] { "M_Bois", "M_Souche", "M_Planche" }, "Bois", 1.5f, 0.8f),
            (new[] { "M_Feuillage", "M_Feuille", "M_Pin", "M_Fougere", "M_Massette", "M_Roseau", "M_Nenuphar", "M_Tige" }, "Feuillage", 2f, 0.7f),
            (new[] { "M_Nuage", "M_Neige" }, "Nuage", 8f, 0.5f),
            (new[] { "M_Cristal" }, "Cristal", 1.5f, 0.8f),
        };

        /// <summary>Famille de matière d'un matériau (texture, mètres par motif, relief) ; faux pour l'eau, les voiles, les signaux.</summary>
        internal static bool TryFamily(string name, bool cave, out string tex, out float tile, out float bump)
        {
            tex = null;
            tile = bump = 0f;
            if (Untextured.Any(name.StartsWith)) return false;
            foreach (var f in Families)
            {
                if (!f.prefixes.Any(name.StartsWith)) continue;
                tex = cave && f.tex == "Roche" ? "Roche_Grotte" : f.tex;
                tile = f.tile;
                bump = f.bump;
                return true;
            }
            return false;
        }

        /// <summary>Texture de la refonte, importée en haute qualité (anisotrope, répétée, compression HQ ; normales en carte de normales).</summary>
        internal static Texture2D Texture(string tex, bool normal)
        {
            string path = $"{TexDir}/T_{tex}_{(normal ? "N" : "A")}.png";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return null;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type || ti.sRGBTexture == normal || ti.anisoLevel != Aniso || ti.wrapMode != TextureWrapMode.Repeat
                || ti.maxTextureSize != TextureSize || ti.textureCompression != TextureImporterCompression.CompressedHQ || !ti.mipmapEnabled)
            {
                ti.textureType = type;
                ti.sRGBTexture = !normal;
                ti.anisoLevel = Aniso;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.mipmapEnabled = true;
                ti.maxTextureSize = TextureSize;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Pose couleur nuancée et relief sur les matériaux du décor ; la couleur de base du matériau est conservée (multipliée).</summary>
        internal static int Surfaces(IEnumerable<Material> materials, bool cave = false)
        {
            int n = 0;
            foreach (var m in materials.Where(x => x).Distinct())
            {
                if (!m.HasProperty("_BaseMap") || !m.HasProperty("_BumpMap")) continue;
                if (!TryFamily(m.name, cave, out var tex, out float tile, out float bump)) continue;
                var albedo = Texture(tex, false);
                var normal = Texture(tex, true);
                if (!albedo || !normal)
                {
                    Debug.LogWarning($"REFONTE textures introuvables pour la famille {tex} ({m.name})");
                    continue;
                }
                m.SetTexture("_BaseMap", albedo);
                m.SetTextureScale("_BaseMap", Vector2.one / tile);
                m.SetTextureOffset("_BaseMap", Vector2.zero);
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", bump);
                m.EnableKeyword("_NORMALMAP");
                EditorUtility.SetDirty(m);
                n++;
            }
            Debug.Log($"REFONTE_SURFACES {n} matériaux texturés");
            return n;
        }

        /// <summary>
        /// Eau : caustiques lumineux et rides en relief de ~`rippleMeters` m (carte de normales de détail ; pavages calculés depuis
        /// la taille réelle des UV de chaque nappe), qui défilent ; surface très lisse pour les reflets du ciel et du décor. La
        /// texture d'ondes d'origine, transparente par endroits, laissait le reflet du ciel blanchir l'eau.
        /// </summary>
        internal static int Water(Transform root, float rippleMeters = 5f, float strength = 0.6f)
        {
            var ripple = Texture("Eau", true);
            var caustics = Texture("Eau", false);
            if (!ripple || !caustics) return 0;
            var scale = new Dictionary<Material, float>();
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mf = r.GetComponent<MeshFilter>();
                if (!mf || !mf.sharedMesh) continue;
                foreach (var m in r.sharedMaterials.Where(x => x && x.name.StartsWith("M_Eau")))
                {
                    float metersPerUv = MetersPerUv(mf.sharedMesh, r.transform);
                    if (metersPerUv > 0f && (!scale.TryGetValue(m, out float s) || metersPerUv > s)) scale[m] = metersPerUv;
                }
            }
            var scrollers = Object.FindObjectsByType<UVScroller>(FindObjectsSortMode.None);
            foreach (var kv in scale)
            {
                var m = kv.Key;
                m.SetTexture("_BaseMap", caustics);                       // sans canal alpha : la couleur de l'eau domine le reflet
                m.SetTextureScale("_BaseMap", Vector2.one * Mathf.Max(1f, kv.Value / (rippleMeters * 1.6f)));
                m.SetTexture("_DetailNormalMap", ripple);
                m.SetFloat("_DetailNormalMapScale", strength);
                m.SetTextureScale("_DetailAlbedoMap", Vector2.one * Mathf.Max(1f, kv.Value / rippleMeters));
                m.EnableKeyword("_DETAIL_MULX2");
                m.SetFloat("_Smoothness", 0.94f);
                var glow = m.GetColor("_EmissionColor");
                Color.RGBToHSV(glow, out _, out float sat, out _);
                if (m.IsKeywordEnabled("_EMISSION") && sat < 0.05f)   // lueur grise héritée de l'import : elle blanchissait l'eau
                {
                    m.DisableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.black);
                }
                EditorUtility.SetDirty(m);
                foreach (var s in scrollers.Where(x => x.material == m)) s.detailSpeed = new Vector2(-0.018f, 0.011f);
            }
            Debug.Log($"REFONTE_EAU {scale.Count} nappes ridées");
            return scale.Count;
        }

        /// <summary>Mètres couverts par une unité d'UV (le long de la plus grande dimension du maillage).</summary>
        static float MetersPerUv(Mesh mesh, Transform t)
        {
            var uv = mesh.uv;
            var v = mesh.vertices;
            if (uv == null || uv.Length != v.Length || uv.Length < 3) return 0f;
            Vector2 lo = uv[0], hi = uv[0];
            foreach (var u in uv) { lo = Vector2.Min(lo, u); hi = Vector2.Max(hi, u); }
            float span = Mathf.Max(hi.x - lo.x, hi.y - lo.y);
            var size = Vector3.Scale(mesh.bounds.size, t.lossyScale);
            float world = Mathf.Max(size.x, size.y, size.z);
            return span > 1e-4f ? world / span : 0f;
        }

        /// <summary>
        /// Sonde de réflexion de la map, pré-calculée à la construction (cubemap enregistrée dans `path`) : reflets du ciel, des
        /// falaises et du feuillage sur l'eau et les cristaux, identiques dans l'éditeur et dans le jeu, sans coût au chargement.
        /// Seul le décor (`staticRoots`) y figure, jamais les personnages.
        /// </summary>
        internal static ReflectionProbe ReflectionProbe(Transform parent, Vector3 center, Vector3 size, string path, float intensity = 1f,
                                                        params GameObject[] staticRoots)
        {
            foreach (var root in staticRoots.Where(r => r))
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, GameObjectUtility.GetStaticEditorFlags(t.gameObject) | StaticEditorFlags.ReflectionProbeStatic);
            var go = new GameObject("Reflets_Map");
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var p = go.AddComponent<ReflectionProbe>();
            p.mode = ReflectionProbeMode.Baked;
            p.size = size;
            p.resolution = 256;
            p.hdr = true;
            p.intensity = intensity;
            p.boxProjection = false;
            p.clearFlags = ReflectionProbeClearFlags.Skybox;
            p.farClipPlane = 800f;
            if (!Lightmapping.BakeReflectionProbe(p, path))
            {
                Debug.LogWarning($"REFONTE_REFLETS calcul impossible ({path}) : reflets du ciel seuls");
                Object.DestroyImmediate(go);
                return null;
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            float peak = ProbePeak(AssetDatabase.LoadAssetAtPath<Texture>(path));
            for (int retry = 1; peak > ProbePeakLimit && retry <= ProbeRetries; retry++)
            {
                // pixels saturés : ils teinteraient toute la map. La sonde est éteinte pendant le nouveau calcul, sinon le décor
                // y serait éclairé par les reflets saturés du calcul précédent.
                Debug.LogWarning($"REFONTE_REFLETS saturés (pic {peak:0}) : nouveau calcul {retry} de {path}");
                p.intensity = 0f;
                Lightmapping.BakeReflectionProbe(p, path);
                p.intensity = intensity;
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
                peak = ProbePeak(AssetDatabase.LoadAssetAtPath<Texture>(path));
            }
            if (peak > ProbePeakLimit) Debug.LogError($"REFONTE_REFLETS toujours saturés (pic {peak:0}) : {path} teintera la map");
            p.mode = ReflectionProbeMode.Custom;
            p.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            Debug.Log($"REFONTE_REFLETS {path} {(p.customBakedTexture ? "ok" : "absente")}, pic {peak:0.0}");
            return p;
        }

        /// <summary>Au-delà, un pixel de la carte de reflets est aberrant (le plus vif légitime, un œil lumineux, vaut moins de 10).</summary>
        const float ProbePeakLimit = 1000f;
        const int ProbeRetries = 4;

        /// <summary>
        /// Plus forte valeur (ou infini si un pixel est invalide) de la carte de reflets, vue comme un ciel dans les six directions
        /// par une caméra temporaire (la carte est compressée en BC6H : illisible directement) ; -1 si le contrôle est impossible.
        /// </summary>
        internal static float ProbePeak(Texture texture)
        {
            var shader = Shader.Find("Skybox/Cubemap");
            if (!(texture is Cubemap cube) || !shader) return -1f;
            const int Size = 128;
            var sky = new Material(shader);
            sky.SetTexture("_Tex", cube);
            sky.SetFloat("_Exposure", 1f);
            var savedSky = RenderSettings.skybox;
            RenderSettings.skybox = sky;
            var go = new GameObject("Controle_Reflets") { hideFlags = HideFlags.HideAndDontSave };
            var cam = go.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = 0;
            cam.fieldOfView = 90f;
            cam.allowHDR = true;
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGBHalf);
            cam.targetTexture = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGBAHalf, false, true);
            var active = RenderTexture.active;
            float peak = 0f;
            try
            {
                var directions = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
                foreach (var d in directions)
                {
                    cam.transform.rotation = Quaternion.LookRotation(d, Mathf.Abs(d.y) > 0.5f ? Vector3.forward : Vector3.up);
                    cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                    foreach (var c in tex.GetPixels())
                    {
                        float v = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                        if (float.IsNaN(v) || float.IsInfinity(v)) return float.PositiveInfinity;
                        peak = Mathf.Max(peak, v);
                    }
                }
            }
            finally
            {
                RenderTexture.active = active;
                RenderSettings.skybox = savedSky;
                cam.targetTexture = null;
                rt.Release();
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(sky);
            }
            return peak;
        }

        /// <summary>Brouillard de profondeur : presque nul autour des caméléons, il enveloppe le lointain (perspective aérienne).</summary>
        internal static void Fog(Color color, float density)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = color;
            RenderSettings.fogDensity = density;
        }

        /// <summary>Ambiance colorée d'une map.</summary>
        internal struct Look
        {
            public Color shadows, highlights;
            public float balance;
            public Vector4 lift, gamma, gain;
            public float bloomScatter;
            public Color bloomTint;
        }

        internal static readonly Look Forest = new Look
        {
            shadows = new Color(0.36f, 0.56f, 0.58f), highlights = new Color(1f, 0.86f, 0.62f), balance = -12f,
            lift = new Vector4(0.98f, 1f, 1.03f, -0.02f), gamma = new Vector4(1f, 1.01f, 0.98f, 0.02f), gain = new Vector4(1.03f, 1f, 0.95f, 0.02f),
            bloomScatter = 0.72f, bloomTint = new Color(1f, 0.93f, 0.8f),
        };

        internal static readonly Look Falls = new Look
        {
            shadows = new Color(0.34f, 0.5f, 0.62f), highlights = new Color(1f, 0.9f, 0.72f), balance = -8f,
            lift = new Vector4(0.97f, 1f, 1.04f, -0.02f), gamma = new Vector4(0.99f, 1f, 1.01f, 0.02f), gain = new Vector4(1.02f, 1f, 0.97f, 0.02f),
            bloomScatter = 0.75f, bloomTint = new Color(0.92f, 0.97f, 1f),
        };

        internal static readonly Look Cave = new Look
        {
            shadows = new Color(0.46f, 0.47f, 0.6f), highlights = new Color(0.98f, 0.94f, 1f), balance = 0f,
            lift = new Vector4(1f, 1f, 1.02f, -0.02f), gamma = new Vector4(1f, 1f, 1f, 0f), gain = new Vector4(1f, 0.99f, 1f, 0.02f),
            bloomScatter = 0.78f, bloomTint = new Color(0.94f, 0.92f, 1f),
        };

        internal static readonly Look Canopy = new Look
        {
            shadows = new Color(0.4f, 0.48f, 0.64f), highlights = new Color(1f, 0.84f, 0.6f), balance = 6f,
            lift = new Vector4(0.98f, 0.99f, 1.04f, -0.02f), gamma = new Vector4(1.01f, 1f, 0.98f, 0.01f), gain = new Vector4(1.04f, 1f, 0.94f, 0.03f),
            bloomScatter = 0.78f, bloomTint = new Color(1f, 0.9f, 0.75f),
        };

        /// <summary>Ajoute l'étalonnage d'une map à un profil de post-traitement (et adoucit son halo lumineux).</summary>
        internal static void Atmosphere(VolumeProfile p, Look look)
        {
            if (!p) return;
            var added = new List<VolumeComponent>();
            if (!p.TryGet(out SplitToning st)) added.Add(st = p.Add<SplitToning>(true));
            st.shadows.Override(look.shadows);
            st.highlights.Override(look.highlights);
            st.balance.Override(look.balance);
            if (!p.TryGet(out LiftGammaGain lgg)) added.Add(lgg = p.Add<LiftGammaGain>(true));
            lgg.lift.Override(look.lift);
            lgg.gamma.Override(look.gamma);
            lgg.gain.Override(look.gain);
            if (p.TryGet(out Bloom bloom))
            {
                bloom.scatter.Override(look.bloomScatter);
                bloom.tint.Override(look.bloomTint);
                bloom.highQualityFiltering.Override(true);
            }
            foreach (var c in added) AssetDatabase.AddObjectToAsset(c, p);
            EditorUtility.SetDirty(p);
        }
    }
}

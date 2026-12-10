using System;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Réglages de rendu essayés au lancement de l'application (« -chameleo-rendu echelle=0.7,filtre=stp,ssao=demi,… ») pour
    /// mesurer le coût réel de chaque poste sur la machine. Rien n'est enregistré : sans l'option, le rendu reste celui du projet.
    /// Clés : echelle, filtre (stp|fsr|lin|auto), msaa (1|2|4), ombres (512…4096), cascades (1…4), distance (m), douces (0|1),
    /// lumieres (ombres des lumières secondaires 0|1), ssao (0|1|demi), ssaosource (prof|normales), post (0|1), hdr (0|1).
    /// </summary>
    public static class RenderTuning
    {
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        static bool postProcessing = true;
        public static string Applied { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot()
        {
#if !UNITY_EDITOR && !UNITY_WEBGL
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-chameleo-rendu");
            if (i < 0 || i + 1 >= args.Length) return;
            Apply(args[i + 1]);
#endif
        }

        public static void Apply(string spec)
        {
            var urp = QualitySettings.renderPipeline as UniversalRenderPipelineAsset ?? GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (!urp) { Debug.LogWarning("CHAMELEO_RENDU pas de pipeline URP"); return; }
            foreach (var part in spec.Split(','))
            {
                var kv = part.Split('=');
                if (kv.Length != 2) continue;
                string key = kv[0].Trim().ToLowerInvariant(), value = kv[1].Trim().ToLowerInvariant();
                try { Set(urp, key, value); }
                catch (Exception e) { Debug.LogWarning($"CHAMELEO_RENDU {key}={value} impossible : {e.Message}"); }
            }
            Applied = spec;
            SceneManager.sceneLoaded += (s, m) => ApplyCameras();
            Debug.Log($"CHAMELEO_RENDU {spec} → échelle {urp.renderScale}, filtre {urp.upscalingFilter}, msaa {urp.msaaSampleCount}, " +
                      $"ombres {urp.mainLightShadowmapResolution} × {urp.shadowCascadeCount} sur {urp.shadowDistance} m, hdr {urp.supportsHDR}");
        }

        static void Set(UniversalRenderPipelineAsset urp, string key, string value)
        {
            float f = 0f;
            float.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out f);
            bool on = value == "1" || value == "oui" || value == "demi";
            switch (key)
            {
                case "echelle": urp.renderScale = f; break;
                case "filtre":
                    urp.upscalingFilter = value == "stp" ? UpscalingFilterSelection.STP : value == "fsr" ? UpscalingFilterSelection.FSR
                                        : value == "lin" ? UpscalingFilterSelection.Linear : UpscalingFilterSelection.Auto;
                    break;
                case "msaa": urp.msaaSampleCount = Mathf.Max(1, (int)f); break;
                case "ombres": Field(urp, "m_MainLightShadowmapResolution", Enum.ToObject(FieldType(urp, "m_MainLightShadowmapResolution"), (int)f)); break;
                case "cascades": urp.shadowCascadeCount = Mathf.Clamp((int)f, 1, 4); break;
                case "distance": urp.shadowDistance = f; break;
                case "douces": Field(urp, "m_SoftShadowsSupported", on); break;
                case "lumieres": Field(urp, "m_AdditionalLightShadowsSupported", on); break;
                case "hdr": urp.supportsHDR = on; break;
                case "post": postProcessing = on; break;
                case "ssao": Ssao(urp, value); break;
                case "ssaosource": SsaoSetting(urp, "Source", value == "normales" ? 1 : 0); break;
            }
        }

        static void Ssao(UniversalRenderPipelineAsset urp, string value)
        {
            foreach (var feature in Features(urp))
            {
                if (!feature || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                feature.SetActive(value != "0");
                if (value == "demi") SsaoSetting(urp, "Downsample", true);
            }
        }

        static void SsaoSetting(UniversalRenderPipelineAsset urp, string name, object value)
        {
            foreach (var feature in Features(urp))
            {
                if (!feature || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var settings = feature.GetType().GetField("m_Settings", Any)?.GetValue(feature);
                var field = settings?.GetType().GetField(name, Any);
                if (field == null) continue;
                field.SetValue(settings, field.FieldType.IsEnum ? Enum.ToObject(field.FieldType, value) : value);
                feature.Create();
            }
        }

        static ScriptableRendererFeature[] Features(UniversalRenderPipelineAsset urp)
        {
            var list = typeof(UniversalRenderPipelineAsset).GetField("m_RendererDataList", Any)?.GetValue(urp) as ScriptableRendererData[];
            if (list == null || list.Length == 0 || !list[0]) return new ScriptableRendererFeature[0];
            return list[0].rendererFeatures.ToArray();
        }

        static Type FieldType(object target, string name) => target.GetType().GetField(name, Any).FieldType;

        static void Field(object target, string name, object value) => target.GetType().GetField(name, Any).SetValue(target, value);

        static void ApplyCameras()
        {
            if (postProcessing) return;
            foreach (var cam in Camera.allCameras)
                if (cam.TryGetComponent(out UniversalAdditionalCameraData data)) data.renderPostProcessing = false;
        }
    }
}

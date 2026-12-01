using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Chameleo
{
    /// <summary>
    /// Flou doux du décor derrière un menu (pause, choix du monde, réglages) : profondeur de champ gaussienne et légère baisse
    /// d'exposition, en fondu. Le jeu reste visible mais passe au second plan.
    /// </summary>
    public static class UIBlur
    {
        static Volume volume;

        public static float Weight => volume ? volume.weight : 0f;

        public static void Set(float target, float duration = UITheme.Slow)
        {
            if (!Application.isPlaying) return;
            if (!volume)
            {
                if (target <= 0f) return;
                Create();
            }
            float from = volume.weight;
            var v = volume;
            UIMotion.Run(v, "flou", duration, Ease.OutCubic, k => { if (v) v.weight = Mathf.Lerp(from, target, k); });
        }

        static void Create()
        {
            var go = new GameObject("Flou_Interface");
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 200f;
            volume.weight = 0f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var dof = profile.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianStart.Override(0f);
            dof.gaussianEnd.Override(0.6f);
            dof.gaussianMaxRadius.Override(1.5f);
            dof.highQualitySampling.Override(true);
            var color = profile.Add<ColorAdjustments>(true);
            color.postExposure.Override(-0.45f);
            color.saturation.Override(-20f);
            volume.profile = profile;
        }
    }
}

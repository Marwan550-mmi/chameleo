using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Chameleo
{
    /// <summary>
    /// Qualité de l'image dans le navigateur (demande de Radouan, 31/12/2026). Le jeu commence toujours au plus beau : image entière,
    /// bords lissés, ombres douces, creux ombrés. Si l'ordinateur n'y arrive pas plusieurs secondes de suite, on baisse d'un cran, sans
    /// rien couper de l'action. Si baisser ne change rien, la carte graphique n'y est pour rien : on remonte et on n'y touche plus.
    /// Rien n'est enregistré : un ralentissement passager (un autre programme ouvert) ne condamne pas les parties suivantes.
    /// </summary>
    public class QualiteImage : MonoBehaviour
    {
        public enum Cran { Legere, Equilibree, Belle }

        /// <summary>Décide du cran d'après les moyennes d'images par seconde. Sans Unity : se teste avec des nombres.</summary>
        public class Juge
        {
            public const float Lent = 48f, GainUtile = 1.12f;
            public const int MesuresLentes = 2;
            public Cran Cran { get; private set; } = Cran.Belle;
            /// <summary>Vrai quand baisser n'aide pas : plus aucun changement.</summary>
            public bool Fixe { get; private set; }
            int slow;
            float before = -1f;

            /// <summary>Une mesure de plus ; vrai si le cran change.</summary>
            public bool Mesure(float fps)
            {
                if (Fixe) return false;
                if (before > 0f)                                              // première mesure après une baisse : a-t-elle servi ?
                {
                    bool helped = fps >= before * GainUtile;
                    before = -1f;
                    if (!helped)
                    {
                        Fixe = true;
                        Cran++;
                        return true;
                    }
                }
                slow = fps < Lent ? slow + 1 : 0;
                if (slow < MesuresLentes || Cran == Cran.Legere) return false;
                slow = 0;
                before = fps;
                Cran--;
                return true;
            }
        }

        const float Window = 3f, AfterLoad = 5f, Hiccup = 0.25f;

        readonly Juge judge = new Juge();
        float window, sinceChange;
        int frames;

#if UNITY_WEBGL && !UNITY_EDITOR
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("Qualite_Image");
            DontDestroyOnLoad(go);
            go.AddComponent<QualiteImage>();
        }
#endif

        void OnEnable()
        {
            SceneManager.sceneLoaded += OnLoaded;
            Apply(judge.Cran);
        }

        void OnDisable() => SceneManager.sceneLoaded -= OnLoaded;

        void OnLoaded(Scene scene, LoadSceneMode mode)
        {
            Apply(judge.Cran);                                                // le soleil de la nouvelle map suit le cran en cours
            Restart();
        }

        void Restart()
        {
            window = sinceChange = 0f;
            frames = 0;
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            sinceChange += dt;
            if (sinceChange < AfterLoad || dt > Hiccup || !Application.isFocused) return;   // chargement, onglet caché, image isolée : on ne juge pas
            window += dt;
            frames++;
            if (window < Window) return;
            float fps = frames / window;
            window = 0f;
            frames = 0;
            if (!judge.Mesure(fps)) return;
            Apply(judge.Cran);
            Restart();
            Debug.Log($"CHAMELEO_IMAGE {fps:0} images/s : qualité {judge.Cran}");
        }

        /// <summary>Applique un cran au rendu en cours.</summary>
        public static void Apply(Cran cran)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp)) return;
            urp.renderScale = cran == Cran.Legere ? 0.8f : 1f;
            urp.msaaSampleCount = cran == Cran.Belle ? 4 : cran == Cran.Equilibree ? 2 : 1;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional && l.shadows != LightShadows.None) l.shadows = cran == Cran.Legere ? LightShadows.Hard : LightShadows.Soft;
            foreach (var data in urp.rendererDataList)
                if (data)
                    foreach (var feature in data.rendererFeatures)
                        if (feature && feature.name == "ScreenSpaceAmbientOcclusion") feature.SetActive(cran == Cran.Belle);
        }
    }
}

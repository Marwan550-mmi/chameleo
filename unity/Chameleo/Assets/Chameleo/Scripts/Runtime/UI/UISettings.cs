using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Réglages du joueur, conservés entre les parties : volume des effets, volume de la musique, animations réduites.
    /// Modifiables depuis l'accueil et la pause.
    /// </summary>
    public static class UISettings
    {
        const string KeySfx = "chameleo.volume.effets", KeyMusic = "chameleo.volume.musique", KeyMotion = "chameleo.animations.reduites";
        static bool loaded, reduced;
        static float sfx = 0.8f, music = 0.55f;

        public static float SfxVolume { get { Load(); return sfx; } set { Load(); sfx = Mathf.Clamp01(value); Save(); } }
        public static float MusicVolume { get { Load(); return music; } set { Load(); music = Mathf.Clamp01(value); Save(); } }
        public static bool ReducedMotion { get { Load(); return reduced; } set { Load(); reduced = value; Save(); } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Boot() { loaded = false; Load(); }

        static void Load()
        {
            if (loaded) return;
            loaded = true;
            sfx = Mathf.Clamp01(PlayerPrefs.GetFloat(KeySfx, 0.8f));
            music = Mathf.Clamp01(PlayerPrefs.GetFloat(KeyMusic, 0.55f));
            reduced = PlayerPrefs.GetInt(KeyMotion, 0) == 1 || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-chameleo-animations-reduites") >= 0;
            Apply();
        }

        static void Save()
        {
            PlayerPrefs.SetFloat(KeySfx, sfx);
            PlayerPrefs.SetFloat(KeyMusic, music);
            PlayerPrefs.SetInt(KeyMotion, reduced ? 1 : 0);
            PlayerPrefs.Save();
            Apply();
        }

        static void Apply()
        {
            AudioManager.SfxVolume = sfx;
            AudioManager.MusicVolume = music;
            AudioManager.ApplyVolumes();
        }

        /// <summary>Texte d'un volume pour l'interface : « 80 % » ou « Coupé ».</summary>
        public static string Percent(float v) => v <= 0.001f ? "Coupé" : $"{Mathf.RoundToInt(v * 100f)} %";
    }
}

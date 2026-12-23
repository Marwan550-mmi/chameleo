using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>Ambiance sonore d'une map.</summary>
    public enum Ambience { Water, Forest, Cave, Canopy }

    public enum Sfx
    {
        Jump, Land, TongueOut, TongueHit, Splash, Hurt, ShieldUp, ShieldBlock, Force, LogRoll, Reveal, Anticipate,
        Alert, Hiss, Plate, Ring, Zip, FishJump, Success, Camouflage, Click, PalierComplete, Fall,
        UiMove, UiSelect, UiConfirm, UiBack, UiJoin, UiLeave, UiObjective, UiToast,
        Crack, Crumble, Drum, Wrong, Rumble, Charge, Launch, Thud, Teaser
    }

    /// <summary>Sons et musiques synthétisés à l'exécution (aucun fichier audio externe, aucune licence à gérer).</summary>
    public static class AudioManager
    {
        const int PoolSize = 14;
        static GameObject host;
        static AudioSource[] pool;
        static AudioSource music, ambience;
        static int next;
        static readonly Dictionary<Sfx, AudioClip> clips = new Dictionary<Sfx, AudioClip>();
        public static float SfxVolume = 0.8f, MusicVolume = 0.55f;
        public static bool Muted;
        public static bool MusicPlaying => music && music.isPlaying;

        /// <summary>Applique les volumes réglés (menu Paramètres) à la musique et à l'ambiance en cours.</summary>
        public static void ApplyVolumes()
        {
            if (!host) return;
            if (music) music.volume = MusicVolume;
            if (ambience) ambience.volume = Mathf.Min(ambience.volume, 1f) * (MusicVolume > 0.001f ? 1f : 0f);
        }

        /// <summary>Son d'interface (non spatialisé, sans variation de hauteur).</summary>
        public static void PlayUI(Sfx id, float volume = 1f)
        {
            if (Muted || !Application.isPlaying) return;
            Ensure();
            var src = pool[next];
            next = (next + 1) % PoolSize;
            src.clip = Get(id);
            src.volume = volume * SfxVolume;
            src.pitch = 1f;
            src.ignoreListenerPause = true;      // les sons d'interface restent audibles pendant la pause
            src.Play();
        }

        static void Ensure()
        {
            if (host) return;
            host = new GameObject("AudioManager");
            UnityEngine.Object.DontDestroyOnLoad(host);
            pool = new AudioSource[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                pool[i] = host.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].spatialBlend = 0f;
            }
            music = host.AddComponent<AudioSource>();
            music.loop = true;
            music.playOnAwake = false;
            ambience = host.AddComponent<AudioSource>();
            ambience.loop = true;
            ambience.playOnAwake = false;
        }

        /// <summary>Son à hauteur fixe (une note par signe, pour le jeu de mémoire du gardien).</summary>
        public static void PlayNote(Sfx id, float pitch, float volume = 1f)
        {
            if (Muted || !Application.isPlaying) return;
            Ensure();
            var src = pool[next];
            next = (next + 1) % PoolSize;
            src.clip = Get(id);
            src.volume = volume * SfxVolume;
            src.pitch = pitch;
            src.ignoreListenerPause = false;
            src.Play();
        }

        public static void Play(Sfx id, Vector3 position, float volume = 1f)
        {
            if (Muted || !Application.isPlaying) return;
            Ensure();
            var src = pool[next];
            next = (next + 1) % PoolSize;
            src.clip = Get(id);
            src.volume = volume * SfxVolume;
            src.pitch = UnityEngine.Random.Range(0.95f, 1.05f);
            src.ignoreListenerPause = false;
            src.Play();
        }

        public static void PlayMusic(AudioClip clip, bool loop)
        {
            if (Muted || !Application.isPlaying) return;
            Ensure();
            music.clip = clip;
            music.loop = loop;
            music.pitch = 1f;
            music.volume = MusicVolume;
            music.Play();
        }

        /// <summary>Tension de la musique en cours : allure (1 : normale) et part du volume réglé. Remise à zéro par <see cref="PlayMusic"/>.</summary>
        public static void MusicTension(float pitch, float volume)
        {
            if (!music) return;
            music.pitch = pitch;
            music.volume = MusicVolume * volume;
        }

        public static void PlayAmbience(AudioClip clip, float volume)
        {
            if (Muted || !Application.isPlaying) return;
            Ensure();
            ambience.clip = clip;
            ambience.volume = volume;
            ambience.Play();
        }

        public static AudioClip Get(Sfx id)
        {
            if (clips.TryGetValue(id, out var c) && c) return c;
            return clips[id] = ProceduralAudio.Make(id);
        }
    }

    /// <summary>Synthèse simple : notes à enveloppe, bruit filtré, glissandos.</summary>
    public static class ProceduralAudio
    {
        public const int Rate = 44100;
        static readonly System.Random rng = new System.Random(7);
        static float lpState;

        public static AudioClip Make(Sfx id)
        {
            switch (id)
            {
                case Sfx.Jump: return Clip(id, 0.18f, (t, d) => Tone(t, Lerp(320, 620, t / d), 0) * Env(t, d, 0.005f, 0.12f) * 0.35f);
                case Sfx.Land: return Clip(id, 0.15f, (t, d) => Noise(0.25f) * Env(t, d, 0.002f, 0.1f) * 0.5f);
                case Sfx.TongueOut: return Clip(id, 0.2f, (t, d) => (Tone(t, Lerp(900, 300, t / d), 1) * 0.5f + Noise(0.6f) * 0.2f) * Env(t, d, 0.003f, 0.15f) * 0.35f);
                case Sfx.TongueHit: return Clip(id, 0.12f, (t, d) => Tone(t, 180, 0) * Env(t, d, 0.001f, 0.1f) * 0.6f);
                case Sfx.Splash: return Clip(id, 0.7f, (t, d) => Noise(0.15f + 0.6f * t / d) * Env(t, d, 0.01f, 0.6f) * 0.5f);
                case Sfx.Hurt: return Clip(id, 0.3f, (t, d) => Tone(t, Lerp(440, 220, t / d), 2) * Env(t, d, 0.005f, 0.25f) * 0.35f);
                case Sfx.ShieldUp: return Clip(id, 0.8f, (t, d) => (Tone(t, 523, 0) + Tone(t, 659, 0) + Tone(t, 784, 0)) / 3f * Env(t, d, 0.08f, 0.6f) * 0.5f);
                case Sfx.ShieldBlock: return Clip(id, 0.35f, (t, d) => (Tone(t, 1046, 0) + Noise(0.4f) * 0.3f) * Env(t, d, 0.002f, 0.3f) * 0.4f);
                case Sfx.Force: return Clip(id, 0.4f, (t, d) => (Tone(t, Lerp(110, 60, t / d), 0) + Noise(0.1f) * 0.4f) * Env(t, d, 0.005f, 0.35f) * 0.7f);
                case Sfx.LogRoll: return Clip(id, 1.3f, (t, d) => Noise(0.05f) * (0.6f + 0.4f * Mathf.Sin(t * 28f)) * Env(t, d, 0.05f, 1.1f) * 0.6f);
                case Sfx.Reveal: return Arpeggio(id, new[] { 784f, 988f, 1175f, 1568f }, 0.09f, 0.5f, 0.35f);
                case Sfx.Anticipate: return Clip(id, 0.6f, (t, d) => Tone(t, 660 + 40 * Mathf.Sin(t * 30f), 0) * Env(t, d, 0.02f, 0.5f) * 0.35f);
                case Sfx.Alert: return Clip(id, 0.42f, (t, d) => Tone(t, t < d / 2 ? 880 : 698, 0) * Env(t, d, 0.012f, 0.36f) * 0.32f);   // deux notes douces, pas de sirène
                case Sfx.Hiss: return Clip(id, 0.8f, (t, d) => Noise(0.9f) * Env(t, d, 0.05f, 0.6f) * 0.35f);
                case Sfx.Plate: return Clip(id, 0.12f, (t, d) => Tone(t, 260, 1) * Env(t, d, 0.001f, 0.1f) * 0.35f);
                case Sfx.Ring: return Arpeggio(id, new[] { 523f, 784f, 1046f }, 0.07f, 0.8f, 0.35f);
                case Sfx.Zip: return Clip(id, 1.2f, (t, d) => (Tone(t, Lerp(500, 900, t / d), 1) * 0.3f + Noise(0.7f) * 0.25f) * Env(t, d, 0.05f, 1f) * 0.35f);
                case Sfx.FishJump: return Clip(id, 0.4f, (t, d) => (Noise(0.3f) * 0.6f + Tone(t, Lerp(300, 700, t / d), 0) * 0.3f) * Env(t, d, 0.005f, 0.35f) * 0.45f);
                case Sfx.Success: return Arpeggio(id, new[] { 523f, 659f, 784f }, 0.08f, 0.5f, 0.35f);
                case Sfx.Camouflage: return Clip(id, 0.35f, (t, d) => Noise(0.5f) * Tone(t, 200, 0) * Env(t, d, 0.05f, 0.25f) * 0.4f);
                case Sfx.Click: return Clip(id, 0.05f, (t, d) => Tone(t, 1200, 1) * Env(t, d, 0.001f, 0.04f) * 0.3f);
                case Sfx.PalierComplete: return Arpeggio(id, new[] { 523f, 659f, 784f, 1046f, 1318f }, 0.11f, 0.9f, 0.4f);
                // ---- interface : sons doux, courts, sans agressivité (aucun fichier externe)
                case Sfx.UiMove: return Clip(id, 0.06f, (t, d) => (Tone(t, 1320, 0) * 0.6f + Tone(t, 660, 0) * 0.4f) * Env(t, d, 0.001f, 0.045f) * 0.16f);
                case Sfx.UiSelect: return Clip(id, 0.11f, (t, d) => Tone(t, Lerp(480, 920, t / 0.06f), 0) * Env(t, d, 0.002f, 0.09f) * 0.28f);
                case Sfx.UiConfirm: return Arpeggio(id, new[] { 784f, 1175f }, 0.075f, 0.45f, 0.26f);
                case Sfx.UiBack: return Clip(id, 0.14f, (t, d) => Tone(t, Lerp(700, 420, t / d), 0) * Env(t, d, 0.004f, 0.12f) * 0.2f);
                case Sfx.UiJoin: return Arpeggio(id, new[] { 523f, 659f, 784f, 1046f }, 0.06f, 0.5f, 0.26f);
                case Sfx.UiLeave: return Arpeggio(id, new[] { 659f, 523f, 392f }, 0.08f, 0.4f, 0.2f);
                case Sfx.UiObjective: return Clip(id, 0.9f, (t, d) => (Tone(t, 880, 0) + Tone(t, 1320, 0) * 0.35f + Tone(t, 1760, 0) * 0.12f) * Env(t, d, 0.004f, 0.8f) * 0.17f);
                case Sfx.UiToast: return Clip(id, 0.16f, (t, d) => Tone(t, 1046, 0) * Env(t, d, 0.003f, 0.13f) * 0.13f);
                case Sfx.Crack: return Clip(id, 0.55f, (t, d) => Noise(0.85f) * (Mathf.Sin(t * 95f) > 0.55f ? 1f : 0.2f) * Env(t, d, 0.002f, 0.5f) * 0.5f);
                case Sfx.Crumble: return Clip(id, 0.9f, (t, d) => (Noise(0.18f) * 0.7f + Tone(t, Lerp(95, 45, t / d), 0) * 0.45f) * Env(t, d, 0.01f, 0.8f) * 0.6f);
                case Sfx.Drum: return Clip(id, 0.8f, (t, d) => (Tone(t, Lerp(150, 85, t / d), 0) + Tone(t, 72, 0) * 0.6f + Noise(0.05f) * 0.2f) * Env(t, d, 0.002f, 0.7f) * 0.75f);
                case Sfx.Wrong: return Clip(id, 0.5f, (t, d) => Tone(t, t < d / 2 ? 233 : 175, 1) * Env(t, d, 0.006f, 0.42f) * 0.3f);
                case Sfx.Rumble: return Clip(id, 1.9f, (t, d) => (Noise(0.07f) * 0.6f + Tone(t, 55 + 5 * Mathf.Sin(t * 6f), 0) * 0.5f) * Env(t, d, 0.15f, 1.6f) * 0.6f);
                // gardien : montée de charge (le tir arrive), départ du projectile, impact au sol ; Teaser : présentation d'une épreuve
                case Sfx.Charge: return Clip(id, 0.9f, (t, d) => (Tone(t, Lerp(140, 520, t / d), 1) * 0.35f + Noise(0.3f) * 0.12f * t / d) * Env(t, d, 0.2f, 0.85f) * 0.45f);
                case Sfx.Launch: return Clip(id, 0.35f, (t, d) => (Noise(0.5f) * 0.5f + Tone(t, Lerp(380, 160, t / d), 0) * 0.5f) * Env(t, d, 0.003f, 0.3f) * 0.5f);
                case Sfx.Thud: return Clip(id, 0.45f, (t, d) => (Tone(t, Lerp(120, 50, t / d), 0) * 0.7f + Noise(0.12f) * 0.4f) * Env(t, d, 0.002f, 0.4f) * 0.65f);
                case Sfx.Teaser: return Clip(id, 1.1f, (t, d) => (Tone(t, 523, 0) * (t < 0.18f ? 1f : 0f) + Tone(t, 659, 0) * (t >= 0.18f && t < 0.36f ? 1f : 0f) + Tone(t, 784, 0) * (t >= 0.36f ? 1f : 0f)) * Env(t, d, 0.01f, 1f) * 0.28f);
                default: return Clip(id, 0.6f, (t, d) => Tone(t, Lerp(500, 120, t / d), 0) * Env(t, d, 0.01f, 0.5f) * 0.35f);
            }
        }

        static readonly float[] VictoryMelody = { 523, 659, 784, 1046, 988, 784, 880, 1046, 1175, 1046, 880, 784, 659, 784, 1046, 1318 };
        static readonly float[][] VictoryChords = { new[] { 261f, 329f, 392f }, new[] { 220f, 261f, 329f }, new[] { 174f, 220f, 261f }, new[] { 196f, 246f, 293f } };
        const float VictoryBeat = 0.375f;
        const int VictorySamplesPerFrame = 24000;      // ≈ 3 ms par image dans le navigateur
        static AudioClip victoryMusic;
        static float[] victoryData;
        static int victoryFilled;

        /// <summary>
        /// Musique de victoire (≈ 12 s) : mélodie, accords et basse en do majeur. Gardée en mémoire ; préparée à l'avance par
        /// PrepareVictoryMusic (sinon calculée ici d'un bloc : ≈ 530 000 échantillons, une image figée au moment de la victoire).
        /// </summary>
        public static AudioClip VictoryMusic()
        {
            FillVictoryMusic(int.MaxValue);
            return victoryMusic;
        }

        /// <summary>
        /// La musique de victoire est déjà calculée (aucun calcul au moment de la victoire). Longueur vérifiée : le son calculé peut être
        /// vidé en cours de partie (vu une fois dans l'éditeur le 22/12/2026 : clip présent, 0 s) ; il est alors recalculé.
        /// </summary>
        public static bool VictoryMusicReady => victoryMusic && victoryMusic.length > 0f;

        /// <summary>Calcule la musique de victoire par petites tranches, une par image, pendant que l'on joue.</summary>
        public static IEnumerator PrepareVictoryMusic()
        {
            while (!VictoryMusicReady)
            {
                FillVictoryMusic(VictorySamplesPerFrame);
                yield return null;
            }
        }

        static void FillVictoryMusic(int budget)
        {
            if (VictoryMusicReady) return;
            float beat = VictoryBeat;
            var melody = VictoryMelody;
            var chords = VictoryChords;
            float d = melody.Length * beat * 2f;
            int n = (int)(d * Rate);
            if (victoryData == null) { victoryData = new float[n]; victoryFilled = 0; }
            var data = victoryData;
            int end = (int)System.Math.Min((long)victoryFilled + budget, n);
            for (int i = victoryFilled; i < end; i++)
            {
                float t = i / (float)Rate;
                int step = (int)(t / beat);
                float local = t - step * beat;
                float m = Tone(t, melody[step % melody.Length], 3) * Env(local, beat, 0.01f, beat * 0.9f) * 0.3f;
                var ch = chords[(step / 4) % chords.Length];
                float c = 0f;
                foreach (var f in ch) c += Tone(t, f, 0);
                c *= 0.08f;
                float bass = Tone(t, ch[0] / 2f, 3) * 0.12f * Env(t - (step / 2) * beat * 2f, beat * 2f, 0.01f, beat * 1.8f);
                data[i] = (m + c + bass) * Mathf.Clamp01((d - t) / 1.5f);
            }
            victoryFilled = end;
            if (victoryFilled < n) return;
            var clip = AudioClip.Create("Musique_Victoire", n, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;       // gardée d'une partie à l'autre
            victoryMusic = clip;
            victoryData = null;
        }

        /// <summary>Ambiance propre à chaque map (boucles de 8 s, douces, sans motif qui se remarque).</summary>
        public static AudioClip AmbienceFor(Ambience kind)
        {
            switch (kind)
            {
                case Ambience.Forest: return Loop("Ambiance_Foret", (t, d) => Wind(t, d, 0.16f) + Birds(t));
                case Ambience.Cave: return Loop("Ambiance_Grotte", (t, d) => Drone(t) + Wind(t, d, 0.05f) + Drips(t));
                case Ambience.Canopy: return Loop("Ambiance_Canopee", (t, d) => Wind(t, d, 0.3f, 2) + Rustle(t));
                default: return WaterAmbience();
            }
        }

        const float LoopLength = 8f;
        static float windLp, rustleHp, rustlePrev;

        static AudioClip Loop(string name, Func<float, float, float> sample)
        {
            int n = (int)(LoopLength * Rate);
            var data = new float[n];
            windLp = rustleHp = rustlePrev = 0f;
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate, LoopLength), -1f, 1f);
            var clip = AudioClip.Create(name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Souffle filtré qui enfle et retombe (une ou plusieurs bouffées par boucle).</summary>
        static float Wind(float t, float d, float amp, int gusts = 1)
        {
            windLp += ((float)rng.NextDouble() * 2f - 1f - windLp) * 0.035f;
            float swell = 0.775f + 0.225f * Mathf.Sin(t * Mathf.PI * 2f * gusts / d);
            return windLp * amp * 2.2f * swell;
        }

        static readonly float[] BirdAt = { 0.6f, 0.78f, 2.9f, 4.4f, 4.55f, 4.7f, 6.6f };
        static readonly float[] BirdPitch = { 2600f, 3100f, 3400f, 2800f, 3000f, 3300f, 2500f };

        /// <summary>Gazouillis : brèves glissades de fréquence, espacées irrégulièrement.</summary>
        static float Birds(float t)
        {
            float v = 0f;
            for (int i = 0; i < BirdAt.Length; i++)
            {
                float u = t - BirdAt[i];
                if (u < 0f || u > 0.13f) continue;
                float f = BirdPitch[i] * (1f + 0.35f * u / 0.13f);
                v += Mathf.Sin(2f * Mathf.PI * f * u) * Mathf.Sin(Mathf.PI * u / 0.13f) * 0.09f;
            }
            return v;
        }

        /// <summary>Bourdonnement grave de la grotte, qui respire lentement.</summary>
        static float Drone(float t) =>
            (Mathf.Sin(2f * Mathf.PI * 55f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 82.5f * t)) * 0.035f * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * t / LoopLength));

        static readonly float[] DripAt = { 0.9f, 3.3f, 5.1f, 7.0f };
        static readonly float[] DripPitch = { 1250f, 980f, 1420f, 1100f };

        /// <summary>Gouttes qui tombent et résonnent (écho à 0,18 s).</summary>
        static float Drips(float t)
        {
            float v = 0f;
            for (int i = 0; i < DripAt.Length; i++)
                for (int echo = 0; echo < 2; echo++)
                {
                    float u = t - DripAt[i] - echo * 0.18f;
                    if (u < 0f || u > 0.3f) continue;
                    v += Mathf.Sin(2f * Mathf.PI * DripPitch[i] * (1f - u * 0.6f) * u) * Mathf.Exp(-u * 22f) * (echo == 0 ? 0.16f : 0.06f);
                }
            return v;
        }

        /// <summary>Froissement des feuilles : souffle aigu par petites bouffées.</summary>
        static float Rustle(float t)
        {
            float noise = (float)rng.NextDouble() * 2f - 1f;
            rustleHp = 0.92f * (rustleHp + noise - rustlePrev);
            rustlePrev = noise;
            float puffs = Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * t * 3f / LoopLength)) * Mathf.Max(0f, Mathf.Sin(2f * Mathf.PI * t * 7f / LoopLength));
            return rustleHp * 0.05f * puffs;
        }

        /// <summary>Ambiance d'eau qui coule (boucle de 6 s).</summary>
        public static AudioClip WaterAmbience()
        {
            float d = 6f;
            int n = (int)(d * Rate);
            var data = new float[n];
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                lp += ((float)rng.NextDouble() * 2f - 1f - lp) * 0.08f;
                float swell = 0.7f + 0.3f * Mathf.Sin(t * Mathf.PI * 2f / d);
                data[i] = lp * 0.5f * swell;
            }
            var clip = AudioClip.Create("Ambiance_Eau", n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Clip(Sfx id, float duration, Func<float, float, float> sample)
        {
            int n = Mathf.Max(1, (int)(duration * Rate));
            var data = new float[n];
            lpState = 0f;
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate, duration), -1f, 1f);
            var clip = AudioClip.Create("SFX_" + id, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static AudioClip Arpeggio(Sfx id, float[] notes, float step, float tail, float volume)
        {
            float d = notes.Length * step + tail;
            return Clip(id, d, (t, dur) =>
            {
                float s = 0f;
                for (int k = 0; k < notes.Length; k++)
                {
                    float lt = t - k * step;
                    if (lt < 0f) continue;
                    s += Tone(t, notes[k], 0) * Env(lt, dur - k * step, 0.005f, tail + step);
                }
                return s * volume / Mathf.Sqrt(notes.Length);
            });
        }

        static float Noise(float brightness)
        {
            float white = (float)rng.NextDouble() * 2f - 1f;
            lpState += (white - lpState) * Mathf.Clamp(brightness, 0.02f, 1f);
            return lpState;
        }

        /// <summary>wave : 0 sinus, 1 triangle, 2 carré doux, 3 sinus + harmonique.</summary>
        static float Tone(float t, float f, int wave)
        {
            float ph = t * f;
            switch (wave)
            {
                case 1: return 4f * Mathf.Abs(ph - Mathf.Floor(ph + 0.5f)) - 1f;
                case 2: return Mathf.Clamp(Mathf.Sin(ph * Mathf.PI * 2f) * 3f, -1f, 1f) * 0.6f;
                case 3: return Mathf.Sin(ph * Mathf.PI * 2f) * 0.8f + Mathf.Sin(ph * Mathf.PI * 4f) * 0.2f;
                default: return Mathf.Sin(ph * Mathf.PI * 2f);
            }
        }

        static float Env(float t, float d, float attack, float decay)
        {
            if (t < 0f) return 0f;
            if (t < attack) return t / attack;
            return Mathf.Clamp01(1f - (t - attack) / Mathf.Max(0.001f, decay)) * (t <= d ? 1f : 0f);
        }

        static float Lerp(float a, float b, float k) => a + (b - a) * Mathf.Clamp01(k);
    }
}

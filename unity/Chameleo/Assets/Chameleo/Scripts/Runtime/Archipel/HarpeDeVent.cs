using System;
using System.Collections;
using Chameleo.Canopee;
using Chameleo.Level02;
using UnityEngine;

namespace Chameleo.Archipel
{
    /// <summary>
    /// La musique de l'archipel : une harpe de vent qui gagne un instrument à chaque île réveillée. Tout est fabriqué par le jeu au
    /// chargement (cinq sons courts, joués à des hauteurs différentes) : aucun fichier, aucun droit. Volume : réglage « musique ».
    /// </summary>
    public class HarpeDeVent : MonoBehaviour
    {
        enum Voice { Harpe, Cloche, Nappe, Basse, Peau }
        const int Rate = 22050, Voices = 12, Steps = 8;

        // demi-tons au-dessus du ré : quatre accords (une mesure chacun), clairs puis d'orage
        static readonly int[][] Clear = { new[] { 0, 7, 12, 16, 19 }, new[] { -3, 4, 9, 12, 16 }, new[] { -7, 0, 9, 12, 16 }, new[] { -5, 2, 9, 14, 19 } };
        static readonly int[][] Dark = { new[] { -3, 4, 9, 12, 16 }, new[] { -7, 0, 5, 9, 12 }, new[] { -10, -3, 2, 9, 14 }, new[] { -8, -1, 4, 8, 11 } };
        static readonly int[] Roll = { 0, 2, 3, 4, 3, 2, 1, 2 };
        const int __ = 99;
        static readonly int[] Song =
        {
            16, __, 14, __, 12, __, __, __, 12, __, 9, __, 7, __, __, __, 9, __, 12, __, 14, __, 12, __, 14, __, __, __, __, __, __, __,
            16, __, 19, __, 16, __, 14, __, 12, __, 14, __, 16, __, __, __, 14, __, 12, __, 9, __, 7, __, 12, __, __, __, __, __, __, __,
        };

        readonly AudioClip[] clips = new AudioClip[5];
        AudioSource[] pool;
        int next, step;
        float beat, level;
        bool ready;

        IEnumerator Start()
        {
            pool = new AudioSource[Voices];
            for (int i = 0; i < Voices; i++)
            {
                pool[i] = gameObject.AddComponent<AudioSource>();
                pool[i].playOnAwake = false;
                pool[i].spatialBlend = 0f;
            }
            // un son par image : aucune saccade au chargement
            clips[(int)Voice.Harpe] = Make("Harpe", 1.7f, t => Partials(t, 293.66f, 5, 2.4f, 1.5f) * Mathf.Min(1f, t * 260f) * 0.55f);
            yield return null;
            clips[(int)Voice.Cloche] = Make("Cloche", 2.2f, t => (Sin(t, 587.33f) * Mathf.Exp(-t * 2.1f) + 0.42f * Sin(t, 1621f) * Mathf.Exp(-t * 4.2f) + 0.18f * Sin(t, 3160f) * Mathf.Exp(-t * 8f)) * Mathf.Min(1f, t * 400f) * 0.42f);
            yield return null;
            clips[(int)Voice.Nappe] = Make("Nappe", 4.2f, t => (Sin(t, 146.83f) + 0.6f * Sin(t, 147.6f) + 0.35f * Sin(t, 293.2f) + 0.16f * Sin(t, 440.9f)) * Mathf.SmoothStep(0f, 1f, t / 1.1f) * Mathf.SmoothStep(0f, 1f, (4.2f - t) / 1.9f) * 0.3f);
            yield return null;
            clips[(int)Voice.Basse] = Make("Basse", 1.9f, t => (Sin(t, 73.42f) + 0.5f * Sin(t, 146.84f) + 0.18f * Sin(t, 220.3f)) * Mathf.Exp(-t * 1.9f) * Mathf.Min(1f, t * 120f) * 0.5f);
            yield return null;
            clips[(int)Voice.Peau] = Make("Peau", 0.55f, t => Mathf.Sin(2f * Mathf.PI * (52f * t + 7.5f * (1f - Mathf.Exp(-t * 16f)))) * Mathf.Exp(-t * 8.5f) * 0.9f);
            ready = true;
        }

        static float Sin(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);

        static float Partials(float t, float f, int n, float decay, float more)
        {
            float s = 0f;
            for (int h = 1; h <= n; h++) s += Sin(t, f * h) * Mathf.Exp(-t * (decay + more * h)) / (h * 1.15f);
            return s;
        }

        static AudioClip Make(string name, float seconds, Func<float, float> sample)
        {
            int n = (int)(seconds * Rate), tail = Rate / 50;
            var data = new float[n];
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(sample(i / (float)Rate), -1f, 1f) * Mathf.Min(1f, (n - i) / (float)tail);
            var clip = AudioClip.Create("Archipel_" + name, n, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        void OnDestroy() { foreach (var c in clips) if (c) Destroy(c); }

        void Update()
        {
            if (!ready || !AmbianceArchipel.Main || !LevelDirector.Current) return;
            int place = AmbianceArchipel.Place;
            bool silent = AudioManager.Muted || FusionCinematic.Playing || AudioManager.MusicPlaying || LevelDirector.Current.LevelFinished;   // la fusion et la victoire ont leur musique
            level = Mathf.MoveTowards(level, silent ? 0f : 1f, Time.deltaTime * 0.6f);
            beat -= Time.deltaTime;
            if (beat > 0f) return;
            beat = Mathf.Max(beat + Pace(place), 0.05f);
            if (level > 0.02f) Play(place, step);
            step = (step + 1) % Song.Length;
        }

        /// <summary>Durée d'une croche : tranquille, pressée sous l'orage, allante en vol.</summary>
        static float Pace(int place) => place == 6 ? 0.25f : place == 5 ? 0.3f : place == 7 ? 0.42f : 0.36f;

        void Play(int place, int s)
        {
            int bar = s / Steps % 4, k = s % Steps;
            bool storm = place == 5;
            var chord = (storm ? Dark : Clear)[bar];
            if (k == 0) Note(Voice.Basse, chord[0] + 12, place == 7 ? 0.35f : 0.6f);
            bool pad = place >= 4 && place != 6;
            if (pad && k == 0) { Note(Voice.Nappe, chord[1], 0.34f); Note(Voice.Nappe, chord[2], 0.24f); }
            if (place != 7 && (place >= 2 && place != 4 || k % 2 == 0)) Note(Voice.Harpe, chord[Roll[k]] - (storm ? 12 : 0), k % 4 == 0 ? 0.42f : 0.28f);
            if ((place == 3 || place == 4 || place >= 6) && Song[s] != __) Note(Voice.Cloche, Song[s] - 12 + (place == 6 ? 12 : 0), place == 7 ? 0.3f : 0.24f);
            if (storm && (k == 0 || k == 3 || k == 4)) Note(Voice.Peau, 0, k == 0 ? 0.75f : 0.45f);
            if (place == 6 && (k == 0 || k == 3 || k == 6)) Note(Voice.Peau, 4, 0.42f);
        }

        void Note(Voice v, int semitones, float volume)
        {
            var src = pool[next];
            next = (next + 1) % Voices;
            src.clip = clips[(int)v];
            src.pitch = Mathf.Pow(2f, semitones / 12f);
            src.volume = volume * level * AudioManager.MusicVolume;
            src.Play();
        }
    }
}

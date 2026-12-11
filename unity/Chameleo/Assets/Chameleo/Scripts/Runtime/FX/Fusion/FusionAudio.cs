using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Sons de la cinématique de fusion, synthétisés (comme le reste du jeu) et calculés par petites tranches pendant le dernier palier,
    /// après la musique de victoire : aucune image figée au moment de la victoire.
    /// 1. « Appel » (9,6 s, de la réussite jusqu'à l'impulsion) : nappe douce, quatre carillons (un par couleur de la jauge), arpège
    ///    qui monte pendant la marche, tourbillon qui accélère avec les rubans puis montée inversée jusqu'à la fusion.
    /// 2. « Naissance » (5,2 s, dès l'impulsion) : coup sourd et accord lumineux (fusion), motif de cloches de la naissance, scintillement.
    /// La musique de victoire existante prend ensuite le relais pendant la récompense (elle n'est ni remplacée ni coupée).
    /// </summary>
    public static class FusionAudio
    {
        const int Rate = ProceduralAudio.Rate;
        const int SamplesPerFrame = 8000;                  // ≈ 2 ms par image dans le navigateur
        public const float CallLength = 9.6f, BirthLength = 5.2f;

        struct Voice
        {
            public float start, freq, amp, attack, decay, end;
            public bool pad;
        }

        static AudioClip call, birth;
        static float[] data;
        static int filled, stage;
        static List<Voice> voices;
        static System.Random rng;
        static float lp, lp2;

        public static bool Ready => call && birth;
        public static AudioClip Call => call;
        public static AudioClip Birth => birth;

        /// <summary>Calcule les deux sons par tranches (après la musique de victoire, déjà en préparation).</summary>
        public static IEnumerator Prepare()
        {
            while (!ProceduralAudio.VictoryMusicReady) yield return null;
            while (!Ready)
            {
                Fill(SamplesPerFrame);
                yield return null;
            }
        }

        /// <summary>Avance le calcul d'une tranche (la cinématique continue la préparation si elle commence très tôt).</summary>
        public static void Step() => Fill(SamplesPerFrame);

        static void Fill(int budget)
        {
            if (Ready) return;
            float length = stage == 0 ? CallLength : BirthLength;
            int n = (int)(length * Rate);
            if (data == null)
            {
                data = new float[n];
                filled = 0;
                lp = lp2 = 0f;
                rng = new System.Random(stage == 0 ? 11 : 23);
                voices = stage == 0 ? CallVoices() : BirthVoices();
            }
            int end = Mathf.Min(n, filled + budget);
            for (int i = filled; i < end; i++)
            {
                float t = i / (float)Rate;
                float s = Voices(t) + (stage == 0 ? Swirl(t) : Burst(t));
                data[i] = Mathf.Clamp(s * Mathf.Clamp01((length - t) / (stage == 0 ? 0.02f : 0.8f)), -1f, 1f);
            }
            filled = end;
            if (filled < n) return;
            var clip = AudioClip.Create(stage == 0 ? "Fusion_Appel" : "Fusion_Naissance", n, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;   // gardé d'une partie à l'autre
            if (stage == 0) call = clip; else birth = clip;
            stage++;
            data = null;
        }

        // ------------------------------------------------------------------ partitions

        const float C3 = 130.81f, D4 = 293.66f, E4 = 329.63f, F2 = 87.31f, F4 = 349.23f, G2 = 98f, G4 = 392f, A2 = 110f, A4 = 440f, B4 = 493.88f,
                    C5 = 523.25f, D5 = 587.33f, E5 = 659.25f, F5 = 698.46f, G5 = 783.99f, A5 = 880f, B5 = 987.77f, C6 = 1046.5f, E6 = 1318.5f,
                    G6 = 1568f, C7 = 2093f;

        static List<Voice> CallVoices()
        {
            var v = new List<Voice>();
            // nappe : do, la mineur, fa, sol (résout sur do à la naissance)
            Chord(v, 0f, 2.6f, 1.6f, 0.06f, C3, E4, G4, C5);
            Chord(v, 2.2f, 4.4f, 0.7f, 0.06f, A2, E4, A4, C5);
            Chord(v, 4.0f, 6.0f, 0.7f, 0.06f, F2, F4, A4, C5);
            Chord(v, 5.6f, 9.6f, 0.8f, 0.07f, G2, D4, G4, B4);
            // la jauge appelle les quatre caméléons : une note par couleur
            float[] call = { C5, E5, G5, C6 };
            for (int i = 0; i < 4; i++) Bell(v, 0.4f + i * 0.4f, call[i], 0.075f, 1.4f);
            // marche vers le centre : arpège qui monte et s'intensifie
            float[][] arps = { new[] { A4, C5, E5, A5 }, new[] { F4, A4, C5, F5 }, new[] { G4, B4, D5, G5 }, new[] { B4, D5, G5, B5 } };
            int step = 0;
            for (float t = 2.3f; t < 8.6f; t += 0.2f, step++)
            {
                var chord = arps[Mathf.Min(arps.Length - 1, (int)((t - 2.3f) / 1.6f))];
                float k = Mathf.InverseLerp(2.3f, 8.6f, t);
                Bell(v, t, chord[step % 4] * (step % 8 >= 4 ? 2f : 1f), Mathf.Lerp(0.035f, 0.075f, k), 0.7f);
            }
            return v;
        }

        static List<Voice> BirthVoices()
        {
            var v = new List<Voice>();
            // impulsion : accord lumineux de do majeur
            foreach (var f in new[] { C5, E5, G5, C6 }) Bell(v, 0f, f, 0.085f, 2.4f);
            Chord(v, 0.15f, 5.2f, 0.6f, 0.05f, C3, E4, G4, C5);
            // naissance : motif de cloches (mi, sol, do, puis l'accord qui scintille)
            Bell(v, 0.7f, E5, 0.11f, 1.6f);
            Bell(v, 0.95f, G5, 0.11f, 1.6f);
            Bell(v, 1.2f, C6, 0.12f, 1.8f);
            foreach (var f in new[] { E6, G6, C7 }) Bell(v, 1.5f, f, 0.06f, 2.6f);
            Bell(v, 1.5f, C6, 0.09f, 2.6f);
            return v;
        }

        static void Chord(List<Voice> v, float start, float end, float fade, float amp, params float[] notes)
        {
            foreach (var f in notes) v.Add(new Voice { start = start, end = end, freq = f, amp = amp, attack = fade, decay = fade, pad = true });
        }

        static void Bell(List<Voice> v, float start, float freq, float amp, float decay)
        {
            v.Add(new Voice { start = start, end = start + decay * 4f, freq = freq, amp = amp, attack = 0.006f, decay = decay });
        }

        static float Voices(float t)
        {
            float s = 0f;
            for (int i = 0; i < voices.Count; i++)
            {
                var v = voices[i];
                if (t < v.start || t >= v.end) continue;
                float lt = t - v.start;
                float ph = 2f * Mathf.PI * v.freq * lt;
                if (v.pad)
                {
                    float env = Mathf.Clamp01(lt / v.attack) * Mathf.Clamp01((v.end - t) / v.decay);
                    s += (Mathf.Sin(ph) + Mathf.Sin(ph * 1.003f) * 0.6f + Mathf.Sin(ph * 2f) * 0.12f) * env * v.amp;
                }
                else
                {
                    float env = Mathf.Clamp01(lt / v.attack) * Mathf.Exp(-lt / v.decay * 2.2f);
                    s += (Mathf.Sin(ph) + Mathf.Sin(ph * 2f) * 0.35f * Mathf.Exp(-lt * 3f) + Mathf.Sin(ph * 3.01f) * 0.12f * Mathf.Exp(-lt * 6f)) * env * v.amp;
                }
            }
            return s;
        }

        static float Noise(float brightness)
        {
            float white = (float)rng.NextDouble() * 2f - 1f;
            lp += (white - lp) * Mathf.Clamp(brightness, 0.01f, 1f);
            return lp;
        }

        /// <summary>Tourbillon de la fusion : souffle qui accélère avec les rubans, glissando, puis montée inversée jusqu'à l'impulsion.</summary>
        static float Swirl(float t)
        {
            if (t < 5.4f) return 0f;
            float k = Mathf.InverseLerp(5.4f, 9.6f, t);
            float rate = Mathf.Lerp(1.5f, 14f, k * k);
            float trem = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * rate * (t - 5.4f) * (0.5f + 0.5f * k));
            float air = Noise(Mathf.Lerp(0.04f, 0.4f, k)) * trem * Mathf.Lerp(0f, 0.32f, k);
            float glide = 0f;
            if (t > 6f)
            {
                float g = Mathf.InverseLerp(6f, 9.6f, t);
                float f = Mathf.Lerp(196f, 784f, g * g);
                glide = Mathf.Sin(2f * Mathf.PI * f * (t - 6f) * (1f + 0.003f * Mathf.Sin(t * 30f))) * g * 0.07f;
            }
            float swell = Mathf.Exp((t - 9.6f) * 3.2f) * 0.22f;
            lp2 += ((float)rng.NextDouble() * 2f - 1f - lp2) * 0.25f;
            return air + glide + lp2 * swell;
        }

        /// <summary>Impulsion (coup sourd et souffle) puis scintillement de la naissance.</summary>
        static float Burst(float t)
        {
            float f = Mathf.Lerp(70f, 42f, Mathf.Clamp01(t / 1.2f));
            float boom = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t / 0.5f) * 0.5f;
            float whoosh = Noise(0.2f) * Mathf.Exp(-t / 0.18f) * 0.35f;
            float glitter = 0f;
            if (t > 0.6f && t < 3.8f && rng.NextDouble() < 25.0 / Rate)
                AddPing(t);
            for (int i = pings.Count - 1; i >= 0; i--)
            {
                var p = pings[i];
                float lt = t - p.x;
                if (lt > 0.25f) { pings.RemoveAt(i); continue; }
                glitter += Mathf.Sin(2f * Mathf.PI * p.y * lt) * Mathf.Exp(-lt / 0.06f) * p.z;
            }
            return boom + whoosh + glitter;
        }

        static readonly List<Vector3> pings = new List<Vector3>();

        static void AddPing(float t) => pings.Add(new Vector3(t, 2400f + (float)rng.NextDouble() * 2800f, 0.02f + (float)rng.NextDouble() * 0.03f));
    }
}

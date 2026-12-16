using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Musique du livre de conte : berceuse de boîte à musique en fa majeur, à trois temps (16 mesures, ≈ 35 s, en boucle).
    /// Clochettes (fondamentale + harmoniques qui s'éteignent vite), arpège léger, basse douce et nappe lente. Calculée par
    /// petites tranches (une voix par image) pendant que la couverture s'affiche : aucune image figée dans le navigateur.
    /// </summary>
    public static class StoryMusic
    {
        const int Rate = 22050;
        const float Beat = 0.72f, Master = 0.55f, PadFade = 0.5f;
        const int Bars = 16, BeatsPerBar = 3;

        // mélodie (note MIDI, une octave plus bas que jouée) et durées en temps : 16 mesures de 3 temps
        static readonly int[] Notes = { 72, 69, 65, 67, 69, 72, 74, 72, 69, 70, 69, 67, 65, 67, 69, 72, 69, 67,
                                        72, 69, 65, 67, 69, 74, 77, 76, 74, 72, 70, 74, 72, 69, 67, 65, 69, 67, 65 };
        static readonly int[] Beats = { 1, 1, 1, 2, 1, 1, 1, 1, 3, 1, 1, 1, 2, 1, 1, 1, 1, 3,
                                        1, 1, 1, 2, 1, 1, 1, 1, 2, 1, 1, 1, 1, 2, 1, 1, 1, 1, 3 };
        // accord de chaque mesure : fondamentale MIDI et mode (fa, do, ré mineur, si bémol)
        static readonly int[] ChordRoot = { 53, 48, 53, 53, 58, 53, 53, 48, 53, 48, 50, 58, 58, 53, 48, 53 };
        static readonly bool[] ChordMinor = { false, false, false, false, false, false, false, false, false, false, true, false, false, false, false, false };

        enum Kind { Bell, Bass, Pad }

        struct Voice
        {
            public int start, length;
            public float freq, amp, tau;
            public Kind kind;
        }

        static AudioClip clip;
        static float[] data;
        static List<Voice> voices;
        static int next;

        /// <summary>La boucle, une fois calculée (sinon null).</summary>
        public static AudioClip Clip => clip;
        public static float Length => Bars * BeatsPerBar * Beat;

        /// <summary>Calcule la boucle par tranches, une voix par image.</summary>
        public static IEnumerator Prepare()
        {
            while (!clip)
            {
                Step();
                yield return null;
            }
        }

        static void Step()
        {
            if (clip) return;
            if (voices == null) Score();
            if (next < voices.Count) { Render(voices[next++]); return; }
            for (int i = 0; i < data.Length; i++) data[i] = Mathf.Clamp(data[i] * Master, -1f, 1f);
            clip = AudioClip.Create("Musique_Livre", data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            data = null;
        }

        static AudioClip pageTurn;

        /// <summary>Froissement d'une page qu'on tourne (souffle filtré, ≈ 0,4 s).</summary>
        public static AudioClip PageTurn()
        {
            if (pageTurn) return pageTurn;
            const float Seconds = 0.42f;
            int n = (int)(Seconds * Rate);
            var d = new float[n];
            var rng = new System.Random(7);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float k = i / (float)n;
                float white = (float)rng.NextDouble() * 2f - 1f;
                lp += (white - lp) * (0.2f + 0.45f * Mathf.Sin(Mathf.PI * k));
                float rustle = 0.7f + 0.3f * Mathf.Sin(i / (float)Rate * 46f);
                d[i] = lp * Mathf.Sin(Mathf.PI * k) * rustle * 0.4f;
            }
            pageTurn = AudioClip.Create("Page_Tournee", n, 1, Rate, false);
            pageTurn.SetData(d, 0);
            return pageTurn;
        }

        static float Midi(int note) => 440f * Mathf.Pow(2f, (note - 69) / 12f);

        static void Add(float at, int note, float amp, float tau, Kind kind, float seconds) =>
            voices.Add(new Voice { start = (int)(at * Rate), length = (int)(seconds * Rate), freq = Midi(note), amp = amp, tau = tau, kind = kind });

        /// <summary>Partition : la mélodie en clochettes (une octave au-dessus), puis pour chaque mesure basse, arpège et nappe.</summary>
        static void Score()
        {
            data = new float[Mathf.CeilToInt(Length * Rate)];
            voices = new List<Voice>();
            float t = 0f;
            for (int k = 0; k < Notes.Length; k++)
            {
                Add(t, Notes[k] + 12, 0.26f, 0.62f, Kind.Bell, 2.4f);
                t += Beats[k] * Beat;
            }
            for (int bar = 0; bar < Bars; bar++)
            {
                float b0 = bar * BeatsPerBar * Beat;
                int root = ChordRoot[bar], third = root + (ChordMinor[bar] ? 3 : 4), fifth = root + 7;
                Add(b0, root, 0.3f, 0.9f, Kind.Bass, 2f);
                Add(b0 + Beat, third + 12, 0.09f, 0.35f, Kind.Bell, 1.2f);
                Add(b0 + 2f * Beat, fifth + 12, 0.09f, 0.35f, Kind.Bell, 1.2f);
                foreach (int n in new[] { root + 12, third + 12, fifth + 12 })
                    Add(b0, n, 0.035f, 0f, Kind.Pad, BeatsPerBar * Beat + 0.3f);
            }
        }

        /// <summary>Ajoute une voix au tampon ; sa fin déborde au début de la boucle (pas de coupure au raccord).</summary>
        static void Render(Voice v)
        {
            int n = data.Length;
            float w = 2f * Mathf.PI * v.freq;
            float seconds = v.length / (float)Rate;
            for (int i = 0; i < v.length; i++)
            {
                float x = i / (float)Rate;
                float s;
                switch (v.kind)
                {
                    case Kind.Bell:
                        s = (Mathf.Sin(w * x) + 0.32f * Mathf.Sin(2f * w * x) * Mathf.Exp(-x / 0.25f)
                             + 0.12f * Mathf.Sin(3.01f * w * x) * Mathf.Exp(-x / 0.12f))
                            * Mathf.Exp(-x / v.tau) * Mathf.Min(1f, x / 0.004f);
                        break;
                    case Kind.Bass:
                        s = (Mathf.Sin(w * x) * Mathf.Exp(-x / v.tau) + 0.25f * Mathf.Sin(2f * w * x) * Mathf.Exp(-x / (v.tau * 0.5f)))
                            * Mathf.Min(1f, x / 0.02f);
                        break;
                    default:
                        float env = Mathf.SmoothStep(0f, 1f, x / PadFade) * Mathf.SmoothStep(0f, 1f, (seconds - x) / PadFade);
                        s = (Mathf.Sin(w * x) + 0.15f * Mathf.Sin(2f * w * x)) * env;
                        break;
                }
                data[(v.start + i) % n] += s * v.amp;
            }
        }
    }
}

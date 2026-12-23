using System.Collections;
using UnityEngine;

namespace Chameleo.Canopee
{
    /// <summary>
    /// Musique du combat, calculée comme les autres musiques du jeu : tambours de peau, basse obstinée en ré mineur, plainte de flûte.
    /// Une boucle de huit mesures, préparée par petites tranches pendant que l'on joue.
    /// </summary>
    public static class MusiqueVenon
    {
        const int Rate = 22050, PerFrame = 7000, Steps = 64;
        const float Bpm = 138f, Step = 60f / Bpm / 2f;
        static readonly int[] Bass = { 0, 0, 12, 0, 3, 0, 1, 0, 0, 0, 12, 0, -2, 0, 5, 3 };
        static readonly int[] Root = { 38, 38, 34, 33 };
        static readonly int[] Lament = { 74, -1, 77, 76, 74, -1, 70, -1, 69, -1, -1, 70, 74, -1, 73, -1 };
        static AudioClip clip;
        static float[] data;
        static int filled;

        public static AudioClip Clip => clip && clip.length > 0f ? clip : null;

        public static IEnumerator Prepare()
        {
            while (!Clip)
            {
                Fill(PerFrame);
                yield return null;
            }
        }

        static float Hz(int midi) => 440f * Mathf.Pow(2f, (midi - 69) / 12f);

        static float Hash(int n)
        {
            n = (n << 13) ^ n;
            return 1f - ((n * (n * n * 15731 + 789221) + 1376312589) & 0x7fffffff) / 1073741824f;
        }

        static void Fill(int budget)
        {
            int total = (int)(Steps * Step * Rate);
            if (data == null) { data = new float[total]; filled = 0; }
            int end = Mathf.Min(total, filled + budget);
            for (int i = filled; i < end; i++) data[i] = Sample(i, i / (float)Rate);
            filled = end;
            if (filled < total) return;
            clip = AudioClip.Create("Musique_Venon", total, 1, Rate, false);
            clip.SetData(data, 0);
            clip.hideFlags = HideFlags.DontUnloadUnusedAsset;
            data = null;
        }

        static float Sample(int i, float t)
        {
            int step = Mathf.Min(Steps - 1, (int)(t / Step));
            float local = t - step * Step;
            int root = Root[step / 16 % Root.Length];
            float edge = Mathf.Clamp01(Mathf.Min(t, Steps * Step - t) * 400f);           // raccord de boucle sans claquement
            float pad = (Mathf.Sin(2f * Mathf.PI * Hz(root + 12) * t) + Mathf.Sin(2f * Mathf.PI * Hz(root + 19) * t * 1.002f)) * 0.045f;
            return Mathf.Clamp((Drums(i, step, local) + BassLine(step % 16, root, t, local) + pad + Flute(step, t)) * edge, -0.95f, 0.95f);
        }

        /// <summary>Grand tambour sur les temps forts et à contretemps, peau claire, grelots.</summary>
        static float Drums(int i, int step, float local)
        {
            int beat = step % 16;
            bool low = beat == 0 || beat == 6 || beat == 8 || beat == 14;
            float drum = low ? Mathf.Sin(2f * Mathf.PI * (48f * local + 3.2f * (1f - Mathf.Exp(-local * 26f)))) * Mathf.Exp(-local * 9f) * 0.6f : 0f;
            float skin = beat % 4 == 2 ? Hash(i) * Mathf.Exp(-local * 34f) * 0.2f : 0f;
            return drum + skin + Hash(i * 7 + 3) * Mathf.Exp(-local * 70f) * (step % 2 == 0 ? 0.07f : 0.04f);
        }

        static float BassLine(int beat, int root, float t, float local)
        {
            float phase = t * Hz(root + Bass[beat]), sum = 0f;
            for (int h = 1; h <= 5; h++) sum += Mathf.Sin(2f * Mathf.PI * phase * h) / (h * (1f + h * 0.35f));
            return sum * Mathf.Exp(-local * 5.5f) * Mathf.Clamp01(local * 300f) * 0.3f;
        }

        /// <summary>Une note par temps, dans la seconde moitié de la boucle ; -1 : la note précédente tient.</summary>
        static float Flute(int step, float t)
        {
            if (step < Steps / 2) return 0f;
            int slot = (step - Steps / 2) / 2, held = 0;
            while (Lament[slot - held] < 0) held++;
            float since = t - (Steps / 2 + (slot - held) * 2) * Step;
            float phase = Hz(Lament[slot - held]) * since + 0.35f * Mathf.Sin(2f * Mathf.PI * 5.2f * since);
            return Mathf.Sin(2f * Mathf.PI * phase) * Mathf.Clamp01(since * 18f) * Mathf.Exp(-since * 1.6f) * 0.16f;
        }
    }
}

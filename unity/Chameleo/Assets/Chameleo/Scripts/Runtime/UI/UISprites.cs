using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Formes de l'interface dessinées en code, avec anticrénelage : surfaces arrondies découpées en 9 (aucune déformation des coins),
    /// ombres douces, disques, anneaux, halos et dégradés. Une seule texture par forme, partagée par tout le jeu.
    /// </summary>
    public static class UISprites
    {
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

        /// <summary>Rectangle arrondi (rayon en unités du canevas 1920 × 1080). À utiliser avec Image.Type.Sliced.</summary>
        public static Sprite Rounded(float radius)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(radius), 2, 96);
            int size = r * 2 + 4;
            return Get("arrondi" + r, () => Make(size, size, (x, y) => Mathf.Clamp01(0.5f - RoundedDistance(x, y, size, size, r)), r + 2));
        }

        /// <summary>Ombre douce d'un rectangle arrondi (placée sous la surface, légèrement décalée vers le bas).</summary>
        public static Sprite SoftShadow(float radius, float blur)
        {
            int r = Mathf.Clamp(Mathf.RoundToInt(radius), 2, 96), b = Mathf.Clamp(Mathf.RoundToInt(blur), 2, 48);
            int size = (r + b) * 2 + 4;
            return Get($"ombre{r}_{b}", () => Make(size, size, (x, y) =>
            {
                float d = Dist(x, y, size * 0.5f, size * 0.5f) - r;
                return d <= 0f ? 1f : Mathf.Exp(-2.6f * (d / b) * (d / b));
            }, r + b + 2));
        }

        /// <summary>Disque plein (portraits, pastilles, boutons ronds).</summary>
        public static Sprite Circle => Get("disque", () => Make(256, 256, (x, y) => Mathf.Clamp01(128f - Dist(x, y, 128f, 128f) + 0.5f), 0));

        /// <summary>Anneau (jauges circulaires en Image.Type.Filled Radial360). Épaisseur en fraction du rayon.</summary>
        public static Sprite Ring(float thickness)
        {
            float t = Mathf.Clamp(thickness, 0.04f, 0.9f);
            return Get("anneau" + Mathf.RoundToInt(t * 100f), () => Make(256, 256, (x, y) =>
            {
                float d = Dist(x, y, 128f, 128f), outer = 127f, inner = 127f * (1f - t);
                return Mathf.Clamp01(outer - d + 0.5f) * Mathf.Clamp01(d - inner + 0.5f);
            }, 0));
        }

        /// <summary>Halo radial très doux (lueurs, projecteurs, focus).</summary>
        public static Sprite Glow => Get("halo", () => Make(128, 128, (x, y) =>
        {
            float k = Mathf.Clamp01(1f - Dist(x, y, 64f, 64f) / 64f);
            return k * k * (3f - 2f * k);
        }, 0));

        /// <summary>Dégradé vertical : transparent en haut, opaque en bas (voiles de lisibilité au bord de l'écran).</summary>
        public static Sprite Gradient => Get("degrade", () => Make(4, 256, (x, y) => { float k = 1f - y / 255f; return k * k; }, 0));

        // ------------------------------------------------------------------ outils

        static Sprite Get(string key, Func<Sprite> build)
        {
            if (cache.TryGetValue(key, out var s) && s) return s;
            return cache[key] = build();
        }

        static Sprite Make(int w, int h, Func<float, float, float> alpha, int border)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "UI_Forme" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    px[y * w + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255f));
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

        /// <summary>Distance signée au bord d'un rectangle arrondi centré dans la texture (négative à l'intérieur).</summary>
        static float RoundedDistance(float x, float y, int w, int h, float r)
        {
            float hx = w * 0.5f - 2f, hy = h * 0.5f - 2f;
            float qx = Mathf.Abs(x - w * 0.5f) - (hx - r), qy = Mathf.Abs(y - h * 0.5f) - (hy - r);
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static float Dist(float x, float y, float cx, float cy) => Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
    }
}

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

        /// <summary>
        /// Emblème de l'attachement (jauge de la télé) : quatre queues de caméléon enroulées autour d'un même nœud, une par caméléon
        /// (orange, bleu, vert, violet) — le lien de la famille, à la place d'un cœur. Couleurs dans la texture (afficher en blanc),
        /// contour sombre pour rester lisible sur la surface de la jauge comme sur la 3D. Texture à mipmaps : nette à toute taille.
        /// </summary>
        public static Sprite Bond => Get("lien", BuildBond);

        static readonly Color[] BondColors =
        {
            new Color(1f, 0.52f, 0.12f), new Color(0.22f, 0.55f, 1f), new Color(0.3f, 0.85f, 0.35f), new Color(0.66f, 0.38f, 0.98f),
        };

        const int BondSize = 128;
        const float BondKnot = 0.2f, BondOutline = 0.055f, BondScale = 1.06f;

        static Sprite BuildBond()
        {
            var arms = new Vector3[4][];
            for (int k = 0; k < 4; k++) arms[k] = BondArm(k * Mathf.PI * 0.5f + 0.35f);
            Color deep = UITheme.JungleDeep, paper = UITheme.Paper;
            float pixel = 2f / BondSize * BondScale;
            var px = new Color32[BondSize * BondSize];
            for (int y = 0; y < BondSize; y++)
                for (int x = 0; x < BondSize; x++)
                {
                    var p = new Vector2(((x + 0.5f) / BondSize * 2f - 1f) * BondScale, ((y + 0.5f) / BondSize * 2f - 1f) * BondScale);
                    float best = 9f;
                    int arm = -1;
                    for (int k = 0; k < arms.Length; k++)
                    {
                        var a = arms[k];
                        for (int i = 0; i < a.Length - 1; i++)
                        {
                            float d = SegmentDistance(p, a[i], a[i + 1], out float t) - Mathf.Lerp(0.135f, 0.05f, t);
                            if (d < best) { best = d; arm = k; }
                        }
                    }
                    float knot = p.magnitude - BondKnot;
                    float edge = Mathf.Min(best, knot);
                    Color c = deep;
                    if (arm >= 0) c = Color.Lerp(c, BondColors[arm], Mathf.Clamp01(-best / pixel + 0.5f));
                    c = Color.Lerp(c, paper, Mathf.Clamp01(-knot / pixel + 0.5f));
                    c.a = Mathf.Clamp01((BondOutline - edge) / pixel + 0.5f);
                    px[y * BondSize + x] = c;
                }
            var tex = new Texture2D(BondSize, BondSize, TextureFormat.RGBA32, true)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, name = "UI_Lien",
            };
            tex.SetPixels32(px);
            tex.Apply(true, true);
            return Sprite.Create(tex, new Rect(0, 0, BondSize, BondSize), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>Une queue : elle part du nœud, s'élance en tournant, puis s'enroule sur elle-même (z = avancée 0 → 1, pour l'épaisseur).</summary>
        static Vector3[] BondArm(float phi)
        {
            var pts = new List<Vector3>();
            for (int i = 0; i < 24; i++)
            {
                float s = i / 23f, a = phi + s * 1.25f, r = 0.2f + s * 0.5f;
                pts.Add(new Vector3(r * Mathf.Cos(a), r * Mathf.Sin(a), s * 0.6f));
            }
            Vector2 end = pts[pts.Count - 1], before = pts[pts.Count - 2];
            Vector2 tangent = (end - before).normalized;
            const float Curl = 0.19f;
            Vector2 centre = end + new Vector2(-tangent.y, tangent.x) * Curl;           // à gauche du mouvement : la queue s'enroule vers le nœud
            float a0 = Mathf.Atan2(end.y - centre.y, end.x - centre.x);
            for (int i = 1; i < 36; i++)
            {
                float u = i / 35f, ang = a0 + u * 1.75f * Mathf.PI, rr = Curl * (1f - 0.78f * u);
                pts.Add(new Vector3(centre.x + rr * Mathf.Cos(ang), centre.y + rr * Mathf.Sin(ang), 0.6f + u * 0.4f));
            }
            return pts.ToArray();
        }

        /// <summary>Distance d'un point à un segment ; t = avancée interpolée (z des extrémités) au point le plus proche.</summary>
        static float SegmentDistance(Vector2 p, Vector3 a, Vector3 b, out float t)
        {
            Vector2 ab = (Vector2)b - (Vector2)a;
            float len = ab.sqrMagnitude;
            float k = len > 0f ? Mathf.Clamp01(Vector2.Dot(p - (Vector2)a, ab) / len) : 0f;
            t = Mathf.Lerp(a.z, b.z, k);
            return Vector2.Distance(p, (Vector2)a + ab * k);
        }

        // ------------------------------------------------------------------ outils

        internal static Sprite Get(string key, Func<Sprite> build)
        {
            if (cache.TryGetValue(key, out var s) && s) return s;
            return cache[key] = build();
        }

        internal static Sprite Make(int w, int h, Func<float, float, float> alpha, int border)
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

using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Chameleo
{
    /// <summary>
    /// Générateur de QR code (mode octet, correction L, versions 1 à 5) pour afficher l'adresse de la manette sur la
    /// télévision. Implémentation autonome d'après la norme ISO/IEC 18004 (Reed-Solomon sur GF(256), masque choisi par pénalité).
    /// </summary>
    public static class QrCode
    {
        // Version 1 à 5, niveau L : nombre total de mots et de mots de correction (un seul bloc).
        static readonly int[] TotalCodewords = { 0, 26, 44, 70, 100, 134 };
        static readonly int[] EccCodewords = { 0, 7, 10, 15, 20, 26 };
        static readonly int[] AlignmentPosition = { 0, 0, 18, 22, 26, 30 };

        /// <summary>Matrice du QR code (vrai = module sombre), ou null si le texte est trop long.</summary>
        public static bool[,] Encode(string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text);
            int version = 1;
            while (version <= 5 && data.Length + 2 > TotalCodewords[version] - EccCodewords[version]) version++;
            if (version > 5) return null;
            int size = version * 4 + 17;
            int dataCapacity = TotalCodewords[version] - EccCodewords[version];

            var bits = new List<bool>();
            Append(bits, 0b0100, 4);
            Append(bits, data.Length, 8);
            foreach (var b in data) Append(bits, b, 8);
            Append(bits, 0, Mathf.Min(4, dataCapacity * 8 - bits.Count));
            while (bits.Count % 8 != 0) bits.Add(false);
            var codewords = new List<byte>();
            for (int i = 0; i < bits.Count; i += 8)
            {
                int v = 0;
                for (int j = 0; j < 8; j++) v = (v << 1) | (bits[i + j] ? 1 : 0);
                codewords.Add((byte)v);
            }
            for (int pad = 0xEC; codewords.Count < dataCapacity; pad ^= 0xEC ^ 0x11) codewords.Add((byte)pad);
            var ecc = Remainder(codewords.ToArray(), Divisor(EccCodewords[version]));
            codewords.AddRange(ecc);

            bool[,] best = null;
            int bestPenalty = int.MaxValue;
            for (int mask = 0; mask < 8; mask++)
            {
                var grid = new bool[size, size];
                var function = new bool[size, size];
                DrawFunctionPatterns(grid, function, size, version);
                DrawCodewords(grid, function, size, codewords);
                ApplyMask(grid, function, size, mask);
                DrawFormat(grid, function, size, mask);
                int p = Penalty(grid, size);
                if (p < bestPenalty) { bestPenalty = p; best = grid; }
            }
            return best;
        }

        /// <summary>Texture prête à afficher (quatre modules de marge blanche, filtrage net).</summary>
        public static Texture2D ToTexture(string text, int pixelsPerModule = 8)
        {
            var m = Encode(text);
            if (m == null) return null;
            int n = m.GetLength(0), quiet = 4, side = (n + quiet * 2) * pixelsPerModule;
            var tex = new Texture2D(side, side, TextureFormat.RGB24, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, name = "QR_Manette" };
            var pixels = new Color32[side * side];
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    int mx = x / pixelsPerModule - quiet, my = y / pixelsPerModule - quiet;
                    bool dark = mx >= 0 && my >= 0 && mx < n && my < n && m[n - 1 - my, mx];
                    pixels[y * side + x] = dark ? new Color32(0, 0, 0, 255) : new Color32(255, 255, 255, 255);
                }
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        static void Append(List<bool> bits, int value, int count)
        {
            for (int i = count - 1; i >= 0; i--) bits.Add(((value >> i) & 1) != 0);
        }

        static void Set(bool[,] grid, bool[,] function, int x, int y, bool dark)
        {
            grid[y, x] = dark;
            function[y, x] = true;
        }

        static void DrawFunctionPatterns(bool[,] g, bool[,] f, int size, int version)
        {
            for (int i = 0; i < size; i++) { Set(g, f, 6, i, i % 2 == 0); Set(g, f, i, 6, i % 2 == 0); }
            Finder(g, f, size, 3, 3);
            Finder(g, f, size, size - 4, 3);
            Finder(g, f, size, 3, size - 4);
            if (version >= 2)
            {
                int c = AlignmentPosition[version];
                for (int dy = -2; dy <= 2; dy++)
                    for (int dx = -2; dx <= 2; dx++)
                        Set(g, f, c + dx, c + dy, Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != 1);
            }
            DrawFormat(g, f, size, 0);   // réserve les zones d'information de format
        }

        static void Finder(bool[,] g, bool[,] f, int size, int cx, int cy)
        {
            for (int dy = -4; dy <= 4; dy++)
                for (int dx = -4; dx <= 4; dx++)
                {
                    int x = cx + dx, y = cy + dy;
                    if (x < 0 || y < 0 || x >= size || y >= size) continue;
                    int d = Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy));
                    Set(g, f, x, y, d != 2 && d != 4);
                }
        }

        static void DrawFormat(bool[,] g, bool[,] f, int size, int mask)
        {
            int data = (1 << 3) | mask;   // niveau L = 01
            int rem = data;
            for (int i = 0; i < 10; i++) rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
            int bits = ((data << 10) | rem) ^ 0x5412;
            bool Bit(int i) => ((bits >> i) & 1) != 0;
            for (int i = 0; i <= 5; i++) Set(g, f, 8, i, Bit(i));
            Set(g, f, 8, 7, Bit(6));
            Set(g, f, 8, 8, Bit(7));
            Set(g, f, 7, 8, Bit(8));
            for (int i = 9; i < 15; i++) Set(g, f, 14 - i, 8, Bit(i));
            for (int i = 0; i < 8; i++) Set(g, f, size - 1 - i, 8, Bit(i));
            for (int i = 8; i < 15; i++) Set(g, f, 8, size - 15 + i, Bit(i));
            Set(g, f, 8, size - 8, true);
        }

        static void DrawCodewords(bool[,] g, bool[,] f, int size, List<byte> codewords)
        {
            int i = 0, total = codewords.Count * 8;
            for (int right = size - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < size; vert++)
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        bool upward = ((right + 1) & 2) == 0;
                        int y = upward ? size - 1 - vert : vert;
                        if (f[y, x] || i >= total) continue;
                        g[y, x] = ((codewords[i >> 3] >> (7 - (i & 7))) & 1) != 0;
                        i++;
                    }
            }
        }

        static void ApplyMask(bool[,] g, bool[,] f, int size, int mask)
        {
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    if (f[y, x]) continue;
                    bool invert;
                    switch (mask)
                    {
                        case 0: invert = (x + y) % 2 == 0; break;
                        case 1: invert = y % 2 == 0; break;
                        case 2: invert = x % 3 == 0; break;
                        case 3: invert = (x + y) % 3 == 0; break;
                        case 4: invert = (x / 3 + y / 2) % 2 == 0; break;
                        case 5: invert = x * y % 2 + x * y % 3 == 0; break;
                        case 6: invert = (x * y % 2 + x * y % 3) % 2 == 0; break;
                        default: invert = ((x + y) % 2 + x * y % 3) % 2 == 0; break;
                    }
                    if (invert) g[y, x] = !g[y, x];
                }
        }

        static int Penalty(bool[,] g, int size)
        {
            int p = 0, dark = 0;
            for (int y = 0; y < size; y++)
            {
                int runX = 1, runY = 1;
                for (int x = 0; x < size; x++)
                {
                    if (g[y, x]) dark++;
                    if (x > 0)
                    {
                        if (g[y, x] == g[y, x - 1]) { runX++; if (runX == 5) p += 3; else if (runX > 5) p++; } else runX = 1;
                        if (g[x, y] == g[x - 1, y]) { runY++; if (runY == 5) p += 3; else if (runY > 5) p++; } else runY = 1;
                    }
                    if (x > 0 && y > 0 && g[y, x] == g[y - 1, x] && g[y, x] == g[y, x - 1] && g[y, x] == g[y - 1, x - 1]) p += 3;
                }
            }
            int k = Mathf.Abs(dark * 20 - size * size * 10) / (size * size);
            return p + k * 10;
        }

        static byte Multiply(int x, int y)
        {
            int z = 0;
            for (int i = 7; i >= 0; i--)
            {
                z = (z << 1) ^ (((z >> 7) & 1) * 0x11D);
                z ^= ((y >> i) & 1) * x;
            }
            return (byte)z;
        }

        static byte[] Divisor(int degree)
        {
            var result = new byte[degree];
            result[degree - 1] = 1;
            int root = 1;
            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = Multiply(result[j], root);
                    if (j + 1 < degree) result[j] ^= result[j + 1];
                }
                root = Multiply(root, 0x02);
            }
            return result;
        }

        static byte[] Remainder(byte[] data, byte[] divisor)
        {
            var result = new byte[divisor.Length];
            foreach (var b in data)
            {
                int factor = b ^ result[0];
                System.Array.Copy(result, 1, result, 0, result.Length - 1);
                result[result.Length - 1] = 0;
                for (int i = 0; i < result.Length; i++) result[i] ^= Multiply(divisor[i], factor);
            }
            return result;
        }
    }
}

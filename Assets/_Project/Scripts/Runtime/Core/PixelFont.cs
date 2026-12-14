using System.Collections.Generic;
using UnityEngine;

namespace Taksi
{
    /// <summary>5x7 piksel yazı tipi (baker ile aynı). Plaka, harita etiketi gibi 3B yazılar için.</summary>
    public static class PixelFont
    {
        private static readonly Dictionary<char, string[]> Glyphs = new Dictionary<char, string[]>
        {
            { 'A', new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" } },
            { 'B', new[] { "11110", "10001", "10001", "11110", "10001", "10001", "11110" } },
            { 'C', new[] { "01110", "10001", "10000", "10000", "10000", "10001", "01110" } },
            { 'D', new[] { "11110", "10001", "10001", "10001", "10001", "10001", "11110" } },
            { 'E', new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" } },
            { 'F', new[] { "11111", "10000", "10000", "11110", "10000", "10000", "10000" } },
            { 'G', new[] { "01110", "10001", "10000", "10111", "10001", "10001", "01111" } },
            { 'H', new[] { "10001", "10001", "10001", "11111", "10001", "10001", "10001" } },
            { 'I', new[] { "01110", "00100", "00100", "00100", "00100", "00100", "01110" } },
            { 'K', new[] { "10001", "10010", "10100", "11000", "10100", "10010", "10001" } },
            { 'L', new[] { "10000", "10000", "10000", "10000", "10000", "10000", "11111" } },
            { 'M', new[] { "10001", "11011", "10101", "10101", "10001", "10001", "10001" } },
            { 'N', new[] { "10001", "10001", "11001", "10101", "10011", "10001", "10001" } },
            { 'O', new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" } },
            { 'P', new[] { "11110", "10001", "10001", "11110", "10000", "10000", "10000" } },
            { 'R', new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" } },
            { 'S', new[] { "01111", "10000", "10000", "01110", "00001", "00001", "11110" } },
            { 'T', new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" } },
            { 'U', new[] { "10001", "10001", "10001", "10001", "10001", "10001", "01110" } },
            { 'V', new[] { "10001", "10001", "10001", "10001", "10001", "01010", "00100" } },
            { 'Y', new[] { "10001", "10001", "01010", "00100", "00100", "00100", "00100" } },
            { 'Z', new[] { "11111", "00001", "00010", "00100", "01000", "10000", "11111" } },
            { '0', new[] { "01110", "10001", "10011", "10101", "11001", "10001", "01110" } },
            { '1', new[] { "00100", "01100", "00100", "00100", "00100", "00100", "01110" } },
            { '2', new[] { "01110", "10001", "00001", "00010", "00100", "01000", "11111" } },
            { '3', new[] { "11111", "00010", "00100", "00010", "00001", "10001", "01110" } },
            { '4', new[] { "00010", "00110", "01010", "10010", "11111", "00010", "00010" } },
            { '5', new[] { "11111", "10000", "11110", "00001", "00001", "10001", "01110" } },
            { '6', new[] { "00110", "01000", "10000", "11110", "10001", "10001", "01110" } },
            { '7', new[] { "11111", "00001", "00010", "00100", "01000", "01000", "01000" } },
            { '8', new[] { "01110", "10001", "10001", "01110", "10001", "10001", "01110" } },
            { '9', new[] { "01110", "10001", "10001", "01111", "00001", "00010", "01100" } },
            { '-', new[] { "00000", "00000", "00000", "11111", "00000", "00000", "00000" } },
        };

        public static float Width(string text, float px) => (text.Length * 6 - 1) * px;

        /// <summary>
        /// Yazıyı yerel XY düzleminde MeshKit'e ekler. basis: yerel -> dünya dönüşümü.
        /// Yazı, yerel -Z tarafındaki okuyucuya göre soldan sağa okunur (yüzey normali -Z).
        /// </summary>
        public static void Add(MeshKit kit, string slot, string text, float px, Matrix4x4 basis, Color32 color,
            Vector4 ext = default(Vector4), Vector4 ext2 = default(Vector4))
        {
            text = text.ToUpperInvariant();
            float w = Width(text, px);
            float x0 = -w * 0.5f, y0 = 3.5f * px;
            Vector3 n = basis.MultiplyVector(Vector3.back).normalized;
            for (int ci = 0; ci < text.Length; ci++)
            {
                string[] g;
                char ch = Normalize(text[ci]);
                if (!Glyphs.TryGetValue(ch, out g)) continue;
                for (int row = 0; row < 7; row++)
                {
                    string line = g[row];
                    int col = 0;
                    while (col < 5)
                    {
                        if (line[col] != '1') { col++; continue; }
                        int st = col;
                        while (col < 5 && line[col] == '1') col++;
                        // okuyucu -Z tarafından +Z'ye bakar; Unity'de onun sağı +X'tir
                        float xa = x0 + (ci * 6 + st) * px;
                        float xb = x0 + (ci * 6 + col) * px;
                        float ya = y0 - (row + 1) * px, yb = y0 - row * px;
                        kit.Quad(slot,
                            basis.MultiplyPoint3x4(new Vector3(xa, ya, 0f)),
                            basis.MultiplyPoint3x4(new Vector3(xa, yb, 0f)),
                            basis.MultiplyPoint3x4(new Vector3(xb, yb, 0f)),
                            basis.MultiplyPoint3x4(new Vector3(xb, ya, 0f)),
                            n, color, ext, ext2);
                    }
                }
            }
        }

        private static char Normalize(char c)
        {
            switch (c)
            {
                case 'İ': return 'I';
                case 'Ş': return 'S';
                case 'Ğ': return 'G';
                case 'Ü': return 'U';
                case 'Ö': return 'O';
                case 'Ç': return 'C';
                default: return c;
            }
        }

    }
}

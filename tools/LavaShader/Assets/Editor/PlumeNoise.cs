using UnityEngine;

namespace KerbIgni
{
    /// <summary>Объёмный шум столба: повторяется без шва. Красный - плавный, зелёный - клубы. В игру идёт
    /// готовым в наборе шейдеров (Build.Bundle): считать его при запуске игры заняло бы больше секунды.</summary>
    public static class PlumeNoise
    {
        public const int Size = 64;

        public static Texture3D Build()
        {
            var pixels = new byte[Size * Size * Size * 2];
            for (int z = 0, i = 0; z < Size; z++)
            for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++, i++)
            {
                var p = new Vector3(x, y, z) / Size;
                float soft = Value(p, 4, 1) * 0.55f + Value(p, 8, 2) * 0.3f + Value(p, 16, 3) * 0.15f;
                float puff = (1 - Cells(p, 4, 4)) * 0.6f + (1 - Cells(p, 8, 5)) * 0.28f + (1 - Cells(p, 16, 6)) * 0.12f;
                pixels[2 * i] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(soft));
                pixels[2 * i + 1] = (byte)Mathf.RoundToInt(255 * Mathf.Clamp01(puff));
            }
            var texture = new Texture3D(Size, Size, Size, TextureFormat.RG16, false)
            {
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, name = "PlumeNoise"
            };
            texture.SetPixelData(pixels, 0);
            texture.Apply(false);
            return texture;
        }

        private static float Hash(int x, int y, int z, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + z * 2147483647 + seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h = (h ^ (h >> 16)) * 2246822519u;
                return (h ^ (h >> 13)) / 4294967295f;
            }
        }

        private static int Wrap(int v, int n) => ((v % n) + n) % n;

        private static float Value(Vector3 p, int cells, int seed)
        {
            p *= cells;
            int x = (int)p.x, y = (int)p.y, z = (int)p.z;
            float fx = Mathf.SmoothStep(0, 1, p.x - x), fy = Mathf.SmoothStep(0, 1, p.y - y), fz = Mathf.SmoothStep(0, 1, p.z - z);
            float sum = 0;
            for (int k = 0; k < 8; k++)
            {
                int a = k & 1, b = k >> 1 & 1, c = k >> 2;
                sum += Hash((x + a) % cells, (y + b) % cells, (z + c) % cells, seed)
                    * (a == 1 ? fx : 1 - fx) * (b == 1 ? fy : 1 - fy) * (c == 1 ? fz : 1 - fz);
            }
            return sum;
        }

        // Расстояние до ближайшей точки, по одной случайной в ячейке.
        private static float Cells(Vector3 p, int cells, int seed)
        {
            p *= cells;
            int x = (int)p.x, y = (int)p.y, z = (int)p.z;
            float best = 4;
            for (int a = -1; a <= 1; a++)
            for (int b = -1; b <= 1; b++)
            for (int c = -1; c <= 1; c++)
            {
                int i = Wrap(x + a, cells), j = Wrap(y + b, cells), k = Wrap(z + c, cells);
                var at = new Vector3(x + a + Hash(i, j, k, seed), y + b + Hash(i, j, k, seed + 50), z + c + Hash(i, j, k, seed + 90));
                best = Mathf.Min(best, (at - p).sqrMagnitude);
            }
            return Mathf.Clamp01(Mathf.Sqrt(best));
        }
    }
}

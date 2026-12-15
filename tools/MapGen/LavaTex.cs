// Кадры текстуры поверхности лавы для OceanFX (2026-12-15). Бесшовные по обеим осям: решётка шума замыкается на период.
// Поле расплавленной лавы (корка, красный, оранжевый, жёлтый), кадры сдвигаются по третьей оси, пятна медленно плывут.
static class LavaTex
{
    const int Size = 512, Frames = 8;

    static double Hash(int x, int y, int z) => Noise.Hash(x, y, z, 7771);

    static double Smooth(double t) => t * t * (3 - 2 * t);

    // Значение 0..1, замкнутое по x и y с периодом p; z - номер кадра (замыкается на Frames)
    static double Periodic(double x, double y, double z, int p)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
        double fx = Smooth(x - ix), fy = Smooth(y - iy), fz = Smooth(z - iz);
        double L(int a, int b, int c) => Hash(((ix + a) % p + p) % p, ((iy + b) % p + p) % p, ((iz + c) % Frames + Frames) % Frames);
        double Mix(double a, double b, double t) => a + (b - a) * t;
        double x00 = Mix(L(0, 0, 0), L(1, 0, 0), fx), x10 = Mix(L(0, 1, 0), L(1, 1, 0), fx);
        double x01 = Mix(L(0, 0, 1), L(1, 0, 1), fx), x11 = Mix(L(0, 1, 1), L(1, 1, 1), fx);
        return Mix(Mix(x00, x10, fy), Mix(x01, x11, fy), fz);
    }

    public static void Write(string dir)
    {
        Directory.CreateDirectory(dir);
        for (int f = 0; f < Frames; f++)
        {
            var rgba = new byte[Size * Size * 4];
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    double u = (double)x / Size, v = (double)y / Size;
                    // 2026-12-15: прежние тонкие жилы на тёмном фоне давали со 100 км частую решётку (автор: «отвратительный»
                    // вид морей). Теперь поле расплавленной лавы: крупные пятна от жёлтого до тёмной корки без линий, как
                    // на карте цвета вида с орбиты. Сдвиг координат шумом убирает прямую сетку, кадры плывут по оси z.
                    double wu = u + 0.05 * (Periodic(u * 3, v * 3, f, 3) - 0.5);
                    double wv = v + 0.05 * (Periodic(u * 3 + 1, v * 3 + 1, f + 3, 3) - 0.5);
                    double t = 0.50 * Periodic(wu * 3, wv * 3, f, 3) + 0.28 * Periodic(wu * 6, wv * 6, f + 2, 6)
                             + 0.15 * Periodic(wu * 12, wv * 12, f + 4, 12) + 0.07 * Periodic(wu * 24, wv * 24, f + 6, 24);
                    t = Math.Clamp((t - 0.5) * 2.2 + 0.5, 0, 1);
                    double r, g, bl;
                    if (t < 0.30) { double k = t / 0.30; r = 38 + 90 * k; g = 10 + 14 * k; bl = 6 + 2 * k; }                 // корка
                    else if (t < 0.55) { double k = (t - 0.30) / 0.25; r = 128 + 100 * k; g = 24 + 50 * k; bl = 8 + 4 * k; } // красный
                    else if (t < 0.80) { double k = (t - 0.55) / 0.25; r = 228 + 20 * k; g = 74 + 76 * k; bl = 12 + 12 * k; } // оранжевый
                    else { double k = (t - 0.80) / 0.20; r = 248 + 7 * k; g = 150 + 60 * k; bl = 24 + 30 * k; }              // жёлтый
                    int o = (y * Size + x) * 4;
                    rgba[o] = (byte)Math.Min(255, r); rgba[o + 1] = (byte)Math.Min(255, g); rgba[o + 2] = (byte)Math.Min(255, bl); rgba[o + 3] = 255;
                }
            Png.WriteRgba(Path.Combine(dir, $"Igni_lava-{f}.png"), Size, Size, rgba);
        }
        Console.WriteLine($"Кадры лавы: {Frames} штук в {dir}");
    }
}

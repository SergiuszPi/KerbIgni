// Кадры текстуры поверхности лавы для OceanFX (2026-12-15). Бесшовные по обеим осям: решётка шума замыкается на период.
// Тёмная корка и оранжевые трещины, кадры сдвигаются по третьей оси, поэтому при смене кадров жилы медленно плывут.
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
                    // жилы: тонкие линии там, где шум проходит через 0,5; две частоты, обе целые периоды
                    double a = Math.Abs(Periodic(u * 6, v * 6, f, 6) * 2 - 1);
                    double b = Math.Abs(Periodic(u * 16, v * 16, f * 2.0 % Frames, 16) * 2 - 1);
                    double crack = 1 - Math.Min(Math.Min(a / 0.16, 1), Math.Min(b / 0.22, 1));
                    double glow = Math.Clamp(crack, 0, 1);
                    double crust = 0.35 + 0.25 * Periodic(u * 8, v * 8, f, 8);
                    double r = 60 * crust + 255 * glow, g = 28 * crust + 135 * glow, bl = 12 * crust + 20 * glow;
                    int o = (y * Size + x) * 4;
                    rgba[o] = (byte)Math.Min(255, r); rgba[o + 1] = (byte)Math.Min(255, g); rgba[o + 2] = (byte)Math.Min(255, bl); rgba[o + 3] = 255;
                }
            Png.WriteRgba(Path.Combine(dir, $"Igni_lava-{f}.png"), Size, Size, rgba);
        }
        Console.WriteLine($"Кадры лавы: {Frames} штук в {dir}");
    }
}

// Шум по направлению на сфере: карта не рвётся на шве долготы и не сжимается у полюсов.
class Noise
{
    readonly int seed;

    public Noise(int seed) { this.seed = seed; }

    public static double Hash(int x, int y, int z, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + z * 1274126177 + s * 362437);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / (double)0x1000000;
        }
    }

    static double Smooth(double t) => t * t * (3 - 2 * t);

    // Значение 0..1 в точке пространства
    public double Value(double x, double y, double z)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y), iz = (int)Math.Floor(z);
        double fx = Smooth(x - ix), fy = Smooth(y - iy), fz = Smooth(z - iz);
        double L(int a, int b, int c) => Hash(ix + a, iy + b, iz + c, seed);
        double x00 = Lerp(L(0, 0, 0), L(1, 0, 0), fx), x10 = Lerp(L(0, 1, 0), L(1, 1, 0), fx);
        double x01 = Lerp(L(0, 0, 1), L(1, 0, 1), fx), x11 = Lerp(L(0, 1, 1), L(1, 1, 1), fx);
        return Lerp(Lerp(x00, x10, fy), Lerp(x01, x11, fy), fz);
    }

    static double Lerp(double a, double b, double t) => a + (b - a) * t;

    // Фрактальный шум, -1..1
    public double Fbm(double x, double y, double z, int octaves, double freq)
    {
        double sum = 0, amp = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            sum += (Value(x * freq, y * freq, z * freq) * 2 - 1) * amp;
            norm += amp; amp *= 0.5; freq *= 2.03;
        }
        return sum / norm;
    }

    // Гребни для гор: 0..1
    public double Ridged(double x, double y, double z, int octaves, double freq)
    {
        double sum = 0, amp = 1, norm = 0;
        for (int i = 0; i < octaves; i++)
        {
            double v = 1 - Math.Abs(Value(x * freq, y * freq, z * freq) * 2 - 1);
            sum += v * v * amp; norm += amp; amp *= 0.5; freq *= 2.1;
        }
        return sum / norm;
    }
}

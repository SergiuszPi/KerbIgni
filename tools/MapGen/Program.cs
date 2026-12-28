using System.Globalization;
using System.Numerics;
using System.Text;

// Генератор карт Игни (этап 1 плана, DEVELOPMENT.md §6).
// Запуск: dotnet run --project tools/MapGen -- [--size 2048] [--out tools/MapGen/out] [--mod mod/KerbIgni/PluginData]
// Все числа берутся из Params.cs. Выход: heightmap, color, normal (альфа - маска свечения), biomes,
// preview (четыре вида шара) и ruins-candidates.csv.

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

int width = 2048;
string outDir = "tools/MapGen/out";
string modDir = null;
// Значок окна Игни: --window <папка Icons> [предпросмотр.png].
if (args.Length >= 2 && args[0] == "--window") { WindowIcons.Write(args[1], args.Length > 2 ? args[2] : null); return; }
for (int i = 0; i < args.Length - 1; i++)
{
    if (args[i] == "--size") width = int.Parse(args[i + 1]);
    if (args[i] == "--out") outDir = args[i + 1];
    if (args[i] == "--mod") modDir = args[i + 1];
}
int height = width / 2;
Directory.CreateDirectory(outDir);

var world = new World(width, height);
world.Compute();
world.WriteAll(outDir);

LavaTex.Write(modDir ?? outDir);

if (modDir != null)
{
    Directory.CreateDirectory(modDir);
    foreach (var (src, dst) in new[] { ("heightmap.png", "Igni_height.png"), ("color.png", "Igni_color.png"),
        ("normal.png", "Igni_normal.png"), ("biomes.png", "Igni_biome.png"), ("heat.png", "Igni_heat.png"),
        ("scaled_color.png", "Igni_scaled_color.png"), ("scaled_normal.png", "Igni_scaled_normal.png"),
        ("ruins-candidates.csv", "Igni_ruins.csv") })
        File.Copy(Path.Combine(outDir, src), Path.Combine(modDir, dst), true);
    Console.WriteLine($"Карты скопированы в {modDir}");
}

// ---------------------------------------------------------------------------------------------

static class M
{
    public const double Deg = Math.PI / 180;
    public static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
    public static double Smooth(double a, double b, double x)
    {
        double t = Clamp01((x - a) / (b - a));
        return t * t * (3 - 2 * t);
    }
    public static double Lerp(double a, double b, double t) => a + (b - a) * t;
    public static double Bell(double x, double c, double half) => Math.Exp(-((x - c) * (x - c)) / (2 * half * half / 2.5));

    public static Vector3 Dir(double latDeg, double lonDeg)
    {
        double la = latDeg * Deg, lo = lonDeg * Deg;
        return new Vector3((float)(Math.Cos(la) * Math.Cos(lo)), (float)Math.Sin(la), (float)(Math.Cos(la) * Math.Sin(lo)));
    }
    public static Vector3 East(double lonDeg) { double lo = lonDeg * Deg; return new Vector3((float)-Math.Sin(lo), 0, (float)Math.Cos(lo)); }
    public static Vector3 North(double latDeg, double lonDeg)
    {
        double la = latDeg * Deg, lo = lonDeg * Deg;
        return new Vector3((float)(-Math.Sin(la) * Math.Cos(lo)), (float)Math.Cos(la), (float)(-Math.Sin(la) * Math.Sin(lo)));
    }
    public static double Angle(Vector3 a, Vector3 b) => Math.Acos(Math.Clamp(Vector3.Dot(a, b), -1f, 1f));
}

enum Biome : byte
{
    VolcanoCrater = 1, VolcanoSlopes, LavaSeas, HotPlain, Rift, MountainBelt, TwilightValleys, NightPlain, FrozenLava, OreCraters
}

class World
{
    readonly int W, H;
    readonly Noise noise = new Noise(P.Seed);
    readonly Vector3 sun = M.Dir(P.SubLat, P.SubLon);
    readonly Vector3 riftC, riftT, riftN;
    readonly double riftHalfAngle;
    Vector3[] seaDir;
    double[] seaR;
    // Жерла: тёмные кальдеры. Ring: 0 без выбросов, 1 светлое кольцо, 2 рыжее, 3 главный вулкан
    readonly List<(Vector3 Dir, double R, int Ring)> vents = new();
    readonly List<(Vector3 Dir, double R)> ore = new();
    readonly List<(Vector3 C, Vector3 T, Vector3 N, double Half, double Width)> nightRifts = new();

    // Поля по пикселям
    public float[] Hgt;        // высота, м
    float[] riftW, riftTt, theta, crack, oreIn, lava;
    float[] nightW;            // 1 на дне малого разлома, 0 вне его
    Biome[] biome;

    static readonly (byte R, byte G, byte B)[] BiomeColor =
    {
        (0, 0, 0),
        (230, 40, 40),    // кратер вулкана
        (210, 110, 40),   // склоны вулкана
        (255, 170, 0),    // лавовые моря
        (150, 90, 60),    // раскалённая равнина
        (150, 40, 170),   // разлом
        (140, 140, 140),  // горный пояс
        (60, 130, 220),   // сумеречные долины
        (50, 50, 90),     // ночная равнина
        (70, 200, 120),   // застывшая лава
        (235, 225, 60),   // рудные кратеры
    };

    public World(int w, int h)
    {
        W = w; H = h;
        riftC = M.Dir(P.RiftLat, P.RiftLon);
        riftT = M.East(P.RiftLon);
        riftN = Vector3.Cross(riftC, riftT);
        riftHalfAngle = P.RiftLengthM / 2 / P.Radius;
        

        var rng = new Random(P.Seed);
        var seaList = new List<(Vector3 Dir, double R)>();
        for (int tries = 0; seaList.Count < P.SeaCount && tries < 5000; tries++)
        {
            double ang = (P.SeaRingMin + rng.NextDouble() * (P.SeaRingMax - P.SeaRingMin)) * M.Deg;
            double az = rng.NextDouble() * 2 * Math.PI;
            var up = Math.Abs(sun.Y) > 0.9f ? new Vector3(1, 0, 0) : new Vector3(0, 1, 0);
            var e1 = Vector3.Normalize(Vector3.Cross(sun, up));
            var e2 = Vector3.Cross(sun, e1);
            var d = sun * (float)Math.Cos(ang) + (e1 * (float)Math.Cos(az) + e2 * (float)Math.Sin(az)) * (float)Math.Sin(ang);
            double r = P.SeaMinR + rng.NextDouble() * (P.SeaMaxR - P.SeaMinR);
            if (seaList.Any(s => M.Angle(s.Dir, d) * P.Radius < (s.R + r) * 1.2)) continue;
            seaList.Add((d, r));
        }
        seaDir = seaList.Select(s => s.Dir).ToArray();
        foreach (var s in seaList) Console.WriteLine($"Море: широта {Math.Asin(s.Dir.Y) / M.Deg:F1}, долгота {Math.Atan2(s.Dir.Z, s.Dir.X) / M.Deg:F1}, радиус {s.R / 1000:F0} км");
        seaR = seaList.Select(s => s.R).ToArray();
        MakeVents();
        while (ore.Count < P.OreCraters)
        {
            var d = M.Dir(Math.Asin(rng.NextDouble() * 1.6 - 0.8) / M.Deg, rng.NextDouble() * 360 - 180);
            if (M.Angle(d, sun) / M.Deg < P.NightFrom + 6) continue;
            double r = P.OreCraterMinR + rng.NextDouble() * (P.OreCraterMaxR - P.OreCraterMinR);
            ore.Add((d, r));
        }
        // Своё зерно: добавка разломов не двигает моря и рудные кратеры.
        var rr = new Random(P.Seed + 2);
        for (int tries = 0; nightRifts.Count < P.NightRifts && tries < 5000; tries++)
        {
            var d = M.Dir(Math.Asin(rr.NextDouble() * 1.5 - 0.75) / M.Deg, rr.NextDouble() * 360 - 180);
            double half = M.Lerp(P.NightRiftMinLen, P.NightRiftMaxLen, rr.NextDouble()) / 2 / P.Radius;
            double width = M.Lerp(P.NightRiftMinWidth, P.NightRiftMaxWidth, rr.NextDouble());
            double turn = rr.NextDouble() * Math.PI;
            if (M.Angle(d, sun) / M.Deg < 125) continue;
            if (ore.Any(o => M.Angle(o.Dir, d) * P.Radius < o.R + half * P.Radius + 6000)) continue;
            if (nightRifts.Any(o => M.Angle(o.C, d) * P.Radius < (o.Half + half) * P.Radius + 25_000)) continue;
            var east = Vector3.Normalize(Vector3.Cross(new Vector3(0, 1, 0), d));
            var t = east * (float)Math.Cos(turn) + Vector3.Cross(d, east) * (float)Math.Sin(turn);
            nightRifts.Add((d, t, Vector3.Cross(d, t), half, width));
            Console.WriteLine($"Разлом ночи: широта {Math.Asin(d.Y) / M.Deg:F1}, долгота {Math.Atan2(d.Z, d.X) / M.Deg:F1}, длина {2 * half * P.Radius / 1000:F0} км");
        }
    }

    // Своё зерно: жерла не двигают моря, рудные кратеры и разломы.
    void MakeVents()
    {
        vents.Add((sun, 8_000, 3));
        var rng = new Random(P.Seed + 7);
        var rings = new List<Vector3>();
        while (vents.Count < P.Vents)
        {
            var d = M.Dir(Math.Asin(rng.NextDouble() * 2 - 1) / M.Deg, rng.NextDouble() * 360 - 180);
            double th = M.Angle(d, sun) / M.Deg;
            if (th > 100 && rng.NextDouble() < 0.8) continue;
            double r = P.VentMinR + (P.VentMaxR - P.VentMinR) * Math.Pow(rng.NextDouble(), 3);
            int ring = 0;
            if (th < 95 && th > 25 && rings.Count < P.VentRings && rng.NextDouble() < 0.2 && rings.All(o => M.Angle(o, d) * P.Radius > 45_000))
            {
                ring = rings.Count % 4 == 3 ? 2 : 1;
                rings.Add(d);
            }
            vents.Add((d, r, ring));
        }
    }

    // Расстояние до моря с поправкой на его размер, вытянутость и изгиб берега: сравнивается с seaR.
    // 2026-12-28: все моря были круглыми и почти одного размера.
    double SeaDist(Vector3 v, int s)
    {
        if (Vector3.Dot(v, seaDir[s]) < 0.7f) return 1e9;
        double size = 0.45 + 1.2 * Math.Pow(Noise.Hash(s, 1, 2, 99), 1.6), elong = 1 + 1.6 * Noise.Hash(s, 3, 4, 99),
               turn = Noise.Hash(s, 5, 6, 99) * Math.PI;
        var w = Vector3.Normalize(v + 0.09f * new Vector3((float)noise.Fbm(v.X + 71 + s, v.Y, v.Z, 3, 7),
            (float)noise.Fbm(v.X, v.Y + 71 + s, v.Z, 3, 7), (float)noise.Fbm(v.X, v.Y, v.Z + 71 + s, 3, 7)));
        var e1 = Vector3.Normalize(Vector3.Cross(new Vector3(0, 1, 0), seaDir[s]));
        var e2 = Vector3.Cross(seaDir[s], e1);
        var a1 = e1 * (float)Math.Cos(turn) + e2 * (float)Math.Sin(turn);
        var a2 = Vector3.Cross(seaDir[s], a1);
        double x = Vector3.Dot(w, a1), y = Vector3.Dot(w, a2);
        return Math.Sqrt(x * x / elong + y * y * elong) * P.Radius / size;
    }

    // Озёра под коркой: моря и озеро в кратере главного вулкана
    bool IsPool(int i, Biome b) => b == Biome.LavaSeas || (b == Biome.VolcanoCrater && Hgt[i] < P.LavaLakeLevel - 50);

    // Жар открытой лавы 0..1: берег под коркой, дальше озёра и жилы. У каждого моря своя доля открытого: одинаковые
    // моря читались как наклейки (2026-12-28).
    double PoolHeat(int i, Vector3 v, Biome b)
    {
        bool crater = b == Biome.VolcanoCrater;
        double open = 1;
        if (!crater)
        {
            int near = 0;
            for (int s = 1; s < seaDir.Length; s++)
                if (SeaDist(v, s) / seaR[s] < SeaDist(v, near) / seaR[near]) near = s;
            open = Noise.Hash(near, 7, 3, 55);
        }
        double depth = M.Clamp01(crater ? (P.LavaLakeLevel - Hgt[i]) / 300 : -Hgt[i] / 380);
        double lake = M.Smooth(-0.35, 0.6, noise.Fbm(v.X, v.Y + 31, v.Z, 3, 24) + 0.5 * (open - 0.45));
        double island = M.Smooth(-0.05, 0.22, noise.Fbm(v.X + 9, v.Y, v.Z + 9, 4, 55));
        double crackle = 1 - M.Smooth(0, 0.11, Math.Abs(noise.Fbm(v.X + 21, v.Y, v.Z, 3, 48)));
        double heat = Math.Max(lake * depth * depth * 0.92 * (1 - 0.6 * island), crackle * (0.5 + 0.3 * open));
        // Кратер мал: по общему рисунку он весь оказался бы под коркой, а это озеро должно светиться.
        if (crater) heat = Math.Max(heat, depth * 0.9 * (1 - 0.6 * island));
        return M.Clamp01(heat);
    }

    Vector3 PixelDir(int x, int y, out double lat, out double lon)
    {
        lon = (x + 0.5) / W * 360 - 180;
        lat = 90 - (y + 0.5) / H * 180;
        return M.Dir(lat, lon);
    }

    public void Compute()
    {
        int n = W * H;
        Hgt = new float[n]; riftW = new float[n]; riftTt = new float[n]; theta = new float[n];
        crack = new float[n]; oreIn = new float[n]; lava = new float[n]; biome = new Biome[n];
        nightW = new float[n];

        Parallel.For(0, H, y =>
        {
            for (int x = 0; x < W; x++)
            {
                var v = PixelDir(x, y, out _, out _);
                int i = y * W + x;
                Hgt[i] = (float)Height(v, out riftW[i], out riftTt[i], out theta[i], out oreIn[i]);
                crack[i] = (float)Crack(v);
                Hgt[i] = (float)NightRift(v, Hgt[i], out nightW[i]);
            }
        });

        // Биомы и маска лавы - после высот: нужны соседи для крутизны
        Parallel.For(0, H, y =>
        {
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                var v = PixelDir(x, y, out _, out _);
                double th = theta[i];
                double dm = th * M.Deg * P.Radius;
                double h = Hgt[i];
                Biome b;
                if (dm < P.CraterR * 0.95) b = Biome.VolcanoCrater;
                else if (dm < P.VolcanoBaseR) b = Biome.VolcanoSlopes;
                else if (riftW[i] > 0.35f) b = Biome.Rift;
                else if (oreIn[i] > 0.5f) b = Biome.OreCraters;
                else if (h < 0 && th < P.NightFrom) b = Biome.LavaSeas;
                else if (th < 75) b = Biome.HotPlain;
                else if (th < 105) b = h > 1400 ? Biome.MountainBelt : Biome.TwilightValleys;
                else if (th < P.NightFrom) b = Biome.TwilightValleys;
                else b = noise.Fbm(v.X + 7, v.Y, v.Z, 4, 5) > 0.12 ? Biome.FrozenLava : Biome.NightPlain;
                biome[i] = b;
                lava[i] = IsNightRift(i) ? 1 : (float)LavaAmount(i, b);
            }
        });
    }

    bool IsNightRift(int i) => nightW[i] > 0 && Hgt[i] < 0;

    // Малый разлом: дуга большого круга с извилинами, к концам сужается и мелеет.
    double NightRift(Vector3 v, double h, out float floorW)
    {
        floorW = 0;
        foreach (var (c, t, n, half, width) in nightRifts)
        {
            if (Vector3.Dot(v, c) < Math.Cos(half + 0.05)) continue;
            double along = Math.Atan2(Vector3.Dot(v, t), Vector3.Dot(v, c)) / half;
            if (Math.Abs(along) >= 1) continue;
            double cross = Math.Asin(Math.Clamp(Vector3.Dot(v, n), -1f, 1f)) * P.Radius
                           + 1800 * noise.Fbm(v.X + 41, v.Y, v.Z, 3, 22) + 500 * noise.Fbm(v.X, v.Y + 41, v.Z, 2, 90);
            double taper = Math.Sqrt(1 - along * along);
            double hw = width / 2 * taper;
            double w = (1 - M.Smooth(hw, hw + P.NightRiftWall * taper, Math.Abs(cross))) * M.Smooth(0, 0.35, taper);
            if (w <= 0) continue;
            h = M.Lerp(h, Math.Min(h, P.NightRiftFloor), w);
            floorW = Math.Max(floorW, (float)w);
        }
        return h;
    }

    // Высота в точке и вспомогательные поля
    double Height(Vector3 v, out float rw, out float rtt, out float thetaDeg, out float oreMask)
    {
        double th = M.Angle(v, sun);
        double thDeg = th / M.Deg;
        thetaDeg = (float)thDeg;
        double dm = th * P.Radius;

        // Основа: равнина дня, равнина ночи, между ними горный пояс
        double h = M.Lerp(P.DayPlain, P.NightPlain, M.Smooth(70, 110, thDeg));
        double bell = M.Bell(thDeg, P.BeltCenter, P.BeltHalfWidth);
        // 2026-12-15: ridged-шум на частоте 5 давал сетку гребней, похожую на паутину; теперь частота ниже, координаты изогнуты
        // шумом, гребни идут широкими хребтами
        double wx = v.X + 0.35 * noise.Fbm(v.X + 11, v.Y, v.Z, 3, 2.5), wy = v.Y + 0.35 * noise.Fbm(v.X, v.Y + 11, v.Z, 3, 2.5), wz = v.Z + 0.35 * noise.Fbm(v.X, v.Y, v.Z + 11, 3, 2.5);
        double ridge = noise.Ridged(wx, wy, wz, 4, 2.4);
        // Ровные плато в поясе (2026-12-15, просьба автора: в горах нужны ровные места, под базу и посадку):
        // там, где низкочастотный шум выше порога, гребни и холмы гасятся и высота выравнивается.
        double pm = M.Smooth(0.52, 0.60, noise.Fbm(v.X + 77, v.Y, v.Z, 3, 3.5) * 0.5 + 0.5);
        double beltH = M.Lerp(2200 * (0.12 + 0.88 * Math.Pow(ridge, 1.4)), 2000 * 0.75, pm);
        h += bell * beltH;
        double hills = noise.Fbm(v.X, v.Y, v.Z, 6, 6);
        h += hills * (150 + 350 * bell) * (1 - 0.92 * pm * Math.Min(1, bell * 2)) + noise.Fbm(v.X + 3, v.Y + 3, v.Z + 3, 4, 40) * 40 * (1 - 0.8 * pm);

        h += Craters(v, thDeg);

        // Лавовые моря: чаши с неровным берегом
        for (int s = 0; s < seaDir.Length; s++)
        {
            double ds = SeaDist(v, s);
            if (ds > seaR[s] * 1.9) continue;
            // Заливы и мысы трёх масштабов (2026-12-16): с одним крупным шумом моря с высоты были одинаковыми кругами.
            double r = seaR[s] * (1 + 0.34 * noise.Fbm(v.X + s * 11, v.Y, v.Z, 4, 9) + 0.30 * noise.Fbm(v.X, v.Y + s * 7, v.Z, 4, 28)
                                  + 0.14 * noise.Fbm(v.X, v.Y, v.Z + s * 5, 3, 80));
            double w = 1 - M.Smooth(0.82, 0.97, ds / r); // крутой берег: полоса у нуля узкая
            // Островки, ближе к берегу чаще.
            if (w > 0) w *= 1 - M.Smooth(0.30, 0.42, noise.Fbm(v.X + 61, v.Y, v.Z, 4, 42)) * M.Smooth(0.25, 0.55, ds / r);
            if (w > 0)
            {
                double bottom = P.SeaFloor + 120 * noise.Fbm(v.X, v.Y + 5, v.Z, 3, 20);
                h = M.Lerp(h, Math.Min(h, bottom), w);
            }
        }

        // Вулкан: конус с кратером и озером
        if (dm < P.VolcanoBaseR)
        {
            double vol;
            if (dm < P.CraterR)
            {
                double t = dm / P.CraterR;
                vol = P.VolcanoHeight - P.CraterDepth * (1 - M.Smooth(0.55, 1.0, t));
            }
            else
            {
                double t = (dm - P.CraterR) / (P.VolcanoBaseR - P.CraterR);
                double cone = Math.Pow(1 - t, 1.6);
                vol = h + (P.VolcanoHeight - h) * cone;
                vol += 250 * cone * (noise.Ridged(v.X, v.Y, v.Z, 4, 14) - 0.5);
            }
            h = Math.Max(h, vol);
        }

        // Разлом
        double along = Math.Atan2(Vector3.Dot(v, riftT), Vector3.Dot(v, riftC));
        double cross = Math.Asin(Math.Clamp(Vector3.Dot(v, riftN), -1f, 1f));
        double d;
        double bend = P.RiftMeanderM * (0.65 * Math.Sin(along * 9 + 1.3) + 0.5 * noise.Fbm(v.X + 31, v.Y, v.Z, 3, 4));
        if (Math.Abs(along) <= riftHalfAngle) d = Math.Abs(cross * P.Radius - bend);
        else
        {
            var e1 = riftC * (float)Math.Cos(riftHalfAngle) + riftT * (float)Math.Sin(riftHalfAngle);
            var e2 = riftC * (float)Math.Cos(riftHalfAngle) - riftT * (float)Math.Sin(riftHalfAngle);
            d = Math.Min(M.Angle(v, e1), M.Angle(v, e2)) * P.Radius;
        }
        // Ось разлома слегка извивается, иначе он выглядит линейкой
        d += 1500 * noise.Fbm(v.X + 20, v.Y, v.Z, 3, 25);
        double tt = M.Clamp01((along + riftHalfAngle) / (2 * riftHalfAngle));
        double half = P.RiftWidthM / 2 * (0.7 + 0.6 * noise.Value(v.X * 14 + 5, v.Y * 14, v.Z * 14));
        double rwv = 1 - M.Smooth(half * 0.8, half * 2.0, Math.Abs(d));
        if (rwv > 0)
        {
            double floor = M.Lerp(P.RiftFloorDay, P.RiftFloorNight, M.Smooth(0.05, 0.55, tt))
                           + 40 * noise.Fbm(v.X, v.Y, v.Z + 9, 3, 30);
            h = M.Lerp(h, Math.Min(h, floor), rwv);
        }
        rw = (float)rwv;
        rtt = (float)tt;

        // Рудные кратеры: чаша и невысокий вал
        double om = 0;
        foreach (var (dir, r) in ore)
        {
            double dc = M.Angle(v, dir) * P.Radius;
            if (dc > r * 1.5) continue;
            double t = dc / r;
            h -= 0.14 * r * Math.Max(0, 1 - t * t);
            h += 0.04 * r * M.Bell(t, 1.05, 0.25);
            if (t < 1) om = 1;
        }
        oreMask = (float)om;

        return Math.Clamp(h, P.MinHeight, P.MaxHeight);
    }

    // Ударные кратеры трёх размеров (2026-12-15, просьба автора: пейзаж выглядел странно, без привычных форм).
    // Ячейки сетки на сфере, в каждой не больше одного кратера; на дневной стороне их меньше: лава залила старые.
    double Craters(Vector3 v, double thDeg)
    {
        double density = CraterDensity(thDeg);
        double sum = 0;
        double[] cellM = { 44_000, 17_000, 7_000 };
        for (int sc = 0; sc < cellM.Length; sc++)
        {
            double k = P.Radius / cellM[sc];
            double px = v.X * k, py = v.Y * k, pz = v.Z * k;
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(py), cz = (int)Math.Floor(pz);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int x = cx + dx, y = cy + dy, z = cz + dz;
                        int s = P.Seed + 100 * sc;
                        if (Noise.Hash(x, y, z, s) > 0.55 * density) continue;
                        double ox = x + Noise.Hash(x, y, z, s + 1), oy = y + Noise.Hash(x, y, z, s + 2), oz = z + Noise.Hash(x, y, z, s + 3);
                        double rCells = 0.16 + 0.22 * Noise.Hash(x, y, z, s + 4);
                        double d = Math.Sqrt((px - ox) * (px - ox) + (py - oy) * (py - oy) + (pz - oz) * (pz - oz)) / rCells;
                        if (d > 1.6) continue;
                        double rM = rCells * cellM[sc];
                        double depth = Math.Min(0.10 * rM, 450); // дно выше нуля: ночные низины океан не заливает (§2)
                        sum -= depth * Math.Max(0, 1 - d * d);
                        sum += 0.30 * depth * M.Bell(d, 1.12, 0.35);
                    }
        }
        return sum;
    }

    // Ударные кратеры остались только ночью (2026-12-28): где идёт лава, старые кратеры она залила, и с кратерами пояс
    // выглядел как Муна.
    static double CraterDensity(double thDeg) => M.Smooth(P.CratersFrom, P.CratersFull, thDeg);

    // Трещины на лаве и корке: 0..1, тонкие жилы
    double Crack(Vector3 v)
    {
        // 2026-12-15: было две сетки жил на частотах 60 и 23 - получалась паутина по всей дневной стороне. Теперь одна
        // редкая сетка на частоте 7 с изгибом координат: крупные жилы, а не кружево.
        double wx = v.X + 0.25 * noise.Fbm(v.X + 5, v.Y, v.Z, 3, 3), wy = v.Y + 0.25 * noise.Fbm(v.X, v.Y + 5, v.Z, 3, 3), wz = v.Z + 0.25 * noise.Fbm(v.X, v.Y, v.Z + 5, 3, 3);
        double c = Math.Abs(noise.Value(wx * 7, wy * 7, wz * 7) * 2 - 1);
        // толщина жилы меняется вдоль неё (2026-12-15: была одинаковой, как карандашная линия)
        double wd = 0.04 + 0.10 * (noise.Fbm(v.X + 71, v.Y, v.Z, 3, 25) * 0.5 + 0.5);
        return 1 - M.Smooth(0.0, wd, c);
    }

    // Доля жидкой или раскалённой лавы в пикселе: основа для цвета и свечения
    double LavaAmount(int i, Biome b)
    {
        double h = Hgt[i];
        switch (b)
        {
            case Biome.LavaSeas: return 1;
            case Biome.VolcanoCrater: return h < P.LavaLakeLevel - 50 ? 1 : 0;
            case Biome.Rift: return h < 100 ? 1 : 0;
            default: return 0;
        }
    }

    // Доля раскалённой лавы в пикселе 0..1 без учёта жара: основа цвета и свечения. Моря и озеро в кратере рисует
    // PoolHeat; дно разломов у берега покрыто коркой, к середине светится сильнее, корка рвётся жилами двух масштабов.
    double Molten(int i, Vector3 v, Biome b)
    {
        if (lava[i] <= 0) return 0;
        if (!IsNightRift(i) && IsPool(i, b)) return PoolHeat(i, v, b);
        double h = Hgt[i];
        double depth = M.Clamp01(-h / (IsNightRift(i) ? 150 : 350));

        double f1 = noise.Fbm(v.X + 21, v.Y, v.Z, 3, 55);
        double f2 = noise.Fbm(v.X, v.Y + 21, v.Z, 2, 170);
        double vein = Math.Max(1 - M.Smooth(0, 0.18, Math.Abs(f1)), 0.65 * (1 - M.Smooth(0, 0.22, Math.Abs(f2))));
        double island = M.Smooth(0.55, 0.78, noise.Fbm(v.X, v.Y, v.Z + 33, 3, 38) * 0.5 + 0.5);
        double k = M.Lerp(0.10, 1.0, depth * depth * (3 - 2 * depth)) * (0.22 + 0.95 * vein);
        k *= 1 - 0.75 * island * (1 - 0.5 * depth);
        return M.Clamp01(k);
    }

    // Яркость от кратеров (множитель около 1): дно темнее, кромка светлее; у свежих кратеров светлый ореол и лучи.
    double CraterAlbedo(Vector3 v, double thDeg)
    {
        double density = CraterDensity(thDeg);
        double m = 1;
        double[] cellM = { 44_000, 17_000, 7_000 };
        for (int sc = 0; sc < cellM.Length; sc++)
        {
            double k = P.Radius / cellM[sc];
            double px = v.X * k, py = v.Y * k, pz = v.Z * k;
            int cx = (int)Math.Floor(px), cy = (int)Math.Floor(py), cz = (int)Math.Floor(pz);
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        int x = cx + dx, y = cy + dy, z = cz + dz;
                        int s = P.Seed + 100 * sc; // те же ячейки и зёрна, что в Craters(): альбедо совпадает с рельефом
                        if (Noise.Hash(x, y, z, s) > 0.55 * density) continue;
                        double ox = x + Noise.Hash(x, y, z, s + 1), oy = y + Noise.Hash(x, y, z, s + 2), oz = z + Noise.Hash(x, y, z, s + 3);
                        double rCells = 0.16 + 0.22 * Noise.Hash(x, y, z, s + 4);
                        double ex = px - ox, ey = py - oy, ez = pz - oz;
                        double dist = Math.Sqrt(ex * ex + ey * ey + ez * ez);
                        double d = dist / rCells;
                        if (d > 2.6) continue;
                        if (d < 1.0) m *= 1 - 0.20 * (1 - d * d);
                        m *= 1 + 0.24 * M.Bell(d, 1.05, 0.22);
                        if (Noise.Hash(x, y, z, s + 5) > 0.72)
                        {
                            double fade = M.Smooth(2.6, 1.1, d);
                            double a = Noise.Hash(x, y, z, s + 6) * 40;
                            double ray = Math.Pow(noise.Value(ex / dist * 3.2 + a, ey / dist * 3.2 + a, ez / dist * 3.2 + a), 2.2);
                            m *= 1 + fade * (0.16 + 0.55 * ray);
                        }
                    }
        }
        return Math.Clamp(m, 0.55, 1.9);
    }

    // Температура по расстоянию от подсолнечной точки: ближе - жарче и ярче
    static double Heat(double thetaDeg) => Math.Clamp(1.15 - thetaDeg / 110.0, 0.2, 1.0);

    // ---------------------------------------------------------------------------------------------

    public void WriteAll(string dir)
    {
        // Карта высот: 8 бит на диапазон MinHeight..MaxHeight
        var gray = new byte[W * H];
        for (int i = 0; i < gray.Length; i++)
            gray[i] = (byte)Math.Round((Hgt[i] - P.MinHeight) / (P.MaxHeight - P.MinHeight) * 255);
        Png.WriteGray(Path.Combine(dir, "heightmap.png"), W, H, gray);

        var color = new byte[W * H * 4];
        var normal = new byte[W * H * 4];
        var scColor = new byte[W * H * 4];  // для вида с орбиты (ScaledVersion/OnDemand): альфа - блеск, только у лавы
        var scNormal = new byte[W * H * 4]; // нормали в раскладке DXT5nm: x в альфе, y в зелёном (так их читает шейдер планеты)
        var bio = new byte[W * H * 4];
        double[] glow = new double[W * H];

        Parallel.For(0, H, y =>
        {
            double lat = 90 - (y + 0.5) / H * 180;
            double dx = 2 * Math.PI * P.Radius * Math.Max(Math.Cos(lat * M.Deg), 0.05) / W;
            double dy = Math.PI * P.Radius / H;
            for (int x = 0; x < W; x++)
            {
                int i = y * W + x;
                var v = PixelDir(x, y, out _, out _);

                // нормаль из высот; 2x усиление, чтобы рельеф читался на карте
                double hl = Hgt[y * W + (x + W - 1) % W], hr = Hgt[y * W + (x + 1) % W];
                double hu = Hgt[Math.Max(y - 1, 0) * W + x], hd = Hgt[Math.Min(y + 1, H - 1) * W + x];
                double nx = -(hr - hl) / (2 * dx) * 3, ny = (hu - hd) / (2 * dy) * 3, nz = 1;
                double len = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= len; ny /= len; nz /= len;

                var c = SurfaceColor(i, v, nz);
                color[i * 4] = c.R; color[i * 4 + 1] = c.G; color[i * 4 + 2] = c.B; color[i * 4 + 3] = 255;

                // Свечение: лава, умноженная на жар; у терминатора добавляется полоса по трещинам
                double th = theta[i];
                double band = M.Bell(th, 98, 11);
                double g = Molten(i, v, biome[i]) * (IsNightRift(i) ? 1 : Heat(th));
                g = Math.Max(g, band * crack[i] * 0.2 * (biome[i] == Biome.NightPlain || biome[i] == Biome.FrozenLava ? 0 : 1));
                glow[i] = g;
                normal[i * 4] = (byte)Math.Round((nx * 0.5 + 0.5) * 255);
                normal[i * 4 + 1] = (byte)Math.Round((ny * 0.5 + 0.5) * 255);
                normal[i * 4 + 2] = (byte)Math.Round((nz * 0.5 + 0.5) * 255);
                normal[i * 4 + 3] = (byte)Math.Round(M.Clamp01(g) * 255);
                scColor[i * 4] = c.R; scColor[i * 4 + 1] = c.G; scColor[i * 4 + 2] = c.B; scColor[i * 4 + 3] = 0; // 2026-12-15: альфа цвета - карта блеска; ровные дна морей с блеском 0..60 давали с орбиты однородные серые многоугольники
                byte nxb = (byte)Math.Round((nx * 0.5 + 0.5) * 255), nyb = (byte)Math.Round((ny * 0.5 + 0.5) * 255);
                scNormal[i * 4] = nyb; scNormal[i * 4 + 1] = nyb; scNormal[i * 4 + 2] = nyb; scNormal[i * 4 + 3] = nxb;

                var bc = BiomeColor[(int)biome[i]];
                bio[i * 4] = bc.R; bio[i * 4 + 1] = bc.G; bio[i * 4 + 2] = bc.B; bio[i * 4 + 3] = 255;
            }
        });

        Png.WriteRgba(Path.Combine(dir, "color.png"), W, H, color);
        Png.WriteRgba(Path.Combine(dir, "normal.png"), W, H, normal);
        Png.WriteRgba(Path.Combine(dir, "biomes.png"), W, H, bio);
        Png.WriteRgba(Path.Combine(dir, "scaled_color.png"), W, H, scColor);
        Png.WriteRgba(Path.Combine(dir, "scaled_normal.png"), W, H, scNormal);

        WritePreview(Path.Combine(dir, "preview.png"), color, normal);
        WriteGlowPreview(Path.Combine(dir, "glow.png"), glow);
        WriteHeat(Path.Combine(dir, "heat.png"));
        WriteCandidates(Path.Combine(dir, "ruins-candidates.csv"));
        PrintStats();
    }

    // Окраска (2026-12-28, вариант В, выбран автором по картинке): тёмный базальт с приглушённой серой, кольца выбросов
    // вокруг жерл, тёмные кальдеры, моря под коркой с открытыми озёрами и белёсый иней на холоде. Было: лимонные пятна
    // на чёрном и одинаковые оранжевые моря, рядом со снимком Ио они читались как наклейки.
    // Землю вблизи по этим цветам перерисовывает SurfaceLayer.shader: сера там узнаётся по тону.
    (byte R, byte G, byte B) SurfaceColor(int i, Vector3 v, double nz)
    {
        var bm = biome[i];
        double th = theta[i];
        double lat = Math.Asin(Math.Clamp(v.Y, -1f, 1f)) / M.Deg;
        double wx = v.X + 0.12 * noise.Fbm(v.X + 17, v.Y, v.Z, 4, 6), wy = v.Y + 0.12 * noise.Fbm(v.X, v.Y + 17, v.Z, 4, 6),
               wz = v.Z + 0.12 * noise.Fbm(v.X, v.Y, v.Z + 17, 4, 6);
        double a = noise.Fbm(wx + 210, wy, wz, 5, 2.6), c2 = noise.Fbm(wx, wy, wz + 210, 5, 9);
        double fine = noise.Fbm(v.X, v.Y + 90, v.Z, 4, 55);

        // Базальт и поля серы: бурый налёт, охра, жёлтый; отдельно рыжие пятна.
        double r = 34, g = 28, b = 24;
        Mix(ref r, ref g, ref b, 92, 62, 26, M.Smooth(-0.14, 0.14, a + 0.3 * fine));
        Mix(ref r, ref g, ref b, 160, 124, 34, M.Smooth(0.03, 0.24, a + 0.3 * fine));
        Mix(ref r, ref g, ref b, 198, 172, 66, M.Smooth(0.18, 0.36, a + 0.2 * fine));
        Mix(ref r, ref g, ref b, 112, 54, 30, M.Smooth(0.12, 0.32, c2 + 0.3 * fine) * 0.8);
        // К полюсам бурее
        Mix(ref r, ref g, ref b, 70, 42, 30, M.Smooth(40, 72, Math.Abs(lat) + 14 * c2) * 0.8);

        double dark = Vents(v, ref r, ref g, ref b);

        // Ночь: тёмная порода с пятнами застывшей лавы, переход плавный
        double night = M.Smooth(88, 122, th + 10 * c2);
        double frozen = M.Smooth(0.04, 0.22, noise.Fbm(v.X + 7, v.Y, v.Z, 4, 5));
        Mix(ref r, ref g, ref b, M.Lerp(56, 28, frozen), M.Lerp(55, 28, frozen), M.Lerp(62, 34, frozen), night);

        double grain = 1 + 0.10 * noise.Fbm(v.X + 3, v.Y, v.Z + 8, 3, 180) + 0.08 * fine;
        double k = grain * CraterAlbedo(v, th) * (0.65 + 0.35 * nz);
        r *= k; g *= k; b *= k;

        // Иней - одна шапка сернистого газа строго напротив Кербола: игровые широта 0, долгота 90 (на карте 180).
        // 2026-12-28: прежний лежал по всей ночи и у обеих границ (23 % планеты) при +127 градусах воздуха и читался
        // как серая половина планеты. Холод задан в Config/Igni.cfg. Самое холодное место игры - долгота 135, но автор
        // выбрал противоположную от Кербола точку: так нагляднее. Край рваный, радиус около 105 км.
        double off = M.Angle(v, M.Dir(0, 180)) * P.Radius;
        double edge = off * (1 + 0.30 * noise.Fbm(v.X + 90, v.Y, v.Z, 4, 9)) + 12_000 * noise.Fbm(v.X, v.Y + 90, v.Z, 4, 30);
        double cap = (1 - M.Smooth(88_000, 122_000, edge)) * M.Clamp01(0.85 + 0.45 * noise.Fbm(v.X, v.Y, v.Z + 90, 3, 110));
        Mix(ref r, ref g, ref b, 188 * k, 192 * k, 198 * k, 0.9 * cap * (dark > 0.5 ? 0.25 : 1));

        // Руда: рудные кратеры и середина разлома рыжеватые, их ищут по карте
        if (bm == Biome.OreCraters) Mix(ref r, ref g, ref b, 150 * grain, 104 * grain, 52 * grain, 0.6);
        // Сухая часть разлома тёмная по всей длине: под инеем и выбросами его было не видно.
        if (bm == Biome.Rift && Hgt[i] >= 100) Mix(ref r, ref g, ref b, riftTt[i] > 0.3 ? 92 : 66, riftTt[i] > 0.3 ? 50 : 36, 30, 0.75);

        if (bm == Biome.HotPlain) SeaHalo(v, ref r, ref g, ref b);

        // Край кратера и верх склонов тёмные, край пятна рваный. 2026-12-28: выбросы вокруг вулкана вышли вдвое светлее
        // прежней земли, вулкан стоит под самым Керболом, и озеро сверху терялось в общей засветке (замечено автором).
        // Дальше 40 км цвет прежний: там растут кристаллы.
        double rim = th * M.Deg * P.Radius * (1 + 0.3 * noise.Fbm(v.X + 61, v.Y, v.Z + 2, 4, 30));
        Mix(ref r, ref g, ref b, 30, 22, 18, 0.68 * (1 - M.Smooth(14_000, 40_000, rim)));

        double mk = Molten(i, v, bm);
        if (IsNightRift(i))
        {
            double t = M.Clamp01(mk * 0.95);
            Mix(ref r, ref g, ref b, 190 + 65 * t, 48 + 140 * t * t, 14, M.Smooth(0, 0.18, t));
        }
        else if (IsPool(i, bm))
        {
            // Под коркой почти чёрное. Шейдер лавы по яркости этой карты решает, где озеро открыто.
            // Озеро в кратере темнее морей: корка с огненными пятнами, а не сплошь оранжевое (2026-12-28).
            if (bm == Biome.VolcanoCrater) mk = M.Clamp01(mk * 1.25 - 0.4);
            Mix(ref r, ref g, ref b, 32, 20, 15, 0.97);
            Mix(ref r, ref g, ref b, 138, 34, 10, M.Smooth(0.02, 0.42, mk));
            Mix(ref r, ref g, ref b, 214, 78, 14, M.Smooth(0.35, 0.72, mk));
            Mix(ref r, ref g, ref b, 250, 148, 34, M.Smooth(0.68, 0.95, mk));
        }
        else if (bm == Biome.Rift && Hgt[i] < 100)
        {
            double vein = M.Smooth(0.78, 1.0, mk);
            Mix(ref r, ref g, ref b, 32, 20, 15, 0.97);
            Mix(ref r, ref g, ref b, 200, 66, 20, M.Smooth(0.25, 0.8, mk) * 0.7);
            Mix(ref r, ref g, ref b, 235, 100 + 60 * vein, 24, vein * 0.95);
        }
        return ((byte)Math.Clamp(r, 0, 255), (byte)Math.Clamp(g, 0, 255), (byte)Math.Clamp(b, 0, 255));
    }

    static void Mix(ref double r, ref double g, ref double b, double cr, double cg, double cb, double k)
    {
        k = M.Clamp01(k);
        r = M.Lerp(r, cr, k); g = M.Lerp(g, cg, k); b = M.Lerp(b, cb, k);
    }

    // Кальдеры и выбросы вокруг них. Возвращает, насколько точка внутри тёмного жерла: на нём инея нет.
    double Vents(Vector3 v, ref double r, ref double g, ref double b)
    {
        double dark = 0;
        foreach (var s in vents)
        {
            double reach = s.Ring == 3 ? 140_000 : s.Ring > 0 ? 34_000 : s.R * 2.2;
            if (Vector3.Dot(v, s.Dir) < Math.Cos(reach / P.Radius)) continue;
            double wob = 1 + 0.45 * noise.Fbm(v.X + 33, v.Y, v.Z, 3, 45) + 0.25 * noise.Fbm(v.X, v.Y + 33, v.Z, 2, 130);
            double side = M.Smooth(-0.35, 0.3, noise.Fbm(v.X + 87, v.Y, v.Z, 3, 7));
            if (s.Ring > 0)
            {
                // Кольца изогнуты шумом, иначе выходят мишени.
                var vw = Vector3.Normalize(v + 0.055f * new Vector3((float)noise.Fbm(v.X + 51, v.Y, v.Z, 4, 9),
                    (float)noise.Fbm(v.X, v.Y + 51, v.Z, 4, 9), (float)noise.Fbm(v.X, v.Y, v.Z + 51, 4, 9)));
                double dist = M.Angle(vw, s.Dir) * P.Radius;
                double power = 0.75 + 0.35 * Noise.Hash((int)s.R, s.Ring, 3, 11);
                if (s.Ring == 1)
                {
                    double q = dist * (0.85 + 0.15 * wob) / (17_000 + s.R * 1.6);
                    Mix(ref r, ref g, ref b, 240, 226, 150, M.Bell(q, 0.95, 0.24) * 0.95 * power * (0.55 + 0.45 * side));
                    Mix(ref r, ref g, ref b, 236, 232, 210, M.Smooth(0.85, 0.15, q) * 0.5 * power);
                    Mix(ref r, ref g, ref b, 128, 108, 50, M.Bell(q, 1.45, 0.25) * 0.55 * power);
                }
                else if (s.Ring == 2)
                {
                    double q = dist * (0.8 + 0.2 * wob) / 24_000;
                    Mix(ref r, ref g, ref b, 190, 70, 34, M.Bell(q, 1.0, 0.35) * 0.6 * side);
                    Mix(ref r, ref g, ref b, 230, 200, 110, M.Smooth(0.7, 0.2, q) * 0.5);
                }
                else
                {
                    // Главный вулкан: рваный выброс с лучами разной длины. Ровное светлое кольцо читалось мишенью.
                    var e1 = Vector3.Normalize(Vector3.Cross(new Vector3(0, 1, 0), s.Dir));
                    var e2 = Vector3.Cross(s.Dir, e1);
                    var t = Vector3.Normalize(v - s.Dir * Vector3.Dot(v, s.Dir));
                    double cx = Vector3.Dot(t, e1), cy = Vector3.Dot(t, e2);
                    double stretch = 1 + 0.55 * noise.Fbm(cx + 5, cy, 0.5, 3, 2.2) + 0.45 * noise.Fbm(cx, cy + 9, 0.5, 3, 6);
                    double q = dist * (0.85 + 0.15 * wob) / Math.Max(0.55, stretch) + 14_000 * noise.Fbm(v.X + 63, v.Y, v.Z, 4, 17);
                    double patchy = M.Smooth(-0.45, 0.25, noise.Fbm(v.X, v.Y + 63, v.Z, 4, 12));
                    Mix(ref r, ref g, ref b, 172, 46, 20, M.Bell(q, 58_000, 17_000) * 0.8 * (0.25 + 0.75 * side));
                    Mix(ref r, ref g, ref b, 214, 104, 24, M.Bell(q, 38_000, 15_000) * 0.75 * (0.35 + 0.65 * patchy));
                    Mix(ref r, ref g, ref b, 238, 174, 46, M.Bell(q, 23_000, 12_000) * 0.8 * (0.45 + 0.55 * patchy));
                    Mix(ref r, ref g, ref b, 92, 32, 16, M.Smooth(21_000, 9_000, q) * 0.6);
                }
            }
            double d = M.Angle(v, s.Dir) * P.Radius / (s.R * wob);
            dark = Math.Max(dark, M.Smooth(1.15, 0.8, d));
            Mix(ref r, ref g, ref b, 96, 78, 40, M.Bell(d, 1.25, 0.4) * 0.5);
        }
        Mix(ref r, ref g, ref b, 34, 26, 20, dark * 0.95);
        return dark;
    }

    // Налёт вокруг моря, чтобы берег не выглядел краем наклейки
    void SeaHalo(Vector3 v, ref double r, ref double g, ref double b)
    {
        for (int s = 0; s < seaDir.Length; s++)
        {
            double ds = SeaDist(v, s);
            if (ds > seaR[s] * 2.3) continue;
            double q = ds / seaR[s] * (1 + 0.35 * noise.Fbm(v.X + s, v.Y, v.Z, 4, 14));
            double side = M.Smooth(-0.4, 0.3, noise.Fbm(v.X, v.Y + s, v.Z, 3, 9));
            bool red = s % 3 == 0;
            Mix(ref r, ref g, ref b, 74, 50, 28, M.Smooth(1.5, 0.9, q) * 0.65);
            Mix(ref r, ref g, ref b, red ? 176 : 232, red ? 82 : 212, red ? 36 : 132, M.Bell(q, 1.6, 0.35) * 0.5 * side);
        }
    }

    // Четыре вида шара (ортографическая проекция) с освещением по карте нормалей: смотреть форму
    void WritePreview(string path, byte[] color, byte[] normal)
    {
        const int S = 640;
        double[] views = { 0, 90, 180, -90 };
        var img = new byte[S * 4 * S * 4];
        for (int k = 0; k < 4; k++)
        {
            double lon0 = views[k];
            var viewDir = M.Dir(0, lon0);
            var right = M.East(lon0);
            var up = new Vector3(0, 1, 0);
            var light = Vector3.Normalize(viewDir * 0.75f + up * 0.35f - right * 0.35f);
            for (int py = 0; py < S; py++)
                for (int px = 0; px < S; px++)
                {
                    double u = (px + 0.5) / S * 2 - 1, w = 1 - (py + 0.5) / S * 2;
                    double rr = u * u + w * w;
                    int o = (py * S * 4 + k * S + px) * 4;
                    if (rr > 1) { img[o] = 8; img[o + 1] = 8; img[o + 2] = 12; img[o + 3] = 255; continue; }
                    double z = Math.Sqrt(1 - rr);
                    var p = right * (float)u + up * (float)w + viewDir * (float)z;
                    double lat = Math.Asin(Math.Clamp(p.Y, -1f, 1f)) / M.Deg;
                    double lon = Math.Atan2(p.Z, p.X) / M.Deg;
                    int sx = Math.Clamp((int)((lon + 180) / 360 * W), 0, W - 1);
                    int sy = Math.Clamp((int)((90 - lat) / 180 * H), 0, H - 1);
                    int si = (sy * W + sx) * 4;
                    double nx = normal[si] / 255.0 * 2 - 1, ny = normal[si + 1] / 255.0 * 2 - 1, nz = normal[si + 2] / 255.0 * 2 - 1;
                    var e = M.East(lon); var no = M.North(lat, lon);
                    var nw = Vector3.Normalize(e * (float)nx + no * (float)ny + p * (float)nz);
                    double lam = Math.Clamp(Vector3.Dot(nw, light), 0f, 1f);
                    double gl = normal[si + 3] / 255.0;
                    double lit = 0.12 + 0.95 * lam;
                    double R = color[si] * lit, G = color[si + 1] * lit, B = color[si + 2] * lit;
                    // свечение поверх тени
                    R += 255 * gl * 0.55; G += 140 * gl * 0.55; B += 20 * gl * 0.55;
                    img[o] = (byte)Math.Min(255, R); img[o + 1] = (byte)Math.Min(255, G); img[o + 2] = (byte)Math.Min(255, B); img[o + 3] = 255;
                }
        }
        // img собран как S строк по 4*S пикселей
        Png.WriteRgba(path, S * 4, S, img);
    }

    // Карта жара для HazardousBody (множитель к ambientTemp): лава и озеро вулкана - 1, равнина дня - по углу от
    // подсолнечной точки до 0,3, у границы и ночью - почти ноль. Кербал на горном поясе не горит, как в §2.
    void WriteHeat(string path)
    {
        var g = new byte[W * H];
        for (int i = 0; i < g.Length; i++)
        {
            double t = theta[i];
            double plain = 0.3 * M.Smooth(100, 40, t);
            double hot = lava[i] > 0.5f ? 1.0 : 0;
            double v = Math.Max(plain, hot);
            if (biome[i] == Biome.VolcanoSlopes) v = Math.Max(v, 0.5);
            g[i] = (byte)Math.Round(M.Clamp01(v) * 255);
        }
        Png.WriteGray(path, W, H, g);
    }

    // Развёртка маски свечения для проверки глазами (серая)
    void WriteGlowPreview(string path, double[] glow)
    {
        var g = new byte[W * H];
        for (int i = 0; i < g.Length; i++) g[i] = (byte)Math.Round(M.Clamp01(glow[i]) * 255);
        Png.WriteGray(path, W, H, g);
    }

    // Точки для развалин: сумеречные долины, ровно и не у воды и разлома, §10
    void WriteCandidates(string path)
    {
        var pts = new List<(double lat, double lon, double h, double th, double slope)>();
        int step = Math.Max(2, W / 512);
        for (int y = step; y < H - step; y += step)
        {
            double lat = 90 - (y + 0.5) / H * 180;
            if (Math.Abs(lat) > 60) continue;
            double dx = 2 * Math.PI * P.Radius * Math.Cos(lat * M.Deg) / W;
            double dy = Math.PI * P.Radius / H;
            for (int x = 0; x < W; x += step)
            {
                int i = y * W + x;
                if (biome[i] != Biome.TwilightValleys) continue;
                if (theta[i] < 80 || theta[i] > 108) continue;
                if (Hgt[i] < 100) continue;
                // 12 км вокруг: ни разлома, ни моря, ни кратера
                bool clear = true;
                int rx = (int)(12000 / dx), ry = (int)(12000 / dy);
                for (int sy = -ry; sy <= ry && clear; sy += Math.Max(1, ry / 3))
                    for (int sx = -rx; sx <= rx; sx += Math.Max(1, rx / 3))
                    {
                        int j = Math.Clamp(y + sy, 0, H - 1) * W + (x + sx + W) % W;
                        if (riftW[j] > 0.05f || Hgt[j] < 50 || biome[j] == Biome.OreCraters) { clear = false; break; }
                    }
                if (!clear) continue;
                double gx = (Hgt[y * W + (x + 1) % W] - Hgt[y * W + (x + W - 1) % W]) / (2 * dx);
                double gy = (Hgt[(y - 1) * W + x] - Hgt[(y + 1) * W + x]) / (2 * dy);
                double slope = Math.Sqrt(gx * gx + gy * gy);
                if (slope > 0.06) continue;
                lat = 90 - (y + 0.5) / H * 180;
                if (!FlatForShip(lat, (x + 0.5) / W * 360 - 180)) continue;
                pts.Add((lat, (x + 0.5) / W * 360 - 180, Hgt[i], theta[i], slope));
            }
        }
        var rng = new Random(P.Seed + 1);
        var pick = pts.OrderBy(_ => rng.Next()).Take(200).ToList();
        var sb = new StringBuilder("lat,lon,height_m,theta_deg,slope\n");
        foreach (var p in pick)
            sb.Append(string.Join(",", p.lat.ToString("F3"), p.lon.ToString("F3"), p.h.ToString("F0"), p.th.ToString("F1"), p.slope.ToString("F3"))).Append('\n');
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        Console.WriteLine($"Кандидатов для развалин: найдено {pts.Count}, записано {pick.Count}");
    }

    // Высота, какой её увидит игра: 8 бит карты высот и плавный переход между точками карты.
    double GameHeight(double lat, double lon)
    {
        double x = (lon + 180) / 360 * W - 0.5, y = (90 - lat) / 180 * H - 0.5;
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        double fx = x - x0, fy = y - y0, step = (P.MaxHeight - P.MinHeight) / 255;
        double At(int px, int py)
        {
            double h = Hgt[Math.Clamp(py, 0, H - 1) * W + (px % W + W) % W];
            return P.MinHeight + Math.Round((h - P.MinHeight) / step) * step;
        }
        return M.Lerp(M.Lerp(At(x0, y0), At(x0 + 1, y0), fx), M.Lerp(At(x0, y0 + 1), At(x0 + 1, y0 + 1), fx), fy);
    }

    // Ровно ли под пятном звездолёта: тот же счёт, что RuinsShip.FitPlane в KerbRelic, - плоскость, ближайшая к земле,
    // по курсам через 15 градусов. 2026-12-28: список отбирался по наклону между соседними точками карты, и в каждом
    // седьмом месте корабль лёг бы криво или повис краем.
    bool FlatForShip(double lat, double lon)
    {
        const int along = 13, across = 5;
        double perMeter = 180 / Math.PI / P.Radius, cos = Math.Cos(lat * M.Deg), best = double.MaxValue, tilt = 0;
        var heights = new double[along, across];
        for (int heading = 0; heading < 360; heading += 15)
        {
            double n = Math.Cos(heading * M.Deg), e = Math.Sin(heading * M.Deg);
            double sum = 0, am = 0, aq = 0, cm = 0, cq = 0;
            for (int i = 0; i < along; i++)
                for (int k = 0; k < across; k++)
                {
                    double d = P.ShipHalfLength * (2.0 * i / (along - 1) - 1), s = P.ShipHalfWidth * (2.0 * k / (across - 1) - 1);
                    double h = GameHeight(lat + (d * n - s * e) * perMeter, lon + (d * e + s * n) * perMeter / cos);
                    heights[i, k] = h;
                    sum += h; am += h * d; aq += d * d; cm += h * s; cq += s * s;
                }
            double a = sum / (along * across), b = am / aq, c = cm / cq, worst = 0;
            for (int i = 0; i < along; i++)
                for (int k = 0; k < across; k++)
                {
                    double d = P.ShipHalfLength * (2.0 * i / (along - 1) - 1), s = P.ShipHalfWidth * (2.0 * k / (across - 1) - 1);
                    worst = Math.Max(worst, Math.Abs(heights[i, k] - a - b * d - c * s));
                }
            if (worst < best) { best = worst; tilt = Math.Atan(Math.Sqrt(b * b + c * c)) / M.Deg; }
        }
        return best <= P.RuinsMaxGap && tilt <= P.RuinsMaxSlope;
    }

    void PrintStats()
    {
        double mx = float.MinValue, mn = float.MaxValue; long below = 0, belowDay = 0, day = 0;
        var counts = new long[11];
        for (int i = 0; i < Hgt.Length; i++)
        {
            mx = Math.Max(mx, Hgt[i]); mn = Math.Min(mn, Hgt[i]);
            if (Hgt[i] < 0) below++;
            if (theta[i] < 90) { day++; if (Hgt[i] < 0) belowDay++; }
            counts[(int)biome[i]]++;
        }
        Console.WriteLine($"Высота: {mn:F0} .. {mx:F0} м; уровень океана на карте высот = {(0 - P.MinHeight) / (P.MaxHeight - P.MinHeight) * 255:F1} из 255");
        Console.WriteLine($"Шаг карты высот: {(P.MaxHeight - P.MinHeight) / 255:F1} м на ступень");
        Console.WriteLine($"Ниже океана: {100.0 * below / Hgt.Length:F1} % планеты, {100.0 * belowDay / day:F1} % дневного полушария");
        foreach (Biome b in Enum.GetValues(typeof(Biome)))
            Console.WriteLine($"  {b,-18} {100.0 * counts[(int)b] / Hgt.Length,5:F1} %");
    }
}

// Значки окна Игни (2026-12-23): кнопка на панели игры (38 x 38, как у стоковых) и шестерёнка настроек в заголовке.
// Шестерёнка картинкой, а не буквой: знака «⚙» в шрифте игры может не оказаться, вышел бы пустой квадрат.
static class WindowIcons
{
    const int Sub = 6;

    public static void Write(string dir, string preview)
    {
        Directory.CreateDirectory(Path.GetFullPath(dir));
        var planet = Render(38, Planet);
        Save(dir, "toolbar", 38, planet);
        Save(dir, "gear", 32, Render(32, Gear));
        if (preview == null) return;
        // Предпросмотр: кнопка в восемь раз крупнее на сером фоне панели игры.
        const int k = 8;
        var sheet = new byte[38 * k * 38 * k * 4];
        for (int y = 0; y < 38 * k; y++)
            for (int x = 0; x < 38 * k; x++)
            {
                int from = (y / k * 38 + x / k) * 4, to = (y * 38 * k + x) * 4;
                double a = planet[from + 3] / 255.0;
                for (int c = 0; c < 3; c++) sheet[to + c] = (byte)(0x40 + (planet[from + c] - 0x40) * a);
                sheet[to + 3] = 255;
            }
        Png.WriteRgba(preview, 38 * k, 38 * k, sheet);
    }

    static void Save(string dir, string name, int size, byte[] rgba)
    {
        string path = Path.Combine(dir, name + ".png");
        Png.WriteRgba(path, size, size, rgba);
        Console.WriteLine($"Значок окна: {path}");
    }

    // Слева день с лавовым морем и вулканом, справа ночь: так Игни и стоит к Керболу.
    static (double R, double G, double B, double A) Planet(double px, double py)
    {
        double x = (px - 19) / 15.5, y = (py - 19) / 15.5, r = Math.Sqrt(x * x + y * y);
        // Тонкое жёлтое кольцо атмосферы с дневной стороны.
        if (r > 1) return r < 1.12 ? (1, 0.75, 0.25, Math.Clamp(0.55 - x * 0.55, 0, 1)) : (0, 0, 0, 0);
        double day = Math.Clamp((0.25 - x) / 0.5, 0, 1);
        double turn = Math.Atan2(y - 0.05, x + 0.35), sea = 0.57 + 0.12 * Math.Sin(3 * turn + 1) + 0.11 * Math.Sin(5 * turn + 2.2) + 0.09 * Math.Sin(8 * turn + 0.5);
        double d = Math.Sqrt((x + 0.35) * (x + 0.35) + (y - 0.05) * (y - 0.05));
        if (d < 0.08) return (1, 0.95, 0.6, 1);
        if (d < 0.19) return (0.32, 0.13, 0.08, 1);
        // Острова базальта: без них море со светлым кратером походило на яичницу (замечено 2026-12-23).
        if (d < sea && (Island(x, y, -0.62, 0.30, 0.13, 0.06, 0.7) || Island(x, y, -0.12, -0.30, 0.15, 0.055, -0.5))) return (0.30, 0.14, 0.09, 1);
        if (d < sea) return (1, 0.42 - 0.18 * d / sea, 0.05, 1);
        // Трещина уходит на ночную сторону и светится там.
        if (Math.Abs(y - 0.30 * Math.Sin(3.2 * x) + 0.12) < 0.055 && x > 0.1 && x < 0.8) return (0.95, 0.35, 0.05, 1);
        return (0.13 + 0.37 * day, 0.14 + 0.16 * day, 0.19 - 0.05 * day, 1);
    }

    // Вытянутый остров: середина, полуоси и наклон.
    static bool Island(double x, double y, double cx, double cy, double a, double b, double tilt)
    {
        double u = (x - cx) * Math.Cos(tilt) + (y - cy) * Math.Sin(tilt), v = -(x - cx) * Math.Sin(tilt) + (y - cy) * Math.Cos(tilt);
        return u * u / (a * a) + v * v / (b * b) < 1;
    }

    static (double R, double G, double B, double A) Gear(double px, double py)
    {
        double x = px - 16, y = py - 16, r = Math.Sqrt(x * x + y * y);
        double step = Math.PI / 4, axis = Math.Round(Math.Atan2(y, x) / step) * step;
        double along = x * Math.Cos(axis) + y * Math.Sin(axis), across = -x * Math.Sin(axis) + y * Math.Cos(axis);
        bool inside = r > 4.3 && (r < 10 || along < 15 && Math.Abs(across) < 2.7);
        return (0.95, 0.95, 0.95, inside ? 1 : 0);
    }

    static byte[] Render(int size, Func<double, double, (double R, double G, double B, double A)> shape)
    {
        var rgba = new byte[size * size * 4];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                double r = 0, g = 0, b = 0, a = 0;
                for (int j = 0; j < Sub; j++)
                    for (int i = 0; i < Sub; i++)
                    {
                        var c = shape(x + (i + 0.5) / Sub, y + (j + 0.5) / Sub);
                        r += c.R * c.A; g += c.G * c.A; b += c.B * c.A; a += c.A;
                    }
                if (a <= 0) continue;
                int at = (y * size + x) * 4;
                rgba[at] = (byte)Math.Round(255 * r / a);
                rgba[at + 1] = (byte)Math.Round(255 * g / a);
                rgba[at + 2] = (byte)Math.Round(255 * b / a);
                rgba[at + 3] = (byte)Math.Round(255 * a / (Sub * Sub));
            }
        return rgba;
    }
}

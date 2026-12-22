// Значок метки развалин на карте: знак вопроса. 2026-12-22: стояла стоковая тарелка, а объект ещё не опознан, и
// готового вопроса среди значков игры нет. Устроен как стоковые Squad/Contracts/Icons: 32 x 32, белый цвет, форма в
// прозрачности; цветом значок красит сама игра по seed метки (RuinsMarker).
static class MarkerIcon
{
    const int Size = 32, Sub = 8;
    const double Stroke = 2.6, DotRadius = 3.1;

    public static void Write(string path)
    {
        // Ломаная крючка: дуга сверху (слева направо и вниз до 45 градусов), сход к середине и короткая ножка.
        var line = new List<(double x, double y)>();
        for (int a = 180; a <= 405; a += 5)
            line.Add((16 + 7 * Math.Cos(a * Math.PI / 180), 10 + 7 * Math.Sin(a * Math.PI / 180)));
        line.Add((16, 19));
        line.Add((16, 21));

        var rgba = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                int hits = 0;
                for (int i = 0; i < Sub * Sub; i++)
                {
                    double px = x + (i % Sub + 0.5) / Sub, py = y + (i / Sub + 0.5) / Sub;
                    bool inside = Math.Sqrt((px - 16) * (px - 16) + (py - 28) * (py - 28)) <= DotRadius;
                    for (int s = 0; !inside && s + 1 < line.Count; s++)
                        inside = Distance(px, py, line[s], line[s + 1]) <= Stroke;
                    if (inside) hits++;
                }
                int o = (y * Size + x) * 4;
                rgba[o] = rgba[o + 1] = rgba[o + 2] = 255;
                rgba[o + 3] = (byte)(hits * 255 / (Sub * Sub));
            }
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
        Png.WriteRgba(path, Size, Size, rgba);
        Console.WriteLine($"Значок метки: {path}");
    }

    static double Distance(double px, double py, (double x, double y) a, (double x, double y) b)
    {
        double dx = b.x - a.x, dy = b.y - a.y, len = dx * dx + dy * dy;
        double t = len > 0 ? Math.Clamp(((px - a.x) * dx + (py - a.y) * dy) / len, 0, 1) : 0;
        double ex = px - a.x - t * dx, ey = py - a.y - t * dy;
        return Math.Sqrt(ex * ex + ey * ey);
    }
}

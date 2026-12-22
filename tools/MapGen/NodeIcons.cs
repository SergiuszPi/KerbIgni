// Значки узлов звездолёта в дереве технологий (выбраны автором 2026-12-22: корабль на чертеже, атом с тягой,
// магнитная ловушка; у конвертера, с того же дня, три кольца вокруг камеры, как на модели). Были стоковые значки науки, ядерных двигателей и топливной системы: узлы не отличались от обычных.
// 64 x 64, белый цвет, форма в прозрачности, как у стоковых. Игра берёт файл по пути, когда в имени значка есть «/».
static class NodeIcons
{
    const int Size = 64, Sub = 6;

    // Фигура: точка внутри или нет, и насколько она непрозрачна.
    record Shape(Func<double, double, bool> Inside, double Alpha = 1);

    public static void Write(string dir, string preview)
    {
        var icons = new (string Name, Shape[] Shapes)[] { ("nodeBlueprints", Blueprints()), ("nodeDrive", Drive()), ("nodeFuel", Fuel()),
            ("nodeConverter", Converter()) };
        Directory.CreateDirectory(Path.GetFullPath(dir));
        var sheet = new byte[Size * icons.Length * Size * 4];
        for (int n = 0; n < icons.Length; n++)
        {
            var rgba = Render(icons[n].Shapes);
            string path = Path.Combine(dir, icons[n].Name + ".png");
            Png.WriteRgba(path, Size, Size, rgba);
            Console.WriteLine($"Значок узла: {path}");
            // Предпросмотр на сером фоне узла: белое на прозрачном глазами не проверить.
            for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    int from = (y * Size + x) * 4, to = (y * Size * icons.Length + n * Size + x) * 4;
                    double a = rgba[from + 3] / 255.0;
                    sheet[to] = (byte)(0x5b + (255 - 0x5b) * a);
                    sheet[to + 1] = (byte)(0x60 + (255 - 0x60) * a);
                    sheet[to + 2] = (byte)(0x68 + (255 - 0x68) * a);
                    sheet[to + 3] = 255;
                }
        }
        if (preview != null) Png.WriteRgba(preview, Size * icons.Length, Size, sheet);
    }

    static Shape[] Blueprints()
    {
        var shapes = new List<Shape>();
        // Сетка чертежа - бледнее корабля.
        foreach (int at in new[] { 22, 42 })
        {
            shapes.Add(new Shape(Line(1, (4, at), (60, at)).Inside, 0.55));
            shapes.Add(new Shape(Line(1, (at, 4), (at, 60)).Inside, 0.55));
        }
        shapes.Add(Line(3, (4, 4), (60, 4), (60, 60), (4, 60), (4, 4)));
        var ship = new List<(double, double)>();
        ship.AddRange(Curve((32, 10), (40, 18), (40, 30), (40, 40)));
        ship.AddRange(new (double, double)[] { (48, 52), (36, 48), (28, 48), (16, 52) });
        ship.AddRange(Curve((24, 40), (24, 30), (24, 18), (32, 10)));
        shapes.Add(Fill(ship.ToArray()));
        return shapes.ToArray();
    }

    static Shape[] Drive() => new[]
    {
        Line(3, Ellipse(32, 24, 24, 9, 30)), Line(3, Ellipse(32, 24, 24, 9, -30)), Dot(32, 24, 4.5),
        Line(3, (22, 46), (18, 60)), Line(3, (32, 46), (32, 62)), Line(3, (42, 46), (46, 60))
    };

    static Shape[] Fuel() => new[]
    {
        Fill((14, 6), (50, 6), (50, 14), (14, 14)), Fill((14, 50), (50, 50), (50, 58), (14, 58)), Dot(32, 32, 6),
        Line(2.5, Curve((18, 14), (6, 26), (6, 38), (18, 50))), Line(2.5, Curve((46, 14), (58, 26), (58, 38), (46, 50))),
        Line(2.5, Curve((24, 14), (18, 26), (18, 38), (24, 50))), Line(2.5, Curve((40, 14), (46, 26), (46, 38), (40, 50)))
    };

    static Shape[] Converter() => new[]
    {
        Line(3, Ellipse(32, 14, 24, 7, 0)), Line(3, Ellipse(32, 32, 24, 7, 0)), Line(3, Ellipse(32, 50, 24, 7, 0)),
        Dot(32, 32, 10), Line(3, (32, 2), (32, 62))
    };

    static byte[] Render(Shape[] shapes)
    {
        var rgba = new byte[Size * Size * 4];
        for (int y = 0; y < Size; y++)
            for (int x = 0; x < Size; x++)
            {
                double sum = 0;
                for (int i = 0; i < Sub * Sub; i++)
                {
                    double px = x + (i % Sub + 0.5) / Sub, py = y + (i / Sub + 0.5) / Sub, alpha = 0;
                    foreach (var shape in shapes)
                        if (shape.Alpha > alpha && shape.Inside(px, py)) alpha = shape.Alpha;
                    sum += alpha;
                }
                int o = (y * Size + x) * 4;
                rgba[o] = rgba[o + 1] = rgba[o + 2] = 255;
                rgba[o + 3] = (byte)Math.Round(sum * 255 / (Sub * Sub));
            }
        return rgba;
    }

    static Shape Dot(double cx, double cy, double r) =>
        new((x, y) => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r);

    static Shape Line(double width, params (double x, double y)[] points) => new((px, py) =>
    {
        for (int i = 0; i + 1 < points.Length; i++)
        {
            var (ax, ay) = points[i];
            double dx = points[i + 1].x - ax, dy = points[i + 1].y - ay, len = dx * dx + dy * dy;
            double t = len > 0 ? Math.Clamp(((px - ax) * dx + (py - ay) * dy) / len, 0, 1) : 0;
            double ex = px - ax - t * dx, ey = py - ay - t * dy;
            if (ex * ex + ey * ey <= width * width / 4) return true;
        }
        return false;
    });

    // Многоугольник: чётность пересечений луча вправо.
    static Shape Fill(params (double x, double y)[] points) => new((px, py) =>
    {
        bool inside = false;
        for (int i = 0, k = points.Length - 1; i < points.Length; k = i++)
            if (points[i].y > py != points[k].y > py
                && px < (points[k].x - points[i].x) * (py - points[i].y) / (points[k].y - points[i].y) + points[i].x)
                inside = !inside;
        return inside;
    });

    static (double, double)[] Curve((double x, double y) a, (double x, double y) b, (double x, double y) c, (double x, double y) d)
    {
        var points = new (double, double)[25];
        for (int i = 0; i < points.Length; i++)
        {
            double t = i / (double)(points.Length - 1), s = 1 - t;
            points[i] = (s * s * s * a.x + 3 * s * s * t * b.x + 3 * s * t * t * c.x + t * t * t * d.x,
                s * s * s * a.y + 3 * s * s * t * b.y + 3 * s * t * t * c.y + t * t * t * d.y);
        }
        return points;
    }

    static (double, double)[] Ellipse(double cx, double cy, double rx, double ry, double degrees)
    {
        var points = new (double, double)[73];
        double turn = degrees * Math.PI / 180;
        for (int i = 0; i < points.Length; i++)
        {
            double a = i * 2 * Math.PI / (points.Length - 1), x = rx * Math.Cos(a), y = ry * Math.Sin(a);
            points[i] = (cx + x * Math.Cos(turn) - y * Math.Sin(turn), cy + x * Math.Sin(turn) + y * Math.Cos(turn));
        }
        return points;
    }
}

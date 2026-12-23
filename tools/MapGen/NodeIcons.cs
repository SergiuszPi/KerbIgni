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
            ("nodeConverter", Converter()),
            ("nodeAntimatterTheory", AntimatterTheory()), ("nodeFusionTheory", FusionTheory()), ("nodeHelium", Helium()),
            ("nodeReactor", Reactor()), ("nodeGravityTheory", GravityTheory()), ("nodeGravity", Gravity()),
            ("nodeAntigravity", Antigravity()) };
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
        // Изученная антигравитация - тупик (решено автором 2026-12-23): значок красный и перечёркнут крест-накрест.
        // Отдельным файлом вне предпросмотра остальных: он цветной, а они белые.
        string dead = Path.Combine(dir, "nodeAntigravityDead.png");
        Png.WriteRgba(dead, Size, Size, Dead());
        Console.WriteLine($"Значок узла: {dead}");
        if (preview != null) Png.WriteRgba(preview, Size * icons.Length, Size, sheet);
    }

    static Shape[] Blueprints()
    {
        // Корабль развалин сверху (выбран автором 2026-12-23): круглый нос, разлом посередине, три двигателя-клетки сзади.
        // Был сплошной силуэт ракеты с плавниками, на найденный корабль он не походил.
        var bow = new List<(double, double)>(Curve((32, 5), (42, 5), (48, 12), (48, 20)));
        bow.AddRange(new (double, double)[] { (47, 24), (39, 21), (33, 26), (25, 22), (17, 26) });
        bow.AddRange(Curve((16, 20), (16, 12), (22, 5), (32, 5)));
        var stern = new List<(double, double)> { (17, 31), (25, 27), (33, 31), (39, 26), (47, 29) };
        stern.AddRange(Curve((46, 31), (46, 36), (45, 40), (43, 43)));
        stern.AddRange(Curve((21, 43), (19, 40), (18, 36), (17, 31)));

        Shape bowFill = Fill(bow.ToArray()), sternFill = Fill(stern.ToArray());
        var shapes = new List<Shape> { Line(2.2, bow.ToArray()), Line(2.2, stern.ToArray()) };
        // Сетка чертежа - бледнее корабля и только вне корпуса: сквозь контур она забивала разлом.
        foreach (int at in new[] { 22, 42 })
            foreach (var line in new[] { Line(1, (2, at), (62, at)), Line(1, (at, 2), (at, 62)) })
                shapes.Add(new Shape((x, y) => line.Inside(x, y) && !bowFill.Inside(x, y) && !sternFill.Inside(x, y), 0.35));
        shapes.Add(Line(2, (2, 2), (62, 2), (62, 62), (2, 62), (2, 2)));
        // Двигатель: две расходящиеся назад стойки и три кольца.
        foreach (int x in new[] { 23, 32, 41 })
        {
            shapes.Add(Line(1.4, (x - 2, 43), (x - 4, 59)));
            shapes.Add(Line(1.4, (x + 2, 43), (x + 4, 59)));
            foreach (var (y, half) in new[] { (48, 2.5), (53, 3.0), (59, 4.0) })
                shapes.Add(Line(1.4, (x - half, y), (x + half, y)));
        }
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

    // Семь значков узлов, которых в игре ещё нет (эскизы приняты автором 2026-12-23): каждый взят из описания своего узла.
    // Банка из-под огурцов: в ней частица (точка) и античастица (кольцо).
    static Shape[] AntimatterTheory()
    {
        var jar = new List<(double, double)> { (21, 16), (43, 16) };
        jar.AddRange(Curve((43, 16), (50, 20), (52, 24), (52, 30)));
        jar.AddRange(Curve((52, 53), (52, 57), (50, 59), (46, 59)));
        jar.AddRange(Curve((18, 59), (14, 59), (12, 57), (12, 53)));
        jar.AddRange(Curve((12, 30), (12, 24), (14, 20), (21, 16)));
        return new[] { Fill((18, 5), (46, 5), (46, 12), (18, 12)), Line(3, jar.ToArray()), Dot(25, 35, 6),
            Line(3, Ellipse(39, 45, 5, 5, 0)) };
    }

    static Shape[] FusionTheory() => new[]
    {
        Dot(11, 13, 7), Dot(11, 51, 7), Line(3, (18, 18), (27, 25)), Line(3, (18, 46), (27, 39)), Dot(40, 32, 10),
        Line(3, (40, 16), (40, 8)), Line(3, (40, 48), (40, 56)), Line(3, (54, 32), (61, 32)),
        Line(3, (50, 22), (56, 16)), Line(3, (50, 42), (56, 48))
    };

    // Бур над поверхностью Муны.
    static Shape[] Helium() => new[]
    {
        Fill((25, 4), (39, 4), (39, 14), (25, 14)), Fill((23, 17), (41, 17), (32, 42)),
        Line(3, Curve((4, 56), (22.7, 44), (41.3, 44), (60, 56))), Dot(17, 59, 3), Dot(46, 58, 2.5)
    };

    // Бочка с маленьким солнцем.
    static Shape[] Reactor()
    {
        var shapes = new List<Shape>
        {
            Line(3, (16, 6), (48, 6)), Line(3, (16, 58), (48, 58)),
            Line(3, Curve((48, 6), (57.3, 23.3), (57.3, 40.7), (48, 58))),
            Line(3, Curve((16, 6), (6.7, 23.3), (6.7, 40.7), (16, 58))),
            Line(3, (11, 16), (53, 16)), Line(3, (11, 48), (53, 48)), Dot(32, 32, 7)
        };
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4, c = Math.Cos(a), s = Math.Sin(a);
            shapes.Add(Line(2.5, (32 + 9.5 * c, 32 + 9.5 * s), (32 + 11.5 * c, 32 + 11.5 * s)));
        }
        return shapes.ToArray();
    }

    // Кружка без тяжести: наклонилась, и капли улетают.
    static Shape[] GravityTheory()
    {
        double turn = -22 * Math.PI / 180;
        (double, double) Tilt((double x, double y) p) => (28 + (p.x - 28) * Math.Cos(turn) - (p.y - 36) * Math.Sin(turn),
            36 + (p.x - 28) * Math.Sin(turn) + (p.y - 36) * Math.Cos(turn));
        var body = new (double, double)[] { (14, 22), (38, 22), (38, 50), (14, 50) };
        var handle = Curve((38, 28), (54, 28), (54, 44), (38, 44));
        return new[] { Fill(body.Select(Tilt).ToArray()), Line(3.5, handle.Select(Tilt).ToArray()),
            Dot(38, 13, 4.5), Dot(51, 19, 3), Dot(48, 6, 2.5) };
    }

    // Та же кружка стоит на полу, стрелки показывают, где низ.
    static Shape[] Gravity()
    {
        var shapes = new List<Shape> { Fill((16, 28), (40, 28), (40, 54), (16, 54)),
            Line(3, Curve((40, 33), (56, 33), (56, 49), (40, 49))), Line(3, (4, 58), (60, 58)) };
        foreach (int x in new[] { 16, 32, 48 })
        {
            shapes.Add(Line(3, (x, 4), (x, 18)));
            shapes.Add(Line(3, (x - 5, 13), (x, 18), (x + 5, 13)));
        }
        return shapes.ToArray();
    }

    // Шар поднимается над землёй: с виду всё серьёзно, чем кончится, значок не выдаёт.
    static Shape[] Antigravity() => new[]
    {
        Dot(32, 17, 11), Line(3, (4, 58), (60, 58)),
        Line(3, (20, 52), (20, 34)), Line(3, (15, 39), (20, 34), (25, 39)),
        Line(3, (44, 52), (44, 34)), Line(3, (39, 39), (44, 34), (49, 39))
    };

    // Красный квадрат закрывает зелёный фон изученного узла; рисунок приглушён, чтобы крест читался поверх него.
    static byte[] Dead()
    {
        var glyph = Render(Antigravity());
        var cross = Render(new[] { Line(7, (9, 9), (55, 55)), Line(7, (55, 9), (9, 55)) });
        var rgba = new byte[Size * Size * 4];
        byte[] red = { 190, 45, 40 };
        for (int o = 0; o < rgba.Length; o += 4)
        {
            double white = Math.Max(glyph[o + 3] / 255.0 * 0.55, cross[o + 3] / 255.0);
            for (int c = 0; c < 3; c++) rgba[o + c] = (byte)Math.Round(red[c] + (255 - red[c]) * white);
            rgba[o + 3] = 255;
        }
        return rgba;
    }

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

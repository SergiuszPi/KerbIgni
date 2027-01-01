using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using KerbIgni;

// Проверка файлов Игни без игры (2026-12-23): тексты, пути, карты, места, имена, сборка плагина.
// Запуск из корня: dotnet run --project tools/Checks. Код выхода 1, если есть ошибки.
// Ключи: --root <папка> - другой корень проекта, --relic <папка> - где KerbRelic (по умолчанию рядом).

// Иначе вывод в файл или конвейер идёт в кодировке консоли Windows, и кириллица портится.
Console.OutputEncoding = new System.Text.UTF8Encoding(false);

string Arg(string name, string fallback)
{
    int i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
}

string root = Path.GetFullPath(Arg("--root", FindRoot()));
string relic = Path.GetFullPath(Arg("--relic", Path.Combine(root, "..", "KerbRelic")));
string mod = Path.Combine(root, "mod", "KerbIgni"), data = Path.Combine(mod, "PluginData");
string source = Path.Combine(root, "plugin", "src", "KerbIgni.Plugin");
string[] languages = { "en-us", "ru", "pl", "de-de", "fr-fr", "es-es", "it-it", "pt-br", "ja", "zh-cn" };

string Rel(string path) => Path.GetRelativePath(root, path).Replace('\\', '/');
IEnumerable<string> Files(string dir, string mask) => Directory.Exists(dir)
    ? Directory.EnumerateFiles(dir, mask, SearchOption.AllDirectories).Where(f => !Regex.IsMatch(f, @"[\\/](bin|obj)[\\/]")).OrderBy(f => f, StringComparer.Ordinal)
    : Enumerable.Empty<string>();

var configs = new Dictionary<string, Cfg>();
var code = Files(source, "*.cs").ToDictionary(f => Path.GetFileName(f), StripComments);
var texts = languages.ToDictionary(l => l, _ => new Dictionary<string, string>());

Report.Section("Конфиги читаются", () =>
{
    foreach (string f in Files(mod, "*.cfg"))
    {
        try { configs[Rel(f)] = Cfg.Read(f); Report.That(true, null); }
        catch (Exception e) { Report.That(false, e.Message); }
    }
});

Report.Section("Тексты на 10 языках", () =>
{
    foreach (string f in Files(Path.Combine(mod, "Localization"), "*.cfg"))
    {
        string name = Path.GetFileName(f);
        // Ссылка вида https:// и скобка в тексте обрывают значение: игра читает файл тем же ConfigNode.
        int n = 0;
        foreach (string line in File.ReadLines(f))
        {
            n++;
            if (!Regex.IsMatch(line, @"^\s*#LOC_\w+\s*=")) continue;
            Report.That(!line.Contains("//") && line.IndexOfAny(new[] { '{', '}' }) < 0, $"{name}:{n}: в тексте «//» или фигурная скобка, игра его оборвёт");
        }
        if (!configs.TryGetValue(Rel(f), out Cfg cfg)) continue;
        foreach (Cfg node in cfg.Nodes.Where(x => x.Name == "Localization").SelectMany(x => x.Nodes))
        {
            Report.That(texts.ContainsKey(node.Name), $"{name}: неизвестный язык {node.Name}");
            if (!texts.TryGetValue(node.Name, out var known)) continue;
            foreach (var v in node.Values)
            {
                Report.That(known.TryAdd(v.Key, v.Value), $"{name}:{v.Line}: ключ {v.Key} повторяется в языке {node.Name}");
                Report.That(v.Value.Length > 0, $"{name}:{v.Line}: пустой текст {v.Key} ({node.Name})");
                Report.That(node.Name == "ru" || !Regex.IsMatch(v.Value, @"\p{IsCyrillic}"), $"{name}:{v.Line}: русские буквы в языке {node.Name}, {v.Key}");
            }
        }
    }
    string Marks(string s) => string.Join(" ", Regex.Matches(s, @"<<\d+>>").Select(m => m.Value).Distinct().OrderBy(x => x));
    foreach (string key in texts.Values.SelectMany(t => t.Keys).Distinct())
    {
        foreach (string l in languages) Report.That(texts[l].ContainsKey(key), $"нет перевода {l}: {key}");
        var marks = languages.Where(l => texts[l].ContainsKey(key)).GroupBy(l => Marks(texts[l][key])).ToList();
        Report.That(marks.Count < 2, $"{key}: подставляемые значения <<N>> в языках разные");
    }
});

Report.Section("Ключи текстов из кода и конфигов", () =>
{
    var used = new HashSet<string>();
    foreach (Cfg c in configs.Where(c => !c.Key.Contains("/Localization/")).Select(c => c.Value))
        foreach (var v in c.All().SelectMany(x => x.Values))
            foreach (Match m in Regex.Matches(v.Value, @"#LOC_\w+")) used.Add(m.Value);

    foreach (string text in code.Values)
        foreach (Match m in Regex.Matches(text, @"""(#LOC_KerbIgni_\w*[^_\W])""")) used.Add(m.Groups[1].Value);

    foreach (var (file, text) in code.Where(c => c.Key != "Loc.cs"))
        foreach (Match m in Regex.Matches(text, @"Loc\.(T|Story)\((.{0,80})"))
        {
            string prefix = "#LOC_KerbIgni_" + (m.Groups[1].Value == "T" ? "Panel_" : "Story_"), arg = m.Groups[2].Value;
            Match one = Regex.Match(arg, @"^""(\w+)""\s*[,)]"), two = Regex.Match(arg, @"^\w+ \? ""(\w+)"" : ""(\w+)""\)");
            if (one.Success) used.Add(prefix + one.Groups[1].Value);
            else if (two.Success) { used.Add(prefix + two.Groups[1].Value); used.Add(prefix + two.Groups[2].Value); }
            // Ключ собирается на ходу: известные виды разобраны ниже, новый вид надо добавить сюда, иначе он выпал бы из проверки.
            else Report.That(Regex.IsMatch(arg, @"^(""Tab"" \+ |""Place"" \+ |key \+ ""(Title|Text)""|Key, Fallback\))"),
                $"{file}: проверка не понимает ключ в Loc.{m.Groups[1].Value}({arg}");
        }

    string window = code["IgniWindow.cs"];
    foreach (Match e in Regex.Matches(window, @"enum \w+ \{([^}]*)\}"))
        foreach (string item in e.Groups[1].Value.Split(',')) used.Add("#LOC_KerbIgni_Story_Tab" + item.Trim());
    foreach (Match e in Regex.Matches(code["WindowPlace.cs"], @"enum WindowPlace\s*\{([^}]*)\}"))
        foreach (Match item in Regex.Matches(e.Groups[1].Value, @"(\w+) = \d")) used.Add("#LOC_KerbIgni_Story_Place" + item.Groups[1].Value);
    void Pair(string key) { used.Add("#LOC_KerbIgni_Story_" + key + "Title"); used.Add("#LOC_KerbIgni_Story_" + key + "Text"); }
    foreach (Match m in Regex.Matches(window, @"\bSection\(width, ""(\w+)""\)")) Pair(m.Groups[1].Value);
    foreach (Match m in Regex.Matches(window, @"\bSections\(width, ""(\w+)"", (\d+), (\d+)\)"))
        for (int i = int.Parse(m.Groups[2].Value); i <= int.Parse(m.Groups[3].Value); i++) Pair(m.Groups[1].Value + i);

    foreach (string file in new[] { "AtmoTuner.cs", "SurfaceTuner.cs", "VolcanoTuner.cs" })
        foreach (Match m in Regex.Matches(code[file], @"\bS\(""(\w+)"", ""[^""]*"", (-?\d+)"))
            used.Add("#LOC_KerbIgni_Panel_" + m.Groups[1].Value + (file == "AtmoTuner.cs" && m.Groups[2].Value != "-1" ? m.Groups[2].Value : ""));

    foreach (string kind in ScanKinds())
        used.Add("#LOC_KerbIgni_Scan_" + kind.Substring("KerbIgni".Length) + "Name");

    var known = texts["en-us"];
    foreach (string key in used.OrderBy(k => k)) Report.That(known.ContainsKey(key), "нет текста для ключа " + key);
    foreach (string key in known.Keys.Where(k => !used.Contains(k))) Report.That(false, "текст никто не использует: " + key);
});

Report.Section("Файлы, на которые ссылаются конфиги и код", () =>
{
    var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    void Need(string path, string from)
    {
        used.Add(path);
        // Регистр важен: в Windows файл найдётся и так, а в Linux нет.
        string full = Path.Combine(mod, path), dir = Path.GetDirectoryName(full);
        bool there = Directory.Exists(dir) && Directory.GetFiles(dir).Any(f => Path.GetFileName(f) == Path.GetFileName(full));
        Report.That(there, $"{from}: нет файла {path}");
    }
    foreach (var (file, cfg) in configs)
        foreach (var v in cfg.All().SelectMany(x => x.Values))
        {
            Match m = Regex.Match(v.Value, @"^KerbIgni/([\w/.-]+\.\w+)$");
            // Кэш Kopernicus создаёт сам.
            if (m.Success && v.Key != "cacheFile") Need(m.Groups[1].Value, file + ":" + v.Line);
        }
    foreach (var (file, text) in code)
    {
        foreach (Match m in Regex.Matches(text, @"""((?:Igni|igni)_[\w-]+\.(?:png|bundle|csv))""")) Need("PluginData/" + m.Groups[1].Value, file);
        foreach (Match m in Regex.Matches(text, @"""KerbIgni/(Icons/\w+)""")) Need(m.Groups[1].Value + ".png", file);
    }
    // Версию из архива читает CKAN ($vref в ckan/KerbIgni.netkan).
    Need("KerbIgni.version", "ckan/KerbIgni.netkan");
    // Список мест нужен не Игни, а KerbRelic: он читает его из папки Игни.
    Need("PluginData/Igni_ruins.csv", "KerbRelic");
    foreach (string f in Files(mod, "*").Where(f => !f.EndsWith(".cfg")))
        Report.That(used.Contains(Path.GetRelativePath(mod, f).Replace('\\', '/')), "лишний или личный файл в моде: " + Rel(f));
});

Report.Section("Шейдеры", () =>
{
    string unity = Path.Combine(root, "tools", "LavaShader", "Assets"), build = File.ReadAllText(Path.Combine(unity, "Editor", "Build.cs"));
    string list = Regex.Match(build, @"assetNames = new\[\] \{([^}]*)\}").Groups[1].Value;
    string main = Regex.Match(build, @"ShaderPath = ""([^""]+)""").Groups[1].Value;
    var shaders = Files(Path.Combine(unity, "KerbIgni"), "*.shader").ToDictionary(f => Regex.Match(File.ReadAllText(f), @"Shader\s+""([^""]+)""").Groups[1].Value);
    foreach (var (file, text) in code)
        foreach (Match m in Regex.Matches(text, @"Shader\(""(KerbIgni/\w+)""\)"))
        {
            bool found = shaders.TryGetValue(m.Groups[1].Value, out string path);
            Report.That(found, $"{file}: в проекте Unity нет шейдера {m.Groups[1].Value}");
            if (!found) continue;
            string asset = "Assets/KerbIgni/" + Path.GetFileName(path);
            Report.That(list.Contains(asset) || main == asset && list.Contains("ShaderPath"), $"{asset} не входит в набор (Build.cs)");
        }
    byte[] head = new byte[64];
    using (var s = File.OpenRead(Path.Combine(data, "igni_shaders.bundle"))) s.ReadAtLeast(head, 64, false);
    string text64 = System.Text.Encoding.ASCII.GetString(head);
    Report.That(text64.StartsWith("UnityFS"), "igni_shaders.bundle: это не набор Unity");
    Report.That(text64.Contains("2019.4."), "igni_shaders.bundle собран не в Unity 2019.4: игра его не прочитает");
});

PngMap biomeMap = null;
var biomes = new Dictionary<int, string>();

Report.Section("Карты и биомы", () =>
{
    foreach (string f in Files(data, "*.png"))
    {
        // Размер из заголовка: разбирать все карты по 40 МБ незачем.
        byte[] h = new byte[24];
        using (var s = File.OpenRead(f)) s.ReadExactly(h);
        int w = h[16] << 24 | h[17] << 16 | h[18] << 8 | h[19], t = h[20] << 24 | h[21] << 16 | h[22] << 8 | h[23];
        bool lava = Path.GetFileName(f).StartsWith("Igni_lava-");
        Report.That(lava ? w == t : w == 2 * t, $"{Path.GetFileName(f)}: стороны {w} x {t}, нужно {(lava ? "1:1" : "2:1")}");
        Report.That((w & (w - 1)) == 0, $"{Path.GetFileName(f)}: ширина {w} не степень двойки");
    }
    Cfg igni = configs["mod/KerbIgni/Config/Igni.cfg"];
    foreach (Cfg b in igni.All().Where(x => x.Name == "Biome"))
    {
        Match m = Regex.Match(b.Get("color") ?? "", "^#([0-9a-fA-F]{6})$");
        Report.That(m.Success, $"биом {b.Get("name")}: цвет должен быть вида #rrggbb");
        if (m.Success) Report.That(biomes.TryAdd(Convert.ToInt32(m.Groups[1].Value, 16), b.Get("name")), $"биом {b.Get("name")}: цвет уже занят другим");
    }
    biomeMap = PngMap.Read(Path.Combine(data, "Igni_biome.png"));
    var count = new Dictionary<int, long>();
    for (int y = 0; y < biomeMap.Height; y++)
        for (int x = 0; x < biomeMap.Width; x++)
        {
            int c = biomeMap.Rgb(x, y);
            count[c] = count.GetValueOrDefault(c) + 1;
        }
    foreach (var (c, n) in count) Report.That(biomes.ContainsKey(c), $"на карте биомов цвет #{c:x6} ({n} точек), в Igni.cfg его нет");
    foreach (var (c, name) in biomes) Report.That(count.ContainsKey(c), $"биома {name} на карте нет");
});

Report.Section("Места для корабля", () =>
{
    string[] lines = File.ReadAllLines(Path.Combine(data, "Igni_ruins.csv"));
    Report.That(lines[0] == "lat,lon,height_m,theta_deg,slope", "заголовок списка другой: KerbRelic читает столбцы по порядку");
    Report.That(lines.Length == 201, $"мест {lines.Length - 1}, а должно быть 200: номер места в сохранении игрока указал бы на другое");
    int lava = biomes.First(b => b.Value == "LavaSeas").Key, twilight = biomes.First(b => b.Value == "TwilightValleys").Key;
    for (int i = 1; i < lines.Length; i++)
    {
        // Координаты в ошибки не писать: место корабля - секрет, хватит номера строки.
        double[] v = lines[i].Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        int x = Math.Clamp((int)((v[1] + 180) / 360 * biomeMap.Width), 0, biomeMap.Width - 1);
        int y = Math.Clamp((int)((90 - v[0]) / 180 * biomeMap.Height), 0, biomeMap.Height - 1);
        Report.That(biomeMap.Rgb(x, y) == twilight, $"строка {i + 1}: место не в сумеречных долинах");
        Report.That(v[3] >= 80 && v[3] <= 108, $"строка {i + 1}: до подсолнечной точки {v[3]} градусов, нужно 80-108");
        Report.That(v[2] >= 100 && v[4] <= 0.06, $"строка {i + 1}: низко или круто");
        // Круг 5 км: у радиуса 180 км это 1,6 градуса. Проба по биомам, генератор смотрит 12 км по высоте.
        bool clear = true;
        for (int a = 0; a < 360; a += 15)
        {
            double r = 5.0 / 180 * 180 / Math.PI, dy = r * Math.Sin(a * Math.PI / 180), dx = r * Math.Cos(a * Math.PI / 180) / Math.Cos(v[0] * Math.PI / 180);
            int px = ((int)((v[1] + dx + 180) / 360 * biomeMap.Width) % biomeMap.Width + biomeMap.Width) % biomeMap.Width;
            int py = Math.Clamp((int)((90 - v[0] - dy) / 180 * biomeMap.Height), 0, biomeMap.Height - 1);
            clear &= biomeMap.Rgb(px, py) != lava;
        }
        Report.That(clear, $"строка {i + 1}: в 5 км лава");
    }

    // Земля под самим кораблём, по карте высот, какой её видит игра. Пределы - как у KerbRelic на других телах: 2 м от
    // плоскости и 5 градусов. 2026-12-28: список этого не проверял, и 44 места из 200 были неровнее.
    PngMap land = PngMap.Read(Path.Combine(data, "Igni_height.png"));
    double Ground(double lat, double lon)
    {
        double x = (lon + 180) / 360 * land.Width - 0.5, y = (90 - lat) / 180 * land.Height - 0.5;
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        double fx = x - x0, fy = y - y0;
        double At(int px, int py) => -1000 + 8948.0 / 255 *
            land.Data[(Math.Clamp(py, 0, land.Height - 1) * land.Width + (px % land.Width + land.Width) % land.Width) * land.Channels];
        double top = At(x0, y0) * (1 - fx) + At(x0 + 1, y0) * fx, bottom = At(x0, y0 + 1) * (1 - fx) + At(x0 + 1, y0 + 1) * fx;
        return top * (1 - fy) + bottom * fy;
    }
    for (int i = 1; i < lines.Length; i++)
    {
        double[] v = lines[i].Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();
        const double perMeter = 180 / Math.PI / 180000;
        double cos = Math.Cos(v[0] * Math.PI / 180), best = double.MaxValue, tilt = 0, low = double.MaxValue;
        var heights = new double[13, 5];
        for (int heading = 0; heading < 360; heading += 15)
        {
            double n = Math.Cos(heading * Math.PI / 180), e = Math.Sin(heading * Math.PI / 180), sum = 0, am = 0, aq = 0, cm = 0, cq = 0;
            for (int a = 0; a < 13; a++)
                for (int k = 0; k < 5; k++)
                {
                    double d = -90 + 15 * a, s = -40 + 20 * k;
                    double h = Ground(v[0] + (d * n - s * e) * perMeter, v[1] + (d * e + s * n) * perMeter / cos);
                    heights[a, k] = h;
                    low = Math.Min(low, h);
                    sum += h; am += h * d; aq += d * d; cm += h * s; cq += s * s;
                }
            double level = sum / 65, b = am / aq, c = cm / cq, worst = 0;
            for (int a = 0; a < 13; a++)
                for (int k = 0; k < 5; k++)
                    worst = Math.Max(worst, Math.Abs(heights[a, k] - level - b * (-90 + 15 * a) - c * (-40 + 20 * k)));
            if (worst < best) { best = worst; tilt = Math.Atan(Math.Sqrt(b * b + c * c)) * 180 / Math.PI; }
        }
        Report.That(low > 0, $"строка {i + 1}: под кораблём лава");
        Report.That(best <= 2 && tilt <= 5, $"строка {i + 1}: под кораблём неровно, отклонение {best:F1} м, наклон {tilt:F1}");
    }
});

Report.Section("Руда", () =>
{
    var names = configs["mod/KerbIgni/Config/Igni.cfg"].All().Where(x => x.Name == "Biome").Select(b => b.Get("name")).ToHashSet();
    var rules = configs.Values.SelectMany(c => c.Nodes).Where(n => n.Name.EndsWith("_RESOURCE")).ToList();
    var seen = new HashSet<string>();
    foreach (Cfg r in rules)
    {
        string biome = r.Get("BiomeName"), where = biome ?? "вся планета";
        Report.That(r.Name == (biome == null ? "PLANETARY_RESOURCE" : "BIOME_RESOURCE"), $"руда, {where}: вид узла {r.Name} не подходит");
        Report.That(r.Get("ResourceName") == "Ore" && r.Get("ResourceType") == "0" && r.Get("PlanetName") == "Igni", $"руда, {where}: ресурс, вид или планета другие");
        // Имя с опечаткой игра молча пропустит, и в биоме останется правило планеты.
        Report.That(biome == null || names.Contains(biome), $"руда: биома {biome} в Igni.cfg нет");
        Report.That(seen.Add(where), $"руда, {where}: правило повторяется");
        Cfg d = r.Nodes.Single(n => n.Name == "Distribution");
        double Number(string key) => double.Parse(d.Get(key), CultureInfo.InvariantCulture);
        Report.That(Number("PresenceChance") == 100, $"руда, {where}: в части сохранений её не будет");
        Report.That(Number("MinAbundance") >= (biome == null ? 5 : 15) && Number("MinAbundance") < Number("MaxAbundance") && Number("MaxAbundance") <= 100, $"руда, {where}: диапазон не тот, что решён");
    }
    foreach (string where in new[] { "вся планета", "OreCraters", "GreatRift" }) Report.That(seen.Contains(where), $"руда: нет правила «{where}»");
});

Report.Section("Доклады руки", () =>
{
    var ids = configs["mod/KerbIgni/Config/IgniScan.cfg"].Nodes.Where(n => n.Name == "EXPERIMENT_DEFINITION").Select(n => n.Get("id")).ToList();
    var kinds = ScanKinds().Select(k => "ROCScience_" + k).ToList();
    foreach (string k in kinds) Report.That(ids.Contains(k), "в IgniScan.cfg нет опыта " + k);
    foreach (string id in ids) Report.That(kinds.Contains(id), "опыт без объекта в ScanTarget.cs: " + id);
});

Report.Section("Наука сезона: очки, тексты, условия", () =>
{
    // Очки: база на множитель положения из Igni.cfg. Решено: доклад не дороже постоянных объектов руки, весь сезон до 1000.
    Cfg values = configs["mod/KerbIgni/Config/Igni.cfg"].All().Single(n => n.Name == "ScienceValues");
    double Value(string key) => double.Parse(values.Get(key), CultureInfo.InvariantCulture);
    var places = new[] { (1, "landedDataValue"), (2, "splashedDataValue"), (4, "flyingLowDataValue"), (8, "flyingHighDataValue"), (16, "inSpaceLowDataValue"), (32, "inSpaceHighDataValue") };
    var all = configs.Values.SelectMany(c => c.Nodes).Where(n => n.Name == "EXPERIMENT_DEFINITION").ToList();
    var season = new[] { "ROCScience_KerbIgniFreshBoulder", "ROCScience_KerbIgniAsh", ScienceRules.Sample, ScienceRules.Report };
    double Points(Cfg e, int mask) => places.Where(p => (mask & p.Item1) != 0).Sum(p => double.Parse(e.Get("scienceCap"), CultureInfo.InvariantCulture) * Value(p.Item2));
    foreach (string id in all.GroupBy(e => e.Get("id")).Where(g => g.Count() > 1).Select(g => g.Key)) Report.That(false, "опыт повторяется: " + id);
    // Новый опыт в файле сезона, о котором эта проверка не знает, выпал бы из суммы.
    foreach (Cfg e in configs["mod/KerbIgni/Config/IgniSeason.cfg"].Nodes) Report.That(season.Contains(e.Get("id")), "опыт вне счёта сезона: " + e.Get("id"));
    double dearest = all.Where(e => e.Get("id").StartsWith("ROCScience_") && !season.Contains(e.Get("id"))).Min(e => Points(e, 1)), sum = 0;
    foreach (string id in season)
    {
        Cfg e = all.SingleOrDefault(x => x.Get("id") == id);
        Report.That(e != null, "нет опыта " + id);
        if (e == null) continue;
        int mask = int.Parse(e.Get("situationMask"));
        Report.That(mask == (id == ScienceRules.Report ? 17 : 1), $"{id}: положения {mask}, а плагин ждёт другие");
        // Биом в маске умножил бы очки на число биомов, а потолок выше базы дал бы очки и во второй сезон.
        Report.That(e.Get("biomeMask") == "0", $"{id}: опыт делится по биомам");
        Report.That(e.Get("baseValue") == e.Get("scienceCap") && e.Get("dataScale") == "1", $"{id}: потолок не равен базе, повторный сезон дал бы очки");
        foreach (var p in places.Where(p => (mask & p.Item1) != 0))
            Report.That(Points(e, p.Item1) <= dearest, $"{id}: {Points(e, p.Item1):0} очков, дороже объекта руки ({dearest:0})");
        sum += Points(e, mask);
    }
    Report.That(sum <= 1000, $"наука сезона {sum:0} очков, решено не больше 1000");
    Console.WriteLine($"    весь сезон {sum:0} очков, объект руки {dearest:0}");
    Report.That(code["SeasonScan.cs"].Contains("ScanTarget.FreshBoulder") && code["SeasonScan.cs"].Contains("ScanTarget.Ash"), "SeasonScan не ставит цели сезона");
    Report.That(!code.Where(c => c.Key is not ("SeasonScan.cs" or "ScanTarget.cs")).Any(c => c.Value.Contains("ScanTarget.FreshBoulder") || c.Value.Contains("ScanTarget.Ash")), "цели сезона ставит кто-то кроме SeasonScan");

    // Условия: вне сезона ничего, остывшая глыба и вулкан за горизонтом не годятся.
    Report.That(!ScienceRules.Fresh(0, 1) && !ScienceRules.Fresh(1, 0) && ScienceRules.Fresh(0.01, 0.01), "условие свежей глыбы");
    Report.That(!ScienceRules.Eruption(0, true, 0) && !ScienceRules.Eruption(0, false, 0), "доклад об извержении вне сезона");
    Report.That(ScienceRules.Eruption(0.01, true, 100000) && !ScienceRules.Eruption(1, true, 120000) && ScienceRules.Eruption(1, false, 500000), "доклад: с земли до 110 км, с орбиты отовсюду");

    // Пепел: только в сезон, копится до пика, лежит на месте, редеет к 60 км, в другой год на других местах.
    IgniOrbit o = OrbitFromConfig();
    SeasonSpan now = SeasonSpan.At(o, o.Period), next = SeasonSpan.At(o, 2 * o.Period);
    int Count(SeasonSpan s, double ut, int from) => Enumerable.Range(from, 60).Sum(i => Enumerable.Range(-30, 60).Count(j => ScienceRules.Ash(s, ut, i, j, out _)));
    int early = Count(now, now.Start + 600, 0), half = Count(now, (now.Start + now.Peak) / 2, 0), full = Count(now, now.Peak, 0), late = Count(now, now.End - 60, 0);
    int edge = Count(now, now.Peak, ScienceRules.AshCellOf(50000)), beyond = Count(now, now.Peak, ScienceRules.AshCellOf(60000) + 1);
    Report.That(early < half && half < full && full == late, $"пепел: в начале {early}, на полпути {half}, на пике {full}, в конце {late}");
    Report.That(full > 1500 && full < 2100, $"пепел у вулкана в {full} клетках из 3600, ждали около половины");
    Report.That(edge > 0 && edge < full * 0.6 && beyond == 0, $"пепел в 50 км {edge}, дальше 60 км {beyond}");
    Report.That(Count(now, now.Start - 1, 0) == 0 && Count(now, now.End + 1, 0) == 0, "пепел вне сезона");
    SeasonSpan rest = SeasonSpan.At(o, now.End + SeasonSpan.Day);
    Report.That(Count(rest, now.End + SeasonSpan.Day, 0) == 0, "пепел между сезонами");
    int moved = 0, wrong = 0;
    for (int i = 0; i < 60; i++)
        for (int j = -30; j < 30; j++)
        {
            if (!ScienceRules.Ash(now, now.Peak, i, j, out AshDrift a)) continue;
            double cell = ScienceRules.AshCell;
            if (a.X - a.Radius < i * cell || a.X + a.Radius > (i + 1) * cell || a.Y - a.Radius < j * cell || a.Y + a.Radius > (j + 1) * cell || a.Seed < 0 || a.Seed >= 1) wrong++;
            if (!ScienceRules.Ash(now, now.End - 60, i, j, out AshDrift b) || b.X != a.X || b.Y != a.Y) wrong++;
            if (ScienceRules.Ash(next, next.Peak, i, j, out AshDrift c) && Math.Abs(c.X - a.X) < 1e-6) moved++;
        }
    Report.That(wrong == 0, $"нанос вышел из клетки или переехал за сезон: {wrong}");
    Report.That(moved == 0, "пепел через год на тех же местах");
});

Report.Section("Копия сохранений при первом запуске", () =>
{
    string saves = Path.Combine(Path.GetTempPath(), "KerbIgniChecks-" + Guid.NewGuid().ToString("N"));
    var start = new DateTime(2027, 1, 1, 0, 0, 0, DateTimeKind.Utc);
    string Game(string name, int hour, string body = "GAME\n")
    {
        string dir = Path.Combine(saves, name), file = Path.Combine(dir, "persistent.sfs");
        Directory.CreateDirectory(dir);
        File.WriteAllText(file, body);
        File.SetLastWriteTimeUtc(file, start.AddHours(hour));
        return dir;
    }
    try
    {
        Report.That(SaveBackup.Make(saves, e => Report.That(false, e)).Count == 0, "без папки saves что-то скопировано");
        for (int i = 1; i <= 7; i++) Game("g" + i, i, "game " + i + "\n\tEngineIgnited = True\n");
        Game("training", 20);
        Game("scenarios", 21);
        Game("orbit", 22, "ORBIT\n{\n\t\tIDENT = Igni\n}\n");
        Game("list", 23, "\tKerbIgni = True\n");
        Directory.CreateDirectory(Path.Combine(saves, "empty"));
        File.WriteAllText(Path.Combine(Game("kept", 24), SaveBackup.CopyName), "old");
        var done = SaveBackup.Make(saves, e => Report.That(false, e));
        Report.That(string.Join(" ", done) == "g7 g6 g5 g4 g3", "не те пять игр: " + string.Join(" ", done));
        Report.That(File.ReadAllText(Path.Combine(saves, "g7", SaveBackup.CopyName)) == File.ReadAllText(Path.Combine(saves, "g7", "persistent.sfs")), "копия не равна сохранению");
        Report.That(File.ReadAllText(Path.Combine(saves, "kept", SaveBackup.CopyName)) == "old", "существующая копия перезаписана");
        foreach (string name in new[] { "g2", "training", "scenarios", "orbit", "list" })
            Report.That(!File.Exists(Path.Combine(saves, name, SaveBackup.CopyName)), "лишняя копия в " + name);
    }
    finally
    {
        if (Directory.Exists(saves)) Directory.Delete(saves, true);
    }
});

Report.Section("Имена не повторяются с KerbRelic", () =>
{
    string other = Path.Combine(relic, "mod", "KerbRelic");
    if (!Directory.Exists(other)) { Report.Skip("нет папки " + other); return; }
    HashSet<string> Names(IEnumerable<Cfg> all)
    {
        var names = new HashSet<string>();
        foreach (Cfg n in all.SelectMany(c => c.All()))
        {
            if (n.Name is "PART" or "RESOURCE_DEFINITION") names.Add(n.Name + " " + n.Get("name"));
            if (n.Name == "EXPERIMENT_DEFINITION") names.Add("опыт " + n.Get("id"));
            foreach (var v in n.Values.Where(v => v.Key.StartsWith("#LOC_"))) names.Add("текст " + v.Key);
        }
        return names;
    }
    var mine = Names(configs.Values);
    foreach (string name in Names(Files(other, "*.cfg").Select(Cfg.Read))) Report.That(!mine.Contains(name), "есть в обоих модах: " + name);
});

Report.Section("Календарь: сезон и солнце", () =>
{
    IgniOrbit o = OrbitFromConfig();
    double year = o.Period, day = SeasonSpan.Day;
    Report.That(Math.Abs(year / day - 36.27) < 0.01, $"период {year / day:0.000} суток, по расчёту 36,27");
    Report.That(o.FirstPeriapsis == 0, "перицентр не в начале игры");

    double Strength(double ut) => SeasonSpan.At(o, ut).Strength(ut);
    var peaks = new HashSet<double>();
    for (int n = 0; n < 50; n++)
    {
        double p = n * year, top = Strength(p);
        peaks.Add(top);
        Report.That(top >= 0.8 && top <= 1, $"год {n}: пик {top:0.000}, нужно от 0,8 до 1");
        Report.That(Strength(p - day - 1) == 0 && Strength(p - day + 600) > 0, $"год {n}: начало не за сутки до перицентра");
        Report.That(Strength(p + 2 * day - 600) > 0 && Strength(p + 2 * day + 1) == 0, $"год {n}: конец не через двое суток после перицентра");
        bool smooth = true;
        for (double t = -day; t < 2 * day; t += 60)
        {
            double step = Strength(p + t + 60) - Strength(p + t);
            smooth &= (t < 0 ? step >= 0 : step <= 0) && Math.Abs(step) < 0.01;
        }
        Report.That(smooth, $"год {n}: сила не растёт до перицентра, не спадает после него или скачет");
        SeasonSpan next = SeasonSpan.At(o, p + 2 * day + 1);
        Report.That(next.Year == n + 1 && Math.Abs(next.Start - (p + year - day)) < 1e-3, $"год {n}: следующий сезон не тот");
    }
    Report.That(peaks.Count == 50, "пики в разные годы одинаковые");

    double east = 0, north = 0, far = 0;
    for (int i = 0; i < 3600; i++)
    {
        o.SubsolarPoint(year * i / 3600, out double lat, out double lon);
        east = Math.Max(east, Math.Abs(lon + 90));
        north = Math.Max(north, Math.Abs(lat));
        o.Sun(year * i / 3600, 0, -90, out double h, out _);
        far = Math.Max(far, 90 - h);
    }
    Report.That(Math.Abs(east - 10.4) < 0.15, $"покачивание по долготе {east:0.00}, по расчёту 10,4");
    Report.That(Math.Abs(north - 10) < 0.01, $"покачивание по широте {north:0.00}, по расчёту 10");
    Report.That(Math.Abs(far - 14.4) < 0.15, $"вместе {far:0.00}, по расчёту 14,4");

    // Половины пояса по долготе (0 и 180) и по широте (полюса): после перицентра Кербол уходит на восток и юг.
    foreach (var (lat, lon, first) in new[] { (0.0, 0.0, true), (0.0, 180.0, false), (-90.0, 0.0, true), (90.0, 0.0, false) })
    {
        for (int i = 1; i < 100; i++)
        {
            o.Sun(year * i / 100, lat, lon, out double h, out _);
            if (i != 50) Report.That(h > 0 == (i < 50 == first), $"точка {lat}, {lon}: в {i} % года Кербол на {h:0.00} градуса");
        }
        double apo = o.NextCrossing(0.1 * year, lat, lon, null), peri = o.NextCrossing(0.6 * year, lat, lon, null);
        Report.That(Math.Abs(apo - year / 2) < 60, $"точка {lat}, {lon}: первая смена через {apo / day:0.00} суток, а не в апоцентре");
        Report.That(Math.Abs(peri - year) < 60, $"точка {lat}, {lon}: вторая смена через {peri / day:0.00} суток, а не в перицентре");
    }
    Report.That(double.IsNaN(o.NextCrossing(0, 0, -90, null)), "над вулканом Кербол заходит");
    Report.That(double.IsNaN(o.NextCrossing(0, 0, 90, null)), "в середине ночной стороны Кербол восходит");

    // Холм на горизонте в 5 градусов: восход позже, заход раньше.
    double rise = o.NextCrossing(0.6 * year, 0, 0, null), late = o.NextCrossing(0.6 * year, 0, 0, _ => 5);
    double set = o.NextCrossing(0.2 * year, 0, 0, null), early = o.NextCrossing(0.2 * year, 0, 0, _ => 5);
    Report.That(late > rise + day / 2 && early < set - day / 2, "холм на горизонте не сдвигает восход и заход");
    Report.That(Math.Abs(IgniOrbit.Rise(180000, 0, 10000, 0) + 1.59) < 0.01, "ровное место за 10 км должно быть на 1,6 градуса ниже горизонтали");
    Report.That(Math.Abs(IgniOrbit.Rise(180000, 0, 5000, 100) - 0.35) < 0.01, "холм в 100 м за 5 км должен быть на 0,35 градуса выше горизонтали");

    // Азимут: из точки к северу от подсолнечной Кербол на юге, из точки к западу - на востоке.
    o.Sun(0, 60, -90, out _, out double south);
    o.Sun(0, 0, -150, out _, out double eastward);
    Report.That(Math.Abs(south - 180) < 1e-6 && Math.Abs(eastward - 90) < 1e-6, $"азимуты {south:0.0} и {eastward:0.0}, нужно 180 и 90");
});

Report.Section("Сезон на земле: бомбы, толчки, сила", () =>
{
    IgniOrbit o = OrbitFromConfig();
    const double radius = 180000, gravity = 0.275 * 9.80665;
    SeasonSpan season = SeasonSpan.At(o, o.Period);
    double peak = season.Peak;
    long first = GroundRules.SlotOf(season.Start), last = GroundRules.SlotOf(season.End);

    // Вне сезона множитель ровно 1: числа игрока возвращаются как были.
    Report.That(GroundRules.Factor(0, 2) == 1 && GroundRules.Factor(1, 2) == 2 && GroundRules.Factor(0.5, 1) == 1, "множитель сезона: вне сезона должен быть 1, на пике - заданный");

    // Место: туда и обратно, и расстояние по шару то же, что по плоскости.
    foreach (var (x, y) in new[] { (0.0, 0.0), (12000.0, -3000.0), (-59000.0, 10000.0), (0.0, 60000.0), (-1.0, 1.0) })
    {
        GroundRules.ToLatLon(radius, x, y, out double lat, out double lon);
        GroundRules.FromLatLon(radius, lat, lon, out double bx, out double by);
        Report.That(Math.Abs(bx - x) < 0.01 && Math.Abs(by - y) < 0.01, $"место {x}, {y} вернулось как {bx:0.00}, {by:0.00}");
        double cos = Math.Cos(lat * Math.PI / 180) * Math.Cos((lon + 90) * Math.PI / 180);
        Report.That(Math.Abs(Math.Acos(Math.Min(1, cos)) * radius - Math.Sqrt(x * x + y * y)) < 1, $"место {x}, {y}: расстояние до вулкана не сохранилось");
    }
    GroundRules.ToLatLon(radius, 1000, 1000, out double northLat, out double eastLon);
    Report.That(northLat > 0 && eastLon > -90, "север или восток перепутаны");

    // Дальность и частота.
    Report.That(GroundRules.BombChanceAt(1, 60000, 0.9) == 0 && GroundRules.BombChanceAt(1, 59000, 0.9) > 0, "бомбы падают не до 60 км");
    Report.That(GroundRules.BombChanceAt(0, 0, 0.9) == 0 && GroundRules.BombChanceAt(1, 0, 0.9) == 0.9, "доля бомб у вулкана не та");
    Report.That(GroundRules.BombChanceAt(1, 0, 5) == 1, "доля бомб больше единицы");

    // Весь сезон у нескольких стоянок, и с нацеливанием: ближе BombNear - не чаще одной в 30 с.
    foreach (var (px, py, name) in new[] { (9500.0, 0.0, "край кратера"), (800.0 * 20, 800.0 * 20, "угол клеток"), (-20000.0, 7777.0, "склон"), (40400.0, -30.0, "40 км") })
    {
        double before = double.NegativeInfinity, gap = double.PositiveInfinity;
        int near = 0, close = 0, direct = 0, landed = 0;
        for (long slot = first - 1; slot <= last + 1; slot++)
        {
            var hits = new List<(double Time, double Away)>();
            BombFall best = default;
            double bestAway = double.PositiveInfinity;
            int cx = GroundRules.CellOf(px), cy = GroundRules.CellOf(py);
            for (int i = cx - 2; i <= cx + 2; i++)
                for (int j = cy - 2; j <= cy + 2; j++)
                {
                    if (!GroundRules.Bomb(season, slot, i, j, SeasonTuning.BombChance, out BombFall b)) continue;
                    landed++;
                    if (b.Hit < season.Start || b.Hit > season.End || b.Lead < 5 || b.Lead > 8 || b.Scale < 0.6 || b.Scale > 1.4 || GroundRules.CellOf(b.X) != i || GroundRules.CellOf(b.Y) != j)
                        Report.That(false, $"{name}: бомба вне сезона, своей клетки или пределов");
                    double middle = Math.Sqrt(Math.Pow((i + 0.5) * GroundRules.BombCell - px, 2) + Math.Pow((j + 0.5) * GroundRules.BombCell - py, 2));
                    hits.Add((b.Hit, Math.Sqrt((b.X - px) * (b.X - px) + (b.Y - py) * (b.Y - py))));
                    if (middle < bestAway) { bestAway = middle; best = b; }
                }
            if (hits.Count == 0) continue;
            int aim = GroundRules.Aim(best, SeasonTuning.BombClose, SeasonTuning.BombDirect);
            if (aim > 0)
            {
                GroundRules.CloseOffset(best, 5, out double dx, out double dy);
                double away = aim == 2 ? 0 : Math.Sqrt(dx * dx + dy * dy);
                if (aim == 2) direct++; else { close++; Report.That(away >= 35 && away <= 155, $"{name}: близкая бомба в {away:0} м"); }
                hits.RemoveAll(h => h.Time == best.Hit);
                hits.Add((best.Hit, away));
            }
            foreach (var h in hits.Where(h => h.Away < GroundRules.BombNear).OrderBy(h => h.Time))
            {
                near++;
                gap = Math.Min(gap, h.Time - before);
                before = h.Time;
            }
        }
        Report.That(landed > 0 && near > 0, $"{name}: за сезон ни одной бомбы");
        Report.That(gap >= 30, $"{name}: между ударами рядом {gap:0.0} с, нужно не меньше 30");
        double hours = (season.End - season.Start) / 3600;
        // Один сезон - это 18 часов у вулкана на обычной скорости.
        Report.That(direct / hours < 1, $"{name}: прямых попаданий {direct} за {hours:0} ч, это не редкость");
        Console.WriteLine($"    {name}: за сезон ({hours:0} ч) рядом {near}, из них близких {close}, прямых {direct}");
    }

    // Одно и то же при каждом вопросе, а в разные годы - разное.
    int same = 0, other = 0;
    SeasonSpan after = SeasonSpan.At(o, 2 * o.Period);
    long middleSlot = GroundRules.SlotOf(peak), year = GroundRules.SlotOf(after.Peak) - middleSlot;
    for (int i = 0; i < 40; i++)
        for (int j = 0; j < 40; j++)
        {
            bool a = GroundRules.Bomb(season, middleSlot, i, j, 0.9, out BombFall one), b = GroundRules.Bomb(season, middleSlot, i, j, 0.9, out BombFall two);
            if (a != b || one.X != two.X || one.Hit != two.Hit) same++;
            if (a && GroundRules.Bomb(after, middleSlot + year, i, j, 0.9, out BombFall later) && Math.Abs(later.X - one.X) < 1e-6) other++;
        }
    Report.That(same == 0, "та же бомба при втором вопросе другая");
    Report.That(other == 0, "бомбы через год падают на те же места");

    // Путь: к удару сходится в точку, не уходит под землю, вблизи снижается.
    for (double left = 0; left <= 8; left += 0.25)
    {
        GroundRules.Path(left, gravity, out double back, out double up);
        GroundRules.Path(left + 0.25, gravity, out double back2, out double up2);
        Report.That(left == 0 ? back == 0 && up == 0 : back > 0 && up > 0, $"за {left} с до удара бомба в {back:0} м и на высоте {up:0} м");
        Report.That(up2 > up && back2 > back, $"за {left} с до удара бомба не снижается");
    }

    Report.That(GroundRules.Freshness(0) == 1 && GroundRules.Freshness(GroundRules.CoolSeconds) == 0 && GroundRules.Freshness(-1) == 0, "свежесть глыбы: 1 при падении, 0 после остывания");

    // Толчки: плавные, только в сезон, на пике часто, но с паузами.
    double jump = 0, previous = 0, most = 0, shaking = 0, seconds = 0;
    for (double t = peak - 3600; t < peak + 3600; t += 0.05)
    {
        double now = GroundRules.Tremor(season, t, SeasonTuning.TremorChance);
        jump = Math.Max(jump, Math.Abs(now - previous));
        previous = now;
        most = Math.Max(most, now);
        seconds += 0.05;
        if (now > 0) shaking += 0.05;
    }
    Report.That(jump < 0.12, $"толчок скачет на {jump:0.00} за 0,05 с");
    Report.That(most > 0.8 && most <= 1, $"самый сильный толчок {most:0.00}");
    Report.That(shaking / seconds > 0.02 && shaking / seconds < 0.2, $"на пике трясёт {100 * shaking / seconds:0} % времени");
    bool quiet = true;
    for (double t = season.End; t < season.End + 20 * SeasonSpan.Day; t += 7) quiet &= GroundRules.Tremor(season, t, 1) == 0 && GroundRules.Tremor(SeasonSpan.At(o, t), t, 1) == 0;
    Report.That(quiet, "толчок вне сезона");
    Report.That(GroundRules.TremorAt(0) == 1 && GroundRules.TremorAt(100000) == 0, "толчки чувствуются не до 100 км");

    // Качание: не больше заданного и десятой доли тяжести, в среднем ноль, дальше 15 км нет.
    double strongest = 0, sumEast = 0, sumNorth = 0;
    for (double t = 1e9; t < 1e9 + 1000; t += 0.02)
    {
        GroundRules.Sway(t, 1, 0, 5, gravity, out double e, out double n);
        strongest = Math.Max(strongest, Math.Sqrt(e * e + n * n));
        sumEast += e * 0.02;
        sumNorth += n * 0.02;
    }
    Report.That(strongest <= 0.1 * gravity + 1e-9 && strongest > 0.05 * gravity, $"качание {strongest:0.00} м/с2 при тяжести {gravity:0.00}");
    Report.That(Math.Abs(sumEast) < 0.1 && Math.Abs(sumNorth) < 0.1, "качание сносит аппарат в сторону");
    GroundRules.Sway(1e9, 1, 15000, 5, gravity, out double farEast, out double farNorth);
    Report.That(farEast == 0 && farNorth == 0, "аппарат качает дальше 15 км от вулкана");

    double belt = GroundRules.Rumble(1, 0, 283000, 0), rim = GroundRules.Rumble(1, 0, 10000, 0);
    Report.That(belt > 0.05 && belt < rim / 2, $"гул в поясе {belt:0.00}, у вулкана {rim:0.00}");
    Report.That(GroundRules.Rumble(0, 0, 0, 0) == 0 && GroundRules.Rumble(1, 1, 0, 20000) == 0 && GroundRules.Rumble(1, 1, 0, 0) <= 1, "гул вне сезона или высоко в небе");
});

Report.Section("Чёрная стена: время, край, накрытие", () =>
{
    IgniOrbit o = OrbitFromConfig();
    int walls = 0, gap = 0, longest = 0;
    var years = new List<long>();
    for (long n = 0; n < 2000; n++)
    {
        SeasonSpan s = SeasonSpan.At(o, n * o.Period);
        if (!WallRules.Happens(n))
        {
            longest = Math.Max(longest, ++gap);
            bool none = double.IsNaN(WallRules.Launch(s));
            for (double t = s.Start; t < s.End; t += 3000)
                none &= WallRules.Front(s, t) < 0 && WallRules.Quiet(s, t) == 0 && WallRules.Sunk(s, t) == 0 && WallRules.Cover(s, t, 0, 20000, 0) == 0;
            Report.That(none, $"год {n}: стены нет, а следы её есть");
            continue;
        }
        gap = 0;
        walls++;
        if (n < 20) years.Add(n);
        double silence = WallRules.Silence(s), over = WallRules.Over(s);
        Report.That(silence > s.Start && over + WallRules.RegrowTime < s.End, $"год {n}: стена не внутри сезона");
        Report.That(s.Strength(silence) > 0.8 * s.Strength(s.Peak) && s.Strength(over) > 0.8 * s.Strength(s.Peak), $"год {n}: стена не в разгар сезона");
    }
    Report.That(walls is 1333 or 1334, $"стена в {walls} сезонах из 2000, решено два из трёх");
    Report.That(longest <= 2, $"без стены {longest} сезонов подряд, больше двух быть не должно");
    Console.WriteLine($"    стена в {walls / 20.0:0.0} % лет, самый долгий перерыв {longest}; тишина от начала игры, ч: " + string.Join(", ", years.Take(6).Select(n => (WallRules.Silence(SeasonSpan.At(o, n * o.Period)) / 3600).ToString("0.00", CultureInfo.InvariantCulture))));
    if (years.Count == 0) return;

    SeasonSpan season = SeasonSpan.At(o, years[^1] * o.Period);
    double quietAt = WallRules.Silence(season), launch = WallRules.Launch(season), end = WallRules.Over(season);
    Report.That(Math.Abs(launch - quietAt - 120) < 1e-6, "от тишины до падения столба не две минуты");
    Report.That(WallRules.Front(season, launch - 1) < 0 && WallRules.Front(season, end + 1) < 0, "туча есть до начала или после конца");
    // Направления по кругу: языки разные.
    var ways = Enumerable.Range(0, 72).Select(i => i * Math.PI / 36).ToArray();
    Report.That(ways.All(a => double.IsNaN(WallRules.Arrival(season, a, 100000))), "край приходит за 100 км");
    // На склон туча выходит, когда столба уже нет.
    Report.That(ways.All(a => WallRules.Sunk(season, WallRules.Arrival(season, a, 9000)) == 1), "туча вышла из кратера, а столб ещё стоит");
    // Языки: на 50 км туча приходит в разные стороны в разное время, но дальше по пути всегда позже.
    var at50 = ways.Select(a => WallRules.Arrival(season, a, 50000) - launch).ToArray();
    Report.That(at50.Max() - at50.Min() is > 100 and < 350 && at50.All(t => t is > 380 and < 720), $"языки на 50 км: приход от {at50.Min():0} до {at50.Max():0} с");
    foreach (double a in ways)
        for (double d = 500; d < 130000; d += 500)
            if (WallRules.Along(season.Year, a, d) <= WallRules.Along(season.Year, a, d - 500)) Report.That(false, $"язык заворачивается в {d / 1000} км");
    Console.WriteLine($"    на 50 км туча приходит через {at50.Min():0}-{at50.Max():0} с после падения столба");
    Report.That(WallRules.Quiet(season, quietAt + WallRules.HushTime) == 1 && WallRules.Sunk(season, launch) == 0, "столб падает до тишины");
    Report.That(WallRules.Quiet(season, end + WallRules.WakeTime + 1) == 0 && WallRules.Sunk(season, end + WallRules.RegrowTime + 1) == 0, "после стены не всё вернулось");

    foreach (double d in new[] { 0.0, 9000, 30000, 60000, 90000 })
    {
        double arrival = WallRules.Arrival(season, 1, d), inside = 0;
        if (double.IsNaN(arrival)) continue;
        for (double t = quietAt - 60; t < end + 700; t += 1)
        {
            double cover = WallRules.Cover(season, t, 1, d, 2);
            if (cover > 0.5) inside++;
            if (cover > 0 && t < arrival) Report.That(false, $"{d / 1000} км: накрыло раньше прихода края");
        }
        Report.That(inside > 120 && inside <= 280, $"{d / 1000} км: внутри {inside:0} с, по расчёту до 200");
    }
    // Пепел: ложится за кольцом, не дальше пути стены, и к концу сезона пропадает.
    Report.That(WallRules.AshFront(season, launch - 1) == 0 && WallRules.AshAmount(season, launch - 1) == 0, "пепел раньше стены");
    Report.That(WallRules.AshFront(season, launch + 400) == 30000 && WallRules.AshAmount(season, launch + 400) == 1, "пепел отстаёт не на полкольца");
    Report.That(WallRules.AshFront(season, end + 700) == WallRules.Range, "после стены пепел не на всём её пути");
    Report.That(WallRules.AshAmount(season, season.End - 1) < 0.01 && WallRules.AshAmount(season, season.End + 1) == 0, "пепел остаётся после сезона");
    double tallest = 0, before = 0, jump = 0, beforeSunk = 0;
    for (double t = quietAt - 60; t < end + 700; t += 1)
    {
        double front = WallRules.Front(season, t);
        for (double d = 0; d < 130000; d += 500)
        {
            double a = t % 6;
            tallest = Math.Max(tallest, WallRules.Height(front, WallRules.Along(season.Year, a, d), d));
            if (WallRules.Cover(season, t, a, d, 2000) > 0) Report.That(false, $"на 2 км над землёй накрыло, {d / 1000} км");
            if (d >= 100000 && WallRules.Cover(season, t, a, d, 0) > 0) Report.That(false, $"накрыло в {d / 1000} км от вулкана");
        }
        double quiet = WallRules.Quiet(season, t), sunk = WallRules.Sunk(season, t);
        jump = Math.Max(jump, Math.Max(Math.Abs(quiet - before), Math.Abs(sunk - beforeSunk)));
        before = quiet;
        beforeSunk = sunk;
    }
    Report.That(tallest > 700 && tallest <= WallRules.Top, $"высота тучи {tallest:0} м");
    // Жар и рёв: за минуту обшивка проходит предел солнечных панелей в 1200 К, выше жара тучи не греет.
    double skin = 400;
    for (int i = 0; i < 3000; i++) skin = WallRules.Warm(skin, 1, 0.02);
    Report.That(skin > 1200 && skin < WallRules.Heat, $"за минуту в туче обшивка {skin:0} К");
    Report.That(WallRules.Warm(1400, 1, 60) == 1400 && WallRules.Warm(400, 0, 60) == 400, "туча охлаждает горячее или греет снаружи");
    double half = launch + 400;
    // Край по счёту стены в 40 км, полоса - от 20; языки двигают эти места по земле.
    double Ground(double along)
    {
        double d = 0;
        while (WallRules.Along(season.Year, 1, d) < along) d += 100;
        return d;
    }
    Report.That(WallRules.Roar(season, half, 1, Ground(30000), 0) == 1 && WallRules.Roar(season, half, 1, Ground(56000), 0) == 0 && WallRules.Roar(season, quietAt + 60, 1, 9000, 0) == 0, "рёв: внутри 1, дальше 15 км и в тишине 0");
    // Пока вулкан молчит, не падают бомбы и не трясёт.
    int loud = 0;
    for (double t = quietAt + 1; t < end; t += 5)
    {
        if (GroundRules.Tremor(season, t, 1) > 0 && t > quietAt + WallRules.HushTime) loud++;
        for (int i = -10; i < 10; i++)
            if (GroundRules.Bomb(season, GroundRules.SlotOf(t), i, i, 1, out BombFall b) && b.Hit > quietAt && b.Hit < end) loud++;
    }
    Report.That(loud == 0, $"в тишине {loud} бомб и толчков");
    // Числа формы записаны и в шейдере: разойдутся - туча будет не там, где жжёт.
    string shader = File.ReadAllText(Path.Combine(root, "tools", "LavaShader", "Assets", "KerbIgni", "Wall.shader"));
    foreach (var (name, value) in new[] { ("TOP", WallRules.Top), ("BODY", WallRules.Body), ("RANGE", WallRules.Range) })
        Report.That(shader.Contains($"#define {name} {value:0}.0"), $"Wall.shader: {name} не {value:0}");
    Report.That(jump < 0.2, $"тишина или столб скачут на {jump:0.00} за секунду");
    string shape = File.ReadAllText(Path.Combine(root, "tools", "LavaShader", "Assets", "KerbIgni", "WallShape.cginc"));
    Report.That(shape.Contains("#define TONGUE " + WallRules.Tongue.ToString(CultureInfo.InvariantCulture)), "WallShape.cginc: TONGUE не тот");
});

Report.Section("Отправка отчётов и отзывов", () =>
{
    const string form = "https://docs.google.com/forms/d/e/ABC/viewform", post = "https://docs.google.com/forms/d/e/ABC/formResponse";
    Report.That(FeedbackPost.Endpoint(form) == post, "адрес приёма из адреса формы");
    Report.That(FeedbackPost.Endpoint(form + "?usp=pp_url&hl=ru") == post, "параметры адреса не отброшены");
    Report.That(FeedbackPost.Endpoint("") == "" && FeedbackPost.Endpoint("https://example.com/viewform") == "", "без формы или на чужой сайт адреса быть не должно");

    KeyValuePair<string, string> Field(string key, string value) => new(key, value);
    Report.That(FeedbackPost.Body(new[] { Field("entry.1", "a b&c=d+"), Field("entry.2", ""), Field("", "x"), Field("entry.3", "да\n") })
        == "entry.1=a%20b%26c%3Dd%2B&entry.3=%D0%B4%D0%B0%0A", "тело запроса: кодирование или пустые поля");
    // «я» кодируется шестью знаками; 40 000 букв длиннее предела EscapeDataString.
    Report.That(FeedbackPost.Body(new[] { Field("e", new string('я', 40000)) }).Length == 2 + 6 * 40000, "длинный текст кодируется не целиком");
    Report.That(FeedbackPost.Body(new[] { Field("e", new string('a', 15999) + "\U0001F680") }).EndsWith("%F0%9F%9A%80"), "эмодзи на границе куска разрезан");

    string[] log =
    {
        "[LOG 10:00:00.000] чужая строка",
        "[LOG 10:00:01.000] [KerbIgni] загружен",
        "[EXC 10:00:02.000] NullReferenceException: boom",
        "\tKerbIgni.Foo.Bar ()",
        "[LOG 10:00:03.000] снова чужая",
        "  чужое продолжение",
        "[ERR 10:00:04.000] [KerbIgni] сбой",
        "[ERR 10:00:05.000] [KerbIgni] сбой",
        "[ERR 10:00:06.000] [KerbIgni] сбой",
        @"[LOG 10:00:07.000] [KerbIgni] записано в C:\Users\Ivan Petrov\Desktop\a.txt",
    };
    string got = LogExcerpt.Build(log, "Ivan Petrov");
    Report.That(got == "[LOG 10:00:01.000] [KerbIgni] загружен\n[EXC 10:00:02.000] NullReferenceException: boom\n\tKerbIgni.Foo.Bar ()\n"
        + "[ERR 10:00:04.000] [KerbIgni] сбой\n(повторов: 2)\n" + @"[LOG 10:00:07.000] [KerbIgni] записано в C:\Users\<user>\Desktop\a.txt",
        "выжимка лога: свои строки и исключения, повторы, имя - получено «" + got + "»");
    Report.That(LogExcerpt.Build(new[] { "[KerbIgni] первая", "[KerbIgni] вторая" }, null, 22) == "[KerbIgni] вторая", "длиннее предела: не конец целыми строками");
    Report.That(LogExcerpt.Anonymize("/home/sergey/ksp; user=Sergey", "Sergey") == "/home/<user>/ksp; user=<user>", "путь Linux и имя вне пути");
    Report.That(LogExcerpt.Anonymize("open pc", "pc") == "open pc", "короткое имя вырезает куски слов");

    const int open = RatingPolicy.Open;
    Report.That(!RatingPolicy.ShouldAsk(4, open, 0, 0) && RatingPolicy.ShouldAsk(5, open, 0, 0), "первый раз оценку просят с 5-го запуска");
    Report.That(!RatingPolicy.ShouldAsk(14, open, 1, 5) && RatingPolicy.ShouldAsk(15, open, 1, 5), "после «Не сейчас» снова через 10 запусков");
    Report.That(!RatingPolicy.ShouldAsk(500, open, 3, 50), "спрашивают больше трёх раз");
    Report.That(!RatingPolicy.ShouldAsk(100, RatingPolicy.Rated, 1, 10) && !RatingPolicy.ShouldAsk(100, RatingPolicy.Declined, 1, 10), "спрашивают оценившего или отказавшегося");

    // Форма задана целиком или не задана вовсе: с адресом без номеров полей отчёт ушёл бы пустым и считался бы отправленным.
    string page = code["FeedbackPage.cs"];
    var constants = Regex.Matches(page, @"\b(Re(?:port|view)(?:Form|\w*Entry)) =\s*""([^""]*)""").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
    foreach (var (kind, fields) in new[] { ("Report", 6), ("Review", 4) })
    {
        var entries = constants.Where(c => c.Key.StartsWith(kind) && c.Key.EndsWith("Entry")).ToList();
        Report.That(entries.Count == fields, $"{kind}: номеров полей {entries.Count}, а должно быть {fields}");
        string url = constants.GetValueOrDefault(kind + "Form");
        if (url == "") Report.That(entries.All(e => e.Value == ""), $"{kind}: номера полей есть, а адреса формы нет");
        else
        {
            Report.That(url != null && FeedbackPost.Endpoint(url) != "", $"{kind}: адрес должен быть вида https://docs.google.com/forms/.../viewform");
            foreach (var e in entries) Report.That(Regex.IsMatch(e.Value, @"^entry\.\d+$"), $"{e.Key}: не номер поля вида entry.123");
            Report.That(entries.Select(e => e.Value).Distinct().Count() == entries.Count, $"{kind}: номера полей повторяются");
        }
    }

    // SECURITY-CHECKS.md: в сеть мод выходит только со страницы отправки, а в браузер открывает только зашитый https.
    // Ссылки тянутся из сырого текста: в очищенном от комментариев «//» внутри строки обрывает её.
    foreach (string file in Files(source, "*.cs"))
    {
        string name = Path.GetFileName(file), raw = File.ReadAllText(file);
        if (name != "FeedbackPage.cs")
            Report.That(!Regex.IsMatch(raw, @"\bUnityWebRequest\b|\bWebClient\b|\bHttpClient\b|\bSystem\.Net\b|\bWWWForm\b|new WWW\b"), name + ": обращение к сети вне FeedbackPage (AGENTS.md, «Отправка данных через интернет»)");
        foreach (Match m in Regex.Matches(raw, @"Application\.OpenURL\(([^)]*)\)"))
            Report.That(m.Groups[1].Value.StartsWith("\"https://"), name + ": в OpenURL только зашитый https");
        Report.That(!Regex.IsMatch(raw, @"\bBinaryFormatter\b|\bProcess\.Start\b|\bAssembly\.Load(From|File)?\("), name + ": запуск программ и загрузка сборок в моде запрещены");
    }
});

Report.Section("Версия выпуска", () =>
{
    // Версия записана дважды: в DLL из props и для CKAN из .version. Разойдясь, они выпустили бы архив под чужим номером.
    string props = File.ReadAllText(Path.Combine(root, "plugin", "Directory.Build.props"));
    string built = Regex.Match(props, "<Version>([^<]+)</Version>").Groups[1].Value;
    using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(mod, "KerbIgni.version")));
    var v = json.RootElement.GetProperty("VERSION");
    string shown = $"{v.GetProperty("MAJOR")}.{v.GetProperty("MINOR")}.{v.GetProperty("PATCH")}";
    Report.That(shown == built, $"KerbIgni.version называет {shown}, а Directory.Build.props - {built}");
});

Report.Section("Собранный плагин", () =>
{
    string dll = Path.Combine(source, "bin", "Release", "net472", "KerbIgni.dll");
    if (!File.Exists(dll)) { Report.Skip("плагин не собран: dotnet build -c Release"); return; }
    if (Files(source, "*.cs").Any(f => File.GetLastWriteTimeUtc(f) > File.GetLastWriteTimeUtc(dll)))
        Report.Skip("код новее сборки, проверена прежняя сборка");
    string managed = Managed();
    if (managed == null) { Report.Skip("не найдена папка игры"); return; }
    string harmony = Path.Combine(managed, "..", "..", "GameData", "000_Harmony");
    AppDomain.CurrentDomain.AssemblyResolve += (_, e) =>
    {
        string file = new AssemblyName(e.Name).Name + ".dll";
        string path = new[] { managed, harmony }.Select(d => Path.GetFullPath(Path.Combine(d, file))).FirstOrDefault(File.Exists);
        return path == null ? null : Assembly.LoadFrom(path);
    };
    Assembly plugin = Assembly.LoadFrom(dll);
    const BindingFlags any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    // Срок жизни кербонавта: 4 минуты в зените, 10 при 45 градусах, 15 при 20 и ниже, без скачков (DEVELOPMENT.md §6).
    MethodInfo life = plugin.GetType("KerbIgni.KerbalHeat", true).GetMethod("Life", any);
    Report.That(life != null, "нет KerbalHeat.Life");
    if (life != null)
    {
        double Life(double sun) => (double)life.Invoke(null, new object[] { sun });
        foreach (var (sun, seconds) in new[] { (90.0, 240.0), (45.0, 600.0), (20.0, 900.0), (0.0, 900.0) })
            Report.That(Math.Abs(Life(sun) - seconds) < 0.5, $"солнце {sun} градусов: срок {Life(sun):0} с, по спецификации {seconds}");
        for (double s = 0; s < 90; s += 0.5)
            Report.That(Life(s + 0.5) <= Life(s) + 1e-9 && Life(s) - Life(s + 0.5) < 10, $"срок скачет или растёт у {s} градусов");
    }

    // На этот метод опираются столб, толчки и наука сезона.
    MethodInfo strength = plugin.GetType("KerbIgni.Season", true).GetMethod("Strength", any, new[] { typeof(double) });
    Report.That(strength?.ReturnType == typeof(double), "нет Season.Strength(double)");

    // Наука сезона (этап 15) спрашивает у глыбы место и свежесть.
    Type boulder = plugin.GetType("KerbIgni.HotBoulder", true);
    foreach (string m in new[] { "Known", "Nearest", "Freshness", "Position", "Body", "Latitude", "Longitude", "Fell" })
        Report.That(boulder.GetMember(m, any).Length > 0, "нет HotBoulder." + m);

    // Ось и знак покачивания: те же углы через методы самой игры, как в CelestialBody.CBUpdate и GetLatitudeAndLongitude.
    IgniOrbit o = OrbitFromConfig();
    Type frame = Assembly.LoadFrom(Path.Combine(managed, "Assembly-CSharp.dll")).GetType("Planetarium+CelestialFrame", true);
    object Frame(string method, double a, double b, double c)
    {
        object[] all = { a, b, c, Activator.CreateInstance(frame) };
        frame.GetMethod(method, any).Invoke(null, all);
        return all[3];
    }
    object orbital = Frame("OrbitalFrame", o.Node, o.Inclination, o.Argument);
    double[] Xyz(object v) => new[] { "x", "y", "z" }.Select(n => (double)v.GetType().GetField(n).GetValue(v)).ToArray();
    double[] ox = Xyz(frame.GetField("X").GetValue(orbital)), oy = Xyz(frame.GetField("Y").GetValue(orbital));
    MethodInfo toLocal = frame.GetMethods(any).Single(m => m.Name == "WorldToLocal" && m.GetParameters().Length == 1);
    for (int i = 0; i < 40; i++)
    {
        double ut = o.Period * i / 12.7, mean = 2 * Math.PI * ut / o.Period, e = mean;
        for (int k = 0; k < 50; k++) e = mean + o.Eccentricity * Math.Sin(e);
        double nu = 2 * Math.Atan(Math.Sqrt((1 + o.Eccentricity) / (1 - o.Eccentricity)) * Math.Tan(e / 2));
        double[] sun = ox.Zip(oy, (x, y) => -(x * Math.Cos(nu) + y * Math.Sin(nu))).ToArray();
        object body = Frame("PlanetaryFrame", 0, 90, (o.InitialRotation + 360 * ut / o.Period) % 360);
        double[] local = Xyz(toLocal.Invoke(body, new[] { Activator.CreateInstance(toLocal.GetParameters()[0].ParameterType, sun[0], sun[1], sun[2]) }));
        double lat = Math.Asin(local[2]) * 180 / Math.PI, lon = Math.Atan2(local[1], local[0]) * 180 / Math.PI;
        o.SubsolarPoint(ut, out double myLat, out double myLon);
        Report.That(Math.Abs(lat - myLat) < 1e-6 && Math.Abs(IgniOrbit.Wrap(lon - myLon)) < 1e-6,
            $"{ut / 21600:0.0} суток: Кербол над {myLat:0.00}, {myLon:0.00}, а по коду игры над {lat:0.00}, {lon:0.00}");
    }

    // Kerb Navigator находит эти имена строками: переименование молча убрало бы вкладку «Игни».
    void Has(string type, params string[] members)
    {
        Type t = plugin.GetType("KerbIgni." + type);
        Report.That(t != null, "для Kerb Navigator нет класса " + type);
        if (t != null) foreach (string m in members) Report.That(t.GetMember(m, any).Length > 0, $"для Kerb Navigator нет {type}.{m}");
    }
    Has("AtmoTuner", "Instance", "Ready", "Draw", "DrawButtons");
    Has("SurfaceTuner", "Instance", "Ready", "Draw", "DrawButtons", "Opened");
    Has("VolcanoTuner", "Instance", "Ready", "Draw", "DrawCrystals", "DrawFountains", "DrawButtons");
    Has("IgniWindow", "NavigatorReplaces");

    string other = Path.Combine(relic, "plugin", "src", "KerbRelic.Plugin", "bin", "Release", "net472", "KerbRelic.dll");
    if (!File.Exists(other)) { Report.Skip("KerbRelic не собран, связь с ним не проверена"); return; }
    Type site = Assembly.LoadFrom(other).GetType("KerbRelic.RuinsSite");
    foreach (var (name, type) in new[] { ("Chosen", typeof(bool)), ("Latitude", typeof(double)), ("Longitude", typeof(double)) })
        Report.That(site?.GetField(name, BindingFlags.Static | BindingFlags.Public)?.FieldType == type, $"в KerbRelic нет поля RuinsSite.{name} ({type.Name}): Игни поставит камни на корабль");
});

Report.Section("Концы строк, кодировка, тире", () =>
{
    var files = new[] { "*.cs", "*.cfg", "*.csproj", "*.props", "*.csv" }.SelectMany(m => Files(mod, m).Concat(Files(Path.Combine(root, "plugin"), m))
        .Concat(Files(Path.Combine(root, "tools", "MapGen"), m)).Concat(Files(Path.Combine(root, "tools", "Checks"), m)));
    foreach (string f in files.Concat(Directory.GetFiles(root, "*.md")).Concat(Files(Path.Combine(root, "plugin"), "*.md")))
    {
        byte[] b = File.ReadAllBytes(f);
        Report.That(Array.IndexOf(b, (byte)13) < 0, Rel(f) + ": концы строк CRLF, нужно LF");
        Report.That(b.Length < 3 || b[0] != 0xEF || b[1] != 0xBB, Rel(f) + ": BOM в начале файла");
        Report.That(b.AsSpan().IndexOf(new byte[] { 0xE2, 0x80, 0x94 }) < 0, Rel(f) + ": длинное тире");
    }
});

Report.Section("Проезды в россыпях", () =>
{
    // Полуширина подобрана на глаз по виду сверху: смена шума или шага легко оставила бы землю без проездов или без камней.
    var random = new Random(1);
    int points = 20000, inLane = 0, blocked = 0;
    for (int i = 0; i < points; i++)
    {
        double z = random.NextDouble() * 2 - 1, a = random.NextDouble() * 2 * Math.PI, r = Math.Sqrt(1 - z * z);
        double x = 180000 * r * Math.Cos(a), y = 180000 * r * Math.Sin(a), h = 180000 * z;
        if (ScatterLanes.Blocks(x, y, h, 0)) inLane++;
        if (ScatterLanes.Blocks(x, y, h, 3)) blocked++;
    }
    Report.That(inLane > points * 0.3 && inLane < points * 0.55, $"проезды занимают {100.0 * inLane / points:F0} % земли, ждали 30-55");
    Report.That(blocked > inLane && blocked < points * 0.7, $"камню в 3 м нет места на {100.0 * blocked / points:F0} % земли, ждали не больше 70");
});

Console.WriteLine(Report.Errors == 0 ? "\nОшибок нет." : $"\nОшибок: {Report.Errors}.");
return Report.Errors == 0 ? 0 : 1;

IEnumerable<string> ScanKinds() => Regex.Matches(code["ScanTarget.cs"], @"\b\w+ = ""(KerbIgni\w+)""").Select(m => m.Groups[1].Value);

// Орбита из Igni.cfg. Период игра считает из полуоси и тяготения Кербола: 1.1723328e18 м3/с2.
IgniOrbit OrbitFromConfig()
{
    Cfg body = configs["mod/KerbIgni/Config/Igni.cfg"].All().First(x => x.Name == "Body");
    Cfg orbit = body.Nodes.Single(n => n.Name == "Orbit"), properties = body.Nodes.Single(n => n.Name == "Properties");
    double Number(Cfg node, string key) => double.Parse(node.Get(key), CultureInfo.InvariantCulture);
    return new IgniOrbit
    {
        Period = 2 * Math.PI * Math.Sqrt(Math.Pow(Number(orbit, "semiMajorAxis"), 3) / 1.1723328e18),
        Eccentricity = Number(orbit, "eccentricity"), Inclination = Number(orbit, "inclination"),
        Node = Number(orbit, "longitudeOfAscendingNode"), Argument = Number(orbit, "argumentOfPeriapsis"),
        MeanAnomaly = Number(orbit, "meanAnomalyAtEpoch"), Epoch = Number(orbit, "epoch"),
        InitialRotation = Number(properties, "initialRotation")
    };
}

// Только строки-комментарии: ссылка внутри строки кода остаётся целой.
static string StripComments(string path) => string.Join("\n", File.ReadLines(path).Where(l => !l.TrimStart().StartsWith("//")));

static string FindRoot()
{
    foreach (string start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
            if (Directory.Exists(Path.Combine(d.FullName, "mod", "KerbIgni"))) return d.FullName;
    throw new Exception("не найден корень проекта: запустите из него или укажите --root");
}

string Managed()
{
    string game = @"C:\Program Files (x86)\Steam\steamapps\common\Kerbal Space Program", local = Path.Combine(root, "KSP.local.props");
    if (File.Exists(local))
    {
        Match m = Regex.Match(File.ReadAllText(local), "<KSPRoot[^>]*>([^<]+)</KSPRoot>");
        if (m.Success) game = m.Groups[1].Value.Trim();
    }
    string path = Path.Combine(game, "KSP_x64_Data", "Managed");
    return Directory.Exists(path) ? path : null;
}

using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;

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
string[] languages = { "en-us", "ru", "pl", "de", "fr", "es-es", "it", "pt-br", "ja", "zh-cn" };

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
            else Report.That(Regex.IsMatch(arg, @"^(""Tab"" \+ |key \+ ""(Title|Text)""|key, label|axis < 0 \? field : field \+ axis, label)"),
                $"{file}: проверка не понимает ключ в Loc.{m.Groups[1].Value}({arg}");
        }

    string window = code["IgniWindow.cs"];
    foreach (Match e in Regex.Matches(window, @"enum \w+ \{([^}]*)\}"))
        foreach (string item in e.Groups[1].Value.Split(',')) used.Add("#LOC_KerbIgni_Story_Tab" + item.Trim());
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

Console.WriteLine(Report.Errors == 0 ? "\nОшибок нет." : $"\nОшибок: {Report.Errors}.");
return Report.Errors == 0 ? 0 : 1;

IEnumerable<string> ScanKinds() => Regex.Matches(code["ScanTarget.cs"], @"\b\w+ = ""(KerbIgni\w+)""").Select(m => m.Groups[1].Value);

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

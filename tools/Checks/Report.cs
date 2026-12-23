// Итог по разделам: раздел без ошибок - одна строка, с ошибками - каждая отдельно.
static class Report
{
    static string _name;
    static int _checked;
    static readonly List<string> Found = new(), Skipped = new();
    public static int Errors { get; private set; }

    public static void Section(string name, Action body)
    {
        _name = name;
        _checked = 0;
        Found.Clear();
        Skipped.Clear();
        try { body(); }
        // Сломанный файл не должен прятать остальные разделы.
        catch (Exception e) { Found.Add("раздел не дошёл до конца: " + e.Message); }
        // Раздел, который ничего не нашёл для проверки, зелёным быть не может: так молчал бы после переименования папки.
        if (_checked == 0 && Found.Count == 0 && Skipped.Count == 0) Found.Add("ничего не проверено");
        Errors += Found.Count;
        Console.WriteLine($"{(Found.Count > 0 ? "✗" : Skipped.Count > 0 ? "-" : "✓")} {_name}: проверено {_checked}, ошибок {Found.Count}");
        foreach (string s in Skipped) Console.WriteLine("    пропущено: " + s);
        foreach (string s in Found.Take(20)) Console.WriteLine("    " + s);
        if (Found.Count > 20) Console.WriteLine($"    ... и ещё {Found.Count - 20}");
    }

    public static void That(bool ok, string error)
    {
        _checked++;
        if (!ok) Found.Add(error);
    }

    public static void Skip(string why) => Skipped.Add(why);
}

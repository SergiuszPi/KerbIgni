using System.Text.RegularExpressions;

// Разбор конфигов игры: узлы, значения, комментарии. Правила - как у ConfigNode: «//» обрывает и значение.
sealed class Cfg
{
    public string Name;
    public readonly List<Cfg> Nodes = new();
    public readonly List<(string Key, string Value, int Line)> Values = new();

    public string Get(string key) => Values.FirstOrDefault(v => v.Key == key).Value;

    public IEnumerable<Cfg> All()
    {
        yield return this;
        foreach (Cfg child in Nodes)
            foreach (Cfg deeper in child.All()) yield return deeper;
    }

    public static Cfg Read(string path)
    {
        var root = new Cfg { Name = "" };
        var stack = new Stack<Cfg>();
        stack.Push(root);
        string pending = null;
        int n = 0;
        foreach (string raw in File.ReadLines(path))
        {
            n++;
            int comment = raw.IndexOf("//", StringComparison.Ordinal);
            string line = (comment < 0 ? raw : raw.Substring(0, comment)).Trim();
            if (line.Length == 0) continue;
            int eq = line.IndexOf('=');
            if (eq > 0)
            {
                stack.Peek().Values.Add((line.Substring(0, eq).Trim(), line.Substring(eq + 1).Trim(), n));
                continue;
            }
            foreach (string part in Regex.Split(line, "([{}])"))
            {
                string word = part.Trim();
                if (word.Length == 0) continue;
                if (word == "{")
                {
                    if (pending == null) throw new Exception($"{Path.GetFileName(path)}:{n}: скобка без имени узла");
                    var node = new Cfg { Name = pending };
                    stack.Peek().Nodes.Add(node);
                    stack.Push(node);
                    pending = null;
                }
                else if (word == "}")
                {
                    if (stack.Count == 1) throw new Exception($"{Path.GetFileName(path)}:{n}: лишняя закрывающая скобка");
                    stack.Pop();
                }
                else pending = word;
            }
        }
        if (stack.Count != 1) throw new Exception($"{Path.GetFileName(path)}: не закрыт узел {stack.Peek().Name}");
        return root;
    }
}

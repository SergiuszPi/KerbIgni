using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace KerbIgni
{
    /// <summary>
    /// Копия сохранений при первом запуске с Игни (решено автором 2027-01-01). Новое тело сдвигает номера тел планетных
    /// модов, и принятые по ним контракты указывают не туда (DEVELOPMENT.md §7). Совет о копии в README помогает только
    /// тому, кто его прочитал, а через CKAN мод ставят, не открывая. Без Unity: проверяется в tools/Checks.
    /// </summary>
    internal static class SaveBackup
    {
        public const string CopyName = "before_KerbIgni.sfs";
        public const int Games = 5;
        private const string SaveName = "persistent.sfs";

        /// <summary>
        /// Копирует persistent.sfs в <see cref="CopyName"/> в пяти играх, в которые играли позже всего, и возвращает их
        /// имена. Существующую копию не перезаписывает. Игру, записанную уже с Игни, пропускает: это была бы копия не «до».
        /// <paramref name="failed"/> зовётся на каждую игру, которую не удалось прочитать или скопировать.
        /// </summary>
        public static List<string> Make(string saves, Action<string> failed)
        {
            var done = new List<string>();
            if (!Directory.Exists(saves)) return done;
            var games = Directory.GetDirectories(saves)
                // Папки самой игры с обучением и сценариями: карьеры игрока в них нет.
                .Where(d => !IsStock(Path.GetFileName(d)) && File.Exists(Path.Combine(d, SaveName)))
                .OrderByDescending(d => File.GetLastWriteTimeUtc(Path.Combine(d, SaveName)));
            foreach (string game in games)
            {
                if (done.Count == Games) break;
                string source = Path.Combine(game, SaveName), copy = Path.Combine(game, CopyName);
                try
                {
                    if (File.Exists(copy) || SeenIgni(source)) continue;
                    File.Copy(source, copy, false);
                    done.Add(Path.GetFileName(game));
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    failed(Path.GetFileName(game) + ": " + e.Message);
                }
            }
            return done;
        }

        private static bool IsStock(string name)
            => name.Equals("training", StringComparison.OrdinalIgnoreCase) || name.Equals("scenarios", StringComparison.OrdinalIgnoreCase);

        // Орбита у Игни (пишет Kopernicus) или сам мод в списке сборок. Просто «Igni» искать нельзя: это и EngineIgnited.
        private static bool SeenIgni(string file) => File.ReadLines(file).Select(l => l.Trim())
            .Any(l => l == "IDENT = Igni" || l.StartsWith("KerbIgni = ", StringComparison.Ordinal) || l.StartsWith("KerbIgni v", StringComparison.Ordinal));
    }
}

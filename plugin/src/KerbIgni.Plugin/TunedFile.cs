using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Сохранённые числа панелей (2026-12-17): панели остаются в релизе, и числа, которые игрок записал кнопкой,
    /// применяются при запуске сами. Раньше файлы *_tuned.txt только писались и читались лишь при открытой панели
    /// (DEVELOPMENT.md §9). Формат у всех один: строки «ключ = значение».
    /// </summary>
    internal static class TunedFile
    {
        /// <summary>
        /// Версия смысла чисел в файлах панелей (2026-12-17). Растёт, когда меняется то, что ползунок значит: единицы,
        /// база в коде, карта цвета под множителями. Файл с другой версией не применяется (в журнал идёт строка):
        /// иначе число, записанное на старой базе, дало бы другую картину. Файлы вулканов и фонтанов до 2026-12-17
        /// (множители) версии не имели; атмосфера Scatterer записывается его собственными числами и версии не имеет.
        /// </summary>
        public const int Format = 2;

        public static string Path(string file) => LavaAssets.Data + file;

        /// <summary>Строка версии, с которой начинается записываемый файл.</summary>
        public static string Header => "Version = " + Format + "\n";

        /// <summary>Пары ключ - значение файла или пустой словарь, если файла нет.</summary>
        public static Dictionary<string, string> Read(string file)
        {
            var values = new Dictionary<string, string>();
            string path = Path(file);
            if (!File.Exists(path)) return values;
            foreach (string line in File.ReadAllLines(path))
            {
                string[] pair = line.Split('=');
                if (pair.Length == 2) values[pair[0].Trim()] = pair[1].Trim();
            }
            return values;
        }

        /// <summary>Как Read, но только файл текущей версии; иначе пусто и строка в журнале.</summary>
        public static Dictionary<string, string> ReadCurrent(string file)
        {
            var values = Read(file);
            if (values.Count == 0) return values;
            string found;
            if (values.TryGetValue("Version", out found) && found == Format.ToString(CultureInfo.InvariantCulture)) return values;
            Debug.LogWarning("[KerbIgni] " + file + " записан на другой версии (" + (found ?? "без версии") + ", сейчас " + Format
                + "): числа не применены, удалите файл или запишите заново");
            return new Dictionary<string, string>();
        }

        public static bool TryFloat(string text, out float value)
            => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Один раз за запуск, в главном меню: применяет сохранённые числа вулканов, кристаллов, фонтанов и деталей.</summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class TuningLoader : MonoBehaviour
    {
        private void Start()
        {
            VolcanoTuner.LoadSaved();
            PartTuning.LoadSaved();
            Destroy(gameObject);
        }
    }
}

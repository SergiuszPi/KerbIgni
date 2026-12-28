using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Настройки окна из панели под шестерёнкой (2026-12-28, образец - Kerb Navigator), общие для всех сохранений:
    /// отладка и место окна. Свой файл, а не *_tuned.txt: те игрок удаляет, чтобы вернуть вид планеты.
    /// </summary>
    internal static class Options
    {
        private const string FileName = "settings.txt";
        private const string DebugKey = "Debug", PlaceKey = "WindowPlace";

        private static readonly Dictionary<string, int> Values = new Dictionary<string, int>();
        private static bool _loaded;

        /// <summary>С отладкой в окне есть вкладка «Планета» с ползунками, как у Kerb Navigator.</summary>
        public static bool Debugging
        {
            get { return Get(DebugKey) != 0; }
            set
            {
                Set(DebugKey, value ? 1 : 0);
                Debug.Log("[KerbIgni] Отладка " + (value ? "включена" : "выключена"));
            }
        }

        public static WindowPlace Place
        {
            get { return WindowPlaces.From(Get(PlaceKey)); }
            set { Set(PlaceKey, (int)value); }
        }

        private static int Get(string key)
        {
            Load();
            return Values.TryGetValue(key, out int value) ? value : 0;
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                foreach (KeyValuePair<string, string> pair in TunedFile.Read(FileName))
                    if (int.TryParse(pair.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                        Values[pair.Key] = value;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[KerbIgni] " + FileName + " не прочитан: " + e.Message);
            }
        }

        private static void Set(string key, int value)
        {
            Load();
            Values[key] = value;
            var text = new StringBuilder();
            foreach (KeyValuePair<string, int> pair in Values)
                text.Append(pair.Key).Append(" = ").Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                File.WriteAllText(TunedFile.Path(FileName), text.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[KerbIgni] " + FileName + " не записан: " + e.Message);
            }
        }
    }
}

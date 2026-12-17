using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Случайное место развалин звездолёта (решено автором 2026-12-15, DEVELOPMENT.md §10). Список кандидатов в
    /// сумеречных долинах готовит генератор карт (PluginData/Igni_ruins.csv, широта и долгота карты), зерно лежит в
    /// PluginData/ruins_seed.txt и создаётся при первом запуске: у разных сохранений игрока место общее, а удалённый
    /// файл даёт новое. Выбор идёт в ModuleManagerPostLoad: Kopernicus читает тела на секунды позже (§7), так что
    /// широта и долгота успевают попасть в блок City2 тела Игни.
    /// Блока City2 с objectName = KerbIgniRuins в Igni.cfg пока нет (этап 5, модель): без него место лишь пишется в
    /// KSP.log и остаётся в Latitude и Longitude.
    /// </summary>
    public static class RuinsSite
    {
        private const string BodyName = "Igni", ObjectName = "KerbIgniRuins";

        /// <summary>Выбранное место в координатах игры, градусы. Chosen - false, пока ModuleManager не вызвал выбор.</summary>
        public static bool Chosen;
        public static double Latitude, Longitude;

        // Метод зовёт ModuleManager у каждой сборки: он публичный, статический и без параметров (§7).
        public static void ModuleManagerPostLoad()
        {
            try
            {
                Choose();
            }
            catch (Exception e)
            {
                // Падение здесь не должно остановить загрузку чужих модов.
                Debug.LogError("[KerbIgni] Место развалин не выбрано: " + e);
            }
        }

        private static void Choose()
        {
            string data = KSPUtil.ApplicationRootPath + "GameData/KerbIgni/PluginData/";
            string[] lines = File.Exists(data + "Igni_ruins.csv") ? File.ReadAllLines(data + "Igni_ruins.csv") : new string[0];
            // Первая строка - заголовок.
            int count = Math.Max(0, lines.Length - 1);
            if (count == 0)
            {
                Debug.LogError("[KerbIgni] Нет списка кандидатов для развалин: " + data + "Igni_ruins.csv");
                return;
            }

            int seed = ReadSeed(data + "ruins_seed.txt");
            int index = new System.Random(seed).Next(count);
            string[] fields = lines[index + 1].Split(',');
            double mapLat = double.Parse(fields[0], CultureInfo.InvariantCulture);
            double mapLon = double.Parse(fields[1], CultureInfo.InvariantCulture);
            // Карта зеркальна и сдвинута: игровая долгота = -90 минус долгота карты (§7).
            Latitude = mapLat;
            Longitude = -90 - mapLon;
            while (Longitude < -180) Longitude += 360;
            while (Longitude > 180) Longitude -= 360;
            Chosen = true;

            int written = 0;
            foreach (UrlDir.UrlConfig url in GameDatabase.Instance.GetConfigs("Kopernicus"))
                foreach (ConfigNode body in url.config.GetNodes("Body"))
                    if (body.GetValue("name") == BodyName) written += Write(body);
            Debug.Log("[KerbIgni] Развалины: кандидат " + (index + 1) + " из " + count + ", зерно " + seed
                + ", широта " + Latitude.ToString("0.###", CultureInfo.InvariantCulture)
                + ", долгота " + Longitude.ToString("0.###", CultureInfo.InvariantCulture)
                + " (карта " + mapLat.ToString("0.###", CultureInfo.InvariantCulture) + ", "
                + mapLon.ToString("0.###", CultureInfo.InvariantCulture) + "); блоков City2 обновлено: " + written);
        }

        // Зерно из файла; нет файла - новое случайное, записанное в него. Не записалось - живёт до конца запуска.
        private static int ReadSeed(string path)
        {
            int seed;
            if (File.Exists(path) && int.TryParse(File.ReadAllText(path).Trim(), NumberStyles.Integer,
                CultureInfo.InvariantCulture, out seed))
                return seed;
            seed = Guid.NewGuid().GetHashCode() & 0x7fffffff;
            try
            {
                File.WriteAllText(path, seed.ToString(CultureInfo.InvariantCulture) + "\n", new UTF8Encoding(false));
            }
            catch (IOException e)
            {
                Debug.LogWarning("[KerbIgni] Зерно развалин не записалось: " + e.Message);
            }
            return seed;
        }

        // Блоки City2 с нашим objectName на любой глубине узла тела; возвращает, сколько обновлено.
        private static int Write(ConfigNode node)
        {
            int written = 0;
            if (node.name == "City2" && node.GetValue("objectName") == ObjectName)
            {
                node.SetValue("lat", Latitude.ToString("R", CultureInfo.InvariantCulture), true);
                node.SetValue("lon", Longitude.ToString("R", CultureInfo.InvariantCulture), true);
                written++;
            }
            foreach (ConfigNode child in node.GetNodes()) written += Write(child);
            return written;
        }
    }
}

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
    /// файл даёт новое. Выбор идёт в ModuleManagerPostLoad. До 2026-12-17 широта и долгота писались в блок City2 тела
    /// Игни (модель .mu); решено строить звездолёт кодом (RuinsShip), блок City2 не нужен: место лишь пишется в KSP.log
    /// и остаётся в Latitude и Longitude.
    /// </summary>
    public static class RuinsSite
    {
        // Наибольший угол от подсолнечной точки, градусы: 90 - солнце на горизонте. 2026-12-22: в списке были точки до
        // 108 градусов, то есть с солнцем на 18 градусов под горизонтом, и корабля там не разглядеть.
        private const double MaxSunAngle = 92;

        /// <summary>Выбранное место в координатах игры, градусы. Chosen - false, пока ModuleManager не вызвал выбор.</summary>
        public static bool Chosen;
        public static double Latitude, Longitude;

        // Расстояние по поверхности от места развалин до точки, метры (формула гаверсинусов; высота не считается).
        public static double SurfaceDistance(double radius, double lat, double lon)
        {
            double p1 = lat * Math.PI / 180, p2 = Latitude * Math.PI / 180;
            double dp = p2 - p1, dl = (Longitude - lon) * Math.PI / 180;
            double a = Math.Sin(dp / 2) * Math.Sin(dp / 2) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
            return 2 * radius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
        }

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
            // Выбор сначала из всего списка: у кого место уже было светлым, оно не переезжает.
            if (SunAngle(lines[index + 1]) > MaxSunAngle)
            {
                var light = new System.Collections.Generic.List<int>();
                for (int i = 0; i < count; i++)
                    if (SunAngle(lines[i + 1]) <= MaxSunAngle) light.Add(i);
                if (light.Count > 0) index = light[new System.Random(seed).Next(light.Count)];
            }
            string[] fields = lines[index + 1].Split(',');
            double mapLat = double.Parse(fields[0], CultureInfo.InvariantCulture);
            double mapLon = double.Parse(fields[1], CultureInfo.InvariantCulture);
            // Карта зеркальна и сдвинута: игровая долгота = -90 минус долгота карты (§7).
            Latitude = mapLat;
            Longitude = -90 - mapLon;
            while (Longitude < -180) Longitude += 360;
            while (Longitude > 180) Longitude -= 360;
            Chosen = true;

            Debug.Log("[KerbIgni] Развалины: кандидат " + (index + 1) + " из " + count + ", зерно " + seed
                + ", широта " + Latitude.ToString("0.###", CultureInfo.InvariantCulture)
                + ", долгота " + Longitude.ToString("0.###", CultureInfo.InvariantCulture)
                + " (карта " + mapLat.ToString("0.###", CultureInfo.InvariantCulture) + ", "
                + mapLon.ToString("0.###", CultureInfo.InvariantCulture) + ")");
        }

        // Четвёртый столбец списка - theta_deg.
        private static double SunAngle(string line) => double.Parse(line.Split(',')[3], CultureInfo.InvariantCulture);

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
    }
}

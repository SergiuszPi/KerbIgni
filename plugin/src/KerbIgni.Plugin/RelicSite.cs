using System;
using System.Reflection;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Место звездолёта из мода KerbRelic (2026-12-23): звездолёт вынесен туда, а лежит пока на Игни, и ставить у него камни
    /// и фумаролы нельзя. KerbRelic не обязателен, ссылки на его сборку нет: тип KerbRelic.RuinsSite и его поля Chosen,
    /// Latitude, Longitude ищутся по именам (так же IgniWindow узнаёт Kerb Navigator). Нет мода - нет и запретной зоны.
    /// </summary>
    internal static class RelicSite
    {
        /// <summary>Имя корпуса корабля, парное с RuinsShip.ObjectName в KerbRelic. Меняется там - поменять и здесь.</summary>
        public const string ShipName = "KerbIgniRuinsShip";

        private static bool _searched, _chosen;
        private static FieldInfo _chosenField, _latitudeField, _longitudeField;
        private static double _latitude, _longitude;
        private static int _frame = -1;

        /// <summary>
        /// Место в координатах игры или false. Читается заново в каждом кадре: корабль переносят кнопкой прямо в полёте. Чаще
        /// незачем: фумаролы спрашивают на каждую ячейку, а их сотни.
        /// </summary>
        public static bool TryGet(out double latitude, out double longitude)
        {
            if (_frame != Time.frameCount)
            {
                _frame = Time.frameCount;
                Read();
            }
            latitude = _latitude;
            longitude = _longitude;
            return _chosen;
        }

        /// <summary>Ближе ли точка к кораблю, чем range метров по поверхности (гаверсинусы, высота не считается).</summary>
        public static bool Near(double radius, double lat, double lon, double range)
        {
            if (!TryGet(out double shipLat, out double shipLon)) return false;
            double p1 = lat * Math.PI / 180, p2 = shipLat * Math.PI / 180;
            double dp = p2 - p1, dl = (shipLon - lon) * Math.PI / 180;
            double a = Math.Sin(dp / 2) * Math.Sin(dp / 2) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
            return 2 * radius * Math.Asin(Math.Min(1, Math.Sqrt(a))) < range;
        }

        private static void Read()
        {
            try
            {
                if (!_searched)
                {
                    _searched = true;
                    Search();
                }
                _chosen = _longitudeField != null && (bool)_chosenField.GetValue(null);
                if (!_chosen) return;
                _latitude = (double)_latitudeField.GetValue(null);
                _longitude = (double)_longitudeField.GetValue(null);
            }
            catch (Exception e)
            {
                _chosen = false;
                _longitudeField = null;
                Debug.LogWarning("[KerbIgni] KerbRelic не ответил, место звездолёта не учитывается: " + e);
            }
        }

        private static void Search()
        {
            foreach (AssemblyLoader.LoadedAssembly loaded in AssemblyLoader.loadedAssemblies)
            {
                if (loaded.assembly.GetName().Name != "KerbRelic") continue;
                Type type = loaded.assembly.GetType("KerbRelic.RuinsSite");
                FieldInfo Find(string name) => type?.GetField(name, BindingFlags.Static | BindingFlags.Public);
                _chosenField = Find("Chosen");
                _latitudeField = Find("Latitude");
                // Последним и только целиком: есть долгота - есть и остальное.
                if (_chosenField != null && _latitudeField != null) _longitudeField = Find("Longitude");
                if (_longitudeField == null)
                    Debug.LogWarning("[KerbIgni] KerbRelic есть, но место звездолёта в этой версии не нашлось");
                return;
            }
        }
    }
}

using System;
using KSP.Localization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Открытие «Чертежей» (решено автором 2026-12-17): только кербонавт на EVA у места развалин; аппарат чертежей не
    /// найдёт. Место - RuinsSite.Latitude и Longitude, радиус Radius метров по поверхности (высота не считается: до
    /// модели развалин, этап 5, проверка идёт через Set Position). Отметка в сохранении - состояние узла (блок Tech).
    /// Проверка раз в секунду, пока чертежи не найдены.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class BlueprintsFinder : MonoBehaviour
    {
        public const double Radius = 150;
        private const string BodyName = "Igni";
        private float _next;
        private bool _done;

        private void Update()
        {
            if (_done || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                if (!RuinsSite.Chosen) { _done = true; return; }
                if (BlueprintsPatch.IsUnlocked()) { _done = true; return; }
                Vessel vessel = FlightGlobals.ActiveVessel;
                if (vessel == null || !vessel.isEVA || vessel.mainBody == null || vessel.mainBody.bodyName != BodyName) return;
                if (Distance(vessel.mainBody.Radius, vessel.latitude, vessel.longitude) > Radius) return;
                if (!BlueprintsPatch.Unlock()) return;
                _done = true;
                Debug.Log("[KerbIgni] Чертежи найдены: " + vessel.vesselName + " у развалин, узел " + BlueprintsPatch.BlueprintsId + " открыт");
                ScreenMessages.PostScreenMessage(Loc.Blueprints("Found", "Blueprints found in the wreck. The Blueprints node is open."),
                    10f, ScreenMessageStyle.UPPER_CENTER);
            }
            catch (Exception e)
            {
                _done = true;
                Debug.LogError("[KerbIgni] Поиск чертежей остановлен: " + e);
            }
        }

        // Расстояние по поверхности, метры (формула гаверсинусов).
        private static double Distance(double radius, double lat, double lon)
        {
            double p1 = lat * Math.PI / 180, p2 = RuinsSite.Latitude * Math.PI / 180;
            double dp = p2 - p1, dl = (RuinsSite.Longitude - lon) * Math.PI / 180;
            double a = Math.Sin(dp / 2) * Math.Sin(dp / 2) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
            return 2 * radius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
        }
    }
}

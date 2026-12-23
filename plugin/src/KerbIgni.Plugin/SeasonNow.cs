using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Сила сезона в этот кадр для эффектов у земли (2026-12-23). Фонтаны, струи и озеро спрашивают её много раз за кадр, а
    /// орбита от этого не меняется. Числа игрока сезон не трогает: множитель берётся при чтении, а не пишется в ползунок,
    /// иначе «Записать» во время извержения сохранило бы раздутые значения.
    /// </summary>
    internal static class SeasonNow
    {
        private static int _frame = -1;
        private static double _strength;

        public static double Strength
        {
            get
            {
                if (_frame == Time.frameCount) return _strength;
                _frame = Time.frameCount;
                return _strength = Season.Strength(Planetarium.GetUniversalTime());
            }
        }

        /// <summary>Множитель сейчас; peak - на пике сезона.</summary>
        public static float Factor(float peak) => (float)GroundRules.Factor(Strength, peak);

        /// <summary>Включено ли «Извержения опасны» (вкладка «Прогноз»).</summary>
        public static bool Danger => Forecast.Danger;

        /// <summary>Идёт ли ускорение времени, любое: и по рельсам, и физическое. Тогда ни урона, ни толчков.</summary>
        public static bool Warping => TimeWarp.CurrentRate > 1.01f;

        /// <summary>Место аппарата в метрах от вулкана.</summary>
        public static double FromVolcano(Vessel vessel, out double x, out double y)
        {
            CelestialBody body = vessel.mainBody;
            GroundRules.FromLatLon(body.Radius, body.GetLatitude(vessel.CoMD), body.GetLongitude(vessel.CoMD), out x, out y);
            return System.Math.Sqrt(x * x + y * y);
        }
    }
}

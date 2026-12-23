using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Сезон извержений (2026-12-23): начинается за сутки до перицентра, пик в перицентре, спад за двое суток. Чистая функция
    /// времени игры и орбиты, в сохранение ничего не пишется: перемотка и загрузка дают то же. Сам расчёт - в Calendar.cs.
    /// </summary>
    internal static class Season
    {
        private static CelestialBody _igni;

        private static CelestialBody Igni => _igni != null ? _igni : _igni = IgniWindow.FindIgni();

        /// <summary>Есть ли планета и её орбита: без них силы сезона нет.</summary>
        public static bool Ready => Igni != null && Igni.orbit != null && Igni.orbit.period > 0;

        /// <summary>Орбита берётся у игры каждый раз: её мог поменять другой мод. Вызывать, только если <see cref="Ready"/>.</summary>
        public static IgniOrbit Orbit
        {
            get
            {
                Orbit o = Igni.orbit;
                return new IgniOrbit
                {
                    Period = o.period, Eccentricity = o.eccentricity, Inclination = o.inclination, Node = o.LAN,
                    Argument = o.argumentOfPeriapsis, MeanAnomaly = o.meanAnomalyAtEpoch, Epoch = o.epoch,
                    InitialRotation = Igni.initialRotation
                };
            }
        }

        /// <summary>Сила сезона в момент ut: 0 - покоя, до 1 на пике; без планеты 0.</summary>
        public static double Strength(double ut) => Ready ? At(ut).Strength(ut) : 0;

        /// <summary>Идущий сезон или следующий. Вызывать, только если <see cref="Ready"/>.</summary>
        public static SeasonSpan At(double ut) => SeasonSpan.At(Orbit, ut);
    }
}

using System;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Отладка: переносит активный аппарат или кербонавта к развалинам (кнопка в настройках Kerb Navigator под
    /// «Включить отладку», просьба автора 2026-12-17; он находит метод Teleport по имени отражением, поэтому класс и
    /// метод не переименовывать). Раньше место проверяли ручным Set Position по строке из KSP.log.
    /// </summary>
    public static class RuinsTeleport
    {
        // Над крышей, м: аппарат падает на корпус, и сразу видно, твёрдый ли он.
        private const double Drop = 15;

        /// <summary>Есть что переносить: полёт на Игни и место выбрано.</summary>
        public static bool Available
        {
            get
            {
                Vessel vessel = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
                return RuinsSite.Chosen && vessel != null && vessel.mainBody != null && vessel.mainBody.bodyName == "Igni";
            }
        }

        public static void Teleport()
        {
            try
            {
                if (!Available) return;
                Vessel vessel = FlightGlobals.ActiveVessel;
                CelestialBody body = vessel.mainBody;
                double alt = body.TerrainAltitude(RuinsSite.Latitude, RuinsSite.Longitude, true) + RuinsShip.Height + Drop;
                vessel.SetPosition(body.GetWorldSurfacePosition(RuinsSite.Latitude, RuinsSite.Longitude, alt));
                vessel.SetWorldVelocity(Vector3d.zero);
                Debug.Log("[KerbIgni] Перенос к развалинам: " + vessel.vesselName + ", высота " + alt.ToString("0.#") + " м");
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Перенос к развалинам не удался: " + e);
            }
        }
    }
}

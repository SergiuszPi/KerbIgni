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
        // Зазор над крышей, м, сверх половины размера аппарата. 2026-12-17: было 15 м над крышей, вертолёт при падении
        // взрывался; теперь аппарат встаёт почти вплотную и опускается на метр.
        private const double Gap = 1;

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
                Vector3 size = vessel.vesselSize;
                // Площадка на спине корабля: место и наклон считаются так же, как при создании модели.
                RuinsShip.Place(body, out Vector3d position, out Quaternion rotation, out _, out _);
                float height = ShipModel.DeckY + (float)(Math.Max(size.x, Math.Max(size.y, size.z)) / 2 + Gap);
                Vector3 offset = rotation * new Vector3(0, height, ShipModel.DeckZ);
                vessel.SetPosition(position + new Vector3d(offset.x, offset.y, offset.z));
                vessel.SetWorldVelocity(Vector3d.zero);
                vessel.IgnoreGForces(30);
                Debug.Log("[KerbIgni] Перенос к развалинам: " + vessel.vesselName + ", на площадку корабля");
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Перенос к развалинам не удался: " + e);
            }
        }
    }
}

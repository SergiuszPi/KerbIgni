using System;
using FinePrint;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Метка развалин на карте после орбитального обзора Игни (решено автором 2026-12-15, сделано 2026-12-22): пока обзор
    /// сканером (стоковый M700) не передан, место неизвестно. Метка стоковая, как у контрактов: видна на карте и на
    /// станции слежения, по щелчку в полёте к ней ведёт навигация. В сохранение она не пишется и ставится заново в каждой
    /// сцене: место у всех сохранений общее (RuinsSite), а обзор игра помнит сама.
    /// </summary>
    public abstract class RuinsMarker : MonoBehaviour
    {
        private const string BodyName = "Igni";
        private float _next;
        private Waypoint _waypoint;
        private bool _done;
        private int _version;

        private void Update()
        {
            if (_version != RuinsSite.Version)
            {
                _version = RuinsSite.Version;
                Clear();
                _done = false;
            }
            if (_done || Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                // Без камеры карты AddWaypoint некуда повесить свой менеджер меток.
                if (!RuinsSite.Chosen || MapView.MapCamera == null || ResourceMap.Instance == null) return;
                CelestialBody body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
                if (body == null || !ResourceMap.Instance.IsPlanetScanned(body.flightGlobalsIndex)) return;
                _waypoint = new Waypoint
                {
                    celestialName = body.GetName(),
                    latitude = RuinsSite.Latitude,
                    longitude = RuinsSite.Longitude,
                    name = Loc.Blueprints("Marker", "Unknown object"),
                    // Свой знак вопроса (tools/MapGen, MarkerIcon); id с «/» игра берёт из GameData, а не из своих значков.
                    // seed задаёт цвет, без него он менялся бы от сцены к сцене.
                    id = "KerbIgni/Icons/question",
                    seed = 1701,
                    isOnSurface = true,
                    isNavigatable = true
                };
                WaypointManager.AddWaypoint(_waypoint);
                _done = true;
                Debug.Log("[KerbIgni] Метка развалин на карте");
            }
            catch (Exception e)
            {
                _done = true;
                Debug.LogError("[KerbIgni] Метка развалин не поставлена: " + e);
            }
        }

        private void OnDestroy() => Clear();

        private void Clear()
        {
            if (_waypoint != null && WaypointManager.Instance() != null) WaypointManager.RemoveWaypoint(_waypoint);
            _waypoint = null;
        }
    }

    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class RuinsMarkerFlight : RuinsMarker { }

    [KSPAddon(KSPAddon.Startup.TrackingStation, false)]
    public class RuinsMarkerTracking : RuinsMarker { }
}

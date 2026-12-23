using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Чёрная стена в этот кадр (2026-12-23, этап 16). Сам расчёт - в WallRules, здесь он только привязан ко времени игры и
    /// запоминается на кадр: тишину спрашивает каждая струя пара.
    /// </summary>
    internal static class WallNow
    {
        private static int _frame = -1;
        private static SeasonSpan _season;
        private static double _ut;
        private static float _quiet, _sunk, _ash, _ashFront, _front = -1;

        private static void Refresh()
        {
            if (_frame == Time.frameCount) return;
            _frame = Time.frameCount;
            _quiet = _sunk = _ash = _ashFront = 0;
            _front = -1;
            // В главном меню времени игры ещё нет.
            if (!HighLogic.LoadedSceneIsGame || Planetarium.fetch == null || !Season.Ready) return;
            _ut = Planetarium.GetUniversalTime();
            _season = Season.At(_ut);
            _quiet = (float)WallRules.Quiet(_season, _ut);
            _sunk = (float)WallRules.Sunk(_season, _ut);
            _front = (float)WallRules.Front(_season, _ut);
            _ash = (float)WallRules.AshAmount(_season, _ut);
            _ashFront = (float)WallRules.AshFront(_season, _ut);
        }

        /// <summary>Насколько смолкли фонтаны, струи и гул, 0..1.</summary>
        public static float Quiet
        {
            get
            {
                Refresh();
                return _quiet;
            }
        }

        /// <summary>Насколько осел столб, 0..1.</summary>
        public static float Sunk
        {
            get
            {
                Refresh();
                return _sunk;
            }
        }

        /// <summary>Край тучи, м от вулкана; отрицательный - её нет.</summary>
        public static float Front
        {
            get
            {
                Refresh();
                return _front;
            }
        }

        /// <summary>Заметность пепла на земле, 0..1.</summary>
        public static float Ash
        {
            get
            {
                Refresh();
                return _ash;
            }
        }

        /// <summary>До какого расстояния от вулкана лёг пепел, м.</summary>
        public static float AshFront
        {
            get
            {
                Refresh();
                return _ashFront;
            }
        }

        /// <summary>Секунд с начала падения столба: часы узора и молний, у одного мига они всегда одни и те же.</summary>
        public static float Clock => Front < 0 ? 0 : (float)(_ut - WallRules.Launch(_season));

        /// <summary>Накрыт ли аппарат, 0..1.</summary>
        public static double Cover(Vessel vessel)
        {
            if (Front < 0 || vessel == null || vessel.mainBody == null || vessel.mainBody.bodyName != "Igni") return 0;
            return WallRules.Cover(_season, _ut, SeasonNow.FromVolcano(vessel, out _, out _), vessel.radarAltitude);
        }

        /// <summary>Накрыта ли точка мира, 0..1.</summary>
        public static double Cover(CelestialBody body, Vector3d point)
        {
            if (Front < 0) return 0;
            double lat = body.GetLatitude(point), lon = body.GetLongitude(point);
            GroundRules.FromLatLon(body.Radius, lat, lon, out double x, out double y);
            double distance = System.Math.Sqrt(x * x + y * y);
            // Рельеф спрашивается только у самой тучи: запрос дорогой.
            if (WallRules.Height(_front, distance) <= 0) return 0;
            return WallRules.Cover(_season, _ut, distance, body.GetAltitude(point) - body.TerrainAltitude(lat, lon));
        }

        /// <summary>Рёв тучи у аппарата, 0..1.</summary>
        public static double Roar(Vessel vessel, double distance) =>
            Front < 0 ? 0 : WallRules.Roar(_season, _ut, distance, vessel.radarAltitude);
    }
}

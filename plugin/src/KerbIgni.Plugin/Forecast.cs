using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// «Прогноз» для окна настроек Kerb Navigator (2026-12-24): при убранной кнопке Игни до прогноза, предупреждения и
    /// «Извержения опасны» было не добраться. Навигатор ищет класс и члены по именам, как у настроек планеты: не
    /// переименовывать.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class ForecastPage : MonoBehaviour
    {
        internal static ForecastPage Instance { get; private set; }

        internal bool Ready => Season.Ready;

        private IgniSkin _skin;

        private void Awake()
        {
            Instance = this;
            DontDestroyOnLoad(this);
        }

        internal void Draw()
        {
            if (_skin == null || _skin.Stale) _skin = new IgniSkin();
            // Только на раскладке: между проходами одного кадра число строк меняться не должно.
            if (Event.current.type == EventType.Layout) Forecast.Refresh();
            Forecast.Draw(_skin, IgniWindow.ContentWidth);
        }
    }

    /// <summary>
    /// Вкладка «Прогноз» окна Игни (2026-12-23): когда извержение и когда Кербол взойдёт или зайдёт над аппаратом. Тексты
    /// готовит Refresh из Update: между проходами одного кадра IMGUI число строк меняться не должно.
    /// </summary>
    internal static class Forecast
    {
        private const string SettingsFile = "forecast_tuned.txt", AlarmKey = "Alarm", DangerKey = "Danger";
        private const float Interval = 0.5f;

        private static readonly List<string> SeasonLines = new List<string>(), SunLines = new List<string>();
        private static readonly Horizon Ground = new Horizon();
        private static float _next;
        private static bool _loaded, _alarm = true, _danger = true;

        /// <summary>Предупреждать ли об извержении и останавливать ли ускорение. Это настройка игрока, а не сохранения.</summary>
        public static bool Alarm
        {
            get
            {
                Load();
                return _alarm;
            }
            private set
            {
                Load();
                _alarm = value;
                Save();
            }
        }

        /// <summary>
        /// «Извержения опасны» (2026-12-23): выключено - вид сезона остаётся, а урона и толчков нет. Настройка игрока на все
        /// сохранения, как и предупреждение.
        /// </summary>
        public static bool Danger
        {
            get
            {
                Load();
                return _danger;
            }
            private set
            {
                Load();
                _danger = value;
                Save();
            }
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            Dictionary<string, string> saved = TunedFile.ReadCurrent(SettingsFile);
            if (saved.TryGetValue(AlarmKey, out string alarm)) _alarm = alarm != "0";
            if (saved.TryGetValue(DangerKey, out string danger)) _danger = danger != "0";
        }

        private static void Save()
        {
            try
            {
                File.WriteAllText(TunedFile.Path(SettingsFile), TunedFile.Header + AlarmKey + " = " + (_alarm ? "1" : "0") + "\n"
                    + DangerKey + " = " + (_danger ? "1" : "0") + "\n", new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ScreenMessages.PostScreenMessage(Loc.T("msg_failed", "Не записалось: {0}", e.Message), 6f);
            }
        }

        /// <summary>Стоит ли аппарат на Игни. У летящего восход зависит от полёта, прогноз для него был бы неверным.</summary>
        public static bool Standing(Vessel vessel)
            => vessel != null && vessel.mainBody != null && vessel.mainBody.bodyName == "Igni" && vessel.LandedOrSplashed;

        public static string Time(double seconds) => WindowShots.Time(KSPUtil.PrintTime(Math.Max(0, seconds), 3, false));

        /// <summary>Переписать строки сразу, не дожидаясь срока: снимкам окна сменили язык.</summary>
        internal static void Redo()
        {
            _next = 0;
            Refresh();
        }

        /// <summary>Из Update окна, пока вкладка открыта.</summary>
        // Одна строка на «Прогноз» и на заголовок окна, чтобы они не расходились.
        private static string SeasonLine(SeasonSpan season, double ut)
        {
            if (ut < season.Start) return Loc.Story("SeasonWait", Time(season.Start - ut));
            string percent = (100 * season.Strength(ut)).ToString("0", CultureInfo.InvariantCulture);
            return Loc.Story("SeasonNow", percent, Time(season.End - ut));
        }

        /// <summary>Строка о сезоне для заголовка окна; erupting - извержение идёт. Только если <see cref="Season.Ready"/>.</summary>
        public static string Headline(out bool erupting)
        {
            double ut = Planetarium.GetUniversalTime();
            SeasonSpan season = Season.At(ut);
            erupting = ut >= season.Start;
            return SeasonLine(season, ut);
        }

        public static void Refresh()
        {
            if (UnityEngine.Time.unscaledTime < _next) return;
            _next = UnityEngine.Time.unscaledTime + Interval;
            SeasonLines.Clear();
            SunLines.Clear();
            if (!Season.Ready) return;

            double ut = Planetarium.GetUniversalTime();
            SeasonSpan season = Season.At(ut);
            SeasonLines.Add(SeasonLine(season, ut));

            Vessel vessel = HighLogic.LoadedSceneIsFlight ? FlightGlobals.ActiveVessel : null;
            if (Standing(vessel)) AddSun(vessel, ut);
            else SunLines.Add(Loc.Story("SunNone"));
        }

        private static void AddSun(Vessel vessel, double ut)
        {
            IgniOrbit orbit = Season.Orbit;
            Ground.Move(vessel);
            double height = orbit.AboveHorizon(ut, vessel.latitude, vessel.longitude, Ground.At);
            double next = orbit.NextCrossing(ut, vessel.latitude, vessel.longitude, Ground.At);
            bool up = height > 0;
            if (double.IsNaN(next)) SunLines.Add(Loc.Story(up ? "SunAlways" : "SunNever"));
            else if (up) SunLines.Add(Loc.Story("SunSet", Time(next - ut)));
            else SunLines.Add(Loc.Story("SunRise", Time(next - ut)));

            string degrees = Math.Abs(height).ToString("0.0", CultureInfo.InvariantCulture);
            if (up) SunLines.Add(Loc.Story("SunAbove", degrees));
            else SunLines.Add(Loc.Story("SunBelow", degrees));
            SunLines.Add(Loc.Story("SunInfo"));
        }

        public static void Draw(IgniSkin skin, float width)
        {
            GUILayoutOption wide = GUILayout.Width(width);
            GUILayout.Label(Loc.Story("SeasonHead"), skin.Header, wide);
            foreach (string line in SeasonLines) GUILayout.Label(line, skin.Paragraph, wide);
            GUILayout.Label(Loc.Story("SeasonInfo"), skin.Paragraph, wide);
            skin.Separator();
            GUILayout.Label(Loc.Story("SunHead"), skin.Header, wide);
            foreach (string line in SunLines) GUILayout.Label(line, skin.Paragraph, wide);
            skin.Separator();
            GUILayout.Label(Loc.Story("AlarmHead"), skin.Header, wide);
            GUILayout.Label(Loc.Story("AlarmInfo"), skin.Paragraph, wide);
            bool on = Alarm;
            if (GUILayout.Button(Loc.Story(on ? "AlarmOn" : "AlarmOff"), GUILayout.ExpandWidth(false))) Alarm = !on;
            skin.Separator();
            GUILayout.Label(Loc.Story("DangerHead"), skin.Header, wide);
            GUILayout.Label(Loc.Story("DangerInfo"), skin.Paragraph, wide);
            bool danger = Danger;
            if (GUILayout.Button(Loc.Story(danger ? "DangerOn" : "DangerOff"), GUILayout.ExpandWidth(false))) Danger = !danger;
        }

        /// <summary>
        /// Горизонт по рельефу вокруг стоящего аппарата. Солнце у пояса проходит не больше 0,3 градуса в час, поэтому холм
        /// в 300 м за 5 км сдвигает восход часов на девять, и по ровному горизонту прогноз не сошёлся бы с игрой.
        /// </summary>
        private sealed class Horizon
        {
            private const double Step = 3, Nearest = 200, Farthest = 100000, Growth = 1.08, Moved = 100;
            private readonly double[] _heights = new double[(int)(360 / Step)];
            private CelestialBody _body;
            private double _latitude, _longitude, _altitude, _eye;

            public void Move(Vessel vessel)
            {
                CelestialBody body = vessel.mainBody;
                double toMeters = body.Radius * Math.PI / 180;
                double north = (vessel.latitude - _latitude) * toMeters;
                double east = IgniOrbit.Wrap(vessel.longitude - _longitude) * toMeters * Math.Cos(vessel.latitude * Math.PI / 180);
                if (body == _body && north * north + east * east < Moved * Moved && Math.Abs(vessel.altitude - _altitude) < 10) return;
                _body = body;
                _latitude = vessel.latitude;
                _longitude = vessel.longitude;
                _altitude = vessel.altitude;
                // Формула рельефа местами на метры выше земли, на которой стоят (DEVELOPMENT.md §7): из-под неё горизонт задрался бы.
                _eye = Math.Max(_altitude, body.TerrainAltitude(_latitude, _longitude, false) + 1);
                for (int i = 0; i < _heights.Length; i++) _heights[i] = double.NaN;
            }

            public double At(double azimuth)
            {
                double place = azimuth / Step;
                int i = (int)Math.Floor(place);
                double share = place - i;
                return Height(i) * (1 - share) + Height(i + 1) * share;
            }

            // Считается только в ту сторону, где бывает солнце: каждый азимут стоит около 80 запросов рельефа.
            private double Height(int i)
            {
                i %= _heights.Length;
                if (!double.IsNaN(_heights[i])) return _heights[i];
                double azimuth = i * Step * Math.PI / 180, lat = _latitude * Math.PI / 180, best = -90;
                for (double d = Nearest; d < Farthest; d *= Growth)
                {
                    double angle = d / _body.Radius;
                    double sin = Math.Sin(lat) * Math.Cos(angle) + Math.Cos(lat) * Math.Sin(angle) * Math.Cos(azimuth);
                    double latitude = Math.Asin(Math.Max(-1, Math.Min(1, sin)));
                    double turn = Math.Atan2(Math.Sin(azimuth) * Math.Sin(angle) * Math.Cos(lat), Math.Cos(angle) - Math.Sin(lat) * sin);
                    double ground = _body.TerrainAltitude(latitude * 180 / Math.PI,
                        IgniOrbit.Wrap(_longitude + turn * 180 / Math.PI), false);
                    best = Math.Max(best, IgniOrbit.Rise(_body.Radius, _eye, d, ground));
                }
                return _heights[i] = best;
            }
        }
    }

    /// <summary>
    /// За час до извержения предупреждает на экране и останавливает ускорение времени, если активный аппарат стоит на Игни
    /// (2026-12-23). Выключается на вкладке «Прогноз».
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class SeasonAlarm : MonoBehaviour
    {
        private const double Before = 3600;
        private const float ShowSeconds = 12;

        // Между сценами: смена аппарата в последний час не должна предупреждать второй раз.
        private static long _announced = long.MinValue;
        private float _shown = -100;
        private bool _hidden, _compared;
        private string _text;
        private GUIStyle _style;

        private void Start()
        {
            GameEvents.onHideUI.Add(HideUI);
            GameEvents.onShowUI.Add(ShowUI);
        }

        private void OnDestroy()
        {
            GameEvents.onHideUI.Remove(HideUI);
            GameEvents.onShowUI.Remove(ShowUI);
        }

        private void HideUI() => _hidden = true;
        private void ShowUI() => _hidden = false;

        private void Update()
        {
            if (!FlightGlobals.ready || FlightDriver.Pause || !Season.Ready) return;
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null) return;
            double ut = Planetarium.GetUniversalTime();
            Compare(vessel, ut);
            if (!Forecast.Alarm || !Forecast.Standing(vessel)) return;

            SeasonSpan season = Season.At(ut);
            double left = season.Start - Before - ut;
            if (left > 0)
            {
                // Загрузка сохранения до этого часа: предупредить снова.
                if (_announced == season.Year) _announced = long.MinValue;
                Brake(left);
                return;
            }
            if (ut >= season.Start || _announced == season.Year) return;
            _announced = season.Year;
            Stop(0);
            _text = Loc.Story("AlarmScreen", Forecast.Time(season.Start - ut));
            _shown = Time.unscaledTime;
            Debug.Log("[KerbIgni] Извержение через " + (season.Start - ut).ToString("0", CultureInfo.InvariantCulture)
                + " с, ускорение времени остановлено");
        }

        // Ускорение снижается заранее: на 100 000 за один кадр проходит около получаса, и остановка по факту пришлась бы
        // уже на само извержение. Каждой ступени оставляется не меньше полсекунды настоящего времени.
        private static void Brake(double left)
        {
            if (TimeWarp.fetch == null || TimeWarp.WarpMode != TimeWarp.Modes.HIGH) return;
            float[] rates = TimeWarp.fetch.warpRates;
            int allowed = Math.Min(TimeWarp.CurrentRateIndex, rates.Length - 1);
            while (allowed > 0 && rates[allowed] * 0.5 > left) allowed--;
            if (allowed < TimeWarp.CurrentRateIndex) Stop(allowed);
        }

        private static void Stop(int index)
        {
            if (TimeWarp.fetch == null) return;
            // Промотка «до точки» каждый кадр ставит ускорение сама, и без отмены вернула бы его. -1: скорость не трогать.
            TimeWarp.fetch.CancelAutoWarp(-1, false);
            if (TimeWarp.CurrentRateIndex > index) TimeWarp.SetRate(index, true, false);
        }

        // Раз за полёт сверяет расчёт с тем, где Кербол в игре на самом деле: так ошибка в знаке или оси видна в журнале на
        // любую дату, без замеров вручную.
        private void Compare(Vessel vessel, double ut)
        {
            if (_compared || vessel.mainBody.bodyName != "Igni" || Time.timeSinceLevelLoad < 5 || TimeWarp.CurrentRate > 1) return;
            _compared = true;
            Season.Orbit.SubsolarPoint(ut, out double latitude, out double longitude);
            Vector3d sun = Planetarium.fetch.Sun.position;
            double gameLatitude = vessel.mainBody.GetLatitude(sun), gameLongitude = IgniOrbit.Wrap(vessel.mainBody.GetLongitude(sun));
            string line = string.Format(CultureInfo.InvariantCulture,
                "[KerbIgni] Прогноз: Кербол над точкой {0:0.00}, {1:0.00}; в игре {2:0.00}, {3:0.00}; время {4:0}",
                latitude, longitude, gameLatitude, gameLongitude, ut);
            bool same = Math.Abs(latitude - gameLatitude) < 0.1 && Math.Abs(IgniOrbit.Wrap(longitude - gameLongitude)) < 0.1;
            if (same) Debug.Log(line + ", сошлось");
            else Debug.LogWarning(line + ", НЕ СОШЛОСЬ");
        }

        // Своя надпись, как у LavaDamage: ScreenMessages мелкая, и на фоне лавы её не видно. Ниже надписей о лаве и жаре.
        private void OnGUI()
        {
            if (_hidden || FlightDriver.Pause || Time.unscaledTime - _shown > ShowSeconds) return;
            if (_style == null)
                _style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, fontStyle = FontStyle.Bold, wordWrap = true };
            _style.fontSize = Mathf.RoundToInt(32 * GameSettings.UI_SCALE);

            var area = new Rect(Screen.width * 0.15f, Screen.height * 0.32f, Screen.width * 0.7f, Screen.height * 0.2f);
            float outline = 2 * GameSettings.UI_SCALE;
            _style.normal.textColor = Color.black;
            for (int x = -1; x <= 1; x++)
            for (int y = -1; y <= 1; y++)
                if (x != 0 || y != 0) GUI.Label(new Rect(area.x + x * outline, area.y + y * outline, area.width, area.height), _text, _style);
            _style.normal.textColor = Color.white;
            GUI.Label(area, _text, _style);
        }
    }
}

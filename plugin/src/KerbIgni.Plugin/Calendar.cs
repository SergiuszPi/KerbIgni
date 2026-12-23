using System;

namespace KerbIgni
{
    /// <summary>
    /// Календарь Игни без единого обращения к игре (2026-12-23): сезон извержений и солнце над точкой поверхности. Этот же
    /// файл подключён к tools/Checks и проверяется там без игры, поэтому типов Unity и KSP здесь быть не должно.
    /// </summary>
    internal struct IgniOrbit
    {
        private const double Rad = Math.PI / 180;

        /// <summary>Период, с.</summary>
        public double Period;
        public double Eccentricity;
        /// <summary>Наклонение, долгота узла, аргумент перицентра и начальный поворот тела, градусы.</summary>
        public double Inclination, Node, Argument, InitialRotation;
        /// <summary>Средняя аномалия в эпоху, радианы, и сама эпоха, с.</summary>
        public double MeanAnomaly, Epoch;

        /// <summary>Время перицентра номер 0: ближайшего к эпохе по средней аномалии.</summary>
        public double FirstPeriapsis => Epoch - MeanAnomaly / (2 * Math.PI) * Period;

        private double TrueAnomaly(double ut)
        {
            double mean = (ut - FirstPeriapsis) / Period;
            mean = 2 * Math.PI * (mean - Math.Floor(mean));
            // Метод Ньютона: при эксцентриситете Игни (0,09) хватает четырёх шагов.
            double e = mean;
            for (int i = 0; i < 20; i++)
            {
                double step = (e - Eccentricity * Math.Sin(e) - mean) / (1 - Eccentricity * Math.Cos(e));
                e -= step;
                if (Math.Abs(step) < 1e-12) break;
            }
            return 2 * Math.Atan2(Math.Sqrt(1 + Eccentricity) * Math.Sin(e / 2), Math.Sqrt(1 - Eccentricity) * Math.Cos(e / 2));
        }

        /// <summary>
        /// Точка, над которой Кербол стоит в зените, градусы. Знаки взяты из кода игры (Planetarium.CelestialFrame и
        /// CelestialBody.CBUpdate, 2026-12-23): ось тела - по нормали к плоскости отсчёта, север - вдоль +Z, поворот равен
        /// InitialRotation + 360 * ut / Period, долгота растёт в сторону поворота. tools/Checks сверяет с методами игры.
        /// </summary>
        public void SubsolarPoint(double ut, out double latitude, out double longitude)
        {
            double u = Argument * Rad + TrueAnomaly(ut), node = Node * Rad, tilt = Inclination * Rad;
            // Направление на Кербол противоположно направлению от Кербола к планете.
            double x = -(Math.Cos(node) * Math.Cos(u) - Math.Sin(node) * Math.Sin(u) * Math.Cos(tilt));
            double y = -(Math.Sin(node) * Math.Cos(u) + Math.Cos(node) * Math.Sin(u) * Math.Cos(tilt));
            double z = -Math.Sin(u) * Math.Sin(tilt);
            double year = ut / Period;
            latitude = Math.Asin(Math.Max(-1, Math.Min(1, z))) / Rad;
            longitude = Wrap(Math.Atan2(y, x) / Rad - InitialRotation - 360 * (year - Math.Floor(year)));
        }

        /// <summary>Высота центра Кербола над плоским горизонтом точки и азимут на него (0 - север, 90 - восток), градусы.</summary>
        public void Sun(double ut, double latitude, double longitude, out double height, out double azimuth)
        {
            SubsolarPoint(ut, out double sunLatitude, out double sunLongitude);
            double a = latitude * Rad, b = sunLatitude * Rad, turn = (sunLongitude - longitude) * Rad;
            double up = Math.Sin(a) * Math.Sin(b) + Math.Cos(a) * Math.Cos(b) * Math.Cos(turn);
            double east = Math.Cos(b) * Math.Sin(turn);
            double north = Math.Cos(a) * Math.Sin(b) - Math.Sin(a) * Math.Cos(b) * Math.Cos(turn);
            height = Math.Asin(Math.Max(-1, Math.Min(1, up))) / Rad;
            azimuth = Math.Atan2(east, north) / Rad;
            if (azimuth < 0) azimuth += 360;
        }

        // Дальше этих высот солнца горизонт спрашивать незачем: гор выше 40 градусов нет, а с самой высокой горы Игни край
        // планеты опущен меньше чем на 20. Заодно рельеф не считается по всем азимутам, когда солнце ходит вокруг зенита.
        private const double AlwaysUp = 40, AlwaysDown = -20;

        /// <summary>Высота центра Кербола над горизонтом по рельефу; horizon даёт высоту горизонта по азимуту.</summary>
        public double AboveHorizon(double ut, double latitude, double longitude, Func<double, double> horizon)
        {
            Sun(ut, latitude, longitude, out double height, out double azimuth);
            return horizon == null || height > AlwaysUp || height < AlwaysDown ? height : height - horizon(azimuth);
        }

        /// <summary>
        /// Ближайший после ut восход или заход центра Кербола; NaN - не бывает. Поворот синхронный, и за год всё повторяется
        /// точно, поэтому просмотра одного года достаточно.
        /// </summary>
        public double NextCrossing(double ut, double latitude, double longitude, Func<double, double> horizon)
        {
            // Шаг около 47 минут: солнце за это время проходит не больше трети градуса.
            const int steps = 1000;
            bool up = AboveHorizon(ut, latitude, longitude, horizon) > 0;
            for (int i = 1; i <= steps; i++)
            {
                double to = ut + Period * i / steps;
                if (AboveHorizon(to, latitude, longitude, horizon) > 0 == up) continue;
                double from = ut + Period * (i - 1) / steps;
                while (to - from > 1)
                {
                    double middle = (from + to) / 2;
                    if (AboveHorizon(middle, latitude, longitude, horizon) > 0 == up) from = middle;
                    else to = middle;
                }
                return to;
            }
            return double.NaN;
        }

        /// <summary>
        /// Высота точки рельефа над горизонтальной плоскостью наблюдателя, градусы: distance - вдоль поверхности, высоты - от
        /// уровня моря, метры. Кривизна важна: у Игни с радиусом 180 км ровное место за 10 км уже на 1,6 градуса ниже.
        /// </summary>
        public static double Rise(double radius, double eye, double distance, double ground)
        {
            double angle = distance / radius;
            return Math.Atan2((radius + ground) * Math.Cos(angle) - radius - eye, (radius + ground) * Math.Sin(angle)) / Rad;
        }

        internal static double Wrap(double degrees)
        {
            degrees %= 360;
            return degrees > 180 ? degrees - 360 : degrees <= -180 ? degrees + 360 : degrees;
        }
    }

    /// <summary>Один сезон извержений: текущий, а если его нет - следующий.</summary>
    internal struct SeasonSpan
    {
        // Кербинские сутки, а не сутки из настроек игры: иначе при земном времени сезон стал бы вчетверо длиннее.
        public const double Day = 21600, RiseTime = Day, FallTime = 2 * Day;
        private const double LowestPeak = 0.8;

        /// <summary>Номер года: перицентр номер 0 - первый от эпохи орбиты.</summary>
        public long Year;
        public double Start, Peak, End;

        public static SeasonSpan At(IgniOrbit orbit, double ut)
        {
            var span = new SeasonSpan { Year = (long)Math.Floor((ut - FallTime - orbit.FirstPeriapsis) / orbit.Period) + 1 };
            span.Peak = orbit.FirstPeriapsis + span.Year * orbit.Period;
            span.Start = span.Peak - RiseTime;
            span.End = span.Peak + FallTime;
            return span;
        }

        /// <summary>Сила 0-1. В начале, на пике и в конце меняется плавно: излом был бы виден на столбе и фонтанах.</summary>
        public double Strength(double ut)
        {
            double part = ut < Peak ? (ut - Start) / RiseTime : (End - ut) / FallTime;
            if (part <= 0) return 0;
            return PeakOf(Year) * part * part * (3 - 2 * part);
        }

        /// <summary>Сила на пике, от 0,8 до 1. Перемешивание битов вместо Random: у того ряд зависит от среды.</summary>
        public static double PeakOf(long year)
        {
            unchecked
            {
                ulong x = (ulong)year + 0x9E3779B97F4A7C15UL;
                x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
                x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
                x ^= x >> 31;
                return LowestPeak + (1 - LowestPeak) * (x >> 11) / (1UL << 53);
            }
        }
    }
}

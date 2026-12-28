using System;

namespace KerbIgni
{
    /// <summary>
    /// Все подбираемые числа сезона на земле (2026-12-23): вкладка «Сезон» окна Игни и файл season_tuned.txt. Множители
    /// действуют на пике силы сезона, до него растут вместе с ней; ползунки фонтанов и струй сезон не меняет, а умножает
    /// то, что игрок ими поставил.
    /// </summary>
    internal static class SeasonTuning
    {
        // Во сколько раз на пике: высота фонтанов, их частота, число струй, густота пара и тумана.
        public static float FountainHeight = 2, FountainRate = 2, Vents = 1.3f, Steam = 1.6f;
        // На сколько метров на пике поднимается озеро в кратере.
        public static float LakeRise = 120;
        // Гул: громкость. Толчки: доля отрезков TremorSlot с толчком на пике, сила дрожи камеры, качание аппарата, м/с2.
        public static float Rumble = 0.6f, TremorChance = 0.6f, Shake = 1, Sway = 0.3f;
        // Бомбы на пике у вулкана: доля падений из возможных; из ближайших к аппарату - доля близких и прямых попаданий.
        // Частота 2026-12-28 снижена с 0,9 до 0,5: по просьбе автора по умолчанию средняя, а ползунку вправо было некуда.
        public static float BombChance = 0.5f, BombClose = 0.25f, BombDirect = 0.01f;
        // Поперечник глыбы, м, и громкость рёва в полёте и удара.
        public static float BombSize = 2.5f, BombFlightVolume = 1, BombImpactVolume = 1;
    }

    /// <summary>Одна вулканическая бомба: когда упадёт и куда. Место - в метрах от вулкана (GroundRules.ToLatLon).</summary>
    internal struct BombFall
    {
        public long Slot;
        public int CellX, CellY;
        /// <summary>Время удара, с.</summary>
        public double Hit;
        public double X, Y;
        /// <summary>За сколько секунд до удара слышна падающая глыба и виден след.</summary>
        public double Lead;
        /// <summary>Доля от BombSize и свой жребий глыбы (вид, поворот).</summary>
        public double Scale, Seed;
    }

    /// <summary>
    /// Толчки, бомбы и сила сезона на земле без единого обращения к игре (2026-12-23): файл подключён к tools/Checks.
    /// Всё - чистая функция времени игры: загрузка и перемотка дают те же толчки и те же бомбы.
    /// </summary>
    internal static class GroundRules
    {
        /// <summary>Вулкан в игровых координатах (подсолнечная точка карты).</summary>
        public const double VolcanoLat = 0, VolcanoLon = -90;

        /// <summary>Дальше бомбы не долетают, м.</summary>
        public const double BombRange = 60000;
        /// <summary>Отрезок времени, в котором у одного места бывает не больше одной бомбы, и разброс внутри него, с.</summary>
        public const double BombSlot = 40, BombJitter = 10;
        /// <summary>Сторона клетки, м. Рядом - ближе половины клетки: там бомбы не чаще одной в BombSlot - BombJitter.</summary>
        public const double BombCell = 800, BombNear = BombCell / 2;
        /// <summary>Сколько видно и слышно бомбу до удара, с.</summary>
        public const double BombLeadMin = 5, BombLeadMax = 8;
        // Скорость у земли, м/с, и наклон пути к горизонту. С 420 м/с на выбросе воздух к земле оставляет меньше.
        private const double BombSpeed = 260, BombAngle = 50 * Math.PI / 180;
        /// <summary>За сколько секунд глыба остывает.</summary>
        public const double CoolSeconds = 7200;

        public const double TremorSlot = 45, TremorShortest = 4, TremorLongest = 9;
        /// <summary>Дальше толчки не чувствуются, а аппарат не качается, м от вулкана.</summary>
        public const double TremorRange = 100000, SwayRange = 15000;
        // Гул слышен везде, но у пояса (280 км) и дальше остаётся эта доля.
        private const double RumbleFar = 0.25, RumbleRange = 280000;

        private static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;

        /// <summary>Множитель при силе сезона strength; peak - на пике. Вне сезона ровно 1.</summary>
        public static double Factor(double strength, double peak) => 1 + (peak - 1) * Clamp01(strength);

        /// <summary>Жребий 0..1 из чисел: один и тот же при любой загрузке. Не Random - у того ряд зависит от среды.</summary>
        public static double Hash(long a, long b, long c, int salt)
        {
            unchecked
            {
                ulong x = Mix((ulong)a + 0x9E3779B97F4A7C15UL * (ulong)(salt + 1));
                x = Mix(x ^ (ulong)b * 0xC2B2AE3D27D4EB4FUL);
                x = Mix(x ^ (ulong)c * 0x165667B19E3779F9UL);
                return (x >> 11) / (double)(1UL << 53);
            }
        }

        private static ulong Mix(ulong x)
        {
            unchecked
            {
                x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
                x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
                return x ^ (x >> 31);
            }
        }

        // ---- Место: равнопромежуточная проекция с центром в вулкане. На 60 км искажение 2 %, а клетки получаются плоскими.

        /// <summary>Метры на восток и на север от вулкана - в градусы.</summary>
        public static void ToLatLon(double radius, double x, double y, out double lat, out double lon)
        {
            double r = Math.Sqrt(x * x + y * y), angle = r / radius;
            if (r < 1e-6) { lat = VolcanoLat; lon = VolcanoLon; return; }
            double sin = Math.Sin(angle);
            lat = Math.Asin(sin * y / r) * 180 / Math.PI;
            lon = IgniOrbit.Wrap(VolcanoLon + Math.Atan2(sin * x / r, Math.Cos(angle)) * 180 / Math.PI);
        }

        public static void FromLatLon(double radius, double lat, double lon, out double x, out double y)
        {
            double a = lat * Math.PI / 180, o = (lon - VolcanoLon) * Math.PI / 180;
            double east = Math.Cos(a) * Math.Sin(o), north = Math.Sin(a), up = Math.Cos(a) * Math.Cos(o);
            double sin = Math.Sqrt(east * east + north * north), angle = Math.Atan2(sin, up);
            double k = sin < 1e-12 ? radius : radius * angle / sin;
            x = east * k;
            y = north * k;
        }

        // ---- Бомбы

        /// <summary>Доля отрезков с бомбой: растёт с сезоном, спадает к краю дальности.</summary>
        public static double BombChanceAt(double strength, double distance, double peak)
        {
            double d = distance / BombRange;
            return d >= 1 ? 0 : Clamp01(peak * Clamp01(strength) * (1 - d * d));
        }

        /// <summary>
        /// Падает ли бомба в клетку в отрезок slot. Соседние клетки бьют по очереди (четыре цвета), поэтому рядом с любой
        /// точкой, ближе BombNear, в одном отрезке бывает только одна, а между ударами не меньше BombSlot - BombJitter.
        /// </summary>
        public static bool Bomb(SeasonSpan season, long slot, int cellX, int cellY, double peak, out BombFall bomb)
        {
            bomb = default(BombFall);
            int color = (cellX & 1) + 2 * (cellY & 1);
            if ((slot & 3) != color) return false;
            // Клетка входит в жребий одним числом: номеров до сотни, пересечься им негде.
            long cell = cellX * 100003L + cellY;
            double hit = slot * BombSlot + BombJitter * Hash(slot, cell, 0, 1);
            double x = (cellX + Hash(slot, cell, 0, 2)) * BombCell, y = (cellY + Hash(slot, cell, 0, 3)) * BombCell;
            double chance = BombChanceAt(season.Strength(hit), Math.Sqrt(x * x + y * y), peak);
            if (Hash(slot, cell, 0, 4) >= chance) return false;
            // Перед чёрной стеной и пока она идёт, вулкан молчит (этап 16).
            if (WallRules.Quiet(season, hit) > 0) return false;
            bomb = new BombFall
            {
                Slot = slot, CellX = cellX, CellY = cellY, Hit = hit, X = x, Y = y,
                Lead = BombLeadMin + (BombLeadMax - BombLeadMin) * Hash(slot, cell, 0, 5),
                Scale = 0.6 + 0.8 * Hash(slot, cell, 0, 6), Seed = Hash(slot, cell, 0, 7)
            };
            return true;
        }

        public static long SlotOf(double ut) => (long)Math.Floor(ut / BombSlot);

        /// <summary>Клетка, в которой лежит координата.</summary>
        public static int CellOf(double meters) => (int)Math.Floor(meters / BombCell);

        /// <summary>
        /// Целится ли бомба ближайшей к аппарату клетки в него: 2 - прямо, 1 - рядом, 0 - падает на своё место. Без этого
        /// прямое попадание случалось бы раз в сотню часов, а ближе ста метров - раз в час.
        /// </summary>
        public static int Aim(BombFall bomb, double close, double direct)
        {
            double lot = Hash(bomb.Slot, bomb.CellX, bomb.CellY, 8);
            return lot < direct ? 2 : lot < direct + close ? 1 : 0;
        }

        /// <summary>Куда падает близкая бомба: в clear + 30..150 м от середины аппарата, clear - его радиус, м.</summary>
        public static void CloseOffset(BombFall bomb, double clear, out double x, out double y)
        {
            double away = clear + 30 + 120 * Hash(bomb.Slot, bomb.CellX, bomb.CellY, 9);
            double angle = 2 * Math.PI * Hash(bomb.Slot, bomb.CellX, bomb.CellY, 10);
            x = away * Math.Cos(angle);
            y = away * Math.Sin(angle);
        }

        /// <summary>Где бомба за left секунд до удара: метры назад, к вулкану, и вверх от места удара.</summary>
        public static void Path(double left, double gravity, out double back, out double up)
        {
            back = BombSpeed * Math.Cos(BombAngle) * left;
            up = BombSpeed * Math.Sin(BombAngle) * left - gravity * left * left / 2;
        }

        /// <summary>Свежесть глыбы: 1 - только упала, 0 - остыла.</summary>
        public static double Freshness(double age) => age < 0 ? 0 : Clamp01(1 - age / CoolSeconds);

        // ---- Толчки и гул

        /// <summary>Сила толчка в момент ut у самого вулкана, 0..1: нарастает и стихает плавно, между толчками 0.</summary>
        public static double Tremor(SeasonSpan season, double ut, double peakChance)
        {
            long slot = (long)Math.Floor(ut / TremorSlot);
            double strength = season.Strength(ut);
            // Жребий сравнивается с силой в начале отрезка: иначе толчок обрывался бы посередине.
            if (strength <= 0 || Hash(slot, 0, 0, 11) >= Clamp01(peakChance * season.Strength(slot * TremorSlot))) return 0;
            double length = TremorShortest + (TremorLongest - TremorShortest) * Hash(slot, 0, 0, 12);
            double start = slot * TremorSlot + (TremorSlot - length) * Hash(slot, 0, 0, 13);
            double part = (ut - start) / length;
            if (part <= 0 || part >= 1) return 0;
            // Быстро нарастает, долго стихает.
            double rise = Clamp01(part / 0.25), fall = Clamp01((1 - part) / 0.75);
            return (1 - WallRules.Quiet(season, ut)) * (0.4 + 0.6 * Hash(slot, 0, 0, 14)) * rise * rise * (3 - 2 * rise) * fall * fall * (3 - 2 * fall);
        }

        /// <summary>Доля силы толчка на расстоянии от вулкана, м.</summary>
        public static double TremorAt(double distance)
        {
            double near = Clamp01(1 - distance / TremorRange);
            return near * near;
        }

        /// <summary>
        /// Ускорение качания вдоль земли, м/с2, на восток и на север. Вверх нет ничего, чтобы аппарат не подпрыгивал, и не
        /// больше десятой доли тяжести, чтобы он не скользил. Частоты разные: качает по кругу, а не по одной линии.
        /// </summary>
        public static void Sway(double ut, double tremor, double distance, double peak, double gravity, out double east, out double north)
        {
            double near = Clamp01(1 - distance / SwayRange);
            double a = Math.Min(peak, 0.1 * gravity) * Clamp01(tremor) * near / Math.Sqrt(2);
            // Остаток: у больших времён синус теряет точность. На 1000 с обе частоты дают целое число качаний, скачка нет.
            double t = ut % 1000;
            east = a * Math.Sin(2 * Math.PI * 1.1 * t);
            north = a * Math.Sin(2 * Math.PI * 0.8 * t + 1);
        }

        /// <summary>Громкость гула 0..1: ровный фон сезона и прибавка от толчка. Высоко над землёй стихает.</summary>
        public static double Rumble(double strength, double tremor, double distance, double height)
        {
            double air = Clamp01(1 - height / 20000);
            double far = Math.Max(RumbleFar, 1 - distance / RumbleRange);
            return Clamp01((0.35 * Clamp01(strength) + 0.65 * tremor * TremorAt(distance)) * far * air);
        }
    }
}

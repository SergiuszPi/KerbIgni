using System;

namespace KerbIgni
{
    /// <summary>Нанос свежего пепла: место в метрах от вулкана (GroundRules.ToLatLon), радиус, м, и свой жребий (вид, поворот).</summary>
    internal struct AshDrift
    {
        public double X, Y, Radius, Seed;
    }

    /// <summary>
    /// Когда наука сезона доступна (этап 15, 2026-12-23), без единого обращения к игре: файл подключён к tools/Checks.
    /// Сезон и свежесть глыбы считают Calendar и GroundRules, здесь только правила поверх них.
    /// </summary>
    internal static class ScienceRules
    {
        public const string Sample = "KerbIgniBombSample", Report = "KerbIgniEruptionReport";
        /// <summary>Сколько передаёт антенна: образец лучше привезти, рассказ передаётся целиком. Как у игры.</summary>
        public const float SampleTransmit = 0.25f, ReportTransmit = 1;

        /// <summary>С земли извержение видно до этого расстояния от вулкана, м: дальше столб в 40 км уходит за горизонт.</summary>
        public const double ReportRange = 110000;
        /// <summary>Кербонавт дотягивается на столько от края глыбы, м.</summary>
        public const double Reach = 2;

        /// <summary>Пепел лежит там же, куда долетают бомбы. В клетке не больше одного наноса, м.</summary>
        public const double AshRange = GroundRules.BombRange, AshCell = 60;
        private const double AshChance = 0.5, AshSmallest = 1.5, AshLargest = 3;

        /// <summary>Свежая глыба - та, что ещё светится: игрок видит это сам.</summary>
        public static bool Fresh(double strength, double freshness) => strength > 0 && freshness > 0;

        /// <summary>Есть ли что докладывать: с низкой орбиты всегда, с земли - если вулкан не за горизонтом.</summary>
        public static bool Eruption(double strength, bool landed, double fromVolcano)
            => strength > 0 && (!landed || fromVolcano <= ReportRange);

        public static int AshCellOf(double meters) => (int)Math.Floor(meters / AshCell);

        /// <summary>
        /// Лежит ли сейчас в клетке пепел. Наносы появляются по одному от начала сезона до пика и пропадают с его концом;
        /// каждый год на новых местах.
        /// </summary>
        public static bool Ash(SeasonSpan season, double ut, int cellX, int cellY, out AshDrift drift)
        {
            drift = default(AshDrift);
            if (season.Strength(ut) <= 0) return false;
            long cell = cellX * 100003L + cellY;
            // Край наноса не выходит из клетки: соседние не слипаются.
            double margin = AshLargest / AshCell;
            double x = (cellX + margin + (1 - 2 * margin) * GroundRules.Hash(season.Year, cell, 0, 21)) * AshCell;
            double y = (cellY + margin + (1 - 2 * margin) * GroundRules.Hash(season.Year, cell, 0, 22)) * AshCell;
            double far = Math.Sqrt(x * x + y * y) / AshRange;
            if (far >= 1 || GroundRules.Hash(season.Year, cell, 0, 23) >= AshChance * (1 - far * far)) return false;
            if (ut < season.Start + (season.Peak - season.Start) * GroundRules.Hash(season.Year, cell, 0, 24)) return false;
            drift = new AshDrift
            {
                X = x, Y = y, Radius = AshSmallest + (AshLargest - AshSmallest) * GroundRules.Hash(season.Year, cell, 0, 25),
                Seed = GroundRules.Hash(season.Year, cell, 0, 26)
            };
            return true;
        }
    }
}

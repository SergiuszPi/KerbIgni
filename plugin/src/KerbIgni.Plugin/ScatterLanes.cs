using System;

namespace KerbIgni
{
    /// <summary>
    /// Проезды между крупными предметами россыпи: валунами, плитами и кристаллами. 2026-12-28: их сыпали ровно, выходило
    /// препятствие каждые 9-11 м, и ровер по многим местам не проезжал (замечание автора). Проезд - полоса вдоль линии
    /// уровня гладкого шума, поэтому полосы извиваются и не обрываются, а крупное остаётся пятнами между ними. Галька не
    /// трогается. Без Unity: расчёт проверяет tools/Checks.
    /// </summary>
    internal static class ScatterLanes
    {
        // Крупный шаг шума, м: от него зависят ширина проездов и размер пятен.
        public const double Cell = 70;
        // Полуширина полосы в значениях шума. Подобрана так, что крупных предметов остаётся около половины.
        public const double Half = 0.20;

        /// <summary>
        /// Заезжает ли на проезд предмет радиусом footprint с серединой в точке (x, y, z) на поверхности, м в осях тела.
        /// Проверяются и края: плита в 15 м с серединой у края полосы перегородила бы её.
        /// </summary>
        public static bool Blocks(double x, double y, double z, double footprint, double cell = Cell, double half = Half)
        {
            if (InLane(x, y, z, cell, half)) return true;
            double length = Math.Sqrt(x * x + y * y + z * z);
            if (length <= 0 || footprint <= 0) return false;
            double ux = x / length, uy = y / length, uz = z / length;
            // Две оси по земле: первая - поперёк той оси тела, к которой вертикаль ближе всего не прижата.
            double ax = Math.Abs(uy) < 0.9 ? -uz : 0, ay = Math.Abs(uy) < 0.9 ? 0 : uz, az = Math.Abs(uy) < 0.9 ? ux : -uy;
            double a = footprint / Math.Sqrt(ax * ax + ay * ay + az * az);
            ax *= a;
            ay *= a;
            az *= a;
            double bx = uy * az - uz * ay, by = uz * ax - ux * az, bz = ux * ay - uy * ax;
            return InLane(x + ax, y + ay, z + az, cell, half) || InLane(x - ax, y - ay, z - az, cell, half)
                || InLane(x + bx, y + by, z + bz, cell, half) || InLane(x - bx, y - by, z - bz, cell, half);
        }

        private static bool InLane(double x, double y, double z, double cell, double half)
        {
            // Сдвиги: без них поверхность у осей тела легла бы на грань решётки шума, и проезды встали бы по линейке.
            double n = Noise(x / cell + 17.31, y / cell + 41.73, z / cell + 5.91)
                + 0.5 * Noise(x / cell * 2.17 + 3.19, y / cell * 2.17 + 29.57, z / cell * 2.17 + 11.43);
            return Math.Abs(n) < half;
        }

        // Градиентный шум: значения около -1..1, гладкий.
        private static double Noise(double x, double y, double z)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y), k = (int)Math.Floor(z);
            double fx = x - i, fy = y - j, fz = z - k;
            double u = Fade(fx), v = Fade(fy), w = Fade(fz);
            double a = Mix(Gradient(i, j, k, fx, fy, fz), Gradient(i + 1, j, k, fx - 1, fy, fz), u);
            double b = Mix(Gradient(i, j + 1, k, fx, fy - 1, fz), Gradient(i + 1, j + 1, k, fx - 1, fy - 1, fz), u);
            double c = Mix(Gradient(i, j, k + 1, fx, fy, fz - 1), Gradient(i + 1, j, k + 1, fx - 1, fy, fz - 1), u);
            double d = Mix(Gradient(i, j + 1, k + 1, fx, fy - 1, fz - 1), Gradient(i + 1, j + 1, k + 1, fx - 1, fy - 1, fz - 1), u);
            return Mix(Mix(a, b, v), Mix(c, d, v), w);
        }

        private static double Fade(double t) => t * t * t * (t * (t * 6 - 15) + 10);

        private static double Mix(double a, double b, double t) => a + (b - a) * t;

        // Один из двенадцати наклонов по хешу узла решётки.
        private static double Gradient(int i, int j, int k, double x, double y, double z)
        {
            int h = unchecked(i * 73856093 ^ j * 19349663 ^ k * 83492791);
            h = unchecked((h ^ (h >> 13)) * 1274126177);
            h = (h >> 16) & 15;
            double u = h < 8 ? x : y, v = h < 4 ? y : h == 12 || h == 14 ? x : z;
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }
    }
}

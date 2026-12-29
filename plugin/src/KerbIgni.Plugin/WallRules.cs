using System;

namespace KerbIgni
{
    /// <summary>
    /// Чёрная стена без единого обращения к игре (2026-12-23, этап 16): файл подключён к tools/Checks. Всё - чистая функция
    /// времени игры, в сохранение ничего не пишется. Порядок: тишина, столб падает и гонит тучу от кратера, туча кольцом
    /// уходит на 100 км и тает, потом столб и фонтаны возвращаются.
    /// </summary>
    internal static class WallRules
    {
        /// <summary>
        /// Из стольких сезонов подряд один проходит без стены: два из трёх решены автором 2026-12-23. Какой именно, решает жребий
        /// внутри тройки. Жребий на каждый год отдельно давал перерывы до девяти лет, а так без стены бывает не больше двух сезонов подряд.
        /// Больше одной стены за сезон не бывает.
        /// </summary>
        public const int CalmEvery = 3;

        /// <summary>Скорость края, м/с, и самое дальнее место, куда он доходит, м от вулкана.</summary>
        public const double Speed = 100, Range = 100000;
        /// <summary>Ширина кольца, м: у точки на пути темно Body / Speed = 200 с.</summary>
        public const double Body = 20000;
        /// <summary>Высота тучи над землёй, м. Клубы выше Top * Billow не поднимаются, это много ниже обещанных 2 км.</summary>
        public const double Top = 800, Billow = 1.25;

        /// <summary>Сколько тишины до падения столба и за сколько всё смолкает, с.</summary>
        public const double SilenceTime = 120, HushTime = 10;
        /// <summary>
        /// Сколько падает столб, с. За это время край тучи проходит кратер радиусом 9 км и выходит на склон, когда столба
        /// уже нет. Свободное падение с 40 км заняло бы 170 с, но газ у земли падает раньше верхушки.
        /// </summary>
        public const double SinkTime = 90;
        /// <summary>За сколько секунд после стены возвращаются фонтаны и гул, и за сколько встаёт столб.</summary>
        public const double WakeTime = 120, RegrowTime = 600;

        /// <summary>За сколько метров слышен рёв: 150 с до прихода края.</summary>
        public const double RoarRange = 15000;
        /// <summary>
        /// Жар, К, и за сколько секунд обшивка проходит две трети пути до него. До 2026-12-28 было 1050: гибли только кабины и
        /// лаборатории с пределом 1000 К, а на посадочном корабле с пределами от 1200 К под надписью «Срочно вверх» не
        /// происходило ничего. При 1300 сгорают солнечные панели.
        /// </summary>
        public const double Heat = 1300, HeatTime = 20;
        /// <summary>Сколько секунд живёт в туче кербонавт снаружи.</summary>
        public const double KerbalLife = 5;

        /// <summary>За сколько секунд до конца сезона пепел сходит на нет.</summary>
        public const double AshFade = 0.5 * SeasonSpan.Day;

        // Стена бывает в разгар: за четверть суток до пика - полсуток после. Сила сезона там не ниже 0,8 от пика.
        private const double Earliest = -0.25 * SeasonSpan.Day, Latest = 0.5 * SeasonSpan.Day;
        // Последняя доля пути, на которой туча оседает: иначе она обрывалась бы на 100 км отвесной стеной.
        private const double FadeFrom = 0.7;

        /// <summary>
        /// Языки: на столько долей пути край самое большее уходит вперёд или отстаёт (2026-12-29: ровное кольцо с орбиты
        /// читалось резиновой покрышкой, снимок автора). Те же числа в WallShape.cginc.
        /// </summary>
        public const double Tongue = 0.3;
        // До Calm край круглый: кратер туча проходит, как раньше, и столб успевает осесть. В полную силу - ещё через Grow.
        private const double Calm = 9000, Grow = 30000;

        /// <summary>Фаза волны языка: у каждого сезона свой рисунок.</summary>
        public static double Phase(long year, int wave) => 2 * Math.PI * GroundRules.Hash(year, wave, 0, 22);

        /// <summary>
        /// Расстояние по счёту стены, м: всё кольцо считается по нему, а не по земле. Там, где тянется язык, оно меньше
        /// настоящего, и туча приходит раньше. azimuth - от севера на восток, радианы.
        /// </summary>
        public static double Along(long year, double azimuth, double distance)
        {
            double lobe = (Math.Sin(3 * azimuth + Phase(year, 0)) + 0.8 * Math.Sin(5 * azimuth + Phase(year, 1))
                + 0.55 * Math.Sin(9 * azimuth + Phase(year, 2)) + 0.35 * Math.Sin(14 * azimuth + Phase(year, 3))) / 2.7;
            return distance / (1 + Tongue * lobe * Smooth(Clamp01((distance - Calm) / Grow)));
        }

        /// <summary>Бывает ли стена в сезон этого года.</summary>
        public static bool Happens(long year)
        {
            long group = (long)Math.Floor(year / (double)CalmEvery);
            return year - group * CalmEvery != (long)(GroundRules.Hash(group, 0, 0, 20) * CalmEvery);
        }

        /// <summary>Когда всё смолкает; NaN - в этот сезон стены нет.</summary>
        public static double Silence(SeasonSpan season) =>
            Happens(season.Year) ? season.Peak + Earliest + (Latest - Earliest) * GroundRules.Hash(season.Year, 0, 0, 21) : double.NaN;

        /// <summary>Когда столб начинает падать и край тучи трогается от середины кратера; NaN - стены нет.</summary>
        public static double Launch(SeasonSpan season) => Silence(season) + SilenceTime;

        /// <summary>Когда последняя пыль осела; NaN - стены нет.</summary>
        public static double Over(SeasonSpan season) => Launch(season) + (Range + Body) / Speed;

        /// <summary>Когда край тучи дойдёт до места; NaN - стены нет или место дальше её пути.</summary>
        public static double Arrival(SeasonSpan season, double azimuth, double distance)
        {
            double along = Along(season.Year, azimuth, distance);
            // Дальше Range по земле туча не бывает и на языке: игроку обещано, что за 100 км безопасно.
            return Math.Max(along, distance) < Range ? Launch(season) + along / Speed : double.NaN;
        }

        /// <summary>
        /// Край тучи в метрах от вулкана; отрицательный - её нет. За Range он уходит только числом, чтобы вслед прошёл и
        /// хвост: сама туча там уже нулевой высоты.
        /// </summary>
        public static double Front(SeasonSpan season, double ut)
        {
            double front = (ut - Launch(season)) * Speed;
            return front > 0 && front < Range + Body ? front : -1;
        }

        /// <summary>Высота тучи над землёй, м, когда край в front: distance - по земле, along - по счёту стены (Along).</summary>
        public static double Height(double front, double along, double distance)
        {
            double behind = front - along, far = Math.Max(along, distance);
            if (front < 0 || distance < 0 || behind <= 0 || behind >= Body || far >= Range) return 0;
            // Лоб почти отвесный, хвост сходит на нет плавно.
            double nose = Math.Sqrt(Clamp01(behind / Top)), tail = Smooth(Clamp01((Body - behind) / (0.6 * Body)));
            double reach = Smooth(Clamp01((1 - far / Range) / (1 - FadeFrom)));
            return Top * nose * tail * reach;
        }

        /// <summary>
        /// До какого расстояния от вулкана уже лёг пепел, м: за кольцом, от его середины. 0 - нигде: стены нет, она ещё не
        /// вышла или сезон кончился.
        /// </summary>
        public static double AshFront(SeasonSpan season, double ut)
        {
            double launch = Launch(season);
            if (!(ut > launch) || ut >= season.End) return 0;
            return Math.Max(0, Math.Min(Range, (ut - launch) * Speed - Body / 2));
        }

        /// <summary>
        /// Насколько пепел заметен, 0..1. На планете он не пропал бы, сверху лёг бы следующий; в игре к концу сезона плавно
        /// убирается (2026-12-24, этап 16).
        /// </summary>
        public static double AshAmount(SeasonSpan season, double ut) =>
            AshFront(season, ut) > 0 ? Smooth(Clamp01((season.End - ut) / AshFade)) : 0;

        /// <summary>Накрыто ли место: 1 - внутри тучи, 0 - снаружи, между ними клубы у верхней границы. above - над землёй, м.</summary>
        public static double Cover(SeasonSpan season, double ut, double azimuth, double distance, double above)
        {
            double height = Height(Front(season, ut), Along(season.Year, azimuth, distance), distance);
            if (height <= 0) return 0;
            return 1 - Smooth(Clamp01((above / height - 1) / (Billow - 1)));
        }

        /// <summary>Насколько смолкли фонтаны, фумаролы, бомбы и гул: 0 - шумят, 1 - тишина.</summary>
        public static double Quiet(SeasonSpan season, double ut) => Pulse(ut, Silence(season), HushTime, Over(season), WakeTime);

        /// <summary>Насколько осел столб: 0 - стоит, 1 - его нет (Plume.Sunk).</summary>
        public static double Sunk(SeasonSpan season, double ut) => Pulse(ut, Launch(season), SinkTime, Over(season), RegrowTime);

        /// <summary>
        /// Рёв тучи 0..1 на расстоянии distance от вулкана и высоте above над землёй: слышен за RoarRange до неё, внутри 1.
        /// </summary>
        public static double Roar(SeasonSpan season, double ut, double azimuth, double distance, double above)
        {
            double front = Front(season, ut);
            if (front < 0) return 0;
            double along = Along(season.Year, azimuth, distance);
            double gap = Math.Max(0, Math.Max(along - front, front - Body - along));
            double near = Clamp01(1 - gap / RoarRange), air = Clamp01(1 - above / 5000);
            // У дальнего края туча тает, и рёв вместе с ней.
            return near * near * air * Smooth(Clamp01((1 - Math.Min(front, Math.Max(along, distance)) / Range) / (1 - FadeFrom)));
        }

        /// <summary>
        /// Насколько за seconds секунд обшивка подходит от temperature к жару тучи, К. Выше Heat не поднимается.
        /// </summary>
        public static double Warm(double temperature, double cover, double seconds) =>
            temperature >= Heat ? temperature : temperature + (Heat - temperature) * (1 - Math.Exp(-seconds * Clamp01(cover) / HeatTime));

        // Плавно от 0 к 1 за rise с момента from и обратно за fall с момента to. NaN даёт 0: все сравнения с ним ложны.
        private static double Pulse(double ut, double from, double rise, double to, double fall)
        {
            if (!(ut > from) || !(ut < to + fall)) return 0;
            return ut < to ? Smooth(Clamp01((ut - from) / rise)) : 1 - Smooth((ut - to) / fall);
        }

        private static double Clamp01(double x) => x < 0 ? 0 : x > 1 ? 1 : x;
        private static double Smooth(double x) => x * x * (3 - 2 * x);
    }
}

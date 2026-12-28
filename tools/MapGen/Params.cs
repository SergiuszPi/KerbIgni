// Исходные числа планеты Игни. Размеры и расположение меняются здесь, а не в картинках (AGENTS.md).
// Значения - из DEVELOPMENT.md §1, §2, §4, §10; метры считаются от уровня океана (0 м).

static class P
{
    public const double Radius = 180_000;          // §1

    // Карта равнопромежуточная: столбец - долгота от -180 до 180, строка - широта от 90 до -90.
    // Подсолнечная точка стоит в центре карты (широта 0, долгота 0); как эта долгота ляжет на игровую,
    // выяснилось 2026-12-15: игровая долгота = -90 минус долгота карты, а Кербол ставится ключом initialRotation в Igni.cfg.
    public const double SubLat = 0, SubLon = 0;

    // Уровни, м
    public const double DayPlain = 300;            // раскалённая равнина
    public const double NightPlain = 800;          // выше океана, §2: низины ночи не заливаются
    public const double BeltPeak = 2500;           // горный пояс на границе дня и ночи
    public const double SeaFloor = -500;           // дно лавовых морей
    // Диапазон 8 бит карты высот. 2026-12-15: Max подобран так, что уровень океана (0 м) лежит ровно посередине между
    // двумя кодами (28,5 из 255, ступень 35,09 м): плоские террасы карты стоят на ±17,5 м от океана, а не на -12 и +23,
    // и мелкий шум их не пересекает. Раньше рельеф у берега лежал в пределах шума от нуля на широкой полосе, и океан мерцал.
    public const double MaxHeight = 7948, MinHeight = -1000;

    // Вулкан в подсолнечной точке, §2
    public const double VolcanoHeight = 7500, VolcanoBaseR = 70_000, CraterR = 9_000, CraterDepth = 1_300;
    public const double LavaLakeLevel = 6500;      // уровень лавового озера в кратере (вершина минус глубина)

    // Великий разлом: дуга большого круга, §2
    public const double RiftLat = 10, RiftLon = 90;       // середина
    public const double RiftLengthM = 180_000, RiftWidthM = 7_000;
    public const double RiftMeanderM = 9_000;             // размах больших изгибов оси (было 1,5 км - выглядел линейкой)
    public const double RiftFloorDay = -600, RiftFloorNight = 250; // дно у дневного конца и у ночного
    // Лавовые моря: 2026-12-15 было четыре по 26-42 км, автор попросил больше и мельче. Теперь SeaCount штук
    // радиусом SeaMinR..SeaMaxR, места выбирает генератор по зерну в кольце SeaRingMin..SeaRingMax градусов
    // от подсолнечной точки (вне основания вулкана), берега не наезжают друг на друга.
    public const int SeaCount = 22;
    public const double SeaMinR = 10_000, SeaMaxR = 26_000;
    public const double SeaRingMin = 26, SeaRingMax = 62;

    // Жерла с выбросами (2026-12-28): кальдеры по всей планете, днём гуще; у части кольца. Только цвет, рельеф не меняют.
    public const int Vents = 230, VentRings = 22;
    public const double VentMinR = 1_200, VentMaxR = 6_700;

    // Ударные кратеры, градусы от подсолнечной точки: до первого их нет, после второго полная густота
    public const double CratersFrom = 95, CratersFull = 135;

    // Рудные кратеры на ночной стороне
    // Малые разломы ночной стороны (2026-12-16): ночью нигде ничего не светилось. Дно ниже нуля, и их заливает океан:
    // свечение, шейдер лавы и разрушение там те же, что в морях. Длина и ширина залитого дна, м.
    public const int NightRifts = 8;
    public const double NightRiftMinLen = 15_000, NightRiftMaxLen = 35_000;
    public const double NightRiftMinWidth = 800, NightRiftMaxWidth = 1_600;
    public const double NightRiftFloor = -150, NightRiftWall = 1_200;   // дно и ширина откоса с каждой стороны

    public const int OreCraters = 9;
    public const double OreCraterMinR = 3_000, OreCraterMaxR = 8_000;

    // Границы зон по угловому расстоянию от подсолнечной точки, градусы
    public const double HotPlainTo = 65;           // дальше начинается граница дня и ночи
    public const double BeltCenter = 90, BeltHalfWidth = 14;
    public const double NightFrom = 115;

    // Места для звездолёта KerbRelic: половины пятна корабля, м, и пределы под ним. KerbRelic на других телах берёт
    // до 2 м от плоскости и до 5 градусов; здесь с запасом на рябь рельефа в 12 м (VertexSimplexHeight в Igni.cfg),
    // которой в карте высот нет.
    public const double ShipHalfLength = 90, ShipHalfWidth = 40;
    public const double RuinsMaxGap = 1.5, RuinsMaxSlope = 4.5;

    public const int Seed = 1218;                  // меняет шум и расстановку кратеров
}

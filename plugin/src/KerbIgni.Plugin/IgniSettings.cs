namespace KerbIgni
{
    /// <summary>
    /// Переключатели отладочных панелей Игни. Рисует их окно настроек Kerb Navigator под «Включить отладку»
    /// (решено автором 2026-12-16): сначала они стояли в настройках сложности игры, где их не искали. Зависимости
    /// нет ни у одного мода: тот находит этот класс по имени отражением, поэтому класс и свойства
    /// без него не переименовывать; подписи тоже там, на языке его окна. Выключение отладки гасит переключатели
    /// на той стороне. Значения не хранятся: сама отладка там тоже гаснет при запуске игры.
    /// </summary>
    public static class IgniSettings
    {
        public static bool AtmoPanel { get; set; }
        public static bool SurfacePanel { get; set; }
        public static bool VolcanoPanel { get; set; }
        public static bool CrystalPanel { get; set; }
        public static bool FountainPanel { get; set; }
        public static bool PartsPanel { get; set; }
    }
}

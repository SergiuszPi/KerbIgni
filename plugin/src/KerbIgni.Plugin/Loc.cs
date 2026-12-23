using KSP.Localization;

namespace KerbIgni
{
    /// <summary>
    /// Подписи окна Игни на языке игры (2026-12-17): тексты лежат в Localization/IgniPanels.cfg под ключом
    /// #LOC_KerbIgni_Panel_ плюс ключ. Русский текст остаётся в коде запасным: без файла (или без языка в нём) панель
    /// остаётся читаемой. Подпись берётся один раз при создании: язык игры меняется только перезапуском.
    /// </summary>
    internal static class Loc
    {
        private const string Prefix = "#LOC_KerbIgni_Panel_";

        /// <summary>Подпись звездолёта (Чертежи): ключ #LOC_KerbIgni_Blueprints_ плюс ключ.</summary>
        public static string Blueprints(string key, string fallback)
        {
            string text = Localizer.Format("#LOC_KerbIgni_Blueprints_" + key);
            return text.StartsWith("#LOC_") ? fallback : text;
        }

        /// <summary>
        /// Окно, справка и история: ключ #LOC_KerbIgni_Story_ плюс ключ, тексты в Localization/IgniStory.cfg. Запасного
        /// текста в коде нет: истории длинные, а языка без перевода игра заменяет английским сама.
        /// </summary>
        public static string Story(string key, params object[] args)
            => args.Length == 0 ? Localizer.Format("#LOC_KerbIgni_Story_" + key) : Localizer.Format("#LOC_KerbIgni_Story_" + key, args);

        /// <summary>Текст по ключу; fallback - запасной, с «{0}» вместо подставляемых значений.</summary>
        public static string T(string key, string fallback, params object[] args)
        {
            string text = args.Length == 0 ? Localizer.Format(Prefix + key) : Localizer.Format(Prefix + key, args);
            if (!text.StartsWith("#LOC_")) return text;
            return args.Length == 0 ? fallback : string.Format(fallback, args);
        }
    }
}

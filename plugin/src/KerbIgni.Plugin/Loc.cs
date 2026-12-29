using System;
using System.Collections.Generic;
using System.Globalization;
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

        // Тексты другого языка на время снимков окна (WindowShots); обычно null, и отвечает игра.
        private static Dictionary<string, string> _other;

        internal static void Use(Dictionary<string, string> texts) => _other = texts;

        private static string Text(string key, object[] args)
        {
            if (_other != null && _other.TryGetValue(key, out string text))
            {
                for (int i = 0; i < args.Length; i++)
                    text = text.Replace("<<" + (i + 1) + ">>", Convert.ToString(args[i], CultureInfo.InvariantCulture));
                return text;
            }
            return args.Length == 0 ? Localizer.Format(key) : Localizer.Format(key, args);
        }

        /// <summary>
        /// Окно, справка и история: ключ #LOC_KerbIgni_Story_ плюс ключ, тексты в Localization/IgniStory.cfg. Запасного
        /// текста в коде нет: истории длинные, а языка без перевода игра заменяет английским сама.
        /// </summary>
        public static string Story(string key, params object[] args)
            => Text("#LOC_KerbIgni_Story_" + key, args);

        /// <summary>Текст по ключу; fallback - запасной, с «{0}» вместо подставляемых значений.</summary>
        public static string T(string key, string fallback, params object[] args)
        {
            string text = Text(Prefix + key, args);
            if (!text.StartsWith("#LOC_")) return text;
            return args.Length == 0 ? fallback : string.Format(fallback, args);
        }
    }
}

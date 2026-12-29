using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using KSP.Localization;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Снимки окна Игни на всех языках для страницы мода (2026-12-29, просьба автора): язык игры меняется только
    /// перезапуском, а странице нужно окно на каждом из десяти. Тексты берутся из наших файлов перевода прямо в
    /// запущенной игре, интерфейс игры на время скрыт: он остался бы на её языке. Кнопка есть только в отладке.
    /// </summary>
    internal static class WindowShots
    {
        // Имя на странице, узел в файлах перевода и единицы времени: секунды, минуты, часы, сутки, годы. Игра пишет
        // сроки только на своём языке, словарей других языков у неё нет, поэтому сокращения здесь свои.
        private static readonly string[][] Languages =
        {
            new[] { "en", "en-us", "s", "m", "h", "d", "y" },
            new[] { "ru", "ru", "с", "м", "ч", "д", "л" },
            new[] { "pl", "pl", "s", "min", "g", "d", "l" },
            new[] { "de", "de-de", "s", "m", "h", "T", "J" },
            new[] { "fr", "fr-fr", "s", "m", "h", "j", "a" },
            new[] { "es", "es-es", "s", "m", "h", "d", "a" },
            new[] { "it", "it-it", "s", "m", "h", "g", "a" },
            new[] { "pt", "pt-br", "s", "m", "h", "d", "a" },
            new[] { "ja", "ja", "秒", "分", "時間", "日", "年" },
            new[] { "zh", "zh-cn", "秒", "分", "时", "天", "年" },
        };
        // Номера строк игры с её единицами времени, в том же порядке (KSPUtil.DefaultDateTimeFormatter.PrintTime).
        private const int FirstUnit = 6002317, Units = 5, FirstColumn = 2;

        private static string[] _language;

        internal static bool Running => _language != null;

        /// <summary>Срок с единицами языка снимка; вне съёмки строка как есть.</summary>
        internal static string Time(string printed)
        {
            if (_language == null) return printed;
            var own = new List<string>();
            for (int i = 0; i < Units; i++) own.Add(Localizer.Format("#autoLOC_" + (FirstUnit + i)));
            string pattern = "(?<=\\d)(" + string.Join("|", own.ConvertAll(Regex.Escape).ToArray()) + ")";
            return Regex.Replace(printed, pattern, m => _language[FirstColumn + own.IndexOf(m.Value)]);
        }

        internal static IEnumerator Run()
        {
            if (Running) yield break;
            // Обычное место снимков игры.
            string folder = Path.Combine(KSPUtil.ApplicationRootPath, "Screenshots");
            var done = 0;
            _language = Languages[0];
            try
            {
                Directory.CreateDirectory(folder);
                GameEvents.onHideUI.Fire();
                foreach (string[] language in Languages)
                {
                    _language = language;
                    Loc.Use(Texts(language[1]));
                    Forecast.Redo();
                    // Два кадра: окно перекладывается с новыми подписями.
                    yield return null;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(folder, "window." + language[0] + ".png"), shot.EncodeToPNG());
                    Object.Destroy(shot);
                    done++;
                }
            }
            finally
            {
                _language = null;
                Loc.Use(null);
                Forecast.Redo();
                GameEvents.onShowUI.Fire();
                Debug.Log("[KerbIgni] Снимки окна: " + done + " из " + Languages.Length + " в " + folder);
                ScreenMessages.PostScreenMessage(Loc.T("msg_shots", "Снимков окна в папке Screenshots: {0}", done), 6f);
            }
        }

        // Английский снизу, как у игры: чего нет в переводе, берётся из него.
        private static Dictionary<string, string> Texts(string language)
        {
            var texts = new Dictionary<string, string>();
            foreach (string node in new[] { "en-us", language })
                foreach (UrlDir.UrlConfig file in GameDatabase.Instance.GetConfigs("Localization"))
                {
                    if (!file.url.StartsWith("KerbIgni/")) continue;
                    ConfigNode found = file.config.GetNode(node);
                    if (found == null) continue;
                    foreach (ConfigNode.Value value in found.values) texts[value.name] = value.value;
                }
            return texts;
        }
    }
}

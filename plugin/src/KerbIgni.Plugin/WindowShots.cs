using System;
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
    /// перезапуском, а странице нужны все вкладки окна на каждом из десяти. Тексты берутся из наших файлов перевода прямо в
    /// запущенной игре, интерфейс игры на время скрыт: он остался бы на её языке. Из экрана вырезается только окно: сначала
    /// снимался весь экран с одной вкладкой, и резать пришлось бы руками. Кнопка есть только в отладке.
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

        /// <param name="tabs">Добавка к имени файла и то, что открывает вкладку.</param>
        /// <param name="window">Где окно на экране, спрашивается после отрисовки.</param>
        /// <param name="restore">Вернуть окно туда, где было.</param>
        internal static IEnumerator Run(List<KeyValuePair<string, Action>> tabs, Func<Rect> window, Action restore)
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
                    foreach (KeyValuePair<string, Action> tab in tabs)
                    {
                        tab.Value();
                        // Три кадра: окно перекладывается, а панель земли оживает лишь после открытия вкладки.
                        for (int frame = 0; frame < 3; frame++) yield return null;
                        yield return new WaitForEndOfFrame();
                        Texture2D screen = ScreenCapture.CaptureScreenshotAsTexture();
                        Texture2D shot = Cut(screen, window());
                        File.WriteAllBytes(Path.Combine(folder, "window" + tab.Key + "." + language[0] + ".png"),
                            shot.EncodeToPNG());
                        UnityEngine.Object.Destroy(screen);
                        UnityEngine.Object.Destroy(shot);
                        done++;
                    }
                }
            }
            finally
            {
                _language = null;
                Loc.Use(null);
                Forecast.Redo();
                restore();
                GameEvents.onShowUI.Fire();
                Debug.Log("[KerbIgni] Снимки окна: " + done + " из " + Languages.Length * tabs.Count + " в " + folder);
                ScreenMessages.PostScreenMessage(Loc.T("msg_shots", "Снимков окна в папке Screenshots: {0}", done), 6f);
            }
        }

        // Окно считает от верхнего левого угла экрана, текстура - от нижнего левого.
        private static Texture2D Cut(Texture2D screen, Rect window)
        {
            int left = Mathf.Clamp(Mathf.RoundToInt(window.x), 0, screen.width - 1);
            int top = Mathf.Clamp(Mathf.RoundToInt(window.y), 0, screen.height - 1);
            int width = Mathf.Min(Mathf.RoundToInt(window.width), screen.width - left);
            int height = Mathf.Min(Mathf.RoundToInt(window.height), screen.height - top);
            var cut = new Texture2D(width, height, TextureFormat.RGB24, false);
            cut.SetPixels(screen.GetPixels(left, screen.height - top - height, width, height));
            cut.Apply();
            return cut;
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

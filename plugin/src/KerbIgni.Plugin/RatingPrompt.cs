using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Окно «Оцените мод» (2026-12-24, образец - Kerb Navigator): пять звёзд, «Не сейчас» и «Больше не спрашивать».
    /// Звезда только открывает страницу отзыва в окне Игни (<see cref="FeedbackPage"/>): оценившим игрок считается после
    /// отправки, и передумавшего спросят ещё раз. Когда спрашивать, решает <see cref="RatingPolicy"/>. Приходит при входе в
    /// Космический центр и только тем, кто долетал до Игни (решено автором 2026-12-29). Пока форма отзывов не задана, окна
    /// нет.
    /// </summary>
    internal static class RatingPrompt
    {
        // Не *_tuned.txt: те игрок удаляет, чтобы вернуть вид планеты, и вместе с ним вернулся бы вопрос.
        internal const string StateFile = "feedback.txt";
        private const string LaunchesKey = "Launches", StateKey = "State", AsksKey = "Asks", LastAskKey = "LastAsk",
            VisitedKey = "Visited";
        // Один вопрос за запуск игры на три мода (решено автором 2026-12-29). Метки в AppDomain живут до выхода из игры и не
        // требуют ссылок на соседние сборки. Первую ставит спросивший, вторую - Kerb.Navigator, когда спросит сам позже: его
        // вопрос идёт первым. Имена общие с ним и с Kerb.Relic: не переименовывать.
        private const string AskedMark = "KerbMods.RatingAsked", ReservedMark = "KerbMods.RatingReserved";
        private const float StarSize = 44f;

        private static readonly Dictionary<string, int> State = new Dictionary<string, int>();
        private static bool _loaded;
        private static Sprite _star;
        private static PopupDialog _dialog;

        /// <summary>Пока вопрос на экране, окно мода прячется: IMGUI рисуется поверх диалогов игры.</summary>
        public static bool DialogOpen => _dialog != null;

        public static bool Pending => FeedbackPage.ReviewConfigured && Get(VisitedKey) != 0
            && AppDomain.CurrentDomain.GetData(AskedMark) == null && AppDomain.CurrentDomain.GetData(ReservedMark) == null
            && RatingPolicy.ShouldAsk(Get(LaunchesKey), Get(StateKey), Get(AsksKey), Get(LastAskKey));

        /// <summary>Сколько раз игра запускалась с модом, включая нынешний.</summary>
        public static int Launches => Get(LaunchesKey);

        /// <summary>Один раз за запуск игры.</summary>
        public static void CountLaunch() => Set(LaunchesKey, Get(LaunchesKey) + 1);

        /// <summary>Аппарат игрока побывал у Игни: теперь есть что оценивать. Зовётся каждый кадр, пишет один раз.</summary>
        public static void MarkVisited()
        {
            if (Get(VisitedKey) == 0) Set(VisitedKey, 1);
        }

        public static void Rated() => Set(StateKey, RatingPolicy.Rated);

        /// <summary>Показать окно и вызвать <paramref name="done"/> после любой его кнопки; 0 - звезду не выбрали.</summary>
        public static void Run(Action<int> done)
        {
            AppDomain.CurrentDomain.SetData(AskedMark, true);
            // Отмечается при показе, а не при нажатии: «Не сейчас» считается и тогда, когда игру закрыли, не дойдя до кнопок.
            Set(AsksKey, Get(AsksKey) + 1);
            Set(LastAskKey, Get(LaunchesKey));

            var stars = new List<DialogGUIBase>();
            for (int i = 1; i <= 5; i++)
            {
                int score = i;
                stars.Add(new DialogGUIButton(Star(), i.ToString(CultureInfo.InvariantCulture), delegate { done(score); },
                    StarSize, StarSize, true));
            }

            var dialog = new MultiOptionDialog(
                "KerbIgniRating",
                Loc.Story("RatingText"),
                Loc.Story("RatingTitle"),
                UISkinManager.defaultSkin,
                new DialogGUIHorizontalLayout(TextAnchor.MiddleCenter, stars.ToArray()),
                new DialogGUIButton(Loc.Story("RatingLater"), delegate { done(0); }),
                new DialogGUIButton(Loc.Story("RatingNever"), delegate
                {
                    Set(StateKey, RatingPolicy.Declined);
                    done(0);
                }));

            _dialog = PopupDialog.SpawnPopupDialog(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), dialog, false,
                UISkinManager.defaultSkin, true, string.Empty);
        }

        private static int Get(string key)
        {
            Load();
            return State.TryGetValue(key, out int value) ? value : 0;
        }

        private static void Load()
        {
            if (_loaded) return;
            _loaded = true;
            try
            {
                foreach (KeyValuePair<string, string> pair in TunedFile.Read(StateFile))
                    if (int.TryParse(pair.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value))
                        State[pair.Key] = value;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[KerbIgni] " + StateFile + " не прочитан: " + e.Message);
            }
        }

        private static void Set(string key, int value)
        {
            Load();
            State[key] = value;
            var text = new StringBuilder();
            foreach (KeyValuePair<string, int> pair in State)
                text.Append(pair.Key).Append(" = ").Append(pair.Value.ToString(CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                File.WriteAllText(TunedFile.Path(StateFile), text.ToString(), new UTF8Encoding(false));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                Debug.LogWarning("[KerbIgni] " + StateFile + " не записан: " + e.Message);
            }
        }

        private static Sprite Star()
        {
            if (_star == null)
            {
                Texture2D texture = StarIcon.Make(88);
                _star = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
            }
            return _star;
        }
    }
}

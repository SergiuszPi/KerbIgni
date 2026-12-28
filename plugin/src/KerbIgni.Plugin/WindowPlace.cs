using System;

namespace KerbIgni
{
    /// <summary>
    /// Где на экране появляется окно Игни (настройка 2026-12-28, образец и числа - Kerb Navigator; меняются там - поменять
    /// и здесь: ссылки на его сборку нет). Число пишется в файл настроек: порядок не менять. Ноль - по умолчанию.
    /// </summary>
    internal enum WindowPlace
    {
        RightTop = 0,
        RightMiddle = 1,
        RightBottom = 2,
        LeftTop = 3,
        LeftMiddle = 4,
        LeftBottom = 5,
    }

    /// <summary>Какой экран игры под окном: от него зависит, где стоят её кнопки.</summary>
    internal enum GameScreen { Flight, Editor, Tracking, Other }

    /// <summary>Расчёт места окна, в точках экрана с началом сверху слева.</summary>
    internal static class WindowPlaces
    {
        /// <summary>Зазор от окна до кнопок игры и поле у свободного края.</summary>
        private const double Gap = 12;

        /// <summary>Колонка (или полоса) кнопок игры при масштабе 1.</summary>
        private const double Toolbar = 42;

        /// <summary>Число из файла настроек; незнакомое - место по умолчанию.</summary>
        public static WindowPlace From(int stored)
            => Enum.IsDefined(typeof(WindowPlace), stored) ? (WindowPlace)stored : WindowPlace.RightTop;

        /// <summary>
        /// Левый верхний угол окна так, чтобы оно не легло на кнопки игры. Их размеров игра не даёт: отступы сняты в
        /// Kerb Navigator со снимков экрана автора и растут с масштабом интерфейса. <paramref name="column"/> - панель
        /// кнопок игры колонкой справа, иначе полосой снизу.
        /// </summary>
        public static void Spot(WindowPlace place, GameScreen screen, bool column, double ui, double apps, double staging,
            double screenWidth, double screenHeight, double width, double height, out double x, out double y)
        {
            double bar = Toolbar * ui * apps + Gap;
            double left = Gap, right = column ? bar : Gap;
            double topLeft = Gap, topRight = Gap;
            double bottomLeft = column ? Gap : bar, bottomRight = bottomLeft;
            switch (screen)
            {
                case GameScreen.Flight:
                    left = 150 * ui * staging + 8;
                    topLeft = 90 * ui;
                    topRight = 40 * ui;
                    bottomLeft = Math.Max(bottomLeft, 210 * ui);
                    bottomRight = Math.Max(bottomRight, 160 * ui);
                    break;
                case GameScreen.Editor:
                    left = 270 * ui;
                    right = Math.Max(right, 50 * ui + 8);
                    topLeft = topRight = 36 * ui;
                    break;
                case GameScreen.Tracking:
                    left = 270 * ui;
                    topLeft = topRight = 36 * ui;
                    break;
            }

            bool onLeft = place >= WindowPlace.LeftTop;
            x = onLeft ? left : screenWidth - width - right;
            double high = screenHeight - height - (onLeft ? bottomLeft : bottomRight);
            double low = onLeft ? topLeft : topRight;
            if (place == WindowPlace.RightBottom || place == WindowPlace.LeftBottom) y = high;
            else if (place == WindowPlace.RightMiddle || place == WindowPlace.LeftMiddle)
                y = Math.Max(low, Math.Min(high, (screenHeight - height) / 2));
            else y = low;
            // Целые точки: на дробных текст окна расплывается.
            x = Math.Round(Math.Max(0, Math.Min(x, screenWidth - width)));
            y = Math.Round(Math.Max(0, Math.Min(y, screenHeight - height)));
        }
    }
}

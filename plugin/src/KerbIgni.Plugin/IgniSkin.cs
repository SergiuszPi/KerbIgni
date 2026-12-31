using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Вид окна Игни - тот же, что у окна Kerb Navigator: размеры, цвета и отступы оттуда (просьба автора 2026-12-23).
    /// Меняются там - поменять и здесь: ссылки на его сборку нет.
    /// </summary>
    internal sealed class IgniSkin
    {
        private static readonly Color Orange = new Color(1f, 0.60f, 0.10f);
        private static readonly Color Text = new Color(0.95f, 0.95f, 0.95f);
        private static readonly Color Muted = new Color(0.62f, 0.64f, 0.68f);
        private static readonly Color Blue = new Color(0.55f, 0.85f, 1f);
        private static readonly Color Lit = new Color(0.45f, 0.88f, 0.45f);

        private const int HeaderSize = 19, BodySize = 18;
        public const int SmallSize = 16;
        private const float MarkSize = 18f;

        public readonly GUISkin Skin;
        public readonly GUIStyle Window, Title, TitleNote, TitleNoteLit, Header, Paragraph, Note, Tab, TabActive, TitleButton, Glyph, Line, Scrollbar;

        /// <summary>Флажок по частям: кружок скина отдельно, подпись нашей надписью (<see cref="Check"/>).</summary>
        private readonly GUIStyle _checkText, _checkMark;

        /// <summary>Unity могла выгрузить текстуры при смене сцены: тогда окно стало бы прозрачным.</summary>
        public bool Stale => Skin == null || Window.normal.background == null;

        /// <summary>Создавать только в OnGUI и до смены GUI.skin: основа - обычный скин Unity.</summary>
        public IgniSkin()
        {
            GUISkin game = HighLogic.Skin;
            // Шрифт задаётся каждому стилю: у надписи скина игры он свой, и цифры с латиницей выходили другим шрифтом
            // (2026-12-23).
            Font font = game.font;

            // Основа - скин Unity, а не игры: у скина игры прокрутка со своим серым фоном, и содержимое было светлее окна.
            Skin = Object.Instantiate(GUI.skin);
            Skin.hideFlags = HideFlags.HideAndDontSave;
            Skin.font = font;
            Skin.horizontalSlider = new GUIStyle(game.horizontalSlider);
            Skin.horizontalSliderThumb = new GUIStyle(game.horizontalSliderThumb);

            var label = new GUIStyle(game.label)
            {
                font = font, fontSize = BodySize, wordWrap = true, clipping = TextClipping.Overflow,
                padding = new RectOffset(2, 2, 2, 2)
            };
            label.normal.textColor = Text;
            Skin.label = label;
            Skin.button = new GUIStyle(game.button) { font = font, fontSize = BodySize, padding = new RectOffset(12, 12, 5, 5) };

            Texture2D row = Solid(new Color(0.16f, 0.17f, 0.20f)), selected = Solid(new Color(0.22f, 0.34f, 0.46f));

            Window = new GUIStyle(game.window) { font = font, padding = new RectOffset(14, 14, 12, 14) };
            Window.normal.background = Window.onNormal.background = Solid(new Color(0.086f, 0.094f, 0.114f));

            Title = new GUIStyle(game.label)
            {
                font = font, fontSize = 21, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(2, 2, 0, 6)
            };
            Title.normal.textColor = Orange;

            // Строка в заголовке - как таймер окна перелёта у Kerb Navigator: надпись, щелчок пропускает, за неё окно
            // таскается; идущее - зелёным.
            TitleNote = new GUIStyle(game.label)
            {
                font = font, fontSize = BodySize, alignment = TextAnchor.MiddleCenter, wordWrap = false,
                clipping = TextClipping.Clip, padding = new RectOffset(), margin = new RectOffset()
            };
            TitleNote.normal.textColor = TitleNote.hover.textColor = Blue;
            TitleNoteLit = new GUIStyle(TitleNote);
            TitleNoteLit.normal.textColor = TitleNoteLit.hover.textColor = Lit;

            Header = new GUIStyle(game.label)
            {
                font = font, fontSize = HeaderSize, fontStyle = FontStyle.Bold, wordWrap = true,
                padding = new RectOffset(2, 2, 2, 4)
            };
            Header.normal.textColor = Orange;

            Paragraph = new GUIStyle(label) { padding = new RectOffset(2, 4, 2, 8) };

            Note = new GUIStyle(label) { fontSize = SmallSize };
            Note.normal.textColor = Muted;

            Tab = new GUIStyle(game.label)
            {
                font = font, fontSize = SmallSize, alignment = TextAnchor.MiddleCenter, wordWrap = false,
                clipping = TextClipping.Clip, padding = new RectOffset(6, 6, 4, 4), margin = new RectOffset(0, 0, 2, 2)
            };
            Tab.normal.background = Tab.hover.background = row;
            Tab.normal.textColor = Text;
            Tab.hover.textColor = Blue;
            TabActive = new GUIStyle(Tab) { fontStyle = FontStyle.Bold };
            TabActive.normal.background = TabActive.hover.background = selected;
            TabActive.hover.textColor = Text;

            _checkText = new GUIStyle(game.label)
            {
                font = font, fontSize = BodySize, wordWrap = true, alignment = TextAnchor.UpperLeft,
                padding = new RectOffset(26, 4, 3, 3), margin = new RectOffset(4, 4, 2, 2)
            };
            _checkText.normal.textColor = Text;
            _checkText.hover.textColor = Blue;
            _checkMark = new GUIStyle(game.toggle)
            {
                padding = new RectOffset(), margin = new RectOffset(), overflow = new RectOffset(),
                fixedWidth = 0f, fixedHeight = 0f
            };

            // Знак рисуется надписью поверх пустой кнопки: отступы кнопки скина увели бы его из середины.
            TitleButton = new GUIStyle(game.button) { padding = new RectOffset(), margin = new RectOffset() };
            Glyph = new GUIStyle(game.label)
            {
                font = font, fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(), margin = new RectOffset()
            };
            Glyph.normal.textColor = Text;

            Line = new GUIStyle { margin = new RectOffset(0, 0, 6, 6) };
            Line.normal.background = Solid(new Color(0.30f, 0.32f, 0.36f));

            Scrollbar = new GUIStyle(game.verticalScrollbar);
            RectOffset bar = Scrollbar.margin;
            Scrollbar.margin = new RectOffset(6, bar.right, bar.top, bar.bottom);
        }

        public float ScrollbarWidth => Mathf.Max(0, Scrollbar.fixedWidth) + Scrollbar.margin.left;

        public void Separator() => GUILayout.Box(GUIContent.none, Line, GUILayout.ExpandWidth(true), GUILayout.Height(1));

        /// <summary>
        /// Флажок с подписью; щёлкнуть можно и по подписи. Возвращает новое состояние. Переключатель скина с текстом
        /// рисовал подпись узким столбиком по букве, поверх строк под ним (2026-12-28, снимок автора): от него здесь
        /// только кружок.
        /// </summary>
        public bool Check(bool on, string text, float width)
        {
            var content = new GUIContent(text);
            Rect row = GUILayoutUtility.GetRect(content, _checkText, GUILayout.Width(width));
            bool pressed = GUI.Button(row, content, _checkText);
            GUI.Toggle(new Rect(row.x + 2f, row.y + 3f, MarkSize, MarkSize), on, GUIContent.none, _checkMark);
            return pressed ? !on : on;
        }

        // Без HideAndDontSave текстура уничтожается при смене сцены.
        private static Texture2D Solid(Color color)
        {
            var texture = new Texture2D(1, 1, TextureFormat.ARGB32, false) { hideFlags = HideFlags.HideAndDontSave };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}

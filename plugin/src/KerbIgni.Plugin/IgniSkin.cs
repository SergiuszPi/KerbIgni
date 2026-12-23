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

        private const int HeaderSize = 19, BodySize = 18;
        public const int SmallSize = 16;
        /// <summary>Имена стилей для GUI.skin.GetStyle.</summary>
        public const string HeaderName = "KerbIgniHeader", NoteName = "KerbIgniNote";

        public readonly GUISkin Skin;
        public readonly GUIStyle Window, Title, Header, Paragraph, Note, Tab, TabActive, TitleButton, Glyph, Toggle, Line, Scrollbar;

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
            Skin.textField = new GUIStyle(game.textField)
            {
                font = font, fontSize = BodySize, alignment = TextAnchor.MiddleRight, padding = new RectOffset(6, 6, 3, 3)
            };

            Texture2D row = Solid(new Color(0.16f, 0.17f, 0.20f)), selected = Solid(new Color(0.22f, 0.34f, 0.46f));

            Window = new GUIStyle(game.window) { font = font, padding = new RectOffset(14, 14, 12, 14) };
            Window.normal.background = Window.onNormal.background = Solid(new Color(0.086f, 0.094f, 0.114f));

            Title = new GUIStyle(game.label)
            {
                font = font, fontSize = 21, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(2, 2, 0, 6)
            };
            Title.normal.textColor = Orange;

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

            // Знак рисуется надписью поверх пустой кнопки: отступы кнопки скина увели бы его из середины.
            TitleButton = new GUIStyle(game.button) { padding = new RectOffset(), margin = new RectOffset() };
            Glyph = new GUIStyle(game.label)
            {
                font = font, fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(), margin = new RectOffset()
            };
            Glyph.normal.textColor = Text;

            // У скина переключатель узкий, подпись сидит ниже кружка.
            Toggle = new GUIStyle(game.toggle)
            {
                font = font, fontSize = BodySize, alignment = TextAnchor.MiddleLeft, contentOffset = new Vector2(7, 0),
                padding = new RectOffset(26, 4, 3, 3), margin = new RectOffset(0, 14, 3, 3)
            };
            Toggle.normal.textColor = Toggle.onNormal.textColor = Toggle.focused.textColor = Text;
            Toggle.hover.textColor = Toggle.onHover.textColor = Toggle.onFocused.textColor = Blue;

            // Страницу голоса рисует и Kerb Navigator (StoryVoice.Draw), а у него от этого стиля есть только Skin.
            Skin.toggle = Toggle;
            Skin.customStyles = new[]
            {
                new GUIStyle(Header) { name = HeaderName }, new GUIStyle(Note) { name = NoteName }
            };

            Line = new GUIStyle { margin = new RectOffset(0, 0, 6, 6) };
            Line.normal.background = Solid(new Color(0.30f, 0.32f, 0.36f));

            Scrollbar = new GUIStyle(game.verticalScrollbar);
            RectOffset bar = Scrollbar.margin;
            Scrollbar.margin = new RectOffset(6, bar.right, bar.top, bar.bottom);
        }

        public float ScrollbarWidth => Mathf.Max(0, Scrollbar.fixedWidth) + Scrollbar.margin.left;

        /// <summary>
        /// Переключатель, у которого щёлкается и подпись (замечено автором 2026-12-23). У GUILayout.Toggle с текстом место на
        /// экране выходит уже подписи: она рисуется за ним, а щелчок ловится только внутри. Ширину обычной надписи IMGUI
        /// считает верно, место берётся по ней. Так же сделано в Kerb Navigator (WindowStyles.Check). Стили из GUI.skin:
        /// страницу голоса рисует и он.
        /// </summary>
        public static bool Check(bool on, string text, float maxWidth)
        {
            GUIStyle toggle = GUI.skin.toggle;
            var content = new GUIContent(text);
            float width = Mathf.Min(maxWidth,
                Mathf.Ceil(GUI.skin.label.CalcSize(content).x + toggle.padding.horizontal + toggle.contentOffset.x));
            Rect rect = GUILayoutUtility.GetRect(width, toggle.CalcHeight(content, width), toggle, GUILayout.ExpandWidth(false));
            return GUI.Toggle(rect, on, content, toggle);
        }

        public void Separator() => GUILayout.Box(GUIContent.none, Line, GUILayout.ExpandWidth(true), GUILayout.Height(1));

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

using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Вид окна Игни: копия скина игры с шрифтом крупнее (умолчания IMGUI мельче штатных окон) и сплошным фоном, сквозь
    /// фон скина видно ангар и карту. Цвета те же, что у окна Kerb Navigator.
    /// </summary>
    internal sealed class IgniSkin
    {
        private static readonly Color Orange = new Color(1f, 0.60f, 0.10f);
        private static readonly Color Text = new Color(0.95f, 0.95f, 0.95f);
        private static readonly Color Muted = new Color(0.62f, 0.64f, 0.68f);
        private static readonly Color Blue = new Color(0.55f, 0.85f, 1f);

        public readonly GUISkin Skin;
        public readonly GUIStyle Window, Title, Header, Paragraph, Note, Tab, TabActive, TitleButton, Glyph, Toggle, Line, Scrollbar;

        /// <summary>Unity могла выгрузить текстуры при смене сцены: тогда окно стало бы прозрачным.</summary>
        public bool Stale => Skin == null || Window.normal.background == null;

        public IgniSkin()
        {
            Skin = Object.Instantiate(HighLogic.Skin);
            Skin.hideFlags = HideFlags.HideAndDontSave;
            Skin.label.fontSize = Skin.button.fontSize = Skin.textField.fontSize = 15;
            Skin.label.normal.textColor = Text;
            Skin.label.wordWrap = true;

            Texture2D row = Solid(new Color(0.16f, 0.17f, 0.20f)), selected = Solid(new Color(0.22f, 0.34f, 0.46f));

            Window = new GUIStyle(HighLogic.Skin.window) { padding = new RectOffset(14, 14, 12, 14) };
            Window.normal.background = Window.onNormal.background = Solid(new Color(0.086f, 0.094f, 0.114f));

            Title = new GUIStyle(Skin.label) { fontSize = 21, fontStyle = FontStyle.Bold, wordWrap = false };
            Title.normal.textColor = Orange;
            Title.padding = new RectOffset(2, 2, 0, 6);

            Header = new GUIStyle(Skin.label) { fontSize = 19, fontStyle = FontStyle.Bold };
            Header.normal.textColor = Orange;
            Header.padding = new RectOffset(2, 2, 4, 2);

            Paragraph = new GUIStyle(Skin.label) { fontSize = 17 };
            Paragraph.padding = new RectOffset(2, 4, 2, 8);

            Note = new GUIStyle(Paragraph) { fontSize = 15 };
            Note.normal.textColor = Muted;

            Tab = new GUIStyle(HighLogic.Skin.label)
            {
                fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Clip,
                padding = new RectOffset(4, 4, 4, 4), margin = new RectOffset(0, 0, 2, 2)
            };
            Tab.normal.background = Tab.hover.background = row;
            Tab.normal.textColor = Text;
            Tab.hover.textColor = Blue;
            TabActive = new GUIStyle(Tab) { fontStyle = FontStyle.Bold };
            TabActive.normal.background = TabActive.hover.background = selected;
            TabActive.hover.textColor = Text;

            // Знак рисуется надписью поверх пустой кнопки: отступы кнопки скина увели бы его из середины.
            TitleButton = new GUIStyle(HighLogic.Skin.button) { padding = new RectOffset(), margin = new RectOffset() };
            Glyph = new GUIStyle(HighLogic.Skin.label)
            {
                fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(), margin = new RectOffset()
            };
            Glyph.normal.textColor = Text;

            // У скина переключатель узкий, подпись сидит ниже кружка: отступы те же, что в Kerb Navigator.
            Toggle = new GUIStyle(HighLogic.Skin.toggle)
            {
                fontSize = 17, alignment = TextAnchor.MiddleLeft, contentOffset = new Vector2(7, 0),
                padding = new RectOffset(26, 4, 3, 3), margin = new RectOffset(0, 14, 3, 3)
            };
            Toggle.normal.textColor = Toggle.onNormal.textColor = Text;
            Toggle.hover.textColor = Toggle.onHover.textColor = Blue;

            Line = new GUIStyle { margin = new RectOffset(0, 0, 6, 6) };
            Line.normal.background = Solid(new Color(0.30f, 0.32f, 0.36f));

            Scrollbar = new GUIStyle(HighLogic.Skin.verticalScrollbar);
            RectOffset bar = Scrollbar.margin;
            Scrollbar.margin = new RectOffset(6, bar.right, bar.top, bar.bottom);
        }

        public float ScrollbarWidth => Scrollbar.fixedWidth + Scrollbar.margin.left;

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

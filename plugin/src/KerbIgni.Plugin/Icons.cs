using UnityEngine;

namespace KerbIgni
{
    /// <summary>Жёлтая звезда. Рисуется кодом, а не символом ★: у шрифта игры этого знака может не оказаться.</summary>
    internal static class StarIcon
    {
        private static readonly Color Yellow = new Color(1f, 0.80f, 0.18f, 1f);

        public static Texture2D Make(int size)
        {
            // Десять вершин, начиная с верхнего луча; ось Y текстуры смотрит вверх.
            float scale = size / 20f;
            var centre = new Vector2(size / 2f, size / 2f - 0.4f * scale);
            var star = new Vector2[10];
            for (int i = 0; i < star.Length; i++)
            {
                float angle = Mathf.Deg2Rad * (90f + i * 36f);
                star[i] = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * ((i % 2 == 0 ? 9.2f : 3.9f) * scale);
            }

            var texture = new Texture2D(size, size, TextureFormat.ARGB32, false)
            {
                wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear,
                // Без этого текстура умрёт при первой смене сцены.
                hideFlags = HideFlags.HideAndDontSave
            };
            for (int x = 0; x < size; x++)
                for (int y = 0; y < size; y++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    bool inside = false;
                    float edge = float.MaxValue;
                    for (int i = 0, j = star.Length - 1; i < star.Length; j = i++)
                    {
                        Vector2 a = star[j], b = star[i];
                        if ((b.y > p.y) != (a.y > p.y) && p.x < (a.x - b.x) * (p.y - b.y) / (a.y - b.y) + b.x) inside = !inside;
                        Vector2 ab = b - a;
                        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                        edge = Mathf.Min(edge, (p - (a + ab * t)).magnitude);
                    }
                    // Сплошная заливка со сглаженным краем в полпикселя.
                    float alpha = inside ? 1f : Mathf.Clamp01(1f - edge * 2f);
                    texture.SetPixel(x, y, new Color(Yellow.r, Yellow.g, Yellow.b, alpha));
                }
            texture.Apply();
            return texture;
        }
    }

    /// <summary>
    /// Крестик закрытия в заголовке окна, тоже кодом (2026-12-25, образец - Kerb Navigator). Был глифом «×»: надпись
    /// центрирует строку шрифта, а знак умножения стоит в ней ниже середины, и крестик сидел в кнопке не по центру.
    /// </summary>
    internal static class CrossIcon
    {
        public const int Size = 16;

        // Arm - насколько конец черты отходит от центра по каждой оси.
        private const float Arm = 4.8f, HalfWidth = 1.3f;
        private static readonly Color Glyph = new Color(0.95f, 0.95f, 0.95f, 1f);
        private static Texture2D _texture;

        public static Texture2D Texture
        {
            get
            {
                if (_texture != null) return _texture;
                _texture = new Texture2D(Size, Size, TextureFormat.ARGB32, false)
                {
                    wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
                };
                for (int x = 0; x < Size; x++)
                    for (int y = 0; y < Size; y++)
                    {
                        // Фигура симметрична по обеим осям: хватает расстояния до одной черты в одной четверти.
                        var d = new Vector2(Mathf.Abs(x + 0.5f - Size / 2f), Mathf.Abs(y + 0.5f - Size / 2f));
                        float along = Mathf.Clamp((d.x + d.y) / 2f, 0f, Arm);
                        float alpha = Mathf.Clamp01(0.5f - ((d - new Vector2(along, along)).magnitude - HalfWidth));
                        _texture.SetPixel(x, y, new Color(Glyph.r, Glyph.g, Glyph.b, alpha));
                    }
                _texture.Apply();
                return _texture;
            }
        }
    }

    /// <summary>
    /// Шестерёнка в заголовке окна (2026-12-24, образец - Kerb Navigator). Тоже кодом: знака «⚙» в шрифте игры может не
    /// оказаться, и вместо него вышел бы пустой квадрат.
    /// </summary>
    internal static class GearIcon
    {
        public const int Size = 18;

        private const int Teeth = 8;
        private const float Rim = 5.6f, Hole = 2.4f, ToothCentre = 6.5f;
        private static readonly Vector2 ToothHalf = new Vector2(1.9f, 1.45f);
        private static readonly Color Glyph = new Color(0.95f, 0.95f, 0.95f, 1f);
        private static Texture2D _texture;

        public static Texture2D Texture
        {
            get
            {
                if (_texture != null) return _texture;
                _texture = new Texture2D(Size, Size, TextureFormat.ARGB32, false)
                {
                    wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
                };
                for (int x = 0; x < Size; x++)
                    for (int y = 0; y < Size; y++)
                    {
                        // Расстояние до края фигуры в пикселях, внутри отрицательное: из него и сглаживание.
                        float alpha = Mathf.Clamp01(0.5f - Distance(new Vector2(x + 0.5f - Size / 2f, y + 0.5f - Size / 2f)));
                        _texture.SetPixel(x, y, new Color(Glyph.r, Glyph.g, Glyph.b, alpha));
                    }
                _texture.Apply();
                return _texture;
            }
        }

        // Обод с отверстием и зубьями: точка поворачивается к оси ближайшего зуба, и все восемь считаются одним.
        private static float Distance(Vector2 d)
        {
            float step = 2f * Mathf.PI / Teeth;
            float axis = Mathf.Round(Mathf.Atan2(d.y, d.x) / step) * step;
            float cos = Mathf.Cos(axis), sin = Mathf.Sin(axis);
            var tooth = new Vector2(Mathf.Abs(d.x * cos + d.y * sin - ToothCentre), Mathf.Abs(d.y * cos - d.x * sin)) - ToothHalf;
            float box = Vector2.Max(tooth, Vector2.zero).magnitude + Mathf.Min(Mathf.Max(tooth.x, tooth.y), 0f);
            float r = d.magnitude;
            return Mathf.Max(Mathf.Min(r - Rim, box), Hole - r);
        }
    }
}

using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Карта цвета Игни в памяти: по ней фумаролы и россыпи находят серные пятна. Одна на всех (2026-12-17): раньше
    /// карту держала сама Volcanism, а россыпям нужна та же, и вторая копия съела бы ещё 32 МБ. Читается при первом
    /// обращении; когда сцена закрывается, каждый из пользователей зовёт Release.
    /// </summary>
    internal static class GroundMap
    {
        private static Color32[] _map;
        private static int _width, _height;
        private static bool _failed;

        public static bool Ready
        {
            get
            {
                if (_map != null) return true;
                if (!_failed) Load();
                return _map != null;
            }
        }

        private static void Load()
        {
            Texture2D image = LavaAssets.Image("Igni_scaled_color.png");
            if (image == null)
            {
                _failed = true;
                return;
            }
            _width = image.width;
            _height = image.height;
            _map = image.GetPixels32();
            Object.Destroy(image);
        }

        public static void Release()
        {
            _map = null;
            _failed = false;
        }

        // Сколько в точке серы по карте цвета, 0..1: средние цвета и отбор по тону. Тон берётся шире, чем в SulfurDetail:
        // сера и рыжая (2026-12-28: у вулкана жёлтое на карте стало рыжим выбросом, в игре под дымкой земля осталась
        // рыже-жёлтой, а кристаллы на ней пропали, замечено автором). Красные выбросы серой не считаются.
        public static double Sulfur(double lat, double lon)
        {
            if (_map == null) return 0;
            double u = 0.25 - lon / 360;
            u -= System.Math.Floor(u);
            int x = System.Math.Min(_width - 1, (int)(u * _width));
            int y = System.Math.Max(0, System.Math.Min(_height - 1, (int)((lat / 180 + 0.5) * _height)));
            Color32 c = _map[y * _width + x];
            float red = Mathf.Max(c.r, 1);
            float hue = Mathf.Clamp01((c.g / red - 0.46f) / 0.08f) * Mathf.Clamp01((0.68f - c.b / red) / 0.1f);
            return hue * Mathf.Clamp01((c.r - 34) / 164f);
        }
    }
}

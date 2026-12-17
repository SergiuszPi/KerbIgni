using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Числа кипения, брызг, фумарол и шипения, которые меняет панель. Всё, кроме числа струй и дальности шипения, -
    /// множители чисел в коде. Значения по умолчанию подобраны автором на панели 2026-12-16.
    /// </summary>
    internal static class VolcanoTuning
    {
        public static float Bubbles = 2.5f, BubbleSize = 3, BubbleRate = 1;
        public static float SprayRate = 4, SpraySpeed = 3, SpraySize = 3;
        public static float MidVents = 80, FogVents = 120, FogAlpha = 2.65f, FogSize = 1.5f;
        public static float MaxVents = 108, VentChance = 1.21f, SteamSpeed = 2.04f, SteamSize = 1.075f, SteamRate = 3,
            SteamAlpha = 1.74f, SteamWhite = 1;
        public static float HissVolume = 1, HissDistance = 450;
        // Размер конуса и глыб у жерла, 0 - без них.
        public static float RockSize = 1;

        /// <summary>Растёт, когда струи надо собрать заново.</summary>
        public static int Version;

        public static void ApplyBubbles()
        {
            Shader.SetGlobalFloat("_IgniBubbles", Bubbles);
            Shader.SetGlobalFloat("_IgniBubbleSize", BubbleSize);
            Shader.SetGlobalFloat("_IgniBubbleRate", BubbleRate);
        }
    }

    /// <summary>
    /// ВРЕМЕННАЯ панель (2026-12-16): ползунки кипения и серных выбросов в полёте у Игни, по образцу AtmoTuner.
    /// Плотность и громкость без игры не увидеть, а каждая проба через код стоила бы перезапуска. Когда цифры
    /// подобраны и перенесены в Volcanism и VolcanoTuning, панель удалить. Подписи не переведены: игрок её не увидит.
    /// Видна, когда в отладке Kerb Navigator включена эта панель (IgniSettings); Alt+U прячет на время.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class VolcanoTuner : MonoBehaviour
    {
        private const string BodyName = "Igni";
        private const string Lock = "KerbIgniVolcanoTuner";

        private sealed class Slider
        {
            public string Key, Label;
            public float Min, Max, Start;
            public Func<float> Get;
            public Action<float> Set;
            public bool Vents;      // струи надо собрать заново
        }

        private static Slider[] _sliders;

        private bool _shown = true;
        private bool _locked;
        // Когда пересобрать струи: не на каждом шаге ползунка, а после паузы.
        private float _rebuildAt = -1;
        private Rect _window = new Rect(500, 100, 430, 0);

        private static Slider S(string key, string label, float min, float max, Func<float> get, Action<float> set,
            bool vents = false)
        {
            return new Slider { Key = key, Label = label, Min = min, Max = max, Start = get(), Get = get, Set = set, Vents = vents };
        }

        // Один раз за запуск: исходные значения берутся до первой правки.
        private static Slider[] Sliders => _sliders ?? (_sliders = new[]
        {
            S("Bubbles", "Пузыри: заметность", 0, 2.5f, () => VolcanoTuning.Bubbles, v => VolcanoTuning.Bubbles = v),
            S("BubbleSize", "Пузыри: размер", 0.3f, 3, () => VolcanoTuning.BubbleSize, v => VolcanoTuning.BubbleSize = v),
            S("BubbleRate", "Пузыри: скорость", 0, 3, () => VolcanoTuning.BubbleRate, v => VolcanoTuning.BubbleRate = v),
            S("SprayRate", "Брызги: частота", 0, 4, () => VolcanoTuning.SprayRate, v => VolcanoTuning.SprayRate = v),
            S("SpraySpeed", "Брызги: высота", 0.3f, 3, () => VolcanoTuning.SpraySpeed, v => VolcanoTuning.SpraySpeed = v),
            S("SpraySize", "Брызги: размер", 0.3f, 3, () => VolcanoTuning.SpraySize, v => VolcanoTuning.SpraySize = v),
            S("MaxVents", "Струи: не больше", 0, 200, () => VolcanoTuning.MaxVents, v => VolcanoTuning.MaxVents = v, true),
            S("VentChance", "Струи: густота мест", 0, 4, () => VolcanoTuning.VentChance, v => VolcanoTuning.VentChance = v, true),
            S("SteamSpeed", "Пар: высота", 0.2f, 3, () => VolcanoTuning.SteamSpeed, v => VolcanoTuning.SteamSpeed = v, true),
            S("SteamSize", "Пар: толщина", 0.2f, 3, () => VolcanoTuning.SteamSize, v => VolcanoTuning.SteamSize = v, true),
            S("SteamRate", "Пар: клубов в секунду", 0.2f, 3, () => VolcanoTuning.SteamRate, v => VolcanoTuning.SteamRate = v, true),
            S("SteamAlpha", "Пар: плотность", 0, 3, () => VolcanoTuning.SteamAlpha, v => VolcanoTuning.SteamAlpha = v, true),
            S("SteamWhite", "Пар: белизна (меньше - желтее)", 0.3f, 1.5f, () => VolcanoTuning.SteamWhite, v => VolcanoTuning.SteamWhite = v, true),
            S("RockSize", "Глыбы у жерла: размер (0 - нет)", 0, 3, () => VolcanoTuning.RockSize, v => VolcanoTuning.RockSize = v, true),
            S("MidVents", "Дальние струи: не больше", 0, 200, () => VolcanoTuning.MidVents, v => VolcanoTuning.MidVents = v, true),
            S("FogVents", "Туман: число клубов", 0, 300, () => VolcanoTuning.FogVents, v => VolcanoTuning.FogVents = v, true),
            S("FogAlpha", "Туман: плотность", 0, 4, () => VolcanoTuning.FogAlpha, v => VolcanoTuning.FogAlpha = v, true),
            S("FogSize", "Туман: размер клубов", 0.2f, 3, () => VolcanoTuning.FogSize, v => VolcanoTuning.FogSize = v, true),
            S("HissVolume", "Шипение: громкость", 0, 2, () => VolcanoTuning.HissVolume, v => VolcanoTuning.HissVolume = v),
            S("HissDistance", "Шипение: дальность, м", 50, 1500, () => VolcanoTuning.HissDistance, v => VolcanoTuning.HissDistance = v),
        });

        private void Update()
        {
            if (Input.GetKey(KeyCode.LeftAlt) && Input.GetKeyDown(KeyCode.U)) _shown = !_shown;
            if (_rebuildAt >= 0 && Time.unscaledTime >= _rebuildAt)
            {
                _rebuildAt = -1;
                VolcanoTuning.Version++;
            }
        }

        private bool Visible
        {
            get
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                return _shown && IgniSettings.VolcanoPanel && body != null && body.bodyName == BodyName;
            }
        }

        private void OnGUI()
        {
            bool visible = Visible;
            if (visible)
            {
                GUI.skin = HighLogic.Skin;
                _window = GUILayout.Window(GetInstanceID(), _window, Draw, "Игни: вулканы (Alt+U)", GUILayout.Width(430));
            }
            // Без замка колесо мыши над окном заодно крутит камеру.
            bool over = visible && _window.Contains(Event.current.mousePosition);
            if (over == _locked) return;
            _locked = over;
            if (over) InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS | ControlTypes.MAP_UI, Lock);
            else InputLockManager.RemoveControlLock(Lock);
        }

        private void Draw(int id)
        {
            foreach (Slider s in Sliders)
            {
                float old = s.Get();
                GUILayout.BeginHorizontal();
                GUILayout.Label(s.Label, GUILayout.Width(220));
                float value = GUILayout.HorizontalSlider(old, s.Min, s.Max, GUILayout.Width(130));
                GUILayout.Label(value.ToString("0.##", CultureInfo.InvariantCulture), GUILayout.Width(60));
                GUILayout.EndHorizontal();
                if (value != old) Change(s, value);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Записать")) Save();
            if (GUILayout.Button("Вернуть исходное"))
                foreach (Slider s in Sliders) Change(s, s.Start);
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        private void Change(Slider s, float value)
        {
            s.Set(value);
            VolcanoTuning.ApplyBubbles();
            if (s.Vents) _rebuildAt = Time.unscaledTime + 0.3f;
        }

        private static void Save()
        {
            var text = new StringBuilder();
            foreach (Slider s in Sliders)
                text.Append(s.Key).Append(" = ").Append(s.Get().ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                File.WriteAllText(LavaAssets.Data + "volcano_tuned.txt", text.ToString(), new UTF8Encoding(false));
                ScreenMessages.PostScreenMessage("Записано в PluginData/volcano_tuned.txt", 4f);
            }
            catch (IOException e)
            {
                ScreenMessages.PostScreenMessage("Не записалось: " + e.Message, 6f);
            }
            Debug.Log("[KerbIgni] Подобранные вулканы:\n" + text);
        }

        private void OnDestroy()
        {
            InputLockManager.RemoveControlLock(Lock);
        }
    }
}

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
        public static float RockSize = 1.56f;
        // Россыпи по земле (ScatterField): густота, размер, дальность (множители) и тени, 0 или 1.
        public static float ScatterDensity = 1.94f, ScatterSize = 1.29f, ScatterRange = 1, ScatterShadows = 1, ScatterBump = 1;
        // Серные кристаллы (2026-12-17): высота и густота - множители, число - кристаллов в кусте и в шпиле с спутниками.
        // Общие густота и размер россыпи на них не действуют: автору было не подобрать, когда ползунки множат друг друга.
        public static float ClusterHeight = 2.32f, ClusterDensity = 3.18f, ClusterCrystals = 10;
        public static float SpireHeight = 2.53f, SpireDensity = 0.64f, SpireCrystals = 5;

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
        private Rect _crystalWindow = new Rect(950, 100, 430, 0);
        private static Slider[] _crystalSliders, _fountainSliders;
        private Rect _fountainWindow = new Rect(1400, 100, 430, 0);

        private static Slider S(string key, string label, float min, float max, Func<float> get, Action<float> set,
            bool vents = false)
        {
            // Исходное значение стоит в середине шкалы (просьба автора 2026-12-17): шкала симметрична вокруг него, от min до 2*start-min.
            float start = get();
            float top = 2 * start - min > min ? 2 * start - min : max;
            return new Slider { Key = key, Label = label, Min = min, Max = top, Start = start, Get = get, Set = set, Vents = vents };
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
            S("ScatterDensity", "Россыпи: густота (0 - нет)", 0, 4, () => VolcanoTuning.ScatterDensity, v => VolcanoTuning.ScatterDensity = v, true),
            S("ScatterSize", "Россыпи: размер", 0.3f, 3, () => VolcanoTuning.ScatterSize, v => VolcanoTuning.ScatterSize = v, true),
            S("ScatterRange", "Россыпи: дальность", 0.3f, 2, () => VolcanoTuning.ScatterRange, v => VolcanoTuning.ScatterRange = v, true),
            S("ScatterShadows", "Россыпи: тени (0 - нет, 1 - есть)", 0, 1, () => VolcanoTuning.ScatterShadows, v => VolcanoTuning.ScatterShadows = v),
            S("ScatterBump", "Россыпи: рельеф камня", 0, 3, () => VolcanoTuning.ScatterBump, v => VolcanoTuning.ScatterBump = v),
            S("MidVents", "Дальние струи: не больше", 0, 200, () => VolcanoTuning.MidVents, v => VolcanoTuning.MidVents = v, true),
            S("FogVents", "Туман: число клубов", 0, 300, () => VolcanoTuning.FogVents, v => VolcanoTuning.FogVents = v, true),
            S("FogAlpha", "Туман: плотность", 0, 4, () => VolcanoTuning.FogAlpha, v => VolcanoTuning.FogAlpha = v, true),
            S("FogSize", "Туман: размер клубов", 0.2f, 3, () => VolcanoTuning.FogSize, v => VolcanoTuning.FogSize = v, true),
            S("HissVolume", "Шипение: громкость", 0, 2, () => VolcanoTuning.HissVolume, v => VolcanoTuning.HissVolume = v),
            S("HissDistance", "Шипение: дальность, м", 50, 1500, () => VolcanoTuning.HissDistance, v => VolcanoTuning.HissDistance = v),
        });

        // Серные кристаллы (2026-12-17): высота и число отдельно для кустов (до 330 м) и шпилей (до 1,5 км).
        private static Slider[] CrystalSliders => _crystalSliders ?? (_crystalSliders = new[]
        {
            S("ClusterHeight", "Кусты: высота", 0.2f, 4, () => VolcanoTuning.ClusterHeight, v => VolcanoTuning.ClusterHeight = v, true),
            S("ClusterDensity", "Кусты: густота (0 - нет)", 0, 5, () => VolcanoTuning.ClusterDensity, v => VolcanoTuning.ClusterDensity = v, true),
            S("ClusterCrystals", "Кусты: кристаллов в кусте", 1, 16, () => VolcanoTuning.ClusterCrystals, v => VolcanoTuning.ClusterCrystals = Mathf.Round(v), true),
            S("SpireHeight", "Шпили: высота", 0.2f, 4, () => VolcanoTuning.SpireHeight, v => VolcanoTuning.SpireHeight = v, true),
            S("SpireDensity", "Шпили: густота (0 - нет)", 0, 5, () => VolcanoTuning.SpireDensity, v => VolcanoTuning.SpireDensity = v, true),
            S("SpireCrystals", "Шпили: кристаллов в шпиле", 1, 8, () => VolcanoTuning.SpireCrystals, v => VolcanoTuning.SpireCrystals = Mathf.Round(v), true),
        });

        // Лавовые фонтаны (2026-12-17): свой переключатель в Kerb Navigator (FountainPanel) и своя запись.
        private static Slider[] FountainSliders => _fountainSliders ?? (_fountainSliders = new[]
        {
            S("MinHeight", "Высота: от, м", 5, 150, () => FountainTuning.MinHeight, v => FountainTuning.MinHeight = v),
            S("MaxHeight", "Высота: до, м", 5, 300, () => FountainTuning.MaxHeight, v => FountainTuning.MaxHeight = v),
            S("Height", "Высота: множитель", 0.3f, 3, () => FountainTuning.Height, v => FountainTuning.Height = v),
            S("Rate", "Частота (в секунду, 0 - нет)", 0, 3, () => FountainTuning.Rate, v => FountainTuning.Rate = v),
            S("MaxActive", "Одновременно не больше", 1, 20, () => FountainTuning.MaxActive, v => FountainTuning.MaxActive = Mathf.Round(v)),
            S("Range", "Дальность, м", 500, 12000, () => FountainTuning.Range, v => FountainTuning.Range = v),
            S("Duration", "Длительность струи, с", 0.5f, 10, () => FountainTuning.Duration, v => FountainTuning.Duration = v),
            S("DropSize", "Капли: размер", 0.3f, 4, () => FountainTuning.DropSize, v => FountainTuning.DropSize = v),
            S("Glow", "Яркость и густота", 0.2f, 3, () => FountainTuning.Glow, v => FountainTuning.Glow = v),
            S("Volume", "Звук: громкость", 0, 2, () => FountainTuning.Volume, v => FountainTuning.Volume = v),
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

        private bool OnIgni
        {
            get
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                return _shown && body != null && body.bodyName == BodyName;
            }
        }

        // Окно кристаллов включается своим переключателем в Kerb Navigator (CrystalPanel), независимо от панели вулканов.
        private void OnGUI()
        {
            bool volcano = OnIgni && IgniSettings.VolcanoPanel;
            bool crystal = OnIgni && IgniSettings.CrystalPanel;
            bool fountain = OnIgni && IgniSettings.FountainPanel;
            if (volcano || crystal || fountain) GUI.skin = HighLogic.Skin;
            if (fountain)
                _fountainWindow = GUILayout.Window(GetInstanceID() + 2, _fountainWindow, DrawFountains,
                    "Игни: лавовые фонтаны (Alt+U)", GUILayout.Width(430));
            if (volcano)
                _window = GUILayout.Window(GetInstanceID(), _window, Draw, "Игни: эффекты и камни (Alt+U)", GUILayout.Width(430));
            if (crystal)
                _crystalWindow = GUILayout.Window(GetInstanceID() + 1, _crystalWindow, DrawCrystals, "Игни: серные кристаллы (Alt+U)",
                    GUILayout.Width(430));
            // Без замка колесо мыши над окном заодно крутит камеру.
            bool over = (volcano && _window.Contains(Event.current.mousePosition))
                || (crystal && _crystalWindow.Contains(Event.current.mousePosition))
                || (fountain && _fountainWindow.Contains(Event.current.mousePosition));
            if (over == _locked) return;
            _locked = over;
            if (over) InputLockManager.SetControlLock(ControlTypes.CAMERACONTROLS | ControlTypes.MAP_UI, Lock);
            else InputLockManager.RemoveControlLock(Lock);
        }

        private void DrawFountains(int id)
        {
            DrawSliders(FountainSliders);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Записать")) SaveFountains();
            if (GUILayout.Button("Вернуть исходное"))
                foreach (Slider s in FountainSliders) Change(s, s.Start);
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        private static void SaveFountains()
        {
            var text = new StringBuilder();
            foreach (Slider s in FountainSliders)
                text.Append(s.Key).Append(" = ").Append(s.Get().ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                File.WriteAllText(LavaAssets.Data + "fountain_tuned.txt", text.ToString(), new UTF8Encoding(false));
                ScreenMessages.PostScreenMessage("Записано в PluginData/fountain_tuned.txt", 4f);
            }
            catch (IOException e)
            {
                ScreenMessages.PostScreenMessage("Не записалось: " + e.Message, 6f);
            }
            Debug.Log("[KerbIgni] Подобранные фонтаны:\n" + text);
        }

        private void DrawCrystals(int id)
        {
            DrawSliders(CrystalSliders);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Записать")) Save();
            if (GUILayout.Button("Вернуть исходное"))
                foreach (Slider s in CrystalSliders) Change(s, s.Start);
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        private void Draw(int id)
        {
            DrawSliders(Sliders);

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Записать")) Save();
            if (GUILayout.Button("Вернуть исходное"))
                foreach (Slider s in Sliders) Change(s, s.Start);
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        private void DrawSliders(Slider[] list)
        {
            foreach (Slider s in list)
            {
                float old = s.Get();
                GUILayout.BeginHorizontal();
                GUILayout.Label(s.Label, GUILayout.Width(220));
                float value = GUILayout.HorizontalSlider(old, s.Min, s.Max, GUILayout.Width(130));
                GUILayout.Label(value.ToString("0.##", CultureInfo.InvariantCulture), GUILayout.Width(60));
                GUILayout.EndHorizontal();
                if (value != old) Change(s, value);
            }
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
            foreach (Slider s in CrystalSliders)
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

using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Числа кипения, брызг, фумарол и шипения, которые меняет панель. С 2026-12-17 это сами величины в метрах,
    /// секундах и долях, а не множители кода (запись панели не зависит от базы, которую потом поменяют в коде):
    /// брызги, пар, туман, шипение и глыбы. Множителями остаются пузыри (параметры шейдера), густота мест струй и
    /// россыпи: у них в коде таблица правил, единого числа нет. Значения по умолчанию подобраны автором на панели
    /// 2026-12-16 и пересчитаны в единицы без смены вида (база x множитель).
    /// </summary>
    internal static class VolcanoTuning
    {
        public static float Bubbles = 2.5f, BubbleSize = 3, BubbleRate = 1;
        public static float SprayRate = 88.89f, SpraySpeed = 21, SpraySize = 3.6f;
        public static float MidVents = 80, FogVents = 120, FogAlpha = 0.3445f, FogSize = 270;
        public static float MaxVents = 108, VentChance = 1.21f, SteamSpeed = 18.36f, SteamSize = 32.25f, SteamRate = 21,
            SteamAlpha = 0.3132f, SteamWhite = 1;
        public static float HissVolume = 0.5f, HissDistance = 450;
        // Размер конуса и глыб у жерла у струи силы 1, м; 0 - без них.
        public static float RockSize = 5.46f;
        // Россыпи по земле (ScatterField): густота, размер, дальность (множители) и тени, 0 или 1.
        public static float ScatterDensity = 1.94f, ScatterSize = 1.29f, ScatterRange = 1, ScatterShadows = 1, ScatterBump = 1;
        // Крупные камни твёрдые в этом радиусе от аппаратов у земли, м (ScatterSolid); 0 - все проходимые.
        public static float SolidRadius = 100;
        // Серные кристаллы (2026-12-17): высота и густота - множители, число - кристаллов в кусте и в шпиле с спутниками.
        // Общие густота и размер россыпи на них не действуют: автору было не подобрать, когда ползунки множат друг друга.
        // Густота кустов 2026-12-22: было 3,18, автор на панели убавил до 0,7 и сделал это значением по умолчанию.
        public static float ClusterHeight = 2.32f, ClusterDensity = 0.7f, ClusterCrystals = 10;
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
    /// Вкладки «Эффекты», «Кристаллы», «Фонтаны» и «Сезон» окна Игни: ползунки действуют в полёте у Игни. Плотность и громкость
    /// без игры не увидеть, а каждая проба через код стоила бы перезапуска. До 2026-12-23 это были три своих окна, которые
    /// включал Kerb Navigator.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class VolcanoTuner : MonoBehaviour
    {
        private const string BodyName = "Igni";

        internal static VolcanoTuner Instance { get; private set; }

        private sealed class Slider
        {
            public string Key, Fallback;
            // Каждый раз заново: снимкам окна (WindowShots) меняют язык на ходу.
            public string Label => Loc.T(Key, Fallback);
            public float Min, Max, Start;
            public Func<float> Get;
            public Action<float> Set;
            public bool Vents;      // струи надо собрать заново
        }

        private static Slider[] _sliders;

        // Когда пересобрать струи: не на каждом шаге ползунка, а после паузы.
        private float _rebuildAt = -1;
        private static Slider[] _crystalSliders, _fountainSliders, _seasonSliders;

        private static Slider S(string key, string label, float min, float max, Func<float> get, Action<float> set,
            bool vents = false)
        {
            // Исходное значение стоит в середине шкалы (просьба автора 2026-12-17): шкала симметрична вокруг него, от min до 2*start-min.
            float start = get();
            float top = 2 * start - min > min ? 2 * start - min : max;
            return new Slider { Key = key, Fallback = label, Min = min, Max = top, Start = start, Get = get, Set = set, Vents = vents };
        }

        // Один раз за запуск: исходные значения берутся до первой правки.
        private static Slider[] Sliders => _sliders ?? (_sliders = new[]
        {
            S("Bubbles", "Пузыри: заметность", 0, 2.5f, () => VolcanoTuning.Bubbles, v => VolcanoTuning.Bubbles = v),
            S("BubbleSize", "Пузыри: размер", 0.3f, 3, () => VolcanoTuning.BubbleSize, v => VolcanoTuning.BubbleSize = v),
            S("BubbleRate", "Пузыри: скорость", 0, 3, () => VolcanoTuning.BubbleRate, v => VolcanoTuning.BubbleRate = v),
            S("SprayRate", "Брызги: всплесков в секунду", 0, 200, () => VolcanoTuning.SprayRate, v => VolcanoTuning.SprayRate = v),
            S("SpraySpeed", "Брызги: скорость, м/с", 6, 60, () => VolcanoTuning.SpraySpeed, v => VolcanoTuning.SpraySpeed = v),
            S("SpraySize", "Брызги: размер, м", 1, 10, () => VolcanoTuning.SpraySize, v => VolcanoTuning.SpraySize = v),
            S("MaxVents", "Струи: не больше", 0, 200, () => VolcanoTuning.MaxVents, v => VolcanoTuning.MaxVents = v, true),
            S("VentChance", "Струи: густота мест", 0, 4, () => VolcanoTuning.VentChance, v => VolcanoTuning.VentChance = v, true),
            S("SteamSpeed", "Пар: скорость, м/с", 3, 54, () => VolcanoTuning.SteamSpeed, v => VolcanoTuning.SteamSpeed = v, true),
            S("SteamSize", "Пар: размер клуба, м", 6, 90, () => VolcanoTuning.SteamSize, v => VolcanoTuning.SteamSize = v, true),
            S("SteamRate", "Пар: клубов в секунду", 4, 60, () => VolcanoTuning.SteamRate, v => VolcanoTuning.SteamRate = v, true),
            S("SteamAlpha", "Пар: плотность", 0, 1, () => VolcanoTuning.SteamAlpha, v => VolcanoTuning.SteamAlpha = v, true),
            S("SteamWhite", "Пар: белизна (меньше - желтее)", 0.3f, 1.5f, () => VolcanoTuning.SteamWhite, v => VolcanoTuning.SteamWhite = v, true),
            S("RockSize", "Глыбы у жерла: размер, м (0 - нет)", 0, 10, () => VolcanoTuning.RockSize, v => VolcanoTuning.RockSize = v, true),
            S("ScatterDensity", "Россыпи: густота (0 - нет)", 0, 4, () => VolcanoTuning.ScatterDensity, v => VolcanoTuning.ScatterDensity = v, true),
            S("ScatterSize", "Россыпи: размер", 0.3f, 3, () => VolcanoTuning.ScatterSize, v => VolcanoTuning.ScatterSize = v, true),
            S("ScatterRange", "Россыпи: дальность", 0.3f, 2, () => VolcanoTuning.ScatterRange, v => VolcanoTuning.ScatterRange = v, true),
            S("ScatterShadows", "Россыпи: тени (0 - нет, 1 - есть)", 0, 1, () => VolcanoTuning.ScatterShadows, v => VolcanoTuning.ScatterShadows = v),
            S("ScatterBump", "Россыпи: рельеф камня", 0, 3, () => VolcanoTuning.ScatterBump, v => VolcanoTuning.ScatterBump = v),
            S("SolidRadius", "Камни: твёрдые вокруг аппаратов, м (0 - нет)", 0, 200, () => VolcanoTuning.SolidRadius, v => VolcanoTuning.SolidRadius = v),
            S("MidVents", "Дальние струи: не больше", 0, 200, () => VolcanoTuning.MidVents, v => VolcanoTuning.MidVents = v, true),
            S("FogVents", "Туман: число клубов", 0, 300, () => VolcanoTuning.FogVents, v => VolcanoTuning.FogVents = v, true),
            S("FogAlpha", "Туман: плотность", 0, 1, () => VolcanoTuning.FogAlpha, v => VolcanoTuning.FogAlpha = v, true),
            S("FogSize", "Туман: размер клубов, м", 40, 600, () => VolcanoTuning.FogSize, v => VolcanoTuning.FogSize = v, true),
            S("HissVolume", "Шипение: громкость", 0, 1, () => VolcanoTuning.HissVolume, v => VolcanoTuning.HissVolume = v),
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

        /// <summary>
        /// Применяет числа из volcano_tuned.txt и fountain_tuned.txt, которые игрок записал кнопкой «Записать»
        /// (2026-12-17). Списки ползунков строятся до этого, поэтому «Вернуть исходное» возвращает вид мода, а не
        /// сохранённый. Ключи, которых в файле нет или которые не разобрались, остаются как есть.
        /// </summary>
        internal static void LoadSaved()
        {
            ApplySaved(Sliders, "volcano_tuned.txt");
            ApplySaved(CrystalSliders, "volcano_tuned.txt");
            ApplySaved(FountainSliders, "fountain_tuned.txt");
            ApplySaved(SeasonSliders, "season_tuned.txt");
            VolcanoTuning.ApplyBubbles();
        }

        private static void ApplySaved(Slider[] list, string file)
        {
            var values = TunedFile.ReadCurrent(file);
            if (values.Count == 0) return;
            int applied = 0;
            foreach (Slider s in list)
                if (values.TryGetValue(s.Key, out string text) && TunedFile.TryFloat(text, out float value))
                {
                    s.Set(value);
                    applied++;
                }
            Debug.Log("[KerbIgni] Сохранённые числа " + file + ": применено " + applied + " из " + list.Length);
        }

        // Лавовые фонтаны (2026-12-17): своя вкладка и своя запись.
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

        // Сезон на земле (2026-12-23): своя вкладка и своя запись. Все числа - значения на пике сезона.
        private static Slider[] SeasonSliders => _seasonSliders ?? (_seasonSliders = new[]
        {
            S("SeasonFountainHeight", "Фонтаны: высота, раз", 1, 4, () => SeasonTuning.FountainHeight, v => SeasonTuning.FountainHeight = v),
            S("SeasonFountainRate", "Фонтаны: частота, раз", 1, 4, () => SeasonTuning.FountainRate, v => SeasonTuning.FountainRate = v),
            S("SeasonVents", "Струи: число, раз", 1, 2, () => SeasonTuning.Vents, v => SeasonTuning.Vents = v),
            S("SeasonSteam", "Пар и туман: густота, раз", 1, 3, () => SeasonTuning.Steam, v => SeasonTuning.Steam = v),
            S("SeasonLakeRise", "Озеро в кратере: подъём, м", 0, 240, () => SeasonTuning.LakeRise, v => SeasonTuning.LakeRise = v),
            S("SeasonRumble", "Гул: громкость", 0, 1, () => SeasonTuning.Rumble, v => SeasonTuning.Rumble = v),
            S("SeasonTremorChance", "Толчки: частота (0 - нет)", 0, 1, () => SeasonTuning.TremorChance, v => SeasonTuning.TremorChance = v),
            S("SeasonShake", "Толчки: дрожь камеры", 0, 2, () => SeasonTuning.Shake, v => SeasonTuning.Shake = v),
            S("SeasonSway", "Толчки: качание аппарата, м/с²", 0, 1, () => SeasonTuning.Sway, v => SeasonTuning.Sway = v),
            S("SeasonBombChance", "Бомбы: частота (0 - нет)", 0, 1, () => SeasonTuning.BombChance, v => SeasonTuning.BombChance = v),
            S("SeasonBombClose", "Бомбы: доля близких", 0, 1, () => SeasonTuning.BombClose, v => SeasonTuning.BombClose = v),
            S("SeasonBombDirect", "Бомбы: доля прямых попаданий", 0, 1, () => SeasonTuning.BombDirect, v => SeasonTuning.BombDirect = v),
            S("SeasonBombSize", "Бомбы: размер глыбы, м", 0.5f, 6, () => SeasonTuning.BombSize, v => SeasonTuning.BombSize = v),
            S("SeasonBombFlightVolume", "Бомбы: громкость полёта", 0, 2, () => SeasonTuning.BombFlightVolume, v => SeasonTuning.BombFlightVolume = v),
            S("SeasonBombImpactVolume", "Бомбы: громкость удара", 0, 2, () => SeasonTuning.BombImpactVolume, v => SeasonTuning.BombImpactVolume = v),
        });

        private void Awake() => Instance = this;

        private void Update()
        {
            if (_rebuildAt >= 0 && Time.unscaledTime >= _rebuildAt)
            {
                _rebuildAt = -1;
                VolcanoTuning.Version++;
            }
        }

        internal bool Ready
        {
            get
            {
                CelestialBody body = FlightGlobals.currentMainBody;
                return body != null && body.bodyName == BodyName;
            }
        }

        internal void DrawFountains()
        {
            DrawSliders(FountainSliders);
        }

        internal void DrawFountainButtons()
        {
            if (IgniWindow.FooterButton(Loc.T("btn_save", "Записать"))) SaveOwn(FountainSliders, "fountain_tuned.txt");
            if (IgniWindow.FooterButton(Loc.T("btn_reset", "Вернуть исходное")))
                foreach (Slider s in FountainSliders) Change(s, s.Start);
        }

        internal void DrawSeason() => DrawSliders(SeasonSliders);

        internal void DrawSeasonButtons()
        {
            if (IgniWindow.FooterButton(Loc.T("btn_save", "Записать"))) SaveOwn(SeasonSliders, "season_tuned.txt");
            if (IgniWindow.FooterButton(Loc.T("btn_reset", "Вернуть исходное")))
                foreach (Slider s in SeasonSliders) Change(s, s.Start);
        }

        // Вкладка со своим файлом: фонтаны и сезон.
        private static void SaveOwn(Slider[] list, string file)
        {
            var text = new StringBuilder(TunedFile.Header);
            foreach (Slider s in list)
                text.Append(s.Key).Append(" = ").Append(s.Get().ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                File.WriteAllText(LavaAssets.Data + file, text.ToString(), new UTF8Encoding(false));
                ScreenMessages.PostScreenMessage(Loc.T("msg_saved", "Записано в PluginData/{0}", file), 4f);
            }
            catch (IOException e)
            {
                ScreenMessages.PostScreenMessage(Loc.T("msg_failed", "Не записалось: {0}", e.Message), 6f);
            }
            Debug.Log("[KerbIgni] Подобранные числа " + file + ":\n" + text);
        }

        internal void DrawCrystals()
        {
            DrawSliders(CrystalSliders);
        }

        internal void DrawCrystalButtons()
        {
            if (IgniWindow.FooterButton(Loc.T("btn_save", "Записать"))) Save();
            if (IgniWindow.FooterButton(Loc.T("btn_reset", "Вернуть исходное")))
                foreach (Slider s in CrystalSliders) Change(s, s.Start);
        }

        internal void Draw()
        {
            DrawSliders(Sliders);
        }

        // Ряд внизу окна, вне прокрутки (просьба автора 2026-12-23); им же пользуется Kerb Navigator, по имени.
        internal void DrawButtons()
        {
            if (IgniWindow.FooterButton(Loc.T("btn_save", "Записать"))) Save();
            if (IgniWindow.FooterButton(Loc.T("btn_reset", "Вернуть исходное")))
                foreach (Slider s in Sliders) Change(s, s.Start);
        }

        private void DrawSliders(Slider[] list)
        {
            foreach (Slider s in list)
            {
                float old = s.Get();
                float value = IgniWindow.Slider(s.Label, old, s.Min, s.Start, s.Max, "0.##");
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
            var text = new StringBuilder(TunedFile.Header);
            foreach (Slider s in Sliders)
                text.Append(s.Key).Append(" = ").Append(s.Get().ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            foreach (Slider s in CrystalSliders)
                text.Append(s.Key).Append(" = ").Append(s.Get().ToString("0.###", CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                File.WriteAllText(LavaAssets.Data + "volcano_tuned.txt", text.ToString(), new UTF8Encoding(false));
                ScreenMessages.PostScreenMessage(Loc.T("msg_saved", "Записано в PluginData/{0}", "volcano_tuned.txt"), 4f);
            }
            catch (IOException e)
            {
                ScreenMessages.PostScreenMessage(Loc.T("msg_failed", "Не записалось: {0}", e.Message), 6f);
            }
            Debug.Log("[KerbIgni] Подобранные вулканы:\n" + text);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}

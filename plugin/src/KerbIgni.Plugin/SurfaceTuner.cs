using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Панель отладки (2026-12-16): цвет земли Игни ползунками прямо в полёте - каждая проба через карты и конфиг
    /// стоила бы перезапуска. «Сохранить» пишет числа в файл; записанные числа действуют и при закрытой панели (2026-12-17). Пока файла нет и панель выключена в
    /// настройках, планета выглядит как без неё. Подписи не переведены: панель только для отладки.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class SurfaceTuner : MonoBehaviour
    {
        private const string BodyName = "Igni";

        private sealed class Slider
        {
            public string Key, Label;
            public float Min, Max, Value, Start;
        }

        private readonly Slider _basalt = S("basalt", "Базальт: яркость", 0.2f, 2.5f);
        private readonly Slider _sulfur = S("sulfur", "Сера: яркость", 0.2f, 1.6f);
        private readonly Slider _saturation = S("saturation", "Сера: насыщенность", 0, 1.8f);
        private readonly Slider _blend = S("noiseBlend", "Шум цвета: сила", 0, 0.6f);
        private readonly Slider _noise = S("noiseBrightness", "Шум цвета: яркость", 0, 2.5f);
        private readonly Slider _albedo = S("albedo", "Материал: яркость (сразу)", 0.2f, 2.5f);
        private Slider[] All => new[] { _basalt, _sulfur, _saturation, _blend, _noise, _albedo };

        private Rect _window = new Rect(520, 100, 320, 0);
        private bool _on;
        private PQS _surface;
        private PQSMod_VertexSimplexNoiseColor _noiseMod;
        private PQSMod _alphaMod;
        private SurfaceTint _tint;
        private Color _colorStart, _colorEnd;
        private int _noiseOrder, _alphaOrder;
        private float _albedoStart;
        // Числа, с которыми построен рельеф. Перестройка замораживает игру почти на секунду, а при исходных числах даёт
        // тот же рельеф: раньше панель строила его заново при каждом открытии и закрытии (2026-12-22).
        private float[] _built;
        private string _status = "";

        private static string FilePath => LavaAssets.Data + "surface_tuned.txt";

        // Один раз за запуск: файл текущей версии есть, значит, числа применяются и при закрытой панели.
        private static bool? _hasSaved;
        private static bool HasSaved => (_hasSaved ?? (_hasSaved = TunedFile.ReadCurrent("surface_tuned.txt").Count > 0)).Value;

        private static Slider S(string key, string label, float min, float max)
        {
            return new Slider { Key = key, Label = Loc.T(key, label), Min = min, Max = max, Value = 1, Start = 1 };
        }

        private void Update()
        {
            CelestialBody body = FlightGlobals.currentMainBody;
            // Записанные числа действуют и при закрытой панели (2026-12-17): панели остаются в релизе.
            bool wanted = body != null && body.bodyName == BodyName && (IgniSettings.SurfacePanel || HasSaved);
            if (wanted && !_on) TurnOn(body.pqsController);
            else if (!wanted && _on) TurnOff(true);
        }

        private void OnDestroy()
        {
            // При смене сцены сферу не перестраивать: игра разбирает её сама.
            if (_on) TurnOff(false);
        }

        private void TurnOn(PQS surface)
        {
            if (surface == null || surface.surfaceMaterial == null) return;
            _surface = surface;
            _noiseMod = surface.GetComponentInChildren<PQSMod_VertexSimplexNoiseColor>();
            _alphaMod = surface.GetComponentInChildren<PQSMod_AltitudeAlpha>();
            if (_noiseMod == null || _alphaMod == null) return;

            _colorStart = _noiseMod.colorStart;
            _colorEnd = _noiseMod.colorEnd;
            _noiseOrder = _noiseMod.order;
            _alphaOrder = _alphaMod.order;
            _albedoStart = surface.surfaceMaterial.GetFloat("_albedoBrightness");
            _blend.Start = _noiseMod.blend;
            _albedo.Start = 1;
            foreach (Slider s in All) s.Value = s.Start;
            _built = Shape(false);
            Load();

            // Перекраска идёт сразу после карты цвета: до шума, чтобы его ползунки действовали отдельно.
            var go = new GameObject("KerbIgniTint");
            go.transform.SetParent(surface.transform, false);
            _tint = go.AddComponent<SurfaceTint>();
            _tint.sphere = surface;
            _tint.order = _noiseOrder;
            _tint.modEnabled = true;
            _noiseMod.order = _noiseOrder + 1;
            _alphaMod.order = _noiseOrder + 2;
            _on = true;
            ApplyLive();
            Apply();
        }

        private void TurnOff(bool rebuild)
        {
            _on = false;
            bool changed = !Same(_built, Shape(false));
            if (_tint != null) DestroyImmediate(_tint.gameObject);
            if (_noiseMod != null)
            {
                _noiseMod.colorStart = _colorStart;
                _noiseMod.colorEnd = _colorEnd;
                _noiseMod.blend = _blend.Start;
                _noiseMod.order = _noiseOrder;
            }
            if (_alphaMod != null) _alphaMod.order = _alphaOrder;
            if (_surface == null) return;
            _surface.surfaceMaterial.SetFloat("_albedoBrightness", _albedoStart);
            SurfaceLayer.Tune(1, 1, 1, 1);
            if (rebuild && changed) Rebuild();
        }

        // Действует сразу, без перестройки рельефа; зовётся и из окна на каждом кадре, и при включении (без окна).
        private void ApplyLive()
        {
            _surface.surfaceMaterial.SetFloat("_albedoBrightness", _albedoStart * _albedo.Value);
            SurfaceLayer.Tune(_basalt.Value, _sulfur.Value, _saturation.Value, _albedo.Value);
        }

        private void Apply()
        {
            _tint.Basalt = _basalt.Value;
            _tint.Sulfur = _sulfur.Value;
            _tint.Saturation = _saturation.Value;
            _noiseMod.blend = _blend.Value;
            _noiseMod.colorStart = Scale(_colorStart, _noise.Value);
            _noiseMod.colorEnd = Scale(_colorEnd, _noise.Value);
            float[] shape = Shape(true);
            if (Same(_built, shape)) return;
            _built = shape;
            Rebuild();
        }

        // Ползунки, которые попадают в рельеф (яркость материала действует без перестройки): текущие или исходные.
        private float[] Shape(bool current)
        {
            Slider[] list = { _basalt, _sulfur, _saturation, _blend, _noise };
            var values = new float[list.Length];
            for (int i = 0; i < list.Length; i++) values[i] = current ? list[i].Value : list[i].Start;
            return values;
        }

        private static bool Same(float[] a, float[] b)
        {
            for (int i = 0; i < a.Length; i++)
                if (a[i] != b[i]) return false;
            return true;
        }

        // Пока рельеф строится заново, земли под аппаратом нет: без удержания он проваливается.
        private void Rebuild()
        {
            OrbitPhysicsManager.HoldVesselUnpack(90);
            foreach (Vessel v in FlightGlobals.VesselsLoaded)
                if (!v.packed) v.GoOnRails();
            _surface.RebuildSphere();
        }

        private static Color Scale(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, c.a);

        private void OnGUI()
        {
            if (!_on || !IgniSettings.SurfacePanel) return;
            _window = GUILayout.Window(12180717, _window, Draw, Loc.T("title_surface", "Игни: цвет земли"), HighLogic.Skin.window);
        }

        private void Draw(int id)
        {
            foreach (Slider s in All)
            {
                GUILayout.Label(s.Label + ": " + s.Value.ToString("F2", CultureInfo.InvariantCulture), HighLogic.Skin.label);
                s.Value = GUILayout.HorizontalSlider(s.Value, s.Min, s.Max, HighLogic.Skin.horizontalSlider,
                    HighLogic.Skin.horizontalSliderThumb);
            }
            ApplyLive();
            if (GUILayout.Button(Loc.T("btn_apply", "Применить"), HighLogic.Skin.button)) Apply();
            if (GUILayout.Button(Loc.T("btn_clear", "Сбросить"), HighLogic.Skin.button))
            {
                foreach (Slider s in All) s.Value = s.Start;
                Apply();
            }
            if (GUILayout.Button(Loc.T("btn_save", "Записать"), HighLogic.Skin.button)) Save();
            if (_status.Length > 0) GUILayout.Label(_status, HighLogic.Skin.label);
            if (GUILayout.Button(Loc.T("btn_close", "Закрыть"), HighLogic.Skin.button)) IgniSettings.SurfacePanel = false;
            GUI.DragWindow();
        }

        private void Save()
        {
            var text = new StringBuilder(TunedFile.Header);
            foreach (Slider s in All)
                text.Append(s.Key).Append(" = ").Append(s.Value.ToString("F3", CultureInfo.InvariantCulture)).Append('\n');
            try
            {
                File.WriteAllText(FilePath, text.ToString(), new UTF8Encoding(false));
                _status = Loc.T("msg_saved", "Записано в PluginData/{0}", "surface_tuned.txt");
                _hasSaved = true;
            }
            catch (IOException e)
            {
                _status = Loc.T("msg_failed", "Не записалось: {0}", e.Message);
            }
            Debug.Log("[KerbIgni] Цвет земли:\n" + text);
        }

        private void Load()
        {
            var values = TunedFile.ReadCurrent("surface_tuned.txt");
            foreach (Slider s in All)
                if (values.TryGetValue(s.Key, out string text) && TunedFile.TryFloat(text, out float v))
                    s.Value = Mathf.Clamp(v, s.Min, s.Max);
        }
    }

    /// <summary>Перекраска вершин по виду точки: жёлтая - сера, тёмная тёплая - базальт, остальное не трогается.</summary>
    public class SurfaceTint : PQSMod
    {
        public float Basalt = 1, Sulfur = 1, Saturation = 1;

        public override void OnSetup() => requirements = PQS.ModiferRequirements.MeshColorChannel;

        public override void OnVertexBuild(PQS.VertexBuildData data)
        {
            Color c = data.vertColor;
            float red = Mathf.Max(c.r, 0.001f);
            float yellow = Mathf.Clamp01((c.g / red - 0.66f) / 0.1f) * Mathf.Clamp01((0.6f - c.b / red) / 0.15f);
            // Тёмный и не синий: ночная сторона синее, лава ярче.
            float dark = Mathf.Clamp01((0.40f - c.r) / 0.1f) * Mathf.Clamp01((c.r - c.b + 0.02f) / 0.02f) * (1 - yellow);

            float grey = c.grayscale;
            Color sulfur = new Color(grey + (c.r - grey) * Saturation, grey + (c.g - grey) * Saturation,
                grey + (c.b - grey) * Saturation) * Sulfur;
            Color result = Color.Lerp(c, sulfur, yellow);
            float k = Mathf.Lerp(1, Basalt, dark);
            data.vertColor = new Color(result.r * k, result.g * k, result.b * k, c.a);
        }
    }
}

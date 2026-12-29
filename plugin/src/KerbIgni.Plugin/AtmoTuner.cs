using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Вкладка «Свечение» окна Игни: ползунки свечения атмосферы в записи Scatterer. Каждая проба значений через конфиг
    /// стоила бы перезапуска игры. Scatterer берётся рефлексией: без него мод должен работать. Доступна в полёте и на
    /// станции слежения. До 2026-12-23 была своим окном, которое включал Kerb Navigator.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.EveryScene, false)]
    public class AtmoTuner : MonoBehaviour
    {
        private const string BodyName = "Igni";

        internal static AtmoTuner Instance { get; private set; }

        internal bool Ready => _node != null;

        private sealed class Slider
        {
            public string Field, Key, Fallback;
            // Каждый раз заново: снимкам окна (WindowShots) меняют язык на ходу.
            public string Label => Loc.T(Key, Fallback);
            public int Axis;            // компонент вектора, -1 - обычное число
            public float Max, Value, Start;
        }

        // Пересчитываются только кнопкой: Scatterer заново строит таблицы рассеяния, это секунды.
        private readonly Slider[] _slow =
        {
            S("BETA_MSca", "Жёлтая дымка: красный", 0, 0.03f),
            S("BETA_MSca", "Жёлтая дымка: зелёный", 1, 0.03f),
            S("BETA_MSca", "Жёлтая дымка: синий", 2, 0.03f),
            S("m_betaR", "Рэлей: красный", 0, 0.03f),
            S("m_betaR", "Рэлей: зелёный", 1, 0.03f),
            S("m_betaR", "Рэлей: синий", 2, 0.03f),
            S("HR", "Толщина слоя Рэлея, км", -1, 15f),
            S("HM", "Толщина слоя дымки, км", -1, 15f),
            S("m_mieG", "Сияние вокруг солнца", -1, 0.95f),
        };

        // Действуют сразу. Первые пять лежат в configPoints, последние два - на самом SkyNode.
        private readonly Slider[] _fast =
        {
            S("skyExposure", "Яркость неба и ободка", -1, 2f),
            S("skyAlpha", "Плотность неба и ободка", -1, 1f),
            S("scatteringExposure", "Яркость дымки на поверхности", -1, 2f),
            S("postProcessAlpha", "Плотность дымки на поверхности", -1, 1f),
            S("extinctionThickness", "Затемнение сквозь дымку", -1, 5f),
            S("rimBlend", "Кромка диска: смешивание", -1, 100f),
            S("rimpower", "Кромка диска: степень", -1, 1000f),
        };
        private const int PointFields = 5;

        private Component _node;
        private float _nextSearch;

        private static Slider S(string field, string label, int axis, float max)
            => new Slider { Field = field, Key = axis < 0 ? field : field + axis, Fallback = label, Axis = axis, Max = max };

        private void Awake() => Instance = this;

        private void Update()
        {
            if (HighLogic.LoadedScene != GameScenes.FLIGHT && HighLogic.LoadedScene != GameScenes.TRACKSTATION) return;
            if (_node != null || Time.unscaledTime < _nextSearch) return;
            _nextSearch = Time.unscaledTime + 1;
            _node = FindNode();
            if (_node == null) return;
            ReadValues();
            LoadSaved();
        }

        private static Component FindNode()
        {
            Type type = null;
            foreach (AssemblyLoader.LoadedAssembly a in AssemblyLoader.loadedAssemblies)
                if (type == null) type = a.assembly.GetType("Scatterer.SkyNode");
            if (type == null) return null;

            // Купол неба Scatterer создаёт позже самого узла, в UpdateNode, а ApplyAtmoFromUI в конце меняет его размер
            // (IL, 2026-12-29). Без ожидания пересчёт сохранённых чисел мог упасть на пустом поле.
            FieldInfo dome = type.GetField("skySphere", BindingFlags.Instance | BindingFlags.NonPublic);

            foreach (UnityEngine.Object found in FindObjectsOfType(type))
            {
                if (dome != null && dome.GetValue(found) == null) continue;
                object manager = Get(found, "prolandManager");
                var body = manager == null ? null : Get(manager, "parentCelestialBody") as CelestialBody;
                if (body != null && body.bodyName == BodyName) return (Component)found;
            }
            return null;
        }

        private static object Get(object target, string field)
            => target.GetType().GetField(field).GetValue(target);

        private static void Set(object target, string field, object value)
            => target.GetType().GetField(field).SetValue(target, value);

        private IList Points => (IList)Get(_node, "configPoints");

        private void ReadValues()
        {
            foreach (Slider s in _slow)
            {
                object value = Get(_node, s.Field);
                s.Value = s.Start = s.Axis < 0 ? (float)value : ((Vector3)value)[s.Axis];
            }
            for (int i = 0; i < _fast.Length; i++)
            {
                object target = i < PointFields ? Points[0] : _node;
                _fast[i].Value = _fast[i].Start = (float)Get(target, _fast[i].Field);
            }
        }

        // Числа из atmo_tuned.txt (2026-12-17): применяются, как только найден узел Scatterer, без открытия панели.
        // Start остаётся значением из записи мода, поэтому «Вернуть исходное» возвращает вид мода.
        private void LoadSaved()
        {
            var values = TunedFile.Read("atmo_tuned.txt");
            if (values.Count == 0) return;
            try
            {
                int applied = 0;
                foreach (Slider s in _slow)
                {
                    if (!values.TryGetValue(s.Field, out string text)) continue;
                    string[] parts = text.Split(',');
                    int index = s.Axis < 0 ? 0 : s.Axis;
                    if (index < parts.Length && TunedFile.TryFloat(parts[index].Trim(), out float v))
                    {
                        s.Value = v;
                        applied++;
                    }
                }
                foreach (Slider s in _fast)
                    if (values.TryGetValue(s.Field, out string text) && TunedFile.TryFloat(text, out float v))
                    {
                        s.Value = v;
                        applied++;
                    }
                ApplyFast();
                Recompute();
                Debug.Log("[KerbIgni] Сохранённая атмосфера atmo_tuned.txt: применено " + applied + " из "
                    + (_slow.Length + _fast.Length));
            }
            catch (Exception e)
            {
                Debug.LogError("[KerbIgni] Сохранённая атмосфера не применилась: " + e);
            }
        }

        private void ApplyFast()
        {
            for (int i = 0; i < PointFields; i++)
                foreach (object point in Points)
                    Set(point, _fast[i].Field, _fast[i].Value);

            float blend = _fast[PointFields].Value, power = _fast[PointFields + 1].Value;
            Set(_node, "rimBlend", blend);
            Set(_node, "rimpower", power);
            // Кромку Scatterer пишет в материалы шара один раз при создании, поэтому пишем туда же сами.
            var body = (CelestialBody)Get(Get(_node, "prolandManager"), "parentCelestialBody");
            foreach (Material m in body.scaledBody.GetComponent<MeshRenderer>().sharedMaterials)
            {
                m.SetFloat("_rimBlend", blend);
                m.SetFloat("_rimPower", power);
            }
        }

        private Vector3 Vector(int first)
            => new Vector3(_slow[first].Value, _slow[first + 1].Value, _slow[first + 2].Value);

        // Оба цвета Scatterer принимает как Vector4, а рефлексия Vector3 сама не преобразует. До 2026-12-29 второй шёл
        // без приведения, и вызов всегда падал: сохранённый цвет не применялся, «Пересчитать» не действовала.
        private void Recompute()
        {
            _node.GetType().GetMethod("ApplyAtmoFromUI").Invoke(_node, new[]
            {
                (Vector4)Vector(3), (Vector4)Vector(0),_slow[8].Value, _slow[6].Value, _slow[7].Value,
                Get(_node, "averageGroundReflectance"), Get(_node, "multipleScattering"), (object)false,
                Get(_node, "atmosphereStartRadiusScale"), Get(_node, "useOzone"), Get(_node, "ozoneAbsorption"),
                Get(_node, "ozoneHeight"), Get(_node, "ozoneFalloff"),
            });
        }

        // Строки в том же виде, что в Igni_atmo.cfg: их можно перенести туда без пересчёта.
        private string Report()
        {
            var text = new StringBuilder();
            Func<float, string> f = v => v.ToString("0.#####", CultureInfo.InvariantCulture);
            text.AppendLine("HR = " + f(_slow[6].Value));
            text.AppendLine("HM = " + f(_slow[7].Value));
            text.AppendLine("m_betaR = " + f(_slow[3].Value) + "," + f(_slow[4].Value) + "," + f(_slow[5].Value));
            text.AppendLine("BETA_MSca = " + f(_slow[0].Value) + "," + f(_slow[1].Value) + "," + f(_slow[2].Value));
            text.AppendLine("m_mieG = " + f(_slow[8].Value));
            foreach (Slider s in _fast)
                text.AppendLine(s.Field + " = " + f(s.Value));
            return text.ToString();
        }

        private void Save()
        {
            string path = Path.Combine(KSPUtil.ApplicationRootPath, "GameData/KerbIgni/PluginData/atmo_tuned.txt");
            string report = Report();
            File.WriteAllText(path, report, new UTF8Encoding(false));
            Debug.Log("[KerbIgni] Подобранная атмосфера:\n" + report);
            ScreenMessages.PostScreenMessage(Loc.T("msg_saved", "Записано в PluginData/{0}", "atmo_tuned.txt"), 4f);
        }

        internal void Draw()
        {
            GUILayout.Label(Loc.T("lbl_now", "Сразу:"));
            bool changed = false;
            foreach (Slider s in _fast) changed |= Row(s);
            if (changed) ApplyFast();

            GUILayout.Label(Loc.T("lbl_color", "Цвет (после кнопки «Пересчитать»):"));
            foreach (Slider s in _slow) Row(s);
        }

        // Ряд внизу окна, вне прокрутки (просьба автора 2026-12-23); им же пользуется Kerb Navigator, по имени.
        internal void DrawButtons()
        {
            if (IgniWindow.FooterButton(Loc.T("btn_recompute", "Пересчитать"))) Recompute();
            if (IgniWindow.FooterButton(Loc.T("btn_save", "Записать"))) Save();
            if (IgniWindow.FooterButton(Loc.T("btn_reset", "Вернуть исходное")))
            {
                foreach (Slider s in _slow) s.Value = s.Start;
                foreach (Slider s in _fast) s.Value = s.Start;
                ApplyFast();
                Recompute();
            }
        }

        private static bool Row(Slider s)
        {
            float value = IgniWindow.Slider(s.Label, s.Value, 0, s.Start, s.Max, "0.####");
            if (value == s.Value) return false;
            s.Value = value;
            return true;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }
    }
}

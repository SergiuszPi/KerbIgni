using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Проба океана Игни (2026-12-16). Стоковый океан с расстояния рисовался серыми и плоскими многоугольниками,
    /// настройки материала это не лечили, а причина осталась неизвестной. Прежде чем ставить Unity ради своего
    /// шейдера, проверяем, кто рисует многоугольники: Alt+O по кругу переключает три вида океана без перезапуска.
    /// 0 - как в конфиге, 1 - все куски океана простым пурпурным материалом, 2 - куски океана не рисуются.
    /// Многоугольники стали пурпурными - это сетка океана, и свой шейдер их перекрасит. Остались серыми в виде 1
    /// или видны в виде 2 - их рисует что-то другое. Убирается после пробы.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class OceanProbe : MonoBehaviour
    {
        private const string BodyName = "Igni";

        // Куски океана берутся из пула и переиспользуются, поэтому список обновляется, а не собирается однажды.
        private const float RefreshSeconds = 0.3f;

        private readonly Dictionary<MeshRenderer, Material[]> _stock = new Dictionary<MeshRenderer, Material[]>();
        private Material _probe;
        private int _mode;
        private float _nextRefresh;

        private void Update()
        {
            CelestialBody body = FlightGlobals.currentMainBody;
            if (body == null || body.bodyName != BodyName) return;
            if (!(Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)) || !Input.GetKeyDown(KeyCode.O)) return;

            PQS ocean = FindOcean(body);
            if (ocean == null)
            {
                Say("океана у тела нет");
                return;
            }

            _mode = (_mode + 1) % 3;
            _nextRefresh = 0f;
            if (_mode == 0) Restore();
            Say(_mode == 0 ? "океан 0: как в конфиге" : _mode == 1 ? "океан 1: пурпурный материал" : "океан 2: не рисуется");
            Debug.Log(Describe(body, ocean));
        }

        private void LateUpdate()
        {
            if (_mode == 0 || Time.unscaledTime < _nextRefresh) return;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;

            CelestialBody body = FlightGlobals.currentMainBody;
            if (body == null || body.bodyName != BodyName) return;
            PQS ocean = FindOcean(body);
            if (ocean == null) return;

            foreach (MeshRenderer r in ocean.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!_stock.ContainsKey(r)) _stock.Add(r, r.sharedMaterials);
                if (_mode == 1)
                {
                    r.forceRenderingOff = false;
                    Material probe = Probe();
                    if (probe == null) return;
                    if (r.sharedMaterial != probe || r.sharedMaterials.Length != 1) r.sharedMaterials = new[] { probe };
                }
                else
                {
                    // forceRenderingOff, а не enabled: enabled игра переключает сама при делении кусков.
                    r.forceRenderingOff = true;
                }
            }
        }

        private void OnDestroy()
        {
            Restore();
        }

        private void Restore()
        {
            foreach (KeyValuePair<MeshRenderer, Material[]> pair in _stock)
            {
                if (pair.Key == null) continue;
                pair.Key.forceRenderingOff = false;
                pair.Key.sharedMaterials = pair.Value;
            }
            _stock.Clear();
        }

        private Material Probe()
        {
            if (_probe != null) return _probe;
            Shader shader = Shader.Find("Unlit/Color") ?? Shader.Find("KSP/Unlit");
            if (shader == null)
            {
                Debug.Log("[KerbIgni] Проба океана: простого шейдера не нашлось");
                return null;
            }
            _probe = new Material(shader) { color = Color.magenta };
            return _probe;
        }

        private static PQS FindOcean(CelestialBody body)
        {
            PQS surface = body.pqsController;
            if (surface == null || surface.ChildSpheres == null) return null;
            foreach (PQS child in surface.ChildSpheres)
                if (child != null) return child;
            return null;
        }

        private static void Say(string text)
        {
            ScreenMessages.PostScreenMessage("[KerbIgni] " + text, 4f, ScreenMessageStyle.UPPER_CENTER);
        }

        /// <summary>Чем нарисованы куски океана и на какой высоте стоит камера: чтобы сверить со снимком.</summary>
        private string Describe(CelestialBody body, PQS ocean)
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            var shaders = new Dictionary<string, int>();
            foreach (MeshRenderer r in ocean.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                Material[] materials = _stock.TryGetValue(r, out Material[] saved) ? saved : r.sharedMaterials;
                foreach (Material m in materials)
                {
                    string key = m == null ? "нет материала" : m.name + " / " + m.shader.name;
                    shaders.TryGetValue(key, out int n);
                    shaders[key] = n + 1;
                }
            }

            var sb = new StringBuilder("[KerbIgni] Проба океана: вид ").Append(_mode).Append(", сфера ").Append(ocean.name)
                .Append(", активна ").Append(ocean.isActive);
            if (FlightCamera.fetch != null)
                sb.Append(", высота камеры ")
                  .Append(body.GetAltitude(FlightCamera.fetch.transform.position).ToString("F0", c)).Append(" м");
            foreach (KeyValuePair<string, int> pair in shaders)
                sb.Append("\n  ").Append(pair.Key).Append(": кусков ").Append(pair.Value);
            return sb.ToString();
        }
    }
}

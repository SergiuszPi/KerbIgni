using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Оранжевый свет лавы снизу на аппарат у Игни (2026-12-16). Шейдер лавы светится сам, но ничего не освещает:
    /// над озером аппарат выглядел так же, как над камнем.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class LavaLight : MonoBehaviour
    {
        private const string BodyName = "Igni";
        private const float Intensity = 0.9f;
        // Выше этой высоты над морем свет гаснет, м.
        private const double FadeAltitude = 2500;
        // Над сушей выше этой отметки лавы под аппаратом нет, м.
        private const double ShoreHeight = 200;
        // Слои рельефа (15) и вида с орбиты (10) не освещаются: направленный свет снизу один на весь мир и
        // подсветил бы склоны гор. Исключать можно не больше четырёх слоёв, иначе отложенный рендер Unity
        // (мод Deferred) маску не выполняет.
        private const int Mask = ~((1 << 10) | (1 << 15));

        private Light _light;
        private float _level;

        private void Start()
        {
            _light = new GameObject("KerbIgniLavaLight").AddComponent<Light>();
            _light.type = LightType.Directional;
            _light.color = new Color(1f, 0.42f, 0.10f);
            _light.shadows = LightShadows.None;
            _light.renderMode = LightRenderMode.ForcePixel;
            _light.cullingMask = Mask;
            _light.enabled = false;
        }

        private void OnDestroy()
        {
            if (_light != null) Destroy(_light.gameObject);
        }

        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            float target = 0;
            if (vessel != null && vessel.mainBody.bodyName == BodyName)
            {
                double near = 1 - vessel.altitude / FadeAltitude;
                double sea = 1 - vessel.terrainAltitude / ShoreHeight;
                target = Mathf.Clamp01((float)near) * Mathf.Clamp01((float)sea);
                // Над озером в кратере «море» на своей высоте.
                if (LavaLake.Above(vessel.mainBody, vessel.CoMD))
                    target = Mathf.Max(target, Mathf.Clamp01((float)(1 - (vessel.altitude - LavaLake.Level) / FadeAltitude)));
                target *= target;
                // Внутри чёрной стены раскалённый газ светит на аппарат багровым; сверху темно, поэтому снизу.
                target = Mathf.Max(target, (float)WallNow.Cover(vessel));
                // Свет идёт вверх - от лавы к аппарату.
                _light.transform.rotation = Quaternion.LookRotation((Vector3)vessel.upAxis);
            }

            // Плавно: берег под аппаратом меняет высоту рывками.
            _level = Mathf.MoveTowards(_level, target, Time.deltaTime);
            _light.enabled = _level > 0.001f;
            // Лёгкое дрожание, как от кипящей поверхности.
            _light.intensity = _level * Intensity * (0.9f + 0.2f * Mathf.PerlinNoise(Time.time * 1.5f, 0));
        }
    }
}

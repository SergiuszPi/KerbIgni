using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Не рисует океан Игни с высоты (2026-12-16). Стоковый океан Kopernicus издалека накрывал моря серыми и
    /// плоскими многоугольниками: на 300 км сфера океана уже выключена, а 102 её куска с материалом
    /// OceanMoonWater всё ещё рисовались. Настройки fadeStart, fadeEnd и spaceAltitude этого не лечили, из-за
    /// этого океан один раз убирали совсем. Без него сверху видна карта цвета с лавовыми морями, а аппараты
    /// по-прежнему плавают: прячется только картинка.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class OceanHider : MonoBehaviour
    {
        private const string BodyName = "Igni";

        // Высота камеры. 160 км - это fadeEnd материала океана в Igni.cfg: выше него океан и так должен был
        // пропадать. Возврат чуть ниже порога, чтобы на самой границе вид не мигал.
        private const double HideAbove = 160000;
        private const double ShowBelow = 158000;

        // Куски океана берутся из пула и переиспользуются, поэтому список обновляется, а не собирается однажды.
        private const float RefreshSeconds = 0.3f;

        private CelestialBody _body;
        private PQS _ocean;
        private bool _hidden;
        private float _nextRefresh;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null) enabled = false;
        }

        private void LateUpdate()
        {
            if (FlightCamera.fetch == null) return;
            double altitude = _body.GetAltitude(FlightCamera.fetch.transform.position);
            bool hide = altitude > (_hidden ? ShowBelow : HideAbove);

            if (hide == _hidden && (!hide || Time.unscaledTime < _nextRefresh)) return;
            _hidden = hide;
            _nextRefresh = Time.unscaledTime + RefreshSeconds;
            Apply(hide);
        }

        private void OnDestroy()
        {
            if (_hidden) Apply(false);
        }

        private void Apply(bool hide)
        {
            if (_ocean == null) _ocean = FindOcean(_body);
            if (_ocean == null) return;

            // forceRenderingOff, а не enabled: enabled игра переключает сама при делении кусков.
            foreach (MeshRenderer r in _ocean.GetComponentsInChildren<MeshRenderer>(true))
                r.forceRenderingOff = hide;
        }

        private static PQS FindOcean(CelestialBody body)
        {
            PQS surface = body.pqsController;
            if (surface == null || surface.ChildSpheres == null) return null;
            foreach (PQS child in surface.ChildSpheres)
                if (child != null) return child;
            return null;
        }
    }
}

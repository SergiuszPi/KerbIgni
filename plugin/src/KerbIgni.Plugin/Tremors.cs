using CameraFXModules;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Толчки сезона (2026-12-23): дрожь камеры, гул, а у самого вулкана слабое качание стоящих аппаратов. Дрожь идёт через
    /// CameraFX игры, как от двигателей и взрывов: она учитывает настройку тряски игрока и работает в кабине.
    /// Качание - одно ускорение на все детали сразу и только вдоль земли: соединения и опоры не нагружаются, как не
    /// нагружаются они от собственного веса, а подпрыгнуть аппарату не от чего. Гул остаётся и без «Извержения опасны».
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Tremors : MonoBehaviour
    {
        // Дрожь на полном толчке: поворот около 0,6 градуса и сдвиг в сантиметры, частота, Гц.
        private const float Rotation = 1, Shift = 0.15f, Frequency = 11;
        // После загрузки игра сама опускает аппараты на землю: качать их в это время нельзя.
        private const float Settle = 10;

        private static float _kick;

        private Wobble _wobble;
        private CameraFXCollection _host;
        private AudioSource _rumble;
        private bool _logged;

        /// <summary>Толчок от удара бомбы рядом, 0..1.</summary>
        internal static void Kick(float power) => _kick = Mathf.Max(_kick, Mathf.Clamp01(power));

        private void Start()
        {
            _kick = 0;
            var go = new GameObject("KerbIgniRumble");
            go.transform.SetParent(transform, false);
            _rumble = go.AddComponent<AudioSource>();
            _rumble.spatialBlend = 0;
            _rumble.loop = true;
            _rumble.volume = 0;
        }

        private void OnDestroy()
        {
            if (_host != null && _wobble != null) _host.RemoveFX(_wobble);
        }

        private static double Tremor(double ut) => GroundRules.Tremor(Season.At(ut), ut, SeasonTuning.TremorChance);

        private void Update()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            float shake = 0, sound = 0;
            double strength = SeasonNow.Strength;
            if (vessel != null && vessel.mainBody != null && vessel.mainBody.bodyName == "Igni" && strength > 0)
            {
                double distance = SeasonNow.FromVolcano(vessel, out _, out _);
                double tremor = SeasonNow.Danger && !SeasonNow.Warping ? Tremor(Planetarium.GetUniversalTime()) : 0;
                sound = SeasonTuning.Rumble * (float)GroundRules.Rumble(strength, tremor, distance, vessel.radarAltitude);
                // Перед чёрной стеной гул смолкает, а потом слышно её саму: сперва издалека, внутри - во всю силу.
                float roar = (float)WallNow.Roar(vessel, distance);
                sound = Mathf.Max(sound * (1 - WallNow.Quiet), SeasonTuning.Rumble * roar);
                // В полёте земля камеру не трясёт.
                if (vessel.LandedOrSplashed) shake = (float)(tremor * GroundRules.TremorAt(distance));
                // Аппарат туча не толкает, дрожит только камера, и то у самого края и внутри.
                if (SeasonNow.Danger && !SeasonNow.Warping) shake = Mathf.Max(shake, 0.3f * roar * roar * roar);
                if (shake > 0.2f && !_logged)
                {
                    _logged = true;
                    Debug.Log("[KerbIgni] Первый толчок: сила " + shake.ToString("0.00") + ", до вулкана " + (distance / 1000).ToString("0") + " км");
                }
            }
            _kick = Mathf.MoveTowards(_kick, 0, Time.deltaTime * 1.2f);
            Shake(SeasonTuning.Shake * Mathf.Max(shake, _kick));

            // В паузе и на карте игра звуки мода сама не глушит.
            bool quiet = FlightDriver.Pause || MapView.MapIsEnabled;
            _rumble.volume = quiet ? 0 : Mathf.MoveTowards(_rumble.volume, sound * GameSettings.SHIP_VOLUME, Time.unscaledDeltaTime * 0.5f);
            if (_rumble.volume <= 0)
            {
                if (_rumble.isPlaying) _rumble.Pause();
            }
            else if (!_rumble.isPlaying)
            {
                if (_rumble.clip == null) _rumble.clip = SeasonSound.Rumble();
                _rumble.Play();
            }
        }

        private void Shake(float amplitude)
        {
            if (_wobble == null)
            {
                if (amplitude <= 0 || CameraFX.Instance == null || CameraFX.Instance.FX == null) return;
                _host = CameraFX.Instance.FX;
                _wobble = new Wobble("KerbIgniTremor", 0, Frequency, WobbleModes.All, Views.FlightExternal | Views.FlightInternal,
                    Random.value * 100, Rotation, Shift);
                _host.AddFX(_wobble);
            }
            _wobble.amplitude = amplitude;
        }

        private void FixedUpdate()
        {
            if (!SeasonNow.Danger || SeasonTuning.Sway <= 0 || SeasonNow.Warping || Time.timeSinceLevelLoad < Settle
                || SeasonNow.Strength <= 0) return;
            double ut = Planetarium.GetUniversalTime(), tremor = Tremor(ut);
            if (tremor <= 0) return;
            foreach (Vessel vessel in FlightGlobals.VesselsLoaded)
            {
                if (!Swings(vessel)) continue;
                double distance = SeasonNow.FromVolcano(vessel, out _, out _);
                if (distance >= GroundRules.SwayRange) continue;
                double gravity = vessel.mainBody.GeeASL * PhysicsGlobals.GravitationalAcceleration;
                GroundRules.Sway(ut, tremor, distance, SeasonTuning.Sway, gravity, out double east, out double north);
                Vector3 up = (Vector3)vessel.upAxis;
                Vector3 toNorth = Vector3.ProjectOnPlane(vessel.mainBody.bodyTransform.up, up).normalized;
                Vector3 push = toNorth * (float)north + Vector3.Cross(up, toNorth) * (float)east;
                foreach (Part part in vessel.parts)
                    if (part != null && part.rb != null) part.rb.AddForce(push, ForceMode.Acceleration);
            }
        }

        // Кербонавта игра держит на земле своим креплением, флаг и приборы на грунте вкопаны: их не качать.
        private static bool Swings(Vessel vessel)
        {
            if (vessel == null || vessel.packed || !vessel.Landed || vessel.isEVA || vessel.mainBody.bodyName != "Igni") return false;
            if (vessel.vesselType == VesselType.Flag || vessel.vesselType == VesselType.DeployedSciencePart
                || vessel.vesselType == VesselType.DeployedScienceController || vessel.vesselType == VesselType.DeployedGroundPart) return false;
            if (vessel.precalc != null && vessel.precalc.isEasingGravity) return false;
            foreach (Part part in vessel.parts)
                if (part != null && part.PermanentGroundContact) return false;
            return true;
        }
    }
}

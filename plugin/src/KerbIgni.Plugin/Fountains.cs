using UnityEngine;
using Random = UnityEngine.Random;

namespace KerbIgni
{
    /// <summary>
    /// Числа лавовых фонтанов, которые меняет панель (2026-12-17). Значения по умолчанию подобраны автором в игре
    /// 2026-12-17 (раньше стояла первая прикидка 20-100 м). Шкала каждого ползунка симметрична вокруг значения (VolcanoTuner.S).
    /// </summary>
    internal static class FountainTuning
    {
        // Высота струи, м: от Min до Max, умноженные на Height. Частота - фонтанов в секунду в пределах дальности.
        public static float MinHeight = 10.84f, MaxHeight = 142.74f, Height = 1.04f;
        public static float Rate = 0.8f, MaxActive = 6, Range = 4000, Duration = 2.95f;
        // Размер капель и яркость - множители; дальние капли крупнее, как у брызг.
        public static float DropSize = 1.04f, Glow = 1.06f, Volume = 2;
    }

    /// <summary>
    /// Лавовые фонтаны (2026-12-17): из озера в кратере и из лавовых морей время от времени бьёт короткая яркая струя
    /// в 20-100 м, падает каплями и гаснет. Те же частицы, что у брызг (LavaFx.Emitter), но каждая струя - свой
    /// источник: у неё своя высота и своё время жизни, а у общей системы брызг место меняется на каждый всплеск.
    /// Место выпадает случайно, а не по хешу, как у фумарол: фонтан живёт секунды, и привязка к месту ничего не даёт.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Fountains : MonoBehaviour
    {
        private const string BodyName = "Igni";
        private const double MaxRadarAltitude = 20000;

        private CelestialBody _body;
        private float _nextFountain;
        private int _active;
        private bool _logged;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null) enabled = false;
        }

        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null || vessel.mainBody != _body || _body.pqsController == null
                || vessel.radarAltitude > MaxRadarAltitude || FlightDriver.Pause || FountainTuning.Rate <= 0)
                return;
            // Перед чёрной стеной фонтаны смолкают: новые не бьют, а нынешние доживают свои секунды.
            if (Time.time < _nextFountain || WallNow.Quiet > 0.5f) return;
            // Интервал случайный, иначе фонтаны бьют в такт.
            // Сезон (2026-12-23) умножает и предел: высокие струи живут дольше, и прежний предел съел бы всю прибавку частоты.
            float more = SeasonNow.Factor(SeasonTuning.FountainRate);
            _nextFountain = Time.time + Random.Range(0.5f, 1.5f) / (FountainTuning.Rate * more);
            if (_active >= Mathf.RoundToInt(FountainTuning.MaxActive * more)) return;
            Launch(vessel);
        }

        private void Launch(Vessel vessel)
        {
            // Оси тела, а не мира (как в Volcanism.ToBody): x - долгота 0, y - север, z - долгота 90. Первая версия
            // (2026-12-17) брала вектор в осях мира и считала по нему широту и долготу: места выпадали не у аппарата,
            // фонтанов у моря не было.
            double vesselLat = _body.GetLatitude(vessel.CoMD) * System.Math.PI / 180;
            double vesselLon = _body.GetLongitude(vessel.CoMD) * System.Math.PI / 180;
            Vector3d here = new Vector3d(System.Math.Cos(vesselLat) * System.Math.Cos(vesselLon), System.Math.Sin(vesselLat),
                System.Math.Cos(vesselLat) * System.Math.Sin(vesselLon)) * _body.Radius;
            Vector3d out1 = here.normalized;
            Vector3d east = Vector3d.Cross(out1, new Vector3d(0, 1, 0)).normalized;
            Vector3d north = Vector3d.Cross(east, out1);

            // Лава занимает часть земли вокруг: несколько попыток, пока не выпадет место на ней.
            for (int attempt = 0; attempt < 8; attempt++)
            {
                // Корень даёт ровное покрытие круга, а не россыпь у аппарата.
                float distance = Mathf.Sqrt(Random.value) * FountainTuning.Range;
                float angle = Random.value * Mathf.PI * 2;
                Vector3d dir = (here + (east * Mathf.Cos(angle) + north * Mathf.Sin(angle)) * distance).normalized;
                double lat = System.Math.Asin(System.Math.Max(-1, System.Math.Min(1, dir.y))) * 180 / System.Math.PI;
                double lon = System.Math.Atan2(dir.z, dir.x) * 180 / System.Math.PI;
                double ground = _body.TerrainAltitude(lat, lon, true);
                Vector3d up = _body.GetSurfaceNVector(lat, lon);
                bool lake = ground < LavaLake.Level && LavaLake.Above(_body, _body.position + up * _body.Radius);
                // Море - всё ниже нуля, озеро - внутри кратера; на суше фонтана нет.
                if (ground >= 0 && !lake) continue;
                double level = lake ? LavaLake.Level : 0;
                Fire((Vector3)(_body.position + up * (_body.Radius + level)), (Vector3)up, distance);
                return;
            }
        }

        private void Fire(Vector3 position, Vector3 up, float distance)
        {
            float gravity = (float)(_body.GeeASL * PhysicsGlobals.GravitationalAcceleration);
            float height = Random.Range(FountainTuning.MinHeight, FountainTuning.MaxHeight) * FountainTuning.Height
                * SeasonNow.Factor(SeasonTuning.FountainHeight);
            if (height < 1 || gravity <= 0) return;
            // Высота подъёма h = v^2 / 2g: скорость берётся из неё, чтобы ползунок высоты был в метрах.
            float speed = Mathf.Sqrt(2 * gravity * height);
            float flight = 2 * speed / gravity;
            float duration = FountainTuning.Duration * Random.Range(0.6f, 1.4f);
            // Капли в десятки сантиметров за километры меньше пикселя: растут с расстоянием.
            float grow = Mathf.Pow(Mathf.Max(1, distance / 300), 0.7f);
            float size = FountainTuning.DropSize * grow;

            var root = new GameObject("KerbIgniFountain");
            root.transform.SetParent(_body.bodyTransform, true);
            root.transform.position = position;

            float glow = FountainTuning.Glow;
            // Капли: узкий конус, разброс скоростей даёт столб, расширяющийся к вершине.
            ParticleSystem drops = LavaFx.Emitter(root.transform, _body, up, true, new Color(1, 0.55f * glow, 0.12f),
                flight * 0.9f, flight * 1.05f, 0.7f * speed, speed, 0.5f * size, 1.4f * size, 7, 1.5f, 1, gravity);
            // Ядро: короткие крупные яркие вспышки у основания и в нижней части столба.
            ParticleSystem core = LavaFx.Emitter(root.transform, _body, up, true, new Color(1, 0.8f, 0.35f, 0.8f),
                0.4f, 1.2f, 0.2f * speed, 0.5f * speed, 3 * size, 6 * size, 10, 2, 1.5f, gravity);
            if (drops == null || core == null)
            {
                Destroy(root);
                return;
            }
            Stream(drops, Mathf.RoundToInt(400 * glow), duration);
            Stream(core, Mathf.RoundToInt(60 * glow), duration);

            if (distance < 1500)
            {
                var audio = root.AddComponent<AudioSource>();
                audio.spatialBlend = 1;
                audio.minDistance = 30;
                audio.maxDistance = 1500;
                audio.rolloffMode = AudioRolloffMode.Linear;
                audio.pitch = Random.Range(0.5f, 0.8f);
                audio.PlayOneShot(LavaFx.HissClip(), 0.8f * FountainTuning.Volume * GameSettings.SHIP_VOLUME);
            }

            if (!_logged)
            {
                _logged = true;
                Debug.Log("[KerbIgni] Первый фонтан: высота " + height.ToString("0") + " м, расстояние " + distance.ToString("0") + " м");
            }
            _active++;
            // Корень живёт, пока не упадёт последняя капля.
            StartCoroutine(Done(root, duration + flight + 1));
        }

        // Ровная струя на duration секунд, потом источник замолкает, а упавшие капли доигрывают сами.
        private static void Stream(ParticleSystem ps, int perSecond, float duration)
        {
            var main = ps.main;
            main.maxParticles = 3000;
            var emission = ps.emission;
            emission.rateOverTime = perSecond;
            ps.Play();
            var stop = ps.gameObject.AddComponent<FountainStop>();
            stop.At = Time.time + duration;
            stop.System = ps;
        }

        private System.Collections.IEnumerator Done(GameObject root, float wait)
        {
            yield return new WaitForSeconds(wait);
            _active--;
            if (root != null) Destroy(root);
        }
    }

    /// <summary>Останавливает испускание частиц в назначенный момент.</summary>
    internal class FountainStop : MonoBehaviour
    {
        public float At;
        public ParticleSystem System;

        private void Update()
        {
            if (Time.time < At) return;
            if (System != null) System.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Destroy(this);
        }
    }
}

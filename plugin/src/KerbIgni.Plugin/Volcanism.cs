using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace KerbIgni
{
    /// <summary>
    /// Серные фумаролы и брызги кипящей лавы вокруг аппарата у Игни (решено автором 2026-12-16): ими держится
    /// атмосфера планеты. Струи есть только рядом, с орбиты их не видно. Фумарола стоит там, где выпала по хешу
    /// места, поэтому после загрузки и у другого аппарата она та же.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Volcanism : MonoBehaviour
    {
        private const string BodyName = "Igni";
        // Игровая долгота подсолнечной точки: там вулкан (LavaLake).
        private const double SubLongitude = -90;
        // Ячейка, в которой может быть одна фумарола, м.
        private const double Cell = 220;
        // Дальше струи не ставятся, м; частицы стоят кадров, поэтому и число источников ограничено.
        private const double Range = 2500;
        // Выше этой высоты над землёй струи убираются, м.
        private const double MaxRadarAltitude = 6000;
        private const double SprayRange = 350;

        private sealed class Vent
        {
            public Vector3d Body;   // место в осях тела, м
            public bool Large;
            public float Strength;
        }

        // null - в ячейке фумаролы нет; хранится, чтобы не спрашивать высоту рельефа заново.
        private readonly Dictionary<Vector3Int, Vent> _cells = new Dictionary<Vector3Int, Vent>();
        private readonly Dictionary<Vent, GameObject> _active = new Dictionary<Vent, GameObject>();
        private readonly List<Vent> _near = new List<Vent>();
        private readonly List<Vent> _gone = new List<Vent>();
        private readonly List<AudioSource> _hisses = new List<AudioSource>();

        private CelestialBody _body;
        private Color32[] _map;
        private int _width, _height;
        private ParticleSystem _spray;
        private float _nextScan, _nextSpray;

        private static AudioClip _roar;
        private int _version;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null) enabled = false;
        }

        private void OnDestroy() => Clear();

        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            if (vessel == null || vessel.mainBody != _body || _body.pqsController == null
                || vessel.radarAltitude > MaxRadarAltitude)
            {
                Clear();
                return;
            }
            if (_version != VolcanoTuning.Version)
            {
                // Панель поменяла струи: собрать заново, вместе с выпавшими местами.
                _version = VolcanoTuning.Version;
                _cells.Clear();
                Clear();
            }
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 1;
                Scan(vessel);
            }
            Spray(vessel);
            Volume();
        }

        private void Clear()
        {
            foreach (GameObject go in _active.Values)
                if (go != null) Destroy(go);
            _active.Clear();
            _hisses.Clear();
            if (_spray != null) Destroy(_spray.gameObject);
            _spray = null;
            _nextScan = 0;
        }

        // Место в осях тела: x - долгота 0, y - север, z - долгота 90, как в шейдере лавы.
        private static Vector3d ToBody(double lat, double lon)
        {
            double a = lat * Math.PI / 180, o = lon * Math.PI / 180;
            return new Vector3d(Math.Cos(a) * Math.Cos(o), Math.Sin(a), Math.Cos(a) * Math.Sin(o));
        }

        private static void ToLatLon(Vector3d dir, out double lat, out double lon)
        {
            lat = Math.Asin(Math.Max(-1, Math.Min(1, dir.y))) * 180 / Math.PI;
            lon = Math.Atan2(dir.z, dir.x) * 180 / Math.PI;
        }

        private double Ground(double lat, double lon) => _body.TerrainAltitude(lat, lon, true);

        private Vector3d VesselBody(Vessel vessel)
        {
            return ToBody(_body.GetLatitude(vessel.CoMD), _body.GetLongitude(vessel.CoMD)) * _body.Radius;
        }

        private void Scan(Vessel vessel)
        {
            if (_map == null && !LoadMap()) return;
            // Долгий перелёт не должен копить ячейки без конца.
            if (_cells.Count > 200000) _cells.Clear();

            Vector3d here = VesselBody(vessel);
            int reach = (int)Math.Ceiling(Range / Cell);
            var center = new Vector3Int((int)Math.Floor(here.x / Cell), (int)Math.Floor(here.y / Cell),
                (int)Math.Floor(here.z / Cell));
            _near.Clear();
            for (int x = -reach; x <= reach; x++)
            for (int y = -reach; y <= reach; y++)
            for (int z = -reach; z <= reach; z++)
            {
                var key = center + new Vector3Int(x, y, z);
                if (!_cells.TryGetValue(key, out Vent vent)) _cells[key] = vent = Make(key);
                if (vent != null && (vent.Body - here).magnitude < Range) _near.Add(vent);
            }
            // Крупные видно издалека, поэтому они в очереди первыми, будто вдвое ближе.
            _near.Sort((a, b) => Rank(a, here).CompareTo(Rank(b, here)));
            int most = Mathf.RoundToInt(VolcanoTuning.MaxVents);
            if (_near.Count > most) _near.RemoveRange(most, _near.Count - most);

            _gone.Clear();
            foreach (Vent vent in _active.Keys)
                if (!_near.Contains(vent)) _gone.Add(vent);
            foreach (Vent vent in _gone)
            {
                if (_active[vent] != null) Destroy(_active[vent]);
                _active.Remove(vent);
            }
            foreach (Vent vent in _near)
                if (!_active.ContainsKey(vent)) _active[vent] = Create(vent);
            _hisses.RemoveAll(h => h == null);
        }

        private static double Rank(Vent vent, Vector3d here) => (vent.Body - here).magnitude * (vent.Large ? 0.5 : 1);

        private Vent Make(Vector3Int key)
        {
            var random = new System.Random(unchecked(key.x * 73856093 ^ key.y * 19349663 ^ key.z * 83492791));
            var point = new Vector3d(key.x + random.NextDouble(), key.y + random.NextDouble(),
                key.z + random.NextDouble()) * Cell;
            // Только ячейки у поверхности, и из них один слой: иначе под точкой их было бы несколько.
            if (Math.Abs(point.magnitude - _body.Radius) > Cell / 2) return null;

            Vector3d dir = point.normalized;
            ToLatLon(dir, out double lat, out double lon);
            // Расстояние по поверхности от подсолнечной точки, м, и сама сторона: ночью пара нет.
            double fromSub = Vector3d.Angle(dir, ToBody(0, SubLongitude)) * Math.PI / 180 * _body.Radius;
            if (fromSub > 80 * Math.PI / 180 * _body.Radius) return null;

            string biome = ScienceUtil.GetExperimentBiome(_body, lat, lon);
            bool volcano = fromSub < 70000;
            bool rift = biome == "GreatRift";
            double sulfur = Sulfur(lat, lon);

            // Из серных пятен и из трещин у вулкана и разлома; на чёрной равнине изредка.
            double chance = 0.04 + 0.35 * sulfur;
            if (volcano) chance += 0.12;
            if (rift) chance += 0.3;
            if (random.NextDouble() > chance * VolcanoTuning.VentChance) return null;

            double ground = Ground(lat, lon);
            // Под лавой фумаролы нет: ни в морях, ни в озере кратера.
            if (ground < 2 || (fromSub < 8500 && ground < LavaLake.Level)) return null;

            bool large = random.NextDouble() < (volcano || rift ? 0.3 : 0.08);
            return new Vent
            {
                Body = dir * (_body.Radius + ground),
                Large = large,
                Strength = (float)(0.7 + 0.6 * random.NextDouble()) * (volcano ? 1.4f : 1)
            };
        }

        private bool LoadMap()
        {
            Texture2D image = LavaAssets.Image("Igni_scaled_color.png");
            if (image == null)
            {
                enabled = false;
                return false;
            }
            _width = image.width;
            _height = image.height;
            _map = image.GetPixels32();
            Destroy(image);
            return true;
        }

        // Сколько в точке серы по карте цвета, 0..1: те же средние цвета и отбор по тону, что в SulfurDetail.
        private double Sulfur(double lat, double lon)
        {
            double u = 0.25 - lon / 360;
            u -= Math.Floor(u);
            int x = Math.Min(_width - 1, (int)(u * _width));
            int y = Math.Max(0, Math.Min(_height - 1, (int)((lat / 180 + 0.5) * _height)));
            Color32 c = _map[y * _width + x];
            float red = Mathf.Max(c.r, 1);
            float hue = Mathf.Clamp01((c.g / red - 0.64f) / 0.08f) * Mathf.Clamp01((0.68f - c.b / red) / 0.1f);
            return hue * Mathf.Clamp01((c.r - 10) / 195f);
        }

        private GameObject Create(Vent vent)
        {
            ToLatLon(vent.Body.normalized, out double lat, out double lon);
            Vector3d up = _body.GetSurfaceNVector(lat, lon);
            var go = new GameObject("KerbIgniVent");
            // К телу, а не к миру: начало координат переносится вместе с аппаратом.
            go.transform.SetParent(_body.bodyTransform, true);
            go.transform.position = (Vector3)(_body.position + up * (vent.Body.magnitude));

            // Пар не светится сам: у сумерек он темнее, как земля под ним.
            double sun = Vector3d.Dot(up, (Planetarium.fetch.Sun.position - _body.position).normalized);
            float light = Mathf.Clamp((float)sun * 1.6f, 0.25f, 1);
            var color = new Color(0.93f * light, 0.89f * light, 0.66f * light, Mathf.Clamp01((vent.Large ? 0.34f : 0.26f) * VolcanoTuning.SteamAlpha));
            color.b *= VolcanoTuning.SteamWhite;

            float s = vent.Strength * (vent.Large ? 4 : 1);
            float life = vent.Large ? 9 : 5;
            ParticleSystem steam = LavaFx.Emitter(go.transform, _body, (Vector3)up, false, color, life * 0.7f, life * 1.3f,
                2.5f * Mathf.Sqrt(s) * VolcanoTuning.SteamSpeed,
                5 * Mathf.Sqrt(s) * VolcanoTuning.SteamSpeed, 1.6f * s * VolcanoTuning.SteamSize,
                3.5f * s * VolcanoTuning.SteamSize, vent.Large ? 9 : 7, 0.5f * s, 4, 0);
            if (steam == null) return go;

            // У огня цвет к концу краснеет, пар же только тает.
            var fade = steam.colorOverLifetime;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.12f), new GradientAlphaKey(0, 1) });
            fade.color = gradient;

            var main = steam.main;
            main.maxParticles = 90;
            // Струя уже стоит, когда аппарат подлетает, а не вырастает на глазах.
            main.loop = true;
            main.prewarm = true;
            var emission = steam.emission;
            emission.rateOverTime = (vent.Large ? 8 : 5) * VolcanoTuning.SteamRate;
            steam.Play();

            if (vent.Large) Hiss(go);
            return go;
        }

        private void Hiss(GameObject at)
        {
            var source = at.AddComponent<AudioSource>();
            source.clip = Roar();
            source.loop = true;
            source.spatialBlend = 1;
            source.minDistance = 30;
            source.maxDistance = VolcanoTuning.HissDistance;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.pitch = Random.Range(0.85f, 1.15f);
            source.volume = 0;
            source.time = Random.Range(0, source.clip.length);
            source.Play();
            _hisses.Add(source);
        }

        // В паузе и на карте игра звуки мода сама не глушит.
        private void Volume()
        {
            float volume = FlightDriver.Pause || MapView.MapIsEnabled ? 0 : 0.5f * VolcanoTuning.HissVolume * GameSettings.SHIP_VOLUME;
            foreach (AudioSource source in _hisses)
                if (source != null)
                {
                    source.volume = volume;
                    source.maxDistance = VolcanoTuning.HissDistance;
                }
        }

        // Ровное шипение пара с медленными толчками, 4 с по кругу.
        private static AudioClip Roar()
        {
            if (_roar != null) return _roar;
            const int rate = 44100, length = rate * 4, overlap = rate / 4;
            var raw = new float[length + overlap];
            var random = new System.Random(1219);
            float low = 0, previous = 0;
            for (int i = 0; i < raw.Length; i++)
            {
                float t = i / (float)rate;
                float noise = (float)random.NextDouble() * 2 - 1;
                low += 0.06f * (noise - low);
                float high = noise - previous;
                previous = noise;
                // Частоты толчков кратны длине петли, чтобы на стыке громкость не прыгала.
                float pulse = 0.75f + 0.15f * Mathf.Sin(2 * Mathf.PI * 0.75f * t) + 0.1f * Mathf.Sin(2 * Mathf.PI * 2.25f * t);
                raw[i] = (high * 0.18f + low * 0.9f) * pulse;
            }
            var data = new float[length];
            Array.Copy(raw, data, length);
            // Хвост вплавляется в начало: без этого на стыке петли щелчок.
            for (int i = 0; i < overlap; i++)
            {
                float k = i / (float)overlap;
                data[i] = raw[i] * k + raw[length + i] * (1 - k);
            }
            _roar = AudioClip.Create("KerbIgniRoar", length, 1, rate, false);
            _roar.SetData(data, 0);
            DontDestroyOnLoad(_roar);
            return _roar;
        }

        // Брызги лопающихся пузырей на лаве рядом. С пузырями шейдера они не совпадают по месту: тех плагин не знает.
        private void Spray(Vessel vessel)
        {
            if (Time.time < _nextSpray || FlightDriver.Pause || VolcanoTuning.SprayRate <= 0) return;
            _nextSpray = Time.time + Random.Range(0.08f, 0.25f) / VolcanoTuning.SprayRate;

            Vector3d here = VesselBody(vessel);
            Vector2 offset = Random.insideUnitCircle * (float)SprayRange;
            Vector3d out1 = here.normalized;
            Vector3d east = Vector3d.Cross(out1, new Vector3d(0, 1, 0)).normalized;
            Vector3d dir = (here + east * offset.x + Vector3d.Cross(east, out1) * offset.y).normalized;
            ToLatLon(dir, out double lat, out double lon);

            double ground = Ground(lat, lon);
            Vector3d up = _body.GetSurfaceNVector(lat, lon);
            bool lake = ground < LavaLake.Level && LavaLake.Above(_body, _body.position + up * _body.Radius);
            if (ground >= 0 && !lake) return;
            Vector3 position = (Vector3)(_body.position + up * (_body.Radius + (lake ? LavaLake.Level : 0)));

            if (_spray == null)
            {
                float gravity = (float)(_body.GeeASL * PhysicsGlobals.GravitationalAcceleration);
                _spray = LavaFx.Emitter(_body.bodyTransform, _body, (Vector3)up, true, new Color(1, 0.5f, 0.08f), 0.8f,
                    2.2f, 2, 7, 0.2f, 0.8f, 35, 0.8f, 1, gravity);
                if (_spray == null) return;
                _spray.Play();
            }
            _spray.transform.position = position;
            _spray.transform.rotation = Quaternion.LookRotation((Vector3)up);
            var main = _spray.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2 * VolcanoTuning.SpraySpeed, 7 * VolcanoTuning.SpraySpeed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.2f * VolcanoTuning.SpraySize, 0.8f * VolcanoTuning.SpraySize);
            _spray.Emit(Random.Range(5, 16));
        }
    }
}

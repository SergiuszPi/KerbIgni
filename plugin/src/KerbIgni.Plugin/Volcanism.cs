using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

namespace KerbIgni
{
    /// <summary>
    /// Серные фумаролы и брызги кипящей лавы вокруг аппарата у Игни (решено автором 2026-12-16): ими держится
    /// атмосфера планеты. Ярусы: частые струи вблизи, крупные до горизонта и огромные редкие клубы, из которых над
    /// землёй складывается жёлтый туман; с орбиты их не видно. Было (2026-12-16) струи только по 3 км: с высоты они
    /// стояли пятачком вокруг аппарата. Фумарола стоит там, где выпала по хешу
    /// места, поэтому после загрузки и у другого аппарата она та же.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class Volcanism : MonoBehaviour
    {
        private const string BodyName = "Igni";
        // Игровая долгота подсолнечной точки: там вулкан (LavaLake).
        private const double SubLongitude = -90;
        // Угол от подсолнечной точки, градусы (90 - солнце на горизонте): до FullAngle фумарол сколько положено, дальше
        // всё меньше, за DarkAngle нет совсем. 2026-12-22: было отсечение на 80, и у развалин в сумерках пара не было
        // ни одного; автор попросил сдвинуть и убавлять с низким солнцем.
        private const double FullAngle = 70, DarkAngle = 92;
        // Ближе этого к середине звездолёта конусы не ставятся, м: они прорастали бы сквозь корпус.
        private const double ShipClearance = 130;
        // Ячейка, в которой может быть одна фумарола, м.
        private const double Cell = 220;
        // Дальше струи не ставятся, м; частицы стоят кадров, поэтому и число источников ограничено.
        private const double Range = 3000;
        // Средний ярус: те же струи, но крупнее и реже. Мелкими ячейками 12 км - это сотни тысяч переборов в секунду.
        private const double MidCell = 700, MidRange = 12000;
        private const float MidScale = 3;
        // Дальний ярус: клубы в сотни метров, поэтому ячейки крупные.
        private const double FarCell = 900, FarRange = 15000;
        // Выше этой высоты над землёй струи убираются, м.
        private const double MaxRadarAltitude = 20000;
        private const double SprayRange = 1500;
        // Ближе этого конус кладётся на землю заново, если стоял по формуле или поставлен издалека, м.
        private const double SettleRange = 1000;
        // Луч за землёй стартует на столько выше середины жерла, м: дальняя глыба крупного конуса в 50 м, и на крутом
        // склоне земля под ней на десятки метров выше или ниже.
        private const double SettleUp = 100;
        // Прыжок дальше этого, м, и через столько секунд конусы кладутся ещё раз: сразу после прыжка рельеф бывает грубым.
        private const double Jump = 500, AfterJump = 8;
        private Vector3d _lastHere;
        private float _resettleAt;

        private sealed class Vent
        {
            public Vector3d Body;   // место в осях тела, м
            public bool Large, Far, Mid;
            public float Strength;
            public double Priority;   // кто остаётся, когда струй на панели меньше, чем мест
            public double Lake = -1;  // высота земли в чаше кратера, м: в сезон озеро поднимается и такую струю заливает
            // Струя без сезона: он умножает эти числа, а потом они возвращаются.
            public ParticleSystem Steam;
            public float Rate;
            public int Most;
            public Color Color;
            public float Dense = 1, Flow = 1;
            public bool Fresh;        // струю только что собрали, и пар в ней уже стоит
            public GameObject Rocks;   // конус с глыбами
            public bool Settled;       // лежит на земле, замеренной лучом вблизи
        }

        // null - в ячейке фумаролы нет; хранится, чтобы не спрашивать высоту рельефа заново.
        private readonly Dictionary<Vector3Int, Vent> _cells = new Dictionary<Vector3Int, Vent>();
        private readonly Dictionary<Vector3Int, Vent> _midCells = new Dictionary<Vector3Int, Vent>();
        private readonly Dictionary<Vector3Int, Vent> _farCells = new Dictionary<Vector3Int, Vent>();
        private readonly List<Vent> _wanted = new List<Vent>();
        private readonly Dictionary<Vent, GameObject> _active = new Dictionary<Vent, GameObject>();
        private readonly List<Vent> _near = new List<Vent>();
        private readonly List<Vent> _gone = new List<Vent>();
        private readonly List<AudioSource> _hisses = new List<AudioSource>();

        private CelestialBody _body;
        private ParticleSystem _spray;
        private float _nextScan, _nextSpray;
        private int _closeLog;

        private static AudioClip _roar;
        private int _version;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null) enabled = false;
        }

        private void OnDestroy()
        {
            Clear();
            GroundMap.Release();
        }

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
                _midCells.Clear();
                _farCells.Clear();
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
            if (!GroundMap.Ready)
            {
                enabled = false;
                return;
            }
            // Долгий перелёт не должен копить ячейки без конца.
            if (_cells.Count > 200000) _cells.Clear();
            if (_midCells.Count > 200000) _midCells.Clear();
            if (_farCells.Count > 200000) _farCells.Clear();

            Vector3d here = VesselBody(vessel);
            _wanted.Clear();
            // Сезон поднимает предел числа, а не густоту мест: прежние струи остаются на своих местах, новые добавляются
            // дальше двух ячеек от аппарата, где конусы не возникнут под ним (2026-12-23).
            float more = SeasonNow.Factor(SeasonTuning.Vents);
            Collect(here, _cells, Cell, Range, false, false, Mathf.RoundToInt(VolcanoTuning.MaxVents * more));
            Collect(here, _midCells, MidCell, MidRange, true, false, Mathf.RoundToInt(VolcanoTuning.MidVents * more));
            Collect(here, _farCells, FarCell, FarRange, false, true, Mathf.RoundToInt(VolcanoTuning.FogVents * more));

            _gone.Clear();
            foreach (Vent vent in _active.Keys)
                if (!_wanted.Contains(vent)) _gone.Add(vent);
            foreach (Vent vent in _gone)
            {
                if (_active[vent] != null)
                {
                    double gap = (vent.Body - here).magnitude;
                    if (gap < 400 && _closeLog++ < 20)
                        Debug.Log("[KerbIgni] Фумарола убрана вблизи: " + gap.ToString("0") + " м, ярус " + (vent.Mid ? "средний" : vent.Far ? "дальний" : "ближний"));
                    Destroy(_active[vent]);
                }
                _active.Remove(vent);
            }
            if ((here - _lastHere).magnitude > Jump) _resettleAt = Time.time + (float)AfterJump;
            _lastHere = here;
            if (_resettleAt > 0 && Time.time >= _resettleAt)
            {
                _resettleAt = 0;
                foreach (Vent vent in _active.Keys) vent.Settled = false;
            }
            foreach (Vent vent in _wanted)
            {
                if (!_active.TryGetValue(vent, out GameObject go)) _active[vent] = Create(vent, here);
                else if (!vent.Far && !vent.Settled && go != null && (vent.Body - here).magnitude < SettleRange)
                    Settle(vent, go, here);
                Thicken(vent);
            }
            _hisses.RemoveAll(h => h == null);
        }

        // Фумаролы яруса по всей дальности, не больше most. Остаются по жребию места, а не по близости: раньше брались
        // ближайшие, и ползунок числа стягивал кольцо к аппарату вместо прореживания (замечено автором 2026-12-16).
        private void Collect(Vector3d here, Dictionary<Vector3Int, Vent> cells, double cell, double range, bool mid, bool far,
            int most)
        {
            int reach = (int)Math.Ceiling(range / cell);
            var center = new Vector3Int((int)Math.Floor(here.x / cell), (int)Math.Floor(here.y / cell),
                (int)Math.Floor(here.z / cell));
            _near.Clear();
            for (int x = -reach; x <= reach; x++)
            for (int y = -reach; y <= reach; y++)
            for (int z = -reach; z <= reach; z++)
            {
                var key = center + new Vector3Int(x, y, z);
                if (!cells.TryGetValue(key, out Vent vent)) cells[key] = vent = Make(key, cell, mid, far);
                if (vent != null && (vent.Body - here).magnitude < range && (vent.Lake < 0 || vent.Lake >= LavaLake.Level)) _near.Add(vent);
            }
            _near.Sort((a, b) => Rank(a).CompareTo(Rank(b)));
            // 2026-12-17: набор брался по жребию без учёта близости, и при ходьбе новая фумарола с лучшим жребием вытесняла
            // конус рядом с игроком (замечено автором: объект пропадает при приближении). Ближние, в пределах двух ячеек,
            // остаются всегда, остальные места делятся по жребию.
            double pin = cell * 2;
            int taken = 0;
            foreach (Vent vent in _near)
                if ((vent.Body - here).magnitude < pin) { _wanted.Add(vent); taken++; }
            foreach (Vent vent in _near)
                if (taken < most && (vent.Body - here).magnitude >= pin) { _wanted.Add(vent); taken++; }
        }

        // Густота пара по сезону, на живой струе: пересборка мигала бы. Поровну частицами и плотностью: одни частицы на пике
        // стоили бы кадров.
        private static void Thicken(Vent vent)
        {
            float dense = Mathf.Sqrt(SeasonNow.Factor(SeasonTuning.Steam));
            // Перед чёрной стеной струи иссякают: пар, который уже вышел, тает сам.
            float flow = 1 - WallNow.Quiet;
            if (vent.Steam == null) return;
            if (vent.Fresh && flow < 0.5f) vent.Steam.Clear();
            vent.Fresh = false;
            if (Mathf.Abs(dense - vent.Dense) < 0.005f && (dense != 1 || vent.Dense == 1) && flow == vent.Flow) return;
            vent.Dense = dense;
            vent.Flow = flow;
            var main = vent.Steam.main;
            main.maxParticles = Mathf.CeilToInt(vent.Most * dense);
            Color color = vent.Color;
            color.a = Mathf.Clamp01(color.a * dense);
            main.startColor = color;
            var emission = vent.Steam.emission;
            emission.rateOverTime = vent.Rate * dense * flow;
        }

        private static void Remember(Vent vent, ParticleSystem steam, Color color, float rate, int most)
        {
            vent.Steam = steam;
            vent.Color = color;
            vent.Rate = rate;
            vent.Most = most;
            vent.Dense = 1;
            vent.Flow = 1;
            vent.Fresh = true;
        }

        // Крупные видно издалека, поэтому прореживаются вдвое реже.
        private static double Rank(Vent vent) => vent.Priority * (vent.Large ? 0.5 : 1);

        private Vent Make(Vector3Int key, double cell, bool mid, bool far)
        {
            var random = new System.Random(unchecked(key.x * 73856093 ^ key.y * 19349663 ^ key.z * 83492791));
            var point = new Vector3d(key.x + random.NextDouble(), key.y + random.NextDouble(),
                key.z + random.NextDouble()) * cell;
            // Только ячейки у поверхности, и из них один слой: иначе под точкой их было бы несколько.
            if (Math.Abs(point.magnitude - _body.Radius) > cell / 2) return null;

            Vector3d dir = point.normalized;
            ToLatLon(dir, out double lat, out double lon);
            // Расстояние по поверхности от подсолнечной точки, м, и сама сторона: ночью пара нет.
            double fromSub = Vector3d.Angle(dir, ToBody(0, SubLongitude)) * Math.PI / 180 * _body.Radius;
            double angle = fromSub / _body.Radius * 180 / Math.PI;
            if (angle >= DarkAngle) return null;
            if (!far && RelicSite.Near(_body.Radius, lat, lon, ShipClearance)) return null;

            string biome = ScienceUtil.GetExperimentBiome(_body, lat, lon);
            bool volcano = fromSub < 70000;
            bool rift = biome == "GreatRift";
            double sulfur = GroundMap.Sulfur(lat, lon);

            // Из серных пятен и из трещин у вулкана и разлома; на чёрной равнине изредка.
            double chance = far ? 0.4 + 0.4 * sulfur : 0.1 + 0.6 * sulfur;
            if (volcano) chance += 0.2;
            if (rift) chance += 0.4;
            double daylight = Math.Min(1, (DarkAngle - angle) / (DarkAngle - FullAngle));
            if (random.NextDouble() > Math.Min(1, chance * VolcanoTuning.VentChance) * daylight) return null;

            double ground = Ground(lat, lon);
            // Под лавой ближней фумаролы нет: ни в морях, ни в озере кратера. Туман же лежит и над лавой - она тоже
            // выделяет серу, и без этого над морем было бы чисто.
            bool lake = fromSub < 8500 && ground < LavaLake.BaseLevel;
            if (far) ground = lake ? LavaLake.BaseLevel : Math.Max(ground, 0);
            else if (ground < 2 || lake) return null;

            bool large = random.NextDouble() < (volcano || rift ? 0.3 : 0.08);
            return new Vent
            {
                Body = dir * (_body.Radius + ground),
                Large = large,
                Far = far,
                Mid = mid,
                Priority = random.NextDouble(),
                Lake = !far && fromSub < 8500 ? ground : -1,
                Strength = (float)(0.7 + 0.6 * random.NextDouble()) * (volcano ? 1.4f : 1)
            };
        }

        // Высота земли под точкой мира: луч по коллайдеру рельефа, это та земля, что видна; где коллайдера нет - формула.
        // 2026-12-29: жерла стояли по одной формуле, и у берега лавы конус и пар висели в метрах над склоном (снимки
        // автора).
        private double Altitude(Vector3d point, double about, out bool rayed)
        {
            double lat = _body.GetLatitude(point), lon = _body.GetLongitude(point);
            Vector3d up = _body.GetSurfaceNVector(lat, lon);
            Vector3d from = _body.position + up * (_body.Radius + about + SettleUp);
            rayed = ScatterField.GroundRay((Vector3)from, (Vector3)(-up), (float)(2 * SettleUp), out RaycastHit hit);
            return rayed ? about + SettleUp - hit.distance : Ground(lat, lon);
        }

        // Ставит жерло на землю и заново кладёт вокруг конус с глыбами.
        private void Settle(Vent vent, GameObject go, Vector3d here)
        {
            ToLatLon(vent.Body.normalized, out double lat, out double lon);
            Vector3d up = _body.GetSurfaceNVector(lat, lon);
            double about = vent.Body.magnitude - _body.Radius;
            double ground = Altitude(_body.position + up * vent.Body.magnitude, about, out bool rayed);
            go.transform.position = (Vector3)(_body.position + up * (_body.Radius + ground));
            if (vent.Rocks != null) Destroy(vent.Rocks);
            // Конус с глыбами у жерла (2026-12-17): раньше пар шёл из голой земли. Размер идёт за струёй.
            vent.Rocks = VentRocks.Add(go, (Vector3)up, Mathf.Sqrt(vent.Strength) * (vent.Large ? 2 : 1)
                * (vent.Mid ? MidScale : 1) * VolcanoTuning.RockSize, vent.Priority,
                point => Altitude(point, ground, out _));
            vent.Settled = rayed && (vent.Body - here).magnitude < SettleRange;
        }

        private GameObject Create(Vent vent, Vector3d here)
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
            if (vent.Far)
            {
                Fog(go, (Vector3)up, vent, light);
                return go;
            }
            Settle(vent, go, here);
            var color = new Color(0.93f * light, 0.85f * light, 0.50f * light, Mathf.Clamp01((vent.Large ? 0.22f / 0.18f : 1) * VolcanoTuning.SteamAlpha));
            color.b *= VolcanoTuning.SteamWhite;

            float s = vent.Strength * (vent.Large ? 4 : 1) * (vent.Mid ? MidScale : 1);
            float life = vent.Large ? 16 : 12;
            float speed = Mathf.Sqrt(s) * VolcanoTuning.SteamSpeed;
            // Клубы растут вшестеро: у жерла плотный узкий ствол, наверху шапка. Размер здесь - конечный.
            float size = Mathf.Sqrt(s) * VolcanoTuning.SteamSize;
            ParticleSystem steam = LavaFx.Emitter(go.transform, _body, (Vector3)up, false, color, life * 0.7f, life * 1.3f,
                0.8f * speed, 1.2f * speed, 0.7f * size, 1.3f * size, 5, 0.8f * Mathf.Sqrt(s), 6, 0);
            if (steam == null) return go;
            Shape(steam, (Vector3)up, speed, life);
            // Дальней струе частиц нужно меньше: клубы крупнее и смотрят на неё издалека.
            float rate = (vent.Mid ? 4f / 7 : vent.Large ? 10f / 7 : 1) * VolcanoTuning.SteamRate;
            Steady(steam, life, rate, vent.Mid ? 120 : 260);
            Remember(vent, steam, color, rate, vent.Mid ? 120 : 260);
            if (vent.Large && !vent.Mid) Hiss(go);
            return go;
        }

        // Огромный редкий клуб: по одному их почти не видно, вместе они дают жёлтый туман над землёй.
        private void Fog(GameObject go, Vector3 up, Vent vent, float light)
        {
            var color = new Color(0.90f * light, 0.76f * light, 0.30f * light, Mathf.Clamp01(VolcanoTuning.FogAlpha));
            float size = VolcanoTuning.FogSize * vent.Strength;
            const float life = 30;
            ParticleSystem fog = LavaFx.Emitter(go.transform, _body, up, false, color, life * 0.7f, life * 1.3f,
                3, 18, size, size * 380 / 180, 35, 120, 3, 0);
            if (fog == null) return;
            Drift(fog, up, 0, 0.25f);
            Steady(fog, life, 0.8f, 36);
            Remember(vent, fog, color, 0.8f, 36);
        }

        // Пар тормозит кверху и копится там шапкой, ветер кренит струю, шум клубит её края. Было (2026-12-16) - ровные
        // столбики из отдельных шариков.
        private void Shape(ParticleSystem ps, Vector3 up, float speed, float life)
        {
            Drift(ps, up, 0.75f * speed / life, 0.35f * speed / life);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.18f * speed;
            noise.frequency = 0.03f;
            noise.scrollSpeed = 0.15f;
            noise.quality = ParticleSystemNoiseQuality.Medium;
        }

        // Торможение вверх и ветер. Ветер у всех один, на север тела: эмиттер повёрнут осью y на север.
        private void Drift(ParticleSystem ps, Vector3 up, float brake, float wind)
        {
            ps.transform.rotation = Quaternion.LookRotation(up, (Vector3)_body.GetSurfaceNVector(90, 0));
            var force = ps.forceOverLifetime;
            force.enabled = true;
            force.space = ParticleSystemSimulationSpace.Local;
            force.x = 0f;
            force.y = wind;
            force.z = -brake;
        }

        // Ровная струя, которая уже стоит, когда аппарат подлетает, а не вырастает на глазах.
        private static void Steady(ParticleSystem ps, float life, float rate, int most)
        {
            // У огня цвет к концу краснеет, пар же только тает.
            var fade = ps.colorOverLifetime;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.05f), new GradientAlphaKey(0.6f, 0.55f),
                    new GradientAlphaKey(0, 1) });
            fade.color = gradient;

            var main = ps.main;
            main.maxParticles = most;
            main.loop = true;
            // Разогрев идёт на длину одного цикла: с коротким циклом длинная струя стояла бы обрубком.
            main.duration = life;
            main.prewarm = true;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            ps.Play();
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
            float volume = FlightDriver.Pause || MapView.MapIsEnabled ? 0 : VolcanoTuning.HissVolume * GameSettings.SHIP_VOLUME * (1 - WallNow.Quiet);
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
            if (Time.time < _nextSpray || FlightDriver.Pause || VolcanoTuning.SprayRate <= 0 || WallNow.Quiet > 0.5f) return;
            // Разброс 0,44-1,56 от среднего интервала 1/частота (раньше 0,02-0,07 с, делённые на множитель).
            _nextSpray = Time.time + Random.Range(0.444f, 1.556f) / VolcanoTuning.SprayRate;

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
                var limit = _spray.main;
                limit.maxParticles = 2000;
                _spray.Play();
            }
            _spray.transform.position = position;
            _spray.transform.rotation = Quaternion.LookRotation((Vector3)up);
            var main = _spray.main;
            // Дальние всплески крупнее: капли в 20-80 см за сотни метров меньше пикселя.
            float grow = Mathf.Pow(Mathf.Max(1, offset.magnitude / 200), 0.7f);
            float speed = VolcanoTuning.SpraySpeed * Mathf.Sqrt(grow), size = VolcanoTuning.SpraySize * grow;
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f / 7 * speed, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.25f * size, size);
            _spray.Emit(Random.Range(5, 16));
        }
    }
}

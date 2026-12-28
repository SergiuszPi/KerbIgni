using System;
using System.Collections.Generic;
using KSP.Localization;
using UnityEngine;
using Random = UnityEngine.Random;

namespace KerbIgni
{
    /// <summary>
    /// Вулканические бомбы сезона (2026-12-23): рёв и огненный след за 5-8 с, удар, остывающая глыба. Когда и куда упадёт
    /// каждая, решает GroundRules по времени игры, поэтому после загрузки и ускорения глыбы лежат там же, а в сохранение
    /// ничего не пишется. Исключение - бомбы, нацеленные к аппарату: их места помнит только сама игра, до выхода из неё;
    /// после перезапуска такая глыба окажется на своём месте по расчёту.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class LavaBombs : MonoBehaviour
    {
        // Падение видно и слышно в этом радиусе от аппарата, глыбы лежат в этом, м.
        private const double SeeRange = 2500, ShowRange = 1000;
        /// <summary>Глыб на сцене не больше: у вулкана к концу сезона их в километре сотни.</summary>
        internal const int MostShown = 150;
        // Выше бомб и глыб не видно, м над землёй.
        private const double MaxHeight = 5000;
        // Во взлетающий и летящий аппарат бомбы не целятся: сбить его было бы приговором.
        private const double AimHeight = 60;
        // На звездолёт и вокруг него не падает ничего, м.
        private const double ShipClearance = 300;
        private const double KickRange = 700;
        private const float ScanStep = 0.25f;

        /// <summary>Загруженный аппарат: где он и какого радиуса.</summary>
        internal struct Craft
        {
            public Vector3d Place;
            public double Radius;
        }

        private sealed class Cell
        {
            public long Next;       // первый ещё не разобранный отрезок
            public readonly List<HotBoulder> Boulders = new List<HotBoulder>();
        }

        // Место нацеленной бомбы; Broken - разбилась об аппарат, глыбы нет.
        private struct Aimed
        {
            public double X, Y;
            public bool Broken;
        }

        private sealed class Flight
        {
            public BombFall Bomb;
            public Vector3Int Key;
            public double Lat, Lon, Altitude, Gravity;
            public float Size;
            public bool Lava;
            public GameObject Root, Rock;
            public ParticleSystem Fire, Smoke;
            public AudioSource Roar;
            public Vector3 Spin;
        }

        // Статические: переживают загрузку и смену сцены.
        private static readonly Dictionary<Vector3Int, Aimed> Targets = new Dictionary<Vector3Int, Aimed>();
        private static string _targetsOf;

        private readonly Dictionary<Vector2Int, Cell> _cells = new Dictionary<Vector2Int, Cell>();
        private readonly Dictionary<Vector3Int, Flight> _flights = new Dictionary<Vector3Int, Flight>();
        private readonly List<Vector3Int> _done = new List<Vector3Int>();
        private readonly List<Vector2Int> _far = new List<Vector2Int>();
        private readonly List<Craft> _crafts = new List<Craft>();
        private readonly List<HotBoulder> _near = new List<HotBoulder>();
        private CelestialBody _body;
        private SeasonSpan _season;
        private float _nextScan;
        private double _x, _y, _lastUt = double.MinValue;
        private bool _logged;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == "Igni");
            HotBoulder.Known.Clear();
            if (_body == null) enabled = false;
        }

        private void OnDestroy() => Clear();

        private void Clear()
        {
            foreach (Flight flight in _flights.Values)
                if (flight.Root != null) Destroy(flight.Root);
            _flights.Clear();
            foreach (HotBoulder boulder in HotBoulder.Known) boulder.Hide();
            HotBoulder.Known.Clear();
            _cells.Clear();
        }

        // Номер отрезка от начала сезона: сам он за миллиард секунд в int не поместился бы.
        private Vector3Int Key(BombFall bomb) => new Vector3Int((int)(bomb.Slot - GroundRules.SlotOf(_season.Start)), bomb.CellX, bomb.CellY);

        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            double ut = Planetarium.GetUniversalTime();
            if (vessel == null || vessel.mainBody != _body || _body.pqsController == null || vessel.radarAltitude > MaxHeight
                || !Season.Ready)
            {
                if (_cells.Count > 0 || _flights.Count > 0) Clear();
                return;
            }
            SeasonSpan season = Season.At(ut);
            if (season.Year != _season.Year || ut < _lastUt - 1) Clear();
            _season = season;
            _lastUt = ut;
            if (ut < season.Start || SeasonNow.FromVolcano(vessel, out _x, out _y) > GroundRules.BombRange + SeeRange)
            {
                if (_cells.Count > 0 || _flights.Count > 0) Clear();
                return;
            }
            Remember();
            Fly(ut);
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + ScanStep;
            if (!SeasonNow.Warping && !FlightDriver.Pause) Launch(vessel, ut);
            FindCrafts();
            Gather(ut);
            Place();
        }

        // Места нацеленных бомб годятся только для этого сохранения и этого сезона.
        private void Remember()
        {
            string owner = HighLogic.SaveFolder + "|" + _season.Year;
            if (_targetsOf == owner) return;
            _targetsOf = owner;
            Targets.Clear();
        }

        // ---- Полёт

        private void Launch(Vessel vessel, double ut)
        {
            int reach = (int)Math.Ceiling(SeeRange / GroundRules.BombCell);
            int cx = GroundRules.CellOf(_x), cy = GroundRules.CellOf(_y);
            for (long slot = GroundRules.SlotOf(ut); slot <= GroundRules.SlotOf(ut + GroundRules.BombLeadMax); slot++)
            {
                // Клетка этого отрезка, ближайшая к аппарату: только её бомба может целиться в него, и правило «не чаще одной»
                // остаётся в силе.
                int nearX = Nearest(_x, slot & 1), nearY = Nearest(_y, slot >> 1 & 1);
                for (int i = cx - reach; i <= cx + reach; i++)
                for (int j = cy - reach; j <= cy + reach; j++)
                {
                    if (!GroundRules.Bomb(_season, slot, i, j, SeasonTuning.BombChance, out BombFall bomb)) continue;
                    // Меньше секунды до удара (загрузка попала на конец полёта): глыба просто окажется на месте.
                    if (ut < bomb.Hit - bomb.Lead || ut > bomb.Hit - 1) continue;
                    if (_flights.ContainsKey(Key(bomb))) continue;
                    Launch(vessel, bomb, i == nearX && j == nearY);
                }
            }
        }

        // Номер клетки нужной чётности, середина которой ближе всего к координате.
        private static int Nearest(double meters, long parity)
        {
            int cell = GroundRules.CellOf(meters);
            if ((cell & 1) == parity) return cell;
            double inside = meters / GroundRules.BombCell - cell;
            return inside < 0.5 ? cell - 1 : cell + 1;
        }

        // Громкость бомбы при ползунке посередине - половина полной: по умолчанию тихо, вправо есть куда прибавить (просьба
        // автора 2026-12-28).
        private const float SoundGain = 0.5f;

        private void Launch(Vessel vessel, BombFall bomb, bool nearest)
        {
            Vector3Int key = Key(bomb);
            double x = bomb.X, y = bomb.Y, altitude = double.NaN;
            Targets.Remove(key);
            int aim = nearest && SeasonNow.Danger && (vessel.LandedOrSplashed || vessel.radarAltitude < AimHeight)
                ? GroundRules.Aim(bomb, SeasonTuning.BombClose, SeasonTuning.BombDirect) : 0;
            Part target = aim == 2 ? Target(vessel, bomb.Seed) : null;
            if (target != null)
            {
                Vector3d place = target.transform.position;
                GroundRules.FromLatLon(_body.Radius, _body.GetLatitude(place), _body.GetLongitude(place), out x, out y);
                altitude = _body.GetAltitude(place);
            }
            else if (aim > 0)
            {
                GroundRules.CloseOffset(bomb, Radius(vessel), out double dx, out double dy);
                x = _x + dx;
                y = _y + dy;
            }
            GroundRules.ToLatLon(_body.Radius, x, y, out double lat, out double lon);
            if (RelicSite.Near(_body.Radius, lat, lon, ShipClearance)) return;
            if (aim > 0) Targets[key] = new Aimed { X = x, Y = y, Broken = target != null };

            double ground = _body.TerrainAltitude(lat, lon, true);
            bool lava = HotBoulder.InLava(_body, lat, lon, ground, SeasonNow.Strength);
            if (lava) ground = ground < 0.5 ? 0 : LavaLake.Level;
            var flight = new Flight
            {
                Bomb = bomb, Key = key, Lat = lat, Lon = lon, Lava = lava, Size = Size(bomb),
                Altitude = double.IsNaN(altitude) ? ground : altitude,
                Gravity = _body.GeeASL * PhysicsGlobals.GravitationalAcceleration, Spin = Random.onUnitSphere * Random.Range(90f, 300f)
            };
            if (!Build(flight)) return;
            _flights[key] = flight;
            if (_logged) return;
            _logged = true;
            Debug.Log("[KerbIgni] Первая бомба: удар через " + (bomb.Hit - Planetarium.GetUniversalTime()).ToString("0.0") + " с, до аппарата "
                + Math.Sqrt((x - _x) * (x - _x) + (y - _y) * (y - _y)).ToString("0") + " м");
        }

        private static float Size(BombFall bomb) => SeasonTuning.BombSize * (float)bomb.Scale;

        // Без кого аппарат погиб бы: кабина с экипажем, сам кербонавт, блок управления зонда. Бомбы их не разрушают.
        private static bool Vital(Part part) => part.protoModuleCrew.Count > 0 || part.FindModuleImplementing<ModuleCommand>() != null;

        // Деталь под прямое попадание.
        private static Part Target(Vessel vessel, double seed)
        {
            if (vessel.isEVA) return null;
            List<Part> parts = vessel.parts.FindAll(p => p != null && !Vital(p));
            return parts.Count == 0 ? null : parts[Math.Min(parts.Count - 1, (int)(seed * parts.Count))];
        }

        private bool Build(Flight flight)
        {
            Vector3 up = (Vector3)_body.GetSurfaceNVector(flight.Lat, flight.Lon);
            var root = new GameObject("KerbIgniFallingBomb");
            root.transform.SetParent(_body.bodyTransform, true);
            flight.Root = root;
            Move(flight, flight.Bomb.Hit - Planetarium.GetUniversalTime());
            flight.Rock = VentRocks.Bomb(root.transform, up, flight.Size, flight.Bomb.Seed);
            float size = flight.Size;
            flight.Fire = LavaFx.Emitter(root.transform, _body, up, true, new Color(1, 0.5f, 0.12f, 0.9f), 0.4f, 1.0f, 0, 4, 1.5f * size,
                3 * size, 20, 0.3f * size, 0.6f, 0);
            flight.Smoke = LavaFx.Emitter(root.transform, _body, up, false, new Color(0.14f, 0.11f, 0.10f, 0.5f), 4, 8, 0, 3, 2.5f * size,
                5 * size, 30, 0.3f * size, 3, 0);
            if (flight.Rock == null || flight.Fire == null || flight.Smoke == null)
            {
                Destroy(root);
                return false;
            }
            Stream(flight.Fire, 90);
            Stream(flight.Smoke, 45);

            AudioSource roar = root.AddComponent<AudioSource>();
            roar.clip = SeasonSound.Flight();
            roar.loop = true;
            roar.spatialBlend = 1;
            roar.dopplerLevel = 0;   // тон падает по расчёту: перенос начала координат давал бы рывки
            roar.minDistance = 80;
            roar.maxDistance = (float)SeeRange;
            roar.rolloffMode = AudioRolloffMode.Linear;
            roar.volume = 0;
            roar.Play();
            flight.Roar = roar;
            return true;
        }

        private static void Stream(ParticleSystem ps, float rate)
        {
            var main = ps.main;
            main.maxParticles = 600;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            ps.Play();
        }

        private void Move(Flight flight, double left)
        {
            GroundRules.Path(Math.Max(0, left), flight.Gravity, out double back, out double high);
            Vector3d up = _body.GetSurfaceNVector(flight.Lat, flight.Lon);
            // Прилетает со стороны вулкана; у самого вулкана сторона по жребию.
            Vector3d from = _body.GetSurfaceNVector(GroundRules.VolcanoLat, GroundRules.VolcanoLon);
            if (Vector3d.Angle(from, up) < 1)
            {
                double turn = flight.Bomb.Seed * 2 * Math.PI;
                from = _body.GetSurfaceNVector(90, 0) * Math.Cos(turn) + _body.GetSurfaceNVector(0, 0) * Math.Sin(turn);
            }
            from = (from - up * Vector3d.Dot(from, up)).normalized;
            flight.Root.transform.position = (Vector3)(_body.GetWorldSurfacePosition(flight.Lat, flight.Lon, flight.Altitude) + up * high + from * back);
        }

        private void Fly(double ut)
        {
            bool quiet = FlightDriver.Pause || MapView.MapIsEnabled;
            _done.Clear();
            foreach (KeyValuePair<Vector3Int, Flight> pair in _flights)
            {
                Flight flight = pair.Value;
                double left = flight.Bomb.Hit - ut;
                if (SeasonNow.Warping)
                {
                    // Ускорение: падение не показывается и вреда нет, глыбу поставит Gather.
                    Destroy(flight.Root);
                    _done.Add(pair.Key);
                    continue;
                }
                Move(flight, left);
                if (left <= 0)
                {
                    _done.Add(pair.Key);
                    Hit(flight);
                    continue;
                }
                flight.Rock.transform.Rotate(flight.Spin * Time.deltaTime, Space.Self);
                float near = 1 - (float)(left / flight.Bomb.Lead);
                flight.Roar.pitch = Mathf.Lerp(0.8f, 0.6f, near);
                flight.Roar.volume = quiet ? 0 : (0.25f + 0.75f * near) * SoundGain * SeasonTuning.BombFlightVolume * GameSettings.SHIP_VOLUME;
            }
            foreach (Vector3Int key in _done) _flights.Remove(key);
        }

        private void Hit(Flight flight)
        {
            // След тает сам, глыба с этого места уже лежащая.
            Destroy(flight.Rock);
            flight.Roar.Stop();
            flight.Fire.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            flight.Smoke.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            Vector3 place = flight.Root.transform.position;
            var boom = new GameObject("KerbIgniBoom");
            boom.transform.SetParent(_body.bodyTransform, true);
            boom.transform.position = place;
            AudioSource source = boom.AddComponent<AudioSource>();
            source.spatialBlend = 1;
            source.dopplerLevel = 0;
            source.minDistance = 100;
            source.maxDistance = 1.5f * (float)SeeRange;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.pitch = Random.Range(0.8f, 1.1f);
            if (!MapView.MapIsEnabled) source.PlayOneShot(SeasonSound.Boom(), SoundGain * SeasonTuning.BombImpactVolume * GameSettings.SHIP_VOLUME);
            Destroy(boom, 5);
            Destroy(flight.Root, 9);

            if (flight.Lava) LavaFx.Splash(_body, place, 1);
            else LavaFx.Impact(_body, place, flight.Size);
            if (!SeasonNow.Danger) return;

            Vessel vessel = FlightGlobals.ActiveVessel;
            float near = Mathf.Clamp01(1 - (float)((vessel.CoMD - (Vector3d)place).magnitude / KickRange));
            Tremors.Kick(near * near);
            if (Damage(place, flight.Size))
                Targets[flight.Key] = new Aimed { X = flight.Bomb.X, Y = flight.Bomb.Y, Broken = true };
        }

        // Разрушает не больше одной детали, верхнюю под ударом, и никогда - кабину и блок управления: попадание - потеря, а не приговор.
        private bool Damage(Vector3 place, float size)
        {
            if (CheatOptions.NoCrashDamage) return false;
            Vector3 up = (Vector3)_body.GetSurfaceNVector(_body.GetLatitude(place), _body.GetLongitude(place));
            Part best = null;
            float top = float.MinValue;
            foreach (Vessel vessel in FlightGlobals.VesselsLoaded)
            {
                if (vessel == null || vessel.packed || vessel.mainBody != _body) continue;
                foreach (Part part in vessel.parts)
                {
                    if (part == null) continue;
                    Vector3 gap = part.transform.position - place;
                    float high = Vector3.Dot(gap, up);
                    if (high < -5 || high > AimHeight || high <= top || (gap - up * high).magnitude > size / 2 + 1
                        || Vital(part)) continue;
                    top = high;
                    best = part;
                }
            }
            if (best == null) return false;
            string title = best.partInfo.title;
            Debug.Log("[KerbIgni] Бомба разрушила деталь " + best.partInfo.name);
            best.explode();
            ScreenMessages.PostScreenMessage(Localizer.Format("#LOC_KerbIgni_BombHit", title), 8f, ScreenMessageStyle.UPPER_CENTER);
            return true;
        }

        // ---- Глыбы

        private static double Radius(Vessel vessel)
        {
            double radius = 1;
            foreach (Part part in vessel.parts)
                if (part != null) radius = Math.Max(radius, ((Vector3d)part.transform.position - vessel.CoMD).magnitude);
            return radius;
        }

        private void FindCrafts()
        {
            _crafts.Clear();
            foreach (Vessel vessel in FlightGlobals.VesselsLoaded)
                if (vessel != null && vessel.mainBody == _body && vessel.radarAltitude < 1000)
                    _crafts.Add(new Craft { Place = vessel.CoMD, Radius = Radius(vessel) });
        }

        // Глыбы клеток вокруг аппарата с начала сезона до этой минуты, чем бы игрок это время ни занимался.
        private void Gather(double ut)
        {
            int reach = (int)Math.Ceiling(ShowRange / GroundRules.BombCell);
            int cx = GroundRules.CellOf(_x), cy = GroundRules.CellOf(_y);
            for (int i = cx - reach; i <= cx + reach; i++)
            for (int j = cy - reach; j <= cy + reach; j++)
            {
                var key = new Vector2Int(i, j);
                if (!_cells.TryGetValue(key, out Cell cell))
                    _cells[key] = cell = new Cell { Next = GroundRules.SlotOf(_season.Start) };
                Advance(cell, i, j, ut);
            }
            _far.Clear();
            foreach (Vector2Int key in _cells.Keys)
                if (Math.Abs(key.x - cx) > reach + 1 || Math.Abs(key.y - cy) > reach + 1) _far.Add(key);
            foreach (Vector2Int key in _far)
            {
                foreach (HotBoulder boulder in _cells[key].Boulders)
                {
                    boulder.Hide();
                    HotBoulder.Known.Remove(boulder);
                }
                _cells.Remove(key);
            }
        }

        private void Advance(Cell cell, int i, int j, double ut)
        {
            for (; cell.Next * GroundRules.BombSlot <= ut; cell.Next++)
            {
                if (!GroundRules.Bomb(_season, cell.Next, i, j, SeasonTuning.BombChance, out BombFall bomb)) continue;
                // Ещё летит: к этому отрезку вернёмся после удара.
                if (bomb.Hit > ut) return;
                double x = bomb.X, y = bomb.Y;
                if (Targets.TryGetValue(Key(bomb), out Aimed aimed))
                {
                    if (aimed.Broken) continue;
                    x = aimed.X;
                    y = aimed.Y;
                }
                var boulder = new HotBoulder(_body, bomb, x, y, Size(bomb));
                if (RelicSite.Near(_body.Radius, boulder.Latitude, boulder.Longitude, ShipClearance)) continue;
                cell.Boulders.Add(boulder);
                HotBoulder.Known.Add(boulder);
            }
        }

        private double Distance(HotBoulder boulder)
            => (boulder.X - _x) * (boulder.X - _x) + (boulder.Y - _y) * (boulder.Y - _y);

        private void Place()
        {
            _near.Clear();
            foreach (HotBoulder boulder in HotBoulder.Known)
                if (!boulder.Gone && Distance(boulder) < ShowRange * ShowRange) _near.Add(boulder);
                else boulder.Hide();
            _near.Sort((a, b) => Distance(a).CompareTo(Distance(b)));
            int made = 0;
            for (int i = 0; i < _near.Count; i++)
            {
                if (i >= MostShown) _near[i].Hide();
                else if (_near[i].Shown) _near[i].Refresh(_crafts);
                // Не все разом: каждая - запрос рельефа и три объекта.
                else if (made < 15)
                {
                    _near[i].Show(_season, _crafts);
                    made++;
                }
            }
        }
    }
}

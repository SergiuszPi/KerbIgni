using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace KerbIgni
{
    /// <summary>
    /// Россыпи по земле Игни (решено автором 2026-12-17): камни, валуны, галька, слоистые базальтовые плиты, кусты серных
    /// кристаллов и высокие шпили, как у Parallax на Мохо, Дюне и Айке, но свои: чужих файлов и зависимостей нет.
    /// Земля делится на кубы (64 м для мелочи и 256 м для крупного), место каждого предмета выпадает по хешу куба,
    /// поэтому после загрузки и у другого аппарата россыпь та же. Матрицы предметов лежат в буфере на видеокарте,
    /// участок рисуется одним вызовом на вид (шейдер KerbIgni/Scatter, DrawMeshInstancedProcedural). Участки строятся
    /// порциями по времени: высота рельефа у каждого предмета - запрос к PQS, и сотня участков разом дала бы
    /// подвисание. Правило участка (например, мелкая галька до 45 м) строится, только когда аппарат ближе его
    /// дальности: иначе запросов к рельефу было бы в десятки раз больше, чем видно.
    /// Без коллайдеров: аппарат проходит сквозь предметы.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class ScatterField : MonoBehaviour
    {
        private const string BodyName = "Igni";
        // Игровая долгота подсолнечной точки: там вулкан (LavaLake).
        private const double SubLongitude = -90;
        // Слой рельефа: его рисуют обе камеры полёта.
        private const int TerrainLayer = 15;
        // Выше этой высоты над землёй россыпь не рисуется и не строится, м.
        private const double MaxRadarAltitude = 4000;
        // Участки строятся не дольше этого за кадр, мс.
        private const double BuildBudget = 3;

        private enum Group { Rock, Slab, Cluster, Spire, Gravel, GravelFine, Boulder }
        // Видов сетки на группу - два: без них россыпь выглядела бы штампом.
        private const int Groups = 7, Slots = Groups * 2;

        private struct Rule
        {
            public Group Group;
            public float Density;     // предметов на квадратный метр при полном совпадении места
            public float Min, Max;    // масштаб, м (радиус камня и плиты, высота куста; у шпиля - множитель сетки)
            public float Range;       // дальше этого расстояния участок не рисуется, м
            public float Tilt;        // наклон, градусов
        }

        private sealed class Tier
        {
            public double Cell;
            public Rule[] Rules;
            public double Range;
        }

        private static readonly Tier[] Tiers =
        {
            // Мелочь вокруг аппарата.
            new Tier
            {
                Cell = 64,
                Rules = new[]
                {
                    new Rule { Group = Group.Rock, Density = 0.020f, Min = 0.15f, Max = 0.7f, Range = 150, Tilt = 20 },
                    new Rule { Group = Group.Boulder, Density = 0.0012f, Min = 1.0f, Max = 3.0f, Range = 330, Tilt = 15 },
                    new Rule { Group = Group.Slab, Density = 0.0035f, Min = 0.8f, Max = 2.6f, Range = 330, Tilt = 12 },
                    new Rule { Group = Group.Cluster, Density = 0.0075f, Min = 0.5f, Max = 1.8f, Range = 330, Tilt = 14 },
                    // Галька: пятна из нескольких камешков, чтобы не считать каждый отдельно.
                    new Rule { Group = Group.Gravel, Density = 0.030f, Min = 0.9f, Max = 2.2f, Range = 150, Tilt = 20 },
                    // Мелкая галька густо, но только вблизи: у нас сотни камешков на пятно.
                    new Rule { Group = Group.GravelFine, Density = 0.200f, Min = 0.5f, Max = 1.1f, Range = 45, Tilt = 20 },
                }
            },
            // Крупное, которое видно издалека.
            new Tier
            {
                Cell = 256,
                Rules = new[]
                {
                    new Rule { Group = Group.Slab, Density = 0.00016f, Min = 4, Max = 12, Range = 1500, Tilt = 10 },
                    new Rule { Group = Group.Spire, Density = 0.00010f, Min = 1, Max = 3.3f, Range = 1500, Tilt = 8 },
                    // Галька на дальнем плане: пятна в 5-11 раз крупнее, иначе камешки дальше 150 м мельче пикселя и мерцают.
                    new Rule { Group = Group.Gravel, Density = 0.00040f, Min = 5, Max = 11, Range = 1500, Tilt = 12 },
                }
            },
        };

        private struct Candidate
        {
            public Vector3d Point;      // в осях, закреплённых за телом, м
            public int Rule;
            public int Variant;
            public float A, B, C, D;    // случайные числа места: поворот, наклон, размер, толщина
        }

        private sealed class Chunk
        {
            public Tier Tier;
            public Vector3Int Key;
            public int TierIndex;
            public Vector3d AnchorLocal;       // якорь участка в осях тела, м
            public bool HasAnchor;
            public Vector3d Center;            // середина куба в осях, закреплённых за телом
            public List<Candidate> Pending;
            public int Next;
            public readonly List<Matrix4x4>[] Matrices = new List<Matrix4x4>[Slots];
            public readonly ComputeBuffer[] Objects = new ComputeBuffer[Slots];
            public readonly ComputeBuffer[] Inverses = new ComputeBuffer[Slots];
            public readonly MaterialPropertyBlock[] Blocks = new MaterialPropertyBlock[Slots];
            public readonly int[] Counts = new int[Slots];
            public readonly float[] Ranges = new float[Slots];
            // Какие правила яруса уже построены (бит - номер правила) и какие строятся сейчас: дальнее правило
            // достраивается, когда аппарат подлетел ближе его дальности.
            public int Built, Planning;
            public double Distance;

            public void Release()
            {
                for (int i = 0; i < Objects.Length; i++)
                {
                    if (Objects[i] != null) Objects[i].Release();
                    if (Inverses[i] != null) Inverses[i].Release();
                    Objects[i] = Inverses[i] = null;
                }
            }
        }

        private readonly Dictionary<Vector3Int, Chunk>[] _chunks =
            { new Dictionary<Vector3Int, Chunk>(), new Dictionary<Vector3Int, Chunk>() };
        private readonly List<Chunk> _queue = new List<Chunk>();
        private readonly List<Vector3Int> _drop = new List<Vector3Int>();
        private readonly Mesh[] _meshes = new Mesh[Slots];

        private CelestialBody _body;
        private Material _material;
        private float _nextScan;
        private int _version;
        private bool _active;
        private readonly Stopwatch _clock = new Stopwatch();

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null || !SystemInfo.supportsComputeShaders)
            {
                enabled = false;
                return;
            }
            Shader shader = LavaAssets.Shader("KerbIgni/Scatter");
            if (shader == null)
            {
                enabled = false;
                return;
            }
            _material = new Material(shader);
            for (int g = 0; g < Groups; g++)
            for (int v = 0; v < 2; v++)
                _meshes[g * 2 + v] = MakeMesh(g, v);
            Camera.onPreCull += Draw;
            Debug.Log("[KerbIgni] Россыпи включены");
        }

        // Число кристаллов в кусте и шпиле заложено в сетку: при смене ползунка сетки строятся заново.
        private void RebuildCrystalMeshes()
        {
            foreach (Group group in new[] { Group.Cluster, Group.Spire })
            for (int v = 0; v < 2; v++)
            {
                int slot = (int)group * 2 + v;
                if (_meshes[slot] != null) Destroy(_meshes[slot]);
                _meshes[slot] = MakeMesh((int)group, v);
            }
        }

        private static Mesh MakeMesh(int group, int variant)
        {
            switch ((Group)group)
            {
                case Group.Rock: return ScatterMeshes.Rock(variant);
                case Group.Slab: return ScatterMeshes.Slab(variant);
                case Group.Cluster: return ScatterMeshes.Cluster(variant, (int)VolcanoTuning.ClusterCrystals);
                case Group.Spire: return ScatterMeshes.Spire(variant, (int)VolcanoTuning.SpireCrystals);
                case Group.Gravel: return ScatterMeshes.Gravel(variant, false);
                case Group.GravelFine: return ScatterMeshes.Gravel(variant, true);
                default: return ScatterMeshes.Boulder(variant);
            }
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= Draw;
            Clear();
            GroundMap.Release();
            if (_material != null) Destroy(_material);
            foreach (Mesh mesh in _meshes)
                if (mesh != null) Destroy(mesh);
        }

        private void Clear()
        {
            foreach (Dictionary<Vector3Int, Chunk> tier in _chunks)
            {
                foreach (Chunk chunk in tier.Values) chunk.Release();
                tier.Clear();
            }
            _queue.Clear();
        }

        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            _active = vessel != null && vessel.mainBody == _body && _body.pqsController != null
                && vessel.radarAltitude < MaxRadarAltitude && (VolcanoTuning.ScatterDensity > 0 || VolcanoTuning.ClusterDensity > 0 || VolcanoTuning.SpireDensity > 0) && !MapView.MapIsEnabled;
            if (!_active)
            {
                if (_chunks[0].Count + _chunks[1].Count > 0 && (vessel == null || vessel.mainBody != _body)) Clear();
                return;
            }
            if (_version != VolcanoTuning.Version)
            {
                _version = VolcanoTuning.Version;
                Clear();
                RebuildCrystalMeshes();
            }
            if (!GroundMap.Ready)
            {
                enabled = false;
                return;
            }
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + 0.7f;
                Scan(vessel);
            }
            Build();
        }

        // Место в осях, закреплённых за телом: x - долгота 0, y - север, z - долгота 90, как в Volcanism.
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

        // Поворот вектора двойной точности: у Unity-кватерниона такого оператора нет.
        private static Vector3d Rotate(Quaternion q, Vector3d v)
        {
            double qx = q.x, qy = q.y, qz = q.z, qw = q.w;
            double tx = 2 * (qy * v.z - qz * v.y), ty = 2 * (qz * v.x - qx * v.z), tz = 2 * (qx * v.y - qy * v.x);
            return new Vector3d(v.x + qw * tx + (qy * tz - qz * ty), v.y + qw * ty + (qz * tx - qx * tz),
                v.z + qw * tz + (qx * ty - qy * tx));
        }

        // Множитель числа предметов группы: у кристаллов свои ползунки, общая густота на них не действует.
        private static double GroupCount(Group group)
        {
            if (group == Group.Cluster) return VolcanoTuning.ClusterDensity;
            if (group == Group.Spire) return VolcanoTuning.SpireDensity;
            return VolcanoTuning.ScatterDensity;
        }

        // Правила участка, дальность которых достаёт до аппарата: остальные строятся, когда он подлетит.
        private static int WantedRules(Chunk chunk)
        {
            int mask = 0;
            for (int r = 0; r < chunk.Tier.Rules.Length; r++)
                if (chunk.Distance <= chunk.Tier.Rules[r].Range * VolcanoTuning.ScatterRange + chunk.Tier.Cell) mask |= 1 << r;
            return mask;
        }

        private void Scan(Vessel vessel)
        {
            Vector3d here = ToBody(_body.GetLatitude(vessel.CoMD), _body.GetLongitude(vessel.CoMD)) * _body.Radius;
            _queue.Clear();
            for (int t = 0; t < Tiers.Length; t++)
            {
                Tier tier = Tiers[t];
                tier.Range = 0;
                foreach (Rule rule in tier.Rules) tier.Range = Math.Max(tier.Range, rule.Range * VolcanoTuning.ScatterRange);
                double cell = tier.Cell, range = tier.Range + cell;
                int reach = (int)Math.Ceiling(range / cell);
                var center = new Vector3Int((int)Math.Floor(here.x / cell), (int)Math.Floor(here.y / cell),
                    (int)Math.Floor(here.z / cell));
                Dictionary<Vector3Int, Chunk> chunks = _chunks[t];
                for (int x = -reach; x <= reach; x++)
                for (int y = -reach; y <= reach; y++)
                for (int z = -reach; z <= reach; z++)
                {
                    var key = center + new Vector3Int(x, y, z);
                    var middle = new Vector3d(key.x + 0.5, key.y + 0.5, key.z + 0.5) * cell;
                    // Куб, который не задевает слой у поверхности (толщиной в клетку), пуст.
                    if (Math.Abs(middle.magnitude - _body.Radius) > cell * 1.4) continue;
                    double distance = (middle - here).magnitude;
                    if (distance > range) continue;
                    if (!chunks.TryGetValue(key, out Chunk chunk))
                    {
                        chunk = new Chunk { Tier = tier, Center = middle, Key = key, TierIndex = t };
                        chunks[key] = chunk;
                    }
                    chunk.Distance = distance;
                    if ((WantedRules(chunk) & ~chunk.Built) != 0) _queue.Add(chunk);
                }

                _drop.Clear();
                foreach (KeyValuePair<Vector3Int, Chunk> pair in chunks)
                    if ((pair.Value.Center - here).magnitude > range + cell * 0.6) _drop.Add(pair.Key);
                foreach (Vector3Int key in _drop)
                {
                    chunks[key].Release();
                    chunks.Remove(key);
                }
            }
            // Ближние - первыми.
            _queue.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        }

        private void Build()
        {
            if (_queue.Count == 0) return;
            _clock.Restart();
            while (_queue.Count > 0 && _clock.Elapsed.TotalMilliseconds < BuildBudget)
            {
                Chunk chunk = _queue[0];
                if (chunk.Pending == null) Plan(chunk);
                Fill(chunk);
                if (chunk.Next >= chunk.Pending.Count)
                {
                    Finish(chunk);
                    _queue.RemoveAt(0);
                }
            }
        }

        // Места предметов недостроенных правил участка: по хешу куба, без запросов к рельефу.
        private void Plan(Chunk chunk)
        {
            Tier tier = chunk.Tier;
            double cell = tier.Cell;
            Vector3Int key = chunk.Key;
            int tierIndex = chunk.TierIndex;

            chunk.Pending = new List<Candidate>();
            chunk.Next = 0;
            chunk.Planning = WantedRules(chunk) & ~chunk.Built;
            if (!chunk.HasAnchor)
            {
                ToLatLon(chunk.Center.normalized, out double centerLat, out double centerLon);
                // Якорь - середина куба на уровне моря, в осях тела: тогда матрицы предметов малы и точны.
                Vector3d anchorWorld = _body.position + _body.GetSurfaceNVector(centerLat, centerLon) * _body.Radius;
                chunk.AnchorLocal = Rotate(Quaternion.Inverse(_body.bodyTransform.rotation), anchorWorld - _body.position);
                chunk.HasAnchor = true;
            }

            Vector3d sub = ToBody(0, SubLongitude);
            for (int r = 0; r < tier.Rules.Length; r++)
            {
                if ((chunk.Planning & (1 << r)) == 0) continue;
                Rule rule = tier.Rules[r];
                var random = new System.Random(unchecked(key.x * 73856093 ^ key.y * 19349663 ^ key.z * 83492791
                    ^ tierIndex * 1597334677 ^ r * 668265263));
                // Кандидатов берётся вдвое больше, чем в среднем: место с хорошим совпадением принимает почти всех.
                double count = rule.Density * 2 * cell * cell * GroupCount(rule.Group);
                int n = (int)count + (random.NextDouble() < count - Math.Floor(count) ? 1 : 0);
                for (int i = 0; i < n; i++)
                {
                    var point = new Vector3d(key.x + random.NextDouble(), key.y + random.NextDouble(),
                        key.z + random.NextDouble()) * cell;
                    var c = new Candidate
                    {
                        Point = point, Rule = r, Variant = random.NextDouble() < 0.5 ? 0 : 1,
                        A = (float)random.NextDouble(), B = (float)random.NextDouble(), C = (float)random.NextDouble(),
                        D = (float)random.NextDouble()
                    };
                    double accept = random.NextDouble() * 2;
                    // Один слой у поверхности: точка вне него принадлежит соседнему кубу.
                    if (Math.Abs(point.magnitude - _body.Radius) > cell / 2) continue;
                    Vector3d dir = point.normalized;
                    ToLatLon(dir, out double lat, out double lon);
                    double sulfur = GroundMap.Sulfur(lat, lon);
                    double fromSub = Vector3d.Angle(dir, sub) * Math.PI / 180 * _body.Radius;
                    bool volcano = fromSub < 70000;
                    double factor;
                    switch (rule.Group)
                    {
                        case Group.Slab: factor = (1 - 0.7 * sulfur) * (volcano ? 1.8 : 1); break;
                        case Group.Boulder: factor = (1 - 0.5 * sulfur) * (volcano ? 1.5 : 1); break;
                        case Group.Cluster: factor = Math.Max(0, Math.Min(2, 2.2 * sulfur - 0.2)); break;
                        case Group.Spire: factor = Math.Max(0, Math.Min(2, 2.2 * sulfur - 0.2)) + (volcano ? 0.15 : 0); break;
                        default: factor = 1; break;
                    }
                    if (accept < factor) chunk.Pending.Add(c);
                }
            }
        }

        // Запросы к рельефу: сколько успеем за время, которое осталось у кадра.
        private void Fill(Chunk chunk)
        {
            Quaternion rotation = _body.bodyTransform.rotation;
            Quaternion inverse = Quaternion.Inverse(rotation);
            double radius = _body.Radius;
            while (chunk.Next < chunk.Pending.Count)
            {
                if (_clock.Elapsed.TotalMilliseconds > BuildBudget) return;
                Candidate c = chunk.Pending[chunk.Next++];
                Rule rule = chunk.Tier.Rules[c.Rule];
                ToLatLon(c.Point.normalized, out double lat, out double lon);
                double ground = _body.TerrainAltitude(lat, lon, true);
                // Ни под водой, ни в озере кратера: как у фумарол.
                double fromSub = Vector3d.Angle(c.Point.normalized, ToBody(0, SubLongitude)) * Math.PI / 180 * radius;
                if (ground < 2 || (fromSub < 8500 && ground < LavaLake.Level)) continue;

                Vector3d up = _body.GetSurfaceNVector(lat, lon);
                Vector3d anchor = _body.position + Rotate(rotation, chunk.AnchorLocal);
                Vector3 offset = inverse * (Vector3)(_body.position + up * (radius + ground) - anchor);
                Vector3 upBody = inverse * (Vector3)up;

                var turn = Quaternion.Euler((c.B - 0.5f) * 2 * rule.Tilt, c.A * 360, (c.D - 0.5f) * 2 * rule.Tilt);
                Quaternion orientation = Quaternion.FromToRotation(Vector3.up, upBody) * turn;
                bool crystal = rule.Group == Group.Cluster || rule.Group == Group.Spire;
                float size = Mathf.Lerp(rule.Min, rule.Max, c.C * c.C) * (crystal ? 1 : VolcanoTuning.ScatterSize);
                Vector3 scale;
                switch (rule.Group)
                {
                    case Group.Cluster: scale = new Vector3(size, size * VolcanoTuning.ClusterHeight, size); break;
                    case Group.Spire: scale = new Vector3(size, size * VolcanoTuning.SpireHeight, size); break;
                    case Group.Rock: scale = new Vector3(size, size * (0.6f + 0.6f * c.D), size * (0.85f + 0.3f * c.B)); break;
                    case Group.Slab: scale = new Vector3(size, size * (0.5f + 0.9f * c.D), size); break;
                    case Group.Boulder: scale = new Vector3(size, size * (0.55f + 0.5f * c.D), size * (0.8f + 0.4f * c.B)); break;
                    default: scale = Vector3.one * size; break;
                }
                int slot = (int)rule.Group * 2 + c.Variant;
                if (chunk.Matrices[slot] == null) chunk.Matrices[slot] = new List<Matrix4x4>();
                chunk.Matrices[slot].Add(Matrix4x4.TRS(offset, orientation, scale));
                chunk.Ranges[slot] = rule.Range;
            }
        }

        private void Finish(Chunk chunk)
        {
            for (int slot = 0; slot < chunk.Matrices.Length; slot++)
            {
                List<Matrix4x4> list = chunk.Matrices[slot];
                if (list == null || list.Count == 0) continue;
                var inverses = new List<Matrix4x4>(list.Count);
                foreach (Matrix4x4 m in list) inverses.Add(m.inverse);
                chunk.Objects[slot] = new ComputeBuffer(list.Count, 64);
                chunk.Inverses[slot] = new ComputeBuffer(list.Count, 64);
                chunk.Objects[slot].SetData(list);
                chunk.Inverses[slot].SetData(inverses);
                var block = new MaterialPropertyBlock();
                block.SetBuffer("_Objects", chunk.Objects[slot]);
                block.SetBuffer("_ObjectsInv", chunk.Inverses[slot]);
                chunk.Blocks[slot] = block;
                chunk.Counts[slot] = list.Count;
                chunk.Matrices[slot] = null;
            }
            chunk.Pending = null;
            chunk.Built |= chunk.Planning;
        }

        // Рисуется в onPreCull каждой камеры: к этому моменту игра уже сдвинула начало координат, и положение участка
        // сходится с землёй. Было бы в LateUpdate - при сдвиге россыпь отставала бы на кадр.
        private void Draw(Camera camera)
        {
            if (!_active || _material == null) return;
            _material.SetFloat("_Bump", VolcanoTuning.ScatterBump);
            if (!camera.name.StartsWith("Camera 0") || (camera.cullingMask & (1 << TerrainLayer)) == 0) return;
            Quaternion rotation = _body.bodyTransform.rotation;
            Vector3 eye = camera.transform.position;
            var eyeD = new Vector3d(eye.x, eye.y, eye.z);
            ShadowCastingMode shadows = VolcanoTuning.ScatterShadows > 0.5f ? ShadowCastingMode.On : ShadowCastingMode.Off;
            foreach (Dictionary<Vector3Int, Chunk> tier in _chunks)
            foreach (Chunk chunk in tier.Values)
            {
                if (chunk.Built == 0) continue;
                Vector3d anchor = _body.position + Rotate(rotation, chunk.AnchorLocal);
                double distance = (anchor - eyeD).magnitude;
                Matrix4x4 matrix = Matrix4x4.TRS((Vector3)anchor, rotation, Vector3.one);
                Matrix4x4 inverse = matrix.inverse;
                var bounds = new Bounds((Vector3)anchor, Vector3.one * (float)(chunk.Tier.Cell * 2 + 3000));
                for (int slot = 0; slot < chunk.Counts.Length; slot++)
                {
                    if (chunk.Counts[slot] == 0) continue;
                    if (distance > chunk.Ranges[slot] * VolcanoTuning.ScatterRange + chunk.Tier.Cell) continue;
                    MaterialPropertyBlock block = chunk.Blocks[slot];
                    block.SetMatrix("_Chunk", matrix);
                    block.SetMatrix("_ChunkInv", inverse);
                    Graphics.DrawMeshInstancedProcedural(_meshes[slot], 0, _material, bounds, chunk.Counts[slot], block,
                        shadows, true, TerrainLayer, camera);
                }
            }
        }
    }
}

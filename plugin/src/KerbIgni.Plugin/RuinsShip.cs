using System;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Развалины звездолёта (этап 5, решено автором 2026-12-17): модель строится кодом, как россыпи (ScatterMeshes), без
    /// .mu, блока City2 и PartTools: экспортёра на машине нет, а блок City2 пришлось бы класть в Igni.cfg до выбора места.
    /// Звездолёт твёрдый: статичный невыпуклый MeshCollider без Rigidbody на слое 15 «Local Scenery», как у рельефа, чтобы
    /// аппарат и кербонавт упирались в корпус и могли садиться и ходить по нему.
    /// Объект - дочерний у body.bodyTransform: тело вращается и переносится вместе с началом координат, и модель за ним.
    /// Создаётся, когда активный аппарат ближе CreateRange по поверхности до RuinsSite, убирается дальше RemoveRange
    /// (разрыв нужен, чтобы граница не дёргала создание). Вид и форма для столкновений - ShipModel; до 2026-12-22 была
    /// пробная коробка 100 x 20 x 20 м.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class RuinsShip : MonoBehaviour
    {
        public const double CreateRange = 5000, RemoveRange = 6000;
        public const string ObjectName = "KerbIgniRuinsShip";
        private const string BodyName = "Igni";
        // Слой «Local Scenery»: на нём коллайдеры рельефа, с ним сталкиваются аппараты и кербонавты.
        private const int SceneryLayer = 15;

        private CelestialBody _body;
        private GameObject _ship;
        private Mesh _mesh, _colliderMesh, _glowMesh;
        private Material _material, _glowMaterial;
        private Texture2D _white;
        private float _next;
        private int _version;
        // Мелочь корабля, ещё не посаженная на настоящую землю, и когда построен корабль.
        private ShipModel _unseated;
        private float _made;
        private const double SeatRange = 250;
        private const float SeatWait = 3, SeatUp = 30, SeatTrust = 5;
        private readonly RaycastHit[] _hits = new RaycastHit[8];

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null) enabled = false;
            _version = RuinsSite.Version;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                if (!RuinsSite.Chosen) return;
                // Место сменили кнопкой: старый корабль убрать, новый построится, когда к нему подойдут.
                if (_version != RuinsSite.Version)
                {
                    _version = RuinsSite.Version;
                    if (_ship != null) Remove();
                }
                Vessel vessel = FlightGlobals.ActiveVessel;
                bool here = vessel != null && vessel.mainBody == _body;
                double distance = here ? RuinsSite.SurfaceDistance(_body.Radius, vessel.latitude, vessel.longitude) : double.MaxValue;
                // По прямой, а не по земле: корабль строится и под аппаратом на орбите, а оттуда его не разглядеть.
                if (_ship != null && here && !vessel.packed && KerbIgniStory.Instance != null
                    && Vector3.Distance(vessel.transform.position, _ship.transform.position) <= CreateRange)
                    KerbIgniStory.Instance.Approach();
                if (_ship == null)
                {
                    if (distance <= CreateRange) Create();
                }
                else if (_unseated != null && distance <= SeatRange && Time.unscaledTime > _made + SeatWait)
                {
                    Seat();
                }
                else if (distance > RemoveRange)
                {
                    Remove();
                }
            }
            catch (Exception e)
            {
                // Без остановки: ошибка создания повторилась бы каждую секунду, поэтому выключаем аддон.
                enabled = false;
                Debug.LogError("[KerbIgni] Развалины звездолёта остановлены: " + e);
            }
        }

        /// <summary>
        /// Где и как лежит корабль: position - начало осей модели, на ShipModel.Lift выше земли под серединой. Пятно 180 x 80 м,
        /// ровного места такого размера может не быть, поэтому из 24 направлений носа берётся то, где земля ближе всего к
        /// плоскости, и корпус наклоняется по этой плоскости и вдоль, и поперёк.
        /// </summary>
        public static void Place(CelestialBody body, out Vector3d position, out Quaternion rotation, out double gap,
            out int heading)
        {
            const int along = 13, across = 5;
            const double half = (ShipModel.Front - ShipModel.Back) / 2.0, side = ShipModel.HalfSpan;
            const double middle = (ShipModel.Front + ShipModel.Back) / 2.0;
            double lat = RuinsSite.Latitude, lon = RuinsSite.Longitude;
            double perMeter = 180 / Math.PI / body.Radius;
            double cosLat = Math.Cos(lat * Math.PI / 180);

            gap = double.MaxValue;
            heading = 0;
            double level = 0, pitch = 0, roll = 0, north = 1, east = 0;
            var heights = new double[along, across];
            // Насколько плоскость корабля где-то выше земли: на столько (не больше Sink) он опускается.
            const double Sink = 1;
            double high = 0;
            for (int h = 0; h < 360; h += 15)
            {
                double n = Math.Cos(h * Math.PI / 180), e = Math.Sin(h * Math.PI / 180);
                double sum = 0, alongMoment = 0, alongSquare = 0, acrossMoment = 0, acrossSquare = 0;
                for (int i = 0; i < along; i++)
                    for (int k = 0; k < across; k++)
                    {
                        // d - к носу от середины, s - вправо; середина пятна стоит в месте развалин.
                        double d = -half + 2 * half * i / (along - 1), s = -side + 2 * side * k / (across - 1);
                        double height = body.TerrainAltitude(lat + (d * n - s * e) * perMeter,
                            lon + (d * e + s * n) * perMeter / cosLat, true);
                        heights[i, k] = height;
                        sum += height;
                        alongMoment += height * d;
                        alongSquare += d * d;
                        acrossMoment += height * s;
                        acrossSquare += s * s;
                    }
                double a = sum / (along * across), b = alongMoment / alongSquare, c = acrossMoment / acrossSquare, worst = 0, above = 0;
                for (int i = 0; i < along; i++)
                    for (int k = 0; k < across; k++)
                    {
                        double d = -half + 2 * half * i / (along - 1), s = -side + 2 * side * k / (across - 1);
                        worst = Math.Max(worst, Math.Abs(heights[i, k] - a - b * d - c * s));
                        above = Math.Max(above, a + b * d + c * s - heights[i, k]);
                    }
                if (worst >= gap) continue;
                gap = worst;
                heading = h;
                level = a;
                high = above;
                pitch = b;
                roll = c;
                north = n;
                east = e;
            }

            level += ShipModel.Lift - Math.Min(Sink, high);

            Vector3d Point(double z, double x)
            {
                double d = z - middle;
                return body.GetWorldSurfacePosition(lat + (d * north - x * east) * perMeter,
                    lon + (d * east + x * north) * perMeter / cosLat, level + pitch * d + roll * x);
            }

            position = Point(0, 0);
            Vector3 forward = (Vector3)(Point(50, 0) - position), right = (Vector3)(Point(0, side) - position);
            rotation = Quaternion.LookRotation(forward.normalized, Vector3.Cross(forward, right).normalized);
        }

        private void Create()
        {
            if (_body.pqsController == null) return;
            Place(_body, out Vector3d position, out Quaternion rotation, out double gap, out int heading);

            var clock = System.Diagnostics.Stopwatch.StartNew();
            ShipModel.Lite = true;
            ShipModel.Ground = (x, z) => TerrainUnder(position, rotation, x, z);
            ShipModel model = ShipModel.Build();
            _ship = new GameObject(ObjectName) { layer = SceneryLayer };
            _mesh = model.ToMesh();
            _colliderMesh = ShipModel.CollisionMesh(model);
            ShipModel.Ground = null;
            _material = MakeMaterial();
            _unseated = model;
            _made = Time.unscaledTime;
            _ship.AddComponent<MeshFilter>().sharedMesh = _mesh;
            _ship.AddComponent<MeshRenderer>().sharedMaterial = _material;
            MeshCollider collider = _ship.AddComponent<MeshCollider>();
            collider.convex = false;
            collider.sharedMesh = _colliderMesh;
            AddGlow(model);

            Transform t = _ship.transform;
            t.position = (Vector3)position;
            t.rotation = rotation;
            t.SetParent(_body.bodyTransform, true);
            Debug.Log("[KerbIgni] Развалины звездолёта созданы за " + clock.ElapsedMilliseconds + " мс: нос на " + heading
                + " градусов, земля отходит от плоскости не больше чем на " + gap.ToString("0.#") + " м, треугольников "
                + model.TriangleCount);
        }

        // Высота земли под точкой (x, z) модели, в её осях.
        private float TerrainUnder(Vector3d position, Quaternion rotation, float x, float z)
        {
            Vector3d world = position + (Vector3d)(rotation * new Vector3(x, 0, z));
            double lat = _body.GetLatitude(world), lon = _body.GetLongitude(world);
            Vector3d ground = _body.GetWorldSurfacePosition(lat, lon, _body.TerrainAltitude(lat, lon, true));
            return (Quaternion.Inverse(rotation) * (Vector3)(ground - position)).y;
        }

        // Обломки и камни корабля положены по формуле высоты, а стоят на коллайдере рельефа: у развалин они расходятся
        // на метр, и мелочь висела в воздухе (снимок автора 2026-12-22). Коллайдеры есть только вблизи, поэтому
        // пересадка - когда аппарат подошёл, а не при постройке за 5 км. Три луча на предмет дают и склон под ним.
        private void Seat()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Vector3[] vertices = _mesh.vertices;
            int moved = 0;
            float most = 0;
            foreach (ShipModel.Loose loose in _unseated.Lying)
            {
                const float step = 1;
                if (!Land(loose.X, loose.Z, loose.Ground, out float here)) continue;
                if (!Land(loose.X + step, loose.Z, loose.Ground, out float right)) right = here;
                if (!Land(loose.X, loose.Z + step, loose.Ground, out float ahead)) ahead = here;
                for (int i = loose.From; i < loose.To; i++)
                    vertices[i].y += here - loose.Ground + (right - here) / step * (vertices[i].x - loose.X)
                        + (ahead - here) / step * (vertices[i].z - loose.Z);
                moved++;
                most = Math.Max(most, Math.Abs(here - loose.Ground));
            }
            // Коллайдер под кораблём ещё не готов - попробуем в следующий раз.
            if (moved == 0) return;
            _mesh.vertices = vertices;
            _mesh.RecalculateBounds();
            Debug.Log("[KerbIgni] Мелочь развалин посажена на землю: " + moved + " из " + _unseated.Lying.Count
                + ", наибольший сдвиг " + most.ToString("0.##") + " м, за " + clock.ElapsedMilliseconds + " мс");
            _unseated = null;
        }

        // Высота коллайдера рельефа под точкой (x, z) в осях корабля. Сам корабль и камни россыпей - на том же слое, как и
        // сфера поиска руки Breaking Ground: она триггер, поэтому триггеры луч пропускает.
        private bool Land(float x, float z, float formula, out float y)
        {
            Transform t = _ship.transform;
            int count = Physics.RaycastNonAlloc(t.TransformPoint(new Vector3(x, formula + SeatUp, z)), -t.up, _hits,
                SeatUp * 2, 1 << SceneryLayer, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                string name = _hits[i].collider.gameObject.name;
                if (name != ObjectName && name != ScatterField.RockName) nearest = Math.Min(nearest, _hits[i].distance);
            }
            y = formula + SeatUp - nearest;
            return nearest < float.MaxValue && Math.Abs(y - formula) <= SeatTrust;
        }

        private void Remove()
        {
            Destroy(_ship);
            foreach (UnityEngine.Object made in new UnityEngine.Object[] { _mesh, _colliderMesh, _glowMesh, _material, _glowMaterial, _white })
                if (made != null) Destroy(made);
            _ship = null;
            _unseated = null;
            Debug.Log("[KerbIgni] Развалины звездолёта убраны");
        }

        private void OnDestroy()
        {
            if (_ship != null) Remove();
        }

        private static Material MakeMaterial()
        {
            // Шейдер из набора плагина; если он не загрузился (ошибка уже в KSP.log), корабль остаётся серым, но целым.
            Shader shader = LavaAssets.Shader("KerbIgni/Ship") ?? Shader.Find("KSP/Diffuse");
            return new Material(shader);
        }

        // Тёплое пятно света у чертежей: отдельным объектом без коллайдера.
        private void AddGlow(ShipModel model)
        {
            Shader add = Shader.Find("KSP/Particles/Additive");
            if (add == null) return;
            _white = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            _white.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
            _white.Apply();
            _glowMesh = new Mesh { name = ObjectName + "Glow" };
            _glowMesh.SetVertices(model.HaloVertices);
            _glowMesh.SetColors(model.HaloColors);
            _glowMesh.uv = new Vector2[model.HaloVertices.Count];
            _glowMesh.SetTriangles(model.HaloTriangles, 0);
            _glowMesh.RecalculateBounds();
            _glowMaterial = new Material(add) { mainTexture = _white };
            var glow = new GameObject(ObjectName + "Glow");
            glow.transform.SetParent(_ship.transform, false);
            glow.AddComponent<MeshFilter>().sharedMesh = _glowMesh;
            MeshRenderer renderer = glow.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _glowMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }
    }
}

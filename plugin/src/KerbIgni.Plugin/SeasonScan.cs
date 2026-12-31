using System.Collections.Generic;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Объекты сезона для руки Breaking Ground (этап 15, 2026-12-23): свежая глыба и нанос свежего пепла. Глыбы ведёт
    /// LavaBombs, здесь на них только вешается цель; наносы - свои, невысокие серые холмики до 60 км от вулкана. С концом
    /// сезона нет ни тех, ни других.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class SeasonScan : MonoBehaviour
    {
        private const int TerrainLayer = 15;
        // Слои деталей и кербонавта, как в ScatterSolid.
        private const int VesselLayers = (1 << 0) | (1 << 17);
        private const float Interval = 0.5f;
        // Наносы вокруг аппарата, м; дальше трети километра холмик в 20-40 см всё равно не виден.
        private const double AshShow = 300, MaxHeight = 1000;
        // Запросов рельефа за проверку: иначе прилёт в новое место дал бы рывок.
        private const int AshPerScan = 12;
        private const double RayUp = 20;
        // Круче этого пепел сползает, градусы.
        private const float Steepest = 30;

        private const int Variants = 3;
        private static Mesh[] _ashMesh;
        private static Material _ashMaterial;

        private readonly Dictionary<Vector2Int, GameObject> _ash = new Dictionary<Vector2Int, GameObject>();
        private readonly List<Vector2Int> _gone = new List<Vector2Int>();
        private CelestialBody _body;
        private SeasonSpan _season;
        private float _next;
        private bool _logged;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == "Igni");
            if (_body == null) enabled = false;
        }

        private void OnDestroy() => ClearAsh();

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + Interval;
            MarkBoulders();
            UpdateAsh();
        }

        // Цель - отдельный объект чуть больше глыбы: луч руки встречает её раньше самой глыбы. Остывшую игра забывает сама,
        // когда объект уничтожен; снятая с живого объекта метка оставила бы его в списке руки навсегда.
        // Имя общее с россыпью: её лучи за землёй такие предметы пропускают (ScatterField.TryLand).
        private static void MarkBoulders()
        {
            foreach (HotBoulder boulder in HotBoulder.Known)
            {
                if (!boulder.Shown) continue;
                Transform rock = boulder.Body.transform.GetChild(0), target = rock.Find(ScatterField.RockName);
                // Коллайдер у глыбы только рядом с аппаратом, и цель нужна там же.
                MeshCollider solid = rock.GetComponent<MeshCollider>();
                bool needed = solid != null && ScienceRules.Fresh(SeasonNow.Strength, boulder.Freshness);
                if (needed == (target != null)) continue;
                if (!needed)
                {
                    Destroy(target.gameObject);
                    continue;
                }
                var mark = new GameObject(ScatterField.RockName) { layer = TerrainLayer };
                mark.transform.SetParent(rock, false);
                mark.transform.localScale = Vector3.one * 1.03f;
                mark.AddComponent<MeshCollider>().sharedMesh = solid.sharedMesh;
                ScanTarget.Mark(mark, ScanTarget.FreshBoulder, "model", ScanTarget.Points(solid.sharedMesh.bounds));
            }
        }

        private void UpdateAsh()
        {
            Vessel vessel = FlightGlobals.ready ? FlightGlobals.ActiveVessel : null;
            double x = 0, y = 0;
            if (vessel == null || vessel.mainBody != _body || vessel.radarAltitude > MaxHeight || SeasonNow.Strength <= 0
                || SeasonNow.FromVolcano(vessel, out x, out y) > ScienceRules.AshRange + AshShow)
            {
                ClearAsh();
                return;
            }
            double ut = Planetarium.GetUniversalTime();
            SeasonSpan season = Season.At(ut);
            if (season.Year != _season.Year) ClearAsh();
            _season = season;

            int cx = ScienceRules.AshCellOf(x), cy = ScienceRules.AshCellOf(y);
            int reach = (int)(AshShow / ScienceRules.AshCell);
            _gone.Clear();
            foreach (Vector2Int key in _ash.Keys)
                // На клетку дальше, чем ставятся: на границе они бы мигали. Загрузка на более раннее время тоже убирает лишние.
                if (Mathf.Abs(key.x - cx) > reach + 1 || Mathf.Abs(key.y - cy) > reach + 1
                    || !ScienceRules.Ash(season, ut, key.x, key.y, out _)) _gone.Add(key);
            foreach (Vector2Int key in _gone)
            {
                if (_ash[key] != null) Destroy(_ash[key]);
                _ash.Remove(key);
            }

            int left = AshPerScan;
            // Кругами от аппарата: ближние раньше.
            for (int ring = 0; ring <= reach; ring++)
            for (int i = -ring; i <= ring; i++)
            for (int j = -ring; j <= ring; j++)
            {
                if (Mathf.Max(Mathf.Abs(i), Mathf.Abs(j)) != ring) continue;
                var key = new Vector2Int(cx + i, cy + j);
                if (_ash.ContainsKey(key) || !ScienceRules.Ash(season, ut, key.x, key.y, out AshDrift drift)) continue;
                if (left-- <= 0) return;
                // null в словаре - место не годится, второй раз его не искать. Не получилось пока - попробовать позже.
                if (TryPlace(drift, season.Strength(ut), out GameObject ash)) _ash[key] = ash;
            }
        }

        private bool TryPlace(AshDrift drift, double strength, out GameObject ash)
        {
            ash = null;
            GroundRules.ToLatLon(_body.Radius, drift.X, drift.Y, out double lat, out double lon);
            double ground = _body.TerrainAltitude(lat, lon, true);
            if (HotBoulder.InLava(_body, lat, lon, ground, strength)) return true;
            var up = (Vector3)_body.GetSurfaceNVector(lat, lon);
            var from = (Vector3)_body.GetWorldSurfacePosition(lat, lon, ground + RayUp);
            // Земля под аппаратом ещё не построена.
            if (!Physics.Raycast(from, -up, out RaycastHit hit, (float)(2 * RayUp), 1 << TerrainLayer, QueryTriggerInteraction.Ignore))
                return false;
            // Здесь лежит камень.
            if (hit.collider.gameObject.name == ScatterField.RockName) return true;
            if (Vector3.Angle(hit.normal, up) > Steepest) return true;
            var size = (float)drift.Radius;
            // Под стоящим аппаратом холмик его подбросил бы: появится, когда место освободится.
            if (Physics.CheckSphere(hit.point, size, VesselLayers, QueryTriggerInteraction.Ignore)) return false;
            if (!Prepare()) return true;

            Mesh mesh = _ashMesh[(int)(drift.Seed * Variants) % Variants];
            ash = new GameObject(ScatterField.RockName) { layer = TerrainLayer };
            ash.transform.SetParent(_body.bodyTransform, true);
            ash.transform.position = hit.point;
            ash.transform.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * Quaternion.Euler(0, (float)(drift.Seed * 7919 % 1 * 360), 0);
            ash.transform.localScale = Vector3.one * size;
            ash.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = ash.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _ashMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ash.AddComponent<MeshCollider>().sharedMesh = mesh;
            ScanTarget.Mark(ash, ScanTarget.Ash, "model", ScanTarget.Points(mesh.bounds));
            if (!_logged) Debug.Log("[KerbIgni] Свежий пепел: первый нанос рядом с аппаратом");
            _logged = true;
            return true;
        }

        private void ClearAsh()
        {
            foreach (GameObject ash in _ash.Values)
                if (ash != null) Destroy(ash);
            _ash.Clear();
        }

        private static bool Prepare()
        {
            if (_ashMesh != null) return _ashMaterial != null;
            _ashMesh = new Mesh[Variants];
            Shader diffuse = Shader.Find("KSP/Diffuse") ?? Shader.Find("Diffuse");
            if (diffuse == null)
            {
                Debug.LogError("[KerbIgni] Нет шейдера для пепла");
                return false;
            }
            // Матовый серый с комьями и тёмной крошкой. Прежняя мелкая рябь издали сливалась в ровный цвет, и холмик
            // выглядел лужей (2026-12-31, снимок автора). Светлее чёрного базальта, темнее серы.
            var random = new System.Random(1523);
            const int side = 128, clump = 8;
            var lumps = new float[side / clump * (side / clump)];
            for (int i = 0; i < lumps.Length; i++) lumps[i] = (float)random.NextDouble();
            var tone = new Texture2D(side, side, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
            for (int i = 0; i < side * side; i++)
            {
                float t = 0.17f + 0.16f * lumps[i / side / clump * (side / clump) + i % side / clump] + 0.07f * (float)random.NextDouble();
                double speck = random.NextDouble();
                if (speck < 0.07) t *= 0.45f;
                else if (speck > 0.96) t *= 1.35f;
                tone.SetPixel(i % side, i / side, new Color(t, t * 0.97f, t * 0.93f, 1));
            }
            tone.Apply();
            DontDestroyOnLoad(tone);
            _ashMaterial = new Material(diffuse) { mainTexture = tone };
            DontDestroyOnLoad(_ashMaterial);
            for (int v = 0; v < Variants; v++)
            {
                _ashMesh[v] = Drift(new System.Random(6151 + v * 101));
                DontDestroyOnLoad(_ashMesh[v]);
            }
            return true;
        }

        // Холмик радиусом 1 и высотой 0,14: пологий, чтобы ровер через него переезжал. Край уходит под землю.
        private static Mesh Drift(System.Random random)
        {
            const int n = 24;
            float[] radius = { 0.3f, 0.6f, 0.85f, 1.0f, 1.15f }, height = { 0.125f, 0.085f, 0.035f, 0, -0.12f };
            float a2 = 0.2f * (float)random.NextDouble(), a3 = 0.15f * (float)random.NextDouble();
            float p2 = 6.28f * (float)random.NextDouble(), p3 = 6.28f * (float)random.NextDouble();
            var vertices = new List<Vector3> { new Vector3(0, 0.14f, 0) };
            for (int r = 0; r < radius.Length; r++)
                for (int i = 0; i < n; i++)
                {
                    float a = i * 2 * Mathf.PI / n;
                    // Край и верх комковатые: гладкий круг читался налитым.
                    float wide = radius[r] * (1 + a2 * Mathf.Sin(2 * a + p2) + a3 * Mathf.Sin(3 * a + p3)
                        + 0.22f * ((float)random.NextDouble() - 0.5f));
                    float high = height[r] + (r < 3 ? 0.05f * ((float)random.NextDouble() - 0.5f) : 0);
                    vertices.Add(new Vector3(wide * Mathf.Cos(a), high, wide * Mathf.Sin(a)));
                }
            // Передняя грань в Unity - по часовой стрелке.
            var triangles = new List<int>();
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                triangles.AddRange(new[] { 0, 1 + j, 1 + i });
                for (int r = 0; r < radius.Length - 1; r++)
                {
                    int inner = 1 + r * n, outer = inner + n;
                    triangles.AddRange(new[] { inner + i, outer + j, outer + i, inner + i, inner + j, outer + j });
                }
            }
            var mesh = new Mesh { name = "KerbIgniAsh" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, vertices.ConvertAll(p => new Vector2(p.x, p.z)));
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Вид чёрной стены (2026-12-23, этап 16): кольцо раскалённого газа, которое расползается от вулкана. Вид «занавес с жаром»
    /// выбран автором. Устроена как столб (<see cref="Plume"/>): две копии одного объёма, у масштабируемой сферы и в обычном
    /// мире, на 45-90 км делят между собой плотность. Здесь же столб опускается: он падает и гонит тучу.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class Wall : MonoBehaviour
    {
        private const string BodyName = "Igni";
        private const int ScaledLayer = 10, LocalLayer = 15;
        // Высота камеры, м: те же, что у столба и самой планеты.
        private const double FadeStart = 45000, FadeEnd = 90000;

        private CelestialBody _body;
        private Transform _near, _far;
        private MeshRenderer _nearRenderer, _farRenderer;
        private Material _nearMaterial, _farMaterial;
        private LensFlare _flare;
        private bool _logged;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null || _body.scaledBody == null) return;
            Shader shader = LavaAssets.Shader("KerbIgni/Wall");
            Texture3D noise = shader == null ? null : LavaAssets.Noise();
            Texture2D heights = noise == null ? null : Heights();
            if (heights == null) return;

            Mesh hull = Hull();
            _nearMaterial = Paint(shader, noise, heights);
            _farMaterial = Paint(shader, noise, heights);
            _near = Plume.Make("KerbIgniWallNear", hull, _nearMaterial, LocalLayer, out _nearRenderer);
            _far = Plume.Make("KerbIgniWallFar", hull, _farMaterial, ScaledLayer, out _farRenderer);
            DontDestroyOnLoad(gameObject);
            Camera.onPreCull += BeforeCamera;
            Debug.Log("[KerbIgni] Чёрная стена готова");
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= BeforeCamera;
        }

        private static Material Paint(Shader shader, Texture3D noise, Texture2D heights)
        {
            var material = new Material(shader);
            material.SetTexture("_Noise", noise);
            material.SetTexture("_HeightMap", heights);
            DontDestroyOnLoad(material);
            return material;
        }

        // Туча лежит на рельефе. Карта берётся вдвое меньше и в один канал: 2 МБ видеопамяти вместо 43.
        private static Texture2D Heights()
        {
            Texture2D source = LavaAssets.Image("Igni_height.png");
            if (source == null) return null;
            Color32[] half = source.GetPixels32(1);
            var small = new byte[half.Length];
            for (int i = 0; i < half.Length; i++) small[i] = half[i].r;
            var map = new Texture2D(source.width / 2, source.height / 2, TextureFormat.R8, false)
            {
                wrapModeU = TextureWrapMode.Repeat, wrapModeV = TextureWrapMode.Clamp
            };
            Destroy(source);
            map.LoadRawTextureData(small);
            map.Apply(false, true);
            DontDestroyOnLoad(map);
            return map;
        }

        // Update, а не LateUpdate: столб читает Sunk в своём LateUpdate, и порядок двух LateUpdate никто не обещает.
        private void Update()
        {
            Plume.Sunk = WallNow.Sunk;
        }

        private void LateUpdate()
        {
            if (_near == null || _far == null) return;
            float front = WallNow.Front;
            float near = front > 0 ? NearShare() : 0;
            _nearRenderer.enabled = near > 0;
            _farRenderer.enabled = front > 0 && near < 1 && _body.scaledBody.activeInHierarchy;
            Flare(near > 0);
            if (front <= 0) return;
            if (!_logged)
            {
                _logged = true;
                Debug.Log("[KerbIgni] Чёрная стена пошла, край в " + (front / 1000).ToString("0") + " км от вулкана");
            }
            Tune(_nearMaterial, front, near);
            Tune(_farMaterial, front, 1 - near);
        }

        // Какую долю рисует ближняя копия, как у столба.
        private float NearShare()
        {
            if (!HighLogic.LoadedSceneIsFlight || MapView.MapIsEnabled) return 0;
            FlightCamera flight = FlightCamera.fetch;
            if (flight == null || flight.mainCamera == null) return 0;
            double altitude = ((Vector3d)flight.mainCamera.transform.position - _body.position).magnitude - _body.Radius;
            return Mathf.Clamp01((float)((FadeEnd - altitude) / (FadeEnd - FadeStart)));
        }

        private static void Tune(Material material, float front, float share)
        {
            material.SetFloat("_Front", front);
            material.SetFloat("_Clock", WallNow.Clock);
            material.SetVector("_IgniWallPhase", WallNow.Phase);
            material.SetFloat("_Fade", share);
        }

        // Блик Кербола игра рисует поверх всего, и он сиял бы сквозь тучу. Гасится только блик игры и только этим классом:
        // выключенный кем-то другим не трогаем.
        private void Flare(bool near)
        {
            bool inside = near && WallNow.Cover(_body, FlightCamera.fetch.mainCamera.transform.position) > 0.5;
            if (inside && _flare == null && SunFlare.Instance != null)
            {
                LensFlare flare = SunFlare.Instance.sunFlare;
                if (flare == null || !flare.enabled) return;
                _flare = flare;
                flare.enabled = false;
            }
            else if (!inside && _flare != null)
            {
                _flare.enabled = true;
                _flare = null;
            }
        }

        // Перед каждой камерой, как у столба: начало координат переносится вместе с аппаратом.
        private void BeforeCamera(Camera camera)
        {
            if (_near == null || _far == null) return;
            if (_nearRenderer.enabled && (camera.cullingMask & 1 << LocalLayer) != 0)
            {
                Place(_near, _body.position, _body.Radius, _nearMaterial);
                if (FlightCamera.fetch != null && camera == FlightCamera.fetch.mainCamera) camera.depthTextureMode |= DepthTextureMode.Depth;
                _nearMaterial.SetFloat("_UseDepth", (camera.depthTextureMode & DepthTextureMode.Depth) != 0 ? 1 : 0);
            }
            if (_farRenderer.enabled && (camera.cullingMask & 1 << ScaledLayer) != 0)
                Place(_far, _body.scaledBody.transform.position, _body.Radius * ScaledSpace.InverseScaleFactor, _farMaterial);
        }

        private void Place(Transform wall, Vector3d center, double radius, Material material)
        {
            Vector3 up = _body.GetSurfaceNVector(GroundRules.VolcanoLat, GroundRules.VolcanoLon);
            Vector3 north = _body.GetSurfaceNVector(90, 0);
            wall.SetPositionAndRotation(center, Quaternion.LookRotation(north, up));
            wall.localScale = Vector3.one * (float)radius;
            CelestialBody sun = Planetarium.fetch != null ? Planetarium.fetch.Sun : null;
            if (sun != null) material.SetVector("_SunDir", (Vector3)(sun.position - _body.position).normalized);
        }

        // Коробка вокруг кольца в долях радиуса планеты: 100 км по дуге - это 0,53 в стороны и 0,85 по высоте.
        private static Mesh Hull()
        {
            var vertices = new Vector3[8];
            for (int i = 0; i < 8; i++)
                vertices[i] = new Vector3((i & 1) == 0 ? -0.58f : 0.58f, (i & 2) == 0 ? 0.82f : 1.06f, (i & 4) == 0 ? -0.58f : 0.58f);
            var mesh = new Mesh
            {
                name = "KerbIgniWall", vertices = vertices,
                triangles = new[]
                {
                    0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4,
                    2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5
                }
            };
            mesh.RecalculateBounds();
            DontDestroyOnLoad(mesh);
            return mesh;
        }
    }
}

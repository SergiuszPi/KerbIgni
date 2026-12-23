using UnityEngine;
using UnityEngine.Rendering;

namespace KerbIgni
{
    /// <summary>
    /// Столб извержения над главным вулканом (2026-12-23, этап 13): полупрозрачный зонт газа высотой 40 км, вид выбран автором.
    /// Две копии одного объёма: дальняя живёт у масштабируемой сферы (карта, центр слежения, высокая орбита), ближняя - в
    /// обычном мире, иначе земля и аппарат всегда закрывали бы столб. Переход там же, где у самой планеты, 45-90 км: копии
    /// делят между собой плотность, поэтому вместе дают ту же картинку. Сила - <see cref="SeasonNow"/>, вне сезона
    /// ничего не рисуется.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class Plume : MonoBehaviour
    {
        private const string BodyName = "Igni";
        // Слои игры: масштабируемый вид и местные предметы.
        private const int ScaledLayer = 10, LocalLayer = 15;
        // Высота камеры, м: ниже первой только ближняя копия, выше второй только дальняя (ScaledVersion в Igni.cfg).
        private const double FadeStart = 45000, FadeEnd = 90000;
        // Высота столба на пике и уровень озера в кратере, м.
        private const double Height = 40000, Crater = 6500;
        // При большом ускорении времени узор мелькал бы: быстрее этого он не течёт.
        private const float FastestFlow = 20;
        // Узор повторяется через столько секунд без шва (скорости в Plume.shader).
        private const float ClockLoop = 10000;

        /// <summary>
        /// Насколько столб осел: 0 - стоит, 1 - его нет. Отдельно от силы сезона: перед чёрной стеной (этап 16) столб
        /// падает в разгар извержения, а лава и кратер светят как светили.
        /// </summary>
        internal static float Sunk { get; set; }

        private CelestialBody _body;
        private Transform _near, _far;
        private MeshRenderer _nearRenderer, _farRenderer;
        private Material _nearMaterial, _farMaterial;
        private float _clock;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null || _body.scaledBody == null) return;
            Shader shader = LavaAssets.Shader("KerbIgni/Plume");
            Texture3D noise = shader == null ? null : LavaAssets.Noise();
            if (noise == null) return;

            Mesh hull = Hull();
            _nearMaterial = Paint(shader, noise);
            _farMaterial = Paint(shader, noise);
            _near = Make("KerbIgniPlumeNear", hull, _nearMaterial, LocalLayer, out _nearRenderer);
            _far = Make("KerbIgniPlumeFar", hull, _farMaterial, ScaledLayer, out _farRenderer);
            DontDestroyOnLoad(gameObject);
            Camera.onPreCull += BeforeCamera;
            Debug.Log("[KerbIgni] Столб извержения готов");
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= BeforeCamera;
        }

        private Material Paint(Shader shader, Texture3D noise)
        {
            var material = new Material(shader);
            material.SetTexture("_Noise", noise);
            material.SetFloat("_Base", (float)(Crater / _body.Radius));
            DontDestroyOnLoad(material);
            return material;
        }

        internal static Transform Make(string name, Mesh mesh, Material material, int layer, out MeshRenderer renderer)
        {
            var go = new GameObject(name) { layer = layer };
            DontDestroyOnLoad(go);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            renderer.enabled = false;
            return go.transform;
        }

        private void LateUpdate()
        {
            if (_near == null || _far == null) return;
            float strength = Sunk < 1 ? Strength() : 0;
            float near = strength > 0 ? NearShare() : 0;
            _nearRenderer.enabled = strength > 0 && near > 0;
            _farRenderer.enabled = strength > 0 && near < 1 && _body.scaledBody.activeInHierarchy;
            if (strength <= 0) return;

            float flow = TimeWarp.fetch != null && TimeWarp.WarpMode == TimeWarp.Modes.HIGH ? Mathf.Min(TimeWarp.CurrentRate, FastestFlow) : 1;
            _clock = Mathf.Repeat(_clock + Time.deltaTime * flow, ClockLoop);
            Tune(_nearMaterial, strength, near);
            Tune(_farMaterial, strength, 1 - near);
        }

        /// <summary>Сила сезона для столба и свечения; в главном меню времени игры ещё нет, там 0.</summary>
        internal static float Strength()
        {
            return HighLogic.LoadedSceneIsGame && Planetarium.fetch != null ? (float)SeasonNow.Strength : 0;
        }

        // Какую долю столба рисует ближняя копия: зависит от высоты камеры над Игни.
        private float NearShare()
        {
            if (!HighLogic.LoadedSceneIsFlight || MapView.MapIsEnabled) return 0;
            FlightCamera flight = FlightCamera.fetch;
            if (flight == null || flight.mainCamera == null) return 0;
            double altitude = ((Vector3d)flight.mainCamera.transform.position - _body.position).magnitude - _body.Radius;
            return Mathf.Clamp01((float)((FadeEnd - altitude) / (FadeEnd - FadeStart)));
        }

        private void Tune(Material material, float strength, float share)
        {
            material.SetFloat("_Strength", strength);
            material.SetFloat("_Height", (float)(Height / _body.Radius) * (1 - Mathf.Clamp01(Sunk)));
            material.SetFloat("_Fade", share);
            material.SetFloat("_Clock", _clock);
        }

        // Перед каждой камерой, а не в LateUpdate: игра переносит начало координат вместе с аппаратом, и столб отставал бы от
        // земли на кадр (так было с узором лавы).
        private void BeforeCamera(Camera camera)
        {
            if (_near == null || _far == null) return;
            if (_nearRenderer.enabled && (camera.cullingMask & 1 << LocalLayer) != 0)
            {
                Place(_near, _body.position, _body.Radius, _nearMaterial);
                // Карта глубины нужна, чтобы аппарат, горы и вулкан закрывали столб. У камеры без неё в шейдере остались бы
                // данные чужой камеры.
                if (FlightCamera.fetch != null && camera == FlightCamera.fetch.mainCamera) camera.depthTextureMode |= DepthTextureMode.Depth;
                _nearMaterial.SetFloat("_UseDepth", (camera.depthTextureMode & DepthTextureMode.Depth) != 0 ? 1 : 0);
            }
            // У дальней копии карты глубины нет: планету и вулкан шейдер отсекает формулой.
            if (_farRenderer.enabled && (camera.cullingMask & 1 << ScaledLayer) != 0)
                Place(_far, _body.scaledBody.transform.position, _body.Radius * ScaledSpace.InverseScaleFactor, _farMaterial);
        }

        private void Place(Transform plume, Vector3d center, double radius, Material material)
        {
            Vector3 up = _body.GetSurfaceNVector(GroundRules.VolcanoLat, GroundRules.VolcanoLon);
            Vector3 north = _body.GetSurfaceNVector(90, 0);
            plume.SetPositionAndRotation(center, Quaternion.LookRotation(north, up));
            plume.localScale = Vector3.one * (float)radius;
            CelestialBody sun = Planetarium.fetch != null ? Planetarium.fetch.Sun : null;
            if (sun != null) material.SetVector("_SunDir", (Vector3)(sun.position - _body.position).normalized);
        }

        // Коробка вокруг столба в долях радиуса планеты: 0,43 в стороны, от 0,9 до 1,3 по высоте. Точные границы находит шейдер.
        private static Mesh Hull()
        {
            var vertices = new Vector3[8];
            for (int i = 0; i < 8; i++)
                vertices[i] = new Vector3((i & 1) == 0 ? -0.43f : 0.43f, (i & 2) == 0 ? 0.90f : 1.30f, (i & 4) == 0 ? -0.43f : 0.43f);
            var mesh = new Mesh
            {
                name = "KerbIgniPlume", vertices = vertices,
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

using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Рисует океан Игни своим шейдером лавы (2026-12-16, tools/LavaShader). Стоковый материал - водный: кадры
    /// лавы на нём давали плитку по всей планете, а издалека - плоские многоугольники. Физика остаётся стоковой:
    /// меняется только материал. Не загрузился шейдер или карта - океан остаётся стоковым, причина в KSP.log.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class LavaOcean : MonoBehaviour
    {
        private const string BodyName = "Igni";

        // Набор и карта грузятся один раз за запуск: повторная загрузка того же набора в Unity - ошибка.
        private static Material _material;
        private static bool _loaded;

        private CelestialBody _body;
        private PQS _ocean;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null || Load() == null)
            {
                enabled = false;
                return;
            }
            Camera.onPreCull += SetFrame;
        }

        private void OnDestroy()
        {
            Camera.onPreCull -= SetFrame;
        }

        // Перед каждой камерой, а не в Update: начало координат мира переносится вместе с аппаратом, и центр
        // тела, взятый раньше переноса, на кадр сдвигал бы узор.
        private void SetFrame(Camera camera)
        {
            Matrix4x4 frame = Matrix4x4.identity;
            frame.SetRow(0, (Vector3)_body.GetSurfaceNVector(0, 0));
            frame.SetRow(1, (Vector3)_body.GetSurfaceNVector(90, 0));
            frame.SetRow(2, (Vector3)_body.GetSurfaceNVector(0, 90));
            Shader.SetGlobalMatrix("_IgniFrame", frame);
            Shader.SetGlobalVector("_IgniCenter", (Vector3)_body.position);
            Shader.SetGlobalFloat("_IgniRadius", (float)_body.Radius);
        }

        private void LateUpdate()
        {
            if (_ocean == null) _ocean = FindOcean(_body);
            if (_ocean == null) return;

            // Каждый кадр: куски берутся из пула, и новый кусок приходит со стоковым материалом. Обход по дереву
            // кусков, а не по дочерним объектам сферы: ближние куски игра переносит в LocalSpacePQStorage, и
            // 2026-12-16 вокруг аппарата оставался квадрат старой лавы.
            if (_ocean.quads == null) return;
            foreach (PQ quad in _ocean.quads)
                Paint(quad);
        }

        private static void Paint(PQ quad)
        {
            if (quad == null) return;
            MeshRenderer r = quad.meshRenderer;
            if (r != null && r.sharedMaterial != _material) r.sharedMaterial = _material;
            if (!quad.isSubdivided || quad.subNodes == null) return;
            foreach (PQ node in quad.subNodes)
                Paint(node);
        }

        internal static Material Load()
        {
            if (_loaded) return _material;
            _loaded = true;

            Shader shader = LavaAssets.Shader("KerbIgni/LavaSurface");
            Texture2D map = shader == null ? null : LavaAssets.Image("Igni_scaled_color.png");
            if (map == null) return null;
            // Сжатая карта занимает в видеопамяти 11 МБ вместо 43.
            map.Compress(true);
            map.Apply(false, true);

            _material = new Material(shader);
            _material.SetTexture("_ColorMap", map);
            Object.DontDestroyOnLoad(_material);
            Object.DontDestroyOnLoad(map);
            VolcanoTuning.ApplyBubbles();
            Debug.Log("[KerbIgni] Шейдер лавы загружен");
            return _material;
        }

        private static PQS FindOcean(CelestialBody body)
        {
            PQS surface = body.pqsController;
            if (surface == null || surface.ChildSpheres == null) return null;
            foreach (PQS child in surface.ChildSpheres)
                if (child != null) return child;
            return null;
        }
    }
}

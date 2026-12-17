using System;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Развалины звездолёта (этап 5, решено автором 2026-12-17): модель строится кодом, как россыпи (ScatterMeshes), без
    /// .mu, блока City2 и PartTools: экспортёра на машине нет, а блок City2 пришлось бы класть в Igni.cfg до выбора места.
    /// Звездолёт твёрдый: статичный невыпуклый MeshCollider без Rigidbody на слое 15 «Local Scenery», как у рельефа, чтобы
    /// аппарат и кербонавт упирались в корпус и могли садиться и ходить по нему (россыпи без коллайдеров, их это не касается).
    /// Объект - дочерний у body.bodyTransform: тело вращается и переносится вместе с началом координат, и модель за ним.
    /// Создаётся, когда активный аппарат ближе CreateRange по поверхности до RuinsSite, убирается дальше RemoveRange
    /// (разрыв нужен, чтобы граница не дёргала создание). Сейчас пробная версия: коробка 100 x 20 x 20 м.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class RuinsShip : MonoBehaviour
    {
        public const double CreateRange = 5000, RemoveRange = 6000;
        public const string ObjectName = "KerbIgniRuinsShip";
        private const string BodyName = "Igni";
        // Слой «Local Scenery»: на нём коллайдеры рельефа, с ним сталкиваются аппараты и кербонавты.
        private const int SceneryLayer = 15;
        private const float Length = 100, Width = 20;
        public const float Height = 20;
        // Корпус заглублен в землю: на склоне щели под ним не будет.
        public const float Sink = 3;

        private CelestialBody _body;
        private GameObject _ship;
        private Mesh _mesh;
        private Material _material;
        private float _next;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (_body == null) enabled = false;
        }

        private void Update()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                if (!RuinsSite.Chosen) return;
                Vessel vessel = FlightGlobals.ActiveVessel;
                bool here = vessel != null && vessel.mainBody == _body;
                double distance = here ? RuinsSite.SurfaceDistance(_body.Radius, vessel.latitude, vessel.longitude) : double.MaxValue;
                if (_ship == null)
                {
                    if (distance <= CreateRange) Create();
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

        private void Create()
        {
            PQS pqs = _body.pqsController;
            if (pqs == null) return;
            double lat = RuinsSite.Latitude, lon = RuinsSite.Longitude;
            double ground = _body.TerrainAltitude(lat, lon, true);
            Vector3d world = _body.GetWorldSurfacePosition(lat, lon, ground);
            Vector3 up = (Vector3)(world - _body.position).normalized;
            // Нос на север: касательная к поверхности в сторону оси вращения.
            Vector3 north = Vector3.ProjectOnPlane(_body.bodyTransform.up, up);
            if (north.sqrMagnitude < 1e-6f) north = Vector3.ProjectOnPlane(Vector3.forward, up);

            _mesh = BoxMesh(Length, Height, Width);
            _material = MakeMaterial();
            _ship = new GameObject(ObjectName) { layer = SceneryLayer };
            _ship.AddComponent<MeshFilter>().sharedMesh = _mesh;
            MeshRenderer renderer = _ship.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _material;
            MeshCollider collider = _ship.AddComponent<MeshCollider>();
            collider.sharedMesh = _mesh;
            collider.convex = false;

            Transform t = _ship.transform;
            t.position = (Vector3)world + up * (Height / 2 - Sink);
            t.rotation = Quaternion.LookRotation(north.normalized, up);
            t.SetParent(_body.bodyTransform, true);
            Debug.Log("[KerbIgni] Развалины звездолёта созданы: высота рельефа " + ground.ToString("0.#")
                + " м, " + Length + " x " + Width + " x " + Height + " м");
        }

        private void Remove()
        {
            Destroy(_ship);
            if (_mesh != null) Destroy(_mesh);
            if (_material != null) Destroy(_material);
            _ship = null;
            Debug.Log("[KerbIgni] Развалины звездолёта убраны");
        }

        private void OnDestroy()
        {
            if (_ship != null) Remove();
        }

        private static Material MakeMaterial()
        {
            // 2026-12-17: KSP/Diffuse есть в игре всегда; Standard - запасной путь.
            Shader shader = Shader.Find("KSP/Diffuse") ?? Shader.Find("Standard");
            Material material = new Material(shader);
            Color rust = new Color(0.22f, 0.15f, 0.12f, 1f);
            material.color = rust;
            return material;
        }

        // Коробка: x - длина вдоль носа (z у объекта), по 4 вершины на грань для плоских нормалей.
        private static Mesh BoxMesh(float lengthZ, float heightY, float widthX)
        {
            Vector3 h = new Vector3(widthX, heightY, lengthZ) * 0.5f;
            Vector3[] corners =
            {
                new Vector3(-h.x, -h.y, -h.z), new Vector3(h.x, -h.y, -h.z), new Vector3(h.x, h.y, -h.z), new Vector3(-h.x, h.y, -h.z),
                new Vector3(-h.x, -h.y, h.z), new Vector3(h.x, -h.y, h.z), new Vector3(h.x, h.y, h.z), new Vector3(-h.x, h.y, h.z),
            };
            // Грани обходом по часовой стрелке снаружи (Unity).
            int[][] faces =
            {
                new[] { 0, 3, 2, 1 }, new[] { 5, 6, 7, 4 }, new[] { 4, 7, 3, 0 },
                new[] { 1, 2, 6, 5 }, new[] { 3, 7, 6, 2 }, new[] { 4, 0, 1, 5 },
            };
            Vector3[] vertices = new Vector3[24];
            Vector2[] uv = new Vector2[24];
            int[] triangles = new int[36];
            for (int f = 0; f < 6; f++)
            {
                for (int k = 0; k < 4; k++) vertices[f * 4 + k] = corners[faces[f][k]];
                uv[f * 4] = new Vector2(0, 0); uv[f * 4 + 1] = new Vector2(0, 1);
                uv[f * 4 + 2] = new Vector2(1, 1); uv[f * 4 + 3] = new Vector2(1, 0);
                int b = f * 4, i = f * 6;
                triangles[i] = b; triangles[i + 1] = b + 1; triangles[i + 2] = b + 2;
                triangles[i + 3] = b; triangles[i + 4] = b + 2; triangles[i + 5] = b + 3;
            }
            Mesh mesh = new Mesh { name = "KerbIgniRuinsShip" };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

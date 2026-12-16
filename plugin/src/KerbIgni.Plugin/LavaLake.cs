using System.Collections.Generic;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Лавовое озеро в кратере вулкана (решено автором 2026-12-16). Океан бывает только у нуля метров, и озеро на
    /// 6 км было просто покрашенной землёй. Шейдер лавы кладётся вторым материалом на куски самого рельефа ниже
    /// уровня озера: берег получается по рельефу, а под лавой остаётся твёрдое дно.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class LavaLake : MonoBehaviour
    {
        private const string BodyName = "Igni";
        // Центр кратера в игровых координатах: подсолнечная точка карты (tools/MapGen/Params.cs).
        private const double Latitude = 0, Longitude = -90;
        // Дно кратера на 6200 м; выше этой отметки карта цвета лаву уже не рисует (LavaLakeLevel - 50), м.
        public const double Level = 6450;
        // Дальше от центра склоны снаружи вулкана тоже ниже уровня, м.
        private const double Radius = 8500;

        private readonly List<Material> _materials = new List<Material>();
        private CelestialBody _body;
        private Material _lake;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            Material sea = _body == null ? null : LavaOcean.Load();
            if (sea == null)
            {
                enabled = false;
                return;
            }
            _lake = new Material(sea);
            _lake.SetFloat("_Lake", 1);
            _lake.SetFloat("_LakeLevel", (float)Level);
            // Та же поверхность, что у земли: сдвиг по глубине, чтобы лава не мерцала с ней.
            _lake.SetFloat("_DepthOffset", -2);
        }

        private void OnDestroy()
        {
            if (_lake != null) Destroy(_lake);
        }

        /// <summary>Точка над чашей озера: расстояние по поверхности от центра кратера меньше радиуса.</summary>
        public static bool Above(CelestialBody body, Vector3d position)
        {
            if (body == null || body.bodyName != BodyName) return false;
            Vector3d out1 = (position - body.position).normalized;
            return Vector3d.Angle(out1, body.GetSurfaceNVector(Latitude, Longitude)) * Mathf.Deg2Rad * body.Radius < Radius;
        }

        /// <summary>Деталь лежит в озере: касается земли в чаше ниже уровня лавы.</summary>
        public static bool Touches(Part part)
        {
            return part.GroundContact && part.vessel.terrainAltitude < Level
                && Above(part.vessel.mainBody, part.vessel.CoMD);
        }

        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            PQS surface = _body.pqsController;
            if (vessel == null || vessel.mainBody != _body || surface == null || surface.quads == null) return;
            // Издалека озеро видно по карте цвета, лишний проход по кускам не нужен.
            Vector3d center = _body.position + _body.GetSurfaceNVector(Latitude, Longitude) * (_body.Radius + Level);
            if ((vessel.CoMD - center).magnitude > 60000) return;
            foreach (PQ quad in surface.quads)
                Cover(quad, center);
        }

        private void Cover(PQ quad, Vector3 center)
        {
            if (quad == null) return;
            MeshRenderer r = quad.meshRenderer;
            if (r != null && r.enabled)
            {
                Bounds bounds = r.bounds;
                if ((bounds.center - center).magnitude < Radius + bounds.extents.magnitude)
                {
                    r.GetSharedMaterials(_materials);
                    if (_materials.Count == 1)
                    {
                        _materials.Add(_lake);
                        r.sharedMaterials = _materials.ToArray();
                    }
                    else if (_materials.Count > 1 && _materials[_materials.Count - 1] != _lake)
                    {
                        // Материал прошлого полёта уничтожен вместе со сценой.
                        _materials[_materials.Count - 1] = _lake;
                        r.sharedMaterials = _materials.ToArray();
                    }
                }
            }
            if (!quad.isSubdivided || quad.subNodes == null) return;
            foreach (PQ node in quad.subNodes)
                Cover(node, center);
        }
    }
}

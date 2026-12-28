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
        public const double BaseLevel = 6450;
        /// <summary>
        /// Уровень сейчас, м: в сезон озеро поднимается (2026-12-23). Дно остаётся на месте, а берег по склону чаши уходит
        /// выше. Что строится надолго (россыпи, места фумарол), берёт BaseLevel: иначе после сезона на берегу была бы пустая полоса.
        /// </summary>
        public static double Level => LevelAt(SeasonNow.Strength);
        /// <summary>Уровень при силе сезона strength.</summary>
        public static double LevelAt(double strength) => BaseLevel + SeasonTuning.LakeRise * strength;
        // Дальше от центра склоны снаружи вулкана тоже ниже уровня, м.
        private const double Radius = 8500;

        private CelestialBody _body;
        // Один на весь запуск: уничтоженный материал остался бы на кусках пустым местом.
        private static Material _lake;
        private readonly HashSet<Renderer> _covered = new HashSet<Renderer>();

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            Material sea = _body == null ? null : LavaOcean.Load();
            if (sea == null)
            {
                enabled = false;
                return;
            }
            if (_lake != null) return;
            _lake = new Material(sea);
            DontDestroyOnLoad(_lake);
            _lake.SetFloat("_Lake", 1);
            _lake.SetFloat("_LakeLevel", (float)BaseLevel);
            // Та же поверхность, что у земли: сдвиг по глубине, чтобы лава не мерцала с ней.
            _lake.SetFloat("_DepthOffset", -2);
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
            // Подъём лавы - тоже урон от извержения: с выключенной опасностью жжёт только обычный берег.
            return part.GroundContact && part.vessel.terrainAltitude < (SeasonNow.Danger ? Level : BaseLevel)
                && Above(part.vessel.mainBody, part.vessel.CoMD);
        }

        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            PQS surface = _body.pqsController;
            if (vessel == null || vessel.mainBody != _body)
            {
                // Куски из пула уходят другим телам вместе с лавой: см. SurfaceLayer.Remove.
                SurfaceLayer.Remove(_covered, _lake);
                return;
            }
            if (surface == null || surface.quads == null) return;
            // Издалека озеро видно по карте цвета, лишний проход по кускам не нужен.
            Vector3d center = _body.position + _body.GetSurfaceNVector(Latitude, Longitude) * (_body.Radius + Level);
            if ((vessel.CoMD - center).magnitude > 60000) return;
            _lake.SetFloat("_LakeLevel", (float)Level);
            foreach (PQ quad in surface.quads)
                Cover(quad, center);
        }

        private void OnDestroy()
        {
            SurfaceLayer.Remove(_covered, _lake);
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
                    SurfaceLayer.Add(r, _lake, _covered);
                }
            }
            if (!quad.isSubdivided || quad.subNodes == null) return;
            foreach (PQ node in quad.subNodes)
                Cover(node, center);
        }
    }
}

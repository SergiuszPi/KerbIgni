using System.Collections.Generic;
using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Кладёт на куски рельефа Игни слой цвета дневной земли (шейдер SurfaceLayer, 2026-12-16): чёткие пятна серы и
    /// жилы с любой высоты. Где слой виден, решает сам шейдер по месту: куски берутся из пула и переезжают.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Flight, false)]
    public class SurfaceLayer : MonoBehaviour
    {
        private static readonly List<Material> Materials = new List<Material>();
        // Живёт до выхода из игры: уничтоженный материал остался бы на кусках пустым местом.
        private static Material _layer;
        private CelestialBody _body;

        private void Start()
        {
            _body = FlightGlobals.Bodies.Find(b => b.bodyName == "Igni");
            if (_layer == null && _body != null)
            {
                // Карта та же, что у лавы: второй копии в видеопамяти не нужно.
                Material sea = LavaOcean.Load();
                Shader shader = sea == null ? null : LavaAssets.Shader("KerbIgni/SurfaceLayer");
                if (shader != null)
                {
                    _layer = new Material(shader);
                    _layer.SetTexture("_ColorMap", sea.GetTexture("_ColorMap"));
                    DontDestroyOnLoad(_layer);
                    Debug.Log("[KerbIgni] Слой земли загружен");
                }
            }
            if (_layer == null) enabled = false;
            else Tune(1, 1, 1, 1);
        }

        /// <summary>Множители панели цвета поверхности; все единицы - вид мода.</summary>
        public static void Tune(float basalt, float sulfur, float saturation, float gain)
        {
            Shader.SetGlobalFloat("_IgniBasalt", basalt);
            Shader.SetGlobalFloat("_IgniSulfur", sulfur);
            Shader.SetGlobalFloat("_IgniSaturation", saturation);
            Shader.SetGlobalFloat("_IgniGain", gain);
        }

        private void LateUpdate()
        {
            Vessel vessel = FlightGlobals.ActiveVessel;
            PQS surface = _body.pqsController;
            // Пепел после чёрной стены рисует тот же слой (2026-12-24): на кораблях и постройках его так не бывает.
            Shader.SetGlobalFloat("_IgniAsh", WallNow.Ash);
            Shader.SetGlobalFloat("_IgniAshFront", WallNow.AshFront);
            if (vessel == null || vessel.mainBody != _body || surface == null || surface.quads == null) return;
            foreach (PQ quad in surface.quads)
                Cover(quad);
        }

        private static void Cover(PQ quad)
        {
            if (quad == null) return;
            if (quad.meshRenderer != null) Add(quad.meshRenderer, _layer);
            if (!quad.isSubdivided || quad.subNodes == null) return;
            foreach (PQ node in quad.subNodes)
                Cover(node);
        }

        /// <summary>Ещё один материал поверх куска, если его там нет; пустые места убираются.</summary>
        internal static void Add(Renderer renderer, Material material)
        {
            renderer.GetSharedMaterials(Materials);
            if (Materials.Contains(material)) return;
            Materials.RemoveAll(m => m == null);
            Materials.Add(material);
            renderer.sharedMaterials = Materials.ToArray();
        }
    }
}

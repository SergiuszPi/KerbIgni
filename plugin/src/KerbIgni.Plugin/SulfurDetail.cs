using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Рваные края пятен серы (2026-12-16). Карта цвета даёт точку на 276 м, и жёлтые пятна в несколько точек на
    /// чёрном базальте выглядели размытой текстурой низкого разрешения. Карта вдвое подробнее заняла бы вчетверо
    /// больше памяти, поэтому край дорисовывается шумом по вершинам рельефа: переход рябит мелкими языками и пятнами.
    /// Резкий порог убран 2026-12-16: вместе с ним пропадал мягкий налёт вокруг пятен. Вершины на самом подробном уровне стоят примерно через 80 м, мельче деталь не выйдет.
    /// </summary>
    public class SulfurDetail : PQSMod
    {
        // Мод стоит после карты цвета (order 60) и до шума цвета (63 в Config/Igni.cfg).
        public const int Order = 61;

        // Средние цвета карты (SurfaceColor в tools/MapGen/Program.cs): по ним видно, сколько в точке серы.
        private static readonly Color Basalt = new Color(34 / 255f, 28 / 255f, 24 / 255f);
        private static readonly Color Sulfur = new Color(198 / 255f, 172 / 255f, 66 / 255f);

        private Simplex _noise;

        public override void OnSetup()
        {
            requirements = PQS.ModiferRequirements.MeshColorChannel;
            // Самые крупные изгибы края около 300 м, дальше вдвое мельче.
            _noise = new Simplex(20261216, 3, 0.6, sphere.radius / 300);
        }

        public override void OnVertexBuild(PQS.VertexBuildData data)
        {
            Color c = data.vertColor;
            float red = Mathf.Max(c.r, 0.001f);
            // Только переход базальт - сера: выбросы и бурые пятна краснее, ночная сторона синее.
            float hue = Mathf.Clamp01((c.g / red - 0.64f) / 0.08f) * Mathf.Clamp01((0.68f - c.b / red) / 0.1f);
            float amount = Mathf.Clamp01((c.r - Basalt.r) / (Sulfur.r - Basalt.r));
            if (hue <= 0 || amount <= 0) return;

            // Где пятна нет, шум его не создаёт: у чистого базальта размах сходит к нулю, в середине пятна тоже.
            float noise = (float)_noise.noise(data.directionFromCenter) * 0.5f * Mathf.Clamp01(amount / 0.2f)
                * Mathf.Clamp01((1 - amount) * 2);
            float level = Mathf.Clamp01(amount + noise);
            // На грубых уровнях вершины редки, и шум превратился бы в мерцающую рябь.
            float fine = data.buildQuad == null
                ? 1
                : Mathf.Clamp01((data.buildQuad.subdivision - (sphere.maxLevel - 4)) / 3f);

            Color moved = c + (Sulfur - Basalt) * ((level - amount) * hue * fine);
            moved.a = c.a;
            data.vertColor = moved;
        }
    }

    /// <summary>Добавляет <see cref="SulfurDetail"/> рельефу Игни один раз за запуск: сфера живёт между сценами.</summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class SulfurDetailInstaller : MonoBehaviour
    {
        private void Start()
        {
            CelestialBody body = FlightGlobals.Bodies?.Find(b => b.bodyName == "Igni");
            PQS surface = body == null ? null : body.pqsController;
            if (surface == null)
            {
                Debug.LogWarning("[KerbIgni] Игни без рельефа: края серы не дорисованы");
                return;
            }
            var go = new GameObject("KerbIgniSulfurDetail");
            go.transform.SetParent(surface.transform, false);
            SulfurDetail mod = go.AddComponent<SulfurDetail>();
            mod.sphere = surface;
            mod.order = SulfurDetail.Order;
            mod.modEnabled = true;
            Debug.Log("[KerbIgni] Края серы: мод рельефа добавлен");
        }
    }
}

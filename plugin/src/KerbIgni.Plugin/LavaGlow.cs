using UnityEngine;

namespace KerbIgni
{
    /// <summary>
    /// Свечение лавы на виде с орбиты и на карте (2026-12-16): дальнюю сферу рисует шейдер игры, и на теневой
    /// стороне озёра пропадали. Поверх неё кладётся такая же сфера, которая только прибавляет свет. Дальние сферы
    /// живут весь запуск, поэтому всё делается один раз из главного меню. С 2026-12-23 в сезон извержений лава светит ярче,
    /// а кратер вулкана разгорается и на солнце.
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class LavaGlow : MonoBehaviour
    {
        private const string BodyName = "Igni";

        private void Start()
        {
            CelestialBody body = FlightGlobals.Bodies.Find(b => b.bodyName == BodyName);
            if (body == null || body.scaledBody == null) return;
            var mesh = body.scaledBody.GetComponent<MeshFilter>();
            var surface = body.scaledBody.GetComponent<MeshRenderer>();
            Shader shader = LavaAssets.Shader("KerbIgni/ScaledGlow");
            Texture2D mask = shader == null ? null : Mask();
            if (mesh == null || surface == null || mask == null) return;

            var material = new Material(shader);
            material.SetTexture("_GlowMask", mask);

            var glow = new GameObject("KerbIgniGlow") { layer = body.scaledBody.layer };
            glow.transform.SetParent(body.scaledBody.transform, false);
            glow.AddComponent<MeshFilter>().sharedMesh = mesh.sharedMesh;
            var renderer = glow.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            body.scaledBody.AddComponent<GlowFollower>().Set(surface, renderer);
            Debug.Log("[KerbIgni] Свечение вида с орбиты включено");
        }

        // Маска свечения лежит в альфе карты нормалей (tools/MapGen). Берётся вдвое меньше и в один канал:
        // 1 МБ видеопамяти вместо 43.
        private static Texture2D Mask()
        {
            Texture2D source = LavaAssets.Image("Igni_normal.png");
            if (source == null) return null;
            int w = source.width / 2, h = source.height / 2;
            Color32[] full = source.GetPixels32();
            var small = new byte[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = 2 * y * source.width + 2 * x;
                small[y * w + x] = (byte)((full[i].a + full[i + 1].a + full[i + source.width].a + full[i + source.width + 1].a) / 4);
            }
            Destroy(source);
            var mask = new Texture2D(w, h, TextureFormat.Alpha8, false) { wrapMode = TextureWrapMode.Repeat };
            mask.LoadRawTextureData(small);
            mask.Apply(false, true);
            DontDestroyOnLoad(mask);
            return mask;
        }
    }

    /// <summary>Свечение видно тогда же, когда и сама дальняя сфера: вблизи игра прячет её за рельефом.</summary>
    public class GlowFollower : MonoBehaviour
    {
        private Renderer _surface, _glow;

        public void Set(Renderer surface, Renderer glow)
        {
            _surface = surface;
            _glow = glow;
        }

        private void LateUpdate()
        {
            if (_glow == null || _surface == null) return;
            _glow.enabled = _surface.enabled;
            if (!_glow.enabled) return;
            Material m = _surface.sharedMaterial;
            _glow.sharedMaterial.SetFloat("_Season", Plume.Strength());
            _glow.sharedMaterial.SetFloat("_Fade", m != null && m.HasProperty("_Opacity") ? m.GetFloat("_Opacity") : 1);
        }
    }
}

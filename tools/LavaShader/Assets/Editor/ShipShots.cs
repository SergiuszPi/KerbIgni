using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Картинки звездолёта: Unity.exe -batchmode -quit -projectPath tools/LavaShader -executeMethod ShipShots.Run,
/// картинки ship_*.png в out/.
/// </summary>
public static class ShipShots
{
    private static readonly Color Haze = new Color(0.66f, 0.50f, 0.23f);

    public static void Run()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/Ship.shader");
        Shader skyShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/ShipSky.shader");
        if (shader == null || !shader.isSupported || ShaderUtil.ShaderHasError(shader)) throw new Exception("Шейдер Ship не собрался");

        // Та же облегчённая модель, что и в игре.
        ShipModel.Lite = true;
        ShipModel model = ShipModel.Build();
        Debug.Log("[KerbIgni] Корабль: треугольников " + model.TriangleCount);
        var material = new Material(shader);
        MeshRenderer ship = Add("ship", model.ToMesh(), material);

        var halo = new Mesh { indexFormat = IndexFormat.UInt32 };
        halo.SetVertices(model.HaloVertices);
        halo.SetColors(model.HaloColors);
        halo.uv = new Vector2[model.HaloVertices.Count];
        halo.SetTriangles(model.HaloTriangles, 0);
        halo.RecalculateBounds();
        var haloMaterial = new Material(Shader.Find("Legacy Shaders/Particles/Additive")) { mainTexture = Texture2D.whiteTexture };
        Add("halo", halo, haloMaterial).shadowCastingMode = ShadowCastingMode.Off;

        // Земля тем же шейдером: пепел (вид 4).
        var ground = new Mesh
        {
            vertices = new[] { new Vector3(-3000, -ShipModel.Lift, -3000), new Vector3(-3000, -ShipModel.Lift, 3000), new Vector3(3000, -ShipModel.Lift, 3000), new Vector3(3000, -ShipModel.Lift, -3000) },
            normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up },
            uv = new Vector2[4],
            tangents = new[] { new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1), new Vector4(1, 0, 0, -1) },
            triangles = new[] { 0, 1, 2, 0, 2, 3 },
        };
        var sand = new Color(4 / 16f, 0, 0, 1);
        ground.colors = new[] { sand, sand, sand, sand };
        Add("ground", ground, material);

        var sun = new GameObject("sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.88f, 0.66f);
        sun.intensity = 1.9f;
        sun.shadows = LightShadows.Soft;
        sun.shadowBias = 0.03f;
        sun.shadowNormalBias = 0.2f;
        var fill = new GameObject("fill").AddComponent<Light>();
        fill.type = LightType.Directional;
        fill.color = new Color(0.45f, 0.52f, 0.75f);
        fill.intensity = 0.35f;
        fill.transform.rotation = Quaternion.Euler(20, 140, 0);

        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.shadowDistance = 420;
        QualitySettings.shadowCascades = 4;
        QualitySettings.pixelLightCount = 4;

        var sky = new Material(skyShader);
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.46f, 0.37f, 0.24f);
        RenderSettings.ambientEquatorColor = new Color(0.34f, 0.27f, 0.17f);
        RenderSettings.ambientGroundColor = new Color(0.13f, 0.10f, 0.08f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0012f;
        RenderSettings.fogColor = Haze;
        // Отражения для металла: маленький куб с тем же небом.
        var cube = new Cubemap(32, TextureFormat.RGBA32, true);
        for (int f = 0; f < 6; f++)
        {
            var face = (CubemapFace)f;
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float up = face == CubemapFace.PositiveY ? 1 : face == CubemapFace.NegativeY ? -1 : 1 - (y + 0.5f) / 16;
                    Color c = up > 0 ? Color.Lerp(Haze, new Color(0.30f, 0.24f, 0.18f), up) : Color.Lerp(Haze * 0.6f, new Color(0.08f, 0.06f, 0.05f), -up * 2);
                    cube.SetPixel(face, x, y, c);
                }
        }
        cube.Apply();
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflection = cube;

        var camera = new GameObject("camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.Skybox;
        camera.allowHDR = false;
        camera.renderingPath = RenderingPath.Forward;

        string repo = Environment.GetEnvironmentVariable("KERBIGNI_REPO") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        string dir = Path.Combine(repo, "tools/LavaShader/out");
        Directory.CreateDirectory(dir);

        var low = Quaternion.Euler(24, -62, 0);
        var back = Quaternion.Euler(30, 38, 0);
        Shot(camera, sun, low, dir, "hero", new Vector3(118, 30, 138), new Vector3(0, 2, -10), 40);
        Shot(camera, sun, back, dir, "back", new Vector3(-34, 48, -168), new Vector3(-6, 0, -86), 40);
        Shot(camera, sun, back, dir, "close", new Vector3(-44, 16, -120), new Vector3(-6, 3, -84), 32);
        Shot(camera, sun, low, dir, "side", new Vector3(165, 26, -5), new Vector3(0, 2, -15), 45);
        // Форма для столкновений поверх земли, без самой модели: проверить, что она совпадает с видом.
        ship.GetComponent<MeshFilter>().sharedMesh = ShipModel.CollisionMesh(model);
        ship.sharedMaterial = new Material(Shader.Find("Standard")) { color = new Color(0.3f, 0.7f, 0.4f) };
        Shot(camera, sun, low, dir, "collider", new Vector3(118, 60, -150), new Vector3(0, 0, -20), 40);
    }

    private static MeshRenderer Add(string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        return renderer;
    }

    private static void Shot(Camera camera, Light sun, Quaternion light, string dir, string name, Vector3 from, Vector3 to, float fov)
    {
        sun.transform.rotation = light;
        camera.transform.position = from;
        camera.transform.rotation = Quaternion.LookRotation(to - from);
        camera.fieldOfView = fov;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 6000;
        const int w = 1920, h = 1080;
        var target = new RenderTexture(w, h, 24) { antiAliasing = 8 };
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(w, h, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        File.WriteAllBytes(Path.Combine(dir, "ship_" + name + ".png"), image.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
    }
}

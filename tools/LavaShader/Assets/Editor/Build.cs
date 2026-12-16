using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Запуск без окон из корня репозитория:
/// Unity.exe -batchmode -quit -projectPath tools/LavaShader -executeMethod Build.Bundle   - собрать набор для игры
/// Unity.exe -batchmode -quit -projectPath tools/LavaShader -executeMethod Build.Preview  - картинки в out/
/// Картинкам нужна видеокарта, поэтому без -nographics.
/// </summary>
public static class Build
{
    private const string ShaderPath = "Assets/KerbIgni/LavaSurface.shader";
    private const string BundleName = "igni_shaders.bundle";
    private const float Radius = 180000f;

    // Копия проекта вне репозитория нужна, когда сам проект открыт в редакторе: тогда путь задаётся переменной.
    private static string Repo => Environment.GetEnvironmentVariable("KERBIGNI_REPO")
        ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

    public static void Bundle()
    {
        string temp = Path.Combine(Repo, "tools/LavaShader/out/bundle");
        Directory.CreateDirectory(temp);
        var build = new AssetBundleBuild
        {
            assetBundleName = BundleName,
            assetNames = new[] { ShaderPath, "Assets/KerbIgni/ScaledGlow.shader", "Assets/KerbIgni/SurfaceLayer.shader" }
        };
        var result = BuildPipeline.BuildAssetBundles(temp, new[] { build },
            BuildAssetBundleOptions.ForceRebuildAssetBundle, BuildTarget.StandaloneWindows64);
        if (result == null) throw new Exception("Набор не собрался");
        string target = Path.Combine(Repo, "mod/KerbIgni/PluginData", BundleName);
        File.Copy(Path.Combine(temp, BundleName), target, true);
        Debug.Log("[KerbIgni] Набор: " + target);
    }

    public static void Preview()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null || !shader.isSupported) throw new Exception("Шейдер не собрался");

        var map = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        map.LoadImage(File.ReadAllBytes(Path.Combine(Repo, "mod/KerbIgni/PluginData/Igni_scaled_color.png")));
        var material = new Material(shader);
        material.SetTexture("_ColorMap", map);
        material.SetTexture("_LandMask", LandMask());

        // Точка съёмки - море в игровых широте -1,7 и долготе -41; в мире она наверху сферы, в начале координат.
        Vector3 up = Dir(-1.7, -41);
        Vector3 east = Vector3.Cross(Vector3.up, up).normalized;
        Vector3 north = Vector3.Cross(up, east);
        Matrix4x4 frame = Matrix4x4.identity;
        frame.SetColumn(0, east);
        frame.SetColumn(1, up);
        frame.SetColumn(2, north);
        Shader.SetGlobalMatrix("_IgniFrame", frame);
        Shader.SetGlobalVector("_IgniCenter", new Vector4(0, -Radius, 0, 0));
        Shader.SetGlobalFloat("_IgniRadius", Radius);
        Shader.SetGlobalFloat("_IgniBubbles", 1);
        Shader.SetGlobalFloat("_IgniBubbleSize", 1);
        Shader.SetGlobalFloat("_IgniBubbleRate", 1);

        var sphere = new GameObject("sea");
        sphere.AddComponent<MeshFilter>().sharedMesh = Cap(420, 720, 100);
        sphere.AddComponent<MeshRenderer>().sharedMaterial = material;

        var sun = new GameObject("sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.95f, 0.85f);
        sun.intensity = 1f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = Color.black;

        var camera = new GameObject("camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.02f, 0.02f, 0.03f);
        camera.fieldOfView = 60;
        camera.allowHDR = false;

        string outDir = Path.Combine(Repo, "tools/LavaShader/out");
        Directory.CreateDirectory(outDir);
        sun.transform.rotation = Quaternion.Euler(55, 30, 0);
        Shot(camera, outDir, "boil", 14, 35);
        Shot(camera, outDir, "30m", 30, 18);
        Shot(camera, outDir, "1km", 1000, 40);
        Shot(camera, outDir, "10km", 10000, 90);
        Shot(camera, outDir, "50km", 50000, 90);
        Shot(camera, outDir, "200km", 200000, 90);
        sun.transform.rotation = Quaternion.Euler(-60, 30, 0);
        Shot(camera, outDir, "night_1km", 1000, 40);
        Shot(camera, outDir, "night_50km", 50000, 90);
        Shot(camera, outDir, "night_200km", 200000, 90);
    }

    // Слой земли в отложенном проходе поверх чёрной сферы: так же, как в игре поверх стокового материала. Точка
    // съёмки - игровые широта 25 и долгота -89,75. Отдельный запуск: -executeMethod Build.Ground.
    public static void Ground()
    {
        var map = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        map.LoadImage(File.ReadAllBytes(Path.Combine(Repo, "mod/KerbIgni/PluginData/Igni_scaled_color.png")));
        var layer = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/SurfaceLayer.shader"));
        layer.SetTexture("_ColorMap", map);
        var land = new Material(Shader.Find("Standard")) { color = Color.black };
        land.SetFloat("_Glossiness", 0);

        Vector3 up = Dir(25, -89.75);
        Vector3 east = Vector3.Cross(Vector3.up, up).normalized;
        Matrix4x4 frame = Matrix4x4.identity;
        frame.SetColumn(0, east);
        frame.SetColumn(1, up);
        frame.SetColumn(2, Vector3.Cross(up, east));
        Shader.SetGlobalMatrix("_IgniFrame", frame);
        Shader.SetGlobalVector("_IgniCenter", new Vector4(0, -Radius, 0, 0));
        Shader.SetGlobalFloat("_IgniRadius", Radius);
        foreach (string name in new[] { "_IgniBasalt", "_IgniSulfur", "_IgniSaturation", "_IgniGain" })
            Shader.SetGlobalFloat(name, 1);

        var sphere = new GameObject("land");
        sphere.AddComponent<MeshFilter>().sharedMesh = Cap(420, 720, 100);
        sphere.AddComponent<MeshRenderer>().sharedMaterials = new[] { land, layer };

        var sun = new GameObject("sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.transform.rotation = Quaternion.Euler(70, 30, 0);
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.3f, 0.3f, 0.3f);

        var camera = new GameObject("camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;
        camera.fieldOfView = 60;
        camera.allowHDR = false;
        camera.renderingPath = RenderingPath.DeferredShading;

        string outDir = Path.Combine(Repo, "tools/LavaShader/out");
        Directory.CreateDirectory(outDir);
        Shot(camera, outDir, "ground_2km", 2000, 90);
        Shot(camera, outDir, "ground_50km", 50000, 90);
    }

    // Суша - всё выше уровня океана на карте высот (код 28,5 из 255, Params.cs).
    private static Texture2D LandMask()
    {
        var height = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        height.LoadImage(File.ReadAllBytes(Path.Combine(Repo, "mod/KerbIgni/PluginData/Igni_height.png")));
        Color32[] pixels = height.GetPixels32();
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = pixels[i].r > 28 ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
        height.SetPixels32(pixels);
        height.Apply();
        return height;
    }

    private static Vector3 Dir(double lat, double lon)
    {
        double a = lat * Math.PI / 180, o = lon * Math.PI / 180;
        return new Vector3((float)(Math.Cos(a) * Math.Cos(o)), (float)Math.Sin(a), (float)(Math.Cos(a) * Math.Sin(o)));
    }

    // Шапка сферы: кольца сгущаются к точке съёмки, чтобы под камерой треугольники были мелкими.
    private static Mesh Cap(int rings, int segments, float degrees)
    {
        var vertices = new Vector3[(rings + 1) * (segments + 1)];
        var normals = new Vector3[vertices.Length];
        for (int r = 0; r <= rings; r++)
        {
            float angle = degrees * Mathf.Deg2Rad * Mathf.Pow(r / (float)rings, 3);
            float s = Mathf.Sin(angle), c = Mathf.Cos(angle);
            for (int k = 0; k <= segments; k++)
            {
                float turn = k * Mathf.PI * 2 / segments;
                int i = r * (segments + 1) + k;
                normals[i] = new Vector3(s * Mathf.Cos(turn), c, s * Mathf.Sin(turn));
                float half = Mathf.Sin(angle / 2);
                // c - 1 через синус половины угла: иначе у вершины высота теряется в округлении.
                vertices[i] = new Vector3(Radius * normals[i].x, -2 * Radius * half * half, Radius * normals[i].z);
            }
        }
        var triangles = new int[rings * segments * 6];
        int t = 0;
        for (int r = 0; r < rings; r++)
        for (int k = 0; k < segments; k++)
        {
            int a = r * (segments + 1) + k, b = a + segments + 1;
            triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b;
            triangles[t++] = a + 1; triangles[t++] = b + 1; triangles[t++] = b;
        }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, vertices = vertices, normals = normals, triangles = triangles };
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void Shot(Camera camera, string dir, string name, float altitude, float pitch)
    {
        camera.transform.position = new Vector3(0, altitude, 0);
        camera.transform.rotation = Quaternion.Euler(pitch, 0, 0);
        camera.nearClipPlane = Mathf.Max(1, altitude * 0.1f);
        camera.farClipPlane = 600000;

        var target = new RenderTexture(1280, 720, 24) { antiAliasing = 4 };
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), image.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
    }
}

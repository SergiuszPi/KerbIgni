using System;
using System.Collections.Generic;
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
    // Шум столба извержения: файл строится заново при каждой сборке набора, в git не идёт.
    private const string NoisePath = "Assets/Generated/PlumeNoise.asset";
    private const float Radius = 180000f;

    // Копия проекта вне репозитория нужна, когда сам проект открыт в редакторе: тогда путь задаётся переменной.
    private static string Repo => Environment.GetEnvironmentVariable("KERBIGNI_REPO")
        ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

    public static void Bundle()
    {
        Directory.CreateDirectory(Path.Combine(Application.dataPath, "Generated"));
        AssetDatabase.CreateAsset(KerbIgni.PlumeNoise.Build(), NoisePath);
        AssetDatabase.SaveAssets();
        string temp = Path.Combine(Repo, "tools/LavaShader/out/bundle");
        Directory.CreateDirectory(temp);
        var build = new AssetBundleBuild
        {
            assetBundleName = BundleName,
            assetNames = new[] { ShaderPath, "Assets/KerbIgni/ScaledGlow.shader", "Assets/KerbIgni/SurfaceLayer.shader", "Assets/KerbIgni/Scatter.shader", "Assets/KerbIgni/Plume.shader", "Assets/KerbIgni/Wall.shader", NoisePath }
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

        // Точка съёмки - море с открытым озером в игровых широте -14,8 и долготе -70,7; в мире она наверху сферы, в начале
        // координат.
        Vector3 up = Dir(-14.8, -70.7);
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


    // Россыпи: тот же шейдер и те же сетки, что в игре (ScatterMeshes копируется в Assets/Generated скриптом перед
    // запуском). Расстановка здесь простая, по сетке: цель - глянуть на формы, цвет и свет. Запуск: -executeMethod
    // Build.Scatter, картинки scatter_*.png в out/.
    public static void Scatter()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/Scatter.shader");
        if (shader == null || !shader.isSupported) throw new Exception("Шейдер Scatter не собрался");
        var material = new Material(shader);

        var ground = new GameObject("ground");
        ground.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var groundMaterial = new Material(Shader.Find("Standard")) { color = new Color(0.16f, 0.13f, 0.10f) };
        groundMaterial.SetFloat("_Glossiness", 0);
        ground.AddComponent<MeshRenderer>().sharedMaterial = groundMaterial;
        ground.transform.rotation = Quaternion.Euler(90, 0, 0);
        ground.transform.localScale = new Vector3(8000, 8000, 1);

        var sun = new GameObject("sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.95f, 0.85f);
        sun.shadows = LightShadows.Soft;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.18f, 0.17f, 0.16f);

        var camera = new GameObject("camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.05f, 0.05f, 0.06f);
        camera.fieldOfView = 60;
        camera.allowHDR = false;

        // Россыпь примерно той плотности, что в игре: слева чёрная равнина с камнями и плитами, справа серные пятна с
        // кустами и шпилями, вдали крупные плиты и шпили.
        var kinds = new[]
        {
            // Витрина для снимка вплотную: валуны, плита и камень на известных местах.
            new Group(KerbIgni.ScatterMeshes.Boulder(0), 1.3f, 1.3f, 1, 0, -2f, -2f, 6, 6, true),
            new Group(KerbIgni.ScatterMeshes.Boulder(1), 1.2f, 1.2f, 1, 0, 0.2f, 0.2f, 6.5f, 6.5f, true),
            new Group(KerbIgni.ScatterMeshes.Slab(0), 1.4f, 1.4f, 1, 0, 2.2f, 2.2f, 6, 6, true),
            new Group(KerbIgni.ScatterMeshes.Rock(1), 0.5f, 0.5f, 1, 0, 1.0f, 1.0f, 4.2f, 4.2f, true),
            // Ближняя россыпь, 60 x 45 м: площадь 2700 м2 по плотностям игры (с поправкой на сторону).
            new Group(KerbIgni.ScatterMeshes.Rock(0), 0.15f, 0.7f, 28, 20, -30, 30, 3, 45, true),
            new Group(KerbIgni.ScatterMeshes.Rock(1), 0.15f, 0.7f, 28, 20, -30, 30, 3, 45, true),
            new Group(KerbIgni.ScatterMeshes.Boulder(0), 1f, 3f, 3, 15, -30, 30, 6, 45, true),
            new Group(KerbIgni.ScatterMeshes.Boulder(1), 1f, 3f, 3, 15, -30, 30, 6, 45, true),
            new Group(KerbIgni.ScatterMeshes.Slab(0), 0.8f, 2.6f, 5, 12, -30, 20, 3, 60, true),
            new Group(KerbIgni.ScatterMeshes.Slab(1), 0.8f, 2.6f, 5, 12, -30, 20, 3, 60, true),
            new Group(KerbIgni.ScatterMeshes.Gravel(0, false), 0.9f, 2.2f, 40, 20, -30, 30, 2, 45, true),
            new Group(KerbIgni.ScatterMeshes.Gravel(1, false), 0.9f, 2.2f, 40, 20, -30, 30, 2, 45, true),
            new Group(KerbIgni.ScatterMeshes.Gravel(0, true), 0.5f, 1.1f, 270, 20, -30, 30, 2, 40, true),
            new Group(KerbIgni.ScatterMeshes.Gravel(1, true), 0.5f, 1.1f, 270, 20, -30, 30, 2, 40, true),
            new Group(KerbIgni.ScatterMeshes.Cluster(0), 0.5f, 1.8f, 10, 14, 0, 30, 3, 60, false),
            new Group(KerbIgni.ScatterMeshes.Cluster(1), 0.5f, 1.8f, 10, 14, 0, 30, 3, 60, false),
            new Group(KerbIgni.ScatterMeshes.Spire(0), 1f, 3.3f, 3, 8, 4, 30, 14, 70, false),
            new Group(KerbIgni.ScatterMeshes.Spire(1), 1f, 3.3f, 3, 8, 4, 30, 14, 70, false),
            // Дальний план по настоящей плотности: тот же ярус, что в игре, до 1,5 км.
            new Group(KerbIgni.ScatterMeshes.Gravel(0, false), 5f, 11f, 880, 12, -1500, 1500, 30, 1500, true),
            new Group(KerbIgni.ScatterMeshes.Gravel(1, false), 5f, 11f, 880, 12, -1500, 1500, 30, 1500, true),
            new Group(KerbIgni.ScatterMeshes.Slab(1), 4f, 12f, 350, 10, -1500, 1500, 30, 1500, true),
            new Group(KerbIgni.ScatterMeshes.Spire(0), 1f, 3.3f, 110, 8, 0, 1500, 70, 1500, false),
            new Group(KerbIgni.ScatterMeshes.Spire(1), 1f, 3.3f, 110, 8, 0, 1500, 70, 1500, false),
        };
        var buffers = new List<ComputeBuffer>();
        var draws = new List<Action>();
        var random = new System.Random(11);
        for (int k = 0; k < kinds.Length; k++)
        {
            var objects = new List<Matrix4x4>();
            var inverse = new List<Matrix4x4>();
            Group g = kinds[k];
            for (int i = 0; i < g.Count; i++)
            {
                float r = (float)random.NextDouble();
                float s = Mathf.Lerp(g.Min, g.Max, r * r);
                var position = new Vector3(Mathf.Lerp(g.X0, g.X1, (float)random.NextDouble()), 0,
                    Mathf.Lerp(g.Z0, g.Z1, (float)random.NextDouble()));
                var tilt = Quaternion.Euler(((float)random.NextDouble() - 0.5f) * 2 * g.Tilt, (float)random.NextDouble() * 360,
                    ((float)random.NextDouble() - 0.5f) * 2 * g.Tilt);
                float d = (float)random.NextDouble();
                Vector3 scale = g.Flat ? new Vector3(s, s * (0.5f + 0.9f * d), s) : Vector3.one * s;
                Matrix4x4 m = Matrix4x4.TRS(position, tilt, scale);
                objects.Add(m);
                inverse.Add(m.inverse);
            }
            var a = new ComputeBuffer(objects.Count, 64);
            var b = new ComputeBuffer(objects.Count, 64);
            a.SetData(objects);
            b.SetData(inverse);
            buffers.Add(a);
            buffers.Add(b);
            var block = new MaterialPropertyBlock();
            block.SetBuffer("_Objects", a);
            block.SetBuffer("_ObjectsInv", b);
            block.SetMatrix("_Chunk", Matrix4x4.identity);
            block.SetMatrix("_ChunkInv", Matrix4x4.identity);
            Mesh mesh = g.Mesh;
            int count = objects.Count;
            draws.Add(() => Graphics.DrawMeshInstancedProcedural(mesh, 0, material, new Bounds(Vector3.zero, Vector3.one * 500), count,
                block, ShadowCastingMode.On, true));
        }

        string outDir = Path.Combine(Repo, "tools/LavaShader/out");
        Directory.CreateDirectory(outDir);
        foreach (RenderingPath path in new[] { RenderingPath.Forward, RenderingPath.DeferredShading })
        {
            camera.renderingPath = path;
            string tag = path == RenderingPath.Forward ? "forward" : "deferred";
            sun.transform.rotation = Quaternion.Euler(35, 30, 0);
            ScatterShot(camera, outDir, "scatter_" + tag + "_day", draws, new Vector3(-3, 2.2f, 0), new Vector3(5, 1.2f, 24));
            ScatterShot(camera, outDir, "scatter_" + tag + "_close", draws, new Vector3(8, 1.4f, 4), new Vector3(14, 0.9f, 14));
            ScatterShot(camera, outDir, "scatter_" + tag + "_far", draws, new Vector3(-3, 2.2f, 0), new Vector3(5, 1.6f, 300));
            ScatterShot(camera, outDir, "scatter_" + tag + "_far10m", draws, new Vector3(-3, 10f, 0), new Vector3(5, 3f, 300));
            ScatterShot(camera, outDir, "scatter_" + tag + "_rock", draws, new Vector3(0.2f, 1.1f, 1.8f), new Vector3(0.2f, 0.3f, 6));
            sun.transform.rotation = Quaternion.Euler(8, 30, 0);
            ScatterShot(camera, outDir, "scatter_" + tag + "_dusk", draws, new Vector3(-3, 2.2f, 0), new Vector3(5, 1.2f, 24));
        }
        foreach (ComputeBuffer buffer in buffers) buffer.Release();
    }

    private sealed class Group
    {
        public readonly Mesh Mesh;
        public readonly float Min, Max, Tilt, X0, X1, Z0, Z1;
        public readonly int Count;
        public readonly bool Flat;
        public Group(Mesh mesh, float min, float max, int count, float tilt, float x0, float x1, float z0, float z1, bool flat)
        {
            Mesh = mesh; Min = min; Max = max; Count = count; Tilt = tilt; X0 = x0; X1 = x1; Z0 = z0; Z1 = z1; Flat = flat;
        }
    }

    private static void ScatterShot(Camera camera, string dir, string name, List<Action> draws, Vector3 from, Vector3 to)
    {
        camera.transform.position = from;
        camera.transform.rotation = Quaternion.LookRotation(to - from);
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 4000;
        foreach (Action draw in draws) draw();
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

    // Слой земли в отложенном проходе поверх чёрной сферы: так же, как в игре поверх стокового материала. Точка
    // съёмки - край серного пятна, игровые широта 28,96 и долгота -84,59. Отдельный запуск: -executeMethod Build.Ground.
    public static void Ground()
    {
        var map = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        map.LoadImage(File.ReadAllBytes(Path.Combine(Repo, "mod/KerbIgni/PluginData/Igni_scaled_color.png")));
        var layer = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/SurfaceLayer.shader"));
        layer.SetTexture("_ColorMap", map);
        var land = new Material(Shader.Find("Standard")) { color = Color.black };
        land.SetFloat("_Glossiness", 0);

        Vector3 up = Dir(28.96, -84.59);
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
        // Пепел после чёрной стены: лёг весь и лёг наполовину (край в 78,5 км от вулкана, под камерой).
        Shader.SetGlobalFloat("_IgniAsh", 1);
        Shader.SetGlobalFloat("_IgniAshFront", 100000);
        Shot(camera, outDir, "ground_ash_2km", 2000, 90);
        Shot(camera, outDir, "ground_ash_50km", 50000, 90);
        Shader.SetGlobalFloat("_IgniAshFront", 79500);
        Shot(camera, outDir, "ground_ash_edge", 5000, 90);
        // Тот же налёт вблизи, в 20 км от вулкана.
        Vector3 near = Dir(6.4, -90), side = Vector3.Cross(Vector3.up, near).normalized;
        frame.SetColumn(0, side);
        frame.SetColumn(1, near);
        frame.SetColumn(2, Vector3.Cross(near, side));
        Shader.SetGlobalMatrix("_IgniFrame", frame);
        Shader.SetGlobalFloat("_IgniAshFront", 100000);
        Shot(camera, outDir, "ground_ash_3m", 3, 40);
        Shot(camera, outDir, "ground_ash_30m", 30, 60);
        Shader.SetGlobalFloat("_IgniAsh", 0);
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

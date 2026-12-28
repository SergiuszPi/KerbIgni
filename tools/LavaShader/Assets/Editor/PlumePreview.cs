using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Картинки столба извержения без игры: Unity.exe -batchmode -quit -projectPath ... -executeMethod PlumePreview.Run,
/// результат out/plume_*.png. Единица мира - километр, оси тела как в игре (x - долгота 0, y - север, z - долгота 90).
/// Вулкан в подсолнечной точке (широта 0, долгота -90), поэтому солнце всегда почти над ним: ночью столб виден только
/// из-за края планеты.
/// </summary>
public static class PlumePreview
{
    private const float Radius = 180;
    private const float MinHeight = -1, MaxHeight = 7.948f;

    internal static string Repo => Environment.GetEnvironmentVariable("KERBIGNI_REPO")
        ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));

    public static void Run()
    {
        Shader plumeShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/Plume.shader");
        Shader planetShader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/PlumePlanet.shader");
        if (plumeShader == null || !plumeShader.isSupported) throw new Exception("Шейдер столба не собрался");

        // Сезон идёт у перицентра, покачивание там около нуля; 6 градусов в сторону - чтобы были видны тени.
        Vector3 sun = Dir(3, -96);
        var planetMaterial = new Material(planetShader);
        planetMaterial.SetTexture("_MainTex", Load("Igni_scaled_color.png"));
        planetMaterial.SetVector("_SunDir", sun);
        var planet = new GameObject("planet");
        planet.AddComponent<MeshFilter>().sharedMesh = Planet(Load("Igni_height.png"));
        planet.AddComponent<MeshRenderer>().sharedMaterial = planetMaterial;

        var glowMaterial = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/ScaledGlow.shader"));
        glowMaterial.SetTexture("_GlowMask", Load("Igni_normal.png"));
        var glow = new GameObject("glow");
        glow.AddComponent<MeshFilter>().sharedMesh = planet.GetComponent<MeshFilter>().sharedMesh;
        glow.AddComponent<MeshRenderer>().sharedMaterial = glowMaterial;
        var light = new GameObject("sun").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.LookRotation(-sun);

        var material = new Material(plumeShader);
        material.SetTexture("_Noise", KerbIgni.PlumeNoise.Build());
        material.SetVector("_SunDir", sun);
        material.SetFloat("_UseDepth", 1);
        var plume = new GameObject("plume");
        plume.AddComponent<MeshFilter>().sharedMesh = Hull();
        plume.AddComponent<MeshRenderer>().sharedMaterial = material;
        plume.transform.rotation = Quaternion.FromToRotation(Vector3.up, Dir(0, -90));
        plume.transform.localScale = Vector3.one * Radius;

        var camera = new GameObject("camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.004f, 0.004f, 0.007f);
        camera.allowHDR = false;
        camera.depthTextureMode = DepthTextureMode.Depth;

        string dir = Path.Combine(Repo, "tools/LavaShader/out");
        Directory.CreateDirectory(dir);
        foreach (float strength in new[] { 0f, 0.35f, 1f })
        {
            material.SetFloat("_Strength", strength);
            glowMaterial.SetFloat("_Season", strength);
            string name = "plume_" + (strength * 100).ToString("000");
            // Угол от вулкана, высота камеры, высота точки прицела над вулканом, поле зрения.
            Shot(camera, dir, name + "_a_low_orbit", 42, 30, 17, 50);
            Shot(camera, dir, name + "_f_above", 12, 160, 0, 50);
            // 2026-12-28: кратер сверху (озеро на фоне склонов) и камера внутри тучи прямо у жерла: по игре там были полосы.
            if (strength == 0) Shot(camera, dir, name + "_k_lake", 10, 45, 0, 50);
            if (strength >= 1) Shot(camera, dir, name + "_i_crater", 0.3f, 7.2f, 0, 60);
            if (strength < 1) continue;
            Shot(camera, dir, name + "_b_100km", 48, 100, 14, 50);
            Shot(camera, dir, name + "_c_belt", 76, 100, 18, 40);
            Shot(camera, dir, name + "_d_night", 100, 420, 12, 24);
            Shot(camera, dir, name + "_e_ground", 25, 1.5f, 17, 60);
            Shot(camera, dir, name + "_h_inside", 9, 12, 12, 60);
        }
        for (int i = 0; i < 3; i++)
        {
            material.SetFloat("_Clock", 60 * i);
            Shot(camera, dir, "plume_time_" + 60 * i + "s", 42, 30, 17, 50);
        }
        material.SetFloat("_Clock", 0);
        Seam(camera, plume, material);
        Speed(camera);
    }

    // Переход между версиями: ближняя (с картой глубины) и дальняя (без неё) вместе должны дать ту же картинку, что одна.
    internal static void Seam(Camera camera, GameObject plume, Material near)
    {
        var far = UnityEngine.Object.Instantiate(plume);
        var farMaterial = new Material(near);
        farMaterial.renderQueue = near.renderQueue - 1;
        farMaterial.SetFloat("_UseDepth", 0);
        far.GetComponent<MeshRenderer>().sharedMaterial = farMaterial;
        Color32[] whole = null;
        foreach (float share in new[] { 1f, 0.75f, 0.5f, 0.25f, 0f })
        {
            near.SetFloat("_Fade", share);
            farMaterial.SetFloat("_Fade", 1 - share);
            Aim(camera, 42, 60, 14, 50);
            Color32[] now = Render(camera, 1280, 720).GetPixels32();
            if (whole == null) whole = now;
            int most = 0, over = 0;
            double sum = 0;
            for (int i = 0; i < now.Length; i++)
            {
                int d = Mathf.Max(Mathf.Abs(now[i].r - whole[i].r), Mathf.Max(Mathf.Abs(now[i].g - whole[i].g), Mathf.Abs(now[i].b - whole[i].b)));
                most = Mathf.Max(most, d);
                if (d > 8) over++;
                sum += d;
            }
            Debug.Log("[Plume] переход, доля ближней " + share.ToString("0.00") + ": наибольшая разница " + most + " из 255, средняя "
                + (sum / now.Length).ToString("0.000") + ", точек с разницей больше 8: " + over);
        }
        UnityEngine.Object.DestroyImmediate(far);
        near.SetFloat("_Fade", 1);
    }

    // Цена на видеокарте: кадры 1920x1080 подряд, в конце чтение одной точки ждёт их все. Разница с пустой сценой - столб.
    private static void Speed(Camera camera)
    {
        var plume = GameObject.Find("plume").GetComponent<Renderer>();
        var target = new RenderTexture(1920, 1080, 24);
        var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
        foreach (var place in new[] { new Vector3(42, 30, 17), new Vector3(25, 1.5f, 17), new Vector3(9, 12, 12) })
        {
            Aim(camera, place.x, place.y, place.z, 60);
            camera.targetTexture = target;
            var cost = new double[2];
            for (int pass = 0; pass < 4; pass++)
            {
                plume.enabled = pass % 2 == 1;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 200; i++) camera.Render();
                RenderTexture.active = target;
                one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                cost[pass % 2] = watch.Elapsed.TotalMilliseconds / 200;
            }
            Debug.Log("[Plume] цена 1920x1080, угол " + place.x + ": без столба " + cost[0].ToString("0.00") + " мс, со столбом "
                + cost[1].ToString("0.00") + " мс (" + SystemInfo.graphicsDeviceName + ")");
        }
        RenderTexture.active = null;
        camera.targetTexture = null;
        plume.enabled = true;
    }

    internal static Texture2D Load(string file)
    {
        var map = new Texture2D(2, 2, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Repeat };
        map.LoadImage(File.ReadAllBytes(Path.Combine(Repo, "mod/KerbIgni/PluginData", file)));
        return map;
    }

    internal static Vector3 Dir(double lat, double lon)
    {
        double a = lat * Math.PI / 180, o = lon * Math.PI / 180;
        return new Vector3((float)(Math.Cos(a) * Math.Cos(o)), (float)Math.Sin(a), (float)(Math.Cos(a) * Math.Sin(o)));
    }

    // Оболочка для луча: куб вокруг столба, шейдер сам находит границы внутри.
    private static Mesh Hull()
    {
        var mesh = UnityEngine.Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = Vector3.Scale(vertices[i], new Vector3(0.86f, 0.40f, 0.86f)) + new Vector3(0, 1.10f, 0);
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        return mesh;
    }

    // Сфера с рельефом по карте высот: гуще у вулкана, чтобы склоны и кратер были настоящими.
    internal static Mesh Planet(Texture2D height)
    {
        const int rings = 700, segments = 900;
        Vector3 up = Dir(0, -90), side = Vector3.Cross(up, Vector3.up).normalized, north = Vector3.up;
        var vertices = new Vector3[(rings + 1) * (segments + 1)];
        var uv = new Vector2[vertices.Length];
        for (int r = 0; r <= rings; r++)
        {
            float angle = Mathf.PI * Mathf.Pow(r / (float)rings, 1.8f);
            for (int k = 0; k <= segments; k++)
            {
                float turn = k * Mathf.PI * 2 / segments;
                Vector3 d = up * Mathf.Cos(angle) + (side * Mathf.Cos(turn) + north * Mathf.Sin(turn)) * Mathf.Sin(angle);
                float lon = Mathf.Atan2(d.z, d.x) / (2 * Mathf.PI);
                var map = new Vector2(Mathf.Repeat(0.25f - lon, 1), Mathf.Asin(Mathf.Clamp(d.y, -1, 1)) / Mathf.PI + 0.5f);
                int i = r * (segments + 1) + k;
                uv[i] = map;
                float metres = Mathf.Lerp(MinHeight, MaxHeight, height.GetPixelBilinear(map.x, map.y).r);
                vertices[i] = d * (Radius + Mathf.Max(0, metres));
            }
        }
        var triangles = new int[rings * segments * 6];
        int t = 0;
        for (int r = 0; r < rings; r++)
        for (int k = 0; k < segments; k++)
        {
            int a = r * (segments + 1) + k, b = a + segments + 1;
            // Шов карты: треугольник через него растянул бы всю карту в полоску.
            if (Mathf.Abs(uv[a].x - uv[b + 1].x) > 0.5f || Mathf.Abs(uv[a + 1].x - uv[b].x) > 0.5f) continue;
            triangles[t++] = a; triangles[t++] = a + 1; triangles[t++] = b;
            triangles[t++] = a + 1; triangles[t++] = b + 1; triangles[t++] = b;
        }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, vertices = vertices, uv = uv, triangles = triangles };
        mesh.RecalculateNormals();
        if (Vector3.Dot(mesh.normals[segments * 50], up) < 0)
        {
            Array.Reverse(triangles);
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
        }
        return mesh;
    }

    internal static void Aim(Camera camera, float away, float altitude, float aim, float view)
    {
        // Смещение и по широте: с экватора пояс и разлом ложились бы ровно по горизонту.
        Vector3 up = Dir(0, -90);
        Vector3 axis = Vector3.Cross(up, (Dir(0, 0) + Vector3.up * 0.35f).normalized).normalized;
        Vector3 from = Quaternion.AngleAxis(away, axis) * up * (Radius + altitude);
        Vector3 to = up * (Radius + 6.5f + aim);
        camera.transform.position = from;
        camera.transform.rotation = Quaternion.LookRotation(to - from, from.normalized);
        camera.fieldOfView = view;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 3000;
    }

    internal static Texture2D Render(Camera camera, int width, int height)
    {
        var target = new RenderTexture(width, height, 24);
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
        return image;
    }

    private static void Shot(Camera camera, string dir, string name, float away, float altitude, float aim, float view)
    {
        Aim(camera, away, altitude, aim, view);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), Render(camera, 1280, 720).EncodeToPNG());
    }
}

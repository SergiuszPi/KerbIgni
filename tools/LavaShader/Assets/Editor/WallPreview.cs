using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Картинки чёрной стены без игры: Unity.exe -batchmode -quit -projectPath ... -executeMethod WallPreview.Run, результат
/// out/wall_*.png. Сцена та же, что у столба (PlumePreview): единица мира - километр, планета из карты высот.
/// </summary>
public static class WallPreview
{
    private const float Radius = 180;
    private static Texture2D _height;

    public static void Run()
    {
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/Wall.shader");
        if (shader == null || !shader.isSupported) throw new Exception("Шейдер стены не собрался");
        Vector3 sun = PlumePreview.Dir(3, -96);
        Texture3D noise = KerbIgni.PlumeNoise.Build();
        _height = PlumePreview.Load("Igni_height.png");
        // Как Wall.Heights в плагине: вдвое меньше и один канал.
        Color32[] half = _height.GetPixels32(1);
        var bytes = new byte[half.Length];
        for (int i = 0; i < half.Length; i++) bytes[i] = half[i].r;
        var heights = new Texture2D(_height.width / 2, _height.height / 2, TextureFormat.R8, false) { wrapModeV = TextureWrapMode.Clamp };
        heights.LoadRawTextureData(bytes);
        heights.Apply(false);

        var ground = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Editor/PlumePlanet.shader"));
        ground.SetTexture("_MainTex", PlumePreview.Load("Igni_scaled_color.png"));
        ground.SetTexture("_Noise", noise);
        ground.SetVector("_SunDir", sun);
        ground.SetFloat("_Grain", 1);
        var planet = new GameObject("planet");
        planet.AddComponent<MeshFilter>().sharedMesh = PlumePreview.Planet(_height);
        planet.AddComponent<MeshRenderer>().sharedMaterial = ground;
        var glowMaterial = new Material(AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/ScaledGlow.shader"));
        glowMaterial.SetTexture("_GlowMask", PlumePreview.Load("Igni_normal.png"));
        glowMaterial.SetFloat("_Season", 1);
        var glow = new GameObject("glow");
        glow.AddComponent<MeshFilter>().sharedMesh = planet.GetComponent<MeshFilter>().sharedMesh;
        glow.AddComponent<MeshRenderer>().sharedMaterial = glowMaterial;

        var light = new GameObject("sun").AddComponent<Light>();
        light.type = LightType.Directional;
        light.transform.rotation = Quaternion.LookRotation(-sun);
        light.color = new Color(1f, 0.95f, 0.85f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;

        var material = new Material(shader);
        material.SetTexture("_Noise", noise);
        material.SetTexture("_HeightMap", heights);
        material.SetVector("_SunDir", sun);
        material.SetFloat("_UseDepth", 1);
        material.SetVector("_IgniWallPhase", new Vector4(1.1f, 4.0f, 2.3f, 5.2f));
        var wall = new GameObject("wall");
        wall.AddComponent<MeshFilter>().sharedMesh = Hull();
        wall.AddComponent<MeshRenderer>().sharedMaterial = material;
        // Как Plume.Place в игре: y - в кратер, z - на север.
        wall.transform.rotation = Quaternion.LookRotation(Vector3.up, PlumePreview.Dir(0, -90));
        wall.transform.localScale = Vector3.one * Radius;

        var camera = new GameObject("camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.allowHDR = false;
        camera.depthTextureMode = DepthTextureMode.Depth;

        string dir = Path.Combine(PlumePreview.Repo, "tools/LavaShader/out");
        Directory.CreateDirectory(dir);
        GameObject lander = Lander();
        var dusk = new Color(0.17f, 0.125f, 0.06f);
        var space = new Color(0.004f, 0.004f, 0.007f);
        // Место аппарата - 42 км от вулкана; край подходит к нему.
        Put(lander, 42);
        RenderSettings.ambientLight = new Color(0.30f, 0.25f, 0.17f);
        ground.SetFloat("_Haze", 1);
        camera.backgroundColor = dusk;
        Stage(material, 38.5f, 1);
        Shot(camera, dir, "wall_1_ground_4km", 42.06f, 0.012f, 41, 0.10f, 60);
        Stage(material, 41.6f, 11);
        Shot(camera, dir, "wall_2_ground_400m", 42.05f, 0.010f, 41, 0.16f, 65);
        Stage(material, 45, 2);
        Shot(camera, dir, "wall_3_inside", 42.035f, 0.006f, 41.9f, 0.012f, 60);
        Stage(material, 45, 3);
        Shot(camera, dir, "wall_4_from_5km", 53, 5, 43, 0, 60);
        // Камера у самого жерла, сверху вниз и вбок: там узор по кругу сходится в точку (2026-12-28, полосы в игре).
        Stage(material, 6, 5);
        Shot(camera, dir, "wall_9_crater_down", 0.05f, 0.12f, 0.07f, 0, 60);
        Shot(camera, dir, "wall_10_crater_side", 0.05f, 0.03f, 0.6f, 0.2f, 60);
        // Туча только вышла из кратера: кольцо маленькое, клубов по кругу мало.
        Stage(material, 14, 3);
        Shot(camera, dir, "wall_7_slope", 24, 3, 13, 0, 60);
        // Хвост: туча прошла, аппарат видит её спину.
        Stage(material, 61, 3);
        Shot(camera, dir, "wall_8_tail", 41, 0.05f, 44, 0.3f, 60);
        camera.backgroundColor = space;
        ground.SetFloat("_Haze", 0);
        foreach (int front in new[] { 20, 65, 95 })
        {
            Stage(material, front, 4);
            Orbit(camera, dir, "wall_5_orbit_" + front, 42, 90, 5, 55);
            Orbit(camera, dir, "wall_6_above_" + front, 10, 260, -5, 50);
        }
        Stage(material, 65, 4);
        PlumePreview.Seam(camera, wall, material);
        Speed(camera, wall.GetComponent<Renderer>(), material, lander);
    }

    // Часы разные, чтобы на каждом кадре горели свои молнии; тот же кадр у всех вариантов.
    private static void Stage(Material material, float front, int shot)
    {
        // Наземные кадры расставлены по краю относительно аппарата в 42 км, а языки двигают край: сдвиг берётся на его луче.
        material.SetFloat("_Front", front * 1000 + (front > 30 ? Shift(material.GetVector("_IgniWallPhase")) : 0));
        material.SetFloat("_Clock", (Mathf.Floor(front * 10 / 0.9f) + shot) * 0.9f + 0.05f);
    }

    // Как WallAlong в WallShape.cginc, для точки в 42 км по лучу Way.
    private static float Shift(Vector4 phase)
    {
        Vector3 d = Quaternion.Inverse(Quaternion.LookRotation(Vector3.up, PlumePreview.Dir(0, -90))) * Way(42, 0);
        float azimuth = Mathf.Atan2(d.x, d.z), away = 42000;
        float lobe = (Mathf.Sin(3 * azimuth + phase.x) + 0.8f * Mathf.Sin(5 * azimuth + phase.y)
            + 0.55f * Mathf.Sin(9 * azimuth + phase.z) + 0.35f * Mathf.Sin(14 * azimuth + phase.w)) / 2.7f;
        return away / (1 + 0.3f * lobe) - away;
    }

    private static float Land(Vector3 d)
    {
        float lon = Mathf.Atan2(d.z, d.x) / (2 * Mathf.PI);
        return Mathf.Max(0, Mathf.Lerp(-1, 7.948f, _height.GetPixelBilinear(Mathf.Repeat(0.25f - lon, 1), Mathf.Asin(d.y) / Mathf.PI + 0.5f).r));
    }

    // Направление на точку в away км от вулкана, по одному и тому же лучу на юго-восток от него.
    private static Vector3 Way(float away, float aside)
    {
        Vector3 up = PlumePreview.Dir(0, -90);
        Vector3 axis = Vector3.Cross(up, (PlumePreview.Dir(0, 0) - Vector3.up * 0.55f).normalized).normalized;
        return Quaternion.AngleAxis(aside / away * Mathf.Rad2Deg, up) * (Quaternion.AngleAxis(away / Radius * Mathf.Rad2Deg, axis) * up);
    }

    private static Vector3 Spot(float away, float aside, float above)
    {
        Vector3 d = Way(away, aside);
        return d * (Radius + SurfaceAt(d) + above);
    }

    // Земля на картинке - сетка с ячейкой до 300 м, а не карта: высоту берём лучом по ней.
    private static float SurfaceAt(Vector3 d)
    {
        var collider = GameObject.Find("planet").GetComponent<MeshCollider>();
        if (collider == null)
        {
            collider = GameObject.Find("planet").AddComponent<MeshCollider>();
            Physics.SyncTransforms();
        }
        return Physics.Raycast(d * (Radius + 20), -d, out RaycastHit hit, 40) ? hit.point.magnitude - Radius : Land(d);
    }

    private static void Shot(Camera camera, string dir, string name, float away, float above, float target, float aim, float view)
    {
        Vector3 from = Spot(away, 0.012f, above), to = Spot(target, 0, aim);
        camera.transform.position = from;
        camera.transform.rotation = Quaternion.LookRotation(to - from, from.normalized);
        camera.fieldOfView = view;
        camera.nearClipPlane = 0.0005f;
        camera.farClipPlane = 700;
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), PlumePreview.Render(camera, 1280, 720).EncodeToPNG());
    }

    private static void Orbit(Camera camera, string dir, string name, float away, float altitude, float aim, float view)
    {
        PlumePreview.Aim(camera, away, altitude, aim, view);
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), PlumePreview.Render(camera, 1280, 720).EncodeToPNG());
    }

    // Аппарат для масштаба: капсула на баке с тремя опорами, около 7 м.
    private static GameObject Lander()
    {
        var root = new GameObject("lander");
        var paint = new Material(Shader.Find("Standard")) { color = new Color(0.75f, 0.74f, 0.70f) };
        var dark = new Material(Shader.Find("Standard")) { color = new Color(0.25f, 0.24f, 0.23f) };
        Part(root, PrimitiveType.Cylinder, paint, new Vector3(0, 3.0f, 0), new Vector3(2.5f, 1.5f, 2.5f), Quaternion.identity);
        Part(root, PrimitiveType.Sphere, dark, new Vector3(0, 5.0f, 0), new Vector3(2.4f, 2.8f, 2.4f), Quaternion.identity);
        Part(root, PrimitiveType.Cylinder, dark, new Vector3(0, 1.2f, 0), new Vector3(1.2f, 0.5f, 1.2f), Quaternion.identity);
        for (int i = 0; i < 3; i++)
        {
            Quaternion turn = Quaternion.Euler(0, 120 * i + 20, 0);
            Part(root, PrimitiveType.Cylinder, dark, turn * new Vector3(0, 1.4f, 2.1f), new Vector3(0.2f, 1.6f, 0.2f), turn * Quaternion.Euler(-28, 0, 0));
        }
        return root;
    }

    private static void Part(GameObject root, PrimitiveType type, Material material, Vector3 at, Vector3 size, Quaternion turn)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(root.transform, false);
        part.transform.localPosition = at;
        part.transform.localRotation = turn;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().sharedMaterial = material;
    }

    private static void Put(GameObject lander, float away)
    {
        lander.transform.localScale = Vector3.one * 0.001f;
        lander.transform.position = Spot(away, 0, 0);
        lander.transform.rotation = Quaternion.FromToRotation(Vector3.up, lander.transform.position.normalized);
    }

    private static Mesh Hull()
    {
        var mesh = UnityEngine.Object.Instantiate(Resources.GetBuiltinResource<Mesh>("Cube.fbx"));
        Vector3[] vertices = mesh.vertices;
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = Vector3.Scale(vertices[i], new Vector3(1.16f, 0.24f, 1.16f)) + new Vector3(0, 0.94f, 0);
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void Speed(Camera camera, Renderer wall, Material material, GameObject lander)
    {
        var target = new RenderTexture(1920, 1080, 24);
        var one = new Texture2D(1, 1, TextureFormat.RGB24, false);
        foreach (string place in new[] { "вплотную", "внутри", "орбита" })
        {
            if (place == "орбита") PlumePreview.Aim(camera, 42, 90, 5, 55);
            else
            {
                Vector3 from = Spot(42.05f, 0.012f, 0.01f);
                camera.transform.position = from;
                camera.transform.rotation = Quaternion.LookRotation(Spot(41, 0, 0.16f) - from, from.normalized);
                camera.nearClipPlane = 0.0005f;
            }
            Stage(material, place == "вплотную" ? 41.6f : place == "внутри" ? 45 : 65, 0);
            camera.targetTexture = target;
            var cost = new double[2];
            for (int pass = 0; pass < 4; pass++)
            {
                wall.enabled = pass % 2 == 1;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (int i = 0; i < 100; i++) camera.Render();
                RenderTexture.active = target;
                one.ReadPixels(new Rect(0, 0, 1, 1), 0, 0);
                cost[pass % 2] = watch.Elapsed.TotalMilliseconds / 100;
            }
            Debug.Log("[Wall] цена 1920x1080, " + place + ": " + (cost[1] - cost[0]).ToString("0.00") + " мс (" + SystemInfo.graphicsDeviceName + ")");
        }
        RenderTexture.active = null;
        camera.targetTexture = null;
        wall.enabled = true;
    }
}

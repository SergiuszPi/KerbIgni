using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Картинки деталей звездолёта: Unity.exe -batchmode -quit -projectPath tools/LavaShader -executeMethod PartShots.Run,
/// картинки part_*.png в out/. Материалы - стандартные с той же текстурой, что в игре: в игре будут шейдеры KSP, и вид
/// там немного другой.
/// </summary>
public static class PartShots
{
    private static Material[] Setup(out Camera camera, out string dir)
    {
        var materials = new Material[PartModel.Materials];
        float[] metallic = { 0.55f, 0.5f, 0.75f, 0.15f, 0 };
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = new Material(Shader.Find("Standard")) { mainTexture = PartModel.Texture(i) };
            materials[i].SetFloat("_Metallic", metallic[i]);
            materials[i].SetFloat("_Glossiness", PartModel.Gloss[i]);
        }
        // Огни без освещения, как KSP/Unlit в игре: Standard рисовал на солнце реактора блики.
        materials[PartModel.Lamp] = new Material(Shader.Find("Unlit/Texture")) { mainTexture = PartModel.Texture(PartModel.Lamp) };

        var sun = Lamp("sun", new Color(1f, 0.95f, 0.86f), 1.25f, Quaternion.Euler(38, -35, 0));
        sun.shadows = LightShadows.Soft;
        sun.shadowBias = 0.01f;
        sun.shadowNormalBias = 0.1f;
        Lamp("fill", new Color(0.55f, 0.65f, 0.9f), 0.45f, Quaternion.Euler(8, 70, 0));
        Lamp("rim", new Color(1f, 0.8f, 0.6f), 0.5f, Quaternion.Euler(-25, 160, 0));
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.shadowDistance = 60;
        QualitySettings.pixelLightCount = 4;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.45f, 0.52f);
        RenderSettings.ambientEquatorColor = new Color(0.30f, 0.30f, 0.32f);
        RenderSettings.ambientGroundColor = new Color(0.14f, 0.13f, 0.12f);
        // Отражения для металла: градиент от пола к потолку.
        var cube = new Cubemap(32, TextureFormat.RGBA32, true);
        for (int f = 0; f < 6; f++)
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    var face = (CubemapFace)f;
                    float up = face == CubemapFace.PositiveY ? 1 : face == CubemapFace.NegativeY ? 0 : 1 - (y + 0.5f) / 32;
                    cube.SetPixel(face, x, y, Color.Lerp(new Color(0.08f, 0.08f, 0.08f), new Color(0.75f, 0.78f, 0.85f), up * up));
                }
        cube.Apply();
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
        RenderSettings.customReflection = cube;

        camera = new GameObject("camera").AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(0.20f, 0.22f, 0.25f);
        camera.allowHDR = false;
        camera.renderingPath = RenderingPath.Forward;

        string repo = Environment.GetEnvironmentVariable("KERBIGNI_REPO") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        dir = Path.Combine(repo, "tools/LavaShader/out");
        Directory.CreateDirectory(dir);

        return materials;
    }

    public static void Run()
    {
        Material[] materials = Setup(out Camera camera, out string dir);

        // Детали в ряд.
        var drive = Add(PartModel.Drive(), materials, new Vector3(-4, 1.6f, 0));
        var tank = Add(PartModel.Tank(), materials, new Vector3(0, -0.7f, 0));
        var converter = Add(PartModel.Converter(), materials, new Vector3(3.6f, -0.1f, 0));
        var reactor = Add(PartModel.Reactor(), materials, new Vector3(8.2f, 1.4f, 0));
        Shot(camera, dir, "row", new Vector3(1.8f, 5.5f, -24), new Vector3(1.8f, -0.1f, 0), 30);
        reactor.gameObject.SetActive(false);
        // Они же стеком, как на ракете: конвертер, бак, двигатель.
        converter.position = new Vector3(0, 2.4f, 0);
        tank.position = Vector3.zero;
        drive.position = new Vector3(0, -0.9f, 0);
        Shot(camera, dir, "stack", new Vector3(5.5f, 1.1f, -15.5f), new Vector3(0, -0.15f, 0), 34);
        // Двигатель крупно, снизу.
        tank.gameObject.SetActive(false);
        converter.gameObject.SetActive(false);
        Shot(camera, dir, "drive", new Vector3(6.5f, -5.6f, -9.5f), new Vector3(0, -2.7f, 0), 34);
        // Реактор крупно: сбоку чуть сверху и под углом снизу.
        drive.gameObject.SetActive(false);
        reactor.gameObject.SetActive(true);
        reactor.position = Vector3.zero;
        Shot(camera, dir, "reactor", new Vector3(5.5f, 3.5f, -13), Vector3.zero, 34);
        Shot(camera, dir, "reactor_close", new Vector3(1.6f, -2.2f, -8.5f), new Vector3(0, -0.1f, 0), 34);
    }

    // Двигатель со всех сторон: -executeMethod PartShots.Drive, картинки part_drive*.png. Серый силуэт рядом - габариты
    // «Носорога» (3,75 x 4 м) для сравнения размеров, не его модель.
    public static void Drive()
    {
        Material[] materials = Setup(out Camera camera, out string dir);
        PartModel model = PartModel.Drive();
        var box = new Bounds();
        int triangles = 0;
        for (int i = 0; i < PartModel.Materials; i++)
        {
            Mesh mesh = model.ToMesh(i);
            if (mesh == null) continue;
            box.Encapsulate(mesh.bounds);
            triangles += mesh.triangles.Length / 3;
        }
        Debug.Log("[KerbIgni] Двигатель: габариты " + box.size.ToString("F2") + ", низ " + box.min.y.ToString("F2") + ", треугольников " + triangles);
        var drive = Add(model, materials, Vector3.zero);
        Shot(camera, dir, "drive", new Vector3(6.5f, -5.6f, -9.5f), new Vector3(0, -2.7f, 0), 34);
        Shot(camera, dir, "drive_side", new Vector3(3, -1.6f, -11.5f), new Vector3(0, -2.6f, 0), 30);
        Shot(camera, dir, "drive_close", new Vector3(1.8f, -1.9f, -5.2f), new Vector3(0, -2.2f, 0), 36);
        var tank = Add(PartModel.Tank(), materials, new Vector3(0, 0.9f, 0));
        var plate = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        plate.transform.position = new Vector3(-5.5f, -0.25f, 0);
        plate.transform.localScale = new Vector3(3.75f, 0.25f, 3.75f);
        var bell = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        bell.transform.position = new Vector3(-5.5f, -2.25f, 0);
        bell.transform.localScale = new Vector3(2, 1.75f, 2);
        Shot(camera, dir, "drive_size", new Vector3(-2.5f, -1.5f, -17), new Vector3(-2.5f, -1.8f, 0), 30);
    }

    // Реактор крупно: -executeMethod PartShots.Reactor, картинки part_reactor*.png.
    public static void Reactor()
    {
        Material[] materials = Setup(out Camera camera, out string dir);
        PartModel model = PartModel.Reactor();
        var box = new Bounds();
        int triangles = 0;
        for (int i = 0; i < PartModel.Materials; i++)
        {
            Mesh mesh = model.ToMesh(i);
            if (mesh == null) continue;
            box.Encapsulate(mesh.bounds);
            triangles += mesh.triangles.Length / 3;
        }
        Debug.Log("[KerbIgni] Реактор: габариты " + box.size.ToString("F2") + ", треугольников " + triangles);
        Add(model, materials, Vector3.zero);
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/ReactorGlow.shader");
        if (shader == null || !shader.isSupported) throw new Exception("Шейдер ReactorGlow не собрался");
        var glow = new ReactorGlow(shader);
        Shot(camera, dir, "reactor", new Vector3(5.5f, 3.5f, -13), Vector3.zero, 30);
        Shot(camera, dir, "reactor_low", new Vector3(-3, -5, -12), Vector3.zero, 30);
        Shot(camera, dir, "reactor_close", new Vector3(3.2f, 0.9f, -5.5f), Vector3.zero, 36);
        // Половина мощности, затем светлое небо: ореол не должен превратиться в пятно.
        glow.Set(0.5f);
        Shot(camera, dir, "reactor_half", new Vector3(5.5f, 3.5f, -13), Vector3.zero, 30);
        glow.Set(1);
        camera.backgroundColor = new Color(0.50f, 0.68f, 0.82f);
        Shot(camera, dir, "reactor_day", new Vector3(5.5f, 3.5f, -13), Vector3.zero, 30);
    }

    // Бак гелия-3 рядом с хранилищем антиматерии: -executeMethod PartShots.Helium, картинка part_helium.png.
    public static void Helium()
    {
        Material[] materials = Setup(out Camera camera, out string dir);
        Add(PartModel.Tank(), materials, new Vector3(-1.7f, -0.85f, 0));
        Add(PartModel.HeliumTank(), materials, new Vector3(1.7f, 0, 0));
        Shot(camera, dir, "helium", new Vector3(2.5f, 2.5f, -12), new Vector3(0, -0.1f, 0), 30);
    }

    // Генератор силы тяжести и свечение вокруг корабля: -executeMethod PartShots.Gravity, картинки part_gravity*.png.
    public static void Gravity()
    {
        Material[] materials = Setup(out Camera camera, out string dir);
        var generator = Add(PartModel.Gravity(), materials, Vector3.zero);
        Shot(camera, dir, "gravity", new Vector3(2.6f, 1.5f, -3.7f), new Vector3(0, -0.05f, 0), 36);
        Shot(camera, dir, "gravity_side", new Vector3(0, 0, -5), Vector3.zero, 34);
        generator.gameObject.SetActive(false);

        // Один и тот же корабль три раза: выключено, ровный ореол, ореол с волнами.
        Shader shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/GravityGlow.shader");
        if (shader == null || !shader.isSupported) throw new Exception("Шейдер GravityGlow не собрался");
        camera.backgroundColor = new Color(0.012f, 0.014f, 0.022f);
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3((i - 1) * 8.5f, 0, 0);
            Add(PartModel.Tank(), materials, at + new Vector3(0, 3.5f, 0));
            Add(PartModel.Gravity(), materials, at + new Vector3(0, 2.1f, 0));
            Add(PartModel.Converter(), materials, at + new Vector3(0, 0.1f, 0));
            Add(PartModel.Drive(), materials, at + new Vector3(0, -1.4f, 0));
            if (i == 0) continue;
            var glow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            // Корабль 2,5 x 8,9 м; оболочка по габаритам с запасом, как будет считать плагин.
            glow.transform.position = at + new Vector3(0, -0.05f, 0);
            glow.transform.localScale = new Vector3(2.5f, 8.9f, 2.5f) * 1.35f + Vector3.one * 2;
            var material = new Material(shader);
            material.SetFloat("_Bands", i == 2 ? 1 : 0);
            glow.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        Shot(camera, dir, "gravity_glow", new Vector3(0, 2, -35), new Vector3(0, -0.1f, 0), 27);
    }

    // Струя двигателя: -executeMethod PartShots.Plume, картинки part_plume*.png.
    public static void Plume()
    {
        Material[] materials = Setup(out Camera camera, out string dir);
        Shader beam = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/DriveBeam.shader");
        Shader field = AssetDatabase.LoadAssetAtPath<Shader>("Assets/KerbIgni/DriveField.shader");
        if (beam == null || !beam.isSupported || field == null || !field.isSupported) throw new Exception("Шейдеры струи не собрались");
        camera.backgroundColor = new Color(0.012f, 0.014f, 0.022f);
        // Тяга 100, 50 и 15 %.
        float[] levels = { 1, 0.5f, 0.15f };
        for (int i = 0; i < 3; i++)
        {
            var at = new Vector3(i * 12, 0, 0);
            Add(PartModel.Tank(), materials, at + new Vector3(0, 0.9f, 0));
            Add(PartModel.Drive(), materials, at);
            var plume = new DrivePlume(beam, field);
            plume.Root.position = at + new Vector3(0, -PartModel.DriveMouth, 0);
            plume.Root.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            plume.Set(levels[i]);
        }
        Shot(camera, dir, "plume", new Vector3(12, -10, -58), new Vector3(12, -10.5f, 0), 30);
        Shot(camera, dir, "plume_near", new Vector3(4.5f, -3.5f, -9.5f), new Vector3(0, -4.6f, 0), 46);
        Shot(camera, dir, "plume_back", new Vector3(5, -26, -9), new Vector3(0, -6, 0), 40);
        // Точно с торца: здесь прямоугольник струи мог бы выродиться.
        Shot(camera, dir, "plume_axis", new Vector3(0, -34, -0.01f), Vector3.zero, 30);
        // На светлом фоне, как над дневной стороной планеты.
        camera.backgroundColor = new Color(0.45f, 0.42f, 0.36f);
        Shot(camera, dir, "plume_day", new Vector3(8, -7, -26), new Vector3(0, -8, 0), 42);
    }

    // Проба звука двигателя: -executeMethod PartShots.Sound, out/drive_sound.wav. Разгорание, полная тяга, 30 %, выключение.
    public static void Sound()
    {
        float[] loop = DriveSound.Loop();
        const int rate = DriveSound.Rate;
        var bytes = new byte[rate * 14 * 2];
        double at = 0;
        float level = 0;
        for (int i = 0; i < bytes.Length / 2; i++)
        {
            float t = i / (float)rate, target = t < 0.5f ? 0 : t < 6 ? 1 : t < 11 ? 0.3f : 0;
            level = Mathf.MoveTowards(level, target, (target > level ? 2.5f : 3.5f) / rate);
            float s = loop[(int)at % loop.Length] * DriveSound.Volume(level);
            at += DriveSound.Pitch(level);
            BitConverter.GetBytes((short)(s * 32000)).CopyTo(bytes, i * 2);
        }
        // Стык не больше обычного шага - щелчка нет.
        float step = 0, peak = 0;
        for (int i = 1; i < loop.Length; i++)
        {
            step = Mathf.Max(step, Mathf.Abs(loop[i] - loop[i - 1]));
            peak = Mathf.Max(peak, Mathf.Abs(loop[i]));
        }
        Debug.Log("[KerbIgni] Звук: пик " + peak + ", стык " + Mathf.Abs(loop[0] - loop[loop.Length - 1]) + ", наибольший шаг " + step);
        string repo = Environment.GetEnvironmentVariable("KERBIGNI_REPO") ?? Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
        using (var w = new BinaryWriter(File.Create(Path.Combine(repo, "tools/LavaShader/out/drive_sound.wav"))))
        {
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes.Length);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes.Length); w.Write(bytes);
        }
    }

    private static Light Lamp(string name, Color color, float intensity, Quaternion turn)
    {
        var light = new GameObject(name).AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = color;
        light.intensity = intensity;
        light.transform.rotation = turn;
        return light;
    }

    private static Transform Add(PartModel model, Material[] materials, Vector3 at)
    {
        var go = new GameObject("part");
        for (int i = 0; i < PartModel.Materials; i++)
        {
            Mesh mesh = model.ToMesh(i);
            if (mesh == null) continue;
            var child = new GameObject("m" + i);
            child.transform.SetParent(go.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = materials[i];
        }
        go.transform.position = at;
        return go.transform;
    }

    private static void Shot(Camera camera, string dir, string name, Vector3 from, Vector3 to, float fov)
    {
        camera.transform.position = from;
        camera.transform.rotation = Quaternion.LookRotation(to - from);
        camera.fieldOfView = fov;
        const int w = 1920, h = 1080;
        var target = new RenderTexture(w, h, 24) { antiAliasing = 8 };
        camera.targetTexture = target;
        camera.Render();
        RenderTexture.active = target;
        var image = new Texture2D(w, h, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        File.WriteAllBytes(Path.Combine(dir, "part_" + name + ".png"), image.EncodeToPNG());
        RenderTexture.active = null;
        camera.targetTexture = null;
        target.Release();
    }
}

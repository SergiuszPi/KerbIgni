using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Детали звездолёта по чертежам: двигатель, бак и конвертер, этап 7. Чистые заводские, без дыр и налёта, формы взяты
/// с корабля развалин (диски крепления, медная катушка, три кольца, баки с бандажами). Открытый вид (катушка и кольца на виду)
/// выбран автором 2026-12-22; вариант в кожухе удалён.
/// Только C# 7.3 и типы UnityEngine из CoreModule, как ShipModel: файл подключён и к плагину, поэтому картинки и игра не расходятся.
/// Оси: y - по стеку, метры. Бак и конвертер - с центром в нуле, двигатель висит от y = 0 вниз.
/// </summary>
public sealed class PartModel
{
    public const int Hull = 0, Frame = 1, Copper = 2, Ceramic = 3, Lamp = 4, Materials = 5;

    private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
    private readonly List<Vector2> _uv = new List<Vector2>();
    private readonly List<int>[] _t = new List<int>[Materials];

    private PartModel()
    {
        for (int i = 0; i < Materials; i++) _t[i] = new List<int>();
    }

    // Размер одной плитки текстуры в метрах: развёртка сетки уже поделена на него, масштаб материала не нужен.
    private const float TileWide = 1.6f, TileTall = 0.9f;

    // Сетка одного материала, null - если у детали его нет. Отдельными сетками, а не подсетками: подсветка детали и
    // значок в списке у KSP меняют материал рендерера целиком.
    public Mesh ToMesh(int material)
    {
        if (_t[material].Count == 0) return null;
        var map = new Dictionary<int, int>();
        var v = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var t = new List<int>(_t[material].Count);
        foreach (int i in _t[material])
        {
            if (!map.TryGetValue(i, out int k))
            {
                k = v.Count;
                map.Add(i, k);
                v.Add(_v[i]);
                n.Add(_n[i]);
                uv.Add(new Vector2(_uv[i].x / TileWide, _uv[i].y / TileTall));
            }
            t.Add(k);
        }
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = "kerbIgniPart" + material };
        mesh.SetVertices(v);
        mesh.SetNormals(n);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    public static readonly Color[] Colors =
    {
        new Color(0.47f, 0.48f, 0.50f), new Color(0.16f, 0.155f, 0.155f), new Color(0.62f, 0.34f, 0.17f),
        new Color(0.74f, 0.71f, 0.65f), new Color(1f, 0.72f, 0.30f),
    };

    // Блеск материала 0..1. Лежит и в альфе текстуры: по ней шейдер KSP/Specular берёт силу блика.
    // У огней альфа 1: KSP/Unlit берёт её за непрозрачность, и до 2026-12-23 сквозь солнце реактора просвечивала земля.
    public static readonly float[] Gloss = { 0.45f, 0.35f, 0.55f, 0.3f, 0.3f };

    // Листы 0,8 x 0,45 м со швами, заклёпками и лёгким разнотоном; у меди, рамы и огней - только разнотон.
    public static Texture2D Texture(int material)
    {
        const int size = 512;
        bool seams = material == Hull || material == Ceramic;
        Color color = Colors[material];
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, true) { anisoLevel = 8, name = "kerbIgniPart" + material };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = x / (float)size * TileWide, v = y / (float)size * TileTall;
                float tone = material == Lamp ? 1 : 0.94f + 0.1f * Mathf.PerlinNoise(u * 9, v * 9);
                if (seams)
                {
                    int row = (int)(v / 0.45f);
                    float shifted = u / 0.8f + row % 2 * 0.5f;
                    float du = (0.5f - Mathf.Abs(Mathf.Repeat(shifted, 1) - 0.5f)) * 0.8f;
                    float dv = (0.5f - Mathf.Abs(Mathf.Repeat(v / 0.45f, 1) - 0.5f)) * 0.45f;
                    float edge = Mathf.Min(du, dv);
                    tone *= 0.93f + 0.12f * Mathf.Repeat(Mathf.Sin(Mathf.Floor(shifted) % 2 * 12.9f + row * 78.2f) * 437.5f, 1);
                    if (edge < 0.008f) tone *= 0.45f;
                    float along = du < dv ? v : u;
                    if (new Vector2(edge - 0.035f, (Mathf.Repeat(along / 0.08f, 1) - 0.5f) * 0.08f).magnitude < 0.01f) tone *= 0.6f;
                }
                pixels[y * size + x] = new Color(color.r * tone, color.g * tone, color.b * tone, material == Lamp ? 1 : Gloss[material]);
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    // ---------- двигатель ----------

    // Общие с DrivePlume, KerbIgniPartModel и картинками: струя, точка тяги и свет колец обязаны совпадать с моделью.
    // Глубина от верхнего стыка, метры.
    public const float DriveMouth = 4.85f, DriveWinding = 0.15f;
    public static readonly float[] DriveRingY = { 3.6f, 4.3f, 5.0f }, DriveRingR = { 1.5f, 1.8f, 2.1f };

    // С 2026-12-23 больше «Носорога» (3,75 x 4 м): 4,6 x 5,2 м. Был 3,5 x 3,2 м, и масса 10 т при нём выглядела нелепо.
    // Стык остался 2,5 м, под хранилище. Обвязка взята с настоящих устройств: теневой щит от гамма-лучей, баллоны жидкого
    // гелия для сверхпроводящих катушек, клеммные шкафы и криопроводы (ИТЭР), вакуумные насосы (ловушки антипротонов ЦЕРН).
    public static PartModel Drive()
    {
        var m = new PartModel();
        // Три диска крепления, как у кормы.
        for (int i = 0; i < 3; i++) m.Disc(-i * 0.17f, 1.25f, 0.12f);
        // Теневой щит: толстая плита между аннигиляцией и кораблём, на ферме.
        for (int i = 0; i < 12; i++)
        {
            m.Tube(Ring(i, 12, 1.08f, -0.44f), Ring(i + 0.5f, 12, 1.42f, -0.84f), 0.035f, Hull);
            m.Tube(Ring(i + 1, 12, 1.08f, -0.44f), Ring(i + 0.5f, 12, 1.42f, -0.84f), 0.035f, Frame);
        }
        m.Turn(Frame, 40, 0.5f, -0.44f, 0.5f, -0.82f);
        m.Turn(Hull, 64, 0.02f, -0.8f, 1.5f, -0.8f, 1.62f, -0.9f);
        m.Turn(Ceramic, 64, 1.62f, -0.9f, 1.62f, -1.12f);
        m.Turn(Hull, 64, 1.62f, -1.12f, 1.5f, -1.22f, 0.02f, -1.22f);
        m.Torus(-1.01f, 1.63f, 0.035f, Copper);

        // Камера с медной катушкой.
        m.Turn(Frame, 40, 0.6f, -1.2f, 0.6f, -3.35f);
        for (int i = 0; i < 8; i++) m.Torus(-1.5f - i * 0.23f, 0.92f, 0.105f, Copper);
        m.Torus(-1.3f, 1.02f, 0.11f, Frame);
        m.Torus(-3.3f, 1.02f, 0.13f, Frame);
        // Коллекторы гелия: подача сверху, возврат снизу.
        m.Torus(-1.36f, 1.33f, 0.06f, Copper);
        m.Torus(-3.22f, 1.4f, 0.07f, Hull);

        // Восемь стоек, между ними восемь отсеков с оборудованием через одно.
        for (int i = 0; i < 8; i++)
        {
            m.Tube(Ring(i + 0.5f, 8, 1.52f, -1.2f), Ring(i + 0.5f, 8, 1.52f, -3.32f), 0.05f, Hull);
            m.Tube(Ring(i + 0.5f, 8, 1.52f, -3.22f), Ring(i + 0.5f, 8, 1.0f, -3.3f), 0.04f, Frame);
            if (i % 2 == 0) m.HeliumBay(i);
            else m.PowerBay(i);
        }

        // Магистрали с корабля огибают щит снаружи и входят в верхний коллектор; на колене сильфон.
        for (int i = 0; i < 4; i++)
        {
            float a = i * 2 + 0.72f;
            m.Pipe(Hull, 0.065f, Ring(a, 8, 1.0f, -0.44f), Ring(a, 8, 1.3f, -0.62f), Ring(a, 8, 1.73f, -0.78f), Ring(a, 8, 1.75f, -1.1f),
                Ring(a, 8, 1.65f, -1.32f), Ring(a, 8, 1.33f, -1.36f));
            for (int k = 0; k < 5; k++) m.Loop(Ring(a, 8, 1.75f, -0.88f - k * 0.05f), Vector3.up, 0.065f, 0.024f, Frame);
            // Рядом пара тонких кабелей, чтобы трасса не была одинокой трубой.
            for (int k = 0; k < 2; k++)
            {
                float b = a + 0.16f + k * 0.07f;
                m.Pipe(k == 0 ? Copper : Frame, 0.022f, Ring(b, 8, 1.05f, -0.44f), Ring(b, 8, 1.4f, -0.66f), Ring(b, 8, 1.69f, -0.84f),
                    Ring(b, 8, 1.69f, -1.14f), Ring(b + 0.1f, 8, 1.5f, -1.45f), Ring(b + 0.35f, 8, 1.25f, -1.75f));
            }
        }

        // Трубки непонятного назначения: петляют вокруг катушки от коллектора к коллектору.
        for (int i = 0; i < 22; i++)
        {
            float a = i * 8 / 22f + Rough(i) * 0.25f, turn = (Rough(i + 50) - 0.5f) * 1.7f;
            float r = 1.13f + 0.13f * Rough(i + 100), y0 = -1.95f - 0.35f * Rough(i + 150), y1 = -2.55f - 0.3f * Rough(i + 200);
            m.Pipe(i % 3 == 0 ? Hull : i % 3 == 1 ? Copper : Frame, 0.018f + 0.02f * Rough(i + 250), Ring(a, 8, 1.3f, -1.36f), Ring(a, 8, r, -1.62f),
                Ring(a, 8, r, y0), Ring(a + turn, 8, r, y0 - 0.14f), Ring(a + turn, 8, r, y1), Ring(a + turn * 0.4f, 8, r, y1 - 0.14f),
                Ring(a + turn * 0.4f, 8, 1.38f, -3.2f));
        }

        // Сопло: раструб с медной кромкой, внутри тёмное, снаружи рубашка охлаждения из трубок.
        m.Turn(Frame, 64, 0.62f, -3.3f, 1.0f, -3.85f, 1.3f, -4.4f, 1.47f, -DriveMouth, 1.41f, -DriveMouth, 1.24f, -4.4f, 0.94f, -3.87f,
            0.5f, -3.4f, 0.02f, -3.4f);
        for (int i = 0; i < 48; i++)
            m.Pipe(i % 4 == 0 ? Copper : Hull, 0.024f, Ring(i, 48, 0.68f, -3.33f), Ring(i, 48, 1.02f, -3.84f), Ring(i, 48, 1.32f, -4.39f),
                Ring(i, 48, 1.49f, -DriveMouth + 0.03f));
        m.Torus(-DriveMouth, 1.45f, 0.075f, Copper);
        m.Torus(-3.85f, 1.04f, 0.045f, Frame);
        m.Torus(-4.4f, 1.34f, 0.045f, Frame);

        // Три кольца с обмотками, каждое следующее шире: магнитное сопло.
        for (int ring = 0; ring < 3; ring++)
        {
            float y = -DriveRingY[ring], r = DriveRingR[ring];
            m.Torus(y, r, 0.12f, Frame);
            m.Torus(y, r + DriveWinding, 0.032f, Copper);
            for (int i = 0; i < 20; i++)
            {
                Vector3 radial = Ring(i, 20, 1, 0), tangent = Vector3.Cross(Vector3.up, radial);
                for (int t = -1; t <= 1; t++)
                    m.Loop(radial * r + Vector3.up * y + tangent * (t * 0.058f), tangent, 0.155f, 0.022f, Copper);
            }
            // Криопроводы к кольцу: по изогнутой паре с клеммной коробкой на каждом вводе.
            for (int i = 0; i < 4; i++)
            {
                float a = i * 2 + ring * 0.62f + 0.15f;
                for (int k = 0; k < 2; k++)
                {
                    float b = a + k * 0.13f;
                    m.Pipe(k == 0 ? Hull : Copper, k == 0 ? 0.04f : 0.026f, Ring(b, 8, 1.4f, -3.22f), Ring(b, 8, 1.62f + ring * 0.05f, -3.3f),
                        Ring(b + 0.05f, 8, r + 0.22f, Mathf.Lerp(-3.3f, y, 0.55f)), Ring(b + 0.05f, 8, r + 0.2f, y + 0.12f), Ring(b + 0.05f, 8, r, y + 0.08f));
                }
                Vector3 outward = Ring(a + 0.11f, 8, 1, 0);
                m.Box(Hull, outward * (r + 0.12f) + Vector3.up * (y + 0.02f), outward, new Vector3(0.3f, 0.24f, 0.2f));
                m.Box(Lamp, outward * (r + 0.225f) + Vector3.up * (y + 0.05f), outward, new Vector3(0.05f, 0.03f, 0.02f));
            }
        }
        // Тяги держат кольца на стойках, раскосы между кольцами.
        for (int i = 0; i < 8; i++)
        {
            Vector3 from = Ring(i + 0.5f, 8, 1.52f, -3.25f);
            for (int ring = 0; ring < 3; ring++)
            {
                Vector3 to = Ring(i + 0.5f, 8, DriveRingR[ring], -DriveRingY[ring]);
                m.Tube(from, to, 0.05f, i % 2 == 0 ? Hull : Frame);
                if (ring > 0) m.Tube(from, Ring(i + 1.5f, 8, DriveRingR[ring], -DriveRingY[ring]), 0.02f, Frame);
                from = to;
            }
        }
        return m;
    }

    // Два баллона жидкого гелия друг под другом с обвязкой.
    private void HeliumBay(int bay)
    {
        for (int k = 0; k < 2; k++)
        {
            Vector3 c = Ring(bay, 8, 1.5f, -1.78f - k * 0.82f);
            // Серые по слову автора (2026-12-23): белая керамика на солнце пересвечивалась.
            Ball(c, 0.31f, Hull);
            Loop(c, Vector3.up, 0.315f, 0.028f, Frame);
            Loop(c, Ring(bay + 2, 8, 1, 0), 0.315f, 0.018f, Copper);
            Tube(c + Vector3.up * 0.28f, c + Vector3.up * 0.38f, 0.07f, Hull);
            Tube(c - Vector3.up * 0.28f, c - Vector3.up * 0.38f, 0.07f, Hull);
            Tube(c, Ring(bay, 8, 1.0f, c.y), 0.05f, Frame);
        }
        Pipe(Copper, 0.035f, Ring(bay, 8, 1.33f, -1.36f), Ring(bay, 8, 1.46f, -1.38f), Ring(bay, 8, 1.5f, -1.46f));
        Tube(Ring(bay, 8, 1.5f, -2.1f), Ring(bay, 8, 1.5f, -2.28f), 0.04f, Hull);
        Pipe(Hull, 0.04f, Ring(bay, 8, 1.5f, -2.95f), Ring(bay, 8, 1.5f, -3.1f), Ring(bay, 8, 1.42f, -3.22f));
        // Обводная трубка с вентилем.
        Pipe(Copper, 0.02f, Ring(bay, 8, 1.5f, -1.44f), Ring(bay + 0.33f, 8, 1.62f, -1.55f), Ring(bay + 0.36f, 8, 1.62f, -2.2f),
            Ring(bay + 0.33f, 8, 1.62f, -2.85f), Ring(bay, 8, 1.5f, -2.98f));
        Tube(Ring(bay + 0.36f, 8, 1.62f, -2.12f), Ring(bay + 0.36f, 8, 1.62f, -2.28f), 0.045f, Frame);
        Loop(Ring(bay + 0.36f, 8, 1.72f, -2.2f), Ring(bay + 0.36f, 8, 1, 0), 0.055f, 0.01f, Copper);
        Tube(Ring(bay + 0.36f, 8, 1.62f, -2.2f), Ring(bay + 0.36f, 8, 1.72f, -2.2f), 0.012f, Frame);
    }

    // Клеммный шкаф сверхпроводящих обмоток, под ним пара вакуумных насосов.
    private void PowerBay(int bay)
    {
        Vector3 outward = Ring(bay, 8, 1, 0), side = Vector3.Cross(Vector3.up, outward);
        Vector3 c = outward * 1.46f + Vector3.up * -1.93f;
        Box(Hull, c, outward, new Vector3(0.62f, 0.72f, 0.34f));
        for (int k = 0; k < 5; k++) Box(Frame, c + outward * 0.18f + Vector3.up * (0.05f - k * 0.075f), outward, new Vector3(0.5f, 0.03f, 0.04f));
        for (int k = -1; k <= 1; k++)
        {
            Box(Lamp, c + outward * 0.175f + Vector3.up * 0.25f + side * (k * 0.09f), outward, new Vector3(0.045f, 0.03f, 0.02f));
            // Изоляторы на крышке и кабели от них вниз, в насосы.
            Vector3 top = c + side * (k * 0.19f) + Vector3.up * 0.36f;
            Tube(top, top + Vector3.up * 0.12f, 0.04f, Ceramic);
            Loop(top + Vector3.up * 0.04f, Vector3.up, 0.045f, 0.014f, Copper);
            Loop(top + Vector3.up * 0.09f, Vector3.up, 0.045f, 0.014f, Copper);
            Pipe(Copper, 0.018f, top + Vector3.up * 0.1f, top + Vector3.up * 0.15f - outward * 0.1f, Ring(bay, 8, 1.2f, -1.4f) + side * (k * 0.15f));
            Vector3 foot = c + side * (k * 0.13f) - Vector3.up * 0.36f + outward * 0.05f;
            Pipe(k == 0 ? Frame : Copper, 0.022f, foot, foot - Vector3.up * 0.1f + side * (0.06f * k) + outward * 0.04f, foot - Vector3.up * 0.26f + side * (0.05f * k));
        }
        for (int k = -1; k <= 1; k += 2)
        {
            Vector3 p = outward * 1.46f + side * (k * 0.17f) + Vector3.up * -2.5f;
            Tube(p, p - Vector3.up * 0.42f, 0.125f, Ceramic);
            for (int f = 0; f < 5; f++) Loop(p - Vector3.up * (0.05f + f * 0.08f), Vector3.up, 0.13f, 0.014f, Frame);
            Pipe(Hull, 0.045f, p - Vector3.up * 0.42f, p - Vector3.up * 0.52f, p - Vector3.up * 0.58f - outward * 0.12f, outward * 1.03f + side * (k * 0.12f) + Vector3.up * -3.27f);
        }
    }

    // ---------- бак ----------

    public static PartModel Tank()
    {
        var m = new PartModel();
        m.Disc(0.9f, 1.25f, 0.14f);
        m.Disc(-0.76f, 1.25f, 0.14f);
        // Как выпавший бак у борта: керамика, купола, бандажи через один медные; снаружи - силовые стойки.
        m.Turn(Hull, 48, 0.02f, 0.76f, 0.5f, 0.73f, 0.85f, 0.62f, 1.0f, 0.46f);
        m.Turn(Ceramic, 48, 1.0f, 0.46f, 1.0f, -0.46f);
        m.Turn(Hull, 48, 1.0f, -0.46f, 0.85f, -0.62f, 0.5f, -0.73f, 0.02f, -0.76f);
        for (int i = 0; i < 5; i++) m.Torus(0.46f - i * 0.23f, 1.015f, 0.045f, i % 2 == 0 ? Frame : Copper);
        for (int i = 0; i < 8; i++)
        {
            m.Tube(Ring(i + 0.5f, 8, 1.19f, 0.78f), Ring(i + 0.5f, 8, 1.19f, -0.78f), 0.045f, Frame);
            m.Tube(Ring(i + 0.5f, 8, 1.19f, 0.78f), Ring(i + 1.5f, 8, 1.19f, -0.78f), 0.022f, Hull);
        }
        return m;
    }

    // ---------- бак гелия-3 ----------

    // 2,5 x 3,5 м. Два шара один над другим, как баллоны для газа под давлением: по силуэту не путается с хранилищем
    // антиматерии. Шары в бандажах, снаружи стойки.
    public static PartModel HeliumTank()
    {
        var m = new PartModel();
        m.Disc(1.75f, 1.25f, 0.14f);
        m.Disc(-1.61f, 1.25f, 0.14f);
        const float ball = 0.78f;
        const int steps = 20;
        m.Turn(Frame, 40, 0.3f, 1.61f, 0.3f, -1.61f);
        foreach (float y in new[] { 0.8f, -0.8f })
        {
            var profile = new float[(steps + 1) * 2];
            for (int i = 0; i <= steps; i++)
            {
                float a = i / (float)steps * Mathf.PI;
                profile[i * 2] = Mathf.Max(Mathf.Sin(a) * ball, 0.005f);
                profile[i * 2 + 1] = y + Mathf.Cos(a) * ball;
            }
            m.Turn(Ceramic, 48, profile);
            m.Torus(y, ball + 0.02f, 0.05f, Frame);
            m.Torus(y + 0.45f, 0.65f, 0.025f, Copper);
            m.Torus(y - 0.45f, 0.65f, 0.025f, Copper);
        }
        for (int i = 0; i < 8; i++)
        {
            m.Tube(Ring(i + 0.5f, 8, 1.19f, 1.62f), Ring(i + 0.5f, 8, 1.19f, -1.62f), 0.045f, Frame);
            foreach (float y in new[] { 0.8f, -0.8f }) m.Tube(Ring(i + 0.5f, 8, ball, y), Ring(i + 0.5f, 8, 1.19f, y), 0.025f, Hull);
        }
        return m;
    }

    // ---------- конвертер ----------

    public static PartModel Converter()
    {
        var m = new PartModel();
        m.Disc(1.5f, 1.25f, 0.16f);
        m.Disc(-1.34f, 1.25f, 0.16f);
        // Ускоритель руды: три кольца с обмотками вокруг камеры-накопителя.
        m.Turn(Frame, 40, 0.3f, 1.34f, 0.3f, -1.34f);
        m.Turn(Ceramic, 48, 0.3f, 0.5f, 0.6f, 0.3f, 0.6f, -0.3f, 0.3f, -0.5f);
        m.Torus(0.2f, 0.61f, 0.035f, Copper);
        m.Torus(-0.2f, 0.61f, 0.035f, Copper);
        foreach (float y in new[] { 0.82f, 0, -0.82f })
        {
            m.Torus(y, 0.95f, 0.09f, Frame);
            for (int i = 0; i < 20; i++)
            {
                Vector3 radial = Ring(i, 20, 1, 0), tangent = Vector3.Cross(Vector3.up, radial);
                for (int t = -1; t <= 1; t++)
                    m.Loop(radial * 0.95f + Vector3.up * y + tangent * (t * 0.048f), tangent, 0.125f, 0.018f, Copper);
            }
        }
        for (int i = 0; i < 8; i++)
            m.Tube(Ring(i + 0.5f, 8, 1.17f, 1.34f), Ring(i + 0.5f, 8, 1.17f, -1.34f), 0.05f, i % 2 == 0 ? Hull : Frame);
        // Две рудные магистрали с баллонами.
        for (int side = -1; side <= 1; side += 2)
        {
            var at = new Vector3(side * 0.62f, 0, 0);
            m.Tube(at + Vector3.up * 1.34f, at + Vector3.up * -1.34f, 0.07f, Copper);
            m.Tube(at + Vector3.up * 0.6f, at + Vector3.up * 0.25f, 0.17f, Hull);
            m.Tube(at + Vector3.up * -0.25f, at + Vector3.up * -0.6f, 0.17f, Hull);
        }
        return m;
    }

    // ---------- генератор силы тяжести ----------

    // 2,5 x 1 м. Один толстый тор с обмоткой вокруг тяжёлого ядра: вращающиеся колёса на пенсии, колесо осталось внутри
    // корпуса и стоит.
    public static PartModel Gravity()
    {
        var m = new PartModel();
        m.Disc(0.5f, 1.25f, 0.14f);
        m.Disc(-0.36f, 1.25f, 0.14f);
        // Ядро: керамическая линза с медным поясом на оси.
        m.Turn(Frame, 40, 0.22f, 0.36f, 0.22f, -0.36f);
        m.Turn(Ceramic, 48, 0.22f, 0.3f, 0.45f, 0.2f, 0.55f, 0.04f, 0.55f, -0.04f, 0.45f, -0.2f, 0.22f, -0.3f);
        m.Torus(0, 0.56f, 0.035f, Copper);
        m.Torus(0, 0.9f, 0.17f, Frame);
        // Обмотка тора: витки поперёк него, группами по четыре с просветом.
        for (int i = 0; i < 60; i++)
        {
            if (i % 5 == 4) continue;
            Vector3 radial = Ring(i, 60, 1, 0), tangent = Vector3.Cross(Vector3.up, radial);
            m.Loop(radial * 0.9f, tangent, 0.19f, 0.016f, Copper);
        }
        // Спицы держат тор на ядре, стойки по краю - диски друг на друге.
        for (int i = 0; i < 12; i++) m.Tube(Ring(i + 0.5f, 12, 0.5f, 0), Ring(i + 0.5f, 12, 0.73f, 0), 0.03f, Hull);
        for (int i = 0; i < 8; i++)
            m.Tube(Ring(i + 0.5f, 8, 1.19f, 0.38f), Ring(i + 0.5f, 8, 1.19f, -0.38f), 0.05f, i % 2 == 0 ? Hull : Frame);
        return m;
    }

    // ---------- реактор ----------

    // Радиус солнца, общий с сиянием (ReactorGlow).
    public const float ReactorSun = 0.62f;

    // Диаметр 3,75 м, длина 6 м. «Маленькое солнце в бочке» (описание детали): два барабана по краям, между ними открытая
    // камера, где солнце видно сбоку между двумя катушками. Второй ряд магнитов - шесть арочных окон вокруг солнца (выбраны
    // автором 2026-12-23 из трёх эскизов: верх дуг, уходящих к оси, как в токамаке, прятался под барабаном).
    public static PartModel Reactor()
    {
        var m = new PartModel();
        m.Disc(3f, 1.875f, 0.22f);
        m.Disc(-2.78f, 1.875f, 0.22f);
        for (int side = -1; side <= 1; side += 2)
        {
            m.Mirrored(side, Ceramic, 64, 1.66f, 2.8f, 1.66f, 1.8f);
            m.Mirrored(side, Hull, 64, 1.66f, 1.8f, 1.4f, 1.45f, 0.55f, 1.38f, 0.02f, 1.38f);
            m.Torus(side * 2.55f, 1.68f, 0.07f, Frame);
            m.Torus(side * 2.2f, 1.68f, 0.05f, Copper);
            m.Torus(side * 1.82f, 1.68f, 0.07f, Frame);
            // Подвес солнца: горловина из барабана.
            m.Mirrored(side, Frame, 40, 0.42f, 1.4f, 0.2f, 0.95f, 0.2f, 0.6f);
            m.Torus(side * 0.98f, 0.25f, 0.045f, Copper);
            // Катушка с обмоткой.
            const float coil = 1.22f, at = 0.82f;
            m.Torus(side * at, coil, 0.11f, Frame);
            for (int i = 0; i < 24; i++)
            {
                Vector3 radial = Ring(i, 24, 1, 0), tangent = Vector3.Cross(Vector3.up, radial);
                for (int t = -1; t <= 1; t++)
                    m.Loop(radial * coil + Vector3.up * (side * at) + tangent * (t * 0.055f), tangent, 0.15f, 0.022f, Copper);
            }
            for (int i = 0; i < 6; i++)
                m.Tube(Ring(i, 6, coil, side * at), Ring(i, 6, 0.9f, side * 1.42f), 0.05f, Hull);
        }
        // Солнце и два наклонных удерживающих обруча.
        const float sun = ReactorSun;
        const int steps = 20;
        var ball = new float[(steps + 1) * 2];
        for (int i = 0; i <= steps; i++)
        {
            float a = i / (float)steps * Mathf.PI;
            ball[i * 2] = Mathf.Max(Mathf.Sin(a) * sun, 0.005f);
            ball[i * 2 + 1] = Mathf.Cos(a) * sun;
        }
        m.Turn(Lamp, 48, ball);
        m.Loop(Vector3.zero, new Vector3(0.45f, 1, 0), 0.82f, 0.025f, Copper);
        m.Loop(Vector3.zero, new Vector3(-0.45f, 1, 0), 0.88f, 0.025f, Copper);
        // Силовые стойки: держат барабаны, по ним же идёт поверхность для навесных панелей.
        for (int i = 0; i < 12; i++)
        {
            m.Tube(Ring(i + 0.5f, 12, 1.8f, 2.8f), Ring(i + 0.5f, 12, 1.8f, -2.8f), i % 2 == 0 ? 0.07f : 0.035f,
                i % 2 == 0 ? Hull : Frame);
        }
        for (int side = -1; side <= 1; side += 2) m.Torus(side * 1.45f, 1.8f, 0.05f, Frame);

        for (int i = 0; i < 6; i++) m.WindowCoil(i);
        for (int side = -1; side <= 1; side += 2)
        {
            m.ReactorFeeds(side);
            for (int bay = 0; bay < 12; bay++) m.ReactorBay(bay, side);
        }
        // Обводные трубы - только вдоль толстых стоек: солнце они не закрывают.
        for (int i = 0; i < 6; i++)
            for (int k = -1; k <= 1; k += 2)
            {
                float a = i * 2 + 0.5f + k * 0.18f;
                m.Pipe(k < 0 ? Copper : Hull, 0.028f, Ring(a, 12, 1.63f, 1.6f), Ring(a, 12, 1.74f, 1.4f), Ring(a, 12, 1.76f, 0.9f),
                    Ring(a, 12, 1.76f, 0), Ring(a, 12, 1.76f, -0.9f), Ring(a, 12, 1.74f, -1.4f), Ring(a, 12, 1.63f, -1.6f));
            }
        return m;
    }

    // Тело вращения верхнего барабана или его зеркало снизу. Порядок точек у зеркала обратный: до 2026-12-23 менялся только
    // знак высоты, нормали смотрели внутрь, и нижний барабан в игре был вывернут наизнанку.
    private void Mirrored(int side, int material, int sides, params float[] profile)
    {
        if (side < 0)
        {
            var mirror = new float[profile.Length];
            for (int i = 0; i < profile.Length; i += 2)
            {
                mirror[profile.Length - 2 - i] = profile[i];
                mirror[profile.Length - 1 - i] = -profile[i + 1];
            }
            profile = mirror;
        }
        Turn(material, sides, profile);
    }

    // Плоская катушка лицом наружу, верх и низ скруглены. Радиус 1,51: внутри горизонтальные катушки (до 1,37), снаружи
    // стойки (от 1,73).
    private void WindowCoil(int i)
    {
        Vector3 outward = Ring(i, 6, 1, 0), side = Vector3.Cross(Vector3.up, outward), middle = outward * 1.51f;
        const float half = 0.58f, straight = 0.62f;
        // Обход от верхней точки: стык концов трубы закрыт верхней клеммной коробкой.
        var path = new List<Vector3>();
        for (int k = 0; k <= 12; k++)
        {
            float a = Mathf.PI * (0.5f + k / 6f), up = k > 3 && k < 9 ? -straight : straight;
            // Боковые точки двойные: конец одной дуги и начало другой, между ними прямой участок.
            if (k == 9) path.Add(middle + side * half - Vector3.up * straight);
            path.Add(middle + side * (Mathf.Cos(a) * half) + Vector3.up * (up + Mathf.Sin(a) * half));
            if (k == 3) path.Add(middle - side * half - Vector3.up * straight);
        }
        Vector3[] points = path.ToArray();
        Pipe(Frame, 0.065f, points);
        Winding(points, 0.1f, 0.26f, 0.22f);
        for (int s = -1; s <= 1; s += 2)
        {
            Vector3 end = middle + Vector3.up * (s * (straight + half));
            Tube(end, outward * 1.5f + Vector3.up * (s * 1.62f), 0.06f, Hull);
            Box(Ceramic, end, outward, new Vector3(0.3f, 0.26f, 0.26f));
        }
    }

    // Обмотка вдоль пути трубы: тройки витков через step метров, у концов skip метров голые.
    private void Winding(Vector3[] points, float r, float step, float skip)
    {
        float total = 0;
        for (int i = 1; i < points.Length; i++) total += (points[i] - points[i - 1]).magnitude;
        int groups = Mathf.RoundToInt((total - skip * 2) / step);
        for (int k = 0; k <= groups; k++)
            for (int t = -1; t <= 1; t++)
            {
                float left = skip + (total - skip * 2) * k / groups + t * 0.05f;
                int s = 0;
                while (s < points.Length - 2 && left > (points[s + 1] - points[s]).magnitude)
                {
                    left -= (points[s + 1] - points[s]).magnitude;
                    s++;
                }
                float u = left / (points[s + 1] - points[s]).magnitude;
                Vector3 c = Spline(points, s, u), along = Spline(points, s, u + 0.01f) - Spline(points, s, u - 0.01f);
                Loop(c, along, r, 0.019f, Copper);
            }
    }

    // Коллекторы гелия и тока у барабана и вводы от них ко всем катушкам, как питающие линии ИТЭР.
    private void ReactorFeeds(int side)
    {
        Torus(side * 1.6f, 1.63f, 0.055f, Hull);
        Torus(side * 1.5f, 1.5f, 0.03f, Copper);
        for (int i = 0; i < 6; i++)
        {
            for (int k = -1; k <= 1; k += 2)
            {
                float a = i + k * 0.2f;
                Pipe(k < 0 ? Hull : Copper, k < 0 ? 0.032f : 0.022f, Ring(a, 6, 1.63f, side * 1.6f), Ring(i + k * 0.3f, 6, 1.68f, side * 1.45f),
                    Ring(i + k * 0.3f, 6, 1.62f, side * 1.26f), Ring(a, 6, 1.51f, side * 1.08f));
            }
            Pipe(Hull, 0.035f, Ring(i + 0.38f, 6, 1.5f, side * 1.5f), Ring(i + 0.38f, 6, 1.42f, side * 1.3f),
                Ring(i + 0.42f, 6, 1.28f, side * 1.12f), Ring(i + 0.42f, 6, 1.22f, side * 0.85f));
        }
    }

    // Отсек барабана между стойками: клеммный шкаф, пара магистралей с сильфоном или змеевик, по очереди. Не дальше 1,875 м
    // от оси: на эту поверхность вешают неподвижные радиаторы.
    private void ReactorBay(int bay, int side)
    {
        Vector3 outward = Ring(bay, 12, 1, 0), across = Vector3.Cross(Vector3.up, outward);
        Vector3 At(float r, float x, float y) => outward * r + across * x + Vector3.up * (side * y);
        // Сдвиг на отсек: шкафы сверху и снизу не стоят друг над другом.
        int kind = (bay + (side < 0 ? 1 : 0)) % 3;
        if (kind == 0)
        {
            Box(Hull, At(1.72f, 0, 2.2f), outward, new Vector3(0.5f, 0.46f, 0.2f));
            for (int k = -1; k <= 1; k++)
            {
                Box(Frame, At(1.825f, 0, 2.2f) - Vector3.up * (0.02f + k * 0.07f), outward, new Vector3(0.38f, 0.03f, 0.03f));
                Box(Lamp, At(1.825f, k * 0.09f, 2.2f) + Vector3.up * 0.16f, outward, new Vector3(0.045f, 0.03f, 0.02f));
                Pipe(k == 0 ? Frame : Copper, 0.022f, At(1.74f, k * 0.13f, 2.0f), At(1.8f, k * 0.15f, 1.86f), At(1.77f, k * 0.1f, 1.72f),
                    At(1.63f, k * 0.08f, 1.6f));
            }
        }
        else if (kind == 1)
        {
            for (int k = -1; k <= 1; k += 2)
            {
                float x = k * 0.12f;
                Pipe(k < 0 ? Hull : Copper, k < 0 ? 0.055f : 0.035f, At(1.74f, x, 2.8f), At(1.79f, x, 2.55f), At(1.79f, x, 2.2f),
                    At(1.79f, x, 1.85f), At(1.72f, x, 1.68f), At(1.63f, x, 1.6f));
            }
            for (int k = 0; k < 6; k++) Loop(At(1.79f, -0.12f, 2.08f + k * 0.05f), Vector3.up, 0.055f, 0.022f, Frame);
        }
        else
        {
            var path = new List<Vector3> { At(1.62f, -0.24f, 2.42f) };
            for (int row = 0; row < 5; row++)
                for (int k = -1; k <= 1; k += 2) path.Add(At(1.76f, 0.22f * k * (row % 2 == 0 ? 1 : -1), 2.42f - row * 0.11f));
            path.Add(At(1.63f, 0.2f, 1.6f));
            Pipe(Copper, 0.026f, path.ToArray());
        }
    }

    // ---------- простые тела ----------

    private static Vector3 Ring(float i, int n, float r, float y)
    {
        float a = i / n * Mathf.PI * 2;
        return new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
    }

    // Диск крепления с керамическим краем: верх на высоте top. Радиус 1,25 - стык 2,5 м.
    private void Disc(float top, float r, float thick)
    {
        Turn(Ceramic, 48, r - 0.02f, top - 0.03f, r - 0.02f, top - thick + 0.03f);
        Turn(Hull, 48, 0.02f, top, r - 0.05f, top, r - 0.02f, top - 0.03f);
        Turn(Hull, 48, r - 0.02f, top - thick + 0.03f, r - 0.05f, top - thick, 0.02f, top - thick);
        for (int i = 0; i < 16; i++)
        {
            Vector3 outward = Ring(i, 16, 1, 0);
            Box(Frame, outward * (r - 0.02f) + Vector3.up * (top - thick / 2), outward, new Vector3(0.09f, thick * 0.7f, 0.04f));
        }
    }

    // Тело вращения по точкам (радиус, высота) сверху вниз по наружной стороне; обратный ход даёт внутреннюю. Каждый
    // отрезок профиля со своими вершинами: кромки получаются чёткими. Мало граней (16) - гранёное и плоское.
    private void Turn(int material, int sides, params float[] profile)
    {
        bool flat = sides <= 16;
        for (int k = 0; k + 3 < profile.Length; k += 2)
        {
            float r0 = profile[k], y0 = profile[k + 1], r1 = profile[k + 2], y1 = profile[k + 3];
            var slope = new Vector2(y0 - y1, r1 - r0).normalized;
            for (int i = 0; i < sides; i++)
            {
                int start = _v.Count;
                for (int j = 0; j < 2; j++)
                {
                    float a = (i + j) / (float)sides * Mathf.PI * 2, na = flat ? (i + 0.5f) / sides * Mathf.PI * 2 : a;
                    var n = new Vector3(Mathf.Cos(na) * slope.x, slope.y, Mathf.Sin(na) * slope.x);
                    Vertex(new Vector3(Mathf.Cos(a) * r0, y0, Mathf.Sin(a) * r0), n, new Vector2(a * Mathf.Max(r0, r1), y0));
                    Vertex(new Vector3(Mathf.Cos(a) * r1, y1, Mathf.Sin(a) * r1), n, new Vector2(a * Mathf.Max(r0, r1), y1));
                }
                Face(material, start, start + 1, start + 3);
                Face(material, start, start + 3, start + 2);
            }
        }
    }

    private void Torus(float y, float big, float small, int material) => Loop(Vector3.up * y, Vector3.up, big, small, material);

    private void Loop(Vector3 c, Vector3 axis, float big, float small, int material)
    {
        Frame3(axis.normalized, out Vector3 u, out Vector3 w);
        int around = big > 0.4f ? 64 : 16, across = small > 0.05f ? 12 : 6;
        int start = _v.Count;
        for (int i = 0; i <= around; i++)
        {
            float a = i / (float)around * Mathf.PI * 2;
            Vector3 radial = u * Mathf.Cos(a) + w * Mathf.Sin(a);
            for (int k = 0; k <= across; k++)
            {
                float b = k / (float)across * Mathf.PI * 2;
                Vector3 n = radial * Mathf.Cos(b) + axis.normalized * Mathf.Sin(b);
                Vertex(c + radial * big + n * small, n, new Vector2(a * big, b * small));
            }
        }
        for (int i = 0; i < around; i++)
            for (int k = 0; k < across; k++)
            {
                int p = start + i * (across + 1) + k, q = p + across + 1;
                Face(material, p, q, q + 1);
                Face(material, p, q + 1, p + 1);
            }
    }

    private void Tube(Vector3 a, Vector3 b, float r, int material)
    {
        Vector3 axis = (b - a).normalized;
        Frame3(axis, out Vector3 u, out Vector3 w);
        const int sides = 12;
        int start = _v.Count;
        for (int i = 0; i <= sides; i++)
        {
            float t = i / (float)sides * Mathf.PI * 2;
            Vector3 d = u * Mathf.Cos(t) + w * Mathf.Sin(t);
            Vertex(a + d * r, d, new Vector2(t * r, 0));
            Vertex(b + d * r, d, new Vector2(t * r, (b - a).magnitude));
        }
        for (int i = 0; i < sides; i++)
        {
            int k = start + i * 2;
            Face(material, k, k + 1, k + 3);
            Face(material, k, k + 3, k + 2);
        }
        // Заглушки: без них трубы и баллоны с торца пустые.
        foreach (Vector3 end in new[] { a, b })
        {
            Vector3 n = end == a ? -axis : axis;
            int centre = Vertex(end, n, Vector2.zero);
            for (int i = 0; i <= sides; i++)
            {
                float t = i / (float)sides * Mathf.PI * 2;
                Vector3 d = (u * Mathf.Cos(t) + w * Mathf.Sin(t)) * r;
                Vertex(end + d, n, new Vector2(Vector3.Dot(d, u), Vector3.Dot(d, w)));
                if (i > 0) Face(material, centre, centre + i, centre + i + 1);
            }
        }
    }

    // Повторяемый разброс 0..1: картинка и игра должны дать одну и ту же обвязку.
    private static float Rough(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + 4.1f) * 437.585f, 1);

    private void Ball(Vector3 c, float r, int material)
    {
        const int around = 24, down = 12;
        int start = _v.Count;
        for (int i = 0; i <= down; i++)
            for (int k = 0; k <= around; k++)
            {
                float a = i / (float)down * Mathf.PI, b = k / (float)around * Mathf.PI * 2;
                var n = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                Vertex(c + n * r, n, new Vector2(b * r, -a * r));
            }
        for (int i = 0; i < down; i++)
            for (int k = 0; k < around; k++)
            {
                int p = start + i * (around + 1) + k, q = p + around + 1;
                if (i < down - 1) Face(material, p, q, q + 1);
                if (i > 0) Face(material, p, q + 1, p + 1);
            }
    }

    // Точка сплайна Катмулла - Рома на отрезке s, t от 0 до 1. Общая у трубы и обмотки: витки сидят точно на трубе.
    private static Vector3 Spline(Vector3[] points, int s, float t)
    {
        Vector3 p1 = points[s], p2 = points[s + 1], p0 = s > 0 ? points[s - 1] : p1 * 2 - p2;
        Vector3 p3 = s + 2 < points.Length ? points[s + 2] : p2 * 2 - p1;
        return 0.5f * (2 * p1 + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * (t * t) + (3 * p1 - p0 - 3 * p2 + p3) * (t * t * t));
    }

    // Гнутая труба через точки (сплайн Катмулла - Рома). Поперечные оси переносятся вдоль пути: на изгибах труба не
    // перекручивается. Торцов нет, концы должны уходить внутрь других тел.
    private void Pipe(int material, float r, params Vector3[] points)
    {
        const int steps = 5;
        int sides = r > 0.03f ? 10 : 6, last = (points.Length - 1) * steps;
        var path = new Vector3[last + 1];
        for (int i = 0; i <= last; i++)
        {
            int s = Mathf.Min(i / steps, points.Length - 2);
            path[i] = Spline(points, s, i / (float)steps - s);
        }
        Vector3 u = Vector3.zero;
        float length = 0;
        int start = _v.Count;
        for (int i = 0; i <= last; i++)
        {
            Vector3 along = (path[Mathf.Min(i + 1, last)] - path[Mathf.Max(i - 1, 0)]).normalized;
            if (i == 0) Frame3(along, out u, out _);
            else length += (path[i] - path[i - 1]).magnitude;
            u = (u - along * Vector3.Dot(u, along)).normalized;
            Vector3 w = Vector3.Cross(along, u);
            for (int k = 0; k <= sides; k++)
            {
                float a = k / (float)sides * Mathf.PI * 2;
                Vector3 n = u * Mathf.Cos(a) + w * Mathf.Sin(a);
                Vertex(path[i] + n * r, n, new Vector2(a * r, length));
            }
        }
        for (int i = 0; i < last; i++)
            for (int k = 0; k < sides; k++)
            {
                int p = start + i * (sides + 1) + k, q = p + sides + 1;
                Face(material, p, q, q + 1);
                Face(material, p, q + 1, p + 1);
            }
    }

    // size: ширина по касательной, высота, толщина по outward.
    private void Box(int material, Vector3 c, Vector3 outward, Vector3 size)
    {
        Vector3 z = outward.normalized * (size.z / 2), y = Vector3.up * (size.y / 2);
        Vector3 x = Vector3.Cross(Vector3.up, outward).normalized * (size.x / 2);
        Side(material, c + z, x, y);
        Side(material, c - z, x, -y);
        Side(material, c + x, z, y);
        Side(material, c - x, z, -y);
        Side(material, c + y, x, z);
        Side(material, c - y, x, -z);

        void Side(int mat, Vector3 middle, Vector3 a, Vector3 b)
        {
            Vector3 n = (middle - c).normalized;
            float w = a.magnitude * 2, h = b.magnitude * 2;
            int i = Vertex(middle - a - b, n, Vector2.zero);
            Vertex(middle + a - b, n, new Vector2(w, 0));
            Vertex(middle + a + b, n, new Vector2(w, h));
            Vertex(middle - a + b, n, new Vector2(0, h));
            Face(mat, i, i + 1, i + 2);
            Face(mat, i, i + 2, i + 3);
        }
    }

    private static void Frame3(Vector3 axis, out Vector3 u, out Vector3 v)
    {
        u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        v = Vector3.Cross(axis, u).normalized;
    }

    private int Vertex(Vector3 p, Vector3 n, Vector2 uv)
    {
        _v.Add(p);
        _n.Add(n);
        _uv.Add(uv);
        return _v.Count - 1;
    }

    // Обход подбирается по нормали, как в ShipModel.
    private void Face(int material, int a, int b, int c)
    {
        if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), _n[a] + _n[b] + _n[c]) < 0)
        {
            int s = b;
            b = c;
            c = s;
        }
        _t[material].Add(a);
        _t[material].Add(b);
        _t[material].Add(c);
    }
}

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
                pixels[y * size + x] = new Color(color.r * tone, color.g * tone, color.b * tone, Gloss[material]);
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    // ---------- двигатель ----------

    public static PartModel Drive()
    {
        var m = new PartModel();
        // Три диска крепления, как у кормы.
        for (int i = 0; i < 3; i++) m.Disc(-i * 0.19f, 1.25f, 0.13f);
        m.Turn(Frame, 40, 0.55f, -0.1f, 0.55f, -0.6f);
        m.Turn(Frame, 40, 0.34f, -0.55f, 0.34f, -2.05f);
        for (int i = 0; i < 7; i++) m.Torus(-0.68f - i * 0.19f, 0.6f, 0.085f, Copper);
        m.Torus(-0.55f, 0.72f, 0.1f, Frame);
        m.Torus(-1.98f, 0.72f, 0.1f, Frame);
        for (int i = 0; i < 8; i++) m.Tube(Ring(i, 8, 0.82f, -0.48f), Ring(i, 8, 0.82f, -2.05f), 0.04f, Hull);
        // Сопло: раструб с медной кромкой и два пояса, внутри тёмное.
        m.Turn(Frame, 48, 0.36f, -2.02f, 1.05f, -2.95f, 1.0f, -2.95f, 0.3f, -2.1f, 0.02f, -2.1f);
        m.Torus(-2.95f, 1.03f, 0.06f, Copper);
        m.Torus(-2.45f, 0.69f, 0.03f, Hull);
        m.Torus(-2.7f, 0.87f, 0.03f, Hull);
        // Три кольца с обмотками, каждое следующее шире, и тяги к ним.
        float[] y = { -2.2f, -2.65f, -3.1f }, r = { 1.0f, 1.25f, 1.5f };
        for (int ring = 0; ring < 3; ring++)
        {
            m.Torus(y[ring], r[ring], 0.085f, Frame);
            m.Torus(y[ring], r[ring] + 0.11f, 0.025f, Copper);
            for (int i = 0; i < 16; i++)
            {
                Vector3 radial = Ring(i, 16, 1, 0), tangent = Vector3.Cross(Vector3.up, radial);
                for (int t = -1; t <= 1; t++)
                    m.Loop(radial * r[ring] + Vector3.up * y[ring] + tangent * (t * 0.045f), tangent, 0.115f, 0.017f, Copper);
            }
        }
        for (int i = 0; i < 8; i++)
        {
            Vector3 from = Ring(i + 0.5f, 8, 0.95f, -0.45f);
            for (int ring = 0; ring < 3; ring++)
            {
                Vector3 to = Ring(i + 0.5f, 8, r[ring] + 0.05f, y[ring]);
                m.Tube(from, to, i % 2 == 0 ? 0.045f : 0.025f, i % 2 == 0 ? Hull : Frame);
                from = to;
            }
        }
        return m;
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

    // Диаметр 3,75 м, длина 6 м. «Маленькое солнце в бочке» (описание детали): два барабана по краям, между ними открытая
    // камера, где солнце видно сбоку между двумя катушками.
    public static PartModel Reactor()
    {
        var m = new PartModel();
        m.Disc(3f, 1.875f, 0.22f);
        m.Disc(-2.78f, 1.875f, 0.22f);
        for (int side = -1; side <= 1; side += 2)
        {
            m.Turn(Ceramic, 64, 1.66f, side * 2.8f, 1.66f, side * 1.8f);
            m.Turn(Hull, 64, 1.66f, side * 1.8f, 1.4f, side * 1.45f, 0.55f, side * 1.38f, 0.02f, side * 1.38f);
            m.Torus(side * 2.55f, 1.68f, 0.07f, Frame);
            m.Torus(side * 2.2f, 1.68f, 0.05f, Copper);
            m.Torus(side * 1.82f, 1.68f, 0.07f, Frame);
            // Подвес солнца: горловина из барабана.
            m.Turn(Frame, 40, 0.42f, side * 1.4f, 0.2f, side * 0.95f, 0.2f, side * 0.6f);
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
        const float sun = 0.62f;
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
        return m;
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

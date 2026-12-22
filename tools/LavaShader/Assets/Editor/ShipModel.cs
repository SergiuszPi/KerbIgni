using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Звездолёт развалин: сетка и форма для столкновений строятся кодом. Вид утверждён автором 2026-12-22 по картинкам
/// ShipShots. Файл один на двоих: плагин подключает его ссылкой из KerbIgni.Plugin.csproj, чтобы картинки и игра не
/// разъезжались, поэтому здесь только C# 7.3 и типы UnityEngine из CoreModule.
/// Оси: z - к носу, y - вверх, метры. Земля под кораблём на ровном месте - y = -Lift.
/// </summary>
public sealed class ShipModel
{
    // Виды материала шейдера KerbIgni/Ship.
    private const int Hull = 0, Frame = 1, Copper = 2, Glow = 3, Sand = 4, Deck = 5, Lamp = 7, Ceramic = 8;

    // Пятно корабля на земле вместе с двигателями и площадка на спине: по ним плагин сажает модель и переносит аппарат.
    public const float Back = -99, Front = Nose, HalfSpan = HalfWidth, DeckY = AxisY + HalfHeight + 0.9f, DeckZ = 24;

    private const float AxisY = 3.6f, Radius = 7.2f, Stern = -70, Nose = 82, BreakFrom = -13, BreakTo = -3;

    // 2026-12-22: ширина 80 м при длине 160 и высоте над землёй около 9-12 м, по подписям на картинке автора. Был
    // круг радиусом 7,2 м, и корабль выглядел трубой.
    private const float HalfWidth = 40, HalfHeight = 8.6f;

    private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
    private readonly List<Vector2> _uv = new List<Vector2>();
    private readonly List<Color> _c = new List<Color>();
    private readonly List<int> _t = new List<int>();
    public readonly List<Vector3> HaloVertices = new List<Vector3>();
    public readonly List<Color> HaloColors = new List<Color>();
    public readonly List<int> HaloTriangles = new List<int>();
    private readonly System.Random _random = new System.Random(2212);

    public int TriangleCount => _t.Count / 3;

    // Твёрдое внутри корабля: по четыре вершины на грань. Набирается при постройке (палуба, переборки, пульты, баки,
    // постамент), потому что пульты стоят по случайным местам. 2026-12-22: твёрдой была только обшивка, и кербонавт
    // проваливался сквозь пол.
    private readonly List<Vector3> _solid = new List<Vector3>();
    private bool _inside;

    private void Solid(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        _solid.Add(a); _solid.Add(b); _solid.Add(c); _solid.Add(d);
    }

    private void SolidBox(Vector3 center, Vector3 right, Vector3 up, Vector3 size)
    {
        Vector3 x = right * size.x / 2, y = up * size.y / 2, z = Vector3.Cross(right, up).normalized * size.z / 2;
        // У тонких плиток пола хватает верхней грани: их тысячи.
        Solid(center + y - x - z, center + y + x - z, center + y + x + z, center + y - x + z);
        if (size.y < 0.3f) return;
        foreach (Vector3 side in new[] { x, -x, z, -z })
        {
            Vector3 along = side == x || side == -x ? z : x;
            Solid(center + side - y - along, center + side - y + along, center + side + y + along, center + side + y - along);
        }
    }

    private void SolidPrism(Vector3 a, Vector3 b, float r)
    {
        Frame3((b - a).normalized, out Vector3 side, out Vector3 up);
        for (int i = 0; i < 8; i++)
        {
            float p = i * Mathf.PI / 4, q = (i + 1) * Mathf.PI / 4;
            Vector3 m = (side * Mathf.Cos(p) + up * Mathf.Sin(p)) * r, n = (side * Mathf.Cos(q) + up * Mathf.Sin(q)) * r;
            Solid(a + m, a + n, b + n, b + m);
            Solid(a, a + m, a + n, a);
            Solid(b, b + m, b + n, b);
        }
    }

    // Облегчённый вариант для игры: те же части, но клетки обшивки крупнее, а у труб и колец меньше граней.
    public static bool Lite;

    // Высота земли под точкой (x, z) в осях корабля. Плагин ставит свою по рельефу перед постройкой; в предпросмотре земля
    // ровная. 2026-12-22: наносы и обломки лежали на y = 0, и на неровном месте корабль местами висел над землёй.
    public static Func<float, float, float> Ground;
    private static float GroundAt(float x, float z) => Ground == null ? -Lift : Ground(x, z);

    // Насколько корабль поднят над землёй, м. 2026-12-22: ось y = 0 лежала на земле, днище уходило на 5 м вглубь, и
    // корпус казался зарытым (снимок автора). Поднимается только корабль: то, что лежит на земле, берёт GroundAt.
    public const float Lift = 3;

    private static int Sides(int full, int least) => Lite ? Mathf.Max(least, full * 2 / 5) : full;

    public static ShipModel Build()
    {
        var s = new ShipModel();
        s.Skin();
        s.Skeleton();
        s.Outside();
        s._inside = true;
        s.Interior();
        s._inside = false;
        s.Drive();
        s.DeckPad();
        s.Debris();
        s.Drifts();
        return s;
    }

    public Mesh ToMesh()
    {
        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = "ship" };
        mesh.SetVertices(_v);
        mesh.SetNormals(_n);
        mesh.SetUVs(0, _uv);
        mesh.SetColors(_c);
        mesh.SetTriangles(_t, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }

    private float Next() => (float)_random.NextDouble();
    private float Range(float a, float b) => a + (b - a) * Next();

    // ---------- обводы ----------

    private static float Profile(float z)
    {
        if (z > 34)
        {
            float t = (z - 34) / (Nose - 34);
            return Mathf.Max(0.15f, Radius * Mathf.Pow(Mathf.Max(0, 1 - Mathf.Pow(t, 1.65f)), 0.82f));
        }
        if (z < -40) return Radius - 1.7f * Mathf.SmoothStep(0, 1, (-40 - z) / (-40 - Stern));
        return Radius;
    }

    private static Vector3 Broken(Vector3 p)
    {
        if (p.z > (BreakFrom + BreakTo) / 2) return p;
        const float yaw = 0.05f, roll = 0.012f;
        float dz = p.z - BreakFrom, x = p.x, y = p.y - AxisY;
        float cx = x * Mathf.Cos(roll) - y * Mathf.Sin(roll), cy = x * Mathf.Sin(roll) + y * Mathf.Cos(roll);
        return new Vector3(cx + 0.9f - dz * Mathf.Sin(yaw), cy + AxisY - 0.35f, BreakFrom + dz * Mathf.Cos(yaw) + cx * Mathf.Sin(yaw));
    }

    // Полуоси сечения на этом z; r меньше Profile(z) - отступ внутрь в метрах.
    private static float Wide(float z, float inset) => Mathf.Max(0.3f, Profile(z) / Radius * HalfWidth - inset);
    private static float Tall(float z, float inset) => Mathf.Max(0.2f, Profile(z) / Radius * HalfHeight - inset);

    private static Vector3 Polar(float z, float angle, float r)
    {
        float inset = Profile(z) - r;
        return new Vector3(Mathf.Cos(angle) * Wide(z, inset), AxisY + Mathf.Sin(angle) * Tall(z, inset), z);
    }

    private static Vector3 Normal(float z, float angle)
        => new Vector3(Mathf.Cos(angle) / Wide(z, 0), Mathf.Sin(angle) / Tall(z, 0), 0).normalized;

    private static Vector3 Circle(float x, float z, float angle, float r)
        => new Vector3(x + Mathf.Cos(angle) * r, AxisY + Mathf.Sin(angle) * r, z);

    // Длина дуги сечения от угла 0: по ней ложатся швы, иначе на плоском эллипсе листы растянуло бы.
    private static float[] _arc;

    private static float Arc(float angle)
    {
        const int n = 720;
        if (_arc == null)
        {
            _arc = new float[n + 1];
            for (int i = 1; i <= n; i++)
            {
                float a = (i - 0.5f) / n * Mathf.PI * 2, x = Mathf.Sin(a) * HalfWidth, y = Mathf.Cos(a) * HalfHeight;
                _arc[i] = _arc[i - 1] + Mathf.Sqrt(x * x + y * y) * Mathf.PI * 2 / n;
            }
        }
        float t = angle / (Mathf.PI * 2) * n;
        int k = Mathf.Clamp((int)t, 0, n - 1);
        return Mathf.LerpUnclamped(_arc[k], _arc[k + 1], t - k);
    }

    private static float Noise(Vector3 p)
    {
        int x = Mathf.FloorToInt(p.x), y = Mathf.FloorToInt(p.y), z = Mathf.FloorToInt(p.z);
        float u = Mathf.SmoothStep(0, 1, p.x - x), v = Mathf.SmoothStep(0, 1, p.y - y), w = Mathf.SmoothStep(0, 1, p.z - z);
        Func<int, int, int, float> g = (a, b, c) =>
        {
            uint h = unchecked((uint)(a * 374761393 + b * 668265263 + c * 1440662683));
            h = unchecked((h ^ (h >> 13)) * 1274126177);
            return (h & 1023) / 1023f;
        };
        return Mathf.Lerp(
            Mathf.Lerp(Mathf.Lerp(g(x, y, z), g(x + 1, y, z), u), Mathf.Lerp(g(x, y + 1, z), g(x + 1, y + 1, z), u), v),
            Mathf.Lerp(Mathf.Lerp(g(x, y, z + 1), g(x + 1, y, z + 1), u), Mathf.Lerp(g(x, y + 1, z + 1), g(x + 1, y + 1, z + 1), u), v), w);
    }

    // Насколько разрушено место: выше 1 - обшивки нет.
    private static float Damage(float z, float angle)
    {
        Vector3 p = Polar(z, angle, Profile(z));
        float d = Noise(p * 0.23f) * 0.9f + Noise(p * 0.7f + Vector3.one * 9) * 0.45f;
        float up = Mathf.Sin(angle), side = Mathf.Cos(angle);
        d += 0.55f * Blob(z, 46, 14) * Mathf.Clamp01(side * 2f) * Mathf.Clamp01(up * 1.6f);
        d += 0.5f * Blob(z, (BreakFrom + BreakTo) / 2, 13);
        d += 0.42f * Blob(z, 9, 9) * Mathf.Clamp01(up * 1.5f - 0.4f) * Mathf.Clamp01(1 - Mathf.Abs(side + 0.45f) * 2);
        d += 0.45f * Blob(z, -46, 9) * Mathf.Clamp01(-side * 1.5f);
        return d;
    }

    private static float Blob(float z, float at, float width) => Mathf.Clamp01(1.3f - Mathf.Abs(z - at) / width);

    // Точка обшивки с вмятинами: одна и та же для всех соседних клеток.
    private static Vector3 SkinPoint(float z, float angle, float inset)
    {
        float r = Profile(z);
        Vector3 p = Polar(z, angle, r);
        float dent = (Noise(p * 0.31f + Vector3.one * 4) - 0.5f) * 0.75f + (Noise(p * 1.1f) - 0.5f) * 0.16f;
        // У дыр край отогнут наружу.
        float bend = Mathf.Clamp01((Damage(z, angle) - 0.86f) / 0.18f);
        return Polar(z, angle, r + dent + bend * bend * (0.2f + 0.9f * Noise(p * 1.9f)) - inset);
    }

    // ---------- обшивка ----------

    // Толщина обшивки, м. 2026-12-22: было 0,18 м без торцов, и края дыр выглядели листом бумаги (замечено автором).
    private const float Thick = 0.6f;

    // Больше нуля - здесь дыра. Мелкий шум рвёт край: дыры режутся самой сеткой, а не шейдером, иначе торцу не на чем стоять.
    private static float Gone(float z, float angle)
        => Damage(z, angle) + (Noise(Polar(z, angle, Profile(z)) * 2.3f) - 0.5f) * 0.35f - 1;

    private static bool Broke(float z0) => z0 > BreakFrom - 1.5f && z0 < BreakTo + 0.5f
        && Mathf.Abs(z0 - (BreakFrom + BreakTo) / 2) < 3.2f;

    // Уцелевшие куски клеток обшивки в координатах (z, угол), общие для вида и столкновений, чтобы дыры совпадали.
    // edges - номера вершин куска, от которых до следующей идёт край металла: дыра или разлом.
    private static void Plates(int around, float step, Action<List<Vector2>, List<int>> plate)
    {
        var piece = new List<Vector2>();
        var edges = new List<int>();
        var corner = new Vector2[4];
        var gone = new float[4];
        for (int j = 0; j < Mathf.CeilToInt((Nose - Stern) / step); j++)
        {
            float z0 = Stern + j * step, z1 = Mathf.Min(Nose, z0 + step);
            if (Broke(z0)) continue;
            for (int i = 0; i < around; i++)
            {
                float a0 = i * Mathf.PI * 2 / around, a1 = (i + 1) * Mathf.PI * 2 / around;
                corner[0] = new Vector2(z0, a0); corner[1] = new Vector2(z1, a0);
                corner[2] = new Vector2(z1, a1); corner[3] = new Vector2(z0, a1);
                for (int k = 0; k < 4; k++) gone[k] = Gone(corner[k].x, corner[k].y);
                piece.Clear();
                edges.Clear();
                for (int k = 0; k < 4; k++)
                {
                    int next = (k + 1) % 4;
                    bool here = gone[k] <= 0, there = gone[next] <= 0;
                    if (here)
                    {
                        // Торец у разлома: соседний ряд клеток пропущен.
                        if (there && (k == 1 && Broke(z0 + step) || k == 3 && j > 0 && Broke(z0 - step))) edges.Add(piece.Count);
                        piece.Add(corner[k]);
                    }
                    if (here == there) continue;
                    if (here) edges.Add(piece.Count);
                    piece.Add(Vector2.Lerp(corner[k], corner[next], gone[k] / (gone[k] - gone[next])));
                }
                if (piece.Count > 2) plate(piece, edges);
            }
        }
    }

    private void Skin()
    {
        var outer = new List<int>();
        var inner = new List<int>();
        Plates(Lite ? 150 : 340, Lite ? 1.6f : 0.75f, (piece, edges) =>
        {
            outer.Clear();
            inner.Clear();
            Vector2 middle = Vector2.zero;
            foreach (Vector2 p in piece) middle += p / piece.Count;
            foreach (Vector2 p in piece)
            {
                float z = p.x, a = p.y, damage = Damage(z, a);
                // Пояса из светлой керамики у носа и перед двигателем.
                int kind = (middle.x > 62 && middle.x < 66) || (middle.x > 27 && middle.x < 29.5f)
                    || (middle.x > -62 && middle.x < -58) ? Ceramic : Hull;
                var uv = new Vector2(z, Arc(a));
                // Нормали гладкие по всей обшивке: плоские клетки давали полосы.
                int q = SkinVertex(Broken(SkinPoint(z, a, 0)), z, a, uv, kind, damage);
                outer.Add(q);
                inner.Add(Vertex(Broken(SkinPoint(z, a, Thick)), -_n[q], uv, Frame, Mathf.Clamp01((damage - 0.9f) / 0.1f)));
            }
            for (int k = 2; k < piece.Count; k++)
            {
                Face(outer[0], outer[k - 1], outer[k]);
                Face(inner[0], inner[k - 1], inner[k]);
            }
            Vector3 centre = Broken(SkinPoint(middle.x, middle.y, Thick / 2));
            foreach (int k in edges)
            {
                int next = (k + 1) % piece.Count;
                Vector3 a = _v[outer[k]], b = _v[outer[next]], c = _v[inner[next]], d = _v[inner[k]];
                float wide = (b - a).magnitude;
                Quad(a, b, c, d, (a + b + c + d) / 4 - centre, Frame, 0.55f,
                    Vector2.zero, new Vector2(wide, 0), new Vector2(wide, Thick), new Vector2(0, Thick));
            }
        });
    }

    private int SkinVertex(Vector3 p, float z, float a, Vector2 uv, int kind, float damage)
    {
        const float da = 0.04f, dz = 0.45f;
        Vector3 around = Broken(SkinPoint(z, a + da, 0)) - Broken(SkinPoint(z, a - da, 0));
        Vector3 along = Broken(SkinPoint(Mathf.Min(Nose, z + dz), a, 0)) - Broken(SkinPoint(z - dz, a, 0));
        Vector3 n = Vector3.Cross(around, along).normalized;
        if (Vector3.Dot(n, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0)) < 0) n = -n;
        return Vertex(p, n, uv, kind, Mathf.Clamp01((damage - 0.88f) / 0.12f));
    }

    // ---------- каркас ----------

    private void Skeleton()
    {
        const int n = 120;
        for (float z = Stern; z < Nose - 4; z += 4.2f)
        {
            if (z > BreakFrom + 1 && z < BreakTo - 1) continue;
            float r = Profile(z) - 0.55f;
            bool near = Mathf.Abs(z - (BreakFrom + BreakTo) / 2) < 10;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2 / n, b = (i + 1) * Mathf.PI * 2 / n;
                if (near && Mathf.Sin(a) > 0.1f && Noise(new Vector3(z, i * 0.3f, 0)) > 0.52f) continue;
                // Двутавр: две полки и стенка.
                Beam(Broken(Polar(z, a, r + 0.28f)), Broken(Polar(z, b, r + 0.28f)), 0.42f, 0.09f, Frame);
                Beam(Broken(Polar(z, a, r - 0.28f)), Broken(Polar(z, b, r - 0.28f)), 0.42f, 0.09f, Frame);
                Beam(Broken(Polar(z, a, r)), Broken(Polar(z, b, r)), 0.1f, 0.52f, Frame);
                if (i % 6 == 0) Beam(Broken(Polar(z, a, r - 0.3f)), Broken(Polar(z, a, r - 1.1f)), 0.12f, 0.12f, Frame);
            }
        }
        for (int i = 0; i < 48; i++)
        {
            float a = i * Mathf.PI * 2 / 48;
            for (float z = Stern; z < Nose - 5; z += 2.1f)
            {
                if (z > BreakFrom - 2 && z < BreakTo + 1) continue;
                float z1 = z + 2.1f;
                Beam(Broken(Polar(z, a, Profile(z) - 0.8f)), Broken(Polar(z1, a, Profile(z1) - 0.8f)), 0.2f, 0.28f, Frame);
                // Раскосы.
                if (i % 2 == 0 && Mathf.FloorToInt(z / 4.2f) % 2 == 0)
                    Tube(Broken(Polar(z, a, Profile(z) - 0.9f)), Broken(Polar(z1, a + 0.13f, Profile(z1) - 0.9f)), 0.07f, 5, Frame);
            }
        }
        // Обрывки у разлома: гнутые балки и свисающие кабели.
        foreach (float from in new[] { BreakFrom, BreakTo })
        {
            float dir = from == BreakFrom ? 1 : -1;
            for (int i = 0; i < 90; i++)
            {
                float a = Range(0, Mathf.PI * 2);
                Vector3 p = Polar(from - dir * 0.4f, a, Radius - Range(0.5f, 1.2f));
                if (from == BreakFrom) p = Broken(p);
                Vector3 d = new Vector3(Range(-0.5f, 0.5f), Range(-0.8f, 0.3f), dir);
                float width = Range(0.08f, 0.26f);
                for (int k = 0; k < 3; k++)
                {
                    Vector3 q = p + d.normalized * Range(0.5f, 1.3f);
                    q.y = Mathf.Max(q.y, GroundAt(q.x, q.z) + 0.1f);
                    Beam(p, q, width, width * 0.6f, Frame, 0.7f);
                    p = q;
                    d += new Vector3(Range(-0.5f, 0.5f), Range(-1.0f, 0.3f), 0);
                }
            }
            for (int i = 0; i < 40; i++)
            {
                Vector3 a = Polar(from - dir * Range(0, 4), Range(0.3f, 2.8f), Radius - 0.9f);
                if (from == BreakFrom) a = Broken(a);
                Vector3 b = new Vector3(a.x + Range(-2, 2), Range(0.1f, 2.5f), a.z + dir * Range(0.5f, 3.5f));
                b.y += GroundAt(b.x, b.z);
                Hang(a, b, Range(0.5f, 2), Range(0.035f, 0.09f), i % 4 == 0 ? Copper : Frame);
            }
        }
    }

    // ---------- снаружи ----------

    private void Outside()
    {
        // Мелкие надстройки: люки, коробки, решётки.
        for (int i = 0; i < 1100; i++)
        {
            float z = Range(Stern + 2, 70), a = Range(0.02f, Mathf.PI - 0.02f);
            if (Damage(z, a) > 0.88f) continue;
            if (z > BreakFrom - 2 && z < BreakTo + 2) continue;
            if (z > 11 && z < 37 && Mathf.Abs(Mathf.Cos(a)) < 0.14f) continue;
            Vector3 p = SkinPoint(z, a, -0.02f);
            Vector3 out_ = Normal(z, a);
            Vector3 tangent = Vector3.Cross(out_, Vector3.forward);
            float kind = Next();
            if (kind < 0.55f)
            {
                Vector3 size = new Vector3(Range(0.3f, 2.2f), Range(0.08f, 0.4f), Range(0.3f, 3f));
                Block(Broken(p + out_ * size.y * 0.3f), Turn(tangent, p), Turn(out_, p), size, Next() < 0.3f ? Frame : Hull);
            }
            else if (kind < 0.8f)
            {
                float r = Range(0.3f, 1.1f);
                Tube(Broken(p - out_ * 0.1f), Broken(p + out_ * 0.14f), r, 14, Frame);
                Torus(Broken(p + out_ * 0.15f), Turn(out_, p), r * 0.75f, 0.06f, 16, 6, Hull);
            }
            else
                for (int k = 0; k < 6; k++)
                    Block(Broken(p + out_ * 0.06f + Vector3.forward * (k * 0.3f)), Turn(tangent, p), Turn(out_, p),
                        new Vector3(1.8f, 0.14f, 0.12f), Frame);
        }
        // Трубопроводы вдоль корпуса.
        foreach (float a in new[] { -0.01f, 0.09f, 0.75f, 1.25f, 1.9f, 2.4f, Mathf.PI - 0.06f })
            for (float z = Stern + 3; z < 40; z += 3)
            {
                if (z > BreakFrom - 4 && z < BreakTo + 1) continue;
                if (Damage(z + 1.5f, a) > 0.93f) continue;
                Vector3 p = Polar(z, a, Profile(z) + 0.42f), q = Polar(z + 3, a, Profile(z + 3) + 0.42f);
                Tube(Broken(p), Broken(q), 0.28f, 10, a > 1 && a < 3 ? Copper : Hull);
                Torus(Broken(p), (q - p).normalized, 0.3f, 0.09f, 12, 6, Frame);
            }
    }

    // ---------- нутро ----------

    private void Interior()
    {
        // Палуба с провалами.
        for (float z = Stern + 4; z < 62; z += 1.6f)
            for (float x = -36f; x < 36f; x += 1.35f)
            {
                if (z > BreakFrom - 1 && z < BreakTo + 1) continue;
                if (Mathf.Abs(x) + 0.6f > Wide(z, 1.4f) * 0.93f) continue;
                if (Noise(new Vector3(x * 0.35f, 1, z * 0.22f)) > 0.66f) continue;
                Vector3 p = Broken(new Vector3(x + 0.67f, 2.3f, z + 0.8f));
                Block(p, Vector3.right, Vector3.up, new Vector3(1.3f, 0.14f, 1.55f), Deck);
                if (Mathf.RoundToInt(z / 1.6f) % 4 == 0) Beam(p + Vector3.down * 0.2f - Vector3.right * 0.7f,
                    p + Vector3.down * 0.2f + Vector3.right * 0.7f, 0.2f, 0.3f, Frame);
            }
        // Переборки с круглыми проёмами и рёбрами: по три проёма на ширину.
        foreach (float z in new[] { -38f, -18f, 3f, 24f, 40f, 58f })
        {
            for (float x = -38; x < 38; x += 1.9f)
            {
                float mid = x + 0.95f, edge = Mathf.Abs(mid) / Wide(z, 1f);
                if (edge >= 0.98f || Noise(new Vector3(z, x * 0.21f, 5)) > 0.66f) continue;
                if (Mathf.Abs(mid) < 2.4f || Mathf.Abs(Mathf.Abs(mid) - 19) < 2.4f) continue;
                float top = AxisY + Tall(z, 1f) * Mathf.Sqrt(1 - edge * edge);
                if (top < 2.6f) continue;
                Sheet(Broken(new Vector3(x, 2.3f, z)), Broken(new Vector3(x + 1.9f, 2.3f, z)),
                    Broken(new Vector3(x + 1.9f, top, z)), Broken(new Vector3(x, top, z)), Vector3.forward, Deck);
                Beam(Broken(new Vector3(x, 2.3f, z)), Broken(new Vector3(x, top, z)), 0.18f, 0.4f, Frame);
            }
            foreach (float x in new[] { -19f, 0f, 19f })
                if (Mathf.Abs(x) < Wide(z, 4)) Torus(Broken(new Vector3(x, AxisY + 0.6f, z)), Vector3.forward, 2.4f, 0.22f, 40, 8, Frame);
        }
        // Баки с бандажами и куполами.
        for (int i = 0; i < 3; i++)
            foreach (int side in new[] { -1, 1 })
            {
                if (i == 2 && side > 0) continue;
                float z = -54 + i * 11.5f;
                for (int row = 0; row < 3; row++)
                    Tank(Broken(new Vector3(side * (4f + row * 8.5f), 2.7f, z)), Broken(new Vector3(side * (4f + row * 8.5f), 2.7f, z + 7.5f)), 2.25f);
            }
        Tank(TankFrom, TankTo, 2.25f);
        // Трубы и кабели под потолком.
        for (int i = 0; i < 160; i++)
        {
            float z = Range(Stern + 3, 50), a = Range(0.5f, 2.6f);
            if (z > BreakFrom - 6 && z < BreakTo + 2) continue;
            Vector3 p = Polar(z, a, Profile(z) - 1.1f), q = Polar(z + Range(3, 8), a + Range(-0.12f, 0.12f), Profile(z) - 1.2f);
            if (i % 3 == 0) Hang(Broken(p), Broken(q), Range(0.8f, 3), 0.06f, Frame);
            else Tube(Broken(p), Broken(q), Range(0.09f, 0.28f), 8, i % 4 == 1 ? Copper : Frame);
        }
        // Хранилище чертежей за разломом: постамент, кристалл-накопитель и лампы.
        Vector3 core = new Vector3(0, 2.4f, 6);
        SolidPrism(core, core + Vector3.up * 0.95f, 1.1f);
        Tube(core, core + Vector3.up * 0.9f, 1.1f, 20, Frame);
        Torus(core + Vector3.up * 0.95f, Vector3.up, 0.9f, 0.1f, 32, 8, Copper);
        Tube(core + Vector3.up * 1.0f, core + Vector3.up * 2.6f, 0.28f, 6, Lamp);
        for (int i = 0; i < 4; i++)
        {
            float a = i * Mathf.PI / 2 + 0.7f;
            Vector3 foot = core + new Vector3(Mathf.Cos(a) * 1.7f, 0, Mathf.Sin(a) * 1.7f);
            SolidPrism(foot, foot + Vector3.up * 2.9f, 0.16f);
            Tube(foot, foot + Vector3.up * 2.9f, 0.14f, 8, Hull);
            Block(foot + Vector3.up * 3.0f, Vector3.right, Vector3.up, new Vector3(0.3f, 0.18f, 0.3f), Lamp);
        }
        Halo(core + Vector3.up * 1.8f, 2.4f, new Color(1, 0.65f, 0.25f, 0.22f));
        // Пульты и стойки.
        for (int i = 0; i < 220; i++)
        {
            float z = Range(8, 55), x = (Next() < 0.5f ? -1 : 1) * Range(3f, 30f);
            if (Mathf.Abs(x) > Wide(z, 1.8f) * 0.85f) continue;
            float h = Range(0.6f, 2.8f);
            Block(new Vector3(x, 2.4f + h / 2, z), Vector3.right, Vector3.up, new Vector3(0.8f, h, Range(0.5f, 1.4f)), Frame);
            if (i % 7 == 0) Block(new Vector3(x - Mathf.Sign(x) * 0.42f, 2.4f + h * 0.75f, z), Vector3.right, Vector3.up,
                new Vector3(0.04f, 0.14f, 0.45f), i % 2 == 0 ? Lamp : Glow);
        }
    }

    private void Tank(Vector3 a, Vector3 b, float r)
    {
        Vector3 axis = (b - a).normalized;
        SolidPrism(a, b, r);
        Tube(a, b, r, 32, Ceramic);
        Dome(a, -axis, r, Hull);
        Dome(b, axis, r, Hull);
        for (int i = 0; i <= 4; i++)
            Torus(Vector3.Lerp(a, b, 0.06f + i * 0.22f), axis, r + 0.04f, 0.13f, 40, 8, i % 2 == 0 ? Frame : Copper);
    }

    // ---------- двигатель ----------

    private void Drive()
    {
        SternWall();
        Core(-19, Wear.Torn);
        Core(0, Wear.Light);
        Core(19, Wear.Heavy);
    }

    private void SternWall()
    {
        for (float s = -29; s < 29; s += 1.9f)
        {
            float edge = Mathf.Abs(s + 0.95f) / Wide(Stern, 0.3f);
            if (edge >= 0.98f) continue;
            float h = Tall(Stern, 0.3f) * Mathf.Sqrt(1 - edge * edge);
            // Стенка кормы - по обводу: от нуля она не доставала бы до нижней обшивки.
            Sheet(Broken(new Vector3(s, AxisY - h, Stern)), Broken(new Vector3(s + 1.9f, AxisY - h, Stern)),
                Broken(new Vector3(s + 1.9f, AxisY + h, Stern)), Broken(new Vector3(s, AxisY + h, Stern)), Vector3.back, Deck);
        }
    }

    private Vector3 At(float x, float y, float z) => Broken(new Vector3(x, y, z));

    private enum Wear { Light, Heavy, Torn }

    // Убирает треугольники, начиная с from, центр которых подходит под условие.
    private void Cut(int from, System.Func<Vector3, bool> gone)
    {
        int to = from;
        for (int i = from; i < _t.Count; i += 3)
        {
            if (gone((_v[_t[i]] + _v[_t[i + 1]] + _v[_t[i + 2]]) / 3)) continue;
            for (int j = 0; j < 3; j++) _t[to++] = _t[i + j];
        }
        _t.RemoveRange(to, _t.Count - to);
    }

    // Поворачивает вершины, начиная с from, вокруг pivot и сдвигает на shift.
    private void Move(int from, Vector3 pivot, Quaternion turn, Vector3 shift)
    {
        for (int i = from; i < _v.Count; i++)
        {
            _v[i] = pivot + turn * (_v[i] - pivot) + shift;
            _n[i] = turn * _n[i];
        }
    }

    private void Core(float x, Wear damage)
    {
        const float k = EngineScale;
        // Сдвиг на 5,5 прижимает первый диск к корме: с фермой между ними диски висели в отрыве от корпуса.
        float Z(float z) => EngineZ(z);
        Vector3 P(float z) => At(x, AxisY, Z(z));
        Vector3 axis = (P(-80) - P(-79)).normalized;

        // Диски крепления не выше кормы: у боковых двигателей она 8,8 м над нулём.
        const float disc = 4.9f;
        foreach (float z in new float[] { -76, -78, -80 })
        {
            Cone(P(z), P(z - 0.5f), disc, disc, 64, Ceramic);
            Cone(P(z), P(z + 0.02f), 0.1f, disc, 64, Hull);
            Cone(P(z - 0.52f), P(z - 0.5f), 0.1f, disc, 64, Hull);
            Torus(P(z - 0.25f), axis, disc, 0.22f, 80, 8, Frame);
        }

        bool heavy = damage == Wear.Heavy, torn = damage == Wear.Torn;
        if (torn)
        {
            // Крепление осталось на корме: огрызок вала и оборванные трубы.
            Cone(At(x, AxisY, Stern), P(-81.5f), 1.6f * k, 1.2f * k, 32, Frame);
            for (int i = 0; i < 9; i++)
            {
                float a = i * Mathf.PI * 2 / 9;
                Hang(Broken(Circle(x, Z(-80), a, 2.6f)), Broken(Circle(x + Mathf.Sin(i * 2.3f) * 2.5f, Z(-84 - i % 4 * 2), a, 3.5f + i % 3)),
                    1.2f + i % 3 * 0.8f, 0.14f + i % 2 * 0.1f, i % 2 == 0 ? Copper : Frame);
            }
        }
        int bodyV = _v.Count;
        Tube(torn ? P(-81.5f) : At(x, AxisY, Stern), P(-99), 1.6f * k, 32, Frame);
        int turn = 0;
        for (float z = -82; z >= -98; z -= 1.6f, turn++)
        {
            if (heavy && (turn == 3 || turn == 4 || turn == 8) || damage == Wear.Light && turn == 7) continue;
            int v0 = _v.Count;
            Torus(P(z), axis, 3.2f * k, 0.55f * k, 64, 12, Copper);
            // Витки у пролома перекошены.
            if (heavy && (turn == 2 || turn == 5 || turn == 9))
                Move(v0, P(z), Quaternion.Euler(turn == 5 ? 24 : -14, turn == 2 ? 18 : -9, 0), new Vector3(0, -0.5f, 0));
        }
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI / 4;
            Tube(Broken(Circle(x, Z(-80.8f), a, 3.95f * k)), Broken(Circle(x, Z(-99.2f), a, 3.95f * k)), 0.2f * k, 8, Frame);
        }
        Torus(P(-80.8f), axis, 3.6f * k, 0.5f * k, 64, 10, Frame);
        Torus(P(-99.2f), axis, 3.6f * k, 0.5f * k, 64, 10, Frame);
        // Сопло.
        int nozzleT = _t.Count, nozzleV = _v.Count;
        Cone(P(-99), P(-110), 2.4f * k, 6.2f * k, 64, Frame);
        Torus(P(-110), axis, 6.2f * k, 0.4f * k, 80, 10, Copper);
        for (float t = 0.3f; t < 1; t += 0.3f)
            Torus(P(-99 - 11 * t), axis, (2.4f + 3.8f * t + 0.05f) * k, 0.16f * k, 64, 8, Hull);

        Vector3 mouth = P(-106);
        for (int i = nozzleV; i < _v.Count; i++)
        {
            Vector3 d = _v[i] - mouth;
            float depth = Mathf.Clamp01((d.y + (heavy ? 0 : 1.5f) - (heavy ? 0 : d.x)) / 5);
            _v[i] -= new Vector3(0, depth * (heavy ? 3.2f : torn ? 1.8f : 0.7f), 0);
        }
        if (heavy) Cut(nozzleT, p => Noise(p * 0.45f) > 0.6f && p.y > AxisY - 1);

        // Три кольца с обмотками, каждое следующее шире.
        float[] zs = { -92, -102, -112 };
        float[] radius = { 6.6f * k, 8.2f * k, 9.8f * k };
        for (int ring = 0; ring < 3; ring++)
        {
            Vector3 c = P(zs[ring]);
            int ringT = _t.Count, ringV = _v.Count;
            Torus(c, axis, radius[ring], 0.62f * k, 96, 14, Frame);
            Torus(c, axis, radius[ring] + 0.76f * k, 0.17f * k, 96, 6, Copper);
            Frame3(axis, out Vector3 u, out Vector3 v);
            for (int i = 0; i < 28; i++)
            {
                if (Noise(new Vector3(i * 0.9f, ring * 3 + 5 + x * 0.13f, 2)) > 0.68f) continue;
                float a = i * Mathf.PI * 2 / 28;
                Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a), tangent = -u * Mathf.Sin(a) + v * Mathf.Cos(a);
                for (int t = -1; t <= 1; t++)
                    Torus(c + radial * radius[ring] + tangent * (t * 0.27f * k), tangent, 0.82f * k, 0.105f * k, 18, 6, Copper);
            }
            float Angle(Vector3 p) => Mathf.Atan2(p.y - c.y, p.x - c.x) * Mathf.Rad2Deg;
            bool Between(Vector3 p, float a0, float a1) => Angle(p) > a0 && Angle(p) < a1;
            if (heavy && ring == 2) Cut(ringT, p => Between(p, 25, 180));
            if (heavy && ring == 1)
            {
                Cut(ringT, p => Between(p, 95, 140));
                Move(ringV, c + new Vector3(0, -3, 0), Quaternion.Euler(-19, 8, -13), new Vector3(0, -1.2f, 0));
            }
            if (heavy && ring == 0) Cut(ringT, p => Between(p, 20, 55));
            if (damage == Wear.Light && ring == 2) Cut(ringT, p => Between(p, 55, 92));
            if (torn && ring == 2) Cut(ringT, p => Between(p, 100, 175));
            if (torn && ring == 1) Move(ringV, c, Quaternion.Euler(12, -16, 9), Vector3.zero);
        }
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.PI / 8 + i * Mathf.PI / 4;
            for (int ring = 0; ring < 3; ring++)
            {
                Vector3 p = Broken(ring == 0 ? Circle(x, Z(-80), a, 5.5f * k)
                    : Circle(x, Z(zs[ring - 1]), a, radius[ring - 1] + 0.35f * k));
                Vector3 q = Broken(Circle(x, Z(zs[ring]), a, radius[ring] + 0.35f * k));
                // Продольные тяги у повреждённых мест оборваны и провисли.
                if (heavy && i < 4 && ring > 0) { Hang(p, Vector3.Lerp(p, q, 0.55f) + Vector3.down * (3 + i), 1, 0.25f, Frame); continue; }
                if (damage == Wear.Light && i == 1 && ring == 2) continue;
                Tube(p, q, (i % 2 == 0 ? 0.36f : 0.18f) * k, 10, i % 2 == 0 ? Hull : Frame);
            }
        }
        if (heavy)
        {
            // Выломанный кусок последнего кольца лежит рядом.
            int v0 = _v.Count, t0 = _t.Count;
            Torus(new Vector3(0, 0, 0), Vector3.up, radius[2], 0.62f * k, 96, 14, Frame);
            Cut(t0, p => Mathf.Atan2(p.z, p.x) < 0.4f || Mathf.Atan2(p.z, p.x) > 2.6f);
            Vector3 lies = P(-108) + new Vector3(11, 0, -3);
            lies.y = GroundAt(lies.x, lies.z) + 0.7f;
            Move(v0, Vector3.zero, Quaternion.Euler(9, 55, -7), lies);
        }
        if (torn)
        {
            // Весь двигатель лежит сбоку от кормы, повёрнутый и зарывшийся в пепел.
            Move(bodyV, TornPivot(), TornTurn, TornShift);
        }
    }

    // ---------- площадка ----------

    private void DeckPad()
    {
        const float top = AxisY + HalfHeight;
        Block(new Vector3(0, top + 0.6f, 24), Vector3.right, Vector3.up, new Vector3(9, 0.45f, 22), Deck);
        for (int s = -1; s <= 1; s += 2)
        {
            Beam(new Vector3(s * 4.45f, top + 0.88f, 13), new Vector3(s * 4.45f, top + 0.88f, 35), 0.22f, 0.12f, Copper);
            for (float z = 14; z <= 34; z += 4)
            {
                Tube(new Vector3(s * 3.9f, top + 0.4f, z), new Vector3(s * 4.6f, top - 0.5f, z), 0.2f, 8, Frame);
                Block(new Vector3(s * 4.2f, top + 0.92f, z), Vector3.right, Vector3.up, new Vector3(0.22f, 0.14f, 0.22f), Lamp);
            }
        }
    }

    // Мелочь, что лежит на земле сама по себе: вершины From..To, место и высота земли, по которой она положена. Плагин
    // вблизи пересаживает её по коллайдеру рельефа (RuinsShip.Seat).
    public struct Loose
    {
        public int From, To;
        public float X, Z, Ground;
    }

    public readonly List<Loose> Lying = new List<Loose>();

    private void Lies(int from, float x, float z) => Lying.Add(new Loose { From = from, To = _v.Count, X = x, Z = z, Ground = GroundAt(x, z) });

    // ---------- обломки и пепел ----------

    private void Debris()
    {
        for (int i = 0; i < 1100; i++)
        {
            float z = Range(-96, 88);
            if (i < 200) z = (BreakFrom + BreakTo) / 2 + Range(-12, 12) * Next();
            float side = Next() < 0.5f ? -1 : 1;
            float x = side * (Wide(Mathf.Clamp(z, Stern, Nose), 0) * 0.98f + 17 * Next() * Next());
            if (i < 200) x = Range(-38, 38);
            int from = _v.Count;
            float size = 0.15f + 1.9f * Next() * Next() * Next();
            // Чуть утоплено и без сильного наклона. 2026-12-22: листы и камни в проломе висели в воздухе (снимок автора):
            // меш рельефа отходит от формульной высоты до 0,9 м, а наклонённый лист ещё и задирал край на метр.
            Vector3 c = new Vector3(x, GroundAt(x, z) - size * 0.1f - 0.15f, z);
            Vector3 u = new Vector3(Range(-1, 1), Range(-0.08f, 0.12f), Range(-1, 1)).normalized;
            Vector3 v = Vector3.Cross(u, new Vector3(Range(-0.4f, 0.4f), 1, Range(-0.4f, 0.4f))).normalized;
            if (i % 6 == 0) Beam(c - u * size, c + u * size * Range(0.5f, 1.8f), 0.18f, 0.26f, Frame, 0.6f);
            else
            {
                // Гнутый рваный лист из двух половин.
                Vector3 up = Vector3.Cross(v, u).normalized;
                if (up.y < 0) up = -up;
                Vector3 a = c - u * size - v * size * Range(0.2f, 0.8f), b = c - u * size * Range(0.6f, 1) + v * size * Range(0.3f, 0.9f);
                Vector3 m0 = c + v * size * 0.7f + up * size * 0.28f, m1 = c - v * size * 0.6f + up * size * 0.22f;
                Sheet(a, b, m0, m1, up, i % 5 == 0 ? Ceramic : Hull);
                Vector3 tip = c + u * size * Range(0.6f, 1.3f);
                Sheet(m1, m0, tip + v * size * 0.3f, tip, up, Hull);
            }
            Lies(from, x, z);
        }
        // Камни.
        for (int i = 0; i < 1400; i++)
        {
            float z = Range(-105, 100), x = (Next() < 0.5f ? -1 : 1) * Range(2, 75);
            float size = 0.1f + 0.9f * Next() * Next() * Next();
            int from = _v.Count;
            Rock(new Vector3(x, GroundAt(x, z) - 0.15f, z), size);
            Lies(from, x, z);
        }
    }

    // Наносы вулканического пепла и серного песка вдоль бортов: корабль занесло за долгий срок.
    private void Drifts()
    {
        foreach (int side in new[] { -1, 1 })
        {
            const int along = 120, across = 9;
            Vector3[,] grid = DriftGrid(side, along, across);
            for (int i = 0; i < along; i++)
                for (int k = 0; k < across; k++)
                    Quad(grid[i, k], grid[i + 1, k], grid[i + 1, k + 1], grid[i, k + 1], Vector3.up, Sand, 0,
                        Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
        }
    }

    // Нанос одного борта: от нижней обшивки у края корпуса до земли. Корпус в сечении выпуклый, и у борта он поднят над
    // землёй даже на ровном месте, поэтому верх наноса берётся по обшивке, а низ и ширина - по рельефу. У разлома нанос
    // низкий: там вход.
    private static Vector3[,] DriftGrid(int side, int along, int across)
    {
        // Край у корпуса заведён под днище: при 0,94 нанос рос бы за поднятым бортом и снова закрывал его.
        const float inner = 0.8f;
        var grid = new Vector3[along + 1, across + 1];
        for (int i = 0; i <= along; i++)
        {
            float z = -72 + i * (158f / along);
            float wide = Wide(Mathf.Min(z, Nose), 0);
            float hull = AxisY - Tall(Mathf.Min(z, Nose), 0) * Mathf.Sqrt(1 - inner * inner);
            float shift = z < (BreakFrom + BreakTo) / 2 ? 0.9f - (z - BreakFrom) * 0.055f : 0;
            float from = wide * inner;
            float ground = GroundAt(side * from + shift, z);
            float loose = 2.6f * Noise(new Vector3(z * 0.09f, side * 3, 0)) * Mathf.Clamp01((76 - z) / 12);
            float top = Mathf.Max(ground + 0.4f + loose, hull + 0.5f);
            if (z > BreakFrom - 3 && z < BreakTo + 3) top = ground + 0.4f;
            // К носу и корме нанос сходит на нет: обрезанный на полной высоте торчал клином (снимок предпросмотра 2026-12-22).
            // У острого носа днище поднимается к оси, и нанос за ним вставал клином в 7 м: выше 3,5 м он не растёт.
            top = Mathf.Min(top, ground + 3.5f);
            top = ground + (top - ground) * Mathf.Clamp01((80 - z) / 14) * Mathf.Clamp01((z + 72) / 6);
            float length = 3 + (4 + 2 * Mathf.Max(0, top - ground)) * Mathf.Clamp01((86 - z) / 14) + 2.5f * Noise(new Vector3(z * 0.13f, 7, side));
            for (int k = 0; k <= across; k++)
            {
                float t = k / (float)across;
                float x = side * (from + t * length) + shift;
                float under = GroundAt(x, z);
                float y = under + Mathf.Max(0, top - under) * Mathf.Pow(1 - t, 1.5f)
                    + (Noise(new Vector3(x * 0.9f, 2, z * 0.9f)) - 0.5f) * 0.35f * (1 - t) - 0.2f * t;
                grid[i, k] = new Vector3(x, y, z);
            }
        }
        return grid;
    }

    // ---------- форма для столкновений ----------

    /// <summary>
    /// Грубая невидимая форма: по самой модели (сотни тысяч треугольников) физика считала бы долго, а кербонавт
    /// цеплялся бы за каждый кабель. Оболочка корпуса с разломом и дырами, площадка сверху, двигатели и бак простыми
    /// призмами; обломки и трубы проходятся насквозь. Все грани двусторонние: невыпуклый MeshCollider держит только с
    /// лицевой стороны, и из разлома кербонавт выходил бы сквозь борт.
    /// </summary>
    public static Mesh CollisionMesh(ShipModel model)
    {
        var v = new List<Vector3>();
        var t = new List<int>();
        Action<Vector3, Vector3, Vector3, Vector3> quad = (a, b, c, d) =>
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i, i + 2, i + 1, i, i + 3, i + 2 });
        };
        Action<Vector3, Vector3, float> prism = (a, b, r) =>
        {
            Frame3((b - a).normalized, out Vector3 side, out Vector3 up);
            for (int i = 0; i < 8; i++)
            {
                float p = i * Mathf.PI / 4, q = (i + 1) * Mathf.PI / 4;
                Vector3 m = (side * Mathf.Cos(p) + up * Mathf.Sin(p)) * r, n = (side * Mathf.Cos(q) + up * Mathf.Sin(q)) * r;
                quad(a + m, a + n, b + n, b + m);
                quad(a, a + m, a + n, a);
                quad(b, b + m, b + n, b);
            }
        };

        // Обшивка теми же кусками, что и видимая, с теми же дырами. 2026-12-22: оболочка была сплошной, клетками по
        // 6 м, и кербонавт ходил по воздуху над дырами в крыше (снимки автора).
        Plates(150, 1.6f, (piece, edges) =>
        {
            Vector3 first = Broken(SkinPoint(piece[0].x, piece[0].y, 0));
            for (int k = 2; k < piece.Count; k++)
                quad(first, Broken(SkinPoint(piece[k - 1].x, piece[k - 1].y, 0)), Broken(SkinPoint(piece[k].x, piece[k].y, 0)), first);
        });
        const int around = 32;
        Vector3 middle = Broken(new Vector3(0, AxisY, Stern));
        for (int i = 0; i < around; i++)
        {
            float a = i * Mathf.PI * 2 / around, b = (i + 1) * Mathf.PI * 2 / around;
            quad(middle, Broken(SkinPoint(Stern, a, 0)), Broken(SkinPoint(Stern, b, 0)), middle);
        }

        // Площадка на спине.
        float top = AxisY + HalfHeight + 0.82f;
        Vector3 p00 = new Vector3(-4.5f, top, 13), p10 = new Vector3(4.5f, top, 13), p11 = new Vector3(4.5f, top, 35),
            p01 = new Vector3(-4.5f, top, 35), down = Vector3.down * 0.45f;
        quad(p00, p10, p11, p01);
        quad(p00, p10, p10 + down, p00 + down);
        quad(p10, p11, p11 + down, p10 + down);
        quad(p11, p01, p01 + down, p11 + down);
        quad(p01, p00, p00 + down, p01 + down);

        prism(Broken(new Vector3(0, AxisY, Stern)), Broken(new Vector3(0, AxisY, EngineZ(-112))), 5.5f);
        prism(Broken(new Vector3(19, AxisY, Stern)), Broken(new Vector3(19, AxisY, EngineZ(-112))), 5.5f);
        Vector3 pivot = TornPivot();
        Vector3 near = Broken(new Vector3(-19, AxisY, EngineZ(-82))), far = Broken(new Vector3(-19, AxisY, EngineZ(-112)));
        prism(pivot + TornTurn * (near - pivot) + TornShift, pivot + TornTurn * (far - pivot) + TornShift, 5.5f);
        prism(TankFrom, TankTo, 2.25f);

        // Наносы твёрдые: по ним поднимаются к борту, а не проходят насквозь.
        foreach (int side in new[] { -1, 1 })
        {
            const int along = 48, across = 4;
            Vector3[,] grid = DriftGrid(side, along, across);
            for (int i = 0; i < along; i++)
                for (int k = 0; k < across; k++)
                    quad(grid[i, k], grid[i + 1, k], grid[i + 1, k + 1], grid[i, k + 1]);
        }

        for (int i = 0; i < model._solid.Count; i += 4) quad(model._solid[i], model._solid[i + 1], model._solid[i + 2], model._solid[i + 3]);

        var mesh = new Mesh { indexFormat = IndexFormat.UInt32, name = "shipCollider" };
        mesh.SetVertices(v);
        mesh.SetTriangles(t, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    // Размер двигателя 0,8 и сдвиг на 5,5 к корме (почему - у Core).
    private const float EngineScale = 0.8f;
    private static float EngineZ(float z) => Stern + (z - Stern + 5.5f) * EngineScale;

    // Куда улетел оторванный двигатель.
    private static readonly Quaternion TornTurn = Quaternion.Euler(5, 42, 17);
    private static Vector3 TornShift
    {
        get
        {
            Vector3 pivot = TornPivot();
            return new Vector3(-25, GroundAt(pivot.x - 25, pivot.z - 3) - 1.7f, -3);
        }
    }
    private static Vector3 TornPivot() => Broken(new Vector3(-19, AxisY, EngineZ(-95)));

    // Выпавший бак у борта.
    private static Vector3 TankFrom => new Vector3(44f, GroundAt(44f, -22) + 0.9f, -22);
    private static Vector3 TankTo => new Vector3(50.5f, GroundAt(50.5f, -15.5f) + 2.1f, -15.5f);

    // ---------- простые тела ----------

    // Направление, повёрнутое вместе с кормовой половиной.
    private static Vector3 Turn(Vector3 dir, Vector3 at) => (Broken(at + dir) - Broken(at)).normalized;

    private static void Frame3(Vector3 axis, out Vector3 u, out Vector3 v)
    {
        u = Vector3.Cross(axis, Mathf.Abs(axis.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
        v = Vector3.Cross(axis, u).normalized;
    }

    private int Vertex(Vector3 p, Vector3 n, Vector2 uv, int kind, float torn)
    {
        _v.Add(p);
        _n.Add(n);
        _uv.Add(uv);
        _c.Add(new Color(kind / 16f, torn, 0, 1));
        return _v.Count - 1;
    }

    // Обход подбирается по нормали: передняя грань в Unity - по часовой стрелке.
    private void Face(int a, int b, int c)
    {
        if (Vector3.Dot(Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]), _n[a] + _n[b] + _n[c]) < 0)
        {
            int s = b;
            b = c;
            c = s;
        }
        _t.Add(a); _t.Add(b); _t.Add(c);
    }

    private void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int kind, float torn,
        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        Vector3 n = Vector3.Cross(c - a, d - b).normalized;
        if (Vector3.Dot(n, outward) < 0) n = -n;
        int i = Vertex(a, n, ua, kind, torn);
        Vertex(b, n, ub, kind, torn);
        Vertex(c, n, uc, kind, torn);
        Vertex(d, n, ud, kind, torn);
        Face(i, i + 1, i + 2);
        Face(i, i + 2, i + 3);
    }

    // Плоский четырёхугольник, развёртка в метрах по его сторонам.
    private void Flat(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int kind, float torn)
    {
        float w = (b - a).magnitude, h = (d - a).magnitude;
        var shift = new Vector2(a.z * 0.7f + a.x, a.y);
        Quad(a, b, c, d, outward, kind, torn, shift, shift + new Vector2(w, 0), shift + new Vector2(w, h), shift + new Vector2(0, h));
    }

    private void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, int kind)
    {
        if (_inside) Solid(a, b, c, d);
        Vector3 t = outward.normalized * 0.07f;
        Flat(a, b, c, d, outward, kind, 0);
        Flat(a - t, b - t, c - t, d - t, -outward, Frame, 0);
    }

    private void Block(Vector3 c, Vector3 right, Vector3 up, Vector3 size, int kind)
    {
        if (_inside) SolidBox(c, right, up, size);
        Vector3 x = right.normalized * (size.x / 2), y = up.normalized * (size.y / 2);
        Vector3 z = Vector3.Cross(right, up).normalized * (size.z / 2);
        Flat(c + x - y - z, c + x + y - z, c + x + y + z, c + x - y + z, x, kind, 0);
        Flat(c - x - y - z, c - x + y - z, c - x + y + z, c - x - y + z, -x, kind, 0);
        Flat(c + y - x - z, c + y + x - z, c + y + x + z, c + y - x + z, y, kind, 0);
        Flat(c - y - x - z, c - y + x - z, c - y + x + z, c - y - x + z, -y, kind, 0);
        Flat(c + z - x - y, c + z + x - y, c + z + x + y, c + z - x + y, z, kind, 0);
        Flat(c - z - x - y, c - z + x - y, c - z + x + y, c - z - x + y, -z, kind, 0);
    }

    private void Beam(Vector3 a, Vector3 b, float wide, float tall, int kind, float torn = 0)
    {
        if ((b - a).sqrMagnitude < 1e-4f) return;
        Vector3 axis = (b - a).normalized;
        Vector3 radial = new Vector3((a.x + b.x) / 2, (a.y + b.y) / 2 - AxisY, 0);
        Vector3 v = Vector3.ProjectOnPlane(radial.sqrMagnitude > 0.1f ? radial : Vector3.up, axis).normalized;
        if (v.sqrMagnitude < 0.5f) Frame3(axis, out v, out _);
        Vector3 u = Vector3.Cross(axis, v) * (wide / 2);
        v *= tall / 2;
        Flat(a + u - v, b + u - v, b + u + v, a + u + v, u, kind, torn);
        Flat(a - u - v, b - u - v, b - u + v, a - u + v, -u, kind, torn);
        Flat(a - u + v, b - u + v, b + u + v, a + u + v, v, kind, torn);
        Flat(a - u - v, b - u - v, b + u - v, a + u - v, -v, kind, torn);
    }

    private void Cone(Vector3 a, Vector3 b, float ra, float rb, int sides, int kind)
    {
        Vector3 axis = b - a;
        float length = axis.magnitude;
        if (length < 0.01f) return;
        sides = Sides(sides, 4);
        axis /= length;
        Frame3(axis, out Vector3 u, out Vector3 v);
        int start = _v.Count;
        for (int i = 0; i <= sides; i++)
        {
            float t = i / (float)sides * Mathf.PI * 2;
            Vector3 d = u * Mathf.Cos(t) + v * Mathf.Sin(t);
            Vector3 n = (d + axis * ((ra - rb) / length)).normalized;
            Vertex(a + d * ra, n, new Vector2(0, t * ra), kind, 0);
            Vertex(b + d * rb, n, new Vector2(length, t * ra), kind, 0);
        }
        for (int i = 0; i < sides; i++)
        {
            int k = start + i * 2;
            Face(k, k + 1, k + 3);
            Face(k, k + 3, k + 2);
        }
    }

    private void Tube(Vector3 a, Vector3 b, float r, int sides, int kind) => Cone(a, b, r, r, sides, kind);

    private void Dome(Vector3 c, Vector3 axis, float r, int kind)
    {
        int rings = Sides(7, 3);
        for (int i = 0; i < rings; i++)
        {
            float a = i / (float)rings * Mathf.PI / 2, b = (i + 1) / (float)rings * Mathf.PI / 2;
            Cone(c + axis * (Mathf.Sin(a) * r * 0.55f), c + axis * (Mathf.Sin(b) * r * 0.55f), Mathf.Cos(a) * r,
                Mathf.Max(0.02f, Mathf.Cos(b) * r), 32, kind);
        }
    }

    private void Torus(Vector3 c, Vector3 axis, float big, float small, int around, int across, int kind)
    {
        axis.Normalize();
        Frame3(axis, out Vector3 u, out Vector3 v);
        around = Sides(around, 8);
        across = Sides(across, 4);
        int start = _v.Count;
        for (int i = 0; i <= around; i++)
        {
            float a = i / (float)around * Mathf.PI * 2;
            Vector3 radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
            for (int k = 0; k <= across; k++)
            {
                float b = k / (float)across * Mathf.PI * 2;
                Vector3 n = radial * Mathf.Cos(b) + axis * Mathf.Sin(b);
                Vertex(c + radial * big + n * small, n, new Vector2(a * big, b * small), kind, 0);
            }
        }
        for (int i = 0; i < around; i++)
            for (int k = 0; k < across; k++)
            {
                int p = start + i * (across + 1) + k, q = p + across + 1;
                Face(p, q, q + 1);
                Face(p, q + 1, p + 1);
            }
    }

    // Провисший кабель: парабола из отрезков.
    private void Hang(Vector3 a, Vector3 b, float sag, float r, int kind)
    {
        Vector3 previous = a;
        int parts = Lite ? 5 : 12;
        for (int i = 1; i <= parts; i++)
        {
            float t = i / (float)parts;
            Vector3 p = Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4 * t * (1 - t));
            p.y = Mathf.Max(p.y, GroundAt(p.x, p.z) + r);
            Tube(previous, p, r, 6, kind);
            previous = p;
        }
    }

    private void Rock(Vector3 c, float size)
    {
        var p = new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        for (int i = 0; i < 6; i++) p[i] = c + p[i] * size * Range(0.5f, 1.3f);
        int[,] faces = { { 2, 0, 4 }, { 2, 4, 1 }, { 2, 1, 5 }, { 2, 5, 0 }, { 3, 4, 0 }, { 3, 1, 4 }, { 3, 5, 1 }, { 3, 0, 5 } };
        for (int f = 0; f < 8; f++)
        {
            Vector3 a = p[faces[f, 0]], b = p[faces[f, 1]], d = p[faces[f, 2]];
            Vector3 n = Vector3.Cross(b - a, d - a).normalized;
            if (Vector3.Dot(n, (a + b + d) / 3 - c) < 0) n = -n;
            int i = Vertex(a, n, Vector2.zero, Sand, 0);
            Vertex(b, n, Vector2.right, Sand, 0);
            Vertex(d, n, Vector2.up, Sand, 0);
            Face(i, i + 1, i + 2);
        }
    }

    // Мягкое пятно света: три взаимно перпендикулярных веера с прозрачным краем.
    private void Halo(Vector3 c, float r, Color color)
    {
        var planes = new[] { new[] { Vector3.right, Vector3.up }, new[] { Vector3.forward, Vector3.up }, new[] { Vector3.right, Vector3.forward } };
        foreach (Vector3[] plane in planes)
        {
            int center = HaloVertices.Count;
            HaloVertices.Add(c);
            HaloColors.Add(color);
            for (int i = 0; i <= 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2;
                HaloVertices.Add(c + (plane[0] * Mathf.Cos(a) + plane[1] * Mathf.Sin(a)) * r);
                HaloColors.Add(new Color(color.r, color.g, color.b, 0));
                if (i == 0) continue;
                HaloTriangles.Add(center); HaloTriangles.Add(center + i); HaloTriangles.Add(center + i + 1);
            }
        }
    }
}

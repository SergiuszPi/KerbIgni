using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Струя двигателя антиматерии: луч с сиянием, линии магнитного поля, свет колец и подсветка кормы. Файл общий у картинок
/// (PartShots.Plume) и плагина, как PartModel. Начало координат - срез сопла, ось z - по струе, как у thrustTransform.
/// Только C# 7.3 и типы UnityEngine из CoreModule.
/// </summary>
public sealed class DrivePlume
{
    // Размеры двигателя берутся из PartModel. Wide - во сколько раз струя толще и длиннее прежней: 2026-12-23 вырос двигатель,
    // а ширина луча записана в шейдере числами для старого.
    private const float Mouth = PartModel.DriveMouth, FullLength = 22, Wide = 1.4f;
    private static readonly float[] RingY = PartModel.DriveRingY, RingR = PartModel.DriveRingR;

    private static Mesh _quad, _field, _rings;

    private readonly GameObject _root;
    private readonly Transform _lines;
    private readonly Material _beam, _force, _coil;
    private readonly Light _light;

    public Transform Root => _root.transform;

    public DrivePlume(Shader beam, Shader field)
    {
        if (_quad == null) _quad = Quad();
        if (_field == null) _field = Field();
        if (_rings == null) _rings = Rings();
        _root = new GameObject("kerbIgniDrivePlume");
        _beam = new Material(beam);
        _force = new Material(field);
        _coil = new Material(field);
        _coil.SetFloat("_Ring", 1);
        Add("beam", _quad, _beam).localScale = Vector3.one * Wide;
        _lines = Add("field", _field, _force);
        Add("rings", _rings, _coil);
        var lamp = new GameObject("light");
        lamp.transform.SetParent(_root.transform, false);
        lamp.transform.localPosition = new Vector3(0, 0, 1.2f);
        _light = lamp.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = new Color(0.45f, 0.75f, 1f);
        _light.range = 14 * Wide;
        _light.shadows = LightShadows.None;
        Set(0);
    }

    /// <summary>Тяга 0-1. На малой тяге струя короче и слабее, но видна.</summary>
    public void Set(float level)
    {
        _root.SetActive(level > 0.001f);
        if (level <= 0.001f) return;
        // До 10 % яркость растёт от нуля, чтобы струя разгоралась, а не вспыхивала сразу.
        float bright = Mathf.Clamp01(level * 10) * Mathf.Lerp(0.55f, 1, level);
        _beam.SetFloat("_Level", bright);
        _beam.SetFloat("_Length", FullLength * Mathf.Lerp(0.35f, 1, level));
        _force.SetFloat("_Level", bright);
        _coil.SetFloat("_Level", bright);
        _lines.localScale = new Vector3(1, 1, Mathf.Lerp(0.4f, 1, level));
        _light.intensity = 1.6f * bright;
    }

    public void Destroy()
    {
        Object.Destroy(_root);
        Object.Destroy(_beam);
        Object.Destroy(_force);
        Object.Destroy(_coil);
    }

    private Transform Add(string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return go.transform;
    }

    private static Mesh Quad()
    {
        var mesh = new Mesh { name = "kerbIgniBeam" };
        mesh.vertices = new[] { new Vector3(-1, 0, 0), new Vector3(1, 0, 0), new Vector3(-1, 0, 1), new Vector3(1, 0, 1) };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        // Вершины ставит шейдер, поэтому габариты заданы руками: по самой сетке игра отсекла бы струю раньше времени.
        mesh.bounds = new Bounds(new Vector3(0, 0, FullLength / 2), new Vector3(10, 10, FullLength + 10));
        return mesh;
    }

    // Линии поля: от внешнего кольца наружу и обратно к струе, длинные и короткие через одну.
    private static Mesh Field()
    {
        var tubes = new Tubes();
        const int steps = 40;
        for (int i = 0; i < 16; i++)
        {
            bool big = i % 2 == 0;
            float a = i * Mathf.PI / 8, bulge = (big ? 1.75f : 0.9f) * Wide, length = (big ? 9 : 5) * Wide;
            var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0);
            var path = new Vector3[steps + 1];
            for (int k = 0; k <= steps; k++)
            {
                float u = k / (float)steps;
                float r = Mathf.Lerp(RingR[2], 0.12f, u) + bulge * Mathf.Sin(Mathf.PI * u) * (1 - 0.35f * u);
                path[k] = radial * r + new Vector3(0, 0, RingY[2] - Mouth + length * u);
            }
            tubes.Add(path, 0.022f, i * 0.37f);
        }
        return tubes.ToMesh("kerbIgniField");
    }

    // Свет обмоток: чуть толще медных колец модели, иначе они бы его закрыли.
    private static Mesh Rings()
    {
        var tubes = new Tubes();
        const int steps = 64;
        for (int ring = 0; ring < 3; ring++)
        {
            var path = new Vector3[steps + 1];
            for (int k = 0; k <= steps; k++)
            {
                float a = k * 2 * Mathf.PI / steps;
                path[k] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0) * (RingR[ring] + PartModel.DriveWinding) + new Vector3(0, 0, RingY[ring] - Mouth);
            }
            tubes.Add(path, 0.045f, -ring);
        }
        return tubes.ToMesh("kerbIgniRings");
    }

    private sealed class Tubes
    {
        private const int Sides = 8;
        private readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        private readonly List<Vector2> _uv = new List<Vector2>();
        private readonly List<int> _t = new List<int>();

        public void Add(Vector3[] path, float radius, float phase)
        {
            int start = _v.Count, last = path.Length - 1;
            for (int k = 0; k <= last; k++)
            {
                Vector3 along = (path[Mathf.Min(k + 1, last)] - path[Mathf.Max(k - 1, 0)]).normalized;
                // Поперечная ось - по касательной к кругу вокруг струи: она нигде не вырождается.
                Vector3 radial = new Vector3(path[k].x, path[k].y, 0).normalized;
                Vector3 one = Mathf.Abs(along.z) > 0.01f || Mathf.Abs(Vector3.Dot(along, radial)) > 0.5f
                    ? Vector3.Cross(Vector3.forward, radial) : radial;
                Vector3 two = Vector3.Cross(along, one).normalized;
                for (int s = 0; s < Sides; s++)
                {
                    float a = s * 2 * Mathf.PI / Sides;
                    Vector3 normal = one * Mathf.Cos(a) + two * Mathf.Sin(a);
                    _v.Add(path[k] + normal * radius);
                    _n.Add(normal);
                    _uv.Add(new Vector2(k / (float)last, phase));
                    if (k == last) continue;
                    int p = start + k * Sides + s, q = start + k * Sides + (s + 1) % Sides;
                    _t.AddRange(new[] { p, q, p + Sides, q, q + Sides, p + Sides });
                }
            }
        }

        public Mesh ToMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(_v);
            mesh.SetNormals(_n);
            mesh.SetUVs(0, _uv);
            mesh.SetTriangles(_t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}

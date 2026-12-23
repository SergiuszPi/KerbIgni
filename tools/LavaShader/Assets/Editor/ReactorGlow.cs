using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Сияние солнца реактора: ореол и настоящий свет на катушки. Файл общий у картинок (PartShots.Reactor) и плагина, как
/// DrivePlume. Начало координат - центр шара, ось y - по стеку. Только C# 7.3 и типы UnityEngine из CoreModule.
/// </summary>
public sealed class ReactorGlow
{
    private static Mesh _quad;

    private readonly GameObject _root;
    private readonly Material _material;
    private readonly Light _light;

    public Transform Root => _root.transform;

    public ReactorGlow(Shader shader)
    {
        if (_quad == null)
        {
            _quad = new Mesh { name = "kerbIgniReactorGlow" };
            _quad.vertices = new[] { new Vector3(-1, -1, 0), new Vector3(1, -1, 0), new Vector3(-1, 1, 0), new Vector3(1, 1, 0) };
            _quad.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            // Вершины ставит шейдер: по самой сетке игра отсекла бы сияние раньше времени.
            _quad.bounds = new Bounds(Vector3.zero, Vector3.one * 8);
        }
        _root = new GameObject("kerbIgniReactorGlow");
        _root.AddComponent<MeshFilter>().sharedMesh = _quad;
        _material = new Material(shader);
        _material.SetFloat("_Sun", PartModel.ReactorSun);
        var renderer = _root.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = _material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        _light = _root.AddComponent<Light>();
        _light.type = LightType.Point;
        _light.color = new Color(1f, 0.74f, 0.38f);
        _light.range = 6;
        _light.shadows = LightShadows.None;
        Set(1);
    }

    /// <summary>Выработка 0-1. Без гелия сияния нет, на малой мощности оно слабее, но видно.</summary>
    public void Set(float level)
    {
        _root.SetActive(level > 0.001f);
        float bright = Mathf.Clamp01(level * 10) * Mathf.Lerp(0.4f, 1, level);
        _material.SetFloat("_Level", bright);
        _light.intensity = 2.2f * bright;
    }

    public void Destroy()
    {
        Object.Destroy(_root);
        Object.Destroy(_material);
    }
}

// Россыпи камней, плит и кристаллов по земле Игни (2026-12-17): тысячи экземпляров одной сеткой за один вызов.
// Положения лежат в буфере на видеокарте: матрица каждого экземпляра в осях тела относительно якоря участка, а
// матрицу участка (поворот тела и якорь в мировых осях) плагин ставит каждый кадр, поэтому россыпь идёт вместе с
// планетой и переносом начала координат. Цвет вершины: rgb - порода, a - доля собственного света (кончики
// кристаллов). Поверх цвета породы лежат шум по положению (зернистость) и мелкий рельеф: у сеток нет текстур и карт
// нормалей, поэтому нормаль отклоняется по шуму высоты через экранные производные (без касательных uv), узор
// берётся в метрах, а не в долях сетки, и у камня любого размера шершавость одного масштаба.
Shader "KerbIgni/Scatter"
{
    Properties
    {
        _Glossiness ("Гладкость", Range(0, 1)) = 0.18
        _Metallic ("Металличность", Range(0, 1)) = 0.0
        _Glow ("Сила свечения", Float) = 1.1
        _Grain ("Сила зернистости", Range(0, 1)) = 0.8
        _Bump ("Рельеф", Range(0, 3)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" }

        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:vert
        #pragma instancing_options procedural:setup
        #pragma target 4.5

        struct Input
        {
            float4 color : COLOR;
            float3 local;
            float3 worldPos;
            float3 worldNormal;
            INTERNAL_DATA
        };

        half _Glossiness;
        half _Metallic;
        half _Glow;
        half _Grain;
        half _Bump;
        float4x4 _Chunk;
        float4x4 _ChunkInv;

        #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
        StructuredBuffer<float4x4> _Objects;
        StructuredBuffer<float4x4> _ObjectsInv;
        #endif

        void setup()
        {
            #ifdef UNITY_PROCEDURAL_INSTANCING_ENABLED
            unity_ObjectToWorld = mul(_Chunk, _Objects[unity_InstanceID]);
            unity_WorldToObject = mul(_ObjectsInv[unity_InstanceID], _ChunkInv);
            #endif
        }

        void vert(inout appdata_full v, out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input, o);
            o.local = v.vertex.xyz;
        }

        float Hash31(float3 p)
        {
            p = frac(p * 0.1031);
            p += dot(p, p.yzx + 33.33);
            return frac((p.x + p.y) * p.z);
        }

        float Noise(float3 p)
        {
            float3 i = floor(p), f = frac(p);
            f = f * f * (3 - 2 * f);
            return lerp(
                lerp(lerp(Hash31(i), Hash31(i + float3(1, 0, 0)), f.x), lerp(Hash31(i + float3(0, 1, 0)), Hash31(i + float3(1, 1, 0)), f.x), f.y),
                lerp(lerp(Hash31(i + float3(0, 0, 1)), Hash31(i + float3(1, 0, 1)), f.x), lerp(Hash31(i + float3(0, 1, 1)), Hash31(i + float3(1, 1, 1)), f.x), f.y),
                f.z);
        }

        // Высота шершавости, 0..1: три слоя, примерно 11, 4 и 1,5 см.
        float Roughness(float3 p)
        {
            return 0.55 * Noise(p * 9.0) + 0.3 * Noise(p * 25.0) + 0.15 * Noise(p * 70.0);
        }

        void surf(Input i, inout SurfaceOutputStandard o)
        {
            float glow = i.color.a;
            // Размер экземпляра, м: по длине столбца матрицы; узор считается в метрах.
            float size = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
            float3 p = i.local * size;
            float height = Roughness(p);
            float grain = 0.5 * Noise(p * 7.0) + 0.3 * Noise(p * 19.0) + 0.2 * Noise(p * 47.0);
            // Светящиеся места и кристаллы (у них a > 0) зернистостью и рельефом не портятся.
            float rock = 1 - saturate(glow * 8);
            float shade = lerp(1, lerp(0.55, 1.4, grain), _Grain * rock);
            o.Albedo = i.color.rgb * (1 - glow) * shade;
            o.Emission = i.color.rgb * glow * _Glow;
            o.Metallic = _Metallic;
            o.Smoothness = _Glossiness * lerp(0.6, 1.3, grain);
            o.Alpha = 1;

            // Нормаль: градиент высоты на поверхности через производные экрана, потом в касательное пространство.
            float3 tangent = WorldNormalVector(i, float3(1, 0, 0));
            float3 binormal = WorldNormalVector(i, float3(0, 1, 0));
            float3 normal = WorldNormalVector(i, float3(0, 0, 1));
            float3 dpdx = ddx(i.worldPos), dpdy = ddy(i.worldPos);
            float dhdx = ddx(height), dhdy = ddy(height);
            float3 r1 = cross(dpdy, normal), r2 = cross(normal, dpdx);
            float det = dot(dpdx, r1);
            // Высота в метрах: растёт с размером экземпляра, чтобы у гальки не было глыб на глыбах.
            float amplitude = _Bump * 0.012 * (1 + 0.7 * size) * rock;
            float3 gradient = sign(det) * (dhdx * r1 + dhdy * r2) * amplitude;
            float3 bent = normalize(abs(det) * normal - gradient);
            o.Normal = normalize(float3(dot(bent, tangent), dot(bent, binormal), dot(bent, normal)));
        }
        ENDCG
    }
    Fallback "Diffuse"
}

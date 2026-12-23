// Струя двигателя антиматерии (вид «луч», выбран автором 2026-12-23): белая нить, голубой луч и лёгкое сияние вокруг.
// Один прямоугольник, повёрнутый к камере вокруг оси струи: его глубина равна глубине оси, поэтому кольца двигателя
// закрывают струю правильно. Яркость считается по расстоянию луча зрения до оси, так что с торца струя не пропадает.
// Начало координат - срез сопла, ось z - по струе, метры.
Shader "KerbIgni/DriveBeam"
{
    Properties
    {
        _Level ("Тяга 0-1", Float) = 1
        _Length ("Длина, м", Float) = 22
        _Shine ("Сияние", Float) = 1
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" "DisableBatching" = "True" }
        Pass
        {
            Blend One One
            ZWrite Off
            Cull Off

            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            #define REACH 4.5

            float _Level, _Length, _Shine;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 local : TEXCOORD0;
                float3 eye : TEXCOORD1;
            };

            // Вершина: x = -1/1 поперёк, z = 0/1 начало или конец струи.
            v2f vert(float4 v : POSITION)
            {
                v2f o;
                float3 eye = mul(unity_WorldToObject, float4(_WorldSpaceCameraPos, 1)).xyz;
                float3 at = float3(0, 0, v.z * _Length);
                float3 view = normalize(eye - float3(0, 0, clamp(eye.z, 0, _Length)));
                float3 side = cross(float3(0, 0, 1), view);
                // Камера ровно на оси: направление поперёк любое.
                side = dot(side, side) < 1e-6 ? float3(1, 0, 0) : normalize(side);
                float3 toEye = normalize(eye - at);
                float3 along = normalize(cross(toEye, side));
                along *= along.z < 0 ? -1 : 1;
                // Дальний конец шире в отношении расстояний: с торца он иначе обрезал бы сияние ближнего.
                float reach = REACH * clamp(length(eye - at) / max(length(eye - float3(0, 0, _Length - at.z)), 0.1), 1, 6);
                at += (side * v.x + along * (v.z * 2 - 1)) * reach;
                o.local = at;
                o.eye = eye;
                o.pos = UnityObjectToClipPos(float4(at, 1));
                return o;
            }

            float bell(float distance, float width)
            {
                float k = distance / width;
                return exp(-k * k);
            }

            float4 frag(v2f i) : SV_Target
            {
                float3 ray = normalize(i.local - i.eye);
                float across = max(dot(ray.xy, ray.xy), 1e-5);
                float h = clamp(i.eye.z - dot(i.eye.xy, ray.xy) / across * ray.z, 0, _Length);
                float3 axis = float3(0, 0, h);
                float d = length(i.eye + ray * max(dot(axis - i.eye, ray), 0) - axis);
                float u = h / _Length;
                // С торца ближайшая точка оси - дальний погасший конец, и середина темнела: там берётся яркость начала струи.
                u = lerp(0.5, u, smoothstep(0.03, 0.25, sqrt(across)));
                float fade = (1 - u) * (1 - u);
                // Вдоль оси взгляд проходит больше света, но не бесконечно.
                float deep = 1 / max(sqrt(across), 0.35);
                float flow = 1 + 0.10 * sin(h * 2.6 - _Time.y * 34) + 0.06 * sin(h * 6.1 - _Time.y * 57);

                float3 light = float3(1, 1, 1) * bell(d, 0.09 * (1 - 0.5 * u)) * 1.6 * (1 - u);
                light += float3(0.30, 0.85, 1.0) * bell(d, 0.24 * (1 - 0.3 * u)) * 0.85 * (1 - u) * flow;
                light *= deep;
                // Широкому сиянию прибавки меньше, иначе с торца оно заливает весь двигатель.
                deep = min(deep, 1.3);
                light += float3(0.16, 0.42, 1.0) * bell(d, 0.65) * 0.34 * fade * flow * deep;
                light += float3(0.30, 0.36, 1.0) * bell(d, 1.6) * 0.27 * (1 - u) * _Shine * deep;
                // Вспышка у среза сопла.
                float mouth = length(i.eye + ray * max(dot(-i.eye, ray), 0));
                light += float3(0.55, 0.88, 1.0) * bell(mouth, 0.75) * 0.8 + float3(0.25, 0.45, 1.0) * bell(mouth, 1.7) * 0.28 * _Shine;
                light *= _Level;
                // Без шума широкое сияние на чёрном небе идёт ступенями.
                float noise = frac(52.9829189 * frac(dot(i.pos.xy, float2(0.06711056, 0.00583715)))) - 0.5;
                return float4(max(light + noise / 255, 0), 0);
            }
            ENDCG
        }
    }
}
